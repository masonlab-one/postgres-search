using System.Linq.Expressions;
using System.Reflection;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata;
using NpgsqlTypes;

namespace MasonLab.PostgresSearch;

/// <summary>Runs a search over rows of an entity whose configuration calls <c>HasSearchIndex</c> or <c>HasIdentifierIndex</c>.</summary>
public static class PostgresSearchExtensions
{
    private const string Configuration = SearchModel.TextSearchConfiguration;

    // "sopiha" is 0.43 word-similar to "Sophia Hale": a misspelt word, not noise.
    private const double TypoSimilarity = 0.35;

    private const double IdentifierTier = 10.0;

    private static readonly MethodInfo Max = typeof(Math).GetMethod(nameof(Math.Max), [typeof(double), typeof(double)])!;

    /// <summary>
    /// Finds the rows that match <paramref name="terms"/>, best first, in one statement whose every predicate a GIN
    /// index serves. Text fields match by word, prefix, substring and similarity; identifiers by value alone. Only when
    /// nothing matches does a second statement look for a misspelt first word.
    /// </summary>
    /// <typeparam name="T">The searched entity.</typeparam>
    /// <typeparam name="TResult">What a hit shows; keep it small, it is selected in the same statement.</typeparam>
    /// <param name="context">The context <paramref name="rows"/> comes from.</param>
    /// <param name="rows">The rows the caller may see, already filtered (tenant, status, permissions).</param>
    /// <param name="terms">The search text and limit.</param>
    /// <param name="projection">The hit's shape, translated to SQL.</param>
    /// <param name="cancellationToken">Cancels the query.</param>
    /// <returns>At most <see cref="SearchTerms.Limit"/> matches, highest score first; ties by primary key.</returns>
    public static async Task<IReadOnlyList<SearchMatch<TResult>>> SearchAsync<T, TResult>(
        this DbContext context,
        IQueryable<T> rows,
        SearchTerms terms,
        Expression<Func<T, TResult>> projection,
        CancellationToken cancellationToken = default)
        where T : class
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(rows);
        ArgumentNullException.ThrowIfNull(terms);
        ArgumentNullException.ThrowIfNull(projection);

        var entityType = context.Model.FindEntityType(typeof(T))
            ?? throw new InvalidOperationException($"'{typeof(T).Name}' is not an entity type of {context.GetType().Name}.");
        var shape = SearchModel.Shape(entityType);

        // Two characters of a code start most codes of their kind and name none: identifiers are searched from three
        // characters, and an entity of identifiers alone is not searched below that.
        if (terms.IsEmpty || (terms.IsShort && shape.Fields.Count == 0))
        {
            return [];
        }

