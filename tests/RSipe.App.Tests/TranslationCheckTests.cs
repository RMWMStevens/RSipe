using System.Text.Json;
using RSipe.App.Tests.Support;
using RSipe.App.Translations;
using RSipe.Lib.Translation;

namespace RSipe.App.Tests;

// The program check of a translated text against its source: letters outside the Latin script, numbers, units, and the
// words of both languages. The rule tests use small in-memory lists; the recorded tests use the real embedded lists on
// recorded test replies of 2026-12-21 (invented recipes).
public sealed class TranslationCheckTests
{
    private static readonly HashSet<string> NoAllowed = new(StringComparer.Ordinal);

    private static List<TranslationFlag> Dutch(string source, string translation, HashSet<string> list, HashSet<string>? allowed = null) =>
        TranslationCheck.FlagsDutch(source, translation, list, allowed ?? NoAllowed);

    private static List<TranslationFlag> English(string source, string translation, HashSet<string> list, HashSet<string>? allowed = null) =>
        TranslationCheck.FlagsEnglish(source, translation, list, allowed ?? NoAllowed);

    private static HashSet<string> List(params string[] words) => new(words, StringComparer.Ordinal);

    private static List<TranslationFlag> OfKind(List<TranslationFlag> flags, TranslationFlagKind kind) => flags.Where(flag => flag.Kind == kind).ToList();

    // R1: a letter outside the Latin script is flagged; accented Latin letters and signs are not.
    [Fact]
    public void Flags_ATextWithACyrillicLetter_FlagsTheScript()
    {
        var flags = Dutch("Make it los.", "Maak het los: привет", List("maak", "het", "los"));

        Assert.Contains(flags, flag => flag.Kind == TranslationFlagKind.Script && flag.Word == "п");
    }

    [Fact]
    public void Flags_ATextWithAccentedLatinLettersAndSigns_FlagsNoScript()
    {
        var flags = Dutch("Make the café crème.", "Maak de café crème, ½ liter op 200°C", List("maak", "de", "café", "crème", "liter", "op"));

        Assert.Empty(OfKind(flags, TranslationFlagKind.Script));
    }

    // R2: the numbers are a multiset; decimals, fractions and mixed numbers compare by value.
    [Fact]
    public void Flags_ANumberThatAppears_FlagsTheNumber()
    {
        var flags = Dutch("a minute", "1 minuut", List("minuut"));

        Assert.Single(OfKind(flags, TranslationFlagKind.Number));
    }

    [Fact]
    public void Flags_ANumberThatChanged_FlagsTheNumber()
    {
        var flags = Dutch("Bake 20 minutes", "Bak 25 minuten", List("bak", "minuten"));

        Assert.Single(OfKind(flags, TranslationFlagKind.Number));
    }

    [Theory]
    [InlineData("Cook 2,5 minutes", "Kook 2.5 minuten")]
    [InlineData("Use 1 1/2 cups", "Gebruik 1,5 kopjes")]
    [InlineData("Use 1 ½ cups", "Gebruik 1,5 kopjes")]
    [InlineData("Use ½ cup", "Gebruik 1/2 kopje")]
    [InlineData("Use ⅜ cup", "Gebruik 3/8 kopje")]
    [InlineData("Use ⅝ cup", "Gebruik 0,625 kopje")]
    [InlineData("Use 1⅞ cups", "Gebruik 1 7/8 kopjes")]
    [InlineData("Use 1,000 g", "Gebruik 1000 g")]
    [InlineData("Use 1000 g", "Gebruik 1.000 g")]
    public void Flags_TheSameNumbersInAnotherShape_FlagNoNumber(string source, string translation)
    {
        var flags = Dutch(source, translation, List("kook", "minuten", "gebruik", "kopjes", "kopje"));

        Assert.Empty(OfKind(flags, TranslationFlagKind.Number));
    }

    // A unit written out is the same measure as its short form.
    [Theory]
    [InlineData("Add 5 g", "5 grammen")]
    [InlineData("Add 2 kg", "2 kilogrammen")]
    [InlineData("Add 5 mm", "5 millimeter")]
    [InlineData("Add 5 mm", "5 millimetres")]
    [InlineData("Add 2 cl", "2 centiliter")]
    [InlineData("Add 1 deciliter", "1 dl")]
    [InlineData("Add 2 pints", "2 pinten")]
    [InlineData("Heat to 350°F", "350 graden Fahrenheit")]
    [InlineData("Heat to 350 degrees F", "350 graden F")]
    public void Flags_AUnitWrittenOut_FlagsNoUnit(string source, string translation)
    {
        var flags = Dutch(source, translation, List());

        Assert.Empty(OfKind(flags, TranslationFlagKind.Unit));
    }

