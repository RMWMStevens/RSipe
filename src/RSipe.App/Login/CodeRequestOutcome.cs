namespace RSipe.App.Login;

/// <summary>How a request for a code ended: accepted with a request id, or how long to wait (429).</summary>
public sealed record CodeRequestOutcome(TimeSpan? RetryAfter, string? RequestId = null)
{
    public static CodeRequestOutcome Accepted(string requestId) => new(null, requestId);
}
