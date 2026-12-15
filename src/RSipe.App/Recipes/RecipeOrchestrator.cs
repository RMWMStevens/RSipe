using System.Linq.Expressions;
using Microsoft.EntityFrameworkCore;
using RSipe.App.Food;
using RSipe.App.Translations;
using RSipe.DAL;
using RSipe.DAL.Entities;
using RSipe.Lib.Import;
using RSipe.Lib.Photos;
using RSipe.Lib.Recipes;
using RSipe.Lib.Text;
using RSipe.Lib.Translation;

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
public sealed class RecipeOrchestrator(RSipeDbContext database, TranslationWake wake)
{
    /// <summary>
    /// The recipes <paramref name="query"/> asks for, from the published recipes and the caller's own
    /// drafts: all of them for an empty query, or, by <see cref="RecipeQuery.Scope"/>, the start screen's
    /// (own, pinned and the published ones of members who share a group with the caller) or the published ones of
    /// members in none of the caller's groups. Newest first: by publish time, and by creation time for
    /// a draft. With a search text, the recipes whose name holds every word come first.
    /// </summary>
    /// <remarks>
    /// A word matches as part of a word of the recipe's name, or of a name or plural of one of its
    /// ingredients, ignoring case and accents. No index serves a match inside a word, so it scans
    /// the visible recipes; the catalogue is read once per call and its names are matched in memory,
    /// because the plurals have no normalized column. A caller with food rules gets <see cref="RecipeSummary.BreaksRules"/>
    /// from the lines of the recipe as written (a variation's lines don't count), and <see cref="RecipeQuery.Fits"/> leaves
    /// those recipes out. Both are done in SQL, from the rules that <see cref="RuleLookup"/> reads.
    /// </remarks>
    public async Task<RecipeSummary[]> ListAsync(int me, RecipeQuery query, CancellationToken cancellationToken)
    {
        var words = query.Words;
        var rules = await RuleLookup.ReadAsync(database, me, cancellationToken);
        var breaks = rules.Breaks();
        var marked = !rules.IsEmpty;
        var found = Filter(Visible(database.Recipes, me).AsNoTracking(), me, query);
        if (query.Fits && marked)
            found = found.Where(r => !r.Ingredients.AsQueryable().Any(breaks));
        if (words.Count > 0)
        {
            var matching = await IngredientIdsPerWordAsync(words, cancellationToken);
            for (var index = 0; index < words.Count; index++)
            {
                var word = words[index];
                var ids = matching[index];
                found = found.Where(r => r.NameNormalized.Contains(word)
                    || r.Ingredients.Any(line => ids.Contains(line.IngredientId))
                    || database.TextTranslations.Any(t => t.RecipeId == r.Id && t.ContributionId == null && t.TextNormalized != null && t.TextNormalized.Contains(word)));
            }
        }

        var list = await found
            .OrderByDescending(r => r.PublishedAt ?? r.CreatedAt)
            .ThenByDescending(r => r.Id)
            .Select(r => new RecipeSummary(
                r.Id,
                r.Name,
                r.Types,
                r.ReadyInMinutes,
                r.Author.DisplayName == "" ? null : r.Author.DisplayName,
                r.PublishedAt == null,
                r.AuthorId == me,
                marked && r.Ingredients.AsQueryable().Any(breaks),
                // The card shows the box photo of a product recipe that has one, else the dish photo.
                r.SourceKind == SourceKind.Product && r.Photos.Any(p => p.Kind == PhotoKind.Box)
                    ? r.Photos.First(p => p.Kind == PhotoKind.Box).FileName
                    : r.Photos.Where(p => p.Kind == PhotoKind.Dish).Select(p => p.FileName).FirstOrDefault(),
                r.PublishedAt ?? r.CreatedAt,
                database.RecipeViews.Count(v => v.RecipeId == r.Id),
                database.RecipeViews.Where(v => v.RecipeId == r.Id && v.UserId == me).Max(v => (DateTime?)v.LastOpenedAt),
                database.RecipePins.Where(p => p.RecipeId == r.Id && p.UserId == me).Select(p => (DateTime?)p.PinnedAt).FirstOrDefault(),
                r.Language,
                null,
                r.Version,
                r.ContentStamp,
                r.Photos.Where(p => p.Kind == PhotoKind.Dish).Select(p => p.FileName).FirstOrDefault(),
                r.Photos.Where(p => p.Kind == PhotoKind.Dish).Select(p => (int?)p.Width).FirstOrDefault() ?? 0,
                r.Photos.Where(p => p.Kind == PhotoKind.Dish).Select(p => (int?)p.Height).FirstOrDefault() ?? 0))
            .ToArrayAsync(cancellationToken);
        list = await WithTranslatedNamesAsync(list, cancellationToken);
        if (words.Count == 0)
            return list;

        // The recipes whose name holds every word come first. A stable sort keeps each group newest
        // first. The check also covers the translated name, as the query's `TextNormalized` match does.
        return list.OrderBy(recipe => RecipeSorter.NameHolds(recipe, words) ? 0 : 1).ToArray();
    }

