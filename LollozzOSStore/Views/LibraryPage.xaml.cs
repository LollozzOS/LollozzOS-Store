using Microsoft.UI.Composition;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Navigation;
using Windows.Management.Deployment;
using LollozzOSStore.Contracts.Services;
using LollozzOSStore.Contracts.Views;
using LollozzOSStore.Helpers;
using LollozzOSStore.Services;
using LollozzOSStore.ViewModels;

namespace LollozzOSStore.Views;

public sealed partial class LibraryPage : Page, IViewModelPage<LibraryViewModel>
{
    public LibraryViewModel ViewModel { get; }
    private SpringVector3NaturalMotionAnimation? _spring;
    private bool _historyMode;

    public LibraryPage()
    {
        ViewModel = App.GetService<LibraryViewModel>();
        InitializeComponent();
    }

    protected override async void OnNavigatedTo(NavigationEventArgs e)
    {
        base.OnNavigatedTo(e);
        SetTab(history: e.Parameter is string p && p == "cronologia");
        await ReloadInstalledAsync();
        ReloadHistory();
    }

    private async Task ReloadInstalledAsync()
    {
        Ring.IsActive = true;
        try
        {
            var items = await Task.Run(ReadInstalled);

            // aggiornamenti trovati dal controllo all'avvio (stessa logica della pagina Aggiornamenti)
            var updates = App.GetService<UpdatesViewModel>().AvailableUpdates
                .Where(u => !string.IsNullOrEmpty(u.PackageFamilyName))
                .GroupBy(u => u.PackageFamilyName, StringComparer.OrdinalIgnoreCase)
                .ToDictionary(g => g.Key, g => g.First(), StringComparer.OrdinalIgnoreCase);

            ViewModel.Items.Clear();
            foreach (var i in items)
            {
                if (i.Logo != null)
                {
                    try { i.LogoImage = new Microsoft.UI.Xaml.Media.Imaging.BitmapImage(i.Logo) { DecodePixelWidth = 96 }; } catch { }
                }
                if (updates.TryGetValue(i.FamilyName, out var u))
                    i.UpdateText = "Library_UpdateAvailable".GetLocalizedFormat(u.StoreVersion);
                ViewModel.Items.Add(i);
            }
            if (!_historyMode)
                CountText.Text = "Library_Count".GetLocalizedFormat(items.Count);
            UpdateAllText.Text = "Library_UpdateAll".GetLocalizedFormat(updates.Count);
            UpdateAllButton.Visibility = !_historyMode && updates.Count > 0 ? Visibility.Visible : Visibility.Collapsed;
        }
        finally
        {
            Ring.IsActive = false;
        }
    }

    private void ReloadHistory()
    {
        ViewModel.History.Clear();
        var today = DateTime.Today;
        foreach (var h in HistoryService.GetAll())
        {
            var local = h.WhenUtc.ToLocalTime().DateTime;
            var when = local.Date == today ? "Library_Today".GetLocalizedFormat(local.ToString("HH:mm"))
                : local.Date == today.AddDays(-1) ? "Library_Yesterday".GetLocalizedFormat(local.ToString("HH:mm"))
                : local.ToString("dd/MM/yyyy HH:mm");
            var (what, color) = h.Kind switch
            {
                "Installata" => ("History_Installed".GetLocalized(), 0xFF6EE7A8u),
                "Installer" => ("History_Installer".GetLocalized(), 0xFF6EE7A8u),
                "Scaricata" => ("History_Downloaded".GetLocalized(), 0xFFC9B2FFu),
                "Aggiornata" => (string.IsNullOrEmpty(h.Detail) ? "History_Updated".GetLocalized() : "History_UpdatedTo".GetLocalizedFormat(h.Detail), 0xFFA68CFFu),
                "AppWeb" => ("History_WebApp".GetLocalized(), 0xFFA68CFFu),
                "Disinstallata" => ("History_Uninstalled".GetLocalized(), 0xFFFF8FA3u),
                "Esportata" => ("History_Exported".GetLocalized(), 0xFFC9B2FFu),
                _ => (h.Kind, 0xFFC9B2FFu),
            };
            ViewModel.History.Add(new HistoryRow
            {
                When = when,
                Title = h.Title,
                What = what,
                WhatBrush = new SolidColorBrush(Windows.UI.Color.FromArgb((byte)(color >> 24), (byte)(color >> 16), (byte)(color >> 8), (byte)color)),
            });
        }
        if (_historyMode)
            CountText.Text = "Library_HistoryCount".GetLocalizedFormat(ViewModel.History.Count);
        HistoryEmpty.Visibility = _historyMode && ViewModel.History.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
    }

    private void SetTab(bool history)
    {
        _historyMode = history;
        var on = (Brush)Application.Current.Resources["LzPrimaryBrush"];
        var off = new SolidColorBrush(Windows.UI.Color.FromArgb(0, 0, 0, 0));
        var dim = new SolidColorBrush(Windows.UI.Color.FromArgb(255, 0xC9, 0xC0, 0xDA));
        var white = new SolidColorBrush(Microsoft.UI.Colors.White);
        InstalledTab.Background = history ? off : on;
        HistoryTab.Background = history ? on : off;
        InstalledTab.Foreground = history ? dim : white;
        HistoryTab.Foreground = history ? white : dim;
        InstalledView.Visibility = history ? Visibility.Collapsed : Visibility.Visible;
        HistoryView.Visibility = history ? Visibility.Visible : Visibility.Collapsed;
        ClearHistoryButton.Visibility = history ? Visibility.Visible : Visibility.Collapsed;
        if (history)
            UpdateAllButton.Visibility = Visibility.Collapsed;
        HistoryEmpty.Visibility = history && ViewModel.History.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
        CountText.Text = history
            ? "Library_HistoryCount".GetLocalizedFormat(ViewModel.History.Count)
            : "Library_Count".GetLocalizedFormat(ViewModel.Items.Count);
    }