    [Fact]
    public void Flags_English_ChangedNumber_FlagsTheNumber()
    {
        var flags = English("Kook 2 minuten", "Cook 3 minutes", List("cook", "minutes"));

        Assert.Single(OfKind(flags, TranslationFlagKind.Number));
    }

    // R3: a unit word comes back as the target language's word with the same number; a conversion or a word left in the
    // source language is flagged; g, ml, kg, inch and quart stay.
    [Fact]
    public void Flags_Dutch_TbspTranslatedToEl_FlagsNothing()
    {
        var flags = Dutch("Use 2 tbsp", "Gebruik 2 el", List("gebruik", "el"));

        Assert.Empty(flags);
    }

    [Fact]
    public void Flags_Dutch_TbspLeftIn_FlagsTheUnit()
    {
        var flags = Dutch("Use 2 tbsp", "Gebruik 2 tbsp", List("gebruik"));

        Assert.Contains(flags, flag => flag.Kind == TranslationFlagKind.Unit && flag.Word == "tbsp");
    }

    [Fact]
    public void Flags_Dutch_InchKept_FlagsNothing()
    {
        var flags = Dutch("Cut into 2 inch", "Snijd in 2 inch", List("snijd", "in", "inch"));

        Assert.Empty(flags);
    }

    [Fact]
    public void Flags_Dutch_QuartKept_FlagsNothing()
    {
        var flags = Dutch("Add 5 quarts water", "Voeg 5 quarts water toe", List("voeg", "water", "toe"));

        Assert.Empty(flags);
    }

    [Fact]
    public void Flags_Dutch_InchConvertedToCm_FlagsTheUnitAndTheNumber()
    {
        var flags = Dutch("Cut into 2 inch", "Snijd in 5 cm", List("snijd", "in", "cm"));

        Assert.Single(OfKind(flags, TranslationFlagKind.Unit));
        Assert.Single(OfKind(flags, TranslationFlagKind.Number));
    }

    [Fact]
    public void Flags_Dutch_CupConvertedToMl_FlagsTheUnit()
    {
        var flags = Dutch("Use 1 cup", "Gebruik 250 ml", List("gebruik", "ml"));

        Assert.Single(OfKind(flags, TranslationFlagKind.Unit));
    }

    [Fact]
    public void Flags_Dutch_DegreesTranslatedToGraden_FlagsNothing()
    {
        var flags = Dutch("Heat to 200 degrees", "Verwarm tot 200 graden", List("verwarm", "tot", "graden"));

        Assert.Empty(flags);
    }

    [Fact]
    public void Flags_English_ElTranslatedToTbsp_FlagsNothing()
    {
        var flags = English("Gebruik 2 el", "Use 2 tbsp", List("use", "tbsp"));

        Assert.Empty(flags);
    }

    [Fact]
    public void Flags_English_ElLeftIn_FlagsTheUnit()
    {
        var flags = English("Gebruik 2 el", "Use 2 el", List("use"));

        Assert.Contains(flags, flag => flag.Kind == TranslationFlagKind.Unit && flag.Word == "el");
    }

    [Fact]
    public void Flags_English_GradenLeftIn_FlagsTheUnit()
    {
        var flags = English("Verwarm tot 200 graden", "Heat to 200 graden", List("heat", "to"));

        Assert.Contains(flags, flag => flag.Kind == TranslationFlagKind.Unit && flag.Word == "graden");
    }

    [Fact]
    public void Flags_English_KopjeConvertedToMl_FlagsTheUnit()
    {
        var flags = English("Neem 1 kopje", "Take 250 ml", List("take", "ml"));

        Assert.Single(OfKind(flags, TranslationFlagKind.Unit));
    }

    // Pound, pond, ons, oz and lb, with the real word lists.
    private static IReadOnlyList<TranslationFlag> Real(string source, string translation, TextLanguage target)
    {
        var from = target == TextLanguage.Dutch ? TextLanguage.English : TextLanguage.Dutch;
        return new TranslationCheck().Flags(source, translation, target, new TranslationRequest(from, new Dictionary<string, string>(), [], []));
    }

