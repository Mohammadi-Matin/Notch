using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using SLIDE.Services;

namespace SLIDE.Views.Pages;

public partial class ShelfPage : NotchPage
{
    public const string InternalFormat = "SLIDE.Shelf.Item";
    private Point _dragStart;
    private ShelfItem? _dragItem;

    public ShelfPage() { InitializeComponent(); }

    public override void Init(AppServices s) { base.Init(s); s.Shelf.Changed += Rebuild; Rebuild(); }

    /// <summary>Adds dropped files / text. Returns how many items were added.</summary>
    public int HandleDrop(IDataObject data)
    {
        int n = 0;
        if (data.GetDataPresent(DataFormats.FileDrop) && data.GetData(DataFormats.FileDrop) is string[] files)
        {
            foreach (var f in files) { if (Svc.Shelf.AddFile(f)) n++; }
        }
        else if (data.GetDataPresent(DataFormats.UnicodeText) && data.GetData(DataFormats.UnicodeText) is string text)
        {
            if (Svc.Shelf.AddText(text)) n++;
        }
        return n;
    }

    private void Rebuild()
    {
        var items = Svc.Shelf.Items;
        EmptyBox.Visibility = items.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
        Filled.Visibility = items.Count == 0 ? Visibility.Collapsed : Visibility.Visible;
        CountText.Text = items.Count == 1 ? "1 item" : $"{items.Count} items";

        Items.Children.Clear();
        foreach (var item in items.ToList()) Items.Children.Add(Chip(item));
    }

    private UIElement Chip(ShelfItem item)
    {
        var name = new TextBlock
        {
            Text = item.IsFile ? Path.GetFileName(item.Value.TrimEnd('\\', '/')) : item.Value.Replace("\n", " ").Trim(),
            Foreground = Brushes.White, FontSize = 12, MaxWidth = 120, TextTrimming = TextTrimming.CharacterEllipsis,
            VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(6, 0, 2, 0)
        };
        UIElement icon = item.IsFile && FileIcon(item.Value) is { } img
            ? new Image { Source = img, Width = 20, Height = 20 }
            : new TextBlock { Style = (Style)FindResource("Glyph"), Text = item.IsFile ? "\uE8A5" : "\uE8C8", FontSize = 14, VerticalAlignment = VerticalAlignment.Center };

        var del = new Button
        {
            Style = (Style)FindResource("IconButtonSm"),
            Content = new TextBlock { Style = (Style)FindResource("Glyph"), Text = "\uE711", FontSize = 9 }
        };
        del.Click += (_, _) => Svc.Shelf.Remove(item);

        var panel = new StackPanel { Orientation = Orientation.Horizontal };
        panel.Children.Add(icon); panel.Children.Add(name); panel.Children.Add(del);

        var chip = new Border
        {
            Child = panel, CornerRadius = new CornerRadius(11), Padding = new Thickness(8, 4, 2, 4), Margin = new Thickness(0, 0, 6, 6),
            Background = new SolidColorBrush(Color.FromArgb(0x1A, 255, 255, 255)), Cursor = Cursors.Hand,
            ToolTip = item.IsFile ? item.Value : "Double-click to copy · drag to paste elsewhere"
        };

        chip.PreviewMouseLeftButtonDown += (_, e) => { _dragStart = e.GetPosition(null); _dragItem = item; };
        chip.PreviewMouseMove += (_, e) =>
        {
            if (e.LeftButton != MouseButtonState.Pressed || _dragItem != item) return;
            var p = e.GetPosition(null);
            if (Math.Abs(p.X - _dragStart.X) < SystemParameters.MinimumHorizontalDragDistance &&
                Math.Abs(p.Y - _dragStart.Y) < SystemParameters.MinimumVerticalDragDistance) return;

            var data = new DataObject();
            data.SetData(InternalFormat, "1");
            if (item.IsFile) data.SetData(DataFormats.FileDrop, new[] { item.Value });
            else data.SetText(item.Value);
            _dragItem = null;
            DragDrop.DoDragDrop(chip, data, DragDropEffects.Copy | DragDropEffects.Move);
        };
        chip.MouseLeftButtonUp += (_, e) => _dragItem = null;
        chip.MouseLeftButtonDown += (_, e) =>
        {
            if (e.ClickCount < 2) return;
            try
            {
                if (item.IsFile) Process.Start(new ProcessStartInfo(item.Value) { UseShellExecute = true });
                else Clipboard.SetText(item.Value);
            }
            catch { }
        };
        return chip;
    }

    private static ImageSource? FileIcon(string path)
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

    private void Clear_Click(object s, RoutedEventArgs e) => Svc.Shelf.Clear();
}
