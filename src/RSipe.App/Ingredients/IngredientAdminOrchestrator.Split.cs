using Microsoft.EntityFrameworkCore;
using RSipe.App.Recipes;
using RSipe.DAL.Entities;
using RSipe.Lib.Recipes;

namespace RSipe.App.Ingredients;

// Replacing an ingredient with several: each line becomes one line per part. Variations and contributed variations point at
// the recipe's lines by position, so their changes move along.
public sealed partial class IngredientAdminOrchestrator
{
    // A variation's change, of the author or of another member. Only the latter fills the "was" copy of its base line.
    private sealed record Change(
        VariationChangeKind Kind, int? FromLine, int? IngredientId, decimal? Amount, Unit Unit, string? Section, string? Note, bool DontScale,
        int? WasIngredientId = null, decimal? WasAmount = null, Unit WasUnit = Unit.None);

    // Where each old line starts in the new list, and which lines were split.
    private sealed record LineMap(int[] Starts, bool[] Split, int Growth)
    {
        public int? At(int? line) => line is not { } from ? null : from >= 0 && from < Starts.Length ? Starts[from] : from + Growth;

        public bool IsSplit(int? line) => line is { } from && from >= 0 && from < Split.Length && Split[from];
    }

    // The words the old ingredient gets in the steps: all the parts, "zout en peper".
    private static Ingredient Joined(IReadOnlyList<Ingredient> parts) => new()
    {
        NameNl = Join(parts.Select(part => part.NameNl ?? part.NameEn!), RecipeLanguages.Dutch),
        PluralNl = Join(parts.Select(part => part.PluralNl ?? part.NameNl ?? part.PluralEn ?? part.NameEn!), RecipeLanguages.Dutch),
        NameEn = Join(parts.Select(part => part.NameEn ?? part.NameNl!), RecipeLanguages.English),
        PluralEn = Join(parts.Select(part => part.PluralEn ?? part.NameEn ?? part.PluralNl ?? part.NameNl!), RecipeLanguages.English),
    };

    private static string Join(IEnumerable<string> names, string? language)
    {
        var all = names.ToList();
        var and = language == RecipeLanguages.Dutch ? " en " : " and ";
        return all.Count == 1 ? all[0] : string.Join(", ", all[..^1]) + and + all[^1];
    }

    // A pinch, or no amount at all, goes to each part. Another amount can't be shared out: it moves into the note.
    private static (decimal? Amount, Unit Unit, string? Note) PartOf(decimal? amount, Unit unit, string? note, string language)
    {
        if (unit == Unit.Pinch || (amount is null && unit == Unit.None))
            return (amount, unit, note);

        var text = string.Join(", ", new[] { RecipeWords.Amount(language, amount, unit), note }.Where(part => !string.IsNullOrWhiteSpace(part)));
        return (null, Unit.None, text.Length > RecipeRules.NoteMax ? text[..RecipeRules.NoteMax].TrimEnd() : text);
    }

    // Gives the recipes their new lines and changes, and a new version: an open editor with the old lines is then out of date.
    private async Task SplitLinesAsync(Ingredient old, int[] parts, int[] recipeIds, CancellationToken cancellationToken)
    {
        var recipes = await database.Recipes
            .Include(recipe => recipe.Ingredients)
            .Include(recipe => recipe.Variations).ThenInclude(variation => variation.Changes)
            .Include(recipe => recipe.Contributions).ThenInclude(contribution => contribution.Changes)
            .AsSplitQuery()
            .Where(recipe => recipeIds.Contains(recipe.Id))
            .ToListAsync(cancellationToken);
        foreach (var recipe in recipes)
        {
            var language = recipe.Language ?? (old.NameNl is null ? RecipeLanguages.English : RecipeLanguages.Dutch);
            var map = SplitRecipeLines(recipe, old.Id, parts, language);
            foreach (var variation in recipe.Variations)
            {
                Rewrite(
                    variation.Changes, change => change.Position, (change, position) => change.Position = position,
                    change => new Change(change.Kind, change.FromLine, change.IngredientId, change.Amount, change.Unit, change.Section, change.Note, change.DontScale),
                    change => SplitChange(change, map, map.IsSplit(change.FromLine), old.Id, parts, language),
                    (row, change) =>
                    {
                        (row.Kind, row.FromLine, row.IngredientId, row.Amount, row.Unit) = (change.Kind, change.FromLine, change.IngredientId, change.Amount, change.Unit);
                        (row.Section, row.Note, row.DontScale) = (change.Section, change.Note, change.DontScale);
                    });
            }

            foreach (var contribution in recipe.Contributions)
            {
                var own = contribution.Language ?? language;
                Rewrite(
                    contribution.Changes, change => change.Position, (change, position) => change.Position = position,
                    change => new Change(
                        change.Kind, change.FromLine, change.IngredientId, change.Amount, change.Unit, change.Section, change.Note, change.DontScale,
                        change.WasIngredientId, change.WasAmount, change.WasUnit),
                    // A change with a copy of another ingredient points at this position without fitting the line: it only moves.
                    change => SplitChange(change, map, map.IsSplit(change.FromLine) && change.WasIngredientId == old.Id, old.Id, parts, own),
                    (row, change) =>
                    {
                        (row.Kind, row.FromLine, row.IngredientId, row.Amount, row.Unit) = (change.Kind, change.FromLine, change.IngredientId, change.Amount, change.Unit);
                        (row.Section, row.Note, row.DontScale) = (change.Section, change.Note, change.DontScale);
                        (row.WasIngredientId, row.WasAmount, row.WasUnit) = (change.WasIngredientId, change.WasAmount, change.WasUnit);
                    });
                // The sweep translates a contributed variation again when its translated time differs from its changed time.
                contribution.TranslatedFor = null;
            }

            recipe.Version++;
        }

        await database.SaveChangesAsync(cancellationToken);
        database.ChangeTracker.Clear();
    }

