using System.Globalization;
using System.Text;

namespace MasonLab.PostgresSearch;

/// <summary>
/// Folds the ways one Urdu or Arabic word is commonly typed into one form, so a search matches however it was keyed:
/// Arabic letter forms become their Urdu ones (<c>ي</c> to <c>ی</c>, <c>ك</c> to <c>ک</c>, <c>ه</c> to <c>ہ</c>),
/// hamza and madda carriers lose them (<c>أ</c> to <c>ا</c>, <c>ۂ</c> to <c>ہ</c>), diacritics (zer, zabar, pesh,
/// shadd), tatweel and zero-width joiners are dropped, and Urdu and Arabic-Indic digits become ASCII ones.
/// </summary>
/// <remarks>
/// The same mapping runs in C# on the search text and in SQL (<c>translate</c>, which is immutable) on the stored
/// values, so both sides always agree. Text in other scripts passes through unchanged.
/// </remarks>
public static class ArabicScriptFolding
{
    // Each character of Mapped becomes the character at the same position of Targets.
    private const string Mapped =
        "\u064A\u0649" // Arabic yeh, alef maksura -> Urdu yeh
        + "\u0643" // Arabic kaf -> keheh
        + "\u0647\u06C0\u06C2" // Arabic heh, heh with yeh above, heh goal with hamza -> heh goal
        + "\u0629" // teh marbuta -> Urdu teh marbuta goal
        + "\u0622\u0623\u0625\u0671" // alef with madda, hamza above, hamza below, wasla -> alef
        + "\u0624" // waw with hamza -> waw
        + "\u06F0\u06F1\u06F2\u06F3\u06F4\u06F5\u06F6\u06F7\u06F8\u06F9" // Urdu (extended Arabic-Indic) digits
        + "\u0660\u0661\u0662\u0663\u0664\u0665\u0666\u0667\u0668\u0669"; // Arabic-Indic digits

    private const string Targets =
        "\u06CC\u06CC"
        + "\u06A9"
        + "\u06C1\u06C1\u06C1"
        + "\u06C3"
        + "\u0627\u0627\u0627\u0627"
        + "\u0648"
        + "0123456789"
        + "0123456789";

    // Dropped: harakat and the other Arabic combining marks (U+064B-U+065F), superscript alef, tatweel, and the
    // zero-width joiners and direction marks that keyboards and copied text leave inside words.
    private static readonly string Removed =
        new string([.. Enumerable.Range(0x064B, 0x065F - 0x064B + 1).Select(c => (char)c)])
        + "\u0670\u0640\u200C\u200D\u200E\u200F";

    private static readonly FrozenMap Map = new(Mapped, Targets, Removed);

    /// <summary>The characters <see cref="Fold"/> replaces or drops, in the order <c>translate</c> takes them.</summary>
    internal static string From => Mapped + Removed;

    /// <summary>What each of the first <see cref="Targets"/>.Length characters of <see cref="From"/> becomes.</summary>
    internal static string To => Targets;

    /// <summary>Returns <paramref name="text"/> in its folded form.</summary>
    /// <param name="text">Any text; characters outside the mapping are kept as they are.</param>
    /// <returns>The folded text, or the same instance when nothing in it folds.</returns>
    public static string Fold(string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        var index = text.AsSpan().IndexOfAny(Map.Keys);
        if (index < 0)
        {
            return text;
        }

        var folded = new StringBuilder(text.Length).Append(text, 0, index);
        for (var i = index; i < text.Length; i++)
        {
            if (Map.TryFold(text[i], out var replacement))
            {
                if (replacement != '\0')
                {
                    folded.Append(replacement);
                }
            }
            else
            {
                folded.Append(text[i]);
            }
        }

        return folded.ToString();
    }

    /// <summary>
    /// The SQL expression that folds <paramref name="sqlExpression"/> the way <see cref="Fold"/> does, for a generated
    /// column or an index expression.
    /// </summary>
    /// <param name="sqlExpression">A SQL text expression, such as a quoted column name.</param>
    /// <returns>A <c>translate(...)</c> call; immutable, so PostgreSQL accepts it in generated columns and indexes.</returns>
    public static string Sql(string sqlExpression)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(sqlExpression);
        return $"translate({sqlExpression}, {UnicodeLiteral(From)}, {UnicodeLiteral(To)})";
    }

    // U&'\064A...' keeps invisible marks readable in migrations; needs standard_conforming_strings (on by default).
    private static string UnicodeLiteral(string value)
    {
        var literal = new StringBuilder("U&'");
        foreach (var c in value)
        {
            if (c is >= '0' and <= '9')
            {
                literal.Append(c);
            }
            else
            {
                literal.Append('\\').Append(((int)c).ToString("X4", CultureInfo.InvariantCulture));
            }
        }

        return literal.Append('\'').ToString();
    }

    private sealed class FrozenMap
    {
        private readonly Dictionary<char, char> _map = [];

        public FrozenMap(string mapped, string targets, string removed)
        {
            for (var i = 0; i < mapped.Length; i++)
            {
                _map.Add(mapped[i], targets[i]);
            }

            foreach (var c in removed)
            {
                _map.Add(c, '\0');
            }

            Keys = System.Buffers.SearchValues.Create(mapped + removed);
        }

        public System.Buffers.SearchValues<char> Keys { get; }

        // '\0' means the character is dropped.
        public bool TryFold(char c, out char replacement) => _map.TryGetValue(c, out replacement);
    }
}
