using RSipe.Lib.Recipes;

namespace RSipe.Lib.Offers;

/// <summary>A chain as the offers page shows it: its key, its name, whether the server has a logo file for it, and its flag, for the toggle.</summary>
public sealed record OfferChainInfo(string Key, string Name, bool HasLogo, StoreChains Flag);

/// <summary>The offers of one recipe on the page: how many ingredients are on offer and the euros off together.</summary>
public sealed record RecipeOfferSum(int RecipeId, int Count, decimal EurosOff);

/// <summary>
/// The offers page: the member's pick, every chain to pick from, the start screen's recipes with a main ingredient
/// on offer (most euros off first) and their sums. <see cref="Fresh"/> is false when none of the picked chains has
/// offers younger than 24 hours: the page then says the offers cannot be shown now.
/// </summary>
public sealed record OffersPageResponse(
    StoreChains Picked,
    OfferChainInfo[] Chains,
    RecipeSummary[] Recipes,
    RecipeOfferSum[] Sums,
    bool Fresh);

/// <summary>The member's pick of chains, as the store endpoint reads and writes it.</summary>
public sealed record StorePick(StoreChains Picked);

/// <summary>One ingredient's offer, in a recipe opened from the offers page or on a line of the shopping list.</summary>
/// <param name="IngredientId">The ingredient; the app names it as the recipe's ingredients list does.</param>
/// <param name="LoyaltyProgram">The programme the price needs, such as "Lidl Plus"; null when no card is needed.</param>
/// <param name="MultiBuyQuantity">The bundle the offer names, with <see cref="MultiBuyPrice"/> what it costs.</param>
/// <param name="LastDay">The last day the offer runs, or null when it has no end date.</param>
public sealed record RecipeOfferLine(
    int IngredientId,
    string ChainName,
    string ProductName,
    decimal Price,
    decimal NormalPrice,
    string? LoyaltyProgram,
    int? MultiBuyQuantity,
    decimal? MultiBuyPrice,
    DateOnly? LastDay);

/// <summary>
/// The offer block of a recipe opened from the offers page, or the offers of the shopping list's lines
/// (<see cref="OffersListRequest"/>). <see cref="Fresh"/> is as on the page.
/// </summary>
public sealed record RecipeOffersResponse(RecipeOfferLine[] Lines, bool Fresh);

/// <summary>
/// The week plan's offer line: the first day one of the plan's offers ends (<see cref="EndsOn"/>). <see cref="EndsOn"/>
/// is null when no planned recipe has a main ingredient on offer, or when none of the matching offers names an end
/// date: the line then stays away, as all its texts name the day. An end date always comes from fresh data, because
/// a chain fetched 24 hours ago or more is left out.
/// </summary>
public sealed record WeekOfferLineResponse(DateOnly? EndsOn);
