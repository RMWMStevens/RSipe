using System.Net;
using System.Text.Json;
using System.Text.Json.Serialization.Metadata;
using Microsoft.Extensions.Logging;
using RSipe.Lib;
using RSipe.Lib.AtHome;
using RSipe.Lib.Groups;
using RSipe.Lib.Ingredients;
using RSipe.Lib.Photos;
using RSipe.Lib.Recipes;
using RSipe.Lib.Sharing;
using RSipe.Lib.Translation;

namespace RSipe.Client.Services;

/// <summary>
/// Calls the recipe API. Every call answers with an <see cref="ApiResult{T}"/> instead of throwing,
/// so a page can show the right text for each outcome. Scoped like the ApiClient it uses.
/// </summary>
/// <remarks>
/// A call that changes a recipe (a save, a publish, a delete, a pin, an unpin, an add, a removal of an add, a photo, a
/// contributed variation, a restore of an older version, a personal note, a rating, a translation correction, closing the notes about
/// replaced ingredients) drops the recipe from <paramref name="memory"/> once it is done, also when it failed: the server may
/// have applied it. A call that can change which ingredients the member sees (a recipe create, save, publish, delete or
/// restore, a contributed variation) drops the ingredient list in memory the same way
/// (<see cref="KeptIngredients.DropAfterAsync"/>).
/// </remarks>
public sealed class RecipeApi(ApiClient http, ILogger<RecipeApi> logger, RecipeMemory memory, EatingCalls eating, ApiStatus status, KeptIngredients kept)
{
    /// <summary>How long a recipe list call waits for an answer: the limit of the health check, under the ApiClient's 30 seconds.</summary>
    public TimeSpan ListTimeout { get; init; } = ApiStatus.RequestTimeout;

    /// <summary>
    /// The recipes <paramref name="query"/> asks for: a search, and the start screen's and the Find page's lists, marked for
    /// who's eating. With no answer within <see cref="ListTimeout"/> the result is <see cref="ApiOutcome.Failed"/>, so the
    /// screen shows its usual failure instead of waiting. The answer also holds the words the typo rule corrected, read
    /// from the answer's header; a server without the rule sends no header and the list is empty.
    /// </summary>
    public async Task<ApiResult<RecipeListAnswer>> ListAsync(RecipeQuery query)
    {
        IReadOnlyList<SearchCorrection> corrections = [];
        void ReadCorrections(ApiAnswer answer)
        {
            if (answer.Corrected is { Length: > 0 } header)
            {
                try
                {
                    corrections = JsonSerializer.Deserialize(Uri.UnescapeDataString(header), RSipeJsonContext.Default.SearchCorrectionArray) ?? [];
                }
                catch (JsonException)
                {
                    // The header holds the search text, so neither it nor the parse error (which can quote a
                    // character of it) goes into the log.
                    logger.LogWarning("The recipe list answer's corrected-words header is not readable; the corrections are left out.");
                }
            }
        }

        using var timeout = new CancellationTokenSource(ListTimeout);
        Task<ApiResult<RecipeSummary[]>> Call(EatingPick? pick) =>
            SendAsync(() => http.GetAsync(RecipePaths.Recipes + EatingPick.AddTo(query.ToQueryString(), pick), timeout.Token), RSipeJsonContext.Default.RecipeSummaryArray, ReadCorrections);
        var result = await eating.SendAsync(Call);
        return new ApiResult<RecipeListAnswer>(result.Outcome,
            result.Value is { } recipes ? new RecipeListAnswer(recipes, corrections) : null,
            result.Errors, result.RetryAfter, result.Failure, result.FromCopy);
    }

    /// <summary>The recipes that use something on the At home list, marked for who's eating, with the time limit of the list.</summary>
    public async Task<ApiResult<AtHomeRecipes>> AtHomeAsync()
    {
        using var timeout = new CancellationTokenSource(ListTimeout);
        Task<ApiResult<AtHomeRecipes>> Call(EatingPick? pick) =>
            SendAsync(() => http.GetAsync(AtHomePaths.Recipes + EatingPick.AddTo("", pick), timeout.Token), RSipeJsonContext.Default.AtHomeRecipes);
        return await eating.SendAsync(Call);
    }

    /// <summary>The members the Find page's Cook filter offers.</summary>
    public Task<ApiResult<Cook[]>> CooksAsync() =>
        SendAsync(() => http.GetAsync(RecipePaths.Cooks), RSipeJsonContext.Default.CookArray);

    public Task<ApiResult<RecipeDetails>> GetAsync(int id) =>
        SendAsync(() => http.GetAsync(RecipePaths.Recipe(id)), RSipeJsonContext.Default.RecipeDetails);