    // The machine translation of each name, where one is stored and made from the name as it is now (the fingerprint is not in SQL).
    private async Task<RecipeSummary[]> WithTranslatedNamesAsync(RecipeSummary[] list, CancellationToken cancellationToken)
    {
        if (list.Length == 0)
            return list;

        var ids = list.Where(recipe => recipe.Language is not null).Select(recipe => recipe.Id).ToList();
        var stored = await database.TextTranslations.AsNoTracking()
            .Where(t => t.ContributionId == null && t.Key == "name" && ids.Contains(t.RecipeId))
            .Select(t => new { t.RecipeId, t.SourceHash, t.Text })
            .ToListAsync(cancellationToken);
        var byRecipe = stored.ToDictionary(row => row.RecipeId);
        return
        [
            .. list.Select(recipe => byRecipe.TryGetValue(recipe.Id, out var row) && row.SourceHash == TextHash.Of(recipe.Name)
                ? recipe with { TranslatedName = row.Text }
                : recipe),
        ];
    }

    /// <summary>
    /// The members the Find page's Cook filter offers: with at least one published recipe, without the
    /// caller, the members of the caller's groups (their recipes are on the start screen) and members who left, by name.
    /// </summary>
    public async Task<Cook[]> CooksAsync(int me, CancellationToken cancellationToken)
    {
        var groupmates = Groupmates(me);
        var cooks = await database.Users.AsNoTracking()
            .Where(u => u.Id != me && u.LeftAt == null && u.DisplayName != "" && !groupmates.Contains(u.Id)
                && database.Recipes.Any(r => r.AuthorId == u.Id && r.PublishedAt != null))
            .Select(u => new Cook(u.Id, u.DisplayName))
            .ToArrayAsync(cancellationToken);
        return cooks.OrderByName(cook => cook.Name, cook => cook.Id).ToArray();
    }

    public async Task<RecipeResult> GetAsync(int id, int me, bool admin, CancellationToken cancellationToken)
    {
        var recipe = await LoadAsync(id, cancellationToken, tracking: false);
        if (recipe is null || !CanSee(recipe, me))
            return RecipeResult.Of(RecipeOutcome.NotFound);

        var pinned = await database.RecipePins.AnyAsync(pin => pin.RecipeId == id && pin.UserId == me, cancellationToken);
        // The pin goes in first: the translated copies are made from these details.
        var details = ToDetails(recipe, me, admin) with { IsPinned = pinned };
        return new RecipeResult(RecipeOutcome.Ok, details with { Translated = await StoredTranslations.BuildAsync(database, recipe, details, cancellationToken) }, []);
    }

    /// <summary>Creates a draft for the caller.</summary>
    public async Task<RecipeResult> CreateAsync(RecipeSave save, int me, CancellationToken cancellationToken)
    {
        var errors = RecipeRules.CheckSave(save);
        if (errors.Count > 0)
            return RecipeResult.Broken(errors);

        var (lines, targets, lineErrors) = await ResolveAsync(save, save.Language, me, cancellationToken);
        if (lineErrors.Count > 0)
            return RecipeResult.Broken(lineErrors);

        var now = DateTime.UtcNow;
        var recipe = new Recipe { AuthorId = me, CreatedAt = now, UpdatedAt = now, Version = 1 };
        Apply(recipe, save, lines, targets);
        await MoveMisfiledNamesAsync(0, recipe.Language, lines, targets, cancellationToken);
        database.Recipes.Add(recipe);
        await database.SaveChangesAsync(cancellationToken);

        var created = await LoadAsync(recipe.Id, cancellationToken, tracking: false);
        return new RecipeResult(RecipeOutcome.Created, ToDetails(created!, me), []);
    }

