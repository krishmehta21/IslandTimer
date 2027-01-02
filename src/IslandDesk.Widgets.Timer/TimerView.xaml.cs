using System.Collections.ObjectModel;
using System.Diagnostics;
using Microsoft.UI;
using Microsoft.UI.Dispatching;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using Windows.System;

namespace IslandDesk.Widgets.Timer;

public sealed partial class TimerView : UserControl
{
    private static readonly TimeSpan FocusWorkDuration = TimeSpan.FromMinutes(25);
    private static readonly TimeSpan FocusBreakDuration = TimeSpan.FromMinutes(5);

    private readonly Microsoft.UI.Dispatching.DispatcherQueueTimer _tickTimer;
    private readonly ObservableCollection<LapEntry> _laps = new();

    // Timer state
    private TimeSpan _timerTarget = TimeSpan.FromMinutes(25);
    private TimeSpan _timerRemaining = TimeSpan.FromMinutes(25);
    private bool _timerRunning;
    private long _timerLastStamp;

    // Stopwatch state
    private TimeSpan _stopwatchElapsed = TimeSpan.Zero;
    private bool _stopwatchRunning;
    private long _stopwatchLastStamp;

    // Focus/Pomodoro state
    private bool _focusIsBreak;
    private int _focusSession = 1;
    private TimeSpan _focusRemaining = FocusWorkDuration;
    private bool _focusRunning;
    private long _focusLastStamp;

    public TimerView()
    {
        InitializeComponent();
        LapListView.ItemsSource = _laps;

        _tickTimer = DispatcherQueue.CreateTimer();
        _tickTimer.Interval = TimeSpan.FromMilliseconds(33);
        _tickTimer.Tick += OnTick;

        SelectTab("timer");
        RefreshUi();
        UpdateTickTimerState();
    }

    private void UpdateTickTimerState()
    {
        var shouldRun = _timerRunning || _stopwatchRunning || _focusRunning;
        if (shouldRun)
        {
            if (!_tickTimer.IsRunning) _tickTimer.Start();
        }
        else if (_tickTimer.IsRunning)
        {
            _tickTimer.Stop();
        }
    }

    public void RefreshUi()
    {
        TimerReadoutText.Text = DurationParser.FormatCountdown(_timerRemaining);
        TimerPlayPauseButton.Content = _timerRunning ? "Pause" : "Start";

        StopwatchReadoutText.Text = DurationParser.FormatStopwatch(_stopwatchElapsed);
        StopwatchPlayPauseButton.Content = _stopwatchRunning ? "Pause" : "Start";

        FocusPhaseText.Text = _focusIsBreak ? "BREAK · 5M" : "WORK · 25M";
        FocusCycleText.Text = $"Session #{_focusSession}";
        FocusReadoutText.Text = DurationParser.FormatCountdown(_focusRemaining);
        FocusPlayPauseButton.Content = _focusRunning ? "Pause" : "Start";
    }

    private void OnTick(Microsoft.UI.Dispatching.DispatcherQueueTimer sender, object args)
    {
        var now = Stopwatch.GetTimestamp();

        if (_timerRunning)
        {
            var delta = Stopwatch.GetElapsedTime(_timerLastStamp, now);
            _timerLastStamp = now;
            _timerRemaining -= delta;
            if (_timerRemaining <= TimeSpan.Zero)
            {
                _timerRemaining = TimeSpan.Zero;
                _timerRunning = false;
                TimerStatusText.Text = "TIME'S UP";
            }
            TimerReadoutText.Text = DurationParser.FormatCountdown(_timerRemaining);
            TimerPlayPauseButton.Content = _timerRunning ? "Pause" : "Start";
        }

        if (_stopwatchRunning)
        {
            var delta = Stopwatch.GetElapsedTime(_stopwatchLastStamp, now);
            _stopwatchLastStamp = now;
            _stopwatchElapsed += delta;
            StopwatchReadoutText.Text = DurationParser.FormatStopwatch(_stopwatchElapsed);
        }

        if (_focusRunning)
        {
            var delta = Stopwatch.GetElapsedTime(_focusLastStamp, now);
            _focusLastStamp = now;
            _focusRemaining -= delta;
            if (_focusRemaining <= TimeSpan.Zero)
            {
                AdvanceFocusPhase(autoStart: FocusAutoStartCheckBox.IsChecked == true);
            }
            else
            {
                FocusReadoutText.Text = DurationParser.FormatCountdown(_focusRemaining);
            }
        }

        UpdateTickTimerState();
    }

    private void OnTabClick(object sender, RoutedEventArgs e)
    {
        if (sender is FrameworkElement { Tag: string tab })
        {
            SelectTab(tab);
        }
    }

    private void SelectTab(string tab)
    {
        TimerPanel.Visibility = tab == "timer" ? Visibility.Visible : Visibility.Collapsed;
        StopwatchPanel.Visibility = tab == "stopwatch" ? Visibility.Visible : Visibility.Collapsed;
        FocusPanel.Visibility = tab == "focus" ? Visibility.Visible : Visibility.Collapsed;

        StyleTabButton(TimerTabButton, tab == "timer");
        StyleTabButton(StopwatchTabButton, tab == "stopwatch");
        StyleTabButton(FocusTabButton, tab == "focus");
    }

