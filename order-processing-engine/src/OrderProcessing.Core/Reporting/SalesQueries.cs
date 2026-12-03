using OrderProcessing.Core.Common;
using OrderProcessing.Core.Pricing;
using OrderProcessing.Core.Pricing.Rules;

namespace OrderProcessing.Core.Reporting;

/// <summary>
/// The LINQ queries behind the report. Each one is a small pure function over priced
/// orders, so it can be tested on its own with a handful of orders.
/// Ties are always broken by a stable key (id or date) so the output is deterministic.
/// </summary>
public static class SalesQueries
{
    public static ReportSummary Summarize(IReadOnlyList<PricedOrder> orders, int recordsRead, int rejected)
    {
        ArgumentNullException.ThrowIfNull(orders);

        var revenue = orders.Sum(o => o.Total);
        return new ReportSummary(
            RecordsRead: recordsRead,
            OrdersProcessed: orders.Count,
            OrdersRejected: rejected,
            Customers: orders.Select(o => o.Order.Customer.Id).Distinct(StringComparer.OrdinalIgnoreCase).Count(),
            UnitsSold: orders.Sum(o => o.Order.Units),
            GrossSales: orders.Sum(o => o.GrossSubtotal),
            Discounts: orders.Sum(o => o.TotalDiscount),
            NetSales: orders.Sum(o => o.NetSubtotal),
            Shipping: orders.Sum(o => o.Shipping),
            Tax: orders.Sum(o => o.Tax),
            Revenue: revenue,
            AverageOrderValue: orders.Count == 0 ? 0m : Money.Round(revenue / orders.Count),
            FirstDay: orders.Count == 0 ? null : orders.Min(o => o.Order.Day),
            LastDay: orders.Count == 0 ? null : orders.Max(o => o.Order.Day));
    }

    /// <summary>Customers ranked by what they paid in total (incl. VAT), highest first.</summary>
    /// <remarks>Customers are matched by id, ignoring case. The name and tier shown are from
    /// the customer's most recent order, in case they changed.</remarks>
    public static IReadOnlyList<CustomerSales> TopCustomers(IEnumerable<PricedOrder> orders, int count)
    {
        ArgumentNullException.ThrowIfNull(orders);
        ArgumentOutOfRangeException.ThrowIfNegative(count);

        return [.. orders
            .GroupBy(o => o.Order.Customer.Id, StringComparer.OrdinalIgnoreCase)
            .Select(group =>
            {
                var latest = group.MaxBy(o => o.Order.PlacedAt)!.Order.Customer;
                var spent = group.Sum(o => o.Total);
                return new
                {
                    latest.Id,
                    latest.Name,
                    latest.Tier,
                    Orders = group.Count(),
                    Units = group.Sum(o => o.Order.Units),
                    Spent = spent,
                    Average = Money.Round(spent / group.Count()),
                };
            })
            .OrderByDescending(c => c.Spent)
            .ThenBy(c => c.Id, StringComparer.Ordinal)
            .Take(count)
            .Select((c, index) => new CustomerSales(index + 1, c.Id, c.Name, c.Tier, c.Orders, c.Units, c.Spent, c.Average))];
    }

    /// <summary>One row per day that had orders, oldest first.</summary>
    public static IReadOnlyList<DailySales> SalesPerDay(IEnumerable<PricedOrder> orders)
    {
        ArgumentNullException.ThrowIfNull(orders);

        // Query syntax reads naturally for a group-and-sort like this one.
        var days =
            from order in orders
            group order by order.Order.Day into day
            orderby day.Key
            select new DailySales(
                day.Key,
                day.Count(),
                day.Sum(o => o.Order.Units),
                day.Sum(o => o.NetSubtotal),
                day.Sum(o => o.Total));

        return [.. days];
    }

    /// <summary>Products ranked by net sales, then units sold.</summary>
    public static IReadOnlyList<ProductSales> TopProducts(IEnumerable<PricedOrder> orders, int count)
    {
        ArgumentNullException.ThrowIfNull(orders);
        ArgumentOutOfRangeException.ThrowIfNegative(count);

        return [.. orders
            .SelectMany(o => o.Lines, (o, line) => (o.Order.Id, Line: line))
            .GroupBy(x => x.Line.Line.Sku, StringComparer.OrdinalIgnoreCase)
            .Select(group => new ProductSales(
                group.First().Line.Line.Sku,
                group.First().Line.Line.ProductName,
                group.Sum(x => x.Line.Line.Quantity),
                group.Select(x => x.Id).Distinct(StringComparer.OrdinalIgnoreCase).Count(),
                group.Sum(x => x.Line.Net)))
            .OrderByDescending(p => p.NetSales)
            .ThenByDescending(p => p.Units)
            .ThenBy(p => p.Sku, StringComparer.Ordinal)
            .Take(count)];
    }

    /// <summary>Totals per customer tier, in tier order (Standard, Silver, Gold).</summary>
    public static IReadOnlyList<TierSales> SalesByTier(IEnumerable<PricedOrder> orders)
    {
        ArgumentNullException.ThrowIfNull(orders);

        return [.. orders
            .GroupBy(o => o.Order.Customer.Tier)
            .OrderBy(group => group.Key)
            .Select(group => new TierSales(
                group.Key,
                group.Select(o => o.Order.Customer.Id).Distinct(StringComparer.OrdinalIgnoreCase).Count(),
                group.Count(),
                group.Sum(o => o.NetSubtotal),
                group.Sum(o => o.TotalDiscount)))];
    }

    /// <summary>
    /// Every promo code customers entered: how many times it applied, how many times it was
    /// ignored (unknown code or minimum spend not met), and the discount it gave.
    /// </summary>
    public static IReadOnlyList<PromoUsage> PromoCodes(IEnumerable<PricedOrder> orders)
    {
        ArgumentNullException.ThrowIfNull(orders);

        return [.. orders
            .Where(o => o.Order.PromoCode is not null)
            .GroupBy(o => o.Order.PromoCode!, StringComparer.Ordinal)
            .Select(group =>
            {
                var ignored = group.Count(o => o.Notes.Any(n =>
                    n.Code is IssueCodes.PromoUnknown or IssueCodes.PromoNotEligible));
                return new PromoUsage(
                    group.Key,
                    group.Count() - ignored,
                    ignored,
                    group.SelectMany(o => o.Adjustments).Where(a => a.Rule == PromoCodeRule.RuleName).Sum(a => a.Amount));
            })
            .OrderByDescending(p => p.Applied)
            .ThenBy(p => p.Code, StringComparer.Ordinal)];
    }

    /// <summary>Every order's totals, by date and then id.</summary>
    public static IReadOnlyList<OrderTotal> OrderTotals(IEnumerable<PricedOrder> orders)
    {
        ArgumentNullException.ThrowIfNull(orders);

        return [.. orders
            .OrderBy(o => o.Order.PlacedAt)
            .ThenBy(o => o.Order.Id, StringComparer.Ordinal)
            .Select(o => new OrderTotal(
                o.Order.Id,
                o.Order.Day,
                o.Order.Customer.Id,
                o.Order.Units,
                o.GrossSubtotal,
                o.TotalDiscount,
                o.Shipping,
                o.Tax,
                o.Total))];
    }
}
