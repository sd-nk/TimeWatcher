using System.Windows;
using System.Windows.Media;
using System.Windows.Threading;
using WorkTracker.Core.Services;
using WorkTracker.Data;
using Wpf.Ui.Appearance;

namespace WorkTracker.App;

public partial class App : Application
{
    public static Loc Loc { get; } = new();
    public static AppServices Svc { get; private set; } = null!;
    public static bool IsDarkTheme { get; private set; }
    public static event Action? ThemeChanged;

    protected override async void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        // Global crash protection: never silently terminate on UI or background task exceptions
        DispatcherUnhandledException += (_, args) =>
        {
            args.Handled = true;
            try
            {
                Dialogs.ShowInfo(MainWindow, "Work Tracker", args.Exception.Message);
            }
            catch { }
        };
        TaskScheduler.UnobservedTaskException += (_, args) => args.SetObserved();

        var splash = new SplashWindow();
        splash.Show();

        var minDelay = Task.Delay(550);
        var (store, settings, lang, theme) = await Task.Run(async () =>
        {
            var st = new SqliteStore();
            st.Migrate();
            var set = new SettingsRepo(st);
            var l = await set.GetAsync("language") ?? "en-US";
            var th = await set.GetAsync("theme") ?? "light";
            return (st, set, l, th);
        });

        Loc.Load(lang, (k, v) => _ = settings.SetAsync(k, v));
        splash.SetLanguage(lang);
        Svc = new AppServices(store, settings);
        ApplyTheme(theme == "dark", persist: false);

        await Task.Run(() => Svc.Timer.RecoverAsync());
        await minDelay;

        var main = new MainWindow();
        MainWindow = main;
        main.Show();
        splash.Close();
    }

    public static void ApplyTheme(bool dark, bool persist = true)
    {
        IsDarkTheme = dark;
        ApplicationThemeManager.Apply(
            dark ? ApplicationTheme.Dark : ApplicationTheme.Light,
            Wpf.Ui.Controls.WindowBackdropType.None,
            updateAccent: false);

        var r = Current.Resources;
        if (dark)
        {
            r["CanvasBg"]        = FrozenBrush(0x20, 0x20, 0x20);
            r["CardBg"]          = FrozenBrush(0x2B, 0x2B, 0x2B);
            r["SurfaceSubtleBg"] = FrozenBrush(0x26, 0x26, 0x26);
            r["CardBorder"]      = FrozenBrush(0x3A, 0x3A, 0x3A);
            r["DividerBrush"]    = FrozenBrush(0x38, 0x38, 0x38);
            r["TableHeaderBg"]   = FrozenBrush(0x25, 0x25, 0x25);
            r["RowDivider"]      = FrozenBrush(0x33, 0x33, 0x33);
            r["PillBg"]          = FrozenBrush(0x1C, 0x1C, 0x1C);
            r["SoftBlueBg"]      = FrozenBrush(0x1A, 0x2D, 0x42);
            r["SoftBlueBdr"]     = FrozenBrush(0x27, 0x48, 0x6B);
            r["SoftBlueText"]    = FrozenBrush(0x99, 0xD5, 0xFF);
            r["SoftBlueVal"]     = FrozenBrush(0xE0, 0xF2, 0xFE);
            r["AccentBlue"]      = FrozenBrush(0x4C, 0xC2, 0xFF);
            r["AccentBlueHover"] = FrozenBrush(0x38, 0xB2, 0xF0);
            r["InkPrimary"]      = FrozenBrush(0xFF, 0xFF, 0xFF);
            r["InkSecondary"]    = FrozenBrush(0xC5, 0xC5, 0xC5);
            r["InkMuted"]        = FrozenBrush(0x8A, 0x8A, 0x8A);
            r["InputBg"]         = FrozenBrush(0x26, 0x26, 0x26);
            r["InputBorder"]     = FrozenBrush(0x45, 0x45, 0x45);
            r["OverRed"]         = FrozenBrush(0xFF, 0x99, 0xA4);
            r["DangerBg"]        = FrozenBrush(0xC4, 0x2B, 0x1C);
            r["DangerHoverBg"]   = FrozenBrush(0xD4, 0x37, 0x28);
            r["SuccessGreen"]    = FrozenBrush(0x6C, 0xCB, 0x5F);
        }
        else
        {
            r["CanvasBg"]        = FrozenBrush(0xF3, 0xF3, 0xF3);
            r["CardBg"]          = FrozenBrush(0xFF, 0xFF, 0xFF);
            r["SurfaceSubtleBg"] = FrozenBrush(0xF9, 0xF9, 0xF9);
            r["CardBorder"]      = FrozenBrush(0xE5, 0xE5, 0xE5);
            r["DividerBrush"]    = FrozenBrush(0xE5, 0xE5, 0xE5);
            r["TableHeaderBg"]   = FrozenBrush(0xFA, 0xFA, 0xFA);
            r["RowDivider"]      = FrozenBrush(0xEF, 0xEF, 0xEF);
            r["PillBg"]          = FrozenBrush(0xEA, 0xEA, 0xEA);
            r["SoftBlueBg"]      = FrozenBrush(0xED, 0xF4, 0xFC);
            r["SoftBlueBdr"]     = FrozenBrush(0xC5, 0xDD, 0xF7);
            r["SoftBlueText"]    = FrozenBrush(0x00, 0x5F, 0xB8);
            r["SoftBlueVal"]     = FrozenBrush(0x00, 0x3E, 0x78);
            r["AccentBlue"]      = FrozenBrush(0x00, 0x5F, 0xB8);
            r["AccentBlueHover"] = FrozenBrush(0x00, 0x53, 0xA0);
            r["InkPrimary"]      = FrozenBrush(0x1A, 0x1A, 0x1A);
            r["InkSecondary"]    = FrozenBrush(0x5D, 0x5D, 0x5D);
            r["InkMuted"]        = FrozenBrush(0x8A, 0x8A, 0x8A);
            r["InputBg"]         = FrozenBrush(0xFF, 0xFF, 0xFF);
            r["InputBorder"]     = FrozenBrush(0xD1, 0xD1, 0xD1);
            r["OverRed"]         = FrozenBrush(0xC4, 0x2B, 0x1C);
            r["DangerBg"]        = FrozenBrush(0xC4, 0x2B, 0x1C);
            r["DangerHoverBg"]   = FrozenBrush(0xA8, 0x24, 0x17);
            r["SuccessGreen"]    = FrozenBrush(0x0F, 0x7B, 0x0F);
        }

        if (persist && Svc is not null)
        {
            _ = Svc.Settings.SetAsync("theme", dark ? "dark" : "light");
        }
        ThemeChanged?.Invoke();
    }

    private static SolidColorBrush FrozenBrush(byte r, byte g, byte b)
    {
        var brush = new SolidColorBrush(Color.FromRgb(r, g, b));
        brush.Freeze();
        return brush;
    }
}

