using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Net.NetworkInformation;
using System.Threading;
using static SLIDE.Interop.NativeMethods;

namespace SLIDE.Services;

public sealed class SystemSnapshot
{
    public double Cpu;                 // 0..100
    public double Ram, RamUsedGb, RamTotalGb;
    public double? Gpu;                // null when unavailable
    public int? Battery;               // null when no battery
    public bool Charging;
    public double NetDown, NetUp;      // bytes / second
    public double[] CpuHistory = Array.Empty<double>();
}

/// <summary>Samples CPU/RAM/GPU/battery/network once per second, only while started.</summary>
public sealed class SystemMonitor : IDisposable
{
    private const int HistoryLength = 40;
    private Timer? _timer;
    private int _busy;
    private ulong _lastIdle, _lastTotal;
    private readonly Queue<double> _history = new();

    private long _lastRx, _lastTx;
    private DateTime _lastNet;
    private NetworkInterface[] _nics = Array.Empty<NetworkInterface>();
    private DateTime _nicRefresh = DateTime.MinValue;

    private List<PerformanceCounter>? _gpuCounters;
    private DateTime _gpuRefresh = DateTime.MinValue;
    private bool _gpuFailed;
    private double _lastGpu;

    public event Action<SystemSnapshot>? Updated;

    public void Start()
    {
        if (_timer != null) return;
        _lastTotal = 0; _lastNet = DateTime.MinValue;
        _timer = new Timer(_ => Sample(), null, 0, 1000);
    }

    public void Stop() { _timer?.Dispose(); _timer = null; }

    private void Sample()
    {
        if (Interlocked.Exchange(ref _busy, 1) == 1) return;
        try
        {
            var s = new SystemSnapshot { Cpu = SampleCpu() };
            _history.Enqueue(s.Cpu);
            while (_history.Count > HistoryLength) _history.Dequeue();
            s.CpuHistory = _history.ToArray();

            var mem = new MEMORYSTATUSEX { dwLength = (uint)System.Runtime.InteropServices.Marshal.SizeOf<MEMORYSTATUSEX>() };
            if (GlobalMemoryStatusEx(ref mem))
            {
                s.Ram = mem.dwMemoryLoad;
                s.RamTotalGb = mem.ullTotalPhys / 1073741824.0;
                s.RamUsedGb = (mem.ullTotalPhys - mem.ullAvailPhys) / 1073741824.0;
            }

            if (GetSystemPowerStatus(out var p) && p.BatteryFlag != 128 && p.BatteryLifePercent <= 100)
            {
                s.Battery = p.BatteryLifePercent;
                s.Charging = p.ACLineStatus == 1;
            }

            SampleNet(s);
            s.Gpu = SampleGpu();
            Updated?.Invoke(s);
        }
        catch { /* sampling must never throw */ }
        finally { Interlocked.Exchange(ref _busy, 0); }
    }

    private double SampleCpu()
    {
        if (!GetSystemTimes(out var idle, out var kernel, out var user)) return 0;
        ulong i = idle.Value, total = kernel.Value + user.Value;   // kernel time already includes idle
        double result = 0;
        if (_lastTotal != 0 && total > _lastTotal)
            result = 100.0 * (1.0 - (double)(i - _lastIdle) / (total - _lastTotal));
        _lastIdle = i; _lastTotal = total;
        return Math.Clamp(result, 0, 100);
    }

    private void SampleNet(SystemSnapshot s)
    {
        var now = DateTime.UtcNow;
        if (now - _nicRefresh > TimeSpan.FromSeconds(10))
        {
            _nics = NetworkInterface.GetAllNetworkInterfaces()
                .Where(n => n.OperationalStatus == OperationalStatus.Up &&
                            n.NetworkInterfaceType is not (NetworkInterfaceType.Loopback or NetworkInterfaceType.Tunnel))
                .ToArray();
            _nicRefresh = now;
        }
        long rx = 0, tx = 0;
        foreach (var n in _nics)
        {
            try { var st = n.GetIPStatistics(); rx += st.BytesReceived; tx += st.BytesSent; } catch { }
        }
        if (_lastNet != DateTime.MinValue)
        {
            double dt = (now - _lastNet).TotalSeconds;
            if (dt > 0.2)
            {
                s.NetDown = Math.Max(0, (rx - _lastRx) / dt);
                s.NetUp = Math.Max(0, (tx - _lastTx) / dt);
            }
        }
        _lastRx = rx; _lastTx = tx; _lastNet = now;
    }

    private double? SampleGpu()
    {
        if (_gpuFailed) return null;
        try
        {
            if (_gpuCounters == null || DateTime.UtcNow - _gpuRefresh > TimeSpan.FromSeconds(30))
            {
                if (_gpuCounters != null) foreach (var old in _gpuCounters) old.Dispose();
                var cat = new PerformanceCounterCategory("GPU Engine");
                _gpuCounters = new List<PerformanceCounter>();
                foreach (var name in cat.GetInstanceNames().Where(n => n.Contains("engtype_3D")))
                {
                    try
                    {
                        var c = new PerformanceCounter("GPU Engine", "Utilization Percentage", name, true);
                        c.NextValue();     // prime
                        _gpuCounters.Add(c);
                    }
                    catch { }
                }
                _gpuRefresh = DateTime.UtcNow;
                return _lastGpu;
            }
            double sum = 0;
            foreach (var c in _gpuCounters) { try { sum += c.NextValue(); } catch { } }
            return _lastGpu = Math.Min(100, sum);
        }
        catch { _gpuFailed = true; return null; }
    }

    public void Dispose()
    {
        Stop();
        if (_gpuCounters != null) foreach (var c in _gpuCounters) c.Dispose();
    }
}
