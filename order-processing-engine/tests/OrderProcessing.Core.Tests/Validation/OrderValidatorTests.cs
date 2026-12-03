using OrderProcessing.Core.Common;
using OrderProcessing.Core.Domain;
using OrderProcessing.Core.Input;
using OrderProcessing.Core.Validation;
using static OrderProcessing.Core.Tests.TestData;

namespace OrderProcessing.Core.Tests.Validation;

public class OrderValidatorTests
{
    private readonly OrderValidator _validator = new(Clock());

    private ValidationOutcome Validate(params OrderDto[] dtos) =>
        _validator.ValidateAll(dtos.Select((dto, index) => Record(dto, index + 1)));

    private ValidatedOrder Accept(OrderDto dto) => Assert.Single(Validate(dto).Accepted);

    private RejectedOrder Reject(OrderDto dto) => Assert.Single(Validate(dto).Rejected);

    private static string[] Codes(IEnumerable<Issue> issues) => [.. issues.Select(i => i.Code)];

    [Fact]
    public void ValidOrder_BecomesCleanDomainOrder()
    {
        var accepted = Accept(OrderDto(promo: " save10 ", items: [LineDto("KB-100", 2, 4500m, "Keyboard")]));

        var order = accepted.Order;
        Assert.Equal("ORD-1", order.Id);
        Assert.Equal(new DateTimeOffset(2026, 11, 24, 10, 0, 0, Nairobi), order.PlacedAt);
        Assert.Equal(new Customer("C-001", "Amina", CustomerTier.Gold), order.Customer);
        Assert.Equal(new OrderLine("KB-100", "Keyboard", 2, 4500m), Assert.Single(order.Lines));
        Assert.Equal("SAVE10", order.PromoCode);
        Assert.Empty(accepted.Warnings);
    }

