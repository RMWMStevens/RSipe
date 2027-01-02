using System.Net;
using Microsoft.Extensions.Logging.Abstractions;
using RSipe.App.Tests.Support;
using RSipe.Client.Services;
using RSipe.Lib.Accounts;
using RSipe.Lib.Recipes;
using RSipe.Lib.Shopping;

namespace RSipe.App.Tests;

/// <summary>What only this device has (docs/features/offline-drafts.md): the form as kept, the recipe the pages show of it, and the ingredient list.</summary>
public sealed class DeviceRecipeTests
{
    private static RecipeDraft Draft()
    {
        var draft = new RecipeDraft { Name = "Soup", YieldText = "4", Language = "en" };
        draft.Lines.Add(new LineDraft { AmountText = "200", Unit = Unit.Gram, NewName = "Lentils", Note = "red" });
        draft.Steps.Add(new StepDraft { Text = "Boil.", MinutesText = "20" });
        draft.Steps.Add(new StepDraft { Text = "Blend.", MinutesText = "half" });
        var variation = new VariationDraft { Name = "Without" };
        variation.Changes.Add(new ChangeDraft(VariationChangeKind.LeaveOut, draft.Lines[0], null));
        variation.Steps.Add(new VariationStepDraft(new StepDraft { Text = "Mash." }, draft.Steps[1], null));
        draft.Variations.Add(variation);
        return draft;
    }

    [Fact]
    public void StoredForm_AfterAReload_KeepsTheTextsAsTypedAndTheLinks()
    {
        var store = RecipeKit.Device(out var storage);
        store.Put(new DeviceRecipe { Id = -1, Form = StoredForm.Of(Draft()) });

        var draft = RecipeKit.Device(storage).Find(-1)!.Form.ToDraft();

        Assert.Equal("half", draft.Steps[1].MinutesText);
        Assert.Same(draft.Lines[0], draft.Variations[0].Changes[0].From);
        Assert.Same(draft.Steps[1], draft.Variations[0].Steps[0].Replaces);
        Assert.Null(draft.Variations[0].Steps[0].After);
    }

    [Fact]
    public void StoredForm_AfterAReload_KeepsThePickedSeasons()
    {
        var store = RecipeKit.Device(out var storage);
        var draft = Draft();
        draft.Seasons = RecipeSeasons.Summer | RecipeSeasons.Christmas;
        store.Put(new DeviceRecipe { Id = -1, Form = StoredForm.Of(draft) });

        Assert.Equal(draft.Seasons, RecipeKit.Device(storage).Find(-1)!.Form.ToDraft().Seasons);
    }

    [Fact]
    public void StoredForm_AfterAReload_KeepsThePickedStyleAndSpice()
    {
        var store = RecipeKit.Device(out var storage);
        var draft = Draft();
        draft.Style = RecipeStyle.Fancy;
        draft.Spice = RecipeSpice.Hot;
        store.Put(new DeviceRecipe { Id = -1, Form = StoredForm.Of(draft) });

        var kept = RecipeKit.Device(storage).Find(-1)!.Form.ToDraft();
        Assert.Equal(RecipeStyle.Fancy, kept.Style);
        Assert.Equal(RecipeSpice.Hot, kept.Spice);
    }

    // A form that an older app kept has no season at all: the recipe's own stay.
    [Theory]
    [InlineData(null, RecipeSeasons.Winter)]
    [InlineData(RecipeSeasons.None, RecipeSeasons.None)]
    [InlineData(RecipeSeasons.Summer, RecipeSeasons.Summer)]
    public void Remembered_ForARecipeWithAWaitingEdit_ShowsTheSeasonsOfTheForm_OrTheRecipesWhenItHasNone(RecipeSeasons? kept, RecipeSeasons shown)
    {
        var store = RecipeKit.Device(out var storage);
        var save = new RecipeSave("Soup", null, RecipeTypes.Dinner, 4, YieldUnit.People, null, StepLayout.OneList, SourceKind.Own, null, null, null, 3, [], [], Seasons: kept);
        store.Put(new DeviceRecipe { Id = 7, Form = StoredForm.Of(Draft()) with { Seasons = kept }, Queued = save, Version = 3 });
        var memory = new RecipeMemory();
        memory.Put(RecipeKit.Details(7, version: 3) with { Seasons = RecipeSeasons.Winter }, memory.Generation);
        var copies = new RecipeCopies(null!, null!, new RecipeListStore(storage), null!, memory, RecipeKit.Account(storage), store);

        Assert.Equal(shown, copies.Remembered(7)!.Seasons);
    }

