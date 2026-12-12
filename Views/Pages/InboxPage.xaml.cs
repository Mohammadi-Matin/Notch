using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using SLIDE.Services;

namespace SLIDE.Views.Pages;

public partial class InboxPage : NotchPage
{
    public InboxPage() { InitializeComponent(); }

    public override void Init(AppServices s) { base.Init(s); s.Notifications.Changed += Rebuild; Rebuild(); }
    public override void OnShown() { Svc.Notifications.MarkAllRead(); }

    public void ClearAll() => Svc.Notifications.Clear();

    private void Rebuild()
    {
        var items = Svc.Notifications.Items;
        Empty.Visibility = items.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
        List.Children.Clear();
        foreach (var n in items)
        {
            var item = n;
            var icon = new Border
            {
                Width = 30, Height = 30, CornerRadius = new CornerRadius(15), VerticalAlignment = VerticalAlignment.Top,
                Background = new SolidColorBrush(Color.FromArgb(0x1F, 255, 255, 255)),
                Child = new TextBlock { Style = (Style)FindResource("Glyph"), Text = item.Glyph, FontSize = 13,
                                        HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center }
            };
            var text = new StackPanel { Margin = new Thickness(10, 0, 0, 0) };
            text.Children.Add(new TextBlock { Text = item.Title, Foreground = Brushes.White, FontSize = 13, FontWeight = FontWeights.SemiBold });
            text.Children.Add(new TextBlock { Text = item.Message, Foreground = new SolidColorBrush(Color.FromArgb(0xB3, 255, 255, 255)), FontSize = 12, TextWrapping = TextWrapping.Wrap, MaxWidth = 250 });
            text.Children.Add(new TextBlock { Text = item.Time.ToString("t"), Style = (Style)FindResource("RowValue"), FontSize = 10.5, Margin = new Thickness(0, 2, 0, 0) });

            var del = new Button
            {
                Style = (Style)FindResource("IconButtonSm"), HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Top,
                Content = new TextBlock { Style = (Style)FindResource("Glyph"), Text = "\uE711", FontSize = 10 }
            };
            del.Click += (_, _) => Svc.Notifications.Remove(item);

            var row = new Grid { Margin = new Thickness(0, 0, 0, 10) };
            var inner = new StackPanel { Orientation = Orientation.Horizontal };
            inner.Children.Add(icon); inner.Children.Add(text);
            row.Children.Add(inner); row.Children.Add(del);
            List.Children.Add(row);
        }
    }
}
