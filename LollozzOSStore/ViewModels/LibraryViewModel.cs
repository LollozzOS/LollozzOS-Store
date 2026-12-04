using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using LollozzOSStore.Contracts.ViewModels;

namespace LollozzOSStore.ViewModels;

// (LollozzOS) Raccolta: app dello Store installate su questo PC
public partial class LibraryViewModel : ObservableRecipient, INavigationAware
{
    public ObservableCollection<LibraryItem> Items { get; } = [];

    public void OnNavigatedTo(object parameter) { }

    public void OnNavigatedFrom() { }
}

public sealed class LibraryItem
{
    public required string Name { get; init; }
    public required string Publisher { get; init; }
    public required string Version { get; init; }
    public required string FamilyName { get; init; }
    public Uri? Logo { get; init; }
    public Microsoft.UI.Xaml.Media.ImageSource? LogoImage { get; set; }
}
