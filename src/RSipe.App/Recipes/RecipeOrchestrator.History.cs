using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using RSipe.App.Ingredients;
using RSipe.DAL.Entities;
using RSipe.Lib.Recipes;

namespace RSipe.App.Recipes;

// The history of a recipe: keeping it as it was before a new round of editing, and the list, read and restore for the
// author and the admin.
public sealed partial class RecipeOrchestrator
{
    /// <summary>A change this long after the one before it starts a new round of editing.</summary>
    private static readonly TimeSpan RevisionPause = TimeSpan.FromHours(3);

    /// <summary>The newest versions a recipe keeps.</summary>
    private const int RevisionsKept = 20;

    public async Task<(RecipeOutcome Outcome, RecipeRevisionList? History)> HistoryAsync(int id, int me, bool admin, CancellationToken cancellationToken)
    {
        var recipe = await LoadAsync(id, cancellationToken, tracking: false);
        if (RefuseUnlessAdmin(recipe, me, admin) is { } refused)
            return (refused.Outcome, null);

        var revisions = await database.RecipeRevisions.AsNoTracking()
            .Where(revision => revision.RecipeId == id)
            .OrderByDescending(revision => revision.Id)
            .ToListAsync(cancellationToken);
        var now = RecipeMapping.ToSave(recipe!);
        var saves = await WithReplacementsAsync([.. revisions.Select(Read)], recipe!.Language, me, cancellationToken);
        return (RecipeOutcome.Ok, new RecipeRevisionList(
            recipe!.Name,
            [.. revisions.Zip(saves, (revision, save) => new RecipeRevisionSummary(revision.Id, Utc(revision.SavedAt), RecipeDiff.Of(save, now)))]));
    }

    public async Task<(RecipeOutcome Outcome, RecipeRevisionDetails? Revision)> RevisionAsync(int id, int revisionId, int me, bool admin, CancellationToken cancellationToken)
    {
        var recipe = await LoadAsync(id, cancellationToken, tracking: false);
        if (RefuseUnlessAdmin(recipe, me, admin) is { } refused)
            return (refused.Outcome, null);

        var revision = await FindRevisionAsync(id, revisionId, cancellationToken);
        if (revision is null)
            return (RecipeOutcome.NotFound, null);

        var data = Read(revision);
        var compared = await WithReplacementsAsync([data], recipe!.Language, me, cancellationToken);
        return (RecipeOutcome.Ok, new RecipeRevisionDetails(
            Utc(revision.SavedAt), recipe!.Version, AsItWas(recipe, data, me), RecipeDiff.Of(compared[0], RecipeMapping.ToSave(recipe))));
    }

    /// <summary>
    /// Saves a version over the recipe, as a save does, and keeps the recipe as it is now first, however short ago its
    /// last edit was. <paramref name="version"/> is the recipe's version the caller saw: another one is stale.
    /// </summary>
    public async Task<RecipeResult> RestoreAsync(int id, int revisionId, int version, int me, bool admin, CancellationToken cancellationToken)
    {
        await using var transaction = await database.Database.BeginTransactionAsync(cancellationToken);
        var recipe = await LoadAsync(id, cancellationToken, tracking: true);
        if (RefuseUnlessAdmin(recipe, me, admin) is { } refused)
            return refused;

        // Read before the save below, which can drop the oldest version: the one being restored.
        var revision = await FindRevisionAsync(id, revisionId, cancellationToken);
        if (revision is null)
            return RecipeResult.Of(RecipeOutcome.NotFound);
        if (version != recipe!.Version)
            return RecipeResult.Of(RecipeOutcome.Stale);

        var save = await RestorableAsync(Read(revision), recipe.Language, me, cancellationToken);
        return await WriteAsync(recipe, save with { Version = recipe.Version }, me, admin, keepNow: true, transaction, cancellationToken);
    }

