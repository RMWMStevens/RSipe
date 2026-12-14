namespace RSipe.Lib.Groups;

/// <summary>The paths of the groups API and the member names list, for the server and the client.</summary>
public static class GroupPaths
{
    public const string Groups = "/api/v1/groups";
    public const string Members = "/api/v1/members";

    /// <summary>The group the caller checks recipes against next to their own food rules.</summary>
    public const string Default = "/api/v1/groups/default";

    /// <summary>The groups the caller is invited to and has not accepted.</summary>
    public const string Invitations = "/api/v1/groups/invitations";

    public static string Group(int id) => $"{Groups}/{id}";

    /// <summary>The food rules of the other people of a group, as the checks of the caller see them.</summary>
    public static string PeopleFoodRules(int groupId) => $"{Group(groupId)}/people-food-rules";

    public static string Accept(int groupId) => $"{Mine(groupId)}/accept";

    public static string FoodRules(int groupId) => $"{Group(groupId)}/food-rules";

    public static string MembersOf(int groupId) => $"{Groups}/{groupId}/members";

    public static string Member(int groupId, int userId) => $"{MembersOf(groupId)}/{userId}";

    public static string Mine(int groupId) => $"{MembersOf(groupId)}/me";
}
