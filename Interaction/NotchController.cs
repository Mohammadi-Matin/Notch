using System;
using System.Diagnostics;
using System.Windows;
using System.Windows.Media;
using System.Windows.Threading;
using SLIDE.Models;
using SLIDE.Motion;
using SLIDE.Services;
using SLIDE.Views;

namespace SLIDE.Interaction;

/// <summary>State machine + animation driver. The window only renders what this tells it to.</summary>
public sealed class NotchController : IDisposable
{
    private const double PeekExtra = 6;

    private readonly NotchWindow _window;
    private readonly AppSettings _settings;
    private readonly SettingsService _store;
    private readonly SpringAnimator _open = new();
    private readonly SpringAnimator _peek = new();
    private readonly HoverDetector _hover;
    private readonly DispatcherTimer _watchdog = new() { Interval = TimeSpan.FromMilliseconds(500) };
    private readonly Stopwatch _clock = Stopwatch.StartNew();
    private double _lastFrame;
    private readonly DispatcherTimer _flash = new();
    private bool _rendering, _interacting, _hiddenForFullscreen;

    public NotchState State { get; private set; } = NotchState.Collapsed;
    public event Action<NotchState>? StateChanged;

    public NotchController(NotchWindow window, AppSettings settings, SettingsService store)
    {
        _window = window; _settings = settings; _store = store;

        _hover = new HoverDetector(window, GetHitZone);
        _hover.ProximityChanged += inside =>
        {
            if (State != NotchState.Collapsed) return;
            _peek.Target = inside ? 1 : 0;
            StartRendering();
        };
        _hover.Entered += () => { if (State == NotchState.Collapsed) SetState(NotchState.Expanded); };
        _hover.Left += () => { if (State == NotchState.Expanded && !_interacting) SetState(NotchState.Collapsed); };
        _hover.HeldInsideChanged += held =>
            _window.SetDropCatcher(held && State == NotchState.Collapsed && _settings.EnableDragShelf);
        _watchdog.Tick += (_, _) => Watchdog();
        _flash.Tick += (_, _) => FlashTick();
    }

    public void Start()
    {
        ApplySettings();
        if (_settings.IsPinned && _settings.RememberPin)
        {
            State = NotchState.Pinned;
            _open.Snap(1);
            StateChanged?.Invoke(State);
        }
        ApplyMetrics();
        _hover.Enabled = true;
        _watchdog.Start();
    }

    public void ApplySettings()
    {
        double speed = _settings.AnimationSpeed;
        _open.Omega = 21 * speed;
        _peek.Omega = 32 * speed;
        _peek.Zeta = 1;
        _hover.EnterDelayMs = _settings.EnterDelayMs;
        _hover.ExitDelayMs = _settings.CollapseDelayMs;
        ApplyMetrics();
    }

    // ---- public commands ----------------------------------------------------------------

    public void TogglePin()
    {
        if (State == NotchState.Pinned)
            SetState(_hover.IsInside ? NotchState.Expanded : NotchState.Collapsed);
        else
            SetState(NotchState.Pinned);
    }

    /// <summary>Opens the notch briefly (notifications, drags) and closes it again if the cursor isn't near.</summary>
    public void Flash(int milliseconds)
    {
        if (State == NotchState.Collapsed) SetState(NotchState.Expanded);
        else if (State != NotchState.Expanded) return;
        _flash.Stop();
        _flash.Interval = TimeSpan.FromMilliseconds(milliseconds);
        _flash.Start();
    }

    public void ExpandForDrag() => Flash(6000);

    private void FlashTick()
    {
        _flash.Stop();
        if (State == NotchState.Expanded && !_hover.IsInside && !_interacting) SetState(NotchState.Collapsed);
    }

    /// <summary>Global hotkey: open and pin, or close.</summary>
    public void HotkeyToggle() => SetState(State == NotchState.Pinned ? NotchState.Collapsed : NotchState.Pinned);

    /// <summary>Keeps the notch open while a menu or dialog belonging to it is showing.</summary>
    public void SetInteracting(bool value)
    {
        _interacting = value;
        if (!value && State == NotchState.Expanded && !_hover.IsInside)
            SetState(NotchState.Collapsed);
    }

