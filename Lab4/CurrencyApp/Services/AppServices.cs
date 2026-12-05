using CurrencyApp.Core.Services;
using CurrencyApp.Core.ViewModels;

namespace CurrencyApp.Services;

/// <summary>Собирает ViewModel из настоящих сервисов: клиента к нашему серверу и хранилища на устройстве.</summary>
public static class AppServices
{
    /// <summary>
    /// Адрес нашего web-сервера (CurrencyServer).
    /// 10.0.2.2 это адрес компьютера, на котором запущен Android-эмулятор.
    /// Если сервер размещён в интернете, укажите его адрес, например "https://my-server.example.com/".
    /// </summary>
    public const string ServerUrl = "http://10.0.2.2:5080/";

    public static MainViewModel CreateMainViewModel()
    {
        var http = new HttpClient
        {
            BaseAddress = new Uri(ServerUrl),
            Timeout = TimeSpan.FromSeconds(15)
        };

        var storage = new PreferencesStorage();
        var repository = new RatesRepository(new RatesApi(http), storage);
        return new MainViewModel(repository, storage);
    }
}
