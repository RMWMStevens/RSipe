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
/// since its last translation. One provider call per recipe or variation, for the texts without a translation of their original only,
/// plus one fix call when the check flags texts. A text whose original has the fingerprint of a stored translation reuses it, also at
/// another position. Every translated text is checked against its source, and the version with fewer flags is stored. Never logs a
/// recipe's text.
/// </summary>
public sealed class TranslationOrchestrator(
    RSipeDbContext database,
    RecipeOrchestrator recipes,
    TranslationBudget budget,
    TimeProvider clock,
    ILogger<TranslationOrchestrator> logger,
    ITranslationCheck check,
    ITranslator? translator = null)
{
    private const int GlossaryMax = 100;
    private static readonly TimeSpan RetryAfter = TimeSpan.FromHours(1);

    // The app starts without a provider (no key): the container then gives no translator, and the sweep never runs.
    private ITranslator Provider => translator ?? throw new InvalidOperationException("No translation provider is set up: set Mistral__ApiKey");

    // What a recipe or a contributed variation holds for the sweep.
    // CurrentLanguage reads the language as it is stored now: the author may change it while the provider works.
    private sealed record Work(
        string Label,
        int RecipeId,
        int? ContributionId,
        Dictionary<string, string> Texts,
        List<Ingredient> Ingredients,
        TextLanguage Language,
        Func<Task<TextLanguage?>> CurrentLanguage);

    /// <summary>
    /// Translates every recipe and contributed variation that is waiting, the ones tried longest ago first. A recipe with no language
    /// (one saved before the field existed) waits for its next save. Returns false when it stopped before the end: the daily cap, the
    /// credit, the key, the rate limit or a provider that is not available stopped it. The next sweep goes on with the rest; a
    /// recipe whose call failed waits RetryAfter.
    /// </summary>
    public async Task<bool> SweepAsync(CancellationToken cancellationToken)
    {
        // A recipe that failed waits an hour before its next try, so one that always fails cannot use the daily cap. A save clears the wait.
        var untriedSince = clock.GetUtcNow().UtcDateTime - RetryAfter;
        var recipeIds = await database.Recipes.AsNoTracking()
            .Where(r => r.PublishedAt != null && r.Language != null && r.TranslatedVersion != r.Version
                && (r.TranslationTriedAt == null || r.TranslationTriedAt < untriedSince))
            .OrderBy(r => r.TranslationTriedAt).ThenBy(r => r.Id)
            .Select(r => r.Id)
            .ToListAsync(cancellationToken);
        foreach (var id in recipeIds)
        {
            if (!await TranslateRecipeAsync(id, cancellationToken))
                return false;
        }

        var contributionIds = await database.Contributions.AsNoTracking()
            .Where(c => c.TranslatedFor != c.UpdatedAt
                && (c.TranslationTriedAt == null || c.TranslationTriedAt < untriedSince)
                && database.Recipes.Any(r => r.Id == c.RecipeId && r.PublishedAt != null && (r.Language != null || c.Language != null)))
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
        var recipe = await recipes.LoadAsync(id, cancellationToken, tracking: false);
        if (recipe is null || recipe.PublishedAt is null || TextLanguages.Parse(recipe.Language) is not { } language)
            return true;

        var details = RecipeMapping.ToDetails(recipe, me: 0);
        var ingredients = recipe.Ingredients.Select(line => line.Ingredient)
            .Concat(recipe.Variations.SelectMany(variation => variation.Changes).Select(change => change.Ingredient).OfType<Ingredient>())
            .DistinctBy(ingredient => ingredient.Id)
            .ToList();
        var unit = new Work(
            $"recipe {id}", id, null, RecipeTexts.Of(details), ingredients, language,
            async () => TextLanguages.Parse(await database.Recipes.AsNoTracking().Where(r => r.Id == id).Select(r => r.Language).FirstOrDefaultAsync(cancellationToken)));
        var version = recipe.Version;
        return await RunAsync(
            unit,
            _ => database.Recipes.Where(r => r.Id == id).ExecuteUpdateAsync(
                set => set.SetProperty(r => r.TranslatedVersion, version).SetProperty(r => r.TranslationTriedAt, (DateTime?)null),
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

        // A variation made before it had a language takes its recipe's.
        var recipeLanguage = await database.Recipes.AsNoTracking().Where(r => r.Id == contribution.RecipeId).Select(r => r.Language).SingleOrDefaultAsync(cancellationToken);
        if (TextLanguages.Parse(contribution.Language ?? recipeLanguage) is not { } language)
            return true;

        var variation = ContributionMapper.ToWire(contribution, me: 0, admin: false, [], []).Variation;
        var ingredients = contribution.Changes.Select(change => change.Ingredient).OfType<Ingredient>().DistinctBy(ingredient => ingredient.Id).ToList();
        var unit = new Work(
            $"recipe {contribution.RecipeId} variation {id}", contribution.RecipeId, id, RecipeTexts.Of(variation), ingredients, language,
            async () => TextLanguages.Parse(
                await database.Contributions.AsNoTracking().Where(c => c.Id == id)
                    .Select(c => c.Language ?? database.Recipes.Where(r => r.Id == c.RecipeId).Select(r => r.Language).FirstOrDefault())
                    .FirstOrDefaultAsync(cancellationToken)));
        var updatedAt = contribution.UpdatedAt;
        return await RunAsync(
            unit,
            _ => database.Contributions.Where(c => c.Id == id).ExecuteUpdateAsync(
                set => set.SetProperty(c => c.TranslatedFor, updatedAt).SetProperty(c => c.TranslationTriedAt, (DateTime?)null),
                cancellationToken),
            now => database.Contributions.Where(c => c.Id == id).ExecuteUpdateAsync(set => set.SetProperty(c => c.TranslationTriedAt, now), cancellationToken),
            cancellationToken);
    }

    private async Task<bool> RunAsync(
        Work unit,
        Func<DateTime, Task<int>> markDone,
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

        // A text whose original has a stored translation keeps it; a text that stands at another position now, or that was translated
        // before, reuses the translation of its fingerprint.
        var byHash = rows.GroupBy(row => row.SourceHash).ToDictionary(group => group.Key, group => group.First().Text, StringComparer.Ordinal);
        var current = rows.ToDictionary(row => row.Key, StringComparer.Ordinal);
        var pending = unit.Texts.Keys
            .Where(key => !(current.TryGetValue(key, out var row) && row.SourceHash == hashes[key]))
            .ToList();
        foreach (var key in pending.ToList())
        {
            if (byHash.TryGetValue(hashes[key], out var reused))
            {
                Store(unit, rows, key, hashes[key], reused);
                pending.Remove(key);
            }
        }

        if (pending.Count == 0 && names.Count == 0)
        {
            Forget(rows, unit.Texts, hashes);
            await FinishAsync(unit, markDone, markTried, cancellationToken);
            return true;
        }

        if (!budget.TryTake())
        {
            logger.LogWarning("Translation of {Unit} waits: the daily cap of calls is reached", unit.Label);
            return false;
        }

        var request = new TranslationRequest(unit.Language, pending.ToDictionary(key => key, key => unit.Texts[key], StringComparer.Ordinal), glossary, names);
        TranslationResult result;
        try
        {
            result = await Provider.TranslateAsync(request, cancellationToken);
        }
        catch (TranslationException exception)
        {
            await markTried(clock.GetUtcNow().UtcDateTime);
            logger.LogWarning(exception, "Translation of {Unit} failed: {Failure}", unit.Label, exception.Failure);
            // A bad answer is about this recipe: go on with the next. The other failures hit every recipe: stop. The recipe is marked as tried, so it waits RetryAfter before its next try.
            return exception.Failure == TranslationFailure.BadAnswer;
        }

        logger.LogInformation(
            "Translated {Unit}: {Texts} texts asked, {Done} translated, {Names} names, {InputTokens} tokens in, {OutputTokens} out",
            unit.Label, pending.Count, result.Texts.Count, result.Names.Count, result.Usage.InputTokens, result.Usage.OutputTokens);
        // The author can save a new language while the provider works. The answer then went the wrong way round, so it is not stored.
        // That save woke the sweep, which translates again.
        if (await unit.CurrentLanguage() != unit.Language)
        {
            logger.LogInformation("Translation of {Unit} is dropped: its language is another one now", unit.Label);
            return true;
        }

        // The program check of every translated text against its source. A flagged word goes to the provider in the fix call
        // only; the log counts kinds, never a word or a text.
        var target = unit.Language.Target();
        var flagged = new Dictionary<string, List<TranslationFlag>>(StringComparer.Ordinal);
        foreach (var (key, text) in result.Texts)
        {
            var flags = check.Flags(unit.Texts[key], text, target, request);
            if (flags.Count > 0)
            {
                flagged[key] = flags.ToList();
            }
        }

        var stored = new Dictionary<string, string>(result.Texts, StringComparer.Ordinal);
        var stopSweep = false;
        if (flagged.Count > 0)
        {
            stopSweep = await FixFlaggedAsync(unit, request, result, flagged, stored, target, cancellationToken);
            if (await unit.CurrentLanguage() != unit.Language)
            {
                logger.LogInformation("Translation of {Unit} is dropped: its language is another one now", unit.Label);
                return true;
            }
        }

        await NameIngredientsAsync(result.Names, cancellationToken);
        foreach (var (key, text) in stored)
        {
            Store(unit, rows, key, hashes[key], text);
        }
        Forget(rows, unit.Texts, hashes);

        // A text the answer left out is asked for again after RetryAfter, because the recipe is marked as tried: the stored ones keep their translation.
        // When the texts are complete, an ingredient name it left out is not asked for again until the next save of the recipe.
        var complete = result.Texts.Count >= pending.Count;
        if (!complete)
        {
            logger.LogWarning("Translation of {Unit} left {Missing} texts untranslated", unit.Label, pending.Count - result.Texts.Count);
        }
        await FinishAsync(unit, complete ? markDone : markTried, markTried, cancellationToken);
        return !stopSweep;
    }

    // One fix call for the flagged texts, taking one unit of the daily cap. Per text the version with fewer flags is stored (a tie
    // keeps the first); unflagged texts keep the first answer. At the cap, or when the call fails, the first answer is kept.
    // Returns true when the sweep should stop.
    private async Task<bool> FixFlaggedAsync(
        Work unit,
        TranslationRequest request,
        TranslationResult result,
        Dictionary<string, List<TranslationFlag>> flagged,
        Dictionary<string, string> stored,
        TextLanguage target,
        CancellationToken cancellationToken)
    {
        if (!budget.TryTake())
        {
            logger.LogWarning("Translation of {Unit}: {Flagged} texts flagged; the fix call is skipped: the daily cap of calls is reached", unit.Label, flagged.Count);
            return true;
        }

        var fixRequest = new TranslationRequest(
            unit.Language,
            flagged.Keys.ToDictionary(key => key, key => unit.Texts[key], StringComparer.Ordinal),
            request.Glossary,
            [],
            flagged.Keys.ToDictionary(key => key, key => result.Texts[key], StringComparer.Ordinal),
            flagged.ToDictionary(pair => pair.Key, pair => (IReadOnlyList<string>)pair.Value.Select(flag => flag.Word).ToList(), StringComparer.Ordinal));

        TranslationResult fix;
        try
        {
            fix = await Provider.TranslateAsync(fixRequest, cancellationToken);
        }
        catch (TranslationException exception)
        {
            // A bad answer is about this recipe: go on with the next. The other failures hit every recipe: stop.
            logger.LogWarning(exception, "Translation of {Unit}: the fix call failed: {Failure}; the first answer is kept", unit.Label, exception.Failure);
            return exception.Failure != TranslationFailure.BadAnswer;
        }

        var fixedTexts = 0;
        var stillFlagged = 0;
        foreach (var (key, firstFlags) in flagged)
        {
            if (fix.Texts.TryGetValue(key, out var fixedText))
            {
                var fixFlags = check.Flags(unit.Texts[key], fixedText, target, request);
                if (fixFlags.Count < firstFlags.Count)
                {
                    stored[key] = fixedText;
                    // A better text that still has flags counts as still flagged: the log is the only place a fault shows.
                    if (fixFlags.Count == 0)
                    {
                        fixedTexts++;
                        continue;
                    }
                }
            }

            stillFlagged++;
        }

        var kinds = flagged.Values.SelectMany(flags => flags).GroupBy(flag => flag.Kind).ToDictionary(group => group.Key, group => group.Count());
        logger.LogInformation(
            "Translation of {Unit}: the check flagged {Flagged} texts ({Kinds}); the fix call fixed {Fixed}, {Still} still flagged; {InputTokens} tokens in, {OutputTokens} out",
            unit.Label,
            flagged.Count,
            string.Join(", ", kinds.OrderBy(pair => pair.Key).Select(pair => $"{pair.Key} {pair.Value}")),
            fixedTexts,
            stillFlagged,
            fix.Usage.InputTokens,
            fix.Usage.OutputTokens);
        return false;
    }

    // Saves the work, then marks the recipe or variation as done. A write that fails (the recipe was deleted meanwhile, a name is taken) is logged and skipped.
    private async Task FinishAsync(Work unit, Func<DateTime, Task<int>> markDone, Func<DateTime, Task<int>> markTried, CancellationToken cancellationToken)
    {
        try
        {
            await database.SaveChangesAsync(cancellationToken);
            await markDone(clock.GetUtcNow().UtcDateTime);
        }
        catch (DbUpdateException exception)
        {
            logger.LogWarning(exception, "Translation of {Unit} could not be stored", unit.Label);
            database.ChangeTracker.Clear();
            await markTried(clock.GetUtcNow().UtcDateTime);
        }
    }

    // Adds or replaces the stored translation of one text.
    private void Store(Work unit, List<TextTranslation> rows, string key, string hash, string text)
    {
        var row = rows.Find(existing => existing.Key == key);
        if (row is null)
        {
            row = new TextTranslation { RecipeId = unit.RecipeId, ContributionId = unit.ContributionId, Key = key };
            rows.Add(row);
            database.TextTranslations.Add(row);
        }

        row.SourceHash = hash;
        // The service's answer gets the same cleaning as typed text: no control or invisible characters.
        var clean = InvisibleText.Remove(text)!;
        // Only a description and a step may hold a line break, as in the editor.
        row.Text = key == "description" || key.Contains("step:", StringComparison.Ordinal) ? clean : TextNormalizer.ReplaceControls(clean).Trim();
        // Only the recipe's name is searched.
        row.TextNormalized = unit.ContributionId is null && key == "name" ? TextNormalizer.Normalize(clean) : null;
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
            .Where(ingredient => !ingredient.LabelsVerified && ingredient.MachineNameLanguage is null && (ingredient.NameNl is null) != (ingredient.NameEn is null))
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

            name = TextNormalizer.ReplaceControls(InvisibleText.Remove(name)!).Trim();
            var normalized = TextNormalizer.Normalize(name);
            if (name.Length > RecipeRules.IngredientNameMax || normalized.Length == 0 || !taken.Add(normalized))
                continue;

            if (ingredient.NameNl is null)
            {
                if (await database.Ingredients.AnyAsync(other => other.NameNlNormalized == normalized, cancellationToken))
                    continue;
                ingredient.NameNl = name;
                ingredient.NameNlNormalized = normalized;
                ingredient.MachineNameLanguage = RecipeLanguages.Dutch;
            }
            else
            {
                if (await database.Ingredients.AnyAsync(other => other.NameEnNormalized == normalized, cancellationToken))
                    continue;
                ingredient.NameEn = name;
                ingredient.NameEnNormalized = normalized;
                ingredient.MachineNameLanguage = RecipeLanguages.English;
            }
        }
    }
}
