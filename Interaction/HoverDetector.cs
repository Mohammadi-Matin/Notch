using System;
using System.Diagnostics;
using System.Windows;
using System.Windows.Threading;
using static SLIDE.Interop.NativeMethods;

namespace SLIDE.Interaction;

/// <summary>
/// Polls the cursor (no global hooks, so zero interference with other apps) and reports
/// debounced enter/leave events for a zone expressed in window DIP coordinates.
/// </summary>
public sealed class HoverDetector : IDisposable
{
    private readonly Window _window;
    private readonly Func<Rect> _zone;
    private readonly DispatcherTimer _timer;
    private readonly Stopwatch _clock = Stopwatch.StartNew();
    private bool _inside, _hovering, _heldInside;
    private double _changedAt;

    public double EnterDelayMs { get; set; } = 90;
    public double ExitDelayMs { get; set; } = 450;
    public bool IsInside => _inside;
    public bool IsHovering => _hovering;

    /// <summary>Immediate (undelayed) proximity changes, used for the subtle "peek" feedback.</summary>
    public event Action<bool>? ProximityChanged;
    /// <summary>True while a mouse button is held with the cursor in the zone (a drag may be arriving).</summary>
    public event Action<bool>? HeldInsideChanged;
    public event Action? Entered;
    public event Action? Left;

    public HoverDetector(Window window, Func<Rect> zone)
    {
        _window = window;
        _zone = zone;
        _timer = new DispatcherTimer(DispatcherPriority.Input) { Interval = TimeSpan.FromMilliseconds(25) };
        _timer.Tick += (_, _) => Tick();
    }

    public bool Enabled
    {
        get => _timer.IsEnabled;
        set
        {
            if (value) _timer.Start();
            else { _timer.Stop(); _inside = _hovering = _heldInside = false; }
        }
    }

    private void Tick()
    {
        if (!_window.IsVisible || !GetCursorPos(out POINT p)) return;

        Point dip;
        try { dip = _window.PointFromScreen(new Point(p.X, p.Y)); }
        catch (InvalidOperationException) { return; }

        bool inside = _zone().Contains(dip);
        double now = _clock.Elapsed.TotalMilliseconds;

        if (inside != _inside)
        {
            _inside = inside;
            _changedAt = now;
            ProximityChanged?.Invoke(inside);
        }

        bool heldInside = _inside && (GetAsyncKeyState(VK_LBUTTON) & 0x8000) != 0;
        if (heldInside != _heldInside) { _heldInside = heldInside; HeldInsideChanged?.Invoke(heldInside); }

        double elapsed = now - _changedAt;
        if (_inside && !_hovering && elapsed >= EnterDelayMs)
        {
            // Don't pop open while the user is dragging something (window resize, scrollbar, selection).
            if ((GetAsyncKeyState(VK_LBUTTON) & 0x8000) != 0) return;
            _hovering = true;
            Entered?.Invoke();
        }
        else if (!_inside && _hovering && elapsed >= ExitDelayMs && (GetAsyncKeyState(VK_LBUTTON) & 0x8000) == 0)
        {
            _hovering = false;
            Left?.Invoke();
        }
    }

    public void Dispose() => _timer.Stop();
}
