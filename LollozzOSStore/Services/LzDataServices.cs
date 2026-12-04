using System.Collections.ObjectModel;
using System.Text.Json;
using LollozzOSStore.Helpers;
using StoreListings.Library;

namespace LollozzOSStore.Services;

// (LollozzOS) dati locali dello Store: Preferiti e Cronologia.
// Salvati in %LOCALAPPDATA%\LollozzOS Store\ (JSON, generatore sorgente: compatibile NativeAOT).
public static class LzDataPaths
{
    public static string Root
    {
        get
        {
            var local = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData, Environment.SpecialFolderOption.DoNotVerify);
            var dir = Path.Combine(string.IsNullOrWhiteSpace(local) ? AppContext.BaseDirectory : local, "LollozzOS Store");
            Directory.CreateDirectory(dir);
            return dir;
        }
    }
}

public sealed class FavoriteEntry
{
    public string ProductId { get; set; } = string.Empty;
    public string Title { get; set; } = string.Empty;
    public string? ImageUrl { get; set; }
    public int InstallerType { get; set; }
    public double? Rating { get; set; }
    public string? Price { get; set; }
    public DateTimeOffset AddedUtc { get; set; }
}

public sealed class HistoryEntry
{
    public DateTimeOffset WhenUtc { get; set; }
    public string ProductId { get; set; } = string.Empty;
    public string Title { get; set; } = string.Empty;
    // Installata | Scaricata | Aggiornata | Installer | AppWeb | Disinstallata | Esportata
    public string Kind { get; set; } = string.Empty;
    public string? Detail { get; set; }
}

public static class FavoritesService
{
    private static readonly object _lock = new();
    private static List<FavoriteEntry>? _items;
    private static string FilePath => Path.Combine(LzDataPaths.Root, "preferiti.json");

    public static event EventHandler? Changed;

    public static IReadOnlyList<FavoriteEntry> GetAll()
    {
        lock (_lock)
        {
            Load();
            return _items!.OrderByDescending(x => x.AddedUtc).ToList();
        }
    }

    public static bool Contains(string productId)
    {
        lock (_lock)
        {
            Load();
            return _items!.Any(x => string.Equals(x.ProductId, productId, StringComparison.OrdinalIgnoreCase));
        }
    }

    // Aggiunge o toglie; restituisce true se ora è nei preferiti
    public static bool Toggle(FavoriteEntry entry)
    {
        bool now;
        lock (_lock)
        {
            Load();
            var existing = _items!.FirstOrDefault(x => string.Equals(x.ProductId, entry.ProductId, StringComparison.OrdinalIgnoreCase));
            if (existing != null)
            {
                _items!.Remove(existing);
                now = false;
            }
            else
            {
                entry.AddedUtc = DateTimeOffset.UtcNow;
                _items!.Add(entry);
                now = true;
            }
            Save();
        }
        Changed?.Invoke(null, EventArgs.Empty);
        return now;
    }

    public static void Remove(string productId)
    {
        lock (_lock)
        {
            Load();
            _items!.RemoveAll(x => string.Equals(x.ProductId, productId, StringComparison.OrdinalIgnoreCase));
            Save();
        }
        Changed?.Invoke(null, EventArgs.Empty);
    }

    private static void Load()
    {
        if (_items != null)
            return;
        try
        {
            if (File.Exists(FilePath))
            {
                _items = JsonSerializer.Deserialize(File.ReadAllText(FilePath), LollozzOSStoreJsonContext.Default.ListFavoriteEntry);
            }
        }
        catch
        {
        }
        _items ??= [];
    }

    private static void Save()
    {
        try
        {
            File.WriteAllText(FilePath, JsonSerializer.Serialize(_items!, LollozzOSStoreJsonContext.Default.ListFavoriteEntry));
        }
        catch
        {
        }
    }
}

public static class HistoryService
{
    private const int MaxEntries = 300;
    private static readonly object _lock = new();
    private static List<HistoryEntry>? _items;
    private static string FilePath => Path.Combine(LzDataPaths.Root, "cronologia.json");

    public static event EventHandler? Changed;

    public static IReadOnlyList<HistoryEntry> GetAll()
    {
        lock (_lock)
        {
            Load();
            return _items!.OrderByDescending(x => x.WhenUtc).ToList();
        }
    }

    public static void Add(string productId, string title, string kind, string? detail = null)
    {
        try
        {
            lock (_lock)
            {
                Load();
                // evita doppioni ravvicinati dello stesso evento
                var last = _items!.LastOrDefault();
                if (last != null && last.ProductId == productId && last.Kind == kind && (DateTimeOffset.UtcNow - last.WhenUtc).TotalSeconds < 20)
                    return;
                _items!.Add(new HistoryEntry
                {
                    WhenUtc = DateTimeOffset.UtcNow,
                    ProductId = productId ?? string.Empty,
                    Title = string.IsNullOrWhiteSpace(title) ? productId ?? string.Empty : title,
                    Kind = kind,
                    Detail = detail,
                });
                if (_items!.Count > MaxEntries)
                    _items!.RemoveRange(0, _items!.Count - MaxEntries);
                Save();
            }
            Changed?.Invoke(null, EventArgs.Empty);
        }
        catch
        {
        }
    }

    public static void Clear()
    {
        lock (_lock)
        {
            _items = [];
            Save();
        }
        Changed?.Invoke(null, EventArgs.Empty);
    }

    private static void Load()
    {
        if (_items != null)
            return;
        try
        {
            if (File.Exists(FilePath))
                _items = JsonSerializer.Deserialize(File.ReadAllText(FilePath), LollozzOSStoreJsonContext.Default.ListHistoryEntry);
        }
        catch
        {
        }
        _items ??= [];
    }

    private static void Save()
    {
        try
        {
            File.WriteAllText(FilePath, JsonSerializer.Serialize(_items!, LollozzOSStoreJsonContext.Default.ListHistoryEntry));
        }
        catch
        {
        }
    }
}
