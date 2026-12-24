using RSipe.Lib.Recipes;

namespace RSipe.DAL.Entities;

/// <summary>
/// A recipe. It is a draft, seen only by its author, until <see cref="PublishedAt"/> is set; then
/// every member sees it.
/// </summary>
public sealed class Recipe
{
    public int Id { get; set; }

    public string Name { get; set; } = "";

    /// <summary><see cref="Name"/> as <c>TextNormalizer</c> writes it, for search.</summary>
    public string NameNormalized { get; set; } = "";

    public string? Description { get; set; }

    public RecipeTypes Types { get; set; }

    public RecipeSeasons Seasons { get; set; }

    /// <summary>The author's pick of how much work the recipe is; <see cref="RecipeStyle.None"/> means not picked.</summary>
    public RecipeStyle Style { get; set; }

    /// <summary>The author's pick of how spicy the recipe is; <see cref="RecipeSpice.None"/> means not picked.</summary>
    public RecipeSpice Spice { get; set; }

    public int YieldAmount { get; set; }

    public YieldUnit YieldUnit { get; set; }

    public int? ReadyInMinutes { get; set; }

    public StepLayout StepLayout { get; set; }

    public SourceKind SourceKind { get; set; }

    /// <summary>The website's name, or the product's name.</summary>
    public string? SourceName { get; set; }

    public string? SourceBrand { get; set; }

    public string? SourceLink { get; set; }

    /// <summary>The barcode of the box of a product recipe, in the stored form (<c>Barcode</c>); <see langword="null"/> for any other source. A barcode can belong to several recipes.</summary>
    public string? SourceBarcode { get; set; }

    public int AuthorId { get; set; }

    public User Author { get; set; } = null!;

    /// <summary>The key the device made for the create of this recipe, so a resent create is found. Empty without one.</summary>
    public Guid? CreateKey { get; set; }

    public DateTime CreatedAt { get; set; }

    public DateTime UpdatedAt { get; set; }

    /// <summary>
    /// When the author last changed what the recipe says. A publish and a save without a change move <see cref="UpdatedAt"/>
    /// and leave this alone. Empty for a recipe not saved since the history existed: <see cref="UpdatedAt"/> then counts. UTC.
    /// </summary>
    public DateTime? ContentChangedAt { get; set; }

    /// <summary>Empty while the recipe is a draft.</summary>
    public DateTime? PublishedAt { get; set; }

    /// <summary>Goes up by one on every change, so a save from an older version is refused.</summary>
    public int Version { get; set; }

    /// <summary>
    /// Goes up by one when a photo or a contributed variation of the recipe changes, or a member saves a translation correction: changes that leave <see cref="Version"/> alone,
    /// so the editor's next save is not stale. A device compares it with its offline copy's, to tell the copy is old. Not a
    /// concurrency token.
    /// </summary>
    public int ContentStamp { get; set; }

    /// <summary>
    /// The views of days that left the 12-month window, folded in by the view sweep: a count with no member and no day.
    /// Not shown anywhere, and not part of <see cref="Version"/> or <see cref="ContentStamp"/>. See docs/features/pins-and-views.md.
    /// </summary>
    public int OlderViews { get; set; }

    /// <summary>
    /// The number of ratings and the sum of their Would make again stars, over all members, for the list: counting the
    /// ratings on each list read made it slower. Whatever writes or deletes ratings counts them again in the same
    /// transaction. Not part of <see cref="Version"/> or <see cref="ContentStamp"/>.
    /// </summary>
    public int RatingCount { get; set; }

    /// <inheritdoc cref="RatingCount"/>
    public int RatingSum { get; set; }

    /// <summary>
    /// The language the author wrote the recipe in: <c>nl</c> or <c>en</c> (<see cref="RecipeLanguages"/>). It names the
    /// language of a new ingredient's name and the language the recipe is translated from. Empty for a recipe saved before the
    /// field existed, until its next save.
    /// </summary>
    public string? Language { get; set; }

    /// <summary>The <see cref="Version"/> the translation sweep last finished; the sweep picks up a published recipe when it differs.</summary>
    public int? TranslatedVersion { get; set; }

    /// <summary>When the sweep last failed to translate the recipe: it waits an hour before the next try, and a save clears it. UTC.</summary>
    public DateTime? TranslationTriedAt { get; set; }

    public List<RecipeIngredient> Ingredients { get; set; } = [];

    public List<Step> Steps { get; set; } = [];

    public List<Variation> Variations { get; set; } = [];

    /// <summary>The variations of other members; the author's save does not touch them.</summary>
    public List<Contribution> Contributions { get; set; } = [];

    /// <summary>The dish photo and the box photo: at most one of each.</summary>
    public List<RecipePhoto> Photos { get; set; } = [];

    /// <summary>For a copy, the recipe it was made from as it is now. Not a column: the server reads it with the recipe from <see cref="RecipeOrigin"/>.</summary>
    public RecipeBasedOn? BasedOn { get; set; }
}
