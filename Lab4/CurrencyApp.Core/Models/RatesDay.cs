using System.Text.Json.Serialization;

namespace CurrencyApp.Core.Models;

/// <summary>
/// Курсы валют за один день. RequestedDate это дата, которую выбрал пользователь,
/// ActualDate это день, за который реально нашлись курсы (может быть раньше).
/// </summary>
public record RatesDay(DateOnly RequestedDate, DateOnly ActualDate, IReadOnlyList<Currency> Currencies)
{
    [JsonIgnore]
    public bool IsExactDate => RequestedDate == ActualDate;
}
