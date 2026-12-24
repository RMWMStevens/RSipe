namespace RSipe.Lib.AtHome;

/// <summary>The paths of the At home API, for the server and the client.</summary>
public static class AtHomePaths
{
    public const string List = "/api/v1/at-home";

    public const string Items = "/api/v1/at-home/items";

    public static string Item(int id) => $"{Items}/{id}";

    public static string Step(int id) => $"{Items}/{id}/step";

    /// <summary>The path with the group it is for; no group means the caller's own list, or the default group's where the server resolves one.</summary>
    public static string Of(string path, int? groupId) => groupId is { } group ? $"{path}?groupId={group}" : path;
}
