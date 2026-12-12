using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Threading;
using SLIDE.Services;

namespace SLIDE.Views.Pages;

public partial class NotesPage : NotchPage
{
    private readonly DispatcherTimer _save = new() { Interval = TimeSpan.FromMilliseconds(600) };
    private Note? _current;
    private bool _loading;

    public NotesPage() { InitializeComponent(); _save.Tick += (_, _) => Flush(); }

    public override void Init(AppServices s)
    {
        base.Init(s);
        _current = s.Notes.Notes[^1];
        BuildTabs(); LoadCurrent();
    }

    public override void OnHidden() { Flush(); }

    private void BuildTabs()
    {
        Tabs.Children.Clear();
        foreach (var n in Svc.Notes.Notes)
        {
            var note = n;
            var rb = new RadioButton
            {
                Content = note.Title, GroupName = "notes", Style = (Style)FindResource("Seg"),
                IsChecked = note == _current, Tag = note
            };
            rb.Click += (_, _) => { Flush(); _current = note; LoadCurrent(); };
            Tabs.Children.Add(rb);
        }
    }

    private void LoadCurrent()
    {
        _loading = true;
        Editor.Text = _current?.Text ?? "";
        Status.Text = _current == null ? "" : $"{_current.Text.Length} characters";
        _loading = false;
    }

    private void Editor_TextChanged(object s, TextChangedEventArgs e)
    {
        if (_loading || _current == null) return;
        _current.Text = Editor.Text; _current.Updated = DateTime.Now;
        Status.Text = "Saving…";
        _save.Stop(); _save.Start();
        if (Tabs.Children.Count > 0)
            foreach (RadioButton rb in Tabs.Children) if (rb.Tag == _current) rb.Content = _current.Title;
    }

    private void Flush()
    {
        _save.Stop();
        if (_current == null) return;
        Svc.Notes.Save();
        Status.Text = $"Saved · {_current.Text.Length} characters";
    }

    private void Add_Click(object s, RoutedEventArgs e)
    {
        Flush(); _current = Svc.Notes.Add(); BuildTabs(); LoadCurrent(); Focus_Editor();
    }

    private void Delete_Click(object s, RoutedEventArgs e)
    {
        if (_current == null) return;
        Svc.Notes.Remove(_current);
        _current = Svc.Notes.Notes[^1];
        BuildTabs(); LoadCurrent();
    }

    private void Editor_Click(object s, MouseButtonEventArgs e) => Focus_Editor();

    private void Focus_Editor()
    {
        Svc.RequestKeyboard?.Invoke();
        Dispatcher.BeginInvoke(new Action(() => Keyboard.Focus(Editor)), DispatcherPriority.Input);
    }
}
