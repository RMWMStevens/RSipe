using System.Globalization;
using System.Text.Json;
using Microsoft.Extensions.Logging;
using RSipe.Lib;
using RSipe.Lib.Recipes;

namespace RSipe.Client.Services;

/// <summary>What the device knows of a kept copy without reading it. A copy of another format is -1 for the version, so the next sync fetches it again.</summary>
/// <param name="Version">The recipe's <see cref="RecipeDetails.Version"/> when the copy was made.</param>
/// <param name="Translated">True when the copy holds the machine translation (<see cref="RecipeDetails.Translated"/>).</param>
/// <param name="DishPhoto">The name of the dish photo the copy names, or null.</param>
/// <param name="BoxPhoto">The name of the box photo the copy names, or null.</param>
/// <param name="ContentStamp">The recipe's <see cref="RecipeDetails.ContentStamp"/> when the copy was made.</param>
/// <param name="NotesStamp">The <see cref="PersonalNoteRules.Stamp(IEnumerable{PersonalNote})"/> of the notes the copy holds.</param>
public sealed record RecipeCopyInfo(int Version, bool Translated, string? DishPhoto = null, string? BoxPhoto = null, int ContentStamp = 0, long NotesStamp = 0);

/// <summary>What <see cref="RecipeCopyStore.KeepPhotoAsync"/> did.</summary>
public enum PhotoKeep
{
    /// <summary>The photo is kept.</summary>
    Kept,

    /// <summary>The API has no such photo for this member (it was replaced, or the recipe is gone or hidden): go on with the next one.</summary>
    Gone,

    /// <summary>Not kept, and the others would fail too: no connection, no right to the photo, the browser refused, or the copies were cleared meanwhile.</summary>
    Stop,

    /// <summary>The API answered 401: the session ended, maybe in another tab. Not kept, and the caller ends the session here too.</summary>
    SignedOut,
}

/// <summary>
/// The full copies of the recipes on the start screen, kept on the device so they open without a connection. One per app.
/// </summary>
/// <remarks>
/// A copy is the recipe's JSON in IndexedDB (<see cref="BrowserRecipeCopies"/>), not <c>localStorage</c>: that holds about 5 MB per site and
/// the list already uses it. A write is whole or not there. After the first failure of the browser (a full disk, a private window that
/// refuses storage, a clear that fails) <see cref="IsBroken"/> is true: one error report goes to the API (without the error bar), and every
/// later call does nothing, so the app keeps working online and no copy is read that should be gone. Nothing here runs before the first render.
/// The photos are files in the Cache API and the bulk of the storage, so a refusal of those only stops the photos
/// (<see cref="PhotosBroken"/>): the copies of the texts stay in use.
/// </remarks>
public sealed class RecipeCopyStore(IRecipeCopyBackend backend, ILogger<RecipeCopyStore> logger)
{
    /// <summary>
    /// The format of a copy's text and its record. Raise it whenever <see cref="RecipeDetails"/> or the record changes, as the list's text
    /// does with its version: a copy of another format counts as old, so the next sync fetches the recipe again.
    /// </summary>
    public const int Format = 11;

    /// <summary>True after the browser refused a call: the copies are not used until the app restarts.</summary>
    public bool IsBroken { get; private set; }

    /// <summary>True after the browser refused to keep, list, remove or clear a photo: no photo is kept or removed until the app restarts.</summary>
    public bool PhotosBroken { get; private set; }

    /// <summary>
    /// Grows each time the copies are cleared, at once when the clear starts. A job that reads it before it starts, and gives it
    /// back to <see cref="PutAsync"/>, writes nothing when the member signed out meanwhile: the check and the write hold the
    /// gate against the clear, so the write lands before the clear's delete or is refused by the check. So the next member never
    /// gets a copy of the last one's.
    /// </summary>
    public int Epoch { get; private set; }

