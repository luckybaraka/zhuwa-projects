using CalculatorAndConverter.Core;

namespace CalculatorAndConverter.Tests.Core;

public class DistanceConverterTests
{
    [Theory]
    [InlineData(10, 6.21371)]
    [InlineData(1, 0.621371)]
    [InlineData(0, 0)]
    [InlineData(-5, -3.106855)]
    public void KilometresToMiles_Distance_ReturnsMiles(double kilometres, double expected)
    {
        Assert.Equal(expected, DistanceConverter.KilometresToMiles(kilometres), 6);
    }

    [Theory]
    [InlineData(10, 16.0934)]
    [InlineData(0, 0)]
    [InlineData(26.2188, 42.195)]
    public void MilesToKilometres_Distance_ReturnsKilometres(double miles, double expected)
    {
        Assert.Equal(expected, DistanceConverter.MilesToKilometres(miles), 3);
    }

    [Theory]
    [InlineData(42.195)]
    [InlineData(0.001)]
    [InlineData(40075)]
    public void KilometresToMilesAndBack_AnyDistance_ReturnsOriginalValue(double kilometres)
    {
        double result = DistanceConverter.MilesToKilometres(DistanceConverter.KilometresToMiles(kilometres));

        Assert.Equal(kilometres, result, 6);
    }
}
