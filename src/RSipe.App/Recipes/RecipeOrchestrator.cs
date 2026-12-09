using Microsoft.EntityFrameworkCore;
using RSipe.DAL;
using RSipe.DAL.Entities;
using RSipe.Lib.Recipes;
using RSipe.Lib.Text;

namespace RSipe.App.Recipes;

/// <summary>
/// The recipe actions behind the API: who may see and change a recipe, the rules, the stale check,
/// and finding or adding catalogue ingredients. A draft is seen only by its author; a published
/// recipe by every member. Only the author saves, publishes or deletes a recipe.
/// </summary>
/// <remarks>
/// It reads and writes through <see cref="RSipeDbContext"/> directly: EF Core is the repository here,
/// and the tests run it on a real SQLite file.
/// </remarks>
public sealed class RecipeOrchestrator(RSipeDbContext database)
{
    /// <summary>
    /// Every published recipe and the caller's own drafts, newest first: by publish time, and by
    /// creation time for a draft.
    /// </summary>
    public Task<RecipeSummary[]> ListAsync(int me, CancellationToken cancellationToken) =>
        VisibleRecipes(me)
            .AsNoTracking()
            .OrderByDescending(r => r.PublishedAt ?? r.CreatedAt)
            .ThenByDescending(r => r.Id)
            .Select(r => new RecipeSummary(
                r.Id,
                r.Name,
                r.Types,
                r.ReadyInMinutes,
                r.Author.DisplayName == "" ? null : r.Author.DisplayName,
                r.PublishedAt == null,
                r.AuthorId == me))
            .ToArrayAsync(cancellationToken);

    public async Task<RecipeResult> GetAsync(int id, int me, CancellationToken cancellationToken)
    {
        var recipe = await LoadAsync(id, cancellationToken, tracking: false);
        return recipe is null || !CanSee(recipe, me)
            ? RecipeResult.Of(RecipeOutcome.NotFound)
            : new RecipeResult(RecipeOutcome.Ok, ToDetails(recipe, me), []);
    }

    /// <summary>Creates a draft for the caller.</summary>
    public async Task<RecipeResult> CreateAsync(RecipeSave save, int me, CancellationToken cancellationToken)
    {
        var errors = RecipeRules.CheckSave(save);
        if (errors.Count > 0)
            return RecipeResult.Broken(errors);

        var (lines, lineErrors) = await ResolveLinesAsync(save.Ingredients, me, cancellationToken);
        if (lineErrors.Count > 0)
            return RecipeResult.Broken(lineErrors);

        var now = DateTime.UtcNow;
        var recipe = new Recipe { AuthorId = me, CreatedAt = now, UpdatedAt = now, Version = 1 };
        Apply(recipe, save, lines);
        database.Recipes.Add(recipe);
        await database.SaveChangesAsync(cancellationToken);

        var created = await LoadAsync(recipe.Id, cancellationToken, tracking: false);
        return new RecipeResult(RecipeOutcome.Created, ToDetails(created!, me), []);
    }

    /// <summary>
    /// Saves the whole recipe over the stored one, when <see cref="RecipeSave.Version"/> is still the
    /// stored version.
    /// </summary>
    public async Task<RecipeResult> SaveAsync(int id, RecipeSave save, int me, CancellationToken cancellationToken)
    {
        var recipe = await LoadAsync(id, cancellationToken, tracking: true);
        if (Refuse(recipe, me) is { } refused)
            return refused;
        if (save.Version != recipe!.Version)
            return RecipeResult.Of(RecipeOutcome.Stale);

        // A published recipe keeps to the publish rules, so it never ends up without a type, an
        // ingredient or a step.
        var errors = recipe.PublishedAt is null ? RecipeRules.CheckSave(save) : RecipeRules.CheckPublish(save);
        if (errors.Count > 0)
            return RecipeResult.Broken(errors);

        var (lines, lineErrors) = await ResolveLinesAsync(save.Ingredients, me, cancellationToken);
        if (lineErrors.Count > 0)
            return RecipeResult.Broken(lineErrors);

        // Only now are the names of the ingredients known, also for a line that came by id.
        if (recipe.PublishedAt is not null)
        {
            var uncovered = RecipeRules.CheckCoverage(lines.Select(line => CoverageOf(line.Ingredient)), save.Steps);
            if (uncovered.Count > 0)
                return RecipeResult.Broken(uncovered);
        }

        Apply(recipe, save, lines);
        recipe.Version++;
        recipe.UpdatedAt = DateTime.UtcNow;
        return await TrySaveAsync(cancellationToken)
            ? new RecipeResult(RecipeOutcome.Ok, ToDetails(recipe, me), [])
            : RecipeResult.Of(RecipeOutcome.Stale);
    }

