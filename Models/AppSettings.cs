namespace SLIDE.Models;

public sealed class AppSettings
{
    public ScreenEdge Edge { get; set; } = ScreenEdge.Right;
    public double CollapsedWidth { get; set; } = 8;
    public double CollapsedHeight { get; set; } = 96;
    public double ExpandedWidth { get; set; } = 360;
    public double ExpandedHeight { get; set; } = 200;
    /// <summary>0 = top of work area, 1 = bottom, 0.5 = centred.</summary>
    public double VerticalPosition { get; set; } = 0.5;
    public double AnimationSpeed { get; set; } = 1.0;
    public double EnterDelayMs { get; set; } = 90;
    public double CollapseDelayMs { get; set; } = 450;
    public double Opacity { get; set; } = 1.0;
    public bool IsPinned { get; set; }
    public bool HideInFullscreen { get; set; } = true;

    public void Normalize()
    {
        ExpandedWidth = Math.Clamp(ExpandedWidth, 240, 720);
        ExpandedHeight = Math.Clamp(ExpandedHeight, 120, 640);
        CollapsedWidth = Math.Clamp(CollapsedWidth, 4, 24);
        CollapsedHeight = Math.Clamp(CollapsedHeight, 40, 240);
        VerticalPosition = Math.Clamp(VerticalPosition, 0.05, 0.95);
        AnimationSpeed = Math.Clamp(AnimationSpeed, 0.4, 2.5);
        EnterDelayMs = Math.Clamp(EnterDelayMs, 0, 1000);
        CollapseDelayMs = Math.Clamp(CollapseDelayMs, 0, 5000);
        Opacity = Math.Clamp(Opacity, 0.5, 1.0);
    }
}
