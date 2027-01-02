using System.Text.Json.Serialization;
using RSipe.Lib.Recipes;

namespace RSipe.Client.Services;

/// <summary>The author of a recipe that is not the member's own. <paramref name="Name"/> is empty for a former member.</summary>
public sealed record OtherAuthor(string? Name);

/// <summary>A recipe with work on this device that the server does not have yet.</summary>
public sealed class DeviceRecipe
{
    /// <summary>The id of a new recipe that is being typed and was never saved.</summary>
    public const int Typing = 0;

    /// <summary>
    /// The recipe's id on the server. A new recipe that waits to be sent has a negative id of this device, and
    /// <see cref="Typing"/> before its first save.
    /// </summary>
    public int Id { get; set; }

    /// <summary>Sent with the create, so a resent create makes no second recipe.</summary>
    public Guid CreateKey { get; set; } = Guid.NewGuid();

    /// <summary>The server's version that the next save is based on.</summary>
    public int Version { get; set; }

    public bool IsPublished { get; set; }

    /// <summary>The form of the last save. For a recipe that was never saved, the form as first typed.</summary>
    public required StoredForm Form { get; set; }

    /// <summary>The form with typing that no save took yet, or <see langword="null"/>.</summary>
    public StoredForm? Typed { get; set; }

    /// <summary>The save that waits to be sent.</summary>
    [JsonConverter(typeof(SharedJson.Save))]
    public RecipeSave? Queued { get; set; }

    /// <summary>A save that was sent and got no answer: it may have landed, so it goes first, as it was.</summary>
    [JsonConverter(typeof(SharedJson.Save))]
    public RecipeSave? Unanswered { get; set; }

    public DeviceProblem Problem { get; set; }

    public List<RuleError> Errors { get; set; } = [];

    public DateTime QueuedAt { get; set; }

    /// <summary>The import job the recipe was made from, until a save lands.</summary>
    public int? ImportJobId { get; set; }

    /// <summary>
    /// Whose recipe it is when not the member's own: the admin edits another member's published recipe. Its author can delete it
    /// while the admin's save waits, and it then stays theirs on this device.
    /// </summary>
    public OtherAuthor? Other { get; set; }

    /// <summary>True when the device sends it by itself.</summary>
    [JsonIgnore]
    public bool IsWaiting => Problem == DeviceProblem.None && (Queued is not null || Unanswered is not null);

    /// <summary>True when a save waits for the server, also a refused one. Typing that no save took does not count.</summary>
    [JsonIgnore]
    public bool IsUnsent => Queued is not null || Unanswered is not null;

    /// <summary>True when nothing is left that the server does not have.</summary>
    [JsonIgnore]
    public bool IsEmpty => Queued is null && Unanswered is null && Typed is null;
}
