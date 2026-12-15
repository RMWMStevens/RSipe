namespace RSipe.DAL.Entities;

/// <summary>
/// The cooking time of a product box, shared by every member: one row per barcode (the stored form, see <c>Barcode</c>).
/// Any member sets or changes it; the newest write is kept. The row holds no member, so no personal data crosses groups. It
/// holds no data of Open Food Facts either: only the barcode, the minutes, and the name a member typed for a box Open Food Facts
/// does not know.
/// </summary>
public sealed class ProductTime
{
    /// <summary>The longest stored barcode: an EAN-13.</summary>
    public const int BarcodeMax = 13;

    public int Id { get; set; }

    public string Barcode { get; set; } = "";

    public int CookingMinutes { get; set; }

    /// <summary>The name a member typed with the time, or <see langword="null"/>.</summary>
    public string? Name { get; set; }

    public DateTime UpdatedAt { get; set; }
}
