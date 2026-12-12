using System;
using Microsoft.Win32;

namespace SLIDE.Services;

/// <summary>"Start with Windows" via the per-user Run key (no admin rights needed).</summary>
public static class StartupService
{
    private const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
    private const string ValueName = "SLIDE";

    public static bool IsEnabled()
    {
        try { using var k = Registry.CurrentUser.OpenSubKey(RunKey); return k?.GetValue(ValueName) is string; }
        catch { return false; }
    }

    public static void Set(bool enabled)
    {
        try
        {
            using var k = Registry.CurrentUser.OpenSubKey(RunKey, writable: true) ?? Registry.CurrentUser.CreateSubKey(RunKey);
            if (enabled && Environment.ProcessPath is { } exe) k.SetValue(ValueName, $"\"{exe}\"");
            else k.DeleteValue(ValueName, throwOnMissingValue: false);
        }
        catch { /* policy-restricted machines: ignore */ }
    }
}
