using System;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Threading;
using SLIDE.Models;
using SLIDE.Services;
using SLIDE.Views.Pages;
using static SLIDE.Interop.NativeMethods;

namespace SLIDE.Views;

/// <summary>Live activity indicator, notification banner, drag-to-shelf and keyboard mode.</summary>
public partial class NotchWindow
{
    private enum ActivityKind { None, Timer, Stopwatch, Media }
    private ActivityKind _activity = ActivityKind.None;
    private readonly DispatcherTimer _bannerTimer = new() { Interval = TimeSpan.FromSeconds(4) };

    private void WireServices()
    {
        _svc.Notifications.Posted += OnNotification;
        _svc.Notifications.Changed += UpdateBell;
        _svc.Time.Changed += UpdateActivity;
        _svc.Time.Tick += UpdateActivity;
        _svc.Media.Changed += UpdateActivity;
        _bannerTimer.Tick += (_, _) => HideBanner();
        _svc.Media.Start();
    }

    // ---- live activity (collapsed notch) ------------------------------------------------

    private void UpdateActivity()
    {
        var t = _svc.Time;
        ActivityKind kind; double p = 1;
        if (t.TimerRunning)
        {
            kind = ActivityKind.Timer;
            p = t.TimerTotal.TotalSeconds > 0 ? t.TimerRemaining.TotalSeconds / t.TimerTotal.TotalSeconds : 0;
        }
        else if (t.StopwatchRunning)
        {
            kind = ActivityKind.Stopwatch;
            p = Math.Max(0.04, (t.StopwatchElapsed.TotalSeconds % 60) / 60);
        }
        else kind = _svc.Media.IsPlaying ? ActivityKind.Media : ActivityKind.None;

        ActivityHost.Visibility = kind == ActivityKind.None ? Visibility.Collapsed : Visibility.Visible;
        ActivityScale.ScaleY = Math.Clamp(p, 0.03, 1);

        if (kind == _activity) return;
        _activity = kind;
        if (kind is ActivityKind.Stopwatch or ActivityKind.Media)
        {
            ActivityFill.BeginAnimation(OpacityProperty, new DoubleAnimation(1, 0.35, TimeSpan.FromMilliseconds(kind == ActivityKind.Media ? 1800 : 1000))
            { AutoReverse = true, RepeatBehavior = RepeatBehavior.Forever, EasingFunction = new SineEase() });
        }
        else
        {
            ActivityFill.BeginAnimation(OpacityProperty, null);
            ActivityFill.Opacity = 1;
        }
    }

    // ---- notifications ----------------------------------------------------------------------

    private void UpdateBell() =>
        BellBadge.Visibility = _svc.Notifications.UnreadCount > 0 ? Visibility.Visible : Visibility.Collapsed;

    private void OnNotification(NotificationItem n)
    {
        UpdateBell();
        if (_settings.FocusMode) return;                       // focus mode: land silently in the inbox

        BannerGlyph.Text = n.Glyph;
        BannerTitle.Text = n.Title;
        BannerText.Text = n.Message;
        Banner.Visibility = Visibility.Visible;
        var ease = new CubicEase { EasingMode = EasingMode.EaseOut };
        Banner.BeginAnimation(OpacityProperty, new DoubleAnimation(1, TimeSpan.FromMilliseconds(200)) { EasingFunction = ease });
        BannerT.BeginAnimation(TranslateTransform.YProperty, new DoubleAnimation(-16, 0, TimeSpan.FromMilliseconds(260)) { EasingFunction = ease });
        _bannerTimer.Stop(); _bannerTimer.Start();

        if (_settings.ExpandOnNotification) _controller?.Flash(4800);
    }

    private void HideBanner()
    {
        _bannerTimer.Stop();
        var fade = new DoubleAnimation(0, TimeSpan.FromMilliseconds(220));
        fade.Completed += (_, _) => { if (Banner.Opacity < 0.05) Banner.Visibility = Visibility.Collapsed; };
        Banner.BeginAnimation(OpacityProperty, fade);
    }

    private void Banner_Click(object sender, MouseButtonEventArgs e)
    {
        HideBanner();
        if (_overlay != PageInbox) OpenOverlay(PageInbox);
        e.Handled = true;
    }

    // ---- drag to shelf ----------------------------------------------------------------------

    private static bool Accepts(IDataObject d) =>
        !d.GetDataPresent(ShelfPage.InternalFormat) &&
        (d.GetDataPresent(DataFormats.FileDrop) || d.GetDataPresent(DataFormats.UnicodeText));

    private void Notch_DragEnter(object sender, DragEventArgs e)
    {
        e.Handled = true;
        if (!Accepts(e.Data)) { e.Effects = DragDropEffects.None; return; }
        e.Effects = DragDropEffects.Copy;

        bool wasCollapsed = _controller?.State == NotchState.Collapsed;
        _controller?.ExpandForDrag();
        if (wasCollapsed) { CloseOverlay(); GoTo(ShelfIndex); }
    }

    private void Notch_DragOver(object sender, DragEventArgs e)
    {
        e.Effects = Accepts(e.Data) ? DragDropEffects.Copy : DragDropEffects.None;
        e.Handled = true;
    }

    private void Notch_Drop(object sender, DragEventArgs e)
    {
        e.Handled = true;
        if (!Accepts(e.Data)) return;
        int added = PageShelf.HandleDrop(e.Data);
        if (added > 0) { CloseOverlay(); GoTo(ShelfIndex); }
    }

    // ---- keyboard mode: the notch normally never takes focus; text boxes opt in ---------------

    private void EnableKeyboard()
    {
        if (_allowActivate) return;
        _allowActivate = true;
        int ex = GetWindowLong(_hwnd, GWL_EXSTYLE);
        SetWindowLong(_hwnd, GWL_EXSTYLE, ex & ~WS_EX_NOACTIVATE);
        Activate();
        SetForegroundWindow(_hwnd);
        _controller?.SetInteracting(true);
    }

    protected override void OnDeactivated(EventArgs e)
    {
        base.OnDeactivated(e);
        if (!_allowActivate) return;
        _allowActivate = false;
        int ex = GetWindowLong(_hwnd, GWL_EXSTYLE);
        SetWindowLong(_hwnd, GWL_EXSTYLE, ex | WS_EX_NOACTIVATE);
        Keyboard.ClearFocus();
        _controller?.SetInteracting(false);
    }
}
