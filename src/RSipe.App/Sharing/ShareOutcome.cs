namespace RSipe.App.Sharing;

/// <summary>How a share action ended. The endpoints turn it into a status code.</summary>
public enum ShareOutcome
{
    Ok,
    /// <summary>A new link was made.</summary>
    Created,
    /// <summary>No such recipe, someone else's draft, or the recipe has no link.</summary>
    NotFound,
    /// <summary>The recipe is the caller's own draft: only a published recipe is shared.</summary>
    Draft,
}
