using Microsoft.Extensions.Logging;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using LollozzOSStore.Contracts.Services;
using LollozzOSStore.Helpers;
using LollozzOSStore.Views.Dialogs;

namespace LollozzOSStore.Services;

public sealed partial class AppUpdatePromptService
{
    private const string CheckUpdatesOnStartupKey = "CheckForAppUpdatesOnStartup";
    private const string LastUpdateCheckKey = "LastAppUpdateCheckUtc";
    // (LollozzOS) controllo a ogni avvio: "Più tardi" lo ripropone all'apertura successiva
    private static readonly TimeSpan StartupCheckInterval = TimeSpan.Zero;
    private const string RuntimeLoggerCategory = "LollozzOSStore.Runtime";
    private const string DefaultCheckForUpdatesLabel = "Check for updates";

    private readonly GitHubUpdaterService _gitHubUpdaterService;
    private readonly ILocalSettingsService _localSettingsService;
    private readonly ILogger _logger;

    public AppUpdatePromptService(
        GitHubUpdaterService gitHubUpdaterService,
        ILocalSettingsService localSettingsService,
        ILoggerFactory loggerFactory
    )
    {
        _gitHubUpdaterService = gitHubUpdaterService;
        _localSettingsService = localSettingsService;
        _logger = loggerFactory.CreateLogger(RuntimeLoggerCategory);
    }

