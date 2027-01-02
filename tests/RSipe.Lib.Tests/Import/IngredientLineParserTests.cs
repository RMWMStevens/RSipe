using RSipe.Lib.Import;
using RSipe.Lib.Recipes;

namespace RSipe.Lib.Tests.Import;

public sealed class IngredientLineParserTests
{
    private const int Flour = 1;
    private const int Egg = 2;
    private const int Butter = 3;
    private const int OliveOil = 4;
    private const int Salt = 5;
    private const int Onion = 7;
    private const int Milk = 8;

    // Synthetic catalogue: names in both languages, some with a plural.
    private static readonly IngredientName[] Catalogue =
    [
        new(Flour, "bloem", null, "plain flour", null),
        new(Egg, "ei", "eieren", "egg", "eggs"),
        new(Butter, "roomboter", null, "butter", null),
        new(OliveOil, "olijfolie", null, "olive oil", null),
        new(Salt, "zout", null, "salt", null),
        new(Onion, "ui", "uien", "onion", "onions"),
        new(Milk, "melk", null, "milk", null),
        new(9, "kaneel", null, "cinnamon", null),
    ];

    private static readonly Dictionary<int, int> GramsPerCup = new() { [Flour] = 120, [Butter] = 227 };

    private static ParsedLine Parse(string line) => new IngredientLineParser(Catalogue, GramsPerCup, "nl").Parse(line);

    [Theory]
    [InlineData("200 g bloem", 200, Unit.Gram, Flour)]
    [InlineData("200g plain flour", 200, Unit.Gram, Flour)]
    [InlineData("200 gr Bloem", 200, Unit.Gram, Flour)]
    [InlineData("1,5 l melk", 1.5, Unit.Litre, Milk)]
    [InlineData("1.5 liter milk", 1.5, Unit.Litre, Milk)]
    [InlineData("2 eetlepels olijfolie", 2, Unit.Tablespoon, OliveOil)]
    [InlineData("2 eetl. olijfolie", 2, Unit.Tablespoon, OliveOil)]
    [InlineData("1 theel. zout", 1, Unit.Teaspoon, Salt)]
    [InlineData("1 pond bloem", 500, Unit.Gram, Flour)]
    [InlineData("2 ons bloem", 200, Unit.Gram, Flour)]
    [InlineData("1 Tbsp Olive Oil", 1, Unit.Tablespoon, OliveOil)]
    [InlineData("2 tbsp. olive oil", 2, Unit.Tablespoon, OliveOil)]
    [InlineData("2 e.l. olijfolie", 2, Unit.Tablespoon, OliveOil)]
    [InlineData("2 E.L. olijfolie", 2, Unit.Tablespoon, OliveOil)]
    [InlineData("1 t.l. zout", 1, Unit.Teaspoon, Salt)]
    [InlineData("1/2 tl zout", 0.5, Unit.Teaspoon, Salt)]
    [InlineData("½ tsp salt", 0.5, Unit.Teaspoon, Salt)]
    [InlineData("1½ el olijfolie", 1.5, Unit.Tablespoon, OliveOil)]
    [InlineData("1 1/2 theelepels zout", 1.5, Unit.Teaspoon, Salt)]
    [InlineData("3 dl melk", 300, Unit.Millilitre, Milk)]
    [InlineData("5 cl melk", 50, Unit.Millilitre, Milk)]
    [InlineData("2-3 el olijfolie", 2, Unit.Tablespoon, OliveOil)]
    [InlineData("2 – 3 el olijfolie", 2, Unit.Tablespoon, OliveOil)]
    [InlineData("3 eggs", 3, Unit.None, Egg)]
    [InlineData("4 eieren", 4, Unit.None, Egg)]
    [InlineData("2 stuk(s) ui", 2, Unit.Piece, Onion)]
    [InlineData("2 eetlepel(s) olijfolie", 2, Unit.Tablespoon, OliveOil)]
    [InlineData("1 theelepel(s) zout", 1, Unit.Teaspoon, Salt)]
    [InlineData("- 200 g bloem", 200, Unit.Gram, Flour)]
    [InlineData("• 200 g bloem", 200, Unit.Gram, Flour)]
    [InlineData("– 200 g bloem", 200, Unit.Gram, Flour)]
    [InlineData("☑ 200 g bloem", 200, Unit.Gram, Flour)]
    [InlineData("-200 g bloem", 200, Unit.Gram, Flour)]
    public void Parse_LineWithAUnitAndAKnownName_ReadsAmountUnitAndIngredient(string line, double amount, Unit unit, int ingredientId)
    {
        var parsed = Parse(line);

        Assert.Equal((decimal)amount, parsed.Amount);
        Assert.Equal(unit, parsed.Unit);
        Assert.Equal(ingredientId, parsed.Ingredient?.Id);
        Assert.False(parsed.ToCheck);
        Assert.False(parsed.UsConverted);
    }

