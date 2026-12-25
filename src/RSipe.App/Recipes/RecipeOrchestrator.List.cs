using Microsoft.EntityFrameworkCore;
using RSipe.App.Food;
using RSipe.App.Groups;
using RSipe.DAL.Entities;
using RSipe.Lib.Food;
using RSipe.Lib.Groups;
using RSipe.Lib.Photos;
using RSipe.Lib.Recipes;
using RSipe.Lib.Text;
using RSipe.Lib.Translation;

namespace RSipe.App.Recipes;

// The list of recipes: the start screen's, the Find page's, the search and its filters, and the cooks to filter by.
public sealed partial class RecipeOrchestrator
{
    /// <summary>
    /// The recipes <paramref name="query"/> asks for, from the published recipes and the caller's own
    /// drafts: all of them for an empty query, or, by <see cref="RecipeQuery.Scope"/>, the start screen's
    /// (own, pinned, added and the published ones of members who share a group with the caller) or the published ones of
    /// members in none of the caller's groups. Newest first: by publish time, and by creation time for
    /// a draft. With a search text, the recipes whose name holds every word come first.
    /// </summary>
    /// <remarks>
    /// A word matches as part of a word of the recipe's name, or of a name or plural of one of its
    /// ingredients, ignoring case and accents. No index serves a match inside a word, so it scans
    /// the visible recipes; the catalogue is read once per call and its names are matched in memory,
    /// because the plurals have no normalized column. A caller with food rules gets <see cref="RecipeSummary.BreaksRules"/>
    /// from the lines of the recipe as written (a variation's lines don't count), and <see cref="RecipeSummary.FitsWithSwaps"/>
    /// when each of those lines has a fitting swap. <see cref="RecipeQuery.Fits"/> leaves out the recipes with a breaking
    /// line that no swap fits. All are done in SQL, from the rules and swaps that <see cref="RuleLookup"/> reads.
    /// <paramref name="pick"/> says whose rules count (none is the default group); for a pick the caller may not make
    /// the result is <see langword="null"/>. <see cref="RecipeSummary.Dislikes"/> counts the people who dislike an
    /// ingredient; the list query reads each recipe's disliked lines with it. <see cref="RecipeSummary.LastDayEaten"/>
    /// is the last day someone eating has the recipe cooked, one day for all the people eating together, over the rows
    /// inside the 12 months of <see cref="ViewRetention"/>.
    /// </remarks>
    public Task<RecipeSummary[]?> ListAsync(int me, RecipeQuery query, EatingPick? pick, CancellationToken cancellationToken) =>
        ListAsync(me, query, pick, null, cancellationToken);

