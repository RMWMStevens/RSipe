namespace RSipe.Lib.Import;

/// <summary>The 202 answer of an import: the id of the job that reads the photos or the pasted text.</summary>
public sealed record ImportJobStarted(int Id);
