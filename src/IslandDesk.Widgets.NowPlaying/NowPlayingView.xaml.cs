using System.Runtime.InteropServices.WindowsRuntime;
using IslandDesk.Core.Collections;
using IslandDesk.Core.Events;
using IslandDesk.Platform.Windows;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media.Imaging;
using Windows.Storage.Streams;

namespace IslandDesk.Widgets.NowPlaying;

public sealed partial class NowPlayingView : UserControl
{
    private const int AlbumArtDecodeSize = 76;

    private readonly MediaSessionService _mediaSessionService;
    private readonly AudioService _audioService;

    private bool _isInitialized;
    private bool _isUpdatingFromEvent;
    private bool _isUserSeeking;
    private readonly LruCache<string, BitmapImage> _artworkCache = new(capacity: 8);

    public NowPlayingView(MediaSessionService mediaSessionService, AudioService audioService)
    {
        _mediaSessionService = mediaSessionService ?? throw new ArgumentNullException(nameof(mediaSessionService));
        _audioService = audioService ?? throw new ArgumentNullException(nameof(audioService));

        InitializeComponent();
        _isInitialized = true;

        SeekSlider.AddHandler(PointerPressedEvent, new PointerEventHandler(SeekSlider_PointerPressed), true);
        SeekSlider.AddHandler(PointerReleasedEvent, new PointerEventHandler(SeekSlider_PointerReleased), true);
        SeekSlider.AddHandler(PointerCaptureLostEvent, new PointerEventHandler(SeekSlider_PointerReleased), true);
    }

    public void ApplyMedia(MediaChangedEvent evt)
    {
        if (DispatcherQueue is { HasThreadAccess: false })
        {
            DispatcherQueue.TryEnqueue(() => ApplyMediaCore(evt));
            return;
        }

        ApplyMediaCore(evt);
    }

    public void ApplyVolume(VolumeChangedEvent evt)
    {
        if (DispatcherQueue is { HasThreadAccess: false })
        {
            DispatcherQueue.TryEnqueue(() => ApplyVolumeCore(evt));
            return;
        }

        ApplyVolumeCore(evt);
    }

    private void ApplyMediaCore(MediaChangedEvent evt)
    {
        var hasTitle = !string.IsNullOrWhiteSpace(evt.Title);
        TitleText.Text = hasTitle ? evt.Title : "Nothing playing";
        ArtistText.Text = !string.IsNullOrWhiteSpace(evt.Artist)
            ? evt.Artist
            : (hasTitle ? "Unknown artist" : "Start playback to see media info");

        if (!string.IsNullOrWhiteSpace(evt.Album))
        {
            AlbumText.Text = evt.Album;
            AlbumText.Visibility = Visibility.Visible;
        }
        else
        {
            AlbumText.Text = string.Empty;
            AlbumText.Visibility = Visibility.Collapsed;
        }

        PlayPauseIcon.Glyph = evt.IsPlaying ? "\uE769" : "\uE768";

        if (!_isUserSeeking)
        {
            _isUpdatingFromEvent = true;
            try
            {
                var durationSeconds = Math.Max(0, evt.Duration.TotalSeconds);
                var positionSeconds = Math.Clamp(evt.Position.TotalSeconds, 0, durationSeconds > 0 ? durationSeconds : 0);
                SeekSlider.IsEnabled = durationSeconds > 0;
                SeekSlider.Maximum = durationSeconds > 0 ? durationSeconds : 100;
                SeekSlider.Value = positionSeconds;
                ElapsedText.Text = FormatDuration(evt.Position);
                TotalText.Text = FormatDuration(evt.Duration);
            }
            finally
            {
                _isUpdatingFromEvent = false;
            }
        }

        _ = UpdateArtworkAsync(evt);
    }

    private void ApplyVolumeCore(VolumeChangedEvent evt)
    {
        _isUpdatingFromEvent = true;
        try
        {
            var clamped = Math.Clamp(evt.VolumePercent, 0f, 100f);
            VolumeSlider.Value = clamped;
            VolumePercentText.Text = $"{Math.Round(clamped)}%";
            VolumeIcon.Glyph = evt.IsMuted || clamped <= 0.1f ? "\uE74F" : "\uE767";
        }
        finally
        {
            _isUpdatingFromEvent = false;
        }
    }

