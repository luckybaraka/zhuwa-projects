using OrderProcessing.Core.Common;
using OrderProcessing.Core.Domain;
using static OrderProcessing.Core.Tests.TestData;

namespace OrderProcessing.Core.Tests.Domain;

public class DomainTests
{
    [Fact]
    public void OrderLine_Gross_IsQuantityTimesUnitPriceRoundedToCents()
    {
        var line = Line(quantity: 3, unitPrice: 33.335m);

        Assert.Equal(100.01m, line.Gross);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public void OrderLine_NonPositiveQuantity_Throws(int quantity) =>
        Assert.Throws<ArgumentOutOfRangeException>(() => Line(quantity: quantity));

    [Fact]
    public void OrderLine_NegativePrice_Throws() =>
        Assert.Throws<ArgumentOutOfRangeException>(() => Line(unitPrice: -0.01m));

    [Fact]
    public void OrderLine_ZeroPrice_IsAllowedForFreeItems() =>
        Assert.Equal(0m, Line(unitPrice: 0m).Gross);

    [Fact]
    public void OrderLine_BlankSku_Throws() =>
        Assert.Throws<ArgumentException>(() => new OrderLine(" ", "Name", 1, 1m));

    [Fact]
    public void OrderLine_TrimsText()
    {
        var line = new OrderLine("  KB-100 ", " Keyboard ", 1, 1m);

        Assert.Equal("KB-100", line.Sku);
        Assert.Equal("Keyboard", line.ProductName);
    }

    [Fact]
    public void Customer_UndefinedTier_Throws() =>
        Assert.Throws<ArgumentOutOfRangeException>(() => new Customer("C-1", "Name", (CustomerTier)42));

    [Fact]
    public void Customer_BlankName_Throws() =>
        Assert.Throws<ArgumentException>(() => new Customer("C-1", "", CustomerTier.Gold));

    [Fact]
    public void Order_WithoutLines_Throws() =>
        Assert.Throws<ArgumentException>(() => new Order("ORD-1", At(24), Customer(), []));

    [Fact]
    public void Order_NullCustomer_Throws() =>
        Assert.Throws<ArgumentNullException>(() => new Order("ORD-1", At(24), null!, [Line()]));

    [Fact]
    public void Order_PromoCode_IsTrimmedAndUpperCased() =>
        Assert.Equal("SAVE10", Order(promo: "  save10 ").PromoCode);

    [Fact]
    public void Order_BlankPromoCode_BecomesNull() =>
        Assert.Null(Order(promo: "   ").PromoCode);

    [Fact]
    public void Order_Day_IsTheDateInTheOrdersOwnTimeZone()
    {
        // 23:30 in Nairobi is 20:30 UTC the same day, and 00:30 the next day in Nairobi is
        // still the 30th in UTC: the order's own offset decides the day.
        var lateEvening = Order(placedAt: new DateTimeOffset(2026, 11, 29, 23, 30, 0, Nairobi));
        var justAfterMidnight = Order(placedAt: new DateTimeOffset(2026, 11, 30, 0, 30, 0, Nairobi));

        Assert.Equal(new DateOnly(2026, 11, 29), lateEvening.Day);
        Assert.Equal(new DateOnly(2026, 11, 30), justAfterMidnight.Day);
    }

    [Fact]
    public void Order_Units_SumsAllLines() =>
        Assert.Equal(7, Order(lines: [Line("A", 3), Line("B", 4)]).Units);

    [Fact]
    public void Order_CopiesLines_SoTheCallerCannotChangeThem()
    {
        var lines = new List<OrderLine> { Line() };
        var order = new Order("ORD-1", At(24), Customer(), lines);

        lines.Add(Line("EXTRA"));

        Assert.Single(order.Lines);
    }

    [Fact]
    public void Money_Round_UsesHalfAwayFromZero()
    {
        Assert.Equal(0.13m, Money.Round(0.125m));
        Assert.Equal(-0.13m, Money.Round(-0.125m));
    }

    [Fact]
    public void Money_PercentOf_RoundsToCents() =>
        Assert.Equal(1.67m, Money.PercentOf(16.65m, 10m));

    [Fact]
    public void Money_Format_UsesCurrencyAndThousandsSeparator()
    {
        Assert.Equal("KES 1,234,567.50", Money.Format(1234567.5m));
        Assert.Equal("1,234.00", Money.FormatPlain(1234m));
    }

    [Fact]
    public void Issue_ToString_ShowsCodeAndMessage() =>
        Assert.Equal("CODE: message", new Issue("CODE", "message").ToString());
}