public sealed class AppServices
{
    public SqliteStore Store { get; }
    public CategoryRepo Cats { get; }
    public ProjectRepo Projs { get; }
    public TimerService Timer { get; }
    public TaskService Tasks { get; }
    public HistoryService History { get; }
    public ReportService Reports { get; }
    public ExportService Export { get; }
    public BackupService Backup { get; }
    public IdleDetectionService Idle { get; }
    public SettingsRepo Settings { get; }
    public IdleRepo Idles { get; }
    public int IdleThresholdMinutes { get; set; } = 5;

    public AppServices(SqliteStore store, SettingsRepo settings)
    {
        Store = store;
        Settings = settings;
        Cats = new CategoryRepo(store);
        Projs = new ProjectRepo(store);
        var tasks = new TaskRepo(store);
        var entries = new EntryRepo(store);
        var tstate = new TimerStateRepo(store);
        Idles = new IdleRepo(store);
        Timer = new TimerService(tasks, entries, tstate);
        Tasks = new TaskService(tasks, Cats, Projs);
        History = new HistoryService(entries, tasks);
        Reports = new ReportService(entries);
        Export = new ExportService(entries);
        Backup = new BackupService(store.DbPath);
        Idle = new IdleDetectionService(Timer, Idles, () => IdleThresholdMinutes);
        if (int.TryParse(settings.GetAsync("idle_minutes").GetAwaiter().GetResult(), out var m))
        {
            IdleThresholdMinutes = m;
        }
    }

    public void StartBackgroundLoops(Dispatcher dispatcher)
    {
        _ = Loop(30, async () => await Timer.HeartbeatAsync());
        _ = Loop(5, async () => await Idle.TickAsync());
        _ = Loop(600, async () =>
        {
            var e = await Timer.DetectForgottenAsync(12);
            if (e is not null) dispatcher.Invoke(() => Dialogs.ShowForgotten(Application.Current.MainWindow, e));
        });

        Idle.IdleDetected += p => dispatcher.Invoke(() => Dialogs.ShowIdle(Application.Current.MainWindow, p));
    }

    private static async Task Loop(int seconds, Func<Task> body)
    {
        using var t = new PeriodicTimer(TimeSpan.FromSeconds(seconds));
        while (await t.WaitForNextTickAsync())
        {
            try { await body(); }
            catch { /* keep background loop resilient */ }
        }
    }
}
