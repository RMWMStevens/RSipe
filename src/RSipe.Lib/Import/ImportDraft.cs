using RSipe.Lib.Recipes;

namespace RSipe.Lib.Import;

/// <summary>
/// A recipe ready to put in the editor: every value inside the save limits. <see cref="Language"/> is the language
/// the import found (<c>nl</c> or <c>en</c>), or <see langword="null"/> when it found none: the editor then takes the app's.
/// </summary>
public sealed record ImportDraft(
    string Name,
    string Description,
    int YieldAmount,
    int? ReadyInMinutes,
    SourceKind SourceKind,
    string SourceName,
    string SourceLink,
    IReadOnlyList<ImportDraftLine> Lines,
    IReadOnlyList<string> Steps,
    ImportReport Report,
    string? Language = null);
