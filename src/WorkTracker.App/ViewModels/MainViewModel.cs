using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Runtime.CompilerServices;
using System.Windows.Media;
using System.Windows.Threading;
using WorkTracker.Core;
using WorkTracker.Core.Models;
using WorkTracker.Core.Services;
using Wpf.Ui.Controls;

namespace WorkTracker.App.ViewModels;

public sealed class MainViewModel : INotifyPropertyChanged
{
    public ObservableCollection<TaskRowVm> Rows { get; } = new();
    public DailyViewModel Daily { get; } = new();
    public Loc Loc => App.Loc;

    private string _stopwatch = "00:00:00";
    public string StopwatchText { get => _stopwatch; set => Set(ref _stopwatch, value); }
    private string _currentTask = "";
    public string CurrentTaskName { get => _currentTask; set => Set(ref _currentTask, value); }
    private bool _isRunning;
    public bool IsRunning
    {
        get => _isRunning;
        set
        {
            if (Set(ref _isRunning, value))
            {
                OnPropertyChanged(nameof(BigSymbol));
                OnPropertyChanged(nameof(StatusColor));
            }
        }
    }

    private static readonly SolidColorBrush RunningBrush = CreateFrozen(0x0F, 0x7B, 0x0F);
    private static readonly SolidColorBrush IdleBrush = CreateFrozen(0x8A, 0x8A, 0x8A);

    public SymbolRegular BigSymbol => IsRunning ? SymbolRegular.Pause24 : SymbolRegular.Play24;
    public Brush StatusColor => IsRunning ? RunningBrush : IdleBrush;

    private static SolidColorBrush CreateFrozen(byte r, byte g, byte b)
    {
        var bsh = new SolidColorBrush(Color.FromRgb(r, g, b));
        bsh.Freeze();
        return bsh;
    }

    private string _todayTotal = "0h 00m";
    public string TodayTotal { get => _todayTotal; set => Set(ref _todayTotal, value); }
    private string _weekTotal = "0h 00m";
    public string WeekTotal { get => _weekTotal; set => Set(ref _weekTotal, value); }
    private string _monthTotal = "0h 00m";
    public string MonthTotal { get => _monthTotal; set => Set(ref _monthTotal, value); }
    private string _clock = "";
    public string Clock { get => _clock; set => Set(ref _clock, value); }

    public List<Category> Categories { get; private set; } = new();
    public List<Project> Projects { get; private set; } = new();
    public List<string> Suggestions { get; private set; } = new();

    private long _baseTodaySec;
    private long _baseWeekSec;
    private long _baseMonthSec;
    private long _runningBaseSec;
    private DateTime _currentLocalDate = DateTime.Now.Date;
    private bool _rollingOver;

    private readonly DispatcherTimer _tick = new() { Interval = TimeSpan.FromSeconds(1) };
    private readonly SemaphoreSlim _refreshLock = new(1, 1);

    public MainViewModel()
    {
        App.Svc.Timer.Changed += () => App.Current.Dispatcher.BeginInvoke(() => _ = RefreshAsync());
        App.Loc.LanguageChanged += () => App.Current.Dispatcher.BeginInvoke(() =>
        {
            if (!IsRunning) CurrentTaskName = App.Loc["no_running"];
        });
        _tick.Tick += (_, _) => Tick();
        _tick.Start();
        Tick();
    }

    private void Tick()
    {
        var now = DateTime.Now;
        Clock = now.ToString("yyyy-MM-dd  HH:mm:ss");

        if (now.Date != _currentLocalDate && !_rollingOver)
        {
            _currentLocalDate = now.Date;
            _ = HandleMidnightRolloverAsync();
            return;
        }

        var t = App.Svc.Timer;
        if (t.IsRunning)
        {
            var liveSec = Math.Max(0L, (long)t.Elapsed.TotalSeconds);
            StopwatchText = Util.Hms(TimeSpan.FromSeconds(_runningBaseSec + liveSec));
            TodayTotal = Util.Hm(_baseTodaySec + liveSec);
            WeekTotal = Util.Hm(_baseWeekSec + liveSec);
            MonthTotal = Util.Hm(_baseMonthSec + liveSec);
            foreach (var r in Rows)
            {
                if (r.IsRunning && !r.IsEditingElapsed) r.LiveElapsedSeconds = liveSec;
            }
        }
        else
        {
            StopwatchText = "00:00:00";
        }
    }

    private async Task HandleMidnightRolloverAsync()
    {
        _rollingOver = true;
        try
        {
            await Task.Run(() => App.Svc.Timer.RolloverIfMidnightAsync());
            await RefreshAsync();
        }
        finally
        {
            _rollingOver = false;
        }
    }

