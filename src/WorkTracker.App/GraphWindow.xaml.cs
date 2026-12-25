using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;
using LiveChartsCore;
using LiveChartsCore.Measure;
using LiveChartsCore.SkiaSharpView;
using LiveChartsCore.SkiaSharpView.Painting;
using LiveChartsCore.SkiaSharpView.Painting.ImageFilters;
using LiveChartsCore.SkiaSharpView.SKCharts;
using SkiaSharp;
using WorkTracker.Core.Services;
using Wpf.Ui.Controls;

namespace WorkTracker.App;

public partial class GraphWindow : FluentWindow
{
    private enum Filter { Today, Yesterday, Week, Month, All, Custom }
    private static readonly SKColor[] PiePalette =
    {
        new(0x00, 0x78, 0xD4), // Fluent Blue
        new(0xE7, 0x48, 0x56), // Coral Red
        new(0x10, 0x89, 0x3E), // Emerald Green
        new(0xFF, 0x8C, 0x00), // Amber Orange
        new(0x87, 0x64, 0xB8), // Purple
        new(0x00, 0x99, 0xBC), // Teal
        new(0xE3, 0x00, 0x8C), // Magenta
        new(0x4C, 0x6E, 0xF5)  // Indigo
    };

    public Loc Loc => App.Loc;
    private bool _ready;

    public GraphWindow()
    {
        InitializeComponent();
        DataContext = this;
        FitToScreen();
        RebuildFilters();
        App.ThemeChanged += OnThemeChanged;
        App.Loc.LanguageChanged += OnLangChanged;
        Closing += (_, _) =>
        {
            if (Owner is not null)
            {
                if (Owner.WindowState == WindowState.Minimized) Owner.WindowState = WindowState.Normal;
                Owner.Activate();
            }
        };
        Closed += (_, _) =>
        {
            App.ThemeChanged -= OnThemeChanged;
            App.Loc.LanguageChanged -= OnLangChanged;
        };
        Loaded += async (_, _) =>
        {
            _ready = true;
            await LoadChartsAsync();
        };
    }

    private void OnThemeChanged() => Dispatcher.Invoke(() => _ = LoadChartsAsync());
    private void OnLangChanged() => Dispatcher.Invoke(() =>
    {
        RebuildFilters();
        _ = LoadChartsAsync();
    });

