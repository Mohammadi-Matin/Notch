using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;
using Microsoft.Win32;
using SLIDE.Interaction;
using SLIDE.Models;
using SLIDE.Services;
using static SLIDE.Interop.NativeMethods;

namespace SLIDE.Views;

public partial class NotchWindow : Window
{
    private const double PadX = 28, PadY = 44;   // room for the drop shadow and spring overshoot
    private const int HotkeyId = 0x5C1D;

    private readonly AppSettings _settings;
    private readonly SettingsService _store;
    private readonly AppServices _svc;
    private readonly SolidColorBrush _fill = new(Colors.Black);
    private readonly DispatcherTimer _saveTimer = new() { Interval = TimeSpan.FromMilliseconds(500) };
    private NotchController? _controller;
    private IntPtr _hwnd;
    private bool _allowActivate;

    public IntPtr Handle => _hwnd;

    public NotchWindow(AppSettings settings, SettingsService store)
    {
        InitializeComponent();
        _settings = settings;
        _store = store;
        _svc = new AppServices(settings, store);

        Pill.Background = _fill;
        Width = _settings.ExpandedWidth + PadX;
        Height = Math.Max(_settings.ExpandedHeight, _settings.CollapsedHeight) + PadY;

        _svc.RequestKeyboard = EnableKeyboard;
        _svc.SetInteracting = v => _controller?.SetInteracting(v);
        _svc.SettingsChanged = OnSettingsChanged;

        ThemeService.Apply(_settings.Accent);
        InitPages();
        WireServices();

        _saveTimer.Tick += (_, _) => { _saveTimer.Stop(); _store.Save(_settings); };
        SourceInitialized += OnSourceInitialized;
        Loaded += OnLoaded;
        Closed += OnClosed;
        SystemEvents.DisplaySettingsChanged += OnDisplayChanged;
        SystemEvents.UserPreferenceChanged += OnUserPreferenceChanged;
    }

    // ---- lifecycle ------------------------------------------------------------------

    private void OnSourceInitialized(object? sender, EventArgs e)
    {
        _hwnd = new WindowInteropHelper(this).Handle;
        int ex = GetWindowLong(_hwnd, GWL_EXSTYLE);
        SetWindowLong(_hwnd, GWL_EXSTYLE, ex | WS_EX_TOOLWINDOW | WS_EX_NOACTIVATE);
        HwndSource.FromHwnd(_hwnd)?.AddHook(WndProc);
        ApplyEdgeLayout();
        Reposition();
        _svc.Clipboard.Attach(_hwnd);
        RegisterHotkey();
    }

    private void OnLoaded(object sender, RoutedEventArgs e)
    {
        _controller = new NotchController(this, _settings, _store);
        _controller.StateChanged += s =>
        {
            SetPinned(s == NotchState.Pinned);
            if (s != NotchState.Collapsed) SetPageVisible(true);
        };
        _controller.Start();
        UpdateActivity();
    }

    private void OnClosed(object? sender, EventArgs e)
    {
        SystemEvents.DisplaySettingsChanged -= OnDisplayChanged;
        SystemEvents.UserPreferenceChanged -= OnUserPreferenceChanged;
        UnregisterHotKey(_hwnd, HotkeyId);
        _svc.Clipboard.Detach();
        _svc.Monitor.Dispose();
        _svc.Notes.Save();
        _saveTimer.Stop();
        _store.Save(_settings);
        _controller?.Dispose();
    }

