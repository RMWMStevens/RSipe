namespace RSipe.Client.Services;

/// <summary>
/// Where the offline recipe copies are kept: texts under a recipe id, and the photo files under their API path. One implementation
/// reads and writes the browser; tests use their own.
/// </summary>
public interface IRecipeCopyBackend
{
    /// <summary>
    /// One line per copy: the id, the version, 1 when the copy holds a translation, the format of its text, the names of the dish
    /// and box photo (empty for none), the content stamp and the notes stamp, separated by tabs.
    /// </summary>
    Task<string> ListAsync();

    /// <summary>The text of a copy of this format, or <see langword="null"/> when there is none or the copy has another format.</summary>
    Task<string?> GetAsync(int id, int format);

    /// <summary>Keeps a copy, in place of an older one. A copy is whole or not there: a write that fails leaves nothing of it.</summary>
    Task PutAsync(int id, int version, bool translated, int format, string dishPhoto, string boxPhoto, int contentStamp, long notesStamp, string json);

    Task RemoveAsync(int id);

    /// <summary>Deletes every copy.</summary>
    Task ClearAsync();

    /// <summary>Deletes every kept photo.</summary>
    Task ClearPhotosAsync();

    /// <summary>The paths of the kept photos, one per line.</summary>
    Task<string> ListPhotosAsync();

    /// <summary>
    /// Fetches the photo from the API and keeps it under its path. Returns the call's HTTP status (only a 200 is kept), or 0 when the
    /// call could not be made. Throws when the browser refuses to store the photo.
    /// </summary>
    Task<int> KeepPhotoAsync(string path);

    Task RemovePhotoAsync(string path);

    /// <summary>Sends an error report to the API for a failure the store handles itself.</summary>
    void Report(string message, string? stack);
}
