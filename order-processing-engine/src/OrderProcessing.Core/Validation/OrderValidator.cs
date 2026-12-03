using System.Globalization;
using OrderProcessing.Core.Common;
using OrderProcessing.Core.Domain;
using OrderProcessing.Core.Input;

namespace OrderProcessing.Core.Validation;

/// <summary>
/// Turns raw <see cref="OrderDto"/> records into clean <see cref="Order"/>s.
/// </summary>
/// <remarks>
/// <para>Two kinds of problem are told apart:</para>
/// <list type="bullet">
/// <item><b>Errors</b> mean the order cannot be billed correctly (no id, no date, a
/// negative price, ...). The whole order is rejected and left out of every total, because
/// a partly-processed order would make the report wrong without anyone noticing.</item>
/// <item><b>Warnings</b> have a safe default (missing customer name → use the id,
/// unknown tier → Standard, so no discount is given by mistake). The order is kept and the
/// warning is listed in the report.</item>
/// </list>
/// <para>All errors in a record are collected, not just the first.</para>
/// </remarks>
public sealed class OrderValidator
{
    /// <summary>Any single line above this many units is treated as a data-entry mistake.</summary>
    public const int MaxQuantityPerLine = 10_000;

    /// <summary>Orders dated further ahead than this are rejected (allows for time-zone skew).</summary>
    public static readonly TimeSpan FutureTolerance = TimeSpan.FromDays(1);

    private static readonly string[] DateFormats =
    [
        "yyyy-MM-dd",
        "yyyy-MM-dd'T'HH:mmK",
        "yyyy-MM-dd'T'HH:mm:ssK",
        "yyyy-MM-dd'T'HH:mm:ss.FFFFFFFK",
    ];

    private readonly TimeProvider _clock;

    public OrderValidator(TimeProvider clock)
    {
        ArgumentNullException.ThrowIfNull(clock);
        _clock = clock;
    }

    /// <summary>
    /// Validates every record. Order ids must be unique (ignoring case): the first valid
    /// order with an id is kept and later ones with the same id are rejected as duplicates.
    /// A rejected order does not claim its id, so a corrected copy later in the file still counts.
    /// </summary>
    public ValidationOutcome ValidateAll(IEnumerable<OrderRecord> records)
    {
        ArgumentNullException.ThrowIfNull(records);

        var accepted = new List<ValidatedOrder>();
        var rejected = new List<RejectedOrder>();
        var seenIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        foreach (var record in records)
        {
            var (order, warnings, errors) = Check(record);

            if (order is not null && !seenIds.Add(order.Id))
            {
                errors.Add(new Issue(IssueCodes.OrderIdDuplicate,
                    $"Order id '{order.Id}' was already used by an earlier order in the file."));
            }

            if (errors.Count == 0)
            {
                accepted.Add(new ValidatedOrder(record.Position, order!, warnings));
            }
            else
            {
                rejected.Add(new RejectedOrder(record.Position, Clean(record.Order.OrderId), errors));
            }
        }

        return new ValidationOutcome(accepted, rejected);
    }

    private (Order? Order, List<Issue> Warnings, List<Issue> Errors) Check(OrderRecord record)
    {
        ArgumentNullException.ThrowIfNull(record);

        var dto = record.Order;
        var errors = new List<Issue>();
        var warnings = new List<Issue>();

        var id = Clean(dto.OrderId);
        if (id is null)
        {
            errors.Add(new Issue(IssueCodes.OrderIdMissing, "The order has no orderId."));
        }

        var placedAt = CheckDate(dto.OrderDate, errors);
        CheckCurrency(dto.Currency, errors);
        var customer = CheckCustomer(dto.Customer, errors, warnings);
        var lines = CheckItems(dto.Items, errors, warnings);

        if (errors.Count > 0)
        {
            return (null, warnings, errors);
        }

        var order = new Order(id!, placedAt!.Value, customer!, lines, dto.PromoCode);
        return (order, warnings, errors);
    }

    private DateTimeOffset? CheckDate(string? raw, List<Issue> errors)
    {
        var text = Clean(raw);
        if (text is null)
        {
            errors.Add(new Issue(IssueCodes.OrderDateMissing, "The order has no orderDate."));
            return null;
        }

        // ISO 8601 only, so "03/04/2026" can never be read as the wrong month.
        if (!DateTimeOffset.TryParseExact(text, DateFormats, CultureInfo.InvariantCulture,
                DateTimeStyles.AssumeUniversal, out var placedAt))
        {
            errors.Add(new Issue(IssueCodes.OrderDateInvalid,
                $"'{text}' is not a valid date. Use ISO 8601, e.g. 2026-11-24 or 2026-11-24T14:05:00+03:00."));
            return null;
        }

        if (placedAt > _clock.GetUtcNow() + FutureTolerance)
        {
            errors.Add(new Issue(IssueCodes.OrderDateInFuture, $"The order date {text} is in the future."));
            return null;
        }

        return placedAt;
    }