    [Theory]
    [InlineData("een snufje zout", Salt)]
    [InlineData("pinch of salt", Salt)]
    public void Parse_PinchWithoutAmount_IsOne(string line, int ingredientId)
    {
        var parsed = Parse(line);

        Assert.Equal(1m, parsed.Amount);
        Assert.Equal(Unit.Pinch, parsed.Unit);
        Assert.Equal(ingredientId, parsed.Ingredient?.Id);
    }

    [Theory]
    [InlineData("een ui", Onion)]
    [InlineData("an egg", Egg)]
    [InlineData("A Egg", Egg)]
    public void Parse_ArticleBeforeAName_IsTheAmountOne(string line, int ingredientId)
    {
        var parsed = Parse(line);

        Assert.Equal(1m, parsed.Amount);
        Assert.Equal(Unit.None, parsed.Unit);
        Assert.Equal(ingredientId, parsed.Ingredient?.Id);
        Assert.False(parsed.ToCheck);
    }

    [Theory]
    [InlineData("1 to 2 tbsp olive oil", 1, Unit.Tablespoon, OliveOil)]
    [InlineData("2 tot 3 el olijfolie", 2, Unit.Tablespoon, OliveOil)]
    [InlineData("2 of 3 uien", 2, Unit.None, Onion)]
    [InlineData("2 à 3 eieren", 2, Unit.None, Egg)]
    [InlineData("1 or 2 eggs", 1, Unit.None, Egg)]
    [InlineData("2 a 3 eieren", 2, Unit.None, Egg)]
    [InlineData("2 á 3 eieren", 2, Unit.None, Egg)]
    public void Parse_RangeWrittenWithAWord_TakesTheLowerNumber(string line, double amount, Unit unit, int ingredientId)
    {
        var parsed = Parse(line);

        Assert.Equal((decimal)amount, parsed.Amount);
        Assert.Equal(unit, parsed.Unit);
        Assert.Equal(ingredientId, parsed.Ingredient?.Id);
        Assert.False(parsed.ToCheck);
    }

    [Theory]
    [InlineData("250g/9oz plain flour", 250, Unit.Gram, Flour)]
    [InlineData("125g/4½oz butter", 125, Unit.Gram, Butter)]
    [InlineData("100ml/3½fl oz milk", 100, Unit.Millilitre, Milk)]
    public void Parse_SecondAmountAfterASlash_IsSkipped(string line, double amount, Unit unit, int ingredientId)
    {
        var parsed = Parse(line);

        Assert.Equal((decimal)amount, parsed.Amount);
        Assert.Equal(unit, parsed.Unit);
        Assert.Equal(ingredientId, parsed.Ingredient?.Id);
        Assert.False(parsed.ToCheck);
    }

    [Theory]
    [InlineData("een halve ui")]
    [InlineData("een beetje zout")]
    [InlineData("a few sprigs of thyme")]
    [InlineData("a little olive oil")]
    public void Parse_ArticleThatStartsAQuantityWord_IsNoAmount(string line)
    {
        var parsed = Parse(line);

        Assert.Null(parsed.Amount);
        Assert.Equal(Unit.None, parsed.Unit);
    }

    [Fact]
    public void Parse_NameThatStartsWith00_IsRead()
    {
        var parsed = Parse("500 g 00 flour");

        Assert.False(parsed.ToCheck);
        Assert.Equal(500m, parsed.Amount);
        Assert.Equal("00 flour", parsed.NewName);
    }

    [Theory]
    [InlineData("2 x 400 g tomaten")]
    [InlineData("2x400 g tomaten")]
    [InlineData("3-Ingredient Pancakes")]
    [InlineData("100 g – suiker")]
    [InlineData("1 kg/2lb 4oz potatoes")]
    [InlineData("1. 200 g bloem")]
    [InlineData("2) 3 eieren")]
    [InlineData("1 c. sugar")]
    [InlineData("2 T butter")]
    [InlineData("½ cup + 2 tbsp sugar")]
    [InlineData("1 cup 2 tbsp sugar")]
    public void Parse_NameThatStartsWithMoreOfAnAmount_IsLeftToTheAuthor(string line)
    {
        var parsed = Parse(line);

        Assert.True(parsed.ToCheck);
        Assert.Null(parsed.Amount);
    }

