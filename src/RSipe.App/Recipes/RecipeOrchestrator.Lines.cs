using Microsoft.EntityFrameworkCore;
using RSipe.DAL.Entities;
using RSipe.Lib.Recipes;
using RSipe.Lib.Text;

namespace RSipe.App.Recipes;

// The ingredient of each line: one from the catalogue, or a new one in the slot of the recipe's language.
public sealed partial class RecipeOrchestrator
{
    // Finds the catalogue ingredient of every line of the save: the recipe's own lines, and the new line of
    // each variation's change. Targets holds, for each variation and each of its changes, the resolved line
    // (null for a leave-out). A new ingredient typed in two places is one ingredient.
    private async Task<(List<RecipeIngredient> Lines, List<List<RecipeIngredient?>> Targets, List<RuleError> Errors, IReadOnlyList<WordSwap> Swaps)> ResolveAsync(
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

        var (resolved, errors, swaps) = await ResolveLinesAsync(saves, fields, language, me, cancellationToken);
        if (errors.Count > 0)
            return ([], [], errors, []);

        var next = save.Ingredients.Count;
        var targets = variations
            .Select(variation => variation.Changes.Select(change => change.To is null ? null : resolved[next++]).ToList())
            .ToList();
        return (resolved[..save.Ingredients.Count], targets, errors, swaps);
    }

    // Finds each line's catalogue ingredient: by id, or by name for a new one. A new name reuses an
    // ingredient with the same normalized name in either language, else becomes a new ingredient in the
    // language of the recipe (or variation), or the language its line names when there is none. Swaps holds the words of
    // the removed ingredients the lines were mapped from, with the replacement's words, for the steps of the save.
    internal async Task<(List<RecipeIngredient> Lines, List<RuleError> Errors, IReadOnlyList<WordSwap> Swaps)> ResolveLinesAsync(
        IReadOnlyList<RecipeIngredientSave> saves, IReadOnlyList<string> fields, string? language, int me, CancellationToken cancellationToken)
    {
        var ids = saves.Where(s => s.IngredientId is not null).Select(s => s.IngredientId!.Value).Distinct().ToArray();
        var byId = await VisibleIngredients(me).Where(i => ids.Contains(i.Id)).ToDictionaryAsync(i => i.Id, cancellationToken);

        // The name "paprika" means the vegetable or the spice, so the save looks both up (PaprikaWord).
        string Wanted(RecipeIngredientSave save) => PaprikaWord.Lookup(
            TextNormalizer.Normalize(save.NewIngredientName!), save.Unit, save.Amount is not null, language ?? save.NewIngredientLanguage);
        var newNames = saves.Where(s => s.IngredientId is null)
            .SelectMany(s => new[] { TextNormalizer.Normalize(s.NewIngredientName!), Wanted(s) })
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
            {
                byName.TryAdd(dutch, ingredient);
            }
            if (ingredient.NameEnNormalized is { } english)
            {
                byName.TryAdd(english, ingredient);
            }
        }

        var swaps = await MapRemovedAsync(me, ids, byId, newNames, byName, language, cancellationToken);
        var typed = saves.Where(s => s.IngredientId is null)
            .Select(s => (Wanted: Wanted(s), Typed: TextNormalizer.Normalize(s.NewIngredientName!)))
            .Where(name => !byName.ContainsKey(name.Wanted) && !byName.ContainsKey(name.Typed))
            .Distinct()
            .ToList();
        await MapPluralsAsync(me, typed, byName, cancellationToken);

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
                if (!byName.TryGetValue(Wanted(save), out ingredient!) && !byName.TryGetValue(normalized, out ingredient!))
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

