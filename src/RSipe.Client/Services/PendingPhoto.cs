namespace RSipe.Client.Services;

/// <summary>A dish photo that waits on the device to be sent.</summary>
public sealed class PendingPhoto
{
    /// <summary>The name the photo's bytes are kept under.</summary>
    public required string Key { get; set; }

    /// <summary>The recipe's id on the server, or the negative id of one that is not there yet.</summary>
    public int RecipeId { get; set; }

    /// <summary>The member who picked it, or 0 with the login off.</summary>
    public int Member { get; set; }

    public int Width { get; set; }

    public int Height { get; set; }

    /// <summary>True when the server did not take the photo. It stays until the member picks another or removes it.</summary>
    public bool Refused { get; set; }
}
