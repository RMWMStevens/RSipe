using System.Text.Json.Serialization;

namespace RSipe.Lib.Import;

/// <summary>An ingredient line as written, with the heading it sits under ("For the sauce"), if any.</summary>
/// <param name="SuggestedText">The AI's second version with a checked catalogue name, or null when it has none.</param>
public sealed record ImportedLine(
    string Text,
    string? Section,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? SuggestedText = null);
