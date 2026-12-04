using System.IO.Compression;
using System.Runtime.InteropServices;
using System.Runtime.InteropServices.Marshalling;
using System.Text.RegularExpressions;
using Microsoft.Win32;

namespace LollozzOSStore.Helpers;

// (LollozzOS) "Installa come app web": per le app dello Store che sono solo siti web dentro
// Microsoft Edge (Instagram, TikTok...). LollozzOS non ha Edge: si crea un collegamento che apre
// il sito in una finestra propria con il browser già installato (modalità --app dei Chromium).
public static partial class WebAppHelper
{
    private static readonly (string Prefix, string Url)[] KnownSites =
    [
        ("Facebook.Instagram", "https://www.instagram.com/"),
        ("BytedancePte.Ltd.TikTok", "https://www.tiktok.com/"),
        ("Facebook.Facebook", "https://www.facebook.com/"),
        ("Facebook.317180B0BB486", "https://www.messenger.com/"),
        ("5319275A.WhatsApp", "https://web.whatsapp.com/"),
        ("4DF9E0F8.Netflix", "https://www.netflix.com/"),
        ("AmazonVideo.PrimeVideo", "https://www.primevideo.com/"),
        ("SpotifyAB.SpotifyMusic", "https://open.spotify.com/"),
        ("9E2F88E3.Twitter", "https://x.com/"),
        ("Microsoft.Copilot", "https://copilot.microsoft.com/"),
    ];

    private static readonly string[] ChromiumNames =
    [
        "brave", "chrome", "chromium", "msedge", "vivaldi", "opera", "eclipse", "thorium", "supermium", "cromite",
    ];

    public static bool IsEdgeHostError(Exception? error)
    {
        var msg = error?.Message;
        if (string.IsNullOrEmpty(msg))
            return false;
        return msg.Contains("MicrosoftEdge", StringComparison.OrdinalIgnoreCase)
            || msg.Contains("Microsoft Edge", StringComparison.OrdinalIgnoreCase);
    }

