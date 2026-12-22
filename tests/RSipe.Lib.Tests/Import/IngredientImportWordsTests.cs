using RSipe.Lib.Import;
using RSipe.Lib.Recipes;

namespace RSipe.Lib.Tests.Import;

/// <summary>
/// The import's Dutch kitchen words: "paprika" by language and unit, words such as "pak" and "kopje", and names that start
/// with a unit word.
/// </summary>
public sealed class IngredientImportWordsTests
{
    private const int RedPepper = 1;
    private const int PaprikaPowder = 2;
    private const int Tomato = 3;
    private const int PakChoi = 4;
    private const int Yoghurt = 5;
    private const int GreekYoghurt = 6;
    private const int BayLeaf = 7;
    private const int Rosemary = 8;
    private const int Margarine = 9;
    private const int Lettuce = 10;

    // Synthetic catalogue with the names and short words the seed list has for these words.
    private static readonly IngredientName[] Catalogue =
    [
        new(RedPepper, "rode paprika", "rode paprika's", "red pepper", "red peppers", ShortNames: "paprika;paprika's"),
        new(PaprikaPowder, "paprikapoeder", null, "paprika", null),
        new(Tomato, "tomaat", "tomaten", "tomato", "tomatoes"),
        new(PakChoi, "paksoi", null, "pak choi", null),
        new(Yoghurt, "yoghurt", null, "yoghurt", null, ShortNames: "yogurt"),
        new(GreekYoghurt, "griekse yoghurt", null, "greek yoghurt", null, ShortNames: "yoghurt;yogurt"),
        new(BayLeaf, "laurierblad", "laurierbladeren", "bay leaf", "bay leaves"),
        new(Rosemary, "rozemarijn", null, "rosemary", null, ShortNames: "takje rozemarijn"),
        new(Margarine, "margarine", null, "margarine", null, ShortNames: "pakje margarine"),
        new(Lettuce, "kropsla", null, "lettuce", null, ShortNames: "sla;krop sla"),
    ];

    private static ParsedLine Parse(string line, string language = "nl") =>
        new IngredientLineParser(Catalogue, new Dictionary<int, int>(), language).Parse(line);

    [Theory]
    [InlineData("nl", "paprika", RedPepper)]
    [InlineData("nl", "1 paprika", RedPepper)]
    [InlineData("nl", "2 paprika", RedPepper)]
    [InlineData("nl", "200 g paprika", RedPepper)]
    [InlineData("nl", "1 zakje paprika", RedPepper)]
    [InlineData("nl", "1 tl paprika", PaprikaPowder)]
    [InlineData("nl", "1 el paprika", PaprikaPowder)]
    [InlineData("nl", "1 mespunt paprika", PaprikaPowder)]
    [InlineData("en", "paprika", PaprikaPowder)]
    [InlineData("en", "1 paprika", RedPepper)]
    [InlineData("en", "2 paprika", RedPepper)]
    [InlineData("en", "1 piece paprika", RedPepper)]
    [InlineData("en", "1 tsp paprika", PaprikaPowder)]
    [InlineData("en", "10 g paprika", PaprikaPowder)]
    [InlineData("en", "1 sachet paprika", PaprikaPowder)]
    public void Parse_Paprika_IsTheVegetableOrTheSpiceByLanguageAndUnit(string language, string line, int id) =>
        Assert.Equal(id, Parse(line, language).Ingredient?.Id);

    [Theory]
    [InlineData("1 blik tomaat", "blik", false)]
    [InlineData("2 blikken tomaat", "blikken", false)]
    [InlineData("1 blikje tomaat", "blikje", false)]
    [InlineData("2 blikjes tomaat", "blikjes", false)]
    [InlineData("1 tin tomato", "tin", false)]
    [InlineData("2 tins tomatoes", "tins", false)]
    [InlineData("1 can tomatoes", "can", false)]
    [InlineData("2 cans tomatoes", "cans", false)]
    [InlineData("1 pak tomaat", "pak", true)]
    [InlineData("2 pakken tomaat", "pakken", true)]
    [InlineData("1 pakje tomaat", "pakje", true)]
    [InlineData("2 pakjes tomaat", "pakjes", true)]
    [InlineData("1 pack tomato", "pack", true)]
    [InlineData("2 packs tomatoes", "packs", true)]
    [InlineData("1 packet tomato", "packet", true)]
    [InlineData("2 packets tomatoes", "packets", true)]
    [InlineData("1 zakje tomaat", "zakje", false)]
    [InlineData("2 zakjes tomaat", "zakjes", false)]
    [InlineData("1 sachet tomato", "sachet", false)]
    [InlineData("2 sachets tomatoes", "sachets", false)]
    [InlineData("1 plak tomaat", "plak", true)]
    [InlineData("2 plakken tomaat", "plakken", true)]
    [InlineData("1 plakje tomaat", "plakje", true)]
    [InlineData("2 plakjes tomaat", "plakjes", true)]
    [InlineData("1 slice tomato", "slice", true)]
    [InlineData("2 slices tomato", "slices", true)]
    [InlineData("1 krop tomaat", "krop", false)]
    [InlineData("2 kroppen tomaat", "kroppen", false)]
    [InlineData("1 struik tomaat", "struik", true)]
    [InlineData("2 struiken tomaat", "struiken", true)]
    [InlineData("1 stronk tomaat", "stronk", false)]
    [InlineData("2 stronken tomaat", "stronken", false)]
    [InlineData("1 head tomato", "head", true)]
    [InlineData("2 heads tomato", "heads", true)]
    [InlineData("1 blad tomaat", "blad", true)]
    [InlineData("2 bladen tomaat", "bladen", true)]
    [InlineData("2 bladeren tomaat", "bladeren", true)]
    [InlineData("1 blaadje tomaat", "blaadje", true)]
    [InlineData("2 blaadjes tomaat", "blaadjes", true)]
    [InlineData("1 leaf tomato", "leaf", true)]
    [InlineData("2 leaves tomato", "leaves", true)]
    [InlineData("1 takje tomaat", "takje", false)]
    [InlineData("2 takjes tomaat", "takjes", false)]
    [InlineData("1 sprig tomato", "sprig", false)]
    [InlineData("2 sprigs tomato", "sprigs", false)]
    [InlineData("1 bosje tomaat", "bosje", false)]
    [InlineData("2 bosjes tomaat", "bosjes", false)]
    [InlineData("1 bunch tomatoes", "bunch", false)]
    [InlineData("2 bunches tomatoes", "bunches", false)]
    [InlineData("1 handje tomaat", "handje", false)]
    [InlineData("2 handjes tomaat", "handjes", false)]
    [InlineData("1 handful tomatoes", "handful", false)]
    [InlineData("2 handfuls tomatoes", "handfuls", false)]
    [InlineData("een blik tomaat", "blik", false)]
    public void Parse_ACountWord_GivesACountWithTheWordInTheNote(string line, string word, bool check)
    {
        var parsed = Parse(line);

        Assert.Equal(Tomato, parsed.Ingredient?.Id);
        Assert.Equal((Unit.None, word, check), (parsed.Unit, parsed.Note, parsed.ToCheck));
        Assert.NotNull(parsed.Amount);
    }

