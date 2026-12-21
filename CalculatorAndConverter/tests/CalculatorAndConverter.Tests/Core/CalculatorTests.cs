using CalculatorAndConverter.Core;

namespace CalculatorAndConverter.Tests.Core;

public class CalculatorTests
{
    [Theory]
    [InlineData(2, 3, 5)]
    [InlineData(-4, 4, 0)]
    [InlineData(-5, -6, -11)]
    [InlineData(0.5, 0.25, 0.75)]
    public void Add_TwoNumbers_ReturnsSum(double a, double b, double expected)
    {
        Assert.Equal(expected, Calculator.Add(a, b));
    }

    [Theory]
    [InlineData(10, 4, 6)]
    [InlineData(0, 7, -7)]
    [InlineData(-3, -3, 0)]
    public void Subtract_TwoNumbers_ReturnsDifference(double a, double b, double expected)
    {
        Assert.Equal(expected, Calculator.Subtract(a, b));
    }

    [Theory]
    [InlineData(3, 4, 12)]
    [InlineData(-2, 5, -10)]
    [InlineData(-2, -5, 10)]
    [InlineData(6, 0, 0)]
    public void Multiply_TwoNumbers_ReturnsProduct(double a, double b, double expected)
    {
        Assert.Equal(expected, Calculator.Multiply(a, b));
    }

    [Theory]
    [InlineData(10, 2, 5)]
    [InlineData(-9, 3, -3)]
    [InlineData(1, 4, 0.25)]
    [InlineData(0, 5, 0)]
    public void Divide_TwoNumbers_ReturnsQuotient(double a, double b, double expected)
    {
        Assert.Equal(expected, Calculator.Divide(a, b));
    }

    [Fact]
    public void Divide_ByZero_ThrowsDivideByZeroException()
    {
        var ex = Assert.Throws<DivideByZeroException>(() => Calculator.Divide(1, 0));

        Assert.Equal("Cannot divide by zero.", ex.Message);
    }

    [Fact]
    public void Add_ManyNumbers_ReturnsRunningSum()
    {
        Assert.Equal(14, Calculator.Add([2, 3, 4, 5]));
    }

    [Fact]
    public void Subtract_ManyNumbers_SubtractsLeftToRight()
    {
        Assert.Equal(85, Calculator.Subtract([100, 10, 5]));
    }

    [Fact]
    public void Multiply_ManyNumbers_ReturnsRunningProduct()
    {
        Assert.Equal(24, Calculator.Multiply([2, 3, 4]));
    }

    [Fact]
    public void Divide_ManyNumbers_DividesLeftToRight()
    {
        Assert.Equal(5, Calculator.Divide([100, 4, 5]));
    }

    [Fact]
    public void Add_SingleNumber_ReturnsThatNumber()
    {
        Assert.Equal(7, Calculator.Add([7]));
    }

    [Fact]
    public void Divide_ZeroAmongManyNumbers_ThrowsDivideByZeroException()
    {
        Assert.Throws<DivideByZeroException>(() => Calculator.Divide([10, 0, 2]));
    }

    [Fact]
    public void Add_EmptyList_ThrowsArgumentException()
    {
        Assert.Throws<ArgumentException>(() => Calculator.Add([]));
    }

    [Fact]
    public void Add_NullList_ThrowsArgumentException()
    {
        Assert.Throws<ArgumentException>(() => Calculator.Add(null!));
    }

    // Before the fix these returned double.PositiveInfinity, which the app printed as "∞".
    [Fact]
    public void Multiply_ResultTooLargeForDouble_ThrowsOverflowException()
    {
        var ex = Assert.Throws<OverflowException>(() => Calculator.Multiply(double.MaxValue, 2));

        Assert.Equal("The result is too large to calculate.", ex.Message);
    }

    [Fact]
    public void Add_ManyNumbersOverflowing_ThrowsOverflowException()
    {
        Assert.Throws<OverflowException>(() => Calculator.Add([double.MaxValue, double.MaxValue]));
    }

    [Fact]
    public void Divide_TinyDivisorOverflowing_ThrowsOverflowException()
    {
        Assert.Throws<OverflowException>(() => Calculator.Divide(1e300, 1e-300));
    }

    [Fact]
    public void Subtract_NegativeOverflow_ThrowsOverflowException()
    {
        Assert.Throws<OverflowException>(() => Calculator.Subtract(-double.MaxValue, double.MaxValue));
    }
}