    private static LineMap SplitRecipeLines(Recipe recipe, int old, int[] parts, string language)
    {
        var lines = recipe.Ingredients.OrderBy(line => line.Position).ToList();
        var starts = new int[lines.Count];
        var split = new bool[lines.Count];
        var position = 0;
        for (var index = 0; index < lines.Count; index++)
        {
            var line = lines[index];
            starts[index] = position;
            split[index] = line.IngredientId == old;
            if (!split[index])
            {
                line.Position = position++;
                continue;
            }

            var (amount, unit, note) = PartOf(line.Amount, line.Unit, line.Note, language);
            (line.Amount, line.Unit, line.Note, line.IngredientId, line.Position) = (amount, unit, note, parts[0], position++);
            foreach (var part in parts.Skip(1))
            {
                recipe.Ingredients.Add(new RecipeIngredient
                {
                    Position = position++,
                    IngredientId = part,
                    Amount = amount,
                    Unit = unit,
                    Section = line.Section,
                    Note = note,
                    DontScale = line.DontScale,
                });
            }
        }

        return new LineMap(starts, split, position - lines.Count);
    }

    // Writes the changes that take the place of each row into that row and new ones after it, and numbers them again.
    private static void Rewrite<T>(
        List<T> rows, Func<T, int> positionOf, Action<T, int> setPosition, Func<T, Change> read, Func<Change, IEnumerable<Change>> split, Action<T, Change> write)
        where T : class, new()
    {
        var position = 0;
        foreach (var row in rows.OrderBy(positionOf).ToList())
        {
            var target = row;
            foreach (var change in split(read(row)))
            {
                if (target is null)
                {
                    target = new T();
                    rows.Add(target);
                }

                write(target, change);
                setPosition(target, position++);
                target = null;
            }
        }
    }

    // The changes one change becomes. onSplit is true when it points at a line that was split.
    private static IEnumerable<Change> SplitChange(Change change, LineMap map, bool onSplit, int old, int[] parts, string language)
    {
        var at = map.At(change.FromLine);
        var (amount, unit, note) = PartOf(change.Amount, change.Unit, change.Note, language);
        if (onSplit)
        {
            for (var index = 0; index < parts.Length; index++)
            {
                var moved = WasPart(change, old, parts[index], language) with { FromLine = at + index };
                if (change.Kind == VariationChangeKind.LeaveOut)
                {
                    yield return moved;
                }
                else if (change.IngredientId == old)
                {
                    // Another amount of the same ingredients.
                    yield return moved with { IngredientId = parts[index], Amount = amount, Unit = unit, Note = note };
                }
                else
                {
                    // The other ingredient takes the place of the first part, and the other parts are left out.
                    yield return index == 0
                        ? moved
                        : moved with { Kind = VariationChangeKind.LeaveOut, IngredientId = null, Amount = null, Unit = Unit.None, Section = null, Note = null, DontScale = false };
                }
            }

            yield break;
        }

        var shifted = WasPart(change, old, parts[0], language) with { FromLine = at };
        if (change.IngredientId != old)
        {
            yield return shifted;
            yield break;
        }

        // A change that brings the ingredient in brings each part in: the first as before, the others as added lines.
        yield return shifted with { IngredientId = parts[0], Amount = amount, Unit = unit, Note = note };
        foreach (var part in parts.Skip(1))
        {
            yield return new Change(VariationChangeKind.Add, null, part, amount, unit, change.Section, note, change.DontScale);
        }
    }

