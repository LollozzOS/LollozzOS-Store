using Microsoft.UI.Composition;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Navigation;
using LollozzOSStore.Contracts.Services;
using LollozzOSStore.Contracts.Views;
using LollozzOSStore.Helpers;
using LollozzOSStore.ViewModels;

namespace LollozzOSStore.Views;

// (LollozzOS) Categorie: riquadri colorati che aprono la ricerca dello Store già filtrata (App o Giochi)
public sealed partial class CategoriesPage : Page, IViewModelPage<CategoriesViewModel>
{
    public CategoriesViewModel ViewModel { get; }
    private SpringVector3NaturalMotionAnimation? _spring;

    // media: 1 = App, 2 = Giochi (indici del filtro della ricerca)
    private sealed record Tile(int Media, string Key, string Query, string Glyph, uint From, uint To);

    private static readonly Tile[] AppTiles =
    [
        new(1, "Productivity", "office", "\uE70F", 0xFF1E3A8A, 0xFF2563EB),
        new(1, "Music", "music", "\uE8D6", 0xFF14532D, 0xFF16A34A),
        new(1, "Photo", "photo", "\uE722", 0xFF7C2D12, 0xFFEA580C),
        new(1, "Social", "social", "\uE716", 0xFF831843, 0xFFDB2777),
        new(1, "Utilities", "utility", "\uE90F", 0xFF134E4A, 0xFF0D9488),
        new(1, "Entertainment", "streaming", "\uE768", 0xFF7F1D1D, 0xFFDC2626),
        new(1, "Education", "learning", "\uE7BE", 0xFF713F12, 0xFFCA8A04),
        new(1, "Developer", "developer", "\uE943", 0xFF3B0764, 0xFF7E22CE),
    ];

    private static readonly Tile[] GameTiles =
    [
        new(2, "Shooter", "shooter", "\uE945", 0xFF450A0A, 0xFFB91C1C),
        new(2, "Racing", "racing", "\uE804", 0xFF7C2D12, 0xFFF97316),
        new(2, "Action", "adventure", "\uE7FC", 0xFF2E1065, 0xFF7C3AED),
        new(2, "Strategy", "strategy", "\uE909", 0xFF083344, 0xFF0891B2),
        new(2, "Sports", "sports", "\uE805", 0xFF14532D, 0xFF22C55E),
        new(2, "Rpg", "rpg", "\uE734", 0xFF3B0764, 0xFFA855F7),
        new(2, "Puzzle", "puzzle", "\uEA86", 0xFF172554, 0xFF3B82F6),
        new(2, "Simulation", "simulator", "\uE80F", 0xFF1E293B, 0xFF475569),
    ];

    public CategoriesPage()
    {
        ViewModel = App.GetService<CategoriesViewModel>();
        InitializeComponent();
        var i = 0;
        // (1.3.2) un riquadro che non si costruisce non deve mai chiudere l'app
        foreach (var t in AppTiles)
        {
            try { AppsGrid.Children.Add(BuildTile(t, i++)); } catch (Exception ex) { System.Diagnostics.Debug.WriteLine($"[Categorie] {t.Key}: {ex}"); }
        }
        foreach (var t in GameTiles)
        {
            try { GamesGrid.Children.Add(BuildTile(t, i++)); } catch (Exception ex) { System.Diagnostics.Debug.WriteLine($"[Categorie] {t.Key}: {ex}"); }
        }
        SetToggle(apps: true);
    }

    protected override void OnNavigatedTo(NavigationEventArgs e)
    {
        base.OnNavigatedTo(e);
        if (e.Parameter is string p && p == "giochi")
        {
            SetToggle(apps: false);
            GamesTitle.StartBringIntoView();
        }
    }

