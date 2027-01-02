using Microsoft.EntityFrameworkCore;
using RSipe.App.Hosting;
using RSipe.App.Recipes;
using RSipe.DAL;
using RSipe.DAL.Entities;
using RSipe.Lib.Ingredients;
using RSipe.Lib.Recipes;
using RSipe.Lib.Text;

namespace RSipe.App.Ingredients;

/// <summary>
/// The admin's work on the catalogue: list every ingredient, see what uses one, add one, change its names, labels, NEVO link and
/// grams per piece, and remove it (<c>IngredientAdminOrchestrator.Remove.cs</c>). The endpoints check the role. A change that alters a name in a
/// step's words is one transaction with the rewrite of the steps, and every recipe that shows the ingredient gets a new
/// <c>ContentStamp</c>, because offline copies keep the names, labels and nutrition values.
/// </summary>
public sealed partial class IngredientAdminOrchestrator(RSipeDbContext database, TimeProvider clock)
{
    /// <summary>Returns every ingredient with the number of recipes that use it, the unchecked ones first, each group by name.</summary>
    public async Task<AdminIngredient[]> ListAsync(CancellationToken cancellationToken)
    {
        var rows = await database.Ingredients.AsNoTracking().ToListAsync(cancellationToken);
        var recipes = (await IngredientUses.FindAsync(database, null, null, cancellationToken))
            .GroupBy(use => use.IngredientId)
            .ToDictionary(group => group.Key, group => group.Select(use => use.RecipeId).Distinct().Count());
        return [.. rows
            .Select(row => Mapped(row, recipes.GetValueOrDefault(row.Id)))
            .OrderBy(ingredient => ingredient.IsChecked)
            .ThenBy(ingredient => TextNormalizer.Normalize(ingredient.NameEn ?? ingredient.NameNl ?? ""), StringComparer.Ordinal)
            .ThenBy(ingredient => ingredient.Id)];
    }

    /// <summary>
    /// Returns what uses the ingredient, or <see langword="null"/> when it is not there. Of the recipes, those that
    /// <paramref name="me"/> can open are named: published ones and their own.
    /// </summary>
    public async Task<IngredientUsage?> UsageAsync(int id, int me, CancellationToken cancellationToken)
    {
        if (!await database.Ingredients.AnyAsync(ingredient => ingredient.Id == id, cancellationToken))
            return null;

        var uses = await IngredientUses.FindAsync(database, id, null, cancellationToken);
        var recipes = uses.Select(use => use.RecipeId).Distinct().ToArray();
        var former = await database.Recipes.CountAsync(recipe => recipes.Contains(recipe.Id) && recipe.Author.LeftAt != null, cancellationToken);
        var variations = await database.Set<VariationChange>().Where(change => change.IngredientId == id).Select(change => change.VariationId).Distinct().CountAsync(cancellationToken)
            + await database.Set<ContributionChange>().Where(change => change.IngredientId == id || change.WasIngredientId == id).Select(change => change.ContributionId).Distinct().CountAsync(cancellationToken);
        var rules = await database.FoodRules.CountAsync(rule => rule.IngredientId == id, cancellationToken)
            + await database.GroupFoodRules.CountAsync(rule => rule.IngredientId == id, cancellationToken);
        var swaps = await database.IngredientSwaps.CountAsync(swap => swap.FromIngredientId == id || swap.ToIngredientId == id, cancellationToken);
        var named = await database.Recipes
            .Where(recipe => recipes.Contains(recipe.Id) && (recipe.PublishedAt != null || recipe.AuthorId == me))
            .OrderBy(recipe => recipe.NameNormalized).ThenBy(recipe => recipe.Id)
            .Select(recipe => new UsedRecipe(recipe.Id, recipe.Name, recipe.Language))
            .ToArrayAsync(cancellationToken);
        return new IngredientUsage(recipes.Length, former, variations, rules, swaps, await NeedsReplacementAsync(id, uses.Count, cancellationToken), named);
    }