        var query = new SearchQuery<T, TResult>(entityType, shape, terms, projection);
        var matches = await query.Run(rows, query.Filter).ToListAsync(cancellationToken).ConfigureAwait(false);
        // The typo pass reads text fields only (an identifier near another one is a different record), among the rows
        // whose words start like the text's first word, which the vector's index finds.
        return matches.Count > 0 || query.Typo is null
            ? matches
            : await query.Run(rows, query.Typo).ToListAsync(cancellationToken).ConfigureAwait(false);
    }

    private sealed class SearchQuery<T, TResult>
        where T : class
    {
        private readonly IEntityType _entityType;
        private readonly ParameterExpression _entity = Expression.Parameter(typeof(T), "e");
        private readonly Expression _score;
        private readonly Expression _match;

        public SearchQuery(IEntityType entityType, SearchShape shape, SearchTerms terms, Expression<Func<T, TResult>> projection)
        {
            _entityType = entityType;
            var fields = shape.Fields.Select(field => Property<string>(SearchModel.FoldedProperty(field))).ToList();
            var identifiers = terms.IsShort ? [] : shape.Identifiers.Select(Property<string>).ToList();
            var vector = Property<NpgsqlTsVector>(SearchModel.VectorProperty);

            // Two characters have no inner trigram, so a short text is a prefix of a value or of a word; longer text also
            // matches anywhere in a value and by similarity. Every predicate is served by a GIN index.
            Expression<Func<string?, bool>> fieldMatches = terms.IsShort
                ? f => EF.Functions.ILike(f!, terms.Prefix, SearchTerms.Escape)
                : f => EF.Functions.ILike(f!, terms.Contains, SearchTerms.Escape)
                    || EF.Functions.TrigramsAreSimilar(f!, terms.Folded)
                    || EF.Functions.TrigramsAreWordSimilar(terms.Folded, f!);
            Expression<Func<string?, bool>> identifierMatches = f => EF.Functions.ILike(f!, terms.Contains, SearchTerms.Escape);
            Expression<Func<NpgsqlTsVector, bool>> vectorMatches = v => v.Matches(EF.Functions.ToTsQuery(Configuration, terms.WordsQuery!));
            // Latin accents fold in the similarity only. A short text has no trigram to compare, and a common two-letter
            // prefix has tens of thousands of candidates to rank, so it ranks by value alone.
            Expression<Func<string?, double>> fieldScore = terms.IsShort
                ? f => (EF.Functions.ILike(f ?? string.Empty, terms.Exact, SearchTerms.Escape) ? 2.0 : 0.0)
                    + (EF.Functions.ILike(f ?? string.Empty, terms.Prefix, SearchTerms.Escape) ? 1.0 : 0.0)
                : f => (EF.Functions.ILike(f ?? string.Empty, terms.Exact, SearchTerms.Escape) ? 2.0 : 0.0)
                    + (EF.Functions.ILike(f ?? string.Empty, terms.Prefix, SearchTerms.Escape) ? 1.0 : 0.0)
                    + EF.Functions.TrigramsWordSimilarity(EF.Functions.Unaccent(terms.Folded), EF.Functions.Unaccent(f ?? string.Empty));
            // A code the text names outranks any text match: a text field scores under 5, an identifier's substring 10,
            // its prefix 20 and the whole value 30.
            Expression<Func<string?, double>> identifierScore = f =>
                (EF.Functions.ILike(f ?? string.Empty, terms.Contains, SearchTerms.Escape) ? IdentifierTier : 0.0)
                + (EF.Functions.ILike(f ?? string.Empty, terms.Prefix, SearchTerms.Escape) ? IdentifierTier : 0.0)
                + (EF.Functions.ILike(f ?? string.Empty, terms.Exact, SearchTerms.Escape) ? IdentifierTier : 0.0);
            Expression<Func<NpgsqlTsVector, double>> vectorScore = v => v.Rank(EF.Functions.ToTsQuery(Configuration, terms.WordsQuery!));
            Expression<Func<NpgsqlTsVector, string?, bool>> typo = (v, f) =>
                v.Matches(EF.Functions.ToTsQuery(Configuration, terms.TypoQuery!))
                && EF.Functions.TrigramsWordSimilarity(EF.Functions.Unaccent(terms.Folded), EF.Functions.Unaccent(f ?? string.Empty)) >= TypoSimilarity;

            // The vector covers the text fields; identifiers match by value alone.
            var words = terms.WordsQuery is not null && fields.Count > 0;
            Filter = fields.Select(field => Apply(fieldMatches, field))
                .Concat(identifiers.Select(field => Apply(identifierMatches, field)))
                .Concat(words ? [Apply(vectorMatches, vector)] : [])
                .Aggregate(Expression.OrElse);
            var best = fields.Select(field => Apply(fieldScore, field))
                .Concat(identifiers.Select(field => Apply(identifierScore, field)))
                .Aggregate((left, right) => Expression.Call(Max, left, right));
            _score = words ? Expression.Add(best, Apply(vectorScore, vector)) : best;
            Typo = fields.Count == 0 || terms.TypoQuery is null
                ? null
                : fields.Select(field => Apply(typo, vector, field)).Aggregate(Expression.OrElse);

            var constructor = typeof(SearchMatch<TResult>).GetConstructor([typeof(TResult), typeof(double)])!;
            _match = Expression.New(constructor, Apply(projection, _entity), _score);
            Limit = terms.Limit;
        }

        public Expression Filter { get; }

        public Expression? Typo { get; }

        private int Limit { get; }

        public IQueryable<SearchMatch<TResult>> Run(IQueryable<T> rows, Expression where)
        {
            var ordered = rows
                .Where(Expression.Lambda<Func<T, bool>>(where, _entity))
                .OrderByDescending(Expression.Lambda<Func<T, double>>(_score, _entity));
            foreach (var key in _entityType.FindPrimaryKey()?.Properties ?? [])
            {
                ordered = ThenBy(ordered, key);
            }

            return ordered.Take(Limit).Select(Expression.Lambda<Func<T, SearchMatch<TResult>>>(_match, _entity));
        }

        private IOrderedQueryable<T> ThenBy(IOrderedQueryable<T> ordered, IProperty key)
        {
            var body = Expression.Call(typeof(EF), nameof(EF.Property), [key.ClrType], _entity, Expression.Constant(key.Name));
            var lambda = Expression.Lambda(body, _entity);
            var thenBy = typeof(Queryable).GetMethods()
                .Single(m => m.Name == nameof(Queryable.ThenBy) && m.GetParameters().Length == 2)
                .MakeGenericMethod(typeof(T), key.ClrType);
            return (IOrderedQueryable<T>)thenBy.Invoke(null, [ordered, lambda])!;
        }

        private MethodCallExpression Property<TProperty>(string name) =>
            Expression.Call(typeof(EF), nameof(EF.Property), [typeof(TProperty)], _entity, Expression.Constant(name));

        // A lambda's body with its parameters replaced, so per-field templates compose into one statement.
        private static Expression Apply(LambdaExpression template, params Expression[] arguments) =>
            template.Parameters
                .Select((parameter, i) => (parameter, argument: arguments[i]))
                .Aggregate(template.Body, (body, pair) => new Substitution(pair.parameter, pair.argument).Visit(body));
    }

    private sealed class Substitution(ParameterExpression parameter, Expression replacement) : ExpressionVisitor
    {
        protected override Expression VisitParameter(ParameterExpression node) => node == parameter ? replacement : node;
    }
}
