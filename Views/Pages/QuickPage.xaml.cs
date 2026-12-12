using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using SLIDE.Services;

namespace SLIDE.Views.Pages;

public partial class QuickPage : NotchPage
{
    private bool _loading;
    private readonly DispatcherTimer _brightDebounce = new() { Interval = TimeSpan.FromMilliseconds(180) };
    private bool _brightnessKnown;

    public QuickPage() { InitializeComponent(); _brightDebounce.Tick += (_, _) => { _brightDebounce.Stop(); _ = BrightnessService.SetAsync((int)BrightSlider.Value); }; }

    public override void Init(AppServices s) { base.Init(s); s.Launcher.Changed += BuildLauncher; BuildLauncher(); }

    public override async void OnShown()
    {
        _loading = true;
        float? v = Svc.Audio.GetVolume();
        VolSlider.IsEnabled = v.HasValue;
        VolSlider.Value = (v ?? 0) * 100;
        UpdateVolUi();
        FocusToggle.IsChecked = Svc.Settings.FocusMode;
        _loading = false;

        if (!_brightnessKnown)
        {
            int? b = await BrightnessService.GetAsync();
            _brightnessKnown = true;
            if (b.HasValue)
            {
                _loading = true; BrightSlider.Value = b.Value; BrightText.Text = $"{b}%"; _loading = false;
                BrightRow.Visibility = Visibility.Visible;
            }
        }
    }

    private void UpdateVolUi()
    {
        bool muted = Svc.Audio.GetMute();
        VolGlyph.Text = muted || VolSlider.Value < 1 ? "\uE74F" : VolSlider.Value < 40 ? "\uE993" : "\uE767";
        VolText.Text = $"{VolSlider.Value:0}%";
    }

    private void Vol_Changed(object s, RoutedPropertyChangedEventArgs<double> e)
    {
        if (_loading || Svc == null) return;
        Svc.Audio.SetVolume((float)(VolSlider.Value / 100));
        if (Svc.Audio.GetMute() && VolSlider.Value > 0) Svc.Audio.SetMute(false);
        UpdateVolUi();
    }

    private void Mute_Click(object s, RoutedEventArgs e) { Svc.Audio.SetMute(!Svc.Audio.GetMute()); UpdateVolUi(); }

    private void Bright_Changed(object s, RoutedPropertyChangedEventArgs<double> e)
    {
        if (_loading) return;
        BrightText.Text = $"{BrightSlider.Value:0}%";
        _brightDebounce.Stop(); _brightDebounce.Start();
    }

    private void Focus_Click(object s, RoutedEventArgs e)
    {
        if (_loading) return;
        Svc.Settings.FocusMode = FocusToggle.IsChecked == true;
        Svc.SettingsChanged?.Invoke("focus");
    }

    // ---- launcher ----
    private void BuildLauncher()
    {
        Launcher.Children.Clear();
        foreach (var path in Svc.Launcher.Paths.ToList())
        {
            var p = path;
            var content = AppIcon(p) is { } img
                ? (UIElement)new Image { Source = img, Width = 24, Height = 24 }
                : new TextBlock { Style = (Style)FindResource("Glyph"), Text = "\uE71D", FontSize = 15 };

            var btn = new Button { Style = (Style)FindResource("IconButton"), Content = content, Margin = new Thickness(0, 0, 8, 8), ToolTip = Path.GetFileNameWithoutExtension(p) };
            btn.Template = IconTemplate();
            btn.Click += (_, _) =>
            {
                try { Process.Start(new ProcessStartInfo(p) { UseShellExecute = true }); }
                catch { Svc.Notifications.Post("Couldn't open app", Path.GetFileName(p), "\uE783"); }
            };
            var menu = new ContextMenu();
            var remove = new MenuItem { Header = "Remove from SLIDE" };
            remove.Click += (_, _) => Svc.Launcher.Remove(p);
            menu.Items.Add(remove);
            btn.ContextMenu = menu;
            Launcher.Children.Add(btn);
        }

        var add = new Button { Style = (Style)FindResource("IconButton"), Margin = new Thickness(0, 0, 8, 8), ToolTip = "Add an app (or drop a shortcut here)",
                               Content = new TextBlock { Style = (Style)FindResource("Glyph"), Text = "\uE710" } };
        add.Click += AddApp_Click;
        Launcher.Children.Add(add);
    }

    private static ControlTemplate IconTemplate()
    {
        var t = new ControlTemplate(typeof(Button));
        var border = new FrameworkElementFactory(typeof(Border));
        border.SetValue(Border.WidthProperty, 40.0);
        border.SetValue(Border.HeightProperty, 40.0);
        border.SetValue(Border.CornerRadiusProperty, new CornerRadius(12));
        border.SetValue(Border.BackgroundProperty, new SolidColorBrush(Color.FromArgb(0x1A, 255, 255, 255)));
        var cp = new FrameworkElementFactory(typeof(ContentPresenter));
        cp.SetValue(FrameworkElement.HorizontalAlignmentProperty, HorizontalAlignment.Center);
        cp.SetValue(FrameworkElement.VerticalAlignmentProperty, VerticalAlignment.Center);
        border.AppendChild(cp);
        t.VisualTree = border;
        return t;
    }

    private static ImageSource? AppIcon(string path)
    {
        try
        {
            using var icon = System.Drawing.Icon.ExtractAssociatedIcon(path);
            if (icon == null) return null;
            var src = Imaging.CreateBitmapSourceFromHIcon(icon.Handle, Int32Rect.Empty, BitmapSizeOptions.FromEmptyOptions());
            src.Freeze();
            return src;
        }
        catch { return null; }
    }

    private void AddApp_Click(object s, RoutedEventArgs e)
    {
        Svc.SetInteracting?.Invoke(true);
        try
        {
            var dlg = new Microsoft.Win32.OpenFileDialog { Title = "Add an app to SLIDE", Filter = "Apps and shortcuts|*.exe;*.lnk|All files|*.*" };
            if (dlg.ShowDialog() == true) Svc.Launcher.Add(dlg.FileName);
        }
        finally { Svc.SetInteracting?.Invoke(false); }
    }

    private void Launcher_Drop(object s, DragEventArgs e)
    {
        if (e.Data.GetData(DataFormats.FileDrop) is string[] files)
            foreach (var f in files.Where(f => f.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) || f.EndsWith(".lnk", StringComparison.OrdinalIgnoreCase)))
                Svc.Launcher.Add(f);
        e.Handled = true;
    }
}
