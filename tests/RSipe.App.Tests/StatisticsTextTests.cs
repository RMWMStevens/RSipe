using System.Globalization;
using Microsoft.Extensions.Localization;
using RSipe.App.Tests.Support;
using RSipe.Client.Components;
using RSipe.Client.Resources;
using RSipe.Lib.Globalization;

namespace RSipe.App.Tests;

// The amounts of the Statistics page in both languages.
public sealed class StatisticsTextTests
{
    [Theory]
    [InlineData("en", 0, "About €0", "0", 0)]
    [InlineData("en", 1, "Less than €1", "<1", 1)]
    [InlineData("en", 99, "Less than €1", "<1", 1)]
    [InlineData("en", 100, "About €1", "1", 1)]
    [InlineData("en", 1449, "About €14", "14", 14)]
    [InlineData("en", 1450, "About €15", "15", 15)]
    [InlineData("nl", 0, "Ongeveer € 0", "0", 0)]
    [InlineData("nl", 50, "Minder dan € 1", "<1", 1)]
    [InlineData("nl", 123400, "Ongeveer € 1.234", "1234", 1234)]
    public void Amounts_AreWholeEuros(string language, int cents, string now, string column, int height)
    {
        var previous = CultureInfo.CurrentCulture;
        try
        {
            CultureInfo.CurrentCulture = language == "nl" ? AppCultures.Dutch() : AppCultures.English();

            Assert.Equal(now, StatisticsText.SavedNow(new Words(language == "nl" ? "StatisticsStrings.nl.resx" : "StatisticsStrings.resx"), cents));
            Assert.Equal(column, StatisticsText.SavedColumn(cents));
            Assert.Equal(height, StatisticsText.Whole(cents));
        }
        finally
        {
            CultureInfo.CurrentCulture = previous;
        }
    }

    private sealed class Words(string file) : IStringLocalizer<StatisticsStrings>
    {
        private readonly Dictionary<string, string> _texts = ResourceTexts.Read(file);

        public LocalizedString this[string name] => new(name, _texts[name]);

        public LocalizedString this[string name, params object[] arguments] => new(name, string.Format(_texts[name], arguments));

        public IEnumerable<LocalizedString> GetAllStrings(bool includeParentCultures) => [];
    }
}
