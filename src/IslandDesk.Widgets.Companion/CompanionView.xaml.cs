using Microsoft.UI;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Shapes;

namespace IslandDesk.Widgets.Companion;

public enum CompanionMood
{
    Idle,
    Sleep,
    Focus,
    Happy
}

public sealed partial class CompanionView : UserControl
{
    private const int GridCols = 18;
    private const int GridRows = 14;
    private const double CellSize = 10.0;

    private static readonly string[] FocusTips =
    [
        "Pick one small target for 25 minutes. Close unrelated tabs before starting.",
        "Stand up, roll your shoulders, and blink away from the screen for 20 seconds.",
        "Keep a glass of water nearby and write down distracting ideas for later.",
        "End each sprint by noting your exact next step so restarting feels effortless.",
        "Quiet notifications during deep work; batch quick replies at the top of the hour."
    ];

    private static readonly string[] PetReactions =
    [
        "Soft purr. +1 calm point.",
        "Slow blink received.",
        "Chin scratch approved.",
        "Tail curls happily.",
        "Gentle head bump."
    ];

    // Legend (all mapped strictly to semantic theme brushes, zero hard-coded hex colors):
    // . transparent  f base fur   h bright chest/paws   s midtone tail/stripes
    // e eye pupil    w catchlight a accent (ear/nose/collar/heart)
    // b soft blush   c cushion    t floor shadow      z sleepy Z / sparkle
    private static readonly string[] IdleFrameA =
    [
        "..................",
        "...ff......ff.....",
        "..faff....ffaf....",
        "..ffffffffffff....",
        "..ffewffffweff....",
        "..ffbffaaffbff....",
        "...ffffffffff.....",
        "....fffaafff...s..",
        "...ffffffffff..s..",
        "...ffhhhhhhff.ss..",
        "...ffffffffffss...",
        "...fh..hh..hfss...",
        ".cccccccccccccccc.",
        "..tttttttttttttt.."
    ];

    private static readonly string[] IdleFrameB =
    [
        "..................",
        "...ff......ff.....",
        "..faff....ffaf....",
        "..ffffffffffff....",
        "..ffeeffffeeff....",
        "..ffbffaaffbff....",
        "...ffffffffff.....",
        "....fffaafff..s...",
        "...ffffffffff..s..",
        "...ffhhhhhhff.ss..",
        "...ffffffffffss...",
        "...fh..hh..hfss...",
        ".cccccccccccccccc.",
        "..tttttttttttttt.."
    ];

    private static readonly string[] SleepFrameA =
    [
        "..................",
        "............zz....",
        ".............z....",
        "..........z.......",
        "..................",
        "....ff....ff......",
        "...fafffffaff.....",
        "...ffffffffff.....",
        "...ffeffffeff.....",
        "..ffffffffffffs...",
        "..ffffhhhhffffss..",
        "..ffffffffffffs...",
        ".cccccccccccccccc.",
        "..tttttttttttttt.."
    ];

    private static readonly string[] SleepFrameB =
    [
        "..................",
        ".............zz...",
        "..............z...",
        "...........z......",
        "..................",
        "..................",
        "....ff....ff......",
        "...fafffffaff.....",
        "...ffeffffeff.....",
        "..ffffffffffffs...",
        "..ffffhhhhffffss..",
        "..ffffffffffffs...",
        ".cccccccccccccccc.",
        "..tttttttttttttt.."
    ];

    private static readonly string[] FocusFrameA =
    [
        ".............z....",
        "...ff......ff.....",
        "..faff....ffaf....",
        "..aaaaaaaaaaaa....",
        "..ffewffffweff....",
        "..fffffaafffff....",
        "...ffffffffff.....",
        "....fffaafff...s..",
        "...ffffffffff..s..",
        "...ffhhhhhhff.ss..",
        "...ffffffffffss...",
        "...fh..hh..hfss...",
        ".cccccccccccccccc.",
        "..tttttttttttttt.."
    ];

    private static readonly string[] FocusFrameB =
    [
        "..............z...",
        "...ff......ff.....",
        "..faff....ffaf....",
        "..aaaaaaaaaaaa....",
        "..ffewffffweff....",
        "..fffffaafffff....",
        "...ffffffffff.....",
        "....fffaafff..s...",
        "...ffffffffff..s..",
        "...ffhhhhhhff.ss..",
        "...ffffffffffss...",
        "...fh..hh..hfss...",
        ".cccccccccccccccc.",
        "..tttttttttttttt.."
    ];