    // The versions' saves with each ingredient the admin replaced written as the remove writes the stored recipe: the
    // replacement's id, and its words in the steps, plurals too. So a replacement alone is no difference, and a restore
    // writes the new words. The old words come from the version's own names: a replaced ingredient is gone from the catalogue.
    private async Task<IReadOnlyList<RecipeSave>> WithReplacementsAsync(
        IReadOnlyList<RecipeRevisionData> versions, string? language, int me, CancellationToken cancellationToken)
    {
        var ids = versions.SelectMany(version => LinesOf(version.Recipe)).Select(line => line.IngredientId).OfType<int>().Distinct().ToArray();
        var removed = await database.RemovedIngredients.AsNoTracking()
            .Where(row => row.ReplacedById != null && ids.Contains(row.OldId))
            .OrderBy(row => row.Id)
            .ToListAsync(cancellationToken);
        var targetIds = removed.Select(row => row.ReplacedById!.Value).Distinct().ToArray();
        var targets = removed.Count == 0
            ? []
            : await VisibleIngredients(me).Where(ingredient => targetIds.Contains(ingredient.Id))
                .ToDictionaryAsync(ingredient => ingredient.Id, cancellationToken);
        return [.. versions.Select(Replaced)];

        RecipeSave Replaced(RecipeRevisionData version)
        {
            var save = version.Recipe;
            var ingredients = version.Names.ToDictionary(name => name.Id, IngredientOf);
            foreach (var row in removed)
            {
                if (!targets.TryGetValue(row.ReplacedById!.Value, out var target) || !ingredients.Remove(row.OldId, out var old))
                    continue;

                var own = save.Language ?? language;
                var swaps = IngredientAdminOrchestrator.ReplaceSwaps(old, target).OrderBy(swap => swap.Language == own ? 0 : 1).ToList();
                var renamed = WithLines(save, line => line.IngredientId == row.OldId ? line with { IngredientId = target.Id } : line);
                save = RemovedWords.Rewrite(renamed, swaps, ingredients.Values);
                ingredients[target.Id] = target;
            }

            return save;
        }
    }

    private static Ingredient IngredientOf(IngredientName name) => new()
    {
        Id = name.Id,
        NameNl = name.NameNl,
        PluralNl = name.PluralNl,
        NameEn = name.NameEn,
        PluralEn = name.PluralEn,
        Diet = name.Diet,
        Allergens = name.Allergens,
        ShortNames = name.ShortNames,
    };

    // Every ingredient line of a save: the recipe's own and those its variations change to.
    private static IEnumerable<RecipeIngredientSave> LinesOf(RecipeSave save) =>
        save.Ingredients.Concat((save.Variations ?? []).SelectMany(variation => variation.Changes).Select(change => change.To).OfType<RecipeIngredientSave>());

    private static RecipeSave WithLines(RecipeSave save, Func<RecipeIngredientSave, RecipeIngredientSave> line) => save with
    {
        Ingredients = [.. save.Ingredients.Select(line)],
        Variations = [.. (save.Variations ?? []).Select(variation => variation with
        {
            Changes = [.. variation.Changes.Select(change => change with { To = change.To is null ? null : line(change.To) })],
        })],
    };

    // Keeps the stored recipe as a version before a save replaces it, and drops the oldest ones above the limit.
    private async Task KeepRevisionAsync(Recipe recipe, DateTime savedAt, CancellationToken cancellationToken)
    {
        var ingredients = recipe.Ingredients.Select(line => line.Ingredient)
            .Concat(recipe.Variations.SelectMany(variation => variation.Changes).Select(change => change.Ingredient).OfType<Ingredient>())
            .DistinctBy(ingredient => ingredient.Id)
            .Select(RecipeMapping.NameOf)
            .ToArray();
        var data = new RecipeRevisionData(RecipeMapping.ToSave(recipe), ingredients);

        var tooOld = await database.RecipeRevisions
            .Where(revision => revision.RecipeId == recipe.Id)
            .OrderByDescending(revision => revision.Id)
            .Select(revision => revision.Id)
            .Skip(RevisionsKept - 1)
            .ToListAsync(cancellationToken);
        if (tooOld.Count > 0)
        {
            await database.RecipeRevisions.Where(revision => tooOld.Contains(revision.Id)).ExecuteDeleteAsync(cancellationToken);
        }

        database.RecipeRevisions.Add(new RecipeRevision
        {
            RecipeId = recipe.Id,
            SavedAt = savedAt,
            Json = JsonSerializer.Serialize(data, RevisionJsonContext.Default.RecipeRevisionData),
        });
    }