    public Task<ApiResult<RecipeDetails>> CreateAsync(RecipeSave recipe) => kept.DropAfterAsync(
        SendAsync(() => http.PostAsync(RecipePaths.Recipes, recipe, RSipeJsonContext.Default.RecipeSave), RSipeJsonContext.Default.RecipeDetails));

    public Task<ApiResult<RecipeDetails>> SaveAsync(int id, RecipeSave recipe) => kept.DropAfterAsync(
        ChangeAsync(id, SendAsync(() => http.PutAsync(RecipePaths.Recipe(id), recipe, RSipeJsonContext.Default.RecipeSave), RSipeJsonContext.Default.RecipeDetails)));

    public Task<ApiResult<RecipeDetails>> PublishAsync(int id) => kept.DropAfterAsync(
        ChangeAsync(id, SendAsync(() => http.PostAsync(RecipePaths.Publish(id)), RSipeJsonContext.Default.RecipeDetails)));

    public Task<ApiResult<bool>> DeleteAsync(int id) => kept.DropAfterAsync(
        ChangeAsync(id, SendAsync<bool>(() => http.DeleteAsync(RecipePaths.Recipe(id)), typeInfo: null)));

    /// <summary>Counts the member's opening of the recipe page. The server keeps one view per member and day.</summary>
    public Task<ApiResult<bool>> CountViewAsync(int id) => SendAsync<bool>(() => http.PostAsync(RecipePaths.Views(id)), typeInfo: null);

    /// <summary>The older versions of the caller's recipe, newest first.</summary>
    public Task<ApiResult<RecipeRevisionList>> HistoryAsync(int id) =>
        SendAsync(() => http.GetAsync(RecipePaths.History(id)), RSipeJsonContext.Default.RecipeRevisionList);

    public Task<ApiResult<RecipeRevisionDetails>> RevisionAsync(int id, int revisionId) =>
        SendAsync(() => http.GetAsync(RecipePaths.Revision(id, revisionId)), RSipeJsonContext.Default.RecipeRevisionDetails);

    /// <summary>Puts an older version back. Conflict when the recipe's version is not the one in <paramref name="restore"/>.</summary>
    public Task<ApiResult<RecipeDetails>> RestoreAsync(int id, int revisionId, RecipeRestore restore) => kept.DropAfterAsync(
        ChangeAsync(id, SendAsync(() => http.PostAsync(RecipePaths.Restore(id, revisionId), restore, RSipeJsonContext.Default.RecipeRestore), RSipeJsonContext.Default.RecipeDetails)));

    public Task<ApiResult<bool>> PinAsync(int id) => ChangeAsync(id, SendAsync<bool>(() => http.PutAsync(RecipePaths.Pin(id)), typeInfo: null));

    public Task<ApiResult<bool>> UnpinAsync(int id) => ChangeAsync(id, SendAsync<bool>(() => http.DeleteAsync(RecipePaths.Pin(id)), typeInfo: null));

    /// <summary>Adds another member's recipe to the member's own recipes. The answer is 403 for the member's own recipe.</summary>
    public Task<ApiResult<bool>> AddAsync(int id) => ChangeAsync(id, SendAsync<bool>(() => http.PutAsync(RecipePaths.Add(id)), typeInfo: null));

    /// <summary>Closes the notes about ingredients the admin replaced in the recipe: deletes the member's own notes on it.</summary>
    public Task<ApiResult<bool>> CloseReplacedAsync(int id) => ChangeAsync(id, SendAsync<bool>(() => http.DeleteAsync(RecipePaths.Replaced(id)), typeInfo: null));

    public Task<ApiResult<bool>> RemoveAddAsync(int id) => ChangeAsync(id, SendAsync<bool>(() => http.DeleteAsync(RecipePaths.Add(id)), typeInfo: null));

    /// <summary>Saves the member's note on the recipe. Ok carries the notes the member reads on it.</summary>
    public Task<ApiResult<PersonalNote[]>> SaveNoteAsync(int id, PersonalNoteSave note) => ChangeAsync(id, SendAsync(
        () => http.PutAsync(RecipePaths.Note(id), note, RSipeJsonContext.Default.PersonalNoteSave),
        RSipeJsonContext.Default.PersonalNoteArray));

    /// <summary>Deletes the member's note on the recipe. Ok carries the notes the member reads on it.</summary>
    public Task<ApiResult<PersonalNote[]>> DeleteNoteAsync(int id) =>
        ChangeAsync(id, SendAsync(() => http.DeleteAsync(RecipePaths.Note(id)), RSipeJsonContext.Default.PersonalNoteArray));

