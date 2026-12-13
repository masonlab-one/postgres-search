using System.Globalization;
using System.Text;

namespace MasonLab.PostgresSearch;

/// <summary>
/// What a person typed, folded and turned into safe patterns once: <c>LIKE</c> patterns in which <c>%</c>, <c>_</c>
/// and the escape character match themselves, and full-text queries built from its words alone, so no operator the
/// person typed reaches the database.
/// </summary>
public sealed class SearchTerms
{
    internal const string Escape = "\\";

    /// <summary>Below this many characters a trigram means nothing, so the text is matched as a prefix only.</summary>
    public const int TrigramLength = 3;

    /// <summary>Creates the terms for one search.</summary>
    /// <param name="text">The text as typed; it is trimmed and folded with <see cref="ArabicScriptFolding"/>.</param>
    /// <param name="limit">The most rows one search returns, at least 1.</param>
    public SearchTerms(string text, int limit)
    {
        ArgumentNullException.ThrowIfNull(text);
        ArgumentOutOfRangeException.ThrowIfLessThan(limit, 1);
        Text = text.Trim();
        Limit = limit;
        Folded = ArabicScriptFolding.Fold(Text);
        var escaped = Folded
            .Replace(Escape, Escape + Escape, StringComparison.Ordinal)
            .Replace("%", Escape + "%", StringComparison.Ordinal)
            .Replace("_", Escape + "_", StringComparison.Ordinal);
        Exact = escaped;
        Prefix = escaped + "%";
        Contains = "%" + escaped + "%";

        var words = Words(Folded);
        WordsQuery = words.Count == 0
            ? null
            : string.Join(" & ", words.Select((word, i) => i == words.Count - 1 ? word + ":*" : word));
        // A misspelt word usually keeps its first letters: they bound the typo pass to an indexed candidate set.
        TypoQuery = words.Count == 0 || words[0].Length < TrigramLength ? null : TypoPrefix(words[0]) + ":*";
    }

    /// <summary>The trimmed text as typed.</summary>
    public string Text { get; }

    /// <summary>The trimmed text after <see cref="ArabicScriptFolding.Fold"/>; what is matched.</summary>
    public string Folded { get; }

    /// <summary>The most rows one search returns.</summary>
    public int Limit { get; }

    /// <summary>True when the text is empty: nothing is searched.</summary>
    public bool IsEmpty => Folded.Length == 0;

    /// <summary>Fewer than <see cref="TrigramLength"/> characters: matched as a value or word prefix only.</summary>
    public bool IsShort => Folded.Length < TrigramLength;

    /// <summary>The whole value, case-insensitively.</summary>
    internal string Exact { get; }

    /// <summary>A value starting with the text.</summary>
    internal string Prefix { get; }

    /// <summary>A value containing the text anywhere.</summary>
    internal string Contains { get; }

    /// <summary>Every word of the text, the last one as a prefix (<c>muhammad &amp; kh:*</c>); null without a word.</summary>
    internal string? WordsQuery { get; }

    /// <summary>The first word's first letters as a prefix, for the typo pass; null for a text too short to misspell.</summary>
    internal string? TypoQuery { get; }

    // Two letters for a short word, three for a long one, where a shared two-letter start is too common to bound much.
    private static string TypoPrefix(string word) => word[..(word.Length < 6 ? 2 : 3)];

    // Letters, digits and the marks that belong to them (Devanagari vowel signs and other combining marks); anything
    // else separates words. The simple configuration lowercases, so the words keep their case.
    private static List<string> Words(string text)
    {
        var words = new List<string>();
        var current = new StringBuilder();
        foreach (var c in text)
        {
            if (char.IsLetterOrDigit(c)
                || CharUnicodeInfo.GetUnicodeCategory(c) is UnicodeCategory.NonSpacingMark or UnicodeCategory.SpacingCombiningMark)
            {
                current.Append(c);
            }
            else if (current.Length > 0)
            {
                words.Add(current.ToString());
                current.Clear();
            }
        }

        if (current.Length > 0)
        {
            words.Add(current.ToString());
        }

        return words;
    }
}
