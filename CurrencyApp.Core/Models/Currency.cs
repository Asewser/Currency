using System.Text.Json.Serialization;

namespace CurrencyApp.Core.Models;

public record Currency(string Code, string Name, int Nominal, decimal Value)
{
    [JsonIgnore]
    public decimal RatePerUnit => Value / Nominal;

    [JsonIgnore]
    public string DisplayName => $"{Name} ({Code})";

    public override string ToString() => DisplayName;
}