    /// <summary>Saves the member's rating of the recipe. Ok carries the ratings the member reads on it now.</summary>
    public Task<ApiResult<RecipeRatingsView>> SaveRatingAsync(int id, RecipeRatingSave rating) => ChangeAsync(id, SendAsync(
        () => http.PutAsync(RecipePaths.Rating(id), rating, RSipeJsonContext.Default.RecipeRatingSave),
        RSipeJsonContext.Default.RecipeRatingsView));

    /// <summary>Removes the member's own rating. Ok carries the ratings the member reads on the recipe now; when none are
    /// left the server answers 204 and Ok carries null.</summary>
    public Task<ApiResult<RecipeRatingsView>> DeleteRatingAsync(int id) =>
        ChangeAsync(id, SendAsync(() => http.DeleteAsync(RecipePaths.Rating(id)), RSipeJsonContext.Default.RecipeRatingsView, noContentIsOk: true));

    /// <summary>The translated texts of the recipe that read in <paramref name="language"/>, for the correction page.</summary>
    public Task<ApiResult<TranslationCorrectionPage>> GetTranslationAsync(int id, string language) =>
        SendAsync(() => http.GetAsync(RecipePaths.Translation(id, language)), RSipeJsonContext.Default.TranslationCorrectionPage);

    /// <summary>Saves the member's corrections: only the changed texts. Ok carries the fresh page.</summary>
    public Task<ApiResult<TranslationCorrectionPage>> SaveTranslationAsync(int id, string language, TranslationCorrectionSave save) =>
        ChangeAsync(id, SendAsync(
            () => http.PutAsync(RecipePaths.Translation(id, language), save, RSipeJsonContext.Default.TranslationCorrectionSave),
            RSipeJsonContext.Default.TranslationCorrectionPage));

    /// <summary>
    /// Sends the photo the browser holds under <paramref name="handle"/> (<see cref="PhotoScript"/>) as the
    /// recipe's photo of this kind. The browser sends it, so the bytes never pass through .NET.
    /// </summary>
    /// <param name="upload">Sends the handle to the address, for a kept photo; <see cref="PhotoScript.UploadAsync"/> when null.</param>
    public Task<ApiResult<PhotoInfo>> PutPhotoAsync(int id, PhotoKind kind, string handle, Func<string, string, Task<string>>? upload = null) =>
        ChangeAsync(id, UploadPhotoAsync(id, kind, handle, upload ?? PhotoScript.UploadAsync));

    private async Task<ApiResult<PhotoInfo>> UploadPhotoAsync(int id, PhotoKind kind, string handle, Func<string, string, Task<string>> upload)
    {
        var answer = await upload(handle, PhotoPaths.Upload(id, kind));
        if (ApiStatus.MeansOffline(answer))
        {
            status.ReportFailedCall();
        }

        var split = answer.IndexOf('\t', StringComparison.Ordinal);
        var code = split > 0 && int.TryParse(answer.AsSpan(0, split), out var parsed) ? parsed : 0;
        switch (code)
        {
            case 200:
                try
                {
                    return JsonSerializer.Deserialize(answer.AsSpan(split + 1), RSipeJsonContext.Default.PhotoInfo) is { } info
                        ? new(ApiOutcome.Ok, info, [])
                        : ApiCall.Failed<PhotoInfo>();
                }
                catch (JsonException exception)
                {
                    logger.LogWarning(exception, "The photo call's answer can't be read");
                    return ApiCall.Failed<PhotoInfo>();
                }
            // 415: the server does not take these bytes, so sending them again can't help.
            case 400 or 415:
                return new(ApiOutcome.Invalid, default, []);
            default:
                // The browser's answer holds the status and the body only, so a 429 has no Retry-After here.
                if (ApiCall.OfStatus<PhotoInfo>((HttpStatusCode)code, retryAfter: null) is { } known)
                    return known;
                logger.LogWarning("The photo call got {StatusCode}", code);
                return ApiCall.Failed<PhotoInfo>();
        }
    }

    /// <summary>Deletes the recipe's photo of this kind.</summary>
    public Task<ApiResult<bool>> DeletePhotoAsync(int id, PhotoKind kind) =>
        ChangeAsync(id, SendAsync<bool>(() => http.DeleteAsync(PhotoPaths.Upload(id, kind)), typeInfo: null));

    /// <summary>The caller's own contributed variations, for the Account page.</summary>
    public Task<ApiResult<MyVariation[]>> MyVariationsAsync() =>
        SendAsync(() => http.GetAsync(RecipePaths.MyVariations), RSipeJsonContext.Default.MyVariationArray);

