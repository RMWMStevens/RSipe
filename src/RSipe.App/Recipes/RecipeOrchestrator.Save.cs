using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using RSipe.App.Hosting;
using RSipe.DAL.Entities;
using RSipe.Lib;
using RSipe.Lib.Photos;
using RSipe.Lib.Products;
using RSipe.Lib.Recipes;
using RSipe.Lib.Text;

namespace RSipe.App.Recipes;

// Changing a recipe: create a draft, save it, publish it, delete it, and the checks and the copy onto the entity they share.
public sealed partial class RecipeOrchestrator
{
    /// <summary>
    /// Creates a draft for the caller. A create with a <see cref="RecipeSave.CreateKey"/> the caller used before makes
    /// nothing: it answers <see cref="RecipeOutcome.Ok"/> with the recipe that key made, as it is now.
    /// </summary>
    public async Task<RecipeResult> CreateAsync(RecipeSave save, int me, CancellationToken cancellationToken)
    {
        // BEGIN IMMEDIATE, so two sends of one create can't both find the key unused.
        await using var transaction = await database.Database.BeginTransactionAsync(cancellationToken);
        if (save.CreateKey is { } key
            && await database.Recipes.Where(r => r.AuthorId == me && r.CreateKey == key).Select(r => (int?)r.Id).FirstOrDefaultAsync(cancellationToken) is { } madeId)
        {
            var made = await LoadAsync(madeId, cancellationToken, tracking: false);
            return new RecipeResult(RecipeOutcome.Ok, RecipeMapping.ToDetails(made!, me), []);
        }

        save = RecipeCleaning.Clean(save);
        var errors = RecipeRules.CheckSave(save);
        if (errors.Count > 0)
            return RecipeResult.Broken(errors);

        var (lines, targets, lineErrors, swaps) = await ResolveAsync(save, save.Language, me, cancellationToken);
        if (lineErrors.Count > 0)
            return RecipeResult.Broken(lineErrors);
        // Only here, so a resend of a create and a refused recipe count nothing.
        if (limits.TryCountDay("recipe", me, DailyLimits.NewRecipes) is { } wait)
            return RecipeResult.Limited(wait);

        save = RemovedWords.Rewrite(save, swaps, lines.Select(line => line.Ingredient));
        var now = clock.GetUtcNow().UtcDateTime;
        var recipe = new Recipe { AuthorId = me, CreatedAt = now, UpdatedAt = now, ContentChangedAt = now, Version = 1, CreateKey = save.CreateKey };
        Apply(recipe, save, lines, targets);
        await MoveMisfiledNamesAsync(0, recipe.Language, lines, targets, cancellationToken);
        database.Recipes.Add(recipe);
        await RecipeOrigins.AddAsync(database, recipe, save.BasedOn, cancellationToken);
        await database.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);

