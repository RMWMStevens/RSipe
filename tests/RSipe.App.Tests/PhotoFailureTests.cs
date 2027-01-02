using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using RSipe.App.Hosting;
using RSipe.App.Photos;
using RSipe.App.Products;
using RSipe.App.Tests.Support;
using RSipe.DAL;
using RSipe.DAL.Entities;
using RSipe.Lib.Photos;
using RSipe.Lib.Recipes;

namespace RSipe.App.Tests;

/// <summary>
/// What a photo upload does when the row can't be saved or another upload comes at the same moment, and what the
/// daily sweep does when it fails. The orchestrator is called directly, because the API can't make these moments.
/// </summary>
public sealed class PhotoFailureTests : IAsyncLifetime
{
    private static readonly TimeSpan Limit = TimeSpan.FromSeconds(10);

    private readonly AppFactory _app = new() { LoginEnabled = true };
    private int _member;
    private int _recipe;

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    public async ValueTask InitializeAsync()
    {
        await _app.MigrateDatabaseAsync(Token);
        _member = await _app.AddMemberAsync("Mia", "mia@example.com");
        _recipe = await _app.WithDatabaseAsync(async database =>
        {
            var created = new DateTime(2026, 12, 1, 12, 0, 0, DateTimeKind.Utc);
            var recipe = new Recipe
            {
                AuthorId = _member,
                Name = "Soup",
                NameNormalized = "soup",
                Types = RecipeTypes.Dinner,
                YieldAmount = 4,
                CreatedAt = created,
                UpdatedAt = created,
                Version = 1,
            };
            database.Recipes.Add(recipe);
            await database.SaveChangesAsync(Token);
            return recipe.Id;
        });
    }

    public async ValueTask DisposeAsync() => await _app.DisposeAsync();

    private string[] Files() => Directory.Exists(_app.PhotoFolder) ? [.. Directory.GetFiles(_app.PhotoFolder).Select(Path.GetFileName).Order()!] : [];

    private Task<PhotoResult> PutAsync(RSipeDbContext database) =>
        new PhotoOrchestrator(
                database,
                new PhotoFiles(_app.PhotoFolder),
                TimeProvider.System,
                new RequestLimits(TimeProvider.System),
                new ProductLookups(new FakeProductSource(), new ProductCache(TimeProvider.System), new RequestLimits(TimeProvider.System), NullLogger<ProductLookups>.Instance),
                () => long.MaxValue)
            .PutAsync(_recipe, PhotoKind.Dish, PhotoKit.Body(), _member, admin: false, Token);

    [Fact]
    public async Task Put_TheRowCannotBeSaved_RemovesTheNewFiles_AndTheErrorReachesTheCaller()
    {
        await using var database = _app.NewContext(new BeforeSave(() => throw new DbUpdateException("The disk is full.", new IOException("disk full"))));

        await Assert.ThrowsAsync<DbUpdateException>(() => PutAsync(database));

        Assert.Empty(Files());
        Assert.Equal(0, await _app.WithDatabaseAsync(verify => verify.RecipePhotos.CountAsync(Token)));
        Assert.Equal(0, await _app.WithDatabaseAsync(verify => verify.Recipes.Select(r => r.ContentStamp).SingleAsync(Token)));
    }

    [Fact]
    public async Task Put_TwoFirstUploadsOfOneKindAtOnce_BothSucceed_AndTheRecipeKeepsOneRow()
    {
        var firstIsSaving = new TaskCompletionSource();
        using var release = new ManualResetEventSlim();
        await using var first = _app.NewContext(new BeforeSave(() =>
        {
            firstIsSaving.TrySetResult();
            release.Wait(Limit);
        }));
        await using var second = _app.NewContext();

        // Task.Run: the first upload blocks its thread in the interceptor.
        var firstPut = Task.Run(() => PutAsync(first), Token);
        await firstIsSaving.Task.WaitAsync(Limit, Token);
        var secondPut = Task.Run(() => PutAsync(second), Token);
        // Without the upload's transaction, the second upload now looks for the row, finds none and adds its own. With it, the second waits at BEGIN IMMEDIATE.
        await Task.Delay(300, Token);
        release.Set();
        var results = await Task.WhenAll(firstPut, secondPut);

        Assert.All(results, result => Assert.Equal(PhotoOutcome.Ok, result.Outcome));
        var rows = await _app.WithDatabaseAsync(verify => verify.RecipePhotos.ToArrayAsync(Token));
        Assert.Equal(results[1].Photo!.Name, Assert.Single(rows).FileName);
        Assert.Equal(2, await _app.WithDatabaseAsync(verify => verify.Recipes.Select(r => r.ContentStamp).SingleAsync(Token)));
    }

    [Fact]
    public async Task Sweep_TheDatabaseFails_LogsAnErrorAndDoesNotThrow()
    {
        // No migration ran for this factory, so the sweep's query fails: there is no RecipePhotos table.
        await using var unmigrated = new AppFactory();
        var sweep = unmigrated.Services.GetRequiredService<PhotoSweepService>();

        await sweep.SweepOnceAsync(Token);

        Assert.Contains(unmigrated.Logs.Lines, line => line.StartsWith("Error ", StringComparison.Ordinal) && line.Contains("Photo sweep failed", StringComparison.Ordinal));
    }

    [Fact]
    public async Task Sweep_TheAppIsStopping_PassesTheCancellationOn()
    {
        using var cancelled = new CancellationTokenSource();
        await cancelled.CancelAsync();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => _app.Services.GetRequiredService<PhotoSweepService>().SweepOnceAsync(cancelled.Token));
        Assert.DoesNotContain(_app.Logs.Lines, line => line.Contains("Photo sweep failed", StringComparison.Ordinal));
    }
}
