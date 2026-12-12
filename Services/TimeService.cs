using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Media;
using System.Windows.Threading;

namespace SLIDE.Services;

public sealed class Reminder
{
    public DateTime Due { get; set; }
    public string Text { get; set; } = "";
}

/// <summary>Stopwatch, countdown timer and reminders. Ticks only while something is active.</summary>
public sealed class TimeService
{
    private const string ReminderFile = "reminders.json";
    private readonly NotificationManager _notify;
    private readonly Func<bool> _quiet;
    private readonly DispatcherTimer _timer = new();
    private readonly Stopwatch _sw = new();
    private DateTime _timerEnd;
    private TimeSpan _timerLeft = TimeSpan.FromMinutes(5);

    public List<TimeSpan> Laps { get; } = new();
    public List<Reminder> Reminders { get; }
    public TimeSpan TimerTotal { get; private set; } = TimeSpan.FromMinutes(5);
    public bool TimerRunning { get; private set; }
    public bool StopwatchRunning => _sw.IsRunning;
    public TimeSpan StopwatchElapsed => _sw.Elapsed;
    public TimeSpan TimerRemaining => TimerRunning
        ? (_timerEnd - DateTime.UtcNow > TimeSpan.Zero ? _timerEnd - DateTime.UtcNow : TimeSpan.Zero)
        : _timerLeft;

    /// <summary>Raised when state changes (start/stop/reset/add).</summary>
    public event Action? Changed;
    /// <summary>Raised ~4x per second while a stopwatch or timer runs.</summary>
    public event Action? Tick;
    public event Action? TimerFinished;

    public TimeService(NotificationManager notify, Func<bool> quiet)
    {
        _notify = notify; _quiet = quiet;
        Reminders = Persistence.Load(ReminderFile, () => new List<Reminder>());
        _timer.Tick += (_, _) => OnTick();
        UpdateTimer();
    }

    // ---- stopwatch ----
    public void StopwatchToggle() { if (_sw.IsRunning) _sw.Stop(); else _sw.Start(); UpdateTimer(); Changed?.Invoke(); }
    public void StopwatchLap() { if (_sw.IsRunning) { Laps.Insert(0, _sw.Elapsed); Changed?.Invoke(); } }
    public void StopwatchReset() { _sw.Reset(); Laps.Clear(); UpdateTimer(); Changed?.Invoke(); }

    // ---- countdown ----
    public void SetTimer(TimeSpan total)
    {
        if (TimerRunning) return;
        TimerTotal = _timerLeft = total < TimeSpan.FromSeconds(10) ? TimeSpan.FromSeconds(10) : total;
        Changed?.Invoke();
    }

    public void AdjustTimer(TimeSpan delta)
    {
        var next = TimerTotal + delta;
        if (next < TimeSpan.FromMinutes(1)) next = TimeSpan.FromMinutes(1);
        if (TimerRunning) { _timerEnd += next - TimerTotal; TimerTotal = next; }
        else { TimerTotal = _timerLeft = next; }
        Changed?.Invoke();
    }

    public void TimerToggle()
    {
        if (TimerRunning) { _timerLeft = TimerRemaining; TimerRunning = false; }
        else if (_timerLeft > TimeSpan.Zero) { _timerEnd = DateTime.UtcNow + _timerLeft; TimerRunning = true; }
        UpdateTimer(); Changed?.Invoke();
    }

    public void TimerReset() { TimerRunning = false; _timerLeft = TimerTotal; UpdateTimer(); Changed?.Invoke(); }

    // ---- reminders ----
    public void AddReminder(TimeSpan after, string text)
    {
        Reminders.Add(new Reminder { Due = DateTime.Now + after, Text = string.IsNullOrWhiteSpace(text) ? "Reminder" : text.Trim() });
        Reminders.Sort((a, b) => a.Due.CompareTo(b.Due));
        Persistence.Save(ReminderFile, Reminders);
        UpdateTimer(); Changed?.Invoke();
    }

    public void RemoveReminder(Reminder r)
    {
        Reminders.Remove(r);
        Persistence.Save(ReminderFile, Reminders);
        UpdateTimer(); Changed?.Invoke();
    }

    // ---- engine ----
    private void UpdateTimer()
    {
        bool fast = _sw.IsRunning || TimerRunning;
        _timer.Interval = TimeSpan.FromMilliseconds(fast ? 250 : 1000);
        if (fast || Reminders.Count > 0) { if (!_timer.IsEnabled) _timer.Start(); }
        else _timer.Stop();
    }

    private void OnTick()
    {
        if (TimerRunning && TimerRemaining <= TimeSpan.Zero)
        {
            TimerRunning = false;
            _timerLeft = TimerTotal;
            _notify.Post("Timer finished", $"{Format(TimerTotal)} elapsed", "\uE916");
            if (!_quiet()) SystemSounds.Exclamation.Play();
            UpdateTimer();
            TimerFinished?.Invoke();
            Changed?.Invoke();
        }

        var due = Reminders.Where(r => r.Due <= DateTime.Now).ToList();
        if (due.Count > 0)
        {
            foreach (var r in due)
            {
                Reminders.Remove(r);
                _notify.Post("Reminder", r.Text, "\uEA8F");
                if (!_quiet()) SystemSounds.Asterisk.Play();
            }
            Persistence.Save(ReminderFile, Reminders);
            UpdateTimer();
            Changed?.Invoke();
        }
        Tick?.Invoke();
    }

    public static string Format(TimeSpan t)
    {
        if (t.TotalHours >= 1) return $"{(int)t.TotalHours}:{t.Minutes:00}:{t.Seconds:00}";
        return $"{t.Minutes:00}:{t.Seconds:00}";
    }
}
