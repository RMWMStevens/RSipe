using System.Linq.Expressions;
using RSipe.DAL.Entities;
using RSipe.Lib.Photos;
using RSipe.Lib.Recipes;

namespace RSipe.App.Recipes;

/// <summary>
/// Maps a stored recipe to what the API sends, to what a save holds, and to what the coverage check reads.
/// </summary>
internal static class RecipeMapping
{
    internal static RecipeSave ToSave(Recipe recipe) => new(
        recipe.Name,
        recipe.Description,
        recipe.Types,
        recipe.YieldAmount,
        recipe.YieldUnit,
        recipe.ReadyInMinutes,
        recipe.StepLayout,
        recipe.SourceKind,
        recipe.SourceName,
        recipe.SourceBrand,
        recipe.SourceLink,
        recipe.Version,
        recipe.Ingredients.OrderBy(line => line.Position)
            .Select(line => new RecipeIngredientSave(line.Amount, line.Unit, line.IngredientId, null, null, line.Section, line.Note, line.DontScale))
            .ToArray(),
        recipe.Steps.OrderBy(step => step.Position).Select(step => new RecipeStep(step.Text, step.DurationMinutes, step.IsPrep)).ToArray(),
        recipe.Variations.OrderBy(variation => variation.Position)
            .Select(variation => new RecipeVariationSave(
                variation.Name,
                [.. variation.Changes.OrderBy(change => change.Position).Select(change => new RecipeVariationChangeSave(
                    change.Kind,
                    change.FromLine,
                    change.Ingredient is null
                        ? null
                        : new RecipeIngredientSave(change.Amount, change.Unit, change.IngredientId, null, null, change.Section, change.Note, change.DontScale)))],
                StepsOf(variation),
                variation.Code))
            .ToArray(),
        recipe.Language,
        recipe.SourceBarcode,
        Seasons: recipe.Seasons,
        Style: recipe.Style,
        Spice: recipe.Spice);

    private static RecipeVariationStep[] StepsOf(Variation variation) =>
        [.. variation.Steps.OrderBy(step => step.Position)
            .Select(step => new RecipeVariationStep(step.Text, step.DurationMinutes, step.IsPrep, step.ReplacesStep, step.AfterStep))];

    // The recipe as the API sends it. The shared page reads it with a caller that is nobody (id 0).
    // contributionRatings holds the average and the count of the ratings of each contributed variation, by its id;
    // without it they go out oldest first.
    internal static RecipeDetails ToDetails(Recipe recipe, int me, bool admin = false, IReadOnlyDictionary<int, (double Average, int Count)>? contributionRatings = null) => new(
        recipe.Id,
        recipe.Name,
        recipe.Description,
        recipe.Types,
        recipe.YieldAmount,
        recipe.YieldUnit,
        recipe.ReadyInMinutes,
        recipe.StepLayout,
        recipe.SourceKind,
        recipe.SourceName,
        recipe.SourceBrand,
        recipe.SourceLink,
        recipe.PublishedAt is null,
        recipe.AuthorId == me,
        recipe.Author.DisplayName.Length > 0 ? recipe.Author.DisplayName : null,
        recipe.Version,
        recipe.Ingredients.OrderBy(line => line.Position)
            .Select(line => LineOf(line.Ingredient, line.Amount, line.Unit, line.Section, line.Note, line.DontScale))
            .ToArray(),
        recipe.Steps.OrderBy(step => step.Position).Select(step => new RecipeStep(step.Text, step.DurationMinutes, step.IsPrep)).ToArray(),
        recipe.Variations.OrderBy(variation => variation.Position)
            .Select(variation => new RecipeVariation(
                variation.Name,
                [.. variation.Changes.OrderBy(change => change.Position).Select(change => new RecipeVariationChange(
                    change.Kind,
                    change.FromLine,
                    change.Ingredient is null
                        ? null
                        : LineOf(change.Ingredient, change.Amount, change.Unit, change.Section, change.Note, change.DontScale)))],
                StepsOf(variation),
                variation.Code))
            .ToArray(),
        ContributionMapper.Of(recipe, me, admin, contributionRatings),
        PhotoOf(recipe, PhotoKind.Dish),
        recipe.SourceKind == SourceKind.Product ? PhotoOf(recipe, PhotoKind.Box) : null,
        Language: recipe.Language,
        ContentStamp: recipe.ContentStamp,
        SourceBarcode: recipe.SourceBarcode,
        Seasons: recipe.Seasons,
        BasedOn: recipe.BasedOn,
        Style: recipe.Style,
        Spice: recipe.Spice);

