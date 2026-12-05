using System.Globalization;
using System.Text.Json;
using CurrencyApp.Core.Models;

namespace CurrencyApp.Core.Services;

/// <summary>
/// Получает курсы на дату: ищет ближайший день с курсами, двигаясь назад,
/// и запоминает результат на устройстве, чтобы приложение работало и без сети.
/// </summary>
public class RatesRepository : IRatesRepository
{
    /// <summary>Сколько дней назад искать курсы, прежде чем сдаться.</summary>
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
        if (date > today) date = today; // курсов из будущего не бывает

        var cache = LoadCache();
        var key = KeyOf(date);

        // Курсы за прошедшие дни не меняются, поэтому берём их из памяти устройства без запроса.
        // Для сегодняшнего дня так нельзя: курс могли опубликовать позже.
        if (date < today && cache.TryGetValue(key, out var cached))
            return cached;

        try
        {
            for (var i = 0; i <= MaxDaysBack; i++)
            {
                var day = date.AddDays(-i);
                var currencies = await _api.GetCurrenciesAsync(day, ct);
                if (currencies is null) continue; // курсов на этот день нет, идём на день назад

                var result = new RatesDay(date, day, currencies);
                SaveToCache(cache, key, result);
                return result;
            }
        }
        catch (Exception ex) when (ex is HttpRequestException ||
                                   (ex is TaskCanceledException && !ct.IsCancellationRequested))
        {
            // Нет связи с сервером: показываем то, что запомнили раньше, если оно есть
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
            return new Dictionary<string, RatesDay>(); // повреждённые данные не должны ломать приложение
        }
    }

    private void SaveToCache(Dictionary<string, RatesDay> cache, string key, RatesDay day)
    {
        cache[key] = day;

        // Ключи это даты в формате yyyy-MM-dd, поэтому по алфавиту они идут по порядку дат.
        // Оставляем только самые свежие.
        foreach (var oldKey in cache.Keys.OrderBy(k => k, StringComparer.Ordinal).SkipLast(MaxCachedDays).ToList())
            cache.Remove(oldKey);

        _storage.Set(CacheKey, JsonSerializer.Serialize(cache));
    }
}
