using Microsoft.Extensions.Localization;
using RSipe.App.Tests.Support;
using RSipe.Client.Components;
using RSipe.Client.Resources;
using RSipe.Client.Services;
using RSipe.Lib.Recipes;

namespace RSipe.App.Tests;

/// <summary>The recipe actions shared by the phone menus and the wide column.</summary>
public sealed class RecipeActionRowFactoryTests
{
    private static readonly Func<Task> Run = () => Task.CompletedTask;

    [Fact]
    public void Add_PhoneAndWide_KeepTheirOwnNotePosition()
    {
        var phone = Add();
        var wide = Add(wide: true);

        Assert.Equal(["shopping", "week", "note", "added", "variation", "copy"], phone.Select(row => row.Key).ToArray());
        Assert.Equal(["shopping", "week", "added", "variation", "copy", "note"], wide.Select(row => row.Key).ToArray());
    }

    [Fact]
    public void Add_DeviceOnly_ReturnsOnlyShopping()
    {
        var rows = Add(recipe: RecipeKit.Details(-7));

        var row = Assert.Single(rows);
        Assert.Equal("shopping", row.Key);
        Assert.False(row.NeedsConnection);
    }

    [Fact]
    public void Add_WithoutNote_OmitsThatRow()
    {
        var rows = Add(showNote: false);

        Assert.DoesNotContain(rows, row => row.Key == "note");
    }

    [Fact]
    public void Add_AlreadyAdded_NamesRemovalAndFillsTheBookmark()
    {
        var rows = Add(added: true);

        var row = rows.Single(row => row.Key == "added");
        Assert.Equal(new EnglishWords()["RemoveFromMyRecipes"].Value, row.Label);
        Assert.Equal("bookmark-filled", row.Icon);
        Assert.True(row.NeedsConnection);
    }

    [Fact]
    public void Add_VariationAndCopy_KeepTheirAddressAndOfflineBehaviour()
    {
        var rows = Add();

        var variation = rows.Single(row => row.Key == "variation");
        var copy = rows.Single(row => row.Key == "copy");
        Assert.Equal("recipes/7/variations/new?from=find", variation.Href);
        Assert.False(variation.NeedsConnection);
        Assert.False(copy.NeedsConnection);
        Assert.True(rows.Single(row => row.Key == "week").NeedsConnection);
        Assert.True(rows.Single(row => row.Key == "note").NeedsConnection);
    }

    [Fact]
    public void More_AllRows_OrdersThemAndMarksConnectionAndDialogs()
    {
        var rows = More();

        Assert.Equal(["share", "print", "pin", "history", "translation", "delete"], rows.Select(row => row.Key).ToArray());
        Assert.Equal([true, false, true, true, true, true], rows.Select(row => row.NeedsConnection).ToArray());
        Assert.Equal([true, false, false, false, false, true], rows.Select(row => row.Dialog).ToArray());
        Assert.Equal(RecipeActionGroup.Danger, rows[^1].Group);
        Assert.All(rows.Take(rows.Count - 1), row => Assert.Equal(RecipeActionGroup.Secondary, row.Group));
        Assert.Equal("recipes/7/history", rows.Single(row => row.Key == "history").Href);
        Assert.Equal("recipes/7/translation/nl?from=find", rows.Single(row => row.Key == "translation").Href);
    }

    [Fact]
    public void More_Pinned_NamesUnpinAndFillsThePin()
    {
        var rows = More(pinned: true);

        var row = rows.Single(row => row.Key == "pin");
        Assert.Equal(new EnglishWords()["Unpin"].Value, row.Label);
        Assert.Equal("pin-filled", row.Icon);
    }

    [Fact]
    public void More_NoOptionalRows_KeepsOnlyPrint()
    {
        var rows = More(recipe: RecipeKit.Details(-7), gone: true, historyOn: false, translationLanguage: null, showDelete: false);

        var row = Assert.Single(rows);
        Assert.Equal("print", row.Key);
        Assert.False(row.NeedsConnection);
    }

    [Fact]
    public void Add_DraftOrGone_ReturnsNoRows_ExceptForADeviceOnlyRecipe()
    {
        Assert.Empty(Add(recipe: RecipeKit.Details(7) with { IsDraft = true, IsMine = false }));
        Assert.Empty(Add(gone: true));
        Assert.NotEmpty(Add(recipe: RecipeKit.Details(-7) with { IsDraft = true }, gone: true));
    }

    [Fact]
    public void Edit_OnlyMineOrAdmin_ReturnsARow()
    {
        var other = RecipeKit.Details(7) with { IsMine = false };

        Assert.Null(RecipeActionRowFactory.Edit(new EnglishWords(), other, admin: false));
        Assert.NotNull(RecipeActionRowFactory.Edit(new EnglishWords(), other, admin: true));
        Assert.NotNull(RecipeActionRowFactory.Edit(new EnglishWords(), other with { IsMine = true }, admin: false));
    }

    [Fact]
    public void More_DraftGoneAndHistory_UseTheRecipeFacts()
    {
        var draft = More(recipe: RecipeKit.Details(7) with { IsDraft = true }, historyOn: false);
        Assert.DoesNotContain(draft, row => row.Key == "share");

        var gone = More(gone: true, historyOn: false);
        Assert.DoesNotContain(gone, row => row.Key is "share" or "pin" or "history");

        var other = RecipeKit.Details(7) with { IsMine = false };
        Assert.DoesNotContain(More(recipe: other), row => row.Key == "history");
        Assert.Contains(More(recipe: other, admin: true), row => row.Key == "history");
    }

    private static IReadOnlyList<RecipeActionRow> Add(
        bool wide = false,
        RecipeDetails? recipe = null,
        bool gone = false,
        bool showNote = true,
        bool added = false) =>
        RecipeActionRowFactory.Add(new EnglishWords(), new Words<WeekStrings>(), new Words<NoteStrings>(),
            recipe ?? RecipeKit.Details(7) with { IsMine = false }, gone, showNote, added, from: "find", wide,
            Run, Run, Run, Run, Run);

    private static IReadOnlyList<RecipeActionRow> More(
        RecipeDetails? recipe = null,
        bool gone = false,
        bool admin = false,
        bool historyOn = true,
        bool pinned = false,
        string? translationLanguage = "nl",
        bool showDelete = true)
    {
        var history = new HistoryChoice(new FakeStorage()) { Shown = historyOn };
        return RecipeActionRowFactory.More(new EnglishWords(), recipe ?? RecipeKit.Details(7), gone, admin, history, kept: null,
            pinned, translationLanguage, query: "?from=find", showDelete, Run, Run, Run, Run);
    }

    private sealed class Words<T> : IStringLocalizer<T>
    {
        private readonly Dictionary<string, string> _texts = ResourceTexts.Read($"{typeof(T).Name}.resx");

        public LocalizedString this[string name] => new(name, _texts[name]);

        public LocalizedString this[string name, params object[] arguments] => new(name, string.Format(_texts[name], arguments));

        public IEnumerable<LocalizedString> GetAllStrings(bool includeParentCultures) => [];
    }
}
