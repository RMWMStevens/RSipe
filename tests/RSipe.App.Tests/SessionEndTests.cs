using Microsoft.Extensions.Logging.Abstractions;
using RSipe.Client.Services;
using RSipe.Lib.Accounts;
using RSipe.Lib.Recipes;
using RSipe.Lib.Timers;

namespace RSipe.App.Tests;

/// <summary>
/// What the app forgets on the device when a session ends: member A's drafts, timers and half-typed
/// recipe must not show to member B on the same device. The client's one place for it is
/// <see cref="AccountStore.SignedOutAsync"/>, run here over a fake browser storage.
/// </summary>
public sealed class SessionEndTests
{
    private const string ListKey = "rsipe.recipes";
    private const string TimersKey = "rsipe.timers";

    private readonly FakeStorage _storage = new();
    private readonly RecipeListStore _list;
    private readonly RecipeEditor _editor = new();
    private readonly StepTimerService _timers;
    private readonly RecipeSearchState _search = new();
    private readonly AccountStore _account;

    public SessionEndTests()
    {
        _list = new RecipeListStore(_storage);
        _timers = new StepTimerService(_storage, NullLogger<StepTimerService>.Instance);
        _account = new AccountStore(_storage, _list, _editor, _timers, _search);
    }

    private void FillSearch()
    {
        _search.Text = "kip";
        _search.Mine = true;
        _search.Cook = new Cook(4, "Bas");
        _search.Types = RecipeTypes.Dinner;
        _search.ReadyMax = 30;
        _search.With.Add(new IngredientName(1, "kipfilet", null, null, null));
        _search.Without.Add(new IngredientName(2, "champignons", null, null, null));
        _search.PanelOpen = true;
        _search.Results = [new RecipeSummary(3, "Ann's secret draft", RecipeTypes.Dinner, 30, "Ann", true, true)];
    }

    private void AssertSearchForgotten()
    {
        Assert.Equal("", _search.Text);
        Assert.False(_search.Mine);
        Assert.Null(_search.Cook);
        Assert.Equal(RecipeTypes.None, _search.Types);
        Assert.Null(_search.ReadyMax);
        Assert.Empty(_search.With);
        Assert.Empty(_search.Without);
        Assert.False(_search.PanelOpen);
        Assert.Null(_search.Results);
    }

    [Fact]
    public async Task SignedOutAsync_ForgetsTheSearch()
    {
        _account.SignedIn(new Me(7, "Ann", "ann@example.com", UserRole.Member));
        FillSearch();

        await _account.SignedOutAsync();

        AssertSearchForgotten();
    }

    [Fact]
    public async Task SessionEndedAsync_WhenAMemberWasSignedIn_ForgetsTheSearch()
    {
        _account.SignedIn(new Me(7, "Ann", "ann@example.com", UserRole.Member));
        FillSearch();

        Assert.True(await _account.SessionEndedAsync());

        AssertSearchForgotten();
    }

    [Fact]
    public async Task SessionEndedAsync_WhenNobodyWasSignedIn_KeepsTheSearch()
    {
        FillSearch();

        Assert.False(await _account.SessionEndedAsync());

        Assert.Equal("kip", _search.Text);
        Assert.NotNull(_search.Results);
    }

    [Fact]
    public void LoginOff_ForgetsTheSearch()
    {
        FillSearch();

        _account.LoginOff();

        AssertSearchForgotten();
    }

