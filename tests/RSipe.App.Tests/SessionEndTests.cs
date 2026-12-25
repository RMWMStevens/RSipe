using Microsoft.Extensions.Logging.Abstractions;
using RSipe.App.Tests.Support;
using RSipe.Client.Services;
using RSipe.Lib.Accounts;
using RSipe.Lib.AtHome;
using RSipe.Lib.Cooking;
using RSipe.Lib.Food;
using RSipe.Lib.Ingredients;
using RSipe.Lib.Recipes;
using RSipe.Lib.Shopping;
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
    private readonly CookingStore _cooking;
    private readonly ShoppingStore _shopping;
    private readonly RecipeSearchState _search = new();
    private readonly FindSearchState _find = new();
    private readonly FoodRulesStore _food = new();
    private readonly FakeRecipeCopies _copyBackend = new();
    private readonly RecipeCopyStore _copies;
    private readonly RecipeMemory _memory = new();
    private readonly KeptIngredients _ingredients;
    private readonly KeptAtHome _atHome;
    private readonly FakePhotoFiles _photoFiles = new();
    private readonly PendingPhotoStore _photos;
    private readonly FakeNotifications _notifications = new();
    private readonly ShortMessages _messages = new();
    private readonly AccountStore _account;
    private readonly GuestRulesStore _guestRules = new();

    public SessionEndTests()
    {
        _list = new RecipeListStore(_storage);
        _timers = new StepTimerService(_storage, NullLogger<StepTimerService>.Instance);
        _cooking = new CookingStore(_storage);
        _shopping = new ShoppingStore(_storage);
        _copies = new RecipeCopyStore(_copyBackend, NullLogger<RecipeCopyStore>.Instance);
        _ingredients = new KeptIngredients(_storage);
        _atHome = new KeptAtHome(_storage);
        _photos = new PendingPhotoStore(_storage, _photoFiles);
        _account = new AccountStore(_storage, _list, _editor, _timers, _cooking, _search, _find, _food, _guestRules, _shopping, _copies, _memory,
            new EatingChoice(_storage, _food, _list, _search, _find), RecipeKit.Device(_storage), _ingredients, _atHome, _photos, _notifications, _messages);
    }

    [Theory]
    [InlineData(true, 1)]
    [InlineData(false, 0)]
    public async Task SignedOutAsync_KeepsUnsentWork_OnlyWhenTheSessionEndedByItself(bool keepUnsent, int left)
    {
        _account.SignedIn(new Me(7, "Ann", "ann@example.com", UserRole.Member));
        var device = RecipeKit.Device(_storage);
        device.Put(new DeviceRecipe { Id = -1, Form = StoredForm.Of(new RecipeDraft { Name = "Soup" }) });
        await _photos.KeepAsync(-1, 7, "1", 800, 600);

        await _account.SignedOutAsync(keepUnsent);

        // Set aside: nobody signed in sees it.
        Assert.Empty(device.All);
        _account.SignedIn(new Me(7, "Ann", "ann@example.com", UserRole.Member));
        Assert.Equal(left, device.All.Count);
        Assert.Equal(left, _photos.All.Count);
        Assert.Equal(left, _photoFiles.Kept.Count);
    }

    [Fact]
    public async Task SignedIn_AsAnotherMember_DropsTheWorkThatWasSetAside()
    {
        _account.SignedIn(new Me(7, "Ann", "ann@example.com", UserRole.Member));
        var device = RecipeKit.Device(_storage);
        device.Put(new DeviceRecipe { Id = -1, Form = StoredForm.Of(new RecipeDraft { Name = "Soup" }) });
        await _photos.KeepAsync(-1, 7, "1", 800, 600);
        await _account.SessionEndedAsync();

        _account.SignedIn(new Me(8, "Ben", "ben@example.com", UserRole.Member));
        _account.SignedIn(new Me(7, "Ann", "ann@example.com", UserRole.Member));

        Assert.Empty(device.All);
        Assert.Empty(_photos.All);
        Assert.Empty(_photoFiles.Kept);
    }

    [Fact]
    public async Task SessionEndedAsync_ForgetsTheIngredientListInMemory()
    {
        _account.SignedIn(new Me(7, "Ann", "ann@example.com", UserRole.Member));
        _ingredients.Keep([new IngredientName(1, "linzen", null, null, null)]);

        await _account.SessionEndedAsync();

        Assert.Null(_ingredients.InMemory);
        Assert.Null(_ingredients.Ingredients);
    }

    [Fact]
    public async Task SessionEndedAsync_ForgetsTheKeptAtHomeList()
    {
        _account.SignedIn(new Me(7, "Ann", "ann@example.com", UserRole.Member));
        _atHome.Keep(new AtHomeList(null, null,
            [new AtHomeItem(1, new IngredientName(1, "zalm", null, null, null), null, 2, new PackSize(250, Unit.Gram), true)]));

        await _account.SessionEndedAsync();

        Assert.Null(_atHome.List);
        Assert.Equal("", _storage.Get(KeptAtHome.Key));
    }

    [Fact]
    public async Task SessionEndedAsync_RaisesTheKeptAtHomeGeneration()
    {
        // An answer to a list read that started before the clear is not kept: the generation has moved on.
        _account.SignedIn(new Me(7, "Ann", "ann@example.com", UserRole.Member));
        var before = _atHome.Generation;

        await _account.SessionEndedAsync();

        Assert.Equal(before + 1, _atHome.Generation);
    }

    // Another open tab reads this copy before each of its writes, so it changes before the drafts do.
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task SignedOutAsync_WritesThatNobodyIsSignedInBeforeItTouchesTheDrafts(bool keepUnsent)
    {
        _account.SignedIn(new Me(7, "Ann", "ann@example.com", UserRole.Member));
        RecipeKit.Device(_storage).Put(new DeviceRecipe { Id = -1, Form = StoredForm.Of(new RecipeDraft { Name = "Soup" }) });
        var writes = new List<string>();
        _storage.OnSet = (key, value) => writes.Add(key == "rsipe.account" ? value : key);

        await _account.SignedOutAsync(keepUnsent);

        Assert.Equal("out-uncleared", writes[0]);
        Assert.Equal(1, _notifications.Closed);
    }

    [Fact]
    public void SignedIn_AsAnotherMember_WritesWhoItIsBeforeItTouchesTheDrafts_AndClosesTheNotifications()
    {
        _account.SignedIn(new Me(7, "Ann", "ann@example.com", UserRole.Member));
        var writes = new List<string>();
        _storage.OnSet = (key, value) => writes.Add(key == "rsipe.account" ? value : key);

        _account.SignedIn(new Me(8, "Ben", "ben@example.com", UserRole.Member));

        Assert.Equal("in\nMember\n8\nBen", writes[0]);
        Assert.Equal(1, _notifications.Closed);
    }

    [Fact]
    public void SignedIn_AsTheSameMember_KeepsTheNotifications()
    {
        _account.SignedIn(new Me(7, "Ann", "ann@example.com", UserRole.Member));
        _account.SignedIn(new Me(7, "Annie", "ann@example.com", UserRole.Admin));

        Assert.Equal(0, _notifications.Closed);
    }

    private void FillSearch()
    {
        _search.Text = "kip";
        _find.Text = "dal";
        _find.All = [new RecipeSummary(5, "Ben's lentil dal", RecipeTypes.Dinner, 30, "Ben", false, false)];
        _search.Cook = new Cook(4, "Bas");
        _search.Types = RecipeTypes.Dinner;
        _search.Seasons = RecipeSeasons.Summer;
        _search.ReadyMax = 30;
        _search.ReadyMin = 15;
        _search.SearchOpen = true;
        _search.Fits = true;
        _search.Status = RecipeStatus.Draft;
        _search.Waiting = true;
        _search.With.Add(new IngredientName(1, "kipfilet", null, null, null));
        _search.Without.Add(new IngredientName(2, "champignons", null, null, null));
        _search.SpiceMax = RecipeSpice.Medium;
        _search.Style = RecipeStyle.Fancy;
        _search.RatingMin = 4;
        _search.Sources.Add(SourceKind.Website);
        _search.Diet = DietLevel.Vegan;
        _search.WithoutAllergens = Allergens.Milk;
        _search.LastCooked = LastCooked.Never;
        _search.Corrections = [new SearchCorrection("kip", ["kipfilet"])];
        _search.Results = [new RecipeSummary(3, "Ann's secret draft", RecipeTypes.Dinner, 30, "Ann", true, true)];
    }

    private void AssertSearchForgotten()
    {
        Assert.Equal("", _search.Text);
        Assert.Equal("", _find.Text);
        Assert.Null(_find.All);
        Assert.Null(_search.Cook);
        Assert.Equal(RecipeTypes.None, _search.Types);
        Assert.Equal(RecipeSeasons.None, _search.Seasons);
        Assert.Null(_search.ReadyMax);
        Assert.Null(_search.ReadyMin);
        Assert.False(_search.SearchOpen);
        Assert.False(_search.Fits);
        Assert.Equal(RecipeStatus.Any, _search.Status);
        Assert.False(_search.Waiting);
        Assert.Empty(_search.With);
        Assert.Empty(_search.Without);
        Assert.Equal(RecipeSpice.None, _search.SpiceMax);
        Assert.Equal(RecipeStyle.None, _search.Style);
        Assert.Null(_search.RatingMin);
        Assert.Empty(_search.Sources);
        Assert.Null(_search.Diet);
        Assert.Equal(Allergens.None, _search.WithoutAllergens);
        Assert.Equal(LastCooked.Any, _search.LastCooked);
        Assert.Empty(_search.Corrections);
        Assert.Null(_search.Results);
    }

    [Fact]
    public async Task SignedOutAsync_ForgetsTheGuestRules()
    {
        _guestRules.OpenFromFilters(3, new RSipe.Lib.Food.GuestRules(RSipe.Lib.Ingredients.DietLevel.Vegan, default, []));
        _guestRules.Opened(3, GuestRulesStore.FiltersMarker);

        await _account.SignedOutAsync();

        Assert.Null(_guestRules.RulesOf(3, GuestRulesStore.FiltersMarker));
        Assert.Null(_guestRules.MarkerOf(3));
    }

    [Fact]
    public async Task SignedOutAsync_ForgetsWhoIsEating()
    {
        // The account store's own choice writes the same key.
        _storage.Set("rsipe.eating", "u4,7");
        _account.SignedIn(new Me(7, "Ann", "ann@example.com", UserRole.Member));

        await _account.SignedOutAsync();

        Assert.Equal("", _storage.Get("rsipe.eating"));
    }

    [Fact]
    public async Task SignedOutAsync_ForgetsTheKeptCookingPlaces()
    {
        _account.SignedIn(new Me(7, "Ann", "ann@example.com", UserRole.Member));
        _cooking.Begin(3, 1, 4, 0);
        Assert.NotNull(_cooking.Find(3, 1, 0));

        await _account.SignedOutAsync();

        Assert.Null(_cooking.Find(3, 1, 0));
        Assert.Empty(CookingText.Decode(_storage.Get("rsipe.cooking"), DateTimeOffset.UtcNow));
    }

    [Fact]
    public async Task SignedOutAsync_ForgetsTheShoppingListAndItsMovedStaples()
    {
        _account.SignedIn(new Me(7, "Ann", "ann@example.com", UserRole.Member));
        _shopping.Set(3, 4);
        _shopping.MoveStaple(9);
        Assert.Equal(1, _shopping.Count);
        var changed = 0;
        _shopping.Changed += () => changed++;

        await _account.SignedOutAsync();

        Assert.Equal(0, _shopping.Count);
        Assert.Empty(_shopping.MovedStaples);
        Assert.Equal(1, changed);
        var kept = ShoppingText.Decode(_storage.Get("rsipe.shopping"));
        Assert.Empty(kept.Picks);
        Assert.Empty(kept.MovedStaples);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task SignedOutAsync_ForgetsTheShortMessage_BeforeTheShoppingList(bool keepUnsent)
    {
        _account.SignedIn(new Me(7, "Ann", "ann@example.com", UserRole.Member));
        _shopping.Set(3, 4);
        _messages.Show(new ShortMessage("Soup removed.") { Button = "Undo" });
        var atClear = _messages.Current;
        _shopping.Changed += () => atClear = _messages.Current;

        await _account.SignedOutAsync(keepUnsent);

        // An Undo still in view while the rest is forgotten would put a recipe back on the cleared list.
        Assert.Null(atClear);
        Assert.Null(_messages.Current);
    }

    [Theory]
    [InlineData(7, true)]
    [InlineData(8, false)]
    public void SignedIn_WithAShortMessage_KeepsItOnlyForTheSameMember(int memberId, bool kept)
    {
        _account.SignedIn(new Me(7, "Ann", "ann@example.com", UserRole.Member));
        _messages.Show("Added.");

        _account.SignedIn(new Me(memberId, "Ben", "ben@example.com", UserRole.Member));

        Assert.Equal(kept, _messages.Current is not null);
    }

    [Fact]
    public async Task SignedOutAsync_ForgetsTheOfflineCopiesOfRecipes()
    {
        _account.SignedIn(new Me(7, "Ann", "ann@example.com", UserRole.Member));
        await _copies.PutAsync(RecipeKit.Details(3, name: "Ann's secret draft"), _copies.Epoch);
        await _copies.KeepPhotoAsync("/api/v1/recipes/3/photos/a", _copies.Epoch);

        await _account.SignedOutAsync();

        Assert.Empty(_copyBackend.Ids);
        Assert.Empty(_copyBackend.Photos);
    }

    [Fact]
    public async Task SignedOutAsync_ForgetsTheListTheEditorTheTimersAndTheSearch()
    {
        var me = new Me(7, "Ann", "ann@example.com", UserRole.Member);
        _account.SignedIn(me);
        _list.Update([new RecipeSummary(3, "Ann's secret draft", RecipeTypes.Dinner, 30, "Ann", true, true)]);
        FillSearch();
        _food.Set(new CheckedFoodRules(
            new FoodRules(DietLevel.Vegan, Allergens.Milk, [new IngredientName(1, "boter", null, null, null)], []),
            new GroupFoodRulePart(4, "Home", DietLevel.Vegetarian, Allergens.Peanuts, [])));
        _editor.StartNew();
        _editor.Draft!.Name = "Half typed";
        _storage.Set(TimersKey, TimerText.Encode(
            [StepTimer.Start(new TimerKey(3, 1, 0), "Ann's secret draft", TimeSpan.FromMinutes(10), DateTimeOffset.UtcNow)]));

        await _account.SignedOutAsync();

        Assert.False(_account.IsSignedIn);
        Assert.Null(_list.Recipes);
        Assert.True(_list.SignedOut);
        Assert.Equal(RecipeListText.SignedOut, _storage.Get(ListKey));
        // The freezer reminder and the notices about invitations and requests of this device are off for the next member.
        Assert.Equal("", _storage.Get("rsipe.reminder"));
        Assert.Equal("", _storage.Get("rsipe.invites"));
        Assert.Equal("", _storage.Get("rsipe.requests"));
        Assert.Null(_editor.Draft);
        Assert.False(_editor.Holds(null));
        Assert.Empty(_timers.Timers);
        Assert.DoesNotContain("secret", _storage.Get(TimersKey));
        Assert.Empty(TimerText.Decode(_storage.Get(TimersKey)));
        AssertSearchForgotten();
        Assert.False(_food.Loaded);
        Assert.False(_food.Checked.Mine.HasRules);
        Assert.Null(_food.Checked.Group);
    }

    [Fact]
    public async Task SignedOutAsync_ForgetsTheRecipesKeptInMemory()
    {
        _memory.Put(RecipeKit.Details(3, name: "Ann's secret draft"), _memory.Generation);

        await _account.SignedOutAsync();

        Assert.Null(_memory.Get(3));
    }

    [Fact]
    public async Task SignedOutAsync_AlsoRemovesADamagedTimerRecord()
    {
        // Step 0 is not a step, so the record is damaged: the app reads no timer, but the text still holds the name.
        var damaged = TimerText.Encode([StepTimer.Start(new TimerKey(3, 0, 0), "Ann's secret draft", TimeSpan.FromMinutes(10), DateTimeOffset.UtcNow)]);
        _storage.Set(TimersKey, damaged);
        Assert.Empty(TimerText.Decode(damaged));

        await _account.SignedOutAsync();

        Assert.DoesNotContain("secret", _storage.Get(TimersKey));
    }

    // The client has no component tests, so the share panel is read as text: each of its calls handles a 401, and the page
    // then shows what it shows for any 401.
    [Fact]
    public void ShareDialog_EachCall_EndsTheSessionOnA401()
    {
        var client = Path.Combine(Repository.Root(), "src", "RSipe.Client");
        var dialog = File.ReadAllText(Path.Combine(client, "Components", "ShareDialog.razor"));
        var page = File.ReadAllText(Path.Combine(client, "Pages", "RecipePage.razor"));

        var calls = System.Text.RegularExpressions.Regex.Count(dialog, @"await Recipes\.");
        Assert.Equal(5, calls);
        Assert.Equal(calls, System.Text.RegularExpressions.Regex.Count(dialog, @"await SignedOutAsync\(result\.Outcome\)"));
        Assert.Matches("<ShareDialog [^>]*OnSessionEnded=\"ShowSignedOut\"", page);
        // The replaced-ingredient note's OK is the page's other call that a component makes.
        Assert.Matches("<ReplacedNotice [^>]*OnSessionEnded=\"ShowSignedOut\"", page);
    }

    [Fact]
    public async Task SessionEndedAsync_WhenAMemberWasSignedIn_ForgetsAndReturnsTrue()
    {
        _account.SignedIn(new Me(7, "Ann", "ann@example.com", UserRole.Member));
        _list.Update([new RecipeSummary(3, "Ann's secret draft", RecipeTypes.Dinner, 30, "Ann", true, true)]);
        FillSearch();

        Assert.True(await _account.SessionEndedAsync());
        Assert.Null(_list.Recipes);
        Assert.False(_account.IsSignedIn);
        AssertSearchForgotten();
    }

    [Theory]
    [InlineData(null, AccountState.Unknown)]
    [InlineData("off", AccountState.Off)]
    [InlineData("out", AccountState.SignedOut)]
    public async Task SessionEndedAsync_WhenNobodyWasSignedIn_ChangesNothing(string? stored, AccountState state)
    {
        if (stored is not null)
        {
            _storage.Set("rsipe.account", stored);
        }

        _account.ReadCache();
        _list.Update([new RecipeSummary(3, "A published recipe", RecipeTypes.Dinner, 30, "Ann", false, false)]);
        _editor.StartNew();
        FillSearch();
        var timers = TimerText.Encode(
            [StepTimer.Start(new TimerKey(3, 1, 0), "A published recipe", TimeSpan.FromMinutes(10), DateTimeOffset.UtcNow)]);
        _storage.Set(TimersKey, timers);
        var changed = 0;
        _account.Changed += () => changed++;

        Assert.False(await _account.SessionEndedAsync());

        Assert.Equal(state, _account.State);
        Assert.NotNull(_list.Recipes);
        Assert.NotNull(_editor.Draft);
        Assert.Equal(timers, _storage.Get(TimersKey));
        Assert.Equal("kip", _search.Text);
        Assert.NotNull(_search.Results);
        Assert.Equal(0, changed);
    }

    [Fact]
    public async Task SignedOutAsync_AtAStartThatKeptACleanSignOut_DoesNotClearTheCopies()
    {
        _storage.Set("rsipe.account", "out");
        _account.ReadCache();
        var calls = _copyBackend.Calls;

        await _account.SignedOutAsync();

        Assert.Equal(calls, _copyBackend.Calls);
        Assert.Equal(AccountState.SignedOut, _account.State);
        Assert.Equal("out", _storage.Get("rsipe.account"));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("off")]
    [InlineData("out-uncleared")]
    public async Task SignedOutAsync_AtAStartThatKeptNoCleanSignOut_ClearsTheCopies(string? stored)
    {
        if (stored is not null)
        {
            _storage.Set("rsipe.account", stored);
        }

        _account.ReadCache();
        await _copies.PutAsync(RecipeKit.Details(3), _copies.Epoch);

        await _account.SignedOutAsync();

        Assert.Empty(_copyBackend.Ids);
        Assert.Equal("out", _storage.Get("rsipe.account"));
    }

    [Fact]
    public async Task SignedOutAsync_WhenTheClearFails_KeepsTheSignOutUnclean_SoTheNextStartClearsAgain()
    {
        _account.SignedIn(new Me(7, "Ann", "ann@example.com", UserRole.Member));
        _copyBackend.Failing = true;

        await _account.SignedOutAsync();

        Assert.Equal(AccountState.SignedOut, _account.State);
        Assert.Equal("out-uncleared", _storage.Get("rsipe.account"));
    }

    [Fact]
    public async Task SignedOutAsync_WhenThePhotoClearFails_KeepsTheSignOutUnclean_SoTheNextStartClearsAgain()
    {
        _account.SignedIn(new Me(7, "Ann", "ann@example.com", UserRole.Member));
        _copyBackend.PhotosFailing = true;

        await _account.SignedOutAsync();

        Assert.Equal(AccountState.SignedOut, _account.State);
        Assert.Equal("out-uncleared", _storage.Get("rsipe.account"));
    }

    [Fact]
    public async Task SignedOutAsync_AfterASignInInTheSameSession_ClearsAgain()
    {
        _storage.Set("rsipe.account", "out");
        _account.ReadCache();
        _account.SignedIn(new Me(7, "Ann", "ann@example.com", UserRole.Member));
        await _copies.PutAsync(RecipeKit.Details(3), _copies.Epoch);

        await _account.SignedOutAsync();

        Assert.Empty(_copyBackend.Ids);
    }

    [Fact]
    public async Task LoginOffAsync_WhenAMemberWasSignedIn_ForgetsTheDeviceAndTheRole()
    {
        _account.SignedIn(new Me(7, "Ann", "ann@example.com", UserRole.Admin));
        _list.Update([new RecipeSummary(3, "Ann's secret draft", RecipeTypes.Dinner, 30, "Ann", true, true)]);
        FillSearch();
        await _copies.PutAsync(RecipeKit.Details(3, name: "Ann's secret draft"), _copies.Epoch);

        await _account.LoginOffAsync();

        Assert.Equal(AccountState.Off, _account.State);
        Assert.Equal(UserRole.Member, _account.Role);
        Assert.False(_account.IsAdmin);
        Assert.Null(_account.Name);
        Assert.Null(_list.Recipes);
        Assert.Empty(_copyBackend.Ids);
        AssertSearchForgotten();
        Assert.Equal("off", _storage.Get("rsipe.account"));
    }

    [Fact]
    public async Task LoginOffAsync_KeepsUnsentWork_ForTheMembersNextSignIn()
    {
        _account.SignedIn(new Me(7, "Ann", "ann@example.com", UserRole.Member));
        var device = RecipeKit.Device(_storage);
        device.Put(new DeviceRecipe { Id = -1, Form = StoredForm.Of(new RecipeDraft { Name = "Soup" }) });
        await _photos.KeepAsync(-1, 7, "1", 800, 600);

        await _account.LoginOffAsync();

        Assert.Empty(device.All);
        _account.SignedIn(new Me(7, "Ann", "ann@example.com", UserRole.Member));
        Assert.Single(device.All);
        Assert.Single(_photos.All);
    }

    [Fact]
    public void SetAside_WithRoomForOneCopyOnly_KeepsTheRecipes()
    {
        var device = RecipeKit.Device(_storage);
        device.Put(new DeviceRecipe { Id = -1, Form = StoredForm.Of(new RecipeDraft { Name = new string('a', 2000) }) });
        _storage.Capacity = _storage.Size + 500;

        device.SetAside(7);
        device.TakeBack(7);

        Assert.Single(device.All);
    }

    [Fact]
    public void TakeBack_WhenTheWriteIsRefused_KeepsThemAside()
    {
        var device = RecipeKit.Device(_storage);
        device.Put(new DeviceRecipe { Id = -1, Form = StoredForm.Of(new RecipeDraft { Name = new string('a', 2000) }) });
        device.SetAside(7);
        var aside = _storage.Get("rsipe.drafts.aside");
        _storage.Refused = "rsipe.drafts";

        device.TakeBack(7);

        Assert.Equal(aside, _storage.Get("rsipe.drafts.aside"));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("off")]
    [InlineData("out")]
    public async Task LoginOffAsync_FromAnyOtherState_ForgetsNothing(string? stored)
    {
        if (stored is not null)
        {
            _storage.Set("rsipe.account", stored);
        }

        _account.ReadCache();
        _list.Update([new RecipeSummary(3, "A published recipe", RecipeTypes.Dinner, 30, "Ann", false, false)]);
        var calls = _copyBackend.Calls;

        await _account.LoginOffAsync();

        Assert.Equal(AccountState.Off, _account.State);
        Assert.NotNull(_list.Recipes);
        Assert.Equal(calls, _copyBackend.Calls);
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
}
