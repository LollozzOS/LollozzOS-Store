using System.ComponentModel;
using Microsoft.UI.Composition;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Navigation;
using StoreListings.Library;
using LollozzOSStore.Contracts.Services;
using LollozzOSStore.Contracts.Views;
using LollozzOSStore.Helpers;
using LollozzOSStore.Models;
using LollozzOSStore.Services;
using LollozzOSStore.ViewModels;

namespace LollozzOSStore.Views;

// (LollozzOS) Gaming LollozzOS: essenziali Xbox + utilità, con "Installa tutto"
public sealed partial class GamingPage : Page, IViewModelPage<GamingViewModel>
{
    public GamingViewModel ViewModel { get; }

    private readonly ILocaleService _localeService;
    private SpringVector3NaturalMotionAnimation? _spring;
    private static CancellationTokenSource? _installCts;
    private static bool _installing;

    // ID prodotto dello Store Microsoft
    private static readonly (string Id, string Title, string SubKey, bool Essential)[] Catalog =
    [
        ("9MV0B5HZVK9Z", "Xbox", "Gaming_Sub_Xbox", true),
        ("9MWPM2CQNLHN", "Gaming Services", "Gaming_Sub_Services", true),
        ("9WZDNCRD1HKW", "Xbox Identity Provider", "Gaming_Sub_Identity", true),
        ("9NZKPSTSNW4P", "Xbox Game Bar", "Gaming_Sub_GameBar", true),
        ("XPDC2RH70K22MN", "Discord", "Gaming_Sub_Discord", false),
        ("9NCBCSZSJRSB", "Spotify", "Gaming_Sub_Spotify", false),
        ("9NF8H0H7WMLT", "NVIDIA Control Panel", "Gaming_Sub_Nvidia", false),
        ("9NBLGGH30XJ3", "Accessori Xbox", "Gaming_Sub_Accessories", false),
    ];

    public GamingPage()
    {
        ViewModel = App.GetService<GamingViewModel>();
        _localeService = App.GetService<ILocaleService>();
        InitializeComponent();
    }

    protected override async void OnNavigatedTo(NavigationEventArgs e)
    {
        base.OnNavigatedTo(e);
        if (ViewModel.Essentials.Count == 0)
        {
            foreach (var c in Catalog)
            {
                var item = new GamingItem
                {
                    ProductId = c.Id,
                    FallbackTitle = c.Title,
                    Subtitle = c.SubKey.GetLocalized(),
                    Title = c.Title,
                    InstallerType = c.Id.StartsWith("XP", StringComparison.OrdinalIgnoreCase) ? InstallerType.Unpackaged : InstallerType.Packaged,
                };
                (c.Essential ? ViewModel.Essentials : ViewModel.Utilities).Add(item);
            }
            await LoadDetailsAsync();
        }
        RefreshInstalled();
    }

    private async Task LoadDetailsAsync()
    {
        var all = ViewModel.Essentials.Concat(ViewModel.Utilities).ToList();
        async Task<(GamingItem Item, StoreEdgeFDProduct? Product)> FetchOne(GamingItem item)
        {
            try
            {
                var r = await StoreEdgeFDProduct.GetProductAsync(item.ProductId, DeviceFamily.Desktop, _localeService.Market, _localeService.Language);
                return (item, r.IsSuccess ? r.Value : null);
            }
            catch
            {
                return (item, null);
            }
        }
        var tasks = all.Select(FetchOne).ToList();

        foreach (var t in tasks)
        {
            var (item, p) = await t;
            if (p == null)
            {
                item.StatusText = "Gaming_NotFound".GetLocalized();
                continue;
            }
            item.Title = string.IsNullOrWhiteSpace(p.Title) ? item.FallbackTitle : p.Title;
            item.PackageFamilyName = p.PackageFamilyName;
            item.RevisionId = p.RevisionId;
            item.PublisherName = p.PublisherName;
            item.InstallerType = p.InstallerType;
            item.LogoUrl = p.Logo?.Url;
            try
            {
                if (!string.IsNullOrWhiteSpace(item.LogoUrl))
                    item.Logo = new Microsoft.UI.Xaml.Media.Imaging.BitmapImage(new Uri(item.LogoUrl)) { DecodePixelWidth = 104 };
            }
            catch { }
        }
        RefreshInstalled();
    }