    private void InstalledTab_Click(object sender, RoutedEventArgs e)
    {
        SetTab(history: false);
        _ = ReloadInstalledAsync();
    }

    private void HistoryTab_Click(object sender, RoutedEventArgs e)
    {
        SetTab(history: true);
        ReloadHistory();
    }

    private static List<LibraryItem> ReadInstalled()
    {
        var list = new List<LibraryItem>();
        try
        {
            var pm = new PackageManager();
            foreach (var pkg in pm.FindPackagesForUser(string.Empty))
            {
                try
                {
                    if (pkg.IsFramework || pkg.IsResourcePackage || pkg.IsBundle)
                        continue;
                    if (pkg.SignatureKind != Windows.ApplicationModel.PackageSignatureKind.Store)
                        continue;
                    var name = pkg.DisplayName;
                    if (string.IsNullOrWhiteSpace(name) || name.StartsWith("ms-resource:", StringComparison.OrdinalIgnoreCase))
                        continue;
                    Uri? logo = null;
                    try { logo = pkg.Logo; } catch { }
                    var v = pkg.Id.Version;
                    list.Add(new LibraryItem
                    {
                        Name = name,
                        Publisher = SafePublisher(pkg),
                        Version = $"{v.Major}.{v.Minor}.{v.Build}.{v.Revision}",
                        FamilyName = pkg.Id.FamilyName,
                        FullName = pkg.Id.FullName,
                        Logo = logo,
                    });
                }
                catch
                {
                }
            }
        }
        catch
        {
        }
        return list
            .GroupBy(x => x.FamilyName, StringComparer.OrdinalIgnoreCase)
            .Select(g => g.First())
            .OrderBy(x => x.Name, StringComparer.CurrentCultureIgnoreCase)
            .ToList();
    }

    private static string SafePublisher(Windows.ApplicationModel.Package pkg)
    {
        try { return pkg.PublisherDisplayName; } catch { return string.Empty; }
    }

    private void List_ElementPrepared(ItemsRepeater sender, ItemsRepeaterElementPreparedEventArgs args)
    {
        LzAnimations.Entrance(args.Element, args.Index);
    }

    private void Row_PointerEntered(object sender, PointerRoutedEventArgs e) => LzHover.Enter(sender);

    private void Row_PointerExited(object sender, PointerRoutedEventArgs e) => LzHover.Exit(sender);

    private async void Open_Click(object sender, RoutedEventArgs e)
    {
        if (sender is FrameworkElement { Tag: string pfn })
            await PackagedAppDiscovery.TryLaunchDetailedAsync(pfn);
    }

    // Disinstalla con conferma (solo per l'utente corrente, come lo Store originale)
    private async void Uninstall_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not FrameworkElement { Tag: LibraryItem item } || XamlRoot == null)
            return;

        var confirm = new ContentDialog
        {
            Title = "Library_UninstallTitle".GetLocalizedFormat(item.Name),
            Content = "Library_UninstallMessage".GetLocalized(),
            PrimaryButtonText = "Library_UninstallConfirm".GetLocalized(),
            CloseButtonText = "Export_Cancel".GetLocalized(),
            DefaultButton = ContentDialogButton.Close,
            XamlRoot = XamlRoot,
        };
        AppUpdatePromptService.ApplyLzDialogStyle(confirm);
        if (await confirm.ShowAsync() != ContentDialogResult.Primary)
            return;

        Ring.IsActive = true;
        string? error = null;
        try
        {
            var pm = new PackageManager();
            var result = await pm.RemovePackageAsync(item.FullName);
            if (result.ExtendedErrorCode != null)
                error = result.ErrorText;
        }
        catch (Exception ex)
        {
            error = ex.Message;
        }
        finally
        {
            Ring.IsActive = false;
        }

        if (error == null)
        {
            HistoryService.Add(item.FamilyName, item.Name, "Disinstallata", item.Version);
            await ReloadInstalledAsync();
            ReloadHistory();
        }
        else
        {
            var fail = new ContentDialog
            {
                Title = "Library_UninstallFailed".GetLocalized(),
                Content = error,
                CloseButtonText = "Common_OK".GetLocalized(),
                XamlRoot = XamlRoot,
            };
            AppUpdatePromptService.ApplyLzDialogStyle(fail);
            await fail.ShowAsync();
        }
    }

    // Apre Aggiornamenti e avvia subito l'aggiornamento di tutte le app trovate
    private async void UpdateAll_Click(object sender, RoutedEventArgs e)
    {
        var vm = App.GetService<UpdatesViewModel>();
        App.GetService<INavigationService>().NavigateTo(typeof(UpdatesViewModel).FullName!);
        await vm.UpdateAllAsync();
    }

    private void ClearHistory_Click(object sender, RoutedEventArgs e)
    {
        HistoryService.Clear();
        ReloadHistory();
    }
}
