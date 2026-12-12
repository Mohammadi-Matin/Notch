using System;
using System.Globalization;
using System.Linq;
using System.Windows;
using System.Windows.Media;
using SLIDE.Services;

namespace SLIDE.Views.Pages;

public partial class SystemPage : NotchPage
{
    public SystemPage() { InitializeComponent(); }

    public override void OnShown() { Svc.Monitor.Updated += OnUpdated; Svc.Monitor.Start(); }
    public override void OnHidden() { Svc.Monitor.Updated -= OnUpdated; Svc.Monitor.Stop(); }

    private void OnUpdated(SystemSnapshot s) => Dispatcher.BeginInvoke(new Action(() => Apply(s)));

    private void Apply(SystemSnapshot s)
    {
        var inv = CultureInfo.InvariantCulture;
        CpuMeter.Set($"{s.Cpu:0}%", s.Cpu / 100);
        RamMeter.Set($"{s.RamUsedGb.ToString("0.0", inv)} / {s.RamTotalGb.ToString("0.0", inv)} GB", s.Ram / 100);

        if (s.Gpu is double g) GpuMeter.Set($"{g:0}%", g / 100);
        else GpuMeter.Set("not available", 0);

        if (s.Battery is int b) BatMeter.Set($"{b}%{(s.Charging ? "  ⚡" : "")}", b / 100.0);
        else BatMeter.Set("no battery", 0);

        DownText.Text = Rate(s.NetDown);
        UpText.Text = Rate(s.NetUp);

        var pts = new PointCollection();
        var h = s.CpuHistory;
        for (int i = 0; i < h.Length; i++)
            pts.Add(new Point(h.Length == 1 ? 0 : i * 100.0 / (h.Length - 1), 30 - Math.Clamp(h[i], 0, 100) * 0.3));
        CpuLine.Points = pts;
    }

    private static string Rate(double bytesPerSec)
    {
        var inv = CultureInfo.InvariantCulture;
        if (bytesPerSec >= 1048576) return (bytesPerSec / 1048576).ToString("0.0", inv) + " MB/s";
        if (bytesPerSec >= 1024) return (bytesPerSec / 1024).ToString("0", inv) + " KB/s";
        return bytesPerSec.ToString("0", inv) + " B/s";
    }
}
