using FluentFlyout.Classes.Settings;
using FluentFlyout.Classes.Utils;
using FluentFlyout.Controls;
using FluentFlyoutWPF.Classes;
using FluentFlyoutWPF.Classes.Utils;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Media.Effects;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Windows.Media;
using Windows.Media.Control;
using static WindowsMediaController.MediaManager;

namespace FluentFlyoutWPF.Windows;

public class SourcesHubWindow : Window
{
    private static readonly NLog.Logger Logger = NLog.LogManager.GetCurrentClassLogger();
    private static bool IsSpanish => string.Equals(FluentFlyout.Classes.LocalizationManager.LanguageCode, "es", StringComparison.OrdinalIgnoreCase);
    private static string Tr(string es, string en) => IsSpanish ? es : en;
    private static readonly FontFamily FluentIconsFont = new("Segoe Fluent Icons");

    private static readonly Color BgWindow = Color.FromArgb(0xF5, 0x16, 0x16, 0x18);
    private static readonly Color BorderWindow = Color.FromArgb(0xFF, 0x2C, 0x2C, 0x30);
    private static readonly Color BgCardIdle = Color.FromArgb(0xFF, 0x20, 0x20, 0x23);
    private static readonly Color BgCardHover = Color.FromArgb(0xFF, 0x27, 0x27, 0x2B);
    private static readonly Color BgCardActive = Color.FromArgb(0xFF, 0x24, 0x25, 0x29);
    private static readonly Color BorderCardIdle = Color.FromArgb(0xFF, 0x2B, 0x2B, 0x30);
    private static Color BorderCardActive => LumiAccentPalette.CurrentBorderActive;
    private static readonly Color BgBtnIdle = Color.FromArgb(0xFF, 0x2B, 0x2B, 0x30);
    private static readonly Color BgBtnHover = Color.FromArgb(0xFF, 0x38, 0x38, 0x3E);
    private static Color CyanAccent => LumiAccentPalette.CurrentColor;
    private static Color TextOnCyan => LumiAccentPalette.CurrentTextOnAccent;
    private static Color AccentAlpha(byte alpha) { var c = CyanAccent; return Color.FromArgb(alpha, c.R, c.G, c.B); }
    private static string AccentHex { get { var c = CyanAccent; return $"#{c.R:X2}{c.G:X2}{c.B:X2}"; } }
    private static readonly Color TextPrimary = Color.FromRgb(0xF4, 0xF4, 0xF5);
    private static readonly Color TextSecondary = Color.FromRgb(0xA1, 0xA1, 0xAA);
    private static readonly Color TextMuted = Color.FromRgb(0x71, 0x71, 0x7A);
    private static readonly Color DividerColor = Color.FromArgb(0xFF, 0x27, 0x27, 0x2C);

    private static SourcesHubWindow? _instance;
    private static DateTime _lastClosedByDeactivateUtc = DateTime.MinValue;
    private bool _resyncAttemptedOnEmpty;
    private readonly MainWindow _mainWindow;
    private readonly double _anchorLeftDip;
    private readonly double _anchorBottomDip;

    private readonly StackPanel _mediaTabContainer;
    private readonly ScrollViewer _mixerTabContainer;
    private readonly StackPanel _mixerPanel;
    private readonly Border _mediaTabChip;
    private readonly TextBlock _mediaTabText;
    private readonly Border _mixerTabChip;
    private readonly TextBlock _mixerTabIcon;
    private readonly TextBlock _mixerTabText;
    private readonly Border _pinnedPill;
    private bool _isMixerTab;
    private Popup? _activeOptionsPopup;
    private DateTime _lastOptionsPopupClosedUtc = DateTime.MinValue;
    private UIElement? _lastOptionsPopupAnchor;
    private List<AudioMixerHelper.MixerDeviceSnapshot> _lastMixerDevices = [];
    private List<AudioMixerHelper.MixerCaptureSnapshot> _lastCaptureDevices = [];
    private Action<AudioMixerHelper.MixerCaptureSnapshot?>? _captureLiveUpdater;
    private SonarApiBridge.SonarRoutingState? _sonarRoutingState;
    private bool _sonarRoutingFetchInFlight;
    private bool _ytmQueueExpanded;
    private List<YtMusicApiBridge.QueueTrackItem> _cachedYtmQueue = [];
    private readonly Border _micFooterBtn;
    private readonly TextBlock _micFooterGlyph;

    private readonly StackPanel _listPanel;
    private readonly StackPanel _searchResultsPanel;
    private readonly ScrollViewer _searchResultsScroll;
    private readonly TextBox _searchBox;
    private readonly TextBlock _searchPlaceholder;
    private readonly Border _clearSearchBtn;
    private readonly Border _statusBanner;
    private readonly TextBlock _statusBannerText;
    private readonly Border _amongUsColorBar;
    private readonly Dictionary<string, Border> _amongUsColorDots = new(StringComparer.OrdinalIgnoreCase);
    private readonly TextBlock _countBadgeText;
    private readonly TextBlock _footerOutputText;
    private readonly Dictionary<string, (Border chip, TextBlock text)> _targetChips = new();
    private string _selectedSearchApp = "YTM";

    private readonly DispatcherTimer _refreshTimer;
    private bool _isDraggingSlider;
    private bool _suppressDeactivateClose;
    private bool _isClosed;
    private bool _populateInFlight;
    private bool _mixerPopulateInFlight;
    private bool _pendingForcePopulate;
    private bool _pendingForceMixerPopulate;
    private bool _ytmStateFetched;
    private string? _cachedYtmRepeatMode;
    private bool? _cachedYtmShuffle;
    private string _lastStructureSignature = string.Empty;
    private string _lastMixerSignature = string.Empty;
    private readonly List<Action> _liveUpdaters = new();
    private readonly List<Action<Dictionary<string, AudioMixerHelper.MixerDeviceSnapshot>>> _mixerLiveUpdaters = new();
    private readonly Dictionary<string, BitmapImage> _thumbCache = new();
    private readonly object _thumbCacheLock = new();
    private readonly Style? _slimSliderStyle;

    public static void Toggle(MainWindow mainWindow, double anchorLeftDip, double taskbarTopDip, bool openMixerTab = false)
    {
        try
        {
            if (_instance != null && _instance.IsVisible)
            {
                if (_instance._isMixerTab != openMixerTab)
                {
                    _instance.SwitchTab(isMixer: openMixerTab);
                    _instance.Activate();
                    return;
                }
                _instance.Close();
                _instance = null;
                return;
            }

            if ((DateTime.UtcNow - _lastClosedByDeactivateUtc).TotalMilliseconds < 320)
                return;

            _instance?.Close();
            double bottomAnchor = taskbarTopDip - 8;
            var hub = new SourcesHubWindow(mainWindow, Math.Max(8, anchorLeftDip), bottomAnchor);
            _instance = hub;
            hub._suppressDeactivateClose = true;
            hub.Populate(forceRebuild: true);
            if (openMixerTab)
                hub.SwitchTab(isMixer: true);
            hub.Show();
            if (!hub._isClosed)
            {
                hub.RepositionAboveTaskbar();
                try
                {
                    var hwnd = new System.Windows.Interop.WindowInteropHelper(hub).Handle;
                    if (hwnd != IntPtr.Zero)
                        FluentFlyout.Classes.NativeMethods.SetForegroundWindow(hwnd);
                }
                catch { }
                hub.Activate();
                // Keep deactivate-close suppressed briefly (450ms) so pressing Win over a fullscreen game
                // and clicking the taskbar widget doesn't immediately dismiss the hub when Start Menu closes.
                _ = Task.Delay(450).ContinueWith(_ =>
                {
                    if (hub._isClosed) return;
                    hub.Dispatcher.BeginInvoke(DispatcherPriority.Background, new Action(() =>
                    {
                        if (!hub._isClosed && hub._activeOptionsPopup == null)
                            hub._suppressDeactivateClose = false;
                    }));
                });
            }
        }
        catch (Exception ex)
        {
            Logger.Error(ex, "SourcesHubWindow.Toggle failed");
            try { _instance?.Close(); } catch { }
            _instance = null;
        }
    }

    public static void RefreshIfOpen()
    {
        _instance?.Dispatcher.BeginInvoke(() => _instance?.Populate(forceRebuild: true));
    }

    public static void ReopenIfOpen()
    {
        var cur = _instance;
        if (cur == null || !cur.IsVisible) return;
        cur.Dispatcher.BeginInvoke(() =>
        {
            if (_instance != cur || !cur.IsVisible) return;
            var mw = cur._mainWindow;
            double anchorL = cur._anchorLeftDip;
            double taskbarTop = cur._anchorBottomDip + 8;
            bool wasMixer = cur._isMixerTab;
            bool colorBarOpen = cur._amongUsColorBar.Visibility == Visibility.Visible;
            cur._suppressDeactivateClose = true;
            cur.Close();
            _instance = null;
            _lastClosedByDeactivateUtc = DateTime.MinValue;
            Toggle(mw, anchorL, taskbarTop, wasMixer);
            if (colorBarOpen && _instance != null)
            {
                _instance._amongUsColorBar.Visibility = Visibility.Visible;
                _instance.RepositionAboveTaskbar();
            }
        });
    }

    private void RepositionAboveTaskbar()
    {
        var wa = SystemParameters.WorkArea;
        double w = ActualWidth > 10 ? ActualWidth : Width;
        double h = ActualHeight > 10 ? ActualHeight : DesiredSize.Height;
        double targetLeft = Math.Clamp(_anchorLeftDip, wa.Left + 8, Math.Max(wa.Left + 8, wa.Right - w - 8));
        double targetTop = Math.Clamp(_anchorBottomDip - h, wa.Top + 8, Math.Max(wa.Top + 8, wa.Bottom - h - 8));
        if (double.IsNaN(Left) || Math.Abs(Left - targetLeft) >= 1.0)
            Left = targetLeft;
        if (double.IsNaN(Top) || Math.Abs(Top - targetTop) >= 1.0)
            Top = targetTop;
    }

    private SourcesHubWindow(MainWindow mainWindow, double anchorLeftDip, double anchorBottomDip)
    {
        _mainWindow = mainWindow;
        _anchorLeftDip = anchorLeftDip;
        _anchorBottomDip = anchorBottomDip;

        Width = 438;
        SizeToContent = SizeToContent.Height;
        MaxHeight = 580;
        WindowStyle = WindowStyle.None;
        AllowsTransparency = true;
        Background = Brushes.Transparent;
        ResizeMode = ResizeMode.NoResize;
        ShowInTaskbar = false;
        Topmost = true;
        FontFamily = new FontFamily("Segoe UI Variable Text, Segoe UI Variable, Segoe UI");

        ApplySlimScrollBarResource();
        _slimSliderStyle = BuildSlimSliderStyle();

        SizeChanged += (_, _) => RepositionAboveTaskbar();

        var rootBorder = new Border
        {
            CornerRadius = new CornerRadius(12),
            Background = new SolidColorBrush(BgWindow),
            BorderBrush = new SolidColorBrush(BorderWindow),
            BorderThickness = new Thickness(1),
            Margin = new Thickness(6),
            Padding = new Thickness(16, 14, 16, 12),
            Effect = new DropShadowEffect
            {
                BlurRadius = 20,
                ShadowDepth = 4,
                Opacity = 0.7,
                Color = Colors.Black
            }
        };

        var mainStack = new StackPanel { Orientation = Orientation.Vertical };

        var headerGrid = new Grid { Margin = new Thickness(0, 0, 0, 10) };
        headerGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        headerGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

        var titleGroup = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
        var amongUsBtn = new Border
        {
            CornerRadius = new CornerRadius(7),
            Padding = new Thickness(3, 2, 3, 2),
            Margin = new Thickness(-2, 0, 6, 0),
            Background = Brushes.Transparent,
            BorderBrush = Brushes.Transparent,
            BorderThickness = new Thickness(1),
            Cursor = Cursors.Hand,
            VerticalAlignment = VerticalAlignment.Center,
            Visibility = SettingsManager.Current.LumiMascotEnabled ? Visibility.Visible : Visibility.Collapsed,
            ToolTip = Tr("Clic para personalizar a Lumi", "Click to customize Lumi"),
            Child = new AmongUsWalkerControl
            {
                Width = 26,
                Height = 26,
                ReactToAudio = true,
                VerticalAlignment = VerticalAlignment.Center
            }
        };
        amongUsBtn.MouseEnter += (_, _) =>
        {
            amongUsBtn.Background = new SolidColorBrush(BgBtnIdle);
            amongUsBtn.BorderBrush = new SolidColorBrush(BorderCardIdle);
        };
        amongUsBtn.MouseLeave += (_, _) =>
        {
            amongUsBtn.Background = Brushes.Transparent;
            amongUsBtn.BorderBrush = Brushes.Transparent;
        };
        titleGroup.Children.Add(amongUsBtn);
        titleGroup.Children.Add(new TextBlock
        {
            Text = Tr("Central de Audio", "Audio Hub"),
            FontSize = 13,
            FontWeight = FontWeights.SemiBold,
            Foreground = new SolidColorBrush(TextPrimary),
            VerticalAlignment = VerticalAlignment.Center
        });

        _countBadgeText = new TextBlock
        {
            Text = Tr("0 fuentes", "0 sources"),
            FontSize = 10,
            FontWeight = FontWeights.Medium,
            Foreground = new SolidColorBrush(TextSecondary)
        };
        titleGroup.Children.Add(new Border
        {
            CornerRadius = new CornerRadius(10),
            Background = new SolidColorBrush(Color.FromArgb(0xFF, 0x24, 0x24, 0x29)),
            Padding = new Thickness(7, 2, 7, 2),
            Margin = new Thickness(7, 1, 0, 0),
            VerticalAlignment = VerticalAlignment.Center,
            Child = _countBadgeText
        });

        var pinnedStack = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
        pinnedStack.Children.Add(MakeGlyph("\uE718", 9.5, CyanAccent));
        pinnedStack.Children.Add(new TextBlock
        {
            Text = Tr("Fijado en barra • Volver a Auto ×", "Pinned to taskbar • Auto Priority ×"),
            FontSize = 9.5,
            FontWeight = FontWeights.SemiBold,
            Foreground = new SolidColorBrush(CyanAccent),
            Margin = new Thickness(5, 0, 0, 0)
        });
        _pinnedPill = new Border
        {
            CornerRadius = new CornerRadius(10),
            Background = new SolidColorBrush(AccentAlpha(0x1E)),
            BorderBrush = new SolidColorBrush(AccentAlpha(0x66)),
            BorderThickness = new Thickness(1),
            Padding = new Thickness(8, 3, 9, 3),
            Margin = new Thickness(0, -2, 0, 8),
            HorizontalAlignment = HorizontalAlignment.Left,
            VerticalAlignment = VerticalAlignment.Center,
            Cursor = Cursors.Hand,
            Visibility = Visibility.Collapsed,
            ToolTip = Tr("Volver a Prioridad Automática", "Return to Auto Priority"),
            Child = pinnedStack
        };
        _pinnedPill.PreviewMouseLeftButtonDown += (_, ev) =>
        {
            ev.Handled = true;
            _mainWindow.PinSession(null);
            Populate(forceRebuild: true);
        };

        Grid.SetColumn(titleGroup, 0);
        headerGrid.Children.Add(titleGroup);

        var tabHost = new Border
        {
            CornerRadius = new CornerRadius(8),
            Background = new SolidColorBrush(BgCardIdle),
            BorderBrush = new SolidColorBrush(BorderCardIdle),
            BorderThickness = new Thickness(1),
            Padding = new Thickness(2),
            VerticalAlignment = VerticalAlignment.Center,
            Visibility = SettingsManager.Current.LumiMixerEnabled ? Visibility.Visible : Visibility.Collapsed
        };
        var tabRow = new StackPanel { Orientation = Orientation.Horizontal };

        _mediaTabText = new TextBlock
        {
            Text = Tr("Multimedia", "Media"),
            FontSize = 10,
            FontWeight = FontWeights.SemiBold,
            Foreground = new SolidColorBrush(TextOnCyan),
            VerticalAlignment = VerticalAlignment.Center
        };
        _mediaTabChip = new Border
        {
            CornerRadius = new CornerRadius(6),
            Background = new SolidColorBrush(CyanAccent),
            Padding = new Thickness(8, 4, 8, 4),
            Cursor = Cursors.Hand,
            Child = _mediaTabText
        };
        _mediaTabChip.PreviewMouseLeftButtonDown += (_, ev) =>
        {
            ev.Handled = true;
            SwitchTab(isMixer: false);
        };

        var mixerChipStack = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
        _mixerTabIcon = MakeGlyph("\uE9E9", 10, TextSecondary);
        _mixerTabIcon.Margin = new Thickness(0, 0, 4, 0);
        _mixerTabText = new TextBlock
        {
            Text = Tr("Mezclador", "Mixer"),
            FontSize = 10,
            FontWeight = FontWeights.SemiBold,
            Foreground = new SolidColorBrush(TextSecondary),
            VerticalAlignment = VerticalAlignment.Center
        };
        mixerChipStack.Children.Add(_mixerTabIcon);
        mixerChipStack.Children.Add(_mixerTabText);
        _mixerTabChip = new Border
        {
            CornerRadius = new CornerRadius(6),
            Background = Brushes.Transparent,
            Padding = new Thickness(8, 4, 8, 4),
            Margin = new Thickness(2, 0, 0, 0),
            Cursor = Cursors.Hand,
            ToolTip = Tr("Mezclador por app y cambio de salida de audio", "Per-app mixer & audio output switcher"),
            Child = mixerChipStack
        };
        _mixerTabChip.PreviewMouseLeftButtonDown += (_, ev) =>
        {
            ev.Handled = true;
            SwitchTab(isMixer: true);
        };

        tabRow.Children.Add(_mediaTabChip);
        tabRow.Children.Add(_mixerTabChip);
        tabHost.Child = tabRow;
        Grid.SetColumn(tabHost, 1);
        headerGrid.Children.Add(tabHost);
        mainStack.Children.Add(headerGrid);
        mainStack.Children.Add(_pinnedPill);

        var colorBarStack = new StackPanel { Orientation = Orientation.Vertical };
        var colorBarHeader = new Grid { Margin = new Thickness(0, 0, 0, 6) };
        colorBarHeader.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        colorBarHeader.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        colorBarHeader.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        colorBarHeader.Children.Add(new TextBlock
        {
            Text = Tr("Color de Lumi", "Lumi Color"),
            FontSize = 10.5,
            FontWeight = FontWeights.SemiBold,
            Foreground = new SolidColorBrush(TextSecondary),
            VerticalAlignment = VerticalAlignment.Center
        });

        var hpIcon = MakeGlyph("\uE7F6", 10, CyanAccent);
        hpIcon.Margin = new Thickness(0, 0, 4, 0);
        var hpLabel = new TextBlock
        {
            Text = Tr("Audífonos", "Headphones"),
            FontSize = 9.5,
            FontWeight = FontWeights.SemiBold,
            VerticalAlignment = VerticalAlignment.Center
        };
        var hpStack = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
        hpStack.Children.Add(hpIcon);
        hpStack.Children.Add(hpLabel);
        var hpToggleBtn = new Border
        {
            CornerRadius = new CornerRadius(5),
            Padding = new Thickness(6, 2, 7, 2),
            Margin = new Thickness(0, 0, 6, 0),
            BorderThickness = new Thickness(1),
            Cursor = Cursors.Hand,
            VerticalAlignment = VerticalAlignment.Center,
            ToolTip = Tr("Mostrar u ocultar audífonos en Lumi", "Show or hide Lumi's headphones"),
            Child = hpStack
        };
        void RefreshHpToggleStyle()
        {
            bool on = AmongUsWalkerControl.CurrentHeadphonesEnabled;
            hpToggleBtn.Background = new SolidColorBrush(on ? CyanAccent : BgBtnIdle);
            hpToggleBtn.BorderBrush = new SolidColorBrush(on ? CyanAccent : BorderCardIdle);
            var fg = on ? TextOnCyan : TextSecondary;
            hpIcon.Foreground = new SolidColorBrush(fg);
            hpLabel.Foreground = new SolidColorBrush(fg);
        }
        RefreshHpToggleStyle();
        hpToggleBtn.PreviewMouseLeftButtonDown += (_, ev) =>
        {
            ev.Handled = true;
            AmongUsWalkerControl.SetGlobalHeadphones(!AmongUsWalkerControl.CurrentHeadphonesEnabled);
            RefreshHpToggleStyle();
        };
        Grid.SetColumn(hpToggleBtn, 1);
        colorBarHeader.Children.Add(hpToggleBtn);

        var closeColorBarBtn = new Border
        {
            Width = 20,
            Height = 20,
            CornerRadius = new CornerRadius(5),
            Background = Brushes.Transparent,
            Cursor = Cursors.Hand,
            ToolTip = Tr("Cerrar selector de color", "Close color picker"),
            Child = MakeGlyph("\uE711", 9.5, TextSecondary)
        };
        closeColorBarBtn.MouseEnter += (_, _) => closeColorBarBtn.Background = new SolidColorBrush(BgBtnHover);
        closeColorBarBtn.MouseLeave += (_, _) => closeColorBarBtn.Background = Brushes.Transparent;
        Grid.SetColumn(closeColorBarBtn, 2);
        colorBarHeader.Children.Add(closeColorBarBtn);
        colorBarStack.Children.Add(colorBarHeader);

        var colorWrap = new WrapPanel
        {
            Orientation = Orientation.Horizontal,
            HorizontalAlignment = HorizontalAlignment.Left
        };
        foreach (var preset in AmongUsWalkerControl.ColorPresets)
        {
            var capturedPreset = preset;
            var dotFill = new Border
            {
                Width = 18,
                Height = 18,
                CornerRadius = new CornerRadius(9),
                Background = new SolidColorBrush(capturedPreset.Body),
                BorderBrush = new SolidColorBrush(Color.FromArgb(0x88, 0x0A, 0x0C, 0x10)),
                BorderThickness = new Thickness(1)
            };
            var dotRing = new Border
            {
                Width = 24,
                Height = 24,
                CornerRadius = new CornerRadius(12),
                Padding = new Thickness(1),
                Margin = new Thickness(0, 0, 6, 4),
                BorderThickness = new Thickness(2),
                Cursor = Cursors.Hand,
                ToolTip = capturedPreset.DisplayName,
                Child = dotFill
            };
            dotRing.PreviewMouseLeftButtonDown += (_, ev) =>
            {
                ev.Handled = true;
                AmongUsWalkerControl.SetGlobalColor(capturedPreset.Id);
                UpdateAmongUsColorDotSelection(capturedPreset.Id);
            };
            _amongUsColorDots[capturedPreset.Id] = dotRing;
            colorWrap.Children.Add(dotRing);
        }
        colorBarStack.Children.Add(colorWrap);

        // Accent Color Preset Swatches (live theme accent for Hub, sliders, progress bar & visualizer)
        colorBarStack.Children.Add(new Border
        {
            Height = 1,
            Background = new SolidColorBrush(DividerColor),
            Margin = new Thickness(0, 4, 0, 6)
        });
        colorBarStack.Children.Add(new TextBlock
        {
            Text = Tr("Color de acento", "Accent Color"),
            FontSize = 10.5,
            FontWeight = FontWeights.SemiBold,
            Foreground = new SolidColorBrush(TextSecondary),
            Margin = new Thickness(0, 0, 0, 5)
        });
        var accentWrap = new WrapPanel
        {
            Orientation = Orientation.Horizontal,
            HorizontalAlignment = HorizontalAlignment.Left
        };
        string currentAccentId = LumiAccentPalette.Current.Id;
        foreach (var acc in LumiAccentPalette.Presets)
        {
            var capturedAcc = acc;
            bool isSelectedAcc = string.Equals(currentAccentId, capturedAcc.Id, StringComparison.OrdinalIgnoreCase);
            var accFill = new Border
            {
                Width = 18,
                Height = 18,
                CornerRadius = new CornerRadius(9),
                Background = new SolidColorBrush(capturedAcc.Accent),
                BorderBrush = new SolidColorBrush(Color.FromArgb(0x88, 0x0A, 0x0C, 0x10)),
                BorderThickness = new Thickness(1)
            };
            var accRing = new Border
            {
                Width = 24,
                Height = 24,
                CornerRadius = new CornerRadius(12),
                Padding = new Thickness(1),
                Margin = new Thickness(0, 0, 6, 4),
                BorderThickness = new Thickness(2),
                BorderBrush = isSelectedAcc ? new SolidColorBrush(Colors.White) : Brushes.Transparent,
                Cursor = Cursors.Hand,
                ToolTip = LumiAccentPalette.GetLocalizedName(capturedAcc.Id, IsSpanish),
                Child = accFill
            };
            accRing.PreviewMouseLeftButtonDown += (_, ev) =>
            {
                ev.Handled = true;
                LumiAccentPalette.SetGlobalAccent(capturedAcc.Id);
            };
            accentWrap.Children.Add(accRing);
        }
        colorBarStack.Children.Add(accentWrap);

        _amongUsColorBar = new Border
        {
            CornerRadius = new CornerRadius(8),
            Background = new SolidColorBrush(BgCardIdle),
            BorderBrush = new SolidColorBrush(BorderCardIdle),
            BorderThickness = new Thickness(1),
            Padding = new Thickness(10, 8, 10, 5),
            Margin = new Thickness(0, 0, 0, 8),
            Visibility = Visibility.Collapsed,
            Child = colorBarStack
        };
        UpdateAmongUsColorDotSelection(AmongUsWalkerControl.CurrentColorId);
        mainStack.Children.Add(_amongUsColorBar);

        amongUsBtn.PreviewMouseLeftButtonDown += (_, ev) =>
        {
            ev.Handled = true;
            _amongUsColorBar.Visibility = _amongUsColorBar.Visibility == Visibility.Visible
                ? Visibility.Collapsed
                : Visibility.Visible;
            UpdateAmongUsColorDotSelection(AmongUsWalkerControl.CurrentColorId);
            RepositionAboveTaskbar();
        };
        closeColorBarBtn.PreviewMouseLeftButtonDown += (_, ev) =>
        {
            ev.Handled = true;
            _amongUsColorBar.Visibility = Visibility.Collapsed;
            RepositionAboveTaskbar();
        };

        _mediaTabContainer = new StackPanel { Orientation = Orientation.Vertical };
        var searchBorder = new Border
        {
            CornerRadius = new CornerRadius(8),
            Background = new SolidColorBrush(BgCardIdle),
            BorderBrush = new SolidColorBrush(Color.FromArgb(0xFF, 0x2F, 0x2F, 0x35)),
            BorderThickness = new Thickness(1),
            Padding = new Thickness(10, 6, 7, 6),
            Margin = new Thickness(0, 0, 0, 8),
            Visibility = SettingsManager.Current.LumiSearchAndQueueEnabled ? Visibility.Visible : Visibility.Collapsed
        };

        var searchRow = new Grid();
        searchRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        searchRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        searchRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        searchRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

        var searchGlyph = MakeGlyph("\uE721", 12.5, CyanAccent);
        searchGlyph.Margin = new Thickness(0, 0, 8, 0);
        Grid.SetColumn(searchGlyph, 0);
        searchRow.Children.Add(searchGlyph);

        var cleanTemplate = BuildCleanTextBoxTemplate();
        _searchBox = new TextBox
        {
            Template = cleanTemplate,
            Background = Brushes.Transparent,
            BorderThickness = new Thickness(0),
            Padding = new Thickness(0),
            Margin = new Thickness(0),
            Foreground = new SolidColorBrush(TextPrimary),
            CaretBrush = new SolidColorBrush(CyanAccent),
            FontSize = 11.5,
            VerticalAlignment = VerticalAlignment.Center,
            VerticalContentAlignment = VerticalAlignment.Center,
            Text = ""
        };

        _searchPlaceholder = new TextBlock
        {
            Text = Tr("Buscar canción o artista en YTM...", "Search song or artist in YTM..."),
            FontSize = 11.5,
            Foreground = new SolidColorBrush(TextMuted),
            VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(0),
            IsHitTestVisible = false
        };

        _clearSearchBtn = new Border
        {
            Width = 20,
            Height = 20,
            CornerRadius = new CornerRadius(5),
            Background = Brushes.Transparent,
            Cursor = Cursors.Hand,
            Visibility = Visibility.Collapsed,
            Margin = new Thickness(2, 0, 4, 0),
            VerticalAlignment = VerticalAlignment.Center,
            ToolTip = Tr("Limpiar búsqueda", "Clear search"),
            Child = MakeGlyph("\uE711", 9.5, TextSecondary)
        };
        _clearSearchBtn.PreviewMouseLeftButtonDown += (_, ev) =>
        {
            ev.Handled = true;
            _searchBox.Text = "";
            HideStatusBanner();
        };
        Grid.SetColumn(_clearSearchBtn, 2);
        searchRow.Children.Add(_clearSearchBtn);

        _searchResultsPanel = new StackPanel
        {
            Orientation = Orientation.Vertical,
            Margin = new Thickness(0, 0, 10, 0)
        };
        _searchResultsScroll = new ScrollViewer
        {
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
            HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
            MaxHeight = 215,
            Visibility = Visibility.Collapsed,
            Margin = new Thickness(0, 0, 0, 10),
            Content = _searchResultsPanel
        };

        _searchBox.TextChanged += (_, _) =>
        {
            bool empty = string.IsNullOrEmpty(_searchBox.Text);
            _searchPlaceholder.Visibility = empty ? Visibility.Visible : Visibility.Collapsed;
            _clearSearchBtn.Visibility = empty ? Visibility.Collapsed : Visibility.Visible;
            if (string.IsNullOrWhiteSpace(_searchBox.Text))
            {
                _searchResultsPanel.Children.Clear();
                _searchResultsScroll.Visibility = Visibility.Collapsed;
            }
        };

        _searchBox.KeyDown += async (_, ke) =>
        {
            if (ke.Key == Key.Enter && !string.IsNullOrWhiteSpace(_searchBox.Text))
            {
                ke.Handled = true;
                await ExecuteSearchForSelectedAppAsync(_searchBox.Text);
            }
            else if (ke.Key == Key.Escape)
            {
                _searchBox.Text = "";
                _searchResultsPanel.Children.Clear();
                _searchResultsScroll.Visibility = Visibility.Collapsed;
                HideStatusBanner();
            }
        };

        var inputOverlay = new Grid { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 4, 0) };
        inputOverlay.Children.Add(_searchPlaceholder);
        inputOverlay.Children.Add(_searchBox);
        Grid.SetColumn(inputOverlay, 1);
        searchRow.Children.Add(inputOverlay);

