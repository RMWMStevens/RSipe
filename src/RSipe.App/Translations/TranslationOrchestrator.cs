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
/// plus one fix call when the check flags texts, and one for ingredient names, which carries no recipe text. A call holds at most
/// <see cref="CharactersPerCall"/> characters of text; the rest goes in a later sweep. A text whose original has the fingerprint of a
/// stored translation reuses it, also at another position. Every translated text is checked against its source, and the version with
/// fewer flags is stored. A translation or name with a link, email address or phone number is not stored: the original is. A member's
/// correction is never overwritten: it moves with its text to another position, with its credit, and a machine answer for a corrected
/// text of the same original is skipped. Never logs a recipe's text.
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
    public const int CharactersPerCall = 30_000;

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
        int AuthorId,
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
            $"recipe {id}", id, null, recipe.AuthorId, RecipeTexts.Of(details), ingredients, language,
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
            $"recipe {contribution.RecipeId} variation {id}", contribution.RecipeId, id, contribution.CreatorId, RecipeTexts.Of(variation), ingredients, language,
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
        // before, reuses the translation of its fingerprint, with a member's correction and its credit when it has one. The reuse is
        // written only after the provider calls, against the rows as they are then: a correction saved meanwhile wins.
        var byHash = rows.GroupBy(row => row.SourceHash).ToDictionary(group => group.Key, group => group.OrderByDescending(row => row.CorrectedById is not null).First(), StringComparer.Ordinal);
        var current = rows.ToDictionary(row => row.Key, StringComparer.Ordinal);
        var pending = unit.Texts.Keys
            .Where(key => !(current.TryGetValue(key, out var row) && row.SourceHash == hashes[key]))
            .ToList();
        var reused = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var key in pending.ToList())
        {
            if (byHash.ContainsKey(hashes[key]))
            {
                reused[key] = hashes[key];
                pending.Remove(key);
            }
        }

        var batch = FirstBatch(unit.Texts, pending);
        var stored = new Dictionary<string, string>(StringComparer.Ordinal);
        var stopSweep = false;
        if (batch.Count > 0)
        {
            var allowance = budget.TryTake(unit.AuthorId);
            if (allowance != TranslationAllowance.Taken)
                return Wait(unit, allowance);

            var request = new TranslationRequest(unit.Language, batch.ToDictionary(key => key, key => unit.Texts[key], StringComparer.Ordinal), glossary, []);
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
                "Translated {Unit}: {Texts} texts asked, {Done} translated, {InputTokens} tokens in, {OutputTokens} out",
                unit.Label, batch.Count, result.Texts.Count, result.Usage.InputTokens, result.Usage.OutputTokens);
            // The author can save a new language while the provider works. The answer then went the wrong way round, so it is not stored.
            // That save woke the sweep, which translates again.
            if (await unit.CurrentLanguage() != unit.Language)
                return Dropped(unit);

            // The program check of every translated text against its source. A flagged word goes to the provider in the fix call
            // only; the log counts kinds, never a word or a text. The words of the ingredients still to be named are allowed.
            var target = unit.Language.Target();
            var checkedAgainst = request with { Names = names };
            var flagged = new Dictionary<string, List<TranslationFlag>>(StringComparer.Ordinal);
            foreach (var (key, text) in result.Texts)
            {
                var flags = check.Flags(unit.Texts[key], text, target, checkedAgainst);
                if (flags.Count > 0)
                {
                    flagged[key] = flags.ToList();
                }

                stored[key] = text;
            }

            if (flagged.Count > 0)
            {
                stopSweep = await FixFlaggedAsync(unit, checkedAgainst, result, flagged, stored, target, cancellationToken);
            }

            RefuseContacts(unit, stored);
        }

        // Ingredient names go in a call of their own: no recipe text that could steer them.
        TranslationResult? named = null;
        var namesFailed = false;
        if (names.Count > 0 && !stopSweep)
        {
            var allowance = budget.TryTake(unit.AuthorId);
            if (allowance != TranslationAllowance.Taken)
            {
                stopSweep = !Wait(unit, allowance);
            }
            else
            {
                try
                {
                    named = await Provider.TranslateAsync(
                        new TranslationRequest(unit.Language, new Dictionary<string, string>(StringComparer.Ordinal), [], names), cancellationToken);
                    logger.LogInformation(
                        "Translated {Unit}: {Asked} names asked, {Names} named, {InputTokens} tokens in, {OutputTokens} out",
                        unit.Label, names.Count, named.Names.Count, named.Usage.InputTokens, named.Usage.OutputTokens);
                }
                catch (TranslationException exception)
                {
                    namesFailed = true;
                    stopSweep = exception.Failure != TranslationFailure.BadAnswer;
                    logger.LogWarning(exception, "Translation of {Unit}: the names call failed: {Failure}", unit.Label, exception.Failure);
                }
            }
        }

        // The language may have changed during a later call too.
        if (batch.Count > 0 && await unit.CurrentLanguage() != unit.Language)
            return Dropped(unit);

        if (named is not null)
        {
            await NameIngredientsAsync(named.Names, cancellationToken);
        }
        // The rows as they are now: a member may have corrected a text while the provider worked, and that correction wins.
        // The transaction holds SQLite's write lock, so none is saved between this read and the write.
        await using var transaction = await database.Database.BeginTransactionAsync(cancellationToken);
        var fresh = await database.TextTranslations.AsNoTracking()
            .Where(t => t.RecipeId == unit.RecipeId && t.ContributionId == unit.ContributionId)
            .ToListAsync(cancellationToken);
        var freshByKey = fresh.ToDictionary(row => row.Key, StringComparer.Ordinal);
        var freshByHash = fresh.GroupBy(row => row.SourceHash).ToDictionary(group => group.Key, group => group.OrderByDescending(row => row.CorrectedById is not null).First(), StringComparer.Ordinal);

        // A reused text keeps its translation, with a correction and its credit when it has one.
        foreach (var (key, hash) in reused)
        {
            if (freshByKey.TryGetValue(key, out var freshRow) && freshRow.CorrectedById is not null && freshRow.SourceHash == hash)
                continue;
            var source = freshByHash.TryGetValue(hash, out var freshSource) ? freshSource : byHash[hash];
            Store(unit, rows, key, hash, source.Text, source.MachineText, source.CorrectedById, source.CorrectedAt);
        }

        // A machine answer never overwrites a correction of the same original.
        foreach (var (key, text) in stored)
        {
            if (freshByKey.TryGetValue(key, out var freshRow) && freshRow.CorrectedById is not null && freshRow.SourceHash == hashes[key])
                continue;
            Store(unit, rows, key, hashes[key], text, null, null, null);
        }
        Forget(rows, unit.Texts, hashes);

        // A text the answer left out is asked for again after RetryAfter, because the recipe is marked as tried: the stored ones keep their translation.
        // When the texts are complete, an ingredient name it left out is not asked for again until the next save of the recipe.
        var missing = batch.Count - stored.Count;
        if (missing > 0)
        {
            logger.LogWarning("Translation of {Unit} left {Missing} texts untranslated", unit.Label, missing);
        }

        // Texts or names that wait for a later sweep leave the recipe as it is: neither done nor tried.
        var waits = batch.Count < pending.Count || (names.Count > 0 && named is null);
        var mark = missing > 0 || namesFailed ? markTried : waits ? _ => Task.FromResult(0) : markDone;
        await FinishAsync(unit, mark, markTried, cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return !stopSweep;
    }

    // The first of the texts that together stay within one call; a text is never cut.
    private static List<string> FirstBatch(Dictionary<string, string> texts, List<string> pending)
    {
        var batch = new List<string>();
        var characters = 0;
        foreach (var key in pending)
        {
            characters += texts[key].Length;
            if (batch.Count > 0 && characters > CharactersPerCall)
                break;

            batch.Add(key);
        }

        return batch;
    }

    // Logs why no call can be made now. Returns false when nothing more can be translated today, so the sweep stops.
    private bool Wait(Work unit, TranslationAllowance allowance)
    {
        if (allowance == TranslationAllowance.DayUsedUp)
        {
            logger.LogWarning("Translation of {Unit} waits: the daily cap of calls is reached", unit.Label);
            return false;
        }

        logger.LogInformation("Translation of {Unit} waits: its author is at the daily cap", unit.Label);
        return true;
    }

    private bool Dropped(Work unit)
    {
        logger.LogInformation("Translation of {Unit} is dropped: its language is another one now", unit.Label);
        return true;
    }

    // A translation with a link, email address or phone number is stored as its original: the reader sees that, and it is not asked again.
    private void RefuseContacts(Work unit, Dictionary<string, string> stored)
    {
        var refused = stored.Keys.Where(key => HasContact(stored[key])).ToList();
        foreach (var key in refused)
        {
            stored[key] = unit.Texts[key];
        }

        if (refused.Count > 0)
        {
            logger.LogWarning(
                "Translation of {Unit}: {Refused} texts held a link, email address or phone number; the original is kept", unit.Label, refused.Count);
        }
    }

    private static bool HasContact(string text) => ContactDetails.Find(InvisibleText.Remove(text)) is not null;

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
        var allowance = budget.TryTake(unit.AuthorId);
        if (allowance != TranslationAllowance.Taken)
        {
            var cap = allowance == TranslationAllowance.DayUsedUp ? "the daily cap of calls" : "the author's daily cap";
            logger.LogWarning("Translation of {Unit}: {Flagged} texts flagged; the fix call is skipped: {Cap} is reached", unit.Label, flagged.Count, cap);
            return allowance == TranslationAllowance.DayUsedUp;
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

    // Adds or replaces the stored translation of one text, with a member's correction and its credit when the text has one.
    private void Store(Work unit, List<TextTranslation> rows, string key, string hash, string text, string? machineText, int? correctedById, DateTime? correctedAt)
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
        row.MachineText = machineText;
        row.CorrectedById = correctedById;
        row.CorrectedAt = correctedAt;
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
            // A name with a link, email address or phone number is stored as the name there is, so it is not asked for again.
            if (ContactDetails.Find(name) is not null)
            {
                logger.LogWarning("The name of ingredient {Ingredient} held a link, email address or phone number; the original is kept", ingredient.Id);
                name = (ingredient.NameNl ?? ingredient.NameEn)!;
            }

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
