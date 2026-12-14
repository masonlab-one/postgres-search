using System.Linq.Expressions;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using NpgsqlTypes;

namespace MasonLab.PostgresSearch;

/// <summary>Declares which properties of an entity are searched, and creates their indexes.</summary>
public static class SearchIndexBuilderExtensions
{
    /// <summary>
    /// Makes text fields (names, titles, emails) searchable by word, prefix, substring and similarity. Each field gets
    /// a stored folded copy with a <c>pg_trgm</c> GIN index, and the entity one generated <c>tsvector</c> over all of
    /// them with its own GIN index. Call it once per entity, with every text field.
    /// </summary>
    /// <typeparam name="T">The entity type.</typeparam>
    /// <param name="builder">The entity's builder.</param>
    /// <param name="fields">The mapped <see cref="string"/> properties to search, at least one.</param>
    /// <returns>The same builder.</returns>
    public static EntityTypeBuilder<T> HasSearchIndex<T>(this EntityTypeBuilder<T> builder, params Expression<Func<T, string?>>[] fields)
        where T : class
    {
        ArgumentNullException.ThrowIfNull(builder);
        ArgumentNullException.ThrowIfNull(fields);
        if (fields.Length == 0)
        {
            throw new ArgumentException("Name at least one text field.", nameof(fields));
        }

        if (builder.Metadata.FindProperty(SearchModel.VectorProperty) is not null)
        {
            throw new InvalidOperationException(
                $"HasSearchIndex was already called for '{typeof(T).Name}'. Call it once, with every text field.");
        }

        var names = fields.Select(PropertyName).ToArray();
        foreach (var name in names)
        {
            var folded = SearchModel.FoldedProperty(name);
            builder.Property<string?>(folded)
                .HasAnnotation(SearchModel.FoldedFrom, name)
                .ValueGeneratedOnAddOrUpdate();
            builder.HasTrigramIndex(folded);
        }

        builder.Property<NpgsqlTsVector>(SearchModel.VectorProperty)
            .HasAnnotation(SearchModel.VectorFields, string.Join(',', names))
            .ValueGeneratedOnAddOrUpdate();
        builder.HasIndex(SearchModel.VectorProperty).HasMethod("gin");
        return builder;
    }

    /// <summary>
    /// Makes a code (an invoice number, a slug, a reference) searchable by value: whole, prefix or substring from three
    /// characters, never by similarity, so <c>INV-000002</c> never finds <c>INV-000001</c>. The column gets its own
    /// <c>pg_trgm</c> GIN index, named after the column's usual index name plus <c>_trigram</c> and separate from any
    /// other index on it (such as a unique one), and stays out of the full-text vector.
    /// </summary>
    /// <typeparam name="T">The entity type.</typeparam>
    /// <param name="builder">The entity's builder.</param>
    /// <param name="field">The mapped <see cref="string"/> property.</param>
    /// <returns>The same builder.</returns>
    public static EntityTypeBuilder<T> HasIdentifierIndex<T>(this EntityTypeBuilder<T> builder, Expression<Func<T, string?>> field)
        where T : class
    {
        ArgumentNullException.ThrowIfNull(builder);
        ArgumentNullException.ThrowIfNull(field);
        var name = PropertyName(field);
        builder.Property(field).HasAnnotation(SearchModel.Identifier, true);

        // Named, so it is a separate index: an unnamed HasIndex(name) would return (and turn into GIN) any other index
        // the property already has, such as a unique one.
        builder.HasTrigramIndex(name, SearchModel.IdentifierIndex(name));
        return builder;
    }

    private static void HasTrigramIndex<T>(this EntityTypeBuilder<T> builder, string property, string? indexName = null)
        where T : class
    {
        var model = builder.Metadata.Model;
        // unaccent folds Latin accents when hits are ranked; it is not immutable, so it cannot be indexed.
        model.SetAnnotation("Npgsql:PostgresExtension:pg_trgm", ",,");
        model.SetAnnotation("Npgsql:PostgresExtension:unaccent", ",,");
        var index = indexName is null ? builder.HasIndex(property) : builder.HasIndex([property], indexName);
        index.HasMethod("gin").HasOperators("gin_trgm_ops");
    }

    private static string PropertyName<T>(Expression<Func<T, string?>> field) =>
        field.Body is MemberExpression { Member.Name: var name }
            ? name
            : throw new ArgumentException("A search field is a property of the entity, such as x => x.Name.", nameof(field));
}
