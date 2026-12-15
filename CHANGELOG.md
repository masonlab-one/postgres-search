# Changelog

All notable changes to this project are recorded here. The format follows
[Keep a Changelog](https://keepachangelog.com/en/1.1.0/), and versions follow
[Semantic Versioning](https://semver.org/spec/v2.0.0.html). From 1.0.0 on, a breaking change to the public API (tracked
in `PublicAPI.*.txt`) needs a new major version. A change to the folding is called out, because it needs a migration.

## [Unreleased]

### Changed
- Every source file holds one type, checked by a new test. No change to the public API.

### Removed
- **Breaking:** .NET 8 is no longer a target, since its support ended on 10 November 2026. The package now targets .NET 10 and 11. The EF Core 8 provider pins are gone; .NET 10 uses `Npgsql.EntityFrameworkCore.PostgreSQL` 10 and .NET 11 uses 11.

## [0.1.1] - 2026-12-14

### Fixed
- `HasIdentifierIndex` on a property that has another index, such as a unique one, no longer turns that index into a
  GIN index, which PostgreSQL refuses for unique indexes (`0A000: access method "gin" does not support unique
  indexes`). The trigram index is now a separate index, whichever is declared first
  ([#5](https://github.com/masonlab-one/postgres-search/issues/5)).

### Changed
- The trigram index of an identifier is named after the column's usual index name plus `_trigram` (for example
  `ix_invoices_number_trigram`), so another index on the column keeps its usual name. **Migration:** an identifier
  that had only the trigram index gets a migration that renames it; nothing is rebuilt.

## [0.1.0] - 2026-12-14

### Added
- `HasSearchIndex` and `HasIdentifierIndex` on an entity's configuration: a stored folded copy of each text field with a
  `pg_trgm` GIN index, one generated `search_vector` with a GIN index, and trigram indexes for codes. Enables `pg_trgm`
  and `unaccent`.
- `UsePostgresSearch()` on the context options, which writes the columns' SQL with the final column names (any naming
  convention).
- `DbContext.SearchAsync(rows, terms, projection)`: one indexed statement over the caller's filtered rows, ranked
  exact, prefix, substring; identifiers by value only; a typo pass when nothing matches.
- `ArabicScriptFolding`: Arabic letter forms to Urdu, hamza/madda carriers, diacritics, tatweel, zero-width joiners and
  Urdu/Arabic-Indic digits folded, the same in C# and SQL.
- `SearchTerms`: trimmed, folded text with escaped `LIKE` patterns and operator-free full-text queries.
- Targets net8.0, net10.0 and net11.0.
- Public API tracking (PublicApiAnalyzers), XML docs on every public member, Source Link, symbol packages (`.snupkg`),
  deterministic CI builds, package README and icon.

[Unreleased]: https://github.com/masonlab-one/postgres-search/compare/v0.1.1...HEAD
[0.1.1]: https://github.com/masonlab-one/postgres-search/compare/v0.1.0...v0.1.1
[0.1.0]: https://github.com/masonlab-one/postgres-search/releases/tag/v0.1.0
