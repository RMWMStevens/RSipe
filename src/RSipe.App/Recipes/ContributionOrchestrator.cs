using Microsoft.EntityFrameworkCore;
using RSipe.App.Hosting;
using RSipe.App.Translations;
using RSipe.DAL;
using RSipe.DAL.Entities;
using RSipe.Lib.Recipes;

namespace RSipe.App.Recipes;

/// <summary>
/// The contributed variations behind the API: any member except the recipe's author adds one to a published recipe,
/// and its creator or the admin saves or removes it; the recipe's author may remove it too. It reads and writes
/// through <see cref="RSipeDbContext"/>, as <see cref="RecipeOrchestrator"/> does.
/// </summary>
/// <remarks>
/// A contributed variation points at the recipe's lines and steps by position, so an add or a save names the recipe
/// version it was made on, and another version is refused as stale. These actions never change the recipe's own
/// version: only a change of the recipe itself does. They raise the recipe's content stamp, so a device knows its offline copy is old.
/// </remarks>
public sealed class ContributionOrchestrator(RSipeDbContext database, RecipeOrchestrator recipes, TranslationWake wake, TimeProvider clock, RequestLimits limits)
{
    /// <summary>Adds a variation to the recipe, credited to <paramref name="me"/>.</summary>
    public Task<ContributionResult> AddAsync(int recipeId, ContributedVariationSave save, int me, bool admin, CancellationToken cancellationToken) =>
        WriteAsync(recipeId, null, save, me, admin, cancellationToken);

    /// <summary>Saves the variation over the stored one. A save that passes the rules clears its "needs an update" mark.</summary>
    public Task<ContributionResult> SaveAsync(int recipeId, int variationId, ContributedVariationSave save, int me, bool admin, CancellationToken cancellationToken) =>
        WriteAsync(recipeId, variationId, save, me, admin, cancellationToken);