    private static void CheckCurrency(string? raw, List<Issue> errors)
    {
        var currency = Clean(raw);
        if (currency is not null && !string.Equals(currency, Money.Currency, StringComparison.OrdinalIgnoreCase))
        {
            errors.Add(new Issue(IssueCodes.CurrencyUnsupported,
                $"Currency '{currency}' is not supported; all amounts must be in {Money.Currency}."));
        }
    }

    private static Customer? CheckCustomer(CustomerDto? dto, List<Issue> errors, List<Issue> warnings)
    {
        if (dto is null)
        {
            errors.Add(new Issue(IssueCodes.CustomerMissing, "The order has no customer."));
            return null;
        }

        var id = Clean(dto.Id);
        if (id is null)
        {
            errors.Add(new Issue(IssueCodes.CustomerIdMissing, "The customer has no id."));
            return null;
        }

        var name = Clean(dto.Name);
        if (name is null)
        {
            warnings.Add(new Issue(IssueCodes.CustomerNameMissing, $"Customer {id} has no name; the id is shown instead."));
            name = id;
        }

        return new Customer(id, name, ParseTier(dto.Tier, id, warnings));
    }

    private static CustomerTier ParseTier(string? raw, string customerId, List<Issue> warnings)
    {
        var text = Clean(raw);
        if (text is null)
        {
            return CustomerTier.Standard;
        }

        // Match names only; Enum.TryParse would also accept numbers such as "7".
        foreach (var tier in Enum.GetValues<CustomerTier>())
        {
            if (string.Equals(tier.ToString(), text, StringComparison.OrdinalIgnoreCase))
            {
                return tier;
            }
        }

        warnings.Add(new Issue(IssueCodes.CustomerTierUnknown,
            $"Customer {customerId} has unknown tier '{text}'; treated as Standard (no tier discount)."));
        return CustomerTier.Standard;
    }

    private static List<OrderLine> CheckItems(IReadOnlyList<OrderLineDto?>? items, List<Issue> errors, List<Issue> warnings)
    {
        var lines = new List<OrderLine>();
        if (items is null || items.Count == 0)
        {
            errors.Add(new Issue(IssueCodes.ItemsMissing, "The order has no items."));
            return lines;
        }

        for (var index = 0; index < items.Count; index++)
        {
            var line = CheckItem(items[index], index + 1, errors, warnings);
            if (line is not null)
            {
                lines.Add(line);
            }
        }

        return lines;
    }

    private static OrderLine? CheckItem(OrderLineDto? item, int number, List<Issue> errors, List<Issue> warnings)
    {
        if (item is null)
        {
            errors.Add(new Issue(IssueCodes.ItemEmpty, $"Item {number} is empty."));
            return null;
        }

        var errorsBefore = errors.Count;
        var sku = Clean(item.Sku);
        var label = sku is null ? $"Item {number}" : $"Item {number} ({sku})";

        if (sku is null)
        {
            errors.Add(new Issue(IssueCodes.SkuMissing, $"{label} has no sku."));
        }

        var quantity = CheckQuantity(item.Quantity, label, errors);
        var unitPrice = CheckUnitPrice(item.UnitPrice, label, errors);

        if (errors.Count > errorsBefore)
        {
            return null;
        }

        var name = Clean(item.Name);
        if (name is null)
        {
            warnings.Add(new Issue(IssueCodes.ProductNameMissing, $"{label} has no name; the sku is shown instead."));
            name = sku!;
        }

        return new OrderLine(sku!, name, quantity, unitPrice);
    }

    private static int CheckQuantity(decimal? quantity, string label, List<Issue> errors)
    {
        switch (quantity)
        {
            case null:
                errors.Add(new Issue(IssueCodes.QuantityMissing, $"{label} has no quantity."));
                return 0;
            case <= 0:
                errors.Add(new Issue(IssueCodes.QuantityNotPositive, $"{label}: quantity must be at least 1 (was {quantity})."));
                return 0;
            case > MaxQuantityPerLine:
                errors.Add(new Issue(IssueCodes.QuantityTooLarge,
                    $"{label}: quantity {quantity} is above the limit of {MaxQuantityPerLine:N0} per line."));
                return 0;
            default:
                if (quantity.Value != decimal.Truncate(quantity.Value))
                {
                    errors.Add(new Issue(IssueCodes.QuantityNotWhole, $"{label}: quantity must be a whole number (was {quantity})."));
                    return 0;
                }

                return (int)quantity.Value;
        }
    }

    private static decimal CheckUnitPrice(decimal? unitPrice, string label, List<Issue> errors)
    {
        switch (unitPrice)
        {
            case null:
                errors.Add(new Issue(IssueCodes.PriceMissing, $"{label} has no unitPrice."));
                return 0;
            case < 0:
                errors.Add(new Issue(IssueCodes.PriceNegative, $"{label}: unitPrice must not be negative (was {unitPrice})."));
                return 0;
            default:
                return unitPrice.Value;
        }
    }

    /// <summary>Trims text; blank becomes null so "missing" and "empty" are handled the same.</summary>
    private static string? Clean(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}
