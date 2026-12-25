using RSipe.Lib.Food;
using RSipe.Lib.Groups;
using RSipe.Lib.Recipes;
using static RSipe.Lib.Tests.Food.FoodKit;

namespace RSipe.Lib.Tests.Food;

// Who's eating: the pick and what is left of it, others' dislikes on a line, and the "Suggested" order.
public sealed class EatingTests
{
    private static readonly DateTime Day = new(2026, 12, 1, 12, 0, 0, DateTimeKind.Utc);
    private static readonly DateOnly Today = new(2026, 12, 8);

    private static readonly GroupSummary[] Groups =
    [
        new(1, "Home", [new(10, "Me"), new(11, "Anna"), new(12, "Cleo", Accepted: false)]),
        new(2, "Friends", [new(10, "Me"), new(13, "Ben")]),
    ];

    private static GroupFoodRulePart PartOf(params GroupPersonRules[] people) => new(7, "Home", null, default, []) { People = people };

    private static GroupPersonRules Disliking(string name, params RSipe.Lib.Recipes.IngredientName[] dislikes) =>
        new(name.Length, name, null, default, []) { DislikeIngredients = dislikes };

    private static RecipeSummary Summary(int id, int minutesOld, int dislikes, bool breaks = false, bool swaps = false, bool variation = false) =>
        new(id, "R" + id, RecipeTypes.Dinner, null, null, false, false, BreaksRules: breaks, ListedAt: Day.AddMinutes(-minutesOld), FitsWithSwaps: swaps, Dislikes: dislikes, FitsWithVariation: variation);

    [Theory]
    [InlineData("me", "me")]
    [InlineData("g5", "g5")]
    [InlineData("u3,2,3", "u2,3")]
    public void TryParse_ReadsThePick(string text, string expected)
    {
        Assert.True(EatingPick.TryParse(text, out var pick));
        Assert.Equal(expected, pick!.Value);
    }

    [Theory]
    [InlineData("g0")]
    [InlineData("g-1")]
    [InlineData("u")]
    [InlineData("u1,")]
    [InlineData("us")]
    [InlineData("all")]
    public void TryParse_AnotherShape_IsFalse(string text) => Assert.False(EatingPick.TryParse(text, out _));

    [Fact]
    public void TryParse_Nothing_IsNoPick()
    {
        Assert.True(EatingPick.TryParse("", out var pick));
        Assert.Null(pick);
    }

    [Fact]
    public void Fit_KeepsWhatIsStillThere_AndGivesNoPickWhenNothingIsLeft()
    {
        Assert.Equal(EatingPick.Group(2), EatingPick.Group(2).Fit(Groups));
        Assert.Null(EatingPick.Group(3).Fit(Groups));
        // Cleo is only invited, 99 is in no group of mine.
        Assert.Equal(EatingPick.Of([11, 13]), EatingPick.Of([11, 12, 13, 99]).Fit(Groups));
        Assert.Null(EatingPick.Of([12]).Fit(Groups));
        Assert.Equal(EatingPick.OnlyMe, EatingPick.OnlyMe.Fit([]));
    }

    [Fact]
    public void Of_ADislikeOfAnother_IsNamed_AndNeverAWarning()
    {
        var mine = Rules();
        var group = PartOf(Disliking("Anna", Mushroom), Disliking("Ben", Mushroom));

        var check = FoodRuleCheck.Of(mine, FoodRuleMerge.Merge(mine, group), group, Mushroom);

        Assert.Equal(FoodRuleStatus.Dislike, check.Status);
        Assert.True(check.OnlyOthersDislike);
        Assert.Equal(["Anna", "Ben"], check.DislikedBy);
    }

    [Fact]
    public void Of_MyOwnDislikeThatAnotherShares_IsBoth()
    {
        var mine = Rules(dislike: [Mushroom]);
        var group = PartOf(Disliking("Anna", Mushroom));

        var check = FoodRuleCheck.Of(mine, FoodRuleMerge.Merge(mine, group), group, Mushroom);

        Assert.False(check.OnlyOthersDislike);
        Assert.Equal(["Anna"], check.DislikedBy);
    }

    [Fact]
    public void Report_OnlyOthersDislikes_IsNotEmpty()
    {
        var report = FoodRuleReport.Of(new CheckedFoodRules(Rules(), PartOf(Disliking("Anna", Mushroom))), [Applied(Mushroom), Applied(Rice)]);

        Assert.False(report.IsEmpty);
        Assert.False(report.HasAvoid);
    }

    [Fact]
    public void DislikeCount_CountsEachPersonOnce()
    {
        IReadOnlySet<int>[] people = [new HashSet<int> { 1, 2 }, new HashSet<int> { 2 }, new HashSet<int> { 9 }];

        Assert.Equal(2, DislikeCount.Of([1, 2, 3], people));
        Assert.Equal(0, DislikeCount.Of([4], people));
    }

    [Fact]
    public void Suggested_PutsTheFewestDislikesFirst_ThenTheNewest()
    {
        RecipeSummary[] recipes = [Summary(1, 10, 2), Summary(2, 30, 0), Summary(3, 20, 0), Summary(4, 5, 1), Summary(5, 20, 0)];

        Assert.Equal([5, 3, 2, 4, 1], RecipeSorter.Order(recipes, RecipeSortBy.Suggested, Today).Select(recipe => recipe.Id));
    }

    [Fact]
    public void Fitting_KeepsWhatBreaksNothing_AndWhatSwapsOrAVariationFix()
    {
        RecipeSummary[] recipes =
        [
            Summary(1, 1, 0),
            Summary(2, 2, 0, breaks: true),
            Summary(3, 3, 0, breaks: true, swaps: true),
            Summary(4, 4, 0, breaks: true, variation: true),
            // Too spicy: no swap or variation fixes that.
            Summary(5, 5, 0, breaks: true) with { OnlyTooSpicy = true },
        ];

        Assert.Equal([1, 3, 4], RecipeSorter.Fitting(recipes).Select(recipe => recipe.Id));
    }
}