    private IntPtr WndProc(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
    {
        switch (msg)
        {
            case WM_MOUSEACTIVATE when !_allowActivate:       // never steal focus unless a text box asked for it
                handled = true;
                return (IntPtr)MA_NOACTIVATE;
            case WM_CLIPBOARDUPDATE:
                _svc.Clipboard.OnUpdate();
                handled = true;
                break;
            case WM_HOTKEY when wParam.ToInt32() == HotkeyId:
                _controller?.HotkeyToggle();
                handled = true;
                break;
        }
        return IntPtr.Zero;
    }

    protected override void OnDpiChanged(DpiScale oldDpi, DpiScale newDpi)
    {
        base.OnDpiChanged(oldDpi, newDpi);
        Dispatcher.BeginInvoke(Reposition);
    }

    private void OnDisplayChanged(object? s, EventArgs e) => Dispatcher.BeginInvoke(Reposition);

    private void OnUserPreferenceChanged(object s, UserPreferenceChangedEventArgs e)
    {
        if (e.Category is UserPreferenceCategory.Desktop or UserPreferenceCategory.Window)
            Dispatcher.BeginInvoke(Reposition);
        if (e.Category is UserPreferenceCategory.Color or UserPreferenceCategory.General or UserPreferenceCategory.Desktop &&
            (_settings.Accent.Equals("windows", StringComparison.OrdinalIgnoreCase) ||
             _settings.Accent.Equals("wallpaper", StringComparison.OrdinalIgnoreCase)))
            Dispatcher.BeginInvoke(new Action(() => ThemeService.Apply(_settings.Accent)));
    }

    // ---- API used by the controller --------------------------------------------------

    public Rect PillBounds
    {
        get
        {
            double w = Pill.Width, h = Pill.Height;
            double x = _settings.Edge == ScreenEdge.Right ? ActualWidth - w : 0;
            return new Rect(x, (ActualHeight - h) / 2, w, h);
        }
    }

    public void SetMetrics(double width, double height, double radius, double contentOpacity, double fill)
    {
        Pill.Width = width;
        Pill.Height = height;
        Pill.CornerRadius = _settings.Edge == ScreenEdge.Right
            ? new CornerRadius(radius, 0, 0, radius)
            : new CornerRadius(0, radius, radius, 0);

        ContentRoot.Opacity = contentOpacity;
        ContentRoot.IsHitTestVisible = contentOpacity > 0.6;
        ActivityHost.Opacity = Math.Clamp(1 - contentOpacity * 2.5, 0, 1);

        double glassAlpha = 238 * _settings.Opacity;           // collapsed = pure black, expanded = dark glass
        byte a = (byte)Math.Round(255 + (glassAlpha - 255) * fill);
        byte c = (byte)Math.Round(18 * fill);
        _fill.Color = Color.FromArgb(a, c, c, (byte)(c + (c > 0 ? 2 : 0)));
    }

    public void SetPinned(bool pinned)
    {
        PinGlyph.Text = pinned ? "\uE840" : "\uE718";
        PinButton.ToolTip = pinned ? "Unpin" : "Pin open";
    }

    /// <summary>Called once the collapse animation has fully settled.</summary>
    public void OnFullyCollapsed()
    {
        SetPageVisible(false);
        ResetPages();
    }

    public void SetSuppressed(bool hidden)
    {
        if (hidden) Hide();
        else { Show(); Reposition(); }
    }

    public void EnsureTopmost() =>
        SetWindowPos(_hwnd, HWND_TOPMOST, 0, 0, 0, 0, SWP_NOMOVE | SWP_NOSIZE | SWP_NOACTIVATE);

    public void SetDropCatcher(bool on)
    {
        DropCatcher.Height = _settings.CollapsedHeight + 40;
        DropCatcher.Visibility = on ? Visibility.Visible : Visibility.Collapsed;
    }

    // ---- layout / positioning -----------------------------------------------------------

    private void ApplyEdgeLayout()
    {
        bool right = _settings.Edge == ScreenEdge.Right;
        var align = right ? HorizontalAlignment.Right : HorizontalAlignment.Left;
        Pill.HorizontalAlignment = align;
        DropCatcher.HorizontalAlignment = align;
        ContentRoot.HorizontalAlignment = align;
        ContentRoot.Margin = right ? new Thickness(0, 0, 20, 0) : new Thickness(20, 0, 0, 0);
        ContentRoot.Width = _settings.ExpandedWidth - 40;     // fixed => content never reflows while animating
        ContentRoot.Height = _settings.ExpandedHeight - 36;
        ActivityHost.HorizontalAlignment = right ? HorizontalAlignment.Left : HorizontalAlignment.Right;
        ActivityHost.Margin = right ? new Thickness(2, 14, 0, 14) : new Thickness(0, 14, 2, 14);
    }

    /// <summary>Pins the (mostly transparent) host window to the monitor edge in physical pixels.</summary>
    public void Reposition()
    {
        if (_hwnd == IntPtr.Zero) return;
        var mon = ScreenService.GetPrimary();
        double scale = VisualTreeHelper.GetDpi(this).DpiScaleX;

        int w = (int)Math.Ceiling((_settings.ExpandedWidth + PadX) * scale);
        int h = (int)Math.Ceiling((Math.Max(_settings.ExpandedHeight, _settings.CollapsedHeight) + PadY) * scale);
        int x = _settings.Edge == ScreenEdge.Right ? mon.Bounds.Right - w : mon.Bounds.Left;

        double cy = mon.Work.Top + mon.Work.Height * _settings.VerticalPosition;
        int y = (int)Math.Round(cy - h / 2.0);
        y = Math.Clamp(y, mon.Work.Top, Math.Max(mon.Work.Top, mon.Work.Bottom - h));

        SetWindowPos(_hwnd, HWND_TOPMOST, x, y, w, h, SWP_NOACTIVATE | SWP_SHOWWINDOW);
    }

    private void CommitLayout()
    {
        Width = _settings.ExpandedWidth + PadX;
        Height = Math.Max(_settings.ExpandedHeight, _settings.CollapsedHeight) + PadY;
        ApplyEdgeLayout();
        Reposition();
        _controller?.ApplySettings();
        ScheduleSave();
    }

    private void ScheduleSave() { _saveTimer.Stop(); _saveTimer.Start(); }

    // ---- settings reactions -------------------------------------------------------------

    private void OnSettingsChanged(string key)
    {
        switch (key)
        {
            case "layout":
            case "edge": CommitLayout(); break;
            case "live": _controller?.ApplySettings(); ScheduleSave(); break;
            case "accent": ThemeService.Apply(_settings.Accent); ScheduleSave(); break;
            case "clock": PageHome.Refresh(); ScheduleSave(); break;
            case "hotkey": RegisterHotkey(); ScheduleSave(); break;
            case "clipboard":
                _svc.Clipboard.Enabled = _settings.ClipboardHistory;
                ScheduleSave();
                break;
            case "focus": UpdateHeader(); PageHome.Refresh(); ScheduleSave(); break;
            default: ScheduleSave(); break;
        }
    }

    private void RegisterHotkey()
    {
        if (_hwnd == IntPtr.Zero) return;
        UnregisterHotKey(_hwnd, HotkeyId);
        if (!_settings.EnableHotkey) return;
        if (!RegisterHotKey(_hwnd, HotkeyId, MOD_WIN | MOD_ALT | MOD_NOREPEAT, 0x53 /* S */))
            _svc.Notifications.Post("Hotkey unavailable", "Win+Alt+S is already used by another app.", "\uE783");
    }

    // ---- context menu -------------------------------------------------------------------

    private void Pill_ContextMenuOpening(object sender, ContextMenuEventArgs e) =>
        MenuPin.Header = _controller?.State == NotchState.Pinned ? "Unpin" : "Pin open";
    private void Menu_Opened(object sender, RoutedEventArgs e) => _controller?.SetInteracting(true);
    private void Menu_Closed(object sender, RoutedEventArgs e) => _controller?.SetInteracting(false);
    private void MenuPin_Click(object sender, RoutedEventArgs e) => _controller?.TogglePin();
    private void MenuInbox_Click(object sender, RoutedEventArgs e) => OpenOverlay(PageInbox);
    private void MenuSettings_Click(object sender, RoutedEventArgs e) => OpenOverlay(PageSettings);
    private void MenuExit_Click(object sender, RoutedEventArgs e) => Close();
    private void MenuEdge_Click(object sender, RoutedEventArgs e)
    {
        _settings.Edge = _settings.Edge == ScreenEdge.Right ? ScreenEdge.Left : ScreenEdge.Right;
        CommitLayout();
    }

    private void Pill_MouseLeftButtonUp(object sender, MouseButtonEventArgs e)
    {
        if (_overlay == null && _index == 0) _controller?.TogglePin();      // click empty Home area = pin
    }
    private void PinButton_Click(object sender, RoutedEventArgs e) => _controller?.TogglePin();
}
