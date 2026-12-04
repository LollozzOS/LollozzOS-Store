using Microsoft.UI.Xaml.Controls;

namespace LollozzOSStore.Contracts.Services;

public interface INavigationViewService
{
    IList<object>? MenuItems
    {
        get;
    }

    object? SettingsItem
    {
        get;
    }

    void Initialize(NavigationView navigationView);

    void UnregisterEvents();

    NavigationViewItem? GetSelectedItem(Type pageType);

    // (LollozzOS) App e Giochi aprono la stessa pagina: si distinguono dal parametro
    NavigationViewItem? GetItemByParameterPrefix(string prefix);
}
