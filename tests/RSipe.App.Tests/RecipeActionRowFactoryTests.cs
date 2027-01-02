using Microsoft.Extensions.Localization;
using RSipe.App.Tests.Support;
using RSipe.Client.Components;
using RSipe.Client.Resources;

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
        var rows = Add(shoppingOnly: true, canAdd: false);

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
        var rows = More(showShare: false, showPin: false, historyAddress: null, translationLanguage: null, showDelete: false);

        var row = Assert.Single(rows);
        Assert.Equal("print", row.Key);
        Assert.False(row.NeedsConnection);
    }

    private static IReadOnlyList<RecipeActionRow> Add(
        bool wide = false,
        bool shoppingOnly = false,
        bool showNote = true,
        bool canAdd = true,
        bool added = false) =>
        RecipeActionRowFactory.Add(new EnglishWords(), new Words<WeekStrings>(), new Words<NoteStrings>(),
            shoppingOnly, showNote, canAdd, added, id: 7, from: "find", wide,
            Run, Run, Run, Run, Run);

    private static IReadOnlyList<RecipeActionRow> More(
        bool showShare = true,
        bool showPin = true,
        bool pinned = false,
        string? historyAddress = "recipes/7/history",
        string? translationLanguage = "nl",
        bool showDelete = true) =>
        RecipeActionRowFactory.More(new EnglishWords(), showShare, showPin, pinned, historyAddress, translationLanguage,
            id: 7, query: "?from=find", showDelete, Run, Run, Run, Run);

    private sealed class Words<T> : IStringLocalizer<T>
    {
        private readonly Dictionary<string, string> _texts = ResourceTexts.Read($"{typeof(T).Name}.resx");

        public LocalizedString this[string name] => new(name, _texts[name]);

        public LocalizedString this[string name, params object[] arguments] => new(name, string.Format(_texts[name], arguments));

        public IEnumerable<LocalizedString> GetAllStrings(bool includeParentCultures) => [];
    }
}
