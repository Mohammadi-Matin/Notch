using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json.Serialization;

namespace SLIDE.Services;

public sealed class Note
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public string Text { get; set; } = "";
    public DateTime Updated { get; set; } = DateTime.Now;

    [JsonIgnore]
    public string Title
    {
        get
        {
            string first = (Text ?? "").Split('\n', StringSplitOptions.RemoveEmptyEntries).FirstOrDefault()?.Trim() ?? "";
            if (first.Length == 0) return "New note";
            return first.Length > 14 ? first[..14] + "…" : first;
        }
    }
}

/// <summary>Quick notes, saved as JSON; survives restarts.</summary>
public sealed class NotesStore
{
    private const string FileName = "notes.json";
    public List<Note> Notes { get; }

    public NotesStore()
    {
        Notes = Persistence.Load(FileName, () => new List<Note>());
        if (Notes.Count == 0) Notes.Add(new Note());
    }

    public Note Add() { var n = new Note(); Notes.Add(n); Save(); return n; }

    public void Remove(Note n)
    {
        Notes.Remove(n);
        if (Notes.Count == 0) Notes.Add(new Note());
        Save();
    }

    public void Save() => Persistence.Save(FileName, Notes);
}

public sealed class ShelfItem
{
    public bool IsFile { get; set; }
    public string Value { get; set; } = "";
    public DateTime Added { get; set; } = DateTime.Now;
}

/// <summary>Temporary holding area for dragged files / text.</summary>
public sealed class ShelfStore
{
    private const string FileName = "shelf.json";
    public List<ShelfItem> Items { get; }
    public event Action? Changed;

    public ShelfStore() => Items = Persistence.Load(FileName, () => new List<ShelfItem>());

    public bool AddFile(string path)
    {
        if (!File.Exists(path) && !Directory.Exists(path)) return false;
        if (Items.Any(i => i.IsFile && i.Value.Equals(path, StringComparison.OrdinalIgnoreCase))) return false;
        Items.Insert(0, new ShelfItem { IsFile = true, Value = path });
        Commit(); return true;
    }

    public bool AddText(string text)
    {
        if (string.IsNullOrWhiteSpace(text)) return false;
        if (text.Length > 4000) text = text[..4000];
        Items.Insert(0, new ShelfItem { IsFile = false, Value = text });
        Commit(); return true;
    }

    public void Remove(ShelfItem i) { Items.Remove(i); Commit(); }
    public void Clear() { Items.Clear(); Commit(); }
    private void Commit() { Persistence.Save(FileName, Items); Changed?.Invoke(); }
}

/// <summary>Frequently used applications shown on the Quick page.</summary>
public sealed class LauncherStore
{
    private const string FileName = "launcher.json";
    public List<string> Paths { get; }
    public event Action? Changed;

    public LauncherStore() => Paths = Persistence.Load(FileName, () => new List<string>());

    public bool Add(string path)
    {
        if (!File.Exists(path) || Paths.Contains(path, StringComparer.OrdinalIgnoreCase)) return false;
        Paths.Add(path); Commit(); return true;
    }

    public void Remove(string path) { Paths.Remove(path); Commit(); }
    private void Commit() { Persistence.Save(FileName, Paths); Changed?.Invoke(); }
}
