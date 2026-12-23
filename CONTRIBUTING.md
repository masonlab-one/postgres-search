# Contributing

Thanks for helping. A few rules keep the package small and dependable:

1. **Small and dependency-light.** The package depends only on `Npgsql.EntityFrameworkCore.PostgreSQL`. Open an issue
   before adding a dependency.
2. **Tests first.** Every behaviour change comes with a test in `tests/`, run on every target framework.
3. **Public API.** The public surface is tracked in `src/MasonLab.PostgresSearch/PublicAPI.Shipped.txt` and
   `PublicAPI.Unshipped.txt`. A build fails if you add, change or remove a public member without updating them (run
   `dotnet format analyzers src/MasonLab.PostgresSearch --diagnostics RS0016` to add new entries). Removing or changing a
   shipped entry is a breaking change.
4. **Folding.** A change to `ArabicScriptFolding` changes stored columns: say so in the changelog, since apps must add a
   migration to pick it up.
5. **Changelog.** Add a line under `[Unreleased]` in `CHANGELOG.md`.
6. **Link the issue.** Write `For #16` on its own line in the pull request, not `Fixes #16`: an issue closes when the
   release with its fix is published, not at merge.

No contributor licence agreement is needed: contributions are accepted under the project's MIT OR Apache-2.0 licence.

## Reporting security issues

See [SECURITY.md](https://github.com/masonlab-one/postgres-search/blob/main/SECURITY.md). Please don't open a public issue.

## Build and test

You need the .NET 11 SDK (it builds the .NET 10 target too) and a PostgreSQL 12+ server the tests can create
databases on. Point them at it:

```sh
export POSTGRES_SEARCH_TEST_CONNECTION="Host=localhost;Username=postgres;Password=postgres"
dotnet test
```

Without the variable the database tests are skipped locally; in CI they fail instead.

The build treats warnings as errors, and `dotnet format --verify-no-changes` must be clean.

## Releasing (maintainers)

The full release flow, with the checks each step runs, is in [RELEASING.md](https://github.com/masonlab-one/postgres-search/blob/main/RELEASING.md).

1. Move every line from `PublicAPI.Unshipped.txt` into `PublicAPI.Shipped.txt` (keep the `#nullable enable` header in
   both). Previews before 1.0.0 may keep them unshipped.
2. Rename `[Unreleased]` in `CHANGELOG.md` to the new version and date, and add a fresh `[Unreleased]` section.
3. Merge to `main`, then create a release with a tag `vX.Y.Z` on `main`. The `release` workflow tests and packs,
   then publishes to nuget.org after the `nuget` environment approval.
