using Microsoft.AspNetCore.Components;
using RSipe.Client.Services;

namespace RSipe.App.Tests;

/// <summary>The history entries of cooking mode: the "All steps" entry, a reload on it, and Close (docs/features/cooking-mode.md).</summary>
public sealed class CookingHistoryTests
{
    private const string RecipeAddress = "recipes/7";
    private readonly FakeNavigation _navigation = new();
    private readonly FakeBrowser _browser = new();

    private CookingHistory NewHistory() => new(_navigation, () => RecipeAddress, _browser);

    [Fact]
    public void Start_OnAKeptOverviewScreenFromTheRecipePage_PushesTheOverviewEntry()
    {
        _navigation.State = CookingStore.FromRecipePage;
        var history = NewHistory();

        history.Start(onOverview: true);

        Assert.True(history.OnOverviewEntry);
        var push = Assert.Single(_navigation.Moves);
        Assert.Equal((false, CookingStore.OverviewFromRecipePage), (push.Replace, push.State));
    }

    [Fact]
    public void Start_AfterAReloadOnTheOverviewEntry_UnderAnotherScreen_TakesTheEntryOffOnce()
    {
        _browser.State = CookingStore.OverviewNotFromRecipePage;
        var history = NewHistory();

        history.Start(onOverview: false);
        // The server's copy opens after the device's: a second Start before any move must not pop again.
        history.Start(onOverview: false);

        Assert.Equal(1, _browser.Backs);
        Assert.False(history.OnOverviewEntry);
    }

    [Fact]
    public void Start_AfterAReloadOnTheOverviewEntry_UnderTheOverviewScreen_TakesTheEntryOver()
    {
        _browser.State = CookingStore.OverviewFromRecipePage;
        var history = NewHistory();

        history.Start(onOverview: true);

        Assert.True(history.OnOverviewEntry);
        Assert.Equal(0, _browser.Backs);
        Assert.Empty(_navigation.Moves);
    }

    [Fact]
    public void Start_AfterAPop_AMoveAllowsTheNextPop()
    {
        _browser.State = CookingStore.OverviewNotFromRecipePage;
        var history = NewHistory();
        history.Start(onOverview: false);

        history.Moved(_navigation.Uri);
        history.Start(onOverview: false);

        Assert.Equal(2, _browser.Backs);
    }

    [Fact]
    public void Moved_OnTheOverviewAddress_TellsTheScreenWhichWayItWent()
    {
        _navigation.State = CookingStore.FromRecipePage;
        var history = NewHistory();
        history.Start(onOverview: true);

        _navigation.State = CookingStore.FromRecipePage;
        var left = history.Moved(_navigation.Uri);
        _navigation.State = CookingStore.OverviewFromRecipePage;
        var entered = history.Moved(_navigation.Uri);
        var same = history.Moved(_navigation.Uri);
        var elsewhere = history.Moved("http://localhost/app/somewhere-else");

        Assert.Equal([HistoryMove.LeftOverview, HistoryMove.EnteredOverview, HistoryMove.None, HistoryMove.None], [left, entered, same, elsewhere]);
    }

    [Fact]
    public void Close_OnTheOverviewAfterStart_GoesBackTwice()
    {
        _navigation.State = CookingStore.FromRecipePage;
        var history = NewHistory();
        history.Start(onOverview: true);

        history.Close();

        Assert.Equal([-2], _browser.Goes);
    }

    [Fact]
    public void Close_OnTheOverviewWithAnotherEntryBefore_PopsItThenReplacesTheCooksEntry()
    {
        _browser.State = CookingStore.OverviewNotFromRecipePage;
        var history = NewHistory();
        history.Start(onOverview: true);

        history.Close();
        Assert.Equal(1, _browser.Backs);
        Assert.Empty(_navigation.Moves);

        // The pop arrives as a move; the entry under it is the cook's.
        _navigation.State = null;
        _browser.State = null;
        history.Moved(_navigation.Uri);

        var replace = Assert.Single(_navigation.Moves);
        Assert.Equal((true, RecipeAddress), (replace.Replace, replace.Uri));
    }

    [Fact]
    public void Close_OnAStepAfterStart_GoesBackOnce()
    {
        _navigation.State = CookingStore.FromRecipePage;
        var history = NewHistory();
        history.Start(onOverview: false);

        history.Close();

        Assert.Equal(1, _browser.Backs);
        Assert.Empty(_navigation.Moves);
    }

    [Fact]
    public void Close_OnATypedAddress_ReplacesTheEntryWithTheRecipePage()
    {
        var history = NewHistory();
        history.Start(onOverview: false);

        history.Close();

        Assert.Equal(0, _browser.Backs);
        var replace = Assert.Single(_navigation.Moves);
        Assert.Equal((true, RecipeAddress), (replace.Replace, replace.Uri));
    }

    [Fact]
    public void Close_Twice_LeavesOnce()
    {
        _navigation.State = CookingStore.FromRecipePage;
        var history = NewHistory();
        history.Start(onOverview: false);

        history.Close();
        history.Close();

        Assert.Equal(1, _browser.Backs);
        Assert.True(history.Closing);
    }

    private sealed class FakeBrowser : ICookingBrowser
    {
        public string? State { get; set; }

        public int Backs { get; private set; }

        public List<int> Goes { get; } = [];

        public string? EntryState() => State;

        public void Back() => Backs++;

        public void Go(int delta) => Goes.Add(delta);
    }

    private sealed class FakeNavigation : NavigationManager
    {
        public FakeNavigation() => Initialize("http://localhost/app/", "http://localhost/app/recipes/7/cook");

        public List<(string Uri, bool Replace, string? State)> Moves { get; } = [];

        public string? State
        {
            get => HistoryEntryState;
            set => HistoryEntryState = value;
        }

        protected override void NavigateToCore(string uri, NavigationOptions options)
        {
            Moves.Add((uri, options.ReplaceHistoryEntry, options.HistoryEntryState));
            HistoryEntryState = options.HistoryEntryState;
        }
    }
}