    [Fact]
    public void Text_IsTrimmed()
    {
        var order = Accept(OrderDto(id: "  ORD-9  ", customer: new CustomerDto { Id = " C-7 ", Name = " Ann " })).Order;

        Assert.Equal("ORD-9", order.Id);
        Assert.Equal("C-7", order.Customer.Id);
        Assert.Equal("Ann", order.Customer.Name);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void MissingOrderId_IsRejected(string? id)
    {
        var rejected = Reject(OrderDto(id: id));

        Assert.Equal([IssueCodes.OrderIdMissing], Codes(rejected.Issues));
        Assert.Null(rejected.OrderId);
    }

    [Theory]
    [InlineData("2026-11-24")]
    [InlineData("2026-11-24T10:00Z")]
    [InlineData("2026-11-24T10:00:00Z")]
    [InlineData("2026-11-24T10:00:00+03:00")]
    [InlineData("2026-11-24T10:00:00.1234567+03:00")]
    [InlineData("2026-11-24T10:00:00")]
    public void IsoDates_AreAccepted(string date) =>
        Assert.Equal(new DateOnly(2026, 11, 24), Accept(OrderDto(date: date)).Order.Day);

    [Fact]
    public void DateWithoutOffset_IsTreatedAsUtc() =>
        Assert.Equal(TimeSpan.Zero, Accept(OrderDto(date: "2026-11-24T10:00:00")).Order.PlacedAt.Offset);

    [Theory]
    [InlineData(null, IssueCodes.OrderDateMissing)]
    [InlineData(" ", IssueCodes.OrderDateMissing)]
    [InlineData("2026-11-31", IssueCodes.OrderDateInvalid)]
    [InlineData("24/11/2026", IssueCodes.OrderDateInvalid)]
    [InlineData("11/24/2026", IssueCodes.OrderDateInvalid)]
    [InlineData("yesterday", IssueCodes.OrderDateInvalid)]
    [InlineData("2026-11-24 10:00", IssueCodes.OrderDateInvalid)]
    public void BadDates_AreRejected(string? date, string expectedCode) =>
        Assert.Equal([expectedCode], Codes(Reject(OrderDto(date: date)).Issues));

    [Fact]
    public void FutureDate_IsRejected()
    {
        var rejected = Reject(OrderDto(date: "2027-01-15"));

        Assert.Equal([IssueCodes.OrderDateInFuture], Codes(rejected.Issues));
    }

    [Fact]
    public void DateWithinOneDayAhead_IsAccepted_ToAllowForTimeZones() =>
        Accept(OrderDto(date: "2026-12-04T08:00:00Z"));

    [Theory]
    [InlineData(null)]
    [InlineData("KES")]
    [InlineData("kes")]
    public void KesOrMissingCurrency_IsAccepted(string? currency) =>
        Accept(OrderDto(currency: currency));

    [Fact]
    public void OtherCurrency_IsRejected() =>
        Assert.Equal([IssueCodes.CurrencyUnsupported], Codes(Reject(OrderDto(currency: "USD")).Issues));

    [Fact]
    public void MissingCustomer_IsRejected() =>
        Assert.Equal([IssueCodes.CustomerMissing], Codes(Reject(OrderDto(noCustomer: true)).Issues));

    [Fact]
    public void CustomerWithoutId_IsRejected() =>
        Assert.Equal([IssueCodes.CustomerIdMissing],
            Codes(Reject(OrderDto(customer: new CustomerDto { Name = "Ann" })).Issues));

    [Fact]
    public void CustomerWithoutName_UsesIdAndWarns()
    {
        var accepted = Accept(OrderDto(customer: new CustomerDto { Id = "C-9" }));

        Assert.Equal("C-9", accepted.Order.Customer.Name);
        Assert.Equal([IssueCodes.CustomerNameMissing], Codes(accepted.Warnings));
    }

    [Theory]
    [InlineData(null, CustomerTier.Standard)]
    [InlineData("gold", CustomerTier.Gold)]
    [InlineData(" SILVER ", CustomerTier.Silver)]
    [InlineData("Standard", CustomerTier.Standard)]
    public void KnownTiers_AreParsedIgnoringCase(string? tier, CustomerTier expected)
    {
        var accepted = Accept(OrderDto(customer: new CustomerDto { Id = "C-1", Name = "A", Tier = tier }));

        Assert.Equal(expected, accepted.Order.Customer.Tier);
        Assert.Empty(accepted.Warnings);
    }

    [Theory]
    [InlineData("Platinum")]
    [InlineData("2")]
    public void UnknownTier_FallsBackToStandardAndWarns(string tier)
    {
        var accepted = Accept(OrderDto(customer: new CustomerDto { Id = "C-1", Name = "A", Tier = tier }));

        Assert.Equal(CustomerTier.Standard, accepted.Order.Customer.Tier);
        Assert.Equal([IssueCodes.CustomerTierUnknown], Codes(accepted.Warnings));
    }

    [Fact]
    public void NoItems_IsRejected()
    {
        Assert.Equal([IssueCodes.ItemsMissing], Codes(Reject(OrderDto(items: [])).Issues));
        Assert.Equal([IssueCodes.ItemsMissing], Codes(Reject(new OrderDto { OrderId = "A", OrderDate = "2026-11-24", Customer = new() { Id = "C" } }).Issues));
    }

    [Fact]
    public void NullItem_IsRejected() =>
        Assert.Equal([IssueCodes.ItemEmpty], Codes(Reject(OrderDto(items: [LineDto(), null])).Issues));

    [Fact]
    public void ItemWithoutSku_IsRejected() =>
        Assert.Equal([IssueCodes.SkuMissing], Codes(Reject(OrderDto(items: [LineDto(sku: " ")])).Issues));

    [Fact]
    public void ItemWithoutName_UsesSkuAndWarns()
    {
        var accepted = Accept(OrderDto(items: [LineDto(sku: "NB-800", name: null)]));

        Assert.Equal("NB-800", accepted.Order.Lines[0].ProductName);
        Assert.Equal([IssueCodes.ProductNameMissing], Codes(accepted.Warnings));
    }

    [Theory]
    [InlineData(null, IssueCodes.QuantityMissing)]
    [InlineData(0.0, IssueCodes.QuantityNotPositive)]
    [InlineData(-3.0, IssueCodes.QuantityNotPositive)]
    [InlineData(2.5, IssueCodes.QuantityNotWhole)]
    [InlineData(10_001.0, IssueCodes.QuantityTooLarge)]
    public void BadQuantity_IsRejected(double? quantity, string expectedCode) =>
        Assert.Equal([expectedCode],
            Codes(Reject(OrderDto(items: [LineDto(quantity: (decimal?)quantity)])).Issues));

    [Fact]
    public void QuantityAtTheLimit_IsAccepted() =>
        Assert.Equal(OrderValidator.MaxQuantityPerLine,
            Accept(OrderDto(items: [LineDto(quantity: OrderValidator.MaxQuantityPerLine)])).Order.Lines[0].Quantity);

    [Fact]
    public void WholeNumberWrittenWithDecimals_IsAccepted() =>
        Assert.Equal(3, Accept(OrderDto(items: [LineDto(quantity: 3.00m)])).Order.Lines[0].Quantity);

    [Theory]
    [InlineData(null, IssueCodes.PriceMissing)]
    [InlineData(-0.01, IssueCodes.PriceNegative)]
    public void BadPrice_IsRejected(double? price, string expectedCode) =>
        Assert.Equal([expectedCode], Codes(Reject(OrderDto(items: [LineDto(unitPrice: (decimal?)price)])).Issues));

    [Fact]
    public void ZeroPrice_IsAccepted() =>
        Accept(OrderDto(items: [LineDto(unitPrice: 0m)]));

    [Fact]
    public void EveryProblemInARecord_IsReportedTogether()
    {
        var dto = OrderDto(
            id: null,
            date: "not a date",
            currency: "EUR",
            customer: new CustomerDto { Name = "No id" },
            items: [LineDto(quantity: 0, unitPrice: -5m), LineDto(sku: null)]);

        var rejected = Reject(dto);

        Assert.Equal(
            [
                IssueCodes.OrderIdMissing, IssueCodes.OrderDateInvalid, IssueCodes.CurrencyUnsupported,
                IssueCodes.CustomerIdMissing, IssueCodes.QuantityNotPositive, IssueCodes.PriceNegative, IssueCodes.SkuMissing,
            ],
            Codes(rejected.Issues));
    }

    [Fact]
    public void ItemMessages_SayWhichItem()
    {
        var rejected = Reject(OrderDto(items: [LineDto(), LineDto("HS-700", quantity: 0)]));

        Assert.StartsWith("Item 2 (HS-700)", rejected.Issues[0].Message, StringComparison.Ordinal);
    }

    [Fact]
    public void RejectedOrder_KeepsPositionAndId()
    {
        var outcome = Validate(OrderDto(id: "ORD-1"), OrderDto(id: "ORD-2", date: null));

        var rejected = Assert.Single(outcome.Rejected);
        Assert.Equal(2, rejected.Position);
        Assert.Equal("ORD-2", rejected.OrderId);
        Assert.Equal("ORD-2", rejected.Label);
    }

    [Fact]
    public void DuplicateId_FirstValidOrderWins_IgnoringCase()
    {
        var outcome = Validate(OrderDto(id: "ORD-1"), OrderDto(id: "ord-1"), OrderDto(id: "ORD-2"));

        Assert.Equal(["ORD-1", "ORD-2"], outcome.Accepted.Select(a => a.Order.Id));
        var duplicate = Assert.Single(outcome.Rejected);
        Assert.Equal(2, duplicate.Position);
        Assert.Equal([IssueCodes.OrderIdDuplicate], Codes(duplicate.Issues));
    }

    [Fact]
    public void DuplicateId_RejectedOrderDoesNotClaimTheId()
    {
        // A broken first copy followed by a corrected copy: the corrected one counts.
        var outcome = Validate(OrderDto(id: "ORD-1", date: null), OrderDto(id: "ORD-1"));

        Assert.Equal(2, Assert.Single(outcome.Accepted).Position);
        Assert.Equal(1, Assert.Single(outcome.Rejected).Position);
    }

    [Fact]
    public void ValidateAll_EveryRecordEndsUpInExactlyOneList()
    {
        var outcome = Validate(OrderDto(id: "A"), OrderDto(id: null), OrderDto(id: "A"), OrderDto(id: "B"));

        Assert.Equal(4, outcome.Accepted.Count + outcome.Rejected.Count);
        Assert.Equal([1, 4], outcome.Accepted.Select(a => a.Position));
        Assert.Equal([2, 3], outcome.Rejected.Select(r => r.Position));
    }

    [Fact]
    public void Constructor_NullClock_Throws() =>
        Assert.Throws<ArgumentNullException>(() => new OrderValidator(null!));
}