    public async Task ShowManualUpdateDialogAsync(
        XamlRoot xamlRoot,
        CancellationToken cancellationToken = default,
        bool startCheckImmediately = true,
        string? initialTitle = null,
        string? initialStatusMessage = null
    )
    {
        var dialogContent = new UpdateDialogContent();
        var checkOnStartup = dialogContent.StartupPreferenceCheckBoxControl;
        checkOnStartup.IsChecked = await GetCheckOnStartupEnabledAsync();

        var messageTextBlock = dialogContent.StatusMessageTextBlockControl;
        var progressBar = dialogContent.StatusProgressBarControl;
        var progressText = dialogContent.StatusProgressTextBlockControl;

        var closeLabel = "Settings_UpdaterDialogClose".GetLocalized();
        var cancelLabel = "Settings_UpdaterDialogCancel".GetLocalized();
        var checkForUpdatesLabel = GetLocalizedOrDefault(
            "Settings_AppUpdatesButton.Content",
            DefaultCheckForUpdatesLabel
        );

        var dialog = new ContentDialog
        {
            Content = dialogContent,
            DefaultButton = ContentDialogButton.Primary,
            XamlRoot = xamlRoot,
        };
        ApplyLzDialogStyle(dialog);

        using var statusAnimation = new StatusAnimationController(
            dialogContent,
            messageTextBlock
        );

        var hasPersistedStartupPreference = false;
        var isChecking = false;
        var isDownloading = false;
        var isClosing = false;
        GitHubReleaseInfo? availableRelease = null;
        CancellationTokenSource? checkCts = null;
        CancellationTokenSource? downloadCts = null;

        void SetCheckActionState(string? messageOverride = null)
        {
            statusAnimation.Stop(
                messageOverride ?? "Settings_UpdaterCheckCanceledContent".GetLocalized()
            );

            SetStartupPreferenceVisibility(checkOnStartup, isVisible: true);
            ResetProgressUi(progressBar, progressText);
            SetDialogButtons(
                dialog,
                primaryText: checkForUpdatesLabel,
                isPrimaryEnabled: true,
                closeText: closeLabel
            );
        }

        void SetUpdateAvailableState(GitHubReleaseInfo release)
        {
            var latestLabel = release.LatestVersion?.ToString() ?? release.TagName;
            dialog.Title = BuildUpdateHeader(latestLabel, release.CurrentVersion?.ToString());
            var manualMessage = "Settings_UpdaterConfirmContent".GetLocalizedFormat(latestLabel);
            if (!string.IsNullOrWhiteSpace(release.Notes))
            {
                manualMessage += "\n\n" + release.Notes.Trim();
            }
            statusAnimation.Stop(manualMessage);

            SetStartupPreferenceVisibility(checkOnStartup, isVisible: true);
            ResetProgressUi(progressBar, progressText);
            SetDialogButtons(
                dialog,
                primaryText: "Update_InstallNow".GetLocalized(),
                isPrimaryEnabled: true,
                closeText: "Update_Later".GetLocalized()
            );
        }

        async Task StartManualCheckAsync()
        {
            checkCts = ReplaceTokenSource(checkCts, cancellationToken);
            availableRelease = null;
            isChecking = true;

            _logger.LogInformation("Update check started");

            dialog.Title = "Settings_UpdaterCheckingTitle".GetLocalized();
            statusAnimation.Start("Settings_UpdaterCheckingContent".GetLocalized());

            SetStartupPreferenceVisibility(checkOnStartup, isVisible: false);
            ShowCheckingProgress(progressBar, progressText);
            SetDialogButtons(
                dialog,
                primaryText: checkForUpdatesLabel,
                isPrimaryEnabled: false,
                closeText: cancelLabel
            );

            try
            {
                var release = await GitHubUpdaterService.GetLatestReleaseAsync(checkCts.Token);
                isChecking = false;

                if (release.IsUpToDate)
                {
                    _logger.LogInformation(
                        "Already on latest version: {CurrentVersion}",
                        release.LatestVersion?.ToString() ?? release.TagName
                    );
                    dialog.Title = "Settings_UpdaterAlreadyLatestTitle".GetLocalized();
                    SetCheckActionState("Settings_UpdaterAlreadyLatestContent".GetLocalized());
                    return;
                }

                availableRelease = release;
                _logger.LogInformation(
                    "Update available: version {LatestVersion}",
                    release.LatestVersion?.ToString() ?? release.TagName
                );
                SetUpdateAvailableState(release);
            }
            catch (OperationCanceledException)
            {
                if (cancellationToken.IsCancellationRequested)
                {
                    return;
                }

                isChecking = false;
                _logger.LogInformation("Update check canceled by user");

                if (!isClosing)
                {
                    SetCheckActionState();
                }
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Update check failed");
                isChecking = false;

                dialog.Title = "Settings_UpdaterErrorTitle".GetLocalized();
                statusAnimation.Stop(
                    "Settings_UpdaterErrorContent".GetLocalizedFormat(ex.Message)
                );

                SetStartupPreferenceVisibility(checkOnStartup, isVisible: true);
                ResetProgressUi(progressBar, progressText);
                SetDialogButtons(
                    dialog,
                    primaryText: checkForUpdatesLabel,
                    isPrimaryEnabled: true,
                    closeText: closeLabel
                );
            }
        }

        async Task StartManualUpdateAsync()
        {
            if (availableRelease is null)
            {
                return;
            }

            try
            {
                await PersistStartupPreferenceAsync(checkOnStartup);
                hasPersistedStartupPreference = true;

                isDownloading = true;
                downloadCts = ReplaceTokenSource(downloadCts, cancellationToken);

                _logger.LogInformation(
                    "Update installation started: version {Version}",
                    availableRelease.LatestVersion?.ToString() ?? availableRelease.TagName
                );

                ShowInstallingProgress(progressBar, progressText);
                SetStartupPreferenceVisibility(checkOnStartup, isVisible: false);
                SetDialogButtons(
                    dialog,
                    primaryText: dialog.PrimaryButtonText,
                    isPrimaryEnabled: false,
                    closeText: cancelLabel
                );

                dialog.Title = "Settings_UpdaterInstallingTitle".GetLocalized();
                statusAnimation.Start("Status_Installing".GetLocalized());

                var progress = CreateProgressReporter(progressBar, progressText);
                await _gitHubUpdaterService.StartUpdateAsync(
                    availableRelease,
                    progress,
                    downloadCts.Token
                );
                Application.Current.Exit();
            }
            catch (OperationCanceledException)
            {
                if (cancellationToken.IsCancellationRequested)
                {
                    return;
                }

                isDownloading = false;
                downloadCts?.Dispose();
                downloadCts = null;
                _logger.LogInformation("Update installation canceled by user");

                ResetProgressUi(progressBar, progressText);

                if (availableRelease is not null)
                {
                    SetUpdateAvailableState(availableRelease);
                }
                else
                {
                    SetCheckActionState();
                }
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Update installation failed");

                isDownloading = false;
                downloadCts?.Dispose();
                downloadCts = null;

                dialog.Title = "Settings_UpdaterErrorTitle".GetLocalized();
                statusAnimation.Stop(
                    "Settings_UpdaterErrorContent".GetLocalizedFormat(ex.Message)
                );

                SetStartupPreferenceVisibility(checkOnStartup, isVisible: true);
                ResetProgressUi(progressBar, progressText);
                SetDialogButtons(
                    dialog,
                    primaryText: checkForUpdatesLabel,
                    isPrimaryEnabled: true,
                    closeText: closeLabel
                );
                availableRelease = null;
            }
        }

        dialog.Closing += (_, args) =>
        {
            if (isDownloading)
            {
                args.Cancel = true;
                downloadCts?.Cancel();
                return;
            }

            isClosing = true;
            downloadCts?.Cancel();
            statusAnimation.Stop();
        };

        dialog.PrimaryButtonClick += (sender, args) =>
        {
            args.Cancel = true;

            if (isChecking || isDownloading)
            {
                return;
            }

            if (availableRelease is null)
            {
                _ = StartManualCheckAsync();
                return;
            }

            _ = StartManualUpdateAsync();
        };

        Task? checkTask = null;
        if (startCheckImmediately)
        {
            checkTask = StartManualCheckAsync();
        }
        else
        {
            dialog.Title = initialTitle ?? "Settings_UpdaterCheckingTitle".GetLocalized();
            SetCheckActionState(initialStatusMessage);
        }

        await dialog.ShowAsync();

        isClosing = true;
        checkCts?.Cancel();
        downloadCts?.Cancel();

        if (checkTask is not null)
        {
            try
            {
                await checkTask;
            }
            catch
            {
            }
        }

        checkCts?.Dispose();
        downloadCts?.Dispose();

        if (!hasPersistedStartupPreference)
        {
            await PersistStartupPreferenceAsync(checkOnStartup);
        }
    }

