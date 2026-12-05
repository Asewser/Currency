using System.Text.Json.Serialization;

namespace CurrencyApp.Core.Models;

public record RatesDay(DateOnly RequestedDate, DateOnly ActualDate, IReadOnlyList<Currency> Currencies)
{
    [JsonIgnore]
    public bool IsExactDate => RequestedDate == ActualDate;
}
