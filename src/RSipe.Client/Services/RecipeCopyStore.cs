using System.Globalization;
using System.Text.Json;
using Microsoft.Extensions.Logging;
using RSipe.Lib;
using RSipe.Lib.Recipes;

namespace RSipe.Client.Services;

/// <summary>What the device knows of a kept copy without reading it.</summary>
/// <param name="Version">The recipe's <see cref="RecipeDetails.Version"/> when the copy was made.</param>
/// <param name="Translated">True when the copy holds the machine translation (<see cref="RecipeDetails.Translated"/>).</param>
public sealed record RecipeCopyInfo(int Version, bool Translated);

/// <summary>
/// The full copies of the recipes on the start screen, kept on the device so they open without a connection. One per app.
/// </summary>
/// <remarks>
/// A copy is the recipe's JSON in IndexedDB (<see cref="BrowserRecipeCopies"/>), not <c>localStorage</c>: that holds about 5 MB per site and
/// the list already uses it. A write is whole or not there. After the first failure of the browser (a full disk, a private window that
/// refuses storage, a clear that fails) <see cref="IsBroken"/> is true: one error report goes to the API (without the error bar), and every
/// later call does nothing, so the app keeps working online and no copy is read that should be gone. Nothing here runs before the first render.
/// </remarks>
public sealed class RecipeCopyStore(IRecipeCopyBackend backend, ILogger<RecipeCopyStore> logger)
{
    /// <summary>
    /// The format of a copy's text. Raise it whenever <see cref="RecipeDetails"/> changes, as the list's text does with its version:
    /// a copy of another format counts as old, so the next sync fetches the recipe again.
    /// </summary>
    public const int Format = 1;

    /// <summary>True after the browser refused a call: the copies are not used until the app restarts.</summary>
    public bool IsBroken { get; private set; }

    /// <summary>
    /// Grows each time the copies are cleared. A job that reads it before it starts, and gives it back to <see cref="PutAsync"/>,
    /// writes nothing when the member signed out meanwhile, so the next member never gets a copy of the last one's.
    /// </summary>
    public int Epoch { get; private set; }

    /// <summary>The kept copies by recipe id. Empty when none are kept, or when the browser refuses.</summary>
    public async Task<IReadOnlyDictionary<int, RecipeCopyInfo>> ListAsync()
    {
        var text = await TryAsync(backend.ListAsync);
        var copies = new Dictionary<int, RecipeCopyInfo>();
        foreach (var line in (text ?? "").Split('\n', StringSplitOptions.RemoveEmptyEntries))
        {
            var fields = line.Split('\t');
            if (fields is [var id, var version, var translated, var format]
                && int.TryParse(id, NumberStyles.None, CultureInfo.InvariantCulture, out var recipeId)
                && int.TryParse(version, NumberStyles.None, CultureInfo.InvariantCulture, out var recipeVersion))
            {
                // A copy of another format is as good as an old one: version -1 is lower than any recipe's.
                copies[recipeId] = format == Format.ToString(CultureInfo.InvariantCulture)
                    ? new RecipeCopyInfo(recipeVersion, translated == "1")
                    : new RecipeCopyInfo(-1, false);
            }
        }

        return copies;
    }

    /// <summary>The kept copy of the recipe, or <see langword="null"/> when there is none, it can't be read, or the browser refuses.</summary>
    public async Task<RecipeDetails?> GetAsync(int id)
    {
        var text = await TryAsync(() => backend.GetAsync(id));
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
    /// Keeps the recipe as its copy. Does nothing when the copies were cleared since <paramref name="epoch"/> was read, or when the
    /// browser refuses. Returns true when the copy is kept.
    /// </summary>
    public async Task<bool> PutAsync(RecipeDetails recipe, int epoch)
    {
        if (epoch != Epoch)
            return false;

        var json = JsonSerializer.Serialize(recipe, RSipeJsonContext.Default.RecipeDetails);
        return await TryAsync(async () =>
        {
            await backend.PutAsync(recipe.Id, recipe.Version, recipe.Translated is not null, Format, json);
            return true;
        });
    }

    public async Task RemoveAsync(int id) =>
        await TryAsync(async () =>
        {
            await backend.RemoveAsync(id);
            return true;
        });

    /// <summary>
    /// Deletes every copy: at each end of a session (<see cref="AccountStore.SignedOutAsync"/>). Runs also after the browser refused.
    /// A clear that fails ends the use of the copies, because some may be left.
    /// </summary>
    public async Task ClearAsync()
    {
        Epoch++;
        try
        {
            await backend.ClearAsync();
        }
        catch (Exception exception)
        {
            Break(exception);
        }
    }

    // Runs one call of the browser. The first failure ends the use of the copies and goes to the error report, once.
    private async Task<T?> TryAsync<T>(Func<Task<T>> call)
    {
        if (IsBroken)
            return default;

        try
        {
            return await call();
        }
        catch (Exception exception)
        {
            Break(exception);
            return default;
        }
    }

    private void Break(Exception exception)
    {
        if (IsBroken)
            return;

        IsBroken = true;
        const string Message = "The browser refused the offline recipe copies; the app goes on without them";
        logger.LogWarning(exception, Message);
        // Not a Critical log: that one shows the error bar, and nothing is wrong for the member.
        backend.Report($"{Message}: {exception.Message}", exception.ToString());
    }
}
