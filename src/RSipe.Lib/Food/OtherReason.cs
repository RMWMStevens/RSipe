namespace RSipe.Lib.Food;

/// <summary>What kind of rule makes someone else's food rules avoid an ingredient.</summary>
public enum OtherReasonKind
{
    /// <summary>The ingredient is in a person's avoid list.</summary>
    Rule,

    /// <summary>The ingredient has an allergen a person avoids.</summary>
    Allergen,

    /// <summary>The ingredient breaks a person's diet.</summary>
    Diet,

    /// <summary>An extra rule of the group itself.</summary>
    GroupRule,

    /// <summary>A rule of guests that comes from the list's filters.</summary>
    Filters,

    /// <summary>A rule of the guests of a week plan meal.</summary>
    MealGuests,
}

/// <summary>
/// One reason a line is avoided by the others eating and not by the member's own rules, with the people it comes from.
/// </summary>
/// <param name="Kind">What kind of rule it is.</param>
/// <param name="Allergen">The one allergen, for <see cref="OtherReasonKind.Allergen"/>; else <see cref="Ingredients.Allergens.None"/>.</param>
/// <param name="Who">The display names of the people, or the name of the group for <see cref="OtherReasonKind.GroupRule"/>.</param>
public sealed record OtherReason(OtherReasonKind Kind, Ingredients.Allergens Allergen, IReadOnlyList<string> Who);
