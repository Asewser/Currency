using CurrencyApp.Core.Models;

namespace CurrencyApp.Core.Services;

/// <summary>То, что нужно ViewModel: «дай курсы на эту дату» (с поиском ближайшего дня и запоминанием).</summary>
public interface IRatesRepository
{
    /// <exception cref="RatesNotFoundException">Курсы не найдены за несколько дней назад.</exception>
    /// <exception cref="HttpRequestException">Нет связи с сервером и нет сохранённых курсов.</exception>
    Task<RatesDay> GetRatesAsync(DateOnly date, CancellationToken ct = default);
}
