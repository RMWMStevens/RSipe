namespace RSipe.Client.Services;

/// <summary>What <see cref="DeviceRecipeStore"/> keeps.</summary>
public sealed class DeviceRecipes
{
    /// <summary>The member whose unsent recipes are set aside, or <see langword="null"/> in the list in use.</summary>
    public int? Owner { get; set; }

    /// <summary>The last negative id handed out. An id is never used twice: a shopping list or a timer may still name it.</summary>
    public int LastId { get; set; }

    /// <summary>The server's id of each new recipe that was sent, by the negative id it had.</summary>
    public Dictionary<int, int> Sent { get; set; } = [];

    public List<DeviceRecipe> Items { get; set; } = [];
}
