using Microsoft.Extensions.Time.Testing;
using OrderProcessing.Core.Domain;
using OrderProcessing.Core.Input;
using OrderProcessing.Core.Pricing;

namespace OrderProcessing.Core.Tests;

/// <summary>Builders that keep tests short: only the detail a test cares about is spelled out.</summary>
internal static class TestData
{
    /// <summary>"Now" for every test: 3 Dec 2026, 09:00 UTC.</summary>
    public static readonly DateTimeOffset Now = new(2026, 12, 3, 9, 0, 0, TimeSpan.Zero);

    public static readonly TimeSpan Nairobi = TimeSpan.FromHours(3);

    public static FakeTimeProvider Clock() => new(Now);

    public static DateTimeOffset At(int day, int hour = 10) => new(2026, 11, day, hour, 0, 0, Nairobi);

    public static Customer Customer(string id = "C-001", CustomerTier tier = CustomerTier.Standard, string? name = null) =>
        new(id, name ?? $"Customer {id}", tier);

    public static OrderLine Line(string sku = "SKU-1", int quantity = 1, decimal unitPrice = 100m, string? name = null) =>
        new(sku, name ?? $"Product {sku}", quantity, unitPrice);

    public static Order Order(
        string id = "ORD-1",
        Customer? customer = null,
        DateTimeOffset? placedAt = null,
        string? promo = null,
        params OrderLine[] lines) =>
        new(id, placedAt ?? At(24), customer ?? Customer(), lines.Length == 0 ? [Line()] : lines, promo);

    /// <summary>Prices with the standard rules.</summary>
    public static PricedOrder Priced(Order order) => PricingEngine.CreateDefault().Price(order);

    public static OrderLineDto LineDto(string? sku = "SKU-1", decimal? quantity = 1, decimal? unitPrice = 100m, string? name = "Widget") =>
        new() { Sku = sku, Name = name, Quantity = quantity, UnitPrice = unitPrice };

    public static OrderDto OrderDto(
        string? id = "ORD-1",
        string? date = "2026-11-24T10:00:00+03:00",
        CustomerDto? customer = null,
        IReadOnlyList<OrderLineDto?>? items = null,
        string? currency = null,
        string? promo = null,
        bool noCustomer = false) =>
        new()
        {
            OrderId = id,
            OrderDate = date,
            Customer = noCustomer ? null : customer ?? new CustomerDto { Id = "C-001", Name = "Amina", Tier = "Gold" },
            Items = items ?? [LineDto()],
            Currency = currency,
            PromoCode = promo,
        };

    public static OrderRecord Record(OrderDto dto, int position = 1) => new(position, dto);
}
