using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace MasonLab.PostgresSearch.Tests;

/// <summary>
/// Searches against a real PostgreSQL: typos, accents and Urdu typed any way are found, an exact value ranks above a
/// prefix and a prefix above a substring, codes match by value only, and the caller's filter always applies.
/// </summary>
[Collection(nameof(PostgresDatabase))]
public sealed class SearchTests(PostgresFixture fixture)
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private readonly string _marker = Guid.NewGuid().ToString("N")[..8];

    [Fact]
    public async Task The_database_folds_exactly_as_the_search_text_is_folded()
    {
        await using var db = fixture.Create();
        var text = ArabicScriptFolding.From + " علي مُحَمَّد ۰۳۰۰ José";

        // The SQL is the package's own constant expression; the text goes in as a parameter.
#pragma warning disable EF1002
        var folded = await db.Database
            .SqlQueryRaw<string>($"select {ArabicScriptFolding.Sql("@p")} as \"Value\"", new NpgsqlParameter("p", text))
#pragma warning restore EF1002
            .SingleAsync(Ct);

        Assert.Equal(ArabicScriptFolding.Fold(text), folded);
    }

    [Fact]
    public async Task A_misspelt_name_finds_the_closest_person_first()
    {
        var sophia = await SeedAsync($"Sophia Hale {_marker}");
        var sophie = await SeedAsync($"Sophie Hall {_marker}");

        var hits = await SearchPeopleAsync($"Sophia Hlae {_marker}");

        var ours = hits.Where(id => id == sophia || id == sophie).ToList();
        Assert.NotEmpty(ours);
        Assert.Equal(sophia, ours[0]);
    }

    [Fact]
    public async Task A_single_misspelt_word_that_no_index_matches_still_finds_the_person()
    {
        var name = $"Zarqa{_marker[..4]}";
        var person = await SeedAsync($"{name} Hale");

        // A swapped pair of letters is under the indexed word-similarity threshold, so only the typo pass finds it.
        var hits = await SearchPeopleAsync(name[..3] + name[4] + name[3] + name[5..]);

        Assert.Contains(person, hits);
    }

    [Fact]
    public async Task A_name_typed_without_its_accents_finds_the_accented_one()
    {
        var jose = await SeedAsync($"José Álvarez {_marker}");

        Assert.Contains(jose, await SearchPeopleAsync($"Jose Alvarez {_marker}"));
    }

    [Fact]
    public async Task A_name_in_Urdu_script_is_found_by_part_of_it()
    {
        var aisha = await SeedAsync($"عائشہ خان {_marker}");

        Assert.Contains(aisha, await SearchPeopleAsync($"عائشہ {_marker}"));
    }

    [Theory]
    [InlineData("علی رضا", "علي رضا")] // stored in Urdu, typed on an Arabic keyboard
    [InlineData("علي رضا", "علی رضا")] // stored from an Arabic source, typed in Urdu
    [InlineData("کراچی", "كراچى")]
    [InlineData("مُحَمَّد اکرم", "محمد اکرم")] // stored with diacritics, typed without
    [InlineData("فاطمہ", "فاطمه")]
    public async Task Urdu_finds_the_same_name_however_it_was_keyed(string stored, string typed)
    {
        var person = await SeedAsync($"{stored} {_marker}");

        Assert.Contains(person, await SearchPeopleAsync($"{typed} {_marker}"));
    }

    [Fact]
    public async Task An_exact_value_ranks_above_a_prefix_and_a_prefix_above_a_substring()
    {
        var word = $"zed{_marker}";
        var substring = await SeedAsync($"o{word}");
        var prefix = await SeedAsync($"{word}ia");
        var exact = await SeedAsync(word);

        var hits = await SearchPeopleAsync(word);

        Assert.Equal([exact, prefix, substring], hits.Where(id => id == exact || id == prefix || id == substring));
    }

    [Fact]
    public async Task Two_characters_match_a_word_prefix()
    {
        var person = await SeedAsync($"Quorra {_marker}");

        await using var db = fixture.Create();
        var hits = await db.SearchAsync(db.People.Where(p => p.Name.EndsWith(_marker)), new SearchTerms("qu", 10), p => p.Id, Ct);

        Assert.Equal(person, Assert.Single(hits).Row);
    }

    [Fact]
    public async Task The_callers_filter_always_applies()
    {
        var visible = await SeedAsync($"Hidden Wren {_marker}");
        var archived = await SeedAsync($"Hidden Wren {_marker}", archived: true);

        await using var db = fixture.Create();
        var hits = await db.SearchAsync(db.People.Where(p => !p.Archived), new SearchTerms($"Hidden Wren {_marker}", 25), p => p.Id, Ct);

        Assert.Contains(visible, hits.Select(h => h.Row));
        Assert.DoesNotContain(archived, hits.Select(h => h.Row));
    }

    [Fact]
    public async Task Operators_typed_in_the_text_reach_no_query()
    {
        var person = await SeedAsync($"Ampersand {_marker}");

        Assert.Contains(person, await SearchPeopleAsync($"Ampersand & | ! :* ' {_marker}"));
    }

    [Fact]
    public async Task A_code_matches_by_value_never_by_similarity()
    {
        var number = $"INV-{_marker}-000001";
        await SeedInvoiceAsync(number, "Acme");

        Assert.Empty(await SearchInvoicesAsync($"INV-{_marker}-000002"));
        Assert.Single(await SearchInvoicesAsync($"INV-{_marker}-0000"));
        Assert.Single(await SearchInvoicesAsync($"{_marker}-000001"));
    }

    [Fact]
    public async Task A_code_typed_with_Urdu_digits_is_found()
    {
        var digits = string.Concat(_marker.Where(char.IsAsciiDigit)).PadRight(4, '7');
        var urdu = string.Concat(digits.Select(c => (char)('۰' + (c - '0'))));
        await SeedInvoiceAsync($"INV-{digits}", "Acme");

        Assert.Single(await SearchInvoicesAsync($"INV-{urdu}"));
    }

    [Fact]
    public async Task A_code_the_text_names_outranks_a_name_that_contains_it()
    {
        var code = $"Q{_marker}";
        var byName = await SeedInvoiceAsync($"X-{Guid.NewGuid():N}", code);
        var byCode = await SeedInvoiceAsync(code, "Someone");

        var hits = await SearchInvoicesAsync(code);

        Assert.Equal([byCode, byName], hits);
    }

    [Fact]
    public async Task An_entity_of_codes_alone_is_not_searched_below_three_characters()
    {
        await using var db = fixture.Create();
        db.Coupons.Add(new Coupon { Code = $"AB{_marker}" });
        await db.SaveChangesAsync(Ct);

        Assert.Empty(await db.SearchAsync(db.Coupons, new SearchTerms("AB", 10), c => c.Code, Ct));
        Assert.Single(await db.SearchAsync(db.Coupons, new SearchTerms($"AB{_marker}", 10), c => c.Code, Ct));
    }

    [Fact]
    public async Task The_default_naming_convention_works_too()
    {
        await using var db = fixture.Create(snakeCase: false);
        var person = new Person { Name = $"علي {_marker}" };
        db.People.Add(person);
        await db.SaveChangesAsync(Ct);

        var hits = await db.SearchAsync(db.People, new SearchTerms($"علی {_marker}", 10), p => p.Id, Ct);

        Assert.Equal(person.Id, Assert.Single(hits).Row);
    }

    private async Task<Guid> SeedAsync(string name, bool archived = false)
    {
        await using var db = fixture.Create();
        var person = new Person { Name = name, Email = $"p{Guid.NewGuid():N}@search.test", Archived = archived };
        db.People.Add(person);
        await db.SaveChangesAsync(Ct);
        return person.Id;
    }

    private async Task<int> SeedInvoiceAsync(string number, string customer)
    {
        await using var db = fixture.Create();
        var invoice = new Invoice { Number = number, Customer = customer };
        db.Invoices.Add(invoice);
        await db.SaveChangesAsync(Ct);
        return invoice.Id;
    }

    private async Task<List<Guid>> SearchPeopleAsync(string text)
    {
        await using var db = fixture.Create();
        var hits = await db.SearchAsync(db.People, new SearchTerms(text, 25), p => p.Id, Ct);
        return [.. hits.Select(h => h.Row)];
    }

    private async Task<List<int>> SearchInvoicesAsync(string text)
    {
        await using var db = fixture.Create();
        var hits = await db.SearchAsync(db.Invoices, new SearchTerms(text, 25), i => i.Id, Ct);
        return [.. hits.Select(h => h.Row)];
    }
}
