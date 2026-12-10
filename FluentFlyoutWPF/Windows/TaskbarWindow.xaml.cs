// Copyright (c) 2024-2026 The FluentFlyout Authors
// SPDX-License-Identifier: GPL-3.0-or-later

using FluentFlyout.Classes.Settings;
using FluentFlyoutWPF;
using FluentFlyoutWPF.Classes;
using FluentFlyoutWPF.Classes.Utils;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Windows.Media.Control;
using static FluentFlyout.Classes.NativeMethods;

namespace FluentFlyout.Windows;

/// <summary>
/// Interaction logic for TaskbarWindow.xaml
/// </summary>
public partial class TaskbarWindow : Window
{
    private static readonly NLog.Logger Logger = NLog.LogManager.GetCurrentClassLogger();

    private const double SmallTaskbarDetectionThreshold = 40;

    private readonly DispatcherTimer _timer;
    private readonly int _nativeWidgetsPadding = 216;
    private readonly double _scale = 0.9;

    private sealed class XamlElementRectCache
    {
        public AutomationElement? Element;
        public Rect LastRect = Rect.Empty;
        public bool HasRect;
        public DateTime LastQueryUtc = DateTime.MinValue;
        public DateTime NotFoundUntilUtc = DateTime.MinValue;
        public bool QueryInFlight;

        public void Reset()
        {
            Element = null;
            LastRect = Rect.Empty;
            HasRect = false;
            LastQueryUtc = DateTime.MinValue;
            NotFoundUntilUtc = DateTime.MinValue;
            QueryInFlight = false;
        }
    }

    private IntPtr _trayHandle;
    private readonly XamlElementRectCache _widgetCache = new();
    private readonly XamlElementRectCache _trayCache = new();
    private readonly XamlElementRectCache _taskbarFrameCache = new();
    // reference to main window for flyout functions
    private MainWindow? _mainWindow;
    private int _lastSelectedMonitor = -1;
    private IntPtr _lastTaskbarHandle;
    private bool _positionUpdateInProgress;
    private bool _isClosing;

    private GlobalSystemMediaTransportControlsSessionPlaybackStatus? _lastPlaybackStatus;
    private DispatcherTimer? _autoHideTimer;
    private readonly DispatcherTimer _hoverLeaveTimer;
    private readonly DispatcherTimer _unifiedProgressTimer;
    private double _lastTaskbarTopDip = 1032;
    private double _lastPillLeftDip = 8;
    private string _lastRegionSignature = string.Empty;
    private string _lastUiTrackSignature = string.Empty;
    private int _autoplayTickCounter;

    public TaskbarWindow()
    {
        WindowHelper.SetNoActivate(this);
        InitializeComponent();
        WindowHelper.SetTopmost(this);

        // Set DataContext for bindings
        DataContext = SettingsManager.Current;
        _mainWindow = Application.Current.MainWindow as MainWindow;
        ApplyAccentColor();
        LumiAccentPalette.AccentChanged += OnAccentChanged;

        // 500ms leave delay + 200ms fade to 0.25 (exact match to Windhawk taskbar-tray-show-on-hover)
        _hoverLeaveTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(500) };
        _hoverLeaveTimer.Tick += (_, _) =>
        {
            _hoverLeaveTimer.Stop();
            var anim = new System.Windows.Media.Animation.DoubleAnimation(0.25, TimeSpan.FromMilliseconds(200))
            {
                EasingFunction = new System.Windows.Media.Animation.CubicEase { EasingMode = System.Windows.Media.Animation.EasingMode.EaseInOut }
            };
            WidgetCanvas.BeginAnimation(UIElement.OpacityProperty, anim);
        };

