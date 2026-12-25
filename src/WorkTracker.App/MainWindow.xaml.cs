using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using Microsoft.Win32;
using WorkTracker.App.ViewModels;
using WorkTracker.Core;
using Wpf.Ui.Controls;

namespace WorkTracker.App;

public partial class MainWindow : FluentWindow
{
    public MainViewModel Vm { get; } = new();
    private bool _isAddingTask;
    private bool _isDailyView;
    private bool _syncingCombos;
    private string? _autoCatName;
    private string? _autoProjName;

    public ColumnLayout CumCols { get; } = ColumnLayout.Create(
        ("Category", 140, 64, 600), ("Task", 240, 90, 900), ("Project", 160, 64, 600),
        ("Planned", 104, 100, 220), ("Elapsed", 102, 92, 220), ("Remarks", 200, 64, 900));

    public ColumnLayout DailyCols { get; } = ColumnLayout.Create(
        ("Category", 165, 64, 600), ("Task", 250, 90, 900), ("Project", 175, 64, 600),
        ("Remarks", 220, 64, 900), ("Elapsed", 92, 80, 220));

    public MainWindow()
    {
        Resources["CumCols"] = CumCols;
        Resources["DailyCols"] = DailyCols;
        InitializeComponent();
        DataContext = this;
        FitToScreen();
        App.Loc.LanguageChanged += () => Dispatcher.Invoke(() =>
        {
            RefreshCombos();
            UpdateLangButtons();
            UpdateViewButtons();
        });
        App.ThemeChanged += () => Dispatcher.Invoke(() =>
        {
            UpdateLangButtons();
            UpdateViewButtons();
            UpdateDeleteButtonState();
            foreach (var r in Vm.Rows) r.RefreshTheme();
            _ = Vm.Daily.LoadAsync();
        });

        PreviewMouseDown += OnWindowPreviewMouseDown;
        PreviewKeyDown += OnWindowPreviewKeyDown;

        Loaded += async (_, _) =>
        {
            UpdateLangButtons();
            UpdateViewButtons();
            UpdateDeleteButtonState();
            await Vm.RefreshAsync();
            RefreshCombos();
            App.Svc.StartBackgroundLoops(Dispatcher);
        };
    }

    private void FitToScreen()
    {
        var wa = SystemParameters.WorkArea;
        if (Width > wa.Width - 24) Width = wa.Width - 24;
        if (Height > wa.Height - 24) Height = wa.Height - 24;
        Left = wa.Left + (wa.Width - Width) / 2;
        Top = wa.Top + (wa.Height - Height) / 2;
    }

    private void UpdateLangButtons()
    {
        var isEn = App.Loc.Language == "en-US";
        var activeBg = (Brush)App.Current.Resources["AccentBlue"];
        var activeHover = (Brush)App.Current.Resources["AccentBlueHover"];
        var activeFg = Brushes.White;
        var idleBg = Brushes.Transparent;
        var idleFg = (Brush)App.Current.Resources["InkSecondary"];

        BtnEn.Background = isEn ? activeBg : idleBg;
        BtnEn.MouseOverBackground = isEn ? activeHover : (Brush)App.Current.Resources["CardBg"];
        BtnEn.Foreground = isEn ? activeFg : idleFg;
        BtnJa.Background = !isEn ? activeBg : idleBg;
        BtnJa.MouseOverBackground = !isEn ? activeHover : (Brush)App.Current.Resources["CardBg"];
        BtnJa.Foreground = !isEn ? activeFg : idleFg;
    }

    private void UpdateViewButtons()
    {
        var activeBg = (Brush)App.Current.Resources["AccentBlue"];
        var activeHover = (Brush)App.Current.Resources["AccentBlueHover"];
        var activeFg = Brushes.White;
        var idleBg = Brushes.Transparent;
        var idleFg = (Brush)App.Current.Resources["InkSecondary"];
        var idleHover = (Brush)App.Current.Resources["CardBg"];

        BtnViewCum.Background = !_isDailyView ? activeBg : idleBg;
        BtnViewCum.MouseOverBackground = !_isDailyView ? activeHover : idleHover;
        BtnViewCum.Foreground = !_isDailyView ? activeFg : idleFg;
        BtnViewDaily.Background = _isDailyView ? activeBg : idleBg;
        BtnViewDaily.MouseOverBackground = _isDailyView ? activeHover : idleHover;
        BtnViewDaily.Foreground = _isDailyView ? activeFg : idleFg;
    }

