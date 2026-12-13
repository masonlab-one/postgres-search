# Changelog

All notable changes to this project are recorded here. The format follows
[Keep a Changelog](https://keepachangelog.com/en/1.1.0/), and versions follow
[Semantic Versioning](https://semver.org/spec/v2.0.0.html). From 1.0.0 on, a breaking change to the public API (tracked
in `PublicAPI.*.txt`) needs a new major version. A change to the folding is called out, because it needs a migration.

## [Unreleased]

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

[Unreleased]: https://github.com/masonlab-one/postgres-search/compare/v0.1.0...HEAD
[0.1.0]: https://github.com/masonlab-one/postgres-search/releases/tag/v0.1.0
