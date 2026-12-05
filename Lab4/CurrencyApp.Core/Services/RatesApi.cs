using System.Globalization;
using System.Net;
using CurrencyApp.Core.Models;

namespace CurrencyApp.Core.Services;

/// <summary>
/// HTTP-клиент к собственному серверу (CurrencyServer), а не напрямую к cbr-xml-daily.ru.
/// BaseAddress у HttpClient должен указывать на адрес сервера.
/// </summary>
public class RatesApi : IRatesApi
{
    private readonly HttpClient _http;

    public RatesApi(HttpClient http)
    {
        _http = http;
    }

    public async Task<IReadOnlyList<Currency>?> GetCurrenciesAsync(DateOnly date, CancellationToken ct = default)
    {
        var url = "api/rates/" + date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

        using var response = await _http.GetAsync(url, ct);

        // 404 значит «на эту дату курсов нет», это не ошибка связи
        if (response.StatusCode == HttpStatusCode.NotFound)
            return null;

        response.EnsureSuccessStatusCode();

        var json = await response.Content.ReadAsStringAsync(ct);
        return CbrParser.Parse(json);
    }
}
