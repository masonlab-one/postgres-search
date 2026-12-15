<p align="center"><img src="https://raw.githubusercontent.com/masonlab-one/postgres-search/main/assets/logo.png" alt="MasonLab" width="96"></p>

# MasonLab.PostgresSearch

[![CI](https://github.com/masonlab-one/postgres-search/actions/workflows/ci.yml/badge.svg?branch=main)](https://github.com/masonlab-one/postgres-search/actions/workflows/ci.yml)
[![NuGet](https://img.shields.io/nuget/vpre/MasonLab.PostgresSearch?label=NuGet)](https://www.nuget.org/packages/MasonLab.PostgresSearch)
[![NuGet downloads](https://img.shields.io/nuget/dt/MasonLab.PostgresSearch?label=downloads)](https://www.nuget.org/packages/MasonLab.PostgresSearch)
[![.NET](https://img.shields.io/badge/.NET-10.0%20%7C%2011.0-512BD4)](https://dotnet.microsoft.com/)
[![License: MIT OR Apache-2.0](https://img.shields.io/badge/license-MIT%20OR%20Apache--2.0-blue)](https://github.com/masonlab-one/postgres-search#licence)
[![Docs](https://img.shields.io/badge/docs-docs.masonlab.one-2563EB)](https://docs.masonlab.one/packages/postgres-search/)

Search-box and command-palette search for EF Core on PostgreSQL that works for Urdu and Arabic as well as English. No
search server: trigram and full-text GIN indexes, declared in your EF Core model.

The same Urdu name reaches a database in several spellings. A phone with an Arabic keyboard types `علي` (Arabic yeh),
an Urdu keyboard types `علی`, text pasted from a religious or Arabic source carries diacritics (`مُحَمَّد`), and numbers
come in Urdu digits (`۰۳۰۰`). PostgreSQL treats each as a different word, so a plain `ILIKE`, `pg_trgm` or full-text
search misses them. This package folds them to one form on both sides, in the stored columns and in the search text.

| Typed | Finds |
| --- | --- |
| `علي رضا` | `علی رضا` |
| `كراچى` | `کراچی` |
| `محمد اکرم` | `مُحَمَّد اکرم` |
| `فاطمه` | `فاطمہ` |
| `INV-۰۰۴۲` | `INV-0042` |
| `Sophia Hlae` | `Sophia Hale` (typo) |
| `Jose Alvarez` | `José Álvarez` |

## Install

```bash
dotnet add package MasonLab.PostgresSearch
```

Targets .NET 10 and 11 with the matching `Npgsql.EntityFrameworkCore.PostgreSQL`. Needs PostgreSQL 12 or later, with
the `pg_trgm` and `unaccent` extensions (both ship with PostgreSQL and are available on Azure, AWS RDS, Google Cloud SQL,
Supabase and Neon).

## Use

**1. Declare what is searched**, in the entity's configuration:

```csharp
modelBuilder.Entity<Customer>()
    .HasSearchIndex(x => x.Name, x => x.City, x => x.Email)   // text: words, prefixes, typos
    .HasIdentifierIndex(x => x.AccountNumber);                 // a code: matched by value only
```

**2. Turn it on** next to `UseNpgsql`, in the app and in the design-time factory your migrations use:

```csharp
services.AddDbContext<AppDbContext>(options => options
    .UseNpgsql(connectionString)
    .UsePostgresSearch());
```

**3. Add a migration** (`dotnet ef migrations add AddCustomerSearch`). It enables the extensions and adds, per text
field, a stored folded copy with a trigram index, plus one generated `search_vector` column with a GIN index. The
identifier gets a trigram index on its own column.

**4. Search** the rows the caller may see:

```csharp
var hits = await db.SearchAsync(
    db.Customers.Where(c => c.TenantId == tenantId && !c.Archived),
    new SearchTerms(text, limit: 10),
    c => new CustomerHit(c.Id, c.Name, c.City));

foreach (var (hit, score) in hits) { ... }   // best first
```

Your filter always applies; the search only adds its own `WHERE` and `ORDER BY` to it.

## How a search runs

One SQL statement per call, every predicate served by a GIN index:

- **Text fields** match a substring (`ILIKE`), trigram similarity, or every word of the text with the last one as a
  prefix (`muhammad & kh:*`). Two characters or fewer match a prefix only.
- **Identifiers** match by value: whole, prefix or substring, from three characters. Never by similarity, so
  `INV-000002` never finds `INV-000001`.
- **Ranking:** a whole value beats a prefix, a prefix beats a substring, and Latin accents are ignored when ranking. A
  matching identifier outranks any text match, so scores from several entity types can be merged into one list
  (`SearchMatch.Score` documents the scale).
- **Typos:** only when nothing matches, a second statement looks for words that start like the first word of the text
  and are similar enough (`sopiha` finds `Sophia Hale`).
- **Safe input:** the text is never parsed as a query. `%`, `_` and full-text operators match themselves.

The folding is `ArabicScriptFolding.Fold` in C# and the same mapping as an immutable `translate(...)` in SQL, so both
sides always agree (a test checks every character). It maps Arabic letter forms to their Urdu ones, drops hamza and madda
carriers, diacritics, tatweel and zero-width joiners, and turns Urdu and Arabic-Indic digits into ASCII. Urdu letters
that change meaning (`ھ`, `ں`, `ے`, `ئ`) are kept. Text in other scripts is untouched; the `simple` full-text
configuration does no stemming, so names in any language are matched as written.

## Sizing

The indexes keep a search fast on tables up to roughly a million rows. Adding the columns to an existing table rewrites
it, so run that migration in a quiet window on a large table. Beyond that size, or for relevance tuning across many
fields, a dedicated search engine is the better tool.

## Contributing

Issues and pull requests are welcome. See
[CONTRIBUTING.md](https://github.com/masonlab-one/postgres-search/blob/main/CONTRIBUTING.md); the tests need a PostgreSQL
server.

## Licence

Dual-licensed under [MIT](https://github.com/masonlab-one/postgres-search/blob/main/LICENSE-MIT) or
[Apache-2.0](https://github.com/masonlab-one/postgres-search/blob/main/LICENSE-APACHE), at your option.
