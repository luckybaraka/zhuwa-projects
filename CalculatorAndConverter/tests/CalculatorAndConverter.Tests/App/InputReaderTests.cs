using CalculatorAndConverter.App;
using static CalculatorAndConverter.Tests.App.Typed;

namespace CalculatorAndConverter.Tests.App;

public sealed class InputReaderTests : IDisposable
{
    private readonly StringWriter _screen = new();

    public void Dispose() => _screen.Dispose();

    // The user "types" these lines, one per Enter press. After the last one, input is closed.
    private InputReader Typing(params string[] lines) =>
        new(new StringReader(Keystrokes(lines)), _screen);

    private int Count(string text) =>
        _screen.ToString().Split(text).Length - 1;

    [Fact]
    public void ReadMenuChoice_ValidChoice_ReturnsItWithoutComplaint()
    {
        Assert.Equal(2, Typing("2").ReadMenuChoice("Pick: ", 1, 4));

        Assert.Equal("Pick: ", _screen.ToString());
    }

    [Fact]
    public void ReadMenuChoice_InvalidThenValid_ExplainsAndAsksAgain()
    {
        int choice = Typing("0", "5", "two", "", "3").ReadMenuChoice("Pick: ", 1, 4);

        Assert.Equal(3, choice);
        Assert.Equal(4, Count("Please enter a whole number between 1 and 4."));
        Assert.Equal(5, Count("Pick: "));
    }

    [Theory]
    [InlineData(" 2 ")]
    [InlineData("2\t")]
    public void ReadMenuChoice_SurroundingWhitespace_IsIgnored(string typed)
    {
        Assert.Equal(2, Typing(typed).ReadMenuChoice("Pick: ", 1, 4));
    }

    [Fact]
    public void ReadDouble_InvalidThenValid_ReturnsNumber()
    {
        double value = Typing("abc", "1,5", "NaN", "-2.5").ReadDouble("Number: ");

        Assert.Equal(-2.5, value);
        Assert.Equal(3, Count("That is not a valid number. Please try again."));
    }

    [Fact]
    public void ReadLine_AnyText_ReturnsItUnchanged()
    {
        Assert.Equal("  2 + 2 ", Typing("  2 + 2 ").ReadLine("Expression: "));
    }

    [Fact]
    public void ReadNumbers_BlankAfterEnough_ReturnsNumbersInOrder()
    {
        IReadOnlyList<double> numbers = Typing("4", "1.5", "-2", "").ReadNumbers("Enter:", 2);

        Assert.Equal([4, 1.5, -2], numbers);
        Assert.Contains("  Number 4 (blank to finish): ", _screen.ToString(), StringComparison.Ordinal);
    }

    [Fact]
    public void ReadNumbers_BlankTooEarly_AsksForMore()
    {
        IReadOnlyList<double> numbers = Typing("", "7", "   ", "8", "").ReadNumbers("Enter:", 2);

        Assert.Equal([7, 8], numbers);
        Assert.Equal(2, Count("Please enter at least 2 numbers."));
    }

    [Fact]
    public void ReadNumbers_InvalidEntry_IsSkippedNotCounted()
    {
        IReadOnlyList<double> numbers = Typing("1", "x", "2", "").ReadNumbers("Enter:", 2);

        Assert.Equal([1, 2], numbers);
        Assert.Equal(2, Count("  Number 2 (blank to finish): "));
    }

    [Fact]
    public void ReadPositiveDecimal_ZeroNegativeOrText_AsksAgain()
    {
        decimal amount = Typing("0", "-10", "ten", "250.75").ReadPositiveDecimal("Amount: ");

        Assert.Equal(250.75m, amount);
        Assert.Equal(3, Count("Please enter a number greater than zero."));
    }

    // Without this, closing input (Ctrl+Z, or a piped file ending) would re-prompt forever.
    [Fact]
    public void EveryRead_InputClosed_ThrowsInputCancelledException()
    {
        Assert.Throws<InputCancelledException>(() => Typing().ReadMenuChoice("Pick: ", 1, 4));
        Assert.Throws<InputCancelledException>(() => Typing("bad").ReadDouble("Number: "));
        Assert.Throws<InputCancelledException>(() => Typing().ReadLine("Expression: "));
        Assert.Throws<InputCancelledException>(() => Typing("1").ReadNumbers("Enter:", 2));
        Assert.Throws<InputCancelledException>(() => Typing("0").ReadPositiveDecimal("Amount: "));
    }
}
