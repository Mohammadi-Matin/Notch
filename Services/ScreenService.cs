using System;
using System.Runtime.InteropServices;
using System.Text;
using static SLIDE.Interop.NativeMethods;

namespace SLIDE.Services;

/// <summary>Physical-pixel geometry of a monitor.</summary>
public readonly record struct MonitorGeometry(IntPtr Handle, RECT Bounds, RECT Work);

public static class ScreenService
{
    public static MonitorGeometry GetPrimary()
    {
        IntPtr h = MonitorFromPoint(new POINT { X = 0, Y = 0 }, MONITOR_DEFAULTTOPRIMARY);
        return Describe(h);
    }

    public static MonitorGeometry Describe(IntPtr monitor)
    {
        var mi = new MONITORINFO { cbSize = Marshal.SizeOf<MONITORINFO>() };
        GetMonitorInfo(monitor, ref mi);
        return new MonitorGeometry(monitor, mi.rcMonitor, mi.rcWork);
    }

    /// <summary>
    /// True when a caption-less window covers the whole monitor (games, video, presentations).
    /// Ordinary maximised windows keep their caption and are NOT treated as fullscreen.
    /// </summary>
    public static bool IsFullscreenAppActive(IntPtr ownWindow, MonitorGeometry monitor)
    {
        IntPtr fg = GetForegroundWindow();
        if (fg == IntPtr.Zero || fg == ownWindow || !IsWindowVisible(fg)) return false;

        var cls = new StringBuilder(64);
        GetClassName(fg, cls, cls.Capacity);
        string c = cls.ToString();
        if (c is "Progman" or "WorkerW" or "Shell_TrayWnd" or "Shell_SecondaryTrayWnd") return false;

        if ((GetWindowLong(fg, GWL_STYLE) & WS_CAPTION) == WS_CAPTION) return false;
        if (MonitorFromWindow(fg, MONITOR_DEFAULTTONEAREST) != monitor.Handle) return false;
        if (!GetWindowRect(fg, out RECT r)) return false;

        RECT b = monitor.Bounds;
        return r.Left <= b.Left && r.Top <= b.Top && r.Right >= b.Right && r.Bottom >= b.Bottom;
    }
}