    public async Task RefreshAsync()
    {
        await _refreshLock.WaitAsync();
        try
        {
            var (cats, projs, suggs, tasks, summary) = await Task.Run(async () =>
            {
                var c = await App.Svc.Tasks.CategoriesAsync();
                var p = await App.Svc.Tasks.ProjectsAsync();
                var sg = await App.Svc.Tasks.SuggestionsAsync();
                var tk = await App.Svc.Tasks.ListAsync();
                var sm = await App.Svc.Reports.GetSummaryAsync();
                return (c, p, sg, tk, sm);
            });

            Categories = cats;
            Projects = projs;
            Suggestions = suggs;
            var runningId = App.Svc.Timer.RunningTaskId;
            var liveSec = App.Svc.Timer.IsRunning ? Math.Max(0L, (long)App.Svc.Timer.Elapsed.TotalSeconds) : 0L;

            Rows.Clear();
            long runningBase = 0;
            foreach (var t in tasks)
            {
                var row = TaskRowVm.From(t);
                row.IsRunning = t.TaskId == runningId;
                if (row.IsRunning)
                {
                    runningBase = t.CompletedSeconds;
                    row.LiveElapsedSeconds = liveSec;
                }
                Rows.Add(row);
            }

            _runningBaseSec = runningBase;
            _baseTodaySec = summary.TodaySec;
            _baseWeekSec = summary.WeekSec;
            _baseMonthSec = summary.MonthSec;

            var cur = tasks.FirstOrDefault(t => t.TaskId == runningId);
            CurrentTaskName = cur?.TaskName ?? App.Loc["no_running"];
            IsRunning = App.Svc.Timer.IsRunning;

            StopwatchText = IsRunning ? Util.Hms(TimeSpan.FromSeconds(_runningBaseSec + liveSec)) : "00:00:00";
            TodayTotal = Util.Hm(_baseTodaySec + liveSec);
            WeekTotal = Util.Hm(_baseWeekSec + liveSec);
            MonthTotal = Util.Hm(_baseMonthSec + liveSec);
        }
        finally
        {
            _refreshLock.Release();
        }
    }

    public async Task ToggleRowAsync(TaskRowVm row)
    {
        await Task.Run(async () =>
        {
            if (row.IsRunning) await App.Svc.Timer.PauseAsync();
            else await App.Svc.Timer.StartAsync(row.TaskId);
        });
    }

    public async Task AddTaskAsync(string name, int catIdx, int projIdx, int? planned, string? remarks)
    {
        var catObj = catIdx >= 0 && catIdx < Categories.Count ? Categories[catIdx] : null;
        var projObj = projIdx >= 0 && projIdx < Projects.Count ? Projects[projIdx] : null;
        // Any one of category, task name or project is enough to start tracking.
        var trimmedName = name?.Trim() ?? "";
        if (trimmedName.Length == 0) trimmedName = projObj?.Name ?? catObj?.Name ?? "";
        if (trimmedName.Length == 0) return;
        long? cat = catObj?.CategoryId;
        long? prj = projObj?.ProjectId;
        var trimmedRemarks = string.IsNullOrWhiteSpace(remarks) ? null : remarks.Trim();

        // Optimistically show the new task immediately at the top of the list
        foreach (var r in Rows) r.IsRunning = false;
        var optimistic = TaskRowVm.From(new TaskItem
        {
            TaskId = -1,
            TaskName = trimmedName,
            CategoryId = cat,
            CategoryName = catObj?.Name,
            CategoryColor = catObj?.Color,
            ProjectId = prj,
            ProjectName = projObj?.Name,
            PlannedMinutes = planned,
            Remarks = trimmedRemarks,
            CompletedSeconds = 0
        });
        optimistic.IsRunning = true;
        Rows.Insert(0, optimistic);
        CurrentTaskName = trimmedName;
        IsRunning = true;
        _runningBaseSec = 0;
        StopwatchText = "00:00:00";

        await Task.Run(async () =>
        {
            var task = await App.Svc.Tasks.CreateAsync(trimmedName, cat, prj, planned, trimmedRemarks);
            await App.Svc.Timer.StartAsync(task.TaskId);
        });
    }

    /// <summary>Manually replaces today's elapsed time for one task.</summary>
    public async Task SetElapsedAsync(TaskRowVm row, long seconds)
    {
        await Task.Run(async () =>
        {
            if (row.IsRunning) await App.Svc.Timer.PauseAsync();
            await App.Svc.History.SetTaskElapsedForDayAsync(row.TaskId, DateTime.Today, seconds);
        });
        await RefreshAsync();
    }

    public async Task ArchiveRowAsync(TaskRowVm row)
    {
        await Task.Run(async () =>
        {
            if (row.IsRunning) await App.Svc.Timer.PauseAsync();
            await App.Svc.Tasks.ArchiveAsync(row.TaskId);
        });
        await RefreshAsync();
    }

    public async Task ResetTaskTodayAsync(TaskRowVm row)
    {
        var todayStartUtc = DateTime.Now.Date.ToUniversalTime();
        var todayEndUtc = DateTime.Now.Date.AddDays(1).ToUniversalTime();
        await Task.Run(async () =>
        {
            if (row.IsRunning) await App.Svc.Timer.PauseAsync();
            await App.Svc.History.DeleteForRangeAsync(todayStartUtc, todayEndUtc, row.TaskId);
        });
        await RefreshAsync();
    }

    public async Task ResetAllTodayAsync()
    {
        var todayStartUtc = DateTime.Now.Date.ToUniversalTime();
        var todayEndUtc = DateTime.Now.Date.AddDays(1).ToUniversalTime();
        await Task.Run(async () =>
        {
            if (App.Svc.Timer.IsRunning) await App.Svc.Timer.PauseAsync();
            await App.Svc.History.DeleteForRangeAsync(todayStartUtc, todayEndUtc);
        });
        await RefreshAsync();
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
