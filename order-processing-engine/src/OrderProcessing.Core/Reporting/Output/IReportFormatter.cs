namespace OrderProcessing.Core.Reporting.Output;

/// <summary>Turns a report into text in one file format. Formatters do no I/O.</summary>
public interface IReportFormatter
{
    ReportFormat Format { get; }

    string Render(SalesReport report);
}
