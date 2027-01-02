using Microsoft.EntityFrameworkCore;
using RSipe.App.Tests.Support;
using RSipe.DAL.Entities;
using RSipe.Lib.Ingredients;
using RSipe.Lib.Recipes;

namespace RSipe.App.Tests;

// /api/v1/admin/ingredients: the admin lists, adds and changes ingredients. Removing is in IngredientRemoveApiTests.
public sealed class IngredientAdminApiTests : IAsyncLifetime
{
    private const string BoEmail = "bo@example.com";

    private readonly AppFactory _app = new() { LoginEnabled = true };
    private HttpClient _bo = null!;
    private HttpClient _admin = null!;
    private int _boId;

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    public async ValueTask InitializeAsync()
    {
        await _app.MigrateDatabaseAsync(Token);
        _boId = await _app.AddMemberAsync("Bo", BoEmail);
        _bo = _app.ClientWithSession(await _app.SignInAsync(BoEmail));
        _admin = _app.ClientWithSession(await _app.SignInAsync(AppFactory.AdminEmail));
    }

    public async ValueTask DisposeAsync() => await _app.DisposeAsync();

    private Task<Ingredient> RowAsync(int id) =>
        _app.WithDatabaseAsync(database => database.Ingredients.AsNoTracking().SingleAsync(row => row.Id == id, Token));

