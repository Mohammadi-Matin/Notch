using System;
using System.Windows;
using System.Windows.Media;
using System.Windows.Threading;
using SLIDE.Services;

namespace SLIDE.Views.Pages;

public partial class MediaPage : NotchPage
{
    private readonly DispatcherTimer _timer = new() { Interval = TimeSpan.FromMilliseconds(500) };
    private bool _visible;

    public MediaPage() { InitializeComponent(); _timer.Tick += (_, _) => UpdateProgress(); }

    public override void Init(AppServices s) { base.Init(s); s.Media.Changed += () => { if (_visible) Render(); }; }
    public override void OnShown() { _visible = true; Render(); _timer.Start(); }
    public override void OnHidden() { _visible = false; _timer.Stop(); }

    private void Render()
    {
        var m = Svc.Media;
        Player.Visibility = m.HasSession ? Visibility.Visible : Visibility.Collapsed;
        Idle.Visibility = m.HasSession ? Visibility.Collapsed : Visibility.Visible;
        if (!m.HasSession) return;

        TitleText.Text = string.IsNullOrEmpty(m.Title) ? "Unknown title" : m.Title;
        ArtistText.Text = m.Artist;
        SourceText.Text = m.Source;
        PlayGlyph.Text = m.IsPlaying ? "\uE769" : "\uE768";
        CoverImage.Background = m.Cover == null ? null : new ImageBrush(m.Cover) { Stretch = Stretch.UniformToFill };
        UpdateProgress();
    }

    private void UpdateProgress()
    {
        var m = Svc.Media;
        if (!m.HasSession) return;
        double frac = m.Duration > TimeSpan.Zero ? m.Position.TotalSeconds / m.Duration.TotalSeconds : 0;
        ProgressScale.ScaleX = Math.Clamp(frac, 0, 1);
        PositionText.Text = m.Duration > TimeSpan.Zero ? TimeService.Format(m.Position) : "";
        DurationText.Text = m.Duration > TimeSpan.Zero ? TimeService.Format(m.Duration) : "";
    }

    private void Prev_Click(object s, RoutedEventArgs e) => Svc.Media.Previous();
    private void Next_Click(object s, RoutedEventArgs e) => Svc.Media.Next();
    private void Play_Click(object s, RoutedEventArgs e) => Svc.Media.PlayPause();
}
