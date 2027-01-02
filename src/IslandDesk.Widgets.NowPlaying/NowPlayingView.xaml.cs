using System.Runtime.InteropServices.WindowsRuntime;
using IslandDesk.Core.Collections;
using IslandDesk.Core.Events;
using IslandDesk.Platform.Windows;
using IslandDesk.Theming;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Media.Imaging;
using Windows.Foundation;
using Windows.Graphics.Imaging;
using Windows.Storage.Streams;
using Windows.UI;
using Windows.UI.ViewManagement;

namespace IslandDesk.Widgets.NowPlaying;

public sealed partial class NowPlayingView : UserControl
{
    private const int AlbumArtDecodeSize = 88;
    private const uint SampleSize = 12;

    private readonly MediaSessionService _mediaSessionService;
    private readonly AudioService _audioService;
    private readonly UISettings _uiSettings = new();

    private readonly LruCache<string, BitmapImage> _artworkCache = new(capacity: 8);
    private readonly LruCache<string, Color> _artworkColorCache = new(capacity: 8);

    private LinearGradientBrush? _heroGradientBrush;
    private GradientStop? _heroStartStop;
    private GradientStop? _heroEndStop;

    private bool _isInitialized;
    private bool _isLoaded;
    private bool _isPlaying;
    private bool _isEqAnimating;
    private bool _isUpdatingFromEvent;
    private bool _isUserSeeking;
    private int _artworkGeneration;
    private Color? _currentArtColor;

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

    private void NowPlayingView_Loaded(object sender, RoutedEventArgs e)
    {
        _isLoaded = true;
        UpdateEqState(_isPlaying);
        if (_currentArtColor is { } color)
        {
            ApplyHeroTint(color);
        }
    }

    private void NowPlayingView_Unloaded(object sender, RoutedEventArgs e)
    {
        _isLoaded = false;
        _isEqAnimating = false;
        EqPlayingStoryboard.Stop();
    }

