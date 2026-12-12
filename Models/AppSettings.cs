using System;

namespace SLIDE.Models;

public sealed class AppSettings
{
    public int SchemaVersion { get; set; }

    // layout
    public ScreenEdge Edge { get; set; } = ScreenEdge.Right;
    public double CollapsedWidth { get; set; } = 8;
    public double CollapsedHeight { get; set; } = 96;
    public double ExpandedWidth { get; set; } = 400;
    public double ExpandedHeight { get; set; } = 330;
    /// <summary>0 = top of work area, 1 = bottom, 0.5 = centred.</summary>
    public double VerticalPosition { get; set; } = 0.5;

    // look
    public string Accent { get; set; } = "#0A84FF";
    public double Opacity { get; set; } = 1.0;

    // behaviour
    public double AnimationSpeed { get; set; } = 1.0;
    public double EnterDelayMs { get; set; } = 90;
    public double CollapseDelayMs { get; set; } = 450;
    public bool IsPinned { get; set; }
    public bool RememberPin { get; set; } = true;
    public bool HideInFullscreen { get; set; } = true;

    public bool ExpandOnNotification { get; set; } = true;
    public bool ClipboardHistory { get; set; } = true;
    public bool EnableHotkey { get; set; } = true;
    public bool EnableDragShelf { get; set; } = true;
    public bool FocusMode { get; set; }

    // clock
    public bool Use24Hour { get; set; } = true;
    public bool ShowSeconds { get; set; }
    public bool ShowWeekStrip { get; set; } = true;

    public void Normalize()
    {
        ExpandedWidth = Math.Clamp(ExpandedWidth, 340, 580);
        ExpandedHeight = Math.Clamp(ExpandedHeight, 280, 480);
        CollapsedWidth = Math.Clamp(CollapsedWidth, 4, 24);
        CollapsedHeight = Math.Clamp(CollapsedHeight, 40, 240);
        VerticalPosition = Math.Clamp(VerticalPosition, 0.1, 0.9);
        AnimationSpeed = Math.Clamp(AnimationSpeed, 0.5, 2.0);
        EnterDelayMs = Math.Clamp(EnterDelayMs, 0, 1000);
        CollapseDelayMs = Math.Clamp(CollapseDelayMs, 0, 2000);
        Opacity = Math.Clamp(Opacity, 0.5, 1.0);
        if (!Accent.Equals("windows", StringComparison.OrdinalIgnoreCase) && !Accent.Equals("wallpaper", StringComparison.OrdinalIgnoreCase))
        {
            try { _ = System.Windows.Media.ColorConverter.ConvertFromString(Accent); }
            catch { Accent = "#0A84FF"; }
        }
    }
}