    // The highest version written per recipe since the app started. Fetches and saves can answer out of order. Kept in memory
    // only: after a restored server backup the versions are lower, and the copies must follow the server again.
    private readonly Dictionary<int, int> _newest = [];

    // Serializes the writes against a clear: a write that read the epoch before the clear either lands before the clear's
    // delete or is refused by its check inside the gate, so no write lands after it.
    private readonly SemaphoreSlim _gate = new(1, 1);

    /// <summary>The kept copies by recipe id. Empty when none are kept, or when the browser refuses.</summary>
    public async Task<IReadOnlyDictionary<int, RecipeCopyInfo>> ListAsync()
    {
        var text = await TryAsync(backend.ListAsync);
        var copies = new Dictionary<int, RecipeCopyInfo>();
        foreach (var line in (text ?? "").Split('\n', StringSplitOptions.RemoveEmptyEntries))
        {
            var fields = line.Split('\t');
            if (fields is [var id, var version, var translated, var format, .. var rest]
                && int.TryParse(id, NumberStyles.None, CultureInfo.InvariantCulture, out var recipeId)
                && int.TryParse(version, NumberStyles.None, CultureInfo.InvariantCulture, out var recipeVersion))
            {
                // A copy of another format is as good as an old one: version -1 is lower than any recipe's.
                copies[recipeId] = format == Format.ToString(CultureInfo.InvariantCulture)
                    && rest is [_, _, var stampText, var notesText] && int.TryParse(stampText, NumberStyles.None, CultureInfo.InvariantCulture, out var stamp)
                    // The notes stamp is a sum that may wrap, so it may be negative.
                    && long.TryParse(notesText, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out var notes)
                    ? new RecipeCopyInfo(recipeVersion, translated == "1", PhotoAt(rest, 0), PhotoAt(rest, 1), stamp, notes)
                    : new RecipeCopyInfo(-1, false);
            }
        }

        return copies;
    }

    private static string? PhotoAt(string[] photos, int index) => photos.Length > index && photos[index].Length > 0 ? photos[index] : null;

    /// <summary>
    /// The kept copy of the recipe, or <see langword="null"/> when there is none, it has another <see cref="Format"/> (left from an older
    /// app version, until the next sync replaces it), it can't be read, or the browser refuses.
    /// </summary>
    public async Task<RecipeDetails?> GetAsync(int id)
    {
        var text = await TryAsync(() => backend.GetAsync(id, Format));
        if (text is null)
            return null;

        try
        {
            return JsonSerializer.Deserialize(text, RSipeJsonContext.Default.RecipeDetails);
        }
        catch (JsonException exception)
        {
            // Not a refusal of the browser: this copy is damaged. It goes, so the next sync fetches the recipe again.
            logger.LogWarning(exception, "The copy of recipe {RecipeId} can't be read", id);
            await RemoveAsync(id);
            return null;
        }
    }

    /// <summary>
    /// Keeps the recipe as its copy. Does nothing when the copies were cleared since <paramref name="epoch"/> was read, when a newer
    /// version of the recipe was kept since the app started, or when the browser refuses.
    /// </summary>
    public async Task PutAsync(RecipeDetails recipe, int epoch)
    {
        await _gate.WaitAsync();
        try
        {
            if (epoch != Epoch || _newest.GetValueOrDefault(recipe.Id) > recipe.Version)
            {
                return;
            }

            _newest[recipe.Id] = recipe.Version;
            var json = JsonSerializer.Serialize(recipe, RSipeJsonContext.Default.RecipeDetails);
            await TryAsync(async () =>
            {
                await backend.PutAsync(recipe.Id, recipe.Version, recipe.Translated is not null, Format, recipe.DishPhoto?.Name ?? "", recipe.BoxPhoto?.Name ?? "", recipe.ContentStamp, PersonalNoteRules.Stamp(recipe.Notes), json);
                return true;
            });
        }
        finally
        {
            _gate.Release();
        }
    }

