# Security policy

## Supported versions

Only the latest released version on nuget.org gets security fixes. Before 1.0.0, that is the latest 0.x release.

## Reporting a vulnerability

Please **don't** open a public issue. Report it privately through GitHub's
[private vulnerability reporting](https://github.com/masonlab-one/postgres-search/security/advisories/new).

Include what you found, how to reproduce it, and which version it affects. We aim to reply within 5 working days and to
agree a disclosure date with you.

## Scope

In scope: the `MasonLab.PostgresSearch` package in this repository.

## Handling search text

Search text is always sent as a query parameter, and is never parsed as SQL or as a full-text query: `%`, `_` and
operators such as `&`, `|` and `!` match themselves. Report any input that changes the shape of the generated SQL as a
vulnerability.
