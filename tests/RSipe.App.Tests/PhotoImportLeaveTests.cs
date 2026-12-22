using Microsoft.AspNetCore.Components;
using RSipe.Client.Services;

namespace RSipe.App.Tests;

/// <summary>
/// The history after photos were sent from the import page (docs/features/history-after-a-save.md). The browser's history is
/// faked: how it moves in a browser is checked on a running app.
/// </summary>
public sealed class PhotoImportLeaveTests
{
    [Theory]
    // Home, New recipe, Import: the start screen takes the place of the empty New recipe page.
    [InlineData("http://localhost/app/recipes/new", "go -1", "replace ")]
    // Opened from Home (a failed job's "Try again"): back to it.
    [InlineData("http://localhost/app/", "back")]
    // Another page, or not known (a link, a restart): the start screen takes the place of the import page.
    [InlineData("http://localhost/app/recipes/7", "replace ")]
    [InlineData(null, "replace ")]
    public async Task LeavePhotoImport_GivenTheEntryBefore_LeavesNoEmptyNewRecipePageBehind(string? previous, params string[] expected)
    {
        var moves = new List<string>();
        var navigation = new FakeNavigation(moves);

        await navigation.LeavePhotoImportAsync(previous, () => moves.Add("back"), delta =>
        {
            moves.Add($"go {delta}");
            return Task.FromResult(true);
        });

        Assert.Equal(expected, moves);
    }

    private sealed class FakeNavigation : NavigationManager
    {
        private readonly List<string> _moves;

        public FakeNavigation(List<string> moves)
        {
            _moves = moves;
            Initialize("http://localhost/app/", "http://localhost/app/recipes/import");
        }

        protected override void NavigateToCore(string uri, NavigationOptions options) =>
            _moves.Add($"{(options.ReplaceHistoryEntry ? "replace" : "push")} {uri}");
    }
}
