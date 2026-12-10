namespace RSipe.Lib.Import;

/// <summary>An ingredient line as written, with the heading it sits under ("For the sauce"), if any.</summary>
public sealed record ImportedLine(string Text, string? Section);
