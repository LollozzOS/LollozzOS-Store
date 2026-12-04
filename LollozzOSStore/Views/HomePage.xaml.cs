using System.Diagnostics;
using System.Numerics;
using Microsoft.UI.Composition;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Hosting;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Navigation;
using StoreListings.Library;
using LollozzOSStore.Contracts.Services;
using LollozzOSStore.Contracts.Views;
using LollozzOSStore.Helpers;
using LollozzOSStore.ViewModels;

namespace LollozzOSStore.Views;

public sealed partial class HomePage : Page, IViewModelPage<HomeViewModel>
{
    public HomeViewModel ViewModel { get; }

    private readonly ILocaleService _localeService;
    private readonly DispatcherTimer _heroTimer = new() { Interval = TimeSpan.FromSeconds(6) };
    private Compositor? _compositor;
    private SpringVector3NaturalMotionAnimation? _spring;
    private CancellationTokenSource? _navigateCts;

    public HomePage()
    {
        ViewModel = App.GetService<HomeViewModel>();
        _localeService = App.GetService<ILocaleService>();
        InitializeComponent();
        // (1.3.1) clic in qualsiasi punto del banner (anche se lo scorrimento lo ha già gestito)
        HeroFlip.AddHandler(TappedEvent, new TappedEventHandler(HeroFlip_Tapped), true);
        _heroTimer.Tick += (_, _) =>
        {
            if (ViewModel.Featured.Count > 1)
                HeroFlip.SelectedIndex = (HeroFlip.SelectedIndex + 1) % ViewModel.Featured.Count;
        };
    }

    protected override async void OnNavigatedTo(NavigationEventArgs e)
    {
        base.OnNavigatedTo(e);
        if (!ViewModel.IsLoaded)
        {
            await LoadAsync();
        }
        HeroPips.NumberOfPages = ViewModel.Featured.Count;
        _heroTimer.Start();
    }

    protected override void OnNavigatedFrom(NavigationEventArgs e)
    {
        base.OnNavigatedFrom(e);
        _heroTimer.Stop();
        _navigateCts?.Cancel();
        Bindings.StopTracking();
    }