    private async Task UpdateArtworkAsync(MediaChangedEvent evt)
    {
        var bytes = evt.ThumbnailBytes;
        if (bytes is null || bytes.Length == 0)
        {
            AlbumArtImage.Source = null;
            AlbumArtImage.Visibility = Visibility.Collapsed;
            AlbumFallbackIcon.Visibility = Visibility.Visible;
            return;
        }

        var key = $"{evt.Title}|{evt.Artist}|{evt.Album}|{bytes.Length}";
        if (_artworkCache.TryGet(key, out var cached))
        {
            AlbumArtImage.Source = cached;
            AlbumArtImage.Visibility = Visibility.Visible;
            AlbumFallbackIcon.Visibility = Visibility.Collapsed;
            return;
        }

        try
        {
            using var stream = new InMemoryRandomAccessStream();
            await stream.WriteAsync(bytes.AsBuffer());
            stream.Seek(0);

            var bitmap = new BitmapImage
            {
                DecodePixelWidth = AlbumArtDecodeSize,
                DecodePixelHeight = AlbumArtDecodeSize,
                DecodePixelType = DecodePixelType.Logical
            };

            await bitmap.SetSourceAsync(stream);

            _artworkCache.Set(key, bitmap);

            AlbumArtImage.Source = bitmap;
            AlbumArtImage.Visibility = Visibility.Visible;
            AlbumFallbackIcon.Visibility = Visibility.Collapsed;
        }
        catch
        {
            AlbumArtImage.Source = null;
            AlbumArtImage.Visibility = Visibility.Collapsed;
            AlbumFallbackIcon.Visibility = Visibility.Visible;
        }
    }

    private void SeekSlider_PointerPressed(object sender, PointerRoutedEventArgs e)
    {
        _isUserSeeking = true;
    }

    private void SeekSlider_PointerReleased(object sender, PointerRoutedEventArgs e)
    {
        if (!_isUserSeeking)
        {
            return;
        }

        _isUserSeeking = false;
        if (SeekSlider.IsEnabled)
        {
            _ = _mediaSessionService.SeekAsync(TimeSpan.FromSeconds(SeekSlider.Value));
        }
    }

    private void SeekSlider_ValueChanged(object sender, RangeBaseValueChangedEventArgs e)
    {
        if (!_isInitialized || _isUpdatingFromEvent || ElapsedText is null || SeekSlider is null)
        {
            return;
        }

        ElapsedText.Text = FormatDuration(TimeSpan.FromSeconds(e.NewValue));
        if (!_isUserSeeking && SeekSlider.IsEnabled)
        {
            _ = _mediaSessionService.SeekAsync(TimeSpan.FromSeconds(e.NewValue));
        }
    }

    private async void PrevButton_Click(object sender, RoutedEventArgs e)
    {
        await _mediaSessionService.PreviousAsync();
    }

    private async void PlayPauseButton_Click(object sender, RoutedEventArgs e)
    {
        await _mediaSessionService.TogglePlayPauseAsync();
    }

    private async void NextButton_Click(object sender, RoutedEventArgs e)
    {
        await _mediaSessionService.NextAsync();
    }

    private async void OutputDeviceButton_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            await Windows.System.Launcher.LaunchUriAsync(new Uri("ms-settings:sound"));
        }
        catch
        {
            // Ignore launcher failures.
        }
    }

    private void MuteButton_Click(object sender, RoutedEventArgs e)
    {
        _audioService.ToggleMute();
        var (volumePercent, isMuted) = _audioService.GetMasterVolume();
        ApplyVolumeCore(new VolumeChangedEvent(volumePercent, isMuted));
    }

    private void VolumeSlider_ValueChanged(object sender, RangeBaseValueChangedEventArgs e)
    {
        if (!_isInitialized || _isUpdatingFromEvent || VolumePercentText is null || VolumeIcon is null)
        {
            return;
        }

        var pct = (float)Math.Clamp(e.NewValue, 0d, 100d);
        _audioService.SetMasterVolume(pct);
        VolumePercentText.Text = $"{Math.Round(pct)}%";
        VolumeIcon.Glyph = pct <= 0.1f ? "\uE74F" : "\uE767";
    }

    private static string FormatDuration(TimeSpan value)
    {
        if (value <= TimeSpan.Zero)
        {
            return "0:00";
        }

        return value.TotalHours >= 1
            ? $"{(int)value.TotalHours}:{value.Minutes:D2}:{value.Seconds:D2}"
            : $"{(int)value.TotalMinutes}:{value.Seconds:D2}";
    }
}