    [Theory]
    [InlineData("1 pond gehakt", "500 g minced meat")]
    [InlineData("2 ons ham", "200 g ham")]
    [InlineData("1/2 pond boter", "250 g butter")]
    [InlineData("½ pond boter", "250 g butter")]
    [InlineData("een half pond boter", "250 g butter")]
    [InlineData("Een kwart pond boter", "125 g butter")]
    [InlineData("anderhalf pond uien", "750 g onions")]
    [InlineData("1½ pond uien", "750 g onions")]
    [InlineData("1 1/2 pond uien", "750 g onions")]
    [InlineData("1,5 pond uien", "750 g onions")]
    [InlineData("een ons kaas", "100 g cheese")]
    [InlineData("twee ons kaas", "200 g cheese")]
    [InlineData("2 ponden aardappelen", "1,000 g potatoes")]
    [InlineData("3 onsen spek", "300 g bacon")]
    [InlineData("2 à 3 ons ham", "200 to 300 g ham")]
    [InlineData("1-2 pond vis", "500-1000 g fish")]
    [InlineData("Braad 40 minuten per pond.", "Roast for 40 minutes per 500 g.")]
    [InlineData("Bij ons is dit favoriet.", "With us this is a favourite.")]
    [InlineData("Een van ons roert.", "One of us stirs.")]
    public void Flags_English_APondOrOnsInGrams_FlagsNothing(string source, string translation)
    {
        Assert.Empty(Real(source, translation, TextLanguage.English));
    }

    [Theory]
    [InlineData("1 pond gehakt", "1 pound minced meat")]
    [InlineData("1 pond gehakt", "1 pond minced meat")]
    [InlineData("1 pond gehakt", "454 g minced meat")]
    [InlineData("2 ons ham", "2 ons ham")]
    [InlineData("een pond gehakt", "a pound of minced meat")]
    [InlineData("een half pond boter", "half a pound of butter")]
    public void Flags_English_APondOrOnsNotInGrams_FlagsTheNumberAndTheUnit(string source, string translation)
    {
        var flags = Real(source, translation, TextLanguage.English);

        Assert.Contains(flags, flag => flag.Kind == TranslationFlagKind.Number);
        Assert.Contains(flags, flag => flag.Kind == TranslationFlagKind.Unit);
    }

    [Fact]
    public void Flags_English_TheFirstNumberOfARangeNotInGrams_FlagsTheNumber()
    {
        var flags = Real("2 à 3 ons ham", "2 to 300 g ham", TextLanguage.English);

        Assert.Equal("number -200 +2", Assert.Single(flags).Word);
    }

    [Fact]
    public void Flags_English_OnsenEggs_AreNotAWeight()
    {
        var flags = English("Maak 2 onsen eieren", "Make 2 onsen eggs", List("make", "onsen", "eggs"));

        Assert.Empty(flags);
    }

    [Theory]
    [InlineData("1 pound beef", "1 lb rundvlees")]
    [InlineData("2 pounds beef", "2 lb rundvlees")]
    [InlineData("2 lbs beef", "2 lbs rundvlees")]
    [InlineData("8 oz cheese", "8 oz kaas")]
    [InlineData("8 ounces cheese", "8 oz kaas")]
    [InlineData("8 fluid ounces milk", "8 fl oz melk")]
    [InlineData("1 pound cake flour", "1 lb bloem")]
    [InlineData("Serve with a pound cake.", "Serveer met een pound cake.")]
    [InlineData("Slice the pound cake.", "Snijd de poundcake.")]
    [InlineData("Pound the meat, we like it so.", "Sla het vlees plat, dat is bij ons lekker.")]
    public void Flags_Dutch_LbOzAndAPoundCake_FlagNothing(string source, string translation)
    {
        Assert.Empty(Real(source, translation, TextLanguage.Dutch));
    }

