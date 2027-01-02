using System.Text.Json.Nodes;

namespace RSipe.App.Tests.Support;

internal static class JsonNodes
{
    // Takes the property out wherever it stands, and returns how often it stood.
    public static int Remove(JsonNode? node, string property) => node switch
    {
        JsonObject item => (item.Remove(property) ? 1 : 0) + item.Sum(child => Remove(child.Value, property)),
        JsonArray list => list.Sum(child => Remove(child, property)),
        _ => 0,
    };
}