        // Live 400ms progress bar across the unified floating pill
        _unifiedProgressTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(400) };
        _unifiedProgressTimer.Tick += (_, _) => RefreshUnifiedProgressBar();
        _unifiedProgressTimer.Start();

        _timer = new DispatcherTimer();
        _timer.Interval = TimeSpan.FromMilliseconds(1500); // slow auto-update for display changes
        _timer.Tick += (s, e) => UpdatePosition();
        _timer.Start();

        Show();
    }

    protected override void OnSourceInitialized(EventArgs e)
    {
        base.OnSourceInitialized(e);
        HwndSource source = (HwndSource)PresentationSource.FromDependencyObject(this);
        source.AddHook(WindowProc);
    }

    private IntPtr WindowProc(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
    {
        if (msg is WM_DPICHANGED or WM_DPICHANGED_AFTERPARENT)
        {
            // WPF processes WM_DPICHANGED itself. Refresh placement after that layout
            // pass; PMv2 child windows receive the AFTERPARENT variant instead.
            Dispatcher.BeginInvoke(() =>
            {
                InvalidateMeasure();
                InvalidateArrange();
                InvalidateVisual();
                UpdateLayout();
                UpdatePosition();
            }, DispatcherPriority.Loaded);
        }

        // Some interface mods may collect information from all windows associated with the taskbar,
        // causing the widget and the entire taskbar to freeze.
        // For example, Nilesoft Shell and "Click on empty taskbar space" from Windhawk.
        // Therefore, we are preventing the propagation of this message.
        // Also prevents the widget from blocking taskbar's message processing, which is another source of freezes.
        switch (msg)
        {
            case 0x003D: // WM_GETOBJECT (Sent by Microsoft UI Automation to obtain information about an accessible object contained in a server application)
            case 0x0018: // WM_SHOWWINDOW
            case 0x0046: // WM_WINDOWPOSCHANGING - Triggers during alt-tabs, window changes
            case 0x0083: // WM_NCCALCSIZE - Can trigger layout storms
            case 0x0281: // WM_IME_SETCONTEXT - IME conflicts
            case 0x0282: // WM_IME_NOTIFY
                handled = true;
                return IntPtr.Zero;

                // Handle other known harmless messages that are sent when FluentFlyout starts, Windows locks, etc.
                // Needs testing
                //case 0x0047:
                //case 0x02B1:
                //case 0x001E:
                //case 0x0164:
                //case 0xC25F:
                //    handled = true;
                //    return IntPtr.Zero;
        }

        return IntPtr.Zero;
    }

    private void Window_Loaded(object sender, RoutedEventArgs e)
    {
        SetupWindow();
        _mainWindow = (MainWindow)Application.Current.MainWindow;
        Widget.SetMainWindow(_mainWindow);
    }

    private IntPtr GetSelectedTaskbarHandle(out bool isMainTaskbarSelected)
    {
        var monitors = MonitorUtil.GetMonitors();
        var selectedMonitor = monitors[Math.Clamp(SettingsManager.Current.TaskbarWidgetSelectedMonitor, 0, monitors.Count - 1)];
        isMainTaskbarSelected = true;

        // Get the main taskbar and check if it is on the selected monitor.
        var mainHwnd = FindWindow("Shell_TrayWnd", null);
        if (MonitorUtil.GetMonitor(mainHwnd).deviceId == selectedMonitor.deviceId)
            return mainHwnd;

        if (monitors.Count == 1)
            return mainHwnd;

        isMainTaskbarSelected = false;
        if (monitors.Count == 2)
        {
            var hwnd = FindWindow("Shell_SecondaryTrayWnd", null);
            if (MonitorUtil.GetMonitor(hwnd).deviceId == selectedMonitor.deviceId)
            {
                return hwnd;
            }
            else
            {
                isMainTaskbarSelected = true;
                return mainHwnd;
            }
        }

        // If there are more than two monitors, we will need to enumerate all existing windows
        // to find all Shell_SecondaryTrayWnd among them.

        IntPtr secondHwnd = IntPtr.Zero;
        StringBuilder className = new(256); // 256 is the maximum class name length
        IntPtr checkWindowClass(IntPtr wnd)
        {
            var len = GetClassName(wnd, className, className.Capacity);
            if (className.Equals("Shell_SecondaryTrayWnd"))
            {
                if (MonitorUtil.GetMonitor(wnd).deviceId == selectedMonitor.deviceId)
                {
                    return wnd;
                }
            }
            return IntPtr.Zero;
        }

        // Get the threadId of the main taskbar and check all windows created in the same thread.
        // This is very fast, but in some cases Shell_TrayWnd and other Shell_SecondaryTrayWnd's may be created in different threads.
        // Actually, I couldn't achieve that kind of behavior.
        if (mainHwnd != IntPtr.Zero)
        {
            uint threadId = GetWindowThreadProcessId(mainHwnd, IntPtr.Zero);
            EnumThreadWindows(threadId, (wnd, param) =>
            {
                secondHwnd = checkWindowClass(wnd);
                if (secondHwnd != IntPtr.Zero)
                    return false; // stop

                return true;
            }, IntPtr.Zero);

            if (secondHwnd != IntPtr.Zero)
                return secondHwnd;
        }

        // If for some reason the taskbars were created in different threads or simply could not be found,
        // we try to find them among all existing windows.
        EnumWindows((wnd, param) =>
        {
            secondHwnd = checkWindowClass(wnd);
            if (secondHwnd != IntPtr.Zero)
                return false; // stop

            return true;
        }, IntPtr.Zero);

        if (secondHwnd != IntPtr.Zero)
            return secondHwnd;

        // Logger.Debug($"No taskbar found on the selected monitor. Using the main taskbar.");
        isMainTaskbarSelected = true;
        return mainHwnd;
    }

    private void SetupWindow()
    {
        try
        {
            var interop = new WindowInteropHelper(this);
            IntPtr taskbarWindowHandle = interop.Handle;

            //Background = _hitTestTransparent; // ensures that non-content areas also trigger MouseEnter event

            IntPtr taskbarHandle = GetSelectedTaskbarHandle(out bool isMainTaskbarSelected);
            ResetTaskbarCachesIfHandleChanged(taskbarHandle);

            // This prevents the window from trying to float above the taskbar as a separate entity
            int style = GetWindowLong(taskbarWindowHandle, GWL_STYLE);
            style = (style & ~WS_POPUP) | WS_CHILD;
            SetWindowLong(taskbarWindowHandle, GWL_STYLE, style);

            SetParent(taskbarWindowHandle, taskbarHandle); // if this window is created faster than the Taskbar is loaded, then taskbarHandle will be NULL.

            CalculateAndSetPosition(taskbarHandle, taskbarWindowHandle, isMainTaskbarSelected);
        }
        catch (Exception ex)
        {
            Logger.Error(ex, "Taskbar Widget error during setup");
        }
    }

    private void UpdateWindowRegion(IntPtr windowHandle, params Rect[] rects)
    {
        string regionSig = string.Join("|", rects.Select(r => r == Rect.Empty
            ? "E"
            : $"{(int)Math.Round(r.Left)},{(int)Math.Round(r.Top)},{(int)Math.Round(r.Right)},{(int)Math.Round(r.Bottom)}"));
        if (regionSig == _lastRegionSignature)
            return;

        IntPtr rgn = CreateRectRgn(0, 0, 0, 0);
        foreach (var r in rects)
        {
            // make sure rect is not empty - happens when setting elements to collapsed
            if (r == Rect.Empty)
                continue;

            IntPtr newRgn = CreateRectRgn((int)r.Left, (int)r.Top, (int)r.Right, (int)r.Bottom);
            if (newRgn == IntPtr.Zero)
            {
                Logger.Error($"Taskbar Widget error during CreateRectRgn({(int)r.Left}, {(int)r.Top}, {(int)r.Right}, {(int)r.Bottom}).");
                goto on_error;
            }

            if (CombineRgn(rgn, rgn, newRgn, 2 /*RGN_OR*/) == 0)
            {
                Logger.Error($"Taskbar Widget error during CombineRgn. Combined regions: {string.Join(", ", rects.Select(i => $"RECT({(int)i.Left}, {(int)i.Top}, {(int)i.Right}, {(int)i.Bottom})"))}");
                DeleteObject(newRgn);
                goto on_error;
            }

            DeleteObject(newRgn);
        }

        if (SetWindowRgn(windowHandle, rgn, true) == 0)
        {
            Logger.Error($"Taskbar Widget error during SetWindowRgn.");
            goto on_error;
        }
        _lastRegionSignature = regionSig;

        // Simple debugging to display the window region:
#if false
        var whiteRect = WidgetCanvas.Children.Cast<FrameworkElement>().FirstOrDefault(e => e.Name == "test_border");
        if (whiteRect == null)
        {
            whiteRect = new System.Windows.Shapes.Rectangle() { Name = "test_border", Width = 20000, Height = 20000, Fill = new System.Windows.Media.SolidColorBrush(System.Windows.Media.Colors.Black) };
            WidgetCanvas.Children.Add(whiteRect);
            Canvas.SetLeft(whiteRect, -10000);
            Canvas.SetTop(whiteRect, -10000);
        }
#endif

        return;

on_error:

// All regions that were not sent without errors to SetWindowRgn must be destroyed manually
        DeleteObject(rgn);
        if (SetWindowRgn(windowHandle, IntPtr.Zero, true) == 0)
            Logger.Error("Taskbar Widget error during window region reset.");
    }

    private void UpdatePosition()
    {
        if (_isClosing || MainWindow.ExplorerRestarting)
        {
            // Explorer is restarting -- do NOTHING
            return;
        }

        if (!SettingsManager.Current.TaskbarWidgetEnabled)
            return;

        try
        {
            var interop = new WindowInteropHelper(this);
            IntPtr taskbarHandle = GetSelectedTaskbarHandle(out bool isMainTaskbarSelected);
            ResetTaskbarCachesIfHandleChanged(taskbarHandle);

            if (interop.Handle == IntPtr.Zero)
            {
                if (MainWindow.ExplorerRestarting)
                {
                    Logger.Info("Skipping TaskbarWindow recovery during Explorer restart");
                    return;
                }

                _timer.Stop();

                Dispatcher.BeginInvoke(() =>
                {
                    try
                    {
                        _mainWindow?.RecreateTaskbarWindow();
                    }
                    catch (Exception ex)
                    {
                        Logger.Error(ex, "Failed to signal MainWindow to recover Taskbar Widget window");
                    }
                }, DispatcherPriority.Background);

                return;
            }

            // If the Taskbar was not found during initialization or another taskbar was selected,
            // then we need to set the Taskbar as the Parent here.
            if (GetParent(interop.Handle) != taskbarHandle)
            {
                SetParent(interop.Handle, taskbarHandle);
            }

            if (taskbarHandle != IntPtr.Zero && interop.Handle != IntPtr.Zero)
            {
                Dispatcher.BeginInvoke(() =>
                {
                    CalculateAndSetPosition(taskbarHandle, interop.Handle, isMainTaskbarSelected);
                }, DispatcherPriority.Background);
            }
        }
        catch (Exception ex)
        {
            Logger.Error(ex, "Taskbar Widget error during position update");
        }
    }

    private void ResetTaskbarCachesIfHandleChanged(IntPtr taskbarHandle)
    {
        if (_lastTaskbarHandle == taskbarHandle)
            return;

        _lastTaskbarHandle = taskbarHandle;
        _trayHandle = IntPtr.Zero;
        _widgetCache.Reset();
        _trayCache.Reset();
        _taskbarFrameCache.Reset();
    }

    private void CalculateAndSetPosition(IntPtr taskbarHandle, IntPtr taskbarWindowHandle, bool isMainTaskbarSelected)
    {
        // Prevent overlapping updates - if a previous update is still running
        // (e.g. waiting for an automation query timeout), skip this tick.
        if (_positionUpdateInProgress)
            return;
        _positionUpdateInProgress = true;

        try
        {
            // get DPI scaling
            double dpiScale = GetDpiForWindow(taskbarHandle) / 96.0;

            // Guard against invalid DPI (e.g. during explorer restart when handle is stale)
            if (dpiScale <= 0)
                return;

            // Get full Shell_TrayWnd dimensions first
            GetWindowRect(taskbarHandle, out RECT fullTaskbarRect);
            RECT taskbarRect = fullTaskbarRect;
            int fullWidth = fullTaskbarRect.Right - fullTaskbarRect.Left;
            int fullHeight = fullTaskbarRect.Bottom - fullTaskbarRect.Top;

            if (!SettingsManager.Current.LegacyTaskbarWidthEnabled)
            {
                // Try TaskbarFrame for stock Windows 11 invisible margin stripping,
                // BUT reject it when a taskbar mod (e.g. Windhawk DockLike / floating dock)
                // shrinks TaskbarFrame to only wrap the centered app icons (< 85% of full taskbar).
                (bool success, Rect result) = GetTaskbarFrameRect(taskbarHandle);
                if (success && result.Width > 0 && result.Height > 0)
                {
                    bool fullIsVertical = fullHeight > fullWidth;
                    double framePrimary = fullIsVertical ? result.Height : result.Width;
                    double fullPrimary = fullIsVertical ? fullHeight : fullWidth;
                    bool coversFullTaskbar = fullPrimary > 0 && framePrimary >= fullPrimary * 0.85;

                    if (coversFullTaskbar)
                    {
                        taskbarRect = new RECT
                        {
                            Left = (int)result.Left,
                            Top = (int)result.Top,
                            Right = (int)result.Right,
                            Bottom = (int)result.Bottom
                        };
                    }
                }
            }

            int taskbarHeight = taskbarRect.Bottom - taskbarRect.Top;
            int taskbarWidth = taskbarRect.Right - taskbarRect.Left;

            // Vertical taskbar support: rotate and reposition widget when taskbar is taller than wide
            bool isVertical = taskbarHeight > taskbarWidth;
            double taskbarCrossSize = (isVertical ? taskbarWidth : taskbarHeight) / dpiScale;
            bool isSmallTaskbar = taskbarCrossSize < SmallTaskbarDetectionThreshold;
            int containerWidth = taskbarWidth;
            int containerHeight = taskbarHeight;

            Widget.SetSmallTaskbarMode(isSmallTaskbar);
            TaskbarVisualizer.SetSmallTaskbarMode(isSmallTaskbar);

            // Following SetWindowPos will set the position relative to the parent window,
            // so those coordinates need to be converted.
            POINT containerPos = new() { X = taskbarRect.Left, Y = taskbarRect.Top };
            ScreenToClient(taskbarHandle, ref containerPos);

            // Apply using SetWindowPos (Bypassing WPF layout engine).
            // HWND_TOP keeps this child window at the top of the taskbar's child z-order:
            // Explorer's taskbar XAML content bridge (Windows.UI.Composition.DesktopWindowContentBridge)
            // spans the whole taskbar and otherwise ends up above this window, hiding the widget.
            // Do NOT pass SWP_NOZORDER here, it would turn hWndInsertAfter into a no-op.
            SetWindowPos(taskbarWindowHandle, HWND_TOP,
                     containerPos.X, containerPos.Y,
                     containerWidth, containerHeight,
                     SWP_NOACTIVATE | SWP_ASYNCWINDOWPOS | SWP_SHOWWINDOW);
            var wRect = PositionWidget(taskbarHandle, taskbarRect, dpiScale, isMainTaskbarSelected, isVertical);
            var vRect = PositionVisualizer(taskbarHandle, taskbarRect, dpiScale, isMainTaskbarSelected, isVertical);

            // Unified floating pill: exact 1:1 mirror of DockLike right tray (floating, borderless, 8px corner radius)
            bool hasW = !wRect.IsEmpty && wRect.Width > 0 && wRect.Height > 0;
            bool hasV = !vRect.IsEmpty && vRect.Width > 0 && vRect.Height > 0 && SettingsManager.Current.TaskbarVisualizerHasContent;
            if (hasW || hasV)
            {
                Rect unified = hasW && hasV ? Rect.Union(wRect, vRect) : (hasW ? wRect : vRect);
                double padLeft = 4.0 * dpiScale;
                double padRight = 6.0 * dpiScale;
                double pillHeight = Math.Min(taskbarHeight - 8.0 * dpiScale, 38.0 * dpiScale);
                double uLeft = Math.Max(8.0 * dpiScale, unified.Left - padLeft);
                double uTop = Math.Max(2.0 * dpiScale, (taskbarHeight - pillHeight) / 2.0);
                double uWidth = Math.Max(40.0 * dpiScale, (unified.Right + padRight) - uLeft);
                double uHeight = pillHeight;

                _lastPillLeftDip = (taskbarRect.Left + uLeft) / dpiScale;
                _lastTaskbarTopDip = taskbarRect.Top / dpiScale;

                Canvas.SetLeft(UnifiedPillBackdrop, uLeft / dpiScale);
                Canvas.SetTop(UnifiedPillBackdrop, uTop / dpiScale);
                UnifiedPillBackdrop.Width = uWidth / dpiScale;
                UnifiedPillBackdrop.Height = uHeight / dpiScale;
                UnifiedPillBackdrop.Visibility = Visibility.Visible;

                RefreshUnifiedProgressBar();
                UpdateWindowRegion(taskbarWindowHandle, new Rect(uLeft, uTop, uWidth, uHeight), Rect.Empty);
            }
            else
            {
                UnifiedPillBackdrop.Visibility = Visibility.Collapsed;
                UpdateWindowRegion(taskbarWindowHandle, wRect, vRect);
            }

            _lastSelectedMonitor = SettingsManager.Current.TaskbarWidgetSelectedMonitor;
        }
        finally
        {
            _positionUpdateInProgress = false;
        }
    }

    private Rect PositionWidget(IntPtr taskbarHandle, RECT taskbarRect, double dpiScale, bool isMainTaskbarSelected, bool isVertical)
    {
        if (!SettingsManager.Current.TaskbarWidgetEnabled)
            return Rect.Empty;

        bool isTaskbarOnLeft = true;
        if (isVertical)
        {
            var monitorArea = MonitorUtil.GetMonitor(taskbarHandle).monitorArea;
            double distanceToLeft = Math.Abs(taskbarRect.Left - monitorArea.Left);
            double distanceToRight = Math.Abs(monitorArea.Right - taskbarRect.Right);
            isTaskbarOnLeft = distanceToLeft <= distanceToRight;
        }

        Widget.SetVerticalMode(isVertical, isTaskbarOnLeft);

        // Calculate widget size
        var (logicalWidth, logicalHeight) = Widget.CalculateSize(dpiScale);

        int physicalWidth = (int)(logicalWidth * dpiScale * _scale);
        int physicalHeight = (int)(logicalHeight * dpiScale);

        int taskbarHeight = taskbarRect.Bottom - taskbarRect.Top;
        int taskbarWidth = taskbarRect.Right - taskbarRect.Left;

        // Apply orientation transform
        Widget.LayoutTransform = isVertical ? new System.Windows.Media.RotateTransform(90) : null;
        Widget.RenderTransform = System.Windows.Media.Transform.Identity;

        // On a vertical taskbar the widget is rotated 90°, so the axes flip:
        //   primarySize = taskbarHeight, positioning runs along Y
        //   crossSize   = taskbarWidth,  widget is centered along X
        //   physicalWidth  = visual extent along primary axis (logical width = visual height after rotation)
        //   physicalHeight = visual extent along cross axis   (logical height = visual width after rotation)
        int primarySize = isVertical ? taskbarHeight : taskbarWidth;
        int crossSize = isVertical ? taskbarWidth : taskbarHeight;

        // Center on the cross axis; both orientations use physicalHeight for the cross dimension
        int crossPos = (crossSize - physicalHeight) / 2;

        // Primary axis position (calculated per-case below)
        int primaryPos = 0;

        switch (SettingsManager.Current.TaskbarWidgetPosition)
        {
            case 0: // near start (left for horizontal, top for vertical)
                primaryPos = (int)(12 * dpiScale);

                if (SettingsManager.Current.TaskbarVisualizerEnabled && SettingsManager.Current.TaskbarVisualizerPosition == 0)
                    primaryPos += (int)(TaskbarVisualizer.Width * dpiScale) + 4;

                if (!SettingsManager.Current.TaskbarWidgetPadding)
                    break;

                // automatic widget padding to the start
                try
                {
                    // find widget button in XAML
                    (bool found, Rect nativeWidgetRect) = GetTaskbarWidgetRect(taskbarHandle);

                    // Accept only if the native Widgets button is in the start half of the taskbar
                    bool inStartHalf = isVertical
                        ? nativeWidgetRect.Bottom < (taskbarRect.Top + taskbarRect.Bottom) / 2.0
                        : nativeWidgetRect.Right < (taskbarRect.Left + taskbarRect.Right) / 2.0;

                    if (found && inStartHalf)
                    {
                        // Convert absolute screen position to relative position within taskbar
                        primaryPos = isVertical
                            ? (int)(nativeWidgetRect.Bottom - taskbarRect.Top) + 2
                            : (int)(nativeWidgetRect.Right - taskbarRect.Left) + 2;
                    }
                }
                catch (Exception ex)
                {
                    // fallback to default padding
                    Logger.Warn(ex, "Failed to get Widgets button position.");
                    primaryPos += _nativeWidgetsPadding + 2;
                }
                break;

            case 1: // center of the taskbar
                primaryPos = (primarySize - physicalWidth) / 2;

                if (SettingsManager.Current.TaskbarVisualizerEnabled)
                    if (SettingsManager.Current.TaskbarVisualizerPosition == 0)
                        primaryPos += (int)(TaskbarVisualizer.Width * dpiScale) / 2 + 4;
                    else
                        primaryPos -= (int)(TaskbarVisualizer.Width * dpiScale) / 2 + 4;
                break;

            case 2: // near end (right for horizontal, bottom for vertical)
                try
                {
                    if (SettingsManager.Current.TaskbarVisualizerEnabled && SettingsManager.Current.TaskbarVisualizerPosition == 1)
                        primaryPos -= (int)(TaskbarVisualizer.Width * dpiScale) + 4;

                    // Horizontal only: try to position next to native Widgets button on the end side
                    if (!isVertical && SettingsManager.Current.TaskbarWidgetPadding)
                    {
                        try
                        {
                            // find widget button in XAML
                            (bool found, Rect nativeWidgetRect) = GetTaskbarWidgetRect(taskbarHandle);

                            // make sure it's on the right side, otherwise ignore (widget might be to the left)
                            if (found && nativeWidgetRect.Left > (taskbarRect.Left + taskbarRect.Right) / 2.0)
                            {
                                // Convert absolute screen position to relative position within taskbar
                                primaryPos += (int)(nativeWidgetRect.Left - taskbarRect.Left) - 1 - physicalWidth;
                                break;
                            }
                        }
                        catch (Exception ex) // catch exception when getting widget position
                        {
                            Logger.Warn(ex, "Failed to get Widgets button position.");
                        }
                    }

                    // try to position next to system tray
                    if (!isMainTaskbarSelected)
                    {
                        // find secondary tray with automation
                        (bool found, Rect trayRect) = GetSystemTrayRect(taskbarHandle);

                        if (found)
                        {
                            // Convert absolute screen position to relative position within taskbar
                            double trayOffset = isVertical
                                ? trayRect.Top - taskbarRect.Top
                                : trayRect.Left - taskbarRect.Left;
                            primaryPos += (int)trayOffset - physicalWidth - (isVertical ? 2 : 1);
                            break;
                        }
                    }
                    else
                    {
                        // Primary taskbar: for vertical, try automation first (more reliable on ExplorerPatcher)
                        if (isVertical)
                        {
                            (bool trayFound, Rect trayAutomationRect) = GetSystemTrayRect(taskbarHandle);
                            if (trayFound && trayAutomationRect.Top >= taskbarRect.Top)
                            {
                                primaryPos += (int)(trayAutomationRect.Top - taskbarRect.Top) - physicalWidth - 2;
                                break;
                            }
                        }

                        // Primary taskbar: TrayNotifyWnd (original approach for horizontal, fallback for vertical)
                        if (_trayHandle == IntPtr.Zero || _lastSelectedMonitor != SettingsManager.Current.TaskbarWidgetSelectedMonitor)
                            _trayHandle = FindWindowEx(taskbarHandle, IntPtr.Zero, "TrayNotifyWnd", null);

                        if (_trayHandle != IntPtr.Zero)
                        {
                            GetWindowRect(_trayHandle, out RECT trayWndRect);
                            // Convert absolute screen position to relative position within taskbar
                            double trayOffset = isVertical
                                ? trayWndRect.Top - taskbarRect.Top
                                : trayWndRect.Left - taskbarRect.Left;

                            bool validTrayOffset = isVertical
                                ? trayOffset > taskbarHeight / 2.0 && trayOffset <= taskbarHeight
                                : trayOffset > taskbarWidth / 2.0 && trayOffset <= taskbarWidth;

                            if (validTrayOffset)
                            {
                                primaryPos += (int)trayOffset - physicalWidth - (isVertical ? 2 : 10);
                                break;
                            }
                        }

                        // Fallback to UIA SystemTrayIcon if TrayNotifyWnd bounds were invalid (e.g. Windhawk floating tray)
                        (bool fallbackTrayFound, Rect fallbackTrayRect) = GetSystemTrayRect(taskbarHandle);
                        if (fallbackTrayFound)
                        {
                            double trayOffset = isVertical
                                ? fallbackTrayRect.Top - taskbarRect.Top
                                : fallbackTrayRect.Left - taskbarRect.Left;
                            bool validFallback = isVertical
                                ? trayOffset > taskbarHeight / 2.0 && trayOffset <= taskbarHeight
                                : trayOffset > taskbarWidth / 2.0 && trayOffset <= taskbarWidth;
                            if (validFallback)
                            {
                                primaryPos += (int)trayOffset - physicalWidth - (isVertical ? 2 : 10);
                                break;
                            }
                        }

                        if (!isVertical)
                        {
                            primaryPos += taskbarWidth - physicalWidth - (int)(20 * dpiScale);
                            break;
                        }
                    }

                    // Final fallback: place near the end of the taskbar
                    primaryPos += primarySize - physicalWidth - 20;
                }
                catch (Exception ex)
                {
                    // Fallback to left alignment
                    Logger.Warn(ex, "Failed to get System Tray position.");
                    primaryPos = isVertical ? primarySize - physicalWidth - 20 : 20;
                }
                break;
        }

        primaryPos += SettingsManager.Current.TaskbarWidgetManualPadding;

        // Set widget position within canvas
        // primaryPos → left (horizontal) or top (vertical); crossPos → top (horizontal) or left (vertical)
        Canvas.SetLeft(Widget, (isVertical ? crossPos : primaryPos) / dpiScale);
        Canvas.SetTop(Widget, (isVertical ? primaryPos : crossPos) / dpiScale);
        Widget.Width = physicalWidth / dpiScale;
        Widget.Height = physicalHeight / dpiScale;

        // After 90° LayoutTransform the visual bounding rect has swapped dimensions
        double rectW = isVertical ? physicalHeight : physicalWidth;
        double rectH = isVertical ? physicalWidth : physicalHeight;
        return new Rect(Canvas.GetLeft(Widget) * dpiScale, Canvas.GetTop(Widget) * dpiScale, rectW, rectH);
    }

    private Rect PositionVisualizer(IntPtr taskbarHandle, RECT taskbarRect, double dpiScale, bool isMainTaskbarSelected, bool isVertical)
    {
        if (!SettingsManager.Current.TaskbarVisualizerEnabled)
            return Rect.Empty;

        // Rotate visualizer 90° on vertical taskbar so it fits the slim width
        TaskbarVisualizer.LayoutTransform = isVertical ? new System.Windows.Media.RotateTransform(90) : null;

        int taskbarHeight = taskbarRect.Bottom - taskbarRect.Top;
        int taskbarWidth = taskbarRect.Right - taskbarRect.Left;

        // TaskbarVisualizer.Height (40) is the cross-axis extent for both orientations:
        //   horizontal: actual height = 40, centered vertically (-1 to match native element alignment)
        //   vertical:   visual width after rotation = 40, centered horizontally
        int crossSize = isVertical ? taskbarWidth : taskbarHeight;
        int crossOffset = isVertical ? 0 : -1; // -1 aligns with native taskbar elements on horizontal
        int crossPos = (crossSize - (int)(TaskbarVisualizer.Height * dpiScale)) / 2 + crossOffset;

        // TaskbarVisualizer.Width (84) is the primary-axis extent for both orientations:
        //   horizontal: actual width = 84
        //   vertical:   visual height after rotation = 84
        // Position adjacent to the widget along the primary axis
        double widgetPrimaryStart = isVertical ? Canvas.GetTop(Widget) : Canvas.GetLeft(Widget);
        int primaryPos;

        switch (SettingsManager.Current.TaskbarVisualizerPosition)
        {
            case 0: // before widget (left for horizontal, above for vertical)
                primaryPos = (int)(widgetPrimaryStart * dpiScale) - (int)(TaskbarVisualizer.Width * dpiScale);
                break;

            case 1: // after widget (right for horizontal, below for vertical)
                // Widget.Width holds the logical width; after 90° rotation its visual height = Widget.Width * dpiScale
                primaryPos = (int)(widgetPrimaryStart * dpiScale) + (int)(Widget.Width * dpiScale);
                break;

            default:
                primaryPos = 0;
                break;
        }

        // Set visualizer position within canvas
        // primaryPos → left (horizontal) or top (vertical); crossPos → top (horizontal) or left (vertical)
        Canvas.SetLeft(TaskbarVisualizer, (isVertical ? crossPos : primaryPos) / dpiScale);
        Canvas.SetTop(TaskbarVisualizer, (isVertical ? primaryPos : crossPos) / dpiScale);

        // After 90° LayoutTransform the visual bounding rect has swapped dimensions
        double rectW = isVertical ? TaskbarVisualizer.Height * dpiScale : TaskbarVisualizer.Width * dpiScale;
        double rectH = isVertical ? TaskbarVisualizer.Width * dpiScale : TaskbarVisualizer.Height * dpiScale;
        return new Rect(Canvas.GetLeft(TaskbarVisualizer) * dpiScale, Canvas.GetTop(TaskbarVisualizer) * dpiScale, rectW, rectH);
    }

    public void UpdateUi(string title, string artist, BitmapImage? icon, GlobalSystemMediaTransportControlsSessionPlaybackStatus? playbackStatus, GlobalSystemMediaTransportControlsSessionPlaybackControls? playbackControls = null, ImageSource? mediaPlayerIcon = null)
    {
        if (!SettingsManager.Current.TaskbarWidgetEnabled)
        {
            if (_timer.IsEnabled) // pause timer to save resources
                _timer.Stop();

            Dispatcher.Invoke(() =>
            {
                Visibility = Visibility.Collapsed;
            });
            return;
        }

        // Autohide - Widget hides when playback is paused
        _lastPlaybackStatus = playbackStatus;

        bool hideWhilePaused = SettingsManager.Current.TaskbarWidgetAutoHide
            && playbackStatus != GlobalSystemMediaTransportControlsSessionPlaybackStatus.Playing;

        if ((SettingsManager.Current.TaskbarWidgetAutoHide))
        {
            // Media events arrive on arbitrary threads. A DispatcherTimer is bound to the dispatcher of the thread
            // that creates it, so one created on a thread without a message loop never ticks and, being kept in
            // _autoHideTimer, blocks every later hide timer. Keep all of this on the UI thread.
            Dispatcher.Invoke(() =>
            {
                if (playbackStatus == GlobalSystemMediaTransportControlsSessionPlaybackStatus.Playing)
                {
                    _autoHideTimer?.Stop();
                    _autoHideTimer = null;

                    Visibility = Visibility.Visible;
                }
                // Start delayed hide (not needed if the widget is already hidden)
                else if (_autoHideTimer == null && Visibility == Visibility.Visible)
                {
                    var localTimer = new DispatcherTimer
                    {
                        Interval = TimeSpan.FromMilliseconds(750)
                    };

                    localTimer.Tick += (s, e) =>
                    {
                        localTimer.Stop();
                        if (_autoHideTimer == localTimer)
                            _autoHideTimer = null;

                        if (_lastPlaybackStatus != GlobalSystemMediaTransportControlsSessionPlaybackStatus.Playing)
                        {
                            Visibility = Visibility.Collapsed;
                        }
                    };

                    _autoHideTimer = localTimer;
                    localTimer.Start();
                }
            });
        }

        if (!_timer.IsEnabled)
            _timer.Start();

        // Delegate UI update to widget control
        Widget.UpdateUi(title, artist, icon, playbackStatus, playbackControls, mediaPlayerIcon);

        // Update position only when track metadata changes or backdrop isn't visible yet (prevents play/pause flicker)
        string uiSig = $"{title}\u001F{artist}";
        if (uiSig != _lastUiTrackSignature || UnifiedPillBackdrop.Visibility != Visibility.Visible)
        {
            _lastUiTrackSignature = uiSig;
            Dispatcher.BeginInvoke(() => UpdatePosition(), DispatcherPriority.Background);
        }

        // Don't re-show a widget that auto-hide has hidden: updates for paused/closed sessions
        // (e.g. another, filtered-out app being paused) must not make it flash up again
        if (!hideWhilePaused)
        {
            Dispatcher.Invoke(() =>
            {
                Visibility = Visibility.Visible;
            });
        }
    }

    public void RefreshAppVolumeTooltip()
    {
        Widget.RefreshAppVolumeTooltip();
    }

    public void UpdatePlaybackProgress(TimeSpan position, TimeSpan duration, DateTimeOffset lastUpdatedAt, bool isPlaying)
    {
        if (!SettingsManager.Current.TaskbarWidgetEnabled)
        {
            Widget.StopPlaybackProgress();
            return;
        }

        if (!Dispatcher.CheckAccess())
        {
            Dispatcher.BeginInvoke(() => Widget.UpdatePlaybackProgress(position, duration, lastUpdatedAt, isPlaying));
            return;
        }

        Widget.UpdatePlaybackProgress(position, duration, lastUpdatedAt, isPlaying);
    }

    private (bool, Rect) GetTaskbarXamlElementRect(IntPtr taskbarHandle, XamlElementRectCache cache, string elementName)
    {
        if (taskbarHandle == IntPtr.Zero)
            return (false, Rect.Empty);

        // Reset cache if monitor changed
        if (_lastSelectedMonitor != SettingsManager.Current.TaskbarWidgetSelectedMonitor)
            cache.Reset();

        // Never block the WPF UI thread on cross-process UI Automation calls (causes freezes / deadlocks with explorer.exe).
        // Return the last known rect immediately and refresh asynchronously in the background when due.
        var now = DateTime.UtcNow;
        bool refreshDue = !cache.QueryInFlight
            && now >= cache.NotFoundUntilUtc
            && (now - cache.LastQueryUtc).TotalSeconds >= (cache.HasRect ? 3.0 : 1.0);

        if (refreshDue)
        {
            cache.QueryInFlight = true;
            cache.LastQueryUtc = now;

            _ = Task.Run(() =>
            {
                try
                {
                    var el = cache.Element;
                    if (el == null)
                    {
                        var root = AutomationElement.FromHandle(taskbarHandle);
                        el = root?.FindFirst(TreeScope.Descendants,
                            new PropertyCondition(AutomationElement.AutomationIdProperty, elementName));
                        cache.Element = el;
                    }

                    if (el == null)
                    {
                        bool hadRect = cache.HasRect;
                        cache.HasRect = false;
                        cache.LastRect = Rect.Empty;
                        cache.NotFoundUntilUtc = DateTime.UtcNow.AddSeconds(20);
                        if (hadRect && !_isClosing)
                            Dispatcher.BeginInvoke(() => UpdatePosition(), DispatcherPriority.Background);
                        return;
                    }

                    Rect rect = el.Current.BoundingRectangle;
                    if (rect == Rect.Empty || double.IsInfinity(rect.Width) || double.IsNaN(rect.Width))
                    {
                        cache.Element = null;
                        cache.HasRect = false;
                        cache.LastRect = Rect.Empty;
                        cache.NotFoundUntilUtc = DateTime.UtcNow.AddSeconds(15);
                        return;
                    }

                    bool changed = !cache.HasRect || !RectAlmostEqual(cache.LastRect, rect);
                    cache.LastRect = rect;
                    cache.HasRect = true;

                    if (changed && !_isClosing)
                        Dispatcher.BeginInvoke(() => UpdatePosition(), DispatcherPriority.Background);
                }
                catch (ElementNotAvailableException)
                {
                    cache.Element = null;
                    cache.HasRect = false;
                    cache.LastRect = Rect.Empty;
                    cache.NotFoundUntilUtc = DateTime.UtcNow.AddSeconds(15);
                }
                catch (COMException)
                {
                    cache.Element = null;
                    cache.HasRect = false;
                    cache.LastRect = Rect.Empty;
                    cache.NotFoundUntilUtc = DateTime.UtcNow.AddSeconds(15);
                }
                catch (Exception ex)
                {
                    Logger.Debug(ex, "Async UIA query failed for taskbar element: " + elementName);
                    cache.Element = null;
                    cache.NotFoundUntilUtc = DateTime.UtcNow.AddSeconds(20);
                }
                finally
                {
                    cache.QueryInFlight = false;
                }
            });
        }

        return (cache.HasRect, cache.LastRect);
    }

    private static bool RectAlmostEqual(Rect a, Rect b)
    {
        return Math.Abs(a.Left - b.Left) < 2.0
            && Math.Abs(a.Top - b.Top) < 2.0
            && Math.Abs(a.Width - b.Width) < 2.0
            && Math.Abs(a.Height - b.Height) < 2.0;
    }

    /// <summary>
    /// Attempts to locate the Windows taskbar widgets button and retrieves its bounding rectangle.
    /// </summary>
    private (bool, Rect) GetTaskbarWidgetRect(IntPtr taskbarHandle)
    {
        return GetTaskbarXamlElementRect(taskbarHandle, _widgetCache, "WidgetsButton");
    }

    private (bool, Rect) GetSystemTrayRect(IntPtr taskbarHandle)
    {
        return GetTaskbarXamlElementRect(taskbarHandle, _trayCache, "SystemTrayIcon");
    }

    private (bool, Rect) GetTaskbarFrameRect(IntPtr taskbarHandle)
    {
        return GetTaskbarXamlElementRect(taskbarHandle, _taskbarFrameCache, "TaskbarFrame");
    }

    public void ToggleSourcesHub(bool openMixerTab = false)
    {
        if (_mainWindow == null) return;
        Dispatcher.Invoke(() =>
        {
            double anchorLeft = _lastPillLeftDip;
            double taskbarTop = _lastTaskbarTopDip;
            if (anchorLeft <= 0 || taskbarTop <= 0)
            {
                var wa = SystemParameters.WorkArea;
                anchorLeft = Math.Max(16, wa.Right - 454);
                taskbarTop = wa.Bottom;
            }
            FluentFlyoutWPF.Windows.SourcesHubWindow.Toggle(_mainWindow, anchorLeft, taskbarTop, openMixerTab);
        });
    }

    private void RefreshUnifiedProgressBar()
    {
        try
        {
            if (UnifiedPillBackdrop.Visibility != Visibility.Visible || UnifiedPillBackdrop.Width <= 0)
            {
                UnifiedProgressFill.Width = 0;
                return;
            }

            var session = _mainWindow?.GetActiveMediaSession();
            if (++_autoplayTickCounter >= 7)
            {
                _autoplayTickCounter = 0;
                if (YtMusicApiBridge.IsYtMusicSession(session?.Id))
                    _ = YtMusicApiBridge.CheckAndContinueYtMusicAutoplayAsync();
            }

            var ctrl = session?.ControlSession;
            if (ctrl == null)
            {
                UnifiedProgressFill.Width = 0;
                return;
            }

            var timeline = ctrl.GetTimelineProperties();
            if (timeline == null)
            {
                UnifiedProgressFill.Width = 0;
                return;
            }

            double maxSec = timeline.MaxSeekTime > timeline.StartTime
                ? (timeline.MaxSeekTime - timeline.StartTime).TotalSeconds
                : (timeline.EndTime - timeline.StartTime).TotalSeconds;

            if (maxSec <= 0.5)
            {
                UnifiedProgressFill.Width = 0;
                return;
            }

            bool isPlaying = ctrl.GetPlaybackInfo()?.PlaybackStatus == GlobalSystemMediaTransportControlsSessionPlaybackStatus.Playing;
            double posSec = (timeline.Position - timeline.StartTime).TotalSeconds;

            if (isPlaying && timeline.LastUpdatedTime != default)
            {
                TimeSpan utcDiff = DateTimeOffset.UtcNow - timeline.LastUpdatedTime.ToUniversalTime();
                TimeSpan localDiff = DateTime.Now - timeline.LastUpdatedTime.DateTime;
                double delta = Math.Abs(utcDiff.TotalMinutes) < 30 ? utcDiff.TotalSeconds : localDiff.TotalSeconds;
                if (delta > 0 && delta < maxSec)
                    posSec += delta;
            }

            double ratio = Math.Clamp(posSec / maxSec, 0.0, 1.0);
            UnifiedProgressFill.Width = UnifiedPillBackdrop.Width * ratio;
        }
        catch
        {
            UnifiedProgressFill.Width = 0;
        }
    }

    private void WidgetCanvas_MouseEnter(object sender, System.Windows.Input.MouseEventArgs e)
    {
        _hoverLeaveTimer.Stop();
        var anim = new System.Windows.Media.Animation.DoubleAnimation(1.0, TimeSpan.FromMilliseconds(200))
        {
            EasingFunction = new System.Windows.Media.Animation.CubicEase { EasingMode = System.Windows.Media.Animation.EasingMode.EaseOut }
        };
        WidgetCanvas.BeginAnimation(UIElement.OpacityProperty, anim);
    }

    private void WidgetCanvas_MouseLeave(object sender, System.Windows.Input.MouseEventArgs e)
    {
        _hoverLeaveTimer.Stop();
        _hoverLeaveTimer.Start();
    }

    private void OnAccentChanged(LumiAccentPalette.AccentPreset preset)
    {
        if (_isClosing) return;
        Dispatcher.BeginInvoke(ApplyAccentColor);
    }

    private void ApplyAccentColor()
    {
        UnifiedProgressFill.Background = new SolidColorBrush(LumiAccentPalette.CurrentColor);
    }

    protected override void OnClosed(EventArgs e)
    {
        _isClosing = true;
        LumiAccentPalette.AccentChanged -= OnAccentChanged;
        _timer.Stop();
        _hoverLeaveTimer.Stop();
        _unifiedProgressTimer.Stop();
        _autoHideTimer?.Stop();
        _autoHideTimer = null;
        Widget.StopPlaybackProgress();
        _widgetCache.Reset();
        _trayCache.Reset();
        _taskbarFrameCache.Reset();
        base.OnClosed(e);
    }
}