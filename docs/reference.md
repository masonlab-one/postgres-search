# API reference

_Step 7 of 8 in the [reading order](README.md#reading-order)._

Every public type in the package and the behaviour you can rely on. For how each piece works step by step, follow the
links to the flow pages.

## Calls you make

| Call | On | What it does |
| --- | --- | --- |
| `HasSearchIndex(x => x.A, x => x.B, ...)` | `EntityTypeBuilder<T>` | Makes text fields searchable: folded copies with trigram indexes and one full-text search vector. Once per entity. See [Declare search indexes](flows/declare-search-indexes.md). |
| `HasIdentifierIndex(x => x.Code)` | `EntityTypeBuilder<T>` | Makes a code (invoice number, account number) findable by value. |
| `UsePostgresSearch()` | `DbContextOptionsBuilder` | Turns the package on. Call it wherever you call `UseNpgsql`, including the design-time factory. |
| `SearchAsync(rows, terms, projection, [cancellationToken])` | `DbContext` | Searches the rows you pass and returns the best matches first. See [Run a search](flows/run-search.md). |

## Types you use

| Type | What it is |
| --- | --- |
| `SearchTerms` | The search text and the limit. `new SearchTerms(text, limit)`; `Text`, `Folded`, `Limit`, `IsEmpty`, `IsShort` (under `TrigramLength`, 3 characters). |
| `SearchMatch<T>` | One hit: `Row` (your projection) and `Score`. See [Rank results](flows/rank-results.md) for the scale. |
| `ArabicScriptFolding` | `Fold(text)` folds text in .NET; `Sql(expression)` gives the same folding as SQL. See [Fold Arabic-script text](flows/fold-text.md). |

## Requirements

- .NET 10 or .NET 11, with `Npgsql.EntityFrameworkCore.PostgreSQL` 10 or 11 to match.
- PostgreSQL 12 or later with the `pg_trgm` and `unaccent` extensions. The migration enables them; the role running it
  needs the right to create extensions.

## Behaviour you can rely on

- **The database does the work.** No search server and no extra process. Every predicate is served by a GIN index.
- **Fold on both sides.** Stored columns are folded in SQL and the search text in .NET, from one mapping table, so the
  two always agree.
- **Your filter first.** `SearchAsync` takes an `IQueryable<T>` you have already filtered (tenant, archived, access)
  and only adds its own `WHERE` and `ORDER BY`.
- **Input is never parsed as a query.** `%`, `_`, `\` and full-text operators match themselves.
- **Codes are not words.** Identifiers match by value only, never by similarity, so one invoice number never finds
  its neighbour.
- **One round trip, sometimes two.** A search is one SQL statement; a second one runs only when nothing matched and
  the text is long enough to look for typos.

---

<!-- nav -->
- Previous: [Rank results](flows/rank-results.md)
- [Documentation home](README.md)
- Next: [Troubleshooting and FAQ](troubleshooting.md)
