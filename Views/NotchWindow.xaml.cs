using System;
using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Animation;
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
    private readonly DispatcherTimer _saveTimer = new() { Interval = TimeSpan.FromMilliseconds(500) };
    private NotchController? _controller;
    private IntPtr _hwnd;
    private bool _loading = true;       // true until the UI has been populated (suppresses change handlers)
    private bool _onSettings;
    private DateTime _lastDay = DateTime.MinValue;

    public IntPtr Handle => _hwnd;

    public NotchWindow(AppSettings settings, SettingsService store)
    {
        InitializeComponent();
        _settings = settings;
        _store = store;

        Pill.Background = _fill;
        Width = _settings.ExpandedWidth + PadX;
        Height = Math.Max(_settings.ExpandedHeight, _settings.CollapsedHeight) + PadY;

        SetAccent(_settings.Accent, save: false);
        LoadSettingsIntoUi();

        _clockTimer.Tick += (_, _) => UpdateClock();
        _saveTimer.Tick += (_, _) => { _saveTimer.Stop(); _store.Save(_settings); };

        SourceInitialized += OnSourceInitialized;
        Loaded += OnLoaded;
        Closed += OnClosed;
        SystemEvents.DisplaySettingsChanged += OnDisplayChanged;
        SystemEvents.UserPreferenceChanged += OnUserPreferenceChanged;

        _loading = false;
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
        _saveTimer.Stop();
        _store.Save(_settings);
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

        ContentRoot.Opacity = contentOpacity;
        ContentRoot.IsHitTestVisible = contentOpacity > 0.6;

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

    /// <summary>Called once the collapse animation has fully settled.</summary>
    public void OnFullyCollapsed()
    {
        _clockTimer.Stop();
        ResetPage();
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
        ContentRoot.HorizontalAlignment = align;
        ContentRoot.Margin = right ? new Thickness(0, 0, 20, 0) : new Thickness(20, 0, 0, 0);
        ContentRoot.Width = _settings.ExpandedWidth - 40;     // fixed => content never reflows while animating
        ContentRoot.Height = _settings.ExpandedHeight - 36;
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

    // ---- clock + week strip ---------------------------------------------------------------

    private void UpdateClock()
    {
        var now = DateTime.Now;
        var cul = CultureInfo.CurrentCulture;

        if (_settings.Use24Hour)
        {
            TimeRun.Text = now.ToString("HH:mm", cul);
            AmPmRun.Text = "";
        }
        else
        {
            TimeRun.Text = now.ToString("h:mm", cul);
            AmPmRun.Text = " " + (now.Hour < 12 ? cul.DateTimeFormat.AMDesignator : cul.DateTimeFormat.PMDesignator);
        }
        SecRun.Text = _settings.ShowSeconds ? now.ToString(":ss", cul) : "";
        DayText.Text = now.ToString("dddd", cul);
        DateText.Text = now.ToString("d MMMM yyyy", cul);

        if (now.Date != _lastDay) { _lastDay = now.Date; BuildWeekStrip(); }
    }

    private void BuildWeekStrip()
    {
        WeekStrip.Children.Clear();
        var cul = CultureInfo.CurrentCulture;
        DateTime today = DateTime.Today;
        int first = (int)cul.DateTimeFormat.FirstDayOfWeek;
        DateTime start = today.AddDays(-(((int)today.DayOfWeek - first + 7) % 7));

        var accent = (SolidColorBrush)Resources["AccentBrush"];
        Color ac = accent.Color;
        double luma = (0.299 * ac.R + 0.587 * ac.G + 0.114 * ac.B) / 255;
        Brush onAccent = luma > 0.6 ? Brushes.Black : Brushes.White;
        Brush muted = new SolidColorBrush(Color.FromArgb(0x80, 255, 255, 255));
        Brush normal = new SolidColorBrush(Color.FromArgb(0xD0, 255, 255, 255));

        for (int i = 0; i < 7; i++)
        {
            DateTime d = start.AddDays(i);
            bool isToday = d == today;

            var label = new TextBlock
            {
                Text = cul.DateTimeFormat.GetAbbreviatedDayName(d.DayOfWeek),
                FontSize = 10, Foreground = muted,
                HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 0, 0, 4)
            };
            var number = new TextBlock
            {
                Text = d.Day.ToString(cul), FontSize = 12.5,
                FontWeight = isToday ? FontWeights.SemiBold : FontWeights.Normal,
                Foreground = isToday ? onAccent : normal,
                HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center
            };
            var circle = new Border
            {
                Width = 28, Height = 28, CornerRadius = new CornerRadius(14),
                Background = isToday ? accent : Brushes.Transparent, Child = number
            };
            var col = new StackPanel { HorizontalAlignment = HorizontalAlignment.Center };
            col.Children.Add(label);
            col.Children.Add(circle);
            WeekStrip.Children.Add(col);
        }
    }

    // ---- page switching (Home <-> Settings) -------------------------------------------------

    private void ShowPage(bool settings)
    {
        if (_onSettings == settings) return;
        _onSettings = settings;
        Transition(settings ? HomePage : SettingsPage, show: false, offset: settings ? -14 : 14);
        Transition(settings ? SettingsPage : HomePage, show: true, offset: settings ? 14 : -14);
    }

    private static void Transition(FrameworkElement page, bool show, double offset)
    {
        var t = (TranslateTransform)page.RenderTransform;
        var ease = new CubicEase { EasingMode = EasingMode.EaseOut };
        page.IsHitTestVisible = show;

        if (show)
        {
            var dur = TimeSpan.FromMilliseconds(240);
            page.Visibility = Visibility.Visible;
            page.BeginAnimation(OpacityProperty, new DoubleAnimation(1, dur) { EasingFunction = ease, BeginTime = TimeSpan.FromMilliseconds(60) });
            t.BeginAnimation(TranslateTransform.XProperty, new DoubleAnimation(offset, 0, dur) { EasingFunction = ease, BeginTime = TimeSpan.FromMilliseconds(60) });
        }
        else
        {
            var dur = TimeSpan.FromMilliseconds(150);
            var fade = new DoubleAnimation(0, dur) { EasingFunction = ease };
            fade.Completed += (_, _) => { if (!page.IsHitTestVisible) page.Visibility = Visibility.Collapsed; };
            page.BeginAnimation(OpacityProperty, fade);
            t.BeginAnimation(TranslateTransform.XProperty, new DoubleAnimation(offset, dur) { EasingFunction = ease });
        }
    }

    private void ResetPage()
    {
        if (!_onSettings) return;
        _onSettings = false;
        foreach (var p in new FrameworkElement[] { HomePage, SettingsPage })
        {
            p.BeginAnimation(OpacityProperty, null);
            ((TranslateTransform)p.RenderTransform).BeginAnimation(TranslateTransform.XProperty, null);
            ((TranslateTransform)p.RenderTransform).X = 0;
        }
        HomePage.Opacity = 1; HomePage.Visibility = Visibility.Visible; HomePage.IsHitTestVisible = true;
        SettingsPage.Opacity = 0; SettingsPage.Visibility = Visibility.Collapsed; SettingsPage.IsHitTestVisible = false;
    }

    // ---- settings UI ----------------------------------------------------------------------

    private void LoadSettingsIntoUi()
    {
        OpacitySlider.Value = _settings.Opacity * 100;
        WidthSlider.Value = _settings.ExpandedWidth;
        HeightSlider.Value = _settings.ExpandedHeight;
        VPosSlider.Value = _settings.VerticalPosition * 100;
        SpeedSlider.Value = _settings.AnimationSpeed;
        DelaySlider.Value = _settings.CollapseDelayMs;
        UpdateValueLabels();

        EdgeLeft.IsChecked = _settings.Edge == ScreenEdge.Left;
        EdgeRight.IsChecked = _settings.Edge == ScreenEdge.Right;

        ToggleRemember.IsChecked = _settings.RememberPin;
        ToggleFullscreen.IsChecked = _settings.HideInFullscreen;
        Toggle24h.IsChecked = _settings.Use24Hour;
        ToggleSeconds.IsChecked = _settings.ShowSeconds;
        ToggleWeek.IsChecked = _settings.ShowWeekStrip;
        ToggleStartup.IsChecked = StartupService.IsEnabled();
        WeekStrip.Visibility = _settings.ShowWeekStrip ? Visibility.Visible : Visibility.Collapsed;

        foreach (var child in SwatchPanel.Children)
            if (child is RadioButton rb && string.Equals(rb.Tag as string, _settings.Accent, StringComparison.OrdinalIgnoreCase))
                rb.IsChecked = true;
    }

    private void UpdateValueLabels()
    {
        OpacityValue.Text = $"{_settings.Opacity * 100:0}%";
        WidthValue.Text = $"{_settings.ExpandedWidth:0} px";
        HeightValue.Text = $"{_settings.ExpandedHeight:0} px";
        VPosValue.Text = $"{_settings.VerticalPosition * 100:0}%";
        SpeedValue.Text = $"{_settings.AnimationSpeed:0.0}×";
        DelayValue.Text = $"{_settings.CollapseDelayMs:0} ms";
    }

    private void SetAccent(string hex, bool save = true)
    {
        Color c;
        try { c = (Color)ColorConverter.ConvertFromString(hex); } catch { c = Color.FromRgb(0x0A, 0x84, 0xFF); hex = "#0A84FF"; }
        Resources["AccentBrush"] = new SolidColorBrush(c);
        _settings.Accent = hex;
        _lastDay = DateTime.MinValue;                       // force strip rebuild with the new colour
        if (IsLoaded || _hwnd != IntPtr.Zero) UpdateClock();
        if (save) ScheduleSave();
    }

    private void Slider_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (_loading || sender is not Slider s) return;
        double v = s.Value;
        switch (s.Name)
        {
            case "OpacitySlider": _settings.Opacity = v / 100; break;
            case "WidthSlider": _settings.ExpandedWidth = v; break;
            case "HeightSlider": _settings.ExpandedHeight = v; break;
            case "VPosSlider": _settings.VerticalPosition = v / 100; break;
            case "SpeedSlider": _settings.AnimationSpeed = Math.Round(v, 1); break;
            case "DelaySlider": _settings.CollapseDelayMs = v; break;
        }
        UpdateValueLabels();

        if ((s.Tag as string) == "deferred")
        {
            // Size/position changes move the slider itself, so apply them when the thumb is released.
            if (!s.IsMouseCaptureWithin) CommitLayout();
        }
        else
        {
            _controller?.ApplySettings();
            ScheduleSave();
        }
    }

    private void Slider_Released(object sender, MouseEventArgs e)
    {
        if (sender is Slider s && !s.IsMouseCaptureWithin) CommitLayout();
    }

    private void Toggle_Click(object sender, RoutedEventArgs e)
    {
        if (_loading || sender is not ToggleButton t) return;
        bool on = t.IsChecked == true;
        switch (t.Name)
        {
            case "ToggleRemember": _settings.RememberPin = on; break;
            case "ToggleFullscreen": _settings.HideInFullscreen = on; break;
            case "Toggle24h": _settings.Use24Hour = on; UpdateClock(); break;
            case "ToggleSeconds": _settings.ShowSeconds = on; UpdateClock(); break;
            case "ToggleWeek":
                _settings.ShowWeekStrip = on;
                WeekStrip.Visibility = on ? Visibility.Visible : Visibility.Collapsed;
                break;
            case "ToggleStartup":
                StartupService.Set(on);
                t.IsChecked = StartupService.IsEnabled();
                return;
        }
        ScheduleSave();
    }

    private void Edge_Click(object sender, RoutedEventArgs e)
    {
        if (_loading) return;
        SetEdge(ReferenceEquals(sender, EdgeLeft) ? ScreenEdge.Left : ScreenEdge.Right);
    }

    private void SetEdge(ScreenEdge edge)
    {
        _settings.Edge = edge;
        EdgeLeft.IsChecked = edge == ScreenEdge.Left;
        EdgeRight.IsChecked = edge == ScreenEdge.Right;
        CommitLayout();
    }

    private void Swatch_Click(object sender, RoutedEventArgs e)
    {
        if (_loading || sender is not RadioButton rb || rb.Tag is not string hex) return;
        SetAccent(hex);
    }

    // ---- input -------------------------------------------------------------------------

    private void Pill_MouseLeftButtonUp(object sender, MouseButtonEventArgs e)
    {
        if (!_onSettings) _controller?.TogglePin();
    }

    private void PinButton_Click(object sender, RoutedEventArgs e) => _controller?.TogglePin();
    private void SettingsButton_Click(object sender, RoutedEventArgs e) => ShowPage(true);
    private void BackButton_Click(object sender, RoutedEventArgs e) => ShowPage(false);

    private void Pill_ContextMenuOpening(object sender, ContextMenuEventArgs e) =>
        MenuPin.Header = _controller?.State == NotchState.Pinned ? "Unpin" : "Pin open";

    private void Menu_Opened(object sender, RoutedEventArgs e) => _controller?.SetInteracting(true);
    private void Menu_Closed(object sender, RoutedEventArgs e) => _controller?.SetInteracting(false);
    private void MenuPin_Click(object sender, RoutedEventArgs e) => _controller?.TogglePin();
    private void MenuSettings_Click(object sender, RoutedEventArgs e) => ShowPage(true);
    private void MenuExit_Click(object sender, RoutedEventArgs e) => Close();
    private void MenuEdge_Click(object sender, RoutedEventArgs e) =>
        SetEdge(_settings.Edge == ScreenEdge.Right ? ScreenEdge.Left : ScreenEdge.Right);
}
