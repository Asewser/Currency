using System.Text.Json;
using CurrencyApp.Core.Models;

namespace CurrencyApp.Core.Services;

/// <summary>Разбирает JSON ответа cbr-xml-daily.ru в список валют.</summary>
public static class CbrParser
{
    public const string RubleName = "Российский рубль";

    public static IReadOnlyList<Currency> Parse(string json)
    {
        using var doc = JsonDocument.Parse(json);

        var list = new List<Currency>();
        foreach (var item in doc.RootElement.GetProperty("Valute").EnumerateObject())
        {
            var v = item.Value;
            var nominal = v.GetProperty("Nominal").GetInt32();

            list.Add(new Currency(
                v.GetProperty("CharCode").GetString() ?? item.Name,
                (v.GetProperty("Name").GetString() ?? item.Name).Trim(),
                nominal > 0 ? nominal : 1,
                v.GetProperty("Value").GetDecimal()));
        }

        list.Sort((a, b) => string.CompareOrdinal(a.Code, b.Code));

        // Рубля в ответе ЦБ нет, добавляем сами: 1 рубль это 1 рубль
        list.Insert(0, new Currency("RUB", RubleName, 1, 1m));
        return list;
    }
}
