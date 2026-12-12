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
    public void Decode_ADamagedRecord_TakesNoOtherAlong()
    {
        var text = string.Join(RecordSeparator, "v1", "7,x,9", $"3{FieldSeparator}4", "broken", $"5{FieldSeparator}-1", $"8{FieldSeparator}2");

        var list = ShoppingText.Decode(text);

        Assert.Equal([new ShoppingPick(3, 4), new ShoppingPick(8, 2)], list.Picks);
        Assert.Equal([7, 9], list.MovedStaples);
    }
}