    // The same for the two tags: a form that an older app kept has no tag, so the recipe's own stay.
    [Theory]
    [InlineData(null, null, RecipeStyle.Fancy, RecipeSpice.Hot)]
    [InlineData(RecipeStyle.None, RecipeSpice.None, RecipeStyle.None, RecipeSpice.None)]
    [InlineData(RecipeStyle.Easy, RecipeSpice.Mild, RecipeStyle.Easy, RecipeSpice.Mild)]
    public void Remembered_ForARecipeWithAWaitingEdit_ShowsTheTagsOfTheForm_OrTheRecipesWhenItHasNone(
        RecipeStyle? keptStyle, RecipeSpice? keptSpice, RecipeStyle shownStyle, RecipeSpice shownSpice)
    {
        var store = RecipeKit.Device(out var storage);
        var save = new RecipeSave("Soup", null, RecipeTypes.Dinner, 4, YieldUnit.People, null, StepLayout.OneList, SourceKind.Own, null, null, null, 3, [], [],
            Style: keptStyle, Spice: keptSpice);
        store.Put(new DeviceRecipe { Id = 7, Form = StoredForm.Of(Draft()) with { Style = keptStyle, Spice = keptSpice }, Queued = save, Version = 3 });
        var memory = new RecipeMemory();
        memory.Put(RecipeKit.Details(7, version: 3) with { Style = RecipeStyle.Fancy, Spice = RecipeSpice.Hot }, memory.Generation);
        var copies = new RecipeCopies(null!, null!, new RecipeListStore(storage), null!, memory, RecipeKit.Account(storage), store);

        var shown = copies.Remembered(7)!;
        Assert.Equal(shownStyle, shown.Style);
        Assert.Equal(shownSpice, shown.Spice);
    }

    [Fact]
    public async Task GetAsync_ForANegativeId_ShowsTheKeptFormAsTheMembersDraft_WithoutACall()
    {
        var store = RecipeKit.Device(out var storage);
        store.Put(new DeviceRecipe { Id = -1, Form = StoredForm.Of(Draft()), Queued = null });
        var copies = new RecipeCopies(null!, null!, new RecipeListStore(storage), null!, new RecipeMemory(), RecipeKit.Account(storage), store);

        var result = await copies.GetAsync(-1);

        var recipe = result.Value!;
        Assert.True(recipe is { IsDraft: true, IsMine: true, Name: "Soup", YieldAmount: 4, ReadyInMinutes: 20 });
        Assert.Equal("red", Assert.Single(recipe.Ingredients).Note);
        Assert.Equal(2, recipe.Steps.Count);
        Assert.Equal(1, Assert.Single(recipe.Variations).Steps[0].ReplacesStep);
        Assert.Equal(ApiOutcome.NotFound, (await copies.GetAsync(-2)).Outcome);
    }

    [Fact]
    public void Remembered_ForARecipeWithAWaitingEdit_ShowsTheEdit()
    {
        var store = RecipeKit.Device(out var storage);
        var save = new RecipeSave("Soup", null, RecipeTypes.Dinner, 4, YieldUnit.People, null, StepLayout.OneList, SourceKind.Own, null, null, null, 3, [], []);
        store.Put(new DeviceRecipe { Id = 7, Form = StoredForm.Of(Draft()), Queued = save, Version = 3 });
        var memory = new RecipeMemory();
        memory.Put(RecipeKit.Details(7, version: 3, name: "Old soup"), memory.Generation);
        var copies = new RecipeCopies(null!, null!, new RecipeListStore(storage), null!, memory, RecipeKit.Account(storage), store);

        var shown = copies.Remembered(7);

        Assert.Equal("Soup", shown?.Name);
        // The stamp that says the device laid its edit over the server's recipe (DeviceView.Waiting).
        Assert.Equal(-1, shown?.ContentStamp);
        Assert.Equal(3, shown?.Version);
    }

