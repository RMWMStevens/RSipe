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
    /// The recipes <paramref name="query"/> asks for, from the published recipes and the caller's own
    /// drafts: all of them for an empty query. Newest first: by publish time, and by creation time for
    /// a draft. With a search text, the recipes whose name holds every word come first.
    /// </summary>
    /// <remarks>
    /// A word matches as part of a word of the recipe's name, or of a name or plural of one of its
    /// ingredients, ignoring case and accents. No index serves a match inside a word, so it scans
    /// the visible recipes; the catalogue is read once per call and its names are matched in memory,
    /// because the plurals have no normalized column.
    /// </remarks>
    public async Task<RecipeSummary[]> ListAsync(int me, RecipeQuery query, CancellationToken cancellationToken)
    {
        var words = query.Words;
        var found = Filter(database.Recipes.AsNoTracking(), me, query);
        if (words.Count > 0)
        {
            var matching = await IngredientIdsPerWordAsync(words, cancellationToken);
            for (var index = 0; index < words.Count; index++)
            {
                var word = words[index];
                var ids = matching[index];
                found = found.Where(r => r.NameNormalized.Contains(word) || r.Ingredients.Any(line => ids.Contains(line.IngredientId)));
            }
        }

        var newestFirst = found
            .OrderByDescending(r => r.PublishedAt ?? r.CreatedAt)
            .ThenByDescending(r => r.Id);

        // No search text: the plain list, with only the columns the cards show.
        if (words.Count == 0)
        {
            return await newestFirst
                .Select(r => new RecipeSummary(
                    r.Id,
                    r.Name,
                    r.Types,
                    r.ReadyInMinutes,
                    r.Author.DisplayName == "" ? null : r.Author.DisplayName,
                    r.PublishedAt == null,
                    r.AuthorId == me))
                .ToArrayAsync(cancellationToken);
        }

        var rows = await newestFirst
            .Select(r => new Row(
                r.NameNormalized,
                new RecipeSummary(
                    r.Id,
                    r.Name,
                    r.Types,
                    r.ReadyInMinutes,
                    r.Author.DisplayName == "" ? null : r.Author.DisplayName,
                    r.PublishedAt == null,
                    r.AuthorId == me)))
            .ToArrayAsync(cancellationToken);

        // A stable sort, so each group keeps the newest-first order.
        return rows
            .OrderBy(row => words.All(word => row.NameNormalized.Contains(word, StringComparison.Ordinal)) ? 0 : 1)
            .Select(row => row.Summary)
            .ToArray();
    }

    /// <summary>
    /// The members the "whose recipes" filter offers: with at least one published recipe, without the
    /// caller and without members who left, by name.
    /// </summary>
    public async Task<Cook[]> CooksAsync(int me, CancellationToken cancellationToken)
    {
        var cooks = await database.Users.AsNoTracking()
            .Where(u => u.Id != me && u.LeftAt == null && u.DisplayName != ""
                && database.Recipes.Any(r => r.AuthorId == u.Id && r.PublishedAt != null))
            .Select(u => new Cook(u.Id, u.DisplayName))
            .ToArrayAsync(cancellationToken);
        // By the normalized name, so "Émile" sorts with the E names.
        return cooks.OrderBy(cook => TextNormalizer.Normalize(cook.Name), StringComparer.Ordinal).ThenBy(cook => cook.Id).ToArray();
    }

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

        var (lines, lineErrors) = await ResolveLinesAsync(save.Ingredients, cancellationToken);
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

        var (lines, lineErrors) = await ResolveLinesAsync(save.Ingredients, cancellationToken);
        if (lineErrors.Count > 0)
            return RecipeResult.Broken(lineErrors);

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
            var errors = RecipeRules.CheckPublish(ToSave(recipe));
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

    /// <summary>The catalogue for the ingredient picker: id and names.</summary>
    public Task<IngredientName[]> ListIngredientsAsync(CancellationToken cancellationToken) =>
        database.Ingredients.AsNoTracking()
            .OrderBy(i => i.Id)
            .Select(i => new IngredientName(i.Id, i.NameNl, i.PluralNl, i.NameEn, i.PluralEn))
            .ToArrayAsync(cancellationToken);

    // A recipe with the normalized name the order needs, and the summary the list shows.
    private sealed record Row(string NameNormalized, RecipeSummary Summary);

    // The visible recipes that keep to the filters of the query (not its search text): published
    // ones and the caller's drafts, or only the caller's, or only one cook's published ones.
    private static IQueryable<Recipe> Filter(IQueryable<Recipe> recipes, int me, RecipeQuery query)
    {
        var found = query.Mine ? recipes.Where(r => r.AuthorId == me)
            : query.CookId is { } cook ? recipes.Where(r => r.AuthorId == cook && r.PublishedAt != null)
            : recipes.Where(r => r.PublishedAt != null || r.AuthorId == me);

        if (query.Types != RecipeTypes.None)
        {
            var types = query.Types;
            found = found.Where(r => (r.Types & types) != RecipeTypes.None);
        }

        if (query.ReadyMax is { } minutes)
            found = found.Where(r => r.ReadyInMinutes != null && r.ReadyInMinutes <= minutes);

        foreach (var ingredientId in query.With)
            found = found.Where(r => r.Ingredients.Any(line => line.IngredientId == ingredientId));

        if (query.Without.Count > 0)
        {
            var without = query.Without;
            found = found.Where(r => !r.Ingredients.Any(line => without.Contains(line.IngredientId)));
        }

        return found;
    }

    // For each word, the ids of the catalogue ingredients with that word inside a name or a plural,
    // in either language.
    private async Task<List<int>[]> IngredientIdsPerWordAsync(IReadOnlyList<string> words, CancellationToken cancellationToken)
    {
        var catalogue = await database.Ingredients.AsNoTracking()
            .Select(i => new { i.Id, i.NameNlNormalized, i.NameEnNormalized, i.PluralNl, i.PluralEn })
            .ToArrayAsync(cancellationToken);
        var names = catalogue.Select(i => (
            i.Id,
            Names: new[]
            {
                i.NameNlNormalized,
                i.NameEnNormalized,
                i.PluralNl is { Length: > 0 } pluralNl ? TextNormalizer.Normalize(pluralNl) : null,
                i.PluralEn is { Length: > 0 } pluralEn ? TextNormalizer.Normalize(pluralEn) : null,
            })).ToArray();

        return words
            .Select(word => names
                .Where(ingredient => ingredient.Names.Any(name => name is not null && name.Contains(word, StringComparison.Ordinal)))
                .Select(ingredient => ingredient.Id)
                .ToList())
            .ToArray();
    }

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
        IReadOnlyList<RecipeIngredientSave> saves, CancellationToken cancellationToken)
    {
        var ids = saves.Where(s => s.IngredientId is not null).Select(s => s.IngredientId!.Value).Distinct().ToArray();
        var byId = await database.Ingredients.Where(i => ids.Contains(i.Id)).ToDictionaryAsync(i => i.Id, cancellationToken);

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
                new IngredientName(line.Ingredient.Id, line.Ingredient.NameNl, line.Ingredient.PluralNl, line.Ingredient.NameEn, line.Ingredient.PluralEn),
                line.Section,
                line.Note,
                line.DontScale))
            .ToArray(),
        recipe.Steps.OrderBy(step => step.Position).Select(step => new RecipeStep(step.Text, step.DurationMinutes, step.IsPrep)).ToArray());
}