    // The save that puts a version back. An ingredient the admin replaced is written as its replacement. One the caller
    // can't pick (hidden, as no recipe uses it, or gone without a replacement) goes by the name the version kept.
    private async Task<RecipeSave> RestorableAsync(RecipeRevisionData data, string? language, int me, CancellationToken cancellationToken)
    {
        var save = (await WithReplacementsAsync([data], language, me, cancellationToken))[0];
        var ids = LinesOf(save).Select(line => line.IngredientId).OfType<int>().Distinct().ToArray();
        var findable = await VisibleIngredients(me).Where(ingredient => ids.Contains(ingredient.Id)).Select(ingredient => ingredient.Id).ToListAsync(cancellationToken);

        var names = data.Names.ToDictionary(name => name.Id);
        RecipeIngredientSave Line(RecipeIngredientSave line)
        {
            if (line.IngredientId is not { } id || findable.Contains(id))
                return line;

            var name = names[id];
            var dutch = name.NameNl is not null && ((save.Language ?? language) == RecipeLanguages.Dutch || name.NameEn is null);
            return line with
            {
                IngredientId = null,
                NewIngredientName = dutch ? name.NameNl : name.NameEn,
                NewIngredientLanguage = dutch ? RecipeLanguages.Dutch : RecipeLanguages.English,
            };
        }

        // A save without a barcode keeps the stored one; an empty one takes it off.
        return WithLines(save, Line) with { SourceBarcode = save.SourceBarcode ?? "" };
    }

    // The version as a recipe to read: the stored save copied onto a throwaway recipe, with the ingredients as the version named them.
    private static RecipeDetails AsItWas(Recipe stored, RecipeRevisionData data, int me)
    {
        var ingredients = data.Names.ToDictionary(name => name.Id, IngredientOf);
        RecipeIngredient Line(RecipeIngredientSave line, int position) => new()
        {
            Position = position,
            Amount = line.Amount,
            Unit = line.Unit,
            Ingredient = ingredients[line.IngredientId!.Value],
            Section = line.Section,
            Note = line.Note,
            DontScale = line.DontScale,
        };

        var save = data.Recipe;
        var copy = new Recipe
        {
            Id = stored.Id,
            AuthorId = stored.AuthorId,
            Author = stored.Author,
            PublishedAt = stored.PublishedAt,
            Version = stored.Version,
        };
        Apply(
            copy,
            save,
            [.. save.Ingredients.Select(Line)],
            [.. (save.Variations ?? []).Select(variation => variation.Changes.Select((change, c) => change.To is null ? null : Line(change.To, c)).ToList())]);
        return RecipeMapping.ToDetails(copy, me);
    }

    private Task<RecipeRevision?> FindRevisionAsync(int id, int revisionId, CancellationToken cancellationToken) =>
        database.RecipeRevisions.AsNoTracking().FirstOrDefaultAsync(revision => revision.Id == revisionId && revision.RecipeId == id, cancellationToken);

    private static RecipeRevisionData Read(RecipeRevision revision) =>
        JsonSerializer.Deserialize(revision.Json, RevisionJsonContext.Default.RecipeRevisionData)!;

    // SQLite gives back times without a kind. They are UTC, and the JSON must say so.
    private static DateTime Utc(DateTime time) => DateTime.SpecifyKind(time, DateTimeKind.Utc);
}
