using RSipe.Lib.Import;

namespace RSipe.Client.Services;

/// <summary>What a photo import came to: no file picked, a file the browser could not read, or the server's answer.</summary>
/// <param name="NoFile">No photo was picked.</param>
/// <param name="Unreadable">The browser could not read or shrink the photo, or its script did not run.</param>
/// <param name="Answer">The server's answer; null when <paramref name="NoFile"/> or <paramref name="Unreadable"/>.</param>
public readonly record struct PhotoReading(bool NoFile, bool Unreadable, ApiResult<AiImportAnswer>? Answer);