    /// <summary>
    /// Saves the whole recipe over the stored one, when <see cref="RecipeSave.Version"/> is still the
    /// stored version.
    /// </summary>
    public async Task<RecipeResult> SaveAsync(int id, RecipeSave save, int me, bool admin, CancellationToken cancellationToken)
    {
        // SQLite starts it with BEGIN IMMEDIATE, so a contributor's add, save or remove waits until this save ends,
        // and the check of the contributed variations below sees what that write left.
        await using var transaction = await database.Database.BeginTransactionAsync(cancellationToken);
        var recipe = await LoadAsync(id, cancellationToken, tracking: true);
        if (Refuse(recipe, me) is { } refused)
            return refused;
        if (save.Version != recipe!.Version)
            return RecipeResult.Of(RecipeOutcome.Stale);

        // A save from before variations existed has no list: it would drop the variations the recipe has.
        if (save.Variations is null && recipe.Variations.Count > 0)
            return RecipeResult.Broken([new RuleError("variations", RecipeRule.Required)]);

        // A published recipe keeps to the publish rules, so it never ends up without a type, an
        // ingredient or a step.
        var errors = recipe.PublishedAt is null ? RecipeRules.CheckSave(save) : RecipeRules.CheckPublish(save);
        if (errors.Count > 0)
            return RecipeResult.Broken(errors);

        var (lines, targets, lineErrors) = await ResolveAsync(save, save.Language ?? recipe.Language, me, cancellationToken);
        if (lineErrors.Count > 0)
            return RecipeResult.Broken(lineErrors);

        // Only now are the names of the ingredients known, also for a line that came by id.
        if (recipe.PublishedAt is not null)
        {
            var uncovered = CheckCoverage(save, lines.Select(line => line.Ingredient), targets.Select(row => row.Select(target => target?.Ingredient)));
            if (uncovered.Count > 0)
                return RecipeResult.Broken(uncovered);
        }

        var renamed = recipe.Name != save.Name.Trim();
        var languageBefore = recipe.Language;
        Apply(recipe, save, lines, targets);
        await MoveMisfiledNamesAsync(recipe.Id, recipe.Language, lines, targets, cancellationToken);
        // A translation made the other way round is wrong. The old translated name must not find the recipe in a search while the sweep makes the new one.
        if (recipe.Language != languageBefore)
            await database.TextTranslations.Where(t => t.RecipeId == id && t.ContributionId == null).ExecuteDeleteAsync(cancellationToken);
        else if (renamed)
            await database.TextTranslations.Where(t => t.RecipeId == id && t.ContributionId == null && t.Key == "name").ExecuteDeleteAsync(cancellationToken);
        // A box photo belongs to a product recipe: with another source it goes (its files wait for the sweep).
        if (save.SourceKind != SourceKind.Product && recipe.Photos.Find(p => p.Kind == PhotoKind.Box) is { } boxPhoto)
            database.RecipePhotos.Remove(boxPhoto);
        recipe.Version++;
        recipe.UpdatedAt = DateTime.UtcNow;
        recipe.TranslationTriedAt = null;
        ContributionRefresh.Run(recipe.Contributions, lines, save.Steps, recipe.UpdatedAt);
        if (!await TrySaveAsync(cancellationToken))
            return RecipeResult.Of(RecipeOutcome.Stale);

        await transaction.CommitAsync(cancellationToken);
        // Only a published recipe is translated; the sweep ignores a draft.
        wake.Wake();
        return new RecipeResult(RecipeOutcome.Ok, ToDetails(recipe, me, admin), []);
    }

