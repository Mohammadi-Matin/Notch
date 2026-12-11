using System.Globalization;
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

    private readonly AppSettings _settings;
    private readonly SettingsService _store;
    private readonly SolidColorBrush _fill = new(Colors.Black);
    private readonly DispatcherTimer _clockTimer = new() { Interval = TimeSpan.FromSeconds(1) };
    private NotchController? _controller;
    private IntPtr _hwnd;

    public IntPtr Handle => _hwnd;

    public NotchWindow(AppSettings settings, SettingsService store)
    {
        InitializeComponent();
        _settings = settings;
        _store = store;

        Pill.Background = _fill;
        Width = _settings.ExpandedWidth + PadX;
        Height = Math.Max(_settings.ExpandedHeight, _settings.CollapsedHeight) + PadY;

        _clockTimer.Tick += (_, _) => UpdateClock();
        UpdateClock();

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
    }

    private void OnLoaded(object sender, RoutedEventArgs e)
    {
        _controller = new NotchController(this, _settings, _store);
        _controller.StateChanged += s => SetPinned(s == NotchState.Pinned);
        _controller.Start();
    }

    private void OnClosed(object? sender, EventArgs e)
    {
        SystemEvents.DisplaySettingsChanged -= OnDisplayChanged;
        SystemEvents.UserPreferenceChanged -= OnUserPreferenceChanged;
        _clockTimer.Stop();
        _controller?.Dispose();
    }

    private IntPtr WndProc(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
    {
        if (msg == WM_MOUSEACTIVATE) { handled = true; return (IntPtr)MA_NOACTIVATE; }   // never steal focus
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

        Content.Opacity = contentOpacity;
        Content.IsHitTestVisible = contentOpacity > 0.6;

        // Collapsed = pure black. Expanded = refined translucent dark glass.
        double glassAlpha = 238 * _settings.Opacity;
        byte a = (byte)Math.Round(255 + (glassAlpha - 255) * fill);
        byte c = (byte)Math.Round(18 * fill);
        _fill.Color = Color.FromArgb(a, c, c, (byte)(c + (c > 0 ? 2 : 0)));
    }

    public void SetPinned(bool pinned)
    {
        PinGlyph.Text = pinned ? "\uE840" : "\uE718";
        PinButton.ToolTip = pinned ? "Unpin" : "Pin open";
    }

    public void SetClockRunning(bool run)
    {
        if (run) { UpdateClock(); _clockTimer.Start(); } else _clockTimer.Stop();
    }

    public void SetSuppressed(bool hidden)
    {
        if (hidden) Hide();
        else { Show(); Reposition(); }
    }

    public void EnsureTopmost() =>
        SetWindowPos(_hwnd, HWND_TOPMOST, 0, 0, 0, 0, SWP_NOMOVE | SWP_NOSIZE | SWP_NOACTIVATE);

    // ---- layout / positioning -----------------------------------------------------------

    private void ApplyEdgeLayout()
    {
        bool right = _settings.Edge == ScreenEdge.Right;
        var align = right ? HorizontalAlignment.Right : HorizontalAlignment.Left;
        Pill.HorizontalAlignment = align;
        Content.HorizontalAlignment = align;
        Content.Margin = right ? new Thickness(0, 0, 20, 0) : new Thickness(20, 0, 0, 0);
        Content.Width = _settings.ExpandedWidth - 40;     // fixed => content never reflows while animating
        Content.Height = _settings.ExpandedHeight - 36;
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

    private void UpdateClock()
    {
        var now = DateTime.Now;
        TimeText.Text = now.ToString("t", CultureInfo.CurrentCulture);
        DateText.Text = now.ToString("dddd, d MMMM", CultureInfo.CurrentCulture);
    }

    // ---- input -------------------------------------------------------------------------

    private void Pill_MouseLeftButtonUp(object sender, MouseButtonEventArgs e) => _controller?.TogglePin();
    private void PinButton_Click(object sender, RoutedEventArgs e) => _controller?.TogglePin();

    private void Pill_ContextMenuOpening(object sender, ContextMenuEventArgs e) =>
        MenuPin.Header = _controller?.State == NotchState.Pinned ? "Unpin" : "Pin open";

    private void Menu_Opened(object sender, RoutedEventArgs e) => _controller?.SetInteracting(true);
    private void Menu_Closed(object sender, RoutedEventArgs e) => _controller?.SetInteracting(false);
    private void MenuPin_Click(object sender, RoutedEventArgs e) => _controller?.TogglePin();
    private void MenuExit_Click(object sender, RoutedEventArgs e) => Close();

    private void MenuEdge_Click(object sender, RoutedEventArgs e)
    {
        _settings.Edge = _settings.Edge == ScreenEdge.Right ? ScreenEdge.Left : ScreenEdge.Right;
        _store.Save(_settings);
        ApplyEdgeLayout();
        Reposition();
        _controller?.ApplySettings();
    }
}
