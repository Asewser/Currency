using CurrencyApp.Core.Models;

namespace CurrencyApp.Core.Services;

/// <summary>Запрос курсов на один конкретный день у нашего сервера.</summary>
public interface IRatesApi
{
    /// <returns>Список валют или null, если на эту дату курсов нет.</returns>
    /// <exception cref="HttpRequestException">Сервер недоступен или вернул ошибку.</exception>
    Task<IReadOnlyList<Currency>?> GetCurrenciesAsync(DateOnly date, CancellationToken ct = default);
}
