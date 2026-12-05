using CurrencyApp.Core.Models;
using CurrencyApp.Core.Services;
using CurrencyApp.Core.ViewModels;
using Xunit;

namespace CurrencyApp.Tests;

/// <summary>
/// Тесты ViewModel. Вместо настоящих сервера и хранилища используются подмены,
/// поэтому тесты быстрые и не требуют интернета.
/// Курсы в тестах: 1 USD = 80 руб, 1 EUR = 90 руб, 100 JPY = 50 руб.
/// </summary>
public class MainViewModelTests
{
    private static (MainViewModel vm, FakeRepository repo, FakeStorage storage) Create(
        FakeStorage? storage = null, FakeRepository? repo = null)
    {
        storage ??= new FakeStorage();
        repo ??= new FakeRepository();
        var vm = new MainViewModel(repo, storage, () => TestData.Today);
        return (vm, repo, storage);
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

        Assert.Equal(new[] { TestData.Today }, repo.Requests);
        Assert.Equal(4, vm.Currencies.Count);
        Assert.Equal("RUB", vm.FromCurrency?.Code);
        Assert.Equal("USD", vm.ToCurrency?.Code);
        Assert.Equal("1", vm.FromAmount);
        Assert.Equal("0,0125", vm.ToAmount); // 1 / 80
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

        Assert.Equal("2", vm.ToAmount); // 160 руб = 2 USD
    }

    [Fact]
    public async Task EditingToAmount_RecalculatesFromAmount()
    {
        var (vm, _, _) = Create();
        await vm.InitializeAsync();

        vm.ToAmount = "2";

        Assert.Equal("160", vm.FromAmount); // 2 USD = 160 руб
    }

    [Fact]
    public async Task ChangingFromCurrency_RecalculatesToAmount()
    {
        var (vm, _, _) = Create();
        await vm.InitializeAsync();

        vm.FromCurrency = Find(vm, "EUR"); // 1 EUR в USD

        Assert.Equal("1,125", vm.ToAmount); // 90 / 80
    }

    [Fact]
    public async Task ChangingToCurrency_RecalculatesToAmount()
    {
        var (vm, _, _) = Create();
        await vm.InitializeAsync();

        vm.ToCurrency = Find(vm, "EUR"); // 1 руб в EUR

        Assert.Equal("0,0111", vm.ToAmount); // 1 / 90, округлено до 4 знаков
    }

    [Fact]
    public async Task CommaAsDecimalSeparator_IsAccepted()
    {
        var (vm, _, _) = Create();
        await vm.InitializeAsync();
        vm.FromCurrency = Find(vm, "USD");
        vm.ToCurrency = Find(vm, "RUB");

        vm.FromAmount = "1,5";

        Assert.Equal("120", vm.ToAmount); // 1,5 USD = 120 руб
    }

    [Fact]
    public async Task Nominal_IsTakenIntoAccount()
    {
        var (vm, _, _) = Create();
        await vm.InitializeAsync();
        vm.FromCurrency = Find(vm, "JPY");
        vm.ToCurrency = Find(vm, "RUB");

        vm.FromAmount = "100";

        Assert.Equal("50", vm.ToAmount); // 100 иен = 50 руб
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
        Assert.Equal(input, vm.FromAmount); // то, что ввёл пользователь, не меняется
    }

    // ---------- Дата ----------

    [Fact]
    public async Task ChangingDate_LoadsRatesForNewDate()
    {
        var (vm, repo, _) = Create();
        await vm.InitializeAsync();

        vm.SelectedDate = new DateTime(2024, 5, 10);
        await vm.PendingLoad;

        Assert.Equal(new DateOnly(2024, 5, 10), repo.Requests.Last());
        Assert.Equal("Курс на 10 мая 2024", vm.RateInfo);
    }

    [Fact]
    public async Task RateInfo_MentionsActualDate_WhenRatesWereFoundForEarlierDay()
    {
        var repo = new FakeRepository
        {
            Handler = date => Task.FromResult(TestData.Day(date, actual: date.AddDays(-1)))
        };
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
        Assert.Single(repo.Requests); // повторной загрузки не было
    }

    [Fact]
    public async Task OutdatedResponse_IsIgnored()
    {
        var first = new TaskCompletionSource<RatesDay>();
        var second = new TaskCompletionSource<RatesDay>();
        var repo = new FakeRepository
        {
            Handler = date =>
                date == new DateOnly(2024, 5, 10) ? first.Task :
                date == new DateOnly(2024, 5, 11) ? second.Task :
                Task.FromResult(TestData.Day(date))
        };
        var (vm, _, _) = Create(repo: repo);
        await vm.InitializeAsync();

        vm.SelectedDate = new DateTime(2024, 5, 10);
        var firstLoad = vm.PendingLoad;
        vm.SelectedDate = new DateTime(2024, 5, 11);
        var secondLoad = vm.PendingLoad;

        // Ответ на более новый запрос приходит раньше, чем на старый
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
        var repo = new FakeRepository
        {
            Handler = _ => Task.FromException<RatesDay>(new HttpRequestException())
        };
        var (vm, _, _) = Create(repo: repo);

        await vm.InitializeAsync();

        Assert.True(vm.HasError);
        Assert.False(vm.IsBusy);
    }

    [Fact]
    public async Task RatesNotFound_ShowsDedicatedMessage()
    {
        var repo = new FakeRepository
        {
            Handler = date => Task.FromException<RatesDay>(new RatesNotFoundException(date, 14))
        };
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

        Assert.Equal(2, repo.Requests.Count);
    }

    // ---------- Запоминание ----------

    [Fact]
    public async Task State_IsRestoredByNewViewModel()
    {
        var storage = new FakeStorage();
        var (first, _, _) = Create(storage: storage);
        await first.InitializeAsync();
        first.FromCurrency = Find(first, "USD");
        first.ToCurrency = Find(first, "EUR");
        first.FromAmount = "10";
        first.SelectedDate = new DateTime(2024, 5, 10);
        await first.PendingLoad;

        // «Перезапуск приложения»: новая ViewModel с тем же хранилищем
        var (second, _, _) = Create(storage: storage);
        await second.InitializeAsync();

        Assert.Equal(new DateTime(2024, 5, 10), second.SelectedDate);
        Assert.Equal("USD", second.FromCurrency?.Code);
        Assert.Equal("EUR", second.ToCurrency?.Code);
        Assert.Equal("10", second.FromAmount);
        Assert.Equal("8,8889", second.ToAmount); // 10 USD = 800 руб = 8,8889 EUR
    }
}
