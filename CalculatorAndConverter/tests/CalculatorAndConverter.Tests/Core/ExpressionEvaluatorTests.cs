using CalculatorAndConverter.Core;

namespace CalculatorAndConverter.Tests.Core;

public class ExpressionEvaluatorTests
{
    [Theory]
    [InlineData("2 + 3", 5)]
    [InlineData("10 - 4", 6)]
    [InlineData("2 * 4 - 3 / 5", 7.4)]       // (2*4) - (3/5) = 8 - 0.6
    [InlineData("2 + 3 * 4", 14)]            // precedence: * before +
    [InlineData("10 / 2 / 5", 1)]            // left-to-right
    [InlineData("10 - 2 - 3", 5)]            // left-to-right, not 10 - (2 - 3)
    [InlineData("1.5 + 2.5", 4)]             // decimals
    [InlineData(".5 + 1", 1.5)]              // leading decimal point
    [InlineData("  2  +  2  ", 4)]           // whitespace is ignored
    [InlineData("2+2", 4)]                   // no whitespace needed
    [InlineData("42", 42)]                   // a lone number
    public void Evaluate_ValidExpression_RespectsPrecedenceAndOrder(string expression, double expected)
    {
        Assert.Equal(expected, ExpressionEvaluator.Evaluate(expression), precision: 10);
    }

    [Theory]
    [InlineData("-5 + 2", -3)]               // leading unary minus
    [InlineData("3 - -2", 5)]                // unary minus after an operator
    [InlineData("2 * -3", -6)]
    [InlineData("--4", 4)]                   // double negation
    [InlineData("+7", 7)]                    // unary plus
    public void Evaluate_UnarySigns_AppliesThem(string expression, double expected)
    {
        Assert.Equal(expected, ExpressionEvaluator.Evaluate(expression), precision: 10);
    }

    [Theory]
    [InlineData("(2 + 3) * 4", 20)]
    [InlineData("2 * (3 + 4)", 14)]
    [InlineData("((1 + 2) * (3 + 4))", 21)]
    [InlineData("-(2 + 3)", -5)]
    [InlineData("( ( 7 ) )", 7)]
    public void Evaluate_Parentheses_AreEvaluatedFirst(string expression, double expected)
    {
        Assert.Equal(expected, ExpressionEvaluator.Evaluate(expression), precision: 10);
    }

    [Theory]
    [InlineData("1 / 0")]
    [InlineData("1 / (2 - 2)")]
    [InlineData("5 / 0.0")]
    public void Evaluate_DivisionByZero_ThrowsDivideByZeroException(string expression)
    {
        Assert.Throws<DivideByZeroException>(() => ExpressionEvaluator.Evaluate(expression));
    }

    [Fact]
    public void Evaluate_ResultTooLargeForDouble_ThrowsOverflowException()
    {
        string huge = new('9', 400);

        Assert.Throws<OverflowException>(() => ExpressionEvaluator.Evaluate($"{huge} * 2"));
    }

    [Theory]
    [InlineData("", "empty")]
    [InlineData("   ", "empty")]
    [InlineData("2 +", "ended early")]              // trailing operator
    [InlineData("2 + + 3 4", "Unexpected character '4'")] // dangling number
    [InlineData("(2 + 3", "closing parenthesis")]   // unbalanced parenthesis
    [InlineData("2 + 3)", "Unexpected character ')'")]
    [InlineData("()", "Unexpected character ')'")]
    [InlineData("2 $ 3", "Unexpected character '$'")]
    [InlineData("abc", "Unexpected character 'a'")]
    [InlineData("1..2", "'1..2' is not a valid number")]
    [InlineData("2(3)", "Unexpected character '('")] // no implicit multiplication
    [InlineData("2 ^ 3", "Unexpected character '^'")] // powers are not supported
    [InlineData("1,5 + 1", "Unexpected character ','")]
    public void Evaluate_InvalidExpression_ThrowsFormatExceptionNamingTheProblem(string expression, string expectedMessagePart)
    {
        var ex = Assert.Throws<FormatException>(() => ExpressionEvaluator.Evaluate(expression));

        Assert.Contains(expectedMessagePart, ex.Message, StringComparison.Ordinal);
    }
}
