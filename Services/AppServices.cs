using System;
using SLIDE.Models;

namespace SLIDE.Services;

/// <summary>Composition root: every long-lived service, handed to the pages.</summary>
public sealed class AppServices
{
    public AppSettings Settings { get; }
    public SettingsService Store { get; }
    public NotificationManager Notifications { get; } = new();
    public TimeService Time { get; }
    public MediaService Media { get; } = new();
    public AudioService Audio { get; } = new();
    public SystemMonitor Monitor { get; } = new();
    public ClipboardService Clipboard { get; } = new();
    public NotesStore Notes { get; } = new();
    public ShelfStore Shelf { get; } = new();
    public LauncherStore Launcher { get; } = new();

    // callbacks installed by the main window
    public Action? RequestKeyboard { get; set; }
    public Action<bool>? SetInteracting { get; set; }
    /// <summary>Keys: layout, edge, live, accent, clock, hotkey, clipboard, focus, save.</summary>
    public Action<string>? SettingsChanged { get; set; }

    public AppServices(AppSettings settings, SettingsService store)
    {
        Settings = settings;
        Store = store;
        Time = new TimeService(Notifications, () => Settings.FocusMode);
        Clipboard.Enabled = settings.ClipboardHistory;
    }
}