    [Theory]
    [InlineData(false, 1)]
    [InlineData(true, 0)]
    public void Remembered_ForARecipeWithAWaitingEdit_KeepsTheShopDataAndWhatOthersAddedWhileItFits(bool lineAdded, int contributed)
    {
        var draft = new RecipeDraft { Name = "Soup", YieldText = "4", Language = "en" };
        if (lineAdded)
        {
            draft.Lines.Add(new LineDraft { AmountText = "1", Unit = Unit.Gram, Ingredient = new IngredientName(2, null, null, "Salt", null) });
        }
        var lentils = new IngredientName(1, null, null, "Lentils", null);
        draft.Lines.Add(new LineDraft { AmountText = "200", Unit = Unit.Gram, Ingredient = lentils });
        var store = RecipeKit.Device(out var storage);
        var save = new RecipeSave("Soup", null, RecipeTypes.Dinner, 4, YieldUnit.People, null, StepLayout.OneList, SourceKind.Own, null, null, null, 3, [], []);
        store.Put(new DeviceRecipe { Id = 7, Form = StoredForm.Of(draft), Queued = save, Version = 3 });
        var server = RecipeKit.Details(7, version: 3) with
        {
            Ingredients = [new RecipeIngredientLine(200, Unit.Gram, lentils, null, null, false, IsStaple: true)],
            ContributedVariations = [new ContributedVariation(1, "Ben", false, false, false, new RecipeVariation("Hot", [], []), [])],
        };
        var memory = new RecipeMemory();
        memory.Put(server, memory.Generation);
        var copies = new RecipeCopies(null!, null!, new RecipeListStore(storage), null!, memory, RecipeKit.Account(storage), store);

        var shown = copies.Remembered(7)!;

        Assert.True(shown.Ingredients[^1].IsStaple);
        Assert.Equal(contributed, shown.ContributedVariations.Count);
    }

    [Fact]
    public async Task GetAsync_ForARecipeGoneFromTheServer_ShowsWhatTheDeviceKeeps()
    {
        var store = RecipeKit.Device(out var storage);
        store.Put(new DeviceRecipe { Id = 7, Form = StoredForm.Of(Draft()), Problem = DeviceProblem.Gone });
        var copies = new RecipeCopies(null!, null!, new RecipeListStore(storage), null!, new RecipeMemory(), RecipeKit.Account(storage), store);

        var result = await copies.GetAsync(7);

        Assert.Equal("Soup", result.Value?.Name);
    }

    [Fact]
    public void OnlyHere_AnotherMembersRecipeThatIsGone_IsNeverTheMembersDraft()
    {
        var kit = new OutboxKit();
        var save = new RecipeSave("Soup", null, RecipeTypes.Dinner, 4, YieldUnit.People, null, StepLayout.OneList, SourceKind.Own, null, null, null, 3, [], []);
        kit.Editor.Load(RecipeKit.Details(7) with { IsMine = false, AuthorName = "Mia" });
        kit.Outbox.Keep(7, save, StoredForm.Of(Draft()), 3, true, null);
        var kept = kit.Store.Find(7)!;
        kept.Problem = DeviceProblem.Gone;
        kit.Store.Put(kept);

        // Read again from storage, as after a reload.
        var card = Assert.Single(DeviceView.OnlyHere(RecipeKit.Device(kit.Storage).All));

        Assert.Equal((false, false, "Mia"), (card.IsMine, card.IsDraft, card.AuthorName));
        Assert.Empty(RecipeOwnerFilter.Apply([card], RecipeOwner.Mine));
    }

    [Fact]
    public void KeepTyping_OfAnotherMembersRecipe_RemembersWhoseItIs()
    {
        var kit = new OutboxKit();
        kit.Editor.Load(RecipeKit.Details(7) with { IsMine = false, AuthorName = "Mia" });
        kit.Editor.Draft!.Name = "Typed";

        kit.Outbox.KeepTyping();

        Assert.NotNull(kit.Store.Find(7)?.Other);
    }