    public async Task CheckForUpdatesOnStartupAsync(
        XamlRoot xamlRoot,
        CancellationToken cancellationToken = default
    )
    {
        var shouldCheck = await GetCheckOnStartupEnabledAsync();
        if (!shouldCheck)
        {
            return;
        }

        // Throttle: skip the GitHub request when a check succeeded within the last 24h,
        // so every launch doesn't pay a network round trip (and a re-prompt for a release
        // the user already dismissed).
        try
        {
            var lastChecked = await _localSettingsService.ReadSettingAsync<DateTimeOffset?>(
                LastUpdateCheckKey
            );
            if (lastChecked.HasValue)
            {
                var elapsed = DateTimeOffset.UtcNow - lastChecked.Value;
                // elapsed < 0 means the clock moved backwards; don't let that suppress checks.
                if (elapsed >= TimeSpan.Zero && elapsed < StartupCheckInterval)
                {
                    return;
                }
            }
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Failed to read last update check timestamp");
        }

        try
        {
            var release = await GitHubUpdaterService.GetLatestReleaseAsync(cancellationToken);

            // Persist only after a SUCCESSFUL check so offline/failed launches retry
            // (silently) on the next launch instead of going dark for 24h.
            try
            {
                await _localSettingsService.SaveSettingAsync(
                    LastUpdateCheckKey,
                    DateTimeOffset.UtcNow
                );
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Failed to persist last update check timestamp");
            }

            if (release.IsUpToDate)
            {
                return;
            }

            _logger.LogInformation(
                "Update available on startup: version {Version}",
                release.LatestVersion?.ToString() ?? release.TagName
            );
            await ShowAvailableUpdateDialogAsync(release, xamlRoot, cancellationToken);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            return;
        }
        catch (Exception ex)
        {
            // Startup check is best-effort: never interrupt launch with a modal error
            // (offline, GitHub rate-limit/outage, request timeout). The manual check from
            // Settings still surfaces errors in its own dialog.
            _logger.LogWarning(ex, "Startup update check failed");
        }
    }

