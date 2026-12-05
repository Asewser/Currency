using Microsoft.Extensions.Caching.Memory;

namespace CurrencyServer;

public record ProxyResult(string? Json, bool FromCache);

internal record CachedRates(string? Json);

public class CbrProxy
{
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

    private TimeSpan LifetimeFor(DateOnly date, bool found)
    {
        var today = DateOnly.FromDateTime(_time.GetUtcNow().UtcDateTime);

        if (date < today)
            return found ? TimeSpan.FromDays(7) : TimeSpan.FromHours(12);

        return found ? TimeSpan.FromMinutes(30) : TimeSpan.FromMinutes(5);
    }
}
