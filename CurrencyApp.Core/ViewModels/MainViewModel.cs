using System.Collections.ObjectModel;
using System.Globalization;
using System.Text.Json;
using System.Windows.Input;
using CurrencyApp.Core.Models;
using CurrencyApp.Core.Services;

namespace CurrencyApp.Core.ViewModels;

public class MainViewModel : ObservableObject
{
    private const string StateKey = "app_state";

    private static readonly string[] Months =
    {
        "января", "февраля", "марта", "апреля", "мая", "июня",
        "июля", "августа", "сентября", "октября", "ноября", "декабря"
    };

    private readonly IRatesRepository _repository;
    private readonly IAppStorage _storage;
    private readonly Func<DateOnly> _today;
    private readonly RelayCommand _refreshCommand;

    private DateTime _selectedDate;
    private Currency? _fromCurrency;
    private Currency? _toCurrency;
    private string _fromAmount = "1";
    private string _toAmount = "";
    private string _rateInfo = "";
    private string _errorMessage = "";
    private bool _isBusy;

    private string _wantedFromCode = "RUB";
    private string _wantedToCode = "USD";

    private bool _isUpdating;
    private bool _initialized;
    private int _loadVersion;

    public ObservableCollection<Currency> Currencies { get; } = new();

    public Task PendingLoad { get; private set; } = Task.CompletedTask;

    public ICommand RefreshCommand => _refreshCommand;

    public MainViewModel(IRatesRepository repository, IAppStorage storage, Func<DateOnly>? today = null)
    {
        _repository = repository;
        _storage = storage;
        _today = today ?? (() => DateOnly.FromDateTime(DateTime.Now));

        _selectedDate = _today().ToDateTime(TimeOnly.MinValue);
        _refreshCommand = new RelayCommand(() => PendingLoad = LoadRatesAsync());
    }

    public DateTime SelectedDate
    {
        get => _selectedDate;
        set
        {
            var date = value.Date;
            if (date > MaximumDate) date = MaximumDate;

            if (!SetProperty(ref _selectedDate, date)) return;
            if (_isUpdating) return;

            SaveState();
            PendingLoad = LoadRatesAsync();
        }
    }

    public DateTime MaximumDate => _today().ToDateTime(TimeOnly.MinValue);

    public Currency? FromCurrency
    {
        get => _fromCurrency;
        set
        {
            if (value is null) return;
            if (!SetProperty(ref _fromCurrency, value)) return;

            _wantedFromCode = value.Code;
            if (_isUpdating) return;

            RecalculateTo();
            SaveState();
        }
    }

    public Currency? ToCurrency
    {
        get => _toCurrency;
        set
        {
            if (value is null) return;
            if (!SetProperty(ref _toCurrency, value)) return;

            _wantedToCode = value.Code;
            if (_isUpdating) return;

            RecalculateTo();
            SaveState();
        }
    }

    public string FromAmount
    {
        get => _fromAmount;
        set
        {
            if (!SetProperty(ref _fromAmount, value ?? "")) return;
            if (_isUpdating) return;

            RecalculateTo();
            SaveState();
        }
    }

    public string ToAmount
    {
        get => _toAmount;
        set
        {
            if (!SetProperty(ref _toAmount, value ?? "")) return;
            if (_isUpdating) return;

            RecalculateFrom();
            SaveState();
        }
    }

    public string RateInfo
    {
        get => _rateInfo;
        private set => SetProperty(ref _rateInfo, value);
    }

    public string ErrorMessage
    {
        get => _errorMessage;
        private set
        {
            if (SetProperty(ref _errorMessage, value))
                OnPropertyChanged(nameof(HasError));
        }
    }

    public bool HasError => !string.IsNullOrEmpty(_errorMessage);

    public bool IsBusy
    {
        get => _isBusy;
        private set => SetProperty(ref _isBusy, value);
    }

    public Task InitializeAsync()
    {
        if (_initialized) return PendingLoad;
        _initialized = true;

        LoadState();
        PendingLoad = LoadRatesAsync();
        return PendingLoad;
    }