    public static string? FindUrl(string? packageFamilyName, string? packagePath)
    {
        if (!string.IsNullOrWhiteSpace(packageFamilyName))
        {
            foreach (var (prefix, url) in KnownSites)
            {
                if (packageFamilyName.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
                    return url;
            }
        }

        if (!string.IsNullOrWhiteSpace(packagePath) && File.Exists(packagePath))
        {
            try
            {
                var manifest = ReadManifest(packagePath);
                if (manifest != null)
                {
                    foreach (Match m in UrlRegex().Matches(manifest))
                    {
                        var u = m.Value.TrimEnd('/', '"', '\'');
                        if (u.Contains("schemas.microsoft.com", StringComparison.OrdinalIgnoreCase)
                            || u.Contains("w3.org", StringComparison.OrdinalIgnoreCase)
                            || u.Contains("go.microsoft.com", StringComparison.OrdinalIgnoreCase))
                            continue;
                        return u + "/";
                    }
                }
            }
            catch { }
        }
        return null;
    }

    [GeneratedRegex(@"https://[A-Za-z0-9\-\._~:/\?#\[\]@!\$&\(\)\*\+,;=%]+")]
    private static partial Regex UrlRegex();

    private static string? ReadManifest(string packagePath)
    {
        using var outer = ZipFile.OpenRead(packagePath);
        var direct = outer.GetEntry("AppxManifest.xml");
        if (direct != null)
        {
            using var r = new StreamReader(direct.Open());
            return r.ReadToEnd();
        }
        // bundle: apre il pacchetto principale contenuto
        var inner = outer.Entries
            .Where(e => e.FullName.EndsWith(".msix", StringComparison.OrdinalIgnoreCase) || e.FullName.EndsWith(".appx", StringComparison.OrdinalIgnoreCase))
            .OrderByDescending(e => e.Length)
            .FirstOrDefault();
        if (inner == null)
            return null;
        using var ms = new MemoryStream();
        using (var s = inner.Open())
            s.CopyTo(ms);
        ms.Position = 0;
        using var innerZip = new ZipArchive(ms, ZipArchiveMode.Read);
        var man = innerZip.GetEntry("AppxManifest.xml");
        if (man == null)
            return null;
        using var rr = new StreamReader(man.Open());
        return rr.ReadToEnd();
    }

    // Browser predefinito (o un Chromium noto) da usare in modalità app
    private static string? FindChromiumBrowser()
    {
        try
        {
            using var choice = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\Shell\Associations\UrlAssociations\https\UserChoice");
            var progId = choice?.GetValue("ProgId") as string;
            if (!string.IsNullOrWhiteSpace(progId))
            {
                using var cmd = Registry.ClassesRoot.OpenSubKey(progId + @"\shell\open\command");
                var exe = ExtractExe(cmd?.GetValue(null) as string);
                if (exe != null && IsChromium(exe))
                    return exe;
            }
        }
        catch { }

        foreach (var name in new[] { "brave.exe", "chrome.exe", "msedge.exe", "vivaldi.exe" })
        {
            try
            {
                foreach (var root in new[] { Registry.CurrentUser, Registry.LocalMachine })
                {
                    using var k = root.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\App Paths\" + name);
                    var p = k?.GetValue(null) as string;
                    if (!string.IsNullOrWhiteSpace(p) && File.Exists(p.Trim('"')))
                        return p.Trim('"');
                }
            }
            catch { }
        }
        return null;
    }

    private static string? ExtractExe(string? command)
    {
        if (string.IsNullOrWhiteSpace(command))
            return null;
        command = command.Trim();
        string exe;
        if (command.StartsWith('"'))
        {
            var end = command.IndexOf('"', 1);
            exe = end > 1 ? command[1..end] : command.Trim('"');
        }
        else
        {
            var idx = command.IndexOf(".exe", StringComparison.OrdinalIgnoreCase);
            exe = idx > 0 ? command[..(idx + 4)] : command;
        }
        return File.Exists(exe) ? exe : null;
    }

    private static bool IsChromium(string exe)
    {
        var n = Path.GetFileNameWithoutExtension(exe).ToLowerInvariant();
        return ChromiumNames.Any(c => n.Contains(c));
    }

    public static async Task<bool> CreateWebAppAsync(string title, string url, string? logoUrl)
    {
        var safe = string.Concat(title.Split(Path.GetInvalidFileNameChars())).Trim();
        if (string.IsNullOrWhiteSpace(safe))
            safe = "App web";

        var dataDir = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "LollozzOS Store",
            "WebApps"
        );
        Directory.CreateDirectory(dataDir);

        string? iconPath = null;
        if (!string.IsNullOrWhiteSpace(logoUrl))
        {
            try
            {
                using var http = new HttpClient();
                var png = await http.GetByteArrayAsync(logoUrl);
                iconPath = Path.Combine(dataDir, safe + ".ico");
                await File.WriteAllBytesAsync(iconPath, PngToIco(png));
            }
            catch
            {
                iconPath = null;
            }
        }

        var targets = new[]
        {
            Environment.GetFolderPath(Environment.SpecialFolder.Programs),
            Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory),
        };