    private void RefreshInstalled()
    {
        var all = ViewModel.Essentials.Concat(ViewModel.Utilities).ToList();
        foreach (var item in all)
        {
            try
            {
                item.IsInstalled = item.InstallerType == InstallerType.Unpackaged
                    ? Win32AppDiscovery.GetInstalledInfo(item.Title).IsInstalled
                    : PackagedAppDiscovery.IsInstalled(item.PackageFamilyName);
            }
            catch
            {
                item.IsInstalled = false;
            }
        }
        var missing = ViewModel.Essentials.Count(x => !x.IsInstalled);
        HeroSubtitle.Text = missing == 0
            ? "Gaming_HeroAllReady".GetLocalized()
            : "Gaming_HeroSubtitle".GetLocalizedFormat(missing, ViewModel.Essentials.Count);
        InstallAllButton.IsEnabled = missing > 0 && !_installing;
    }

    private void Repeater_ElementPrepared(ItemsRepeater sender, ItemsRepeaterElementPreparedEventArgs args)
    {
        LzAnimations.Entrance(args.Element, args.Index);
    }

    private void Row_PointerEntered(object sender, PointerRoutedEventArgs e)
    {
        Utils.HandlePointerEntered(sender, e, ref _spring, Microsoft.UI.Xaml.Media.CompositionTarget.GetCompositorForCurrentThread());
    }

    private void Row_PointerExited(object sender, PointerRoutedEventArgs e)
    {
        Utils.HandlePointerExited(sender, e, ref _spring, Microsoft.UI.Xaml.Media.CompositionTarget.GetCompositorForCurrentThread());
    }

    private void Row_Tapped(object sender, TappedRoutedEventArgs e)
    {
        if (e.Handled)
            return;
        if (sender is FrameworkElement { Tag: GamingItem item })
            OpenProduct(item);
    }

    private void RowInstall_Click(object sender, RoutedEventArgs e)
    {
        if (sender is FrameworkElement { Tag: GamingItem item })
            OpenProduct(item);
    }

    private static void OpenProduct(GamingItem item)
    {
        App.GetService<INavigationService>().Frame?.Navigate(typeof(AppPage), item.ProductId);
    }

    // Installa in sequenza tutti gli essenziali Xbox mancanti (pacchetti MSIX dello Store)
    private async void InstallAll_Click(object sender, RoutedEventArgs e)
    {
        if (_installing)
            return;
        var todo = ViewModel.Essentials
            .Where(x => !x.IsInstalled && x.InstallerType == InstallerType.Packaged)
            .ToList();
        if (todo.Count == 0)
            return;

        _installing = true;
        InstallAllButton.IsEnabled = false;
        _installCts?.Dispose();
        _installCts = new CancellationTokenSource();

        var map = new Dictionary<UpdateItem, GamingItem>();
        var updateItems = new List<UpdateItem>();
        foreach (var g in todo)
        {
            var u = new UpdateItem
            {
                ProductId = g.ProductId,
                Title = g.Title,
                LogoUrl = g.LogoUrl,
                PublisherName = g.PublisherName ?? string.Empty,
                PackageFamilyName = g.PackageFamilyName ?? string.Empty,
                RevisionId = g.RevisionId,
                InstalledVersion = string.Empty,
                StoreVersion = string.Empty,
            };
            map[u] = g;
            updateItems.Add(u);
            g.StatusText = "Gaming_Status_Queued".GetLocalized();
            u.PropertyChanged += (s, a) =>
            {
                if (a.PropertyName is nameof(UpdateItem.Status) or nameof(UpdateItem.Progress))
                    DispatcherQueue.TryEnqueue(() => g.StatusText = Describe(u));
            };
        }

        try
        {
            await UpdateCheckService.UpdateAppsAsync(
                updateItems,
                DispatcherQueue,
                _installCts.Token,
                done =>
                {
                    if (map.TryGetValue(done, out var g))
                        g.StatusText = Describe(done);
                },
                _localeService.Market,
                _localeService.Language
            );
        }
        catch (OperationCanceledException) { }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"[Gaming] installa tutto: {ex}");
        }
        finally
        {
            _installing = false;
            RefreshInstalled();
        }
    }

    private static string Describe(UpdateItem u) => u.Status switch
    {
        DownloadStatus.Pending => "Gaming_Status_Queued".GetLocalized(),
        DownloadStatus.Downloading => "Gaming_Status_Downloading".GetLocalizedFormat((int)u.Progress),
        DownloadStatus.Installing => "Gaming_Status_Installing".GetLocalized(),
        DownloadStatus.Completed => "Gaming_Status_Done".GetLocalized(),
        DownloadStatus.Failed => "Gaming_Status_Failed".GetLocalized(),
        DownloadStatus.Cancelled => "Gaming_Status_Failed".GetLocalized(),
        _ => string.Empty,
    };
}
