namespace RSipe.Lib.Cooking;

/// <summary>Where a swipe on a cooking screen goes.</summary>
public enum CookingMove
{
    /// <summary>Not a swipe: a tap, a scroll or a short move.</summary>
    None,

    /// <summary>To the previous screen: a swipe to the right.</summary>
    Previous,

    /// <summary>To the next screen: a swipe to the left.</summary>
    Next,
}

/// <summary>
/// Tells a swipe from a tap or a scroll. A swipe is a mostly sideways move of at least
/// <see cref="MinDistance"/>: a vertical scroll of a long step must never turn the page.
/// </summary>
public static class CookingSwipe
{
    /// <summary>The shortest sideways move that counts, in CSS pixels: well over a finger's wobble.</summary>
    public const double MinDistance = 60;

    /// <summary>The sideways move must be this many times the vertical move.</summary>
    public const double MinRatio = 2;

    /// <summary>Returns the move for a finger that went <paramref name="dx"/> sideways and <paramref name="dy"/> down.</summary>
    public static CookingMove Of(double dx, double dy)
    {
        var sideways = Math.Abs(dx);
        if (sideways < MinDistance || sideways < MinRatio * Math.Abs(dy))
            return CookingMove.None;

        return dx < 0 ? CookingMove.Next : CookingMove.Previous;
    }
}
