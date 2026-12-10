using RSipe.Lib.Photos;

namespace RSipe.App.Photos;

/// <summary>What a photo action returns: the outcome, the photo it stored, the rule an upload broke, or the time to wait.</summary>
public sealed record PhotoResult(PhotoOutcome Outcome, PhotoInfo? Photo = null, PhotoRule? Rule = null, TimeSpan Wait = default)
{
    public static PhotoResult Of(PhotoOutcome outcome) => new(outcome);
}
