using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;

namespace MasonLab.PostgresSearch;

/// <summary>Turns search on for a <see cref="DbContext"/>.</summary>
public static class PostgresSearchDbContextOptionsBuilderExtensions
{
    /// <summary>
    /// Writes the SQL of the search columns that <c>HasSearchIndex</c> declares. Call it next to <c>UseNpgsql</c>,
    /// in the app and in the design-time factory that migrations use.
    /// </summary>
    /// <param name="optionsBuilder">The context's options.</param>
    /// <returns>The same options builder.</returns>
    public static DbContextOptionsBuilder UsePostgresSearch(this DbContextOptionsBuilder optionsBuilder)
    {
        ArgumentNullException.ThrowIfNull(optionsBuilder);
        var extension = optionsBuilder.Options.FindExtension<PostgresSearchOptionsExtension>() ?? new PostgresSearchOptionsExtension();
        ((IDbContextOptionsBuilderInfrastructure)optionsBuilder).AddOrUpdateExtension(extension);
        return optionsBuilder;
    }

    /// <inheritdoc cref="UsePostgresSearch(DbContextOptionsBuilder)"/>
    /// <typeparam name="TContext">The context type.</typeparam>
    public static DbContextOptionsBuilder<TContext> UsePostgresSearch<TContext>(this DbContextOptionsBuilder<TContext> optionsBuilder)
        where TContext : DbContext =>
        (DbContextOptionsBuilder<TContext>)UsePostgresSearch((DbContextOptionsBuilder)optionsBuilder);
}
