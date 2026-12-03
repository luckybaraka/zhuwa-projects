using System.Globalization;
using System.Text;
using OrderProcessing.Core.Common;

namespace OrderProcessing.Core.Reporting.Output;

/// <summary>A plain-text report with one numbered section per query.</summary>
public sealed class TextReportFormatter : IReportFormatter
{
    private const int RuleWidth = 78;

    public ReportFormat Format => ReportFormat.Text;

    public string Render(SalesReport report)
    {
        ArgumentNullException.ThrowIfNull(report);

        var text = new StringBuilder();
        WriteHeader(text, report);
        WriteSummary(text, report.Summary);
        WriteTopCustomers(text, report.TopCustomers);
        WriteSalesPerDay(text, report.SalesPerDay);
        WriteTopProducts(text, report.TopProducts);
        WriteSalesByTier(text, report.SalesByTier);
        WritePromoCodes(text, report.PromoCodes);
        WriteOrderTotals(text, report.Orders);
        WriteRejected(text, report);
        WriteWarnings(text, report);
        text.AppendLine(new string('=', RuleWidth)).AppendLine("End of report");
        return text.ToString();
    }

    private static void WriteHeader(StringBuilder text, SalesReport report)
    {
        var summary = report.Summary;
        var period = summary.FirstDay is null ? "no valid orders" : $"{Date(summary.FirstDay.Value)} to {Date(summary.LastDay!.Value)}";

        text.AppendLine(new string('=', RuleWidth));
        text.AppendLine("ORDER PROCESSING REPORT");
        text.AppendLine(new string('=', RuleWidth));
        text.AppendLine($"Source file : {report.Source}");
        text.AppendLine(string.Create(CultureInfo.InvariantCulture, $"Generated   : {report.GeneratedAt.UtcDateTime:yyyy-MM-dd HH:mm} UTC"));
        text.AppendLine($"Period      : {period}");
        text.AppendLine($"Currency    : {Money.Currency}. Net sales exclude shipping and VAT; totals and revenue include both.");
    }

    private static void WriteSummary(StringBuilder text, ReportSummary s)
    {
        Section(text, "1. SUMMARY");
        (string Label, string Value)[] rows =
        [
            ("Records read", Count(s.RecordsRead)),
            ("Orders processed", Count(s.OrdersProcessed)),
            ("Orders rejected", Count(s.OrdersRejected)),
            ("Customers", Count(s.Customers)),
            ("Units sold", Count(s.UnitsSold)),
            ("Gross sales", Money.Format(s.GrossSales)),
            ("Discounts", Money.Format(-s.Discounts)),
            ("Net sales", Money.Format(s.NetSales)),
            ("Shipping", Money.Format(s.Shipping)),
            ("VAT", Money.Format(s.Tax)),
            ("Total revenue", Money.Format(s.Revenue)),
            ("Average order value", Money.Format(s.AverageOrderValue)),
        ];

        var valueWidth = rows.Max(row => row.Value.Length);
        foreach (var (label, value) in rows)
        {
            text.Append("  ").Append(label.PadRight(22, '.')).Append(' ').AppendLine(value.PadLeft(valueWidth));
        }
    }

    private static void WriteTopCustomers(StringBuilder text, IReadOnlyList<CustomerSales> customers)
    {
        Section(text, $"2. TOP {customers.Count} CUSTOMERS (by total paid, KES)");
        if (Empty(text, customers))
        {
            return;
        }

        TextTable.Write(text,
            ["#", "Customer", "Name", "Tier", "Orders", "Units", "Total paid", "Avg order"],
            customers.Select(c => (IReadOnlyList<string>)
            [
                Count(c.Rank), c.CustomerId, c.Name, c.Tier.ToString(), Count(c.Orders), Count(c.Units),
                Money.FormatPlain(c.TotalSpent), Money.FormatPlain(c.AverageOrder),
            ]),
            0, 4, 5, 6, 7);
    }

    private static void WriteSalesPerDay(StringBuilder text, IReadOnlyList<DailySales> days)
    {
        Section(text, "3. SALES PER DAY (KES)");
        if (Empty(text, days))
        {
            return;
        }

        TextTable.Write(text,
            ["Date", "Day", "Orders", "Units", "Net sales", "Revenue"],
            days.Select(d => (IReadOnlyList<string>)
            [
                Date(d.Date), d.Date.DayOfWeek.ToString()[..3], Count(d.Orders), Count(d.Units),
                Money.FormatPlain(d.NetSales), Money.FormatPlain(d.Revenue),
            ]),
            2, 3, 4, 5);
    }