    [Theory]
    [InlineData("1 pound beef", "1 pound rundvlees", "pound")]
    [InlineData("2 pounds beef", "2 pounds rundvlees", "pounds")]
    [InlineData("1 ounce cheese", "1 ounce kaas", "ounce")]
    [InlineData("8 ounces cheese", "8 ounces kaas", "ounces")]
    [InlineData("1 pound beef", "1 pond rundvlees", "pond")]
    [InlineData("half a pound of beef", "een half pond rundvlees", "pond")]
    [InlineData("an ounce of cheese", "een ons kaas", "ons")]
    public void Flags_Dutch_APoundOrOunceNotAsLbOrOz_FlagsTheUnit(string source, string translation, string word)
    {
        var flags = Real(source, translation, TextLanguage.Dutch);

        Assert.Contains(flags, flag => flag.Kind == TranslationFlagKind.Unit && flag.Word == word);
    }

    // R4: the Dutch word rules.
    [Fact]
    public void Flags_Dutch_AListWordAndACompound_FlagNoWord()
    {
        var flags = Dutch("", "de kastdeur", List("de", "kast", "deur"));

        Assert.Empty(OfKind(flags, TranslationFlagKind.Word));
    }

    [Theory]
    [InlineData("huisje", "huis")]
    [InlineData("brugtje", "brug")]
    [InlineData("ziekheid", "ziek")]
    public void Flags_Dutch_ASuffixFormOfAListWord_FlagsNoWord(string word, string baseWord)
    {
        var flags = Dutch("", word, List(baseWord));

        Assert.Empty(OfKind(flags, TranslationFlagKind.Word));
    }

    [Fact]
    public void Flags_Dutch_APossessiveOfAListWord_FlagsNoWord()
    {
        var flags = Dutch("", "jan's", List("jan"));

        Assert.Empty(OfKind(flags, TranslationFlagKind.Word));
    }

    [Fact]
    public void Flags_Dutch_ACompoundWithAnAllowedWord_FlagsNoWord()
    {
        var flags = Dutch("", "andouilleworst", List("worst"), List("andouille"));

        Assert.Empty(OfKind(flags, TranslationFlagKind.Word));
    }

    [Fact]
    public void Flags_Dutch_AWordOfTheSource_IsStillFlagged()
    {
        var flags = Dutch("the chicken", "de chicken", List("de"));

        Assert.Contains(flags, flag => flag.Kind == TranslationFlagKind.Word && flag.Word == "chicken");
    }

    [Fact]
    public void Flags_Dutch_AnAllowedLoanword_FlagsNoWord()
    {
        var flags = Dutch("", "de kimchi", List("de"), List("kimchi"));

        Assert.Empty(OfKind(flags, TranslationFlagKind.Word));
    }

    // R5: the English word rules.
    [Fact]
    public void Flags_English_AListWord_FlagsNoWord()
    {
        var flags = English("", "cook the rice", List("cook", "the", "rice"));

        Assert.Empty(OfKind(flags, TranslationFlagKind.Word));
    }

    [Theory]
    [InlineData("baked", "bake")]
    [InlineData("running", "run")]
    [InlineData("studies", "study")]
    [InlineData("quickly", "quick")]
    [InlineData("cats", "cat")]
    public void Flags_English_ASuffixFormOfAListWord_FlagsNoWord(string word, string baseWord)
    {
        var flags = English("", word, List(baseWord));

        Assert.Empty(OfKind(flags, TranslationFlagKind.Word));
    }

    [Fact]
    public void Flags_English_ADutchWordLeftIn_FlagsTheWord()
    {
        var flags = English("Voeg de stamppot toe", "Add the stamppot", List("add", "the"));

        Assert.Contains(flags, flag => flag.Kind == TranslationFlagKind.Word && flag.Word == "stamppot");
    }

    [Fact]
    public void Flags_English_AnAllowedDishName_FlagsNoWord()
    {
        var flags = English("Voeg de stamppot toe", "Add the stamppot", List("add", "the"), List("stamppot"));

        Assert.Empty(OfKind(flags, TranslationFlagKind.Word));
    }