    // ---- state ------------------------------------------------------------------------

    private void SetState(NotchState next)
    {
        if (next == State) return;
        var previous = State;
        State = next;
        _window.SetDropCatcher(false);

        bool collapsing = next == NotchState.Collapsed;
        _open.Zeta = collapsing ? 0.95 : 0.78;   // tiny overshoot on open, none on close
        _open.Target = collapsing ? 0 : 1;
        _peek.Target = collapsing && _hover.IsInside ? 1 : 0;

        bool pinned = next == NotchState.Pinned;
        if (_settings.IsPinned != pinned) { _settings.IsPinned = pinned; _store.Save(_settings); }

        if (next == NotchState.Pinned && previous != NotchState.Collapsed) _open.Nudge(-1.1);   // little "click" bounce
        StateChanged?.Invoke(next);
        StartRendering();
    }

    private Rect GetHitZone()
    {
        Rect pill = _window.PillBounds;
        bool open = State != NotchState.Collapsed || _open.Value > 0.25;
        if (open)
        {
            // Generous margin: moving from notch into the interface can never trigger a collapse.
            pill.Inflate(20, 20);
            return pill;
        }
        double w = Math.Max(pill.Width, 16);
        double x = _settings.Edge == ScreenEdge.Right ? _window.ActualWidth - w : 0;
        return new Rect(x, pill.Y - 16, w, pill.Height + 32);
    }

    // ---- animation loop (runs only while something is moving) ----------------------------

    private void StartRendering()
    {
        if (_rendering) return;
        _rendering = true;
        _lastFrame = _clock.Elapsed.TotalSeconds;
        CompositionTarget.Rendering += OnRendering;
    }

    private void OnRendering(object? sender, EventArgs e)
    {
        double now = _clock.Elapsed.TotalSeconds;
        double dt = now - _lastFrame;
        if (dt <= 0) return;
        _lastFrame = now;

        _open.Step(dt);
        _peek.Step(dt);
        ApplyMetrics();

        if (_open.IsSettled && _peek.IsSettled)
        {
            _open.Snap(); _peek.Snap();
            ApplyMetrics();
            CompositionTarget.Rendering -= OnRendering;
            _rendering = false;
            if (State == NotchState.Collapsed) _window.OnFullyCollapsed();
        }
    }

    private void ApplyMetrics()
    {
        double o = _open.Value, pk = _peek.Value;
        double oc = Math.Clamp(o, 0, 1);

        double w = Lerp(_settings.CollapsedWidth, _settings.ExpandedWidth, o) + PeekExtra * pk * (1 - oc);
        double h = Lerp(_settings.CollapsedHeight, _settings.ExpandedHeight, o) + 4 * pk * (1 - oc);
        w = Math.Max(w, 2); h = Math.Max(h, 2);

        double radius = Math.Min(Lerp(4, 30, oc), Math.Min(w, h) / 2);
        double content = Smooth((o - 0.45) / 0.4);
        _window.SetMetrics(w, h, radius, content, Math.Clamp(o * 1.6, 0, 1));
    }

    private static double Lerp(double a, double b, double t) => a + (b - a) * t;
    private static double Smooth(double x) { x = Math.Clamp(x, 0, 1); return x * x * (3 - 2 * x); }

    // ---- housekeeping -----------------------------------------------------------------

    private void Watchdog()
    {
        bool fs = _settings.HideInFullscreen &&
                  ScreenService.IsFullscreenAppActive(_window.Handle, ScreenService.GetPrimary());
        if (fs != _hiddenForFullscreen)
        {
            _hiddenForFullscreen = fs;
            _hover.Enabled = !fs;
            _window.SetSuppressed(fs);
        }
        if (!_hiddenForFullscreen) _window.EnsureTopmost();
    }

    public void Dispose()
    {
        _watchdog.Stop();
        _flash.Stop();
        _hover.Dispose();
        if (_rendering) CompositionTarget.Rendering -= OnRendering;
    }
}
