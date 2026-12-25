using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Globalization;
using System.Runtime.CompilerServices;
using System.Windows;
using System.Windows.Media;
using System.Windows.Threading;
using WorkTracker.Core;
using WorkTracker.Core.Models;
using Wpf.Ui.Controls;

namespace WorkTracker.App.ViewModels;

public sealed class DailyRowVm : INotifyPropertyChanged
{
    public long TaskId { get; init; }
    public string TaskName { get; init; } = "";
    public string? CategoryName { get; init; }
    public string? CategoryColor { get; set; }
    public string? ProjectName { get; init; }
    public string? Remarks { get; init; }
    public bool CanStart { get; init; }
    public long BaseSeconds { get; init; }

    private bool _running;
    public bool IsRunning
    {
        get => _running;
        set
        {
            if (Set(ref _running, value))
            {
                OnPropertyChanged(nameof(ElapsedText));
                OnPropertyChanged(nameof(RowSymbol));
                OnPropertyChanged(nameof(ActionBg));
                OnPropertyChanged(nameof(ActionFg));
            }
        }
    }

    private long _live;
    public long LiveElapsedSeconds
    {
        get => _live;
        set
        {
            if (Set(ref _live, value)) OnPropertyChanged(nameof(ElapsedText));
        }
    }

    public string ElapsedText => Util.Hms(TimeSpan.FromSeconds(BaseSeconds + (IsRunning ? LiveElapsedSeconds : 0)));
    public string CategoryDisplay => string.IsNullOrWhiteSpace(CategoryName) ? "—" : CategoryName;
    public string ProjectDisplay => string.IsNullOrWhiteSpace(ProjectName) ? "—" : ProjectName;
    public string RemarksDisplay => string.IsNullOrWhiteSpace(Remarks) ? "—" : Remarks;

    public SymbolRegular RowSymbol => IsRunning ? SymbolRegular.Pause24 : SymbolRegular.Play24;
    public Brush ActionBg => IsRunning
        ? (Brush)App.Current.Resources["AccentBlue"]
        : (Brush)App.Current.Resources["SoftBlueBg"];
    public Brush ActionFg => IsRunning
        ? Brushes.White
        : (Brush)App.Current.Resources["AccentBlue"];

    private static readonly SolidColorBrush DefaultCategoryBrush = CreateFrozenBrush(0x8A, 0x8A, 0x8A);

    public Brush CategoryBrush
    {
        get
        {
            if (!string.IsNullOrWhiteSpace(CategoryColor) && CategoryColor.StartsWith('#') && CategoryColor.Length == 7
                && byte.TryParse(CategoryColor.AsSpan(1, 2), NumberStyles.HexNumber, null, out var r)
                && byte.TryParse(CategoryColor.AsSpan(3, 2), NumberStyles.HexNumber, null, out var g)
                && byte.TryParse(CategoryColor.AsSpan(5, 2), NumberStyles.HexNumber, null, out var b))
            {
                return CreateFrozenBrush(r, g, b);
            }
            return DefaultCategoryBrush;
        }
    }

    private static SolidColorBrush CreateFrozenBrush(byte r, byte g, byte b)
    {
        var brush = new SolidColorBrush(Color.FromRgb(r, g, b));
        brush.Freeze();
        return brush;
    }

    public void RefreshTheme()
    {
        OnPropertyChanged(nameof(ActionBg));
        OnPropertyChanged(nameof(ActionFg));
    }

    public event PropertyChangedEventHandler? PropertyChanged;
    private bool Set<T>(ref T f, T v, [CallerMemberName] string? n = null)
    {
        if (EqualityComparer<T>.Default.Equals(f, v)) return false;
        f = v;
        OnPropertyChanged(n);
        return true;
    }

    private void OnPropertyChanged(string? n) => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(n));
}

public sealed class DayTabVm : INotifyPropertyChanged
{
    public DateTime Date { get; init; }
    public string DayLabel { get; init; } = "";
    public bool IsSelected { get; init; }
    public Brush Bg { get; init; } = Brushes.Transparent;
    public Brush Border { get; init; } = Brushes.Transparent;
    public Brush LabelFg { get; init; } = Brushes.Gray;
    public Brush ValueFg { get; init; } = Brushes.Black;

    private string _totalText = "";
    public string TotalText
    {
        get => _totalText;
        set
        {
            if (_totalText == value) return;
            _totalText = value;
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(TotalText)));
        }
    }

    public event PropertyChangedEventHandler? PropertyChanged;
}

public sealed class DailyViewModel : INotifyPropertyChanged
{
    public ObservableCollection<DailyRowVm> Rows { get; } = new();
    public ObservableCollection<DayTabVm> Days { get; } = new();