    private void StyleTabButton(Button button, bool isActive)
    {
        if (isActive)
        {
            button.Background = Application.Current.Resources.TryGetValue("IslandActiveRailBrush", out var active) && active is Brush b
                ? b
                : new SolidColorBrush(ColorHelper.FromArgb(0x26, 0xFF, 0xFF, 0xFF));
            button.Foreground = Application.Current.Resources.TryGetValue("IslandTextPrimaryBrush", out var fg) && fg is Brush fb
                ? fb
                : new SolidColorBrush(Colors.White);
        }
        else
        {
            button.Background = new SolidColorBrush(Colors.Transparent);
            button.Foreground = Application.Current.Resources.TryGetValue("IslandTextSecondaryBrush", out var fg) && fg is Brush sb
                ? sb
                : new SolidColorBrush(ColorHelper.FromArgb(0xA6, 0xE2, 0xDC, 0xF0));
        }
    }

    // --- Timer handlers ---
    private void OnDurationInputKeyDown(object sender, KeyRoutedEventArgs e)
    {
        if (e.Key == VirtualKey.Enter)
        {
            ApplyDurationInput();
            e.Handled = true;
        }
    }

    private void OnSetDurationClick(object sender, RoutedEventArgs e) => ApplyDurationInput();

    private void OnPresetClick(object sender, RoutedEventArgs e)
    {
        if (sender is FrameworkElement { Tag: string preset } && DurationParser.TryParse(preset, out var parsed))
        {
            SetTimerDuration(parsed);
        }
    }

    private void ApplyDurationInput()
    {
        if (DurationParser.TryParse(DurationInput.Text, out var parsed))
        {
            SetTimerDuration(parsed);
            DurationInput.Text = string.Empty;
        }
        else
        {
            TimerStatusText.Text = "INVALID FORMAT";
        }
    }

    private void SetTimerDuration(TimeSpan duration)
    {
        _timerRunning = false;
        _timerTarget = duration;
        _timerRemaining = duration;
        TimerStatusText.Text = "READY";
        UpdateTickTimerState();
        RefreshUi();
    }

    private void OnTimerPlayPauseClick(object sender, RoutedEventArgs e)
    {
        if (_timerRemaining <= TimeSpan.Zero)
        {
            _timerRemaining = _timerTarget;
        }

        _timerRunning = !_timerRunning;
        _timerLastStamp = Stopwatch.GetTimestamp();
        TimerStatusText.Text = _timerRunning ? "RUNNING" : "PAUSED";
        UpdateTickTimerState();
        RefreshUi();
    }

    private void OnTimerResetClick(object sender, RoutedEventArgs e)
    {
        _timerRunning = false;
        _timerRemaining = _timerTarget;
        TimerStatusText.Text = "READY";
        UpdateTickTimerState();
        RefreshUi();
    }

    // --- Stopwatch handlers ---
    private void OnStopwatchPlayPauseClick(object sender, RoutedEventArgs e)
    {
        _stopwatchRunning = !_stopwatchRunning;
        _stopwatchLastStamp = Stopwatch.GetTimestamp();
        UpdateTickTimerState();
        RefreshUi();
    }

    private void OnStopwatchLapClick(object sender, RoutedEventArgs e)
    {
        if (_stopwatchElapsed <= TimeSpan.Zero)
        {
            return;
        }

        var lapNumber = _laps.Count + 1;
        _laps.Insert(0, new LapEntry($"Lap {lapNumber}", DurationParser.FormatStopwatch(_stopwatchElapsed)));
    }

    private void OnStopwatchResetClick(object sender, RoutedEventArgs e)
    {
        _stopwatchRunning = false;
        _stopwatchElapsed = TimeSpan.Zero;
        _laps.Clear();
        UpdateTickTimerState();
        RefreshUi();
    }

    // --- Focus / Pomodoro handlers ---
    private void OnFocusPlayPauseClick(object sender, RoutedEventArgs e)
    {
        _focusRunning = !_focusRunning;
        _focusLastStamp = Stopwatch.GetTimestamp();
        UpdateTickTimerState();
        RefreshUi();
    }

    private void OnFocusSkipClick(object sender, RoutedEventArgs e)
    {
        AdvanceFocusPhase(autoStart: false);
    }

    private void OnFocusResetClick(object sender, RoutedEventArgs e)
    {
        _focusRunning = false;
        _focusIsBreak = false;
        _focusSession = 1;
        _focusRemaining = FocusWorkDuration;
        UpdateTickTimerState();
        RefreshUi();
    }

    private void AdvanceFocusPhase(bool autoStart)
    {
        if (_focusIsBreak)
        {
            _focusIsBreak = false;
            _focusSession++;
            _focusRemaining = FocusWorkDuration;
        }
        else
        {
            _focusIsBreak = true;
            _focusRemaining = FocusBreakDuration;
        }

        _focusRunning = autoStart;
        _focusLastStamp = Stopwatch.GetTimestamp();
        UpdateTickTimerState();
        RefreshUi();
    }

    private sealed record LapEntry(string Label, string ElapsedText);
}
