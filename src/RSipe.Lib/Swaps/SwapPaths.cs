namespace RSipe.Lib.Swaps;

/// <summary>The paths of the swaps API, for the server and the client.</summary>
public static class SwapPaths
{
    /// <summary>The catalogue's swaps: read for every member (GET), add for the admin (POST).</summary>
    public const string Swaps = "/api/v1/swaps";

    /// <summary>One swap: change (PUT) or remove (DELETE), for the admin.</summary>
    public static string Swap(int id) => $"{Swaps}/{id}";

    /// <summary>Moves a swap one place earlier (<paramref name="up"/>) or later among the swaps of its ingredient (POST), for the admin.</summary>
    public static string Move(int id, bool up) => $"{Swaps}/{id}/{(up ? "up" : "down")}";
}