    public async Task<RecipeOutcome> RemoveAsync(int recipeId, int variationId, int me, bool admin, CancellationToken cancellationToken)
    {
        await using var transaction = await database.Database.BeginTransactionAsync(cancellationToken);
        var author = await RecipeVisibility.Visible(database.Recipes, me)
            .Where(r => r.Id == recipeId)
            .Select(r => (int?)r.AuthorId)
            .FirstOrDefaultAsync(cancellationToken);
        if (author is null)
            return RecipeOutcome.NotFound;

        var contribution = await database.Contributions.FirstOrDefaultAsync(c => c.Id == variationId && c.RecipeId == recipeId, cancellationToken);
        if (contribution is null)
            return RecipeOutcome.NotFound;
        // Its maker, the admin, and the recipe's author, who removes a variation on their recipe but can't edit it.
        if (contribution.CreatorId != me && !admin && author != me)
            return RecipeOutcome.NotAllowed;

        database.Contributions.Remove(contribution);
        await database.SaveChangesAsync(cancellationToken);
        await database.RaiseContentStampAsync(recipeId, cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return RecipeOutcome.Ok;
    }

    /// <summary>The caller's own contributed variations, by recipe name, for the Account page.</summary>
    public async Task<MyVariation[]> MineAsync(int me, CancellationToken cancellationToken)
    {
        var rows = await database.Contributions.AsNoTracking()
            .Where(c => c.CreatorId == me)
            .Join(database.Recipes, c => c.RecipeId, r => r.Id, (c, r) => new { c.Id, c.RecipeId, RecipeName = r.Name, r.NameNormalized, c.Name, c.Code, c.NeedsUpdateSince, c.CreatedAt })
            .OrderBy(row => row.NameNormalized)
            .ThenBy(row => row.CreatedAt)
            .ThenBy(row => row.Id)
            .ToArrayAsync(cancellationToken);
        return [.. rows.Select(row => new MyVariation(row.Id, row.RecipeId, row.RecipeName, row.Name, row.Code, row.NeedsUpdateSince is not null))];
    }

    // An add (variationId empty) or a save of one variation: who may, the version, the rules, the catalogue lines, the coverage.
    private async Task<ContributionResult> WriteAsync(
        int recipeId, int? variationId, ContributedVariationSave save, int me, bool admin, CancellationToken cancellationToken)
    {
        save = RecipeCleaning.Clean(save);
        // SQLite starts it with BEGIN IMMEDIATE, so an author's save waits until this write ends, and the other way round:
        // the author's check of the contributed variations never misses one that is half written.
        await using var transaction = await database.Database.BeginTransactionAsync(cancellationToken);
        var recipe = await database.Recipes
            .Include(r => r.Ingredients).ThenInclude(line => line.Ingredient)
            .Include(r => r.Steps)
            .Include(r => r.Variations)
            .Include(r => r.Contributions).ThenInclude(contribution => contribution.Creator)
            .Include(r => r.Contributions).ThenInclude(contribution => contribution.Changes).ThenInclude(change => change.Ingredient)
            .Include(r => r.Contributions).ThenInclude(contribution => contribution.Steps)
            .AsSplitQuery()
            .FirstOrDefaultAsync(r => r.Id == recipeId, cancellationToken);
        if (recipe is null || !RecipeVisibility.CanSee(recipe, me))
            return ContributionResult.Of(RecipeOutcome.NotFound);

        var existing = variationId is { } id ? recipe.Contributions.FirstOrDefault(c => c.Id == id) : null;
        if (variationId is not null && existing is null)
            return ContributionResult.Of(RecipeOutcome.NotFound);
        if (existing is null ? recipe.AuthorId == me : existing.CreatorId != me && !admin)
            return ContributionResult.Of(RecipeOutcome.NotAllowed);
        if (save.Version != recipe.Version)
            return ContributionResult.Of(RecipeOutcome.Stale);
        if (existing is null && recipe.Contributions.Count >= RecipeRules.ContributedPerRecipeMax)
            return ContributionResult.Broken([new RuleError("variations", RecipeRule.TooMany)]);

        var lines = recipe.Ingredients.OrderBy(line => line.Position).ToList();
        var steps = recipe.Steps.OrderBy(step => step.Position).ToList();
        var taken = recipe.Variations.Select(variation => variation.Name)
            .Concat(recipe.Contributions.Where(contribution => contribution != existing).Select(contribution => contribution.Name));
        var errors = RecipeRules.CheckContributed(save, lines.Count, steps.Count, taken);
        if (errors.Count > 0)
            return ContributionResult.Broken(errors);

        var language = save.Language ?? existing?.Language ?? recipe.Language;
        var (targets, lineErrors, swaps) = await ResolveAsync(save, language, me, cancellationToken);
        if (lineErrors.Count > 0)
            return ContributionResult.Broken(lineErrors);

        save = RemovedWords.Rewrite(save, swaps, lines.Select(line => line.Ingredient).Concat(targets.OfType<RecipeIngredient>().Select(target => target.Ingredient)));

        var baseLines = lines.Select(line => (CoverageIngredient?)RecipeMapping.CoverageOf(line.Ingredient)).ToList();
        var baseSteps = steps.Select(step => new RecipeStep(step.Text, step.DurationMinutes, step.IsPrep)).ToList();
        var coverage = RecipeRules.CheckVariationCoverage(
            baseLines,
            baseSteps,
            [(RecipeMapping.CoverageChangesOf(save.Changes, targets.Select(target => target?.Ingredient)), save.Steps)]);
        if (coverage.Count > 0)
            return ContributionResult.Broken(coverage);
        if (existing is null && limits.TryCountDay("variation", me, DailyLimits.NewVariations) is { } wait)
            return ContributionResult.Limited(wait);

        var now = clock.GetUtcNow().UtcDateTime;
        if (existing is null)
        {
            existing = new Contribution
            {
                CreatorId = me,
                Creator = await database.Users.FirstAsync(user => user.Id == me, cancellationToken),
                CreatedAt = now,
            };
            recipe.Contributions.Add(existing);
        }

        // A translation made the other way round is wrong.
        if (existing.Id != 0 && existing.Language != language)
        {
            await database.TextTranslations.Where(t => t.ContributionId == existing.Id).ExecuteDeleteAsync(cancellationToken);
        }
        existing.Name = save.Name.Trim();
        existing.Code = save.Code;
        existing.Language = language;
        existing.UpdatedAt = now;
        existing.TranslationTriedAt = null;
        existing.NeedsUpdateSince = null;
        existing.Changes.Clear();
        existing.Changes.AddRange(save.Changes.Select((change, position) => ToChange(change, position, targets[position], change.FromLine is { } from ? lines[from] : null)));
        existing.Steps.Clear();
        existing.Steps.AddRange(save.Steps.Select((step, position) => ToStep(step, position, steps)));
        await database.SaveChangesAsync(cancellationToken);
        await database.RaiseContentStampAsync(recipeId, cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        wake.Wake();

        var wire = ContributionMapper.ToWire(existing, me, admin, ContributionMapper.LinesOf(lines), [.. steps.Select(step => step.Text)]);
        return new ContributionResult(variationId is null ? RecipeOutcome.Created : RecipeOutcome.Ok, wire, []);
    }

    // The catalogue ingredient of the new line of each change, null for a leave-out; a new ingredient typed twice is one ingredient.
    private async Task<(List<RecipeIngredient?> Targets, List<RuleError> Errors, IReadOnlyList<WordSwap> Swaps)> ResolveAsync(
        ContributedVariationSave save, string? language, int me, CancellationToken cancellationToken)
    {
        var saves = new List<RecipeIngredientSave>();
        var fields = new List<string>();
        for (var position = 0; position < save.Changes.Count; position++)
        {
            if (save.Changes[position].To is { } to)
            {
                saves.Add(to);
                fields.Add($"variations[0].changes[{position}].to");
            }
        }

        var (resolved, errors, swaps) = await recipes.ResolveLinesAsync(saves, fields, language, me, cancellationToken);
        if (errors.Count > 0)
            return ([], errors, []);

        var next = 0;
        return ([.. save.Changes.Select(change => change.To is null ? null : resolved[next++])], errors, swaps);
    }

    // A change with the copy of the base line it points at.
    private static ContributionChange ToChange(RecipeVariationChangeSave change, int position, RecipeIngredient? target, RecipeIngredient? baseLine) => new()
    {
        Position = position,
        Kind = change.Kind,
        FromLine = change.FromLine,
        WasIngredientId = baseLine?.IngredientId,
        WasAmount = baseLine?.Amount,
        WasUnit = baseLine?.Unit ?? Unit.None,
        Amount = target?.Amount,
        Unit = target?.Unit ?? Unit.None,
        Ingredient = target?.Ingredient,
        Section = target?.Section,
        Note = target?.Note,
        DontScale = target?.DontScale ?? false,
    };

    // A step with the text of the base step it replaces or follows; none for "before the first step".
    private static ContributionStep ToStep(RecipeVariationStep step, int position, List<Step> baseSteps)
    {
        var pointer = step.ReplacesStep ?? step.AfterStep ?? -1;
        return new ContributionStep
        {
            Position = position,
            Text = step.Text.Trim(),
            DurationMinutes = step.DurationMinutes,
            IsPrep = step.IsPrep,
            ReplacesStep = step.ReplacesStep,
            AfterStep = step.AfterStep,
            WasText = pointer >= 0 ? baseSteps[pointer].Text : null,
        };
    }
}
