# Run a search

_Step 5 of 8 in the [reading order](../README.md#reading-order)._

What `SearchAsync(rows, terms, projection)` does, from the text the user typed to a ranked list.

## Flow

```mermaid
sequenceDiagram
    autonumber
    participant App as Your code
    participant ST as SearchTerms
    participant SA as SearchAsync
    participant SM as Search model
    participant SQ as Query builder
    participant PG as PostgreSQL

    App->>ST: new SearchTerms(text, limit)
    ST->>ST: trim, fold, escape %, _ and \
    ST->>ST: build words query (last word as prefix) and typo prefix
    App->>SA: SearchAsync(filtered rows, terms, projection)
    SA->>SM: fields of the entity type
    SM-->>SA: text fields and identifiers (or throws if none)
    alt empty text, or short text with identifiers only
        SA-->>App: empty list
    end
    SA->>SQ: build filter, score and typo expressions
    SQ->>PG: SELECT ... WHERE your filter AND search filter<br/>ORDER BY score DESC, primary key LIMIT n
    PG-->>SA: matches
    alt no matches and a typo query exists
        SQ->>PG: same, with the typo filter
        PG-->>SA: matches
    end
    SA-->>App: SearchMatch(row, score) best first
```

## Preparing the terms

`new SearchTerms(text, limit)` (limit at least 1):

1. Trims the text and [folds](fold-text.md) it.
2. Escapes `\`, `%` and `_`, then builds three `ILIKE` patterns: `Exact`, `Prefix` (`text%`) and `Contains`
   (`%text%`).
3. Splits the folded text into words: letters, digits and their combining marks; anything else separates words. The
   words query joins them with `&` and makes the last one a prefix: `muhammad & kh:*`. No words, no query. Because the
   text is split into words, full-text operators in it are never parsed.
4. Builds the typo query from the first word, if it has three or more characters: its first two letters (words under
   six characters) or first three, as a prefix: `so:*`.

## The filter

```mermaid
flowchart TD
    S{"Short text?<br/>(under 3 characters)"}
    S -->|yes| SF["each folded field ILIKE 'text%'"]
    S -->|no| LF["each folded field:<br/>ILIKE '%text%'<br/>OR similar (%)<br/>OR word-similar (<%)"]
    S -->|no| ID["each identifier ILIKE '%text%'"]
    W{"Words query and<br/>text fields?"} -->|yes| V["SearchVector @@ to_tsquery('simple', words)"]
    SF --> OR(("OR"))
    LF --> OR
    ID --> OR
    V --> OR
    OR --> Q["AND-ed with your own Where"]
```

- Short text matches the start of a value only, because two characters have no inner trigram to look up. Identifiers
  are skipped for short text: two characters start most codes of a kind and name none.
- Every predicate is served by a GIN index: trigram indexes for `ILIKE` and similarity, the vector index for `@@`.

## The typo pass

Runs only when the first statement returned nothing and the text has a word of three or more characters. It looks at
text fields only (an identifier close to another is a different record):

- the search vector matches the typo prefix (`so:*`), which the vector's index finds quickly, **and**
- the word similarity between the unaccented text and the unaccented field is at least 0.35.

So `sopiha` finds `Sophia Hale` (similarity 0.43), but a random word does not.

## Ordering and limit

Rows are ordered by [score](rank-results.md) descending, then by every primary key column, so equal scores come back
in a stable order. `Take(limit)` applies in SQL. Your projection runs in SQL too, so only the columns you select are
read.

## Failure modes

| Exception | Cause |
| --- | --- |
| `'X' is not an entity type of Y` | The queried type is not in this DbContext's model. |
| `'X' has no search index` | Neither `HasSearchIndex` nor `HasIdentifierIndex` was called for it. |
| `The search columns of 'X' have no SQL` | `UsePostgresSearch()` is missing from the options. |
| `ArgumentOutOfRangeException` | `limit` is less than 1. |

---

<!-- nav -->
- Previous: [Fold Arabic-script text](fold-text.md)
- [Documentation home](../README.md)
- Next: [Rank results](rank-results.md)
