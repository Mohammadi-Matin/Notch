using System;
using System.Windows.Controls;
using System.Windows.Media.Animation;
using System.Windows.Media;

namespace SLIDE.Views.Pages;

public partial class Meter : UserControl
{
    public Meter() { InitializeComponent(); }

    public string Label { get => LabelText.Text; set => LabelText.Text = value; }

    public void Set(string value, double fraction)
    {
        ValueText.Text = value;
        var anim = new DoubleAnimation(Math.Clamp(fraction, 0, 1), TimeSpan.FromMilliseconds(380))
        { EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut } };
        Scale.BeginAnimation(ScaleTransform.ScaleXProperty, anim);
    }
}
