using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Navigation;
using Windows.Management.Deployment;
using LollozzOSStore.Contracts.Views;
using LollozzOSStore.Helpers;
using LollozzOSStore.Services;
using LollozzOSStore.ViewModels;

namespace LollozzOSStore.Views;

public sealed partial class LibraryPage : Page, IViewModelPage<LibraryViewModel>
{
    public LibraryViewModel ViewModel { get; }

    public LibraryPage()
    {
        ViewModel = App.GetService<LibraryViewModel>();
        InitializeComponent();
    }

    protected override async void OnNavigatedTo(NavigationEventArgs e)
    {
        base.OnNavigatedTo(e);
        Ring.IsActive = true;
        try
        {
            var items = await Task.Run(ReadInstalled);
            ViewModel.Items.Clear();
            foreach (var i in items)
            {
                if (i.Logo != null)
                {
                    try { i.LogoImage = new Microsoft.UI.Xaml.Media.Imaging.BitmapImage(i.Logo) { DecodePixelWidth = 96 }; } catch { }
                }
                ViewModel.Items.Add(i);
            }
            CountText.Text = "Library_Count".GetLocalizedFormat(items.Count);
        }
        finally
        {
            Ring.IsActive = false;
        }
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

    private async void Open_Click(object sender, RoutedEventArgs e)
    {
        if (sender is FrameworkElement { Tag: string pfn })
            await PackagedAppDiscovery.TryLaunchDetailedAsync(pfn);
    }
}