    // The copy of the base line as the part's line has it now.
    private static Change WasPart(Change change, int old, int part, string language)
    {
        if (change.WasIngredientId != old)
            return change;

        var (amount, unit, _) = PartOf(change.WasAmount, change.WasUnit, null, language);
        return change with { WasIngredientId = part, WasAmount = amount, WasUnit = unit };
    }

    // The published recipes whose steps name every ingredient, and the contributed variations that do: (recipe, null) for
    // the recipe with its author's variations, (recipe, id) for a contributed one.
    private async Task<HashSet<(int Recipe, int? Contribution)>> CoveredAsync(int[] recipeIds, CancellationToken cancellationToken)
    {
        var recipes = await database.Recipes.AsNoTracking()
            .Include(recipe => recipe.Ingredients).ThenInclude(line => line.Ingredient)
            .Include(recipe => recipe.Steps)
            .Include(recipe => recipe.Variations).ThenInclude(variation => variation.Changes).ThenInclude(change => change.Ingredient)
            .Include(recipe => recipe.Variations).ThenInclude(variation => variation.Steps)
            .Include(recipe => recipe.Contributions).ThenInclude(contribution => contribution.Changes).ThenInclude(change => change.Ingredient)
            .Include(recipe => recipe.Contributions).ThenInclude(contribution => contribution.Steps)
            .AsSplitQuery()
            .Where(recipe => recipeIds.Contains(recipe.Id) && recipe.PublishedAt != null)
            .ToListAsync(cancellationToken);
        var covered = new HashSet<(int, int?)>();
        foreach (var recipe in recipes)
        {
            var lines = recipe.Ingredients.OrderBy(line => line.Position).Select(line => (CoverageIngredient?)RecipeMapping.CoverageOf(line.Ingredient)).ToList();
            var steps = recipe.Steps.OrderBy(step => step.Position).Select(step => new RecipeStep(step.Text, step.DurationMinutes, step.IsPrep)).ToList();
            var own = recipe.Variations.Select(variation => (
                (IReadOnlyList<CoverageChange>)[.. variation.Changes.OrderBy(change => change.Position).Select(change =>
                    new CoverageChange(change.Kind, change.FromLine, change.Ingredient is null ? null : RecipeMapping.CoverageOf(change.Ingredient)))],
                (IReadOnlyList<RecipeVariationStep>)[.. variation.Steps.OrderBy(step => step.Position).Select(step =>
                    new RecipeVariationStep(step.Text, step.DurationMinutes, step.IsPrep, step.ReplacesStep, step.AfterStep))])).ToList();
            if (RecipeRules.CheckCoverage(lines.OfType<CoverageIngredient>(), steps).Count == 0
                && RecipeRules.CheckVariationCoverage(lines, steps, own).Count == 0)
            {
                covered.Add((recipe.Id, null));
            }

            foreach (var contribution in recipe.Contributions)
            {
                var changes = contribution.Changes.OrderBy(change => change.Position)
                    .Select(change => new CoverageChange(change.Kind, change.FromLine, change.Ingredient is null ? null : RecipeMapping.CoverageOf(change.Ingredient)));
                var added = contribution.Steps.OrderBy(step => step.Position).Select(ContributionMapper.StepOf);
                if (RecipeRules.CheckVariationCoverage(lines, steps, [([.. changes], [.. added])]).Count == 0)
                {
                    covered.Add((recipe.Id, contribution.Id));
                }
            }
        }

        return covered;
    }

    // False when a recipe loses its coverage: it named every ingredient before the split, and does not after it. A contributed
    // variation that loses it is marked for its creator, as after a save of the recipe.
    private async Task<bool> StillCoveredAsync(HashSet<(int Recipe, int? Contribution)> before, int[] recipeIds, CancellationToken cancellationToken)
    {
        var after = await CoveredAsync(recipeIds, cancellationToken);
        var lost = before.Where(key => !after.Contains(key)).ToList();
        if (lost.Exists(key => key.Contribution is null))
            return false;

        var contributions = lost.Select(key => key.Contribution!.Value).ToArray();
        var now = clock.GetUtcNow().UtcDateTime;
        await database.Contributions.Where(contribution => contributions.Contains(contribution.Id) && contribution.NeedsUpdateSince == null)
            .ExecuteUpdateAsync(set => set.SetProperty(contribution => contribution.NeedsUpdateSince, now), cancellationToken);
        return true;
    }
}
