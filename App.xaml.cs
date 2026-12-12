using System.Threading;
using System;
using System.Windows;
using SLIDE.Services;
using SLIDE.Views;

namespace SLIDE;

public partial class App : Application
{
    private Mutex? _singleInstance;

    protected override void OnStartup(StartupEventArgs e)
    {
        _singleInstance = new Mutex(true, "SLIDE.SingleInstance.6f1d6b3e", out bool created);
        if (!created) { Shutdown(); return; }

        base.OnStartup(e);
        var store = new SettingsService();
        var window = new NotchWindow(store.Load(), store);
        MainWindow = window;
        window.Show();
    }

    protected override void OnExit(ExitEventArgs e)
    {
        try { _singleInstance?.ReleaseMutex(); } catch { /* not owned */ }
        _singleInstance?.Dispose();
        base.OnExit(e);
    }
}
