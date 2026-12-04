using CommunityToolkit.Mvvm.ComponentModel;

using Microsoft.UI.Xaml.Navigation;

using LollozzOSStore.Contracts.Services;
using LollozzOSStore.Views;

namespace LollozzOSStore.ViewModels;

public partial class ShellViewModel : ObservableRecipient
{
    [ObservableProperty]
    public partial bool IsBackEnabled { get; set; }

    [ObservableProperty]
    public partial object? Selected { get; set; }

    public INavigationService NavigationService
    {
        get;
    }

    public INavigationViewService NavigationViewService
    {
        get;
    }

    public ShellViewModel(INavigationService navigationService, INavigationViewService navigationViewService)
    {
        NavigationService = navigationService;
        NavigationService.Navigated += OnNavigated;
        NavigationViewService = navigationViewService;

        // (LollozzOS) cambiando App/Giochi dai filtri si accende la voce giusta del menu
        MainViewModel.MediaChanged += media =>
        {
            if (NavigationService.Frame?.Content is MainPage)
            {
                var item = NavigationViewService.GetItemByParameterPrefix($"filtro:{media}:");
                if (item != null)
                    Selected = item;
            }
        };
    }

    private void OnNavigated(object sender, NavigationEventArgs e)
    {
        IsBackEnabled = NavigationService.CanGoBack;

        if (e.SourcePageType == typeof(SettingsPage))
        {
            Selected = NavigationViewService.SettingsItem;
            return;
        }

        // (LollozzOS) App e Giochi sono la stessa pagina: la voce accesa dipende dal filtro
        if (e.SourcePageType == typeof(MainPage))
        {
            var media = App.GetService<MainViewModel>().F1Index;
            if (e.Parameter is string p && p.StartsWith("filtro:", StringComparison.Ordinal))
            {
                var parts = p.Split(':');
                if (parts.Length > 1 && int.TryParse(parts[1], out var m))
                    media = m;
            }
            var mediaItem = NavigationViewService.GetItemByParameterPrefix($"filtro:{media}:");
            if (mediaItem != null)
            {
                Selected = mediaItem;
                return;
            }
        }

        var selectedItem = NavigationViewService.GetSelectedItem(e.SourcePageType);
        if (selectedItem != null)
        {
            Selected = selectedItem;
        }
    }
}