    private static readonly string[] HappyFrameA =
    [
        ".......a.a........",
        "...ff.aaaaa.ff....",
        "..faff.aaa.ffaf...",
        "..ffffffafffff....",
        "..fwewffffwewf....",
        "..ffbffaaffbff....",
        "...ffffffffff..s..",
        "....fffaafff..ss..",
        "...ffffffffff.s...",
        "...ffhhhhhhffss...",
        "...ffffffffffs....",
        "...fh..hh..hf.....",
        ".cccccccccccccccc.",
        "..tttttttttttttt.."
    ];

    private static readonly string[] HappyFrameB =
    [
        ".......a.a........",
        "...ff..aaa..ff....",
        "..faff..a..ffaf...",
        "..ffffffffffff....",
        "..fwewffffwewf....",
        "..ffbffaaffbff....",
        "...ffffffffff.s...",
        "....fffaafff..ss..",
        "...ffffffffff.s...",
        "...ffhhhhhhffss...",
        "...ffffffffffs....",
        "..fh...hh...hf....",
        ".cccccccccccccccc.",
        "..tttttttttttttt.."
    ];

    private readonly Rectangle[,] _pixels = new Rectangle[GridRows, GridCols];
    private readonly DispatcherTimer _ambientTimer;
    private readonly Brush _transparentBrush = new SolidColorBrush(Colors.Transparent);

    private CompanionMood _mood = CompanionMood.Idle;
    private int _frameIndex;
    private int _petCount;
    private int _tipIndex;
    private int _petBurstTicksRemaining;
    private bool _isAmbientActive;

    public CompanionView()
    {
        InitializeComponent();

        _ambientTimer = new DispatcherTimer
        {
            Interval = TimeSpan.FromMilliseconds(750)
        };
        _ambientTimer.Tick += AmbientTimer_Tick;

        BuildPixelGrid();
        UpdateMoodButtons();
        TipText.Text = FocusTips[_tipIndex];
        RenderCurrentFrame();

        ActualThemeChanged += (_, _) =>
        {
            UpdateMoodButtons();
            RenderCurrentFrame();
        };
    }

    public void StartAmbient()
    {
        if (_isAmbientActive) return;
        _isAmbientActive = true;
        _ambientTimer.Start();
        RenderCurrentFrame();
    }

    public void StopAmbient()
    {
        _isAmbientActive = false;
        _ambientTimer.Stop();
    }

    private void OnLoaded(object sender, RoutedEventArgs e)
    {
        StartAmbient();
    }

    private void OnUnloaded(object sender, RoutedEventArgs e)
    {
        StopAmbient();
    }

    private void AmbientTimer_Tick(object? sender, object e)
    {
        _frameIndex = (_frameIndex + 1) % 2;
        if (_petBurstTicksRemaining > 0)
        {
            _petBurstTicksRemaining--;
            if (_petBurstTicksRemaining == 0)
            {
                MoodBadgeText.Text = _mood.ToString();
                ReactionText.Text = GetMoodCaption(_mood);
            }
        }

        RenderCurrentFrame();
    }

    private void BuildPixelGrid()
    {
        PixelCanvas.Children.Clear();
        for (var r = 0; r < GridRows; r++)
        {
            for (var c = 0; c < GridCols; c++)
            {
                var rect = new Rectangle
                {
                    Width = CellSize,
                    Height = CellSize,
                    Fill = _transparentBrush
                };
                Canvas.SetLeft(rect, c * CellSize);
                Canvas.SetTop(rect, r * CellSize);
                _pixels[r, c] = rect;
                PixelCanvas.Children.Add(rect);
            }
        }
    }

