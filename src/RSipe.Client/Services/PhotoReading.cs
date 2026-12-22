using RSipe.Lib.Import;

namespace RSipe.Client.Services;

/// <summary>What sending the photos of an import came to.</summary>
/// <param name="JobId">The id of the job that reads the photos; null when nothing was started.</param>
/// <param name="Refused">
/// The server's answer when it started no job: Invalid with the reason (<see cref="AiImportReason.NotSetUp"/>), SignedOut, TooMany,
/// or Failed. Null when a job was started, and when the browser could not read or shrink a photo or its script did not run.
/// </param>
public readonly record struct PhotoReading(int? JobId, ApiResult<AiImportAnswer>? Refused);
