using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;

namespace MasonLab.PostgresSearch.Tests;

public sealed class Person
{
    public Guid Id { get; set; } = Guid.NewGuid();

    public required string Name { get; set; }

    public string? Email { get; set; }

    public bool Archived { get; set; }
}

public sealed class Invoice
{
    public int Id { get; set; }

    public required string Number { get; set; }

    public required string Customer { get; set; }
}

public sealed class Coupon
{
    public Guid Id { get; set; } = Guid.NewGuid();

    public required string Code { get; set; }
}

public sealed class SearchDbContext(DbContextOptions<SearchDbContext> options) : DbContext(options)
{
    public DbSet<Person> People => Set<Person>();

    public DbSet<Invoice> Invoices => Set<Invoice>();

    public DbSet<Coupon> Coupons => Set<Coupon>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<Person>().HasSearchIndex(x => x.Name, x => x.Email);
        // Codes are usually unique: one unique index declared before HasIdentifierIndex, one after.
        modelBuilder.Entity<Invoice>(invoice =>
        {
            invoice.HasIndex(x => x.Number).IsUnique();
            invoice.HasIdentifierIndex(x => x.Number).HasSearchIndex(x => x.Customer);
        });
        modelBuilder.Entity<Coupon>(coupon =>
        {
            coupon.HasIdentifierIndex(x => x.Code);
            coupon.HasIndex(x => x.Code).IsUnique();
        });
    }

    /// <summary>Options for a context; <paramref name="snakeCase"/> uses EFCore.NamingConventions as most apps do.</summary>
    public static DbContextOptions<SearchDbContext> Options(string connectionString, bool snakeCase = true, bool search = true)
    {
        var builder = new DbContextOptionsBuilder<SearchDbContext>().UseNpgsql(connectionString);
        if (snakeCase)
        {
            builder.UseSnakeCaseNamingConvention();
        }

        if (search)
        {
            builder.UsePostgresSearch();
        }

        // Each variant builds its own model.
        builder.ReplaceService<IModelCacheKeyFactory, VariantCacheKey>();
        return builder.Options;
    }

    private sealed class VariantCacheKey : IModelCacheKeyFactory
    {
        public object Create(DbContext context, bool designTime) =>
            (context.GetType(), designTime, string.Join(',', context.GetService<IDbContextOptions>().Extensions.Select(e => e.GetType().Name)));
    }
}