        var created = await LoadAsync(recipe.Id, cancellationToken, tracking: false);
        return new RecipeResult(RecipeOutcome.Created, RecipeMapping.ToDetails(created!, me), []);
    }

    /// <summary>
    /// Saves the whole recipe over the stored one, when <see cref="RecipeSave.Version"/> is still the
    /// stored version.
    /// </summary>
    public async Task<RecipeResult> SaveAsync(int id, RecipeSave save, int me, bool admin, CancellationToken cancellationToken)
    {
        save = RecipeCleaning.Clean(save);
        // SQLite starts it with BEGIN IMMEDIATE, so a contributor's add, save or remove waits until this save ends,
        // and the check of the contributed variations below sees what that write left.
        await using var transaction = await database.Database.BeginTransactionAsync(cancellationToken);
        var recipe = await LoadAsync(id, cancellationToken, tracking: true);
        if (Refuse(recipe, me) is { } refused)
            return refused;
        if (save.Version != recipe!.Version)
        {
            // The answer to a save can get lost, and the device then sends it again: what already landed is no conflict.
            return save.Version < recipe.Version && await HoldsAsync(recipe, save, me, cancellationToken)
                ? new RecipeResult(RecipeOutcome.Ok, RecipeMapping.ToDetails(recipe, me, admin), [])
                : RecipeResult.Of(RecipeOutcome.Stale);
        }

        return await WriteAsync(recipe, save, me, admin, keepNow: false, transaction, cancellationToken);
    }

    // Checks a save, writes it onto the loaded recipe and commits. A restore goes through here too: it keeps the recipe
    // as it is now even within the pause of RecipeOrchestrator.History.cs.
    private async Task<RecipeResult> WriteAsync(
        Recipe recipe, RecipeSave save, int me, bool admin, bool keepNow, IDbContextTransaction transaction, CancellationToken cancellationToken)
    {
        var id = recipe.Id;
        // A save from before variations existed has no list: it would drop the variations the recipe has.
        if (save.Variations is null && recipe.Variations.Count > 0)
            return RecipeResult.Broken([new RuleError("variations", RecipeRule.Required)]);

        // A published recipe keeps to the publish rules, so it never ends up without a type, an
        // ingredient or a step.
        var errors = recipe.PublishedAt is null ? RecipeRules.CheckSave(save) : RecipeRules.CheckPublish(save);
        if (errors.Count > 0)
            return RecipeResult.Broken(errors);

        var (lines, targets, lineErrors, swaps) = await ResolveAsync(save, save.Language ?? recipe.Language, me, cancellationToken);
        if (lineErrors.Count > 0)
            return RecipeResult.Broken(lineErrors);

        save = RemovedWords.Rewrite(save, swaps, lines.Select(line => line.Ingredient).Concat(targets.SelectMany(row => row).OfType<RecipeIngredient>().Select(target => target.Ingredient)));

        // Only now are the names of the ingredients known, also for a line that came by id.
        if (recipe.PublishedAt is not null)
        {
            var uncovered = CheckCoverage(save, lines.Select(line => line.Ingredient), targets.Select(row => row.Select(target => target?.Ingredient)));
            if (uncovered.Count > 0)
                return RecipeResult.Broken(uncovered);
        }

        var now = clock.GetUtcNow().UtcDateTime;
        recipe.ContentChangedAt ??= recipe.UpdatedAt;
        if (!Holds(recipe, save, lines, targets))
        {
            // Read from the recipe before the save replaces what it says.
            if (keepNow || now - recipe.ContentChangedAt >= RevisionPause)
            {
                await KeepRevisionAsync(recipe, recipe.ContentChangedAt.Value, cancellationToken);
            }
            recipe.ContentChangedAt = now;
        }

        var renamed = recipe.Name != save.Name.Trim();
        var languageBefore = recipe.Language;
        Apply(recipe, save, lines, targets);
        await MoveMisfiledNamesAsync(recipe.Id, recipe.Language, lines, targets, cancellationToken);
        // A translation made the other way round is wrong. The old translated name must not find the recipe in a search while the sweep makes the new one.
        if (recipe.Language != languageBefore)
        {
            // A contributed variation without a language of its own takes the recipe's: its translations go too.
            var inheriting = recipe.Contributions.Where(contribution => contribution.Language is null).ToList();
            var ids = inheriting.Select(contribution => contribution.Id).ToList();
            await database.TextTranslations.Where(t => t.RecipeId == id && (t.ContributionId == null || ids.Contains(t.ContributionId.Value))).ExecuteDeleteAsync(cancellationToken);
            inheriting.ForEach(contribution => (contribution.TranslatedFor, contribution.TranslationTriedAt) = (null, null));
        }
        else if (renamed)
        {
            await database.TextTranslations.Where(t => t.RecipeId == id && t.ContributionId == null && t.Key == "name").ExecuteDeleteAsync(cancellationToken);
        }
        // A box photo belongs to a product recipe: with another source it goes (its files wait for the sweep).
        if (save.SourceKind != SourceKind.Product && recipe.Photos.Find(p => p.Kind == PhotoKind.Box) is { } boxPhoto)
        {
            database.RecipePhotos.Remove(boxPhoto);
        }
        recipe.Version++;
        recipe.UpdatedAt = now;
        recipe.TranslationTriedAt = null;
        ContributionRefresh.Run(recipe.Contributions, lines, save.Steps, recipe.UpdatedAt);
        if (!await TrySaveAsync(cancellationToken))
            return RecipeResult.Of(RecipeOutcome.Stale);

        await transaction.CommitAsync(cancellationToken);
        // Only a published recipe is translated; the sweep ignores a draft.
        wake.Wake();
        return new RecipeResult(RecipeOutcome.Ok, RecipeMapping.ToDetails(recipe, me, admin), []);
    }

    /// <summary>Publishes a draft that keeps to the publish rules; a published recipe stays as it is.</summary>
    public async Task<RecipeResult> PublishAsync(int id, int me, bool admin, CancellationToken cancellationToken)
    {
        var recipe = await LoadAsync(id, cancellationToken, tracking: true);
        if (Refuse(recipe, me) is { } refused)
            return refused;

        if (recipe!.PublishedAt is null)
        {
            var save = RecipeMapping.ToSave(recipe);
            // The publish has no body, and the stored recipe passed the size rule when it was saved: written back
            // from the database it can count a few bytes more (a version with another digit), which is no reason to refuse it.
            var errors = RecipeRules.CheckPublish(save)
                .Where(error => error.Rule != RecipeRule.TooBig)
                .Concat(CheckCoverage(
                    save,
                    recipe.Ingredients.OrderBy(line => line.Position).Select(line => line.Ingredient),
                    recipe.Variations.OrderBy(variation => variation.Position)
                        .Select(variation => variation.Changes.OrderBy(change => change.Position).Select(change => change.Ingredient))))
                .ToList();
            if (errors.Count > 0)
                return RecipeResult.Broken(errors);

            var now = clock.GetUtcNow().UtcDateTime;
            recipe.PublishedAt = now;
            // A publish changes nothing the recipe says, so it does not restart the pause of the history.
            recipe.ContentChangedAt ??= recipe.UpdatedAt;
            recipe.UpdatedAt = now;
            recipe.Version++;
            recipe.TranslationTriedAt = null;
            if (!await TrySaveAsync(cancellationToken))
                return RecipeResult.Of(RecipeOutcome.Stale);
            wake.Wake();
        }

        return new RecipeResult(RecipeOutcome.Ok, RecipeMapping.ToDetails(recipe, me, admin), []);
    }

    public async Task<RecipeOutcome> DeleteAsync(int id, int me, bool admin, CancellationToken cancellationToken)
    {
        var recipe = await database.Recipes.FirstOrDefaultAsync(r => r.Id == id, cancellationToken);
        // The admin also deletes a published recipe of someone else; another member's draft stays not found, for them too.
        if (Refuse(recipe, me) is { } refused && !(admin && refused.Outcome == RecipeOutcome.NotAuthor))
            return refused.Outcome;

        await RecipeOrigins.KeepNameAsync(database, recipe!, cancellationToken);
        database.Recipes.Remove(recipe!);
        await database.SaveChangesAsync(cancellationToken);
        return RecipeOutcome.Ok;
    }

    // Whether saving this body would leave the stored recipe as it is.
    private async Task<bool> HoldsAsync(Recipe stored, RecipeSave save, int me, CancellationToken cancellationToken)
    {
        var (lines, targets, lineErrors, swaps) = await ResolveAsync(save, save.Language ?? stored.Language, me, cancellationToken);
        if (lineErrors.Count > 0)
            return false;

        var used = lines.Concat(targets.SelectMany(row => row).OfType<RecipeIngredient>()).Select(line => line.Ingredient);
        return Holds(stored, RemovedWords.Rewrite(save, swaps, used), lines, targets);
    }

    // The same for a save whose lines are resolved. It writes nothing: the body is copied onto a throwaway recipe that
    // the database never sees.
    private static bool Holds(Recipe stored, RecipeSave save, List<RecipeIngredient> lines, List<List<RecipeIngredient?>> targets)
    {
        // A name the catalogue doesn't know yet was never saved.
        if (lines.Concat(targets.SelectMany(row => row).OfType<RecipeIngredient>()).Any(line => line.Ingredient.Id == 0))
            return false;

        var copy = new Recipe { Language = stored.Language, SourceBarcode = stored.SourceBarcode, Seasons = stored.Seasons, Style = stored.Style, Spice = stored.Spice, Version = stored.Version };
        Apply(copy, save, lines, targets);
        foreach (var line in copy.Ingredients)
        {
            line.IngredientId = line.Ingredient.Id;
        }
        foreach (var change in copy.Variations.SelectMany(variation => variation.Changes))
        {
            change.IngredientId = change.Ingredient?.Id;
        }

        // Compared as JSON, so an amount of 2 is the same as a stored 2.0.
        return JsonElement.DeepEquals(
            JsonSerializer.SerializeToElement(RecipeMapping.ToSave(copy), RSipeJsonContext.Default.RecipeSave),
            JsonSerializer.SerializeToElement(RecipeMapping.ToSave(stored), RSipeJsonContext.Default.RecipeSave));
    }

    // The coverage errors of a recipe to publish: the recipe's own, then one per variation that has an
    // ingredient none of its steps names. The lines are in the save's order, and so are the targets of
    // each variation's changes.
    private static IReadOnlyList<RuleError> CheckCoverage(
        RecipeSave save, IEnumerable<Ingredient> lines, IEnumerable<IEnumerable<Ingredient?>> targets)
    {
        var baseLines = lines.Select(RecipeMapping.CoverageOf).ToList();
        return
        [
            .. RecipeRules.CheckCoverage(baseLines, save.Steps),
            .. RecipeRules.CheckVariationCoverage(
                baseLines,
                save.Steps,
                [.. (save.Variations ?? []).Zip(targets, (variation, row) => (RecipeMapping.CoverageChangesOf(variation.Changes, row), variation.Steps))]),
        ];
    }

    private static void Apply(Recipe recipe, RecipeSave save, List<RecipeIngredient> lines, List<List<RecipeIngredient?>> targets)
    {
        recipe.Name = save.Name.Trim();
        recipe.NameNormalized = TextNormalizer.Normalize(recipe.Name);
        recipe.Description = Blank(save.Description);
        recipe.Types = save.Types;
        recipe.Seasons = save.Seasons ?? recipe.Seasons;
        recipe.Style = save.Style ?? recipe.Style;
        recipe.Spice = save.Spice ?? recipe.Spice;
        recipe.YieldAmount = save.YieldAmount;
        recipe.YieldUnit = save.YieldUnit;
        recipe.ReadyInMinutes = save.ReadyInMinutes;
        recipe.StepLayout = save.StepLayout;
        recipe.Language = save.Language ?? recipe.Language;
        recipe.SourceKind = save.SourceKind;
        recipe.SourceName = save.SourceKind is SourceKind.Website or SourceKind.Product ? Blank(save.SourceName) : null;
        recipe.SourceBrand = save.SourceKind is SourceKind.Product ? Blank(save.SourceBrand) : null;
        recipe.SourceLink = save.SourceKind is SourceKind.Website or SourceKind.Product ? Blank(save.SourceLink) : null;
        recipe.SourceBarcode = save.SourceKind is not SourceKind.Product ? null
            : save.SourceBarcode is null ? recipe.SourceBarcode
            : Barcode.TryNormalize(save.SourceBarcode, out var barcode) ? barcode : null;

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
}