    private static PhotoInfo? PhotoOf(Recipe recipe, PhotoKind kind) =>
        recipe.Photos.Find(p => p.Kind == kind) is { } photo
            ? new PhotoInfo(photo.FileName, photo.Width, photo.Height, photo.SmallWidth, photo.SmallHeight, photo.FromOpenFoodFacts)
            : null;

    // A stored line (of the recipe or of a variation's change) with the catalogue's section, staple flag, pack size and days fresh.
    internal static RecipeIngredientLine LineOf(Ingredient ingredient, decimal? amount, Unit unit, string? section, string? note, bool dontScale) =>
        new(amount, unit, NameWithNutritionOf(ingredient), section, note, dontScale, ingredient.Section, ingredient.IsStaple == true, PackOf(ingredient), ingredient.DaysFresh);

    // The catalogue's pack size of an ingredient, or null for one that is not sold in fixed packs.
    internal static PackSize? PackOf(Ingredient ingredient) =>
        ingredient is { PackAmount: { } packAmount, PackUnit: { } packUnit } ? new PackSize(packAmount, packUnit) : null;

    // The names of an ingredient as the app sends them: one expression for the query and for a loaded row.
    // The pack size comes along for the At home list, which fills a new item's pack from it.
    internal static readonly Expression<Func<Ingredient, IngredientName>> NameExpression = ingredient =>
        new IngredientName(ingredient.Id, ingredient.NameNl, ingredient.PluralNl, ingredient.NameEn, ingredient.PluralEn, ingredient.Diet, ingredient.Allergens, ingredient.ShortNames,
            null, ingredient.PackAmount != null && ingredient.PackUnit != null ? new PackSize(ingredient.PackAmount.Value, ingredient.PackUnit.Value) : null);

    private static readonly Func<Ingredient, IngredientName> NameFunction = NameExpression.Compile();

    internal static IngredientName NameOf(Ingredient ingredient) => NameFunction(ingredient);

    // The name with the values of its NEVO food, for the lines and swaps that the nutrition block works from. The row must be
    // loaded with its food (the model includes it by itself).
    internal static IngredientName NameWithNutritionOf(Ingredient ingredient) =>
        NameFunction(ingredient) with
        {
            Nutrition = ingredient.Nevo is { } food
                ? new IngredientNutrition(food.Kcal, food.Protein, food.Carbohydrate, food.Fat, ingredient.GramsPerPiece, ingredient.GramsPerCup)
                : null,
        };

    // The name in the language, else the other one: the word a step uses for the ingredient.
    internal static string NameIn(Ingredient ingredient, string? language) =>
        (language == RecipeLanguages.Dutch ? ingredient.NameNl ?? ingredient.NameEn : ingredient.NameEn ?? ingredient.NameNl) ?? "";

    // An ingredient that is not saved yet has no id: key it by its name, as the editor does.
    internal static CoverageIngredient CoverageOf(Ingredient ingredient) =>
        ingredient.Id == 0
            ? CoverageIngredient.New(ingredient.NameNl ?? ingredient.NameEn ?? "")
            : CoverageIngredient.Of(NameOf(ingredient));

    // The changes of a variation as the coverage check reads them: each with the ingredient its line was resolved to.
    internal static List<CoverageChange> CoverageChangesOf(IEnumerable<RecipeVariationChangeSave> changes, IEnumerable<Ingredient?> targets) =>
        [.. changes.Zip(targets, (change, target) => new CoverageChange(change.Kind, change.FromLine, target is null ? null : CoverageOf(target)))];
}
