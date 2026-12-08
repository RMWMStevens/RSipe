namespace RSipe.App.Login;

/// <summary>How a request for a code ended: accepted, or how long to wait (429).</summary>
public sealed record CodeRequestOutcome(TimeSpan? RetryAfter)
{
    public static readonly CodeRequestOutcome Accepted = new((TimeSpan?)null);
}
