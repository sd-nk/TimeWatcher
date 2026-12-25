using System.Collections.ObjectModel;
using System.Windows;
using System.Windows.Input;
using System.Windows.Threading;
using WorkTracker.App.ViewModels;
using WorkTracker.Core;
using WorkTracker.Core.Services;
using Wpf.Ui.Controls;

namespace WorkTracker.App;

public partial class MiniWindow : FluentWindow
{
    public Loc Loc => App.Loc;
    public ObservableCollection<TaskRowVm> Rows { get; } = new();

    private readonly DispatcherTimer _tick = new() { Interval = TimeSpan.FromSeconds(1) };
    private string _taskName = "";
    private long _runningBaseSec;
    private long _baseTodaySec;
    private DateTime _currentLocalDate = DateTime.Now.Date;

    public MiniWindow()
    {
        InitializeComponent();
        DataContext = this;
        PreviewKeyDown += async (_, e) =>
        {
            if (e.Key == Key.Escape)
            {
                e.Handled = true;
                Close();
            }
            else if (e.Key == Key.Space)
            {
                e.Handled = true;
                await ToggleActiveAsync();
            }
        };

        App.Svc.Timer.Changed += OnTimerChanged;
        App.Loc.LanguageChanged += OnLangChanged;
        App.ThemeChanged += OnThemeChanged;
        _tick.Tick += (_, _) => Tick();
        _tick.Start();
        Closed += (_, _) =>
        {
            _tick.Stop();
            App.Svc.Timer.Changed -= OnTimerChanged;
            App.Loc.LanguageChanged -= OnLangChanged;
            App.ThemeChanged -= OnThemeChanged;
        };

        UpdatePinVisual();
        OnTimerChanged();
        Tick();
    }

    private void OnThemeChanged() => Dispatcher.Invoke(() =>
    {
        foreach (var r in Rows) r.RefreshTheme();
        UpdatePinVisual();
        UpdateVisualState();
    });

    private void UpdatePinVisual()
    {
        var isJa = App.Loc.Language.StartsWith("ja", StringComparison.OrdinalIgnoreCase);
        if (Topmost)
        {
            var accent = (System.Windows.Media.Brush)App.Current.Resources["AccentBlue"];
            var hover = (System.Windows.Media.Brush)App.Current.Resources["AccentBlueHover"];
            PinBtn.Background = accent;
            PinBtn.MouseOverBackground = hover;
            PinBtn.PressedBackground = hover;
            PinIcon.Filled = true;
            PinIcon.Foreground = System.Windows.Media.Brushes.White;
            PinBtn.ToolTip = isJa ? "常に最前面: ON（クリックで解除）" : "Always on top: ON (click to unpin)";
        }
        else
        {
            var hover = (System.Windows.Media.Brush)App.Current.Resources["PillBg"];
            PinBtn.Background = System.Windows.Media.Brushes.Transparent;
            PinBtn.MouseOverBackground = hover;
            PinBtn.PressedBackground = hover;
            PinIcon.Filled = false;
            PinIcon.Foreground = (System.Windows.Media.Brush)App.Current.Resources["InkSecondary"];
            PinBtn.ToolTip = isJa ? "常に最前面: OFF（クリックで固定）" : "Always on top: OFF (click to pin)";
        }
    }

    private void OnTogglePin(object sender, RoutedEventArgs e)
    {
        Topmost = !Topmost;
        UpdatePinVisual();
    }

    private void UpdateVisualState()
    {
        var t = App.Svc.Timer;
        var liveSec = t.IsRunning ? Math.Max(0L, (long)t.Elapsed.TotalSeconds) : 0L;
        ElapsedText.Text = t.IsRunning ? Util.Hms(TimeSpan.FromSeconds(_runningBaseSec + liveSec)) : "00:00:00";
        TodayText.Text = Util.Hm(_baseTodaySec + liveSec);
        TaskText.Text = t.IsRunning ? _taskName : Loc["no_running"];
        ToggleText.Text = t.IsRunning ? Loc["pause"] : Loc["resume"];
        ToggleIcon.Symbol = t.IsRunning ? SymbolRegular.Pause16 : SymbolRegular.Play16;
        StatusDot.Fill = (System.Windows.Media.Brush)App.Current.Resources[t.IsRunning ? "SuccessGreen" : "InkMuted"];

        foreach (var r in Rows)
        {
            if (r.IsRunning && !r.IsEditingElapsed) r.LiveElapsedSeconds = liveSec;
        }
    }

    private void OnLangChanged() => Dispatcher.Invoke(() =>
    {
        UpdatePinVisual();
        UpdateVisualState();
    });

    private async void OnTimerChanged()
    {
        var t = App.Svc.Timer;
        var (tasks, summary) = await Task.Run(async () =>
        {
            var tk = await App.Svc.Tasks.ListAsync();
            var sm = await App.Svc.Reports.GetSummaryAsync();
            return (tk, sm);
        });

        Dispatcher.Invoke(() =>
        {
            var runningId = t.RunningTaskId;
            var liveSec = t.IsRunning ? Math.Max(0L, (long)t.Elapsed.TotalSeconds) : 0L;

            Rows.Clear();
            long bSec = 0;
            string name = "";
            foreach (var item in tasks)
            {
                var row = TaskRowVm.From(item);
                row.IsRunning = item.TaskId == runningId;
                if (row.IsRunning)
                {
                    bSec = item.CompletedSeconds;
                    name = item.TaskName;
                    row.LiveElapsedSeconds = liveSec;
                }
                Rows.Add(row);
            }

            _taskName = name;
            _runningBaseSec = bSec;
            _baseTodaySec = summary.TodaySec;
            UpdateVisualState();
        });
    }

    private void Tick()
    {
        var today = DateTime.Now.Date;
        if (today != _currentLocalDate)
        {
            _currentLocalDate = today;
            OnTimerChanged();
            return;
        }
        UpdateVisualState();
    }

    private async Task ToggleActiveAsync()
    {
        if (App.Svc.Timer.IsRunning)
        {
            await Task.Run(() => App.Svc.Timer.PauseAsync());
        }
        else if (MiniTaskList.SelectedItem is TaskRowVm sel)
        {
            await Task.Run(() => App.Svc.Timer.StartAsync(sel.TaskId));
        }
        else if (Rows.FirstOrDefault() is { } first)
        {
            await Task.Run(() => App.Svc.Timer.StartAsync(first.TaskId));
        }
    }

    private async void OnToggle(object sender, RoutedEventArgs e) => await ToggleActiveAsync();

    private async void OnRowToggle(object sender, RoutedEventArgs e)
    {
        if ((sender as FrameworkElement)?.Tag is not TaskRowVm row) return;
        await Task.Run(async () =>
        {
            if (row.IsRunning) await App.Svc.Timer.PauseAsync();
            else await App.Svc.Timer.StartAsync(row.TaskId);
        });
    }
}
