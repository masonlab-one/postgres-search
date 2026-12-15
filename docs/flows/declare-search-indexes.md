# Declare search indexes

_Step 2 of 8 in the [reading order](../README.md#reading-order)._

What `HasSearchIndex`, `HasIdentifierIndex` and `UsePostgresSearch` add to the EF Core model.

## Example

The entity, its configuration, the `DbContext` registration and the design-time factory that `dotnet ef` uses. All
four are needed: the factory is what makes the migration see the search columns.

```csharp
using MasonLab.PostgresSearch;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddDbContext<AppDbContext>(options => options
    .UseNpgsql(builder.Configuration.GetConnectionString("App"))
    .UsePostgresSearch());

var app = builder.Build();
app.Run();

public sealed class Customer
{
    public Guid Id { get; set; } = Guid.CreateVersion7();
    public Guid TenantId { get; set; }
    public string Name { get; set; } = "";
    public string? City { get; set; }
    public string? Email { get; set; }
    public string AccountNumber { get; set; } = "";
    public bool Archived { get; set; }
}

public sealed class AppDbContext(DbContextOptions<AppDbContext> options) : DbContext(options)
{
    public DbSet<Customer> Customers => Set<Customer>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<Customer>()
            .HasSearchIndex(c => c.Name, c => c.City, c => c.Email)  // words, prefixes and typos
            .HasIdentifierIndex(c => c.AccountNumber);                // matched by value: "INV-0042", "0042"
    }
}

// Used by `dotnet ef migrations add`. Without UsePostgresSearch here, the migration has no search columns.
public sealed class AppDbContextFactory : IDesignTimeDbContextFactory<AppDbContext>
{
    public AppDbContext CreateDbContext(string[] args) => new(new DbContextOptionsBuilder<AppDbContext>()
        .UseNpgsql("Host=localhost;Database=app;Username=postgres;Password=postgres")
        .UsePostgresSearch()
        .Options);
}
```

## When it runs

When EF Core builds the model for a `DbContext` type: once per process at run time, and at design time when you add a
migration. The builder calls run in `OnModelCreating` (or an `IEntityTypeConfiguration`); the conventions run at the end
of model building.

## Flow

```mermaid
sequenceDiagram
    autonumber
    participant Cfg as Entity configuration
    participant Ext as SearchIndexBuilderExtensions
    participant M as EF Core model
    participant UPS as UsePostgresSearch
    participant Conv as Finalizing conventions

    Cfg->>Ext: HasSearchIndex(x => x.Name, x => x.City)
    loop each text field
        Ext->>M: shadow property NameSearchFolded (annotation FoldedFrom = Name)
        Ext->>M: GIN index with gin_trgm_ops on it
    end
    Ext->>M: shadow property SearchVector (tsvector, annotation Fields = "Name,City")
    Ext->>M: GIN index on SearchVector
    Ext->>M: model annotations: extensions pg_trgm and unaccent

    Cfg->>Ext: HasIdentifierIndex(x => x.AccountNumber)
    Ext->>M: annotate AccountNumber as Identifier
    Ext->>M: named GIN trigram index on AccountNumber

    UPS->>Conv: add the search conventions
    Conv->>M: name identifier indexes (first)
    Conv->>M: write the computed column SQL (last)
```

1. **`HasSearchIndex(fields...)`** must be called once per entity with every text field. A second call throws, as
   does an empty list or a lambda that is not a plain property (`x => x.Name`).
   - Each field gets a shadow property `<Field>SearchFolded`, marked as generated on add and update, with a trigram GIN
     index.
   - The entity gets one shadow property `SearchVector` (`NpgsqlTsVector`) with a GIN index. Its annotation lists the
     fields in order.
2. **`HasIdentifierIndex(field)`** marks the property as an identifier and adds a trigram GIN index on the column
   itself. The index is created with its own name so that it never takes over another index on the same property,
   such as a unique one.
3. Both calls enable the `pg_trgm` and `unaccent` extensions on the model.
4. **`UsePostgresSearch()`** adds the search conventions to the DbContext options. It is not a database provider.
5. At the end of model building:
   - Identifier index naming runs first among finalizing conventions, before EF Core numbers duplicate index
     names. It appends `_trigram` to the identifier index's database name. If a naming plugin (such as
     EFCore.NamingConventions) already rewrote the name, it keeps that and only adds the suffix.
   - The column SQL is written last, after column names are final, and writes the computed SQL described in
     [Migrate the schema](migrate-schema.md).

## Failure modes

| Symptom | Cause |
| --- | --- |
| `HasSearchIndex was already called for 'X'` | Two `HasSearchIndex` calls on one entity. Combine them. |
| `'X' has no property 'Y' to search` | A field was removed or renamed after the call. |
| `The search columns of 'X' have no SQL. Call UsePostgresSearch()` | Raised by `SearchAsync`: the options extension is missing, often in the design-time factory. |
| `'X' has no search index` | Raised by `SearchAsync` for an entity with neither call. |

Call `UsePostgresSearch()` everywhere you call `UseNpgsql`, including the design-time `IDesignTimeDbContextFactory`,
or migrations will be generated without the computed SQL.

---

<!-- nav -->
- Previous: [Getting started](../getting-started.md)
- [Documentation home](../README.md)
- Next: [Migrate the schema](migrate-schema.md)
