using Microsoft.Extensions.Localization;
using RSipe.Client.Resources;
using RSipe.Client.Services;
using RSipe.Lib.Recipes;

namespace RSipe.Client.Components;

/// <summary>The labels, icons, addresses and connection rules of the recipe actions, in one place for menus and the wide column.</summary>
public static class RecipeActionRowFactory
{
    public static bool ShowsAdd(RecipeDetails recipe, bool gone) =>
        (!recipe.IsDraft && !gone) || recipe.Id < 0;

    public static bool ShowsEdit(RecipeDetails recipe, bool admin) =>
        recipe.IsMine || admin;

    public static IReadOnlyList<RecipeActionRow> Add(
        IStringLocalizer<Strings> text,
        IStringLocalizer<WeekStrings> weekWords,
        IStringLocalizer<NoteStrings> noteWords,
        RecipeDetails recipe,
        bool gone,
        bool showNote,
        bool added,
        string? from,
        bool wide,
        Func<Task> onShopping,
        Func<Task> onWeek,
        Func<Task> onNote,
        Func<Task> onAdded,
        Func<Task> onCopy)
    {
        if (!ShowsAdd(recipe, gone))
            return [];

        var shoppingOnly = recipe.Id < 0;
        var canAdd = !recipe.IsMine;
        var id = recipe.Id;
        List<RecipeActionRow> rows =
        [
            new("shopping", text["ShoppingAdd"], "shopping", RecipeActionGroup.Primary, onShopping),
        ];

        if (shoppingOnly)
            return rows;

        rows.Add(new("week", weekWords["Add"], "week", RecipeActionGroup.Primary, onWeek, NeedsConnection: true));

        // The phone menu has Note before the other member's rows; the wide column puts those rows first.
        if (!wide && showNote)
        {
            rows.Add(Note(noteWords, onNote));
        }

        if (canAdd)
        {
            rows.Add(new("added", text[added ? "RemoveFromMyRecipes" : "AddToMyRecipes"], added ? "bookmark-filled" : "bookmark", RecipeActionGroup.Primary, onAdded, NeedsConnection: true));
            rows.Add(new("variation", text["VariationAdd"], "plus", RecipeActionGroup.Primary,
                Href: $"recipes/{id}/variations/new{RecipeText.WithFrom("", from)}"));
            rows.Add(new("copy", text["MakeOwnVersion"], "copy", RecipeActionGroup.Primary, onCopy));
        }

        if (wide && showNote)
        {
            rows.Add(Note(noteWords, onNote));
        }

        return rows;
    }

    public static RecipeActionRow? Edit(IStringLocalizer<Strings> text, RecipeDetails recipe, bool admin) =>
        ShowsEdit(recipe, admin)
            ? new("edit", text["EditButton"], "edit", RecipeActionGroup.Secondary, Href: $"recipes/{recipe.Id}/edit")
            : null;

    public static IReadOnlyList<RecipeActionRow> More(
        IStringLocalizer<Strings> text,
        RecipeDetails recipe,
        bool gone,
        bool admin,
        HistoryChoice history,
        DeviceRecipe? kept,
        bool pinned,
        string? translationLanguage,
        string query,
        bool showDelete,
        Func<Task> onShare,
        Func<Task> onPrint,
        Func<Task> onPin,
        Func<Task> onDelete)
    {
        var showShare = !recipe.IsDraft && !gone;
        var showPin = recipe.Id > 0 && !gone;
        var historyAddress = history.Offers(recipe, kept, admin) ? $"recipes/{recipe.Id}/history" : null;
        var id = recipe.Id;
        List<RecipeActionRow> rows = [];
        if (showShare)
        {
            rows.Add(new("share", text["ShareButton"], "share", RecipeActionGroup.Secondary, onShare, NeedsConnection: true, Dialog: true));
        }

        rows.Add(new("print", text["Print"], "print", RecipeActionGroup.Secondary, onPrint));

        if (showPin)
        {
            rows.Add(new("pin", text[pinned ? "Unpin" : "Pin"], pinned ? "pin-filled" : "pin", RecipeActionGroup.Secondary, onPin, NeedsConnection: true));
        }

        if (historyAddress is not null)
        {
            rows.Add(new("history", text["History"], "history", RecipeActionGroup.Secondary,
                Href: historyAddress, NeedsConnection: true));
        }

        if (translationLanguage is not null)
        {
            rows.Add(new("translation", text["TranslationTitle"], "translation", RecipeActionGroup.Secondary,
                Href: $"recipes/{id}/translation/{translationLanguage}{query}", NeedsConnection: true));
        }

        if (showDelete)
        {
            rows.Add(new("delete", text["DeleteRecipe"], "delete", RecipeActionGroup.Danger, onDelete, NeedsConnection: true, Dialog: true));
        }

        return rows;
    }

    private static RecipeActionRow Note(IStringLocalizer<NoteStrings> words, Func<Task> onNote) =>
        new("note", words["Add"], "note", RecipeActionGroup.Primary, onNote, NeedsConnection: true);
}