        var savedApp = SettingsManager.Current.LumiSelectedSearchApp;
        _selectedSearchApp = savedApp is "Spotify" or "Amazon" ? savedApp : "YTM";

        var targetStack = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
        foreach (var appKey in new[] { "YTM", "Spotify", "Amazon" })
        {
            var txt = new TextBlock
            {
                Text = appKey,
                FontSize = 9.5,
                FontWeight = FontWeights.SemiBold
            };
            var chip = new Border
            {
                CornerRadius = new CornerRadius(5),
                Padding = new Thickness(6, 3, 6, 3),
                Margin = new Thickness(3, 0, 0, 0),
                Cursor = Cursors.Hand,
                BorderThickness = new Thickness(1),
                ToolTip = appKey == "YTM"
                    ? Tr("Buscar y reproducir al instante en YouTube Music", "Search & play instantly in YouTube Music")
                    : Tr($"{appKey} (En fase de pruebas / Beta — puede presentar fallos)", $"{appKey} (Beta / Experimental — may have occasional issues)"),
                Child = txt
            };
            string captured = appKey;
            chip.PreviewMouseLeftButtonDown += async (_, ev) =>
            {
                ev.Handled = true;
                _selectedSearchApp = captured;
                SettingsManager.Current.LumiSelectedSearchApp = captured;
                UpdateTargetChipStyles();
                if (!string.IsNullOrWhiteSpace(_searchBox.Text))
                    await ExecuteSearchForSelectedAppAsync(_searchBox.Text);
            };
            _targetChips[appKey] = (chip, txt);
            targetStack.Children.Add(chip);
        }
        UpdateTargetChipStyles();
        Grid.SetColumn(targetStack, 3);
        searchRow.Children.Add(targetStack);

        searchBorder.Child = searchRow;
        _mediaTabContainer.Children.Add(searchBorder);

        _statusBannerText = new TextBlock
        {
            FontSize = 10.5,
            Foreground = new SolidColorBrush(CyanAccent),
            TextWrapping = TextWrapping.Wrap
        };
        _statusBanner = new Border
        {
            CornerRadius = new CornerRadius(6),
            Background = new SolidColorBrush(AccentAlpha(0x1C)),
            BorderBrush = new SolidColorBrush(AccentAlpha(0x45)),
            BorderThickness = new Thickness(1),
            Padding = new Thickness(8, 5, 8, 5),
            Margin = new Thickness(0, 0, 0, 8),
            Visibility = Visibility.Collapsed,
            Child = _statusBannerText
        };
        _mediaTabContainer.Children.Add(_statusBanner);

        _mediaTabContainer.Children.Add(_searchResultsScroll);

        _listPanel = new StackPanel
        {
            Orientation = Orientation.Vertical,
            Margin = new Thickness(0, 0, 10, 0)
        };
        var scrollViewer = new ScrollViewer
        {
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
            HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
            MaxHeight = 340,
            Content = _listPanel
        };
        _mediaTabContainer.Children.Add(scrollViewer);
        mainStack.Children.Add(_mediaTabContainer);

        _mixerPanel = new StackPanel
        {
            Orientation = Orientation.Vertical,
            Margin = new Thickness(0, 0, 10, 0)
        };
        _mixerTabContainer = new ScrollViewer
        {
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
            HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
            MaxHeight = 400,
            Visibility = Visibility.Collapsed,
            Content = _mixerPanel
        };
        mainStack.Children.Add(_mixerTabContainer);

        mainStack.Children.Add(new Border
        {
            Height = 1,
            Background = new SolidColorBrush(DividerColor),
            Margin = new Thickness(0, 10, 0, 8)
        });

        var footerGrid = new Grid();
        footerGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        footerGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

        var outStack = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
        var outIcon = MakeGlyph("\uE7F6", 12, CyanAccent);
        outIcon.Margin = new Thickness(0, 0, 7, 0);
        _footerOutputText = new TextBlock
        {
            Text = YtMusicApiBridge.GetDefaultAudioOutputDisplayName(),
            FontSize = 10.5,
            Foreground = new SolidColorBrush(TextSecondary),
            TextTrimming = TextTrimming.CharacterEllipsis,
            VerticalAlignment = VerticalAlignment.Center,
            MaxWidth = 225
        };
        outStack.Children.Add(outIcon);
        outStack.Children.Add(_footerOutputText);
        var footerOutBtn = new Border
        {
            CornerRadius = new CornerRadius(6),
            Background = Brushes.Transparent,
            Padding = new Thickness(6, 4, 8, 4),
            Margin = new Thickness(-6, 0, 4, 0),
            Cursor = Cursors.Hand,
            HorizontalAlignment = HorizontalAlignment.Left,
            ToolTip = Tr("Abrir mezclador y cambiar salida de audio", "Open mixer & switch audio output"),
            Child = outStack
        };
        footerOutBtn.MouseEnter += (_, _) => footerOutBtn.Background = new SolidColorBrush(BgBtnHover);
        footerOutBtn.MouseLeave += (_, _) => footerOutBtn.Background = Brushes.Transparent;
        footerOutBtn.PreviewMouseLeftButtonDown += (_, ev) =>
        {
            ev.Handled = true;
            if (SettingsManager.Current.LumiMixerEnabled)
                SwitchTab(isMixer: !_isMixerTab);
        };
        Grid.SetColumn(footerOutBtn, 0);
        footerGrid.Children.Add(footerOutBtn);

