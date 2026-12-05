using System.Globalization;
using CurrencyServer;

var builder = WebApplication.CreateBuilder(args);

// Если адрес не задан снаружи (например, в Docker), слушаем порт 5080 на всех интерфейсах
if (string.IsNullOrEmpty(Environment.GetEnvironmentVariable("ASPNETCORE_URLS")))
    builder.WebHost.UseUrls("http://0.0.0.0:5080");

builder.Services.AddMemoryCache();
builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddHttpClient<CbrProxy>(client =>
{
    client.BaseAddress = new Uri("https://www.cbr-xml-daily.ru/");
    client.Timeout = TimeSpan.FromSeconds(15);
});

var app = builder.Build();

// GET /api/rates/2020-10-17
// 200: JSON от cbr-xml-daily.ru как есть. 404: на эту дату курсов нет.
// Заголовок X-Cache показывает HIT (из кеша) или MISS (запрос к ЦБ).
app.MapGet("/api/rates/{date}", async (string date, CbrProxy proxy, HttpContext http, CancellationToken ct) =>
{
    if (!DateOnly.TryParseExact(date, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var day))
        return Results.BadRequest("Дата должна быть в формате yyyy-MM-dd, например 2020-10-17.");

    try
    {
        var result = await proxy.GetRatesAsync(day, ct);
        http.Response.Headers["X-Cache"] = result.FromCache ? "HIT" : "MISS";

        return result.Json is null
            ? Results.NotFound()
            : Results.Content(result.Json, "application/json; charset=utf-8");
    }
    catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException)
    {
        return Results.Problem("Не удалось получить данные от cbr-xml-daily.ru.", statusCode: StatusCodes.Status502BadGateway);
    }
});

app.MapGet("/health", () => "ok");

app.Run();