    private async Task ShowAvailableUpdateDialogAsync(
        GitHubReleaseInfo release,
        XamlRoot xamlRoot,
        CancellationToken cancellationToken
    )
    {
        var latestLabel = release.LatestVersion?.ToString() ?? release.TagName;
        var confirmMessage = "Settings_UpdaterConfirmContent".GetLocalizedFormat(latestLabel);
        if (!string.IsNullOrWhiteSpace(release.Notes))
        {
            confirmMessage += "\n\n" + release.Notes.Trim();
        }

        var dialogContent = new UpdateDialogContent();
        var messageTextBlock = dialogContent.StatusMessageTextBlockControl;
        var checkOnStartup = dialogContent.StartupPreferenceCheckBoxControl;
        var progressBar = dialogContent.StatusProgressBarControl;
        var progressText = dialogContent.StatusProgressTextBlockControl;

        messageTextBlock.Text = confirmMessage;
        checkOnStartup.IsChecked = await GetCheckOnStartupEnabledAsync();

        var closeLabel = "Settings_UpdaterDialogClose".GetLocalized();
        var cancelLabel = "Settings_UpdaterDialogCancel".GetLocalized();

        var dialog = new ContentDialog
        {
            Title = BuildUpdateHeader(latestLabel, release.CurrentVersion?.ToString()),
            Content = dialogContent,
            PrimaryButtonText = "Update_InstallNow".GetLocalized(),
            CloseButtonText = "Update_Later".GetLocalized(),
            DefaultButton = ContentDialogButton.Primary,
            XamlRoot = xamlRoot,
        };
        ApplyLzDialogStyle(dialog);

        using var statusAnimation = new StatusAnimationController(
            dialogContent,
            messageTextBlock
        );

        var hasPersistedStartupPreference = false;
        var isDownloading = false;
        CancellationTokenSource? downloadCts = null;

        async Task StartStartupUpdateAsync()
        {
            try
            {
                await PersistStartupPreferenceAsync(checkOnStartup);
                hasPersistedStartupPreference = true;

                isDownloading = true;
                downloadCts = ReplaceTokenSource(downloadCts, cancellationToken);

                _logger.LogInformation(
                    "Update installation started (startup): version {Version}",
                    release.LatestVersion?.ToString() ?? release.TagName
                );

                ShowInstallingProgress(progressBar, progressText);
                SetStartupPreferenceVisibility(checkOnStartup, isVisible: false);
                SetDialogButtons(
                    dialog,
                    primaryText: dialog.PrimaryButtonText,
                    isPrimaryEnabled: false,
                    closeText: cancelLabel
                );

                dialog.Title = "Settings_UpdaterInstallingTitle".GetLocalized();
                statusAnimation.Start("Status_Installing".GetLocalized());

                var progress = CreateProgressReporter(progressBar, progressText);
                await _gitHubUpdaterService.StartUpdateAsync(release, progress, downloadCts.Token);
                Application.Current.Exit();
            }
            catch (OperationCanceledException)
            {
                if (cancellationToken.IsCancellationRequested)
                {
                    return;
                }

                isDownloading = false;
                downloadCts?.Dispose();
                downloadCts = null;
                _logger.LogInformation("Update installation canceled by user (startup)");

                ResetProgressUi(progressBar, progressText);
                SetStartupPreferenceVisibility(checkOnStartup, isVisible: true);
                SetDialogButtons(
                    dialog,
                    primaryText: dialog.PrimaryButtonText,
                    isPrimaryEnabled: true,
                    closeText: closeLabel
                );
                statusAnimation.Stop(confirmMessage);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Update installation failed");

                isDownloading = false;
                downloadCts?.Dispose();
                downloadCts = null;

                dialog.Title = "Settings_UpdaterErrorTitle".GetLocalized();
                statusAnimation.Stop(
                    "Settings_UpdaterErrorContent".GetLocalizedFormat(ex.Message)
                );

                SetStartupPreferenceVisibility(checkOnStartup, isVisible: true);
                ResetProgressUi(progressBar, progressText);
                SetDialogButtons(
                    dialog,
                    primaryText: dialog.PrimaryButtonText,
                    isPrimaryEnabled: true,
                    closeText: closeLabel
                );
            }
        }

        dialog.Closing += (_, args) =>
        {
            if (isDownloading)
            {
                args.Cancel = true;
                downloadCts?.Cancel();
                return;
            }

            statusAnimation.Stop();
        };

        dialog.PrimaryButtonClick += (sender, args) =>
        {
            args.Cancel = true;

            if (isDownloading)
            {
                return;
            }

            _ = StartStartupUpdateAsync();
        };

        await dialog.ShowAsync();

        downloadCts?.Cancel();
        downloadCts?.Dispose();

        if (!hasPersistedStartupPreference)
        {
            await PersistStartupPreferenceAsync(checkOnStartup);
        }
    }

