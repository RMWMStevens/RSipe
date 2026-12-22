using RSipe.Client.Services;

namespace RSipe.App.Tests.Support;

/// <summary>
/// The offline recipe copies and their photos in memory, in place of IndexedDB and the Cache API. <see cref="Failing"/> makes every call
/// throw, as a full disk or a private window does; <see cref="PhotosFailing"/> does that for the photo calls only.
/// </summary>
public sealed class FakeRecipeCopies : IRecipeCopyBackend
{
    private readonly Dictionary<int, (int Version, bool Translated, int Format, string Dish, string Box, int Stamp, long Notes, string Json)> _copies = [];
    private readonly HashSet<string> _photos = [];

    public bool Failing { get; set; }

    public bool PhotosFailing { get; set; }

    /// <summary>The HTTP status the photo calls get: 200 keeps the photo, 0 is a call that could not be made.</summary>
    public int PhotoStatus { get; set; } = 200;

    public IReadOnlyCollection<int> Ids => [.. _copies.Keys.Order()];

    /// <summary>The kept photo paths.</summary>
    public IReadOnlyCollection<string> Photos => [.. _photos.Order()];

    /// <summary>The photo calls the store made, in order.</summary>
    public List<string> PhotoCalls { get; } = [];

    /// <summary>Runs at the end of each photo call: a test uses it to sign out in the middle of a sync.</summary>
    public Action? OnPhotoCall { get; set; }

    public int Calls { get; private set; }

    /// <summary>The error reports the store sent.</summary>
    public List<string> Reports { get; } = [];

    public void Report(string message, string? stack) => Reports.Add(message);

    public Task<string> ListAsync() =>
        Run(() => string.Join('\n', _copies.Select(copy => $"{copy.Key}\t{copy.Value.Version}\t{(copy.Value.Translated ? 1 : 0)}\t{copy.Value.Format}\t{copy.Value.Dish}\t{copy.Value.Box}\t{copy.Value.Stamp}\t{copy.Value.Notes}")));

    public Task<string?> GetAsync(int id, int format) =>
        Run(() => _copies.TryGetValue(id, out var copy) && copy.Format == format ? copy.Json : null);

    public Task PutAsync(int id, int version, bool translated, int format, string dishPhoto, string boxPhoto, int contentStamp, long notesStamp, string json) =>
        Run(() => _copies[id] = (version, translated, format, dishPhoto, boxPhoto, contentStamp, notesStamp, json));

    public Task RemoveAsync(int id) => Run(() => _copies.Remove(id));

    public Task ClearAsync() => Run(_copies.Clear);

    public Task ClearPhotosAsync() => RunPhoto(_photos.Clear);

    /// <summary>How many photo fetches had been made each time the kept photos were listed: one entry per run of the photo phase.</summary>
    public List<int> FetchesAtEachList { get; } = [];

    public Task<string> ListPhotosAsync() =>
        RunPhoto(() =>
        {
            FetchesAtEachList.Add(PhotoCalls.Count);
            return string.Join('\n', _photos);
        });

    public Task<int> KeepPhotoAsync(string path) =>
        RunPhoto(() =>
        {
            PhotoCalls.Add(path);
            if (PhotoStatus == 200)
            {
                _photos.Add(path);
            }

            OnPhotoCall?.Invoke();
            return PhotoStatus;
        });

    public Task RemovePhotoAsync(string path) => RunPhoto(() => _photos.Remove(path));

    private Task Run(Action action) => Run(() =>
    {
        action();
        return true;
    });

    private Task<T> Run<T>(Func<T> func)
    {
        Calls++;
        return Failing ? Task.FromException<T>(new InvalidOperationException("The browser refuses to store.")) : Task.FromResult(func());
    }

    // The photo calls fail only with PhotosFailing: a full disk for the photos is not one for the texts.
    private Task<T> RunPhoto<T>(Func<T> func) =>
        PhotosFailing ? Task.FromException<T>(new InvalidOperationException("The browser refuses to keep photos.")) : Task.FromResult(func());

    private Task RunPhoto(Action action) => RunPhoto(() =>
    {
        action();
        return true;
    });
}
