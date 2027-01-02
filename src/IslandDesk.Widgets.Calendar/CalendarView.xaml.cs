using System.Globalization;
using System.Runtime.InteropServices;
using IslandDesk.Theming;
using Microsoft.UI;
using Microsoft.UI.Text;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Documents;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Shapes;
using Windows.Storage.Pickers;
using Windows.System;
using Windows.UI;
using WinRT.Interop;

namespace IslandDesk.Widgets.Calendar;

public sealed partial class CalendarView : UserControl
{
    private static readonly SolidColorBrush TransparentBrush = new(Colors.Transparent);

    private readonly CalendarEventStore _store;
    private readonly List<CalendarEventItem> _events = [];

    private DateOnly _displayMonth;
    private DateOnly _selectedDate;

    public CalendarView(CalendarEventStore store)
    {
        _store = store ?? throw new ArgumentNullException(nameof(store));
        var today = DateOnly.FromDateTime(DateTime.Today);
        _displayMonth = new DateOnly(today.Year, today.Month, 1);
        _selectedDate = today;

        InitializeComponent();
        RefreshFromStore();
    }

    public void RefreshFromStore()
    {
        _events.Clear();
        _events.AddRange(_store.Load());
        RenderCalendar();
        RenderUpcomingEvents();
    }

    private void RenderCalendar()
    {
        var today = DateOnly.FromDateTime(DateTime.Today);
        MonthHeaderText.Text = _displayMonth.ToDateTime(TimeOnly.MinValue).ToString("MMMM yyyy", CultureInfo.InvariantCulture);

        var isCurrentMonth = _displayMonth.Year == today.Year && _displayMonth.Month == today.Month;
        TodayButton.Visibility = isCurrentMonth ? Visibility.Collapsed : Visibility.Visible;

        DayGrid.Children.Clear();

        var firstOfMonth = new DateOnly(_displayMonth.Year, _displayMonth.Month, 1);
        var startOffset = (int)firstOfMonth.DayOfWeek; // Sunday = 0
        var gridStart = firstOfMonth.AddDays(-startOffset);

        var eventDates = _events.Select(e => e.Date).ToHashSet();
        var primaryBrush = ResolveBrush("IslandTextPrimaryBrush", new SolidColorBrush(Colors.White));
        var secondaryBrush = ResolveBrush("IslandTextSecondaryBrush", new SolidColorBrush(Color.FromArgb(0xA6, 0xE2, 0xDC, 0xF0)));
        var accentBrush = ResolveBrush("IslandAccentBrush", new SolidColorBrush(Color.FromArgb(0xFF, 0xFF, 0x7A, 0x59)));
        var onAccentBrush = ResolveBrush("IslandOnAccentBrush", new SolidColorBrush(Colors.White));
        var selectedCellBrush = ResolveBrush("IslandActiveRailBrush", new SolidColorBrush(Color.FromArgb(0x26, 0xFF, 0xFF, 0xFF)));
        var borderBrush = ResolveBrush("IslandBorderBrush", new SolidColorBrush(Color.FromArgb(0x28, 0xFF, 0xFF, 0xFF)));

        for (var idx = 0; idx < 42; idx++)
        {
            var date = gridStart.AddDays(idx);
            var isInMonth = date.Month == _displayMonth.Month && date.Year == _displayMonth.Year;
            var isToday = date == today;
            var isSelected = date == _selectedDate;
            var hasEvent = eventDates.Contains(date);

            var button = new Button
            {
                Padding = new Thickness(0),
                Margin = new Thickness(1),
                HorizontalAlignment = HorizontalAlignment.Stretch,
                VerticalAlignment = VerticalAlignment.Stretch,
                HorizontalContentAlignment = HorizontalAlignment.Center,
                VerticalContentAlignment = VerticalAlignment.Center,
                Background = TransparentBrush,
                BorderThickness = new Thickness(0),
                CornerRadius = new CornerRadius(10),
                Tag = date
            };
            button.Click += DayCell_Click;

            var cellStack = new StackPanel
            {
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center,
                Spacing = 2
            };

            var circle = new Border
            {
                Width = 24,
                Height = 24,
                CornerRadius = new CornerRadius(12),
                Background = isToday ? accentBrush : (isSelected ? selectedCellBrush : TransparentBrush),
                BorderBrush = isSelected && !isToday ? borderBrush : TransparentBrush,
                BorderThickness = new Thickness(isSelected && !isToday ? 1 : 0)
            };

            var dayText = new TextBlock
            {
                Text = date.Day.ToString(CultureInfo.InvariantCulture),
                FontSize = 11,
                FontWeight = isToday || isSelected ? FontWeights.SemiBold : FontWeights.Normal,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center,
                Foreground = isToday ? onAccentBrush : (isInMonth ? primaryBrush : secondaryBrush),
                Opacity = isInMonth || isToday ? 1.0 : 0.35
            };
            Typography.SetNumeralAlignment(dayText, FontNumeralAlignment.Tabular);
            circle.Child = dayText;
            cellStack.Children.Add(circle);

            var dot = new Ellipse
            {
                Width = 4,
                Height = 4,
                HorizontalAlignment = HorizontalAlignment.Center,
                Fill = isToday ? onAccentBrush : accentBrush,
                Opacity = hasEvent ? (isInMonth ? 1.0 : 0.4) : 0.0
            };
            cellStack.Children.Add(dot);

            button.Content = cellStack;
            Grid.SetRow(button, idx / 7);
            Grid.SetColumn(button, idx % 7);
            DayGrid.Children.Add(button);
        }
    }