    // R4, on the 18 recorded Flash replies of 2026-12-21 (English to Dutch): the known faults are flagged, no allow-list word is.
    [Fact]
    public void Flags_Dutch_TheRecordedFlashReplies_FlagTheKnownFaultsAndNoAllowListWord()
    {
        var check = new TranslationCheck();
        var flaggedWords = new HashSet<string>(StringComparer.Ordinal);
        foreach (var run in RecordedRuns("en-nl"))
        {
            foreach (var (key, text) in run.AnswerTexts)
            {
                if (!run.Request.Texts.TryGetValue(key, out var source))
                {
                    continue;
                }

                foreach (var flag in check.Flags(source, text, TextLanguage.Dutch, run.Request))
                {
                    if (flag.Kind is TranslationFlagKind.Word or TranslationFlagKind.Unit)
                    {
                        flaggedWords.Add(flag.Word);
                    }
                }
            }
        }

        Assert.Contains("dabei", flaggedWords);
        Assert.Contains("ruziët", flaggedWords);
        Assert.Contains("stoofbrade", flaggedWords);
        Assert.Contains("maízgrits", flaggedWords);
        Assert.Contains("bite", flaggedWords);
        Assert.Contains("dutch", flaggedWords); // "Dutch oven" left in
        Assert.Contains("sauce", flaggedWords); // "hot sauce" left in
        foreach (var word in WordLists.DutchAllow)
        {
            Assert.DoesNotContain(word, flaggedWords);
        }
    }

    // R5, on the 9 recorded Dutch runs of 2026-12-21 (Dutch to English): "à" is flagged, and at most 1 false flag in 204 texts.
    [Fact]
    public void Flags_English_TheRecordedDutchRuns_FlagAAndAtMostOneFalseFlag()
    {
        var check = new TranslationCheck();
        var flaggedWords = new HashSet<string>(StringComparer.Ordinal);
        var texts = 0;
        foreach (var run in RecordedRuns("nl-en"))
        {
            texts += run.Request.Texts.Count;
            foreach (var (key, text) in run.AnswerTexts)
            {
                if (!run.Request.Texts.TryGetValue(key, out var source))
                {
                    continue;
                }

                foreach (var flag in check.Flags(source, text, TextLanguage.English, run.Request))
                {
                    flaggedWords.Add(flag.Word);
                }
            }
        }

        Assert.Equal(204, texts);
        Assert.Contains("à", flaggedWords);
        // The known flags: "à" (Dutch left in) and the doubtful "Gelderse"/"gelders"; anything else is a false flag.
        var falseFlags = flaggedWords.Except(["à", "gelderse", "gelders"]).ToList();
        Assert.True(falseFlags.Count <= 1, $"False flags: {string.Join(", ", falseFlags)}");
    }

    private sealed record RecordedRun(TranslationRequest Request, IReadOnlyDictionary<string, string> AnswerTexts);

    // The recorded runs of one direction: each run file with the request of its recipe (the data file of the same id).
    private static List<RecordedRun> RecordedRuns(string direction)
    {
        var folder = Path.Combine(Repository.Root(), "tests", "RSipe.App.Tests", "Translations", direction);
        var runs = new List<RecordedRun>();
        foreach (var runFile in Directory.EnumerateFiles(folder, "*-run*.json").Order())
        {
            using var runDoc = JsonDocument.Parse(File.ReadAllText(runFile));
            var id = runDoc.RootElement.GetProperty("id").GetString()!;
            using var answer = JsonDocument.Parse(runDoc.RootElement.GetProperty("content").GetString()!);
            var answerTexts = answer.RootElement.GetProperty("texts").EnumerateObject()
                .ToDictionary(property => property.Name, property => property.Value.GetString()!, StringComparer.Ordinal);

            using var dataDoc = JsonDocument.Parse(File.ReadAllText(Path.Combine(folder, id + ".json")));
            var request = dataDoc.RootElement.GetProperty("request");
            var sourceTexts = request.GetProperty("texts").EnumerateObject()
                .ToDictionary(property => property.Name, property => property.Value.GetString()!, StringComparer.Ordinal);
            var glossary = request.GetProperty("glossary").EnumerateArray()
                .Select(entry => new GlossaryEntry(entry.GetProperty("nl").GetString()!, entry.GetProperty("en").GetString()!))
                .ToList();
            var names = request.GetProperty("names").EnumerateObject()
                .Select(property => new NameToTranslate(
                    property.Name,
                    property.Value.GetProperty("name").GetString()!,
                    property.Value.GetProperty("from").GetString() == "nl" ? TextLanguage.Dutch : TextLanguage.English))
                .ToList();
            var from = request.GetProperty("from").GetString() == "nl" ? TextLanguage.Dutch : TextLanguage.English;
            runs.Add(new RecordedRun(new TranslationRequest(from, sourceTexts, glossary, names), answerTexts));
        }

        return runs;
    }
}
