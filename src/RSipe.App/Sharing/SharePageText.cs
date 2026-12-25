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
        ["ShareBasedOn"] = "Based on {0}",
        ["SharePhotoCreditOpenFoodFacts"] = "Photo: Open Food Facts contributors",
        ["SharePhotoLicenseLink"] = "https://creativecommons.org/licenses/by-sa/3.0/deed.en",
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
        ["SeasonLabel"] = "Season",
        ["SeasonsLabel"] = "Seasons",
        ["SeasonSpring"] = "Spring",
        ["SeasonSummer"] = "Summer",
        ["SeasonAutumn"] = "Autumn",
        ["SeasonWinter"] = "Winter",
        ["SeasonEaster"] = "Easter",
        ["SeasonSinterklaas"] = "Sinterklaas",
        ["SeasonChristmas"] = "Christmas",
        ["SeasonNewYearsEve"] = "New Year's Eve",
        ["StyleLabel"] = "Style",
        ["StyleEasy"] = "Easy",
        ["StyleFancy"] = "Fancy",
        ["SpiceLabel"] = "Spice",
        ["SpiceNotSpicy"] = "Not spicy",
        ["SpiceMild"] = "Mild",
        ["SpiceMedium"] = "Medium",
        ["SpiceHot"] = "Hot",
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
        ["ShareLabelsTitle"] = "Diet and allergens",
        ["ShareLabelsNoAllergens"] = "No allergens listed",
        ["ShareLabelsUnknown"] = "Not known yet: {0}",
        ["ShareNutritionPerPeople"] = "Nutrition per person",
        ["ShareNutritionPerPieces"] = "Nutrition per piece",
        ["ShareNutritionPerTins"] = "Nutrition per tin",
        ["ShareNutritionAbout"] = "about {0}",
        ["ShareNutritionProtein"] = "Protein",
        ["ShareNutritionCarbohydrate"] = "Carbohydrate",
        ["ShareNutritionFat"] = "Fat",
        ["ShareNutritionNotCounted"] = "Not counted: {0}",
        ["ShareNutritionNote"] = "Rough values from ingredient tables, not advice.",
        ["ShareNutritionSource"] = "Source: Dutch Food Composition Database, NEVO-online version 2025/9.0, National Institute for Public Health and the Environment (RIVM). License:",
        ["ShareNutritionLicenseLink"] = "https://creativecommons.org/licenses/by/4.0/deed.en",
        ["ShareNutritionAdapted"] = "Adapted: a selection of the values. Some weights are from Voedingseenheden en matenbestand, Portie-online versie 2026/2.1, Rijksinstituut voor Volksgezondheid en Milieu (CC BY 4.0). The other weights come from other sources or are estimates.",
        ["ShareNutritionInfoLabel"] = "About these values",
        ["ShareLabelDietVegan"] = "Vegan",
        ["ShareLabelDietVegetarian"] = "Vegetarian",
        ["ShareLabelDietFish"] = "Pescatarian",
        ["ShareLabelDietMeat"] = "Not vegetarian",
        ["ShareAllergenGluten"] = "Gluten",
        ["ShareAllergenCrustaceans"] = "Crustaceans",
        ["ShareAllergenEggs"] = "Eggs",
        ["ShareAllergenFish"] = "Fish",
        ["ShareAllergenPeanuts"] = "Peanuts",
        ["ShareAllergenSoybeans"] = "Soybeans",
        ["ShareAllergenMilk"] = "Milk",
        ["ShareAllergenNuts"] = "Nuts",
        ["ShareAllergenCelery"] = "Celery",
        ["ShareAllergenMustard"] = "Mustard",
        ["ShareAllergenSesame"] = "Sesame",
        ["ShareAllergenSulphites"] = "Sulphites",
        ["ShareAllergenLupin"] = "Lupin",
        ["ShareAllergenMolluscs"] = "Molluscs",
        ["ShareFooter"] = "Shared from RSipe, a recipe app for family and friends.",
        ["ShareNoticeFooter"] = "RSipe, a recipe app for family and friends.",
        ["ShareGoneTitle"] = "This link no longer works",
        ["ShareGoneText"] = "The recipe is no longer shared through it. Ask the person who sent it for a new link.",
        ["ShareTooManyTitle"] = "Too many requests",
        ["ShareTooManyText"] = "Please try again in a while.",
        ["TranslatedNotice"] = "Machine translated",
        ["ShareTranslatedImprovedNotice"] = "Machine translated, improved by a member",
        ["ShowOriginal"] = "Show original",
        ["OriginalNotice"] = "Original text",
        ["ShowTranslation"] = "Show translation",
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
        ["ShareBasedOn"] = "Gebaseerd op {0}",
        ["SharePhotoCreditOpenFoodFacts"] = "Foto: Open Food Facts contributors",
        ["SharePhotoLicenseLink"] = "https://creativecommons.org/licenses/by-sa/3.0/deed.nl",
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
        ["SeasonLabel"] = "Seizoen",
        ["SeasonsLabel"] = "Seizoenen",
        ["SeasonSpring"] = "Lente",
        ["SeasonSummer"] = "Zomer",
        ["SeasonAutumn"] = "Herfst",
        ["SeasonWinter"] = "Winter",
        ["SeasonEaster"] = "Pasen",
        ["SeasonSinterklaas"] = "Sinterklaas",
        ["SeasonChristmas"] = "Kerst",
        ["SeasonNewYearsEve"] = "Oud en nieuw",
        ["StyleLabel"] = "Stijl",
        ["StyleEasy"] = "Makkelijk",
        ["StyleFancy"] = "Uitgebreid",
        ["SpiceLabel"] = "Pittigheid",
        ["SpiceNotSpicy"] = "Niet pittig",
        ["SpiceMild"] = "Mild",
        ["SpiceMedium"] = "Pittig",
        ["SpiceHot"] = "Heet",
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
        ["ShareLabelsTitle"] = "Dieet en allergenen",
        ["ShareLabelsNoAllergens"] = "Geen allergenen vermeld",
        ["ShareLabelsUnknown"] = "Nog niet bekend: {0}",
        ["ShareNutritionPerPeople"] = "Voedingswaarde per persoon",
        ["ShareNutritionPerPieces"] = "Voedingswaarde per stuk",
        ["ShareNutritionPerTins"] = "Voedingswaarde per vorm",
        ["ShareNutritionAbout"] = "ongeveer {0}",
        ["ShareNutritionProtein"] = "Eiwit",
        ["ShareNutritionCarbohydrate"] = "Koolhydraten",
        ["ShareNutritionFat"] = "Vet",
        ["ShareNutritionNotCounted"] = "Niet meegeteld: {0}",
        ["ShareNutritionNote"] = "Geschatte waarden uit voedingstabellen, geen advies.",
        ["ShareNutritionSource"] = "Bron: Nederlands Voedingsstoffenbestand, NEVO-online versie 2025/9.0, Rijksinstituut voor Volksgezondheid en Milieu (RIVM). Licentie:",
        ["ShareNutritionLicenseLink"] = "https://creativecommons.org/licenses/by/4.0/deed.nl",
        ["ShareNutritionAdapted"] = "Bewerkt: een selectie van de waarden. Een deel van de gewichten komt uit: Voedingseenheden en matenbestand, Portie-online versie 2026/2.1, Rijksinstituut voor Volksgezondheid en Milieu (CC BY 4.0). De andere gewichten komen uit andere bronnen of zijn schattingen.",
        ["ShareNutritionInfoLabel"] = "Over deze waarden",
        ["ShareLabelDietVegan"] = "Vegan",
        ["ShareLabelDietVegetarian"] = "Vegetarisch",
        ["ShareLabelDietFish"] = "Pescotarisch",
        ["ShareLabelDietMeat"] = "Niet vegetarisch",
        ["ShareAllergenGluten"] = "Gluten",
        ["ShareAllergenCrustaceans"] = "Schaaldieren",
        ["ShareAllergenEggs"] = "Eieren",
        ["ShareAllergenFish"] = "Vis",
        ["ShareAllergenPeanuts"] = "Pinda's",
        ["ShareAllergenSoybeans"] = "Soja",
        ["ShareAllergenMilk"] = "Melk",
        ["ShareAllergenNuts"] = "Noten",
        ["ShareAllergenCelery"] = "Selderij",
        ["ShareAllergenMustard"] = "Mosterd",
        ["ShareAllergenSesame"] = "Sesam",
        ["ShareAllergenSulphites"] = "Sulfieten",
        ["ShareAllergenLupin"] = "Lupine",
        ["ShareAllergenMolluscs"] = "Weekdieren",
        ["ShareFooter"] = "Gedeeld vanuit RSipe, een receptenapp voor familie en vrienden.",
        ["ShareNoticeFooter"] = "RSipe, een receptenapp voor familie en vrienden.",
        ["ShareGoneTitle"] = "Deze link werkt niet meer",
        ["ShareGoneText"] = "Het recept wordt niet meer via deze link gedeeld. Vraag de afzender om een nieuwe link.",
        ["ShareTooManyTitle"] = "Te veel verzoeken",
        ["ShareTooManyText"] = "Probeer het over een tijdje opnieuw.",
        ["TranslatedNotice"] = "Automatisch vertaald",
        ["ShareTranslatedImprovedNotice"] = "Automatisch vertaald, verbeterd door een lid",
        ["ShowOriginal"] = "Origineel tonen",
        ["OriginalNotice"] = "Originele tekst",
        ["ShowTranslation"] = "Vertaling tonen",
    };

    // After the word lists: static members start in the order they are written.
    public static SharePageText English { get; } = new("en", EnglishWords);

    public static SharePageText Dutch { get; } = new("nl", DutchWords);

    public string this[string key] => _words[key];

    public string this[string key, object argument] => string.Format(Culture, _words[key], argument);

    /// <summary>"Dinner, Lunch", most common type first.</summary>
    public string Types(RecipeTypes types) => RecipeWords.Types(Word, types);

    /// <summary>"Summer, Christmas", the seasons first.</summary>
    public string Seasons(RecipeSeasons seasons) => RecipeWords.Seasons(Word, seasons);

    private string Word(string key) => this[key];

    public string Minutes(int minutes) => this["Minutes", minutes];

    /// <summary>Energy in whole kcal, in the page's number format.</summary>
    public string Kcal(decimal kcal) => NutritionText.Kcal(kcal, Culture);

    /// <summary>Grams to 1 g from 10 g and to 0.1 g below, in the page's number format.</summary>
    public string Grams(decimal grams) => NutritionText.Grams(grams, Culture);

    /// <summary>"4 people", "1 tin", "24 pieces".</summary>
    public string Yield(int amount, YieldUnit unit) => RecipeWords.Yield(Word, Culture, amount, unit);

    /// <summary>The amount and unit of a line, such as "4½ tbsp", or empty for a line without an amount.</summary>
    public string Amount(decimal? amount, Unit unit) => RecipeWords.Amount(Word, Culture, amount, unit);
}
