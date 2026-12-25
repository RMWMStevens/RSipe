using RSipe.Lib.Accounts;
using RSipe.Lib.Ingredients;
using RSipe.Lib.Offers;
using RSipe.Lib.Recipes;
using RSipe.Lib.Week;

namespace RSipe.DAL.Entities;

/// <summary>
/// A member of RSipe: the author of recipes, and the account that signs in with a mailed code.
/// </summary>
public sealed class User
{
    public const int DisplayNameMax = SignInRules.NameMax;

    public int Id { get; set; }

    /// <summary>Empty for a member who left: the row stays, and the app shows "former member".</summary>
    public string DisplayName { get; set; } = "";

    /// <summary>
    /// The address the member signs in with, as <see cref="EmailAddress.Normalize"/> writes it. Empty
    /// for a member who left, and for a user of the Development sign-in.
    /// </summary>
    public string? Email { get; set; }

    public UserRole Role { get; set; }

    /// <summary>The language of mails the member did not ask for in the app.</summary>
    public MailLanguage MailLanguage { get; set; }

    /// <summary>Empty for a user from before the login existed.</summary>
    public DateTime? CreatedAt { get; set; }

    /// <summary>The last sign-in or session use, written at most once a day.</summary>
    public DateTime? LastActiveAt { get; set; }

    /// <summary>When the member left, on their own or through an admin.</summary>
    public DateTime? LeftAt { get; set; }

    /// <summary>The member's diet, Vegetarian or Vegan; empty for none. Changed only by the member, like their <see cref="FoodRule"/> rows; while <see cref="ShareFoodRules"/> is on, it counts, with the member's name, in the checks of the people in a group both accepted.</summary>
    public DietLevel? Diet { get; set; }

    /// <summary>The member's highest spice level, Not spicy to Medium; empty for no limit. Changed and shared like <see cref="Diet"/>.</summary>
    public RecipeSpice? SpiceMax { get; set; }

    /// <summary>
    /// Whether the member's food rules count in the checks of the people in their groups. On by default; the member's
    /// own checks always use their own rules.
    /// </summary>
    public bool ShareFoodRules { get; set; } = true;

    /// <summary>
    /// Whether "Cooked" keeps what the member ate (the recipe and the day, 12 months, for the week plan's tick, to
    /// suggest what they have not had in a while, for the "Last cooked" filter, so nothing is taken off At home twice,
    /// and for the Statistics page).
    /// On by default; off deletes the member's <see cref="CookedMeal"/> rows at once, and nobody can mark them.
    /// </summary>
    public bool RememberWhatIAte { get; set; } = true;

    /// <summary>
    /// The group whose food rules the member's checks count next to their own; empty for "only my rules". No foreign
    /// key: the code clears it when the member leaves that group or it is deleted, and a leftover id points to nothing,
    /// because ids are never reused and the checks also require the membership.
    /// </summary>
    public int? DefaultGroupId { get; set; }

    /// <summary>The days the member shops, for the trips of their own "Only me" week plan.</summary>
    public ShoppingDays ShoppingDays { get; set; }

    /// <summary>The supermarket chains the member wants the offers of; empty for none picked.</summary>
    public StoreChains StoreChains { get; set; }
}
