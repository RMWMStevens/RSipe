using System.Text.Json.Serialization;

namespace RSipe.App.Push;

/// <summary>
/// What a push holds, for the service worker (service-worker.published.js) to show. A freezer reminder has only the title
/// and the body. An invitation notice also has a tag of its own and the <see cref="InviteNotice"/>. A photo import notice and a
/// join request notice have a tag of their own and the page a tap opens (<paramref name="Opens"/>).
/// </summary>
public sealed record PushMessage(string Title, string Body, string? Tag = null, InviteNotice? Invite = null, string? Opens = null);

/// <summary>
/// What the service worker needs to answer an invitation from the notification: the group, the words of the two buttons,
/// and the words of the outcome (the worker has no .resx files).
/// </summary>
public sealed record InviteNotice(int GroupId, string Accept, string Decline, string Accepted, string Declined, string Failed);

[JsonSourceGenerationOptions(PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase, DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull)]
[JsonSerializable(typeof(PushMessage))]
internal sealed partial class PushMessageJsonContext : JsonSerializerContext;