    private async Task LoadRatesAsync()
    {
        var version = ++_loadVersion;
        IsBusy = true;
        ErrorMessage = "";

        RatesDay? day = null;
        try
        {
            day = await _repository.GetRatesAsync(DateOnly.FromDateTime(SelectedDate));
        }
        catch (RatesNotFoundException ex)
        {
            if (version == _loadVersion)
                ErrorMessage = $"Курсы не найдены: за {ex.DaysBack} дней до выбранной даты их нет.";
        }
        catch (Exception)
        {
            if (version == _loadVersion)
                ErrorMessage = "Не удалось загрузить курсы. Проверьте подключение к серверу.";
        }

        if (version != _loadVersion) return;

        IsBusy = false;
        if (day is not null)
            ApplyRates(day);
    }

    private void ApplyRates(RatesDay day)
    {
        SetSilently(() =>
        {
            Currencies.Clear();
            foreach (var currency in day.Currencies)
                Currencies.Add(currency);

            _fromCurrency = Currencies.FirstOrDefault(c => c.Code == _wantedFromCode) ?? Currencies.FirstOrDefault();
            _toCurrency = Currencies.FirstOrDefault(c => c.Code == _wantedToCode) ?? Currencies.FirstOrDefault();
            OnPropertyChanged(nameof(FromCurrency));
            OnPropertyChanged(nameof(ToCurrency));

            RateInfo = BuildRateInfo(day);
            RecalculateTo();
        });

        SaveState();
    }


    private void RecalculateTo() =>
        SetSilently(() => ToAmount = Convert(FromAmount, FromCurrency, ToCurrency));

    private void RecalculateFrom() =>
        SetSilently(() => FromAmount = Convert(ToAmount, ToCurrency, FromCurrency));

    private static string Convert(string sourceText, Currency? source, Currency? target)
    {
        if (source is null || target is null) return "";
        if (!TryParseAmount(sourceText, out var amount)) return "";

        try
        {
            return FormatAmount(amount * source.RatePerUnit / target.RatePerUnit);
        }
        catch (OverflowException)
        {
            return "";
        }
    }

    private static bool TryParseAmount(string text, out decimal amount)
    {
        var normalized = (text ?? "").Trim().Replace(',', '.');
        return decimal.TryParse(normalized, NumberStyles.Number, CultureInfo.InvariantCulture, out amount)
               && amount >= 0;
    }

    private static string FormatAmount(decimal value) =>
        Math.Round(value, 4).ToString("0.####", CultureInfo.InvariantCulture).Replace('.', ',');

    private void SetSilently(Action action)
    {
        var previous = _isUpdating;
        _isUpdating = true;
        try
        {
            action();
        }
        finally
        {
            _isUpdating = previous;
        }
    }


    private static string BuildRateInfo(RatesDay day) =>
        day.IsExactDate
            ? $"Курс на {FormatDate(day.ActualDate)}"
            : $"На {FormatDate(day.RequestedDate)} курсов нет. Показан курс на {FormatDate(day.ActualDate)}";

    private static string FormatDate(DateOnly date) => $"{date.Day} {Months[date.Month - 1]} {date.Year}";


    private void SaveState()
    {
        var state = new AppState
        {
            Date = SelectedDate.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
            FromCode = _wantedFromCode,
            ToCode = _wantedToCode,
            FromAmount = FromAmount,
            ToAmount = ToAmount
        };
        _storage.Set(StateKey, JsonSerializer.Serialize(state));
    }

    private void LoadState()
    {
        var json = _storage.Get(StateKey);
        if (string.IsNullOrEmpty(json)) return;

        AppState? state;
        try
        {
            state = JsonSerializer.Deserialize<AppState>(json);
        }
        catch (JsonException)
        {
            return;
        }

        if (state is null) return;

        SetSilently(() =>
        {
            if (DateOnly.TryParseExact(state.Date, "yyyy-MM-dd", CultureInfo.InvariantCulture,
                    DateTimeStyles.None, out var date))
                SelectedDate = date.ToDateTime(TimeOnly.MinValue);

            if (!string.IsNullOrEmpty(state.FromCode)) _wantedFromCode = state.FromCode;
            if (!string.IsNullOrEmpty(state.ToCode)) _wantedToCode = state.ToCode;

            FromAmount = state.FromAmount;
            ToAmount = state.ToAmount;
        });
    }
}
