using Microsoft.Extensions.Time.Testing;
using OrderProcessing.Core.Domain;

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
}