    private void OnViewCumulative(object sender, RoutedEventArgs e) => SetViewMode(false);
    private void OnViewDaily(object sender, RoutedEventArgs e) => SetViewMode(true);

    private async void SetViewMode(bool daily)
    {
        _isDailyView = daily;
        DailyView.Visibility = daily ? Visibility.Visible : Visibility.Collapsed;
        HeroCard.Visibility = daily ? Visibility.Collapsed : Visibility.Visible;
        EntryCard.Visibility = daily ? Visibility.Collapsed : Visibility.Visible;
        TaskCard.Visibility = daily ? Visibility.Collapsed : Visibility.Visible;
        UpdateViewButtons();
        if (daily) await Vm.Daily.LoadAsync();
        else await Vm.RefreshAsync();
    }

    private void RefreshCombos()
    {
        _syncingCombos = true;
        try
        {
            var catItems = new List<string> { $"({App.Loc["col_category"]})" };
            catItems.AddRange(Vm.Categories.Select(c => c.Name));
            CatBox.ItemsSource = catItems;
            CatBox.SelectedIndex = 0;

            var projItems = new List<string> { $"({App.Loc["col_project"]})" };
            projItems.AddRange(Vm.Projects.Select(p => p.Name));
            ProjBox.ItemsSource = projItems;
            ProjBox.SelectedIndex = 0;
            _autoCatName = null;
            _autoProjName = null;
        }
        finally
        {
            _syncingCombos = false;
        }
    }

