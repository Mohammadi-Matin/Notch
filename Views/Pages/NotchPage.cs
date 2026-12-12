using System.Windows.Controls;
using System.Windows.Media;
using SLIDE.Services;

namespace SLIDE.Views.Pages;

/// <summary>Base for every page hosted in the notch. Gives the window a uniform slide/fade handle.</summary>
public class NotchPage : UserControl
{
    protected AppServices Svc = null!;

    public NotchPage() { RenderTransform = new TranslateTransform(); }

    public virtual void Init(AppServices services) { Svc = services; }
    /// <summary>The page became visible while the notch is open: start timers / subscriptions.</summary>
    public virtual void OnShown() { }
    /// <summary>The page is no longer visible: stop everything that costs CPU.</summary>
    public virtual void OnHidden() { }
}
