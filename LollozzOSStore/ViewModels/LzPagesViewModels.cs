using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using LollozzOSStore.Contracts.ViewModels;

namespace LollozzOSStore.ViewModels;

// (LollozzOS) Preferiti
public partial class FavoritesViewModel : ObservableRecipient, INavigationAware
{
    public ObservableCollection<FavoriteCard> Items { get; } = [];

    public void OnNavigatedTo(object parameter) { }

    public void OnNavigatedFrom() { }
}

public sealed class FavoriteCard
{
    public required string ProductId { get; init; }
    public required string Title { get; init; }
    public string? ImageUrl { get; init; }
    public int InstallerType { get; init; }
    public string RatingText { get; init; } = string.Empty;
    public Microsoft.UI.Xaml.Visibility RatingVisibility => string.IsNullOrEmpty(RatingText) ? Microsoft.UI.Xaml.Visibility.Collapsed : Microsoft.UI.Xaml.Visibility.Visible;
}

// (LollozzOS) Gaming LollozzOS
public partial class GamingViewModel : ObservableRecipient, INavigationAware
{
    public ObservableCollection<GamingItem> Essentials { get; } = [];
    public ObservableCollection<GamingItem> Utilities { get; } = [];

    public void OnNavigatedTo(object parameter) { }

    public void OnNavigatedFrom() { }
}

public sealed partial class GamingItem : ObservableObject
{
    public required string ProductId { get; init; }
    public required string FallbackTitle { get; init; }
    public required string Subtitle { get; init; }

    [ObservableProperty]
    public partial string Title { get; set; } = string.Empty;

    [ObservableProperty]
    public partial Microsoft.UI.Xaml.Media.ImageSource? Logo { get; set; }

    [ObservableProperty]
    public partial bool IsInstalled { get; set; }

    [ObservableProperty]
    public partial string StatusText { get; set; } = string.Empty;

    public string? LogoUrl { get; set; }
    public string? PackageFamilyName { get; set; }
    public string? RevisionId { get; set; }
    public string? PublisherName { get; set; }
    public StoreListings.Library.InstallerType InstallerType { get; set; } = StoreListings.Library.InstallerType.Packaged;

    public Microsoft.UI.Xaml.Visibility InstalledVisibility => IsInstalled ? Microsoft.UI.Xaml.Visibility.Visible : Microsoft.UI.Xaml.Visibility.Collapsed;
    public Microsoft.UI.Xaml.Visibility InstallVisibility => IsInstalled ? Microsoft.UI.Xaml.Visibility.Collapsed : Microsoft.UI.Xaml.Visibility.Visible;

    partial void OnIsInstalledChanged(bool value)
    {
        OnPropertyChanged(nameof(InstalledVisibility));
        OnPropertyChanged(nameof(InstallVisibility));
    }
}

// (LollozzOS) Categorie
public partial class CategoriesViewModel : ObservableRecipient, INavigationAware
{
    public void OnNavigatedTo(object parameter) { }

    public void OnNavigatedFrom() { }
}