    [Fact]
    public void Parse_NameThatStartsWithADigit_ButIsAName_IsRead()
    {
        var parsed = Parse("1 tsp 5-spice powder");

        Assert.False(parsed.ToCheck);
        Assert.Equal("5-spice powder", parsed.NewName);
    }

    [Theory]
    [InlineData("1,000 g bloem")]
    [InlineData("2,500 ml melk")]
    [InlineData("1.000 g bloem")]
    [InlineData("1.500 ml melk")]
    public void Parse_SeparatorWithThreeDigits_IsLeftToTheAuthor(string line)
    {
        var parsed = Parse(line);

        Assert.True(parsed.ToCheck);
        Assert.Null(parsed.Amount);
    }

    [Fact]
    public void Parse_ZeroWithThreeDecimals_IsADecimal()
    {
        var parsed = Parse("0,125 l melk");

        Assert.Equal(0.125m, parsed.Amount);
        Assert.Equal(Milk, parsed.Ingredient?.Id);
    }

    [Fact]
    public void Parse_NoAmount_KeepsTheNameAndTheNoteAfterTheComma()
    {
        var parsed = Parse("zout, naar smaak");

        Assert.Null(parsed.Amount);
        Assert.Equal(Unit.None, parsed.Unit);
        Assert.Equal(Salt, parsed.Ingredient?.Id);
        Assert.Equal("naar smaak", parsed.Note);
        Assert.False(parsed.ToCheck);
    }

    [Theory]
    [InlineData("2 eieren (groot)", "groot")]
    [InlineData("2 eieren, groot", "groot")]
    [InlineData("2 eieren (groot), losgeklopt", "groot, losgeklopt")]
    public void Parse_TextInBracketsOrAfterAComma_IsTheNote(string line, string note)
    {
        var parsed = Parse(line);

        Assert.Equal(Egg, parsed.Ingredient?.Id);
        Assert.Equal(note, parsed.Note);
    }

    [Theory]
    [InlineData("250 ml cream", "cream")]
    [InlineData("3 plukjes peterselie", "plukjes peterselie")]
    [InlineData("2 Jalapeños, in ringen", "Jalapeños")]
    public void Parse_UnknownIngredient_KeepsItsNameAsANewName(string line, string name)
    {
        var parsed = Parse(line);

        Assert.Null(parsed.Ingredient);
        Assert.Equal(name, parsed.NewName);
        Assert.False(parsed.ToCheck);
    }

    [Theory]
    [InlineData("1 1/2 cups plain flour", 180, Unit.Gram)]
    [InlineData("1-1/2 cups plain flour", 180, Unit.Gram)]
    [InlineData("1 cup of milk", 235, Unit.Millilitre)]
    [InlineData("2 cups milk", 475, Unit.Millilitre)]
    [InlineData("8 oz butter", 225, Unit.Gram)]
    [InlineData("1 lb flour", 455, Unit.Gram)]
    [InlineData("1 lbs plain flour", 455, Unit.Gram)]
    [InlineData("1 stick butter", 115, Unit.Gram)]
    [InlineData("2 sticks of butter", 225, Unit.Gram)]
    public void Parse_UsUnit_BecomesMetric(string line, double amount, Unit unit)
    {
        var parsed = Parse(line);

        Assert.Equal((decimal)amount, parsed.Amount);
        Assert.Equal(unit, parsed.Unit);
        Assert.True(parsed.UsConverted);
        Assert.False(parsed.ToCheck);
        Assert.Null(parsed.Uk);
    }

