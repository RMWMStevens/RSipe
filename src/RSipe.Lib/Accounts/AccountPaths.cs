namespace RSipe.Lib.Accounts;

/// <summary>The paths of the login, account and people API, for the server and the client.</summary>
public static class AccountPaths
{
    public const string Code = "/api/v1/auth/code";
    public const string Verify = "/api/v1/auth/verify";
    public const string SignOut = "/api/v1/auth/sign-out";
    public const string SignOutEverywhere = "/api/v1/auth/sign-out-everywhere";
    public const string Me = "/api/v1/me";
    public const string People = "/api/v1/people";
    public const string Invites = "/api/v1/people/invites";

    /// <summary>The route of the question whether the mail of a code request failed.</summary>
    public const string CodeStatusRoute = Code + "/{id}";

    public static string CodeStatus(string id) => $"{Code}/{id}";

    public static string Invite(int id) => $"{Invites}/{id}";

    public static string SendInvite(int id) => $"{Invites}/{id}/send";

    public static string Member(int id) => $"{People}/members/{id}";

    /// <summary>Open to anyone: a request to join.</summary>
    public const string JoinRequests = "/api/v1/join-requests";

    public static string JoinRequest(int id) => $"{People}/requests/{id}";

    public static string ApproveJoinRequest(int id) => $"{People}/requests/{id}/approve";
}
