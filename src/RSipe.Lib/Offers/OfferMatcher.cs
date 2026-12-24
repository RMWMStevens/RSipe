using RSipe.Lib.Ingredients;
using RSipe.Lib.Recipes;

namespace RSipe.Lib.Offers;

/// <summary>
/// Matches a store's product name to the catalogue ingredients it can be: the ingredient's Dutch name must be all
/// the name says, beside the brand and a fixed list of neutral words (size, "biologisch", "vers"), and the store's
/// category must fit the ingredient's section. A product whose name says something else (a sauce with garlic, an
/// ice cream with strawberry) matches nothing, and so does a name that holds two ingredients, or that more than two
/// ingredients could own.
/// </summary>
/// <remarks>
/// The word lists and the category map are the ones tested against a week of real offers
/// (the design's match-and-rank script); a word too many or too few changes what matches.
/// </remarks>
public sealed class OfferMatcher
{
    // Words that may stand beside the ingredient's name: it is still the same product.
    private static readonly HashSet<string> Neutral = Words(
        "ah jumbo lidl plus terra biologisch biologische bio vers verse los losse grote groot kleine klein middel mini maxi xl hollandse nederlandse spaanse italiaanse " +
        "franse griekse turkse hongaarse schotse noorse goudse zeeuws parma reggiano di san daniele bufala campana van de het in uit met zonder op huid naturel rijpe ready to eat eetrijp eetrijpe stuk " +
        "stuks per voordeelpak voordeelverpakking familiepak grootverpakking schaal zak net pak g gr gram kg kilo ml l liter cl ca x excellent huismerk beter leven ster scharrel vrije uitloop gesneden " +
        "gewassen original classic classico traditioneel mager magere halfvolle volle blik blikje pot fles gezouten ongezouten jong belegen oud oude overjarig gerijpt plakken blokjes reepjes geraspt " +
        "geraspte galia geschoonde sungold gold verpakt luxe extra hokkaido vlugkokend volkoren half gebroken fijne grove kleintje snoepgroente rund diepvries trots boerentrots groen groene rode rood " +
        "gele wit witte");

    // Words that make the product something else than the ingredient alone: a sauce, an ice cream, a salad.
    private static readonly HashSet<string> OtherProduct = Words(
        "gourmet gemarineerd gemarineerde soep saus sap ijs salade spread dip mix gevuld gevulde smaak stijl");

    // The store categories an ingredient of each section can come from. A section that is not here never matches.
    private static readonly IReadOnlyDictionary<SupermarketSection, HashSet<string>> Categories =
        new Dictionary<SupermarketSection, HashSet<string>>
        {
            [SupermarketSection.VegetablesFruit] = Words("groente-fruit diepvries"),
            [SupermarketSection.DairyEggs] = Words("zuivel-eieren kaas"),
            [SupermarketSection.MeatFishVegetarian] = Words("vlees vis vega diepvries"),
            [SupermarketSection.CheeseColdCuts] = Words("kaas vlees vis pasta-rijst-wereldkeuken"),
            [SupermarketSection.PastaRiceWorld] = Words("pasta-rijst-wereldkeuken soepen-conserven-sauzen"),
            [SupermarketSection.SoupsSaucesHerbsOil] = Words("soepen-conserven-sauzen kruiden-specerijen pasta-rijst-wereldkeuken groente-fruit overig"),
            [SupermarketSection.TinsJars] = Words("soepen-conserven-sauzen pasta-rijst-wereldkeuken groente-fruit"),
            [SupermarketSection.BreadBakery] = Words("brood-bakkerij"),
            [SupermarketSection.BreakfastSpreads] = Words("ontbijt"),
            [SupermarketSection.Frozen] = Words("diepvries"),
            [SupermarketSection.Baking] = Words("overig brood-bakkerij ontbijt groente-fruit"),
        };

    private readonly OfferIngredient[] _ingredients;
    private readonly (string[] Words, int[] Owners)[] _longestFirst;