    private static string GetLocalizedOrDefault(string key, string fallback)
    {
        var localized = key.GetLocalized();
        return string.IsNullOrWhiteSpace(localized) ? fallback : localized;
    }

    private static CancellationTokenSource ReplaceTokenSource(
        CancellationTokenSource? existing,
        CancellationToken cancellationToken
    )
    {
        existing?.Cancel();
        existing?.Dispose();
        return CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
    }

    private static void SetStartupPreferenceVisibility(CheckBox checkOnStartup, bool isVisible)
    {
        checkOnStartup.Visibility = isVisible ? Visibility.Visible : Visibility.Collapsed;
        checkOnStartup.IsEnabled = isVisible;
    }

    private static void ShowCheckingProgress(ProgressBar progressBar, TextBlock progressText)
    {
        progressBar.IsIndeterminate = true;
        progressBar.Value = 0;
        progressBar.Visibility = Visibility.Visible;
        progressText.Visibility = Visibility.Collapsed;
    }

    private static void ShowInstallingProgress(ProgressBar progressBar, TextBlock progressText)
    {
        progressBar.IsIndeterminate = false;
        progressBar.Value = 0;
        progressBar.Visibility = Visibility.Visible;
        progressText.Visibility = Visibility.Visible;
        progressText.Text = "0%";
    }

    private static void ResetProgressUi(ProgressBar progressBar, TextBlock progressText)
    {
        progressBar.Visibility = Visibility.Collapsed;
        progressText.Visibility = Visibility.Collapsed;
        progressBar.Value = 0;
    }

    private static void SetDialogButtons(
        ContentDialog dialog,
        string primaryText,
        bool isPrimaryEnabled,
        string closeText
    )
    {
        dialog.PrimaryButtonText = primaryText;
        dialog.IsPrimaryButtonEnabled = isPrimaryEnabled;
        dialog.IsSecondaryButtonEnabled = true;
        dialog.CloseButtonText = closeText;
    }

    private static IProgress<double> CreateProgressReporter(
        ProgressBar progressBar,
        TextBlock progressText
    )
    {
        return new Progress<double>(value =>
        {
            var percent = (int)Math.Round(value * 100);
            progressBar.Value = percent;
            progressText.Text = "Settings_UpdaterProgressPercent".GetLocalizedFormat(percent);
        });
    }