    private static void WriteTopProducts(StringBuilder text, IReadOnlyList<ProductSales> products)
    {
        Section(text, $"4. TOP {products.Count} PRODUCTS (by net sales before order discounts, KES)");
        if (Empty(text, products))
        {
            return;
        }

        TextTable.Write(text,
            ["SKU", "Product", "Units", "Orders", "Net sales"],
            products.Select(p => (IReadOnlyList<string>)
                [p.Sku, p.Name, Count(p.Units), Count(p.Orders), Money.FormatPlain(p.NetSales)]),
            2, 3, 4);
    }

    private static void WriteSalesByTier(StringBuilder text, IReadOnlyList<TierSales> tiers)
    {
        Section(text, "5. SALES BY CUSTOMER TIER (KES)");
        if (Empty(text, tiers))
        {
            return;
        }

        TextTable.Write(text,
            ["Tier", "Customers", "Orders", "Net sales", "Discounts"],
            tiers.Select(t => (IReadOnlyList<string>)
                [t.Tier.ToString(), Count(t.Customers), Count(t.Orders), Money.FormatPlain(t.NetSales), Money.FormatPlain(t.Discounts)]),
            1, 2, 3, 4);
    }

    private static void WritePromoCodes(StringBuilder text, IReadOnlyList<PromoUsage> promos)
    {
        Section(text, "6. PROMO CODES");
        if (Empty(text, promos))
        {
            return;
        }

        TextTable.Write(text,
            ["Code", "Applied", "Ignored", "Discount given"],
            promos.Select(p => (IReadOnlyList<string>)
                [p.Code, Count(p.Applied), Count(p.Ignored), Money.FormatPlain(p.DiscountGiven)]),
            1, 2, 3);
    }

    private static void WriteOrderTotals(StringBuilder text, IReadOnlyList<OrderTotal> orders)
    {
        Section(text, "7. ORDER TOTALS (KES)");
        if (Empty(text, orders))
        {
            return;
        }

        TextTable.Write(text,
            ["Order", "Date", "Customer", "Units", "Gross", "Discount", "Shipping", "VAT", "Total"],
            orders.Select(o => (IReadOnlyList<string>)
            [
                o.OrderId, Date(o.Date), o.CustomerId, Count(o.Units), Money.FormatPlain(o.Gross),
                Money.FormatPlain(o.Discount), Money.FormatPlain(o.Shipping), Money.FormatPlain(o.Tax), Money.FormatPlain(o.Total),
            ]),
            3, 4, 5, 6, 7, 8);
    }

    private static void WriteRejected(StringBuilder text, SalesReport report)
    {
        Section(text, $"8. REJECTED RECORDS ({report.Rejected.Count}) - left out of every total above");
        if (Empty(text, report.Rejected))
        {
            return;
        }

        foreach (var rejected in report.Rejected)
        {
            text.AppendLine(rejected.OrderId is null
                ? $"  {rejected.Label} (no order id)"
                : string.Create(CultureInfo.InvariantCulture, $"  {rejected.Label} (record #{rejected.Position})"));
            foreach (var issue in rejected.Issues)
            {
                text.AppendLine($"      - {issue.Code}: {issue.Message}");
            }
        }
    }

    private static void WriteWarnings(StringBuilder text, SalesReport report)
    {
        Section(text, $"9. WARNINGS ({report.Warnings.Count}) - orders processed with a safe default");
        if (Empty(text, report.Warnings))
        {
            return;
        }

        foreach (var warning in report.Warnings)
        {
            text.AppendLine($"  {warning.OrderId}: {warning.Issue.Code}: {warning.Issue.Message}");
        }
    }

    private static void Section(StringBuilder text, string title)
    {
        text.AppendLine();
        text.AppendLine(title);
        text.AppendLine(new string('-', title.Length));
    }

    private static bool Empty<T>(StringBuilder text, IReadOnlyList<T> rows)
    {
        if (rows.Count > 0)
        {
            return false;
        }

        text.AppendLine("  (none)");
        return true;
    }

    private static string Count(int value) => value.ToString("N0", CultureInfo.InvariantCulture);

    private static string Date(DateOnly date) => date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
}