    public OfferMatcher(IEnumerable<OfferIngredient> ingredients)
    {
        _ingredients = [.. ingredients];
        var names = new Dictionary<string, List<int>>(StringComparer.Ordinal);
        var shortNames = new Dictionary<string, List<int>>(StringComparer.Ordinal);
        var order = new List<string>();
        var seen = new HashSet<string>(StringComparer.Ordinal);
        for (var owner = 0; owner < _ingredients.Length; owner++)
        {
            foreach (var name in new[] { _ingredients[owner].NameNl, _ingredients[owner].PluralNl })
            {
                Add(names, order, seen, name, owner);
            }
        }

        for (var owner = 0; owner < _ingredients.Length; owner++)
        {
            foreach (var part in (_ingredients[owner].ShortNames ?? "").Split(IngredientName.ShortNamesSeparator, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
            {
                Add(shortNames, order, seen, part, owner);
            }
        }

        // A phrase that is a real name belongs to its ingredients; a short word only names an ingredient when no
        // real name has the same words.
        var phrases = new List<(string[] Words, int[] Owners)>();
        foreach (var phrase in order)
        {
            var owners = names.TryGetValue(phrase, out var real) ? real : shortNames[phrase];
            phrases.Add((PhraseWords(phrase), [.. owners]));
        }

        // The longest phrase first, so "rode ui" takes its words before "ui" can. The order stays stable within
        // one length, as the tested script's sort does.
        _longestFirst = [.. phrases.OrderByDescending(phrase => phrase.Words.Length)];
    }

    /// <summary>
    /// The ids of the ingredients the row can be: none, one, or two when two ingredients share the name and the
    /// category fits both. More than two owners is ambiguous and matches nothing.
    /// </summary>
    public IReadOnlyList<int> Match(OfferProductRow row)
    {
        var name = WordsOf(row.Name);
        if (name.Count == 0 || name.Any(OtherProduct.Contains))
        {
            return [];
        }

        var brand = WordsOf(row.Brand ?? "").ToHashSet(StringComparer.Ordinal);
        var used = new bool[name.Count];
        var hits = new List<(string[] Words, int[] Owners)>();
        foreach (var (phrase, owners) in _longestFirst)
        {
            for (var at = 0; at + phrase.Length <= name.Count; at++)
            {
                if (used[at] || !PhraseAt(name, used, at, phrase))
                {
                    continue;
                }

                Array.Fill(used, true, at, phrase.Length);
                hits.Add((phrase, owners));
            }
        }

        if (hits.Count != 1)
        {
            return [];
        }

        for (var index = 0; index < name.Count; index++)
        {
            if (!used[index] && !brand.Contains(name[index]) && !Neutral.Contains(name[index]) && !char.IsDigit(name[index][0]))
            {
                return [];
            }
        }

        var category = row.UnifiedCategory;
        var matches = hits[0].Owners
            .Where(owner => _ingredients[owner].Section is { } section
                && category is not null
                && Categories.TryGetValue(section, out var fitting)
                && fitting.Contains(category))
            .Select(owner => _ingredients[owner].Id)
            .Distinct()
            .ToArray();
        return matches.Length <= 2 ? matches : [];
    }

    private static bool PhraseAt(List<string> name, bool[] used, int at, string[] phrase)
    {
        for (var offset = 0; offset < phrase.Length; offset++)
        {
            if (used[at + offset] || name[at + offset] != phrase[offset])
            {
                return false;
            }
        }

        return true;
    }

    private static void Add(Dictionary<string, List<int>> phrases, List<string> order, HashSet<string> seen, string? name, int owner)
    {
        if (string.IsNullOrWhiteSpace(name))
        {
            return;
        }

        var words = WordsOf(name);
        if (words.Count == 0)
        {
            return;
        }

        var phrase = string.Join(' ', words);
        if (!phrases.TryGetValue(phrase, out var owners))
        {
            phrases[phrase] = owners = [];
        }

        if (!owners.Contains(owner))
        {
            owners.Add(owner);
        }

        if (seen.Add(phrase))
        {
            order.Add(phrase);
        }
    }

    private static string[] PhraseWords(string phrase) => phrase.Split(' ');

    private static List<string> WordsOf(string text) =>
        [.. IngredientMentions.Words(text).Select(word => word.Text)];

    private static HashSet<string> Words(string text) =>
        text.Split(' ', StringSplitOptions.RemoveEmptyEntries).ToHashSet(StringComparer.Ordinal);
}
