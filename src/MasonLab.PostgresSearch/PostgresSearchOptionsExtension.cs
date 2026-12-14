using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Metadata.Conventions;
using Microsoft.EntityFrameworkCore.Metadata.Conventions.Infrastructure;
using Microsoft.Extensions.DependencyInjection;

namespace MasonLab.PostgresSearch;

/// <summary>Adds <see cref="SearchColumnsConvention"/> to the context's conventions.</summary>
internal sealed class PostgresSearchOptionsExtension : IDbContextOptionsExtension
{
    private DbContextOptionsExtensionInfo? _info;

    public DbContextOptionsExtensionInfo Info => _info ??= new ExtensionInfo(this);

    public void ApplyServices(IServiceCollection services) =>
        new EntityFrameworkServicesBuilder(services).TryAdd<IConventionSetPlugin, SearchConventionSetPlugin>();

    public void Validate(IDbContextOptions options)
    {
        // Nothing to validate: the convention only reads the model.
    }

    private sealed class ExtensionInfo(IDbContextOptionsExtension extension) : DbContextOptionsExtensionInfo(extension)
    {
        public override bool IsDatabaseProvider => false;

        public override string LogFragment => "using PostgresSearch ";

        public override int GetServiceProviderHashCode() => 0;

        public override bool ShouldUseSameServiceProvider(DbContextOptionsExtensionInfo other) => other is ExtensionInfo;

        public override void PopulateDebugInfo(IDictionary<string, string> debugInfo) =>
            debugInfo["MasonLab:PostgresSearch"] = "1";
    }
}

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
