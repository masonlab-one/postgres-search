using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Metadata;

namespace MasonLab.PostgresSearch.Tests;

/// <summary>The columns and indexes the configuration declares, without a database.</summary>
public class ModelTests
{
    private const string NoServer = "Host=model-only";

    [Fact]
    public void Each_text_field_gets_a_stored_folded_column_with_a_trigram_index()
    {
        var person = Entity<Person>(snakeCase: true);
        var folded = person.FindProperty("NameSearchFolded")!;

        Assert.Equal("name_search_folded", folded.GetColumnName());
        Assert.Equal(ArabicScriptFolding.Sql("\"name\""), folded.GetComputedColumnSql());
        Assert.True(folded.GetIsStored());
        var index = person.GetIndexes().Single(i => i.Properties.Single() == folded);
        Assert.Equal("gin", index.FindAnnotation("Npgsql:IndexMethod")?.Value);
        Assert.Equal(["gin_trgm_ops"], (string[])index.FindAnnotation("Npgsql:IndexOperators")!.Value!);
    }

    [Fact]
    public void The_vector_covers_every_folded_text_field_and_has_a_gin_index()
    {
        var person = Entity<Person>(snakeCase: true);
        var vector = person.FindProperty("SearchVector")!;

        Assert.Equal(
            $"to_tsvector('simple', {ArabicScriptFolding.Sql("coalesce(\"name\", '') || ' ' || coalesce(\"email\", '')")})",
            vector.GetComputedColumnSql());
        Assert.Contains(person.GetIndexes(), i => i.Properties.Single() == vector && (string?)i.FindAnnotation("Npgsql:IndexMethod")?.Value == "gin");
    }

    [Fact]
    public void The_sql_uses_the_final_column_names_whatever_the_naming_convention()
    {
        var person = Entity<Person>(snakeCase: false);

        Assert.Equal(ArabicScriptFolding.Sql("\"Name\""), person.FindProperty("NameSearchFolded")!.GetComputedColumnSql());
    }

    [Fact]
    public void An_identifier_gets_a_trigram_index_and_stays_out_of_the_vector()
    {
        var invoice = Entity<Invoice>(snakeCase: true);
        var number = invoice.FindProperty(nameof(Invoice.Number))!;

        Assert.Contains(invoice.GetIndexes(), i => i.Properties.Single() == number);
        Assert.Null(invoice.FindProperty("NumberSearchFolded"));
        Assert.DoesNotContain("number", invoice.FindProperty("SearchVector")!.GetComputedColumnSql(), StringComparison.Ordinal);
        Assert.Null(Entity<Coupon>(snakeCase: true).FindProperty("SearchVector"));
    }

    [Theory]
    [InlineData(true, "ix_invoices_number", "ix_coupons_code")]
    [InlineData(false, "IX_Invoices_Number", "IX_Coupons_Code")]
    public void An_identifier_with_a_unique_index_keeps_it_and_gets_a_separate_trigram_index(
        bool snakeCase, string invoiceIndex, string couponIndex)
    {
        // The test model declares the unique index before HasIdentifierIndex on Invoice and after it on Coupon.
        AssertSeparate(Entity<Invoice>(snakeCase), nameof(Invoice.Number), invoiceIndex);
        AssertSeparate(Entity<Coupon>(snakeCase), nameof(Coupon.Code), couponIndex);

        static void AssertSeparate(IEntityType entityType, string property, string name)
        {
            var indexes = entityType.GetIndexes().Where(i => i.Properties.Single().Name == property).ToList();
            Assert.Equal(2, indexes.Count);

            var unique = Assert.Single(indexes, i => i.IsUnique);
            Assert.Equal(name, unique.GetDatabaseName());
            Assert.Null(unique.FindAnnotation("Npgsql:IndexMethod"));

            var trigram = Assert.Single(indexes, i => !i.IsUnique);
            Assert.Equal(name + "_trigram", trigram.GetDatabaseName());
            Assert.Equal("gin", trigram.FindAnnotation("Npgsql:IndexMethod")?.Value);
            Assert.Equal(["gin_trgm_ops"], (string[])trigram.FindAnnotation("Npgsql:IndexOperators")!.Value!);
        }
    }

    [Fact]
    public void The_pg_trgm_and_unaccent_extensions_are_enabled()
    {
        using var context = new SearchDbContext(SearchDbContext.Options(NoServer));
        var extensions = context.GetService<IDesignTimeModel>().Model.GetAnnotations().Select(a => a.Name).ToList();

        Assert.Contains("Npgsql:PostgresExtension:pg_trgm", extensions);
        Assert.Contains("Npgsql:PostgresExtension:unaccent", extensions);
    }

    [Fact]
    public void Calling_HasSearchIndex_twice_is_refused()
    {
        var builder = new ModelBuilder();
        builder.Entity<Person>().HasSearchIndex(x => x.Name);

        Assert.Throws<InvalidOperationException>(() => builder.Entity<Person>().HasSearchIndex(x => x.Email));
    }

    [Fact]
    public void A_field_must_be_a_property()
    {
        var builder = new ModelBuilder();

        Assert.Throws<ArgumentException>(() => builder.Entity<Person>().HasSearchIndex(x => x.Name.ToUpperInvariant()));
    }

    [Fact]
    public async Task Searching_without_UsePostgresSearch_says_what_to_call()
    {
        await using var context = new SearchDbContext(SearchDbContext.Options(NoServer, search: false));

        var error = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            context.SearchAsync(context.People, new SearchTerms("ali", 10), p => p.Name, TestContext.Current.CancellationToken));
        Assert.Contains("UsePostgresSearch()", error.Message, StringComparison.Ordinal);
    }

    private static IEntityType Entity<T>(bool snakeCase)
    {
        using var context = new SearchDbContext(SearchDbContext.Options(NoServer, snakeCase));
        return context.GetService<IDesignTimeModel>().Model.FindEntityType(typeof(T))!;
    }
}