    private void NowPlayingView_ActualThemeChanged(FrameworkElement sender, object args)
    {
        if (_currentArtColor is { } color)
        {
            ApplyHeroTint(color);
        }
        else
        {
            HeroCardBorder.ClearValue(Border.BackgroundProperty);
        }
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

        LyricsStatusText.Text = hasTitle
            ? "No synced lyrics available for this track"
            : "Play a track to check for synced lyrics";

        _isPlaying = hasTitle && evt.IsPlaying;
        PlayPauseIcon.Glyph = evt.IsPlaying ? "\uE769" : "\uE768";
        UpdateEqState(_isPlaying);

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

    private void UpdateEqState(bool playing)
    {
        if (playing && _isLoaded)
        {
            EqIndicator.Opacity = 1.0;
            if (AreSystemAnimationsEnabled())
            {
                if (!_isEqAnimating)
                {
                    _isEqAnimating = true;
                    EqPlayingStoryboard.Begin();
                }
            }
            else if (_isEqAnimating)
            {
                _isEqAnimating = false;
                EqPlayingStoryboard.Stop();
                SetEqBarScales(0.62, 0.94, 0.54, 0.78);
            }
            else
            {
                SetEqBarScales(0.62, 0.94, 0.54, 0.78);
            }
            return;
        }

        if (_isEqAnimating)
        {
            _isEqAnimating = false;
            EqPlayingStoryboard.Stop();
        }
        EqIndicator.Opacity = 0.35;
        SetEqBarScales(0.28, 0.48, 0.32, 0.40);
    }

    private void SetEqBarScales(double b1, double b2, double b3, double b4)
    {
        EqBar1Scale.ScaleY = b1;
        EqBar2Scale.ScaleY = b2;
        EqBar3Scale.ScaleY = b3;
        EqBar4Scale.ScaleY = b4;
    }

    private bool AreSystemAnimationsEnabled()
    {
        try
        {
            return _uiSettings.AnimationsEnabled;
        }
        catch
        {
            return true;
        }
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
        var generation = ++_artworkGeneration;
        var bytes = evt.ThumbnailBytes;
        if (bytes is null || bytes.Length == 0)
        {
            ClearArtwork();
            return;
        }

        var key = $"{evt.Title}|{evt.Artist}|{evt.Album}|{bytes.Length}";
        if (_artworkCache.TryGet(key, out var cached))
        {
            if (generation != _artworkGeneration)
            {
                return;
            }

            AlbumArtImage.Source = cached;
            AlbumArtImage.Visibility = Visibility.Visible;
            AlbumFallbackIcon.Visibility = Visibility.Collapsed;

            if (_artworkColorCache.TryGet(key, out var cachedColor))
            {
                _currentArtColor = cachedColor;
                ApplyHeroTint(cachedColor);
            }
            return;
        }

        try
        {
            using var stream = new InMemoryRandomAccessStream();
            await stream.WriteAsync(bytes.AsBuffer());
            stream.Seek(0);

            var sampledColor = await TrySampleDominantColorAsync(stream);
            stream.Seek(0);

            var bitmap = new BitmapImage
            {
                DecodePixelWidth = AlbumArtDecodeSize,
                DecodePixelHeight = AlbumArtDecodeSize,
                DecodePixelType = DecodePixelType.Logical
            };

            await bitmap.SetSourceAsync(stream);

            _artworkCache.Set(key, bitmap);
            if (sampledColor is { } color)
            {
                _artworkColorCache.Set(key, color);
            }

            if (generation != _artworkGeneration)
            {
                return;
            }

            AlbumArtImage.Source = bitmap;
            AlbumArtImage.Visibility = Visibility.Visible;
            AlbumFallbackIcon.Visibility = Visibility.Collapsed;

            if (sampledColor is { } activeColor)
            {
                _currentArtColor = activeColor;
                ApplyHeroTint(activeColor);
            }
            else
            {
                _currentArtColor = null;
                HeroCardBorder.ClearValue(Border.BackgroundProperty);
            }
        }
        catch
        {
            if (generation == _artworkGeneration)
            {
                ClearArtwork();
            }
        }
    }

    private void ClearArtwork()
    {
        AlbumArtImage.Source = null;
        AlbumArtImage.Visibility = Visibility.Collapsed;
        AlbumFallbackIcon.Visibility = Visibility.Visible;
        _currentArtColor = null;
        HeroCardBorder.ClearValue(Border.BackgroundProperty);
    }

    private static async Task<Color?> TrySampleDominantColorAsync(InMemoryRandomAccessStream stream)
    {
        try
        {
            var decoder = await BitmapDecoder.CreateAsync(stream);
            var transform = new BitmapTransform
            {
                ScaledWidth = SampleSize,
                ScaledHeight = SampleSize,
                InterpolationMode = BitmapInterpolationMode.NearestNeighbor
            };

            var pixelData = await decoder.GetPixelDataAsync(
                BitmapPixelFormat.Bgra8,
                BitmapAlphaMode.Premultiplied,
                transform,
                ExifOrientationMode.IgnoreExifOrientation,
                ColorManagementMode.DoNotColorManage);

            var pixels = pixelData.DetachPixelData();
            if (pixels.Length < 4)
            {
                return null;
            }

            double weightedR = 0;
            double weightedG = 0;
            double weightedB = 0;
            double totalWeight = 0;

            for (var i = 0; i + 3 < pixels.Length; i += 4)
            {
                var b = pixels[i];
                var g = pixels[i + 1];
                var r = pixels[i + 2];
                var a = pixels[i + 3];

                if (a < 180)
                {
                    continue;
                }

                var max = Math.Max(r, Math.Max(g, b));
                var min = Math.Min(r, Math.Min(g, b));
                var chroma = max - min;
                var luma = (0.2126 * r) + (0.7152 * g) + (0.0722 * b);

                // Prefer vibrant mid-tone pixels over pure black/white corners.
                if (luma < 24 || luma > 235)
                {
                    continue;
                }

                var weight = 0.25 + (chroma / 255.0) * 1.75;
                weightedR += r * weight;
                weightedG += g * weight;
                weightedB += b * weight;
                totalWeight += weight;
            }

            if (totalWeight <= 0.01)
            {
                return null;
            }

            return Color.FromArgb(
                255,
                (byte)Math.Clamp(Math.Round(weightedR / totalWeight), 0, 255),
                (byte)Math.Clamp(Math.Round(weightedG / totalWeight), 0, 255),
                (byte)Math.Clamp(Math.Round(weightedB / totalWeight), 0, 255));
        }
        catch
        {
            return null;
        }
    }

    private void ApplyHeroTint(Color artColor)
    {
        if (!TryGetThemeColor("IslandWarmCardBrush", out var baseWarm) ||
            !TryGetThemeColor("IslandCardBrush", out var baseCard))
        {
            return;
        }

        var isLight = TryGetThemeColor("IslandTextPrimaryBrush", out var primaryText) &&
                      ComputeRelativeLuminance(primaryText) < 0.5;

        // Soften overly bright covers on dark surfaces so text contrast remains effortless.
        var tintSource = artColor;
        if (!isLight)
        {
            var lum = ComputeRelativeLuminance(artColor);
            if (lum > 0.45)
            {
                var scale = 0.45 / lum;
                tintSource = Color.FromArgb(
                    255,
                    (byte)Math.Clamp(Math.Round(artColor.R * scale), 0, 255),
                    (byte)Math.Clamp(Math.Round(artColor.G * scale), 0, 255),
                    (byte)Math.Clamp(Math.Round(artColor.B * scale), 0, 255));
            }
        }

        var startMix = SpectralColorMixer.Mix(baseWarm, tintSource, isLight ? 0.14 : 0.30);
        var endMix = SpectralColorMixer.Mix(baseCard, tintSource, isLight ? 0.05 : 0.12);

        // Keep glass translucency bounded so the backdrop continues to breathe cleanly.
        var startAlpha = isLight
            ? Math.Clamp((int)startMix.A, 180, 235)
            : Math.Clamp((int)baseWarm.A + 44, 56, 118);
        var endAlpha = isLight
            ? Math.Clamp((int)endMix.A, 160, 220)
            : Math.Clamp((int)baseCard.A + 16, 32, 76);

        var startColor = Color.FromArgb((byte)startAlpha, startMix.R, startMix.G, startMix.B);
        var endColor = Color.FromArgb((byte)endAlpha, endMix.R, endMix.G, endMix.B);

        if (_heroGradientBrush is null || _heroStartStop is null || _heroEndStop is null)
        {
            _heroStartStop = new GradientStop { Color = startColor, Offset = 0.0 };
            _heroEndStop = new GradientStop { Color = endColor, Offset = 1.0 };
            _heroGradientBrush = new LinearGradientBrush
            {
                StartPoint = new Point(0, 0),
                EndPoint = new Point(1, 1)
            };
            _heroGradientBrush.GradientStops.Add(_heroStartStop);
            _heroGradientBrush.GradientStops.Add(_heroEndStop);
        }
        else
        {
            _heroStartStop.Color = startColor;
            _heroEndStop.Color = endColor;
        }

        HeroCardBorder.Background = _heroGradientBrush;
    }

    private static bool TryGetThemeColor(string key, out Color color)
    {
        if (Application.Current?.Resources is { } resources &&
            resources.TryGetValue(key, out var raw) &&
            raw is SolidColorBrush brush)
        {
            color = brush.Color;
            return true;
        }

        color = default;
        return false;
    }

    private static double ComputeRelativeLuminance(Color color)
    {
        return (0.2126 * color.R + 0.7152 * color.G + 0.0722 * color.B) / 255.0;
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