    private async Task PersistStartupPreferenceAsync(CheckBox checkOnStartup)
    {
        var enabled = checkOnStartup.IsChecked != false;
        await _localSettingsService.SaveSettingAsync(CheckUpdatesOnStartupKey, enabled);
    }

    // (LollozzOS) finestra piena e scura (niente trasparenza sbiadita), pulsante principale viola
    internal static void ApplyLzDialogStyle(ContentDialog dialog)
    {
        dialog.Background = new Microsoft.UI.Xaml.Media.SolidColorBrush(Windows.UI.Color.FromArgb(255, 0x12, 0x10, 0x18));
        dialog.BorderBrush = new Microsoft.UI.Xaml.Media.SolidColorBrush(Windows.UI.Color.FromArgb(255, 0x3A, 0x2A, 0x5C));
        dialog.BorderThickness = new Thickness(1);
        dialog.CornerRadius = new CornerRadius(18);
        dialog.RequestedTheme = ElementTheme.Dark;

        var primary = new Style(typeof(Button));
        primary.Setters.Add(new Setter(Control.BackgroundProperty, Application.Current.Resources["LzInstallBrush"]));
        primary.Setters.Add(new Setter(Control.ForegroundProperty, new Microsoft.UI.Xaml.Media.SolidColorBrush(Microsoft.UI.Colors.White)));
        primary.Setters.Add(new Setter(Control.BorderThicknessProperty, new Thickness(0)));
        primary.Setters.Add(new Setter(Control.CornerRadiusProperty, new CornerRadius(18)));
        primary.Setters.Add(new Setter(Control.FontWeightProperty, Microsoft.UI.Text.FontWeights.SemiBold));
        primary.Setters.Add(new Setter(FrameworkElement.HeightProperty, 40d));
        primary.Setters.Add(new Setter(FrameworkElement.HorizontalAlignmentProperty, HorizontalAlignment.Stretch));
        dialog.PrimaryButtonStyle = primary;

        var close = new Style(typeof(Button));
        close.Setters.Add(new Setter(Control.BackgroundProperty, new Microsoft.UI.Xaml.Media.SolidColorBrush(Windows.UI.Color.FromArgb(255, 0x1D, 0x19, 0x28))));
        close.Setters.Add(new Setter(Control.BorderBrushProperty, new Microsoft.UI.Xaml.Media.SolidColorBrush(Windows.UI.Color.FromArgb(255, 0x2E, 0x26, 0x42))));
        close.Setters.Add(new Setter(Control.CornerRadiusProperty, new CornerRadius(18)));
        close.Setters.Add(new Setter(FrameworkElement.HeightProperty, 40d));
        close.Setters.Add(new Setter(FrameworkElement.HorizontalAlignmentProperty, HorizontalAlignment.Stretch));
        dialog.CloseButtonStyle = close;
    }

