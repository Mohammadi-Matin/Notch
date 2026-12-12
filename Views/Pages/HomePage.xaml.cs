using System;
using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using SLIDE.Services;

namespace SLIDE.Views.Pages;

public partial class HomePage : NotchPage
{
    private readonly DispatcherTimer _timer = new() { Interval = TimeSpan.FromSeconds(1) };
    private DateTime _lastDay = DateTime.MinValue;
    private int _monthOffset;

    public HomePage() { InitializeComponent(); _timer.Tick += (_, _) => UpdateClock(); }

    public override void Init(AppServices s) { base.Init(s); Refresh(); }
    public override void OnShown() { UpdateClock(); _timer.Start(); }
    public override void OnHidden() { _timer.Stop(); ShowCalendar(false); }

    /// <summary>Re-reads settings (clock format, week strip, focus mode).</summary>
    public void Refresh()
    {
        _lastDay = DateTime.MinValue;
        WeekStrip.Visibility = Svc.Settings.ShowWeekStrip && !Svc.Settings.FocusMode ? Visibility.Visible : Visibility.Collapsed;
        UpdateClock();
    }

    private void UpdateClock()
    {
        var s = Svc.Settings; var cul = CultureInfo.CurrentCulture; var now = DateTime.Now;
        if (s.Use24Hour) { TimeRun.Text = now.ToString("HH:mm", cul); AmPmRun.Text = ""; }
        else
        {
            TimeRun.Text = now.ToString("h:mm", cul);
            AmPmRun.Text = " " + (now.Hour < 12 ? cul.DateTimeFormat.AMDesignator : cul.DateTimeFormat.PMDesignator);
        }
        SecRun.Text = s.ShowSeconds ? now.ToString(":ss", cul) : "";
        DayText.Text = now.ToString("dddd", cul);
        DateText.Text = now.ToString("d MMMM yyyy", cul);
        if (now.Date != _lastDay) { _lastDay = now.Date; BuildWeekStrip(); }
    }

    private static Brush Dim(byte a) { var b = new SolidColorBrush(Color.FromArgb(a, 255, 255, 255)); b.Freeze(); return b; }

    private Border DayCell(DateTime d, bool inMonth, double size)
    {
        bool today = d.Date == DateTime.Today;
        var num = new TextBlock
        {
            Text = d.Day.ToString(CultureInfo.CurrentCulture), FontSize = 12.5,
            FontWeight = today ? FontWeights.SemiBold : FontWeights.Normal,
            Foreground = today ? null : Dim(inMonth ? (byte)0xD0 : (byte)0x40),
            HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center
        };
        var cell = new Border
        {
            Width = size, Height = size, CornerRadius = new CornerRadius(size / 2), Child = num,
            Background = Brushes.Transparent, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center
        };
        if (today)
        {
            cell.SetResourceReference(Border.BackgroundProperty, "AccentBrush");
            num.SetResourceReference(TextBlock.ForegroundProperty, "AccentFgBrush");
        }
        return cell;
    }

    private void BuildWeekStrip()
    {
        WeekStrip.Children.Clear();
        var cul = CultureInfo.CurrentCulture; var today = DateTime.Today;
        int first = (int)cul.DateTimeFormat.FirstDayOfWeek;
        var start = today.AddDays(-(((int)today.DayOfWeek - first + 7) % 7));
        for (int i = 0; i < 7; i++)
        {
            var d = start.AddDays(i);
            var col = new StackPanel { HorizontalAlignment = HorizontalAlignment.Center };
            col.Children.Add(new TextBlock
            {
                Text = cul.DateTimeFormat.GetAbbreviatedDayName(d.DayOfWeek), FontSize = 10, Foreground = Dim(0x80),
                HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 0, 0, 3)
            });
            col.Children.Add(DayCell(d, true, 28));
            WeekStrip.Children.Add(col);
        }
    }

    // ---- calendar ----
    private void Clock_Click(object s, MouseButtonEventArgs e) { ShowCalendar(true); e.Handled = true; }
    private void CloseCalendar_Click(object s, RoutedEventArgs e) => ShowCalendar(false);
    private void PrevMonth_Click(object s, RoutedEventArgs e) { _monthOffset--; BuildCalendar(); }
    private void NextMonth_Click(object s, RoutedEventArgs e) { _monthOffset++; BuildCalendar(); }
    private void Today_Click(object s, RoutedEventArgs e) { _monthOffset = 0; BuildCalendar(); }

    private void ShowCalendar(bool show)
    {
        if (show) { _monthOffset = 0; BuildCalendar(); }
        CalendarView.Visibility = show ? Visibility.Visible : Visibility.Collapsed;
        ClockView.Visibility = show ? Visibility.Collapsed : Visibility.Visible;
    }

    private void BuildCalendar()
    {
        var cul = CultureInfo.CurrentCulture;
        var firstOfMonth = new DateTime(DateTime.Today.Year, DateTime.Today.Month, 1).AddMonths(_monthOffset);
        MonthText.Text = firstOfMonth.ToString("MMMM yyyy", cul);

        int fdow = (int)cul.DateTimeFormat.FirstDayOfWeek;
        WeekdayRow.Children.Clear();
        for (int i = 0; i < 7; i++)
            WeekdayRow.Children.Add(new TextBlock
            {
                Text = cul.DateTimeFormat.GetShortestDayName((DayOfWeek)((fdow + i) % 7)), FontSize = 10, Foreground = Dim(0x80),
                HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 0, 0, 2)
            });

        DayGrid.Children.Clear();
        var start = firstOfMonth.AddDays(-(((int)firstOfMonth.DayOfWeek - fdow + 7) % 7));
        for (int i = 0; i < 42; i++)
        {
            var d = start.AddDays(i);
            DayGrid.Children.Add(DayCell(d, d.Month == firstOfMonth.Month, 25));
        }
    }
}
