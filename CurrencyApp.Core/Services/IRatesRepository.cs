using CurrencyApp.Core.Models;

namespace CurrencyApp.Core.Services;

public interface IRatesRepository
{
    /// <exception cref="RatesNotFoundException">Курсы не найдены за несколько дней назад.</exception>
    /// <exception cref="HttpRequestException">Нет связи с сервером и нет сохранённых курсов.</exception>
    Task<RatesDay> GetRatesAsync(DateOnly date, CancellationToken ct = default);
}
