using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Microsoft.EntityFrameworkCore.Metadata.Conventions;

namespace MasonLab.PostgresSearch;

/// <summary>
/// Names the trigram index of each identifier after the column's default index name plus <c>_trigram</c>. It runs
/// before EF Core numbers duplicate index names, so another index on the same column keeps its usual name.
/// </summary>
internal sealed class IdentifierIndexNameConvention : IModelFinalizingConvention
{
    public void ProcessModelFinalizing(IConventionModelBuilder modelBuilder, IConventionContext<IConventionModelBuilder> context)
    {
        foreach (var entityType in modelBuilder.Metadata.GetEntityTypes())
        {
            foreach (var index in entityType.GetDeclaredIndexes())
            {
                if (index.Name?.StartsWith(SearchModel.IdentifierIndexPrefix, StringComparison.Ordinal) == true)
                {
                    // A naming convention plugin (such as EFCore.NamingConventions) may already have rewritten the name.
                    var name = index.FindAnnotation(RelationalAnnotationNames.Name)?.Value as string
                        ?? index.GetDefaultDatabaseName();
                    if (name is not null && !name.EndsWith(SearchModel.IdentifierIndexSuffix, StringComparison.Ordinal))
                    {
                        index.Builder.HasDatabaseName(name + SearchModel.IdentifierIndexSuffix);
                    }
                }
            }
        }
    }
}