    public Task<ApiResult<ContributedVariation>> AddVariationAsync(int recipeId, ContributedVariationSave variation) => kept.DropAfterAsync(
        ChangeAsync(recipeId, SendAsync(() => http.PostAsync(RecipePaths.Variations(recipeId), variation, RSipeJsonContext.Default.ContributedVariationSave), RSipeJsonContext.Default.ContributedVariation)));

    public Task<ApiResult<ContributedVariation>> SaveVariationAsync(int recipeId, int variationId, ContributedVariationSave variation) => kept.DropAfterAsync(
        ChangeAsync(recipeId, SendAsync(() => http.PutAsync(RecipePaths.Variation(recipeId, variationId), variation, RSipeJsonContext.Default.ContributedVariationSave), RSipeJsonContext.Default.ContributedVariation)));

    public Task<ApiResult<bool>> RemoveVariationAsync(int recipeId, int variationId) => kept.DropAfterAsync(
        ChangeAsync(recipeId, SendAsync<bool>(() => http.DeleteAsync(RecipePaths.Variation(recipeId, variationId)), typeInfo: null)));

    /// <summary>The recipe's share link; the outcome is NotFound when it has none.</summary>
    public Task<ApiResult<ShareLinkInfo>> GetShareAsync(int id) =>
        SendAsync(() => http.GetAsync(SharePaths.Share(id)), RSipeJsonContext.Default.ShareLinkInfo);

    /// <summary>Makes the recipe's share link, or returns the one it has.</summary>
    public Task<ApiResult<ShareLinkInfo>> MakeShareAsync(int id, bool showAuthor) =>
        SendAsync(() => http.PostAsync(SharePaths.Share(id), new ShareLinkRequest(showAuthor), RSipeJsonContext.Default.ShareLinkRequest), RSipeJsonContext.Default.ShareLinkInfo);

    public Task<ApiResult<ShareLinkInfo>> SetShareAuthorAsync(int id, bool showAuthor) =>
        SendAsync(() => http.PutAsync(SharePaths.Share(id), new ShareLinkRequest(showAuthor), RSipeJsonContext.Default.ShareLinkRequest), RSipeJsonContext.Default.ShareLinkInfo);

    /// <summary>Gives the share link a new code; the old one stops.</summary>
    public Task<ApiResult<ShareLinkInfo>> RenewShareAsync(int id) =>
        SendAsync(() => http.PostAsync(SharePaths.Renew(id)), RSipeJsonContext.Default.ShareLinkInfo);

    public Task<ApiResult<bool>> StopShareAsync(int id) => SendAsync<bool>(() => http.DeleteAsync(SharePaths.Share(id)), typeInfo: null);

    /// <summary>
    /// The catalogue for the ingredient picker, with what other members added. It is asked at most once an hour, and again after
    /// a change (<see cref="KeptIngredients.InMemory"/>). Without a connection, or with no answer, it is the list kept on this
    /// device (<see cref="ApiResult{T}.FromCopy"/>).
    /// </summary>
    public Task<ApiResult<IngredientName[]>> IngredientsAsync()
    {
        // Without a connection it is the device's copy, which says so.
        if (!status.IsUnreachable && kept.InMemory is { } list)
            return Task.FromResult(new ApiResult<IngredientName[]>(ApiOutcome.Ok, list, []));

        // A change or a sign-out while the list is on its way makes the answer out of date: it is not kept.
        var generation = kept.Generation;
        return KeptIngredients.ThroughAsync(
            status,
            () => SendAsync(() => http.GetAsync(RecipePaths.Ingredients), RSipeJsonContext.Default.IngredientNameArray),
            () => kept.Ingredients,
            answer =>
            {
                if (generation == kept.Generation)
                {
                    kept.Keep(answer);
                }
            });
    }

    // A call that changes recipe <paramref name="id"/>: its entry in memory goes when the call is done.
    private async Task<ApiResult<T>> ChangeAsync<T>(int id, Task<ApiResult<T>> call)
    {
        try
        {
            return await call;
        }
        finally
        {
            memory.Drop(id);
        }
    }

    // typeInfo null: the answer has no body, and Ok carries true. noContentIsOk: a 204 is Ok with no value.
    // onAnswer runs on a successful answer before its body is read, for a call that also reads a header.
    private Task<ApiResult<T>> SendAsync<T>(Func<Task<ApiAnswer>> send, JsonTypeInfo<T>? typeInfo, Action<ApiAnswer>? onAnswer = null, bool noContentIsOk = false) =>
        ApiCall.SendAsync(send, typeInfo, answer => new ApiResult<T>(ApiOutcome.Invalid, default, ApiCall.ReadErrors(answer)), logger, status, noContentIsOk: noContentIsOk, onAnswer: onAnswer);
}
