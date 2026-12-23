using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using RSipe.DAL.Entities;
using RSipe.Lib;
using RSipe.Lib.Recipes;
using static RSipe.App.Tests.Support.RecipeApiKit;

namespace RSipe.App.Tests.Support;

/// <summary>
/// The app, two members and the calls the recipe history tests share. Each test class starts from it, so every test gets a
/// fresh app. A test moves the app's clock to start a new round of editing.
/// </summary>
public abstract class RecipeHistoryApiBase : IAsyncLifetime
{
    protected readonly AppFactory _app = new() { LoginEnabled = true };
    protected HttpClient _mia = null!;
    protected HttpClient _bas = null!;
    protected int _miaId;

    public async ValueTask InitializeAsync()
    {
        await _app.MigrateDatabaseAsync(Token);
        _miaId = await _app.AddMemberAsync("Mia", "mia@example.com");
        await _app.AddMemberAsync("Bas", "bas@example.com");
        _mia = _app.ClientWithSession(await _app.SignInAsync("mia@example.com"));
        _bas = _app.ClientWithSession(await _app.SignInAsync("bas@example.com"));
    }

    public async ValueTask DisposeAsync() => await _app.DisposeAsync();

    /// <summary>Moves the clock far enough that the next change starts a new round of editing.</summary>
    protected void NextRound() => _app.Clock.Advance(TimeSpan.FromHours(3));

    protected static async Task<RecipeDetails> GetAsync(HttpClient client, int id) =>
        (await client.GetFromJsonAsync(RecipePaths.Recipe(id), RSipeJsonContext.Default.RecipeDetails, Token))!;

    /// <summary>Saves over the recipe as it is now, and answers it after the save.</summary>
    protected async Task<RecipeDetails> SaveAsync(int id, RecipeSave save)
    {
        var response = await PutAsync(_mia, id, save with { Version = (await GetAsync(_mia, id)).Version });
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync(RSipeJsonContext.Default.RecipeDetails, Token))!;
    }

    protected async Task<RecipeRevisionSummary[]> HistoryAsync(int id) =>
        [.. (await _mia.GetFromJsonAsync(RecipePaths.History(id), RSipeJsonContext.Default.RecipeRevisionList, Token))!.Revisions];

    protected async Task<RecipeRevisionDetails> RevisionAsync(int id, int revisionId) =>
        (await _mia.GetFromJsonAsync(RecipePaths.Revision(id, revisionId), RSipeJsonContext.Default.RecipeRevisionDetails, Token))!;

    protected static Task<HttpResponseMessage> PostRestoreAsync(HttpClient client, int id, int revisionId, int version) =>
        client.PostAsync(RecipePaths.Restore(id, revisionId), JsonContent.Create(new RecipeRestore(version), RSipeJsonContext.Default.RecipeRestore), Token);

    protected async Task<RecipeDetails> RestoreAsync(int id, int revisionId)
    {
        var response = await PostRestoreAsync(_mia, id, revisionId, (await GetAsync(_mia, id)).Version);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync(RSipeJsonContext.Default.RecipeDetails, Token))!;
    }

    /// <summary>Everything the recipe says, without the counters that every save moves.</summary>
    protected static string Content(RecipeDetails recipe) =>
        JsonSerializer.Serialize(recipe with { Version = 0, ContentStamp = 0 }, RSipeJsonContext.Default.RecipeDetails);

    protected Task<List<RecipeRevision>> RowsAsync() =>
        _app.WithDatabaseAsync(database => database.RecipeRevisions.AsNoTracking().OrderBy(revision => revision.Id).ToListAsync(Token));
}
