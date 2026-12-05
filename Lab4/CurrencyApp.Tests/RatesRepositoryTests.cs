using CurrencyApp.Core.Models;
using CurrencyApp.Core.Services;
using Xunit;

namespace CurrencyApp.Tests;

/// <summary>Тесты поиска ближайшего курса и запоминания курсов на устройстве.</summary>
public class RatesRepositoryTests
{
    // Календарь для тестов: 10 мая 2024 пятница, 11 и 12 мая выходные, 15 мая среда ("сегодня")
    private static readonly DateOnly Friday = new(2024, 5, 10);
    private static readonly DateOnly Sunday = new(2024, 5, 12);

    private static (RatesRepository repo, FakeRatesApi api, FakeStorage storage) Create()
    {
        var api = new FakeRatesApi();
        var storage = new FakeStorage();
        var repo = new RatesRepository(api, storage, () => TestData.Today);
        return (repo, api, storage);
    }

    [Fact]
    public async Task ExactDateFound_IsReturnedWithoutWalkingBack()
    {
        var (repo, api, _) = Create();
        api.Available[Friday] = TestData.Currencies();

        var result = await repo.GetRatesAsync(Friday);

        Assert.Equal(Friday, result.RequestedDate);
        Assert.Equal(Friday, result.ActualDate);
        Assert.True(result.IsExactDate);
        Assert.Equal(new[] { Friday }, api.Calls);
    }

    [Fact]
    public async Task MissingDate_WalksBackToNearestDay()
    {
        var (repo, api, _) = Create();
        api.Available[Friday] = TestData.Currencies();

        var result = await repo.GetRatesAsync(Sunday);

        Assert.Equal(Sunday, result.RequestedDate);
        Assert.Equal(Friday, result.ActualDate);
        Assert.False(result.IsExactDate);
        Assert.Equal(new[] { Sunday, Sunday.AddDays(-1), Friday }, api.Calls);
    }

    [Fact]
    public async Task NothingFound_ThrowsAfterMaxDaysBack()
    {
        var (repo, api, _) = Create();

        var ex = await Assert.ThrowsAsync<RatesNotFoundException>(() => repo.GetRatesAsync(Friday));

        Assert.Equal(RatesRepository.MaxDaysBack, ex.DaysBack);
        Assert.Equal(RatesRepository.MaxDaysBack + 1, api.Calls.Count);
    }

    [Fact]
    public async Task PastDate_IsServedFromDeviceMemoryTheSecondTime()
    {
        var (repo, api, _) = Create();
        api.Available[Friday] = TestData.Currencies();

        await repo.GetRatesAsync(Friday);
        var second = await repo.GetRatesAsync(Friday);

        Assert.Single(api.Calls);
        Assert.Equal(Friday, second.ActualDate);
        Assert.Equal(4, second.Currencies.Count);
    }

    [Fact]
    public async Task Today_IsAlwaysRequestedAgain()
    {
        var (repo, api, _) = Create();
        api.Available[TestData.Today] = TestData.Currencies();

        await repo.GetRatesAsync(TestData.Today);
        await repo.GetRatesAsync(TestData.Today);

        Assert.Equal(2, api.Calls.Count);
    }

    [Fact]
    public async Task ConnectionError_FallsBackToSavedRates()
    {
        var (repo, api, _) = Create();
        api.Available[TestData.Today] = TestData.Currencies();
        await repo.GetRatesAsync(TestData.Today);

        api.Failure = new HttpRequestException();
        var result = await repo.GetRatesAsync(TestData.Today);

        Assert.Equal(TestData.Today, result.ActualDate);
    }

    [Fact]
    public async Task ConnectionError_WithoutSavedRates_Throws()
    {
        var (repo, api, _) = Create();
        api.Failure = new HttpRequestException();

        await Assert.ThrowsAsync<HttpRequestException>(() => repo.GetRatesAsync(Friday));
    }

    [Fact]
    public async Task FutureDate_IsReplacedByToday()
    {
        var (repo, api, _) = Create();
        api.Available[TestData.Today] = TestData.Currencies();

        var result = await repo.GetRatesAsync(TestData.Today.AddDays(3));

        Assert.Equal(TestData.Today, result.RequestedDate);
    }
}
