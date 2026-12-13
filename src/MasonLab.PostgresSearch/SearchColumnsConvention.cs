using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Microsoft.EntityFrameworkCore.Metadata.Conventions;

namespace MasonLab.PostgresSearch;

/// <summary>
/// Writes the SQL of the folded columns and the vector once every column has its final name, so it works with any
/// naming convention (snake case or the default) and with <c>HasColumnName</c>.
/// </summary>
internal sealed class SearchColumnsConvention : IModelFinalizingConvention
{
    public void ProcessModelFinalizing(IConventionModelBuilder modelBuilder, IConventionContext<IConventionModelBuilder> context)
    {
        foreach (var entityType in modelBuilder.Metadata.GetEntityTypes())
        {
            foreach (var property in entityType.GetDeclaredProperties())
            {
                if (property.FindAnnotation(SearchModel.FoldedFrom)?.Value is string field)
                {
                    var column = Column(entityType, field);
                    property.Builder.HasComputedColumnSql(ArabicScriptFolding.Sql(column));
                    property.Builder.IsStoredComputedColumn(true);
                }
                else if (property.FindAnnotation(SearchModel.VectorFields)?.Value is string fields)
                {
                    var text = string.Join(
                        " || ' ' || ",
                        fields.Split(',').Select(name => $"coalesce({Column(entityType, name)}, '')"));
                    property.Builder.HasComputedColumnSql(
                        $"to_tsvector('{SearchModel.TextSearchConfiguration}', {ArabicScriptFolding.Sql(text)})");
                    property.Builder.IsStoredComputedColumn(true);
                }
            }
        }
    }

    private static string Column(IConventionEntityType entityType, string property)
    {
        var name = (entityType.FindProperty(property)
                ?? throw new InvalidOperationException($"'{entityType.DisplayName()}' has no property '{property}' to search."))
            .GetColumnName();
        return "\"" + name.Replace("\"", "\"\"", StringComparison.Ordinal) + "\"";
    }
}