    [Fact]
    public void Parse_ACountWordBeforeANote_KeepsBoth()
    {
        var parsed = Parse("1 blik tomaat, uitgelekt");

        Assert.Equal((Tomato, "blik, uitgelekt"), (parsed.Ingredient?.Id, parsed.Note));
    }

    // The whole of each line is also a search word; the count word is still read, because the rest is a name too.
    [Theory]
    [InlineData("1 takje rozemarijn", Rosemary, "takje", false)]
    [InlineData("een takje rozemarijn", Rosemary, "takje", false)]
    [InlineData("1 pakje margarine", Margarine, "pakje", true)]
    [InlineData("1 krop sla", Lettuce, "krop", false)]
    public void Parse_ACountWordInASearchWord_IsStillACount(string line, int id, string word, bool check)
    {
        var parsed = Parse(line);

        Assert.Equal((id, (decimal?)1m, word, check), (parsed.Ingredient?.Id, parsed.Amount, parsed.Note, parsed.ToCheck));
    }

    [Theory]
    [InlineData("1 blik/400 g tomaat", "blik/400 g")]
    [InlineData("1 tin/400g tomatoes", "tin/400g")]
    public void Parse_ACountWithAWeight_KeepsTheWeightInTheNote_AndAsksToCheck(string line, string note)
    {
        var parsed = Parse(line);

        Assert.Equal((Tomato, (decimal?)1m, note, true), (parsed.Ingredient?.Id, parsed.Amount, parsed.Note, parsed.ToCheck));
    }

    [Theory]
    [InlineData("1 mespunt tomaat", 1, Unit.Pinch)]
    [InlineData("2 mespunten tomaat", 2, Unit.Pinch)]
    [InlineData("1 mespuntje tomaat", 1, Unit.Pinch)]
    [InlineData("2 mespuntjes tomaat", 2, Unit.Pinch)]
    [InlineData("1 kopje tomaat", 125, Unit.Millilitre)]
    [InlineData("2 kopjes tomaat", 250, Unit.Millilitre)]
    [InlineData("1 glas tomaat", 200, Unit.Millilitre)]
    [InlineData("2 glazen tomaat", 400, Unit.Millilitre)]
    [InlineData("1 glass tomato", 200, Unit.Millilitre)]
    [InlineData("2 glasses tomato", 400, Unit.Millilitre)]
    [InlineData("1 mok tomaat", 250, Unit.Millilitre)]
    [InlineData("2 mokken tomaat", 500, Unit.Millilitre)]
    [InlineData("1 mug tomato", 250, Unit.Millilitre)]
    [InlineData("2 mugs tomato", 500, Unit.Millilitre)]
    [InlineData("1 scheutje tomaat", 10, Unit.Millilitre)]
    [InlineData("2 scheutjes tomaat", 20, Unit.Millilitre)]
    public void Parse_AKitchenMeasure_GivesAMetricUnit(string line, int amount, Unit unit)
    {
        var parsed = Parse(line);

        Assert.Equal((Tomato, (decimal?)amount, unit, "", false), (parsed.Ingredient!.Id, parsed.Amount, parsed.Unit, parsed.Note, parsed.ToCheck));
    }

    [Theory]
    [InlineData("1 pak choi", PakChoi)]
    [InlineData("2 Pak Choi", PakChoi)]
    [InlineData("a pak choi", PakChoi)]
    [InlineData("een pak choi", PakChoi)]
    [InlineData("2 bay leaves", BayLeaf)]
    public void Parse_ANameThatStartsWithAUnitWord_KeepsItsFirstWord(string line, int id)
    {
        var parsed = Parse(line);

        Assert.Equal((id, Unit.None, ""), (parsed.Ingredient!.Id, parsed.Unit, parsed.Note));
    }

    [Theory]
    [InlineData("200 ml yogurt")]
    [InlineData("200 ml Yogurt")]
    public void Parse_Yogurt_IsYoghurt(string line) => Assert.Equal(Yoghurt, Parse(line, "en").Ingredient?.Id);
}
