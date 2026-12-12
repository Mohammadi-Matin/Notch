using System;
using System.IO;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Microsoft.Win32;

namespace SLIDE.Services;

/// <summary>Resolves and applies the accent colour (fixed colour, Windows accent, or wallpaper).</summary>
public static class ThemeService
{
    public static Color Resolve(string setting)
    {
        if (setting.Equals("windows", StringComparison.OrdinalIgnoreCase)) return WindowsAccent();
        if (setting.Equals("wallpaper", StringComparison.OrdinalIgnoreCase)) return WallpaperAccent();
        try { return (Color)ColorConverter.ConvertFromString(setting); }
        catch { return Color.FromRgb(0x0A, 0x84, 0xFF); }
    }

    public static void Apply(string setting)
    {
        Color c = Lift(Resolve(setting));
        var brush = new SolidColorBrush(c); brush.Freeze();
        double luma = (0.299 * c.R + 0.587 * c.G + 0.114 * c.B) / 255;
        var res = Application.Current.Resources;
        res["AccentBrush"] = brush;
        res["AccentFgBrush"] = luma > 0.6 ? Brushes.Black : Brushes.White;
    }

    private static Color WindowsAccent()
    {
        try
        {
            using var k = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\DWM");
            if (k?.GetValue("AccentColor") is int abgr)
            {
                uint v = (uint)abgr;
                return Color.FromRgb((byte)(v & 0xFF), (byte)((v >> 8) & 0xFF), (byte)((v >> 16) & 0xFF));
            }
            if (k?.GetValue("ColorizationColor") is int argb)
            {
                uint v = (uint)argb;
                return Color.FromRgb((byte)((v >> 16) & 0xFF), (byte)((v >> 8) & 0xFF), (byte)(v & 0xFF));
            }
        }
        catch { }
        return Color.FromRgb(0x0A, 0x84, 0xFF);
    }

    /// <summary>Vibrancy-weighted average colour of the current wallpaper.</summary>
    private static Color WallpaperAccent()
    {
        try
        {
            using var k = Registry.CurrentUser.OpenSubKey(@"Control Panel\Desktop");
            string? path = k?.GetValue("WallPaper") as string;
            if (string.IsNullOrEmpty(path) || !File.Exists(path)) return WindowsAccent();

            var bmp = new BitmapImage();
            bmp.BeginInit();
            bmp.CacheOption = BitmapCacheOption.OnLoad;
            bmp.DecodePixelWidth = 48;
            bmp.UriSource = new Uri(path);
            bmp.EndInit();

            var conv = new FormatConvertedBitmap(bmp, PixelFormats.Bgra32, null, 0);
            int w = conv.PixelWidth, h = conv.PixelHeight, stride = w * 4;
            var px = new byte[stride * h];
            conv.CopyPixels(px, stride, 0);

            double r = 0, g = 0, b = 0, wsum = 0, rAll = 0, gAll = 0, bAll = 0;
            for (int i = 0; i < px.Length; i += 4)
            {
                double B = px[i], G = px[i + 1], R = px[i + 2];
                double max = Math.Max(R, Math.Max(G, B)), min = Math.Min(R, Math.Min(G, B));
                double v = max / 255, s = max == 0 ? 0 : (max - min) / max;
                double wt = s * v * v + 0.001;
                r += R * wt; g += G * wt; b += B * wt; wsum += wt;
                rAll += R; gAll += G; bAll += B;
            }
            if (wsum <= 0) { int n = px.Length / 4; return Color.FromRgb((byte)(rAll / n), (byte)(gAll / n), (byte)(bAll / n)); }
            return Color.FromRgb((byte)(r / wsum), (byte)(g / wsum), (byte)(b / wsum));
        }
        catch { return WindowsAccent(); }
    }

    /// <summary>Keeps accents readable on the dark surface.</summary>
    private static Color Lift(Color c)
    {
        double luma = (0.299 * c.R + 0.587 * c.G + 0.114 * c.B) / 255;
        if (luma >= 0.4) return c;
        double t = Math.Min(0.6, (0.4 - luma) * 1.6);
        byte L(byte x) => (byte)(x + (255 - x) * t);
        return Color.FromRgb(L(c.R), L(c.G), L(c.B));
    }
}
