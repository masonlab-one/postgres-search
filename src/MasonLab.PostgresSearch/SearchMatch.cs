namespace MasonLab.PostgresSearch;

/// <summary>One row a search found, as projected, with its score: a higher score ranks first.</summary>
/// <typeparam name="T">The projected row.</typeparam>
/// <param name="Row">The row, as the search's projection shaped it.</param>
/// <param name="Score">
/// The rank. A text field scores under 5 (exact value 2, prefix 1, similarity and full-text rank under 1 each); an
/// identifier scores 10 for a substring, 20 for a prefix and 30 for the whole value, so scores from different entity
/// types can be merged into one list.
/// </param>
public sealed record SearchMatch<T>(T Row, double Score);
