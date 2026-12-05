using Microsoft.Extensions.Caching.Memory;

namespace CurrencyServer;

/// <summary>Ответ прокси. FromCache показывает, взят ли ответ из кеша или получен от cbr-xml-daily.ru.</summary>
public record ProxyResult(string? Json, bool FromCache);

/// <summary>Запись в кеше. Json равен null, если ЦБ ответил «на эту дату курсов нет» (404).</summary>
internal record CachedRates(string? Json);

/// <summary>
/// Запрашивает курсы у cbr-xml-daily.ru и кеширует ответы в памяти сервера,
/// чтобы клиенты не нагружали чужой сайт одинаковыми запросами.
/// </summary>
public class CbrProxy
{
    // Один запрос к ЦБ за раз: если одну и ту же дату запросят одновременно несколько клиентов,
    // первый получит ответ от ЦБ, остальные возьмут его из кеша.
    private static readonly SemaphoreSlim Gate = new(1, 1);

    private readonly HttpClient _http;
    private readonly IMemoryCache _cache;
    private readonly TimeProvider _time;

    public CbrProxy(HttpClient http, IMemoryCache cache, TimeProvider time)
    {
        _http = http;
        _cache = cache;
        _time = time;
    }

    /// <exception cref="HttpRequestException">ЦБ недоступен или ответил ошибкой (такие ответы не кешируются).</exception>
    public async Task<ProxyResult> GetRatesAsync(DateOnly date, CancellationToken ct = default)
    {
        if (_cache.TryGetValue(date, out CachedRates? hit) && hit is not null)
            return new ProxyResult(hit.Json, FromCache: true);

        await Gate.WaitAsync(ct);
        try
        {
            // Пока ждали очереди, другой запрос мог уже положить ответ в кеш
            if (_cache.TryGetValue(date, out hit) && hit is not null)
                return new ProxyResult(hit.Json, FromCache: true);

            var url = $"archive/{date.Year:D4}/{date.Month:D2}/{date.Day:D2}/daily_json.js";
            using var response = await _http.GetAsync(url, ct);

            string? json = null;
            if (response.StatusCode != System.Net.HttpStatusCode.NotFound)
            {
                response.EnsureSuccessStatusCode();
                json = await response.Content.ReadAsStringAsync(ct);
            }

            _cache.Set(date, new CachedRates(json), LifetimeFor(date, found: json is not null));
            return new ProxyResult(json, FromCache: false);
        }
        finally
        {
            Gate.Release();
        }
    }

    /// <summary>
    /// Курсы за прошедшие дни не меняются, их можно хранить долго.
    /// Сегодняшний курс могут опубликовать позже, поэтому для него срок короткий.
    /// </summary>
    private TimeSpan LifetimeFor(DateOnly date, bool found)
    {
        var today = DateOnly.FromDateTime(_time.GetUtcNow().UtcDateTime);

        if (date < today)
            return found ? TimeSpan.FromDays(7) : TimeSpan.FromHours(12);

        return found ? TimeSpan.FromMinutes(30) : TimeSpan.FromMinutes(5);
    }
}
