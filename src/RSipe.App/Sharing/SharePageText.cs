using System.Globalization;
using RSipe.Lib.Globalization;
using RSipe.Lib.Recipes;

namespace RSipe.App.Sharing;

/// <summary>
/// The words of the shared recipe page in Dutch or English. The server has its own small list: the
/// app's words are in the client's resource files, which the server does not load. A key that the
/// app has too keeps the app's text; a test checks that, and that both languages have the same keys.
/// </summary>
public sealed class SharePageText
{
    private readonly IReadOnlyDictionary<string, string> _words;

    private SharePageText(string language, IReadOnlyDictionary<string, string> words)
    {
        Language = language;
        Culture = AppCultures.For(language);
        _words = words;
    }

    /// <summary>"nl" or "en": the language of the page and of <see cref="IngredientText"/>.</summary>
    public string Language { get; }

    private CultureInfo Culture { get; }

    public static IReadOnlyDictionary<string, string> EnglishWords { get; } = new Dictionary<string, string>(StringComparer.Ordinal)
    {
        ["IngredientsTitle"] = "Ingredients",
        ["StepsTitle"] = "Steps",
        ["Prep"] = "Prep",
        ["Cook"] = "Cook",
        ["TypeLabel"] = "Type",
        ["TypesLabel"] = "Types",
        ["ReadyIn"] = "Ready in",
        ["ServesPeople"] = "Serves",
        ["ServesPieces"] = "Makes",
        ["ServesTins"] = "Makes",
        ["By"] = "By {0}",
        ["AdaptedBy"] = "adapted by {0}",
        ["Minutes"] = "{0} min",
        ["OpensInNewTab"] = "(opens in a new tab)",
        ["TypeDinner"] = "Dinner",
        ["TypeLunch"] = "Lunch",
        ["TypeBreakfast"] = "Breakfast",
        ["TypeDessert"] = "Dessert",
        ["TypeBaking"] = "Baking",
        ["TypeSide"] = "Side",
        ["TypeSnack"] = "Snack",
        ["TypeBasics"] = "Basics",
        ["TypeDrink"] = "Drink",
        ["YieldPeople"] = "people",
        ["YieldPeopleOne"] = "person",
        ["YieldPieces"] = "pieces",
        ["YieldPiecesOne"] = "piece",
        ["YieldTins"] = "tins",
        ["YieldTinsOne"] = "tin",
        ["UnitGram"] = "g",
        ["UnitKilogram"] = "kg",
        ["UnitMillilitre"] = "ml",
        ["UnitLitre"] = "l",
        ["UnitTablespoon"] = "tbsp",
        ["UnitTeaspoon"] = "tsp",
        ["UnitPinch"] = "pinch",
        ["UnitPinches"] = "pinches",
        ["ShareFooter"] = "Shared from RSipe, a recipe app for family and friends.",
        ["ShareNoticeFooter"] = "RSipe, a recipe app for family and friends.",
        ["ShareGoneTitle"] = "This link no longer works",
        ["ShareGoneText"] = "The recipe is no longer shared through it. Ask the person who sent it for a new link.",
        ["ShareTooManyTitle"] = "Too many requests",
        ["ShareTooManyText"] = "Please try again in a while.",
    };

    public static IReadOnlyDictionary<string, string> DutchWords { get; } = new Dictionary<string, string>(StringComparer.Ordinal)
    {
        ["IngredientsTitle"] = "Ingrediënten",
        ["StepsTitle"] = "Stappen",
        ["Prep"] = "Voorbereiden",
        ["Cook"] = "Koken",
        ["TypeLabel"] = "Soort",
        ["TypesLabel"] = "Soorten",
        ["ReadyIn"] = "Klaar in",
        ["ServesPeople"] = "Voor",
        ["ServesPieces"] = "Voor",
        ["ServesTins"] = "Voor",
        ["By"] = "Door {0}",
        ["AdaptedBy"] = "aangepast door {0}",
        ["Minutes"] = "{0} min",
        ["OpensInNewTab"] = "(opent in een nieuw tabblad)",
        ["TypeDinner"] = "Diner",
        ["TypeLunch"] = "Lunch",
        ["TypeBreakfast"] = "Ontbijt",
        ["TypeDessert"] = "Dessert",
        ["TypeBaking"] = "Bakken",
        ["TypeSide"] = "Bijgerecht",
        ["TypeSnack"] = "Snack",
        ["TypeBasics"] = "Basis",
        ["TypeDrink"] = "Drankje",
        ["YieldPeople"] = "personen",
        ["YieldPeopleOne"] = "persoon",
        ["YieldPieces"] = "stuks",
        ["YieldPiecesOne"] = "stuk",
        ["YieldTins"] = "vormen",
        ["YieldTinsOne"] = "vorm",
        ["UnitGram"] = "g",
        ["UnitKilogram"] = "kg",
        ["UnitMillilitre"] = "ml",
        ["UnitLitre"] = "l",
        ["UnitTablespoon"] = "el",
        ["UnitTeaspoon"] = "tl",
        ["UnitPinch"] = "snufje",
        ["UnitPinches"] = "snufjes",
        ["ShareFooter"] = "Gedeeld vanuit RSipe, een receptenapp voor familie en vrienden.",
        ["ShareNoticeFooter"] = "RSipe, een receptenapp voor familie en vrienden.",
        ["ShareGoneTitle"] = "Deze link werkt niet meer",
        ["ShareGoneText"] = "Het recept wordt niet meer via deze link gedeeld. Vraag de afzender om een nieuwe link.",
        ["ShareTooManyTitle"] = "Te veel verzoeken",
        ["ShareTooManyText"] = "Probeer het over een tijdje opnieuw.",
    };

    // After the word lists: static members start in the order they are written.
    public static SharePageText English { get; } = new("en", EnglishWords);

    public static SharePageText Dutch { get; } = new("nl", DutchWords);

    public string this[string key] => _words[key];

    public string this[string key, object argument] => string.Format(Culture, _words[key], argument);

    private string Type(RecipeTypes type) => this[$"Type{type}"];

    /// <summary>"Dinner, Lunch", most common type first.</summary>
    public string Types(RecipeTypes types) => string.Join(", ", RecipeTypeOrder.Split(types).Select(Type));

    public string Minutes(int minutes) => this["Minutes", minutes];

    /// <summary>"4 people", "1 tin", "24 pieces".</summary>
    public string Yield(int amount, YieldUnit unit) =>
        $"{amount.ToString(Culture)} {this[$"Yield{unit}{(amount == 1 ? "One" : "")}"]}";

    /// <summary>The amount and unit of a line, such as "4½ tbsp", or empty for a line without an amount.</summary>
    public string Amount(decimal? amount, Unit unit)
    {
        if (amount is not { } value)
            return "";

        var number = AmountText.Format(value, unit, Culture);
        var after = unit switch
        {
            Unit.None or Unit.Piece => "",
            Unit.Pinch => this[value == 1 ? "UnitPinch" : "UnitPinches"],
            _ => this[$"Unit{unit}"],
        };
        return after.Length == 0 ? number : $"{number} {after}";
    }
}
