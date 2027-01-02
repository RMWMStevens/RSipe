using Microsoft.Extensions.Localization;
using RSipe.Client.Resources;
using RSipe.Lib.Recipes;

namespace RSipe.Client.Components;

/// <summary>The labels, icons, addresses and connection rules of the recipe actions, in one place for menus and the wide column.</summary>
public static class RecipeActionRowFactory
{
    public static IReadOnlyList<RecipeActionRow> Add(
        IStringLocalizer<Strings> text,
        IStringLocalizer<WeekStrings> weekWords,
        IStringLocalizer<NoteStrings> noteWords,
        bool shoppingOnly,
        bool showNote,
        bool canAdd,
        bool added,
        int id,
        string? from,
        bool wide,
        Func<Task> onShopping,
        Func<Task> onWeek,
        Func<Task> onNote,
        Func<Task> onAdded,
        Func<Task> onCopy)
    {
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

    public static RecipeActionRow Edit(IStringLocalizer<Strings> text, int id) =>
        new("edit", text["EditButton"], "edit", RecipeActionGroup.Secondary, Href: $"recipes/{id}/edit");

    public static IReadOnlyList<RecipeActionRow> More(
        IStringLocalizer<Strings> text,
        bool showShare,
        bool showPin,
        bool pinned,
        string? historyAddress,
        string? translationLanguage,
        int id,
        string query,
        bool showDelete,
        Func<Task> onShare,
        Func<Task> onPrint,
        Func<Task> onPin,
        Func<Task> onDelete)
    {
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
