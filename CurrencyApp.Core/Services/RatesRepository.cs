using System.Globalization;
using System.Text.Json;
using CurrencyApp.Core.Models;

namespace CurrencyApp.Core.Services;

public class RatesRepository : IRatesRepository
{
    public const int MaxDaysBack = 14;

    private const string CacheKey = "rates_cache";
    private const int MaxCachedDays = 30;

    private readonly IRatesApi _api;
    private readonly IAppStorage _storage;
    private readonly Func<DateOnly> _today;

    public RatesRepository(IRatesApi api, IAppStorage storage, Func<DateOnly>? today = null)
    {
        _api = api;
        _storage = storage;
        _today = today ?? (() => DateOnly.FromDateTime(DateTime.Now));
    }

    public async Task<RatesDay> GetRatesAsync(DateOnly date, CancellationToken ct = default)
    {
        var today = _today();
        if (date > today) date = today;

        var cache = LoadCache();
        var key = KeyOf(date);

        if (date < today && cache.TryGetValue(key, out var cached))
            return cached;

        try
        {
            for (var i = 0; i <= MaxDaysBack; i++)
            {
                var day = date.AddDays(-i);
                var currencies = await _api.GetCurrenciesAsync(day, ct);
                if (currencies is null) continue;

                var result = new RatesDay(date, day, currencies);
                SaveToCache(cache, key, result);
                return result;
            }
        }
        catch (Exception ex) when (ex is HttpRequestException ||
                                   (ex is TaskCanceledException && !ct.IsCancellationRequested))
        {
            if (cache.TryGetValue(key, out var offline))
                return offline;
            throw;
        }

        throw new RatesNotFoundException(date, MaxDaysBack);
    }

    private static string KeyOf(DateOnly date) => date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

    private Dictionary<string, RatesDay> LoadCache()
    {
        var json = _storage.Get(CacheKey);
        if (string.IsNullOrEmpty(json)) return new Dictionary<string, RatesDay>();

        try
        {
            return JsonSerializer.Deserialize<Dictionary<string, RatesDay>>(json)
                   ?? new Dictionary<string, RatesDay>();
        }
        catch (JsonException)
        {
            return new Dictionary<string, RatesDay>();
        }
    }

    private void SaveToCache(Dictionary<string, RatesDay> cache, string key, RatesDay day)
    {
        cache[key] = day;

        foreach (var oldKey in cache.Keys.OrderBy(k => k, StringComparer.Ordinal).SkipLast(MaxCachedDays).ToList())
            cache.Remove(oldKey);

        _storage.Set(CacheKey, JsonSerializer.Serialize(cache));
    }
}