    public DateTime SelectedDate { get; private set; } = DateTime.Today;

    private string _title = "";
    public string Title { get => _title; private set => Set(ref _title, value); }

    private string _dayTotal = "0h 00m";
    public string DayTotalText { get => _dayTotal; private set => Set(ref _dayTotal, value); }

    private string _weekTotal = "0h 00m";
    public string WeekTotalText { get => _weekTotal; private set => Set(ref _weekTotal, value); }

    public Visibility EmptyVisibility => Rows.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
    public string EmptyText => App.Loc["no_entries_day"];

    private readonly Dictionary<DateTime, long> _closedByDay = new();
    private bool _hasRunning;
    private DateTime? _runningDate;
    private DateTime _weekStart;
    private readonly DispatcherTimer _tick = new() { Interval = TimeSpan.FromSeconds(1) };
    private readonly SemaphoreSlim _lock = new(1, 1);

    public DailyViewModel()
    {
        App.Svc.Timer.Changed += () => App.Current.Dispatcher.BeginInvoke(() => _ = LoadAsync());
        App.Loc.LanguageChanged += () => App.Current.Dispatcher.BeginInvoke(() => _ = LoadAsync());
        _tick.Tick += (_, _) => OnTick();
        _tick.Start();
    }

    private void OnTick()
    {
        if (!_hasRunning || !App.Svc.Timer.IsRunning) return;
        ApplyLive(Math.Max(0L, (long)App.Svc.Timer.Elapsed.TotalSeconds));
    }

    private void ApplyLive(long liveSec)
    {
        foreach (var r in Rows)
        {
            if (r.IsRunning) r.LiveElapsedSeconds = liveSec;
        }
        var today = SelectedDate.Date;
        var dayClosed = _closedByDay.GetValueOrDefault(today);
        DayTotalText = Util.Hm(dayClosed + (_runningDate == today ? liveSec : 0));
        var weekClosed = _closedByDay.Values.Sum();
        var runInWeek = _runningDate is DateTime rd && rd >= _weekStart && rd < _weekStart.AddDays(7);
        WeekTotalText = Util.Hm(weekClosed + (runInWeek ? liveSec : 0));
        if (_runningDate is DateTime runDay && runDay >= _weekStart && runDay < _weekStart.AddDays(7))
        {
            var idx = (runDay - _weekStart).Days;
            if (idx >= 0 && idx < Days.Count)
            {
                Days[idx].TotalText = Util.Hm(_closedByDay.GetValueOrDefault(runDay) + liveSec);
            }
        }
    }

    public Task ShiftAsync(int days)
    {
        SelectedDate = SelectedDate.AddDays(days);
        return LoadAsync();
    }

    public Task SelectDateAsync(DateTime date)
    {
        SelectedDate = date.Date;
        return LoadAsync();
    }

    public Task GoTodayAsync()
    {
        SelectedDate = DateTime.Today;
        return LoadAsync();
    }

