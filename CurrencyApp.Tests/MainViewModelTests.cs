using CurrencyApp.Core.Models;
using CurrencyApp.Core.Services;
using CurrencyApp.Core.ViewModels;
using Moq;
using Xunit;

namespace CurrencyApp.Tests;

/// <summary>
/// Тесты ViewModel. Репозиторий и хранилище заменены Moq-моками.
/// Интернет и реальное хранилище приложения не используются.
/// </summary>
public class MainViewModelTests
{
    private static (MainViewModel vm, Mock<IRatesRepository> repo, Mock<IAppStorage> storage)
        Create(Mock<IAppStorage>? storage = null, Mock<IRatesRepository>? repo = null)
    {
        storage ??= CreateStorageMock();
        repo ??= CreateRepositoryMock();

        var vm = new MainViewModel(repo.Object, storage.Object, () => TestData.Today);
        return (vm, repo, storage);
    }

    private static Mock<IAppStorage> CreateStorageMock()
    {
        var data = new Dictionary<string, string>();
        var mock = new Mock<IAppStorage>();

        mock.Setup(x => x.Get(It.IsAny<string>()))
            .Returns((string key) => data.TryGetValue(key, out var value) ? value : null);

        mock.Setup(x => x.Set(It.IsAny<string>(), It.IsAny<string>()))
            .Callback<string, string>((key, value) => data[key] = value);

        return mock;
    }

    private static Mock<IRatesRepository> CreateRepositoryMock()
    {
        var mock = new Mock<IRatesRepository>();
        mock.Setup(x => x.GetRatesAsync(It.IsAny<DateOnly>(), It.IsAny<CancellationToken>()))
            .Returns((DateOnly date, CancellationToken _) => Task.FromResult(TestData.Day(date)));
        return mock;
    }

    private static Currency Find(MainViewModel vm, string code) =>
        vm.Currencies.Single(c => c.Code == code);

    // ---------- Запуск ----------

    [Fact]
    public void NewViewModel_SelectsTodayAsDate()
    {
        var (vm, _, _) = Create();

        Assert.Equal(new DateTime(2024, 5, 15), vm.SelectedDate);
        Assert.Equal(new DateTime(2024, 5, 15), vm.MaximumDate);
    }

    [Fact]
    public async Task InitializeAsync_LoadsRatesForToday_AndSetsDefaults()
    {
        var (vm, repo, _) = Create();

        await vm.InitializeAsync();

        repo.Verify(x => x.GetRatesAsync(TestData.Today, It.IsAny<CancellationToken>()), Times.Once);
        Assert.Equal(4, vm.Currencies.Count);
        Assert.Equal("RUB", vm.FromCurrency?.Code);
        Assert.Equal("USD", vm.ToCurrency?.Code);
        Assert.Equal("1", vm.FromAmount);
        Assert.Equal("0,0125", vm.ToAmount);
        Assert.False(vm.IsBusy);
        Assert.False(vm.HasError);
    }

    // ---------- Пересчёт ----------

    [Fact]
    public async Task EditingFromAmount_RecalculatesToAmount()
    {
        var (vm, _, _) = Create();
        await vm.InitializeAsync();

        vm.FromAmount = "160";

        Assert.Equal("2", vm.ToAmount);
    }

    [Fact]
    public async Task EditingToAmount_RecalculatesFromAmount()
    {
        var (vm, _, _) = Create();
        await vm.InitializeAsync();

        vm.ToAmount = "2";

        Assert.Equal("160", vm.FromAmount);
    }

    [Fact]
    public async Task ChangingFromCurrency_RecalculatesToAmount()
    {
        var (vm, _, _) = Create();
        await vm.InitializeAsync();

        vm.FromCurrency = Find(vm, "EUR");

        Assert.Equal("1,125", vm.ToAmount);
    }

    [Fact]
    public async Task ChangingToCurrency_RecalculatesToAmount()
    {
        var (vm, _, _) = Create();
        await vm.InitializeAsync();

        vm.ToCurrency = Find(vm, "EUR");

        Assert.Equal("0,0111", vm.ToAmount);
    }

    [Fact]
    public async Task CommaAsDecimalSeparator_IsAccepted()
    {
        var (vm, _, _) = Create();
        await vm.InitializeAsync();
        vm.FromCurrency = Find(vm, "USD");
        vm.ToCurrency = Find(vm, "RUB");

        vm.FromAmount = "1,5";

        Assert.Equal("120", vm.ToAmount);
    }

    [Fact]
    public async Task Nominal_IsTakenIntoAccount()
    {
        var (vm, _, _) = Create();
        await vm.InitializeAsync();
        vm.FromCurrency = Find(vm, "JPY");
        vm.ToCurrency = Find(vm, "RUB");

        vm.FromAmount = "100";

        Assert.Equal("50", vm.ToAmount);
    }

    [Theory]
    [InlineData("abc")]
    [InlineData("-5")]
    [InlineData("")]
    public async Task InvalidInput_ClearsTheOtherField(string input)
    {
        var (vm, _, _) = Create();
        await vm.InitializeAsync();

        vm.FromAmount = input;

        Assert.Equal("", vm.ToAmount);
        Assert.Equal(input, vm.FromAmount);
    }

    // ---------- Дата ----------

