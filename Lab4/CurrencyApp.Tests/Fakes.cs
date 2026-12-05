using CurrencyApp.Core.Models;
using CurrencyApp.Core.Services;

namespace CurrencyApp.Tests;

/// <summary>Общие тестовые данные.</summary>
internal static class TestData
{
    // «Сегодня» во всех тестах: среда, 15 мая 2024
    public static readonly DateOnly Today = new(2024, 5, 15);

    public static IReadOnlyList<Currency> Currencies(decimal usd = 80m) => new List<Currency>
    {
        new Currency("RUB", "Российский рубль", 1, 1m),
        new Currency("USD", "Доллар США", 1, usd),
        new Currency("EUR", "Евро", 1, 90m),
        new Currency("JPY", "Японских иен", 100, 50m) // 100 иен стоят 50 рублей
    };

    public static RatesDay Day(DateOnly requested, DateOnly? actual = null, decimal usd = 80m) =>
        new(requested, actual ?? requested, Currencies(usd));
}

/// <summary>Хранилище в памяти вместо Preferences.</summary>
internal sealed class FakeStorage : IAppStorage
{
    private readonly Dictionary<string, string> _data = new();

    public string? Get(string key) => _data.TryGetValue(key, out var value) ? value : null;

    public void Set(string key, string value) => _data[key] = value;
}

/// <summary>Подмена репозитория для тестов ViewModel: запоминает запросы и отвечает как задано.</summary>
internal sealed class FakeRepository : IRatesRepository
{
    public List<DateOnly> Requests { get; } = new();

    public Func<DateOnly, Task<RatesDay>> Handler { get; set; } =
        date => Task.FromResult(TestData.Day(date));

    public Task<RatesDay> GetRatesAsync(DateOnly date, CancellationToken ct = default)
    {
        Requests.Add(date);
        return Handler(date);
    }
}

/// <summary>Подмена сервера для тестов репозитория: знает, за какие дни есть курсы.</summary>
internal sealed class FakeRatesApi : IRatesApi
{
    public Dictionary<DateOnly, IReadOnlyList<Currency>> Available { get; } = new();

    public List<DateOnly> Calls { get; } = new();

    /// <summary>Если задано, любой запрос завершается этой ошибкой (как при обрыве связи).</summary>
    public Exception? Failure { get; set; }

    public Task<IReadOnlyList<Currency>?> GetCurrenciesAsync(DateOnly date, CancellationToken ct = default)
    {
        Calls.Add(date);

        if (Failure is not null)
            return Task.FromException<IReadOnlyList<Currency>?>(Failure);

        return Task.FromResult<IReadOnlyList<Currency>?>(
            Available.TryGetValue(date, out var currencies) ? currencies : null);
    }
}
