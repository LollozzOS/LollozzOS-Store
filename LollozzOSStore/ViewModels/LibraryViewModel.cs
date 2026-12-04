using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using LollozzOSStore.Contracts.ViewModels;

namespace LollozzOSStore.ViewModels;

// (LollozzOS) Raccolta: app dello Store installate su questo PC + cronologia
public partial class LibraryViewModel : ObservableRecipient, INavigationAware
{
    public ObservableCollection<LibraryItem> Items { get; } = [];
    public ObservableCollection<HistoryRow> History { get; } = [];

    public void OnNavigatedTo(object parameter) { }

    public void OnNavigatedFrom() { }
}

public sealed class LibraryItem
{
    public required string Name { get; init; }
    public required string Publisher { get; init; }
    public required string Version { get; init; }
    public required string FamilyName { get; init; }
    public required string FullName { get; init; }
    public Uri? Logo { get; init; }
    public Microsoft.UI.Xaml.Media.ImageSource? LogoImage { get; set; }
    public string UpdateText { get; set; } = string.Empty;
    public Microsoft.UI.Xaml.Visibility UpdateVisibility => string.IsNullOrEmpty(UpdateText) ? Microsoft.UI.Xaml.Visibility.Collapsed : Microsoft.UI.Xaml.Visibility.Visible;
}

public sealed class HistoryRow
{
    public required string When { get; init; }
    public required string Title { get; init; }
    public required string What { get; init; }
    public required Microsoft.UI.Xaml.Media.Brush WhatBrush { get; init; }
}
