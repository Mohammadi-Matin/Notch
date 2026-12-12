using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using SLIDE.Views.Pages;

namespace SLIDE.Views;

/// <summary>Page navigation: swipe/scroll between main pages, overlay pages (settings, inbox), dots, header.</summary>
public partial class NotchWindow
{
    private const int ShelfIndex = 7;
    private static readonly string[] Titles =
        { "SLIDE", "Media", "System", "Time", "Calculator", "Notes", "Clipboard", "Shelf", "Quick" };

    private readonly List<NotchPage> _main = new();
    private readonly List<NotchPage> _all = new();
    private int _index;
    private NotchPage? _overlay;
    private bool _pageVisible;
    private DateTime _lastWheel = DateTime.MinValue;

    private NotchPage Current => _overlay ?? _main[_index];

    private void InitPages()
    {
        _main.AddRange(new NotchPage[] { PageHome, PageMedia, PageSystem, PageTime, PageCalc, PageNotes, PageClipboard, PageShelf, PageQuick });
        _all.AddRange(_main);
        _all.Add(PageSettings);
        _all.Add(PageInbox);

        foreach (var p in _all) { p.Init(_svc); SetPageState(p, false); }
        SetPageState(PageHome, true);
        BuildDots();
        UpdateHeader();
        UpdateDots();
    }

    private static void SetPageState(FrameworkElement p, bool visible)
    {
        var t = (TranslateTransform)p.RenderTransform;
        p.BeginAnimation(OpacityProperty, null);
        t.BeginAnimation(TranslateTransform.XProperty, null);
        t.X = 0;
        p.Opacity = visible ? 1 : 0;
        p.Visibility = visible ? Visibility.Visible : Visibility.Collapsed;
        p.IsHitTestVisible = visible;
    }

    private static void Transition(FrameworkElement page, bool show, double offset)
    {
        var t = (TranslateTransform)page.RenderTransform;
        var ease = new CubicEase { EasingMode = EasingMode.EaseOut };
        page.IsHitTestVisible = show;

        if (show)
        {
            var dur = TimeSpan.FromMilliseconds(240);
            page.Visibility = Visibility.Visible;
            page.BeginAnimation(OpacityProperty, new DoubleAnimation(0, 1, dur) { EasingFunction = ease, BeginTime = TimeSpan.FromMilliseconds(60) });
            t.BeginAnimation(TranslateTransform.XProperty, new DoubleAnimation(offset, 0, dur) { EasingFunction = ease, BeginTime = TimeSpan.FromMilliseconds(60) });
        }
        else
        {
            var dur = TimeSpan.FromMilliseconds(150);
            var fade = new DoubleAnimation(0, dur) { EasingFunction = ease };
            fade.Completed += (_, _) => { if (!page.IsHitTestVisible) page.Visibility = Visibility.Collapsed; };
            page.BeginAnimation(OpacityProperty, fade);
            t.BeginAnimation(TranslateTransform.XProperty, new DoubleAnimation(offset, dur) { EasingFunction = ease });
        }
    }

    private void Swap(NotchPage from, NotchPage to, int dir)
    {
        Transition(from, false, -dir * 14);
        Transition(to, true, dir * 14);
        if (_pageVisible) { from.OnHidden(); to.OnShown(); }
    }

    private void GoTo(int i)
    {
        if (_overlay != null || i == _index || i < 0 || i >= _main.Count) return;
        var from = _main[_index]; var to = _main[i];
        int dir = i > _index ? 1 : -1;
        _index = i;
        Swap(from, to, dir);
        UpdateHeader(); UpdateDots();
    }

    private void OpenOverlay(NotchPage page)
    {
        if (_overlay == page) { CloseOverlay(); return; }
        var from = Current;
        _overlay = page;
        Swap(from, page, 1);
        UpdateHeader();
    }

