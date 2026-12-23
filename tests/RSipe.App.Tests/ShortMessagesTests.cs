using RSipe.App.Tests.Support;
using RSipe.Client.Services;

namespace RSipe.App.Tests;

/// <summary>The short message at the bottom of the window, on a clock the test moves.</summary>
public sealed class ShortMessagesTests
{
    private readonly OutboxKit.ManualClock _clock = new();
    private readonly ShortMessages _messages;
    private int _changes;

    public ShortMessagesTests()
    {
        _messages = new ShortMessages(_clock);
        _messages.Changed += () => _changes++;
    }

    [Fact]
    public async Task Show_Plain_GoesAfterFourSeconds()
    {
        _messages.Show("List copied.");

        await Advance(3.9);
        Assert.Equal("List copied.", _messages.Current?.Text);
        await Advance(0.1);

        Assert.Null(_messages.Current);
        Assert.Equal(2, _changes);
    }

    [Fact]
    public async Task Show_WithAButton_GoesAfterEightSeconds()
    {
        _messages.Show(new ShortMessage("Added.") { Button = "Open" });

        await Advance(7.9);
        Assert.NotNull(_messages.Current);
        await Advance(0.1);

        Assert.Null(_messages.Current);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Show_WithFocusOrPointer_StaysUntilItLeaves(bool focus)
    {
        _messages.Show(new ShortMessage("Added.") { Button = "Open" });
        Action<bool> hold = focus ? _messages.Focus : _messages.Point;
        hold(true);

        await Advance(20);
        Assert.NotNull(_messages.Current);
        hold(false);

        Assert.Null(_messages.Current);
    }

    [Fact]
    public async Task Show_PointerLeavesBeforeItsTime_StaysForTheRestOfIt()
    {
        _messages.Show("Added.");
        _messages.Point(true);
        _messages.Point(false);

        await Advance(3.9);
        Assert.NotNull(_messages.Current);
        await Advance(0.1);

        Assert.Null(_messages.Current);
    }

    [Fact]
    public async Task Show_WhileAnotherShows_ReplacesItWithItsOwnTime()
    {
        _messages.Show("First.");
        _messages.Focus(true);
        await Advance(3);
        _messages.Show("Second.");

        await Advance(3);
        Assert.Equal("Second.", _messages.Current?.Text);
        Assert.Equal(2, _messages.Number);
        await Advance(1);

        // The first one's focus does not hold the second.
        Assert.Null(_messages.Current);
    }

    [Fact]
    public void Press_TakesTheMessageAway_ThenRunsItsAction()
    {
        _messages.Show(new ShortMessage("Soup removed.") { Button = "Undo", Pressed = () => _messages.Show("Back again.") });

        _messages.Press();

        Assert.Equal("Back again.", _messages.Current?.Text);
    }

    // What says that something worked is a short message, which does not push the page.
    [Theory]
    [InlineData("Pages/RecipePage.Actions.cs", "AddedToMyRecipes")]
    [InlineData("Pages/RecipePage.Actions.cs", "RemovedFromMyRecipes")]
    [InlineData("Pages/RecipePage.Actions.cs", "ShoppingAdded")]
    [InlineData("Pages/RecipePage.Actions.cs", "ShoppingChanged")]
    [InlineData("Pages/RecipePage.Actions.cs", "ShoppingSame")]
    [InlineData("Components/RecipeWeekAdd.razor", "Added")]
    [InlineData("Pages/WeekPage.razor", "ShopDoneOne")]
    [InlineData("Pages/WeekPage.razor", "ShopDoneMany")]
    [InlineData("Pages/WeekPage.razor", "ShopRangeOne")]
    [InlineData("Pages/WeekPage.razor", "ShopRangeMany")]
    [InlineData("Pages/WeekPage.razor", "Added")]
    [InlineData("Pages/WeekPage.razor", "SaidRemoved")]
    [InlineData("Pages/WeekPage.razor", "MealRemoved")]
    [InlineData("Pages/GroupPage.razor", "GroupInviteBackStatus")]
    [InlineData("Pages/GroupsPage.razor", "GroupsDefaultSetGroup")]
    [InlineData("Pages/ShoppingPage.razor", "ShoppingCopied")]
    [InlineData("Pages/ShoppingPage.razor", "SaidRemoved")]
    [InlineData("Pages/GroupPage.razor", "GroupAdded")]
    [InlineData("Pages/GroupPage.razor", "GroupRemoved")]
    [InlineData("Pages/GroupsPage.razor", "GroupAccepted")]
    [InlineData("Pages/GroupsPage.razor", "GroupDeclined")]
    [InlineData("Pages/GroupsPage.razor", "GroupsDefaultSetMine")]
    [InlineData("Pages/People.razor", "InviteSent")]
    [InlineData("Pages/People.razor", "RequestDeleted")]
    public void SuccessText_IsAShortMessage(string file, string key)
    {
        var source = File.ReadAllText(Path.Combine(Repository.Root(), "src", "RSipe.Client", file));

        Assert.Matches($"Messages\\.Show\\([^;]*\"{key}\"", source);
    }

    // The wait's continuation can run after Advance returns.
    private async Task Advance(double seconds)
    {
        _clock.Advance(TimeSpan.FromSeconds(seconds));
        for (var turn = 0; turn < 10; turn++)
        {
            await Task.Yield();
        }
    }
}