    private void RenderUpcomingEvents()
    {
        EventsListPanel.Children.Clear();

        var today = DateOnly.FromDateTime(DateTime.Today);
        var filterStart = _selectedDate >= today ? _selectedDate : today;
        var upcoming = _events
            .Where(e => e.Date >= filterStart)
            .OrderBy(e => e.Date)
            .ThenBy(e => e.StartTime)
            .Take(8)
            .ToList();

        UpNextHeaderText.Text = _selectedDate == today
            ? "UP NEXT"
            : $"UP NEXT · {_selectedDate.ToDateTime(TimeOnly.MinValue).ToString("MMM d", CultureInfo.InvariantCulture).ToUpperInvariant()}";

        if (upcoming.Count == 0)
        {
            EmptyEventsText.Visibility = Visibility.Visible;
            return;
        }

        EmptyEventsText.Visibility = Visibility.Collapsed;

        var primaryBrush = ResolveBrush("IslandTextPrimaryBrush", new SolidColorBrush(Colors.White));
        var secondaryBrush = ResolveBrush("IslandTextSecondaryBrush", new SolidColorBrush(Color.FromArgb(0xA6, 0xE2, 0xDC, 0xF0)));
        var accentBrush = ResolveBrush("IslandAccentBrush", new SolidColorBrush(Color.FromArgb(0xFF, 0xFF, 0x7A, 0x59)));
        var onAccentBrush = ResolveBrush("IslandOnAccentBrush", new SolidColorBrush(Colors.White));
        var cardBrush = ResolveBrush("IslandSubtleBrush", new SolidColorBrush(Color.FromArgb(0x18, 0xFF, 0xFF, 0xFF)));
        var borderBrush = ResolveBrush("IslandBorderBrush", new SolidColorBrush(Color.FromArgb(0x28, 0xFF, 0xFF, 0xFF)));

        foreach (var item in upcoming)
        {
            var card = new Border
            {
                Background = cardBrush,
                BorderBrush = borderBrush,
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(12),
                Padding = new Thickness(10, 8, 10, 8)
            };

            var row = new Grid { ColumnSpacing = 10 };
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            var rule = new Border
            {
                Width = 3,
                CornerRadius = new CornerRadius(1.5),
                Background = new SolidColorBrush(ThemeService.ParseColor(item.AccentHex)),
                VerticalAlignment = VerticalAlignment.Stretch
            };
            Grid.SetColumn(rule, 0);
            row.Children.Add(rule);

            var details = new StackPanel { Spacing = 2, VerticalAlignment = VerticalAlignment.Center };
            details.Children.Add(new TextBlock
            {
                Text = item.Title,
                FontSize = 12,
                FontWeight = FontWeights.SemiBold,
                Foreground = primaryBrush,
                TextTrimming = TextTrimming.CharacterEllipsis,
                MaxLines = 1
            });

            var dateLabel = item.Date == today
                ? "Today"
                : item.Date == today.AddDays(1)
                    ? "Tomorrow"
                    : item.Date.ToDateTime(TimeOnly.MinValue).ToString("MMM d", CultureInfo.InvariantCulture);

            var timeLabel = item.EndTime.HasValue
                ? $"{item.StartTime:HH:mm}–{item.EndTime.Value:HH:mm}"
                : $"{item.StartTime:HH:mm}";

            var metaText = new TextBlock
            {
                Text = $"{dateLabel} · {timeLabel}",
                FontSize = 11,
                Foreground = secondaryBrush
            };
            Typography.SetNumeralAlignment(metaText, FontNumeralAlignment.Tabular);
            details.Children.Add(metaText);

            Grid.SetColumn(details, 1);
            row.Children.Add(details);

            var actions = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                Spacing = 6,
                VerticalAlignment = VerticalAlignment.Center
            };

            if (!string.IsNullOrWhiteSpace(item.MeetingUrl))
            {
                var joinBtn = new Button
                {
                    Content = CalendarEventStore.GetMeetingProviderLabel(item.MeetingUrl),
                    Padding = new Thickness(9, 4, 9, 4),
                    CornerRadius = new CornerRadius(11),
                    Background = accentBrush,
                    BorderThickness = new Thickness(0),
                    Foreground = onAccentBrush,
                    FontSize = 11,
                    FontWeight = FontWeights.SemiBold,
                    Tag = item.MeetingUrl
                };
                joinBtn.Click += JoinMeetingButton_Click;
                actions.Children.Add(joinBtn);
            }

            var deleteBtn = new Button
            {
                Width = 24,
                Height = 24,
                Padding = new Thickness(0),
                CornerRadius = new CornerRadius(12),
                Background = TransparentBrush,
                BorderThickness = new Thickness(0),
                Tag = item.Id,
                Content = new FontIcon
                {
                    Glyph = "\uE711",
                    FontSize = 10,
                    Foreground = secondaryBrush
                }
            };
            ToolTipService.SetToolTip(deleteBtn, "Remove event");
            deleteBtn.Click += DeleteEventButton_Click;
            actions.Children.Add(deleteBtn);

            Grid.SetColumn(actions, 2);
            row.Children.Add(actions);

            card.Child = row;
            EventsListPanel.Children.Add(card);
        }
    }

    private void DayCell_Click(object sender, RoutedEventArgs e)
    {
        if (sender is Button { Tag: DateOnly date })
        {
            _selectedDate = date;
            if (date.Month != _displayMonth.Month || date.Year != _displayMonth.Year)
            {
                _displayMonth = new DateOnly(date.Year, date.Month, 1);
            }

            if (AddEventPanel.Visibility == Visibility.Visible)
            {
                EventDateBox.Text = _selectedDate.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
            }

            RenderCalendar();
            RenderUpcomingEvents();
        }
    }

    private void PrevMonthButton_Click(object sender, RoutedEventArgs e)
    {
        _displayMonth = _displayMonth.AddMonths(-1);
        RenderCalendar();
    }

    private void NextMonthButton_Click(object sender, RoutedEventArgs e)
    {
        _displayMonth = _displayMonth.AddMonths(1);
        RenderCalendar();
    }

    private void TodayButton_Click(object sender, RoutedEventArgs e)
    {
        var today = DateOnly.FromDateTime(DateTime.Today);
        _displayMonth = new DateOnly(today.Year, today.Month, 1);
        _selectedDate = today;
        RenderCalendar();
        RenderUpcomingEvents();
    }

    private void ToggleAddButton_Click(object sender, RoutedEventArgs e)
    {
        var show = AddEventPanel.Visibility != Visibility.Visible;
        AddEventPanel.Visibility = show ? Visibility.Visible : Visibility.Collapsed;
        if (show)
        {
            EventTitleBox.Text = string.Empty;
            EventDateBox.Text = _selectedDate.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
            EventTimeBox.Text = DateTime.Now.AddHours(1).ToString("HH:00", CultureInfo.InvariantCulture);
            EventLinkBox.Text = string.Empty;
            EventTitleBox.Focus(FocusState.Programmatic);
        }
    }

    private void CancelAddButton_Click(object sender, RoutedEventArgs e)
    {
        AddEventPanel.Visibility = Visibility.Collapsed;
    }

    private void SaveEventButton_Click(object sender, RoutedEventArgs e)
    {
        var title = EventTitleBox.Text.Trim();
        if (string.IsNullOrWhiteSpace(title))
        {
            return;
        }

        if (!DateOnly.TryParseExact(EventDateBox.Text.Trim(), "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var date))
        {
            date = _selectedDate;
        }

        if (!TimeOnly.TryParse(EventTimeBox.Text.Trim(), CultureInfo.InvariantCulture, DateTimeStyles.None, out var time))
        {
            time = new TimeOnly(9, 0);
        }

        var link = CalendarEventStore.DetectMeetingLink(EventLinkBox.Text, title);
        var newItem = new CalendarEventItem(
            Guid.NewGuid(),
            title,
            date,
            time,
            null,
            link);

        _events.Add(newItem);
        _store.Save(_events);

        AddEventPanel.Visibility = Visibility.Collapsed;
        _selectedDate = date;
        _displayMonth = new DateOnly(date.Year, date.Month, 1);
        RenderCalendar();
        RenderUpcomingEvents();
    }

    private async void ImportIcsButton_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            var picker = new FileOpenPicker();
            picker.FileTypeFilter.Add(".ics");
            var hwnd = GetActiveWindow();
            if (hwnd != IntPtr.Zero)
            {
                InitializeWithWindow.Initialize(picker, hwnd);
            }

            var file = await picker.PickSingleFileAsync();
            if (file is null)
            {
                return;
            }

            var content = await File.ReadAllTextAsync(file.Path);
            var imported = CalendarEventStore.ParseIcs(content);
            if (imported.Count > 0)
            {
                _events.AddRange(imported);
                _store.Save(_events);
                RenderCalendar();
                RenderUpcomingEvents();
            }
        }
        catch
        {
            // Ignore file picker cancellation or IO errors.
        }
    }

    private async void JoinMeetingButton_Click(object sender, RoutedEventArgs e)
    {
        if (sender is Button { Tag: string url } && Uri.TryCreate(url, UriKind.Absolute, out var uri))
        {
            try
            {
                await Launcher.LaunchUriAsync(uri);
            }
            catch
            {
                // Ignore launcher failures.
            }
        }
    }

    private void DeleteEventButton_Click(object sender, RoutedEventArgs e)
    {
        if (sender is Button { Tag: Guid id })
        {
            _events.RemoveAll(ev => ev.Id == id);
            _store.Save(_events);
            RenderCalendar();
            RenderUpcomingEvents();
        }
    }

    private static Brush ResolveBrush(string key, Brush fallback)
    {
        if (Application.Current?.Resources.TryGetValue(key, out var value) == true && value is Brush brush)
        {
            return brush;
        }

        return fallback;
    }

    [DllImport("user32.dll")]
    private static extern IntPtr GetActiveWindow();
}
