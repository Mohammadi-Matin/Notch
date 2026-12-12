using System;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Threading;
using SLIDE.Services;

namespace SLIDE.Views.Pages;

public partial class ClipboardPage : NotchPage
{
    public ClipboardPage() { InitializeComponent(); }

    public override void Init(AppServices s) { base.Init(s); s.Clipboard.Changed += Rebuild; Rebuild(); }

    private void Rebuild()
    {
        string q = Search.Text.Trim();
        var items = Svc.Clipboard.Items
            .Where(i => q.Length == 0 || i.Text.Contains(q, StringComparison.OrdinalIgnoreCase)).ToList();

        List.Children.Clear();
        Empty.Visibility = items.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
        Empty.Text = !Svc.Settings.ClipboardHistory ? "Clipboard history is turned off"
                   : q.Length > 0 ? "No matches" : "Copied text will appear here";

        foreach (var item in items)
        {
            var it = item;
            var text = new TextBlock
            {
                Text = it.Text.Replace("\r", " ").Replace("\n", " ").Trim(), Foreground = Brushes.White, FontSize = 12.5,
                TextTrimming = TextTrimming.CharacterEllipsis, VerticalAlignment = VerticalAlignment.Center
            };
            var pin = new Button
            {
                Style = (Style)FindResource("IconButtonSm"),
                Content = new TextBlock { Style = (Style)FindResource("Glyph"), FontSize = 11, Text = it.Pinned ? "\uE840" : "\uE718" },
                ToolTip = it.Pinned ? "Unpin" : "Pin"
            };
            pin.Click += (_, e) => Svc.Clipboard.TogglePin(it);
            var del = new Button
            {
                Style = (Style)FindResource("IconButtonSm"),
                Content = new TextBlock { Style = (Style)FindResource("Glyph"), FontSize = 10, Text = "\uE711" }, ToolTip = "Remove"
            };
            del.Click += (_, e) => Svc.Clipboard.Remove(it);

            var buttons = new StackPanel { Orientation = Orientation.Horizontal };
            buttons.Children.Add(pin); buttons.Children.Add(del);
            var grid = new Grid();
            grid.ColumnDefinitions.Add(new ColumnDefinition());
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            grid.Children.Add(text); Grid.SetColumn(buttons, 1); grid.Children.Add(buttons);

            var row = new Border
            {
                Child = grid, CornerRadius = new CornerRadius(9), Padding = new Thickness(10, 3, 4, 3), Margin = new Thickness(0, 0, 0, 3),
                Background = new SolidColorBrush(Color.FromArgb(it.Pinned ? (byte)0x26 : (byte)0x12, 255, 255, 255)),
                Cursor = Cursors.Hand, ToolTip = it.Text.Length > 300 ? it.Text[..300] + "…" : it.Text
            };
            row.MouseLeftButtonUp += (_, e) =>
            {
                if (e.OriginalSource is DependencyObject d && IsInsideButton(d)) return;
                Svc.Clipboard.CopyBack(it); ShowToast();
            };
            List.Children.Add(row);
        }
    }

    private static bool IsInsideButton(DependencyObject d)
    {
        while (d != null) { if (d is Button) return true; d = VisualTreeHelper.GetParent(d); }
        return false;
    }

    private void ShowToast()
    {
        var a = new DoubleAnimationUsingKeyFrames();
        a.KeyFrames.Add(new LinearDoubleKeyFrame(1, TimeSpan.FromMilliseconds(120)));
        a.KeyFrames.Add(new LinearDoubleKeyFrame(1, TimeSpan.FromMilliseconds(900)));
        a.KeyFrames.Add(new LinearDoubleKeyFrame(0, TimeSpan.FromMilliseconds(1200)));
        Toast.BeginAnimation(OpacityProperty, a);
    }

    private void Search_Changed(object s, TextChangedEventArgs e) { if (Svc != null) Rebuild(); }
    private void Clear_Click(object s, RoutedEventArgs e) => Svc.Clipboard.Clear();

    private void Search_Click(object s, MouseButtonEventArgs e)
    {
        Svc.RequestKeyboard?.Invoke();
        Dispatcher.BeginInvoke(new Action(() => Keyboard.Focus(Search)), DispatcherPriority.Input);
    }

    public override void OnShown() { Rebuild(); }
}
