namespace RSipe.Lib.Groups;

/// <summary>The paths of the groups API and the member names list, for the server and the client.</summary>
public static class GroupPaths
{
    public const string Groups = "/api/v1/groups";
    public const string Members = "/api/v1/members";

    public static string Group(int id) => $"{Groups}/{id}";

    public static string Member(int groupId, int userId) => $"{Groups}/{groupId}/members/{userId}";

    public static string Mine(int groupId) => $"{Groups}/{groupId}/members/me";
}