    // A pint, quart, gallon or fluid ounce is also a UK unit with another size: the line keeps the US value, is marked and names the UK one.
    [Theory]
    [InlineData("1 pt milk", 475, UsUnit.Pint, 570)]
    [InlineData("1 pint milk", 475, UsUnit.Pint, 570)]
    [InlineData("1 1/4 pints milk", 590, UsUnit.Pint, 710)]
    [InlineData("1 pint/600ml milk", 475, UsUnit.Pint, 570)]
    [InlineData("1 qt milk", 945, UsUnit.Quart, 1135)]
    [InlineData("2 quarts milk", 1895, UsUnit.Quart, 2275)]
    [InlineData("1 gallon milk", 3785, UsUnit.Gallon, 4545)]
    [InlineData("1 gal milk", 3785, UsUnit.Gallon, 4545)]
    [InlineData("2 gallons of milk", 7570, UsUnit.Gallon, 9090)]
    [InlineData("4 fl oz milk", 120, UsUnit.FluidOunce, 115)]
    [InlineData("4 fluid ounces milk", 120, UsUnit.FluidOunce, 115)]
    [InlineData("1 fl oz milk", 30, UsUnit.FluidOunce, 28)]
    public void Parse_UsUnitWithAUkTwin_KeepsTheUsValueMarksTheLineAndGivesTheUkValue(string line, double amount, UsUnit us, double uk)
    {
        var parsed = Parse(line);

        Assert.Equal((decimal)amount, parsed.Amount);
        Assert.Equal(Unit.Millilitre, parsed.Unit);
        Assert.Equal(Milk, parsed.Ingredient?.Id);
        Assert.True(parsed.UsConverted);
        Assert.True(parsed.ToCheck);
        Assert.Equal(new UkValue(us, (decimal)uk), parsed.Uk);
    }

    [Theory]
    [InlineData("600ml/1 pint full-fat milk", 600, Unit.Millilitre)]
    [InlineData("568ml/1 pint milk", 568, Unit.Millilitre)]
    [InlineData("600ml/20fl oz milk", 600, Unit.Millilitre)]
    [InlineData("1.5 litres/2½ pints milk", 1.5, Unit.Litre)]
    [InlineData("1.5 litres/2 1/2 pints milk", 1.5, Unit.Litre)]
    public void Parse_MetricAmountFirst_IsNotMarked(string line, double amount, Unit unit)
    {
        var parsed = Parse(line);

        Assert.Equal((decimal)amount, parsed.Amount);
        Assert.Equal(unit, parsed.Unit);
        Assert.False(parsed.ToCheck);
        Assert.Null(parsed.Uk);
    }

    [Theory]
    [InlineData("300ml/½ pint milk", 300)]
    [InlineData("150ml/¼ pint milk", 150)]
    [InlineData("300ml/ 1/2 pint milk", 300)]
    public void Parse_FractionSignAfterTheSlash_IsRead(string line, double amount)
    {
        var parsed = Parse(line);

        Assert.Equal((decimal)amount, parsed.Amount);
        Assert.Equal(Unit.Millilitre, parsed.Unit);
        Assert.False(parsed.ToCheck);
        Assert.Null(parsed.Uk);
    }

    [Fact]
    public void Parse_QuarteredAfterAQuart_StaysANote()
    {
        var parsed = Parse("1 quart milk, quartered");

        Assert.Equal(945m, parsed.Amount);
        Assert.Equal("quartered", parsed.Note);
        Assert.Equal(UsUnit.Quart, parsed.Uk?.Unit);
    }

    [Theory]
    [InlineData("1 cup all-purpose flour")]
    [InlineData("1 cup All Purpose Flour")]
    public void Parse_UsNameOfACatalogueIngredient_FindsItAndUsesItsGramsPerCup(string line)
    {
        var parsed = Parse(line);

        Assert.Equal(Flour, parsed.Ingredient?.Id);
        Assert.Equal((120m, Unit.Gram), (parsed.Amount, parsed.Unit));
    }

    [Fact]
    public void Parse_UsNameWhoseCatalogueIngredientIsMissing_StaysAName()
    {
        // This catalogue has no flour.
        var parsed = new IngredientLineParser([new(Egg, "ei", "eieren", "egg", "eggs")], GramsPerCup, "en").Parse("1 cup all-purpose flour");

        Assert.Null(parsed.Ingredient);
        Assert.Equal("all-purpose flour", parsed.NewName);
    }

    [Fact]
    public void Parse_UsNameWithAnApostrophe_FindsTheCatalogueIngredient()
    {
        var parsed = new IngredientLineParser([new(20, "poedersuiker", null, "icing sugar", null)], GramsPerCup, "en").Parse("2 tbsp confectioners' sugar");

        Assert.Equal(20, parsed.Ingredient?.Id);
    }

    // Short names as the catalogue holds them: "flour" for plain flour, "kaas" for two cheeses.
    private static readonly IngredientName[] ShortNameCatalogue =
    [
        new(Flour, "bloem", null, "plain flour", null, ShortNames: "meel;flour;tarwebloem"),
        new(10, "poedersuiker", null, "icing sugar", null, ShortNames: "powdered sugar;confectioners sugar"),
        new(11, "geraspte kaas", null, "grated cheese", null, ShortNames: "kaas;cheese"),
        new(12, "parmezaanse kaas", null, "parmesan", null, ShortNames: "kaas;cheese;parmezaan"),
        new(13, "maïszetmeel", null, "cornflour", null, ShortNames: "cornstarch"),
        new(14, "zuivelspread", null, "dairy spread", null, ShortNames: "melk"),
        new(Milk, "melk", null, "milk", null),
    ];