    private void RenderCurrentFrame()
    {
        var activeMood = _petBurstTicksRemaining > 0 ? CompanionMood.Happy : _mood;
        var sprite = (activeMood, _frameIndex == 0) switch
        {
            (CompanionMood.Sleep, true) => SleepFrameA,
            (CompanionMood.Sleep, false) => SleepFrameB,
            (CompanionMood.Focus, true) => FocusFrameA,
            (CompanionMood.Focus, false) => FocusFrameB,
            (CompanionMood.Happy, true) => HappyFrameA,
            (CompanionMood.Happy, false) => HappyFrameB,
            (_, true) => IdleFrameA,
            _ => IdleFrameB
        };

        var furBase = ResolveBrush("IslandTextSecondaryBrush");
        var furHighlight = ResolveBrush("IslandTextPrimaryBrush");
        var furMid = ResolveBrush("IslandTextTertiaryBrush");
        var eyePupil = ResolveBrush("IslandSurfaceBrush");
        var accent = ResolveBrush("IslandAccentBrush");
        var blush = ResolveBrush("IslandWarmCardBrush");
        var cushion = ResolveBrush("IslandBorderBrush");
        var shadow = ResolveBrush("IslandTrackBrush");

        for (var r = 0; r < GridRows; r++)
        {
            var line = r < sprite.Length ? sprite[r] : string.Empty;
            for (var c = 0; c < GridCols; c++)
            {
                var ch = c < line.Length ? line[c] : '.';
                var rect = _pixels[r, c];

                rect.Fill = ch switch
                {
                    'f' => furBase,
                    'h' => furHighlight,
                    's' => furMid,
                    'e' => eyePupil,
                    'w' => furHighlight,
                    'a' => accent,
                    'b' => blush,
                    'c' => cushion,
                    't' => shadow,
                    'z' => furHighlight,
                    _ => _transparentBrush
                };

                rect.Opacity = ch switch
                {
                    '.' => 0.0,
                    'f' => 0.92,
                    'h' => 0.98,
                    's' => 0.85,
                    'e' => 1.0,
                    'w' => 1.0,
                    'a' => 1.0,
                    'b' => 0.9,
                    'c' => 0.85,
                    't' => 0.55,
                    'z' => 0.82,
                    _ => 0.0
                };
            }
        }
    }

    private void MoodButton_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not Button { Tag: string tag }) return;
        if (!Enum.TryParse<CompanionMood>(tag, out var mood)) return;

        _mood = mood;
        _petBurstTicksRemaining = 0;
        _frameIndex = 0;

        MoodBadgeText.Text = mood.ToString();
        ReactionText.Text = GetMoodCaption(mood);
        UpdateMoodButtons();
        RenderCurrentFrame();
    }

    private void PetButton_Click(object sender, RoutedEventArgs e)
    {
        _petCount++;
        PetCountText.Text = _petCount.ToString();
        ReactionText.Text = PetReactions[(_petCount - 1) % PetReactions.Length];
        MoodBadgeText.Text = "Happy";
        _petBurstTicksRemaining = 3;
        _frameIndex = (_frameIndex + 1) % 2;
        RenderCurrentFrame();
    }

    private void NextTipButton_Click(object sender, RoutedEventArgs e)
    {
        _tipIndex = (_tipIndex + 1) % FocusTips.Length;
        TipText.Text = FocusTips[_tipIndex];
    }

    private void UpdateMoodButtons()
    {
        var activeBg = ResolveBrush("IslandAccentBrush");
        var activeFg = ResolveBrush("IslandOnAccentBrush");
        var inactiveBg = ResolveBrush("IslandCardBrush");
        var inactiveFg = ResolveBrush("IslandTextSecondaryBrush");
        var borderBrush = ResolveBrush("IslandBorderBrush");

        StyleMoodButton(MoodIdleButton, _mood == CompanionMood.Idle, activeBg, activeFg, inactiveBg, inactiveFg, borderBrush);
        StyleMoodButton(MoodSleepButton, _mood == CompanionMood.Sleep, activeBg, activeFg, inactiveBg, inactiveFg, borderBrush);
        StyleMoodButton(MoodFocusButton, _mood == CompanionMood.Focus, activeBg, activeFg, inactiveBg, inactiveFg, borderBrush);
        StyleMoodButton(MoodHappyButton, _mood == CompanionMood.Happy, activeBg, activeFg, inactiveBg, inactiveFg, borderBrush);
    }

    private static void StyleMoodButton(
        Button button,
        bool isActive,
        Brush activeBg,
        Brush activeFg,
        Brush inactiveBg,
        Brush inactiveFg,
        Brush borderBrush)
    {
        button.Background = isActive ? activeBg : inactiveBg;
        button.Foreground = isActive ? activeFg : inactiveFg;
        button.BorderBrush = borderBrush;
    }

    private static string GetMoodCaption(CompanionMood mood) => mood switch
    {
        CompanionMood.Sleep => "Curled up for a quiet nap.",
        CompanionMood.Focus => "Keeping watch on your sprint.",
        CompanionMood.Happy => "Purring softly beside your desk.",
        _ => "Ready for a calm session."
    };

    private Brush ResolveBrush(string key)
    {
        if (Resources.TryGetValue(key, out var localObj) && localObj is Brush localBrush)
        {
            return localBrush;
        }

        if (Application.Current?.Resources is { } appRes &&
            appRes.TryGetValue(key, out var appObj) &&
            appObj is Brush appBrush)
        {
            return appBrush;
        }

        return _transparentBrush;
    }
}
