using RSipe.Lib.Recipes;

namespace RSipe.Lib.Import;

/// <summary>A recipe ready to put in the editor: every value inside the save limits.</summary>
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
    ImportReport Report);