    [Fact]
    public async Task ChangingDate_LoadsRatesForNewDate()
    {
        var (vm, repo, _) = Create();
        await vm.InitializeAsync();

        var selected = new DateOnly(2024, 5, 10);
        vm.SelectedDate = new DateTime(2024, 5, 10);
        await vm.PendingLoad;

        repo.Verify(x => x.GetRatesAsync(selected, It.IsAny<CancellationToken>()), Times.Once);
        Assert.Equal("Курс на 10 мая 2024", vm.RateInfo);
    }

    [Fact]
    public async Task RateInfo_MentionsActualDate_WhenRatesWereFoundForEarlierDay()
    {
        var repo = new Mock<IRatesRepository>();
        repo.Setup(x => x.GetRatesAsync(It.IsAny<DateOnly>(), It.IsAny<CancellationToken>()))
            .Returns((DateOnly date, CancellationToken _) =>
                Task.FromResult(TestData.Day(date, actual: date.AddDays(-1))));

        var (vm, _, _) = Create(repo: repo);
        await vm.InitializeAsync();

        Assert.Equal("На 15 мая 2024 курсов нет. Показан курс на 14 мая 2024", vm.RateInfo);
    }

    [Fact]
    public async Task DateInFuture_IsClampedToToday()
    {
        var (vm, repo, _) = Create();
        await vm.InitializeAsync();

        vm.SelectedDate = new DateTime(2024, 5, 20);

        Assert.Equal(new DateTime(2024, 5, 15), vm.SelectedDate);
        repo.Verify(x => x.GetRatesAsync(It.IsAny<DateOnly>(), It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task OutdatedResponse_IsIgnored()
    {
        var first = new TaskCompletionSource<RatesDay>();
        var second = new TaskCompletionSource<RatesDay>();
        var repo = new Mock<IRatesRepository>();

        repo.Setup(x => x.GetRatesAsync(It.IsAny<DateOnly>(), It.IsAny<CancellationToken>()))
            .Returns((DateOnly date, CancellationToken _) =>
                date == new DateOnly(2024, 5, 10) ? first.Task :
                date == new DateOnly(2024, 5, 11) ? second.Task :
                Task.FromResult(TestData.Day(date)));

        var (vm, _, _) = Create(repo: repo);
        await vm.InitializeAsync();

        vm.SelectedDate = new DateTime(2024, 5, 10);
        var firstLoad = vm.PendingLoad;
        vm.SelectedDate = new DateTime(2024, 5, 11);
        var secondLoad = vm.PendingLoad;

        second.SetResult(TestData.Day(new DateOnly(2024, 5, 11)));
        await secondLoad;
        first.SetResult(TestData.Day(new DateOnly(2024, 5, 10)));
        await firstLoad;

        Assert.Equal("Курс на 11 мая 2024", vm.RateInfo);
        Assert.False(vm.IsBusy);
    }

    // ---------- Ошибки ----------

    [Fact]
    public async Task ConnectionError_ShowsErrorMessage()
    {
        var repo = new Mock<IRatesRepository>();
        repo.Setup(x => x.GetRatesAsync(It.IsAny<DateOnly>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(new HttpRequestException());

        var (vm, _, _) = Create(repo: repo);
        await vm.InitializeAsync();

        Assert.True(vm.HasError);
        Assert.False(vm.IsBusy);
    }

    [Fact]
    public async Task RatesNotFound_ShowsDedicatedMessage()
    {
        var repo = new Mock<IRatesRepository>();
        repo.Setup(x => x.GetRatesAsync(It.IsAny<DateOnly>(), It.IsAny<CancellationToken>()))
            .Returns((DateOnly date, CancellationToken _) =>
                Task.FromException<RatesDay>(new RatesNotFoundException(date, 14)));

        var (vm, _, _) = Create(repo: repo);
        await vm.InitializeAsync();

        Assert.True(vm.HasError);
        Assert.Contains("не найдены", vm.ErrorMessage);
    }

    [Fact]
    public async Task RefreshCommand_LoadsRatesAgain()
    {
        var (vm, repo, _) = Create();
        await vm.InitializeAsync();

        vm.RefreshCommand.Execute(null);
        await vm.PendingLoad;

        repo.Verify(x => x.GetRatesAsync(TestData.Today, It.IsAny<CancellationToken>()), Times.Exactly(2));
    }

    // ---------- Запоминание ----------

    [Fact]
    public async Task State_IsRestoredByNewViewModel()
    {
        var storage = CreateStorageMock();

        var (first, _, _) = Create(storage: storage);
        await first.InitializeAsync();
        first.FromCurrency = Find(first, "USD");
        first.ToCurrency = Find(first, "EUR");
        first.FromAmount = "10";
        first.SelectedDate = new DateTime(2024, 5, 10);
        await first.PendingLoad;

        var (second, _, _) = Create(storage: storage);
        await second.InitializeAsync();

        Assert.Equal(new DateTime(2024, 5, 10), second.SelectedDate);
        Assert.Equal("USD", second.FromCurrency?.Code);
        Assert.Equal("EUR", second.ToCurrency?.Code);
        Assert.Equal("10", second.FromAmount);
        Assert.Equal("8,8889", second.ToAmount);
    }
}