    [Fact]
    public async Task EveryCall_ForAMember_Is403_AndChangesNothing()
    {
        var before = await _admin.AdminListAsync();
        var id = before[0].Id;

        Assert.Equal(HttpStatusCode.Forbidden, (await _bo.GetAsync(IngredientAdminPaths.Ingredients, Token)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await _bo.GetAsync(IngredientAdminPaths.Usage(id), Token)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await _bo.AddAsync(IngredientAdminKit.Save())).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await _bo.ChangeAsync(id, IngredientAdminKit.Save())).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await _bo.RemoveAsync(id)).StatusCode);

        Assert.Equal(before, await _admin.AdminListAsync());
    }

    [Fact]
    public async Task Get_NotSignedIn_Is401()
    {
        var response = await _app.CreateClient().GetAsync(IngredientAdminPaths.Ingredients, Token);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task List_HoldsEveryIngredient_UncheckedFirst_WithTheNumberOfRecipesThatUseIt()
    {
        var typo = await _app.AddIngredientAsync(null, "lovaje");
        await _app.AddRecipeUsingAsync(_boId, "Soup", typo, ["Chop the lovaje."]);
        await _app.AddRecipeUsingAsync(_boId, "Draft sauce", typo, ["Cook the lovaje."], published: false);
        var seed = await _app.WithDatabaseAsync(database => database.Ingredients.CountAsync(Token));

        var list = await _admin.AdminListAsync();

        Assert.Equal(seed, list.Length);
        Assert.Equal(typo, list[0].Id);
        Assert.False(list[0].IsChecked);
        Assert.Equal(2, list[0].Recipes);
        Assert.All(list.Skip(1), ingredient => Assert.True(ingredient.IsChecked));
        Assert.Equal(0, list.Single(ingredient => ingredient.NameNl == "rijst").Recipes);
    }

    [Fact]
    public async Task Usage_CountsRecipesFormerMembersVariationsRulesAndSwaps()
    {
        var typo = await _app.AddIngredientAsync(null, "lovaje");
        var rice = await _app.IngredientIdAsync("rijst");
        var gone = await _app.AddMemberAsync("Gone", "gone@example.com");
        var recipe = await _app.AddRecipeUsingAsync(_boId, "Soup", typo, ["Chop the lovaje."]);
        await _app.AddRecipeUsingAsync(gone, "Old", typo, ["Chop the lovaje."]);
        await _app.AddVariationUsingAsync(recipe, typo, "Add more lovaje.");
        await _app.AddContributionAsync(recipe, _boId, rice, typo, "Chop the rijst.", "Chop the lovaje.");
        await _app.WithDatabaseAsync(async database =>
        {
            (await database.Users.SingleAsync(user => user.Id == gone, Token)).LeftAt = DateTime.UtcNow;
            database.FoodRules.Add(new FoodRule { UserId = _boId, Kind = RSipe.Lib.Food.FoodRuleKind.AvoidIngredient, IngredientId = typo });
            database.IngredientSwaps.Add(new IngredientSwap { FromIngredientId = typo, ToIngredientId = rice, Factor = 1 });
            await database.SaveChangesAsync(Token);
            return 0;
        });

        var usage = await _admin.UsageAsync(typo);

        Assert.Equal(new IngredientUsage(Recipes: 2, FormerMemberRecipes: 1, Variations: 2, FoodRules: 1, Swaps: 1, NeedsReplacement: true, usage.Named), usage);
        Assert.Contains(usage.Named, named => named.Id == recipe);
        Assert.Equal(HttpStatusCode.NotFound, (await _admin.GetAsync(IngredientAdminPaths.Usage(999999), Token)).StatusCode);
    }

    [Fact]
    public async Task Add_MakesACheckedIngredient_ThatIsInEveryMembersPickerAtOnce()
    {
        var response = await _admin.AddAsync(IngredientAdminKit.Save(nameNl: "  lavas ", pluralNl: "lavassen", nameEn: "Lovage", pluralEn: "Lovages", diet: DietLevel.Vegan, allergens: Allergens.Celery));

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var added = await IngredientAdminKit.ReadAsync(response);
        Assert.Equal(("lavas", "lavassen", "Lovage", "Lovages", true, 0), (added.NameNl, added.PluralNl, added.NameEn, added.PluralEn, added.IsChecked, added.Recipes));
        var row = await RowAsync(added.Id);
        Assert.Equal(("lavas", "lovage", true), (row.NameNlNormalized, row.NameEnNormalized, row.LabelsVerified));
        Assert.NotNull(row.EditedByAdminAt);

        var picker = await RecipeApiKit.IngredientsAsync(_bo);
        var seen = Assert.Single(picker, ingredient => ingredient.Id == added.Id);
        Assert.Equal((DietLevel.Vegan, Allergens.Celery), (seen.Diet, seen.Allergens));
    }

    [Fact]
    public async Task Add_WithOneName_NeedsNoPlural_AndAnEnglishNameOnlyIsFine()
    {
        var response = await _admin.AddAsync(IngredientAdminKit.Save(nameNl: null, nameEn: "Lovage"));

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var added = await IngredientAdminKit.ReadAsync(response);
        Assert.Equal((null, "Lovage"), (added.NameNl, added.NameEn));
    }

    [Fact]
    public async Task Add_BreakingARule_Is400_WithTheFieldsAndAddsNothing()
    {
        var before = (await _admin.AdminListAsync()).Length;

        var noName = await RecipeApiKit.ErrorsAsync(await _admin.AddAsync(IngredientAdminKit.Save(nameEn: null)));
        var noLabels = await RecipeApiKit.ErrorsAsync(await _admin.AddAsync(IngredientAdminKit.Save(diet: null, allergens: null)));

        Assert.Equal(["Required"], noName["name"]);
        Assert.Equal(["Required"], noLabels["diet"]);
        Assert.Equal(["Required"], noLabels["allergens"]);
        Assert.Equal(before, (await _admin.AdminListAsync()).Length);
    }

    [Theory]
    [InlineData("RIJST", null, "nameNl")]
    [InlineData(null, "Rijst", "nameEn")]
    [InlineData("Crème", null, "nameNl")]
    public async Task Add_ANameAnotherIngredientHasInEitherLanguage_IsRefused_IgnoringCaseAndAccents(string? nameNl, string? nameEn, string field)
    {
        await _app.AddIngredientAsync("creme", null);

        var response = await _admin.AddAsync(IngredientAdminKit.Save(nameNl: nameNl, nameEn: nameEn));

        Assert.Equal(["NotUnique"], (await RecipeApiKit.ErrorsAsync(response))[field]);
    }

    [Fact]
    public async Task Change_Names_IncludingTheCapitals_AreKept_AndTheMachineMarkGoesOnlyForAChangedText()
    {
        var id = await _app.AddIngredientAsync(null, "lovaje", machineLanguage: "en");

        var same = await _admin.ChangeAsync(id, IngredientAdminKit.Save(nameEn: "lovaje", diet: null, allergens: null));
        Assert.Equal(HttpStatusCode.OK, same.StatusCode);
        Assert.Equal("en", (await RowAsync(id)).MachineNameLanguage);
        Assert.Null((await RowAsync(id)).EditedByAdminAt);

        var changed = await _admin.ChangeAsync(id, IngredientAdminKit.Save(nameNl: "Lavas", nameEn: "Lovaje", pluralEn: "Lovages", diet: null, allergens: null));

        Assert.Equal(HttpStatusCode.OK, changed.StatusCode);
        var row = await RowAsync(id);
        Assert.Equal(("Lavas", "lavas", "Lovaje", "Lovages", "lovaje"), (row.NameNl, row.NameNlNormalized, row.NameEn, row.PluralEn, row.NameEnNormalized));
        Assert.Null(row.MachineNameLanguage);
        Assert.NotNull(row.EditedByAdminAt);
        Assert.False(row.LabelsVerified);
    }

    [Fact]
    public async Task Change_ToATakenName_Is400_ButKeepingOwnNameIsNot()
    {
        var id = await _app.AddIngredientAsync(null, "lovaje");

        var taken = await _admin.ChangeAsync(id, IngredientAdminKit.Save(nameNl: "Rijst", nameEn: "lovaje", diet: null, allergens: null));
        var own = await _admin.ChangeAsync(id, IngredientAdminKit.Save(nameNl: null, nameEn: "LOVAJE", diet: null, allergens: null));

        Assert.Equal(["NotUnique"], (await RecipeApiKit.ErrorsAsync(taken))["nameNl"]);
        Assert.Equal(HttpStatusCode.OK, own.StatusCode);
        Assert.Equal("LOVAJE", (await RowAsync(id)).NameEn);
    }

    [Fact]
    public async Task Change_ALabeledIngredient_CannotLoseItsLabels()
    {
        var id = await _app.AddIngredientAsync(null, "Lovage", verified: true);

        var response = await _admin.ChangeAsync(id, IngredientAdminKit.Save(diet: null, allergens: null));

        Assert.Equal(["Required"], (await RecipeApiKit.ErrorsAsync(response))["diet"]);
        Assert.True((await RowAsync(id)).LabelsVerified);
    }

    [Fact]
    public async Task Change_Unknown_Is404()
    {
        Assert.Equal(HttpStatusCode.NotFound, (await _admin.ChangeAsync(999999, IngredientAdminKit.Save())).StatusCode);
    }

    [Fact]
    public async Task Change_SettingBothLabels_ChecksTheIngredient_AndTheRecipeShowsTheLabels()
    {
        var id = await _app.AddIngredientAsync(null, "lovaje");
        var recipe = await _app.AddRecipeUsingAsync(_boId, "Soup", id, ["Chop the lovaje."]);
        var before = (await VariationApiKit.GetAsync(_bo, recipe)).Ingredients.Single();
        Assert.Null(before.Ingredient.Diet);

        var response = await _admin.ChangeAsync(id, IngredientAdminKit.Save(nameEn: "lovaje", diet: DietLevel.Vegan, allergens: Allergens.None));

        Assert.True((await IngredientAdminKit.ReadAsync(response)).IsChecked);
        var after = (await VariationApiKit.GetAsync(_bo, recipe)).Ingredients.Single();
        Assert.Equal((DietLevel.Vegan, Allergens.None), (after.Ingredient.Diet, after.Ingredient.Allergens));
    }

    [Fact]
    public async Task Change_ARename_RewritesTheOldWordInEveryStep_AndRaisesTheContentStampNotTheVersion()
    {
        var typo = await _app.AddIngredientAsync(null, "lovaje", pluralEn: "lovages");
        var rice = await _app.IngredientIdAsync("rijst");
        var recipe = await _app.AddRecipeUsingAsync(_boId, "Soup", typo, ["Chop the lovaje.", "Lovages simmer. Boil the rijst."], language: "en");
        var other = await _app.AddRecipeUsingAsync(_boId, "Rice", rice, ["Boil the lovaje."]);
        await _app.AddVariationUsingAsync(recipe, typo, "Add lovages.");
        await _app.AddContributionAsync(recipe, _boId, typo, typo, "Chop the lovaje.", "Squash the lovaje.");

        var response = await _admin.ChangeAsync(typo, IngredientAdminKit.Save(nameEn: "lovage", pluralEn: "lovages", diet: DietLevel.Vegan, allergens: Allergens.None));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        await _app.WithDatabaseAsync(async database =>
        {
            var soup = await database.Recipes.AsNoTracking().Include(r => r.Steps).Include(r => r.Variations).ThenInclude(v => v.Steps)
                .Include(r => r.Contributions).ThenInclude(c => c.Steps).SingleAsync(r => r.Id == recipe, Token);
            Assert.Equal(["Chop the lovage.", "Lovages simmer. Boil the rijst."], soup.Steps.OrderBy(s => s.Position).Select(s => s.Text));
            Assert.Equal("Add lovages.", soup.Variations.Single().Steps.Single().Text);
            var contribution = soup.Contributions.Single().Steps.Single();
            Assert.Equal(("Squash the lovage.", "Chop the lovage."), (contribution.Text, contribution.WasText));
            Assert.Equal((3, 6, null), (soup.Version, soup.ContentStamp, soup.TranslatedVersion));
            var untouched = await database.Recipes.AsNoTracking().Include(r => r.Steps).SingleAsync(r => r.Id == other, Token);
            Assert.Equal(("Boil the lovaje.", 5), (untouched.Steps.Single().Text, untouched.ContentStamp));
            return 0;
        });
    }

    [Fact]
    public async Task Change_OnlyTheCapitals_RewritesNoStep_ButTheStampStillRises()
    {
        var typo = await _app.AddIngredientAsync(null, "lovaje");
        var recipe = await _app.AddRecipeUsingAsync(_boId, "Soup", typo, ["Chop the lovaje."]);

        await _admin.ChangeAsync(typo, IngredientAdminKit.Save(nameEn: "Lovaje", diet: null, allergens: null));

        await _app.WithDatabaseAsync(async database =>
        {
            var soup = await database.Recipes.AsNoTracking().Include(r => r.Steps).SingleAsync(r => r.Id == recipe, Token);
            Assert.Equal(("Chop the lovaje.", 3, 6, 3), (soup.Steps.Single().Text, soup.Version, soup.ContentStamp, soup.TranslatedVersion));
            return 0;
        });
    }

    [Fact]
    public async Task Change_ARename_KeepsTheWordsOfAnotherIngredientOfTheRecipe()
    {
        var goutweed = await _app.AddIngredientAsync("zevenblad", "goutweed");
        var redGoutweed = await _app.AddIngredientAsync("rode zevenblad", "red goutweed", verified: true);
        var recipe = await _app.AddRecipeUsingAsync(_boId, "Fry", goutweed, ["Fry the red goutweed and the goutweed."]);
        await _app.WithDatabaseAsync(async database =>
        {
            (await database.Recipes.Include(r => r.Ingredients).SingleAsync(r => r.Id == recipe, Token)).Ingredients.Add(new RecipeIngredient { IngredientId = redGoutweed, Position = 1 });
            await database.SaveChangesAsync(Token);
            return 0;
        });

        await _admin.ChangeAsync(goutweed, IngredientAdminKit.Save(nameNl: "zevenblad", nameEn: "lovage", diet: null, allergens: null));

        var step = await _app.WithDatabaseAsync(database => database.Set<Step>().Where(s => s.RecipeId == recipe).Select(s => s.Text).SingleAsync(Token));
        Assert.Equal("Fry the red goutweed and the lovage.", step);
    }

    [Fact]
    public async Task Usage_NeedsReplacement_IsFalseForAnUnusedIngredient_AndTrueForOneAnEarlierRemovalPointsTo()
    {
        var lone = await _app.AddIngredientAsync(null, "kardoen");
        var yarrow = await _app.AddIngredientAsync("duizendblad", "yarrow", verified: true);
        await _app.WithDatabaseAsync(async database =>
        {
            database.RemovedIngredients.Add(new RemovedIngredient { OldId = 999999, NameEnNormalized = "swiss yarrow", ReplacedById = yarrow, RemovedAt = DateTime.UtcNow });
            await database.SaveChangesAsync(Token);
            return 0;
        });

        Assert.False((await _admin.UsageAsync(lone)).NeedsReplacement);
        Assert.True((await _admin.UsageAsync(yarrow)).NeedsReplacement);
    }

    [Fact]
    public async Task Change_MovingANameToTheOtherSlot_LeavesTheDutchStepsAlone()
    {
        var seeds = await _app.AddIngredientAsync(null, "moerbeien");
        var recipe = await _app.AddRecipeUsingAsync(_boId, "Soep", seeds, ["Pureer de moerbeien."], language: "nl");

        var response = await _admin.ChangeAsync(seeds, IngredientAdminKit.Save(nameNl: "moerbeien", nameEn: "mulberries", diet: null, allergens: null));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var step = await _app.WithDatabaseAsync(database => database.Set<Step>().Where(s => s.RecipeId == recipe).Select(s => s.Text).SingleAsync(Token));
        Assert.Equal("Pureer de moerbeien.", step);
    }

    [Fact]
    public async Task Change_ANameTheOtherSlotKeeps_LeavesTheStepsAlone()
    {
        var cardoon = await _app.AddIngredientAsync("kardoen", "kardoen");
        var recipe = await _app.AddRecipeUsingAsync(_boId, "Soep", cardoon, ["Snijd de kardoen."], language: "nl");

        var response = await _admin.ChangeAsync(cardoon, IngredientAdminKit.Save(nameNl: "kardoen", nameEn: "cardoon", diet: null, allergens: null));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var step = await _app.WithDatabaseAsync(database => database.Set<Step>().Where(s => s.RecipeId == recipe).Select(s => s.Text).SingleAsync(Token));
        Assert.Equal("Snijd de kardoen.", step);
    }

    [Fact]
    public async Task Save_OfARecipeInADifferentLanguage_KeepsTheNameTheAdminSaved()
    {
        var seeds = await _app.AddIngredientAsync(null, "mulberies");
        var recipe = await _app.AddRecipeUsingAsync(_boId, "Soep", seeds, ["Mash the mulberies."], published: false);
        await _admin.ChangeAsync(seeds, IngredientAdminKit.Save(nameEn: "mulberries", diet: null, allergens: null));
        var line = new RecipeIngredientSave(1m, Unit.Piece, seeds, null, null, null, null, false);

        var response = await RecipeApiKit.PutAsync(_bo, recipe, RecipeApiKit.Draft("Soep") with { Version = 3, Language = "nl", Ingredients = [line] });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var row = await RowAsync(seeds);
        Assert.Equal((null, "mulberries"), (row.NameNl, row.NameEn));
    }
}
