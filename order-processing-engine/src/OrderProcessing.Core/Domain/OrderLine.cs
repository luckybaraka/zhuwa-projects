using OrderProcessing.Core.Common;

namespace OrderProcessing.Core.Domain;

/// <summary>One product line on an order. Prices exclude VAT.</summary>
public sealed record OrderLine
{
    public OrderLine(string sku, string productName, int quantity, decimal unitPrice)
    {
        Sku = Guard.NotBlank(sku, nameof(sku));
        ProductName = Guard.NotBlank(productName, nameof(productName));
        Quantity = Guard.Positive(quantity, nameof(quantity));
        UnitPrice = Guard.NotNegative(unitPrice, nameof(unitPrice));
    }

    public string Sku { get; }

    public string ProductName { get; }

    public int Quantity { get; }

    public decimal UnitPrice { get; }

    /// <summary>Quantity × unit price, before any discount.</summary>
    public decimal Gross => Money.Round(Quantity * UnitPrice);
}
