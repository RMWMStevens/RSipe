using RSipe.Lib.Recipes;

namespace RSipe.DAL.Entities;

/// <summary>
/// A variation that a member other than the recipe's author added (table <c>ContributedVariations</c>). It lives
/// beside <see cref="Variation"/>, not in it: the author's save re-creates the author's variations and
/// would delete it. Its changes and steps point at the recipe's lines and steps by position, and keep a copy of what
/// stood there, so a save of the author can find the same line or step at another position
/// (<c>ContributedFit</c>).
/// </summary>
public sealed class Contribution
{
    public int Id { get; set; }

    public int RecipeId { get; set; }

    public int CreatorId { get; set; }

    public User Creator { get; set; } = null!;

    public DateTime CreatedAt { get; set; }

    public DateTime UpdatedAt { get; set; }

    public string Name { get; set; } = "";

    /// <summary>What the variation is for; a number in the database, so a code keeps its number.</summary>
    public VariationCode Code { get; set; }

    /// <summary>
    /// Set when the author's save left a line or step it points at gone or different, left an ingredient unnamed, or made the recipe's steps plus the steps it adds pass <c>RecipeRules.StepsMax</c>.
    /// Only a save of the variation clears it, also once the recipe fits it again.
    /// </summary>
    public DateTime? NeedsUpdateSince { get; set; }

    /// <summary>
    /// The language its maker wrote it in: <c>nl</c> or <c>en</c>. A new variation starts with its recipe's language.
    /// It names the language of a new ingredient's name and the language it is translated from. Empty for one made before the field existed.
    /// </summary>
    public string? Language { get; set; }

    /// <summary>The <see cref="UpdatedAt"/> the translation sweep last finished.</summary>
    public DateTime? TranslatedFor { get; set; }

    /// <summary>When the sweep last failed to translate it: it waits an hour before the next try, and a save clears it. UTC.</summary>
    public DateTime? TranslationTriedAt { get; set; }

    public List<ContributionChange> Changes { get; set; } = [];

    public List<ContributionStep> Steps { get; set; } = [];
}