    /// <summary>Publishes a draft that keeps to the publish rules; a published recipe stays as it is.</summary>
    public async Task<RecipeResult> PublishAsync(int id, int me, bool admin, CancellationToken cancellationToken)
    {
        var recipe = await LoadAsync(id, cancellationToken, tracking: true);
        if (Refuse(recipe, me) is { } refused)
            return refused;

        if (recipe!.PublishedAt is null)
        {
            var save = ToSave(recipe);
            var errors = RecipeRules.CheckPublish(save)
                .Concat(CheckCoverage(
                    save,
                    recipe.Ingredients.OrderBy(line => line.Position).Select(line => line.Ingredient),
                    recipe.Variations.OrderBy(variation => variation.Position)
                        .Select(variation => variation.Changes.OrderBy(change => change.Position).Select(change => change.Ingredient))))
                .ToList();
            if (errors.Count > 0)
                return RecipeResult.Broken(errors);

            var now = DateTime.UtcNow;
            recipe.PublishedAt = now;
            recipe.UpdatedAt = now;
            recipe.Version++;
            recipe.TranslationTriedAt = null;
            if (!await TrySaveAsync(cancellationToken))
                return RecipeResult.Of(RecipeOutcome.Stale);
            wake.Wake();
        }

        return new RecipeResult(RecipeOutcome.Ok, ToDetails(recipe, me, admin), []);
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
    /// The catalogue for the ingredient picker: id, names, diet and allergens. An ingredient shows when its labels
    /// are checked (the seed list counts as checked), a published recipe uses it, or a recipe of
    /// the caller uses it. So a new ingredient typed in someone else's draft stays hidden until a
    /// published recipe uses it.
    /// </summary>
    public Task<IngredientName[]> ListIngredientsAsync(int me, CancellationToken cancellationToken) =>
        VisibleIngredients(me)
            .AsNoTracking()
            .OrderBy(i => i.Id)
            .Select(NameExpression)
            .ToArrayAsync(cancellationToken);

    /// <summary>
    /// The grams in a cup of each ingredient that has a value, for the import's US units. Only the seed file sets
    /// the value, and a member's own ingredient never has one.
    /// </summary>
    public Task<GramsPerCup[]> ListGramsPerCupAsync(CancellationToken cancellationToken) =>
        database.Ingredients
            .AsNoTracking()
            .Where(i => i.GramsPerCup != null)
            .OrderBy(i => i.Id)
            .Select(i => new GramsPerCup(i.Id, i.GramsPerCup!.Value))
            .ToArrayAsync(cancellationToken);

    // The members who share a group with the caller, not the caller. Both have accepted the group: an invite counts for nothing.
    private IQueryable<int> Groupmates(int me) =>
        database.GroupMembers
            .Where(other => other.UserId != me && other.AcceptedAt != null
                && database.GroupMembers.Any(mine => mine.UserId == me && mine.GroupId == other.GroupId && mine.AcceptedAt != null))
            .Select(other => other.UserId);

    // The visible recipes that keep to the filters of the query (not its search text): the start screen's (the
    // caller's own, the ones they pinned and the published ones of their groupmates), the published ones of members
    // in none of the caller's groups, only the caller's, only one cook's published ones, or all of them.
    private IQueryable<Recipe> Filter(IQueryable<Recipe> visible, int me, RecipeQuery query)
    {
        var groupmates = Groupmates(me);
        var found = query.Scope == RecipeScope.Home
                ? visible.Where(r => r.AuthorId == me || database.RecipePins.Any(p => p.RecipeId == r.Id && p.UserId == me) || (r.PublishedAt != null && groupmates.Contains(r.AuthorId)))
            : query.Scope == RecipeScope.Others ? visible.Where(r => r.AuthorId != me && r.PublishedAt != null && !groupmates.Contains(r.AuthorId))
            : query.Mine ? visible.Where(r => r.AuthorId == me)
            : query.CookId is { } cook ? visible.Where(r => r.AuthorId == cook && r.PublishedAt != null)
            : visible;

        if (query.Types != RecipeTypes.None)
        {
            var types = query.Types;
            found = found.Where(r => (r.Types & types) != RecipeTypes.None);
        }

        if (query.ReadyMax is { } minutes)
            found = found.Where(r => r.ReadyInMinutes != null && r.ReadyInMinutes <= minutes);

        if (query.ReadyMin is { } shortest)
            found = found.Where(r => r.ReadyInMinutes != null && r.ReadyInMinutes >= shortest);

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

    // The catalogue rule: the picker and the lookup by id share it, so a hidden ingredient's names
    // can't be read by guessing its id.
    internal IQueryable<Ingredient> VisibleIngredients(int me)
    {
        var recipes = Visible(database.Recipes, me);
        return database.Ingredients.Where(i => i.LabelsVerified
            || recipes.Any(r => r.Ingredients.Any(line => line.IngredientId == i.Id)
                || r.Variations.Any(variation => variation.Changes.Any(change => change.IngredientId == i.Id))
                || r.Contributions.Any(contribution => contribution.Changes.Any(change => change.IngredientId == i.Id))));
    }

    /// <summary>The recipes of <paramref name="recipes"/> that <paramref name="me"/> may see: published ones and their own drafts.</summary>
    internal static IQueryable<Recipe> Visible(IQueryable<Recipe> recipes, int me) =>
        recipes.Where(r => r.PublishedAt != null || r.AuthorId == me);

    /// <summary>
    /// Loads what <see cref="ToDetails"/> reads, except the variations: the author, the lines with their
    /// ingredients, the steps and the photos. The shared page uses it as it is, so it shows the recipe as written;
    /// <see cref="LoadAsync"/> adds the variations.
    /// </summary>
    internal static IQueryable<Recipe> WithDetails(IQueryable<Recipe> recipes) => recipes
        .Include(r => r.Author)
        .Include(r => r.Ingredients).ThenInclude(line => line.Ingredient)
        .Include(r => r.Steps)
        .Include(r => r.Photos)
        .AsSplitQuery();

    internal static bool CanSee(Recipe recipe, int me) => recipe.PublishedAt is not null || recipe.AuthorId == me;

    // Someone else's draft counts as not found; someone else's published recipe as not theirs to change.
    private static RecipeResult? Refuse(Recipe? recipe, int me) =>
        recipe is null || !CanSee(recipe, me) ? RecipeResult.Of(RecipeOutcome.NotFound)
        : recipe.AuthorId != me ? RecipeResult.Of(RecipeOutcome.NotAuthor)
        : null;

    internal async Task<Recipe?> LoadAsync(int id, CancellationToken cancellationToken, bool tracking)
    {
        var query = WithDetails(database.Recipes)
            .Include(r => r.Variations).ThenInclude(variation => variation.Changes).ThenInclude(change => change.Ingredient)
            .Include(r => r.Variations).ThenInclude(variation => variation.Steps)
            .Include(r => r.Contributions).ThenInclude(contribution => contribution.Creator)
            .Include(r => r.Contributions).ThenInclude(contribution => contribution.Changes).ThenInclude(change => change.Ingredient)
            .Include(r => r.Contributions).ThenInclude(contribution => contribution.Changes).ThenInclude(change => change.WasIngredient)
            .Include(r => r.Contributions).ThenInclude(contribution => contribution.Steps);
        return await (tracking ? query : query.AsNoTracking()).FirstOrDefaultAsync(r => r.Id == id, cancellationToken);
    }

    // Finds the catalogue ingredient of every line of the save: the recipe's own lines, and the new line of
    // each variation's change. Targets holds, for each variation and each of its changes, the resolved line
    // (null for a leave-out). A new ingredient typed in two places is one ingredient.
    private async Task<(List<RecipeIngredient> Lines, List<List<RecipeIngredient?>> Targets, List<RuleError> Errors)> ResolveAsync(
        RecipeSave save, string? language, int me, CancellationToken cancellationToken)
    {
        var saves = new List<RecipeIngredientSave>(save.Ingredients);
        var fields = Enumerable.Range(0, save.Ingredients.Count).Select(index => $"ingredients[{index}]").ToList();
        var variations = save.Variations ?? [];
        for (var v = 0; v < variations.Count; v++)
        {
            for (var c = 0; c < variations[v].Changes.Count; c++)
            {
                if (variations[v].Changes[c].To is { } to)
                {
                    saves.Add(to);
                    fields.Add($"variations[{v}].changes[{c}].to");
                }
            }
        }

        var (resolved, errors) = await ResolveLinesAsync(saves, fields, language, me, cancellationToken);
        if (errors.Count > 0)
            return ([], [], errors);

        var next = save.Ingredients.Count;
        var targets = variations
            .Select(variation => variation.Changes.Select(change => change.To is null ? null : resolved[next++]).ToList())
            .ToList();
        return (resolved[..save.Ingredients.Count], targets, errors);
    }

    // Finds each line's catalogue ingredient: by id, or by name for a new one. A new name reuses an
    // ingredient with the same normalized name in either language, else becomes a new ingredient in the
    // language of the recipe (or variation), or the language its line names when there is none.
    internal async Task<(List<RecipeIngredient> Lines, List<RuleError> Errors)> ResolveLinesAsync(
        IReadOnlyList<RecipeIngredientSave> saves, IReadOnlyList<string> fields, string? language, int me, CancellationToken cancellationToken)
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
                    errors.Add(new RuleError($"{fields[index]}.ingredient", RecipeRule.UnknownValue));
                    continue;
                }
            }
            else
            {
                var name = save.NewIngredientName!.Trim();
                var normalized = TextNormalizer.Normalize(name);
                if (!byName.TryGetValue(normalized, out ingredient!))
                {
                    ingredient = (language ?? save.NewIngredientLanguage) == RecipeLanguages.Dutch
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

    // A member-added ingredient has one name. One typed in the app's language instead of the recipe's sits in the wrong slot:
    // "pompoenpitten" typed in the English app is in the English slot. When the recipe's language is the other one, the name
    // moves to that slot, unless another recipe, variation or contributed variation uses the ingredient (it may be right there) or
    // another ingredient has that name in the slot already. recipeId is 0 for a recipe that is not saved yet.
    private async Task MoveMisfiledNamesAsync(
        int recipeId, string? language, IEnumerable<RecipeIngredient> lines, IEnumerable<IEnumerable<RecipeIngredient?>> targets, CancellationToken cancellationToken)
    {
        if (!RecipeLanguages.IsValid(language))
            return;

        var toDutch = language == RecipeLanguages.Dutch;
        foreach (var ingredient in lines.Concat(targets.SelectMany(row => row).OfType<RecipeIngredient>()).Select(line => line.Ingredient).Where(i => i.Id != 0 && !i.LabelsVerified).DistinctBy(i => i.Id))
        {
            // The name the translation service made is not the member's: the member's own name is the one that may sit in the wrong slot.
            var inDutch = ingredient.NameNl is not null && ingredient.MachineNameLanguage != RecipeLanguages.Dutch;
            var inEnglish = ingredient.NameEn is not null && ingredient.MachineNameLanguage != RecipeLanguages.English;
            if (inDutch == inEnglish || inDutch == toDutch)
                continue;

            var id = ingredient.Id;
            var normalized = (inDutch ? ingredient.NameNlNormalized : ingredient.NameEnNormalized)!;
            var taken = toDutch
                ? await database.Ingredients.AnyAsync(i => i.Id != id && i.NameNlNormalized == normalized, cancellationToken)
                : await database.Ingredients.AnyAsync(i => i.Id != id && i.NameEnNormalized == normalized, cancellationToken);
            var used = await database.Recipes.AnyAsync(
                r => (r.Id != recipeId && (r.Ingredients.Any(line => line.IngredientId == id) || r.Variations.Any(v => v.Changes.Any(change => change.IngredientId == id))))
                    || r.Contributions.Any(c => c.Changes.Any(change => change.IngredientId == id || change.WasIngredientId == id)),
                cancellationToken);
            if (taken || used)
                continue;

            // The machine name sat in the slot the name moves to, so the move replaces it, and the next sweep makes it again.
            ingredient.MachineNameLanguage = null;
            if (toDutch)
            {
                (ingredient.NameNl, ingredient.PluralNl, ingredient.NameNlNormalized) = (ingredient.NameEn, ingredient.PluralEn, ingredient.NameEnNormalized);
                (ingredient.NameEn, ingredient.PluralEn, ingredient.NameEnNormalized) = (null, null, null);
            }
            else
            {
                (ingredient.NameEn, ingredient.PluralEn, ingredient.NameEnNormalized) = (ingredient.NameNl, ingredient.PluralNl, ingredient.NameNlNormalized);
                (ingredient.NameNl, ingredient.PluralNl, ingredient.NameNlNormalized) = (null, null, null);
            }
        }
    }

    // The coverage errors of a recipe to publish: the recipe's own, then one per variation that has an
    // ingredient none of its steps names. The lines are in the save's order, and so are the targets of
    // each variation's changes.
    private static IReadOnlyList<RuleError> CheckCoverage(
        RecipeSave save, IEnumerable<Ingredient> lines, IEnumerable<IEnumerable<Ingredient?>> targets)
    {
        var baseLines = lines.Select(CoverageOf).ToList();
        return
        [
            .. RecipeRules.CheckCoverage(baseLines, save.Steps),
            .. RecipeRules.CheckVariationCoverage(
                baseLines,
                save.Steps,
                [.. (save.Variations ?? []).Zip(targets, (variation, row) => (CoverageChangesOf(variation.Changes, row), variation.Steps))]),
        ];
    }

    // The changes of a variation as the coverage check reads them: each with the ingredient its line was resolved to.
    internal static List<CoverageChange> CoverageChangesOf(IEnumerable<RecipeVariationChangeSave> changes, IEnumerable<Ingredient?> targets) =>
        [.. changes.Zip(targets, (change, target) => new CoverageChange(change.Kind, change.FromLine, target is null ? null : CoverageOf(target)))];

    private static void Apply(Recipe recipe, RecipeSave save, List<RecipeIngredient> lines, List<List<RecipeIngredient?>> targets)
    {
        recipe.Name = save.Name.Trim();
        recipe.NameNormalized = TextNormalizer.Normalize(recipe.Name);
        recipe.Description = Blank(save.Description);
        recipe.Types = save.Types;
        recipe.YieldAmount = save.YieldAmount;
        recipe.YieldUnit = save.YieldUnit;
        recipe.ReadyInMinutes = save.ReadyInMinutes;
        recipe.StepLayout = save.StepLayout;
        recipe.Language = save.Language ?? recipe.Language;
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

        // The variations are re-created with the lines and steps, as they point at lines and steps by position.
        recipe.Variations.Clear();
        recipe.Variations.AddRange((save.Variations ?? []).Select((variation, v) => new Variation
        {
            Position = v,
            Name = variation.Name.Trim(),
            Code = variation.Code,
            Changes = [.. variation.Changes.Select((change, c) => ToChange(change, c, targets[v][c]))],
            Steps = [.. variation.Steps.Select((step, s) => new VariationStep
            {
                Position = s,
                Text = step.Text.Trim(),
                DurationMinutes = step.DurationMinutes,
                IsPrep = step.IsPrep,
                ReplacesStep = step.ReplacesStep,
                AfterStep = step.AfterStep,
            })],
        }));
    }

    private static VariationChange ToChange(RecipeVariationChangeSave change, int position, RecipeIngredient? target) => new()
    {
        Position = position,
        Kind = change.Kind,
        FromLine = change.FromLine,
        Amount = target?.Amount,
        Unit = target?.Unit ?? Unit.None,
        Ingredient = target?.Ingredient,
        Section = target?.Section,
        Note = target?.Note,
        DontScale = target?.DontScale ?? false,
    };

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
    internal static CoverageIngredient CoverageOf(Ingredient ingredient) =>
        ingredient.Id == 0
            ? CoverageIngredient.New(ingredient.NameNl ?? ingredient.NameEn ?? "")
            : CoverageIngredient.Of(NameOf(ingredient));

    // The names of an ingredient as the app sends them: one expression for the query and for a loaded row.
    private static readonly Expression<Func<Ingredient, IngredientName>> NameExpression = ingredient =>
        new IngredientName(ingredient.Id, ingredient.NameNl, ingredient.PluralNl, ingredient.NameEn, ingredient.PluralEn, ingredient.Diet, ingredient.Allergens, ingredient.ShortNames);

    private static readonly Func<Ingredient, IngredientName> NameFunction = NameExpression.Compile();

    internal static IngredientName NameOf(Ingredient ingredient) => NameFunction(ingredient);

    // A stored line (of the recipe or of a variation's change) with the catalogue's section and staple flag.
    internal static RecipeIngredientLine LineOf(Ingredient ingredient, decimal? amount, Unit unit, string? section, string? note, bool dontScale) =>
        new(amount, unit, NameOf(ingredient), section, note, dontScale, ingredient.Section, ingredient.IsStaple == true);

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
        recipe.Language);

    private static RecipeVariationStep[] StepsOf(Variation variation) =>
        [.. variation.Steps.OrderBy(step => step.Position)
            .Select(step => new RecipeVariationStep(step.Text, step.DurationMinutes, step.IsPrep, step.ReplacesStep, step.AfterStep))];

    // The recipe as the API sends it. The shared page reads it with a caller that is nobody (id 0).
    internal static RecipeDetails ToDetails(Recipe recipe, int me, bool admin = false) => new(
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
        ContributionMapper.Of(recipe, me, admin),
        PhotoOf(recipe, PhotoKind.Dish),
        recipe.SourceKind == SourceKind.Product ? PhotoOf(recipe, PhotoKind.Box) : null,
        Language: recipe.Language,
        ContentStamp: recipe.ContentStamp);

    private static PhotoInfo? PhotoOf(Recipe recipe, PhotoKind kind) =>
        recipe.Photos.Find(p => p.Kind == kind) is { } photo ? new PhotoInfo(photo.FileName, photo.Width, photo.Height, photo.SmallWidth, photo.SmallHeight) : null;
}
