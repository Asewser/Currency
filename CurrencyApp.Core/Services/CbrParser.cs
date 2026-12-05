using System.Text.Json;
using CurrencyApp.Core.Models;

namespace CurrencyApp.Core.Services;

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

        list.Insert(0, new Currency("RUB", RubleName, 1, 1m));
        return list;
    }
}
