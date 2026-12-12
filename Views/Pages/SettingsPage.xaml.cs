using System;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using SLIDE.Models;
using SLIDE.Services;

namespace SLIDE.Views.Pages;

public partial class SettingsPage : NotchPage
{
    private bool _loading = true;
    private AppSettings S => Svc.Settings;

    public SettingsPage() { InitializeComponent(); }

    public override void Init(AppServices s)
    {
        base.Init(s);
        _loading = true;
        OpacitySlider.Value = S.Opacity * 100;
        WidthSlider.Value = S.ExpandedWidth;
        HeightSlider.Value = S.ExpandedHeight;
        VPosSlider.Value = S.VerticalPosition * 100;
        SpeedSlider.Value = S.AnimationSpeed;
        DelaySlider.Value = S.CollapseDelayMs;
        UpdateLabels();

        EdgeLeft.IsChecked = S.Edge == ScreenEdge.Left;
        EdgeRight.IsChecked = S.Edge == ScreenEdge.Right;
        SrcCustom.IsChecked = !IsAuto(S.Accent);
        SrcWindows.IsChecked = S.Accent.Equals("windows", StringComparison.OrdinalIgnoreCase);
        SrcWallpaper.IsChecked = S.Accent.Equals("wallpaper", StringComparison.OrdinalIgnoreCase);
        foreach (var child in SwatchPanel.Children)
            if (child is RadioButton rb && string.Equals(rb.Tag as string, S.Accent, StringComparison.OrdinalIgnoreCase)) rb.IsChecked = true;

        ToggleRemember.IsChecked = S.RememberPin;
        ToggleFullscreen.IsChecked = S.HideInFullscreen;
        ToggleNotify.IsChecked = S.ExpandOnNotification;
        ToggleDrag.IsChecked = S.EnableDragShelf;
        ToggleHotkey.IsChecked = S.EnableHotkey;
        Toggle24h.IsChecked = S.Use24Hour;
        ToggleSeconds.IsChecked = S.ShowSeconds;
        ToggleWeek.IsChecked = S.ShowWeekStrip;
        ToggleClipboard.IsChecked = S.ClipboardHistory;
        ToggleStartup.IsChecked = StartupService.IsEnabled();
        _loading = false;
    }

    private static bool IsAuto(string a) =>
        a.Equals("windows", StringComparison.OrdinalIgnoreCase) || a.Equals("wallpaper", StringComparison.OrdinalIgnoreCase);

    private void UpdateLabels()
    {
        OpacityValue.Text = $"{S.Opacity * 100:0}%";
        WidthValue.Text = $"{S.ExpandedWidth:0} px";
        HeightValue.Text = $"{S.ExpandedHeight:0} px";
        VPosValue.Text = $"{S.VerticalPosition * 100:0}%";
        SpeedValue.Text = $"{S.AnimationSpeed:0.0}×";
        DelayValue.Text = $"{S.CollapseDelayMs:0} ms";
    }

    private void Raise(string key) => Svc.SettingsChanged?.Invoke(key);

    private void Slider_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (_loading || sender is not Slider s) return;
        double v = s.Value;
        switch (s.Name)
        {
            case "OpacitySlider": S.Opacity = v / 100; break;
            case "WidthSlider": S.ExpandedWidth = v; break;
            case "HeightSlider": S.ExpandedHeight = v; break;
            case "VPosSlider": S.VerticalPosition = v / 100; break;
            case "SpeedSlider": S.AnimationSpeed = Math.Round(v, 1); break;
            case "DelaySlider": S.CollapseDelayMs = v; break;
        }
        UpdateLabels();
        if ((s.Tag as string) == "deferred") { if (!s.IsMouseCaptureWithin) Raise("layout"); }   // applied on release otherwise
        else Raise("live");
    }

    private void Slider_Released(object sender, MouseEventArgs e)
    {
        if (sender is Slider s && !s.IsMouseCaptureWithin) Raise("layout");
    }

    private void Toggle_Click(object sender, RoutedEventArgs e)
    {
        if (_loading || sender is not ToggleButton t) return;
        bool on = t.IsChecked == true;
        switch (t.Name)
        {
            case "ToggleRemember": S.RememberPin = on; Raise("save"); break;
            case "ToggleFullscreen": S.HideInFullscreen = on; Raise("save"); break;
            case "ToggleNotify": S.ExpandOnNotification = on; Raise("save"); break;
            case "ToggleDrag": S.EnableDragShelf = on; Raise("save"); break;
            case "ToggleHotkey": S.EnableHotkey = on; Raise("hotkey"); break;
            case "Toggle24h": S.Use24Hour = on; Raise("clock"); break;
            case "ToggleSeconds": S.ShowSeconds = on; Raise("clock"); break;
            case "ToggleWeek": S.ShowWeekStrip = on; Raise("clock"); break;
            case "ToggleClipboard": S.ClipboardHistory = on; Raise("clipboard"); break;
            case "ToggleStartup":
                StartupService.Set(on);
                t.IsChecked = StartupService.IsEnabled();
                break;
        }
    }

    private void Edge_Click(object sender, RoutedEventArgs e)
    {
        if (_loading) return;
        S.Edge = ReferenceEquals(sender, EdgeLeft) ? ScreenEdge.Left : ScreenEdge.Right;
        Raise("edge");
    }

    private void Swatch_Click(object sender, RoutedEventArgs e)
    {
        if (_loading || sender is not RadioButton rb || rb.Tag is not string hex) return;
        S.Accent = hex;
        SrcCustom.IsChecked = true;
        Raise("accent");
    }

    private void Source_Click(object sender, RoutedEventArgs e)
    {
        if (_loading || sender is not RadioButton rb) return;
        string mode = (string)rb.Tag;
        if (mode == "custom")
        {
            var picked = SwatchPanel.Children.OfType<RadioButton>().FirstOrDefault(x => x.IsChecked == true);
            S.Accent = picked?.Tag as string ?? "#0A84FF";
            if (picked == null) ((RadioButton)SwatchPanel.Children[0]).IsChecked = true;
        }
        else S.Accent = mode;
        Raise("accent");
    }
}
