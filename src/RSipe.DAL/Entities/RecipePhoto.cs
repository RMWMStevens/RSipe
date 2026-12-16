using RSipe.Lib.Photos;

namespace RSipe.DAL.Entities;

/// <summary>
/// The photo of a recipe: one row per recipe and kind. The two JPEG files (large and small) are on
/// the server's disk under <see cref="FileName"/>; the row is written after the files. A new photo
/// gets a new name, so a browser that kept the old one never shows a stale picture. The database
/// deletes the row with its recipe.
/// </summary>
public sealed class RecipePhoto
{
    public int Id { get; set; }

    public int RecipeId { get; set; }

    public PhotoKind Kind { get; set; }

    /// <summary>The random name of the files: 128 random bits as base64url, <see cref="PhotoLimits.NameLength"/> characters.</summary>
    public string FileName { get; set; } = "";

    public int Width { get; set; }

    public int Height { get; set; }

    public int Bytes { get; set; }

    public int SmallWidth { get; set; }

    public int SmallHeight { get; set; }

    public int SmallBytes { get; set; }

    public DateTime CreatedAt { get; set; }

    /// <summary>True for a box photo the server took from Open Food Facts: its pages credit the Open Food Facts contributors.</summary>
    public bool FromOpenFoodFacts { get; set; }
}
