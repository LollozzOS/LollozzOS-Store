using System.Text.RegularExpressions;
using LollozzOSStore.Contracts.Services;
using LollozzOSStore.Views;

namespace LollozzOSStore.Helpers;

// (LollozzOS) LollozzOS Store è il gestore dei link "ms-windows-store:" e apre le pagine
// apps.microsoft.com: da questi ricava l'ID prodotto e apre direttamente la pagina dell'app.
public static partial class StoreLinkHelper
{
    public static string? PendingProductId { get; set; }

    [GeneratedRegex(@"(?:productid|ProductId|PRODUCTID)=([A-Za-z0-9]{12,14})")]
    private static partial Regex ProductIdParam();

    [GeneratedRegex(@"(?:apps\.microsoft\.com|microsoft\.com/[a-z\-]+/p|microsoft\.com/p)/(?:store/)?(?:detail/)?(?:[^/?#\s""]+/)?([A-Za-z0-9]{12,14})(?=[/?#\s""]|$)", RegexOptions.IgnoreCase)]
    private static partial Regex WebLink();

    [GeneratedRegex(@"ms-windows-store://pdp/([A-Za-z0-9]{12,14})", RegexOptions.IgnoreCase)]
    private static partial Regex PdpPath();

    public static string? TryGetProductId(string? text)
    {
        if (string.IsNullOrWhiteSpace(text))
            return null;
        try
        {
            text = Uri.UnescapeDataString(text);
        }
        catch
        {
        }
        foreach (var rx in new[] { ProductIdParam(), PdpPath(), WebLink() })
        {
            var m = rx.Match(text);
            if (m.Success)
                return m.Groups[1].Value.ToUpperInvariant();
        }
        return null;
    }

    public static string? FromCommandLine()
    {
        try
        {
            var args = Environment.GetCommandLineArgs();
            for (var i = 1; i < args.Length; i++)
            {
                var id = TryGetProductId(args[i]);
                if (id != null)
                    return id;
            }
        }
        catch
        {
        }
        return null;
    }

    public static void OpenProduct(string productId)
    {
        try
        {
            App.GetService<INavigationService>().Frame?.Navigate(typeof(AppPage), productId);
        }
        catch
        {
        }
    }
}
