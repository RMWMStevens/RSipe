using System.Linq.Expressions;
using System.Reflection;
using Microsoft.EntityFrameworkCore;
using RSipe.App.Food;
using RSipe.App.Groups;
using RSipe.DAL;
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
    /// a draft. With a search text, the recipes whose name holds every word come first. The answer also holds the words
    /// the typo rule corrected, as the reader sees them.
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
    /// inside the 12 months of <see cref="ViewRetention"/>. The typo rule (<see cref="SearchWordCorrection"/>) corrects
    /// a search word of 4 letters or more that no visible name and no catalogue name holds to the nearest known words;
    /// the match takes any of them, and the answer names each correction as the reader sees it.
    /// </remarks>
    public async Task<RecipeListAnswer?> ListAsync(int me, RecipeQuery query, EatingPick? pick, CancellationToken cancellationToken)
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
        if (query.Fits && marked)
        {
            found = found.Where(r => !r.Ingredients.AsQueryable().Any(stuck));
        }
        // The catalogue is read once per search: the ingredient match and the typo rule share it.
        var catalogue = words.Count > 0 ? await CatalogueAsync(cancellationToken) : [];
        // The typo rule runs only when a word is long enough to correct and no known word holds it.
        var fixes = words.Count > 0 ? await WordFixesAsync(me, words, catalogue, cancellationToken) : [];
        if (words.Count > 0)
        {
            // Each word matches as itself, or as any of the nearest words its correction gives.
            var groups = words.Select(word => fixes.FirstOrDefault(fix => fix.Word == word) is { } fix ? fix.Nearest : (IReadOnlyList<string>)new[] { word }).ToArray();
            var matchWords = groups.SelectMany(group => group).Distinct().ToArray();
            var matching = IngredientIdsPerWord(matchWords, catalogue);
            var idsByWord = matchWords.Select((word, index) => (word, Ids: matching[index])).ToDictionary(pair => pair.word, pair => pair.Ids);
            for (var index = 0; index < words.Count; index++)
            {
                var group = groups[index];
                var ids = group.SelectMany(word => idsByWord[word]).Distinct().ToArray();
                found = found.Where(WordPredicate(group, ids));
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
                database.CookedMeals.Where(c => c.RecipeId == r.Id && audience.Contains(c.UserId) && c.Day >= since).Max(c => (DateOnly?)c.Day),
                r.Style,
                r.Spice,
                r.SourceKind),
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
        var read = fixes.Select(fix => fix.Read).ToArray();
        if (words.Count == 0)
            return new RecipeListAnswer(list, read);

        // The recipes whose name holds every word come first. A stable sort keeps each group newest
        // first. The check also covers the translated name, as the query's `TextNormalized` match does.
        // A corrected word holds no name (that is why it was corrected), so its recipes sort below, as the
        // device's own order puts them.
        return new RecipeListAnswer(list.OrderBy(recipe => RecipeSorter.NameHolds(recipe, words) ? 0 : 1).ToArray(), read);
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

        if (query.SpiceMax != RecipeSpice.None)
        {
            var max = query.SpiceMax;
            found = found.Where(r => r.Spice != RecipeSpice.None && r.Spice <= max);
        }

        if (query.Style != RecipeStyle.None)
        {
            var style = query.Style;
            found = found.Where(r => r.Style == style);
        }

        if (query.RatingMin is { } stars)
        {
            // The card shows the average rounded to one decimal, half up, so a raw average of stars - 0.05 rounds up to it.
            found = found.Where(r => r.RatingCount > 0 && (double)r.RatingSum / r.RatingCount >= stars - 0.05);
        }

        if (query.Sources is { Count: > 0 } sources)
        {
            found = found.Where(r => sources.Contains(r.SourceKind));
        }

        return found;
    }

    // For each word, the ids of the catalogue ingredients with that word inside a name or a plural,
    // in either language.
    // One catalogue ingredient as the search reads it: the original names (the typo rule's suggestions name them as the
    // reader sees them) and the normalized forms the match compares; an empty plural is null, as no word holds it.
    private sealed record CatalogueRow(int Id, string?[] Originals, string?[] Names);

    private async Task<CatalogueRow[]> CatalogueAsync(CancellationToken cancellationToken)
    {
        var rows = await database.Ingredients.AsNoTracking()
            .Select(i => new { i.Id, i.NameNl, i.NameNlNormalized, i.NameEn, i.NameEnNormalized, i.PluralNl, i.PluralEn })
            .ToArrayAsync(cancellationToken);
        return rows.Select(row => new CatalogueRow(
            row.Id,
            [row.NameNl, row.NameEn, row.PluralNl, row.PluralEn],
            [
                row.NameNlNormalized,
                row.NameEnNormalized,
                row.PluralNl is { Length: > 0 } pluralNl ? TextNormalizer.Normalize(pluralNl) : null,
                row.PluralEn is { Length: > 0 } pluralEn ? TextNormalizer.Normalize(pluralEn) : null,
            ])).ToArray();
    }

    private static List<int>[] IngredientIdsPerWord(IReadOnlyList<string> words, CatalogueRow[] catalogue) =>
        words.Select(word => catalogue
            .Where(row => row.Names.Any(name => name is not null && name.Contains(word, StringComparison.Ordinal)))
            .Select(row => row.Id)
            .ToList()).ToArray();

    // One corrected word: the normalized word and its nearest known words for the match, and the correction as the reader sees it.
    private sealed record WordFix(string Word, IReadOnlyList<string> Nearest, SearchCorrection Read);

    private static readonly MethodInfo StringContains = typeof(string).GetMethod(nameof(string.Contains), [typeof(string)])!;

    /// <summary>
    /// The match of one search word: the name or a machine translation of it holds any of the words (one word,
    /// or the nearest words of a corrected word), or an ingredient of the recipe holds any of them (the ids of
    /// all the words together). Built as an expression tree because the number of words varies; EF reads it as
    /// the lambda the search used before the typo rule.
    /// </summary>
    private Expression<Func<Recipe, bool>> WordPredicate(IReadOnlyList<string> words, int[] ids)
    {
        var recipe = Expression.Parameter(typeof(Recipe), "r");
        var name = Expression.Property(recipe, nameof(Recipe.NameNormalized));

        Expression? holds = null;
        foreach (var word in words)
        {
            var contains = Expression.Call(name, StringContains, Expression.Constant(word));
            holds = holds is null ? contains : Expression.OrElse(holds, contains);
        }

        var line = Expression.Parameter(typeof(RecipeIngredient), "line");
        var inList = Expression.Call(
            typeof(Enumerable), nameof(Enumerable.Contains), [typeof(int)],
            Expression.Call(typeof(EF), nameof(EF.Parameter), [typeof(int[])], Expression.Constant(ids)),
            Expression.Property(line, nameof(RecipeIngredient.IngredientId)));
        var anyLine = Expression.Call(
            typeof(Enumerable), nameof(Enumerable.Any), [typeof(RecipeIngredient)],
            Expression.Property(recipe, nameof(Recipe.Ingredients)),
            Expression.Lambda<Func<RecipeIngredient, bool>>(inList, line));

        var translation = Expression.Parameter(typeof(TextTranslation), "t");
        var normalized = Expression.Property(translation, nameof(TextTranslation.TextNormalized));
        Expression? translated = null;
        foreach (var word in words)
        {
            var contains = Expression.Call(normalized, StringContains, Expression.Constant(word));
            translated = translated is null ? contains : Expression.OrElse(translated, contains);
        }

        var translationPredicate = Expression.Lambda<Func<TextTranslation, bool>>(
            Expression.AndAlso(
                Expression.AndAlso(
                    Expression.AndAlso(
                        Expression.Equal(Expression.Property(translation, nameof(TextTranslation.RecipeId)), Expression.Property(recipe, nameof(Recipe.Id))),
                        Expression.Equal(Expression.Property(translation, nameof(TextTranslation.ContributionId)), Expression.Constant(null, typeof(int?)))),
                    Expression.Equal(Expression.Property(translation, nameof(TextTranslation.Key)), Expression.Constant("name"))),
                Expression.AndAlso(Expression.NotEqual(normalized, Expression.Constant(null, typeof(string))), translated!)),
            translation);
        var anyTranslation = Expression.Call(
            typeof(Queryable), nameof(Queryable.Any), [typeof(TextTranslation)],
            Expression.Property(Expression.Constant(database), nameof(RSipeDbContext.TextTranslations)),
            Expression.Quote(translationPredicate));

        return Expression.Lambda<Func<Recipe, bool>>(Expression.OrElse(holds!, Expression.OrElse(anyLine, anyTranslation)), recipe);
    }

    /// <summary>The corrections of the typo rule for the search words, each with the forms the reader sees.</summary>
    private async Task<List<WordFix>> WordFixesAsync(int me, IReadOnlyList<string> words, CatalogueRow[] catalogue, CancellationToken cancellationToken)
    {
        // Only a word no known word holds is corrected, so the full known words are read for those words alone: the
        // common search, whose words are all known, pays the check against the stored normalized text instead.
        var unknown = await UnknownWordsAsync(me, words, catalogue, cancellationToken);
        if (unknown.Count == 0)
        {
            return [];
        }

        var known = await KnownWordsAsync(me, catalogue, cancellationToken);
        var display = known.ToDictionary(pair => pair.Normalized, pair => pair.Display);
        return
        [
            .. SearchWordCorrection.Of(unknown, known.Select(pair => pair.Normalized).ToArray())
                .Select(fix => new WordFix(fix.Typed, fix.Words,
                    new SearchCorrection(fix.Typed, fix.Words.Select(word => display.GetValueOrDefault(word, word)).ToArray()))),
        ];
    }

    /// <summary>
    /// The words of at least <see cref="SearchWordCorrection.MinLetters"/> letters that no known word holds: not held by
    /// a name or name translation of the recipes the caller may see, nor by a catalogue name or plural. The check reads
    /// the stored normalized columns, so no text is normalized for it; a row that holds none of the words is not read.
    /// </summary>
    private async Task<List<string>> UnknownWordsAsync(int me, IReadOnlyList<string> words, CatalogueRow[] catalogue, CancellationToken cancellationToken)
    {
        var candidates = words.Where(word => word.Length >= SearchWordCorrection.MinLetters).ToArray();
        if (candidates.Length == 0)
        {
            return [];
        }

        var visible = RecipeVisibility.Visible(database.Recipes, me);
        var texts = new List<string>();
        texts.AddRange(await visible.Where(ContainsAny<Recipe>(nameof(Recipe.NameNormalized), candidates))
            .Select(recipe => recipe.NameNormalized).ToListAsync(cancellationToken));
        var translations = from translation in database.TextTranslations
                           join recipe in visible on translation.RecipeId equals recipe.Id
                           where translation.ContributionId == null && translation.Key == "name" && translation.TextNormalized != null
                           select translation;
        texts.AddRange(await translations.Where(ContainsAny<TextTranslation>(nameof(TextTranslation.TextNormalized), candidates))
            .Select(translation => translation.TextNormalized!).ToListAsync(cancellationToken));
        texts.AddRange(catalogue.SelectMany(row => row.Names).OfType<string>());

        return candidates.Where(word => !texts.Any(text => text.Contains(word, StringComparison.Ordinal))).ToList();
    }

    // One predicate: the property holds any of the words. Built as an expression tree because the number of words varies.
    private static Expression<Func<T, bool>> ContainsAny<T>(string propertyName, IReadOnlyList<string> words)
    {
        var parameter = Expression.Parameter(typeof(T), "x");
        var property = Expression.Property(parameter, propertyName);
        Expression? chain = null;
        foreach (var word in words)
        {
            var contains = Expression.Call(property, StringContains, Expression.Constant(word));
            chain = chain is null ? contains : Expression.OrElse(chain, contains);
        }

        return Expression.Lambda<Func<T, bool>>(chain!, parameter);
    }

    /// <summary>
    /// The known words for the typo rule: the words of the names and machine name-translations of the recipes the
    /// caller may see, and of the catalogue's names and plurals. Each comes back as its normalized form, for the
    /// comparison, and as the reader sees it (the word itself, lower case), for the line that names a correction.
    /// A draft of another member is not visible, so its words are never known. Read only for a word that needs a
    /// correction (<see cref="UnknownWordsAsync"/>); the catalogue is the one the search already read.
    /// </summary>
    private async Task<List<(string Normalized, string Display)>> KnownWordsAsync(int me, CatalogueRow[] catalogue, CancellationToken cancellationToken)
    {
        var known = new Dictionary<string, string>(StringComparer.Ordinal);
        void Add(string? text)
        {
            if (string.IsNullOrEmpty(text))
            {
                return;
            }

            foreach (var word in WordSplit.SplitWords(text))
            {
                var normalized = TextNormalizer.Normalize(word);
                if (normalized.Length > 0)
                {
                    known.TryAdd(normalized, word.ToLowerInvariant());
                }
            }
        }

        var visible = RecipeVisibility.Visible(database.Recipes, me);
        foreach (var name in await visible.AsNoTracking().Select(r => r.Name).ToListAsync(cancellationToken))
        {
            Add(name);
        }

        var translations = await (from translation in database.TextTranslations.AsNoTracking()
                                  join recipe in visible on translation.RecipeId equals recipe.Id
                                  where translation.ContributionId == null && translation.Key == "name"
                                  select translation.Text).ToListAsync(cancellationToken);
        foreach (var text in translations)
        {
            Add(text);
        }

        foreach (var row in catalogue)
        {
            foreach (var original in row.Originals)
            {
                Add(original);
            }
        }

        return known.Select(pair => (pair.Key, pair.Value)).ToList();
    }
}
