using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Input;
using System.Windows.Media;
using WorkTracker.App.ViewModels;
using WorkTracker.Core.Services;
using Wpf.Ui.Controls;

namespace WorkTracker.App;

public partial class HistoryWindow : FluentWindow
{
    private enum Filter { Today, Yesterday, Week, Month, All, Custom }
    public Loc Loc => App.Loc;
    private bool _ready;
    private int _loadVersion;

    public ColumnLayout HistoryCols { get; } = ColumnLayout.Create(
        ("Date", 92, 76, 220), ("Start", 58, 48, 120), ("End", 58, 48, 120),
        ("Category", 115, 64, 500), ("Task", 175, 90, 800), ("Project", 125, 64, 500),
        ("Planned", 66, 56, 140), ("Actual", 72, 60, 140), ("Remarks", 150, 64, 800));

    public HistoryWindow()
    {
        Resources["HistoryCols"] = HistoryCols;
        InitializeComponent();
        DataContext = this;
        FitToScreen();
        RebuildFilters();
        App.Loc.LanguageChanged += OnLangChanged;
        Closing += (_, _) =>
        {
            if (Owner is not null)
            {
                if (Owner.WindowState == WindowState.Minimized) Owner.WindowState = WindowState.Normal;
                Owner.Activate();
            }
        };
        Closed += (_, _) => App.Loc.LanguageChanged -= OnLangChanged;
        Loaded += async (_, _) =>
        {
            _ready = true;
            await LoadAsync();
        };
    }

    private void OnLangChanged() => Dispatcher.Invoke(RebuildFilters);

    private void FitToScreen()
    {
        var wa = SystemParameters.WorkArea;
        if (Width > wa.Width - 40) Width = wa.Width - 40;
        if (Height > wa.Height - 40) Height = wa.Height - 40;
    }

    private void RebuildFilters()
    {
        var idx = FilterBox.SelectedIndex;
        FilterBox.ItemsSource = new[]
        {
            Loc["filter_today"], Loc["filter_yesterday"], Loc["filter_week"],
            Loc["filter_month"], Loc["filter_all"], Loc["filter_custom"]
        };
        // Default to All Time so past days (yesterday and older) are always visible.
        FilterBox.SelectedIndex = idx < 0 ? (int)Filter.All : idx;
    }

    private (DateTime? f, DateTime? t) Range()
    {
        var now = DateTime.Now;
        return (Filter)FilterBox.SelectedIndex switch
        {
            Filter.Today => (now.Date.ToUniversalTime(), now.Date.AddDays(1).ToUniversalTime()),
            Filter.Yesterday => (now.Date.AddDays(-1).ToUniversalTime(), now.Date.ToUniversalTime()),
            Filter.Week => (now.Date.AddDays(-((int)now.DayOfWeek + 6) % 7).ToUniversalTime(), now.Date.AddDays(1).ToUniversalTime()),
            Filter.Month => (new DateTime(now.Year, now.Month, 1).ToUniversalTime(), new DateTime(now.Year, now.Month, 1).AddMonths(1).ToUniversalTime()),
            Filter.All => (null, null),
            _ => ((FromDate.SelectedDate ?? now.Date).ToUniversalTime(), (ToDate.SelectedDate ?? now.Date).AddDays(1).ToUniversalTime())
        };
    }

    private async Task LoadAsync()
    {
        if (!_ready || FilterBox.SelectedIndex < 0) return;
        var version = ++_loadVersion;
        try
        {
            var (f, t) = Range();
            var q = string.IsNullOrWhiteSpace(SearchBox.Text) ? null : SearchBox.Text;
            var rows = await Task.Run(() => App.Svc.History.QueryAsync(f, t, q));
            if (version != _loadVersion) return; // a newer filter/query won
            var vms = rows.Select(HistoryRowVm.From).ToList();
            var view = CollectionViewSource.GetDefaultView(vms);
            view.GroupDescriptions.Clear();
            view.GroupDescriptions.Add(new PropertyGroupDescription(nameof(HistoryRowVm.DateGroup)));
            Grid1.ItemsSource = view;
        }
        catch (Exception ex)
        {
            Dialogs.ShowInfo(this, Loc["history"], ex.Message);
        }
    }

    private async void OnFilter(object s, SelectionChangedEventArgs e)
    {
        if (!_ready || FilterBox.SelectedIndex < 0) return;
        var custom = FilterBox.SelectedIndex == (int)Filter.Custom;
        if (custom)
        {
            if (FromDate.SelectedDate is null) FromDate.SelectedDate = DateTime.Today.AddDays(-7);
            if (ToDate.SelectedDate is null) ToDate.SelectedDate = DateTime.Today;
        }
        CustomRangePanel.Visibility = custom ? Visibility.Visible : Visibility.Collapsed;
        await LoadAsync();
    }

    private async void OnDateRangeChanged(object? s, SelectionChangedEventArgs e) => await LoadAsync();
    private async void OnSearch(object s, TextChangedEventArgs e) => await LoadAsync();

    private async void OnDelete(object s, RoutedEventArgs e)
    {
        try
        {
            var ids = Grid1.SelectedItems.Cast<HistoryRowVm>().Select(x => x.EntryId).ToList();
            if (ids.Count == 0) return;
            if (Dialogs.Confirm(this, Loc["ok_delete"], string.Format(Loc["confirm_delete_entries"], ids.Count)))
            {
                await Task.Run(() => App.Svc.History.DeleteAsync(ids));
                await LoadAsync();
            }
        }
        catch (Exception ex)
        {
            Dialogs.ShowInfo(this, Loc["ok_delete"], ex.Message);
        }
    }

    private async void OnEdit(object s, RoutedEventArgs e)
    {
        try
        {
            if (Grid1.SelectedItem is not HistoryRowVm row) return;
            if (await Dialogs.ShowEditEntryAsync(this, row))
            {
                await LoadAsync();
            }
        }
        catch (Exception ex)
        {
            Dialogs.ShowInfo(this, Loc["edit"], ex.Message);
        }
    }

    private async void OnAddManual(object s, RoutedEventArgs e)
    {
        try
        {
            if (await Dialogs.ShowAddEntryAsync(this))
            {
                await LoadAsync();
            }
        }
        catch (Exception ex)
        {
            Dialogs.ShowInfo(this, Loc["add_entry"], ex.Message);
        }
    }

    private void OnRowDoubleClick(object sender, MouseButtonEventArgs e)
    {
        if (e.OriginalSource is not DependencyObject source) return;
        var item = FindAncestor<System.Windows.Controls.ListViewItem>(source);
        if (item?.DataContext is not HistoryRowVm row) return;
        e.Handled = true;
        Dialogs.ShowEntryDetails(this, row);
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
}