    /// <summary>Publishes a draft that keeps to the publish rules; a published recipe stays as it is.</summary>
    public async Task<RecipeResult> PublishAsync(int id, int me, CancellationToken cancellationToken)
    {
        var recipe = await LoadAsync(id, cancellationToken, tracking: true);
        if (Refuse(recipe, me) is { } refused)
            return refused;

        if (recipe!.PublishedAt is null)
        {
            var save = ToSave(recipe);
            var errors = RecipeRules.CheckPublish(save)
                .Concat(RecipeRules.CheckCoverage(recipe.Ingredients.Select(line => CoverageOf(line.Ingredient)), save.Steps))
                .ToList();
            if (errors.Count > 0)
                return RecipeResult.Broken(errors);

            var now = DateTime.UtcNow;
            recipe.PublishedAt = now;
            recipe.UpdatedAt = now;
            recipe.Version++;
            if (!await TrySaveAsync(cancellationToken))
                return RecipeResult.Of(RecipeOutcome.Stale);
        }

        return new RecipeResult(RecipeOutcome.Ok, ToDetails(recipe, me), []);
    }

    public async Task<RecipeOutcome> DeleteAsync(int id, int me, CancellationToken cancellationToken)
    {
        var recipe = await database.Recipes.FirstOrDefaultAsync(r => r.Id == id, cancellationToken);
        if (Refuse(recipe, me) is { } refused)
            return refused.Outcome;

        database.Recipes.Remove(recipe!);
        await database.SaveChangesAsync(cancellationToken);
        return RecipeOutcome.Ok;
    }

    /// <summary>
    /// The catalogue for the ingredient picker: id and names. An ingredient shows when its labels
    /// are checked (the seed list counts as checked), a published recipe uses it, or a recipe of
    /// the caller uses it. So a new ingredient typed in someone else's draft stays hidden until a
    /// published recipe uses it.
    /// </summary>
    public Task<IngredientName[]> ListIngredientsAsync(int me, CancellationToken cancellationToken) =>
        VisibleIngredients(me)
            .AsNoTracking()
            .OrderBy(i => i.Id)
            .Select(i => new IngredientName(i.Id, i.NameNl, i.PluralNl, i.NameEn, i.PluralEn))
            .ToArrayAsync(cancellationToken);

    // The catalogue rule: the picker and the lookup by id share it, so a hidden ingredient's names
    // can't be read by guessing its id.
    private IQueryable<Ingredient> VisibleIngredients(int me)
    {
        var recipes = VisibleRecipes(me);
        return database.Ingredients.Where(i => i.LabelsVerified
            || recipes.Any(r => r.Ingredients.Any(line => line.IngredientId == i.Id)));
    }

    // Every published recipe and the caller's own drafts.
    private IQueryable<Recipe> VisibleRecipes(int me) =>
        database.Recipes.Where(r => r.PublishedAt != null || r.AuthorId == me);

    private static bool CanSee(Recipe recipe, int me) => recipe.PublishedAt is not null || recipe.AuthorId == me;

    // Someone else's draft counts as not found; someone else's published recipe as not theirs to change.
    private static RecipeResult? Refuse(Recipe? recipe, int me) =>
        recipe is null || !CanSee(recipe, me) ? RecipeResult.Of(RecipeOutcome.NotFound)
        : recipe.AuthorId != me ? RecipeResult.Of(RecipeOutcome.NotAuthor)
        : null;

    private async Task<Recipe?> LoadAsync(int id, CancellationToken cancellationToken, bool tracking)
    {
        var query = database.Recipes
            .Include(r => r.Author)
            .Include(r => r.Ingredients).ThenInclude(line => line.Ingredient)
            .Include(r => r.Steps)
            .AsSplitQuery();
        return await (tracking ? query : query.AsNoTracking()).FirstOrDefaultAsync(r => r.Id == id, cancellationToken);
    }

