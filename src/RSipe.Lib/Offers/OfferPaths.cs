namespace RSipe.Lib.Offers;

/// <summary>The paths of the offers API, for the server and the client.</summary>
public static class OfferPaths
{
    public const string Base = "/api/v1/offers";

    /// <summary>The member's pick of chains: read with GET, saved with PUT.</summary>
    public const string Stores = Base + "/stores";

    public static string Logo(string key) => $"{Base}/logos/{key}";

    /// <summary>The offers of the lines of a shopping list, asked with POST.</summary>
    public const string List = Base + "/list";

    /// <summary>The route of a recipe's offers, with the id as a route value.</summary>
    public const string RecipeOffersRoute = "/api/v1/recipes/{id:int}/offers";

    public static string RecipeOffers(int id) => $"/api/v1/recipes/{id}/offers";

    /// <summary>The week plan's offer line. No <c>groupId</c> is the caller's "Only me" plan.</summary>
    public const string WeekLine = Base + "/week";

    public static string WeekLineOf(int? groupId) => groupId is { } id ? $"{WeekLine}?groupId={id}" : WeekLine;
}
