using CurrencyServer;
using Microsoft.Extensions.Caching.Memory;
using System.Net;
using Xunit;

namespace CurrencyApp.Tests;

/// <summary>Тесты кеширующего прокси сервера. Вместо настоящего cbr-xml-daily.ru подставлен счётчик запросов.</summary>
public class CbrProxyTests
{
    private sealed class FakeCbrHandler : HttpMessageHandler
    {
        public List<string> Urls { get; } = new();
        public Func<string, HttpStatusCode> StatusFor { get; set; } = _ => HttpStatusCode.OK;

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        {
            var url = request.RequestUri!.AbsolutePath;
            Urls.Add(url);

            var status = StatusFor(url);
            return Task.FromResult(new HttpResponseMessage(status) { Content = new StringContent("{\"Valute\":{}}") });
        }
    }

    private sealed class FixedTime : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => new(2024, 5, 15, 12, 0, 0, TimeSpan.Zero);
    }

    private static CbrProxy Create(FakeCbrHandler handler) =>
        new(new HttpClient(handler) { BaseAddress = new Uri("https://cbr.test/") },
            new MemoryCache(new MemoryCacheOptions()),
            new FixedTime());

    [Fact]
    public async Task FirstRequest_GoesToCbr_WithArchiveUrl()
    {
        var handler = new FakeCbrHandler();
        var proxy = Create(handler);

        var result = await proxy.GetRatesAsync(new DateOnly(2024, 5, 10));

        Assert.False(result.FromCache);
        Assert.NotNull(result.Json);
        Assert.Equal(new[] { "/archive/2024/05/10/daily_json.js" }, handler.Urls);
    }

    [Fact]
    public async Task SecondRequestForSameDate_IsServedFromCache()
    {
        var handler = new FakeCbrHandler();
        var proxy = Create(handler);

        await proxy.GetRatesAsync(new DateOnly(2024, 5, 10));
        var second = await proxy.GetRatesAsync(new DateOnly(2024, 5, 10));

        Assert.True(second.FromCache);
        Assert.Single(handler.Urls);
    }

    [Fact]
    public async Task DifferentDates_AreRequestedSeparately()
    {
        var handler = new FakeCbrHandler();
        var proxy = Create(handler);

        await proxy.GetRatesAsync(new DateOnly(2024, 5, 10));
        await proxy.GetRatesAsync(new DateOnly(2024, 5, 9));

        Assert.Equal(2, handler.Urls.Count);
    }

    [Fact]
    public async Task NotFound_ReturnsNullJson_AndIsCachedToo()
    {
        var handler = new FakeCbrHandler { StatusFor = _ => HttpStatusCode.NotFound };
        var proxy = Create(handler);

        var first = await proxy.GetRatesAsync(new DateOnly(2024, 5, 12));
        var second = await proxy.GetRatesAsync(new DateOnly(2024, 5, 12));

        Assert.Null(first.Json);
        Assert.Null(second.Json);
        Assert.True(second.FromCache);
        Assert.Single(handler.Urls);
    }

    [Fact]
    public async Task ServerError_Throws_AndIsNotCached()
    {
        var handler = new FakeCbrHandler { StatusFor = _ => HttpStatusCode.InternalServerError };
        var proxy = Create(handler);

        await Assert.ThrowsAsync<HttpRequestException>(() => proxy.GetRatesAsync(new DateOnly(2024, 5, 10)));
        await Assert.ThrowsAsync<HttpRequestException>(() => proxy.GetRatesAsync(new DateOnly(2024, 5, 10)));

        Assert.Equal(2, handler.Urls.Count); // ошибка не запомнилась, второй запрос снова пошёл к ЦБ
    }
}
