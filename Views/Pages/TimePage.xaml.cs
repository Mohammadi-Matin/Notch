using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Threading;
using SLIDE.Services;

namespace SLIDE.Views.Pages;

public partial class TimePage : NotchPage
{
    private readonly DispatcherTimer _ui = new() { Interval = TimeSpan.FromMilliseconds(50) };
    private bool _visible;

    public TimePage() { InitializeComponent(); _ui.Tick += (_, _) => RefreshLive(); }

    public override void Init(AppServices s)
    {
        base.Init(s);
        s.Time.Changed += () => { if (_visible) RefreshAll(); };
    }

    public override void OnShown() { _visible = true; RefreshAll(); _ui.Start(); }
    public override void OnHidden() { _visible = false; _ui.Stop(); }

    private void Tab_Click(object s, RoutedEventArgs e)
    {
        SwView.Visibility = TabSw.IsChecked == true ? Visibility.Visible : Visibility.Collapsed;
        TimerView.Visibility = TabTimer.IsChecked == true ? Visibility.Visible : Visibility.Collapsed;
        RemindView.Visibility = TabRemind.IsChecked == true ? Visibility.Visible : Visibility.Collapsed;
    }

    // ---- display ----
    private static string Precise(TimeSpan t) =>
        t.TotalHours >= 1 ? $"{(int)t.TotalHours}:{t.Minutes:00}:{t.Seconds:00}" : $"{t.Minutes:00}:{t.Seconds:00}.{t.Milliseconds / 10:00}";

    private void RefreshLive()
    {
        var t = Svc.Time;
        SwText.Text = Precise(t.StopwatchElapsed);
        var rem = t.TimerRemaining;
        TimerText.Text = TimeService.Format(t.TimerRunning ? rem + TimeSpan.FromMilliseconds(999) : rem);
        TimerScale.ScaleX = t.TimerTotal.TotalSeconds <= 0 ? 0 : Math.Clamp(rem.TotalSeconds / t.TimerTotal.TotalSeconds, 0, 1);
    }

    private void RefreshAll()
    {
        var t = Svc.Time;
        SwStart.Content = t.StopwatchRunning ? "Pause" : (t.StopwatchElapsed > TimeSpan.Zero ? "Resume" : "Start");
        SwLap.IsEnabled = t.StopwatchRunning;
        TimerStart.Content = t.TimerRunning ? "Pause" : "Start";

        LapList.Children.Clear();
        for (int i = 0; i < t.Laps.Count; i++)
        {
            var row = new DockPanel { Margin = new Thickness(0, 0, 0, 3) };
            var time = new TextBlock { Text = Precise(t.Laps[i]), Style = (Style)FindResource("RowLabel") };
            DockPanel.SetDock(time, Dock.Right);
            row.Children.Add(time);
            row.Children.Add(new TextBlock { Text = $"Lap {t.Laps.Count - i}", Style = (Style)FindResource("RowValue") });
            LapList.Children.Add(row);
        }

        ReminderList.Children.Clear();
        foreach (var r in t.Reminders)
        {
            var rem = r;
            var row = new Grid { Margin = new Thickness(0, 0, 0, 4) };
            var info = new StackPanel();
            info.Children.Add(new TextBlock { Text = rem.Text, Style = (Style)FindResource("RowLabel"), TextTrimming = TextTrimming.CharacterEllipsis, MaxWidth = 250 });
            info.Children.Add(new TextBlock { Text = "at " + rem.Due.ToString("t"), Style = (Style)FindResource("RowValue") });
            var del = new Button { Style = (Style)FindResource("IconButtonSm"), HorizontalAlignment = HorizontalAlignment.Right,
                                   Content = new TextBlock { Style = (Style)FindResource("Glyph"), Text = "\uE711", FontSize = 11 } };
            del.Click += (_, _) => Svc.Time.RemoveReminder(rem);
            row.Children.Add(info); row.Children.Add(del);
            ReminderList.Children.Add(row);
        }
        RefreshLive();
    }

    // ---- actions ----
    private void SwStart_Click(object s, RoutedEventArgs e) => Svc.Time.StopwatchToggle();
    private void SwLap_Click(object s, RoutedEventArgs e) => Svc.Time.StopwatchLap();
    private void SwReset_Click(object s, RoutedEventArgs e) => Svc.Time.StopwatchReset();
    private void TimerStart_Click(object s, RoutedEventArgs e) => Svc.Time.TimerToggle();
    private void TimerReset_Click(object s, RoutedEventArgs e) => Svc.Time.TimerReset();
    private void Preset_Click(object s, RoutedEventArgs e) => Svc.Time.SetTimer(TimeSpan.FromMinutes(int.Parse((string)((Button)s).Tag)));
    private void Adjust_Click(object s, RoutedEventArgs e) => Svc.Time.AdjustTimer(TimeSpan.FromMinutes(int.Parse((string)((Button)s).Tag)));

    private void Remind_Click(object s, RoutedEventArgs e)
    {
        Svc.Time.AddReminder(TimeSpan.FromMinutes(int.Parse((string)((Button)s).Tag)), RemindText.Text);
        RemindText.Clear();
    }

    private void Text_Click(object s, MouseButtonEventArgs e)
    {
        Svc.RequestKeyboard?.Invoke();
        Dispatcher.BeginInvoke(new Action(() => Keyboard.Focus(RemindText)), DispatcherPriority.Input);
    }
}
