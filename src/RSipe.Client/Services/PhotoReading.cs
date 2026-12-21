using RSipe.Lib.Import;

namespace RSipe.Client.Services;

/// <summary>What sending the photos of an import came to.</summary>
/// <param name="NoFile">No photo was picked.</param>
/// <param name="TooMany">More than three photos were picked, so nothing was sent.</param>
/// <param name="JobId">The id of the job that reads the photos; null when nothing was started.</param>
/// <param name="Refused">
/// The server's answer when it started no job: Invalid with the reason (<see cref="AiImportReason.NotSetUp"/>), SignedOut, TooMany,
/// or Failed. Null when a job was started, when no photo was picked or too many, and when the browser could not read or shrink a
/// photo or its script did not run.
/// </param>
public readonly record struct PhotoReading(bool NoFile, bool TooMany, int? JobId, ApiResult<AiImportAnswer>? Refused);