        var footerBtns = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };

        _micFooterGlyph = MakeGlyph("\uE720", 11, TextSecondary);
        _micFooterBtn = new Border
        {
            Width = 26,
            Height = 24,
            CornerRadius = new CornerRadius(6),
            Background = new SolidColorBrush(BgBtnIdle),
            BorderBrush = new SolidColorBrush(Colors.Transparent),
            BorderThickness = new Thickness(1),
            Margin = new Thickness(0, 0, 6, 0),
            Cursor = Cursors.Hand,
            ToolTip = Tr("Silenciar / Activar micrófono", "Mute / Unmute microphone"),
            Child = _micFooterGlyph
        };
        _micFooterBtn.MouseEnter += (_, _) =>
        {
            if (_micFooterBtn.Tag is not true)
                _micFooterBtn.Background = new SolidColorBrush(BgBtnHover);
        };
        _micFooterBtn.MouseLeave += (_, _) =>
        {
            if (_micFooterBtn.Tag is not true)
                _micFooterBtn.Background = new SolidColorBrush(BgBtnIdle);
        };
        _micFooterBtn.PreviewMouseLeftButtonDown += (_, ev) =>
        {
            ev.Handled = true;
            AudioMixerHelper.ToggleDefaultCaptureMute();
            RefreshMicFooterButton();
            if (_isMixerTab)
                PopulateMixer(forceRebuild: true);
        };
        footerBtns.Children.Add(_micFooterBtn);

        if (SettingsManager.Current.LumiSonarIntegrationEnabled && YtMusicApiBridge.IsSteelSeriesInstalled())
        {
            var sonarBtn = MakeFooterPillButton("\uE9E9", "Sonar", Tr("Abrir SteelSeries GG", "Open SteelSeries GG"), () =>
            {
                YtMusicApiBridge.LaunchSteelSeriesGG();
            });
            sonarBtn.Margin = new Thickness(0, 0, 6, 0);
            footerBtns.Children.Add(sonarBtn);
        }

        var settingsBtn = MakeFooterPillButton("\uE713", null, Tr("Ajustes de LumiSound", "LumiSound Settings"), () =>
        {
            try { SettingsWindow.ShowInstance(); } catch { }
            Close();
        });
        footerBtns.Children.Add(settingsBtn);
        Grid.SetColumn(footerBtns, 1);
        footerGrid.Children.Add(footerBtns);
        mainStack.Children.Add(footerGrid);
        RefreshMicFooterButton();

        rootBorder.Child = mainStack;
        Content = rootBorder;

        _refreshTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(1000) };
        _refreshTimer.Tick += (_, _) =>
        {
            if (_isClosed || _isDraggingSlider) return;
            if (_activeOptionsPopup != null && _activeOptionsPopup.IsOpen) return;
            if (_isMixerTab)
                PopulateMixer(forceRebuild: false);
            else
                Populate(forceRebuild: false);
        };
        _refreshTimer.Start();

        Deactivated += (_, _) =>
        {
            if (_suppressDeactivateClose || _isClosed) return;
            _lastClosedByDeactivateUtc = DateTime.UtcNow;
            _refreshTimer.Stop();
            try { if (_activeOptionsPopup != null) _activeOptionsPopup.IsOpen = false; } catch { }
            try { Close(); } catch { }
            if (_instance == this) _instance = null;
        };
        Closed += (_, _) =>
        {
            _isClosed = true;
            _refreshTimer.Stop();
            try { if (_activeOptionsPopup != null) _activeOptionsPopup.IsOpen = false; } catch { }
            if (_instance == this) _instance = null;
        };
    }

    private void ShowStatusBanner(string message, bool isError = false)
    {
        _statusBannerText.Text = message;
        _statusBannerText.Foreground = new SolidColorBrush(isError ? Color.FromRgb(0xFB, 0x71, 0x85) : CyanAccent);
        _statusBanner.Background = new SolidColorBrush(isError
            ? Color.FromArgb(0x20, 0xFB, 0x71, 0x85)
            : AccentAlpha(0x1C));
        _statusBanner.BorderBrush = new SolidColorBrush(isError
            ? Color.FromArgb(0x55, 0xFB, 0x71, 0x85)
            : AccentAlpha(0x45));
        _statusBanner.Visibility = Visibility.Visible;
    }

    private void HideStatusBanner()
    {
        _statusBanner.Visibility = Visibility.Collapsed;
    }

    private void RefreshMicFooterButton(AudioMixerHelper.MixerCaptureSnapshot? preloadedMic = null, bool usePreloaded = false)
    {
        if (!SettingsManager.Current.LumiMicControlEnabled)
        {
            _micFooterBtn.Visibility = Visibility.Collapsed;
            return;
        }

        var mic = usePreloaded ? preloadedMic : AudioMixerHelper.GetDefaultCaptureDevice();
        if (mic == null)
        {
            _micFooterBtn.Visibility = Visibility.Collapsed;
            return;
        }

        _micFooterBtn.Visibility = Visibility.Visible;
        _micFooterBtn.Tag = mic.IsMuted;
        if (mic.IsMuted)
        {
            _micFooterGlyph.Text = "\uF781";
            _micFooterGlyph.Foreground = new SolidColorBrush(Color.FromRgb(0xFB, 0x71, 0x85));
            _micFooterBtn.Background = new SolidColorBrush(Color.FromArgb(0x28, 0xFB, 0x71, 0x85));
            _micFooterBtn.BorderBrush = new SolidColorBrush(Color.FromArgb(0x55, 0xFB, 0x71, 0x85));
            _micFooterBtn.ToolTip = Tr($"Micrófono silenciado ({mic.ShortName}) — Clic para activar", $"Microphone muted ({mic.ShortName}) — Click to unmute");
        }
        else
        {
            _micFooterGlyph.Text = "\uE720";
            _micFooterGlyph.Foreground = new SolidColorBrush(TextSecondary);
            _micFooterBtn.Background = new SolidColorBrush(BgBtnIdle);
            _micFooterBtn.BorderBrush = Brushes.Transparent;
            _micFooterBtn.ToolTip = Tr($"Micrófono activo ({mic.ShortName}) — Clic para silenciar", $"Microphone active ({mic.ShortName}) — Click to mute");
        }
    }

    private async Task RefreshSonarRoutingAsync()
    {
        if (_sonarRoutingFetchInFlight) return;
        _sonarRoutingFetchInFlight = true;
        try
        {
            var fresh = await SonarApiBridge.GetRoutingStateAsync();
            if (fresh == null) return;

            string oldSig = _sonarRoutingState == null
                ? ""
                : string.Join(",", _sonarRoutingState.ChannelToDeviceId.OrderBy(kv => kv.Key).Select(kv => $"{kv.Key}={kv.Value}"));
            string newSig = string.Join(",", fresh.ChannelToDeviceId.OrderBy(kv => kv.Key).Select(kv => $"{kv.Key}={kv.Value}"));

            bool changed = _sonarRoutingState == null || !string.Equals(oldSig, newSig, StringComparison.Ordinal);
            _sonarRoutingState = fresh;

            if (changed)
            {
                await Dispatcher.InvokeAsync(() =>
                {
                    if (IsVisible && _isMixerTab && !_isDraggingSlider)
                        PopulateMixer(forceRebuild: true);
                });
            }
        }
        finally
        {
            _sonarRoutingFetchInFlight = false;
        }
    }

    private static TextBlock MakeGlyph(string unicodeGlyph, double size, Color color)
    {
        return new TextBlock
        {
            Text = unicodeGlyph,
            FontFamily = FluentIconsFont,
            FontSize = size,
            Foreground = new SolidColorBrush(color),
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center
        };
    }

    private Border MakeFooterPillButton(string glyph, string? label, string tooltip, Action onClick)
    {
        var st = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
        var ic = MakeGlyph(glyph, 11, TextSecondary);
        st.Children.Add(ic);
        if (!string.IsNullOrEmpty(label))
        {
            st.Children.Add(new TextBlock
            {
                Text = label,
                FontSize = 10,
                FontWeight = FontWeights.Medium,
                Foreground = new SolidColorBrush(TextSecondary),
                Margin = new Thickness(5, 0, 0, 0),
                VerticalAlignment = VerticalAlignment.Center
            });
        }

        var btn = new Border
        {
            Height = 24,
            CornerRadius = new CornerRadius(6),
            Padding = string.IsNullOrEmpty(label) ? new Thickness(7, 0, 7, 0) : new Thickness(8, 0, 8, 0),
            Background = new SolidColorBrush(BgBtnIdle),
            Cursor = Cursors.Hand,
            ToolTip = tooltip,
            Child = st
        };
        btn.MouseEnter += (_, _) => btn.Background = new SolidColorBrush(BgBtnHover);
        btn.MouseLeave += (_, _) => btn.Background = new SolidColorBrush(BgBtnIdle);
        btn.PreviewMouseLeftButtonDown += (_, ev) =>
        {
            ev.Handled = true;
            onClick();
        };
        return btn;
    }

    private void ApplySlimScrollBarResource()
    {
        try
        {
            const string sbXaml = """
                <Style xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation"
                       xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml"
                       TargetType="ScrollBar">
                    <Setter Property="Width" Value="7"/>
                    <Setter Property="MinWidth" Value="7"/>
                    <Setter Property="Background" Value="Transparent"/>
                    <Setter Property="Template">
                        <Setter.Value>
                            <ControlTemplate TargetType="ScrollBar">
                                <Grid Background="Transparent">
                                    <Track x:Name="PART_Track" IsDirectionReversed="True">
                                        <Track.DecreaseRepeatButton>
                                            <RepeatButton Command="ScrollBar.PageUpCommand" Opacity="0" IsHitTestVisible="False"/>
                                        </Track.DecreaseRepeatButton>
                                        <Track.IncreaseRepeatButton>
                                            <RepeatButton Command="ScrollBar.PageDownCommand" Opacity="0" IsHitTestVisible="False"/>
                                        </Track.IncreaseRepeatButton>
                                        <Track.Thumb>
                                            <Thumb Cursor="Hand">
                                                <Thumb.Template>
                                                    <ControlTemplate TargetType="Thumb">
                                                        <Border Width="5" CornerRadius="3" Background="#4A4A54" HorizontalAlignment="Center"/>
                                                    </ControlTemplate>
                                                </Thumb.Template>
                                            </Thumb>
                                        </Track.Thumb>
                                    </Track>
                                </Grid>
                            </ControlTemplate>
                        </Setter.Value>
                    </Setter>
                </Style>
                """;
            if (XamlReader.Parse(sbXaml) is Style sbStyle)
            {
                sbStyle.Seal();
                Resources[typeof(ScrollBar)] = sbStyle;
            }
        }
        catch (Exception ex)
        {
            Logger.Warn(ex, "ApplySlimScrollBarResource failed, falling back to default scrollbar style");
        }
    }

    private static ControlTemplate BuildCleanTextBoxTemplate()
    {
        var contentHostFactory = new FrameworkElementFactory(typeof(ScrollViewer));
        contentHostFactory.Name = "PART_ContentHost";
        contentHostFactory.SetValue(FrameworkElement.MarginProperty, new Thickness(0));
        contentHostFactory.SetValue(Control.PaddingProperty, new Thickness(0));
        contentHostFactory.SetValue(FrameworkElement.VerticalAlignmentProperty, VerticalAlignment.Center);
        return new ControlTemplate(typeof(TextBox)) { VisualTree = contentHostFactory };
    }

    private static Style? BuildSlimSliderStyle()
    {
        try
        {
            const string slXaml = """
                <Style xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation"
                       xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml"
                       TargetType="Slider">
                    <Setter Property="Template">
                        <Setter.Value>
                            <ControlTemplate TargetType="Slider">
                                <Grid Height="16" VerticalAlignment="Center" Background="Transparent">
                                    <Border x:Name="PART_BgTrack" Height="4" CornerRadius="2" Background="#3A3A42" VerticalAlignment="Center" IsHitTestVisible="False"/>
                                    <Track x:Name="PART_Track">
                                        <Track.DecreaseRepeatButton>
                                            <RepeatButton Command="Slider.DecreaseLarge" HorizontalAlignment="Stretch" VerticalAlignment="Center" Focusable="False" Cursor="Hand">
                                                <RepeatButton.Template>
                                                    <ControlTemplate TargetType="RepeatButton">
                                                        <Grid Height="16" Background="Transparent">
                                                            <Border Height="4" CornerRadius="2" Background="__ACCENT_HEX__" VerticalAlignment="Center"/>
                                                        </Grid>
                                                    </ControlTemplate>
                                                </RepeatButton.Template>
                                            </RepeatButton>
                                        </Track.DecreaseRepeatButton>
                                        <Track.IncreaseRepeatButton>
                                            <RepeatButton Command="Slider.IncreaseLarge" HorizontalAlignment="Stretch" VerticalAlignment="Center" Focusable="False" Cursor="Hand">
                                                <RepeatButton.Template>
                                                    <ControlTemplate TargetType="RepeatButton">
                                                        <Grid Height="16" Background="Transparent"/>
                                                    </ControlTemplate>
                                                </RepeatButton.Template>
                                            </RepeatButton>
                                        </Track.IncreaseRepeatButton>
                                        <Track.Thumb>
                                            <Thumb Cursor="Hand">
                                                <Thumb.Template>
                                                    <ControlTemplate TargetType="Thumb">
                                                        <Border Width="12" Height="12" CornerRadius="6" Background="__ACCENT_HEX__" BorderBrush="#161618" BorderThickness="1.5"/>
                                                    </ControlTemplate>
                                                </Thumb.Template>
                                            </Thumb>
                                        </Track.Thumb>
                                    </Track>
                                </Grid>
                            </ControlTemplate>
                        </Setter.Value>
                    </Setter>
                </Style>
                """;
            if (XamlReader.Parse(slXaml.Replace("__ACCENT_HEX__", AccentHex)) is Style slStyle)
            {
                slStyle.Seal();
                return slStyle;
            }
        }
        catch (Exception ex)
        {
            Logger.Warn(ex, "BuildSlimSliderStyle failed, falling back to default slider style");
        }
        return null;
    }

    private void UpdateAmongUsColorDotSelection(string activeColorId)
    {
        foreach (var kv in _amongUsColorDots)
        {
            bool selected = string.Equals(kv.Key, activeColorId, StringComparison.OrdinalIgnoreCase);
            kv.Value.BorderBrush = new SolidColorBrush(selected ? Colors.White : Colors.Transparent);
            kv.Value.Background = selected
                ? new SolidColorBrush(Color.FromArgb(0x28, 0xFF, 0xFF, 0xFF))
                : Brushes.Transparent;
        }
    }

    private void UpdateTargetChipStyles()
    {
        foreach (var kv in _targetChips)
        {
            bool active = kv.Key == _selectedSearchApp;
            kv.Value.chip.Background = new SolidColorBrush(active ? CyanAccent : BgBtnIdle);
            kv.Value.chip.BorderBrush = new SolidColorBrush(active ? CyanAccent : Colors.Transparent);
            kv.Value.text.Foreground = new SolidColorBrush(active ? TextOnCyan : TextSecondary);
        }

        _searchPlaceholder.Text = _selectedSearchApp switch
        {
            "Spotify" => Tr("Buscar en Spotify (Beta · en pruebas)...", "Search in Spotify (Beta · experimental)..."),
            "Amazon" => Tr("Buscar en Amazon Music (Beta · en pruebas)...", "Search in Amazon Music (Beta · experimental)..."),
            _ => Tr("Buscar canción o artista en YTM...", "Search song or artist in YTM...")
        };
    }

    private async Task ExecuteSearchForSelectedAppAsync(string query)
    {
        if (_selectedSearchApp == "YTM")
            await RunYtmSongSearchAsync(query);
        else
            await RunCatalogSearchAsync(query, _selectedSearchApp);
    }

    private async Task RunYtmSongSearchAsync(string query)
    {
        HideStatusBanner();
        _searchResultsPanel.Children.Clear();
        _searchResultsScroll.Visibility = Visibility.Visible;
        _searchResultsPanel.Children.Add(new TextBlock
        {
            Text = Tr("Buscando en YouTube Music...", "Searching YouTube Music..."),
            FontSize = 11,
            Foreground = new SolidColorBrush(CyanAccent),
            Margin = new Thickness(2, 2, 2, 4)
        });

        List<YtMusicApiBridge.SearchSongItem> items;
        _suppressDeactivateClose = true;
        try
        {
            items = await YtMusicApiBridge.SearchSongsAsync(query, status =>
            {
                Dispatcher.Invoke(() => ShowStatusBanner(status));
            });
        }
        finally
        {
            _suppressDeactivateClose = false;
        }

        if (IsVisible) Activate();

        _searchResultsPanel.Children.Clear();
        HideStatusBanner();

        if (items.Count == 0)
        {
            _searchResultsPanel.Children.Add(new TextBlock
            {
                Text = Tr("Sin resultados o no se pudo conectar con YouTube Music.", "No results or could not connect to YouTube Music."),
                FontSize = 11,
                Foreground = new SolidColorBrush(TextSecondary),
                Margin = new Thickness(2, 2, 2, 4)
            });
            return;
        }

        foreach (var song in items.Take(6))
        {
            Func<Task>? queueOnlyHandler = !string.IsNullOrWhiteSpace(song.VideoId)
                ? async () =>
                {
                    bool added;
                    _suppressDeactivateClose = true;
                    try
                    {
                        added = await YtMusicApiBridge.AddSongToQueueOnlyAsync(song.VideoId);
                    }
                    finally
                    {
                        _suppressDeactivateClose = false;
                    }

                    if (IsVisible) Activate();
                    if (added)
                        ShowStatusBanner($"Agregado a la fila: {song.Title}");
                    else
                        ShowStatusBanner("No se pudo agregar a la fila.", isError: true);
                }
                : null;

            var row = BuildSearchResultRow(song, "YTM", async () =>
            {
                bool ok = false;
                _suppressDeactivateClose = true;
                try
                {
                    string vidToPlay = song.VideoId;
                    if (string.IsNullOrWhiteSpace(vidToPlay))
                    {
                        ShowStatusBanner(Tr($"Buscando mejor canción de {song.Title}...", $"Finding top track by {song.Title}..."));
                        var subResults = await YtMusicApiBridge.SearchSongsAsync($"{song.Title} song");
                        vidToPlay = subResults.FirstOrDefault(r => !string.IsNullOrWhiteSpace(r.VideoId))?.VideoId ?? "";
                    }

                    if (string.IsNullOrWhiteSpace(vidToPlay))
                    {
                        ShowStatusBanner(Tr("No se encontró un tema reproducible para ese artista.", "No playable track found for that artist."), isError: true);
                        return;
                    }

                    ok = await YtMusicApiBridge.PlaySongImmediatelyAsync(vidToPlay, status =>
                    {
                        Dispatcher.Invoke(() => ShowStatusBanner(status));
                    });
                }
                finally
                {
                    _suppressDeactivateClose = false;
                }

                if (IsVisible) Activate();

                if (!ok)
                {
                    ShowStatusBanner(Tr("No se pudo reproducir la canción en YouTube Music.", "Could not play the song in YouTube Music."), isError: true);
                    return;
                }

                Keyboard.ClearFocus();
                _searchBox.Text = "";
                _searchResultsPanel.Children.Clear();
                _searchResultsScroll.Visibility = Visibility.Collapsed;
                HideStatusBanner();
                await Task.Delay(120);
                _mainWindow.UpdateTaskbar();
                Populate(forceRebuild: true);

                _ = Task.Delay(1200).ContinueWith(_ =>
                    Dispatcher.Invoke(() =>
                    {
                        if (IsVisible)
                        {
                            _mainWindow.UpdateTaskbar();
                            Populate(forceRebuild: true);
                        }
                    }));
            },
            onQueueOnlyClick: queueOnlyHandler);
            _searchResultsPanel.Children.Add(row);
        }
    }

    private async Task RunCatalogSearchAsync(string query, string targetApp)
    {
        HideStatusBanner();
        _searchResultsPanel.Children.Clear();
        _searchResultsScroll.Visibility = Visibility.Visible;
        _searchResultsPanel.Children.Add(new TextBlock
        {
            Text = Tr($"Buscando catálogo para {targetApp}...", $"Searching catalog for {targetApp}..."),
            FontSize = 11,
            Foreground = new SolidColorBrush(CyanAccent),
            Margin = new Thickness(2, 2, 2, 4)
        });

        var items = await YtMusicApiBridge.SearchCatalogSongsAsync(query);
        _searchResultsPanel.Children.Clear();

        // Top direct-search action row
        var directRow = new Border
        {
            CornerRadius = new CornerRadius(8),
            Background = new SolidColorBrush(AccentAlpha(0x20)),
            BorderBrush = new SolidColorBrush(AccentAlpha(0x55)),
            BorderThickness = new Thickness(1),
            Padding = new Thickness(10, 7, 10, 7),
            Margin = new Thickness(0, 0, 0, 6),
            Cursor = Cursors.Hand
        };
        var directGrid = new Grid();
        directGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        directGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        directGrid.Children.Add(new TextBlock
        {
            Text = targetApp == "Spotify"
                ? Tr($"Abrir búsqueda \"{query.Trim()}\" en Spotify", $"Open \"{query.Trim()}\" search in Spotify")
                : Tr($"Abrir Amazon Music y copiar \"{query.Trim()}\"", $"Open Amazon Music & copy \"{query.Trim()}\""),
            FontSize = 11,
            FontWeight = FontWeights.SemiBold,
            Foreground = new SolidColorBrush(CyanAccent),
            TextTrimming = TextTrimming.CharacterEllipsis,
            VerticalAlignment = VerticalAlignment.Center
        });
        var launchArrow = MakeGlyph("\uE8A7", 11.5, CyanAccent);
        Grid.SetColumn(launchArrow, 1);
        directGrid.Children.Add(launchArrow);
        directRow.Child = directGrid;
        directRow.PreviewMouseLeftButtonDown += async (_, ev) =>
        {
            ev.Handled = true;
            await TriggerExternalAppSearchAsync(targetApp, query.Trim(), openWebFallback: false);
        };
        _searchResultsPanel.Children.Add(directRow);

        foreach (var song in items.Take(6))
        {
            var capturedSong = song;
            string cleanArtist = capturedSong.Subtitle.Split('•')[0].Trim();
            string cleanQuery = string.IsNullOrWhiteSpace(cleanArtist) ? capturedSong.Title : $"{capturedSong.Title} {cleanArtist}";
            var row = BuildSearchResultRow(capturedSong, targetApp,
                onPrimaryClick: async () => await TriggerExternalAppSearchAsync(targetApp, cleanQuery, openWebFallback: false, expectedTitle: capturedSong.Title, expectedArtist: cleanArtist),
                onWebFallbackClick: targetApp == "Amazon"
                    ? async () => await TriggerExternalAppSearchAsync("Amazon", cleanQuery, openWebFallback: true, expectedTitle: capturedSong.Title, expectedArtist: cleanArtist)
                    : null,
                onQueueOnlyClick: targetApp == "Spotify"
                    ? async () =>
                    {
                        ShowStatusBanner(Tr($"Agregando \"{capturedSong.Title}\" a tu biblioteca de Spotify...", $"Adding \"{capturedSong.Title}\" to your Spotify library..."));
                        bool ok = await Task.Run(() => YtMusicApiBridge.TrySaveSpotifyTrackToLibraryAsync(cleanQuery, capturedSong.Title, cleanArtist));
                        if (ok)
                            ShowStatusBanner(Tr($"\"{capturedSong.Title}\" agregada en Spotify", $"\"{capturedSong.Title}\" added in Spotify"));
                        else
                            HideStatusBanner();
                    }
                    : null);
            _searchResultsPanel.Children.Add(row);
        }
    }

    private async Task TriggerExternalAppSearchAsync(string targetApp, string cleanQuery, bool openWebFallback, string? expectedTitle = null, string? expectedArtist = null)
    {
        if (targetApp == "Spotify")
        {
            ShowStatusBanner(Tr("Reproduciendo en Spotify (Beta · en pruebas)...", "Playing in Spotify (Beta · experimental)..."));
            await Task.Run(() => YtMusicApiBridge.LaunchAndSearchSpotifyAsync(cleanQuery, expectedTitle, expectedArtist));
            _searchBox.Text = "";
            _searchResultsPanel.Children.Clear();
            _searchResultsScroll.Visibility = Visibility.Collapsed;
            HideStatusBanner();
        }
        else
        {
            if (openWebFallback)
            {
                await Task.Run(() => YtMusicApiBridge.LaunchAmazonMusicAsync(cleanQuery, expectedTitle, expectedArtist, openWebFallback: true));
                ShowStatusBanner(Tr($"Abriendo Amazon Music (Beta) para \"{cleanQuery}\"...", $"Opening Amazon Music (Beta) for \"{cleanQuery}\"..."));
            }
            else
            {
                ShowStatusBanner(Tr($"Reproduciendo en Amazon Music (Beta · en pruebas)...", $"Playing in Amazon Music (Beta · experimental)..."));
                await Task.Run(() => YtMusicApiBridge.LaunchAmazonMusicAsync(cleanQuery, expectedTitle, expectedArtist, openWebFallback: false));
                _searchBox.Text = "";
                _searchResultsPanel.Children.Clear();
                _searchResultsScroll.Visibility = Visibility.Collapsed;
                HideStatusBanner();
            }
        }
    }

    private Border BuildSearchResultRow(
        YtMusicApiBridge.SearchSongItem song,
        string appMode,
        Func<Task> onPrimaryClick,
        Func<Task>? onWebFallbackClick = null,
        Func<Task>? onQueueOnlyClick = null)
    {
        var row = new Border
        {
            CornerRadius = new CornerRadius(8),
            Background = new SolidColorBrush(BgCardIdle),
            BorderBrush = new SolidColorBrush(BorderCardIdle),
            BorderThickness = new Thickness(1),
            Padding = new Thickness(8, 6, 8, 6),
            Margin = new Thickness(0, 0, 0, 5),
            Cursor = Cursors.Hand
        };
        row.MouseEnter += (_, _) => row.Background = new SolidColorBrush(BgCardHover);
        row.MouseLeave += (_, _) => row.Background = new SolidColorBrush(BgCardIdle);

        var g = new Grid();
        g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

        var thumbBorder = new Border
        {
            Width = 40,
            Height = 40,
            CornerRadius = new CornerRadius(6),
            Margin = new Thickness(0, 0, 10, 0),
            Background = new SolidColorBrush(Color.FromArgb(0xFF, 0x2A, 0x2A, 0x30)),
            ClipToBounds = true
        };
        if (!string.IsNullOrWhiteSpace(song.ThumbnailUrl))
        {
            try
            {
                var bmp = new BitmapImage();
                bmp.BeginInit();
                bmp.UriSource = new Uri(song.ThumbnailUrl, UriKind.Absolute);
                bmp.DecodePixelWidth = 80;
                bmp.CacheOption = BitmapCacheOption.OnLoad;
                bmp.EndInit();
                thumbBorder.Background = new ImageBrush(bmp) { Stretch = Stretch.UniformToFill };
            }
            catch { }
        }
        else
        {
            thumbBorder.Child = new AmongUsWalkerControl
            {
                Width = 32,
                Height = 32,
                ReactToAudio = false,
                IsWalking = false,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center
            };
        }
        Grid.SetColumn(thumbBorder, 0);
        g.Children.Add(thumbBorder);

        var st = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
        st.Children.Add(new TextBlock
        {
            Text = song.Title,
            FontSize = 11.5,
            FontWeight = FontWeights.SemiBold,
            Foreground = new SolidColorBrush(TextPrimary),
            TextTrimming = TextTrimming.CharacterEllipsis
        });
        st.Children.Add(new TextBlock
        {
            Text = $"[{song.Kind}] {song.Subtitle}",
            FontSize = 10,
            Foreground = new SolidColorBrush(TextSecondary),
            TextTrimming = TextTrimming.CharacterEllipsis,
            Margin = new Thickness(0, 1, 0, 0)
        });
        Grid.SetColumn(st, 1);
        g.Children.Add(st);

        var actions = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(8, 0, 0, 0) };
        if (onQueueOnlyClick != null)
        {
            var queueGlyph = MakeGlyph("\uE710", 11, TextPrimary);
            var queueBtn = new Border
            {
                Width = 26,
                Height = 26,
                CornerRadius = new CornerRadius(6),
                Background = new SolidColorBrush(BgBtnIdle),
                Margin = new Thickness(0, 0, 5, 0),
                ToolTip = appMode == "YTM"
                    ? Tr("Agregar a la fila (sin interrumpir)", "Add to queue (without interrupting)")
                    : Tr("Agregar a playlist / biblioteca en Spotify", "Add to playlist / library in Spotify"),
                Child = queueGlyph
            };
            queueBtn.MouseEnter += (_, _) => queueBtn.Background = new SolidColorBrush(BgBtnHover);
            queueBtn.MouseLeave += (_, _) => queueBtn.Background = new SolidColorBrush(BgBtnIdle);
            queueBtn.PreviewMouseLeftButtonDown += async (_, ev) =>
            {
                ev.Handled = true;
                queueGlyph.Text = "\uE895";
                await onQueueOnlyClick();
                queueGlyph.Text = "\uE710";
            };
            actions.Children.Add(queueBtn);
        }

        if (onWebFallbackClick != null)
        {
            var webBtn = new Border
            {
                Width = 26,
                Height = 26,
                CornerRadius = new CornerRadius(6),
                Background = new SolidColorBrush(BgBtnIdle),
                Margin = new Thickness(0, 0, 5, 0),
                ToolTip = Tr("Abrir búsqueda en Amazon Music Web", "Open search in Amazon Music Web"),
                Child = MakeGlyph("\uE774", 11, TextSecondary)
            };
            webBtn.MouseEnter += (_, _) => webBtn.Background = new SolidColorBrush(BgBtnHover);
            webBtn.MouseLeave += (_, _) => webBtn.Background = new SolidColorBrush(BgBtnIdle);
            webBtn.PreviewMouseLeftButtonDown += async (_, ev) =>
            {
                ev.Handled = true;
                await onWebFallbackClick();
            };
            actions.Children.Add(webBtn);
        }

        var actionGlyph = MakeGlyph("\uE768", 11, TextOnCyan);
        var playBadge = new Border
        {
            Width = 26,
            Height = 26,
            CornerRadius = new CornerRadius(6),
            Background = new SolidColorBrush(CyanAccent),
            ToolTip = Tr("Reproducir ahora", "Play now"),
            Child = actionGlyph
        };
        actions.Children.Add(playBadge);
        Grid.SetColumn(actions, 2);
        g.Children.Add(actions);

        row.Child = g;
        bool isActionBusy = false;
        row.MouseLeftButtonDown += async (_, ev) =>
        {
            ev.Handled = true;
            if (isActionBusy) return;
            isActionBusy = true;
            actionGlyph.Text = "\uE895";
            try
            {
                await onPrimaryClick();
            }
            finally
            {
                isActionBusy = false;
                actionGlyph.Text = appMode == "YTM" ? "\uE768" : "\uE8A7";
            }
        };
        return row;
    }

    public void Populate(bool forceRebuild = false)
    {
        _ = PopulateAsync(forceRebuild);
    }

    private async Task PopulateAsync(bool forceRebuild)
    {
        if (_isClosed || _isDraggingSlider) return;
        if (!forceRebuild && _activeOptionsPopup != null && _activeOptionsPopup.IsOpen) return;

        if (_populateInFlight)
        {
            if (forceRebuild) _pendingForcePopulate = true;
            return;
        }

        _populateInFlight = true;
        try
        {
            var sessions = _mainWindow.GetSwitchableSessions();
            string pinnedId = SettingsManager.Current.PinnedSessionId ?? string.Empty;
            string activeId = _mainWindow.GetActiveMediaSession()?.Id ?? string.Empty;

            if (!_ytmStateFetched && sessions.Any(s => YtMusicApiBridge.IsYtMusicSession(s.Id)))
            {
                _ytmStateFetched = true;
                _ = RefreshYtmRepeatShuffleAsync();
            }

            // Offload all COM audio enumeration and WinRT media/thumbnail queries off the WPF UI thread
            // to prevent UI freezes when hovering or interacting with the hub.
            var (micSnapshot, defaultOutputName, items, extraAudioApps) = await Task.Run(async () =>
            {
                AudioMixerHelper.MixerCaptureSnapshot? mic = null;
                try { mic = AudioMixerHelper.GetDefaultCaptureDevice(); } catch { }

                string outName = string.Empty;
                try { outName = YtMusicApiBridge.GetDefaultAudioOutputDisplayName(); } catch { }

                var extraApps = new List<(string ChannelName, AudioMixerHelper.MixerAppSnapshot App)>();
                try
                {
                    var allDevices = AudioMixerHelper.GetPlaybackDevicesWithApps();
                    foreach (var dev in allDevices)
                    {
                        foreach (var app in dev.Apps)
                        {
                            if (app.IsSystemSounds) continue;
                            if (app.ProcessName.Equals("LumiSound", StringComparison.OrdinalIgnoreCase) ||
                                app.ProcessName.Equals("FluentFlyout", StringComparison.OrdinalIgnoreCase))
                                continue;
                            extraApps.Add((dev.ShortName, app));
                        }
                    }
                }
                catch { }

                if (sessions.Count == 0)
                    return (mic, outName, new List<SessionSnapshot>(), extraApps);

                var (byPid, byName) = YtMusicApiBridge.GetPerProcessAudioChannels();
                var list = new List<SessionSnapshot>(sessions.Count);

                foreach (var s in sessions)
                {
                    string sid = s.Id ?? string.Empty;
                    var ch = YtMusicApiBridge.ResolveAudioChannel(sid, byPid, byName);
                    string? procName = YtMusicApiBridge.ResolveProcessNameForSession(sid);
                    bool playing = false;
                    string title = Tr("Sin título", "Untitled");
                    string artist = string.Empty;
                    GlobalSystemMediaTransportControlsSessionPlaybackInfo? pb = null;
                    GlobalSystemMediaTransportControlsSessionTimelineProperties? tl = null;
                    BitmapImage? thumb = null;
                    int thumbHash = 0;

                    try
                    {
                        if (s.ControlSession != null)
                        {
                            pb = s.ControlSession.GetPlaybackInfo();
                            playing = pb?.PlaybackStatus == GlobalSystemMediaTransportControlsSessionPlaybackStatus.Playing;
                            tl = s.ControlSession.GetTimelineProperties();
                            var propsTask = s.ControlSession.TryGetMediaPropertiesAsync().AsTask();
                            var completed = await Task.WhenAny(propsTask, Task.Delay(250)).ConfigureAwait(false);
                            var props = completed == propsTask && propsTask.Status == TaskStatus.RanToCompletion
                                ? await propsTask.ConfigureAwait(false)
                                : null;
                            if (props != null)
                            {
                                if (!string.IsNullOrWhiteSpace(props.Title)) title = props.Title;
                                if (!string.IsNullOrWhiteSpace(props.Artist)) artist = props.Artist;
                                if (props.Thumbnail != null)
                                {
                                    thumbHash = BitmapHelper.GetStableThumbnailHash(props.Thumbnail);
                                    string cacheKey = $"{sid}|{title}|{artist}|{thumbHash}";
                                    bool hit;
                                    lock (_thumbCacheLock)
                                    {
                                        hit = _thumbCache.TryGetValue(cacheKey, out thumb);
                                    }
                                    if (!hit)
                                    {
                                        thumb = BitmapHelper.GetThumbnail(props.Thumbnail);
                                        if (thumb != null)
                                        {
                                            lock (_thumbCacheLock)
                                            {
                                                if (_thumbCache.Count > 40) _thumbCache.Clear();
                                                _thumbCache[cacheKey] = thumb;
                                            }
                                        }
                                    }
                                }
                            }
                        }
                    }
                    catch { }

                    list.Add(new SessionSnapshot
                    {
                        Session = s,
                        SessionId = sid,
                        ProcessName = procName ?? string.Empty,
                        Channel = ch?.ChannelBadge ?? Tr("CANAL MULTIMEDIA", "MEDIA CHANNEL"),
                        SortOrder = ch?.SortOrder ?? 50,
                        AudioInfo = ch,
                        IsPlaying = playing,
                        Title = title,
                        Artist = artist,
                        PlaybackInfo = pb,
                        Timeline = tl,
                        Thumbnail = thumb,
                        ThumbnailHash = thumbHash
                    });
                }

                return (mic, outName, list, extraApps);
            });

            if (_isClosed || _isDraggingSlider) return;
            if (!forceRebuild && _activeOptionsPopup != null && _activeOptionsPopup.IsOpen) return;

            RefreshMicFooterButton(micSnapshot, usePreloaded: true);
            if (!string.IsNullOrEmpty(defaultOutputName))
                _footerOutputText.Text = defaultOutputName;

            bool isAuto = string.IsNullOrEmpty(pinnedId);
            _pinnedPill.Visibility = isAuto ? Visibility.Collapsed : Visibility.Visible;

            // Filter extra audio apps (games, Discord, etc.) that are NOT already represented by an SMTC media session
            var smtcProcs = new HashSet<string>(
                items.Select(i => i.ProcessName).Where(p => !string.IsNullOrWhiteSpace(p)),
                StringComparer.OrdinalIgnoreCase);
            var filteredExtraApps = extraAudioApps
                .Where(x => string.IsNullOrWhiteSpace(x.App.ProcessName) || !smtcProcs.Contains(x.App.ProcessName))
                .GroupBy(x => $"{x.App.DeviceId}|{x.App.Key}", StringComparer.OrdinalIgnoreCase)
                .Select(g => g.First())
                .Take(6)
                .ToList();

            int totalSources = sessions.Count + filteredExtraApps.Count;
            _countBadgeText.Text = totalSources == 1 ? Tr("1 fuente", "1 source") : Tr($"{totalSources} fuentes", $"{totalSources} sources");

            if (sessions.Count == 0 && filteredExtraApps.Count == 0)
            {
                if (!_resyncAttemptedOnEmpty)
                {
                    _resyncAttemptedOnEmpty = true;
                    _ = _mainWindow.EnsureMediaSessionsSyncedAsync(forceCheck: true);
                }
                _lastStructureSignature = "EMPTY";
                _liveUpdaters.Clear();
                _listPanel.Children.Clear();
                _listPanel.Children.Add(new Border
                {
                    CornerRadius = new CornerRadius(9),
                    Background = new SolidColorBrush(BgCardIdle),
                    BorderBrush = new SolidColorBrush(BorderCardIdle),
                    BorderThickness = new Thickness(1),
                    Padding = new Thickness(14, 16, 14, 16),
                    Child = new TextBlock
                    {
                        Text = Tr("Sin fuentes multimedia activas en este momento.", "No active media sources right now."),
                        FontSize = 11.5,
                        Foreground = new SolidColorBrush(TextSecondary),
                        HorizontalAlignment = HorizontalAlignment.Center
                    }
                });
                return;
            }

            _resyncAttemptedOnEmpty = false;
            ApplyPopulatedSessions(items, filteredExtraApps, pinnedId, activeId, forceRebuild);
        }
        catch (Exception ex)
        {
            Logger.Debug(ex, "SourcesHubWindow.PopulateAsync failed");
        }
        finally
        {
            _populateInFlight = false;
            if (_pendingForcePopulate && !_isClosed)
            {
                _pendingForcePopulate = false;
                _ = PopulateAsync(forceRebuild: true);
            }
        }
    }

    private void ApplyPopulatedSessions(
        List<SessionSnapshot> items,
        List<(string ChannelName, AudioMixerHelper.MixerAppSnapshot App)> extraAudioApps,
        string pinnedId,
        string activeId,
        bool forceRebuild)
    {
        string sig = string.Join("||", new[]
        {
            pinnedId,
            activeId,
            _cachedYtmRepeatMode ?? "",
            _cachedYtmShuffle?.ToString() ?? "",
            _ytmQueueExpanded.ToString(),
            _cachedYtmQueue.Count.ToString(),
            _cachedYtmQueue.FirstOrDefault(q => q.Selected)?.VideoId ?? "",
            string.Join(";", items.Select(i => $"{i.SessionId}|{i.Channel}|{i.Title}|{i.Artist}|{i.IsPlaying}|{i.AudioInfo?.IsMuted}|{i.ThumbnailHash}")),
            $"HIDEALL:{SettingsManager.Current.LumiHideExtraAudioApps}|HID:{string.Join(",", SettingsManager.Current.LumiHiddenAudioApps ?? [])}",
            string.Join(";", extraAudioApps.Select(e => $"{e.App.DeviceId}|{e.App.Key}|{e.App.IsMuted}|{Math.Round(e.App.Volume * 100)}"))
        });

        if (!forceRebuild && sig == _lastStructureSignature && _liveUpdaters.Count > 0)
        {
            foreach (var updater in _liveUpdaters)
                updater();
            return;
        }

        _lastStructureSignature = sig;
        _liveUpdaters.Clear();
        _listPanel.Children.Clear();

        var channelGroups = items
            .OrderBy(x => x.SortOrder)
            .ThenByDescending(x => x.IsPlaying)
            .GroupBy(x => x.Channel);

        foreach (var chGroup in channelGroups)
        {
            _listPanel.Children.Add(BuildChannelHeader(chGroup.Key));

            var remaining = chGroup.ToList();
            var handled = new HashSet<string>();

            foreach (var item in remaining)
            {
                if (!handled.Add(item.SessionId)) continue;

                bool isBrowser = IsBrowserProcess(item.ProcessName);
                if (isBrowser)
                {
                    var sameBrowser = remaining
                        .Where(r => r.ProcessName.Equals(item.ProcessName, StringComparison.OrdinalIgnoreCase))
                        .ToList();
                    if (sameBrowser.Count >= 2)
                    {
                        foreach (var b in sameBrowser) handled.Add(b.SessionId);
                        _listPanel.Children.Add(BuildMultiBrowserCard(sameBrowser, pinnedId, activeId));
                        continue;
                    }
                }

                _listPanel.Children.Add(BuildSessionCard(item, pinnedId, activeId));
            }
        }

        if (extraAudioApps.Count > 0)
        {
            var hiddenSet = new HashSet<string>(
                SettingsManager.Current.LumiHiddenAudioApps ?? [],
                StringComparer.OrdinalIgnoreCase);

            var visibleApps = extraAudioApps
                .Where(x => !hiddenSet.Contains(string.IsNullOrWhiteSpace(x.App.ProcessName) ? x.App.DisplayName : x.App.ProcessName))
                .ToList();
            int hiddenCount = extraAudioApps.Count - visibleApps.Count;
            bool hideAll = SettingsManager.Current.LumiHideExtraAudioApps;

            _listPanel.Children.Add(BuildExtraAudioAppsHeader(visibleApps.Count, hiddenCount, hideAll));
            if (!hideAll)
            {
                foreach (var (channelName, app) in visibleApps)
                {
                    _listPanel.Children.Add(BuildQuickAudioAppCard(channelName, app));
                }
            }
        }
    }

    private Grid BuildExtraAudioAppsHeader(int visibleCount, int hiddenCount, bool hideAll)
    {
        var header = new Grid { Margin = new Thickness(0, 6, 0, 5) };
        header.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        header.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

        var left = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
        left.Children.Add(new Border
        {
            Width = 6,
            Height = 6,
            CornerRadius = new CornerRadius(3),
            Background = new SolidColorBrush(CyanAccent),
            Margin = new Thickness(2, 0, 6, 0),
            VerticalAlignment = VerticalAlignment.Center
        });
        left.Children.Add(new TextBlock
        {
            Text = Tr("JUEGOS Y APPS DE AUDIO", "GAMES & AUDIO APPS"),
            FontSize = 9.5,
            FontWeight = FontWeights.Bold,
            Foreground = new SolidColorBrush(TextSecondary),
            VerticalAlignment = VerticalAlignment.Center
        });
        Grid.SetColumn(left, 0);
        header.Children.Add(left);

        var actions = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
        if (hiddenCount > 0)
        {
            var restoreBtn = new Border
            {
                CornerRadius = new CornerRadius(5),
                Background = new SolidColorBrush(BgBtnIdle),
                Padding = new Thickness(6, 2, 6, 2),
                Margin = new Thickness(0, 0, 5, 0),
                Cursor = Cursors.Hand,
                ToolTip = Tr("Mostrar apps ocultas nuevamente", "Restore hidden apps"),
                Child = new TextBlock
                {
                    Text = Tr($"Restaurar ({hiddenCount})", $"Restore ({hiddenCount})"),
                    FontSize = 9,
                    Foreground = new SolidColorBrush(CyanAccent)
                }
            };
            restoreBtn.MouseEnter += (_, _) => restoreBtn.Background = new SolidColorBrush(BgBtnHover);
            restoreBtn.MouseLeave += (_, _) => restoreBtn.Background = new SolidColorBrush(BgBtnIdle);
            restoreBtn.PreviewMouseLeftButtonDown += (_, ev) =>
            {
                ev.Handled = true;
                SettingsManager.Current.LumiHiddenAudioApps = [];
                SettingsManager.SaveSettings();
                Populate(forceRebuild: true);
            };
            actions.Children.Add(restoreBtn);
        }

        var toggleAllBtn = new Border
        {
            CornerRadius = new CornerRadius(5),
            Background = new SolidColorBrush(BgBtnIdle),
            Padding = new Thickness(6, 2, 6, 2),
            Cursor = Cursors.Hand,
            ToolTip = hideAll
                ? Tr("Mostrar sección de juegos y apps", "Show games & audio apps section")
                : Tr("Ocultar todos los juegos y apps", "Hide all games & audio apps"),
            Child = new TextBlock
            {
                Text = hideAll
                    ? Tr($"Mostrar ({visibleCount})", $"Show ({visibleCount})")
                    : Tr("Ocultar todos", "Hide all"),
                FontSize = 9,
                Foreground = new SolidColorBrush(TextSecondary)
            }
        };
        toggleAllBtn.MouseEnter += (_, _) => toggleAllBtn.Background = new SolidColorBrush(BgBtnHover);
        toggleAllBtn.MouseLeave += (_, _) => toggleAllBtn.Background = new SolidColorBrush(BgBtnIdle);
        toggleAllBtn.PreviewMouseLeftButtonDown += (_, ev) =>
        {
            ev.Handled = true;
            SettingsManager.Current.LumiHideExtraAudioApps = !hideAll;
            Populate(forceRebuild: true);
        };
        actions.Children.Add(toggleAllBtn);

        Grid.SetColumn(actions, 1);
        header.Children.Add(actions);
        return header;
    }

    private Border BuildQuickAudioAppCard(string channelName, AudioMixerHelper.MixerAppSnapshot app)
    {
        var capturedApp = app;
        bool isMuted = capturedApp.IsMuted;

        var card = new Border
        {
            CornerRadius = new CornerRadius(9),
            Background = new SolidColorBrush(BgCardIdle),
            BorderBrush = new SolidColorBrush(BorderCardIdle),
            BorderThickness = new Thickness(1),
            Padding = new Thickness(10, 7, 10, 7),
            Margin = new Thickness(0, 0, 0, 6)
        };

        var root = new StackPanel { Orientation = Orientation.Vertical };
        var topRow = new Grid { Margin = new Thickness(0, 0, 0, 5) };
        topRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        topRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        topRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        topRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

        var iconHost = new Border
        {
            Width = 20,
            Height = 20,
            CornerRadius = new CornerRadius(4),
            Margin = new Thickness(0, 0, 7, 0),
            Background = new SolidColorBrush(BgBtnIdle),
            Child = capturedApp.Icon != null
                ? new Image { Source = capturedApp.Icon, Width = 14, Height = 14, Stretch = Stretch.Uniform }
                : MakeGlyph("\uE7FC", 11, CyanAccent)
        };
        Grid.SetColumn(iconHost, 0);
        topRow.Children.Add(iconHost);

        var nameText = new TextBlock
        {
            Text = capturedApp.DisplayName,
            FontSize = 11.5,
            FontWeight = FontWeights.SemiBold,
            Foreground = new SolidColorBrush(TextPrimary),
            VerticalAlignment = VerticalAlignment.Center,
            TextTrimming = TextTrimming.CharacterEllipsis
        };
        Grid.SetColumn(nameText, 1);
        topRow.Children.Add(nameText);

        var chBadge = new Border
        {
            CornerRadius = new CornerRadius(5),
            Background = new SolidColorBrush(BgBtnIdle),
            Padding = new Thickness(5, 1, 5, 1),
            Margin = new Thickness(6, 0, 0, 0),
            VerticalAlignment = VerticalAlignment.Center,
            Child = new TextBlock
            {
                Text = channelName,
                FontSize = 9,
                Foreground = new SolidColorBrush(TextSecondary)
            }
        };
        Grid.SetColumn(chBadge, 2);
        topRow.Children.Add(chBadge);

        var hideOneBtn = new Border
        {
            Width = 18,
            Height = 18,
            CornerRadius = new CornerRadius(4),
            Background = Brushes.Transparent,
            Margin = new Thickness(4, 0, 0, 0),
            Cursor = Cursors.Hand,
            VerticalAlignment = VerticalAlignment.Center,
            ToolTip = Tr("Ocultar esta app de Multimedia", "Hide this app from Media"),
            Child = MakeGlyph("\uE711", 8.5, TextMuted)
        };
        hideOneBtn.MouseEnter += (_, _) => hideOneBtn.Background = new SolidColorBrush(BgBtnHover);
        hideOneBtn.MouseLeave += (_, _) => hideOneBtn.Background = Brushes.Transparent;
        hideOneBtn.PreviewMouseLeftButtonDown += (_, ev) =>
        {
            ev.Handled = true;
            string idToHide = string.IsNullOrWhiteSpace(capturedApp.ProcessName) ? capturedApp.DisplayName : capturedApp.ProcessName;
            var list = new List<string>(SettingsManager.Current.LumiHiddenAudioApps ?? []);
            if (!list.Any(x => x.Equals(idToHide, StringComparison.OrdinalIgnoreCase)))
            {
                list.Add(idToHide);
                SettingsManager.Current.LumiHiddenAudioApps = list;
                SettingsManager.SaveSettings();
            }
            Populate(forceRebuild: true);
        };
        Grid.SetColumn(hideOneBtn, 3);
        topRow.Children.Add(hideOneBtn);

        root.Children.Add(topRow);

        var volRow = new Grid();
        volRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        volRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        volRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(32) });

        var muteGlyph = MakeGlyph(isMuted ? "\uE74F" : "\uE767", 11.5, isMuted ? Color.FromRgb(0xFB, 0x71, 0x85) : TextSecondary);
        var muteBtn = new Border
        {
            Width = 22,
            Height = 22,
            CornerRadius = new CornerRadius(5),
            Background = Brushes.Transparent,
            Margin = new Thickness(0, 0, 6, 0),
            Cursor = Cursors.Hand,
            ToolTip = isMuted ? Tr("Activar sonido", "Unmute") : Tr("Silenciar", "Mute"),
            Child = muteGlyph
        };
        muteBtn.MouseEnter += (_, _) => muteBtn.Background = new SolidColorBrush(BgBtnHover);
        muteBtn.MouseLeave += (_, _) => muteBtn.Background = Brushes.Transparent;
        muteBtn.PreviewMouseLeftButtonDown += (_, ev) =>
        {
            ev.Handled = true;
            isMuted = !isMuted;
            AudioMixerHelper.SetAppMute(capturedApp.DeviceId, capturedApp.Key, isMuted);
            muteGlyph.Text = isMuted ? "\uE74F" : "\uE767";
            muteGlyph.Foreground = new SolidColorBrush(isMuted ? Color.FromRgb(0xFB, 0x71, 0x85) : TextSecondary);
        };
        Grid.SetColumn(muteBtn, 0);
        volRow.Children.Add(muteBtn);

        var pctText = new TextBlock
        {
            Text = $"{Math.Round(capturedApp.Volume * 100)}%",
            FontSize = 10,
            Foreground = new SolidColorBrush(TextSecondary),
            HorizontalAlignment = HorizontalAlignment.Right,
            VerticalAlignment = VerticalAlignment.Center
        };

        var slider = new Slider
        {
            Minimum = 0,
            Maximum = 100,
            Value = Math.Round(capturedApp.Volume * 100),
            VerticalAlignment = VerticalAlignment.Center,
            IsMoveToPointEnabled = true,
            Style = _slimSliderStyle
        };
        slider.PreviewMouseLeftButtonDown += (_, _) => _isDraggingSlider = true;
        slider.PreviewMouseLeftButtonUp += (_, _) => _isDraggingSlider = false;
        slider.LostMouseCapture += (_, _) => _isDraggingSlider = false;
        slider.ValueChanged += (_, ev) =>
        {
            if (!slider.IsMouseCaptureWithin && !_isDraggingSlider) return;
            float scalar = (float)(ev.NewValue / 100.0);
            pctText.Text = $"{Math.Round(ev.NewValue)}%";
            AudioMixerHelper.SetAppVolume(capturedApp.DeviceId, capturedApp.Key, scalar);
        };
        Grid.SetColumn(slider, 1);
        volRow.Children.Add(slider);

        Grid.SetColumn(pctText, 2);
        volRow.Children.Add(pctText);
        root.Children.Add(volRow);

        card.Child = root;
        return card;
    }

    private static bool IsBrowserProcess(string procName)
    {
        return procName.Equals("chrome", StringComparison.OrdinalIgnoreCase)
            || procName.Equals("msedge", StringComparison.OrdinalIgnoreCase)
            || procName.Equals("brave", StringComparison.OrdinalIgnoreCase)
            || procName.Equals("firefox", StringComparison.OrdinalIgnoreCase)
            || procName.Equals("opera", StringComparison.OrdinalIgnoreCase);
    }

    private static Border BuildChannelHeader(string channelName)
    {
        Color dotColor = channelName switch
        {
            "SONAR • AUX" => Color.FromRgb(0xA8, 0x55, 0xF7),
            "SONAR • MEDIOS" => Color.FromRgb(0xEC, 0x48, 0x99),
            "SONAR • EN JUEGO" => Color.FromRgb(0x22, 0xC5, 0x5E),
            "SONAR • CHAT" => Color.FromRgb(0x38, 0xBD, 0xF8),
            _ => CyanAccent
        };

        var st = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
        st.Children.Add(new Border
        {
            Width = 7,
            Height = 7,
            CornerRadius = new CornerRadius(3.5),
            Background = new SolidColorBrush(dotColor),
            Margin = new Thickness(0, 0, 6, 0),
            VerticalAlignment = VerticalAlignment.Center
        });
        st.Children.Add(new TextBlock
        {
            Text = channelName,
            FontSize = 9.5,
            FontWeight = FontWeights.Bold,
            Foreground = new SolidColorBrush(TextSecondary),
            VerticalAlignment = VerticalAlignment.Center
        });

        return new Border
        {
            Margin = new Thickness(2, 6, 0, 5),
            HorizontalAlignment = HorizontalAlignment.Left,
            Child = st
        };
    }

    private async Task RefreshYtmRepeatShuffleAsync()
    {
        try
        {
            var r = YtMusicApiBridge.GetRepeatModeAsync();
            var s = YtMusicApiBridge.GetShuffleStateAsync();
            await Task.WhenAll(r, s);
            _cachedYtmRepeatMode = r.Result;
            _cachedYtmShuffle = s.Result;
            Dispatcher.Invoke(() =>
            {
                if (IsVisible && !_isDraggingSlider)
                    Populate(forceRebuild: true);
            });
        }
        catch { }
    }

    private static string FormatTime(double totalSeconds)
    {
        if (double.IsNaN(totalSeconds) || double.IsInfinity(totalSeconds) || totalSeconds < 0)
            return "0:00";
        var ts = TimeSpan.FromSeconds(totalSeconds);
        return ts.Hours > 0 ? ts.ToString(@"h\:mm\:ss") : ts.ToString(@"m\:ss");
    }

    private UIElement BuildMultiBrowserCard(List<SessionSnapshot> browserSessions, string pinnedId, string activeId)
    {
        var primary = browserSessions.FirstOrDefault(x => x.SessionId == activeId)
                   ?? browserSessions.FirstOrDefault(x => x.IsPlaying)
                   ?? browserSessions[0];

        var outer = BuildSessionCardBorder(primary, pinnedId, activeId, out var cardStack);
        BuildPrimaryCardBody(primary, cardStack, isPinned: primary.SessionId == pinnedId, showPinBtn: true);

        // Mini-menu divider + list of browser video tabs
        cardStack.Children.Add(new Border
        {
            Height = 1,
            Background = new SolidColorBrush(DividerColor),
            Margin = new Thickness(0, 8, 0, 6)
        });

        string browserLabel = primary.ProcessName.ToUpperInvariant();
        cardStack.Children.Add(new TextBlock
        {
            Text = Tr($"PESTAÑAS / VIDEOS EN {browserLabel} ({browserSessions.Count})", $"TABS / VIDEOS IN {browserLabel} ({browserSessions.Count})"),
            FontSize = 9,
            FontWeight = FontWeights.Bold,
            Foreground = new SolidColorBrush(TextMuted),
            Margin = new Thickness(0, 0, 0, 4)
        });

        foreach (var sub in browserSessions)
        {
            bool isCur = sub.SessionId == primary.SessionId;
            var subRow = new Border
            {
                CornerRadius = new CornerRadius(6),
                Background = new SolidColorBrush(isCur ? AccentAlpha(0x20) : Color.FromArgb(0xFF, 0x1A, 0x1A, 0x1D)),
                BorderBrush = new SolidColorBrush(isCur ? AccentAlpha(0x55) : BorderCardIdle),
                BorderThickness = new Thickness(1),
                Padding = new Thickness(6, 5, 6, 5),
                Margin = new Thickness(0, 0, 0, 4),
                Cursor = Cursors.Hand
            };

            var sg = new Grid();
            sg.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            sg.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            sg.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            var miniThumb = new Border
            {
                Width = 28,
                Height = 28,
                CornerRadius = new CornerRadius(5),
                Margin = new Thickness(0, 0, 8, 0),
                Background = new SolidColorBrush(Color.FromArgb(0xFF, 0x2B, 0x2B, 0x30)),
                ClipToBounds = true
            };
            if (sub.Thumbnail != null)
                miniThumb.Background = new ImageBrush(sub.Thumbnail) { Stretch = Stretch.UniformToFill };
            else
                miniThumb.Child = MakeGlyph("\uE714", 12, TextSecondary);
            Grid.SetColumn(miniThumb, 0);
            sg.Children.Add(miniThumb);

            var txtStack = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
            txtStack.Children.Add(new TextBlock
            {
                Text = sub.Title,
                FontSize = 10.5,
                FontWeight = isCur ? FontWeights.SemiBold : FontWeights.Normal,
                Foreground = new SolidColorBrush(isCur ? TextPrimary : TextSecondary),
                TextTrimming = TextTrimming.CharacterEllipsis
            });
            txtStack.Children.Add(new TextBlock
            {
                Text = sub.IsPlaying ? Tr("Reproduciendo ahora", "Playing now") : (isCur ? Tr("En barra inferior", "Active in widget") : Tr("En pausa", "Paused")),
                FontSize = 9,
                Foreground = new SolidColorBrush(sub.IsPlaying ? CyanAccent : TextMuted)
            });
            Grid.SetColumn(txtStack, 1);
            sg.Children.Add(txtStack);

            var subPlayBtn = new Border
            {
                Width = 24,
                Height = 24,
                CornerRadius = new CornerRadius(5),
                Background = new SolidColorBrush(sub.IsPlaying ? CyanAccent : BgBtnIdle),
                Margin = new Thickness(6, 0, 0, 0),
                ToolTip = sub.IsPlaying ? Tr("Pausar y cambiar", "Pause & switch") : Tr("Reproducir y poner al frente en la barra", "Play & bring to taskbar"),
                Child = MakeGlyph(sub.IsPlaying ? "\uE769" : "\uE768", 10, sub.IsPlaying ? TextOnCyan : TextPrimary)
            };
            subPlayBtn.PreviewMouseLeftButtonDown += async (_, ev) =>
            {
                ev.Handled = true;
                try
                {
                    if (sub.Session.ControlSession != null)
                    {
                        await sub.Session.ControlSession.TryTogglePlayPauseAsync();
                        _mainWindow.PinSession(sub.SessionId);
                        await Task.Delay(180);
                        Populate(forceRebuild: true);
                        _mainWindow.UpdateTaskbar();
                    }
                }
                catch { }
            };
            Grid.SetColumn(subPlayBtn, 2);
            sg.Children.Add(subPlayBtn);

            subRow.Child = sg;
            subRow.MouseLeftButtonDown += (_, ev) =>
            {
                ev.Handled = true;
                _mainWindow.PinSession(sub.SessionId);
                Populate(forceRebuild: true);
            };
            cardStack.Children.Add(subRow);
        }

        return outer;
    }

    private UIElement BuildSessionCard(SessionSnapshot snap, string pinnedId, string activeId)
    {
        var card = BuildSessionCardBorder(snap, pinnedId, activeId, out var cardStack);
        BuildPrimaryCardBody(snap, cardStack, isPinned: snap.SessionId == pinnedId, showPinBtn: true);
        return card;
    }

    private Border BuildSessionCardBorder(SessionSnapshot snap, string pinnedId, string activeId, out StackPanel cardStack)
    {
        bool isSelected = snap.SessionId == activeId;

        var outerGrid = new Grid();
        if (isSelected)
        {
            outerGrid.Children.Add(new Border
            {
                Width = 3,
                CornerRadius = new CornerRadius(2),
                Background = new SolidColorBrush(CyanAccent),
                HorizontalAlignment = HorizontalAlignment.Left,
                Margin = new Thickness(0, 6, 0, 6)
            });
        }

        cardStack = new StackPanel
        {
            Orientation = Orientation.Vertical,
            Margin = new Thickness(isSelected ? 8 : 0, 0, 0, 0)
        };
        outerGrid.Children.Add(cardStack);

        var card = new Border
        {
            CornerRadius = new CornerRadius(9),
            Padding = new Thickness(10, 9, 10, 9),
            Margin = new Thickness(0, 0, 0, 7),
            Cursor = Cursors.Arrow,
            Background = new SolidColorBrush(isSelected ? BgCardActive : BgCardIdle),
            BorderBrush = new SolidColorBrush(isSelected ? BorderCardActive : BorderCardIdle),
            BorderThickness = new Thickness(1),
            Child = outerGrid
        };

        card.MouseEnter += (_, _) =>
        {
            if (!isSelected) card.Background = new SolidColorBrush(BgCardHover);
        };
        card.MouseLeave += (_, _) =>
        {
            if (!isSelected) card.Background = new SolidColorBrush(BgCardIdle);
        };

        return card;
    }

    private void BuildPrimaryCardBody(SessionSnapshot snap, StackPanel cardStack, bool isPinned, bool showPinBtn)
    {
        string sessionId = snap.SessionId;
        (string appName, ImageSource? appIcon) = MediaPlayerData.GetAndCacheMediaPlayerData(sessionId);
        if (string.IsNullOrWhiteSpace(appName)) appName = sessionId;
        bool isYtm = YtMusicApiBridge.IsYtMusicSession(sessionId);

        // --- Row 1: Cover Art + Song Metadata + Pin & Pop-Out Buttons ---
        var row = new Grid();
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

        var artContainer = new Grid { Width = 40, Height = 40, Margin = new Thickness(0, 0, 10, 0) };
        var artBorder = new Border
        {
            CornerRadius = new CornerRadius(7),
            Background = new SolidColorBrush(Color.FromArgb(0xFF, 0x2B, 0x2B, 0x30)),
            ClipToBounds = true
        };
        if (snap.Thumbnail != null)
        {
            artBorder.Background = new ImageBrush(snap.Thumbnail) { Stretch = Stretch.UniformToFill };
        }
        else
        {
            artBorder.Child = new AmongUsWalkerControl
            {
                Width = 34,
                Height = 34,
                ReactToAudio = false,
                IsWalking = false,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center
            };
        }

        artContainer.Children.Add(artBorder);
        if (appIcon != null)
        {
            artContainer.Children.Add(new Border
            {
                Width = 15,
                Height = 15,
                CornerRadius = new CornerRadius(7.5),
                Background = new SolidColorBrush(BgWindow),
                BorderBrush = new SolidColorBrush(BorderCardIdle),
                BorderThickness = new Thickness(1),
                HorizontalAlignment = HorizontalAlignment.Right,
                VerticalAlignment = VerticalAlignment.Bottom,
                Margin = new Thickness(0, 0, -2, -2),
                Child = new Image { Source = appIcon, Width = 10, Height = 10 }
            });
        }
        Grid.SetColumn(artContainer, 0);
        row.Children.Add(artContainer);

        var infoStack = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
        var topMeta = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 0, 2) };
        topMeta.Children.Add(new TextBlock
        {
            Text = appName,
            FontSize = 10,
            FontWeight = FontWeights.SemiBold,
            Foreground = new SolidColorBrush(snap.IsPlaying ? CyanAccent : TextSecondary)
        });
        topMeta.Children.Add(new TextBlock
        {
            Text = snap.IsPlaying ? "  •  Sonando" : "  •  En pausa",
            FontSize = 10,
            Foreground = new SolidColorBrush(snap.IsPlaying ? CyanAccent : TextMuted)
        });
        if (isPinned)
        {
            topMeta.Children.Add(new TextBlock
            {
                Text = Tr("  •  Fijado", "  •  Pinned"),
                FontSize = 9.5,
                FontWeight = FontWeights.SemiBold,
                Foreground = new SolidColorBrush(CyanAccent)
            });
        }
        infoStack.Children.Add(topMeta);

        infoStack.Children.Add(new TextBlock
        {
            Text = snap.Title,
            FontSize = 12,
            FontWeight = FontWeights.SemiBold,
            Foreground = new SolidColorBrush(TextPrimary),
            TextTrimming = TextTrimming.CharacterEllipsis
        });

        if (!string.IsNullOrWhiteSpace(snap.Artist))
        {
            infoStack.Children.Add(new TextBlock
            {
                Text = snap.Artist,
                FontSize = 10.5,
                Foreground = new SolidColorBrush(TextSecondary),
                TextTrimming = TextTrimming.CharacterEllipsis
            });
        }
        Grid.SetColumn(infoStack, 1);
        row.Children.Add(infoStack);

        var rightBtns = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(8, 0, 0, 0) };

        var openBtn = MakeIconSquareBtn("\uE8A7", false, Tr("Traer aplicación al frente", "Bring app to front"), 26);
        openBtn.Margin = new Thickness(0, 0, 5, 0);
        openBtn.PreviewMouseLeftButtonDown += (_, ev) =>
        {
            ev.Handled = true;
            YtMusicApiBridge.TryBringSessionWindowToFront(sessionId);
        };
        rightBtns.Children.Add(openBtn);

        var moreBtn = MakeIconSquareBtn("\uE712", false, isPinned ? Tr("Más opciones (Fijado en barra)", "More options (Pinned)") : Tr("Más opciones", "More options"), 26);
        if (isPinned)
        {
            moreBtn.BorderBrush = new SolidColorBrush(CyanAccent);
            moreBtn.BorderThickness = new Thickness(1);
            if (moreBtn.Child is TextBlock g) g.Foreground = new SolidColorBrush(CyanAccent);
        }
        moreBtn.PreviewMouseLeftButtonDown += (_, ev) => { ev.Handled = true; };
        moreBtn.PreviewMouseLeftButtonUp += (_, ev) =>
        {
            ev.Handled = true;
            ShowCardOptionsPopup(moreBtn, snap, showPinBtn, isPinned);
        };
        rightBtns.Children.Add(moreBtn);
        Grid.SetColumn(rightBtns, 2);
        row.Children.Add(rightBtns);
        cardStack.Children.Add(row);

        // --- Row 2: Crisp Transport Controls (Segoe Fluent Icons) ---
        var controlsRow = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Margin = new Thickness(0, 8, 0, 0),
            HorizontalAlignment = HorizontalAlignment.Left
        };

        var prevBtn = MakeIconSquareBtn("\uE892", false, Tr("Anterior", "Previous"), 30, 26);
        prevBtn.Margin = new Thickness(0, 0, 6, 0);
        prevBtn.PreviewMouseLeftButtonDown += async (_, ev) =>
        {
            ev.Handled = true;
            try
            {
                if (snap.Session.ControlSession != null)
                {
                    await snap.Session.ControlSession.TrySkipPreviousAsync();
                    await Task.Delay(180);
                    Populate(forceRebuild: true);
                    _mainWindow.UpdateTaskbar();
                }
            }
            catch { }
        };
        controlsRow.Children.Add(prevBtn);

        var playBtn = MakeIconSquareBtn(snap.IsPlaying ? "\uE769" : "\uE768", snap.IsPlaying, snap.IsPlaying ? Tr("Pausar", "Pause") : Tr("Reproducir", "Play"), 34, 26);
        playBtn.Margin = new Thickness(0, 0, 6, 0);
        playBtn.PreviewMouseLeftButtonDown += async (_, ev) =>
        {
            ev.Handled = true;
            try
            {
                if (snap.Session.ControlSession != null)
                {
                    await snap.Session.ControlSession.TryTogglePlayPauseAsync();
                    await Task.Delay(180);
                    Populate(forceRebuild: true);
                    _mainWindow.UpdateTaskbar();
                }
            }
            catch { }
        };
        controlsRow.Children.Add(playBtn);

        var nextBtn = MakeIconSquareBtn("\uE893", false, Tr("Siguiente", "Next"), 30, 26);
        nextBtn.Margin = new Thickness(0, 0, 6, 0);
        nextBtn.PreviewMouseLeftButtonDown += async (_, ev) =>
        {
            ev.Handled = true;
            try
            {
                if (snap.Session.ControlSession != null)
                {
                    await snap.Session.ControlSession.TrySkipNextAsync();
                    await Task.Delay(180);
                    Populate(forceRebuild: true);
                    _mainWindow.UpdateTaskbar();
                }
            }
            catch { }
        };
        controlsRow.Children.Add(nextBtn);

        bool showRepeat = isYtm || (snap.PlaybackInfo?.Controls?.IsRepeatEnabled == true);
        if (showRepeat)
        {
            bool repOn;
            string repGlyph;
            if (isYtm)
            {
                repOn = string.Equals(_cachedYtmRepeatMode, "ALL", StringComparison.OrdinalIgnoreCase) ||
                        string.Equals(_cachedYtmRepeatMode, "ONE", StringComparison.OrdinalIgnoreCase);
                repGlyph = string.Equals(_cachedYtmRepeatMode, "ONE", StringComparison.OrdinalIgnoreCase) ? "\uE8ED" : "\uE8EE";
            }
            else
            {
                var mode = snap.PlaybackInfo?.AutoRepeatMode ?? MediaPlaybackAutoRepeatMode.None;
                repOn = mode != MediaPlaybackAutoRepeatMode.None;
                repGlyph = mode == MediaPlaybackAutoRepeatMode.Track ? "\uE8ED" : "\uE8EE";
            }

            var repeatBtn = MakeIconSquareBtn(repGlyph, repOn, Tr("Repetir", "Repeat"), 30, 26);
            repeatBtn.Margin = new Thickness(0, 0, 6, 0);
            repeatBtn.PreviewMouseLeftButtonDown += async (_, ev) =>
            {
                ev.Handled = true;
                try
                {
                    if (isYtm)
                    {
                        _cachedYtmRepeatMode = await YtMusicApiBridge.SwitchRepeatAsync();
                    }
                    else if (snap.Session.ControlSession != null)
                    {
                        var cur = snap.Session.ControlSession.GetPlaybackInfo()?.AutoRepeatMode ?? MediaPlaybackAutoRepeatMode.None;
                        var next = cur switch
                        {
                            MediaPlaybackAutoRepeatMode.None => MediaPlaybackAutoRepeatMode.List,
                            MediaPlaybackAutoRepeatMode.List => MediaPlaybackAutoRepeatMode.Track,
                            _ => MediaPlaybackAutoRepeatMode.None
                        };
                        await snap.Session.ControlSession.TryChangeAutoRepeatModeAsync(next);
                        await Task.Delay(120);
                    }
                    Populate(forceRebuild: true);
                }
                catch { }
            };
            controlsRow.Children.Add(repeatBtn);
        }

        bool showShuffle = isYtm || (snap.PlaybackInfo?.Controls?.IsShuffleEnabled == true);
        if (showShuffle)
        {
            bool shufOn = isYtm
                ? (_cachedYtmShuffle == true)
                : (snap.PlaybackInfo?.IsShuffleActive == true);

            var shuffleBtn = MakeIconSquareBtn("\uE8B1", shufOn, Tr("Aleatorio", "Shuffle"), 30, 26);
            shuffleBtn.PreviewMouseLeftButtonDown += async (_, ev) =>
            {
                ev.Handled = true;
                try
                {
                    if (isYtm)
                    {
                        _cachedYtmShuffle = await YtMusicApiBridge.ToggleShuffleAsync();
                    }
                    else if (snap.Session.ControlSession != null)
                    {
                        bool cur = snap.Session.ControlSession.GetPlaybackInfo()?.IsShuffleActive == true;
                        await snap.Session.ControlSession.TryChangeShuffleActiveAsync(!cur);
                        await Task.Delay(120);
                    }
                    Populate(forceRebuild: true);
                }
                catch { }
            };
            controlsRow.Children.Add(shuffleBtn);
        }

        if (isYtm && SettingsManager.Current.LumiSearchAndQueueEnabled)
        {
            var queueToggleBtn = MakeIconSquareBtn("\uE90B", _ytmQueueExpanded, Tr("Ver cola de YouTube Music", "Show YouTube Music queue"), 30, 26);
            queueToggleBtn.Margin = new Thickness(6, 0, 0, 0);
            queueToggleBtn.PreviewMouseLeftButtonDown += async (_, ev) =>
            {
                ev.Handled = true;
                _ytmQueueExpanded = !_ytmQueueExpanded;
                if (_ytmQueueExpanded)
                    _cachedYtmQueue = await YtMusicApiBridge.GetDetailedQueueItemsAsync();
                Populate(forceRebuild: true);
                RepositionAboveTaskbar();
            };
            controlsRow.Children.Add(queueToggleBtn);
        }

        cardStack.Children.Add(controlsRow);

        if (snap.Timeline != null)
        {
            double maxSec = snap.Timeline.MaxSeekTime > snap.Timeline.StartTime
                ? (snap.Timeline.MaxSeekTime - snap.Timeline.StartTime).TotalSeconds
                : (snap.Timeline.EndTime - snap.Timeline.StartTime).TotalSeconds;

            if (maxSec > 0.5)
            {
                double CalcCurrentPos(GlobalSystemMediaTransportControlsSessionTimelineProperties tl, bool playing)
                {
                    double p = (tl.Position - tl.StartTime).TotalSeconds;
                    if (playing && tl.LastUpdatedTime != default)
                    {
                        TimeSpan utcDiff = DateTimeOffset.UtcNow - tl.LastUpdatedTime.ToUniversalTime();
                        TimeSpan localDiff = DateTime.Now - tl.LastUpdatedTime.DateTime;
                        double delta = Math.Abs(utcDiff.TotalMinutes) < 30 ? utcDiff.TotalSeconds : localDiff.TotalSeconds;
                        if (delta > 0 && delta < maxSec) p += delta;
                    }
                    return Math.Clamp(p, 0, maxSec);
                }

                double posSec = CalcCurrentPos(snap.Timeline, snap.IsPlaying);

                var seekGrid = new Grid { Margin = new Thickness(0, 8, 0, 0) };
                seekGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
                seekGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
                seekGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

                var curLbl = new TextBlock
                {
                    Text = FormatTime(posSec),
                    FontSize = 9.5,
                    Foreground = new SolidColorBrush(TextSecondary),
                    VerticalAlignment = VerticalAlignment.Center,
                    Margin = new Thickness(0, 0, 8, 0)
                };
                Grid.SetColumn(curLbl, 0);
                seekGrid.Children.Add(curLbl);

                var endLbl = new TextBlock
                {
                    Text = FormatTime(maxSec),
                    FontSize = 9.5,
                    Foreground = new SolidColorBrush(TextSecondary),
                    VerticalAlignment = VerticalAlignment.Center,
                    Margin = new Thickness(8, 0, 0, 0)
                };
                Grid.SetColumn(endLbl, 2);
                seekGrid.Children.Add(endLbl);

                var seekSlider = new Slider
                {
                    Minimum = 0,
                    Maximum = maxSec,
                    Value = posSec,
                    VerticalAlignment = VerticalAlignment.Center,
                    IsMoveToPointEnabled = true
                };
                if (_slimSliderStyle != null) seekSlider.Style = _slimSliderStyle;

                seekSlider.PreviewMouseLeftButtonDown += (_, _) => { _isDraggingSlider = true; };
                seekSlider.LostMouseCapture += (_, _) => { _isDraggingSlider = false; };
                seekSlider.ValueChanged += (_, args) =>
                {
                    if (_isDraggingSlider)
                        curLbl.Text = FormatTime(args.NewValue);
                };
                seekSlider.PreviewMouseLeftButtonUp += async (_, _) =>
                {
                    double targetSec = seekSlider.Value;
                    _isDraggingSlider = false;
                    try
                    {
                        if (snap.Session.ControlSession != null)
                        {
                            long ticks = (snap.Timeline.StartTime + TimeSpan.FromSeconds(targetSec)).Ticks;
                            await snap.Session.ControlSession.TryChangePlaybackPositionAsync(ticks);
                        }
                    }
                    catch { }
                };
                Grid.SetColumn(seekSlider, 1);
                seekGrid.Children.Add(seekSlider);
                cardStack.Children.Add(seekGrid);

                // In-place zero-flicker live updater
                _liveUpdaters.Add(() =>
                {
                    if (_isDraggingSlider || snap.Session.ControlSession == null) return;
                    try
                    {
                        var liveTl = snap.Session.ControlSession.GetTimelineProperties();
                        if (liveTl == null) return;
                        double livePos = CalcCurrentPos(liveTl, snap.IsPlaying);
                        seekSlider.Value = livePos;
                        curLbl.Text = FormatTime(livePos);
                    }
                    catch { }
                });
            }
        }

        // --- Row 4: Per-App Live Volume Slider + Mute ---
        if (snap.AudioInfo != null)
        {
            var volGrid = new Grid { Margin = new Thickness(0, 6, 0, 0) };
            volGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            volGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            volGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            bool localMuted = snap.AudioInfo.IsMuted;
            var muteGlyph = MakeGlyph(localMuted ? "\uE74F" : "\uE767", 11.5,
                localMuted ? Color.FromRgb(0xFB, 0x71, 0x85) : TextSecondary);
            var muteBtn = new Border
            {
                Width = 22,
                Height = 20,
                CornerRadius = new CornerRadius(5),
                Background = Brushes.Transparent,
                Margin = new Thickness(0, 0, 6, 0),
                Cursor = Cursors.Hand,
                ToolTip = "Silenciar / Reactivar esta aplicación",
                Child = muteGlyph
            };
            muteBtn.PreviewMouseLeftButtonDown += (_, ev) =>
            {
                ev.Handled = true;
                YtMusicApiBridge.SetSessionAudioVolume(sessionId, null, toggleMute: true);
                Populate(forceRebuild: true);
            };
            Grid.SetColumn(muteBtn, 0);
            volGrid.Children.Add(muteBtn);

            var pctText = new TextBlock
            {
                Text = localMuted ? "Mudo" : $"{Math.Round(snap.AudioInfo.Volume * 100)}%",
                FontSize = 10,
                Width = 36,
                TextAlignment = TextAlignment.Right,
                Foreground = new SolidColorBrush(TextSecondary),
                VerticalAlignment = VerticalAlignment.Center
            };
            Grid.SetColumn(pctText, 2);
            volGrid.Children.Add(pctText);

            var volSlider = new Slider
            {
                Minimum = 0,
                Maximum = 100,
                Value = Math.Round(snap.AudioInfo.Volume * 100),
                VerticalAlignment = VerticalAlignment.Center,
                IsMoveToPointEnabled = true
            };
            if (_slimSliderStyle != null) volSlider.Style = _slimSliderStyle;

            volSlider.PreviewMouseLeftButtonDown += (_, _) => { _isDraggingSlider = true; };
            volSlider.PreviewMouseLeftButtonUp += (_, _) => { _isDraggingSlider = false; };
            volSlider.LostMouseCapture += (_, _) => { _isDraggingSlider = false; };
            volSlider.ValueChanged += (_, args) =>
            {
                float v = (float)(args.NewValue / 100.0);
                YtMusicApiBridge.SetSessionAudioVolume(sessionId, v, toggleMute: false);
                if (v > 0.001f && localMuted)
                {
                    localMuted = false;
                    muteGlyph.Text = "\uE767";
                    muteGlyph.Foreground = new SolidColorBrush(TextSecondary);
                }
                pctText.Text = $"{Math.Round(args.NewValue)}%";
            };
            Grid.SetColumn(volSlider, 1);
            volGrid.Children.Add(volSlider);

            cardStack.Children.Add(volGrid);
        }

        if (isYtm && _ytmQueueExpanded)
            cardStack.Children.Add(BuildYtmQueueQuickPanel());
    }

    private UIElement BuildYtmQueueQuickPanel()
    {
        var box = new Border
        {
            CornerRadius = new CornerRadius(7),
            Background = new SolidColorBrush(Color.FromArgb(0xFF, 0x1A, 0x1A, 0x1E)),
            BorderBrush = new SolidColorBrush(BorderCardIdle),
            BorderThickness = new Thickness(1),
            Padding = new Thickness(7, 6, 7, 6),
            Margin = new Thickness(0, 8, 0, 0)
        };

        var outer = new StackPanel { Orientation = Orientation.Vertical };
        var header = new Grid { Margin = new Thickness(2, 0, 2, 5) };
        header.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        header.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

        header.Children.Add(new TextBlock
        {
            Text = Tr("COLA DE REPRODUCCIÓN", "PLAYBACK QUEUE"),
            FontSize = 9,
            FontWeight = FontWeights.Bold,
            Foreground = new SolidColorBrush(TextMuted),
            VerticalAlignment = VerticalAlignment.Center
        });

        var refreshBtn = MakeGlyph("\uE72C", 10, TextSecondary);
        var refreshHost = new Border
        {
            Width = 18,
            Height = 18,
            CornerRadius = new CornerRadius(4),
            Background = Brushes.Transparent,
            Cursor = Cursors.Hand,
            ToolTip = Tr("Actualizar cola", "Refresh queue"),
            Child = refreshBtn
        };
        refreshHost.MouseEnter += (_, _) => refreshHost.Background = new SolidColorBrush(BgBtnHover);
        refreshHost.MouseLeave += (_, _) => refreshHost.Background = Brushes.Transparent;
        refreshHost.PreviewMouseLeftButtonDown += async (_, ev) =>
        {
            ev.Handled = true;
            _cachedYtmQueue = await YtMusicApiBridge.GetDetailedQueueItemsAsync();
            Populate(forceRebuild: true);
        };
        Grid.SetColumn(refreshHost, 1);
        header.Children.Add(refreshHost);
        outer.Children.Add(header);

        int selIdx = _cachedYtmQueue.FindIndex(q => q.Selected);
        var slice = selIdx >= 0
            ? _cachedYtmQueue.Skip(selIdx).Take(7).ToList()
            : _cachedYtmQueue.Take(7).ToList();

        if (slice.Count == 0)
        {
            outer.Children.Add(new TextBlock
            {
                Text = Tr("Sin elementos en la cola o YTM en espera.", "No queue items or YTM idle."),
                FontSize = 10,
                Foreground = new SolidColorBrush(TextSecondary),
                Margin = new Thickness(2, 2, 2, 2)
            });
            box.Child = outer;
            return box;
        }

        var itemsStack = new StackPanel { Orientation = Orientation.Vertical };
        foreach (var item in slice)
        {
            var captured = item;
            var qRow = new Border
            {
                CornerRadius = new CornerRadius(5),
                Background = new SolidColorBrush(captured.Selected ? AccentAlpha(0x22) : Colors.Transparent),
                Padding = new Thickness(5, 4, 5, 4),
                Margin = new Thickness(0, 0, 0, 2),
                Cursor = Cursors.Hand
            };
            qRow.MouseEnter += (_, _) =>
            {
                if (!captured.Selected) qRow.Background = new SolidColorBrush(BgBtnIdle);
            };
            qRow.MouseLeave += (_, _) =>
            {
                if (!captured.Selected) qRow.Background = Brushes.Transparent;
            };

            var rg = new Grid();
            rg.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            rg.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            rg.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            rg.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            var indicator = MakeGlyph(captured.Selected ? "\uE768" : "\uE8D6", 9.5, captured.Selected ? CyanAccent : TextMuted);
            indicator.Margin = new Thickness(0, 0, 6, 0);
            Grid.SetColumn(indicator, 0);
            rg.Children.Add(indicator);

            var metaStack = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
            metaStack.Children.Add(new TextBlock
            {
                Text = captured.Title,
                FontSize = 10.5,
                FontWeight = captured.Selected ? FontWeights.SemiBold : FontWeights.Normal,
                Foreground = new SolidColorBrush(captured.Selected ? TextPrimary : TextSecondary),
                TextTrimming = TextTrimming.CharacterEllipsis
            });
            if (!string.IsNullOrWhiteSpace(captured.Artist))
            {
                metaStack.Children.Add(new TextBlock
                {
                    Text = captured.Artist,
                    FontSize = 9,
                    Foreground = new SolidColorBrush(TextMuted),
                    TextTrimming = TextTrimming.CharacterEllipsis
                });
            }
            Grid.SetColumn(metaStack, 1);
            rg.Children.Add(metaStack);

            if (!string.IsNullOrWhiteSpace(captured.Duration))
            {
                var durTxt = new TextBlock
                {
                    Text = captured.Duration,
                    FontSize = 9,
                    Foreground = new SolidColorBrush(TextMuted),
                    VerticalAlignment = VerticalAlignment.Center,
                    Margin = new Thickness(6, 0, 4, 0)
                };
                Grid.SetColumn(durTxt, 2);
                rg.Children.Add(durTxt);
            }

            if (!captured.Selected)
            {
                var removeBtn = new Border
                {
                    Width = 18,
                    Height = 18,
                    CornerRadius = new CornerRadius(4),
                    Background = Brushes.Transparent,
                    Margin = new Thickness(2, 0, 0, 0),
                    Cursor = Cursors.Hand,
                    ToolTip = Tr("Quitar de la cola", "Remove from queue"),
                    Child = MakeGlyph("\uE711", 8.5, TextMuted)
                };
                removeBtn.MouseEnter += (_, _) => removeBtn.Background = new SolidColorBrush(BgBtnHover);
                removeBtn.MouseLeave += (_, _) => removeBtn.Background = Brushes.Transparent;
                removeBtn.PreviewMouseLeftButtonDown += async (_, ev) =>
                {
                    ev.Handled = true;
                    if (await YtMusicApiBridge.RemoveFromQueueIndexAsync(captured.Index))
                    {
                        _cachedYtmQueue = await YtMusicApiBridge.GetDetailedQueueItemsAsync();
                        Populate(forceRebuild: true);
                    }
                };
                Grid.SetColumn(removeBtn, 3);
                rg.Children.Add(removeBtn);
            }

            qRow.Child = rg;
            qRow.MouseLeftButtonDown += async (_, ev) =>
            {
                ev.Handled = true;
                if (await YtMusicApiBridge.JumpToQueueIndexAsync(captured.Index))
                {
                    await Task.Delay(180);
                    _cachedYtmQueue = await YtMusicApiBridge.GetDetailedQueueItemsAsync();
                    _mainWindow.UpdateTaskbar();
                    Populate(forceRebuild: true);
                }
            };
            itemsStack.Children.Add(qRow);
        }

        outer.Children.Add(new ScrollViewer
        {
            MaxHeight = 148,
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
            HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
            Content = itemsStack
        });

        box.Child = outer;
        return box;
    }

    private void SwitchTab(bool isMixer)
    {
        if (_isMixerTab == isMixer) return;
        _isMixerTab = isMixer;

        try { if (_activeOptionsPopup != null) _activeOptionsPopup.IsOpen = false; } catch { }

        _mediaTabChip.Background = isMixer ? Brushes.Transparent : new SolidColorBrush(CyanAccent);
        _mediaTabText.Foreground = new SolidColorBrush(isMixer ? TextSecondary : TextOnCyan);

        _mixerTabChip.Background = isMixer ? new SolidColorBrush(CyanAccent) : Brushes.Transparent;
        _mixerTabIcon.Foreground = new SolidColorBrush(isMixer ? TextOnCyan : TextSecondary);
        _mixerTabText.Foreground = new SolidColorBrush(isMixer ? TextOnCyan : TextSecondary);

        _mediaTabContainer.Visibility = isMixer ? Visibility.Collapsed : Visibility.Visible;
        _mixerTabContainer.Visibility = isMixer ? Visibility.Visible : Visibility.Collapsed;

        if (isMixer)
        {
            if (YtMusicApiBridge.IsSteelSeriesInstalled())
                _ = RefreshSonarRoutingAsync();
            PopulateMixer(forceRebuild: _mixerPanel.Children.Count == 0);
        }
        else
        {
            Populate(forceRebuild: _listPanel.Children.Count == 0);
        }
    }

    private void ShowCardOptionsPopup(Border anchor, SessionSnapshot snap, bool showPinBtn, bool isPinned)
    {
        if (_activeOptionsPopup != null && _activeOptionsPopup.PlacementTarget == anchor && _activeOptionsPopup.IsOpen)
        {
            _activeOptionsPopup.IsOpen = false;
            return;
        }
        if (_lastOptionsPopupAnchor == anchor && (DateTime.UtcNow - _lastOptionsPopupClosedUtc).TotalMilliseconds < 250)
            return;
        try { if (_activeOptionsPopup != null) _activeOptionsPopup.IsOpen = false; } catch { }

        _suppressDeactivateClose = true;

        var menuStack = new StackPanel { Orientation = Orientation.Vertical, MinWidth = 175 };
        var popup = new Popup
        {
            PlacementTarget = anchor,
            Placement = PlacementMode.Bottom,
            VerticalOffset = 4,
            HorizontalOffset = -140,
            StaysOpen = false,
            AllowsTransparency = true
        };

        void CloseMenuAndRestoreFocus()
        {
            popup.IsOpen = false;
            try { Activate(); } catch { }
        }

        if (showPinBtn)
        {
            menuStack.Children.Add(MakePopupMenuItem(
                "\uE718",
                isPinned ? Tr("Quitar fijado", "Unpin") : Tr("Fijar en la barra", "Pin to taskbar"),
                isPinned,
                () =>
                {
                    CloseMenuAndRestoreFocus();
                    _mainWindow.PinSession(isPinned ? null : snap.SessionId);
                    Populate(forceRebuild: true);
                }));
        }

        if (!string.IsNullOrEmpty(SettingsManager.Current.PinnedSessionId))
        {
            menuStack.Children.Add(MakePopupMenuItem(
                "\uE8EE",
                Tr("Prioridad Auto", "Auto Priority"),
                false,
                () =>
                {
                    CloseMenuAndRestoreFocus();
                    _mainWindow.PinSession(null);
                    Populate(forceRebuild: true);
                }));
        }

        bool isMuted = snap.AudioInfo?.IsMuted ?? (AudioMixerHelper.IsProcessMuted(snap.ProcessName) ?? false);
        menuStack.Children.Add(MakePopupMenuItem(
            isMuted ? "\uE767" : "\uE74F",
            isMuted ? Tr("Activar sonido", "Unmute app") : Tr("Silenciar app", "Mute app"),
            isMuted,
            () =>
            {
                CloseMenuAndRestoreFocus();
                if (!YtMusicApiBridge.SetSessionAudioVolume(snap.SessionId, null, toggleMute: true))
                    AudioMixerHelper.ToggleMuteForProcessName(snap.ProcessName);
                Populate(forceRebuild: true);
            }));

        if (SettingsManager.Current.LumiMixerEnabled)
        {
            menuStack.Children.Add(new Border
            {
                Height = 1,
                Background = new SolidColorBrush(DividerColor),
                Margin = new Thickness(4, 3, 4, 3)
            });

            menuStack.Children.Add(MakePopupMenuItem(
                "\uE9E9",
                Tr("Abrir en Mezclador", "Open in Mixer"),
                false,
                () =>
                {
                    CloseMenuAndRestoreFocus();
                    SwitchTab(isMixer: true);
                }));
        }

        popup.Child = new Border
        {
            CornerRadius = new CornerRadius(9),
            Background = new SolidColorBrush(BgWindow),
            BorderBrush = new SolidColorBrush(BorderWindow),
            BorderThickness = new Thickness(1),
            Padding = new Thickness(5),
            Margin = new Thickness(6),
            Effect = new DropShadowEffect
            {
                BlurRadius = 14,
                ShadowDepth = 3,
                Opacity = 0.7,
                Color = Colors.Black
            },
            Child = menuStack
        };

        popup.Closed += (_, _) =>
        {
            if (_activeOptionsPopup == popup) _activeOptionsPopup = null;
            _lastOptionsPopupClosedUtc = DateTime.UtcNow;
            _lastOptionsPopupAnchor = anchor;
            Dispatcher.BeginInvoke(DispatcherPriority.Background, new Action(() =>
            {
                if (_activeOptionsPopup == null)
                    _suppressDeactivateClose = false;
            }));
        };

        _activeOptionsPopup = popup;
        popup.IsOpen = true;
    }

    private Border MakePopupMenuItem(string glyph, string text, bool accent, Action onClick)
    {
        var st = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
        var ic = MakeGlyph(glyph, 11, accent ? CyanAccent : TextSecondary);
        ic.Width = 16;
        ic.Margin = new Thickness(0, 0, 8, 0);
        st.Children.Add(ic);
        st.Children.Add(new TextBlock
        {
            Text = text,
            FontSize = 11,
            FontWeight = accent ? FontWeights.SemiBold : FontWeights.Normal,
            Foreground = new SolidColorBrush(accent ? CyanAccent : TextPrimary),
            VerticalAlignment = VerticalAlignment.Center
        });

        var item = new Border
        {
            CornerRadius = new CornerRadius(6),
            Background = Brushes.Transparent,
            Padding = new Thickness(8, 6, 10, 6),
            Cursor = Cursors.Hand,
            Child = st
        };
        item.MouseEnter += (_, _) => item.Background = new SolidColorBrush(BgBtnHover);
        item.MouseLeave += (_, _) => item.Background = Brushes.Transparent;
        item.PreviewMouseLeftButtonDown += (_, ev) =>
        {
            ev.Handled = true;
            onClick();
        };
        return item;
    }

    public void PopulateMixer(bool forceRebuild = false)
    {
        _ = PopulateMixerAsync(forceRebuild);
    }

    private async Task PopulateMixerAsync(bool forceRebuild)
    {
        if (_isClosed || _isDraggingSlider) return;
        if (!forceRebuild && _activeOptionsPopup != null && _activeOptionsPopup.IsOpen) return;

        if (_mixerPopulateInFlight)
        {
            if (forceRebuild) _pendingForceMixerPopulate = true;
            return;
        }

        _mixerPopulateInFlight = true;
        try
        {
            if (SettingsManager.Current.LumiSonarIntegrationEnabled && _sonarRoutingState == null && YtMusicApiBridge.IsSteelSeriesInstalled())
                _ = RefreshSonarRoutingAsync();

            var (devices, captureDevices, defaultOutputName) = await Task.Run(() =>
            {
                var d = AudioMixerHelper.GetPlaybackDevicesWithApps();
                var c = AudioMixerHelper.GetCaptureDevices();
                var o = YtMusicApiBridge.GetDefaultAudioOutputDisplayName();
                return (d, c, o);
            });

            if (_isClosed || _isDraggingSlider) return;
            if (!forceRebuild && _activeOptionsPopup != null && _activeOptionsPopup.IsOpen) return;

            var defaultMic = captureDevices.FirstOrDefault(d => d.IsDefault) ?? captureDevices.FirstOrDefault();
            RefreshMicFooterButton(defaultMic, usePreloaded: true);
            _lastMixerDevices = devices;
            _lastCaptureDevices = captureDevices;
            if (!string.IsNullOrEmpty(defaultOutputName))
                _footerOutputText.Text = defaultOutputName;

            ApplyPopulatedMixer(devices, captureDevices, defaultMic, forceRebuild);
        }
        catch (Exception ex)
        {
            Logger.Debug(ex, "SourcesHubWindow.PopulateMixerAsync failed");
        }
        finally
        {
            _mixerPopulateInFlight = false;
            if (_pendingForceMixerPopulate && !_isClosed)
            {
                _pendingForceMixerPopulate = false;
                _ = PopulateMixerAsync(forceRebuild: true);
            }
        }
    }

    private void ApplyPopulatedMixer(
        List<AudioMixerHelper.MixerDeviceSnapshot> devices,
        List<AudioMixerHelper.MixerCaptureSnapshot> captureDevices,
        AudioMixerHelper.MixerCaptureSnapshot? defaultMic,
        bool forceRebuild)
    {

        string sonarSig = _sonarRoutingState == null
            ? "NS"
            : string.Join(",", _sonarRoutingState.ChannelToDeviceId.OrderBy(kv => kv.Key).Select(kv => $"{kv.Key}={kv.Value}"));
        string micSig = defaultMic?.DeviceId ?? "";

        string sig = devices.Count == 0 && defaultMic == null
            ? "EMPTY_MIXER"
            : string.Join("||", devices.Select(d =>
                $"{d.DeviceId}:{d.IsDefault}:" + string.Join(",", d.Apps.Select(a => $"{a.Key}:{a.IsActive}")))) + $"##MIC:{micSig}##SONAR:{sonarSig}";

        if (!forceRebuild && sig == _lastMixerSignature && (_mixerLiveUpdaters.Count > 0 || _captureLiveUpdater != null))
        {
            var byId = devices.ToDictionary(d => d.DeviceId, StringComparer.OrdinalIgnoreCase);
            foreach (var upd in _mixerLiveUpdaters)
                upd(byId);
            _captureLiveUpdater?.Invoke(defaultMic);
            return;
        }

        _lastMixerSignature = sig;
        _mixerLiveUpdaters.Clear();
        _captureLiveUpdater = null;
        _mixerPanel.Children.Clear();

        if (devices.Count == 0)
        {
            _mixerPanel.Children.Add(new Border
            {
                CornerRadius = new CornerRadius(9),
                Background = new SolidColorBrush(BgCardIdle),
                BorderBrush = new SolidColorBrush(BorderCardIdle),
                BorderThickness = new Thickness(1),
                Padding = new Thickness(14, 16, 14, 16),
                Child = new TextBlock
                {
                    Text = Tr("No hay dispositivos de reproducción activos.", "No active playback devices."),
                    FontSize = 11.5,
                    Foreground = new SolidColorBrush(TextSecondary),
                    HorizontalAlignment = HorizontalAlignment.Center
                }
            });
            return;
        }

        var primaryDevices = devices.Where(d => d.IsDefault || d.Apps.Count > 0).ToList();
        var otherDevices = devices.Where(d => !d.IsDefault && d.Apps.Count == 0).ToList();

        foreach (var dev in primaryDevices)
            _mixerPanel.Children.Add(BuildMixerDeviceCard(dev));

        if (otherDevices.Count > 0)
        {
            _mixerPanel.Children.Add(new TextBlock
            {
                Text = Tr("OTRAS SALIDAS DE AUDIO", "OTHER AUDIO OUTPUTS"),
                FontSize = 9.5,
                FontWeight = FontWeights.Bold,
                Foreground = new SolidColorBrush(TextMuted),
                Margin = new Thickness(2, 6, 0, 5)
            });

            var othersCard = new Border
            {
                CornerRadius = new CornerRadius(9),
                Background = new SolidColorBrush(BgCardIdle),
                BorderBrush = new SolidColorBrush(BorderCardIdle),
                BorderThickness = new Thickness(1),
                Padding = new Thickness(8, 6, 8, 6),
                Margin = new Thickness(0, 0, 0, 4)
            };
            var othersStack = new StackPanel { Orientation = Orientation.Vertical };
            foreach (var dev in otherDevices)
                othersStack.Children.Add(BuildCompactOutputSwitchRow(dev));
            othersCard.Child = othersStack;
            _mixerPanel.Children.Add(othersCard);
        }

        if (SettingsManager.Current.LumiMicControlEnabled && defaultMic != null)
        {
            _mixerPanel.Children.Add(new TextBlock
            {
                Text = Tr("MICRÓFONO / ENTRADA", "MICROPHONE / INPUT"),
                FontSize = 9.5,
                FontWeight = FontWeights.Bold,
                Foreground = new SolidColorBrush(TextMuted),
                Margin = new Thickness(2, 6, 0, 5)
            });
            _mixerPanel.Children.Add(BuildMixerCaptureCard(defaultMic, captureDevices.Count > 1));
        }
    }

    private UIElement BuildMixerDeviceCard(AudioMixerHelper.MixerDeviceSnapshot dev)
    {
        var stack = new StackPanel { Orientation = Orientation.Vertical };

        var header = new Grid { Margin = new Thickness(0, 0, 0, 6) };
        header.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        header.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        header.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

        var devIcon = MakeGlyph(GetEndpointGlyph(dev.EndpointType), 12, dev.IsDefault ? CyanAccent : TextSecondary);
        devIcon.Margin = new Thickness(0, 0, 7, 0);
        Grid.SetColumn(devIcon, 0);
        header.Children.Add(devIcon);

        var nameText = new TextBlock
        {
            Text = dev.ShortName,
            FontSize = 11.5,
            FontWeight = FontWeights.SemiBold,
            Foreground = new SolidColorBrush(dev.IsDefault ? TextPrimary : TextSecondary),
            TextTrimming = TextTrimming.CharacterEllipsis,
            VerticalAlignment = VerticalAlignment.Center,
            ToolTip = dev.FriendlyName
        };
        Grid.SetColumn(nameText, 1);
        header.Children.Add(nameText);

        Border rolePill;
        if (dev.IsDefault)
        {
            rolePill = new Border
            {
                CornerRadius = new CornerRadius(5),
                Background = new SolidColorBrush(CyanAccent),
                Padding = new Thickness(7, 2, 7, 2),
                Child = new TextBlock
                {
                    Text = Tr("Predeterminado", "Default"),
                    FontSize = 9.5,
                    FontWeight = FontWeights.SemiBold,
                    Foreground = new SolidColorBrush(TextOnCyan)
                }
            };
        }
        else
        {
            var useText = new TextBlock
            {
                Text = Tr("Usar salida", "Set default"),
                FontSize = 9.5,
                FontWeight = FontWeights.Medium,
                Foreground = new SolidColorBrush(TextSecondary)
            };
            rolePill = new Border
            {
                CornerRadius = new CornerRadius(5),
                Background = new SolidColorBrush(BgBtnIdle),
                BorderBrush = new SolidColorBrush(BorderCardIdle),
                BorderThickness = new Thickness(1),
                Padding = new Thickness(7, 2, 7, 2),
                Cursor = Cursors.Hand,
                ToolTip = Tr($"Cambiar salida predeterminada a {dev.FriendlyName}", $"Set {dev.FriendlyName} as default output"),
                Child = useText
            };
            rolePill.MouseEnter += (_, _) =>
            {
                rolePill.BorderBrush = new SolidColorBrush(CyanAccent);
                useText.Foreground = new SolidColorBrush(CyanAccent);
            };
            rolePill.MouseLeave += (_, _) =>
            {
                rolePill.BorderBrush = new SolidColorBrush(BorderCardIdle);
                useText.Foreground = new SolidColorBrush(TextSecondary);
            };
            rolePill.PreviewMouseLeftButtonDown += (_, ev) =>
            {
                ev.Handled = true;
                if (AudioMixerHelper.SetDefaultAudioDevice(dev.DeviceId))
                {
                    _footerOutputText.Text = YtMusicApiBridge.GetDefaultAudioOutputDisplayName();
                    PopulateMixer(forceRebuild: true);
                }
            };
        }
        Grid.SetColumn(rolePill, 2);
        header.Children.Add(rolePill);
        stack.Children.Add(header);

        string? sonarChannel = SettingsManager.Current.LumiSonarIntegrationEnabled && _sonarRoutingState != null
            ? SonarApiBridge.TryMapFriendlyNameToSonarChannel(dev.FriendlyName)
            : null;
        if (!string.IsNullOrEmpty(sonarChannel) && _sonarRoutingState!.PhysicalDevices.Count > 0)
        {
            _sonarRoutingState.ChannelToDeviceId.TryGetValue(sonarChannel, out string? currentPhysId);
            var currentPhys = _sonarRoutingState.PhysicalDevices
                .FirstOrDefault(p => string.Equals(p.Id, currentPhysId, StringComparison.OrdinalIgnoreCase));

            var routeStack = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            var routeArrow = MakeGlyph("\uE72A", 9, CyanAccent);
            routeArrow.Margin = new Thickness(0, 0, 5, 0);
            var routeLabel = new TextBlock
            {
                Text = Tr($"Salida física: {currentPhys?.ShortName ?? "Seleccionar"}", $"Physical output: {currentPhys?.ShortName ?? "Select"}"),
                FontSize = 9.5,
                FontWeight = FontWeights.Medium,
                Foreground = new SolidColorBrush(TextSecondary),
                TextTrimming = TextTrimming.CharacterEllipsis
            };
            var routeCaret = MakeGlyph("\uE70D", 8.5, TextMuted);
            routeCaret.Margin = new Thickness(5, 1, 0, 0);
            routeStack.Children.Add(routeArrow);
            routeStack.Children.Add(routeLabel);
            routeStack.Children.Add(routeCaret);

            var routeChip = new Border
            {
                CornerRadius = new CornerRadius(5),
                Background = new SolidColorBrush(BgBtnIdle),
                BorderBrush = new SolidColorBrush(BorderCardIdle),
                BorderThickness = new Thickness(1),
                Padding = new Thickness(7, 3, 7, 3),
                Margin = new Thickness(0, 0, 0, 7),
                HorizontalAlignment = HorizontalAlignment.Left,
                Cursor = Cursors.Hand,
                ToolTip = Tr("Elegir bocina o audífonos físicos para este canal Sonar", "Choose physical speaker or headphones for this Sonar channel"),
                Child = routeStack
            };
            routeChip.MouseEnter += (_, _) =>
            {
                routeChip.BorderBrush = new SolidColorBrush(CyanAccent);
                routeLabel.Foreground = new SolidColorBrush(TextPrimary);
            };
            routeChip.MouseLeave += (_, _) =>
            {
                routeChip.BorderBrush = new SolidColorBrush(BorderCardIdle);
                routeLabel.Foreground = new SolidColorBrush(TextSecondary);
            };
            string capturedChannel = sonarChannel;
            string? capturedPhysId = currentPhysId;
            routeChip.PreviewMouseLeftButtonDown += (_, ev) => { ev.Handled = true; };
            routeChip.PreviewMouseLeftButtonUp += (_, ev) =>
            {
                ev.Handled = true;
                ShowSonarPhysicalOutputPopup(routeChip, capturedChannel, capturedPhysId);
            };
            stack.Children.Add(routeChip);
        }

        bool localMuted = dev.IsMuted;
        var muteGlyph = MakeGlyph(localMuted ? "\uE74F" : "\uE767", 12,
            localMuted ? Color.FromRgb(0xFB, 0x71, 0x85) : TextPrimary);
        var muteBtn = new Border
        {
            Width = 24,
            Height = 22,
            CornerRadius = new CornerRadius(5),
            Background = new SolidColorBrush(BgBtnIdle),
            Margin = new Thickness(0, 0, 7, 0),
            Cursor = Cursors.Hand,
            ToolTip = Tr("Silenciar / Activar salida", "Mute / Unmute output"),
            Child = muteGlyph
        };
        var pctText = new TextBlock
        {
            Text = localMuted ? Tr("Mudo", "Muted") : $"{Math.Round(dev.MasterVolume * 100)}%",
            FontSize = 10.5,
            FontWeight = FontWeights.SemiBold,
            Width = 36,
            TextAlignment = TextAlignment.Right,
            Foreground = new SolidColorBrush(localMuted ? Color.FromRgb(0xFB, 0x71, 0x85) : TextPrimary),
            VerticalAlignment = VerticalAlignment.Center
        };
        bool syncingMaster = false;
        var masterSlider = new Slider
        {
            Minimum = 0,
            Maximum = 100,
            Value = Math.Round(dev.MasterVolume * 100),
            VerticalAlignment = VerticalAlignment.Center,
            IsMoveToPointEnabled = true
        };
        if (_slimSliderStyle != null) masterSlider.Style = _slimSliderStyle;

        masterSlider.PreviewMouseLeftButtonDown += (_, _) => { _isDraggingSlider = true; };
        masterSlider.PreviewMouseLeftButtonUp += (_, _) => { _isDraggingSlider = false; };
        masterSlider.LostMouseCapture += (_, _) => { _isDraggingSlider = false; };
        masterSlider.ValueChanged += (_, args) =>
        {
            if (syncingMaster) return;
            float scalar = (float)(args.NewValue / 100.0);
            AudioMixerHelper.SetDeviceVolume(dev.DeviceId, scalar);
            if (scalar > 0.001f && localMuted)
            {
                localMuted = false;
                muteGlyph.Text = "\uE767";
                muteGlyph.Foreground = new SolidColorBrush(TextPrimary);
                pctText.Foreground = new SolidColorBrush(TextPrimary);
            }
            pctText.Text = $"{Math.Round(args.NewValue)}%";
        };
        muteBtn.PreviewMouseLeftButtonDown += (_, ev) =>
        {
            ev.Handled = true;
            localMuted = !localMuted;
            AudioMixerHelper.SetDeviceMute(dev.DeviceId, localMuted);
            muteGlyph.Text = localMuted ? "\uE74F" : "\uE767";
            muteGlyph.Foreground = new SolidColorBrush(localMuted ? Color.FromRgb(0xFB, 0x71, 0x85) : TextPrimary);
            pctText.Text = localMuted ? Tr("Mudo", "Muted") : $"{Math.Round(masterSlider.Value)}%";
            pctText.Foreground = new SolidColorBrush(localMuted ? Color.FromRgb(0xFB, 0x71, 0x85) : TextPrimary);
        };

        var masterRow = new Grid();
        masterRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        masterRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        masterRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        Grid.SetColumn(muteBtn, 0);
        Grid.SetColumn(masterSlider, 1);
        Grid.SetColumn(pctText, 2);
        masterRow.Children.Add(muteBtn);
        masterRow.Children.Add(masterSlider);
        masterRow.Children.Add(pctText);
        stack.Children.Add(masterRow);

        _mixerLiveUpdaters.Add(byId =>
        {
            if (!byId.TryGetValue(dev.DeviceId, out var fresh)) return;
            syncingMaster = true;
            localMuted = fresh.IsMuted;
            masterSlider.Value = Math.Round(fresh.MasterVolume * 100);
            muteGlyph.Text = localMuted ? "\uE74F" : "\uE767";
            muteGlyph.Foreground = new SolidColorBrush(localMuted ? Color.FromRgb(0xFB, 0x71, 0x85) : TextPrimary);
            pctText.Text = localMuted ? Tr("Mudo", "Muted") : $"{Math.Round(fresh.MasterVolume * 100)}%";
            pctText.Foreground = new SolidColorBrush(localMuted ? Color.FromRgb(0xFB, 0x71, 0x85) : TextPrimary);
            syncingMaster = false;
        });

        if (dev.Apps.Count > 0)
        {
            stack.Children.Add(new Border
            {
                Height = 1,
                Background = new SolidColorBrush(DividerColor),
                Margin = new Thickness(0, 8, 0, 6)
            });

            foreach (var app in dev.Apps)
                stack.Children.Add(BuildMixerAppRow(dev.DeviceId, app));
        }

        var outerGrid = new Grid();
        outerGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        outerGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        if (dev.IsDefault)
        {
            var bar = new Border
            {
                Width = 3,
                CornerRadius = new CornerRadius(1.5),
                Background = new SolidColorBrush(CyanAccent),
                Margin = new Thickness(0, 2, 9, 2)
            };
            Grid.SetColumn(bar, 0);
            outerGrid.Children.Add(bar);
        }
        Grid.SetColumn(stack, 1);
        outerGrid.Children.Add(stack);

        return new Border
        {
            CornerRadius = new CornerRadius(10),
            Background = new SolidColorBrush(dev.IsDefault ? BgCardActive : BgCardIdle),
            BorderBrush = new SolidColorBrush(dev.IsDefault ? BorderCardActive : BorderCardIdle),
            BorderThickness = new Thickness(1),
            Padding = new Thickness(10, 9, 10, 9),
            Margin = new Thickness(0, 0, 0, 8),
            Child = outerGrid
        };
    }

    private UIElement BuildMixerAppRow(string deviceId, AudioMixerHelper.MixerAppSnapshot app)
    {
        var row = new Grid { Margin = new Thickness(0, 3, 0, 3) };
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(110) });
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

        var iconHost = new Border
        {
            Width = 18,
            Height = 18,
            CornerRadius = new CornerRadius(4),
            Margin = new Thickness(0, 0, 7, 0),
            VerticalAlignment = VerticalAlignment.Center
        };
        if (app.Icon != null)
            iconHost.Child = new Image { Source = app.Icon, Width = 15, Height = 15 };
        else
            iconHost.Child = MakeGlyph(app.IsSystemSounds ? "\uE7F4" : "\uEC4F", 11.5, TextSecondary);
        Grid.SetColumn(iconHost, 0);
        row.Children.Add(iconHost);

        var nameLabel = new TextBlock
        {
            Text = app.DisplayName,
            FontSize = 10.5,
            FontWeight = app.IsActive ? FontWeights.Medium : FontWeights.Normal,
            Foreground = new SolidColorBrush(app.IsActive ? TextPrimary : TextSecondary),
            TextTrimming = TextTrimming.CharacterEllipsis,
            VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(0, 0, 6, 0),
            ToolTip = app.DisplayName
        };
        Grid.SetColumn(nameLabel, 1);
        row.Children.Add(nameLabel);

        bool appMuted = app.IsMuted;
        var appMuteGlyph = MakeGlyph(appMuted ? "\uE74F" : "\uE767", 11,
            appMuted ? Color.FromRgb(0xFB, 0x71, 0x85) : TextSecondary);
        var appMuteBtn = new Border
        {
            Width = 22,
            Height = 20,
            CornerRadius = new CornerRadius(5),
            Background = Brushes.Transparent,
            Margin = new Thickness(0, 0, 5, 0),
            Cursor = Cursors.Hand,
            ToolTip = Tr($"Silenciar / Activar {app.DisplayName}", $"Mute / Unmute {app.DisplayName}"),
            Child = appMuteGlyph
        };
        Grid.SetColumn(appMuteBtn, 2);
        row.Children.Add(appMuteBtn);

        var appPct = new TextBlock
        {
            Text = appMuted ? Tr("Mudo", "Muted") : $"{Math.Round(app.Volume * 100)}%",
            FontSize = 10,
            Width = 34,
            TextAlignment = TextAlignment.Right,
            Foreground = new SolidColorBrush(appMuted ? Color.FromRgb(0xFB, 0x71, 0x85) : TextSecondary),
            VerticalAlignment = VerticalAlignment.Center
        };
        Grid.SetColumn(appPct, 4);
        row.Children.Add(appPct);

        bool syncingApp = false;
        var appSlider = new Slider
        {
            Minimum = 0,
            Maximum = 100,
            Value = Math.Round(app.Volume * 100),
            VerticalAlignment = VerticalAlignment.Center,
            IsMoveToPointEnabled = true
        };
        if (_slimSliderStyle != null) appSlider.Style = _slimSliderStyle;

        appSlider.PreviewMouseLeftButtonDown += (_, _) => { _isDraggingSlider = true; };
        appSlider.PreviewMouseLeftButtonUp += (_, _) => { _isDraggingSlider = false; };
        appSlider.LostMouseCapture += (_, _) => { _isDraggingSlider = false; };
        appSlider.ValueChanged += (_, args) =>
        {
            if (syncingApp) return;
            float scalar = (float)(args.NewValue / 100.0);
            AudioMixerHelper.SetAppVolume(deviceId, app.Key, scalar);
            if (scalar > 0.001f && appMuted)
            {
                appMuted = false;
                appMuteGlyph.Text = "\uE767";
                appMuteGlyph.Foreground = new SolidColorBrush(TextSecondary);
                appPct.Foreground = new SolidColorBrush(TextSecondary);
            }
            appPct.Text = $"{Math.Round(args.NewValue)}%";
        };
        appMuteBtn.PreviewMouseLeftButtonDown += (_, ev) =>
        {
            ev.Handled = true;
            appMuted = !appMuted;
            AudioMixerHelper.SetAppMute(deviceId, app.Key, appMuted);
            appMuteGlyph.Text = appMuted ? "\uE74F" : "\uE767";
            appMuteGlyph.Foreground = new SolidColorBrush(appMuted ? Color.FromRgb(0xFB, 0x71, 0x85) : TextSecondary);
            appPct.Text = appMuted ? Tr("Mudo", "Muted") : $"{Math.Round(appSlider.Value)}%";
            appPct.Foreground = new SolidColorBrush(appMuted ? Color.FromRgb(0xFB, 0x71, 0x85) : TextSecondary);
        };
        Grid.SetColumn(appSlider, 3);
        row.Children.Add(appSlider);

        if (!app.IsSystemSounds)
        {
            var routeBtn = MakeIconSquareBtn("\uE8AB", false, Tr($"Mover {app.DisplayName} a otro canal / salida", $"Route {app.DisplayName} to another channel / output"), 22, 20);
            routeBtn.Margin = new Thickness(4, 0, 0, 0);
            routeBtn.PreviewMouseLeftButtonDown += (_, ev) => { ev.Handled = true; };
            routeBtn.PreviewMouseLeftButtonUp += (_, ev) =>
            {
                ev.Handled = true;
                ShowAppRoutePopup(routeBtn, deviceId, app);
            };
            Grid.SetColumn(routeBtn, 5);
            row.Children.Add(routeBtn);
        }

        _mixerLiveUpdaters.Add(byId =>
        {
            if (!byId.TryGetValue(deviceId, out var freshDev)) return;
            var freshApp = freshDev.Apps.FirstOrDefault(a => string.Equals(a.Key, app.Key, StringComparison.OrdinalIgnoreCase));
            if (freshApp == null) return;
            syncingApp = true;
            appMuted = freshApp.IsMuted;
            appSlider.Value = Math.Round(freshApp.Volume * 100);
            appMuteGlyph.Text = appMuted ? "\uE74F" : "\uE767";
            appMuteGlyph.Foreground = new SolidColorBrush(appMuted ? Color.FromRgb(0xFB, 0x71, 0x85) : TextSecondary);
            appPct.Text = appMuted ? Tr("Mudo", "Muted") : $"{Math.Round(freshApp.Volume * 100)}%";
            appPct.Foreground = new SolidColorBrush(appMuted ? Color.FromRgb(0xFB, 0x71, 0x85) : TextSecondary);
            syncingApp = false;
        });

        return row;
    }

    private void ShowAppRoutePopup(Border anchor, string currentDeviceId, AudioMixerHelper.MixerAppSnapshot app)
    {
        if (_activeOptionsPopup != null && _activeOptionsPopup.PlacementTarget == anchor && _activeOptionsPopup.IsOpen)
        {
            _activeOptionsPopup.IsOpen = false;
            return;
        }
        if (_lastOptionsPopupAnchor == anchor && (DateTime.UtcNow - _lastOptionsPopupClosedUtc).TotalMilliseconds < 250)
            return;
        try { if (_activeOptionsPopup != null) _activeOptionsPopup.IsOpen = false; } catch { }

        _suppressDeactivateClose = true;

        var menuStack = new StackPanel { Orientation = Orientation.Vertical, MinWidth = 185 };
        menuStack.Children.Add(new TextBlock
        {
            Text = Tr("MOVER A CANAL", "ROUTE TO CHANNEL"),
            FontSize = 9,
            FontWeight = FontWeights.Bold,
            Foreground = new SolidColorBrush(TextMuted),
            Margin = new Thickness(8, 3, 8, 4)
        });

        var popup = new Popup
        {
            PlacementTarget = anchor,
            Placement = PlacementMode.Bottom,
            VerticalOffset = 4,
            HorizontalOffset = -155,
            StaysOpen = false,
            AllowsTransparency = true
        };

        void CloseMenuAndRestoreFocus()
        {
            popup.IsOpen = false;
            try { Activate(); } catch { }
        }

        async Task MoveToDeviceAsync(string? targetDeviceId)
        {
            CloseMenuAndRestoreFocus();
            if (targetDeviceId != null && string.Equals(targetDeviceId, currentDeviceId, StringComparison.OrdinalIgnoreCase))
                return;
            if (AudioMixerHelper.SetAppAudioDevice(app.ProcessId, app.ProcessName, targetDeviceId))
            {
                await Task.Delay(220);
                PopulateMixer(forceRebuild: true);
            }
        }

        foreach (var dev in _lastMixerDevices)
        {
            bool isCurrent = string.Equals(dev.DeviceId, currentDeviceId, StringComparison.OrdinalIgnoreCase);
            string capturedId = dev.DeviceId;
            menuStack.Children.Add(MakePopupMenuItem(
                GetEndpointGlyph(dev.EndpointType),
                dev.ShortName,
                isCurrent,
                () => { _ = MoveToDeviceAsync(capturedId); }));
        }

        menuStack.Children.Add(new Border
        {
            Height = 1,
            Background = new SolidColorBrush(DividerColor),
            Margin = new Thickness(4, 3, 4, 3)
        });

        menuStack.Children.Add(MakePopupMenuItem(
            "\uE7F5",
            Tr("Predeterminado de Windows", "Windows Default"),
            false,
            () => { _ = MoveToDeviceAsync(null); }));

        popup.Child = new Border
        {
            CornerRadius = new CornerRadius(9),
            Background = new SolidColorBrush(BgWindow),
            BorderBrush = new SolidColorBrush(BorderWindow),
            BorderThickness = new Thickness(1),
            Padding = new Thickness(5),
            Margin = new Thickness(6),
            Effect = new DropShadowEffect
            {
                BlurRadius = 14,
                ShadowDepth = 3,
                Opacity = 0.7,
                Color = Colors.Black
            },
            Child = menuStack
        };

        popup.Closed += (_, _) =>
        {
            if (_activeOptionsPopup == popup) _activeOptionsPopup = null;
            _lastOptionsPopupClosedUtc = DateTime.UtcNow;
            _lastOptionsPopupAnchor = anchor;
            Dispatcher.BeginInvoke(DispatcherPriority.Background, new Action(() =>
            {
                if (_activeOptionsPopup == null)
                    _suppressDeactivateClose = false;
            }));
        };

        _activeOptionsPopup = popup;
        popup.IsOpen = true;
    }

    private UIElement BuildCompactOutputSwitchRow(AudioMixerHelper.MixerDeviceSnapshot dev)
    {
        var g = new Grid();
        g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

        var ic = MakeGlyph(GetEndpointGlyph(dev.EndpointType), 11, TextSecondary);
        ic.Margin = new Thickness(0, 0, 7, 0);
        Grid.SetColumn(ic, 0);
        g.Children.Add(ic);

        var lbl = new TextBlock
        {
            Text = dev.ShortName,
            FontSize = 10.5,
            Foreground = new SolidColorBrush(TextSecondary),
            TextTrimming = TextTrimming.CharacterEllipsis,
            VerticalAlignment = VerticalAlignment.Center
        };
        Grid.SetColumn(lbl, 1);
        g.Children.Add(lbl);

        var volTxt = new TextBlock
        {
            Text = dev.IsMuted ? "Mudo" : $"{Math.Round(dev.MasterVolume * 100)}%",
            FontSize = 10,
            Foreground = new SolidColorBrush(TextMuted),
            Margin = new Thickness(6, 0, 8, 0),
            VerticalAlignment = VerticalAlignment.Center
        };
        Grid.SetColumn(volTxt, 2);
        g.Children.Add(volTxt);

        var useTag = new TextBlock
        {
            Text = Tr("Usar", "Use"),
            FontSize = 9.5,
            FontWeight = FontWeights.Medium,
            Foreground = new SolidColorBrush(CyanAccent),
            VerticalAlignment = VerticalAlignment.Center
        };
        Grid.SetColumn(useTag, 3);
        g.Children.Add(useTag);

        var rowBtn = new Border
        {
            CornerRadius = new CornerRadius(6),
            Background = Brushes.Transparent,
            Padding = new Thickness(6, 5, 6, 5),
            Cursor = Cursors.Hand,
            ToolTip = Tr($"Establecer {dev.FriendlyName} como predeterminado", $"Set {dev.FriendlyName} as default"),
            Child = g
        };
        rowBtn.MouseEnter += (_, _) => rowBtn.Background = new SolidColorBrush(BgBtnHover);
        rowBtn.MouseLeave += (_, _) => rowBtn.Background = Brushes.Transparent;
        rowBtn.PreviewMouseLeftButtonDown += (_, ev) =>
        {
            ev.Handled = true;
            if (AudioMixerHelper.SetDefaultAudioDevice(dev.DeviceId))
            {
                _footerOutputText.Text = YtMusicApiBridge.GetDefaultAudioOutputDisplayName();
                PopulateMixer(forceRebuild: true);
            }
        };

        _mixerLiveUpdaters.Add(byId =>
        {
            if (byId.TryGetValue(dev.DeviceId, out var fresh))
                volTxt.Text = fresh.IsMuted ? Tr("Mudo", "Muted") : $"{Math.Round(fresh.MasterVolume * 100)}%";
        });

        return rowBtn;
    }

    private UIElement BuildMixerCaptureCard(AudioMixerHelper.MixerCaptureSnapshot mic, bool canSwitch)
    {
        var stack = new StackPanel { Orientation = Orientation.Vertical };

        var header = new Grid { Margin = new Thickness(0, 0, 0, 6) };
        header.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        header.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        header.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

        var micIcon = MakeGlyph(mic.IsMuted ? "\uF781" : "\uE720", 12,
            mic.IsMuted ? Color.FromRgb(0xFB, 0x71, 0x85) : CyanAccent);
        micIcon.Margin = new Thickness(0, 0, 7, 0);
        Grid.SetColumn(micIcon, 0);
        header.Children.Add(micIcon);

        var nameText = new TextBlock
        {
            Text = mic.ShortName,
            FontSize = 11.5,
            FontWeight = FontWeights.SemiBold,
            Foreground = new SolidColorBrush(TextPrimary),
            TextTrimming = TextTrimming.CharacterEllipsis,
            VerticalAlignment = VerticalAlignment.Center,
            ToolTip = mic.FriendlyName
        };
        Grid.SetColumn(nameText, 1);
        header.Children.Add(nameText);

        if (canSwitch)
        {
            var switchBtn = MakeIconSquareBtn("\uE8AB", false, Tr("Cambiar micrófono predeterminado", "Switch default microphone"), 24, 22);
            switchBtn.PreviewMouseLeftButtonDown += (_, ev) => { ev.Handled = true; };
            switchBtn.PreviewMouseLeftButtonUp += (_, ev) =>
            {
                ev.Handled = true;
                ShowCaptureSwitchPopup(switchBtn, mic.DeviceId);
            };
            Grid.SetColumn(switchBtn, 2);
            header.Children.Add(switchBtn);
        }
        stack.Children.Add(header);

        bool localMuted = mic.IsMuted;
        var muteGlyph = MakeGlyph(localMuted ? "\uF781" : "\uE720", 12,
            localMuted ? Color.FromRgb(0xFB, 0x71, 0x85) : TextPrimary);
        var muteBtn = new Border
        {
            Width = 24,
            Height = 22,
            CornerRadius = new CornerRadius(5),
            Background = new SolidColorBrush(BgBtnIdle),
            Margin = new Thickness(0, 0, 7, 0),
            Cursor = Cursors.Hand,
            ToolTip = Tr("Silenciar / Activar micrófono", "Mute / Unmute microphone"),
            Child = muteGlyph
        };
        var pctText = new TextBlock
        {
            Text = localMuted ? Tr("Mudo", "Muted") : $"{Math.Round(mic.Volume * 100)}%",
            FontSize = 10.5,
            FontWeight = FontWeights.SemiBold,
            Width = 36,
            TextAlignment = TextAlignment.Right,
            Foreground = new SolidColorBrush(localMuted ? Color.FromRgb(0xFB, 0x71, 0x85) : TextPrimary),
            VerticalAlignment = VerticalAlignment.Center
        };
        bool syncingMic = false;
        var micSlider = new Slider
        {
            Minimum = 0,
            Maximum = 100,
            Value = Math.Round(mic.Volume * 100),
            VerticalAlignment = VerticalAlignment.Center,
            IsMoveToPointEnabled = true
        };
        if (_slimSliderStyle != null) micSlider.Style = _slimSliderStyle;

        micSlider.PreviewMouseLeftButtonDown += (_, _) => { _isDraggingSlider = true; };
        micSlider.PreviewMouseLeftButtonUp += (_, _) => { _isDraggingSlider = false; };
        micSlider.LostMouseCapture += (_, _) => { _isDraggingSlider = false; };
        micSlider.ValueChanged += (_, args) =>
        {
            if (syncingMic) return;
            float scalar = (float)(args.NewValue / 100.0);
            AudioMixerHelper.SetCaptureDeviceVolume(mic.DeviceId, scalar);
            if (scalar > 0.001f && localMuted)
            {
                localMuted = false;
                muteGlyph.Text = "\uE720";
                muteGlyph.Foreground = new SolidColorBrush(TextPrimary);
                micIcon.Text = "\uE720";
                micIcon.Foreground = new SolidColorBrush(CyanAccent);
                pctText.Foreground = new SolidColorBrush(TextPrimary);
                RefreshMicFooterButton();
            }
            pctText.Text = $"{Math.Round(args.NewValue)}%";
        };
        muteBtn.PreviewMouseLeftButtonDown += (_, ev) =>
        {
            ev.Handled = true;
            localMuted = !localMuted;
            AudioMixerHelper.SetCaptureDeviceMute(mic.DeviceId, localMuted);
            muteGlyph.Text = localMuted ? "\uF781" : "\uE720";
            muteGlyph.Foreground = new SolidColorBrush(localMuted ? Color.FromRgb(0xFB, 0x71, 0x85) : TextPrimary);
            micIcon.Text = localMuted ? "\uF781" : "\uE720";
            micIcon.Foreground = new SolidColorBrush(localMuted ? Color.FromRgb(0xFB, 0x71, 0x85) : CyanAccent);
            pctText.Text = localMuted ? Tr("Mudo", "Muted") : $"{Math.Round(micSlider.Value)}%";
            pctText.Foreground = new SolidColorBrush(localMuted ? Color.FromRgb(0xFB, 0x71, 0x85) : TextPrimary);
            RefreshMicFooterButton();
        };

        var micRow = new Grid();
        micRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        micRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        micRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        Grid.SetColumn(muteBtn, 0);
        Grid.SetColumn(micSlider, 1);
        Grid.SetColumn(pctText, 2);
        micRow.Children.Add(muteBtn);
        micRow.Children.Add(micSlider);
        micRow.Children.Add(pctText);
        stack.Children.Add(micRow);

        _captureLiveUpdater = fresh =>
        {
            if (fresh == null || !string.Equals(fresh.DeviceId, mic.DeviceId, StringComparison.OrdinalIgnoreCase))
                return;
            syncingMic = true;
            localMuted = fresh.IsMuted;
            micSlider.Value = Math.Round(fresh.Volume * 100);
            muteGlyph.Text = localMuted ? "\uF781" : "\uE720";
            muteGlyph.Foreground = new SolidColorBrush(localMuted ? Color.FromRgb(0xFB, 0x71, 0x85) : TextPrimary);
            micIcon.Text = localMuted ? "\uF781" : "\uE720";
            micIcon.Foreground = new SolidColorBrush(localMuted ? Color.FromRgb(0xFB, 0x71, 0x85) : CyanAccent);
            pctText.Text = localMuted ? Tr("Mudo", "Muted") : $"{Math.Round(fresh.Volume * 100)}%";
            pctText.Foreground = new SolidColorBrush(localMuted ? Color.FromRgb(0xFB, 0x71, 0x85) : TextPrimary);
            syncingMic = false;
        };

        return new Border
        {
            CornerRadius = new CornerRadius(10),
            Background = new SolidColorBrush(BgCardActive),
            BorderBrush = new SolidColorBrush(BorderCardIdle),
            BorderThickness = new Thickness(1),
            Padding = new Thickness(10, 9, 10, 9),
            Margin = new Thickness(0, 0, 0, 4),
            Child = stack
        };
    }

    private void ShowCaptureSwitchPopup(Border anchor, string currentDeviceId)
    {
        if (_activeOptionsPopup != null && _activeOptionsPopup.PlacementTarget == anchor && _activeOptionsPopup.IsOpen)
        {
            _activeOptionsPopup.IsOpen = false;
            return;
        }
        if (_lastOptionsPopupAnchor == anchor && (DateTime.UtcNow - _lastOptionsPopupClosedUtc).TotalMilliseconds < 250)
            return;
        try { if (_activeOptionsPopup != null) _activeOptionsPopup.IsOpen = false; } catch { }

        _suppressDeactivateClose = true;

        var menuStack = new StackPanel { Orientation = Orientation.Vertical, MinWidth = 195 };
        menuStack.Children.Add(new TextBlock
        {
            Text = Tr("CAMBIAR MICRÓFONO", "SWITCH MICROPHONE"),
            FontSize = 9,
            FontWeight = FontWeights.Bold,
            Foreground = new SolidColorBrush(TextMuted),
            Margin = new Thickness(8, 3, 8, 4)
        });

        var popup = new Popup
        {
            PlacementTarget = anchor,
            Placement = PlacementMode.Bottom,
            VerticalOffset = 4,
            HorizontalOffset = -165,
            StaysOpen = false,
            AllowsTransparency = true
        };

        void CloseMenuAndRestoreFocus()
        {
            popup.IsOpen = false;
            try { Activate(); } catch { }
        }

        foreach (var cap in _lastCaptureDevices)
        {
            bool isCurrent = string.Equals(cap.DeviceId, currentDeviceId, StringComparison.OrdinalIgnoreCase);
            string capturedId = cap.DeviceId;
            menuStack.Children.Add(MakePopupMenuItem(
                "\uE720",
                cap.ShortName,
                isCurrent,
                () =>
                {
                    CloseMenuAndRestoreFocus();
                    if (!isCurrent && AudioMixerHelper.SetDefaultCaptureDevice(capturedId))
                        PopulateMixer(forceRebuild: true);
                }));
        }

        popup.Child = new Border
        {
            CornerRadius = new CornerRadius(9),
            Background = new SolidColorBrush(BgWindow),
            BorderBrush = new SolidColorBrush(BorderWindow),
            BorderThickness = new Thickness(1),
            Padding = new Thickness(5),
            Margin = new Thickness(6),
            Effect = new DropShadowEffect
            {
                BlurRadius = 14,
                ShadowDepth = 3,
                Opacity = 0.7,
                Color = Colors.Black
            },
            Child = menuStack
        };

        popup.Closed += (_, _) =>
        {
            if (_activeOptionsPopup == popup) _activeOptionsPopup = null;
            _lastOptionsPopupClosedUtc = DateTime.UtcNow;
            _lastOptionsPopupAnchor = anchor;
            Dispatcher.BeginInvoke(DispatcherPriority.Background, new Action(() =>
            {
                if (_activeOptionsPopup == null)
                    _suppressDeactivateClose = false;
            }));
        };

        _activeOptionsPopup = popup;
        popup.IsOpen = true;
    }

    private void ShowSonarPhysicalOutputPopup(Border anchor, string channelId, string? currentPhysId)
    {
        if (_sonarRoutingState == null || _sonarRoutingState.PhysicalDevices.Count == 0)
            return;
        if (_activeOptionsPopup != null && _activeOptionsPopup.PlacementTarget == anchor && _activeOptionsPopup.IsOpen)
        {
            _activeOptionsPopup.IsOpen = false;
            return;
        }
        if (_lastOptionsPopupAnchor == anchor && (DateTime.UtcNow - _lastOptionsPopupClosedUtc).TotalMilliseconds < 250)
            return;
        try { if (_activeOptionsPopup != null) _activeOptionsPopup.IsOpen = false; } catch { }

        _suppressDeactivateClose = true;

        var menuStack = new StackPanel { Orientation = Orientation.Vertical, MinWidth = 205 };
        menuStack.Children.Add(new TextBlock
        {
            Text = Tr("SALIDA FÍSICA DEL CANAL", "CHANNEL PHYSICAL OUTPUT"),
            FontSize = 9,
            FontWeight = FontWeights.Bold,
            Foreground = new SolidColorBrush(TextMuted),
            Margin = new Thickness(8, 3, 8, 4)
        });

        var popup = new Popup
        {
            PlacementTarget = anchor,
            Placement = PlacementMode.Bottom,
            VerticalOffset = 4,
            HorizontalOffset = 0,
            StaysOpen = false,
            AllowsTransparency = true
        };

        void CloseMenuAndRestoreFocus()
        {
            popup.IsOpen = false;
            try { Activate(); } catch { }
        }

        async Task SwitchPhysicalAsync(string physId)
        {
            CloseMenuAndRestoreFocus();
            if (string.Equals(physId, currentPhysId, StringComparison.OrdinalIgnoreCase))
                return;
            if (await SonarApiBridge.SetChannelPhysicalDeviceAsync(channelId, physId))
            {
                var updated = await SonarApiBridge.GetRoutingStateAsync();
                if (updated != null)
                    _sonarRoutingState = updated;
                PopulateMixer(forceRebuild: true);
            }
        }

        foreach (var phys in _sonarRoutingState.PhysicalDevices)
        {
            bool isCurrent = string.Equals(phys.Id, currentPhysId, StringComparison.OrdinalIgnoreCase);
            string capturedId = phys.Id;
            menuStack.Children.Add(MakePopupMenuItem(
                "\uE7F5",
                phys.ShortName,
                isCurrent,
                () => { _ = SwitchPhysicalAsync(capturedId); }));
        }

        popup.Child = new Border
        {
            CornerRadius = new CornerRadius(9),
            Background = new SolidColorBrush(BgWindow),
            BorderBrush = new SolidColorBrush(BorderWindow),
            BorderThickness = new Thickness(1),
            Padding = new Thickness(5),
            Margin = new Thickness(6),
            Effect = new DropShadowEffect
            {
                BlurRadius = 14,
                ShadowDepth = 3,
                Opacity = 0.7,
                Color = Colors.Black
            },
            Child = menuStack
        };

        popup.Closed += (_, _) =>
        {
            if (_activeOptionsPopup == popup) _activeOptionsPopup = null;
            _lastOptionsPopupClosedUtc = DateTime.UtcNow;
            _lastOptionsPopupAnchor = anchor;
            Dispatcher.BeginInvoke(DispatcherPriority.Background, new Action(() =>
            {
                if (_activeOptionsPopup == null)
                    _suppressDeactivateClose = false;
            }));
        };

        _activeOptionsPopup = popup;
        popup.IsOpen = true;
    }

    private static string GetEndpointGlyph(AudioEndpointType type) => type switch
    {
        AudioEndpointType.Headphones => "\uE7F6",
        AudioEndpointType.DigitalDisplay => "\uE7F4",
        AudioEndpointType.Speakers => "\uE7F5",
        _ => "\uE7F5"
    };

    private static Border MakeIconSquareBtn(string fluentGlyph, bool accent, string tooltip, double width = 30, double height = 26)
    {
        var glyphBlock = MakeGlyph(fluentGlyph, 11.5, accent ? TextOnCyan : Color.FromRgb(0xEB, 0xEB, 0xEE));
        var btn = new Border
        {
            Width = width,
            Height = height,
            CornerRadius = new CornerRadius(6),
            Background = new SolidColorBrush(accent ? CyanAccent : BgBtnIdle),
            BorderThickness = new Thickness(0),
            Cursor = Cursors.Hand,
            ToolTip = tooltip,
            Child = glyphBlock
        };
        btn.MouseEnter += (_, _) =>
        {
            if (!accent) btn.Background = new SolidColorBrush(BgBtnHover);
        };
        btn.MouseLeave += (_, _) =>
        {
            if (!accent) btn.Background = new SolidColorBrush(BgBtnIdle);
        };
        return btn;
    }

    private sealed class SessionSnapshot
    {
        public required MediaSession Session { get; init; }
        public string SessionId { get; init; } = string.Empty;
        public string ProcessName { get; init; } = string.Empty;
        public string Channel { get; init; } = string.Empty;
        public int SortOrder { get; init; }
        public YtMusicApiBridge.AppAudioChannelInfo? AudioInfo { get; init; }
        public bool IsPlaying { get; init; }
        public string Title { get; init; } = string.Empty;
        public string Artist { get; init; } = string.Empty;
        public GlobalSystemMediaTransportControlsSessionPlaybackInfo? PlaybackInfo { get; init; }
        public GlobalSystemMediaTransportControlsSessionTimelineProperties? Timeline { get; init; }
        public BitmapImage? Thumbnail { get; init; }
        public int ThumbnailHash { get; init; }
    }
}
