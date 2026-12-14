using System.Text.Json;
using RSipe.Lib.Food;
using RSipe.Lib.Ingredients;
using RSipe.Lib.Recipes;
using static RSipe.Lib.Tests.Food.FoodKit;

namespace RSipe.Lib.Tests.Food;

// How a member's own rules and the part of their default group make one set of rules, and how a report names the group.
public sealed class GroupFoodRulesTests
{
    private static GroupFoodRulePart Part(
        DietLevel? diet = null, Allergens allergens = Allergens.None, params IngredientName[] avoid) =>
        new(7, "Home", diet, allergens, avoid) { Extra = Rules(diet, allergens, avoid) };

    private static GroupPersonRules Person(string name, DietLevel? diet = null, Allergens allergens = Allergens.None, params IngredientName[] avoid) =>
        new(name.Length, name, diet, allergens, avoid);

    // The part of a group with these people and extra rules, with the merged fields the server builds.
    private static GroupFoodRulePart PartOf(IngredientName[] extraAvoid, string[]? invited = null, string[]? notSharing = null, params GroupPersonRules[] people) =>
        new(7, "Home",
            people.Aggregate((DietLevel?)null, (strictest, person) => FoodRuleMerge.Strictest(strictest, person.Diet)),
            people.Aggregate(Allergens.None, (all, person) => all | person.AvoidAllergens),
            [.. extraAvoid.Concat(people.SelectMany(person => person.AvoidIngredients)).DistinctBy(ingredient => ingredient.Id)])
        {
            Extra = Rules(avoid: extraAvoid),
            People = people,
            Invited = invited ?? [],
            NotSharing = notSharing ?? [],
        };

    [Theory]
    [InlineData(null, null, null)]
    [InlineData(DietLevel.Vegetarian, null, DietLevel.Vegetarian)]
    [InlineData(null, DietLevel.Vegan, DietLevel.Vegan)]
    [InlineData(DietLevel.Vegetarian, DietLevel.Vegan, DietLevel.Vegan)]
    [InlineData(DietLevel.Vegan, DietLevel.Vegetarian, DietLevel.Vegan)]
    [InlineData(DietLevel.Vegetarian, DietLevel.Vegetarian, DietLevel.Vegetarian)]
    public void Strictest_PicksTheStricterDiet_AndNoneWhenBothAreNone(DietLevel? first, DietLevel? second, DietLevel? expected)
    {
        Assert.Equal(expected, FoodRuleMerge.Strictest(first, second));
        Assert.Equal(expected, FoodRuleMerge.Strictest(second, first));
    }

    [Fact]
    public void Merge_WithoutAGroupPart_IsTheMemberRules()
    {
        var mine = Rules(DietLevel.Vegan, Allergens.Milk, [Cumin], [Mushroom]);

        Assert.Same(mine, FoodRuleMerge.Merge(mine, null));
    }

    [Fact]
    public void Merge_TakesTheStrictestDiet_EveryAllergen_AndEveryAvoidedIngredientOnce()
    {
        var mine = Rules(DietLevel.Vegetarian, Allergens.Milk, [Cumin], [Mushroom]);

        var merged = FoodRuleMerge.Merge(mine, Part(DietLevel.Vegan, Allergens.Peanuts, Cumin, Chicken));

        Assert.Equal(DietLevel.Vegan, merged.Diet);
        Assert.Equal(Allergens.Milk | Allergens.Peanuts, merged.AvoidAllergens);
        Assert.Equal([Cumin, Chicken], merged.AvoidIngredients);
    }

    [Fact]
    public void Merge_KeepsTheDislikesOfTheMemberAlone()
    {
        var merged = FoodRuleMerge.Merge(Rules(dislike: [Mushroom]), Part(avoid: [Cumin]));

        Assert.Equal([Mushroom], merged.DislikeIngredients);
    }

    [Fact]
    public void Merged_OfCheckedRules_IsTheSameMerge()
    {
        var checkedRules = new CheckedFoodRules(Rules(allergens: Allergens.Milk), Part(DietLevel.Vegetarian));

        Assert.Equal(DietLevel.Vegetarian, checkedRules.Merged.Diet);
        Assert.Equal(Allergens.Milk, checkedRules.Merged.AvoidAllergens);
    }