    [Fact]
    public async Task SignedOutAsync_ForgetsTheListTheEditorAndTheTimers()
    {
        var me = new Me(7, "Ann", "ann@example.com", UserRole.Member);
        _account.SignedIn(me);
        _list.Update([new RecipeSummary(3, "Ann's secret draft", RecipeTypes.Dinner, 30, "Ann", true, true)]);
        _editor.StartNew();
        _editor.Draft!.Name = "Half typed";
        _storage.Set(TimersKey, TimerText.Encode(
            [StepTimer.Start(new TimerKey(3, 1), "Ann's secret draft", TimeSpan.FromMinutes(10), DateTimeOffset.UtcNow)]));

        await _account.SignedOutAsync();

        Assert.False(_account.IsSignedIn);
        Assert.Null(_list.Recipes);
        Assert.True(_list.SignedOut);
        Assert.Equal(RecipeListText.SignedOut, _storage.Get(ListKey));
        Assert.Null(_editor.Draft);
        Assert.False(_editor.Holds(null));
        Assert.Empty(_timers.Timers);
        Assert.DoesNotContain("secret", _storage.Get(TimersKey));
        Assert.Empty(TimerText.Decode(_storage.Get(TimersKey)));
    }

    [Fact]
    public async Task SignedOutAsync_AlsoRemovesADamagedTimerRecord()
    {
        // Step 0 is not a step, so the record is damaged: the app reads no timer, but the text still holds the name.
        var damaged = TimerText.Encode([StepTimer.Start(new TimerKey(3, 0), "Ann's secret draft", TimeSpan.FromMinutes(10), DateTimeOffset.UtcNow)]);
        _storage.Set(TimersKey, damaged);
        Assert.Empty(TimerText.Decode(damaged));

        await _account.SignedOutAsync();

        Assert.DoesNotContain("secret", _storage.Get(TimersKey));
    }

    [Fact]
    public async Task SessionEndedAsync_WhenAMemberWasSignedIn_ForgetsAndReturnsTrue()
    {
        _account.SignedIn(new Me(7, "Ann", "ann@example.com", UserRole.Member));
        _list.Update([new RecipeSummary(3, "Ann's secret draft", RecipeTypes.Dinner, 30, "Ann", true, true)]);

        Assert.True(await _account.SessionEndedAsync());
        Assert.Null(_list.Recipes);
        Assert.False(_account.IsSignedIn);
    }

    [Theory]
    [InlineData(null, AccountState.Unknown)]
    [InlineData("off", AccountState.Off)]
    [InlineData("out", AccountState.SignedOut)]
    public async Task SessionEndedAsync_WhenNobodyWasSignedIn_ChangesNothing(string? stored, AccountState state)
    {
        if (stored is not null)
            _storage.Set("rsipe.account", stored);

        _account.ReadCache();
        _list.Update([new RecipeSummary(3, "A published recipe", RecipeTypes.Dinner, 30, "Ann", false, false)]);
        _editor.StartNew();
        var timers = TimerText.Encode(
            [StepTimer.Start(new TimerKey(3, 1), "A published recipe", TimeSpan.FromMinutes(10), DateTimeOffset.UtcNow)]);
        _storage.Set(TimersKey, timers);
        var changed = 0;
        _account.Changed += () => changed++;

        Assert.False(await _account.SessionEndedAsync());

        Assert.Equal(state, _account.State);
        Assert.NotNull(_list.Recipes);
        Assert.NotNull(_editor.Draft);
        Assert.Equal(timers, _storage.Get(TimersKey));
        Assert.Equal(0, changed);
    }

    [Fact]
    public async Task SignedOutAsync_ForgetsBeforeTheSignInFormCanShow()
    {
        _account.SignedIn(new Me(7, "Ann", "ann@example.com", UserRole.Member));
        _list.Update([new RecipeSummary(3, "Ann's secret draft", RecipeTypes.Dinner, 30, "Ann", true, true)]);
        _editor.StartNew();
        List<string> seen = [];
        _account.Changed += () => seen.Add($"{_account.State}, list {(_list.Recipes is null ? "empty" : "kept")}, editor {(_editor.Draft is null ? "closed" : "open")}");

        await _account.SignedOutAsync();

        Assert.Equal(["SignedOut, list empty, editor closed"], seen);
    }

    private sealed class FakeStorage : BrowserStorage
    {
        private readonly Dictionary<string, string> _items = [];

        public override string? Get(string key) => _items.GetValueOrDefault(key);

        public override void Set(string key, string value) => _items[key] = value;
    }
}
