using System.Text.Json.Serialization;

namespace RSipe.App.Push;

/// <summary>What a push holds, for the service worker (service-worker.published.js) to show.</summary>
public sealed record PushMessage(string Title, string Body);

[JsonSourceGenerationOptions(PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase)]
[JsonSerializable(typeof(PushMessage))]
internal sealed partial class PushMessageJsonContext : JsonSerializerContext;