    [Fact]
    public void CheckedRules_AsJson_KeepTheGroupPartAndLeaveTheMergeOut()
    {
        var checkedRules = new CheckedFoodRules(Rules(allergens: Allergens.Milk), Part(DietLevel.Vegetarian, Allergens.Peanuts, Chicken));

        var json = JsonSerializer.Serialize(checkedRules, RSipeJsonContext.Default.CheckedFoodRules);
        var back = JsonSerializer.Deserialize(json, RSipeJsonContext.Default.CheckedFoodRules)!;

        Assert.DoesNotContain("merged", json, StringComparison.OrdinalIgnoreCase);
        Assert.Equal("Home", back.Group!.GroupName);
        Assert.Equal(Allergens.Peanuts, back.Group.AvoidAllergens);
        Assert.Equal(Allergens.Milk, back.Mine.AvoidAllergens);
    }

    [Fact]
    public void Of_ALineOnlyTheGroupAvoids_IsFromTheGroup_WithNoReasonOfTheMember()
    {
        var checkedRules = new CheckedFoodRules(Rules(allergens: Allergens.Milk), Part(DietLevel.Vegetarian, Allergens.Peanuts, Cumin));

        var report = FoodRuleReport.Of(checkedRules, [Applied(Rice), Applied(Chicken), Applied(Cumin)]);

        Assert.Equal(FoodRuleStatus.Fits, report.Check(0).Status);
        foreach (var position in new[] { 1, 2 })
        {
            var check = report.Check(position);
            Assert.Equal(FoodRuleStatus.Avoid, check.Status);
            Assert.NotEmpty(check.Others!);
            Assert.False(check.BreaksDiet);
            Assert.False(check.Named);
            Assert.Equal(Allergens.None, check.Allergens);
            Assert.Equal("GroupRule:None:Home", Reasons(report, position).Single());
        }
    }

    [Fact]
    public void Of_ALineAPersonAvoids_NamesThePerson_AndWhy()
    {
        var anna = Person("Anna", allergens: Allergens.Milk);
        var ben = Person("Ben", DietLevel.Vegan, Allergens.None, Cumin);
        var part = PartOf([Mushroom], people: [anna, ben]);

        var report = FoodRuleReport.Of(new CheckedFoodRules(FoodRules.None, part), [Applied(Butter), Applied(Cumin), Applied(Chicken), Applied(Mushroom), Applied(Rice)]);

        // Butter has milk, and is no vegan food either.
        Assert.Equal(["Allergen:Milk:Anna", "Diet:None:Ben"], Reasons(report, 0));
        Assert.Equal(["Rule:None:Ben"], Reasons(report, 1));
        Assert.Equal(["Diet:None:Ben"], Reasons(report, 2));
        Assert.Equal(["GroupRule:None:Home"], Reasons(report, 3));
        Assert.Equal(FoodRuleStatus.Fits, report.Check(4).Status);
    }

    [Fact]
    public void Of_ALineSeveralPeopleAvoidForTheSameReason_ListsThemTogether()
    {
        var part = PartOf([], people: [Person("Anna", allergens: Allergens.Milk), Person("Ben", allergens: Allergens.Milk | Allergens.Gluten), Person("Cleo", allergens: Allergens.Gluten)]);

        var report = FoodRuleReport.Of(new CheckedFoodRules(FoodRules.None, part), [Applied(Butter), Applied(Bread)]);

        Assert.Equal(["Allergen:Milk:Anna,Ben"], Reasons(report, 0));
        Assert.Equal(["Allergen:Gluten:Ben,Cleo"], Reasons(report, 1));
    }

    [Fact]
    public void Of_ALineTheMemberAvoidsToo_NamesNoPerson()
    {
        var part = PartOf([], people: [Person("Anna", allergens: Allergens.Milk)]);

        var check = FoodRuleReport.Of(new CheckedFoodRules(Rules(allergens: Allergens.Milk), part), [Applied(Butter)]).Check(0);

        Assert.True(check.Others is null or { Count: 0 });
        Assert.Equal(Allergens.Milk, check.Allergens);
    }

    [Fact]
    public void Of_PeopleWhoAreNotChecked_AreGaps_AlsoWhenNoLineIsAvoided()
    {
        var part = PartOf([], ["Ben"], ["Cleo"]);

        var report = FoodRuleReport.Of(new CheckedFoodRules(FoodRules.None, part), [Applied(Butter)]);

        Assert.True(report.IsEmpty);
        Assert.True(report.HasGaps);
        Assert.Equal(["Ben"], report.Invited);
        Assert.Equal(["Cleo"], report.NotSharing);
    }