    // True when a remove needs a replacement: a line, a change, a rule, a frozen tick, a swap, an At home row
    // or the record of an earlier removal points at the ingredient.
    private async Task<bool> NeedsReplacementAsync(int id, int uses, CancellationToken cancellationToken) =>
        uses > 0
        || await database.FoodRules.AnyAsync(rule => rule.IngredientId == id, cancellationToken)
        || await database.GroupFoodRules.AnyAsync(rule => rule.IngredientId == id, cancellationToken)
        || await database.PlannedMealFrozen.AnyAsync(tick => tick.IngredientId == id, cancellationToken)
        || await database.PlannedMealGuestIngredients.AnyAsync(guest => guest.IngredientId == id, cancellationToken)
        || await database.IngredientSwaps.AnyAsync(swap => swap.FromIngredientId == id || swap.ToIngredientId == id, cancellationToken)
        || await database.AtHomeItems.AnyAsync(row => row.IngredientId == id, cancellationToken)
        || await database.RemovedIngredients.AnyAsync(removed => removed.ReplacedById == id, cancellationToken);

    /// <summary>
    /// Adds a checked ingredient. Returns it, or the rules the save breaks: a name that another ingredient has in either
    /// language is <see cref="RecipeRule.NotUnique"/>.
    /// </summary>
    public async Task<IngredientAdminResult> AddAsync(IngredientAdminSave save, CancellationToken cancellationToken)
    {
        var errors = IngredientAdminRules.Check(save, labelsRequired: true).ToList();
        errors.AddRange(await TakenAsync(save, 0, cancellationToken));
        var food = await FoodAsync(save, errors, cancellationToken);
        if (errors.Count > 0)
            return IngredientAdminResult.Rejected(errors);

        var row = new Ingredient { LabelsVerified = true, EditedByAdminAt = clock.GetUtcNow().UtcDateTime };
        Apply(row, save, food);
        database.Ingredients.Add(row);
        await using var transaction = await database.Database.BeginTransactionAsync(cancellationToken);
        try
        {
            await database.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException exception) when (DatabaseExtensions.IsConstraintError(exception))
        {
            // Two adds of one name at the same moment: the unique index lets one in.
            database.ChangeTracker.Clear();
            return IngredientAdminResult.Rejected("name", RecipeRule.NotUnique);
        }

        await ForgetRemovedNamesAsync(row, cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return IngredientAdminResult.Done(Mapped(row, 0));
    }

    /// <summary>
    /// Changes the names, the plurals, the labels, the NEVO link and the grams per piece of an ingredient. Both labels set make it checked. Returns it,
    /// <see cref="IngredientAdminResult.Missing"/> when it is not there, or the rules the save breaks. When a name's words change,
    /// the old words in the steps of the recipes that use it become the new ones.
    /// </summary>
    public async Task<IngredientAdminResult> ChangeAsync(int id, IngredientAdminSave save, CancellationToken cancellationToken)
    {
        var row = await database.Ingredients.FirstOrDefaultAsync(ingredient => ingredient.Id == id, cancellationToken);
        if (row is null)
            return IngredientAdminResult.Missing;

        var errors = IngredientAdminRules.Check(save, labelsRequired: row.LabelsVerified).ToList();
        errors.AddRange(await TakenAsync(save, id, cancellationToken));
        var food = await FoodAsync(save, errors, cancellationToken);
        if (errors.Count > 0)
            return IngredientAdminResult.Rejected(errors);

        var before = Mapped(row, 0);
        var swaps = RenameSwaps(row, save);
        Apply(row, save, food);
        if (save.Diet is not null && save.Allergens is not null)
        {
            row.LabelsVerified = true;
        }

        var after = Mapped(row, 0);
        if (after == before)
            return IngredientAdminResult.Done(await WithCountAsync(after, cancellationToken));

        row.EditedByAdminAt = clock.GetUtcNow().UtcDateTime;
        await using var transaction = await database.Database.BeginTransactionAsync(cancellationToken);
        try
        {
            await database.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException exception) when (DatabaseExtensions.IsConstraintError(exception))
        {
            database.ChangeTracker.Clear();
            return IngredientAdminResult.Rejected("name", RecipeRule.NotUnique);
        }

        database.ChangeTracker.Clear();
        await ForgetRemovedNamesAsync(row, cancellationToken);
        var recipes = (await IngredientUses.FindAsync(database, id, null, cancellationToken)).Select(use => use.RecipeId).Distinct().ToArray();
        await new StepRewriter(database).RewriteAsync(recipes, id, swaps, cancellationToken);
        await RaiseStampsAsync(recipes, cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return IngredientAdminResult.Done(Mapped(row, recipes.Length));
    }

    /// <summary>
    /// Returns up to <see cref="IngredientAdminRules.NevoSearchMax"/> NEVO foods whose Dutch or English name holds <paramref name="query"/>, the names that
    /// start with it first. A query shorter than <see cref="IngredientAdminRules.NevoSearchMinLength"/> characters finds none. The match ignores case for plain letters only.
    /// </summary>
    public async Task<NevoFoodInfo[]> SearchNevoAsync(string? query, CancellationToken cancellationToken)
    {
        var text = query?.Trim() ?? "";
        if (text.Length < IngredientAdminRules.NevoSearchMinLength)
            return [];

        var pattern = "%" + text.Replace("\\", "\\\\", StringComparison.Ordinal).Replace("%", "\\%", StringComparison.Ordinal).Replace("_", "\\_", StringComparison.Ordinal) + "%";
        // The table is small (about 2,300 foods), so all the matches are read and the best are picked here.
        var found = await database.NevoFoods.AsNoTracking()
            .Where(food => EF.Functions.Like(food.NameNl, pattern, "\\") || EF.Functions.Like(food.NameEn, pattern, "\\"))
            .ToListAsync(cancellationToken);
        return [.. found
            .OrderBy(food => food.NameNl.StartsWith(text, StringComparison.OrdinalIgnoreCase) || food.NameEn.StartsWith(text, StringComparison.OrdinalIgnoreCase) ? 0 : 1)
            .ThenBy(food => Math.Min(food.NameNl.Length, food.NameEn.Length))
            .ThenBy(food => food.Code)
            .Take(IngredientAdminRules.NevoSearchMax)
            .Select(InfoOf)];
    }

    // The food a save links, or null for none. A code the table does not hold is a broken rule.
    private async Task<NevoFood?> FoodAsync(IngredientAdminSave save, List<RuleError> errors, CancellationToken cancellationToken)
    {
        if (save.NevoCode is not { } code)
            return null;

        var food = await database.NevoFoods.FirstOrDefaultAsync(known => known.Code == code, cancellationToken);
        if (food is null)
        {
            errors.Add(new("nevoCode", RecipeRule.UnknownValue));
        }

        return food;
    }

    private static AdminIngredient Mapped(Ingredient row, int recipes) =>
        new(row.Id, row.NameNl, row.PluralNl, row.NameEn, row.PluralEn, row.Diet, row.Allergens, row.LabelsVerified, row.MachineNameLanguage, recipes,
            row.Nevo is { } food ? InfoOf(food) : null, row.GramsPerPiece);

    private static NevoFoodInfo InfoOf(NevoFood food) => new(food.Code, food.NameNl, food.NameEn, food.Kcal);

    private async Task<AdminIngredient> WithCountAsync(AdminIngredient ingredient, CancellationToken cancellationToken) =>
        ingredient with { Recipes = (await IngredientUses.FindAsync(database, ingredient.Id, null, cancellationToken)).Select(use => use.RecipeId).Distinct().Count() };

    // Sets the names, the normalized names, the labels, the NEVO link and the grams per piece. The language of a machine-made name goes when its text changes:
    // a text the admin saved is a person's.
    private static void Apply(Ingredient row, IngredientAdminSave save, NevoFood? food)
    {
        row.Nevo = food;
        row.NevoCode = food?.Code;
        row.GramsPerPiece = save.GramsPerPiece;
        var (nameNl, nameEn) = (row.NameNl, row.NameEn);
        row.NameNl = IngredientAdminRules.Clean(save.NameNl);
        row.PluralNl = row.NameNl is null ? null : IngredientAdminRules.Clean(save.PluralNl);
        row.NameEn = IngredientAdminRules.Clean(save.NameEn);
        row.PluralEn = row.NameEn is null ? null : IngredientAdminRules.Clean(save.PluralEn);
        row.NameNlNormalized = row.NameNl is null ? null : TextNormalizer.Normalize(row.NameNl);
        row.NameEnNormalized = row.NameEn is null ? null : TextNormalizer.Normalize(row.NameEn);
        row.Diet = save.Diet;
        row.Allergens = save.Allergens;
        if ((row.MachineNameLanguage == RecipeLanguages.Dutch && row.NameNl != nameNl) || (row.MachineNameLanguage == RecipeLanguages.English && row.NameEn != nameEn))
        {
            row.MachineNameLanguage = null;
        }
    }

    // The words that change in steps when the names go from what the row has to what the save says: a name or plural that
    // has a different normalized text now. A plural that goes becomes the singular. A word the ingredient still has in
    // another slot stays: it still names the ingredient, and a swap would put the other language's word in the steps.
    private static IReadOnlyList<WordSwap> RenameSwaps(Ingredient row, IngredientAdminSave save)
    {
        var nameNl = IngredientAdminRules.Clean(save.NameNl);
        var nameEn = IngredientAdminRules.Clean(save.NameEn);
        var pluralNl = IngredientAdminRules.Clean(save.PluralNl) ?? nameNl;
        var pluralEn = IngredientAdminRules.Clean(save.PluralEn) ?? nameEn;
        var kept = new[] { nameNl, pluralNl, nameEn, pluralEn }.OfType<string>().Select(TextNormalizer.Normalize).ToHashSet(StringComparer.Ordinal);
        var pairs = new (string? Was, string? Now, string Language)[]
        {
            (row.NameNl, nameNl, RecipeLanguages.Dutch),
            (row.PluralNl, pluralNl, RecipeLanguages.Dutch),
            (row.NameEn, nameEn, RecipeLanguages.English),
            (row.PluralEn, pluralEn, RecipeLanguages.English),
        };
        return [.. pairs
            .Where(pair => pair.Was is not null && pair.Now is not null && !kept.Contains(TextNormalizer.Normalize(pair.Was)))
            .Select(pair => new WordSwap(pair.Was!, pair.Now!, pair.Language))];
    }

    // A name that another ingredient has, in either language, is taken. A name two slots of this save share is not.
    private async Task<List<RuleError>> TakenAsync(IngredientAdminSave save, int except, CancellationToken cancellationToken)
    {
        var errors = new List<RuleError>();
        foreach (var (field, name) in new[] { ("nameNl", save.NameNl), ("nameEn", save.NameEn) })
        {
            if (IngredientAdminRules.Clean(name) is not { } text)
                continue;

            var normalized = TextNormalizer.Normalize(text);
            if (await database.Ingredients.AnyAsync(other => other.Id != except && (other.NameNlNormalized == normalized || other.NameEnNormalized == normalized), cancellationToken))
            {
                errors.Add(new(field, RecipeRule.NotUnique));
            }
        }

        return errors;
    }

    // A name the admin gives is the admin's: a record of a removed ingredient with the same name stops owning it.
    private async Task ForgetRemovedNamesAsync(Ingredient row, CancellationToken cancellationToken)
    {
        foreach (var normalized in new[] { row.NameNlNormalized, row.NameEnNormalized }.OfType<string>().Distinct())
        {
            await database.RemovedIngredients.Where(removed => removed.NameNlNormalized == normalized)
                .ExecuteUpdateAsync(set => set.SetProperty(removed => removed.NameNlNormalized, (string?)null), cancellationToken);
            await database.RemovedIngredients.Where(removed => removed.NameEnNormalized == normalized)
                .ExecuteUpdateAsync(set => set.SetProperty(removed => removed.NameEnNormalized, (string?)null), cancellationToken);
        }
    }

    // Offline copies keep names, labels and nutrition values: a recipe that shows the ingredient gets a new stamp, and keeps its version.
    private async Task RaiseStampsAsync(IReadOnlyCollection<int> recipes, CancellationToken cancellationToken)
    {
        var ids = recipes.ToArray();
        await database.Recipes.Where(recipe => ids.Contains(recipe.Id))
            .ExecuteUpdateAsync(set => set.SetProperty(recipe => recipe.ContentStamp, recipe => recipe.ContentStamp + 1), cancellationToken);
    }
}