    private static ParsedLine ParseWithShortNames(string line) =>
        new IngredientLineParser(ShortNameCatalogue, new Dictionary<int, int> { [Flour] = 120 }, "nl").Parse(line);

    [Theory]
    [InlineData("2 cups flour")]
    [InlineData("2 cups Meel")]
    [InlineData("2 cups all-purpose flour")]
    public void Parse_CupsOfAShortName_GivesTheCatalogueIngredientInGrams(string line)
    {
        var parsed = ParseWithShortNames(line);

        Assert.Equal(Flour, parsed.Ingredient?.Id);
        Assert.Equal((240m, Unit.Gram), (parsed.Amount, parsed.Unit));
        Assert.Equal("", parsed.NewName);
    }

    [Theory]
    [InlineData("1 cup powdered sugar", 10)]
    [InlineData("1 cup confectioners sugar", 10)]
    [InlineData("1 tbsp cornstarch", 13)]
    public void Parse_UsNameThatIsAShortName_GivesTheCatalogueIngredient(string line, int id)
    {
        Assert.Equal(id, ParseWithShortNames(line).Ingredient?.Id);
    }

    [Theory]
    [InlineData("100 g kaas")]
    [InlineData("100 g cheese")]
    public void Parse_ShortNameOfTwoIngredients_IsNotMatched(string line)
    {
        var parsed = ParseWithShortNames(line);

        Assert.Null(parsed.Ingredient);
        Assert.NotEqual("", parsed.NewName);
    }

    [Fact]
    public void Parse_ShortNameOfOneIngredientBesideSharedOnes_Matches()
    {
        Assert.Equal(12, ParseWithShortNames("1 parmezaan").Ingredient?.Id);
    }

    [Fact]
    public void Parse_CatalogueNameAndShortNameClash_TheCatalogueNameWins()
    {
        // "melk" is the name of milk and a short name of the dairy spread.
        Assert.Equal(Milk, ParseWithShortNames("1 dl melk").Ingredient?.Id);
    }

    [Fact]
    public void Parse_CupOfAnIngredientWithoutGramsPerCup_IsMillilitres()
    {
        // Butter has a value here; salt has none.
        var butter = Parse("1 cup butter");
        var salt = Parse("1 cup salt");

        Assert.Equal((Unit.Gram, 225m), (butter.Unit, butter.Amount));
        Assert.Equal((Unit.Millilitre, 235m), (salt.Unit, salt.Amount));
    }

    [Fact]
    public void Parse_StickOfSomethingElse_IsACount()
    {
        var parsed = Parse("1 stick cinnamon");

        Assert.Equal(1m, parsed.Amount);
        Assert.Equal(Unit.None, parsed.Unit);
        Assert.Equal("stick cinnamon", parsed.NewName);
        Assert.False(parsed.UsConverted);
    }

    [Theory]
    [InlineData("200 g")]
    [InlineData("0 g bloem")]
    [InlineData("1/0 el zout")]
    [InlineData("1,2,3 el zout")]
    [InlineData("1 to ... g koude boter")]
    [InlineData("1 tot ... g koude boter")]
    [InlineData("1 to... g koude boter")]
    [InlineData("1 to tot ... g koude boter")]
    [InlineData("1 to - ... g koude boter")]
    [InlineData("1 - to ... g koude boter")]
    [InlineData("1-2 to ... g koude boter")]
    [InlineData("1,... g koude boter")]
    [InlineData("1 x... g koude boter")]
    [InlineData("1 t/m ... g koude boter")]
    [InlineData("1 en ... g koude boter")]
    [InlineData("1 and ... g koude boter")]
    [InlineData("")]
    [InlineData("2000 dl melk")]
    [InlineData("9000 cups milk")]
    public void Parse_LineItCannotReadWhole_KeepsItsTextAndIsMarkedToCheck(string line)
    {
        var parsed = Parse(line);

        Assert.True(parsed.ToCheck);
        Assert.Null(parsed.Amount);
        Assert.Equal(Unit.None, parsed.Unit);
        Assert.Null(parsed.Ingredient);
        Assert.Equal(line.Trim(), parsed.NewName);
    }

