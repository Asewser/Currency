namespace CurrencyApp.Core.Services;

/// <summary>Простое хранилище «ключ - строка». В приложении это Preferences, в тестах словарь.</summary>
public interface IAppStorage
{
    string? Get(string key);
    void Set(string key, string value);
}