        var browser = FindChromiumBrowser();
        var ok = false;
        foreach (var folder in targets)
        {
            if (string.IsNullOrWhiteSpace(folder))
                continue;
            try
            {
                if (browser != null)
                {
                    var lnk = Path.Combine(folder, safe + ".lnk");
                    CreateShortcut(lnk, browser, $"--app=\"{url}\"", iconPath, title);
                }
                else
                {
                    var urlFile = Path.Combine(folder, safe + ".url");
                    var content = "[InternetShortcut]\r\nURL=" + url + "\r\n";
                    if (iconPath != null)
                        content += "IconFile=" + iconPath + "\r\nIconIndex=0\r\n";
                    await File.WriteAllTextAsync(urlFile, content);
                }
                ok = true;
            }
            catch { }
        }
        return ok;
    }

    // ICO con un'unica immagine PNG (supportato da Windows Vista in poi)
    private static byte[] PngToIco(byte[] png)
    {
        int w = 0, h = 0;
        if (png.Length > 24 && png[1] == (byte)'P' && png[2] == (byte)'N' && png[3] == (byte)'G')
        {
            w = (png[16] << 24) | (png[17] << 16) | (png[18] << 8) | png[19];
            h = (png[20] << 24) | (png[21] << 16) | (png[22] << 8) | png[23];
        }
        using var ms = new MemoryStream();
        using var bw = new BinaryWriter(ms);
        bw.Write((short)0);
        bw.Write((short)1);
        bw.Write((short)1);
        bw.Write((byte)(w is > 0 and < 256 ? w : 0));
        bw.Write((byte)(h is > 0 and < 256 ? h : 0));
        bw.Write((byte)0);
        bw.Write((byte)0);
        bw.Write((short)1);
        bw.Write((short)32);
        bw.Write(png.Length);
        bw.Write(22);
        bw.Write(png);
        bw.Flush();
        return ms.ToArray();
    }

    // ---- collegamento .lnk tramite COM (IShellLinkW / IPersistFile), compatibile NativeAOT ----

    private static void CreateShortcut(string lnkPath, string target, string arguments, string? icon, string description)
    {
        var clsid = new Guid("00021401-0000-0000-C000-000000000046");
        var iidUnknown = new Guid("00000000-0000-0000-C000-000000000046");
        var hr = CoCreateInstance(in clsid, 0, 1 /* CLSCTX_INPROC_SERVER */, in iidUnknown, out var punk);
        Marshal.ThrowExceptionForHR(hr);
        try
        {
            var cw = new StrategyBasedComWrappers();
            var obj = cw.GetOrCreateObjectForComInstance(punk, CreateObjectFlags.None);
            var link = (IShellLinkW)obj;
            link.SetPath(target);
            link.SetArguments(arguments);
            link.SetWorkingDirectory(Path.GetDirectoryName(target) ?? string.Empty);
            link.SetDescription(description);
            if (!string.IsNullOrWhiteSpace(icon))
                link.SetIconLocation(icon, 0);
            var file = (IPersistFile)obj;
            file.Save(lnkPath, 1);
        }
        finally
        {
            Marshal.Release(punk);
        }
    }

    [LibraryImport("ole32.dll")]
    private static partial int CoCreateInstance(in Guid rclsid, nint pUnkOuter, uint dwClsContext, in Guid riid, out nint ppv);
}

[GeneratedComInterface(StringMarshalling = StringMarshalling.Utf16)]
[Guid("000214F9-0000-0000-C000-000000000046")]
internal partial interface IShellLinkW
{
    void GetPath(nint pszFile, int cch, nint pfd, uint fFlags);
    void GetIDList(out nint ppidl);
    void SetIDList(nint pidl);
    void GetDescription(nint pszName, int cch);
    void SetDescription(string pszName);
    void GetWorkingDirectory(nint pszDir, int cch);
    void SetWorkingDirectory(string pszDir);
    void GetArguments(nint pszArgs, int cch);
    void SetArguments(string pszArgs);
    void GetHotkey(out short pwHotkey);
    void SetHotkey(short wHotkey);
    void GetShowCmd(out int piShowCmd);
    void SetShowCmd(int iShowCmd);
    void GetIconLocation(nint pszIconPath, int cch, out int piIcon);
    void SetIconLocation(string pszIconPath, int iIcon);
    void SetRelativePath(string pszPathRel, uint dwReserved);
    void Resolve(nint hwnd, uint fFlags);
    void SetPath(string pszFile);
}

[GeneratedComInterface(StringMarshalling = StringMarshalling.Utf16)]
[Guid("0000010b-0000-0000-C000-000000000046")]
internal partial interface IPersistFile
{
    void GetClassID(out Guid pClassID);
    [PreserveSig]
    int IsDirty();
    void Load(string pszFileName, uint dwMode);
    void Save(string pszFileName, int fRemember);
    void SaveCompleted(string pszFileName);
    void GetCurFile(out nint ppszFileName);
}