    // Selecting a category auto-fills its linked project, and the other way round.
    private void OnCatBoxChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_syncingCombos) return;
        _autoCatName = null;
        if (CatBox.SelectedIndex <= 0) return;
        var name = CatBox.SelectedItem as string;
        var cat = Vm.Categories.FirstOrDefault(c => c.Name == name);
        if (cat is null) return;
        var linked = Vm.Projects.FirstOrDefault(p => p.CategoryId == cat.CategoryId);
        _syncingCombos = true;
        try
        {
            if (linked is not null)
            {
                var idx = ProjBox.Items.Cast<string>().ToList().IndexOf(linked.Name);
                if (idx > 0)
                {
                    ProjBox.SelectedIndex = idx;
                    _autoProjName = linked.Name;
                }
            }
            else if (_autoProjName is not null && (ProjBox.SelectedItem as string) == _autoProjName)
            {
                ProjBox.SelectedIndex = 0;
                _autoProjName = null;
            }
        }
        finally
        {
            _syncingCombos = false;
        }
    }

    private void OnProjBoxChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_syncingCombos) return;
        _autoProjName = null;
        if (ProjBox.SelectedIndex <= 0) return;
        var name = ProjBox.SelectedItem as string;
        var proj = Vm.Projects.FirstOrDefault(p => p.Name == name);
        _syncingCombos = true;
        try
        {
            if (proj?.CategoryId is long cid)
            {
                var cat = Vm.Categories.FirstOrDefault(c => c.CategoryId == cid);
                if (cat is not null)
                {
                    var idx = CatBox.Items.Cast<string>().ToList().IndexOf(cat.Name);
                    if (idx > 0)
                    {
                        CatBox.SelectedIndex = idx;
                        _autoCatName = cat.Name;
                    }
                }
            }
            else if (_autoCatName is not null && (CatBox.SelectedItem as string) == _autoCatName)
            {
                CatBox.SelectedIndex = 0;
                _autoCatName = null;
            }
        }
        finally
        {
            _syncingCombos = false;
        }
    }

    private void UpdateDeleteButtonState()
    {
        var hasSelection = TaskList.SelectedItem is TaskRowVm;
        if (hasSelection)
        {
            var dangerBg = (Brush)App.Current.Resources["DangerBg"];
            var dangerHover = (Brush)App.Current.Resources["DangerHoverBg"];
            BtnDeleteTask.Background = dangerBg;
            BtnDeleteTask.MouseOverBackground = dangerHover;
            BtnDeleteTask.PressedBackground = dangerHover;
            IconDeleteTask.Foreground = Brushes.White;
            TextDeleteTask.Foreground = Brushes.White;
            TextDeleteTask.FontWeight = FontWeights.SemiBold;
        }
        else
        {
            var cardBg = (Brush)App.Current.Resources["CardBg"];
            var pillBg = (Brush)App.Current.Resources["PillBg"];
            BtnDeleteTask.Background = cardBg;
            BtnDeleteTask.MouseOverBackground = pillBg;
            BtnDeleteTask.PressedBackground = pillBg;
            IconDeleteTask.Foreground = (Brush)App.Current.Resources["InkSecondary"];
            TextDeleteTask.Foreground = (Brush)App.Current.Resources["InkPrimary"];
            TextDeleteTask.FontWeight = FontWeights.Normal;
        }
    }

    private void OnTaskSelectionChanged(object sender, SelectionChangedEventArgs e) => UpdateDeleteButtonState();

    private void OnWindowPreviewMouseDown(object sender, MouseButtonEventArgs e)
    {
        var clicked = e.OriginalSource as DependencyObject;

        if (Keyboard.FocusedElement is System.Windows.Controls.TextBox focusedTb)
        {
            var clickedTb = FindAncestor<System.Windows.Controls.TextBox>(clicked);
            if (!ReferenceEquals(clickedTb, focusedTb))
            {
                Keyboard.ClearFocus();
                RootGrid.Focus();
            }
        }

        // Deselect the selected task row when clicking outside table rows (keep selection if clicking Delete button or scrollbar)
        if (TaskList.SelectedItem is not null)
        {
            var inRow = FindAncestor<System.Windows.Controls.ListViewItem>(clicked) is not null;
            var inDeleteBtn = ReferenceEquals(FindAncestor<Wpf.Ui.Controls.Button>(clicked), BtnDeleteTask);
            var inScrollBar = FindAncestor<System.Windows.Controls.Primitives.ScrollBar>(clicked) is not null;
            if (!inRow && !inDeleteBtn && !inScrollBar)
            {
                TaskList.SelectedItem = null;
            }
        }
    }

    private void OnPlannedBoxKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key is Key.Enter or Key.Escape)
        {
            e.Handled = true;
            Keyboard.ClearFocus();
            RootGrid.Focus();
        }
    }

    private async void OnWindowPreviewKeyDown(object sender, KeyEventArgs e)
    {
        // Do not hijack keys while typing in any TextBox or ComboBox
        if (Keyboard.FocusedElement is DependencyObject focused &&
            (FindAncestor<System.Windows.Controls.TextBox>(focused) is not null ||
             FindAncestor<ComboBox>(focused) is not null))
        {
            return;
        }

        if (_isDailyView) return;

        if (e.Key == Key.Down)
        {
            if (Vm.Rows.Count == 0) return;
            var next = TaskList.SelectedIndex < 0 ? 0 : Math.Min(Vm.Rows.Count - 1, TaskList.SelectedIndex + 1);
            TaskList.SelectedIndex = next;
            TaskList.ScrollIntoView(TaskList.SelectedItem);
            e.Handled = true;
        }
        else if (e.Key == Key.Up)
        {
            if (Vm.Rows.Count == 0) return;
            var prev = TaskList.SelectedIndex < 0 ? Vm.Rows.Count - 1 : Math.Max(0, TaskList.SelectedIndex - 1);
            TaskList.SelectedIndex = prev;
            TaskList.ScrollIntoView(TaskList.SelectedItem);
            e.Handled = true;
        }
        else if (e.Key == Key.Delete)
        {
            if (TaskList.SelectedItem is TaskRowVm)
            {
                e.Handled = true;
                await DeleteSelectedTaskAsync();
            }
        }
        else if (e.Key == Key.Space)
        {
            e.Handled = true;
            await ToggleActiveTimerAsync();
        }
        else if (e.Key == Key.Escape)
        {
            if (TaskList.SelectedItem is not null)
            {
                TaskList.SelectedItem = null;
                e.Handled = true;
            }
        }
    }

    private void OnFileMenuClick(object sender, RoutedEventArgs e)
    {
        if (FileMenu is not null)
        {
            FileMenu.PlacementTarget = sender as UIElement;
            FileMenu.Placement = System.Windows.Controls.Primitives.PlacementMode.Bottom;
            FileMenu.VerticalOffset = 4;
            FileMenu.HorizontalOffset = 0;
            FileMenu.IsOpen = true;
        }
    }

    private async void OnBigToggle(object sender, RoutedEventArgs e) => await ToggleActiveTimerAsync();

    private async Task ToggleActiveTimerAsync()
    {
        if (Vm.IsRunning) await Task.Run(() => App.Svc.Timer.PauseAsync());
        else if (Vm.Rows.FirstOrDefault(r => r.IsRunning) is { } run) await Vm.ToggleRowAsync(run);
        else if (TaskList.SelectedItem is TaskRowVm sel) await Vm.ToggleRowAsync(sel);
        else if (Vm.Rows.FirstOrDefault() is { } first) await Vm.ToggleRowAsync(first);
    }

    private async void OnRowToggle(object sender, RoutedEventArgs e)
    {
        if ((sender as FrameworkElement)?.Tag is TaskRowVm row) await Vm.ToggleRowAsync(row);
    }

    private void OnPlannedDec(object sender, RoutedEventArgs e)
    {
        if ((sender as FrameworkElement)?.Tag is TaskRowVm row) row.PlannedMinutesValue = Math.Max(0, row.PlannedMinutesValue - 5);
    }

    private void OnPlannedInc(object sender, RoutedEventArgs e)
    {
        if ((sender as FrameworkElement)?.Tag is TaskRowVm row) row.PlannedMinutesValue += 5;
    }

    private async void OnAddSubmitBtn(object sender, RoutedEventArgs e) => await AddFromEntryRow();

    private async void OnTaskBoxKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter)
        {
            e.Handled = true;
            await AddFromEntryRow();
        }
    }

    private async void OnEditTaskMenu(object sender, RoutedEventArgs e) => await EditSelectedTaskAsync();

    private async void OnResetTaskMenu(object sender, RoutedEventArgs e)
    {
        if (TaskList.SelectedItem is not TaskRowVm row) return;
        if (Dialogs.Confirm(this, App.Loc["reset_task"],
                string.Format(App.Loc["confirm_reset_task"], row.TaskName),
                App.Loc["ok_reset"]))
        {
            await Vm.ResetTaskTodayAsync(row);
        }
    }

    private async void OnResetAll(object sender, RoutedEventArgs e)
    {
        if (Dialogs.Confirm(this, App.Loc["reset_all"],
                App.Loc["confirm_reset_all"],
                App.Loc["ok_reset"]))
        {
            await Vm.ResetAllTodayAsync();
        }
    }

    private async void OnTaskDoubleClick(object sender, MouseButtonEventArgs e)
    {
        if (e.OriginalSource is DependencyObject d && FindAncestor<System.Windows.Controls.Primitives.ButtonBase>(d) is not null)
            return;
        if (e.OriginalSource is DependencyObject t && FindAncestor<System.Windows.Controls.TextBox>(t) is not null)
            return;
        await EditSelectedTaskAsync();
    }

    private static T? FindAncestor<T>(DependencyObject? current) where T : DependencyObject
    {
        while (current is not null)
        {
            if (current is T match) return match;
            current = VisualTreeHelper.GetParent(current);
        }
        return null;
    }

    private async Task EditSelectedTaskAsync()
    {
        if (TaskList.SelectedItem is not TaskRowVm row) return;
        if (await Dialogs.ShowEditTaskAsync(this, row))
        {
            await Vm.RefreshAsync();
        }
    }

    private async Task AddFromEntryRow()
    {
        if (_isAddingTask) return;
        var name = TaskBox.Text?.Trim() ?? "";
        var catIdx = CatBox.SelectedIndex - 1;
        var projIdx = ProjBox.SelectedIndex - 1;
        // Any one of category, task name or project is enough to start tracking.
        if (name.Length == 0 && catIdx < 0 && projIdx < 0) return;
        int? planned = int.TryParse(PlannedBox.Text?.Trim(), out var p) && p > 0 ? p : null;
        var remarks = RemarksBox.Text;

        // Clear inputs and lock button immediately so double-clicks/double-Enter can never duplicate
        _isAddingTask = true;
        BtnAddTask.IsEnabled = false;
        TaskBox.Text = "";
        RemarksBox.Text = "";
        PlannedBox.Text = "";

        try
        {
            await Vm.AddTaskAsync(name, catIdx, projIdx, planned, remarks);
        }
        finally
        {
            _isAddingTask = false;
            BtnAddTask.IsEnabled = true;
        }
    }

    private async void OnDeleteTask(object sender, RoutedEventArgs e) => await DeleteSelectedTaskAsync();

    private async Task DeleteSelectedTaskAsync()
    {
        if (TaskList.SelectedItem is not TaskRowVm row) return;
        if (Dialogs.Confirm(this, App.Loc["delete"], string.Format(App.Loc["confirm_delete_task"], row.TaskName)))
        {
            await Vm.ArchiveRowAsync(row);
            UpdateDeleteButtonState();
        }
    }

    private void OnHistory(object s, RoutedEventArgs e) => new HistoryWindow { Owner = this }.Show();
    private void OnGraph(object s, RoutedEventArgs e) => new GraphWindow { Owner = this }.Show();
    private void OnMini(object s, RoutedEventArgs e) => new MiniWindow().Show();

    private async void OnManageCategories(object s, RoutedEventArgs e)
    {
        Dialogs.ShowCategoriesAndProjects(this, initialTab: 0);
        await Vm.RefreshAsync();
        RefreshCombos();
    }

    private async void OnManageProjects(object s, RoutedEventArgs e)
    {
        Dialogs.ShowCategoriesAndProjects(this, initialTab: 1);
        await Vm.RefreshAsync();
        RefreshCombos();
    }

    private void OnHelp(object s, RoutedEventArgs e) => Dialogs.ShowHelp(this);
    private void OnAbout(object s, RoutedEventArgs e) => Dialogs.ShowAbout(this);

    private async void OnExport(object s, RoutedEventArgs e)
    {
        var dlg = new SaveFileDialog
        {
            FileName = $"WorkTracker_{DateTime.Now:yyyy-MM-dd}.csv",
            Filter = "CSV (*.csv)|*.csv"
        };
        if (dlg.ShowDialog(this) != true) return;
        var path = await App.Svc.Export.ExportCsvAsync(null, null, dlg.FileName);
        Dialogs.ShowInfo(this, App.Loc["export_csv"], string.Format(App.Loc["export_done"], path));
    }

    private void OnBackup(object s, RoutedEventArgs e)
    {
        var dlg = new SaveFileDialog
        {
            Title = App.Loc["backup"],
            FileName = $"WorkTracker_Backup_{DateTime.Now:yyyy-MM-dd_HHmmss}.db",
            Filter = "SQLite DB (*.db)|*.db"
        };
        if (dlg.ShowDialog(this) != true) return;
        try
        {
            var p = App.Svc.Store.BackupTo(dlg.FileName);
            Dialogs.ShowInfo(this, App.Loc["backup"], string.Format(App.Loc["backup_done"], p));
        }
        catch (Exception ex)
        {
            Dialogs.ShowInfo(this, App.Loc["backup"], ex.Message);
        }
    }

    private async void OnRestore(object s, RoutedEventArgs e)
    {
        var dlg = new OpenFileDialog
        {
            Title = App.Loc["restore"],
            Filter = "SQLite DB (*.db)|*.db"
        };
        if (dlg.ShowDialog(this) != true) return;
        try
        {
            // Pause any active in-memory timer before replacing the live DB
            if (App.Svc.Timer.IsRunning)
            {
                App.Svc.Timer.MarkPaused();
            }

            await Task.Run(() =>
            {
                App.Svc.Store.RestoreFrom(dlg.FileName);
                App.Svc.Store.Migrate();
            });

            // Reload live task/summary data immediately
            await Vm.RefreshAsync();
            await Vm.Daily.LoadAsync();
            RefreshCombos();
            UpdateDeleteButtonState();

            Dialogs.ShowInfo(this, App.Loc["restore"], App.Loc["restore_done"]);
        }
        catch (Exception ex)
        {
            Dialogs.ShowInfo(this, App.Loc["restore"], ex.Message);
        }
    }

    private void OnLangEn(object s, RoutedEventArgs e) => SetLang("en-US");
    private void OnLangJa(object s, RoutedEventArgs e) => SetLang("ja-JP");

    private void SetLang(string lang)
    {
        App.Loc.Load(lang, (k, v) => _ = App.Svc.Settings.SetAsync(k, v));
    }

    private void OnToggleTheme(object s, RoutedEventArgs e) => App.ApplyTheme(!App.IsDarkTheme);

    private void OnExit(object s, RoutedEventArgs e) => Close();

    // ----- Daily view handlers -----

    private async void OnDailyPrev(object sender, RoutedEventArgs e) => await Vm.Daily.ShiftAsync(-1);
    private async void OnDailyNext(object sender, RoutedEventArgs e) => await Vm.Daily.ShiftAsync(1);
    private void OnDailyToday(object sender, RoutedEventArgs e)
    {
        // Open a calendar on the currently shown day so the user can jump to any date.
        DailyCalendar.SelectedDate = Vm.Daily.SelectedDate;
        DailyCalendar.DisplayDate = Vm.Daily.SelectedDate;
        DailyCalendarPopup.PlacementTarget = (UIElement)sender;
        DailyCalendarPopup.IsOpen = true;
    }

    private async void OnDailyCalendarSelected(object? sender, SelectionChangedEventArgs e)
    {
        if (DailyCalendar.SelectedDate is not DateTime date) return;
        DailyCalendarPopup.IsOpen = false;
        await Vm.Daily.SelectDateAsync(date);
    }

    private async void OnDayTabClick(object sender, MouseButtonEventArgs e)
    {
        if ((sender as FrameworkElement)?.Tag is DayTabVm day) await Vm.Daily.SelectDateAsync(day.Date);
    }

    private async void OnDailyRowToggle(object sender, RoutedEventArgs e)
    {
        if ((sender as FrameworkElement)?.Tag is not DailyRowVm row) return;
        await Task.Run(async () =>
        {
            if (row.IsRunning) await App.Svc.Timer.PauseAsync();
            else await App.Svc.Timer.StartAsync(row.TaskId);
        });
    }

    private async void OnDailyRowEdit(object sender, RoutedEventArgs e)
    {
        if ((sender as FrameworkElement)?.Tag is not DailyRowVm row) return;
        var item = await Task.Run(() => App.Svc.Tasks.GetAsync(row.TaskId));
        if (item is null) return;
        if (await Dialogs.ShowEditTaskAsync(this, TaskRowVm.From(item)))
        {
            await Vm.Daily.LoadAsync();
            await Vm.RefreshAsync();
        }
    }

    // ----- Manual elapsed editing -----

    private void OnElapsedBoxGotFocus(object sender, RoutedEventArgs e)
    {
        if (sender is System.Windows.Controls.TextBox tb && tb.DataContext is TaskRowVm row)
        {
            row.IsEditingElapsed = true;
            row.ElapsedEditStartText = tb.Text;
            tb.SelectAll();
        }
    }

    private void OnElapsedBoxLostFocus(object sender, RoutedEventArgs e)
    {
        if (sender is System.Windows.Controls.TextBox tb) _ = CommitElapsedAsync(tb);
    }

    private void OnElapsedBoxKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key is Key.Enter or Key.Escape)
        {
            e.Handled = true;
            if (sender is System.Windows.Controls.TextBox tb && e.Key == Key.Escape && tb.DataContext is TaskRowVm row)
            {
                tb.Text = row.ElapsedText;
            }
            Keyboard.ClearFocus();
            RootGrid.Focus();
        }
    }

    private async Task CommitElapsedAsync(System.Windows.Controls.TextBox tb)
    {
        if (tb.DataContext is not TaskRowVm row) return;
        row.IsEditingElapsed = false;
        var text = tb.Text?.Trim() ?? "";
        // Unchanged (or the user only focused the box) -> just restore the live display.
        if (text == row.ElapsedEditStartText || text == row.ElapsedText)
        {
            tb.Text = row.ElapsedText;
            return;
        }
        if (!Util.TryParseElapsed(text, out var seconds))
        {
            tb.Text = row.ElapsedText;
            return;
        }
        await Vm.SetElapsedAsync(row, seconds);
    }
}