    private void CloseOverlay()
    {
        if (_overlay == null) return;
        var from = _overlay;
        _overlay = null;
        Swap(from, _main[_index], -1);
        UpdateHeader();
    }

    /// <summary>Start/stop page timers and subscriptions depending on whether the notch is open.</summary>
    private void SetPageVisible(bool visible)
    {
        if (_pageVisible == visible) return;
        _pageVisible = visible;
        if (visible) Current.OnShown(); else Current.OnHidden();
    }

    private void ResetPages()
    {
        foreach (var p in _all) SetPageState(p, false);
        _overlay = null; _index = 0;
        SetPageState(PageHome, true);
        UpdateHeader(); UpdateDots();
    }

    // ---- header + dots ----------------------------------------------------------------

    private void UpdateHeader()
    {
        bool ov = _overlay != null;
        BackButton.Visibility = ov ? Visibility.Visible : Visibility.Collapsed;
        TitleDot.Visibility = ov ? Visibility.Collapsed : Visibility.Visible;
        TitleText.Text = ov ? (_overlay == PageSettings ? "Settings" : "Notifications") : Titles[_index];
        ClearButton.Visibility = _overlay == PageInbox ? Visibility.Visible : Visibility.Collapsed;
        InboxButton.Visibility = SettingsButton.Visibility = ov ? Visibility.Collapsed : Visibility.Visible;
        Dots.Visibility = ov || _settings.FocusMode ? Visibility.Collapsed : Visibility.Visible;
    }

    private void BuildDots()
    {
        Dots.Children.Clear();
        for (int i = 0; i < _main.Count; i++)
        {
            var dot = new Border { Width = 5, Height = 5, CornerRadius = new CornerRadius(2.5), VerticalAlignment = VerticalAlignment.Center };
            var hit = new Border
            {
                Background = Brushes.Transparent, Padding = new Thickness(3, 6, 3, 6), Child = dot, Tag = i,
                Cursor = Cursors.Hand, ToolTip = Titles[i]
            };
            hit.MouseLeftButtonUp += (s, e) => { GoTo((int)((FrameworkElement)s).Tag); e.Handled = true; };
            Dots.Children.Add(hit);
        }
    }

    private void UpdateDots()
    {
        for (int i = 0; i < Dots.Children.Count; i++)
        {
            var dot = (Border)((Border)Dots.Children[i]).Child;
            bool active = i == _index;
            dot.Background = active ? Brushes.White : new SolidColorBrush(Color.FromArgb(0x55, 255, 255, 255));
            dot.BeginAnimation(WidthProperty, new DoubleAnimation(active ? 14 : 5, TimeSpan.FromMilliseconds(180))
            { EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut } });
        }
    }

    // ---- input -------------------------------------------------------------------------

    private void Pill_PreviewMouseWheel(object sender, MouseWheelEventArgs e)
    {
        if (_overlay != null || _settings.FocusMode || InScrollable(e.OriginalSource as DependencyObject)) return;
        e.Handled = true;
        if ((DateTime.Now - _lastWheel).TotalMilliseconds < 260) return;
        _lastWheel = DateTime.Now;
        GoTo(Math.Clamp(_index + (e.Delta < 0 ? 1 : -1), 0, _main.Count - 1));
    }

    private bool InScrollable(DependencyObject? d)
    {
        while (d != null && !ReferenceEquals(d, Pill))
        {
            if (d is ScrollViewer or TextBoxBase) return true;
            d = d is Visual ? VisualTreeHelper.GetParent(d) : LogicalTreeHelper.GetParent(d);
        }
        return false;
    }

    private void BackButton_Click(object sender, RoutedEventArgs e) => CloseOverlay();
    private void InboxButton_Click(object sender, RoutedEventArgs e) => OpenOverlay(PageInbox);
    private void SettingsButton_Click(object sender, RoutedEventArgs e) => OpenOverlay(PageSettings);
    private void ClearButton_Click(object sender, RoutedEventArgs e) => PageInbox.ClearAll();
}
