namespace RSipe.Lib.Import;

/// <summary>The body of an AI text import: the pasted text, and the language the member picked (null for the automatic choice).</summary>
public sealed record TextImportRequest(string? Text, string? Language = null);
