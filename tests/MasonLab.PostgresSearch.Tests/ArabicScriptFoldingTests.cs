namespace MasonLab.PostgresSearch.Tests;

public class ArabicScriptFoldingTests
{
    [Theory]
    [InlineData("علي", "علی")] // Arabic yeh
    [InlineData("مصطفى", "مصطفی")] // alef maksura
    [InlineData("كراچی", "کراچی")] // Arabic kaf
    [InlineData("فاطمه", "فاطمہ")] // Arabic heh
    [InlineData("خانۂ", "خانہ")] // heh with hamza
    [InlineData("مُحَمَّد", "محمد")] // zabar, pesh, shadd
    [InlineData("أحمد", "احمد")] // alef with hamza
    [InlineData("آپ", "اپ")] // alef with madda
    [InlineData("مؤمن", "مومن")] // waw with hamza
    [InlineData("صلوٰۃ", "صلوۃ")] // superscript alef
    [InlineData("زكاة", "زکاۃ")] // teh marbuta
    [InlineData("پاکـــستان", "پاکستان")] // tatweel
    [InlineData("می‌شود", "میشود")] // zero-width non-joiner
    [InlineData("۰۳۰۰-۱۲۳۴۵۶۷", "0300-1234567")] // Urdu digits
    [InlineData("٤٢", "42")] // Arabic-Indic digits
    public void Variants_fold_to_one_form(string typed, string folded) =>
        Assert.Equal(folded, ArabicScriptFolding.Fold(typed));

    [Fact]
    public void Urdu_letters_that_differ_in_meaning_are_kept()
    {
        // do-chashmi heh (aspiration), noon ghunna, bari yeh and yeh with hamza are letters of their own.
        const string text = "بھائی میں ہے ئ";
        Assert.Same(text, ArabicScriptFolding.Fold(text));
    }

    [Theory]
    [InlineData("José Álvarez")]
    [InlineData("सुनील")]
    [InlineData("")]
    public void Text_without_a_folded_character_is_returned_as_is(string text) =>
        Assert.Same(text, ArabicScriptFolding.Fold(text));

    [Fact]
    public void The_sql_is_a_translate_call_with_unicode_escapes()
    {
        var sql = ArabicScriptFolding.Sql("\"name\"");

        Assert.StartsWith("translate(\"name\", U&'\\064A\\0649\\0643", sql, StringComparison.Ordinal);
        Assert.DoesNotContain('‌', sql);
        Assert.Equal(21 + 6, ArabicScriptFolding.From.Length - ArabicScriptFolding.To.Length);
    }
}
