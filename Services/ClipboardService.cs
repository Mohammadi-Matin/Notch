using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using System.Windows;
using static SLIDE.Interop.NativeMethods;

namespace SLIDE.Services;

public sealed class ClipItem
{
    public string Text { get; init; } = "";
    public bool Pinned { get; set; }
    public DateTime Time { get; set; } = DateTime.Now;
}

/// <summary>Text clipboard history (memory only, never written to disk).</summary>
public sealed class ClipboardService
{
    private const int MaxUnpinned = 40;
    private readonly List<ClipItem> _items = new();
    private IntPtr _hwnd;

    public bool Enabled { get; set; } = true;
    public IReadOnlyList<ClipItem> Items => _items;
    public event Action? Changed;

    public void Attach(IntPtr hwnd) { _hwnd = hwnd; AddClipboardFormatListener(hwnd); }
    public void Detach() { if (_hwnd != IntPtr.Zero) RemoveClipboardFormatListener(_hwnd); _hwnd = IntPtr.Zero; }

    /// <summary>Call from WM_CLIPBOARDUPDATE.</summary>
    public async void OnUpdate()
    {
        if (!Enabled) return;
        await Task.Delay(60);                       // let the source app finish writing
        string? text = null;
        for (int i = 0; i < 5 && text == null; i++)
        {
            try { if (Clipboard.ContainsText()) text = Clipboard.GetText(); else return; }
            catch (COMException) { await Task.Delay(40); }
            catch (ExternalException) { await Task.Delay(40); }
        }
        if (string.IsNullOrWhiteSpace(text)) return;
        if (text.Length > 4000) text = text[..4000];
        Push(text);
    }

    private void Push(string text)
    {
        var existing = _items.FirstOrDefault(i => i.Text == text);
        if (existing != null) { _items.Remove(existing); existing.Time = DateTime.Now; _items.Insert(0, existing); }
        else _items.Insert(0, new ClipItem { Text = text });

        var extra = _items.Where(i => !i.Pinned).Skip(MaxUnpinned).ToList();
        foreach (var e in extra) _items.Remove(e);
        Changed?.Invoke();
    }

    public void CopyBack(ClipItem item)
    {
        try { Clipboard.SetText(item.Text); } catch { }
    }

    public void TogglePin(ClipItem i) { i.Pinned = !i.Pinned; _items.Sort((a, b) => b.Pinned.CompareTo(a.Pinned)); Changed?.Invoke(); }
    public void Remove(ClipItem i) { _items.Remove(i); Changed?.Invoke(); }
    public void Clear() { _items.RemoveAll(i => !i.Pinned); Changed?.Invoke(); }
}