    /// <summary>The paths of the kept photos. Empty when none are kept, or when the browser refuses.</summary>
    public async Task<IReadOnlySet<string>> ListPhotosAsync()
    {
        var text = await TryAsync(backend.ListPhotosAsync, photos: true);
        return (text ?? "").Split('\n', StringSplitOptions.RemoveEmptyEntries).ToHashSet();
    }

    /// <summary>
    /// Fetches the photo and keeps it. Says to stop the photos of this sync (<see cref="PhotoKeep.Stop"/>) when the copies were
    /// cleared since <paramref name="epoch"/> was read, when the call failed, and when the browser refuses. A 401 says
    /// <see cref="PhotoKeep.SignedOut"/>.
    /// </summary>
    public async Task<PhotoKeep> KeepPhotoAsync(string path, int epoch)
    {
        if (epoch != Epoch)
            return PhotoKeep.Stop;

        await _gate.WaitAsync();
        try
        {
            if (epoch != Epoch)
                return PhotoKeep.Stop;

            // Status 0 is also what a call that was not made gives.
            return await TryAsync(() => backend.KeepPhotoAsync(path), photos: true) switch
            {
                200 => epoch == Epoch ? PhotoKeep.Kept : PhotoKeep.Stop,
                404 => PhotoKeep.Gone,
                401 => PhotoKeep.SignedOut,
                _ => PhotoKeep.Stop,
            };
        }
        finally
        {
            _gate.Release();
        }
    }

    public async Task RemovePhotoAsync(string path) =>
        await TryAsync(async () =>
        {
            await backend.RemovePhotoAsync(path);
            return true;
        }, photos: true);

    public async Task RemoveAsync(int id) =>
        await TryAsync(async () =>
        {
            await backend.RemoveAsync(id);
            return true;
        });

    /// <summary>
    /// Deletes every copy and every kept photo: at each end of a session (<see cref="AccountStore.SignedOutAsync"/>), except a signed-out start after a clean clear. Runs also after
    /// the browser refused. A clear of the copies that fails ends the use of the copies, because some may be left; one of the photos
    /// ends the use of the photos.
    /// </summary>
    public async Task ClearAsync()
    {
        // Outside the gate, so a write that starts now is refused at once and a photo call in flight stops.
        Epoch++;

        await _gate.WaitAsync();
        try
        {
            _newest.Clear();
            // The photos first: a photo that is on its way goes into the cache that this deletes.
            try
            {
                await backend.ClearPhotosAsync();
            }
            catch (Exception exception)
            {
                BreakPhotos(exception);
            }

            try
            {
                await backend.ClearAsync();
            }
            catch (Exception exception)
            {
                Break(exception);
            }
        }
        finally
        {
            _gate.Release();
        }
    }

    // Runs one call of the browser. The first failure ends the use of the copies (or, for a photo call, of the photos) and goes to
    // the error report, once. With the copies broken, the photos stop too: which photos to keep follows from the copies.
    private async Task<T?> TryAsync<T>(Func<Task<T>> call, bool photos = false)
    {
        if (IsBroken || (photos && PhotosBroken))
            return default;

        try
        {
            return await call();
        }
        catch (Exception exception)
        {
            if (photos)
            {
                BreakPhotos(exception);
            }
            else
            {
                Break(exception);
            }

            return default;
        }
    }

    private void Break(Exception exception)
    {
        if (IsBroken)
            return;

        IsBroken = true;
        Report("The browser refused the offline recipe copies; the app goes on without them", exception);
    }

    private void BreakPhotos(Exception exception)
    {
        if (PhotosBroken)
            return;

        PhotosBroken = true;
        Report("The browser refused the offline photos; the app goes on without them", exception);
    }

    private void Report(string message, Exception exception)
    {
        logger.LogWarning(exception, "{Problem}", message);
        // Not a Critical log: that one shows the error bar, and nothing is wrong for the member.
        backend.Report($"{message}: {exception.Message}", exception.ToString());
    }
}
