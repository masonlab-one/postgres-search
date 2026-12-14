using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata;

namespace MasonLab.PostgresSearch;

/// <summary>The annotations and shadow properties <c>HasSearchIndex</c> and <c>HasIdentifierIndex</c> leave on the model.</summary>
internal static class SearchModel
{
    /// <summary>The generated <c>tsvector</c> over the folded text fields; matched and ranked on.</summary>
    public const string VectorProperty = "SearchVector";

    /// <summary>
    /// <c>simple</c> lowercases and splits on word boundaries, with no stemming and no stop words: names come in any
    /// script, and one language's stemmer would mangle the rest.
    /// </summary>
    public const string TextSearchConfiguration = "simple";

    /// <summary>On a folded shadow property: the text field it folds.</summary>
    public const string FoldedFrom = "MasonLab:PostgresSearch:FoldedFrom";

    /// <summary>On the vector: the text fields it covers, comma-separated, in declaration order.</summary>
    public const string VectorFields = "MasonLab:PostgresSearch:Fields";

    /// <summary>On a code-like property matched by value only.</summary>
    public const string Identifier = "MasonLab:PostgresSearch:Identifier";

    /// <summary>The model name of the trigram index on an identifier; the database name is set by the convention.</summary>
    public const string IdentifierIndexPrefix = "MasonLab:PostgresSearch:Identifier:";

    /// <summary>The database name of an identifier's trigram index ends with this.</summary>
    public const string IdentifierIndexSuffix = "_trigram";

    public static string FoldedProperty(string field) => field + "SearchFolded";

    public static string IdentifierIndex(string field) => IdentifierIndexPrefix + field;

    /// <summary>The text fields, the folded columns they are matched on, and the identifiers of an entity type.</summary>
    public static SearchShape Shape(IEntityType entityType)
    {
        var vector = entityType.FindProperty(VectorProperty);
        var fields = vector?.FindAnnotation(VectorFields)?.Value is string names
            ? names.Split(',')
            : [];
        var identifiers = entityType.GetProperties()
            .Where(property => property.FindAnnotation(Identifier)?.Value is true)
            .Select(property => property.Name)
            .ToArray();
        if (fields.Length == 0 && identifiers.Length == 0)
        {
            throw new InvalidOperationException(
                $"'{entityType.DisplayName()}' has no search index. Call HasSearchIndex or HasIdentifierIndex in its configuration.");
        }

        if (vector is not null && vector.GetComputedColumnSql() is null)
        {
            throw new InvalidOperationException(
                $"The search columns of '{entityType.DisplayName()}' have no SQL. Call UsePostgresSearch() on the DbContext options.");
        }

        return new SearchShape(fields, identifiers);
    }
}

/// <summary>What a search over one entity type reads.</summary>
/// <param name="Fields">The text fields; each is matched on its folded shadow column.</param>
/// <param name="Identifiers">Code-like fields matched by value alone.</param>
internal sealed record SearchShape(IReadOnlyList<string> Fields, IReadOnlyList<string> Identifiers);
