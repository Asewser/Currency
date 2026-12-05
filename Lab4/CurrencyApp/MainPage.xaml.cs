using CurrencyApp.Core.ViewModels;
using CurrencyApp.Services;

namespace CurrencyApp;

/// <summary>View: только интерфейс. Вся логика находится во ViewModel (проект CurrencyApp.Core).</summary>
public partial class MainPage : ContentPage
{
    private readonly MainViewModel _viewModel;

    public MainPage()
    {
        InitializeComponent();

        _viewModel = AppServices.CreateMainViewModel();
        BindingContext = _viewModel;
    }

    // При открытии экрана восстанавливаем сохранённое состояние и загружаем курсы
    protected override async void OnAppearing()
    {
        base.OnAppearing();
        await _viewModel.InitializeAsync();
    }
}
