using RSipe.DAL.Entities;

namespace RSipe.App.Sharing;

/// <summary>What a share action returns: the outcome, and the link when there is one.</summary>
public sealed record ShareResult(ShareOutcome Outcome, ShareLink? Link)
{
    public static ShareResult Of(ShareOutcome outcome) => new(outcome, null);
}
