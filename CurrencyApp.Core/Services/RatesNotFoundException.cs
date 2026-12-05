namespace CurrencyApp.Core.Services;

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
