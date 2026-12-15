# Run a search

_Step 5 of 8 in the [reading order](../README.md#reading-order)._

What `SearchAsync(rows, terms, projection)` does, from the text the user typed to a ranked list.

## Example

A complete program: it creates the table, adds Urdu, Arabic-keyboard and English names, and runs the searches a
search box sends. It needs a PostgreSQL server (12 or later); the connection string is at the top.

```csharp
using MasonLab.PostgresSearch;
using Microsoft.EntityFrameworkCore;

const string connectionString = "Host=localhost;Database=search_demo;Username=postgres;Password=postgres";

var options = new DbContextOptionsBuilder<AppDbContext>()
    .UseNpgsql(connectionString)
    .UsePostgresSearch()
    .Options;

await using var db = new AppDbContext(options);
await db.Database.EnsureDeletedAsync();
await db.Database.EnsureCreatedAsync();   // demo only; use migrations in an app

var tenant = Guid.NewGuid();
db.Customers.AddRange(
    new Customer { TenantId = tenant, Name = "علی رضا", City = "لاہور", AccountNumber = "INV-0042" },
    new Customer { TenantId = tenant, Name = "مُحَمَّد اکرم", City = "کراچی", AccountNumber = "INV-0043" },
    new Customer { TenantId = tenant, Name = "Sophia Hale", City = "Karachi", AccountNumber = "INV-0100" },
    new Customer { TenantId = tenant, Name = "José Álvarez", City = "Islamabad", AccountNumber = "INV-0101" },
    new Customer { TenantId = Guid.NewGuid(), Name = "Ali Raza", City = "Lahore", AccountNumber = "INV-0042" });
await db.SaveChangesAsync();

foreach (var text in new[] { "علي رضا", "محمد", "كراچى", "Sophia Hlae", "jose alv", "۰۰۴۲", "x" })
{
    // Your own filter first: the search never sees other tenants' rows.
    var visible = db.Customers.Where(c => c.TenantId == tenant && !c.Archived);

    var hits = await db.SearchAsync(
        visible,
        new SearchTerms(text, limit: 5),
        c => new CustomerHit(c.Id, c.Name, c.City));

    Console.WriteLine($"{text,-12} -> " + string.Join(", ", hits.Select(h => $"{h.Row.Name} ({h.Score:0.00})")));
}

public sealed record CustomerHit(Guid Id, string Name, string? City);

public sealed class Customer
{
    public Guid Id { get; set; } = Guid.CreateVersion7();
    public Guid TenantId { get; set; }
    public string Name { get; set; } = "";
    public string? City { get; set; }
    public string AccountNumber { get; set; } = "";
    public bool Archived { get; set; }
}

public sealed class AppDbContext(DbContextOptions<AppDbContext> options) : DbContext(options)
{
    public DbSet<Customer> Customers => Set<Customer>();

    protected override void OnModelCreating(ModelBuilder modelBuilder) =>
        modelBuilder.Entity<Customer>()
            .HasSearchIndex(c => c.Name, c => c.City)
            .HasIdentifierIndex(c => c.AccountNumber);
}
```

Output (`۰۰۴۲` matches the account number `INV-0042` as an identifier; a one-letter search returns nothing):

```text
علي رضا      -> علی رضا (4.10)
محمد         -> مُحَمَّد اکرم (2.06)
كراچى        -> مُحَمَّد اکرم (4.06)
Sophia Hlae  -> Sophia Hale (0.67)
jose alv     -> José Álvarez (0.89)
۰۰۴۲         -> علی رضا (10.00)
x            ->
```

In an ASP.NET Core app the same call sits in an endpoint:

```csharp
// fragment: inside Program.cs, with AppDbContext registered as in Declare search indexes
app.MapGet("/customers/search", async (string q, AppDbContext db, ICurrentTenant tenant, CancellationToken ct) =>
    await db.SearchAsync(
        db.Customers.Where(c => c.TenantId == tenant.Id && !c.Archived),
        new SearchTerms(q, limit: 10),
        c => new CustomerHit(c.Id, c.Name, c.City),
        ct));
```

## Flow

```mermaid
sequenceDiagram
    autonumber
    participant App as Your code
    participant ST as SearchTerms
    participant SA as SearchAsync
    participant SM as Search model
    participant SQ as Query builder
    participant PG as PostgreSQL

    App->>ST: new SearchTerms(text, limit)
    ST->>ST: trim, fold, escape %, _ and \
    ST->>ST: build words query (last word as prefix) and typo prefix
    App->>SA: SearchAsync(filtered rows, terms, projection)
    SA->>SM: fields of the entity type
    SM-->>SA: text fields and identifiers (or throws if none)
    alt empty text, or short text with identifiers only
        SA-->>App: empty list
    end
    SA->>SQ: build filter, score and typo expressions
    SQ->>PG: SELECT ... WHERE your filter AND search filter<br/>ORDER BY score DESC, primary key LIMIT n
    PG-->>SA: matches
    alt no matches and a typo query exists
        SQ->>PG: same, with the typo filter
        PG-->>SA: matches
    end
    SA-->>App: SearchMatch(row, score) best first
```

## Preparing the terms

`new SearchTerms(text, limit)` (limit at least 1):

1. Trims the text and [folds](fold-text.md) it.
2. Escapes `\`, `%` and `_`, then builds three `ILIKE` patterns: `Exact`, `Prefix` (`text%`) and `Contains`
   (`%text%`).
3. Splits the folded text into words: letters, digits and their combining marks; anything else separates words. The
   words query joins them with `&` and makes the last one a prefix: `muhammad & kh:*`. No words, no query. Because the
   text is split into words, full-text operators in it are never parsed.
4. Builds the typo query from the first word, if it has three or more characters: its first two letters (words under
   six characters) or first three, as a prefix: `so:*`.

## The filter

```mermaid
flowchart TD
    S{"Short text?<br/>(under 3 characters)"}
    S -->|yes| SF["each folded field ILIKE 'text%'"]
    S -->|no| LF["each folded field:<br/>ILIKE '%text%'<br/>OR similar (%)<br/>OR word-similar (<%)"]
    S -->|no| ID["each identifier ILIKE '%text%'"]
    W{"Words query and<br/>text fields?"} -->|yes| V["SearchVector @@ to_tsquery('simple', words)"]
    SF --> OR(("OR"))
    LF --> OR
    ID --> OR
    V --> OR
    OR --> Q["AND-ed with your own Where"]
```

- Short text matches the start of a value only, because two characters have no inner trigram to look up. Identifiers
  are skipped for short text: two characters start most codes of a kind and name none.
- Every predicate is served by a GIN index: trigram indexes for `ILIKE` and similarity, the vector index for `@@`.

## The typo pass

Runs only when the first statement returned nothing and the text has a word of three or more characters. It looks at
text fields only (an identifier close to another is a different record):

- the search vector matches the typo prefix (`so:*`), which the vector's index finds quickly, **and**
- the word similarity between the unaccented text and the unaccented field is at least 0.35.

So `sopiha` finds `Sophia Hale` (similarity 0.43), but a random word does not.

## Ordering and limit

Rows are ordered by [score](rank-results.md) descending, then by every primary key column, so equal scores come back
in a stable order. `Take(limit)` applies in SQL. Your projection runs in SQL too, so only the columns you select are
read.

## Failure modes

| Exception | Cause |
| --- | --- |
| `'X' is not an entity type of Y` | The queried type is not in this DbContext's model. |
| `'X' has no search index` | Neither `HasSearchIndex` nor `HasIdentifierIndex` was called for it. |
| `The search columns of 'X' have no SQL` | `UsePostgresSearch()` is missing from the options. |
| `ArgumentOutOfRangeException` | `limit` is less than 1. |

---

<!-- nav -->
- Previous: [Fold Arabic-script text](fold-text.md)
- [Documentation home](../README.md)
- Next: [Rank results](rank-results.md)
