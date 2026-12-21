using CalculatorAndConverter.Core;

namespace CalculatorAndConverter.Tests.Core;

public class TemperatureConverterTests
{
    [Theory]
    [InlineData(0, 32)]       // water freezes
    [InlineData(100, 212)]    // water boils
    [InlineData(-40, -40)]    // the two scales meet
    [InlineData(37, 98.6)]    // body temperature
    [InlineData(-273.15, -459.67)] // absolute zero
    public void CelsiusToFahrenheit_KnownPoint_ReturnsFahrenheit(double celsius, double expected)
    {
        Assert.Equal(expected, TemperatureConverter.CelsiusToFahrenheit(celsius), 6);
    }

    [Theory]
    [InlineData(32, 0)]
    [InlineData(212, 100)]
    [InlineData(-40, -40)]
    [InlineData(98.6, 37)]
    public void FahrenheitToCelsius_KnownPoint_ReturnsCelsius(double fahrenheit, double expected)
    {
        Assert.Equal(expected, TemperatureConverter.FahrenheitToCelsius(fahrenheit), 6);
    }

    [Theory]
    [InlineData(21.5)]
    [InlineData(-17.8)]
    public void CelsiusToFahrenheitAndBack_AnyTemperature_ReturnsOriginalValue(double celsius)
    {
        double result = TemperatureConverter.FahrenheitToCelsius(TemperatureConverter.CelsiusToFahrenheit(celsius));

        Assert.Equal(celsius, result, 10);
    }
}