    // The list, narrowed to the recipes of "only" when it is given.
    private async Task<RecipeSummary[]?> ListAsync(int me, RecipeQuery query, EatingPick? pick, int[]? only, CancellationToken cancellationToken)
    {
        var words = query.Words;
        if (await RuleLookup.ReadAsync(database, me, pick, cancellationToken) is not { } rules)
            return null;
        // Who ate follows the same pick as the rules, but not food-rule sharing: the accepted people come with the
        // rules read, whether or not they share.
        var audience = rules.AudienceIds;

        var breaks = rules.Breaks();
        var stuck = rules.BreaksWithoutSwap();
        var marked = !rules.IsEmpty;
        var since = ViewRetention.Cutoff(clock);
        var found = Filter(RecipeVisibility.Visible(database.Recipes, me).AsNoTracking(), me, query);
        if (only is not null)
        {
            found = found.Where(r => EF.Parameter(only).Contains(r.Id));
        }
        if (query.Fits && marked)
        {
            found = found.Where(r => !r.Ingredients.AsQueryable().Any(stuck));
        }
        if (words.Count > 0)
        {
            var matching = await IngredientIdsPerWordAsync(words, cancellationToken);
            for (var index = 0; index < words.Count; index++)
            {
                var word = words[index];
                var ids = matching[index];
                found = found.Where(r => r.NameNormalized.Contains(word)
                    || r.Ingredients.Any(line => EF.Parameter(ids).Contains(line.IngredientId))
                    || database.TextTranslations.Any(t => t.RecipeId == r.Id && t.ContributionId == null && t.Key == "name" && t.TextNormalized != null && t.TextNormalized.Contains(word)));
            }
        }

        var disliked = rules.Dislikers.SelectMany(person => person).Distinct().ToList();
        // The dish photo and the box photo are each joined once: a recipe has one photo of each kind at most.
        var dishPhotos = database.RecipePhotos.Where(p => p.Kind == PhotoKind.Dish);
        var boxPhotos = database.RecipePhotos.Where(p => p.Kind == PhotoKind.Box);
        var rows = await (
            from r in found
            join d in dishPhotos on r.Id equals d.RecipeId into dishes
            from dish in dishes.DefaultIfEmpty()
            join b in boxPhotos on r.Id equals b.RecipeId into boxes
            from box in boxes.DefaultIfEmpty()
            orderby r.PublishedAt ?? r.CreatedAt descending, r.Id descending
            select new
            {
                // The recipe's ingredients that someone eating doesn't like, as written; counted below.
                Disliked = r.Ingredients.Where(line => disliked.Contains(line.IngredientId)).Select(line => line.IngredientId).ToList(),
                Summary = new RecipeSummary(
                r.Id,
                r.Name,
                r.Types,
                r.ReadyInMinutes,
                r.Author.DisplayName == "" ? null : r.Author.DisplayName,
                r.PublishedAt == null,
                r.AuthorId == me,
                marked && r.Ingredients.AsQueryable().Any(breaks),
                // The card shows the box photo of a product recipe that has one, else the dish photo.
                r.SourceKind == SourceKind.Product && box != null ? box.FileName : dish.FileName,
                r.PublishedAt ?? r.CreatedAt,
                database.RecipeViews.Count(v => v.RecipeId == r.Id && v.Day >= since),
                database.RecipeViews.Where(v => v.RecipeId == r.Id && v.UserId == me).Max(v => (DateTime?)v.LastOpenedAt),
                database.RecipePins.Where(p => p.RecipeId == r.Id && p.UserId == me).Select(p => (DateTime?)p.PinnedAt).FirstOrDefault(),
                r.Language,
                null,
                r.Version,
                r.ContentStamp,
                dish.FileName,
                dish == null ? 0 : dish.Width,
                dish == null ? 0 : dish.Height,
                marked && r.Ingredients.AsQueryable().Any(breaks) && !r.Ingredients.AsQueryable().Any(stuck),
                // The dislikes are counted below; an expression tree takes no named arguments.
                0,
                r.Seasons,
                // Over all members' ratings.
                RecipeRatingRules.Average(r.RatingSum, r.RatingCount),
                r.RatingCount,
                0,
                // One last day eaten for all the people eating together; rows outside the 12 months count for nothing.
                database.CookedMeals.Where(c => c.RecipeId == r.Id && audience.Contains(c.UserId) && c.Day >= since).Max(c => (DateOnly?)c.Day)),
            }).ToArrayAsync(cancellationToken);
        RecipeSummary[] list =
        [
            .. rows.Select(row => row.Disliked.Count == 0 ? row.Summary : row.Summary with { Dislikes = DislikeCount.Of(row.Disliked, rules.Dislikers) }),
        ];
        var noteStamps = await PersonalNoteOrchestrator.StampsAsync(database, me, cancellationToken);
        if (noteStamps.Count > 0)
        {
            list = [.. list.Select(recipe => noteStamps.TryGetValue(recipe.Id, out var stamp) ? recipe with { NotesStamp = stamp } : recipe)];
        }

        list = await WithTranslatedNamesAsync(list, cancellationToken);
        if (words.Count == 0)
            return list;

        // The recipes whose name holds every word come first. A stable sort keeps each group newest
        // first. The check also covers the translated name, as the query's `TextNormalized` match does.
        return list.OrderBy(recipe => RecipeSorter.NameHolds(recipe, words) ? 0 : 1).ToArray();
    }

