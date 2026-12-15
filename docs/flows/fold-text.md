# Fold Arabic-script text

_Step 4 of 8 in the [reading order](../README.md#reading-order)._

The same Urdu or Arabic word arrives in several spellings depending on the keyboard, the source and the digits used.
Folding maps them to one form, so they match.

## Example

Folding in your own code, so a value you compare or store agrees with what the search does.

```csharp
using MasonLab.PostgresSearch;

// .NET: the same form the stored columns and the search text use.
Console.WriteLine(ArabicScriptFolding.Fold("علي"));          // علی
Console.WriteLine(ArabicScriptFolding.Fold("مُحَمَّد"));      // محمد
Console.WriteLine(ArabicScriptFolding.Fold("كراچى"));        // کراچی
Console.WriteLine(ArabicScriptFolding.Fold("فاطمه"));        // فاطمہ
Console.WriteLine(ArabicScriptFolding.Fold("INV-۰۰۴۲"));     // INV-0042
Console.WriteLine(ArabicScriptFolding.Fold("علی") == ArabicScriptFolding.Fold("علي")); // True

// SQL: wrap any expression, for example in a raw query or your own generated column.
string sql = ArabicScriptFolding.Sql("\"Name\"");
Console.WriteLine(sql.Length > 0 && sql.StartsWith("translate(", StringComparison.Ordinal)); // True

// What the search did with the text the user typed:
var terms = new SearchTerms("  علي رضا ", limit: 10);
Console.WriteLine($"'{terms.Folded}' short: {terms.IsShort}"); // 'علی رضا' short: False
```

A generated column of your own that must match the search, in a migration:

```csharp
// fragment: inside OnModelCreating
modelBuilder.Entity<Customer>()
    .Property<string>("FoldedCity")
    .HasComputedColumnSql(ArabicScriptFolding.Sql("coalesce(\"City\", '')"), stored: true);
```

## Where folding happens

```mermaid
flowchart LR
    subgraph Write["On write (PostgreSQL)"]
        R["Row inserted or updated"] --> G["Generated columns:<br/>translate(column, from, to)"]
    end
    subgraph Read["On search (C#)"]
        T["Search text"] --> FT["ArabicScriptFolding.Fold(text)"]
    end
    G --> X{"Compare in SQL"}
    FT --> X
```

Both sides use one mapping. `Fold` uses it in C#; `Sql` turns the same `From` and `To` strings into a
`translate(expr, U&'...', '...')` literal. A test compares the two for every character, so they always agree.

## The mapping

| Input | Becomes | Why |
| --- | --- | --- |
| Arabic yeh `ي`, alef maksura `ى` | Urdu yeh `ی` | Arabic keyboards type a different yeh. |
| Arabic kaf `ك` | keheh `ک` | Same, for kaf. |
| Arabic heh `ه`, heh with yeh above `ۀ`, heh goal with hamza `ۂ` | heh goal `ہ` | Urdu writes heh goal. |
| teh marbuta `ة` | Urdu teh marbuta goal `ۃ` | Same letter, Urdu form. |
| alef with madda `آ`, hamza above `أ`, hamza below `إ`, wasla `ٱ` | alef `ا` | Carriers vary by source. |
| waw with hamza `ؤ` | waw `و` | Same. |
| Urdu digits `۰-۹`, Arabic-Indic digits `٠-٩` | ASCII `0-9` | Phone numbers and invoice codes. |
| Harakat and other combining marks (U+064B to U+065F), superscript alef, tatweel | removed | Diacritics and stretching. |
| Zero-width joiners and direction marks (U+200C to U+200F) | removed | Left inside words by keyboards and copied text. |

Kept as they are, because they change meaning: `ھ`, `ں`, `ے`, `ئ`. Text in other scripts is untouched.

## Fold in .NET code

```mermaid
flowchart TD
    A([Fold text]) --> B{"Any mapped or removed<br/>character?"}
    B -->|no| C(["return the same string<br/>(no allocation)"])
    B -->|yes| D["Copy up to the first match"]
    D --> E{"For each remaining character"}
    E -->|mapped| F["append target"]
    E -->|removed| G["skip"]
    E -->|other| H["append as is"]
    F --> E
    G --> E
    H --> E
    E -->|done| I([return folded string])
```

## Fold in SQL code

`ArabicScriptFolding.Sql(expression)` returns `translate(expression, U&'<from>', '<to>')`. Characters in `from` beyond
the length of `to` are deleted by `translate`, which is how removal works. The `U&'\064A...'` form keeps invisible marks
readable in migrations and needs `standard_conforming_strings` (on by default).

You can call `Sql` yourself for your own computed columns or raw SQL that must agree with the search.

---

<!-- nav -->
- Previous: [Migrate the schema](migrate-schema.md)
- [Documentation home](../README.md)
- Next: [Run a search](run-search.md)
