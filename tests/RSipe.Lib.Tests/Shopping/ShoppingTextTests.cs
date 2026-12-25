using RSipe.Lib.Recipes;
using RSipe.Lib.Shopping;

namespace RSipe.Lib.Tests.Shopping;

public sealed class ShoppingTextTests
{
    private const char RecordSeparator = '\u001E';
    private const char FieldSeparator = '\u001F';

    [Fact]
    public void EncodeDecode_AList_GivesTheSameList()
    {
        var list = new ShoppingList([new ShoppingPick(3, 4), new ShoppingPick(12, 6)], [7, 9]);

        var back = ShoppingText.Decode(ShoppingText.Encode(list));

        Assert.Equal(list.Picks, back.Picks);
        Assert.Equal(list.MovedStaples, back.MovedStaples);
    }

    [Fact]
    public void EncodeDecode_AnEmptyList_StaysEmpty()
    {
        var back = ShoppingText.Decode(ShoppingText.Encode(new ShoppingList()));

        Assert.Empty(back.Picks);
        Assert.Empty(back.MovedStaples);
    }

    [Fact]
    public void Encode_IsPlainTextWithAVersion()
    {
        var text = ShoppingText.Encode(new ShoppingList([new ShoppingPick(3, 4)], [7]));

        Assert.Equal($"v1{RecordSeparator}7{RecordSeparator}3{FieldSeparator}4", text);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("v2\u001E\u001E3\u001F4")]
    [InlineData("nonsense")]
    [InlineData("v1")]
    public void Decode_MissingOtherVersionOrDamagedText_GivesAnEmptyList(string? text)
    {
        var list = ShoppingText.Decode(text);

        Assert.Empty(list.Picks);
        Assert.Empty(list.MovedStaples);
    }

    [Fact]
    public void EncodeDecode_HalfABatch_KeepsTheHalfWithAFullStop()
    {
        var list = new ShoppingList([new ShoppingPick(3, 12.5m), new ShoppingPick(4, 50m)], []);

        var text = ShoppingText.Encode(list);

        Assert.Equal($"v1{RecordSeparator}{RecordSeparator}3{FieldSeparator}12.5{RecordSeparator}4{FieldSeparator}50", text);
        Assert.Equal(list.Picks, ShoppingText.Decode(text).Picks);
    }

    [Fact]
    public void Decode_ServingsUnreadableOrOutOfRange_LeaveTheRecordOut()
    {
        var text = string.Join(RecordSeparator, "v1", "", $"3{FieldSeparator}0.4", $"4{FieldSeparator}1001", $"5{FieldSeparator}1e1", $"6{FieldSeparator}0.5");

        Assert.Equal([new ShoppingPick(6, 0.5m)], ShoppingText.Decode(text).Picks);
    }

    [Fact]
    public void Encode_ADefaultPick_KeepsTwoFields_AnyOtherPickGetsFive()
    {
        var list = new ShoppingList(
            [new ShoppingPick(3, 4), new ShoppingPick(4, 2, 2, "Vegan"), new ShoppingPick(5, 2, null, null, true), new ShoppingPick(6, 2, RecipeVariations.Original, null, true), new ShoppingPick(7, 2, -9)], []);

        var text = ShoppingText.Encode(list);

        var fields = text.Split(RecordSeparator).Skip(2).Select(record => record.Split(FieldSeparator)).ToList();
        Assert.Equal([2, 5, 5, 5, 5], fields.Select(record => record.Length));
        Assert.Equal(["4", "2", "2", "Vegan", "0"], fields[1]);
        Assert.Equal(["5", "2", "", "", "1"], fields[2]);
        Assert.Equal(["6", "2", "0", "", "1"], fields[3]);
        Assert.Equal(["7", "2", "-9", "", "0"], fields[4]);
        Assert.Equal(list.Picks, ShoppingText.Decode(text).Picks);
    }

    [Fact]
    public void Decode_ARecordFromBeforeVariations_ReadsAsAsTheRecipeOpens_WithSwapsOn()
    {
        var pick = Assert.Single(ShoppingText.Decode($"v1{RecordSeparator}{RecordSeparator}3{FieldSeparator}4").Picks);

        Assert.Equal((null, null, false), (pick.Variation, pick.VariationName, pick.SwapsOff));
    }

