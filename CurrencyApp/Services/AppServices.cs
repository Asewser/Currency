using CurrencyApp.Core.Services;
using CurrencyApp.Core.ViewModels;

namespace CurrencyApp.Services;

public static class AppServices
{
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
