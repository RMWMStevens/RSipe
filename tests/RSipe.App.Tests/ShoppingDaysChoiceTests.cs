using RSipe.Client.Services;
using RSipe.Lib.Week;

namespace RSipe.App.Tests;

public sealed class ShoppingDaysChoiceTests
{
    [Fact]
    public async Task Toggle_ShowsTheDayAtOnce_AndSavesIt()
    {
        var saved = new List<WeekShoppingDays>();
        var answer = new TaskCompletionSource<ApiOutcome>();
        var choice = new ShoppingDaysChoice(7, ShoppingDays.Monday, set =>
        {
            saved.Add(set);
            return answer.Task;
        });

        var toggling = choice.ToggleAsync(DayOfWeek.Friday);

        Assert.Equal(ShoppingDays.Monday | ShoppingDays.Friday, choice.Days);
        Assert.True(choice.Saving);
        Assert.Equal(1, choice.Toggles);
        answer.SetResult(ApiOutcome.Ok);
        Assert.Equal(ApiOutcome.Ok, await toggling);
        Assert.False(choice.Saving);
        Assert.Equal([new WeekShoppingDays(7, ShoppingDays.Monday | ShoppingDays.Friday)], saved);
    }

    [Fact]
    public async Task TogglesDuringASave_AreSentAfterIt_AsOneSet()
    {
        var saved = new List<ShoppingDays>();
        var answers = new Queue<TaskCompletionSource<ApiOutcome>>([new(), new()]);
        var first = answers.Peek();
        var choice = new ShoppingDaysChoice(null, ShoppingDays.None, set =>
        {
            saved.Add(set.Days);
            return answers.Dequeue().Task;
        });
        var second = answers.Last();

        var toggling = choice.ToggleAsync(DayOfWeek.Monday);
        await choice.ToggleAsync(DayOfWeek.Wednesday);
        await choice.ToggleAsync(DayOfWeek.Saturday);
        first.SetResult(ApiOutcome.Ok);
        second.SetResult(ApiOutcome.Ok);
        await toggling;

        Assert.Equal([ShoppingDays.Monday, ShoppingDays.Monday | ShoppingDays.Wednesday | ShoppingDays.Saturday], saved);
    }

    [Theory]
    [InlineData(ApiOutcome.Failed)]
    [InlineData(ApiOutcome.NotFound)]
    [InlineData(ApiOutcome.SignedOut)]
    public async Task AFailedSave_PutsBackTheStoredDays_UntilTheNextToggle(ApiOutcome failure)
    {
        var answer = failure;
        var choice = new ShoppingDaysChoice(null, ShoppingDays.Sunday, _ => Task.FromResult(answer));

        Assert.Equal(failure, await choice.ToggleAsync(DayOfWeek.Tuesday));
        Assert.Equal((ShoppingDays.Sunday, true, false), (choice.Days, choice.Failed, choice.Saving));

        answer = ApiOutcome.Ok;
        await choice.ToggleAsync(DayOfWeek.Sunday);

        Assert.Equal((ShoppingDays.None, false), (choice.Days, choice.Failed));
    }
}
