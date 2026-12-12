namespace RSipe.Lib.Accounts;

/// <summary>
/// The body of the 202 answer to a code request. <see cref="Id"/> is random for every request, also
/// for an address that is no member, and the app asks with it whether the code mail failed.
/// </summary>
public sealed record CodeAccepted(string Id);
