using Microsoft.EntityFrameworkCore;
using RSipe.App.Recipes;
using RSipe.DAL;
using RSipe.DAL.Entities;
using RSipe.Lib.Recipes;
using RSipe.Lib.Text;
using RSipe.Lib.Translation;

namespace RSipe.App.Translations;

/// <summary>
/// Translates what is waiting: each published recipe whose version is not translated yet, and each contributed variation edited
/// since its last translation. One provider call per recipe or variation, for the texts without a translation of their original only: a text
/// whose original has the fingerprint of a stored translation reuses it, also at another position. Never logs a recipe's text.
/// </summary>
public sealed class TranslationOrchestrator(
    RSipeDbContext database, TranslationBudget budget, TimeProvider clock, ILogger<TranslationOrchestrator> logger, ITranslator? translator = null)
{
    private const int GlossaryMax = 100;

    // The app starts without a provider (no key): the container then gives no translator, and the sweep never runs.
    private ITranslator Provider => translator ?? throw new InvalidOperationException("No translation provider is set up: set Translation__ApiKey");

    // What a recipe or a contributed variation holds for the sweep.
    private sealed record Unit(
        string Label,
        int RecipeId,
        int? ContributionId,
        Dictionary<string, string> Texts,
        List<Ingredient> Ingredients,
        TextLanguage? Language);

    /// <summary>
    /// Translates every recipe and contributed variation that is waiting, the ones tried longest ago first. Returns false when it
    /// stopped before the end: the daily cap, the credit, the key or the rate limit stopped it, and the next sweep tries again.
    /// </summary>
    public async Task<bool> SweepAsync(CancellationToken cancellationToken)
    {
        var recipeIds = await database.Recipes.AsNoTracking()
            .Where(r => r.PublishedAt != null && r.TranslatedVersion != r.Version)
            .OrderBy(r => r.TranslationTriedAt).ThenBy(r => r.Id)
            .Select(r => r.Id)
            .ToListAsync(cancellationToken);
        foreach (var id in recipeIds)
        {
            if (!await TranslateRecipeAsync(id, cancellationToken))
                return false;
        }

        var contributionIds = await database.Contributions.AsNoTracking()
            .Where(c => c.TranslatedFor != c.UpdatedAt && database.Recipes.Any(r => r.Id == c.RecipeId && r.PublishedAt != null))
            .OrderBy(c => c.TranslationTriedAt).ThenBy(c => c.Id)
            .Select(c => c.Id)
            .ToListAsync(cancellationToken);
        foreach (var id in contributionIds)
        {
            if (!await TranslateContributionAsync(id, cancellationToken))
                return false;
        }

        return true;
    }

    /// <summary>Translates one recipe. Returns false when the sweep should stop (see <see cref="SweepAsync"/>).</summary>
    public async Task<bool> TranslateRecipeAsync(int id, CancellationToken cancellationToken)
    {
        database.ChangeTracker.Clear();
        var recipe = await new RecipeOrchestrator(database).LoadAsync(id, cancellationToken, tracking: false);
        if (recipe is null || recipe.PublishedAt is null)
            return true;

        var details = RecipeOrchestrator.ToDetails(recipe, me: 0);
        var ingredients = recipe.Ingredients.Select(line => line.Ingredient)
            .Concat(recipe.Variations.SelectMany(variation => variation.Changes).Select(change => change.Ingredient).OfType<Ingredient>())
            .DistinctBy(ingredient => ingredient.Id)
            .ToList();
        var unit = new Unit($"recipe {id}", id, null, RecipeTexts.Of(details), ingredients, recipe.Language);
        var version = recipe.Version;
        return await RunAsync(
            unit,
            (language, now) => database.Recipes.Where(r => r.Id == id).ExecuteUpdateAsync(
                set => set.SetProperty(r => r.Language, language).SetProperty(r => r.TranslatedVersion, version).SetProperty(r => r.TranslationTriedAt, now),
                cancellationToken),
            now => database.Recipes.Where(r => r.Id == id).ExecuteUpdateAsync(set => set.SetProperty(r => r.TranslationTriedAt, now), cancellationToken),
            cancellationToken);
    }

    /// <summary>Translates one contributed variation. Returns false when the sweep should stop (see <see cref="SweepAsync"/>).</summary>
    public async Task<bool> TranslateContributionAsync(int id, CancellationToken cancellationToken)
    {
        database.ChangeTracker.Clear();
        var contribution = await database.Contributions.AsNoTracking()
            .Include(c => c.Creator)
            .Include(c => c.Changes).ThenInclude(change => change.Ingredient)
            .Include(c => c.Steps)
            .FirstOrDefaultAsync(c => c.Id == id, cancellationToken);
        if (contribution is null)
            return true;

        var variation = ContributionMapper.ToWire(contribution, me: 0, admin: false, [], []).Variation;
        var ingredients = contribution.Changes.Select(change => change.Ingredient).OfType<Ingredient>().DistinctBy(ingredient => ingredient.Id).ToList();
        var unit = new Unit($"recipe {contribution.RecipeId} variation {id}", contribution.RecipeId, id, RecipeTexts.Of(variation), ingredients, contribution.Language);
        var updatedAt = contribution.UpdatedAt;
        return await RunAsync(
            unit,
            (language, now) => database.Contributions.Where(c => c.Id == id).ExecuteUpdateAsync(
                set => set.SetProperty(c => c.Language, language).SetProperty(c => c.TranslatedFor, updatedAt).SetProperty(c => c.TranslationTriedAt, now),
                cancellationToken),
            now => database.Contributions.Where(c => c.Id == id).ExecuteUpdateAsync(set => set.SetProperty(c => c.TranslationTriedAt, now), cancellationToken),
            cancellationToken);
    }

    private async Task<bool> RunAsync(
        Unit unit,
        Func<TextLanguage?, DateTime, Task<int>> markDone,
        Func<DateTime, Task<int>> markTried,
        CancellationToken cancellationToken)
    {
        var rows = await database.TextTranslations
            .Where(t => t.RecipeId == unit.RecipeId && t.ContributionId == unit.ContributionId)
            .ToListAsync(cancellationToken);
        var hashes = unit.Texts.ToDictionary(pair => pair.Key, pair => TextHash.Of(pair.Value), StringComparer.Ordinal);
        var names = NamesToTranslate(unit.Ingredients);
        var glossary = unit.Ingredients
            .Where(ingredient => ingredient.NameNl is not null && ingredient.NameEn is not null)
            .Take(GlossaryMax)
            .Select(ingredient => new GlossaryEntry(ingredient.NameNl!, ingredient.NameEn!))
            .ToList();
        var language = unit.Language;

        // A second pass happens only when the language turned out to be another one than stored: then every text is translated again.
        for (var pass = 0; pass < 2; pass++)
        {
            var known = language is TextLanguage.Dutch or TextLanguage.English;
            var current = rows.ToDictionary(row => row.Key, StringComparer.Ordinal);
            var pending = unit.Texts.Keys
                .Where(key => !known || !(current.TryGetValue(key, out var row) && row.SourceHash == hashes[key]))
                .ToList();

            // A text that stands at another position now, or that was translated before, keeps its translation.
            if (known)
            {
                var byHash = rows.GroupBy(row => row.SourceHash).ToDictionary(group => group.Key, group => group.First().Text, StringComparer.Ordinal);
                foreach (var key in pending.ToList())
                {
                    if (byHash.TryGetValue(hashes[key], out var reused))
                    {
                        Store(unit, rows, key, hashes[key], reused);
                        pending.Remove(key);
                    }
                }
            }

            if (pending.Count == 0 && names.Count == 0)
            {
                Forget(rows, unit.Texts, hashes);
                return await FinishAsync(unit, language, markDone, markTried, cancellationToken);
            }

            if (!budget.TryTake())
            {
                logger.LogWarning("Translation of {Unit} waits: the daily cap of calls is reached", unit.Label);
                return false;
            }

            TranslationResult result;
            try
            {
                result = await Provider.TranslateAsync(
                    new TranslationRequest(pending.ToDictionary(key => key, key => unit.Texts[key], StringComparer.Ordinal), glossary, names), cancellationToken);
            }
            catch (TranslationException exception)
            {
                await markTried(clock.GetUtcNow().UtcDateTime);
                logger.LogWarning(exception, "Translation of {Unit} failed: {Failure}", unit.Label, exception.Failure);
                // A bad answer is about this recipe: go on with the next. The other failures hit every recipe: stop and try at the next sweep.
                return exception.Failure == TranslationFailure.BadAnswer;
            }

            logger.LogInformation(
                "Translated {Unit}: {Texts} texts asked, {Done} translated, {Names} names, language {Language}, {InputTokens} tokens in, {OutputTokens} out",
                unit.Label, pending.Count, result.Texts.Count, result.Names.Count, result.Language, result.Usage.InputTokens, result.Usage.OutputTokens);
            await NameIngredientsAsync(result.Names, cancellationToken);
            names = [];

            if (pending.Count == 0)
                return await FinishAsync(unit, language, markDone, markTried, cancellationToken);

            var detected = result.Language;
            if (language is { } before && before != detected && pending.Count < unit.Texts.Count)
            {
                // It was another language: what was stored is the wrong way round. Start again with every text.
                database.TextTranslations.RemoveRange(rows);
                rows.Clear();
                language = detected;
                continue;
            }

            language = detected;
            if (detected == TextLanguage.Other)
            {
                database.TextTranslations.RemoveRange(rows);
                rows.Clear();
            }
            else
            {
                foreach (var (key, text) in result.Texts)
                    Store(unit, rows, key, hashes[key], text);
                if (result.Texts.Count < pending.Count)
                    logger.LogWarning("Translation of {Unit} left {Missing} texts untranslated", unit.Label, pending.Count - result.Texts.Count);
                Forget(rows, unit.Texts, hashes);
            }

            return await FinishAsync(unit, language, markDone, markTried, cancellationToken);
        }

        return true;
    }

    // Saves the work, then marks the recipe or variation as done. A write that fails (the recipe was deleted meanwhile, a name is taken) is logged and skipped.
    private async Task<bool> FinishAsync(
        Unit unit, TextLanguage? language, Func<TextLanguage?, DateTime, Task<int>> markDone, Func<DateTime, Task<int>> markTried, CancellationToken cancellationToken)
    {
        try
        {
            await database.SaveChangesAsync(cancellationToken);
            await markDone(language, clock.GetUtcNow().UtcDateTime);
        }
        catch (DbUpdateException exception)
        {
            logger.LogWarning(exception, "Translation of {Unit} could not be stored", unit.Label);
            database.ChangeTracker.Clear();
            await markTried(clock.GetUtcNow().UtcDateTime);
        }

        return true;
    }

    // Adds or replaces the stored translation of one text.
    private void Store(Unit unit, List<TextTranslation> rows, string key, string hash, string text)
    {
        var row = rows.Find(existing => existing.Key == key);
        if (row is null)
        {
            row = new TextTranslation { RecipeId = unit.RecipeId, ContributionId = unit.ContributionId, Key = key };
            rows.Add(row);
            database.TextTranslations.Add(row);
        }

        row.SourceHash = hash;
        row.Text = text;
        // Only the recipe's name is searched.
        row.TextNormalized = unit.ContributionId is null && key == "name" ? TextNormalizer.Normalize(text) : null;
    }

    // Removes the stored translations of texts that are gone, or whose original does not have the fingerprint they were made from.
    private void Forget(List<TextTranslation> rows, Dictionary<string, string> texts, Dictionary<string, string> hashes)
    {
        foreach (var row in rows.Where(row => !texts.ContainsKey(row.Key) || hashes[row.Key] != row.SourceHash).ToList())
        {
            database.TextTranslations.Remove(row);
            rows.Remove(row);
        }
    }

    // The ingredients that have one name only, that nobody checked, and that the sweep did not name yet.
    private static List<NameToTranslate> NamesToTranslate(IEnumerable<Ingredient> ingredients) =>
    [
        .. ingredients
            .Where(ingredient => !ingredient.LabelsVerified && !ingredient.MachineName && (ingredient.NameNl is null) != (ingredient.NameEn is null))
            .Select(ingredient => ingredient.NameNl is { } dutch
                ? new NameToTranslate(NameKey(ingredient.Id), dutch, TextLanguage.Dutch)
                : new NameToTranslate(NameKey(ingredient.Id), ingredient.NameEn!, TextLanguage.English)),
    ];

    private static string NameKey(int id) => $"ing:{id}";

    // Gives each ingredient the name in its other language. A person's name is never replaced: only an empty language is filled, and a name that
    // another ingredient has is left out (the names are unique).
    private async Task NameIngredientsAsync(IReadOnlyDictionary<string, string> named, CancellationToken cancellationToken)
    {
        var ids = named.Keys.Where(key => key.StartsWith("ing:", StringComparison.Ordinal))
            .Select(key => int.TryParse(key.AsSpan(4), out var id) ? id : 0)
            .Where(id => id > 0)
            .ToList();
        if (ids.Count == 0)
            return;

        var ingredients = await database.Ingredients.Where(ingredient => ids.Contains(ingredient.Id)).ToListAsync(cancellationToken);
        var taken = new HashSet<string>(StringComparer.Ordinal);
        foreach (var ingredient in ingredients)
        {
            if (ingredient.LabelsVerified || (ingredient.NameNl is null) == (ingredient.NameEn is null) || !named.TryGetValue(NameKey(ingredient.Id), out var name))
                continue;

            var normalized = TextNormalizer.Normalize(name);
            if (name.Length > RecipeRules.IngredientNameMax || normalized.Length == 0 || !taken.Add(normalized))
                continue;

            if (ingredient.NameNl is null)
            {
                if (await database.Ingredients.AnyAsync(other => other.NameNlNormalized == normalized, cancellationToken))
                    continue;
                ingredient.NameNl = name;
                ingredient.NameNlNormalized = normalized;
            }
            else
            {
                if (await database.Ingredients.AnyAsync(other => other.NameEnNormalized == normalized, cancellationToken))
                    continue;
                ingredient.NameEn = name;
                ingredient.NameEnNormalized = normalized;
            }

            ingredient.MachineName = true;
        }
    }
}