        return (lines, errors, swaps);
    }

    // An ingredient the admin removed: an id that an editor still holds (the editor was open during the remove), or a name typed
    // again, finds the ingredient that took its place. A name or id of an ingredient that is there is left alone. Returns the
    // swaps from the removed names to the replacement's name in the language of the save.
    private async Task<IReadOnlyList<WordSwap>> MapRemovedAsync(
        int me, int[] ids, Dictionary<int, Ingredient> byId, string[] newNames, Dictionary<string, Ingredient> byName, string? language, CancellationToken cancellationToken)
    {
        var goneIds = ids.Where(id => !byId.ContainsKey(id)).ToArray();
        var goneNames = newNames.Where(name => !byName.ContainsKey(name)).ToArray();
        if (goneIds.Length == 0 && goneNames.Length == 0)
            return [];

        var removed = await database.RemovedIngredients.AsNoTracking()
            .Where(row => row.ReplacedById != null
                && (goneIds.Contains(row.OldId) || goneNames.Contains(row.NameNlNormalized!) || goneNames.Contains(row.NameEnNormalized!)))
            .OrderBy(row => row.Id)
            .ToListAsync(cancellationToken);
        var targetIds = removed.Select(row => row.ReplacedById!.Value).Distinct().ToArray();
        var targets = await VisibleIngredients(me).Where(ingredient => targetIds.Contains(ingredient.Id)).ToDictionaryAsync(ingredient => ingredient.Id, cancellationToken);
        var swaps = new List<WordSwap>();
        foreach (var row in removed.Where(row => targets.ContainsKey(row.ReplacedById!.Value)))
        {
            var target = targets[row.ReplacedById!.Value];
            var to = RecipeMapping.NameIn(target, language);
            if (goneIds.Contains(row.OldId) && byId.TryAdd(row.OldId, target))
            {
                swaps.AddRange(new[] { row.NameNlNormalized, row.NameEnNormalized }.OfType<string>().Select(name => new WordSwap(name, to)));
            }
            foreach (var name in new[] { row.NameNlNormalized, row.NameEnNormalized }.OfType<string>().Where(goneNames.Contains))
            {
                if (byName.TryAdd(name, target))
                {
                    swaps.Add(new WordSwap(name, to));
                }
            }
        }

        return swaps;
    }

    // A typed plural, or a short word that one ingredient has, takes that ingredient, as in the import and the editor
    // (IngredientNames). A name of its own comes first, and so does the replacement of a removed name.
    private async Task MapPluralsAsync(
        int me, IReadOnlyList<(string Wanted, string Typed)> typed, Dictionary<string, Ingredient> byName, CancellationToken cancellationToken)
    {
        if (typed.Count == 0)
            return;

        var catalogue = new IngredientNames(await VisibleIngredients(me).OrderBy(ingredient => ingredient.Id)
            .Select(RecipeMapping.NameExpression).ToListAsync(cancellationToken));
        var found = typed
            .Select(name => (name.Typed, (catalogue.Find(name.Wanted) ?? catalogue.Find(name.Typed))?.Id))
            .Where(name => name.Id is not null)
            .ToList();
        var ids = found.Select(name => name.Id!.Value).ToArray();
        var ingredients = await database.Ingredients.Where(ingredient => ids.Contains(ingredient.Id)).ToDictionaryAsync(ingredient => ingredient.Id, cancellationToken);
        foreach (var (name, id) in found)
        {
            byName.TryAdd(name, ingredients[id!.Value]);
        }
    }

    // A member-added ingredient has one name. One typed in the app's language instead of the recipe's sits in the wrong slot:
    // "moerbeien" typed in the English app is in the English slot. When the recipe's language is the other one, the name
    // moves to that slot, unless another recipe, variation or contributed variation uses the ingredient (it may be right there) or
    // another ingredient has that name in the slot already. recipeId is 0 for a recipe that is not saved yet.
    private async Task MoveMisfiledNamesAsync(
        int recipeId, string? language, IEnumerable<RecipeIngredient> lines, IEnumerable<IEnumerable<RecipeIngredient?>> targets, CancellationToken cancellationToken)
    {
        if (!RecipeLanguages.IsValid(language))
            return;

        var toDutch = language == RecipeLanguages.Dutch;
        foreach (var ingredient in lines.Concat(targets.SelectMany(row => row).OfType<RecipeIngredient>()).Select(line => line.Ingredient).Where(i => i.Id != 0 && !i.LabelsVerified && i.EditedByAdminAt == null).DistinctBy(i => i.Id))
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

    private static string? Blank(string? text) => string.IsNullOrWhiteSpace(text) ? null : text.Trim();
}