    public async Task LoadAsync()
    {
        await _lock.WaitAsync();
        try
        {
            var date = SelectedDate.Date;
            _weekStart = date.AddDays(-(((int)date.DayOfWeek + 6) % 7));
            var weekEnd = _weekStart.AddDays(7);
            var dayFrom = date.ToUniversalTime();
            var dayTo = date.AddDays(1).ToUniversalTime();
            var weekFrom = _weekStart.ToUniversalTime();
            var weekTo = weekEnd.ToUniversalTime();

            var (dayEntries, weekEntries, activeIds) = await Task.Run(async () =>
            {
                var d = await App.Svc.History.QueryAsync(dayFrom, dayTo, null);
                var w = await App.Svc.History.QueryAsync(weekFrom, weekTo, null);
                var a = (await App.Svc.Tasks.ListAsync()).Select(t => t.TaskId).ToHashSet();
                return (d, w, a);
            });

            var timer = App.Svc.Timer;
            var liveSec = timer.IsRunning ? Math.Max(0L, (long)timer.Elapsed.TotalSeconds) : 0L;

            _closedByDay.Clear();
            _runningDate = null;
            foreach (var e in weekEntries)
            {
                var local = e.StartTime.AsLocal();
                if (e.EndTime is null)
                {
                    if (_runningDate is null) _runningDate = local.Date;
                    continue;
                }
                var d = local.Date;
                _closedByDay[d] = _closedByDay.GetValueOrDefault(d) + e.DurationSeconds;
            }
            _hasRunning = _runningDate is not null && timer.IsRunning;

            // Fetch category colors once so the dot color matches the main screen.
            var cats = await Task.Run(() => App.Svc.Tasks.CategoriesAsync());
            var colorByName = cats.Where(c => !string.IsNullOrWhiteSpace(c.Name))
                .GroupBy(c => c.Name).ToDictionary(g => g.Key, g => g.First().Color, StringComparer.Ordinal);

            Rows.Clear();
            foreach (var g in dayEntries.GroupBy(e => e.TaskId).OrderBy(g => g.Min(e => e.StartTime)))
            {
                var first = g.First();
                var closed = g.Where(e => e.EndTime is not null).Sum(e => e.DurationSeconds);
                var isRunning = timer.IsRunning && timer.RunningTaskId == first.TaskId;
                string? color = null;
                if (!string.IsNullOrWhiteSpace(first.CategoryName)) colorByName.TryGetValue(first.CategoryName!, out color);
                Rows.Add(new DailyRowVm
                {
                    TaskId = first.TaskId,
                    TaskName = string.IsNullOrWhiteSpace(first.TaskName) ? "—" : first.TaskName,
                    CategoryName = first.CategoryName,
                    CategoryColor = color,
                    ProjectName = first.ProjectName,
                    Remarks = first.Remarks,
                    BaseSeconds = closed,
                    IsRunning = isRunning,
                    LiveElapsedSeconds = isRunning ? liveSec : 0,
                    CanStart = activeIds.Contains(first.TaskId) || isRunning
                });
            }

            var today = date;
            var dayClosedSec = _closedByDay.GetValueOrDefault(today);
            var runInDay = _runningDate == today && _hasRunning;
            DayTotalText = Util.Hm(dayClosedSec + (runInDay ? liveSec : 0));
            var weekClosedSec = _closedByDay.Values.Sum();
            var runInWeek = _runningDate is DateTime rd && rd >= _weekStart && rd < weekEnd && _hasRunning;
            WeekTotalText = Util.Hm(weekClosedSec + (runInWeek ? liveSec : 0));

            BuildDays(date, liveSec);
            BuildTitle(date);

            OnPropertyChanged(nameof(EmptyVisibility));
            OnPropertyChanged(nameof(EmptyText));
            OnPropertyChanged(nameof(SelectedDate));
        }
        finally
        {
            _lock.Release();
        }
    }

    private void BuildDays(DateTime selected, long liveSec)
    {
        Days.Clear();
        var isJa = App.Loc.Language.StartsWith("ja", StringComparison.OrdinalIgnoreCase);
        var labels = isJa
            ? new[] { "月", "火", "水", "木", "金", "土", "日" }
            : new[] { "Mon", "Tue", "Wed", "Thu", "Fri", "Sat", "Sun" };

        var selectedBg = (Brush)App.Current.Resources["AccentBlue"];
        var selectedFg = Brushes.White;
        var idleBg = (Brush)App.Current.Resources["SurfaceSubtleBg"];
        var idleBorder = (Brush)App.Current.Resources["CardBorder"];
        var idleLabel = (Brush)App.Current.Resources["InkSecondary"];
        var idleValue = (Brush)App.Current.Resources["InkPrimary"];

        for (var i = 0; i < 7; i++)
        {
            var day = _weekStart.AddDays(i);
            var sec = _closedByDay.GetValueOrDefault(day);
            if (_hasRunning && _runningDate == day) sec += liveSec;
            var isSel = day == selected.Date;
            Days.Add(new DayTabVm
            {
                Date = day,
                DayLabel = $"{labels[i]} {day.Day}",
                TotalText = Util.Hm(sec),
                IsSelected = isSel,
                Bg = isSel ? selectedBg : idleBg,
                Border = isSel ? selectedBg : idleBorder,
                LabelFg = isSel ? selectedFg : idleLabel,
                ValueFg = isSel ? selectedFg : idleValue
            });
        }
    }

    private void BuildTitle(DateTime date)
    {
        var isJa = App.Loc.Language.StartsWith("ja", StringComparison.OrdinalIgnoreCase);
        var isToday = date == DateTime.Today;
        if (isJa)
        {
            var dow = new[] { "日", "月", "火", "水", "木", "金", "土" }[(int)date.DayOfWeek];
            var text = $"{date:yyyy年M月d日} ({dow})";
            Title = isToday ? $"本日 · {text}" : text;
        }
        else
        {
            var inv = CultureInfo.InvariantCulture;
            var text = isToday
                ? $"Today, {date.ToString("MMMM d, yyyy", inv)}"
                : date.ToString("dddd, MMMM d, yyyy", inv);
            Title = text;
        }
    }

    public event PropertyChangedEventHandler? PropertyChanged;
    private bool Set<T>(ref T f, T v, [CallerMemberName] string? n = null)
    {
        if (EqualityComparer<T>.Default.Equals(f, v)) return false;
        f = v;
        OnPropertyChanged(n);
        return true;
    }

    private void OnPropertyChanged(string? n) => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(n));
}
