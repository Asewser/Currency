using CurrencyApp.Core.Models;

namespace CurrencyApp.Tests;

/// <summary>Общие тестовые данные для всех тестов.</summary>
internal static class TestData
{
    // «Сегодня» во всех тестах: среда, 15 мая 2024.
    public static readonly DateOnly Today = new(2024, 5, 15);

    public static IReadOnlyList<Currency> Currencies(decimal usd = 80m) => new List<Currency>
    {
        new Currency("RUB", "Российский рубль", 1, 1m),
        new Currency("USD", "Доллар США", 1, usd),
        new Currency("EUR", "Евро", 1, 90m),
        new Currency("JPY", "Японских иен", 100, 50m)
    };

    public static RatesDay Day(DateOnly requested, DateOnly? actual = null, decimal usd = 80m) =>
        new(requested, actual ?? requested, Currencies(usd));
}