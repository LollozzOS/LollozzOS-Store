using System.Diagnostics;
using Microsoft.UI.Composition;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Navigation;
using StoreListings.Library;
using LollozzOSStore.Contracts.Services;
using LollozzOSStore.Contracts.Views;
using LollozzOSStore.Helpers;
using LollozzOSStore.Services;
using LollozzOSStore.ViewModels;

namespace LollozzOSStore.Views;

public sealed partial class FavoritesPage : Page, IViewModelPage<FavoritesViewModel>
{
    public FavoritesViewModel ViewModel { get; }

    private readonly ILocaleService _localeService;
    private SpringVector3NaturalMotionAnimation? _spring;
    private CancellationTokenSource? _navigateCts;

    public FavoritesPage()
    {
        ViewModel = App.GetService<FavoritesViewModel>();
        _localeService = App.GetService<ILocaleService>();
        InitializeComponent();
    }

    protected override void OnNavigatedTo(NavigationEventArgs e)
    {
        base.OnNavigatedTo(e);
        Reload();
    }

    protected override void OnNavigatedFrom(NavigationEventArgs e)
    {
        base.OnNavigatedFrom(e);
        _navigateCts?.Cancel();
    }

    private void Reload()
    {
        ViewModel.Items.Clear();
        foreach (var f in FavoritesService.GetAll())
        {
            ViewModel.Items.Add(new FavoriteCard
            {
                ProductId = f.ProductId,
                Title = f.Title,
                ImageUrl = f.ImageUrl,
                InstallerType = f.InstallerType,
                RatingText = f.Rating is > 0.0 ? f.Rating.Value.ToString("0.0") : string.Empty,
            });
        }
        CountText.Text = "Fav_Count".GetLocalizedFormat(ViewModel.Items.Count);
        EmptyPanel.Visibility = ViewModel.Items.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
    }

    private void Repeater_ElementPrepared(ItemsRepeater sender, ItemsRepeaterElementPreparedEventArgs args)
    {
        LzAnimations.Entrance(args.Element, args.Index);
    }

    private void Card_PointerEntered(object sender, PointerRoutedEventArgs e)
    {
        Utils.HandlePointerEntered(sender, e, ref _spring, Microsoft.UI.Xaml.Media.CompositionTarget.GetCompositorForCurrentThread());
    }

    private void Card_PointerExited(object sender, PointerRoutedEventArgs e)
    {
        Utils.HandlePointerExited(sender, e, ref _spring, Microsoft.UI.Xaml.Media.CompositionTarget.GetCompositorForCurrentThread());
    }

    private void Heart_Tapped(object sender, TappedRoutedEventArgs e)
    {
        e.Handled = true;
    }

    private void Heart_Click(object sender, RoutedEventArgs e)
    {
        if (sender is FrameworkElement { Tag: string id })
        {
            FavoritesService.Remove(id);
            Reload();
        }
    }

    private async void Card_Tapped(object sender, TappedRoutedEventArgs e)
    {
        if (e.Handled || sender is not FrameworkElement { Tag: FavoriteCard card })
            return;
        _navigateCts?.Cancel();
        _navigateCts = new CancellationTokenSource();
        var token = _navigateCts.Token;
        Ring.IsActive = true;
        try
        {
            var product = await Utils.ProductOrBundle(card.ProductId, (InstallerType)card.InstallerType, token, market: _localeService.Market, language: _localeService.Language);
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
            Debug.WriteLine($"[Preferiti] apertura non riuscita: {ex}");
        }
        finally
        {
            Ring.IsActive = false;
        }
    }
}
