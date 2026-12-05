using CurrencyApp.Core.Models;
using CurrencyApp.Core.Services;
using Moq;
using Xunit;

namespace CurrencyApp.Tests;

/// <summary>Тесты поиска ближайшего курса и сохранения курсов. API и хранилище заменены Moq-моками.</summary>
public class RatesRepositoryTests
{
    private static readonly DateOnly Friday = new(2024, 5, 10);
    private static readonly DateOnly Sunday = new(2024, 5, 12);

    private static (RatesRepository repo, Mock<IRatesApi> api, Mock<IAppStorage> storage)
        Create()
    {
        var api = new Mock<IRatesApi>();
        var saved = new Dictionary<string, string>();
        var storage = new Mock<IAppStorage>();

        storage.Setup(x => x.Get(It.IsAny<string>()))
            .Returns((string key) => saved.TryGetValue(key, out var value) ? value : null);
        storage.Setup(x => x.Set(It.IsAny<string>(), It.IsAny<string>()))
            .Callback<string, string>((key, value) => saved[key] = value);

        api.Setup(x => x.GetCurrenciesAsync(It.IsAny<DateOnly>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((IReadOnlyList<Currency>?)null);

        var repo = new RatesRepository(api.Object, storage.Object, () => TestData.Today);
        return (repo, api, storage);
    }

    [Fact]
    public async Task ExactDateFound_IsReturnedWithoutWalkingBack()
    {
        var (repo, api, _) = Create();
        api.Setup(x => x.GetCurrenciesAsync(Friday, It.IsAny<CancellationToken>()))
            .ReturnsAsync(TestData.Currencies());

        var result = await repo.GetRatesAsync(Friday);

        Assert.Equal(Friday, result.RequestedDate);
        Assert.Equal(Friday, result.ActualDate);
        Assert.True(result.IsExactDate);
        api.Verify(x => x.GetCurrenciesAsync(Friday, It.IsAny<CancellationToken>()), Times.Once);
        api.Verify(x => x.GetCurrenciesAsync(It.Is<DateOnly>(d => d != Friday), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task MissingDate_WalksBackToNearestDay()
    {
        var (repo, api, _) = Create();
        api.Setup(x => x.GetCurrenciesAsync(Friday, It.IsAny<CancellationToken>()))
            .ReturnsAsync(TestData.Currencies());

        var result = await repo.GetRatesAsync(Sunday);

        Assert.Equal(Sunday, result.RequestedDate);
        Assert.Equal(Friday, result.ActualDate);
        Assert.False(result.IsExactDate);
        api.Verify(x => x.GetCurrenciesAsync(Sunday, It.IsAny<CancellationToken>()), Times.Once);
        api.Verify(x => x.GetCurrenciesAsync(Sunday.AddDays(-1), It.IsAny<CancellationToken>()), Times.Once);
        api.Verify(x => x.GetCurrenciesAsync(Friday, It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task NothingFound_ThrowsAfterMaxDaysBack()
    {
        var (repo, api, _) = Create();

        var ex = await Assert.ThrowsAsync<RatesNotFoundException>(() => repo.GetRatesAsync(Friday));

        Assert.Equal(RatesRepository.MaxDaysBack, ex.DaysBack);
        api.Verify(x => x.GetCurrenciesAsync(It.IsAny<DateOnly>(), It.IsAny<CancellationToken>()),
            Times.Exactly(RatesRepository.MaxDaysBack + 1));
    }

    [Fact]
    public async Task PastDate_IsServedFromDeviceMemoryTheSecondTime()
    {
        var (repo, api, _) = Create();
        api.Setup(x => x.GetCurrenciesAsync(Friday, It.IsAny<CancellationToken>()))
            .ReturnsAsync(TestData.Currencies());

        await repo.GetRatesAsync(Friday);
        var second = await repo.GetRatesAsync(Friday);

        api.Verify(x => x.GetCurrenciesAsync(Friday, It.IsAny<CancellationToken>()), Times.Once);
        Assert.Equal(Friday, second.ActualDate);
        Assert.Equal(4, second.Currencies.Count);
    }

    [Fact]
    public async Task Today_IsAlwaysRequestedAgain()
    {
        var (repo, api, _) = Create();
        api.Setup(x => x.GetCurrenciesAsync(TestData.Today, It.IsAny<CancellationToken>()))
            .ReturnsAsync(TestData.Currencies());

        await repo.GetRatesAsync(TestData.Today);
        await repo.GetRatesAsync(TestData.Today);

        api.Verify(x => x.GetCurrenciesAsync(TestData.Today, It.IsAny<CancellationToken>()), Times.Exactly(2));
    }

    [Fact]
    public async Task ConnectionError_FallsBackToSavedRates()
    {
        var (repo, api, _) = Create();
        api.Setup(x => x.GetCurrenciesAsync(TestData.Today, It.IsAny<CancellationToken>()))
            .ReturnsAsync(TestData.Currencies());

        await repo.GetRatesAsync(TestData.Today);

        api.Setup(x => x.GetCurrenciesAsync(TestData.Today, It.IsAny<CancellationToken>()))
            .ThrowsAsync(new HttpRequestException());

        var result = await repo.GetRatesAsync(TestData.Today);

        Assert.Equal(TestData.Today, result.ActualDate);
    }

    [Fact]
    public async Task ConnectionError_WithoutSavedRates_Throws()
    {
        var (repo, api, _) = Create();
        api.Setup(x => x.GetCurrenciesAsync(It.IsAny<DateOnly>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(new HttpRequestException());

        await Assert.ThrowsAsync<HttpRequestException>(() => repo.GetRatesAsync(Friday));
    }

    [Fact]
    public async Task FutureDate_IsReplacedByToday()
    {
        var (repo, api, _) = Create();
        api.Setup(x => x.GetCurrenciesAsync(TestData.Today, It.IsAny<CancellationToken>()))
            .ReturnsAsync(TestData.Currencies());

        var result = await repo.GetRatesAsync(TestData.Today.AddDays(3));

        Assert.Equal(TestData.Today, result.RequestedDate);
        api.Verify(x => x.GetCurrenciesAsync(TestData.Today, It.IsAny<CancellationToken>()), Times.Once);
    }
}