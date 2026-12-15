using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata;

namespace MasonLab.PostgresSearch;

/// <summary>What a search over one entity type reads.</summary>
/// <param name="Fields">The text fields; each is matched on its folded shadow column.</param>
/// <param name="Identifiers">Code-like fields matched by value alone.</param>
internal sealed record SearchShape(IReadOnlyList<string> Fields, IReadOnlyList<string> Identifiers);
