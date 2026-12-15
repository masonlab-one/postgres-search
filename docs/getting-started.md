# Getting started

_Step 1 of 8 in the [reading order](README.md#reading-order)._

Start here. This page takes one entity from install to a working search box, and links each step to the page that
explains it in depth. Read it top to bottom once; then use the flow pages as reference.

## Requirements

- .NET 10 or .NET 11 with EF Core and `Npgsql.EntityFrameworkCore.PostgreSQL` (10 or 11, to match).
- PostgreSQL 12 or later. The `pg_trgm` and `unaccent` extensions ship with PostgreSQL; the role that runs
  migrations must be allowed to create them.

## The journey

```mermaid
flowchart LR
    S1["1. Install"] --> S2["2. Declare what is searched"]
    S2 --> S3["3. Turn it on"]
    S3 --> S4["4. Add a migration"]
    S4 --> S5["5. Search"]
    S5 --> S6["6. Show ranked hits"]
```

## 1. Install

```bash
dotnet add package MasonLab.PostgresSearch
```

You need PostgreSQL 12 or later with `pg_trgm` and `unaccent` available (both ship with PostgreSQL).

## 2. Declare what is searched

```csharp
modelBuilder.Entity<Customer>()
    .HasSearchIndex(x => x.Name, x => x.City)
    .HasIdentifierIndex(x => x.AccountNumber);
```

Text fields are matched as words, prefixes and typos; identifiers only by value. Details:
[Declare search indexes](flows/declare-search-indexes.md).

## 3. Turn it on

```csharp
services.AddDbContext<AppDbContext>(options => options.UseNpgsql(connectionString).UsePostgresSearch());
```

Do the same in your design-time `IDesignTimeDbContextFactory`, or migrations will miss the generated columns.

## 4. Add a migration

```bash
dotnet ef migrations add AddCustomerSearch
dotnet ef database update
```

The migration enables the extensions and adds folded copies, a search vector and GIN indexes. What each one is for,
and what to plan for on a large table: [Migrate the schema](flows/migrate-schema.md). Why the folded copies exist:
[Fold Arabic-script text](flows/fold-text.md).

## 5. Search the rows the caller may see

```csharp
var hits = await db.SearchAsync(
    db.Customers.Where(c => c.TenantId == tenantId),
    new SearchTerms(text, limit: 10),
    c => new CustomerHit(c.Id, c.Name, c.City));
```

One SQL statement, plus a typo pass only when nothing matched. Details: [Run a search](flows/run-search.md).

## 6. Show ranked hits

```csharp
foreach (var (hit, score) in hits) { /* best first */ }
```

Scores share one scale across entity types, so a command palette can merge customers and invoices into one list.
Details: [Rank results](flows/rank-results.md).

## Where to go next

- Every public type in one place: [API reference](reference.md).

---

<!-- nav -->
- [Documentation home](README.md)
- Next: [Declare search indexes](flows/declare-search-indexes.md)
