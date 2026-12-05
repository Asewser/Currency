using System.Text.Json.Serialization;

namespace CurrencyApp.Core.Models;

/// <summary>
/// Валюта с курсом ЦБ РФ. Value это цена Nominal единиц валюты в рублях
/// (например, 100 японских иен стоят 58,25 рубля).
/// </summary>
public record Currency(string Code, string Name, int Nominal, decimal Value)
{
    /// <summary>Сколько рублей стоит одна единица валюты.</summary>
    [JsonIgnore]
    public decimal RatePerUnit => Value / Nominal;

    [JsonIgnore]
    public string DisplayName => $"{Name} ({Code})";

    // Picker показывает результат ToString()
    public override string ToString() => DisplayName;
}
