using CalculatorAndConverter.Core;

namespace CalculatorAndConverter.App;

// Asks for input until it is valid. It reads and writes through the TextReader and TextWriter it
// is given, not through Console, so tests can type answers and read the prompts as strings.
public sealed class InputReader(TextReader input, TextWriter output)
{
    public int ReadMenuChoice(string prompt, int min, int max)
    {
        while (true)
        {
            output.Write(prompt);
            string line = ReadLineOrCancel();

            if (int.TryParse(line.Trim(), out int value) && value >= min && value <= max)
                return value;

            output.WriteLine($"Please enter a whole number between {min} and {max}.");
        }
    }

    public double ReadDouble(string prompt)
    {
        while (true)
        {
            output.Write(prompt);

            if (NumberParser.TryParseNumber(ReadLineOrCancel(), out double value))
                return value;

            output.WriteLine("That is not a valid number. Please try again.");
        }
    }

    public string ReadLine(string prompt)
    {
        output.Write(prompt);
        return ReadLineOrCancel();
    }

    public IReadOnlyList<double> ReadNumbers(string prompt, int minCount)
    {
        output.WriteLine(prompt);
        var values = new List<double>();

        while (true)
        {
            output.Write($"  Number {values.Count + 1} (blank to finish): ");
            string line = ReadLineOrCancel();

            if (line.Trim().Length == 0)
            {
                if (values.Count >= minCount)
                    return values;

                output.WriteLine($"Please enter at least {minCount} numbers.");
                continue;
            }

            if (NumberParser.TryParseNumber(line, out double value))
                values.Add(value);
            else
                output.WriteLine("That is not a valid number. Please try again.");
        }
    }

    public decimal ReadPositiveDecimal(string prompt)
    {
        while (true)
        {
            output.Write(prompt);

            if (NumberParser.TryParsePositiveDecimal(ReadLineOrCancel(), out decimal value))
                return value;

            output.WriteLine("Please enter a number greater than zero.");
        }
    }

    // Closed input (Ctrl+Z / Ctrl+D, or the end of a piped file) would otherwise make every
    // re-prompt loop spin forever, so it ends the session instead.
    private string ReadLineOrCancel() => input.ReadLine() ?? throw new InputCancelledException();
}
