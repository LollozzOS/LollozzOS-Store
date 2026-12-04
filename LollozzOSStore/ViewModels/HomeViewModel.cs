using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using StoreListings.Library;
using LollozzOSStore.Contracts.Services;
using LollozzOSStore.Contracts.ViewModels;

namespace LollozzOSStore.ViewModels;

// (LollozzOS) Home in stile store 2026: banner in evidenza + righe per sezione.
public partial class HomeViewModel : ObservableRecipient, INavigationAware
{
    public ObservableCollection<Card> Featured { get; } = [];
    public ObservableCollection<Card> TopFreeApps { get; } = [];
    public ObservableCollection<Card> TopGames { get; } = [];
    public ObservableCollection<Card> Trending { get; } = [];

    public bool IsLoaded { get; set; }

    public HomeViewModel(ILocaleService localeService)
    {
        localeService.LocaleChanged += (_, _) =>
        {
            IsLoaded = false;
            Featured.Clear();
            TopFreeApps.Clear();
            TopGames.Clear();
            Trending.Clear();
        };
    }

    public void OnNavigatedTo(object parameter)
    {
        var frame = App.GetService<INavigationService>().Frame;
        frame?.BackStack.Clear();
    }

    public void OnNavigatedFrom() { }
}
