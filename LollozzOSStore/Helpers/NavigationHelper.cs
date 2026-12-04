using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace LollozzOSStore.Helpers;

// Helper class to set the navigation target for a NavigationViewItem.
//
// Usage in XAML:
// <NavigationViewItem x:Uid="Shell_Main" Icon="Document" helpers:NavigationHelper.NavigateTo="AppName.ViewModels.MainViewModel" />
//
// Usage in code:
// NavigationHelper.SetNavigateTo(navigationViewItem, typeof(MainViewModel).FullName);
public class NavigationHelper
{
    public static string GetNavigateTo(NavigationViewItem item) =>
        (string)item.GetValue(NavigateToProperty);

    public static void SetNavigateTo(NavigationViewItem item, string value) =>
        item.SetValue(NavigateToProperty, value);

    // (LollozzOS) parametro opzionale passato alla pagina (es. "filtro:1:0" per Giochi)
    public static string? GetNavigateParameter(NavigationViewItem item) =>
        (string?)item.GetValue(NavigateParameterProperty);

    public static void SetNavigateParameter(NavigationViewItem item, string? value) =>
        item.SetValue(NavigateParameterProperty, value);

    public static readonly DependencyProperty NavigateParameterProperty =
        DependencyProperty.RegisterAttached(
            "NavigateParameter",
            typeof(string),
            typeof(NavigationHelper),
            new PropertyMetadata(null)
        );

    public static readonly DependencyProperty NavigateToProperty =
        DependencyProperty.RegisterAttached(
            "NavigateTo",
            typeof(string),
            typeof(NavigationHelper),
            new PropertyMetadata(null)
        );
}
