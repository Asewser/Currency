namespace CurrencyApp.Core.Models;

/// <summary>То, что приложение запоминает между запусками: дата, валюты и введённые значения.</summary>
public class AppState
{
    public string Date { get; set; } = "";
    public string FromCode { get; set; } = "";
    public string ToCode { get; set; } = "";
    public string FromAmount { get; set; } = "";
    public string ToAmount { get; set; } = "";
}
