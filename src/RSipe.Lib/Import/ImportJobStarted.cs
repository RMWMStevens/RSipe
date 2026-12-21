namespace RSipe.Lib.Import;

/// <summary>The 202 answer of a photo import: the id of the job that reads the photos.</summary>
public sealed record ImportJobStarted(int Id);