    // (LollozzOS) intestazione del pop-up di aggiornamento: icona + sfumatura viola
    private static UIElement BuildUpdateHeader(string latest, string? current)
    {
        // (LollozzOS) icona nitida: PNG 256 px su riquadro scuro (prima era l'.ico sulla sfumatura, sbiadito)
        var iconImage = new Microsoft.UI.Xaml.Controls.Image
        {
            Width = 48,
            Height = 48,
            Stretch = Microsoft.UI.Xaml.Media.Stretch.Uniform,
            Source = new Microsoft.UI.Xaml.Media.Imaging.BitmapImage(
                new Uri(Path.Combine(AppContext.BaseDirectory, "Assets", "LollozzOSStore.png"))
            )
            {
                DecodePixelWidth = 96,
            },
        };
        var icon = new Border
        {
            Width = 64,
            Height = 64,
            CornerRadius = new CornerRadius(16),
            Background = new Microsoft.UI.Xaml.Media.SolidColorBrush(Windows.UI.Color.FromArgb(255, 0x12, 0x10, 0x18)),
            BorderBrush = new Microsoft.UI.Xaml.Media.SolidColorBrush(Windows.UI.Color.FromArgb(0x66, 0xFF, 0xFF, 0xFF)),
            BorderThickness = new Thickness(1),
            Child = iconImage,
        };
        var title = new TextBlock
        {
            Text = "Settings_UpdaterConfirmTitle".GetLocalized(),
            FontSize = 22,
            FontWeight = Microsoft.UI.Text.FontWeights.Bold,
            Foreground = new Microsoft.UI.Xaml.Media.SolidColorBrush(Microsoft.UI.Colors.White),
        };
        var sub = new TextBlock
        {
            Text = "Update_Versions".GetLocalizedFormat(latest, current ?? "?"),
            FontSize = 13,
            Foreground = new Microsoft.UI.Xaml.Media.SolidColorBrush(
                Windows.UI.Color.FromArgb(255, 0xD7, 0xC4, 0xFF)
            ),
        };
        var texts = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Spacing = 2 };
        texts.Children.Add(title);
        texts.Children.Add(sub);
        var row = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 16 };
        row.Children.Add(icon);
        row.Children.Add(texts);

        var brush = new Microsoft.UI.Xaml.Media.LinearGradientBrush
        {
            StartPoint = new Windows.Foundation.Point(0, 0),
            EndPoint = new Windows.Foundation.Point(1, 1),
        };
        brush.GradientStops.Add(new Microsoft.UI.Xaml.Media.GradientStop { Offset = 0, Color = Windows.UI.Color.FromArgb(255, 0x8A, 0x3D, 0xFF) });
        brush.GradientStops.Add(new Microsoft.UI.Xaml.Media.GradientStop { Offset = 1, Color = Windows.UI.Color.FromArgb(255, 0x2A, 0x0C, 0x63) });

        return new Border
        {
            Background = brush,
            CornerRadius = new CornerRadius(14),
            Padding = new Thickness(18),
            Child = row,
        };
    }

    private async Task<bool> GetCheckOnStartupEnabledAsync()
    {
        try
        {
            var value = await _localSettingsService.ReadSettingAsync<bool?>(CheckUpdatesOnStartupKey);
            if (value.HasValue)
            {
                return value.Value;
            }

            await _localSettingsService.SaveSettingAsync(CheckUpdatesOnStartupKey, true);
            return true;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to read startup check setting");
            return true;
        }
    }

    private sealed partial class StatusAnimationController : IDisposable
    {
        private readonly UIUpdateService _statusAnimationService;
        private readonly TextBlock _messageTextBlock;

        public StatusAnimationController(UpdateDialogContent dialogContent, TextBlock messageTextBlock)
        {
            _messageTextBlock = messageTextBlock;
            _statusAnimationService = new UIUpdateService(dialogContent.DispatcherQueue);
            _statusAnimationService.PropertyChanged += OnStatusAnimationPropertyChanged;
        }

        public void Start(string baseText)
        {
            var normalized = baseText.TrimEnd(' ', '.', '…');
            _statusAnimationService.StartStatusAnimation(
                string.IsNullOrWhiteSpace(normalized) ? baseText : normalized
            );
        }

        public void Stop(string? message = null)
        {
            _statusAnimationService.StopStatusAnimation();
            if (message is not null)
            {
                _messageTextBlock.Text = message;
            }
        }

        public void Dispose()
        {
            _statusAnimationService.StopStatusAnimation();
            _statusAnimationService.PropertyChanged -= OnStatusAnimationPropertyChanged;
        }

        private void OnStatusAnimationPropertyChanged(
            object? sender,
            System.ComponentModel.PropertyChangedEventArgs e
        )
        {
            if (e.PropertyName == nameof(UIUpdateService.StatusText))
            {
                _messageTextBlock.Text = _statusAnimationService.StatusText;
            }
        }
    }
}
