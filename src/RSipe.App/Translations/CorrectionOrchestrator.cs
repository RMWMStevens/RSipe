using Microsoft.EntityFrameworkCore;
using RSipe.App.Hosting;
using RSipe.App.Recipes;
using RSipe.DAL;
using RSipe.DAL.Entities;
using RSipe.Lib.Recipes;
using RSipe.Lib.Text;
using RSipe.Lib.Translation;

namespace RSipe.App.Translations;

/// <summary>The outcome of a read or a save of translation corrections.</summary>
public sealed record CorrectionResult(
    RecipeOutcome Outcome,
    TranslationCorrectionPage? Page = null,
    IReadOnlyList<RuleError>? Errors = null,
    TimeSpan Wait = default)
{
    public static CorrectionResult Of(RecipeOutcome outcome) => new(outcome);
}

/// <summary>
/// Reads and saves a member's corrections of the machine translations of one recipe. Any member may correct any translated text
/// of a published recipe; the correction shows to everyone at once, with the member's name in the app. The machine's text is kept
/// and can be put back, which removes the correction and its credit. The same original text in more than one place of an owner is
/// one field, and a save changes all its places. A save raises the recipe's content stamp, not its version, so offline copies
/// refresh and nobody's edit gets a conflict. Never logs a text or a name.
/// </summary>
public sealed class CorrectionOrchestrator(
    RSipeDbContext database,
    RecipeOrchestrator recipes,
    RequestLimits limits,
    TimeProvider clock,
    ILogger<CorrectionOrchestrator> logger)
{
    // One owner's texts and rows: the recipe itself, an author's variation, or a contributed variation.
    private sealed record Owner(string Key, string? Title, int? ContributionId, Dictionary<string, string> Texts, List<TextTranslation> Rows);

    /// <summary>Returns the correction page of the recipe in <paramref name="target"/>, or NotFound when there is nothing translated into it.</summary>
    public async Task<CorrectionResult> GetAsync(int id, TextLanguage target, int me, CancellationToken cancellationToken)
    {
        var recipe = await recipes.LoadAsync(id, cancellationToken, tracking: false);
        if (recipe is null || recipe.PublishedAt is null || !RecipeVisibility.CanSee(recipe, me))
            return CorrectionResult.Of(RecipeOutcome.NotFound);

        var owners = await OwnersAsync(recipe, target, me, tracking: false, cancellationToken);
        if (owners.Count == 0)
            return CorrectionResult.Of(RecipeOutcome.NotFound);
        var page = await PageAsync(target, owners, cancellationToken);
        return page.Owners.Length == 0
            ? CorrectionResult.Of(RecipeOutcome.NotFound)
            : new CorrectionResult(RecipeOutcome.Ok, page);
    }

    /// <summary>
    /// Saves the changed texts of <paramref name="save"/>. Answers Stale when an original or a shown translation changed since the
    /// page loaded (nothing is written then), Invalid with the broken rules, TooMany at the member's daily limit, and Ok with the
    /// fresh page.
    /// </summary>
    public async Task<CorrectionResult> SaveAsync(int id, TextLanguage target, TranslationCorrectionSave save, int me, CancellationToken cancellationToken)
    {
        // Takes SQLite's write lock at once: another save waits, so what is checked here is still so when it is written. It also
        // keeps the content stamp and the rows together: a reader never gets the new stamp with the old texts.
        await using var transaction = await database.Database.BeginTransactionAsync(cancellationToken);
        var recipe = await recipes.LoadAsync(id, cancellationToken, tracking: false);
        if (recipe is null || recipe.PublishedAt is null || !RecipeVisibility.CanSee(recipe, me))
            return CorrectionResult.Of(RecipeOutcome.NotFound);

        if (limits.TryCountDay("translation-correction", me, DailyLimits.TranslationCorrections) is { } wait)
            return new CorrectionResult(RecipeOutcome.TooMany, Wait: wait);

        var owners = await OwnersAsync(recipe, target, me, tracking: true, cancellationToken);
        if (owners.Count == 0)
            return CorrectionResult.Of(RecipeOutcome.NotFound);

        // First pass: every sent text must still show what the member saw, and must keep the rules. Nothing is written when one fails.
        var errors = new List<RuleError>();
        var writes = new List<(Owner Owner, TextTranslation First, List<TextTranslation> Group, CorrectionTextKind Kind, string Text)>();
        foreach (var saved in save.Owners)
        {
            var owner = owners.FirstOrDefault(candidate => candidate.Key == saved.Key);
            // The variation is gone since the page loaded.
            if (owner is null)
                return CorrectionResult.Of(RecipeOutcome.Stale);
            foreach (var field in saved.Fields)
            {
                // Only rows whose original is still the one the member saw: until the sweep runs, the rows of a changed
                // original are still stored, and a correction of one would be lost.
                var group = owner.Rows
                    .Where(row => row.SourceHash == field.Hash && owner.Texts.TryGetValue(row.Key, out var original) && TextHash.Of(original) == field.Hash)
                    .OrderBy(row => row.Key, StringComparer.Ordinal)
                    .ToList();
                if (group.Count == 0 || group[0].Text != field.Seen)
                    return CorrectionResult.Of(RecipeOutcome.Stale);
                var first = group[0];
                var kind = CorrectionTexts.KindOf(owner.Key, first.Key);
                foreach (var rule in CorrectionTexts.RulesBroken(kind, field.Text))
                {
                    errors.Add(new RuleError($"{owner.Key}:{field.Hash}", rule));
                }
                writes.Add((owner, first, group, kind, field.Text));
            }
        }
        if (errors.Count > 0)
            return new CorrectionResult(RecipeOutcome.Invalid, Errors: errors);

        // Second pass: write. The machine's text is kept; saving it removes the correction and its credit.
        var now = clock.GetUtcNow().UtcDateTime;
        var changed = 0;
        foreach (var (owner, first, group, kind, text) in writes)
        {
            var stored = CorrectionTexts.Stored(kind, text);
            if (stored == first.Text)
                continue;
            var machine = first.MachineText ?? first.Text;
            // The machine's text can have a space at an end that the typed rules take off.
            var removing = stored == CorrectionTexts.Stored(kind, machine);
            foreach (var row in group)
            {
                row.Text = removing ? machine : stored;
                row.MachineText = removing ? null : machine;
                row.CorrectedById = removing ? null : me;
                row.CorrectedAt = removing ? null : now;
                if (owner.ContributionId is null && row.Key == "name")
                {
                    row.TextNormalized = TextNormalizer.Normalize(row.Text);
                }
            }
            changed++;
        }

        if (changed > 0)
        {
            await database.RaiseContentStampAsync(id, cancellationToken);
            await database.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
            logger.LogInformation("Recipe {RecipeId}: {Count} translated texts corrected", id, changed);
        }

        return new CorrectionResult(RecipeOutcome.Ok, await PageAsync(target, await OwnersAsync(recipe, target, me, tracking: false, cancellationToken), cancellationToken));
    }

    // The owners whose texts are translated into the target language, with their rows. A contributed variation takes its own
    // language, else its recipe's.
    private async Task<List<Owner>> OwnersAsync(Recipe recipe, TextLanguage target, int me, bool tracking, CancellationToken cancellationToken)
    {
        var query = database.TextTranslations.Where(row => row.RecipeId == recipe.Id);
        var rows = await (tracking ? query : query.AsNoTracking()).ToListAsync(cancellationToken);
        var details = RecipeMapping.ToDetails(recipe, me);
        var owners = new List<Owner>();
        if (TextLanguages.Parse(recipe.Language)?.Target() == target)
        {
            var texts = RecipeTexts.Of(details);
            var own = rows.Where(row => row.ContributionId is null).ToList();
            Add(owners, "recipe", null, null, texts, own, key => !key.StartsWith("v:", StringComparison.Ordinal));
            for (var index = 0; index < details.Variations.Count; index++)
            {
                var prefix = $"v:{index}:";
                Add(owners, $"v:{index}", details.Variations[index].Name, null, texts, own, key => key.StartsWith(prefix, StringComparison.Ordinal));
            }
        }
        foreach (var wire in details.ContributedVariations)
        {
            var contribution = recipe.Contributions.FirstOrDefault(candidate => candidate.Id == wire.Id);
            if (contribution is null || TextLanguages.Parse(contribution.Language ?? recipe.Language)?.Target() != target)
                continue;
            Add(owners, $"c:{contribution.Id}", wire.Variation.Name, contribution.Id, RecipeTexts.Of(wire.Variation),
                rows.Where(row => row.ContributionId == contribution.Id).ToList(), _ => true);
        }
        return owners;
    }

    private static void Add(List<Owner> owners, string key, string? title, int? contributionId, Dictionary<string, string> texts, List<TextTranslation> rows, Func<string, bool> keep)
    {
        var kept = rows.Where(row => keep(row.Key)).ToList();
        if (kept.Count == 0)
            return;
        owners.Add(new Owner(key, title, contributionId,
            texts.Where(pair => keep(pair.Key)).ToDictionary(pair => pair.Key, pair => pair.Value, StringComparer.Ordinal), kept));
    }

    // The page, with the corrector's name resolved; a member who left has no name and shows as "former member".
    private async Task<TranslationCorrectionPage> PageAsync(TextLanguage target, List<Owner> owners, CancellationToken cancellationToken)
    {
        var ids = owners.SelectMany(owner => owner.Rows).Where(row => row.CorrectedById is not null).Select(row => row.CorrectedById!.Value).Distinct().ToList();
        var names = await StoredTranslations.NamesOfAsync(database, ids, cancellationToken);
        string? NameOf(TextTranslation row) => row.CorrectedById is { } id ? names.GetValueOrDefault(id) : null;
        var wire = owners
            .Select(owner => new TranslationCorrectionOwner(owner.Key, owner.Title,
                [.. CorrectionTexts.FieldsOf(owner.Key, owner.Texts,
                    owner.Rows.Select(row => new CorrectionRow(row.Key, row.SourceHash, row.Text, row.MachineText, NameOf(row))))]))
            .Where(owner => owner.Fields.Length > 0)
            .ToArray();
        return new TranslationCorrectionPage(target.Target().Code(), target.Code(), wire);
    }
}
