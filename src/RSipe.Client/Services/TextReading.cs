using RSipe.Lib.Import;

namespace RSipe.Client.Services;

/// <summary>What starting a text import came to.</summary>
/// <param name="JobId">The id of the job that reads the text; null when no job was started.</param>
/// <param name="Answer">
/// The server's answer when it started no job: Ok with the recipe (a server that still reads during the call), Invalid with the
/// reason, SignedOut, TooMany, Unavailable (no connection) or Failed. Null when a job was started.
/// </param>
public readonly record struct TextReading(int? JobId, ApiResult<AiImportAnswer>? Answer);