    [Fact]
    public void CheckedRules_AsJson_KeepThePeopleAndTheGaps_AndAnOlderMineSharesByDefault()
    {
        var part = PartOf([Mushroom], ["Ben"], ["Cleo"], Person("Anna", DietLevel.Vegetarian, Allergens.Milk, Cumin));

        var json = JsonSerializer.Serialize(new CheckedFoodRules(FoodRules.None, part), RSipeJsonContext.Default.CheckedFoodRules);
        var back = JsonSerializer.Deserialize(json, RSipeJsonContext.Default.CheckedFoodRules)!.Group!;
        var older = JsonSerializer.Deserialize("""{"mine":{"diet":null,"avoidAllergens":0,"avoidIngredients":[],"dislikeIngredients":[]},"group":null}""", RSipeJsonContext.Default.CheckedFoodRules)!;

        Assert.Equal(["Anna"], back.People.Select(person => person.Name));
        Assert.Equal([Cumin.Id], back.People[0].AvoidIngredients.Select(ingredient => ingredient.Id));
        Assert.Equal([Mushroom.Id], back.Extra.AvoidIngredients.Select(ingredient => ingredient.Id));
        Assert.Equal(["Ben"], back.Invited);
        Assert.Equal(["Cleo"], back.NotSharing);
        Assert.True(older.Mine.ShareWithGroups);
    }

    // "Kind:Allergen:who,who" for each reason of the line at this position.
    private static string[] Reasons(FoodRuleReport report, int position) =>
        [.. report.Check(position).Others!.Select(reason => $"{reason.Kind}:{reason.Allergen}:{string.Join(",", reason.Who)}")];

    [Fact]
    public void Of_ALineTheMemberAvoidsToo_ReadsAsForTheMemberAlone()
    {
        // The member avoids milk; the group avoids milk and cumin: butter is the member's own avoid.
        var checkedRules = new CheckedFoodRules(Rules(allergens: Allergens.Milk), Part(allergens: Allergens.Milk | Allergens.Peanuts, avoid: [Cumin]));

        var report = FoodRuleReport.Of(checkedRules, [Applied(Butter)]);

        var check = report.Check(0);
        Assert.Equal(FoodRuleStatus.Avoid, check.Status);
        Assert.True(check.Others is null or { Count: 0 });
        Assert.Equal(Allergens.Milk, check.Allergens);
    }

    [Fact]
    public void Of_ADislikeThatTheGroupAvoids_IsAnAvoidFromTheGroup()
    {
        var checkedRules = new CheckedFoodRules(Rules(dislike: [Mushroom]), Part(avoid: [Mushroom]));

        var check = FoodRuleReport.Of(checkedRules, [Applied(Mushroom)]).Check(0);

        Assert.Equal(FoodRuleStatus.Avoid, check.Status);
        Assert.NotEmpty(check.Others!);
    }

    [Fact]
    public void Of_AGroupPartThatAddsNothing_GivesTheSameChecksAsTheMemberAlone()
    {
        var mine = Rules(allergens: Allergens.Milk, avoid: [Cumin], dislike: [Mushroom]);
        var lines = new[] { Applied(Rice), Applied(Butter), Applied(Cumin), Applied(Pesto), Applied(Mushroom) };

        var withGroup = FoodRuleReport.Of(new CheckedFoodRules(mine, Part()), lines);
        var alone = FoodRuleReport.Of(mine, lines);

        Assert.Equal(alone.Checks, withGroup.Checks);
    }

    [Fact]
    public void Of_NoRulesAnywhere_IsTheEmptyReport()
    {
        var report = FoodRuleReport.Of(new CheckedFoodRules(FoodRules.None, Part()), [Applied(Chicken)]);

        Assert.True(report.IsEmpty);
        Assert.False(report.HasGaps);
    }

    [Fact]
    public void StrikesIn_AnIngredientOnlyTheGroupAvoids_IsStruck()
    {
        var report = FoodRuleReport.Of(new CheckedFoodRules(FoodRules.None, Part(avoid: [Cumin])), [Applied(Rice), Applied(Cumin)]);

        Assert.Single(report.StrikesIn("Fry the cumin."));
    }

    [Fact]
    public void Pick_AMergedVegetarianDiet_PicksTheVegetarianVariation()
    {
        var recipe = FoodKit.Recipe([Rice, Chicken], ["Cook."], Variation("Vegetarian", VariationCode.Vegetarian, [Replace(1, Rice)]));
        var checkedRules = new CheckedFoodRules(FoodRules.None, Part(DietLevel.Vegetarian));

        Assert.Equal(0, FitVariation.Pick(FoodRules.None, recipe, "en"));
        Assert.Equal(1, FitVariation.Pick(checkedRules.Merged, recipe, "en"));
    }
}