    [Fact]
    public void Decode_ARecordWithABrokenVariationField_IsLeftOut_TheOthersStay()
    {
        var text = string.Join(RecordSeparator, "v1", "",
            $"3{FieldSeparator}4{FieldSeparator}x{FieldSeparator}{FieldSeparator}0",
            $"4{FieldSeparator}4{FieldSeparator}{FieldSeparator}{FieldSeparator}2",
            $"5{FieldSeparator}4{FieldSeparator}1{FieldSeparator}Vegan",
            $"6{FieldSeparator}4{FieldSeparator}99{FieldSeparator}{FieldSeparator}0",
            $"7{FieldSeparator}4{FieldSeparator}1{FieldSeparator}{new string('x', RecipeRules.VariationNameMax + 1)}{FieldSeparator}0",
            $"8{FieldSeparator}4{FieldSeparator}1{FieldSeparator}Vegan{FieldSeparator}0");

        Assert.Equal([new ShoppingPick(8, 4, 1, "Vegan")], ShoppingText.Decode(text).Picks);
    }

    [Fact]
    public void Decode_ANameOnAnythingButAnAuthorsVariation_IsDropped()
    {
        var text = $"v1{RecordSeparator}{RecordSeparator}3{FieldSeparator}4{FieldSeparator}-2{FieldSeparator}Bo's{FieldSeparator}0";

        Assert.Equal([new ShoppingPick(3, 4, -2)], ShoppingText.Decode(text).Picks);
    }

    [Fact]
    public void Encode_AVariationNameWithASeparator_StaysOneRecord()
    {
        var list = new ShoppingList([new ShoppingPick(3, 4, 1, $"Va{FieldSeparator}gan{RecordSeparator}"), new ShoppingPick(4, 2)], []);

        var back = ShoppingText.Decode(ShoppingText.Encode(list));

        Assert.Equal([new ShoppingPick(3, 4, 1, "Va gan "), new ShoppingPick(4, 2)], back.Picks);
    }

    [Fact]
    public void Encode_KeepsOnlyTheVariationAndTheSwapsFlag_NoRuleSwapOrLine()
    {
        var text = ShoppingText.Encode(new ShoppingList([new ShoppingPick(3, 4, 1, "Vegan", true)], []));

        Assert.Equal($"v1{RecordSeparator}{RecordSeparator}3{FieldSeparator}4{FieldSeparator}1{FieldSeparator}Vegan{FieldSeparator}1", text);
    }

    [Fact]
    public void EncodeDecode_AShoppingDay_IsASixthField()
    {
        var list = new ShoppingList([new ShoppingPick(3, 4, ShoppingDay: new DateOnly(2026, 12, 14))], []);

        var text = ShoppingText.Encode(list);

        Assert.Equal(
            $"v1{RecordSeparator}{RecordSeparator}3{FieldSeparator}4{FieldSeparator}{FieldSeparator}{FieldSeparator}0{FieldSeparator}2026-12-14", text);
        Assert.Equal(list.Picks, ShoppingText.Decode(text).Picks);
    }

    // A list kept by the release before has records of 2 and 5 fields.
    [Fact]
    public void Decode_RecordsWithoutADay_ReadAsBefore_AndABadDayLeavesItsRecordOut()
    {
        var text = string.Join(
            RecordSeparator,
            "v1",
            "",
            $"3{FieldSeparator}4",
            $"5{FieldSeparator}2{FieldSeparator}1{FieldSeparator}Vegan{FieldSeparator}1",
            $"7{FieldSeparator}2{FieldSeparator}{FieldSeparator}{FieldSeparator}0{FieldSeparator}14-12-2026");

        Assert.Equal([new ShoppingPick(3, 4), new ShoppingPick(5, 2, 1, "Vegan", true)], ShoppingText.Decode(text).Picks);
    }

    [Fact]
    public void Decode_ADamagedRecord_TakesNoOtherAlong()
    {
        var text = string.Join(RecordSeparator, "v1", "7,x,9", $"3{FieldSeparator}4", "broken", $"5{FieldSeparator}-1", $"8{FieldSeparator}2");

        var list = ShoppingText.Decode(text);

        Assert.Equal([new ShoppingPick(3, 4), new ShoppingPick(8, 2)], list.Picks);
        Assert.Equal([7, 9], list.MovedStaples);
    }
}
