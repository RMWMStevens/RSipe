namespace RSipe.Client.Components;

/// <summary>The place of an action in the wide column. Phone menus ignore it and keep their own order.</summary>
public enum RecipeActionGroup
{
    Primary,
    Secondary,
    Danger,
}

/// <summary>One recipe action, shared by the phone menus and the wide action column.</summary>
public sealed record RecipeActionRow(
    string Key,
    string Label,
    string Icon,
    RecipeActionGroup Group,
    Func<Task>? Run = null,
    string? Href = null,
    bool NeedsConnection = false,
    bool Dialog = false);
