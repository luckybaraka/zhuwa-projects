using System.Globalization;
using CalculatorAndConverter.Core;

namespace CalculatorAndConverter.App;

// The menus. Everything it needs from outside (keyboard, screen, live rate) is passed in, so a
// test can run a whole session: type lines in, read the screen out, and choose what the rate
// service does.
public sealed class ConsoleApp(TextReader input, TextWriter output, IExchangeRateSource rateSource)
{
    private readonly InputReader _reader = new(input, output);

    public async Task RunAsync(CancellationToken cancellationToken = default)
    {
        output.WriteLine("=== Calculator & Unit Converter ===");

        try
        {
            await MainLoopAsync(cancellationToken);
        }
        catch (InputCancelledException)
        {
            output.WriteLine();
        }

        output.WriteLine("Goodbye!");
    }

    private async Task MainLoopAsync(CancellationToken cancellationToken)
    {
        while (true)
        {
            output.WriteLine();
            output.WriteLine("Main menu");
            output.WriteLine("1. Calculator");
            output.WriteLine("2. Unit converter");
            output.WriteLine("3. Currency converter (GHS to USD)");
            output.WriteLine("4. Exit");

            switch (_reader.ReadMenuChoice("Choose an option: ", 1, 4))
            {
                case 1: RunCalculator(); break;
                case 2: RunUnitConverter(); break;
                case 3: await RunCurrencyConverterAsync(cancellationToken); break;
                default: return;
            }
        }
    }

    private void RunCalculator()
    {
        output.WriteLine();
        output.WriteLine("Calculator");
        output.WriteLine("1. Add");
        output.WriteLine("2. Subtract");
        output.WriteLine("3. Multiply");
        output.WriteLine("4. Divide");
        output.WriteLine("5. Evaluate an expression (e.g. 2 * 4 - 3 / 5)");
        output.WriteLine("6. Back");

        int choice = _reader.ReadMenuChoice("Choose an operation: ", 1, 6);
        if (choice == 6)
            return;

        if (choice == 5)
        {
            RunExpression();
            return;
        }

        IReadOnlyList<double> numbers = _reader.ReadNumbers("Enter the numbers (at least two):", 2);

        try
        {
            double result = choice switch
            {
                1 => Calculator.Add(numbers),
                2 => Calculator.Subtract(numbers),
                3 => Calculator.Multiply(numbers),
                _ => Calculator.Divide(numbers),
            };

            Say($"Result: {Show(result)}");
        }
        catch (Exception ex) when (ex is DivideByZeroException or OverflowException)
        {
            output.WriteLine(ex.Message);
        }
    }

    private void RunExpression()
    {
        output.WriteLine();
        output.WriteLine("Expression evaluator");
        output.WriteLine("Type a maths expression using + - * / and ( ), for example:");
        output.WriteLine("  2 * 4 - 3 / 5");
        output.WriteLine("Use '.' as the decimal point. Leave it blank to go back.");

        while (true)
        {
            string line = _reader.ReadLine("Expression: ");
            if (line.Trim().Length == 0)
                return;

            try
            {
                Say($"= {Show(ExpressionEvaluator.Evaluate(line))}");
                return;
            }
            catch (Exception ex) when (ex is FormatException or DivideByZeroException or OverflowException)
            {
                output.WriteLine(ex.Message);
                output.WriteLine("Please try again, or leave it blank to go back.");
            }
        }
    }

    private void RunUnitConverter()
    {
        output.WriteLine();
        output.WriteLine("Unit converter");
        output.WriteLine("1. Kilometres to miles");
        output.WriteLine("2. Miles to kilometres");
        output.WriteLine("3. Celsius to Fahrenheit");
        output.WriteLine("4. Fahrenheit to Celsius");
        output.WriteLine("5. Back");

        switch (_reader.ReadMenuChoice("Choose a conversion: ", 1, 5))
        {
            case 1:
                double km = _reader.ReadDouble("Enter kilometres: ");
                Say($"{km} km = {DistanceConverter.KilometresToMiles(km):0.####} miles");
                break;

            case 2:
                double miles = _reader.ReadDouble("Enter miles: ");
                Say($"{miles} miles = {DistanceConverter.MilesToKilometres(miles):0.####} km");
                break;

            case 3:
                double celsius = _reader.ReadDouble("Enter degrees Celsius: ");
                Say($"{celsius} C = {TemperatureConverter.CelsiusToFahrenheit(celsius):0.####} F");
                break;

            case 4:
                double fahrenheit = _reader.ReadDouble("Enter degrees Fahrenheit: ");
                Say($"{fahrenheit} F = {TemperatureConverter.FahrenheitToCelsius(fahrenheit):0.####} C");
                break;
        }
    }

    private async Task RunCurrencyConverterAsync(CancellationToken cancellationToken)
    {
        output.WriteLine();
        output.WriteLine("Currency converter (GHS to USD)");

        decimal amount = _reader.ReadPositiveDecimal("Enter amount in GHS: ");
        decimal usdPerGhs = await ChooseExchangeRateAsync(cancellationToken);

        decimal usd = CurrencyConverter.GhsToUsd(amount, usdPerGhs);
        Say($"{amount:0.00} GHS = {usd:0.00} USD  (rate: 1 GHS = {usdPerGhs} USD)");
    }

    private async Task<decimal> ChooseExchangeRateAsync(CancellationToken cancellationToken)
    {
        output.WriteLine("Exchange rate source:");
        output.WriteLine("1. Fetch the live rate online");
        Say($"2. Use the built-in rate ({CurrencyConverter.ReferenceUsdPerGhs} USD, as of {CurrencyConverter.ReferenceRateAsOf})");
        output.WriteLine("3. Enter my own rate");

        return _reader.ReadMenuChoice("Choose a rate source: ", 1, 3) switch
        {
            1 => await TryFetchLiveRateAsync(cancellationToken) ?? UseBuiltInRate(),
            2 => CurrencyConverter.ReferenceUsdPerGhs,
            _ => _reader.ReadPositiveDecimal("Enter exchange rate (USD for 1 GHS): "),
        };
    }

    private async Task<decimal?> TryFetchLiveRateAsync(CancellationToken cancellationToken)
    {
        output.WriteLine("Fetching the live rate...");
        try
        {
            decimal rate = await rateSource.GetUsdPerGhsAsync(cancellationToken);
            Say($"Live rate: 1 GHS = {rate} USD");
            return rate;
        }
        catch (ExchangeRateUnavailableException ex)
        {
            output.WriteLine($"Could not fetch the live rate ({ex.Message}).");
            return null;
        }
    }

    private decimal UseBuiltInRate()
    {
        Say($"Using the built-in rate instead ({CurrencyConverter.ReferenceUsdPerGhs} USD).");
        return CurrencyConverter.ReferenceUsdPerGhs;
    }

    // Results are rounded to 10 decimal places, so 0.1 + 0.2 shows as 0.3, not 0.30000000000000004.
    private static string Show(double value) => value.ToString("0.##########", CultureInfo.InvariantCulture);

    // Numbers on screen always use '.', matching what the user is asked to type.
    private void Say(FormattableString text) => output.WriteLine(FormattableString.Invariant(text));
}