    [Theory]
    [InlineData("2 (…) zout", 2)]
    [InlineData("1 (... g) zout", 1)]
    public void Parse_GapInABracket_KeepsTheAmount(string line, int amount)
    {
        var parsed = Parse(line);

        Assert.Equal(amount, parsed.Amount);
        Assert.NotNull(parsed.Ingredient);
        Assert.True(parsed.ToCheck);
    }

    [Theory]
    [InlineData("200 g ...")]
    [InlineData("200 g …")]
    public void Parse_GapInsteadOfAName_KeepsTheLineToCheckWithTheGapVisible(string line)
    {
        var parsed = Parse(line);

        Assert.True(parsed.ToCheck);
        Assert.Null(parsed.Amount);
        Assert.Null(parsed.Ingredient);
        Assert.Equal("200 g ...", parsed.NewName);
    }

    [Theory]
    [InlineData("200 g volkoren ...", "volkoren ...", "")]
    [InlineData("200 g bloem …", "bloem ...", "")]
    [InlineData("200 g volkoren ... meel", "volkoren ... meel", "")]
    [InlineData("200 g bloem, ...", "", "...")]
    public void Parse_GapInOrAfterTheName_StaysAndIsMarkedToCheck(string line, string name, string note)
    {
        var parsed = Parse(line);

        Assert.Equal(200, parsed.Amount);
        Assert.Equal(name, parsed.NewName);
        Assert.Equal(note, parsed.Note);
        Assert.True(parsed.ToCheck);
    }

    [Theory]
    [InlineData("... g bloem")]
    [InlineData("… g bloem")]
    public void Parse_GapWhereTheAmountStands_KeepsTheIngredientAndTheGapInTheNote(string line)
    {
        var parsed = Parse(line);

        Assert.Null(parsed.Amount);
        Assert.Equal(Unit.Gram, parsed.Unit);
        Assert.Equal(Flour, parsed.Ingredient?.Id);
        Assert.Equal("", parsed.NewName);
        Assert.Equal("...", parsed.Note);
        Assert.True(parsed.ToCheck);
    }

    [Fact]
    public void Parse_GapWhereTheAmountStands_WithANote_KeepsBothInTheNote()
    {
        var parsed = Parse("... g bloem, gezeefd");

        Assert.Equal(Flour, parsed.Ingredient?.Id);
        Assert.Equal("..., gezeefd", parsed.Note);
    }

    [Theory]
    [InlineData("... cup bloem", "... cup", Flour)]
    [InlineData("… cup bloem", "... cup", Flour)]
    [InlineData("... dl melk", "... dl", Milk)]
    public void Parse_GapWhereTheAmountStands_WithAUnitThatConverts_KeepsTheWordInTheNoteAndNoUnit(string line, string note, int ingredient)
    {
        var parsed = Parse(line);

        Assert.Null(parsed.Amount);
        Assert.Equal(Unit.None, parsed.Unit);
        Assert.Equal(ingredient, parsed.Ingredient?.Id);
        Assert.Equal("", parsed.NewName);
        Assert.Equal(note, parsed.Note);
        Assert.True(parsed.ToCheck);
        Assert.False(parsed.UsConverted);
    }

    [Theory]
    [InlineData("...")]
    [InlineData("…")]
    public void Parse_OnlyAGap_IsALineToCheckWithTheGapAsItsName(string line)
    {
        var parsed = Parse(line);

        Assert.True(parsed.ToCheck);
        Assert.Null(parsed.Amount);
        Assert.Null(parsed.Ingredient);
        Assert.Equal("...", parsed.NewName);
    }

    [Fact]
    public void Parse_NeverGivesAnImperialUnit()
    {
        foreach (var line in new[] { "1 cup milk", "2 oz butter", "1 lb flour", "3 fl oz milk", "1 stick butter" })
        {
            var unit = Parse(line).Unit;
            Assert.Contains(unit, new[] { Unit.Gram, Unit.Millilitre });
        }
    }

    [Fact]
    public void Parse_NameInEitherLanguage_MatchesTheIngredient()
    {
        Assert.Equal(Flour, Parse("200 g bloem").Ingredient?.Id);
        Assert.Equal(Flour, Parse("200 g PLAIN  flour").Ingredient?.Id);
        Assert.Equal(Onion, Parse("2 uien").Ingredient?.Id);
        Assert.Equal(Onion, Parse("1 onion").Ingredient?.Id);
    }
}
