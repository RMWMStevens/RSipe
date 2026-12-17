using RSipe.Lib.Import;

namespace RSipe.Lib.Tests.Import;

public sealed class TemperatureTextTests
{
    [Theory]
    [InlineData("Bake at 350°F for 20 minutes.", "Bake at 175 °C for 20 minutes.", 1)]
    [InlineData("Preheat the oven to 400 °F.", "Preheat the oven to 205 °C.", 1)]
    [InlineData("Heat to 375 degrees F.", "Heat to 190 °C.", 1)]
    [InlineData("Heat to 425 degrees Fahrenheit.", "Heat to 220 °C.", 1)]
    [InlineData("From 325°F to 350° F.", "From 165 °C to 175 °C.", 2)]
    [InlineData("Bake at 350-375°F for 20 minutes.", "Bake at 175-190 °C for 20 minutes.", 1)]
    [InlineData("Heat oil to 350 to 375 degrees F.", "Heat oil to 175 to 190 °C.", 1)]
    [InlineData("Bake at 350 – 375 °F.", "Bake at 175 – 190 °C.", 1)]
    [InlineData("Bake between 325 and 350°F.", "Bake between 165 and 175 °C.", 1)]
    [InlineData("Bak tussen 325 en 350°F.", "Bak tussen 165 en 175 °C.", 1)]
    [InlineData("Step 2 - 350°F for 20 minutes.", "Step 2 - 175 °C for 20 minutes.", 1)]
    [InlineData("Bake at 350F for 20 minutes.", "Bake at 175 °C for 20 minutes.", 1)]
    [InlineData("Oven 400 F.", "Oven 205 °C.", 1)]
    [InlineData("Bake 350-375F.", "Bake 175-190 °C.", 1)]
    [InlineData("Add 100 F fresh herbs", "Add 100 F fresh herbs", 0)]
    [InlineData("Use 300Fresh herbs", "Use 300Fresh herbs", 0)]
    [InlineData("Let rise in a warm place (75-80°F) for 1 hour.", "Let rise in a warm place (24-27 °C) for 1 hour.", 1)]
    [InlineData("Proof at 75 to 80 degrees F.", "Proof at 24 to 27 °C.", 1)]
    [InlineData("Proof between 75 and 80°F.", "Proof between 24 and 27 °C.", 1)]
    [InlineData("Lower the oven from 425 to 350°F.", "Lower the oven from 220 to 175 °C.", 1)]
    [InlineData("Bake at 350 or 375°F.", "Bake at 175 or 190 °C.", 1)]
    [InlineData("Heat to 234-240°F.", "Heat to 110-115 °C.", 1)]
    [InlineData("Freeze at -4°F.", "Freeze at -20 °C.", 1)]
    [InlineData("Freeze at –4°F.", "Freeze at -20 °C.", 1)]
    [InlineData("Freeze at −4°F.", "Freeze at -20 °C.", 1)]
    [InlineData("Freeze (-4°F) overnight.", "Freeze (-20 °C) overnight.", 1)]
    [InlineData("Heat from 350° to 375°F.", "Heat from 175 to 190 °C.", 1)]
    [InlineData("Stap 3 tot 350°F.", "Stap 3 tot 175 °C.", 1)]
    [InlineData("Bak 30 tot 40 minuten.", "Bak 30 tot 40 minuten.", 0)]
    [InlineData("Verwarm op 180 °C voor.", "Verwarm op 180 °C voor.", 0)]
    [InlineData("Add 2 cups of flour.", "Add 2 cups of flour.", 0)]
    [InlineData("Use 100°Fresh herbs", "Use 100°Fresh herbs", 0)]
    public void ToCelsius_TurnsFahrenheitIntoCelsius(string text, string expected, int count)
    {
        Assert.Equal(expected, TemperatureText.ToCelsius(text, out var converted));
        Assert.Equal(count, converted);
    }

    [Theory]
    [InlineData(350, 175)]
    [InlineData(325, 165)]
    [InlineData(450, 230)]
    [InlineData(212, 100)]
    [InlineData(32, 0)]
    public void Celsius_RoundsToTheNearestFive(int fahrenheit, int celsius)
    {
        Assert.Equal(celsius, TemperatureText.Celsius(fahrenheit));
    }
}
