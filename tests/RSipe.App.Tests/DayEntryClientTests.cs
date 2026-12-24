using System.Net;
using System.Net.Http.Json;
using Microsoft.Extensions.Logging.Abstractions;
using RSipe.App.Tests.Support;
using RSipe.App.Week;
using RSipe.Client.Services;
using RSipe.DAL.Entities;
using RSipe.Lib;
using RSipe.Lib.Week;

namespace RSipe.App.Tests;

/// <summary>
/// The Undo of a ready-to-eat item or a note: how the client reports it, how long the server holds a removed entry, and
/// the markup of the "+" sheet (R26), which is read as text as the client has no component tests.
/// </summary>
public sealed class DayEntryClientTests
{
    private static readonly DayEntry Entry = new(9, null, new DateOnly(2026, 12, 8), "Takeaway", null, false);

    private static DayEntryApi Api(HttpResponseMessage answer) =>
        new(new HttpClient(new FixedHandler(answer)) { BaseAddress = new Uri("http://localhost") }, NullLogger<DayEntryApi>.Instance, RecipeKit.Status());

    [Fact]
    public async Task AnUndoThatSaved_RaisesUndone()
    {
        var api = Api(new HttpResponseMessage(HttpStatusCode.OK) { Content = JsonContent.Create(Entry, RSipeJsonContext.Default.DayEntry) });
        var raised = 0;
        api.Undone += () => raised++;

        Assert.True((await api.RestoreAsync(9)).IsOk);
        Assert.Equal(1, raised);
    }

    [Theory]
    [InlineData(HttpStatusCode.NoContent, true)]
    [InlineData(HttpStatusCode.NotFound, true)]
    [InlineData(HttpStatusCode.InternalServerError, false)]
    public async Task UndoOfANewNote_IsDoneWhenTheNoteIsGone(HttpStatusCode status, bool done)
    {
        var api = Api(new HttpResponseMessage(status));
        var raised = 0;
        api.Undone += () => raised++;

        Assert.Equal(done, (await api.UndoAddAsync(9)).IsOk);
        Assert.Equal(done ? 1 : 0, raised);
    }

    [Fact]
    public void ARemovedEntry_IsHeldUntilTheTimeIsUp_AndTakenOnce()
    {
        var clock = new TestClock();
        var removals = new DayEntryRemovals(clock);
        removals.Add(new DayEntryRow { Id = 4 });
        removals.Add(new DayEntryRow { Id = 5 });

        clock.Advance(DayEntryRemovals.Held - TimeSpan.FromSeconds(1));
        Assert.NotNull(removals.Find(4));
        Assert.True(removals.Take(5));
        Assert.False(removals.Take(5));

        clock.Advance(TimeSpan.FromSeconds(1));
        Assert.Null(removals.Find(4));
    }

    [Fact]
    public void TheAddSheet_ShowsReadyItemsAboveTheRecipes_AndOnlyWhenThereAreSome()
    {
        var sheet = File.ReadAllText(Path.Combine(Repository.Root(), "src", "RSipe.Client", "Components", "WeekAddSheet.razor"));

        var ready = sheet.IndexOf("week-ready-title", StringComparison.Ordinal);
        var recipes = sheet.IndexOf("class=\"pick-list\"", StringComparison.Ordinal);
        Assert.True(ready > 0 && recipes > ready, "The ready-to-eat items stand above the recipes.");
        Assert.Contains("@if (ShownReady is { Length: > 0 } ready)", sheet, StringComparison.Ordinal);
        // A failed read of the items leaves the recipes and their line alone.
        Assert.Contains("Task.WhenAll(LoadAsync(), LoadReadyAsync())", sheet, StringComparison.Ordinal);
        Assert.Contains("else if (result.IsOk && !_disposed)", sheet, StringComparison.Ordinal);
    }

    private sealed class FixedHandler(HttpResponseMessage answer) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) => Task.FromResult(answer);
    }
}
