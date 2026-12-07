using RSipe.Lib.Statistics;

namespace RSipe.Lib.Tests.Statistics;

public sealed class MedianTests
{
    [Fact]
    public void Of_NoValues_ReturnsNull()
    {
        var median = Median.Of([]);

        Assert.Null(median);
    }

    [Fact]
    public void Of_OneValue_ReturnsThatValue()
    {
        var median = Median.Of([412.5]);

        Assert.Equal(412.5, median);
    }

    [Fact]
    public void Of_OddCount_ReturnsMiddleValueAfterSorting()
    {
        var median = Median.Of([530, 410, 480, 1200, 450]);

        Assert.Equal(480, median);
    }

    [Fact]
    public void Of_EvenCount_ReturnsMeanOfTwoMiddleValues()
    {
        var median = Median.Of([400, 600, 450, 500]);

        Assert.Equal(475, median);
    }
}
