using System.Globalization;
using OrderProcessing.Core.Common;
using OrderProcessing.Core.Input;
using OrderProcessing.Core.Processing;
using OrderProcessing.Core.Reporting;
using OrderProcessing.Core.Reporting.Output;

namespace OrderProcessing.ConsoleApp;

/// <summary>
/// The command-line app: parse arguments, run the pipeline, save the report, print a short
/// summary. Writers and the clock are passed in so tests can run it without a real console.
/// </summary>
internal sealed class OrdersApp
{
    private readonly TextWriter _output;
    private readonly TextWriter _error;
    private readonly TimeProvider _clock;

    public OrdersApp(TextWriter output, TextWriter error, TimeProvider clock)
    {
        ArgumentNullException.ThrowIfNull(output);
        ArgumentNullException.ThrowIfNull(error);
        ArgumentNullException.ThrowIfNull(clock);
        _output = output;
        _error = error;
        _clock = clock;
    }

    public int Run(IReadOnlyList<string> args)
    {
        var parsed = CliParser.Parse(args);
        if (parsed.HelpRequested)
        {
            _output.WriteLine(CliOptions.Usage);
            return ExitCodes.Success;
        }

        if (parsed.Options is null)
        {
            _error.WriteLine($"Error: {parsed.Error}");
            _error.WriteLine();
            _error.WriteLine(CliOptions.Usage);
            return ExitCodes.Usage;
        }

        return Process(parsed.Options);
    }

    private int Process(CliOptions options)
    {
        // Only the two "whole job failed" exceptions are caught. Anything else is a bug and
        // should crash loudly with a stack trace rather than be hidden.
        try
        {
            var result = OrderProcessor.CreateDefault(_clock).ProcessFile(options.InputPath);
            var report = SalesReportBuilder.Build(result, _clock.GetUtcNow(), options.TopCount);
            var content = ReportFormatters.For(options.Format).Render(report);
            var savedTo = ReportFileWriter.Save(options.OutputPath, content);

            WriteSummary(report, savedTo);
            return options.Strict && report.Rejected.Count > 0 ? ExitCodes.RejectedRecords : ExitCodes.Success;
        }
        catch (OrderFileException ex)
        {
            _error.WriteLine($"Error: {ex.Message}");
            return ExitCodes.InputError;
        }
        catch (ReportWriteException ex)
        {
            _error.WriteLine($"Error: {ex.Message}");
            return ExitCodes.OutputError;
        }
    }

    private void WriteSummary(SalesReport report, string savedTo)
    {
        var s = report.Summary;
        _output.WriteLine(string.Create(CultureInfo.InvariantCulture,
            $"Read {s.RecordsRead} records from {report.Source}: {s.OrdersProcessed} processed, {s.OrdersRejected} rejected, {report.Warnings.Count} warnings."));

        if (s.OrdersProcessed > 0)
        {
            _output.WriteLine(string.Create(CultureInfo.InvariantCulture,
                $"Revenue {Money.Format(s.Revenue)} from {s.Customers} customers, {s.FirstDay:yyyy-MM-dd} to {s.LastDay:yyyy-MM-dd}."));
            var top = report.TopCustomers[0];
            _output.WriteLine($"Top customer: {top.Name} ({top.CustomerId}), {Money.Format(top.TotalSpent)}.");
        }

        foreach (var rejected in report.Rejected)
        {
            _output.WriteLine($"  Rejected {rejected.Label}: {rejected.Issues[0].Message}" +
                (rejected.Issues.Count > 1 ? $" (+{rejected.Issues.Count - 1} more)" : string.Empty));
        }

        _output.WriteLine($"Report saved to {savedTo}");
    }
}