    private FrameworkElement BuildTile(Tile t, int index)
    {
        var bg = new LinearGradientBrush { StartPoint = new Windows.Foundation.Point(0, 0), EndPoint = new Windows.Foundation.Point(1, 1) };
        bg.GradientStops.Add(new GradientStop { Offset = 0, Color = ToColor(t.From) });
        bg.GradientStops.Add(new GradientStop { Offset = 1, Color = ToColor(t.To) });

        var shade = new LinearGradientBrush { StartPoint = new Windows.Foundation.Point(0, 0), EndPoint = new Windows.Foundation.Point(0, 1) };
        shade.GradientStops.Add(new GradientStop { Offset = 0.35, Color = Windows.UI.Color.FromArgb(0, 0, 0, 0) });
        shade.GradientStops.Add(new GradientStop { Offset = 1, Color = Windows.UI.Color.FromArgb(0xB0, 0x0B, 0x09, 0x12) });

        var grid = new Grid
        {
            Margin = new Thickness(0, 0, 14, 14),
            CornerRadius = new CornerRadius(18),
            Background = bg,
            BorderBrush = new SolidColorBrush(Windows.UI.Color.FromArgb(0x33, 0xFF, 0xFF, 0xFF)),
            BorderThickness = new Thickness(1),
            Tag = t,
        };
        grid.Children.Add(new Microsoft.UI.Xaml.Shapes.Rectangle { Fill = shade, IsHitTestVisible = false });
        grid.Children.Add(new FontIcon
        {
            Glyph = t.Glyph,
            FontFamily = new FontFamily("Segoe Fluent Icons,Segoe MDL2 Assets"),
            FontSize = 34,
            Foreground = new SolidColorBrush(Microsoft.UI.Colors.White),
            HorizontalAlignment = HorizontalAlignment.Right,
            VerticalAlignment = VerticalAlignment.Top,
            Margin = new Thickness(0, 16, 18, 0),
            Opacity = 0.92,
        });
        var texts = new StackPanel { VerticalAlignment = VerticalAlignment.Bottom, Margin = new Thickness(18, 0, 18, 16), Spacing = 1 };
        texts.Children.Add(new TextBlock { Text = ("Cat_" + t.Key).GetLocalized(), FontSize = 17, FontWeight = Microsoft.UI.Text.FontWeights.Bold, Foreground = new SolidColorBrush(Microsoft.UI.Colors.White) });
        texts.Children.Add(new TextBlock { Text = ("Cat_" + t.Key + "_Sub").GetLocalized(), FontSize = 12, Foreground = new SolidColorBrush(Windows.UI.Color.FromArgb(0xD9, 0xFF, 0xFF, 0xFF)) });
        grid.Children.Add(texts);
        grid.Children.Add(new Microsoft.UI.Xaml.Shapes.Rectangle
        {
            Name = "LzHoverGlow",
            Fill = (Brush)Application.Current.Resources["LzHoverGlowBrush"],
            IsHitTestVisible = false,
            Opacity = 0,
            RadiusX = 17,
            RadiusY = 17,
        });
        grid.Children.Add(new Microsoft.UI.Xaml.Shapes.Rectangle
        {
            Name = "LzHoverRing",
            Stroke = (Brush)Application.Current.Resources["LzHoverRingBrush"],
            StrokeThickness = 2,
            RadiusX = 17,
            RadiusY = 17,
            IsHitTestVisible = false,
            Opacity = 0,
        });

        grid.PointerEntered += (s, e) => Utils.HandlePointerEntered(s, e, ref _spring, CompositionTarget.GetCompositorForCurrentThread());
        grid.PointerExited += (s, e) => Utils.HandlePointerExited(s, e, ref _spring, CompositionTarget.GetCompositorForCurrentThread());
        grid.Tapped += Tile_Tapped;
        grid.Loaded += (_, _) => LzAnimations.Entrance(grid, index % 8);
        return grid;
    }

    private static Windows.UI.Color ToColor(uint argb) =>
        Windows.UI.Color.FromArgb((byte)(argb >> 24), (byte)(argb >> 16), (byte)(argb >> 8), (byte)argb);

    private void Tile_Tapped(object sender, TappedRoutedEventArgs e)
    {
        if (sender is not FrameworkElement { Tag: Tile t })
            return;
        var label = ("Cat_" + t.Key).GetLocalized();
        App.GetService<INavigationService>().NavigateTo(typeof(SearchViewModel).FullName!, $"categoria:{t.Media}:{t.Query}|{label}");
    }

    private void SetToggle(bool apps)
    {
        var on = (Brush)Application.Current.Resources["LzPrimaryBrush"];
        var off = new SolidColorBrush(Windows.UI.Color.FromArgb(0, 0, 0, 0));
        AppsToggle.Background = apps ? on : off;
        GamesToggle.Background = apps ? off : on;
        AppsToggle.Foreground = new SolidColorBrush(apps ? Microsoft.UI.Colors.White : Windows.UI.Color.FromArgb(255, 0xC9, 0xC0, 0xDA));
        GamesToggle.Foreground = new SolidColorBrush(apps ? Windows.UI.Color.FromArgb(255, 0xC9, 0xC0, 0xDA) : Microsoft.UI.Colors.White);
    }

    private void AppsToggle_Click(object sender, RoutedEventArgs e)
    {
        SetToggle(apps: true);
        Scroller.ChangeView(null, 0, null);
    }

    private void GamesToggle_Click(object sender, RoutedEventArgs e)
    {
        SetToggle(apps: false);
        GamesTitle.StartBringIntoView(new BringIntoViewOptions { VerticalAlignmentRatio = 0, AnimationDesired = true });
    }
}
