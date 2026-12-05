using CurrencyServer;
using Microsoft.Extensions.Caching.Memory;
using Moq;
using Moq.Protected;
using System.Net;
using Xunit;

namespace CurrencyApp.Tests;

/// <summary>Тесты прокси. HTTP-обработчик замокан через Moq.Protected.</summary>
public class CbrProxyTests
{
    private sealed class FixedTime : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() =>
            new(2024, 5, 15, 12, 0, 0, TimeSpan.Zero);
    }

    private static (CbrProxy proxy, Mock<HttpMessageHandler> handler) Create(
        HttpStatusCode status = HttpStatusCode.OK)
    {
        var handler = new Mock<HttpMessageHandler>(MockBehavior.Strict);
        handler.Protected()
            .Setup<Task<HttpResponseMessage>>(
                "SendAsync",
                ItExpr.IsAny<HttpRequestMessage>(),
                ItExpr.IsAny<CancellationToken>())
            .ReturnsAsync(() => new HttpResponseMessage(status)
            {
                Content = new StringContent("{\"Valute\":{}}")
            });

        var client = new HttpClient(handler.Object)
        {
            BaseAddress = new Uri("https://cbr.test/")
        };

        var proxy = new CbrProxy(
            client,
            new MemoryCache(new MemoryCacheOptions()),
            new FixedTime());

        return (proxy, handler);
    }

    [Fact]
    public async Task FirstRequest_GoesToCbr_WithArchiveUrl()
    {
        var (proxy, handler) = Create();

        var result = await proxy.GetRatesAsync(new DateOnly(2024, 5, 10));

        Assert.False(result.FromCache);
        Assert.NotNull(result.Json);
        handler.Protected().Verify(
            "SendAsync",
            Times.Once(),
            ItExpr.Is<HttpRequestMessage>(r =>
                r.RequestUri!.AbsolutePath == "/archive/2024/05/10/daily_json.js"),
            ItExpr.IsAny<CancellationToken>());
    }

    [Fact]
    public async Task SecondRequestForSameDate_IsServedFromCache()
    {
        var (proxy, handler) = Create();

        await proxy.GetRatesAsync(new DateOnly(2024, 5, 10));
        var second = await proxy.GetRatesAsync(new DateOnly(2024, 5, 10));

        Assert.True(second.FromCache);
        handler.Protected().Verify(
            "SendAsync", Times.Once(),
            ItExpr.IsAny<HttpRequestMessage>(),
            ItExpr.IsAny<CancellationToken>());
    }

    [Fact]
    public async Task DifferentDates_AreRequestedSeparately()
    {
        var (proxy, handler) = Create();

        await proxy.GetRatesAsync(new DateOnly(2024, 5, 10));
        await proxy.GetRatesAsync(new DateOnly(2024, 5, 9));

        handler.Protected().Verify(
            "SendAsync", Times.Exactly(2),
            ItExpr.IsAny<HttpRequestMessage>(),
            ItExpr.IsAny<CancellationToken>());
    }

    [Fact]
    public async Task NotFound_ReturnsNullJson_AndIsCachedToo()
    {
        var (proxy, handler) = Create(HttpStatusCode.NotFound);

        var first = await proxy.GetRatesAsync(new DateOnly(2024, 5, 12));
        var second = await proxy.GetRatesAsync(new DateOnly(2024, 5, 12));

        Assert.Null(first.Json);
        Assert.Null(second.Json);
        Assert.True(second.FromCache);
        handler.Protected().Verify(
            "SendAsync", Times.Once(),
            ItExpr.IsAny<HttpRequestMessage>(),
            ItExpr.IsAny<CancellationToken>());
    }

    [Fact]
    public async Task ServerError_Throws_AndIsNotCached()
    {
        var (proxy, handler) = Create(HttpStatusCode.InternalServerError);

        await Assert.ThrowsAsync<HttpRequestException>(
            () => proxy.GetRatesAsync(new DateOnly(2024, 5, 10)));
        await Assert.ThrowsAsync<HttpRequestException>(
            () => proxy.GetRatesAsync(new DateOnly(2024, 5, 10)));

        handler.Protected().Verify(
            "SendAsync", Times.Exactly(2),
            ItExpr.IsAny<HttpRequestMessage>(),
            ItExpr.IsAny<CancellationToken>());
    }
}