    [Fact]
    public void Clear_DropsTheTextSetAsideAsUnreadableToo()
    {
        var store = RecipeKit.Device(out var storage);
        storage.Set(DeviceRecipeStore.Key, "{not json");
        Assert.Empty(store.All);
        Assert.Equal("{not json", storage.Get(DeviceRecipeStore.UnreadableKey));

        store.Clear();

        Assert.Equal("", storage.Get(DeviceRecipeStore.UnreadableKey));
    }

    [Fact]
    public async Task IngredientsAsync_WithoutAConnection_GivesTheKeptList()
    {
        var kept = new KeptIngredients(new FakeStorage());
        var server = new OutboxKit.FakeServer();
        var http = FakeFetch.Client(server);
        var status = new OutboxKit.FakeStatus { Unreachable = true };
        kept.Keep([new IngredientName(1, "linzen", null, "lentils", null)]);
        var api = new RecipeApi(http, NullLogger<RecipeApi>.Instance, new RecipeMemory(), RecipeKit.Eating(http), status, kept);

        var result = await api.IngredientsAsync();

        Assert.True(result is { Outcome: ApiOutcome.Ok, FromCopy: true });
        Assert.Equal("lentils", Assert.Single(result.Value!).NameEn);
    }

    [Fact]
    public async Task SessionEnd_ForgetsTheUnsentRecipesAndTheIngredientList()
    {
        var store = RecipeKit.Device(out var storage);
        var kept = new KeptIngredients(storage);
        store.Put(new DeviceRecipe { Id = -1, Form = StoredForm.Of(Draft()) });
        kept.Keep([new IngredientName(1, "linzen", null, null, null)]);

        await RecipeKit.Account(storage, kept).SignedOutAsync();

        Assert.Empty(store.All);
        Assert.Null(kept.Ingredients);
        Assert.Null(kept.InMemory);
    }

    [Fact]
    public void SignedIn_AsAnotherMemberWithoutASignOut_ForgetsTheLastOnesUnsentRecipesAndIngredients()
    {
        var store = RecipeKit.Device(out var storage);
        var kept = new KeptIngredients(storage);
        var account = RecipeKit.Account(storage, kept);
        account.SignedIn(new Me(7, "Ann", "ann@example.com", UserRole.Member));
        store.Put(new DeviceRecipe { Id = -1, Form = StoredForm.Of(Draft()) });
        kept.Keep([new IngredientName(1, "linzen", null, null, null)]);

        account.SignedIn(new Me(7, "Ann", "ann@example.com", UserRole.Member));
        Assert.Single(store.All);
        Assert.NotNull(kept.InMemory);
        account.SignedIn(new Me(8, "Ben", "ben@example.com", UserRole.Member));

        Assert.Empty(store.All);
        Assert.Null(kept.InMemory);
    }

    [Fact]
    public void Rename_KeepsThePickUnderTheServersId()
    {
        var storage = new FakeStorage();
        new ShoppingStore(storage).Set(-1, 4);

        new ShoppingStore(storage).Rename(-1, 41);

        Assert.Equal(41, Assert.Single(new ShoppingStore(storage).Picks).RecipeId);
    }

    [Fact]
    public void Holds_SameRecipeReopened_DoesNotMatchTheOldDraft()
    {
        var editor = new RecipeEditor();
        editor.Load(RecipeKit.Details(7));
        var old = editor.Draft!;

        editor.Close();
        editor.Load(RecipeKit.Details(7));

        Assert.True(editor.Holds(7));
        Assert.False(editor.HoldsDraft(old));
        Assert.False(editor.Holds(7, old));
        Assert.True(editor.Holds(7, editor.Draft!));
    }

    [Fact]
    public void FollowSent_RecipeSentByAnotherTab_MovesThePickAndTheEditor()
    {
        var storage = new FakeStorage();
        var list = new ShoppingStore(storage);
        list.Set(-1, 4);
        var editor = new RecipeEditor();
        editor.StartNew();
        editor.KeptAs(-1);

        list.FollowSent(id => id == -1 ? 41 : null);
        editor.FollowSent(id => id == -1 ? 41 : null);

        Assert.Equal(41, Assert.Single(list.Picks).RecipeId);
        Assert.True(editor.Holds(41));
        Assert.Equal(1, editor.Version);
    }
}
