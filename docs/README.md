# MasonLab.PostgresSearch documentation

How the package works, from first install to every flow inside it. New here? Go to
[Getting started](getting-started.md). The project [README](https://github.com/masonlab-one/postgres-search#readme)
has the short pitch and quick reference.

## Reading order

New to the package? Read [Getting started](getting-started.md) first. It walks the whole journey and links each
step to its flow page; every page ends with links to the previous and next page in this order.

| Step | Page | What it covers |
| --- | --- | --- |
| 1 | [Getting started](getting-started.md) | Start here: install to first end-to-end use, one step at a time, with links to each flow. |
| 2 | [Declare search indexes](flows/declare-search-indexes.md) | `HasSearchIndex`, `HasIdentifierIndex` and `UsePostgresSearch`: what they add to the model. |
| 3 | [Migrate the schema](flows/migrate-schema.md) | The columns, indexes and extensions a migration creates, and why. |
| 4 | [Fold Arabic-script text](flows/fold-text.md) | How spelling variants become one form, in C# and in SQL. |
| 5 | [Run a search](flows/run-search.md) | `SearchAsync` from search text to ranked rows, including the typo pass. |
| 6 | [Rank results](flows/rank-results.md) | How scores are computed, and how to merge results from several entity types. |
| 7 | [Architecture](architecture.md) | The types, where they plug into EF Core, and how they depend on each other. |
| 8 | [Release a version](flows/release.md) | How a tag on `main` becomes a package on nuget.org. |

How the package works, from first install to every flow inside it. New here? Go to
[Getting started](getting-started.md). The project [README](https://github.com/masonlab-one/postgres-search#readme)
has the short pitch and quick reference.

- **Text field:** a property searched as words (`Name`, `City`). Declared with `HasSearchIndex`.
- **Identifier:** a code matched by value only (`AccountNumber`, `INV-0042`). Declared with `HasIdentifierIndex`.
- **Folded copy:** a stored generated column holding a text field after [folding](flows/fold-text.md).
- **Search vector:** one stored `tsvector` column over every text field of an entity.
- **Short text:** fewer than three characters after folding (`SearchTerms.IsShort`); it has no inner trigram.
