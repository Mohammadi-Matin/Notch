using System;
using System.IO;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Windows.Media.Control;
using Windows.Storage.Streams;

namespace SLIDE.Services;

/// <summary>Now-playing info and transport controls via the official Windows media session API.</summary>
public sealed class MediaService
{
    private readonly Dispatcher _ui = Application.Current.Dispatcher;
    private GlobalSystemMediaTransportControlsSessionManager? _manager;
    private GlobalSystemMediaTransportControlsSession? _session;
    private TimeSpan _pos;
    private DateTimeOffset _posAt;
    private string _coverKey = "";

    public bool HasSession { get; private set; }
    public bool IsPlaying { get; private set; }
    public string Title { get; private set; } = "";
    public string Artist { get; private set; } = "";
    public string Source { get; private set; } = "";
    public BitmapSource? Cover { get; private set; }
    public TimeSpan Duration { get; private set; }
    public event Action? Changed;

    public TimeSpan Position
    {
        get
        {
            if (!HasSession) return TimeSpan.Zero;
            var p = IsPlaying ? _pos + (DateTimeOffset.Now - _posAt) : _pos;
            if (p < TimeSpan.Zero) p = TimeSpan.Zero;
            return Duration > TimeSpan.Zero && p > Duration ? Duration : p;
        }
    }

    public async void Start()
    {
        try
        {
            _manager = await GlobalSystemMediaTransportControlsSessionManager.RequestAsync();
            _manager.CurrentSessionChanged += (_, _) => Post(() => { Attach(_manager.GetCurrentSession()); return Task.CompletedTask; });
            Attach(_manager.GetCurrentSession());
        }
        catch { /* API unavailable: media page simply shows "nothing playing" */ }
    }

    private void Post(Func<Task> work) =>
        _ui.BeginInvoke(new Action(async () => { try { await work(); } catch { } }));

    private void Attach(GlobalSystemMediaTransportControlsSession? session)
    {
        if (_session != null)
        {
            _session.MediaPropertiesChanged -= OnChanged;
            _session.PlaybackInfoChanged -= OnChanged;
            _session.TimelinePropertiesChanged -= OnChanged;
        }
        _session = session;
        if (_session != null)
        {
            _session.MediaPropertiesChanged += OnChanged;
            _session.PlaybackInfoChanged += OnChanged;
            _session.TimelinePropertiesChanged += OnChanged;
        }
        Post(RefreshAsync);
    }

    private void OnChanged(GlobalSystemMediaTransportControlsSession s, object args) => Post(RefreshAsync);

    private async Task RefreshAsync()
    {
        var s = _session;
        if (s == null)
        {
            HasSession = IsPlaying = false;
            Title = Artist = Source = "";
            Cover = null; _coverKey = ""; Duration = TimeSpan.Zero;
            Changed?.Invoke();
            return;
        }

        HasSession = true;
        Source = Tidy(s.SourceAppUserModelId);
        IsPlaying = s.GetPlaybackInfo().PlaybackStatus == GlobalSystemMediaTransportControlsSessionPlaybackStatus.Playing;

        var tl = s.GetTimelineProperties();
        Duration = tl.EndTime - tl.StartTime;
        _pos = tl.Position - tl.StartTime;
        _posAt = tl.LastUpdatedTime;

        var props = await s.TryGetMediaPropertiesAsync();
        if (s != _session) return;
        Title = props.Title ?? "";
        Artist = props.Artist ?? "";

        string key = Title + "|" + Artist;
        if (key != _coverKey)
        {
            _coverKey = key;
            Cover = await LoadCoverAsync(props.Thumbnail);
        }
        Changed?.Invoke();
    }

    private static async Task<BitmapSource?> LoadCoverAsync(IRandomAccessStreamReference? reference)
    {
        if (reference == null) return null;
        try
        {
            using var stream = await reference.OpenReadAsync();
            uint size = (uint)stream.Size;
            if (size == 0) return null;
            var reader = new DataReader(stream.GetInputStreamAt(0));
            await reader.LoadAsync(size);
            var bytes = new byte[size];
            reader.ReadBytes(bytes);

            var bmp = new BitmapImage();
            bmp.BeginInit();
            bmp.CacheOption = BitmapCacheOption.OnLoad;
            bmp.DecodePixelWidth = 192;
            bmp.StreamSource = new MemoryStream(bytes);
            bmp.EndInit();
            bmp.Freeze();
            return bmp;
        }
        catch { return null; }
    }

    private static string Tidy(string id)
    {
        if (string.IsNullOrEmpty(id)) return "";
        int bang = id.IndexOf('!');
        if (bang >= 0 && bang < id.Length - 1) id = id[(bang + 1)..];
        if (id.EndsWith(".exe", StringComparison.OrdinalIgnoreCase)) id = id[..^4];
        return id;
    }

    public async void PlayPause() { var s = _session; if (s != null) try { await s.TryTogglePlayPauseAsync(); } catch { } }
    public async void Next() { var s = _session; if (s != null) try { await s.TrySkipNextAsync(); } catch { } }
    public async void Previous() { var s = _session; if (s != null) try { await s.TrySkipPreviousAsync(); } catch { } }
}
