using System.Runtime.InteropServices;
using IslandDesk.Core.Events;
using Windows.Media.Control;
using Windows.Storage.Streams;

namespace IslandDesk.Platform.Windows;

public sealed class MediaSessionService
{
    private GlobalSystemMediaTransportControlsSessionManager? _manager;
    private string _lastThumbnailKey = string.Empty;
    private byte[]? _cachedThumbnail;

    public async Task<MediaChangedEvent?> GetCurrentAsync(CancellationToken ct = default)
    {
        try
        {
            _manager ??= await GlobalSystemMediaTransportControlsSessionManager.RequestAsync().AsTask(ct).ConfigureAwait(false);
            var session = _manager.GetCurrentSession();
            if (session is null)
            {
                return null;
            }

            var props = await session.TryGetMediaPropertiesAsync().AsTask(ct).ConfigureAwait(false);
            var playback = session.GetPlaybackInfo();
            var timeline = session.GetTimelineProperties();

            var title = props.Title ?? string.Empty;
            var artist = props.Artist ?? string.Empty;
            var album = props.AlbumTitle ?? string.Empty;
            var isPlaying = playback.PlaybackStatus == GlobalSystemMediaTransportControlsSessionPlaybackStatus.Playing;
            var position = timeline.Position;
            var duration = timeline.EndTime > timeline.StartTime ? timeline.EndTime - timeline.StartTime : TimeSpan.Zero;

            var thumbKey = $"{title}|{artist}|{album}";
            if (!string.Equals(thumbKey, _lastThumbnailKey, StringComparison.Ordinal))
            {
                _lastThumbnailKey = thumbKey;
                _cachedThumbnail = await ReadThumbnailAsync(props.Thumbnail, ct).ConfigureAwait(false);
            }

            return new MediaChangedEvent(title, artist, album, isPlaying, position, duration, _cachedThumbnail);
        }
        catch
        {
            return null;
        }
    }

    public async Task TogglePlayPauseAsync()
    {
        var session = await GetSessionAsync().ConfigureAwait(false);
        if (session is not null) await session.TryTogglePlayPauseAsync();
    }

    public async Task NextAsync()
    {
        var session = await GetSessionAsync().ConfigureAwait(false);
        if (session is not null) await session.TrySkipNextAsync();
    }

    public async Task PreviousAsync()
    {
        var session = await GetSessionAsync().ConfigureAwait(false);
        if (session is not null) await session.TrySkipPreviousAsync();
    }

    public async Task SeekAsync(TimeSpan position)
    {
        var session = await GetSessionAsync().ConfigureAwait(false);
        if (session is not null) await session.TryChangePlaybackPositionAsync(position.Ticks);
    }

    private async Task<GlobalSystemMediaTransportControlsSession?> GetSessionAsync()
    {
        try
        {
            _manager ??= await GlobalSystemMediaTransportControlsSessionManager.RequestAsync();
            return _manager.GetCurrentSession();
        }
        catch
        {
            return null;
        }
    }

    private static async Task<byte[]?> ReadThumbnailAsync(IRandomAccessStreamReference? thumbRef, CancellationToken ct)
    {
        if (thumbRef is null) return null;
        try
        {
            using var stream = await thumbRef.OpenReadAsync().AsTask(ct).ConfigureAwait(false);
            var size = (uint)Math.Min(stream.Size, 2 * 1024 * 1024);
            if (size == 0) return null;
            using var reader = new DataReader(stream);
            await reader.LoadAsync(size).AsTask(ct).ConfigureAwait(false);
            var bytes = new byte[size];
            reader.ReadBytes(bytes);
            return bytes;
        }
        catch
        {
            return null;
        }
    }
}
