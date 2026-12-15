using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Metadata.Conventions;
using Microsoft.EntityFrameworkCore.Metadata.Conventions.Infrastructure;
using Microsoft.Extensions.DependencyInjection;

namespace MasonLab.PostgresSearch;

internal sealed class SearchConventionSetPlugin : IConventionSetPlugin
{
    public ConventionSet ModifyConventions(ConventionSet conventionSet)
    {
        // Before EF Core's own finalizing conventions, which number duplicate index names.
        conventionSet.ModelFinalizingConventions.Insert(0, new IdentifierIndexNameConvention());
        conventionSet.ModelFinalizingConventions.Add(new SearchColumnsConvention());
        return conventionSet;
    }
}
