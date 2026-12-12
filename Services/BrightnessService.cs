using System;
using System.Management;
using System.Threading.Tasks;

namespace SLIDE.Services;

/// <summary>Built-in display brightness via WMI (laptops / internal panels only).</summary>
public static class BrightnessService
{
    public static Task<int?> GetAsync() => Task.Run<int?>(() =>
    {
        try
        {
            using var searcher = new ManagementObjectSearcher("root\\WMI", "SELECT CurrentBrightness FROM WmiMonitorBrightness");
            foreach (ManagementObject o in searcher.Get()) return Convert.ToInt32(o["CurrentBrightness"]);
        }
        catch { }
        return null;
    });

    public static Task SetAsync(int percent) => Task.Run(() =>
    {
        try
        {
            using var searcher = new ManagementObjectSearcher("root\\WMI", "SELECT * FROM WmiMonitorBrightnessMethods");
            foreach (ManagementObject o in searcher.Get())
            {
                o.InvokeMethod("WmiSetBrightness", new object[] { (uint)1, (byte)Math.Clamp(percent, 0, 100) });
                return;
            }
        }
        catch { }
    });
}
