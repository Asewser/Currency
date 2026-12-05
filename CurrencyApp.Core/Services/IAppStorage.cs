namespace CurrencyApp.Core.Services;

public interface IAppStorage
{
    string? Get(string key);
    void Set(string key, string value);
}
