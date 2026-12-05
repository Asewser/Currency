namespace CurrencyApp.Core.Services;

/// <summary>Курсы не нашлись ни на выбранную дату, ни за несколько дней до неё.</summary>
public class RatesNotFoundException : Exception
{
    public DateOnly Date { get; }
    public int DaysBack { get; }

    public RatesNotFoundException(DateOnly date, int daysBack)
        : base($"Курсы не найдены на {date:yyyy-MM-dd} и за {daysBack} дней до неё.")
    {
        Date = date;
        DaysBack = daysBack;
    }
}
