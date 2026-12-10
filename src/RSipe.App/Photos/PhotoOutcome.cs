using RSipe.Lib.Photos;

namespace RSipe.App.Photos;

/// <summary>How a photo action ended. The endpoints turn it into a status code.</summary>
public enum PhotoOutcome
{
    Ok,
    /// <summary>No such recipe, someone else's draft, or no such photo.</summary>
    NotFound,
    /// <summary>The caller is not the author.</summary>
    NotAuthor,
    /// <summary>The upload breaks a rule; the result says which.</summary>
    Invalid,
    /// <summary>The member is over the upload limit; the result says how long to wait.</summary>
    TooMany,
}

/// <summary>What a photo action returns: the outcome, the photo it stored, the rule an upload broke, or the time to wait.</summary>
public sealed record PhotoResult(PhotoOutcome Outcome, PhotoInfo? Photo = null, PhotoRule? Rule = null, TimeSpan Wait = default)
{
    public static PhotoResult Of(PhotoOutcome outcome) => new(outcome);
}
