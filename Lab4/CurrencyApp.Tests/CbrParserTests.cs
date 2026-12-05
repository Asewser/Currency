using CurrencyApp.Core.Services;
using Xunit;

namespace CurrencyApp.Tests;

public class CbrParserTests
{
    private const string Json = """
        {
          "Date": "2024-05-15T11:30:00+03:00",
          "Valute": {
            "USD": { "CharCode": "USD", "Nominal": 1,   "Name": "Доллар США",   "Value": 90.5 },
            "JPY": { "CharCode": "JPY", "Nominal": 100, "Name": "Японских иен", "Value": 58.25 }
          }
        }
        """;

    [Fact]
    public void Parse_ReadsAllCurrencies_AndAddsRubleFirst()
    {
        var currencies = CbrParser.Parse(Json);

        Assert.Equal(3, currencies.Count);
        Assert.Equal("RUB", currencies[0].Code);
        Assert.Equal("Российский рубль", currencies[0].Name);
        Assert.Equal(1m, currencies[0].RatePerUnit);
    }

    [Fact]
    public void Parse_ReadsNameNominalAndValue()
    {
        var jpy = CbrParser.Parse(Json).Single(c => c.Code == "JPY");

        Assert.Equal("Японских иен", jpy.Name);
        Assert.Equal(100, jpy.Nominal);
        Assert.Equal(58.25m, jpy.Value);
        Assert.Equal(0.5825m, jpy.RatePerUnit);
        Assert.Equal("Японских иен (JPY)", jpy.DisplayName);
    }
}
