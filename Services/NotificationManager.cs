using System;
using System.Collections.Generic;
using System.Linq;

namespace SLIDE.Services;

public sealed class NotificationItem
{
    public Guid Id { get; } = Guid.NewGuid();
    public string Title { get; init; } = "";
    public string Message { get; init; } = "";
    public string Glyph { get; init; } = "\uE7E7";
    public DateTime Time { get; } = DateTime.Now;
    public bool Read { get; set; }
}

/// <summary>In-app notification centre (timers, reminders, app messages). UI-thread only.</summary>
public sealed class NotificationManager
{
    private readonly List<NotificationItem> _items = new();
    public IReadOnlyList<NotificationItem> Items => _items;
    public int UnreadCount => _items.Count(i => !i.Read);

    public event Action<NotificationItem>? Posted;
    public event Action? Changed;

    public NotificationItem Post(string title, string message, string glyph = "\uE7E7")
    {
        var n = new NotificationItem { Title = title, Message = message, Glyph = glyph };
        _items.Insert(0, n);
        if (_items.Count > 50) _items.RemoveAt(_items.Count - 1);
        Posted?.Invoke(n);
        Changed?.Invoke();
        return n;
    }

    public void MarkAllRead() { foreach (var i in _items) i.Read = true; Changed?.Invoke(); }
    public void Remove(NotificationItem n) { _items.Remove(n); Changed?.Invoke(); }
    public void Clear() { _items.Clear(); Changed?.Invoke(); }
}