    private async Task LoadAsync()
    {
        LoadingRing.IsActive = true;
        try
        {
            var market = _localeService.Market;
            var lang = _localeService.Language;
            var apps = StoreEdgeFDQuery.GetRecommendations(Category.TopFree, DeviceFamily.Desktop, market, lang, MediaTypeRecommendation.Apps, 0);
            var games = StoreEdgeFDQuery.GetRecommendations(Category.TopFree, DeviceFamily.Desktop, market, lang, MediaTypeRecommendation.Games, 0);
            var trend = StoreEdgeFDQuery.GetRecommendations(Category.TopTrending, DeviceFamily.Desktop, market, lang, MediaTypeRecommendation.Apps, 0);
            await Task.WhenAll(apps, games, trend);

            Fill(ViewModel.TopFreeApps, apps.Result.IsSuccess ? apps.Result.Value.Cards : null, 20);
            Fill(ViewModel.TopGames, games.Result.IsSuccess ? games.Result.Value.Cards : null, 20);
            Fill(ViewModel.Trending, trend.Result.IsSuccess ? trend.Result.Value.Cards : null, 20);

            // Banner: alterna app e giochi più scaricati
            ViewModel.Featured.Clear();
            for (var i = 0; i < 3; i++)
            {
                if (i < ViewModel.TopFreeApps.Count) ViewModel.Featured.Add(ViewModel.TopFreeApps[i]);
                if (i < ViewModel.TopGames.Count) ViewModel.Featured.Add(ViewModel.TopGames[i]);
            }
            ViewModel.IsLoaded = ViewModel.TopFreeApps.Count > 0;
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"[Home] caricamento non riuscito: {ex}");
        }
        finally
        {
            LoadingRing.IsActive = false;
        }
    }

    private static void Fill(System.Collections.ObjectModel.ObservableCollection<Card> target, IEnumerable<Card>? source, int max)
    {
        target.Clear();
        if (source == null)
            return;
        foreach (var c in source.Take(max))
            target.Add(c);
    }

    // Entrata a cascata delle schede (dissolvenza + salita)
    private void Repeater_ElementPrepared(ItemsRepeater sender, ItemsRepeaterElementPreparedEventArgs args)
    {
        LzAnimations.Entrance(args.Element, args.Index);
    }

    private void Card_PointerEntered(object sender, PointerRoutedEventArgs e)
    {
        _compositor ??= Microsoft.UI.Xaml.Media.CompositionTarget.GetCompositorForCurrentThread();
        Utils.HandlePointerEntered(sender, e, ref _spring, _compositor);
    }

    private void Card_PointerExited(object sender, PointerRoutedEventArgs e)
    {
        _compositor ??= Microsoft.UI.Xaml.Media.CompositionTarget.GetCompositorForCurrentThread();
        Utils.HandlePointerExited(sender, e, ref _spring, _compositor);
    }

    // (1.3.3) rotella verticale sopra le righe di app: scorre la pagina in giù/su (non le app a destra).
    // Scorrimento orizzontale della riga: Maiusc + rotella, rotella orizzontale/touchpad o barra della riga.
    private void Row_PointerWheelChanged(object sender, PointerRoutedEventArgs e)
    {
        try
        {
            var pt = e.GetCurrentPoint(Scroller);
            if (pt.Properties.IsHorizontalMouseWheel)
                return;
            if ((e.KeyModifiers & Windows.System.VirtualKeyModifiers.Shift) != 0)
                return;
            e.Handled = true;
            var delta = pt.Properties.MouseWheelDelta;
            Scroller.ChangeView(null, Math.Max(0, Scroller.VerticalOffset - delta * 1.2), null, false);
        }
        catch
        {
        }
    }

    private void Hero_PointerEntered(object sender, PointerRoutedEventArgs e)
    {
        LzHover.Enter(sender);
        _heroTimer.Stop();
    }

    private void Hero_PointerExited(object sender, PointerRoutedEventArgs e)
    {
        LzHover.Exit(sender);
        _heroTimer.Start();
    }

    private void HeroFlip_Tapped(object sender, TappedRoutedEventArgs e)
    {
        // le frecce per scorrere restano solo per scorrere
        for (var d = e.OriginalSource as Microsoft.UI.Xaml.DependencyObject; d != null && d != HeroFlip; d = Microsoft.UI.Xaml.Media.VisualTreeHelper.GetParent(d))
        {
            if (d is Microsoft.UI.Xaml.Controls.Primitives.ButtonBase)
                return;
        }
        if (HeroFlip.SelectedItem is Card card)
            _ = OpenCardAsync(card);
    }

    private void Card_Tapped(object sender, TappedRoutedEventArgs e)
    {
        if (sender is FrameworkElement { Tag: Card card })
            _ = OpenCardAsync(card);
    }

    private async Task OpenCardAsync(Card card)
    {

        _navigateCts?.Cancel();
        _navigateCts = new CancellationTokenSource();
        var token = _navigateCts.Token;
        LoadingRing.IsActive = true;
        try
        {
            var product = await Utils.ProductOrBundle(card.ProductId, card.InstallerType, token, market: _localeService.Market, language: _localeService.Language);
            if (token.IsCancellationRequested)
                return;
            var frame = App.GetService<INavigationService>().Frame;
            if (product.IsBundle)
                frame?.Navigate(typeof(BundlesPage), (product.ProductInfo, product.BundleInfo));
            else
                frame?.Navigate(typeof(AppPage), product.ProductInfo);
        }
        catch (OperationCanceledException) { }
        catch (Exception ex)
        {
            Debug.WriteLine($"[Home] apertura app non riuscita: {ex}");
        }
        finally
        {
            LoadingRing.IsActive = false;
        }
    }

    // Tag "media:categoria" → griglia completa (MainPage) con quei filtri
    private void Chip_Click(object sender, RoutedEventArgs e)
    {
        if (sender is FrameworkElement { Tag: string tag })
        {
            App.GetService<MainViewModel>().HasCachedResults = false;
            App.GetService<INavigationService>().NavigateTo(typeof(MainViewModel).FullName!, "filtro:" + tag);
        }
    }
}
