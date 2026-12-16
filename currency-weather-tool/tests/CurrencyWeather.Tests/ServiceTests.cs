using CurrencyWeather.Core.Currency;
using CurrencyWeather.Core.Http;
using CurrencyWeather.Core.Weather;

namespace CurrencyWeather.Tests;

public sealed class ServiceTests
{
    private static ApiClient Api(FakeHandler handler) =>
        new(new HttpClient(handler), new RetryOptions { MaxRetries = 0 }, TimeProvider.System);

    private static CurrencyCode Code(string text) =>
        CurrencyCode.TryParse(text, out var code) ? code : throw new InvalidOperationException(text);

    private static Task<Conversion> Convert(string body, string to = "KES") =>
        new CurrencyService(Api(FakeHandler.Sequence(() => Http.Json(body))))
            .ConvertAsync(100, Code("usd"), Code(to), CancellationToken.None);

    private static async Task<ApiErrorKind> KindOf(Func<Task> action) =>
        (await Assert.ThrowsAsync<ApiException>(action)).Kind;

    [Fact]
    public async Task Convert_KnownCurrencies_MultipliesByTheRate()
    {
        var conversion = await Convert(Http.Rates);

        Assert.Equal(12_925m, conversion.Result);
        Assert.Equal(new DateTimeOffset(2026, 12, 15, 0, 2, 31, TimeSpan.Zero), conversion.RateUpdatedAt);
    }

    [Fact]
    public async Task Convert_UnknownTarget_IsNotFound() =>
        Assert.Equal(ApiErrorKind.NotFound, await KindOf(() => Convert(Http.Rates, "ZZZ")));

    [Fact]
    public async Task Convert_UnknownSourceReportedWithHttp200_IsNotFound() =>
        Assert.Equal(
            ApiErrorKind.NotFound,
            await KindOf(() => Convert("""{"result":"error","error-type":"unsupported-code"}""")));

    [Theory]
    [InlineData("{}")]
    [InlineData("""{"result":"error","error-type":"something-new"}""")]
    [InlineData("""{"result":"success","time_last_update_unix":1}""")]
    [InlineData("""{"result":"success","time_last_update_unix":1,"rates":{"KES":0}}""")]
    [InlineData("""{"result":"success","time_last_update_unix":1,"rates":{"KES":1e20}}""")]
    public async Task Convert_UnusableData_IsInvalidResponse(string body) =>
        Assert.Equal(ApiErrorKind.InvalidResponse, await KindOf(() => Convert(body)));

    [Theory]
    [InlineData("usd", "USD")]
    [InlineData(" Kes ", "KES")]
    [InlineData("US", null)]
    [InlineData("U5D", null)]
    [InlineData("ÜSD", null)]
    [InlineData(null, null)]
    public void CurrencyCode_TryParse_AcceptsThreeAsciiLetters(string? text, string? expected)
    {
        var parsed = CurrencyCode.TryParse(text, out var code);

        Assert.Equal(expected is not null, parsed);
        Assert.Equal(expected, code?.Value);
    }

    [Fact]
    public async Task Weather_KnownCity_UsesItsCoordinatesForTheForecast()
    {
        var handler = new FakeHandler((request, _) => Task.FromResult(Http.Healthy(request.RequestUri!)));

        var report = await new WeatherService(Api(handler)).GetCurrentAsync("Nairobi", "KE", CancellationToken.None);

        Assert.Equal("Nairobi, Nairobi County, Kenya", report.Place);
        Assert.Equal("Clear sky", report.Conditions);
        Assert.Equal(23.0, report.TemperatureC);
        Assert.Equal(21.3, report.FeelsLikeC);
        Assert.Equal(new DateTime(2026, 12, 15, 18, 15, 0), report.ObservedAt);
        Assert.Contains("countryCode=KE", handler.Requests[0].Query, StringComparison.Ordinal);
        Assert.Contains("latitude=-1.28333&longitude=36.81667", handler.Requests[1].Query, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Weather_CityWithSpecialCharacters_IsEscaped()
    {
        var handler = FakeHandler.Sequence(() => Http.Json("{}"));

        await KindOf(() => new WeatherService(Api(handler)).GetCurrentAsync("A&count=9 é", null, CancellationToken.None));

        Assert.Equal("?name=A%26count%3D9%20%C3%A9&count=1", Assert.Single(handler.Requests).Query);
    }

    [Theory]
    [InlineData("{}", ApiErrorKind.NotFound)]
    [InlineData("""{"results":[]}""", ApiErrorKind.NotFound)]
    [InlineData("""{"results":[{"name":"Nowhere"}]}""", ApiErrorKind.InvalidResponse)]
    public async Task Weather_NoUsablePlace_FailsWithoutAskingForAForecast(string body, ApiErrorKind expected)
    {
        var handler = FakeHandler.Sequence(() => Http.Json(body));

        Assert.Equal(expected, await KindOf(() =>
            new WeatherService(Api(handler)).GetCurrentAsync("Nowhere", null, CancellationToken.None)));
        Assert.Single(handler.Requests);
    }

    [Fact]
    public async Task Weather_MissingReading_IsInvalidRatherThanZero()
    {
        var handler = FakeHandler.Sequence(
            () => Http.Json(Http.Nairobi),
            () => Http.Json("""{"current":{"time":"2026-12-15T18:15","weather_code":0}}"""));

        Assert.Equal(ApiErrorKind.InvalidResponse, await KindOf(() =>
            new WeatherService(Api(handler)).GetCurrentAsync("Nairobi", null, CancellationToken.None)));
    }

    [Theory]
    [InlineData(3, "Overcast")]
    [InlineData(95, "Thunderstorm")]
    [InlineData(1234, "Unknown conditions (code 1234)")]
    public void WeatherCodes_Describe_CoversKnownAndUnknownCodes(int code, string expected) =>
        Assert.Equal(expected, WeatherCodes.Describe(code));
}