    private void RebuildFilters()
    {
        var idx = FilterBox.SelectedIndex;
        FilterBox.ItemsSource = new[]
        {
            Loc["filter_today"], Loc["filter_yesterday"], Loc["filter_week"],
            Loc["filter_month"], Loc["filter_all"], Loc["filter_custom"]
        };
        FilterBox.SelectedIndex = idx < 0 ? (int)Filter.Month : idx;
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
            _ => ((FromDate.SelectedDate ?? now.Date.AddDays(-7)).ToUniversalTime(), (ToDate.SelectedDate ?? now.Date).AddDays(1).ToUniversalTime())
        };
    }

    private async void OnFilter(object s, SelectionChangedEventArgs e)
    {
        if (!_ready) return;
        var custom = FilterBox.SelectedIndex == (int)Filter.Custom;
        if (custom)
        {
            if (FromDate.SelectedDate is null) FromDate.SelectedDate = DateTime.Today.AddDays(-7);
            if (ToDate.SelectedDate is null) ToDate.SelectedDate = DateTime.Today;
        }
        CustomRangePanel.Visibility = custom ? Visibility.Visible : Visibility.Collapsed;
        await LoadChartsAsync();
    }

    private async void OnDateRangeChanged(object? s, SelectionChangedEventArgs e)
    {
        if (_ready) await LoadChartsAsync();
    }

    private void FitToScreen()
    {
        var wa = SystemParameters.WorkArea;
        if (Width > wa.Width - 40) Width = wa.Width - 40;
        if (Height > wa.Height - 40) Height = wa.Height - 40;
    }

    private static SolidColorPaint LabelPaint()
    {
        var color = App.IsDarkTheme ? new SKColor(0xC5, 0xC5, 0xC5) : new SKColor(0x5D, 0x5D, 0x5D);
        return new SolidColorPaint(color) { SKTypeface = SKTypeface.FromFamilyName("Yu Gothic UI") };
    }

    private static SolidColorPaint TooltipPaint()
    {
        var color = App.IsDarkTheme ? new SKColor(0xF5, 0xF5, 0xF5) : new SKColor(0x1A, 0x1A, 0x1A);
        return new SolidColorPaint(color) { SKTypeface = SKTypeface.FromFamilyName("Yu Gothic UI") };
    }

    private static SolidColorPaint TooltipBgPaint() =>
        new(App.IsDarkTheme ? new SKColor(0x25, 0x25, 0x25) : new SKColor(0xFF, 0xFF, 0xFF))
        {
            ImageFilter = App.IsDarkTheme
                ? new DropShadow(0, 2, 6, 6, new SKColor(0x00, 0x00, 0x00, 0x90))
                : new DropShadow(0, 2, 5, 5, new SKColor(0x00, 0x00, 0x00, 0x35))
        };

    private sealed class BorderedTooltip(SKColor borderColor) : SKDefaultTooltip
    {
        protected override void Initialize(Chart chart)
        {
            base.Initialize(chart);
            Geometry.Stroke = new SolidColorPaint(borderColor) { StrokeThickness = 1.25f };
        }
    }

    private static SKDefaultTooltip BuildTooltip() => new BorderedTooltip(
        App.IsDarkTheme
            ? new SKColor(0x70, 0x70, 0x70)
            : new SKColor(0x1A, 0x1A, 0x1A));

    private static SolidColorPaint SeparatorPaint() =>
        new(App.IsDarkTheme ? new SKColor(0xFF, 0xFF, 0xFF, 0x1C) : new SKColor(0x00, 0x00, 0x00, 0x12)) { StrokeThickness = 1 };

    private static SKColor CardSkColor() =>
        App.IsDarkTheme ? new SKColor(0x2B, 0x2B, 0x2B) : new SKColor(0xFF, 0xFF, 0xFF);

    private static SKColor AccentSkColor() => App.IsDarkTheme ? new SKColor(0x4C, 0xC2, 0xFF) : new SKColor(0x00, 0x5F, 0xB8);

    private void OnChartScrollWheel(object sender, System.Windows.Input.MouseWheelEventArgs e)
    {
        if (sender is ScrollViewer sv && sv.ScrollableWidth > 0)
        {
            sv.ScrollToHorizontalOffset(sv.HorizontalOffset - e.Delta * 0.5);
            e.Handled = true;
        }
    }

    private static string TruncateLabel(string text, int maxLen) =>
        string.IsNullOrEmpty(text) ? "" : (text.Length <= maxLen ? text : text[..(maxLen - 1)] + "…");

    private static void BindInteractivePie(
        LiveChartsCore.SkiaSharpView.WPF.PieChart chart,
        StackPanel legendPanel,
        IReadOnlyList<(string Name, long Sec)> items)
    {
        legendPanel.Children.Clear();
        var total = items.Sum(x => x.Sec);
        var strokePaint = new SolidColorPaint(CardSkColor()) { StrokeThickness = 1.5f };

        var seriesList = new List<PieSeries<double>>(items.Count);
        var baseColors = new List<SKColor>(items.Count);

        for (var i = 0; i < items.Count; i++)
        {
            var item = items[i];
            var hours = Math.Round(item.Sec / 3600.0, 2);
            var pct = total > 0 ? Math.Round(item.Sec * 100.0 / total, 0) : 0;
            var color = PiePalette[i % PiePalette.Length];
            baseColors.Add(color);

            var pieSeries = new PieSeries<double>
            {
                Name = $"{TruncateLabel(item.Name, 16)} ({pct:0}%)",
                Values = new[] { hours },
                Fill = new SolidColorPaint(color),
                Stroke = strokePaint,
                Pushout = 1,
                HoverPushout = 10,
                InnerRadius = 0
            };
            seriesList.Add(pieSeries);
        }

        void HighlightSlice(int? activeIdx)
        {
            for (var i = 0; i < seriesList.Count; i++)
            {
                var c = baseColors[i];
                var isActive = activeIdx is null || i == activeIdx.Value;
                seriesList[i].Pushout = activeIdx == i ? 12 : 1;
                seriesList[i].Fill = new SolidColorPaint(isActive ? c : c.WithAlpha(85));
            }
        }

        for (var i = 0; i < items.Count; i++)
        {
            var idx = i;
            var item = items[i];
            var pct = total > 0 ? Math.Round(item.Sec * 100.0 / total, 0) : 0;
            var hours = Math.Round(item.Sec / 3600.0, 2);
            var sk = baseColors[i];
            var wpfBrush = new SolidColorBrush(Color.FromRgb(sk.Red, sk.Green, sk.Blue));
            wpfBrush.Freeze();

            var row = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            row.Children.Add(new Ellipse
            {
                Width = 10,
                Height = 10,
                Fill = wpfBrush,
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(0, 0, 8, 0)
            });
            row.Children.Add(new System.Windows.Controls.TextBlock
            {
                Text = $"{TruncateLabel(item.Name, 14)} ({pct:0}%)",
                FontSize = 12,
                Foreground = (Brush)App.Current.Resources["InkPrimary"],
                VerticalAlignment = VerticalAlignment.Center,
                TextTrimming = TextTrimming.CharacterEllipsis
            });

            var pill = new Border
            {
                Background = Brushes.Transparent,
                CornerRadius = new CornerRadius(5),
                Padding = new Thickness(7, 4, 8, 4),
                Margin = new Thickness(0, 1, 0, 1),
                Cursor = Cursors.Hand,
                ToolTip = $"{item.Name}: {hours:0.##}h ({pct:0}%)",
                Child = row
            };
            pill.MouseEnter += (_, _) =>
            {
                pill.Background = (Brush)App.Current.Resources["PillBg"];
                HighlightSlice(idx);
            };
            pill.MouseLeave += (_, _) =>
            {
                pill.Background = Brushes.Transparent;
                HighlightSlice(null);
            };
            legendPanel.Children.Add(pill);
        }

        chart.Series = seriesList.Cast<ISeries>().ToArray();
        chart.LegendPosition = LegendPosition.Hidden;
        chart.Tooltip = BuildTooltip();
        chart.TooltipTextPaint = TooltipPaint();
        chart.TooltipBackgroundPaint = TooltipBgPaint();
    }

    private async Task LoadChartsAsync()
    {
        if (!_ready) return;
        try
        {
            var (f, t) = Range();
            // Run all DB queries off the UI thread so the window never hangs
            var (daily, cats, projs, pva) = await Task.Run(async () =>
            {
                var d = await App.Svc.Reports.DailyAsync(f, t);
                var c = await App.Svc.Reports.ByCategoryAsync(f, t);
                var p = await App.Svc.Reports.ByProjectAsync(f, t);
                var v = await App.Svc.Reports.PlannedVsActualAsync(f, t);
                return (d, c, p, v);
            });

            if (daily.Count == 0)
            {
                DailyChart.Visibility = Visibility.Collapsed;
                DailyEmpty.Visibility = Visibility.Visible;
            }
            else
            {
                DailyEmpty.Visibility = Visibility.Collapsed;
                DailyChart.Visibility = Visibility.Visible;
                DailyChart.Series = new ISeries[]
                {
                    new ColumnSeries<double>
                    {
                        Name = App.Loc["today"],
                        Values = daily.Select(d => Math.Round(d.Sec / 3600.0, 2)).ToArray(),
                        Fill = new SolidColorPaint(AccentSkColor()),
                        MaxBarWidth = 34,
                        Rx = 4,
                        Ry = 4
                    }
                };
                DailyChart.XAxes = new[]
                {
                    new Axis
                    {
                        Labels = daily.Select(d => d.Day).ToArray(),
                        LabelsPaint = LabelPaint(),
                        TextSize = 11,
                        MinStep = 1,
                        ForceStepToMin = true,
                        LabelsRotation = daily.Count > 5 ? -25 : 0
                    }
                };
                DailyChart.YAxes = new[]
                {
                    new Axis
                    {
                        LabelsPaint = LabelPaint(),
                        TextSize = 11,
                        MinLimit = 0,
                        SeparatorsPaint = SeparatorPaint()
                    }
                };
                DailyChart.Tooltip = BuildTooltip();
                DailyChart.TooltipTextPaint = TooltipPaint();
                DailyChart.TooltipBackgroundPaint = TooltipBgPaint();
                DailyChart.Width = daily.Count > 7
                    ? Math.Max(DailyScroll.ViewportWidth, daily.Count * 64)
                    : double.NaN;
            }

            if (cats.Count == 0)
            {
                CatContent.Visibility = Visibility.Collapsed;
                CatEmpty.Visibility = Visibility.Visible;
            }
            else
            {
                CatEmpty.Visibility = Visibility.Collapsed;
                CatContent.Visibility = Visibility.Visible;
                BindInteractivePie(CatChart, CatLegend, cats);
            }

            if (projs.Count == 0)
            {
                ProjContent.Visibility = Visibility.Collapsed;
                ProjEmpty.Visibility = Visibility.Visible;
            }
            else
            {
                ProjEmpty.Visibility = Visibility.Collapsed;
                ProjContent.Visibility = Visibility.Visible;
                BindInteractivePie(ProjChart, ProjLegend, projs);
            }

            if (pva.Count == 0)
            {
                PvaChart.Visibility = Visibility.Collapsed;
                PvaEmpty.Visibility = Visibility.Visible;
            }
            else
            {
                PvaEmpty.Visibility = Visibility.Collapsed;
                PvaChart.Visibility = Visibility.Visible;
                PvaChart.Series = new ISeries[]
                {
                    new ColumnSeries<double>
                    {
                        Name = App.Loc["col_planned"],
                        Values = pva.Select(x => Math.Round((x.Planned ?? 0) / 60.0, 2)).ToArray(),
                        Fill = new SolidColorPaint(new SKColor(0x94, 0xA3, 0xB8)),
                        MaxBarWidth = 18,
                        Padding = 3,
                        Rx = 3,
                        Ry = 3
                    },
                    new ColumnSeries<double>
                    {
                        Name = App.Loc["col_elapsed"],
                        Values = pva.Select(x => Math.Round(x.Sec / 3600.0, 2)).ToArray(),
                        Fill = new SolidColorPaint(AccentSkColor()),
                        MaxBarWidth = 18,
                        Padding = 3,
                        Rx = 3,
                        Ry = 3
                    }
                };
                PvaChart.XAxes = new[]
                {
                    new Axis
                    {
                        Labels = pva.Select(x => TruncateLabel(x.Name, 11)).ToArray(),
                        LabelsPaint = LabelPaint(),
                        TextSize = 11,
                        MinStep = 1,
                        ForceStepToMin = true,
                        LabelsRotation = pva.Count > 3 ? -25 : 0,
                        SeparatorsPaint = SeparatorPaint()
                    }
                };
                PvaChart.YAxes = new[]
                {
                    new Axis
                    {
                        LabelsPaint = LabelPaint(),
                        TextSize = 11,
                        MinLimit = 0,
                        SeparatorsPaint = SeparatorPaint()
                    }
                };
                PvaChart.LegendPosition = LegendPosition.Hidden;
                PvaChart.ZoomMode = ZoomAndPanMode.None;
                PvaChart.Tooltip = BuildTooltip();
                PvaChart.TooltipTextPaint = TooltipPaint();
                PvaChart.TooltipBackgroundPaint = TooltipBgPaint();
                PvaChart.Width = pva.Count > 6
                    ? Math.Max(PvaScroll.ViewportWidth, pva.Count * 74)
                    : double.NaN;
            }
        }
        catch (Exception ex)
        {
            Dialogs.ShowInfo(this, App.Loc["graph"], ex.Message);
        }
    }
}
