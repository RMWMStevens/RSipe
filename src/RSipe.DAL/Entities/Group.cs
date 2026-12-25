using RSipe.Lib.Groups;
using RSipe.Lib.Ingredients;
using RSipe.Lib.Recipes;
using RSipe.Lib.Week;

namespace RSipe.DAL.Entities;

/// <summary>
/// A named set of members who cook together. For the lists it only narrows them (see docs/features/groups.md): every
/// member still sees every published recipe. The database deletes a group's <see cref="GroupMember"/> rows with it.
/// The code deletes a group when its last member goes: no group stays without people.
/// </summary>
public sealed class Group
{
    public const int NameMax = GroupRules.NameMax;

    public int Id { get; set; }

    /// <summary>1 to <see cref="NameMax"/> characters, trimmed. Not unique.</summary>
    public string Name { get; set; } = "";

    public DateTime CreatedAt { get; set; }

    /// <summary>
    /// The extra diet of the group, Vegetarian or Vegan; empty for none. With its <see cref="GroupFoodRule"/> rows it
    /// covers people the group cooks for who don't use the app.
    /// </summary>
    public DietLevel? Diet { get; set; }

    /// <summary>The extra spice limit of the group, Not spicy to Medium; empty for none. It covers people like <see cref="Diet"/> does.</summary>
    public RecipeSpice? SpiceMax { get; set; }

    /// <summary>The days the group shops, for the trips of its week plan. Every accepted member may change them.</summary>
    public ShoppingDays ShoppingDays { get; set; }
}