    // Finds each line's catalogue ingredient: by id, or by name for a new one. A new name reuses an
    // ingredient with the same normalized name in either language, else becomes a new ingredient.
    private async Task<(List<RecipeIngredient> Lines, List<RuleError> Errors)> ResolveLinesAsync(
        IReadOnlyList<RecipeIngredientSave> saves, int me, CancellationToken cancellationToken)
    {
        var ids = saves.Where(s => s.IngredientId is not null).Select(s => s.IngredientId!.Value).Distinct().ToArray();
        var byId = await VisibleIngredients(me).Where(i => ids.Contains(i.Id)).ToDictionaryAsync(i => i.Id, cancellationToken);

        var newNames = saves.Where(s => s.IngredientId is null)
            .Select(s => TextNormalizer.Normalize(s.NewIngredientName!))
            .Distinct(StringComparer.Ordinal)
            .ToArray();
        var known = await database.Ingredients
            .Where(i => newNames.Contains(i.NameNlNormalized!) || newNames.Contains(i.NameEnNormalized!))
            .OrderBy(i => i.Id)
            .ToListAsync(cancellationToken);
        var byName = new Dictionary<string, Ingredient>(StringComparer.Ordinal);
        foreach (var ingredient in known)
        {
            if (ingredient.NameNlNormalized is { } dutch)
                byName.TryAdd(dutch, ingredient);
            if (ingredient.NameEnNormalized is { } english)
                byName.TryAdd(english, ingredient);
        }

        var lines = new List<RecipeIngredient>(saves.Count);
        var errors = new List<RuleError>();
        for (var index = 0; index < saves.Count; index++)
        {
            var save = saves[index];
            Ingredient ingredient;
            if (save.IngredientId is { } ingredientId)
            {
                if (!byId.TryGetValue(ingredientId, out ingredient!))
                {
                    errors.Add(new RuleError($"ingredients[{index}].ingredient", RecipeRule.UnknownValue));
                    continue;
                }
            }
            else
            {
                var name = save.NewIngredientName!.Trim();
                var normalized = TextNormalizer.Normalize(name);
                if (!byName.TryGetValue(normalized, out ingredient!))
                {
                    ingredient = save.NewIngredientLanguage == "nl"
                        ? new Ingredient { NameNl = name, NameNlNormalized = normalized }
                        : new Ingredient { NameEn = name, NameEnNormalized = normalized };
                    byName[normalized] = ingredient;
                }
            }

            lines.Add(new RecipeIngredient
            {
                Position = index,
                Amount = save.Amount,
                Unit = save.Unit,
                Ingredient = ingredient,
                Section = Blank(save.Section),
                Note = Blank(save.Note),
                DontScale = save.DontScale,
            });
        }

        return (lines, errors);
    }

    private static void Apply(Recipe recipe, RecipeSave save, List<RecipeIngredient> lines)
    {
        recipe.Name = save.Name.Trim();
        recipe.NameNormalized = TextNormalizer.Normalize(recipe.Name);
        recipe.Description = Blank(save.Description);
        recipe.Types = save.Types;
        recipe.YieldAmount = save.YieldAmount;
        recipe.YieldUnit = save.YieldUnit;
        recipe.ReadyInMinutes = save.ReadyInMinutes;
        recipe.StepLayout = save.StepLayout;
        recipe.SourceKind = save.SourceKind;
        recipe.SourceName = save.SourceKind is SourceKind.Website or SourceKind.Product ? Blank(save.SourceName) : null;
        recipe.SourceBrand = save.SourceKind is SourceKind.Product ? Blank(save.SourceBrand) : null;
        recipe.SourceLink = save.SourceKind is SourceKind.Website or SourceKind.Product ? Blank(save.SourceLink) : null;

        recipe.Ingredients.Clear();
        recipe.Ingredients.AddRange(lines);
        recipe.Steps.Clear();
        recipe.Steps.AddRange(save.Steps.Select((step, index) => new Step
        {
            Position = index,
            Text = step.Text.Trim(),
            DurationMinutes = step.DurationMinutes,
            IsPrep = step.IsPrep,
        }));
    }

    // Two saves at the same time: the version check in the UPDATE lets only the first through.
    private async Task<bool> TrySaveAsync(CancellationToken cancellationToken)
    {
        try
        {
            await database.SaveChangesAsync(cancellationToken);
            return true;
        }
        catch (DbUpdateConcurrencyException)
        {
            return false;
        }
    }

    // An ingredient that is not saved yet has no id: key it by its name, as the editor does.
    private static CoverageIngredient CoverageOf(Ingredient ingredient) =>
        ingredient.Id == 0
            ? CoverageIngredient.New(ingredient.NameNl ?? ingredient.NameEn ?? "")
            : CoverageIngredient.Of(NameOf(ingredient));

    private static IngredientName NameOf(Ingredient ingredient) =>
        new(ingredient.Id, ingredient.NameNl, ingredient.PluralNl, ingredient.NameEn, ingredient.PluralEn);

    private static string? Blank(string? text) => string.IsNullOrWhiteSpace(text) ? null : text.Trim();

    private static RecipeSave ToSave(Recipe recipe) => new(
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
        recipe.Steps.OrderBy(step => step.Position).Select(step => new RecipeStep(step.Text, step.DurationMinutes, step.IsPrep)).ToArray());

    private static RecipeDetails ToDetails(Recipe recipe, int me) => new(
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
            .Select(line => new RecipeIngredientLine(
                line.Amount,
                line.Unit,
                NameOf(line.Ingredient),
                line.Section,
                line.Note,
                line.DontScale))
            .ToArray(),
        recipe.Steps.OrderBy(step => step.Position).Select(step => new RecipeStep(step.Text, step.DurationMinutes, step.IsPrep)).ToArray());
}