    /// <summary>
    /// The recipes of <paramref name="ids"/> the caller may see, with what a short list shows of them: the name, its
    /// translation and the card's photo. The other fields of the summary stay empty. For the Statistics page.
    /// </summary>
    internal async Task<RecipeSummary[]> NamesAndPhotosAsync(int me, int[] ids, CancellationToken cancellationToken)
    {
        var rows = await RecipeVisibility.Visible(database.Recipes, me).AsNoTracking()
            .Where(recipe => ids.Contains(recipe.Id))
            .Select(recipe => new RecipeSummary(
                recipe.Id,
                recipe.Name,
                recipe.Types,
                null,
                null,
                recipe.PublishedAt == null,
                recipe.AuthorId == me)
            {
                Language = recipe.Language,
                // The card's rule: the box photo of a product recipe that has one, else the dish photo.
                PhotoName = database.RecipePhotos
                    .Where(photo => photo.RecipeId == recipe.Id
                        && (photo.Kind == PhotoKind.Dish || photo.Kind == PhotoKind.Box && recipe.SourceKind == SourceKind.Product))
                    .OrderByDescending(photo => photo.Kind == PhotoKind.Box)
                    .Select(photo => photo.FileName)
                    .FirstOrDefault(),
            })
            .ToArrayAsync(cancellationToken);
        return await WithTranslatedNamesAsync(rows, cancellationToken);
    }

    // The machine translation of each name, where one is stored and made from the name as it is now (the fingerprint is not in SQL).
    private async Task<RecipeSummary[]> WithTranslatedNamesAsync(RecipeSummary[] list, CancellationToken cancellationToken)
    {
        if (list.Length == 0)
            return list;

        var ids = list.Where(recipe => recipe.Language is not null).Select(recipe => recipe.Id).ToList();
        var stored = await database.TextTranslations.AsNoTracking()
            .Where(t => t.ContributionId == null && t.Key == "name" && EF.Parameter(ids).Contains(t.RecipeId))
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

    private IQueryable<int> Groupmates(int me) => GroupmateIds.Of(database, me);

    // The visible recipes that keep to the filters of the query (not its search text): the start screen's (the
    // caller's own, the ones they pinned or added and the published ones of their groupmates), the published ones of members
    // in none of the caller's groups, only the caller's, only one cook's published ones, or all of them.
    private IQueryable<Recipe> Filter(IQueryable<Recipe> visible, int me, RecipeQuery query)
    {
        var groupmates = Groupmates(me);
        var found = query.Scope == RecipeScope.Home
                ? visible.Where(r => r.AuthorId == me || database.RecipePins.Any(p => p.RecipeId == r.Id && p.UserId == me) || database.RecipeAdds.Any(a => a.RecipeId == r.Id && a.UserId == me) || (r.PublishedAt != null && groupmates.Contains(r.AuthorId)))
            : query.Scope == RecipeScope.Others ? visible.Where(r => r.AuthorId != me && r.PublishedAt != null && !groupmates.Contains(r.AuthorId))
            : query.Mine ? visible.Where(r => r.AuthorId == me)
            : query.CookId is { } cook ? visible.Where(r => r.AuthorId == cook && r.PublishedAt != null)
            : visible;

        if (query.Types != RecipeTypes.None)
        {
            var types = query.Types;
            found = found.Where(r => (r.Types & types) != RecipeTypes.None);
        }

        if (query.Seasons != RecipeSeasons.None)
        {
            var seasons = query.Seasons;
            found = found.Where(r => (r.Seasons & seasons) != RecipeSeasons.None);
        }

        if (query.ReadyMax is { } minutes)
        {
            found = found.Where(r => r.ReadyInMinutes != null && r.ReadyInMinutes <= minutes);
        }

        if (query.ReadyMin is { } shortest)
        {
            found = found.Where(r => r.ReadyInMinutes != null && r.ReadyInMinutes >= shortest);
        }

        // The recipes are the visible ones already, so Draft gives only the caller's own drafts.
        if (query.Status == RecipeStatus.Draft)
        {
            found = found.Where(r => r.PublishedAt == null);
        }
        else if (query.Status == RecipeStatus.Published)
        {
            found = found.Where(r => r.PublishedAt != null);
        }

        foreach (var ingredientId in query.With)
        {
            found = found.Where(r => r.Ingredients.Any(line => line.IngredientId == ingredientId));
        }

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
}
