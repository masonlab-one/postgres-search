# Architecture

_Step 7 of 8 in the [reading order](README.md#reading-order)._

The package is a single project with no folders. It adds to EF Core in two places: model building (what columns and
indexes exist) and querying (one LINQ expression per search, translated by Npgsql).

```mermaid
flowchart TB
    subgraph Model["Model building (once per DbContext type)"]
        HS["HasSearchIndex / HasIdentifierIndex<br/>(SearchIndexBuilderExtensions)"]
        UPS["UsePostgresSearch()<br/>(options extension)"]
        PL["SearchConventionSetPlugin"]
        IC["IdentifierIndexNameConvention"]
        SC["SearchColumnsConvention"]
        HS -->|"shadow properties, annotations,<br/>GIN indexes, extensions"| M[(EF Core model)]
        UPS --> PL
        PL --> IC
        PL --> SC
        IC -->|"index names end in _trigram"| M
        SC -->|"computed column SQL"| M
    end

    subgraph Query["Search (per call)"]
        ST["SearchTerms<br/>(fold, escape, build tsquery)"]
        SA["SearchAsync"]
        SM["SearchModel.Shape"]
        SQ["SearchQuery: filter, score,<br/>typo filter"]
        ST --> SA
        SA --> SM
        SM -->|reads| M
        SA --> SQ
        SQ -->|"one SQL statement<br/>(two when nothing matched)"| PG[(PostgreSQL)]
    end

    F["ArabicScriptFolding<br/>Fold (C#) and Sql (translate)"]
    ST --> F
    SC --> F
```

## Types

| Type | Visibility | Role |
| --- | --- | --- |
| `SearchIndexBuilderExtensions` | public | `HasSearchIndex` and `HasIdentifierIndex` on an entity builder. |
| `PostgresSearchDbContextOptionsBuilderExtensions` | public | `UsePostgresSearch()` on the DbContext options. |
| `PostgresSearchExtensions` | public | `SearchAsync` on `DbContext`. |
| `SearchTerms` | public | The search text, folded and escaped, with the limit. |
| `SearchMatch<T>` | public | One hit: your projected row and its score. |
| `ArabicScriptFolding` | public | `Fold(text)` in C# and `Sql(expression)` for the same mapping in SQL. |
| `PostgresSearchOptionsExtension` | internal | Registers the convention plugin with EF Core's internal services. |
| `SearchConventionSetPlugin` | internal | Adds the two conventions to the model-finalizing set. |
| `IdentifierIndexNameConvention` | internal | Gives identifier trigram indexes a database name ending in `_trigram`. |
| `SearchColumnsConvention` | internal | Writes the computed-column SQL for folded copies and the search vector. |
| `SearchModel` | internal | Annotation names, shadow property names, and `Shape` (which fields an entity searches). |

## Design rules

- **The database does the work.** No search server and no extra process. Every predicate is served by a GIN index.
- **Fold on both sides.** Stored columns are folded by SQL; search text is folded in C#. Both use one mapping table, and
  a test checks every character, so they cannot drift.
- **Your filter first.** `SearchAsync` takes an `IQueryable<T>` you have already filtered (tenant, archived, access)
  and only adds its own `WHERE` and `ORDER BY`.
- **Never parse input as a query.** `%`, `_`, `\` and full-text operators are escaped or split away, so they match
  themselves.
- **Codes are not words.** Identifiers match by value only, never by similarity, so one invoice number never finds
  its neighbour.

---

<!-- nav -->
- Previous: [Rank results](flows/rank-results.md)
- [Documentation home](README.md)
- Next: [Release a version](flows/release.md)
