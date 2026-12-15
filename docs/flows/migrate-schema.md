# Migrate the schema

_Step 3 of 8 in the [reading order](../README.md#reading-order)._

What `dotnet ef migrations add` produces for the model described in
[Declare search indexes](declare-search-indexes.md), and what PostgreSQL does with it.

## Example

With the model from [Declare search indexes](declare-search-indexes.md), create and apply the migration:

```bash
dotnet tool install --global dotnet-ef
dotnet ef migrations add AddCustomerSearch
dotnet ef database update            # or: dotnet ef migrations bundle, then run ./efbundle in your pipeline
```

To apply pending migrations when the app starts (fine for small apps; large tables are better migrated in a release
step because of the table rewrite below):

```csharp
using MasonLab.PostgresSearch;
using Microsoft.EntityFrameworkCore;

var builder = WebApplication.CreateBuilder(args);
builder.Services.AddDbContext<AppDbContext>(options => options
    .UseNpgsql(builder.Configuration.GetConnectionString("App"))
    .UsePostgresSearch());

var app = builder.Build();

using (var scope = app.Services.CreateScope())
{
    var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
    await db.Database.MigrateAsync(); // creates pg_trgm and unaccent, the folded columns and the GIN indexes
}

app.Run();

public sealed class Customer
{
    public Guid Id { get; set; }
    public string Name { get; set; } = "";
    public string? City { get; set; }
}

public sealed class AppDbContext(DbContextOptions<AppDbContext> options) : DbContext(options)
{
    public DbSet<Customer> Customers => Set<Customer>();

    protected override void OnModelCreating(ModelBuilder modelBuilder) =>
        modelBuilder.Entity<Customer>().HasSearchIndex(c => c.Name, c => c.City);
}
```

To see the SQL before running it, use `dotnet ef migrations script --idempotent`.

## What the migration contains

For an entity declared as:

```csharp
modelBuilder.Entity<Customer>()
    .HasSearchIndex(x => x.Name, x => x.City)
    .HasIdentifierIndex(x => x.AccountNumber);
```

```mermaid
flowchart LR
    subgraph Ext["Database"]
        E1["CREATE EXTENSION pg_trgm"]
        E2["CREATE EXTENSION unaccent"]
    end
    subgraph T["Customers table"]
        N["Name"]
        C["City"]
        A["AccountNumber"]
        NF["NameSearchFolded<br/>GENERATED ALWAYS AS translate(Name, ...) STORED"]
        CF["CitySearchFolded<br/>GENERATED ALWAYS AS translate(City, ...) STORED"]
        SV["SearchVector<br/>GENERATED ALWAYS AS to_tsvector('simple', translate(Name || ' ' || City, ...)) STORED"]
    end
    N --> NF
    C --> CF
    N --> SV
    C --> SV
    NF --> I1["GIN gin_trgm_ops"]
    CF --> I2["GIN gin_trgm_ops"]
    SV --> I3["GIN"]
    A --> I4["GIN gin_trgm_ops<br/>name ends in _trigram"]
```

- **Folded copies** are stored generated columns. The expression is `ArabicScriptFolding.Sql(column)`, a single
  `translate(...)` call. `translate` is immutable, so PostgreSQL can store and index it.
- **The search vector** concatenates every text field with `coalesce(field, '')` and a space, folds the result, and
  passes it to `to_tsvector('simple', ...)`. The `simple` configuration lowercases and splits words but does no
  stemming, so names in any language are matched as written.
- **`unaccent` is not stored or indexed.** It is not immutable. It is used only when [ranking](rank-results.md).
- Column names in the generated SQL are quoted, so mixed-case names and naming plugins work.

## Running it

```mermaid
sequenceDiagram
    participant Dev as Developer
    participant EF as dotnet ef
    participant PG as PostgreSQL

    Dev->>EF: migrations add AddCustomerSearch
    EF->>EF: build model (UsePostgresSearch in the design-time factory)
    EF-->>Dev: migration with extensions, columns, indexes
    Dev->>EF: database update (or migration bundle)
    EF->>PG: CREATE EXTENSION IF NOT EXISTS pg_trgm, unaccent
    EF->>PG: ALTER TABLE ADD COLUMN ... GENERATED ALWAYS AS (...) STORED
    PG->>PG: rewrite the table to fill generated columns
    EF->>PG: CREATE INDEX ... USING gin
```

## Things to plan for

- **Table rewrite.** Adding stored generated columns rewrites the table and holds a lock. On a large table, run the
  migration in a quiet window.
- **Extensions need rights.** `CREATE EXTENSION` needs a role allowed to create them. Managed services (Azure, AWS RDS,
  Google Cloud SQL, Supabase, Neon) allow both extensions.
- **Changing the field list** changes the search vector's expression, so the column is dropped and re-added in the next
  migration.
- **Folding changes between versions.** If a release changes the mapping, the next migration changes every folded
  column's expression. The changelog says when that happens.

---

<!-- nav -->
- Previous: [Declare search indexes](declare-search-indexes.md)
- [Documentation home](../README.md)
- Next: [Fold Arabic-script text](fold-text.md)
