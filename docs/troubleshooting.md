# Troubleshooting and FAQ

_Step 8 of 8 in the [reading order](README.md#reading-order)._

Answers to the problems people hit first. Each links to the page with the full detail.

## "The search columns of 'X' have no SQL. Call UsePostgresSearch()"

`UsePostgresSearch()` is missing from the options of the DbContext that ran the query or built the migration. Add it
next to every `UseNpgsql` call, including your `IDesignTimeDbContextFactory`. If a migration was generated without it,
add the call and generate the migration again. See [Declare search indexes](flows/declare-search-indexes.md#failure-modes).

## "'X' has no search index"

The entity passed to `SearchAsync` has neither `HasSearchIndex` nor `HasIdentifierIndex`. Declare at least one in its
configuration and add a migration.

## "HasSearchIndex was already called for 'X'"

Each entity gets one `HasSearchIndex` call with every text field in it. Combine the calls.

## The migration fails with "permission denied to create extension"

The database role running migrations cannot create `pg_trgm` or `unaccent`. Ask for the right, or have an
administrator run `CREATE EXTENSION IF NOT EXISTS pg_trgm; CREATE EXTENSION IF NOT EXISTS unaccent;` once. All the
large managed services allow both. See [Migrate the schema](flows/migrate-schema.md#things-to-plan-for).

## A search returns nothing for one or two characters

By design. Text of two characters or fewer only matches the start of a text field, and identifiers need three
characters. See [Run a search](flows/run-search.md#the-filter).

## A row I can see is not found

- Check your own filter: `SearchAsync` only searches the rows you pass in.
- Check the field is in the `HasSearchIndex` list and the migration that adds it has run.
- Typo matching only runs when nothing else matched, and only on the first word.

## Can I search several entity types at once?

Run one `SearchAsync` per type and merge the lists by `Score`; the scores use one scale on purpose. See
[Rank results](flows/rank-results.md#merging-several-entity-types).

## Will it work for my table size?

Up to roughly a million rows per table it stays fast. Adding the columns rewrites the table, so run that migration in a
quiet window on a large table.

---

<!-- nav -->
- Previous: [API reference](reference.md)
- [Documentation home](README.md)
