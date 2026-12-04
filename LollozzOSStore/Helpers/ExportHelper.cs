using System.Text;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using StoreListings.Library;
using WinRT.Interop;
using LollozzOSStore.Models;
using LollozzOSStore.Services;

namespace LollozzOSStore.Helpers;

// (LollozzOS) "Scarica per un altro PC": salva pacchetto + dipendenze in una cartella
// (anche chiavetta) insieme a INSTALLA.cmd, da avviare come amministratore sull'altro PC.
public static class ExportHelper
{
    public static async Task RunAsync(ProductData product, XamlRoot xamlRoot, Market market, Lang language)
    {
        var defaultRoot = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Desktop), "LollozzOS Store");
        var targetRoot = defaultRoot;

        var info = new TextBlock
        {
            Text = "Export_Message".GetLocalized(),
            TextWrapping = TextWrapping.Wrap,
            FontSize = 14,
            LineHeight = 22,
            Foreground = new SolidColorBrush(Windows.UI.Color.FromArgb(255, 0xE8, 0xE2, 0xF4)),
        };
        var pathText = new TextBlock
        {
            Text = Path.Combine(targetRoot, SafeName(product.Title)),
            VerticalAlignment = VerticalAlignment.Center,
            TextTrimming = TextTrimming.CharacterEllipsis,
        };
        var browse = new Button { Content = "Export_Browse".GetLocalized(), CornerRadius = new CornerRadius(16) };
        var pathRow = new Grid
        {
            Padding = new Thickness(14, 8, 8, 8),
            CornerRadius = new CornerRadius(12),
            Background = new SolidColorBrush(Windows.UI.Color.FromArgb(255, 0x1A, 0x16, 0x24)),
            BorderBrush = new SolidColorBrush(Windows.UI.Color.FromArgb(255, 0x2E, 0x26, 0x42)),
            BorderThickness = new Thickness(1),
            ColumnSpacing = 10,
        };
        pathRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        pathRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        pathRow.Children.Add(pathText);
        Grid.SetColumn(browse, 1);
        pathRow.Children.Add(browse);

        var status = new TextBlock
        {
            FontSize = 12,
            TextWrapping = TextWrapping.Wrap,
            Foreground = new SolidColorBrush(Windows.UI.Color.FromArgb(255, 0xA8, 0x9C, 0xC0)),
            Text = "Export_Arch".GetLocalizedFormat(SystemInfo_Arch()),
        };
        var bar = new ProgressBar { Minimum = 0, Maximum = 100, Visibility = Visibility.Collapsed };

        var panel = new StackPanel { Spacing = 14, MinWidth = 440 };
        panel.Children.Add(info);
        panel.Children.Add(pathRow);
        panel.Children.Add(status);
        panel.Children.Add(bar);

        var dialog = new ContentDialog
        {
            Title = BuildHeader(product),
            Content = panel,
            PrimaryButtonText = "Export_Start".GetLocalized(),
            CloseButtonText = "Export_Cancel".GetLocalized(),
            DefaultButton = ContentDialogButton.Primary,
            XamlRoot = xamlRoot,
        };
        AppUpdatePromptService.ApplyLzDialogStyle(dialog);

        browse.Click += (_, _) =>
        {
            var hwnd = WindowNative.GetWindowHandle(App.MainWindow);
            var folder = NativeFilePicker.PickFolder(hwnd, "Export_Browse".GetLocalized());
            if (!string.IsNullOrWhiteSpace(folder))
            {
                targetRoot = folder;
                pathText.Text = Path.Combine(targetRoot, SafeName(product.Title));
            }
        };

        var cts = new CancellationTokenSource();
        var running = false;
        var finished = false;

        dialog.PrimaryButtonClick += async (d, args) =>
        {
            if (finished)
                return; // chiude il dialogo
            args.Cancel = true;
            if (running)
                return;
            running = true;
            d.IsPrimaryButtonEnabled = false;
            browse.IsEnabled = false;
            bar.Visibility = Visibility.Visible;
            bar.IsIndeterminate = true;
            status.Text = "Download_Status_Fetching".GetLocalized();
            try
            {
                var dest = Path.Combine(targetRoot, SafeName(product.Title));
                var ok = await ExportAsync(product, dest, market, language, cts.Token, (pct, text) =>
                {
                    App.MainWindow.DispatcherQueue.TryEnqueue(() =>
                    {
                        bar.IsIndeterminate = pct < 0;
                        if (pct >= 0)
                            bar.Value = pct;
                        status.Text = text;
                    });
                });
                if (ok)
                {
                    HistoryService.Add(product.ProductId, product.Title, "Esportata", dest);
                    status.Text = "Export_Done".GetLocalizedFormat(dest);
                    bar.Value = 100;
                    bar.IsIndeterminate = false;
                    finished = true;
                    d.PrimaryButtonText = "Export_OpenFolder".GetLocalized();
                    d.IsPrimaryButtonEnabled = true;
                    d.CloseButtonText = "Common_OK".GetLocalized();
                    d.PrimaryButtonClick += (_, _) =>
                    {
                        try
                        {
                            System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo("explorer.exe", "\"" + dest + "\"") { UseShellExecute = true });
                        }
                        catch { }
                    };
                }
                else
                {
                    bar.Visibility = Visibility.Collapsed;
                    status.Text = "Export_Failed".GetLocalized();
                    d.IsPrimaryButtonEnabled = true;
                    browse.IsEnabled = true;
                }
            }
            catch (OperationCanceledException)
            {
            }
            catch (Exception ex)
            {
                bar.Visibility = Visibility.Collapsed;
                status.Text = "Export_Failed".GetLocalized() + "\n" + ex.Message;
                d.IsPrimaryButtonEnabled = true;
                browse.IsEnabled = true;
            }
            finally
            {
                running = false;
            }
        };
        dialog.CloseButtonClick += (_, _) => cts.Cancel();

        await dialog.ShowAsync();
        cts.Cancel();
    }

    private static string SystemInfo_Arch() =>
        System.Runtime.InteropServices.RuntimeInformation.OSArchitecture.ToString().ToLowerInvariant();

    private static async Task<bool> ExportAsync(
        ProductData product,
        string dest,
        Market market,
        Lang language,
        CancellationToken ct,
        Action<double, string> report
    )
    {
        var entry = await GetDownloadUrl.fetch(product.ProductId, product.InstallerType, ct, market: market, language: language);
        if (entry == null)
            return false;

        Directory.CreateDirectory(dest);
        var depsDir = Path.Combine(dest, "Dipendenze");

        var files = new List<(FileEntry File, string Path)> { (entry, Path.Combine(dest, SafeFile(entry.FileName))) };
        foreach (var dep in entry.Dependencies)
            files.Add((dep, Path.Combine(depsDir, SafeFile(dep.FileName))));
        if (entry.Dependencies.Count > 0)
            Directory.CreateDirectory(depsDir);

        using var http = new HttpClient { Timeout = TimeSpan.FromMinutes(60) };
        for (var i = 0; i < files.Count; i++)
        {
            ct.ThrowIfCancellationRequested();
            var (file, path) = files[i];
            var label = "Export_Downloading".GetLocalizedFormat(i + 1, files.Count, file.FileName);
            report(-1, label);
            using var resp = await http.GetAsync(file.Url, HttpCompletionOption.ResponseHeadersRead, ct);
            resp.EnsureSuccessStatusCode();
            var total = resp.Content.Headers.ContentLength ?? -1;
            await using var src = await resp.Content.ReadAsStreamAsync(ct);
            await using var dst = File.Create(path);
            var buffer = new byte[1 << 16];
            long done = 0;
            int read;
            var lastTick = Environment.TickCount64;
            while ((read = await src.ReadAsync(buffer, ct)) > 0)
            {
                await dst.WriteAsync(buffer.AsMemory(0, read), ct);
                done += read;
                if (total > 0 && Environment.TickCount64 - lastTick > 150)
                {
                    lastTick = Environment.TickCount64;
                    var overall = (i + (double)done / total) / files.Count * 100.0;
                    report(overall, label + $"  ({done / 1048576.0:0.0} / {total / 1048576.0:0.0} MB)");
                }
            }
        }

        WriteInstallCmd(dest, product, Path.GetFileName(files[0].Path), entry.Dependencies.Count > 0);
        return true;
    }

    private static void WriteInstallCmd(string dest, ProductData product, string mainFile, bool hasDeps)
    {
        var ext = Path.GetExtension(mainFile).ToLowerInvariant();
        var isPackage = ext is ".appx" or ".msix" or ".appxbundle" or ".msixbundle";
        var title = Ascii(product.Title);
        var sb = new StringBuilder();
        sb.AppendLine("@echo off");
        sb.AppendLine("setlocal EnableDelayedExpansion");
        sb.AppendLine("title LollozzOS Store - Installa " + title);
        sb.AppendLine("net session >nul 2>&1");
        sb.AppendLine("if errorlevel 1 (");
        sb.AppendLine("  echo Avvia questo file con tasto destro - Esegui come amministratore.");
        sb.AppendLine("  pause");
        sb.AppendLine("  exit /b 1");
        sb.AppendLine(")");
        sb.AppendLine("cd /d \"%~dp0\"");
        sb.AppendLine("echo.");
        sb.AppendLine("echo  LollozzOS Store - installazione di " + title);
        sb.AppendLine("echo.");
        if (isPackage)
        {
            sb.AppendLine("set \"DEPS=\"");
            if (hasDeps)
            {
                sb.AppendLine("for %%F in (\"Dipendenze\\*.appx\" \"Dipendenze\\*.msix\" \"Dipendenze\\*.appxbundle\" \"Dipendenze\\*.msixbundle\") do (");
                sb.AppendLine("  set \"DEPS=!DEPS! /DependencyPackagePath:\"%%~fF\"\"");
                sb.AppendLine(")");
            }
            sb.AppendLine("dism /Online /Add-ProvisionedAppxPackage /PackagePath:\"%~dp0" + mainFile + "\" !DEPS! /SkipLicense /Region:all");
            sb.AppendLine("if errorlevel 1 (");
            sb.AppendLine("  echo.");
            sb.AppendLine("  echo Installazione NON riuscita. Codice: %errorlevel%");
            sb.AppendLine(") else (");
            sb.AppendLine("  echo.");
            sb.AppendLine("  echo Installazione completata. Se l'app non compare subito, esci e rientra nell'account.");
            sb.AppendLine(")");
        }
        else
        {
            sb.AppendLine("start \"\" /wait \"%~dp0" + mainFile + "\"");
            sb.AppendLine("echo Installer terminato.");
        }
        sb.AppendLine("echo.");
        sb.AppendLine("pause");
        File.WriteAllText(Path.Combine(dest, "INSTALLA.cmd"), sb.ToString().Replace("\r\n", "\n").Replace("\n", "\r\n"), Encoding.ASCII);
    }

    private static UIElement BuildHeader(ProductData product)
    {
        var icon = new Border
        {
            Width = 56,
            Height = 56,
            CornerRadius = new CornerRadius(14),
            Background = new SolidColorBrush(Windows.UI.Color.FromArgb(255, 0x12, 0x10, 0x18)),
        };
        try
        {
            if (!string.IsNullOrWhiteSpace(product.Logo?.Url))
                icon.Child = new Microsoft.UI.Xaml.Controls.Image
                {
                    Stretch = Stretch.UniformToFill,
                    Source = new Microsoft.UI.Xaml.Media.Imaging.BitmapImage(new Uri(product.Logo.Url)) { DecodePixelWidth = 112 },
                };
        }
        catch { }
        var texts = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Spacing = 2 };
        texts.Children.Add(new TextBlock { Text = "Export_Title".GetLocalized(), FontSize = 22, FontWeight = Microsoft.UI.Text.FontWeights.Bold, Foreground = new SolidColorBrush(Microsoft.UI.Colors.White) });
        texts.Children.Add(new TextBlock { Text = "Export_Subtitle".GetLocalizedFormat(product.Title), FontSize = 13, Foreground = new SolidColorBrush(Windows.UI.Color.FromArgb(255, 0xD7, 0xC4, 0xFF)), TextTrimming = TextTrimming.CharacterEllipsis });
        var row = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 16 };
        row.Children.Add(icon);
        row.Children.Add(texts);
        var brush = new LinearGradientBrush { StartPoint = new Windows.Foundation.Point(0, 0), EndPoint = new Windows.Foundation.Point(1, 1) };
        brush.GradientStops.Add(new GradientStop { Offset = 0, Color = Windows.UI.Color.FromArgb(255, 0x8A, 0x3D, 0xFF) });
        brush.GradientStops.Add(new GradientStop { Offset = 1, Color = Windows.UI.Color.FromArgb(255, 0x2A, 0x0C, 0x63) });
        return new Border { Background = brush, CornerRadius = new CornerRadius(14), Padding = new Thickness(18), Child = row };
    }

    private static string SafeName(string name)
    {
        var bad = Path.GetInvalidFileNameChars();
        var s = new string((name ?? "App").Select(c => bad.Contains(c) ? '_' : c).ToArray()).Trim().TrimEnd('.');
        return string.IsNullOrWhiteSpace(s) ? "App" : s;
    }

    private static string SafeFile(string name) => SafeName(name);

    private static string Ascii(string s)
    {
        var norm = (s ?? string.Empty).Normalize(NormalizationForm.FormD);
        var sb = new StringBuilder();
        foreach (var c in norm)
        {
            if (c < 128 && c != '&' && c != '|' && c != '<' && c != '>' && c != '^' && c != '%')
                sb.Append(c);
        }
        return sb.ToString();
    }
}
