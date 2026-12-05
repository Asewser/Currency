using CurrencyApp.Core.Services;

namespace CurrencyApp.Services;

/// <summary>Хранилище на устройстве: Preferences это настройки приложения, которые переживают перезапуск.</summary>
public class PreferencesStorage : IAppStorage
{
    public string? Get(string key)
    {
        var value = Preferences.Default.Get(key, "");
        return string.IsNullOrEmpty(value) ? null : value;
    }

    public void Set(string key, string value) => Preferences.Default.Set(key, value);
}
