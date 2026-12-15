# Rank results

_Step 6 of 8 in the [reading order](../README.md#reading-order)._

How `SearchAsync` scores each row, and how to merge results from different entity types into one list.

## Example

One command palette over two entity types: run one search per type with the same `SearchTerms`, then merge by score.

```csharp
using MasonLab.PostgresSearch;
using Microsoft.EntityFrameworkCore;

var options = new DbContextOptionsBuilder<AppDbContext>()
    .UseNpgsql("Host=localhost;Database=palette_demo;Username=postgres;Password=postgres")
    .UsePostgresSearch()
    .Options;

await using var db = new AppDbContext(options);
await db.Database.EnsureDeletedAsync();
await db.Database.EnsureCreatedAsync();

db.Customers.AddRange(new Customer { Name = "Karachi Traders" }, new Customer { Name = "Kamran Ahmed" });
db.Invoices.AddRange(new Invoice { Number = "INV-2026-0042", Note = "Karachi warehouse" }, new Invoice { Number = "INV-2026-0043" });
await db.SaveChangesAsync();

var terms = new SearchTerms("karachi", limit: 5);

var customers = await db.SearchAsync(db.Customers, terms, c => new PaletteHit("Customer", c.Id, c.Name));
var invoices = await db.SearchAsync(db.Invoices, terms, i => new PaletteHit("Invoice", i.Id, i.Number));

var palette = customers.Concat(invoices)
    .OrderByDescending(m => m.Score)   // the scale is the same for every entity type
    .Take(terms.Limit);

foreach (var (hit, score) in palette)
{
    Console.WriteLine($"{score:0.00}  {hit.Kind,-8} {hit.Title}");
}

public sealed record PaletteHit(string Kind, Guid Id, string Title);

public sealed class Customer
{
    public Guid Id { get; set; } = Guid.CreateVersion7();
    public string Name { get; set; } = "";
}

public sealed class Invoice
{
    public Guid Id { get; set; } = Guid.CreateVersion7();
    public string Number { get; set; } = "";
    public string? Note { get; set; }
}

public sealed class AppDbContext(DbContextOptions<AppDbContext> options) : DbContext(options)
{
    public DbSet<Customer> Customers => Set<Customer>();
    public DbSet<Invoice> Invoices => Set<Invoice>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<Customer>().HasSearchIndex(c => c.Name);
        modelBuilder.Entity<Invoice>().HasSearchIndex(i => i.Note).HasIdentifierIndex(i => i.Number);
    }
}
```

Output:

```text
2.06  Customer Karachi Traders
2.06  Invoice  INV-2026-0042
```

## Score of one row

```mermaid
flowchart TD
    subgraph Fields["Each text field (folded)"]
        FE["exact match: +2"]
        FP["prefix match: +1"]
        FS["word similarity of unaccented text<br/>(0 to 1, not for short text)"]
    end
    subgraph Ids["Each identifier"]
        IC["contains: +10"]
        IP["prefix: +10"]
        IE["exact: +10"]
    end
    Fields --> MAX["best = max over all fields and identifiers"]
    Ids --> MAX
    MAX --> V{"Words query and text fields?"}
    V -->|yes| ADD["score = best + ts_rank(SearchVector, words)"]
    V -->|no| ONLY["score = best"]
```

## The scale

| Match | Score |
| --- | --- |
| Identifier, whole value | 30 |
| Identifier, prefix | 20 |
| Identifier, substring | 10 |
| Text field, whole value | about 3 to 4 (2 + 1 + similarity, plus the vector rank) |
| Text field, prefix | about 1 to 2 |
| Text field, substring, similar or word match | under 1, plus the vector rank |

Every text match scores under 5, so a row whose code the user typed always comes before rows that only mention it in
text.

## Accents

Latin accents are ignored only when ranking: the similarity compares `unaccent(text)` with `unaccent(field)`. `unaccent`
is not immutable, so it cannot be stored or indexed; the filter finds candidates through the indexes, and the ranking
then folds accents. That is why `Jose Alvarez` ranks `José Álvarez` as a near-exact match.

## Merging several entity types

The scale is the same for every entity, so you can run one search per type and merge:

```csharp
var customers = await db.SearchAsync(db.Customers.Where(visible), terms, c => new Hit("customer", c.Id, c.Name));
var invoices = await db.SearchAsync(db.Invoices.Where(visible), terms, i => new Hit("invoice", i.Id, i.Number));

var palette = customers.Concat(invoices)
    .OrderByDescending(m => m.Score)
    .Take(terms.Limit);
```

Scores are comparable across entities, not across different search texts.

---

<!-- nav -->
- Previous: [Run a search](run-search.md)
- [Documentation home](../README.md)
- Next: [API reference](../reference.md)
