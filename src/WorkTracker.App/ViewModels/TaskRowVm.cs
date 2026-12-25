using System.ComponentModel;
using System.Runtime.CompilerServices;
using System.Windows.Media;
using WorkTracker.Core;
using WorkTracker.Core.Models;
using Wpf.Ui.Controls;

namespace WorkTracker.App.ViewModels;

public sealed class TaskRowVm : INotifyPropertyChanged
{
    public long TaskId { get; init; }
    private string _name = "";
    public string TaskName { get => _name; set => Set(ref _name, value); }
    private string? _cat;
    public string? CategoryName { get => _cat; set => Set(ref _cat, value); }
    private static readonly SolidColorBrush DefaultCategoryBrush = CreateFrozenBrush(0x8A, 0x8A, 0x8A);
    private Brush? _cachedCategoryBrush;
    private string? _catColor;
    public string? CategoryColor
    {
        get => _catColor;
        set
        {
            if (Set(ref _catColor, value))
            {
                _cachedCategoryBrush = null;
                OnPropertyChanged(nameof(CategoryBrush));
            }
        }
    }
    private string? _proj;
    public string? ProjectName { get => _proj; set => Set(ref _proj, value); }

    private int _planned;
    public int PlannedMinutesValue
    {
        get => _planned;
        set
        {
            var clamped = Math.Max(0, value);
            if (Set(ref _planned, clamped))
            {
                _ = App.Svc.Tasks.SetPlannedAsync(TaskId, clamped <= 0 ? null : clamped);
                OnPropertyChanged(nameof(PlannedText));
                OnPropertyChanged(nameof(IsOver));
                OnPropertyChanged(nameof(ElapsedBrush));
            }
        }
    }

    public string PlannedText
    {
        get => _planned <= 0 ? "" : _planned.ToString();
        set
        {
            if (string.IsNullOrWhiteSpace(value)) PlannedMinutesValue = 0;
            else if (int.TryParse(value.Trim(), out var v)) PlannedMinutesValue = v;
        }
    }

    private string? _remarks;
    public string? Remarks
    {
        get => _remarks;
        set
        {
            if (Set(ref _remarks, value))
            {
                _ = App.Svc.Tasks.SetRemarksAsync(TaskId, value);
            }
        }
    }

    private long _completed;
    public long CompletedSeconds { get => _completed; set => Set(ref _completed, value); }

    /// <summary>True while the user is typing in this row's elapsed box (live ticks must not overwrite it).</summary>
    public bool IsEditingElapsed { get; set; }
    /// <summary>Text shown in the elapsed box when editing started, used to detect a real manual change.</summary>
    public string? ElapsedEditStartText { get; set; }

    private bool _running;
    public bool IsRunning
    {
        get => _running;
        set
        {
            if (Set(ref _running, value))
            {
                OnPropertyChanged(nameof(ElapsedText));
                OnPropertyChanged(nameof(IsOver));
                OnPropertyChanged(nameof(ElapsedBrush));
                OnPropertyChanged(nameof(RowSymbol));
                OnPropertyChanged(nameof(ActionBg));
                OnPropertyChanged(nameof(ActionFg));
            }
        }
    }

    public SymbolRegular RowSymbol => IsRunning ? SymbolRegular.Pause24 : SymbolRegular.Play24;
    public Brush ActionBg => IsRunning
        ? (Brush)App.Current.Resources["AccentBlue"]
        : (Brush)App.Current.Resources["SoftBlueBg"];
    public Brush ActionFg => IsRunning
        ? Brushes.White
        : (Brush)App.Current.Resources["AccentBlue"];

    private long _live;
    public long LiveElapsedSeconds
    {
        get => _live;
        set
        {
            if (Set(ref _live, value))
            {
                OnPropertyChanged(nameof(ElapsedText));
                OnPropertyChanged(nameof(IsOver));
                OnPropertyChanged(nameof(ElapsedBrush));
            }
        }
    }

    public string ElapsedText => Util.Hms(TimeSpan.FromSeconds(CompletedSeconds + (IsRunning ? LiveElapsedSeconds : 0)));
    public bool IsOver => PlannedMinutesValue > 0 && (CompletedSeconds + (IsRunning ? LiveElapsedSeconds : 0)) > PlannedMinutesValue * 60;
    public Brush ElapsedBrush => IsOver
        ? (Brush)App.Current.Resources["OverRed"]
        : (Brush)App.Current.Resources["InkPrimary"];

    public Brush CategoryBrush
    {
        get
        {
            if (_cachedCategoryBrush is not null) return _cachedCategoryBrush;
            if (!string.IsNullOrWhiteSpace(CategoryColor) && CategoryColor.StartsWith('#') && CategoryColor.Length == 7
                && byte.TryParse(CategoryColor.AsSpan(1, 2), System.Globalization.NumberStyles.HexNumber, null, out var r)
                && byte.TryParse(CategoryColor.AsSpan(3, 2), System.Globalization.NumberStyles.HexNumber, null, out var g)
                && byte.TryParse(CategoryColor.AsSpan(5, 2), System.Globalization.NumberStyles.HexNumber, null, out var b))
            {
                _cachedCategoryBrush = CreateFrozenBrush(r, g, b);
                return _cachedCategoryBrush;
            }
            _cachedCategoryBrush = DefaultCategoryBrush;
            return _cachedCategoryBrush;
        }
    }

    private static SolidColorBrush CreateFrozenBrush(byte r, byte g, byte b)
    {
        var brush = new SolidColorBrush(Color.FromRgb(r, g, b));
        brush.Freeze();
        return brush;
    }

    public string CategoryDisplay => string.IsNullOrWhiteSpace(CategoryName) ? "—" : CategoryName;
    public string ProjectDisplay => string.IsNullOrWhiteSpace(ProjectName) ? "—" : ProjectName;
    public string RemarksDisplay => string.IsNullOrWhiteSpace(Remarks) ? "—" : Remarks;

    public static TaskRowVm From(TaskItem t) => new()
    {
        TaskId = t.TaskId,
        _name = t.TaskName,
        _cat = t.CategoryName,
        _catColor = t.CategoryColor,
        _proj = t.ProjectName,
        _planned = Math.Max(0, t.PlannedMinutes ?? 0),
        _remarks = t.Remarks,
        _completed = t.CompletedSeconds
    };

    public void RefreshTheme()
    {
        OnPropertyChanged(nameof(ElapsedBrush));
        OnPropertyChanged(nameof(ActionBg));
        OnPropertyChanged(nameof(ActionFg));
    }

    public void RefreshElapsed()
    {
        OnPropertyChanged(nameof(ElapsedText));
        OnPropertyChanged(nameof(IsOver));
        OnPropertyChanged(nameof(ElapsedBrush));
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
