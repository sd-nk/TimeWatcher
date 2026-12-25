using System.Globalization;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;
using System.Windows.Shell;
using WorkTracker.App.ViewModels;
using WorkTracker.Core;
using WorkTracker.Core.Models;
using Wpf.Ui.Controls;
using Button = Wpf.Ui.Controls.Button;
using TextBlock = System.Windows.Controls.TextBlock;
using TextBox = Wpf.Ui.Controls.TextBox;

namespace WorkTracker.App;

public static class Dialogs
{
    private static readonly string[] Palette = { "#005FB8", "#0F7B0F", "#CA5010", "#8764B8", "#C42B1C", "#038387" };
    private static readonly ImageSource AppIcon = CreateAppIcon();
    private static readonly ImageSource HighResAppIcon = CreateHighResAppIcon();

    private static ImageSource CreateAppIcon()
    {
        var bmp = BitmapFrame.Create(new Uri("pack://application:,,,/Assets/app.ico"));
        bmp.Freeze();
        return bmp;
    }

    private static ImageSource CreateHighResAppIcon()
    {
        try
        {
            var decoder = BitmapDecoder.Create(
                new Uri("pack://application:,,,/Assets/app.ico"),
                BitmapCreateOptions.PreservePixelFormat,
                BitmapCacheOption.OnLoad);
            var best = decoder.Frames.OrderByDescending(f => f.PixelWidth).FirstOrDefault();
            if (best is not null)
            {
                best.Freeze();
                return best;
            }
        }
        catch { }
        return AppIcon;
    }

    private static Brush Res(string key) => (Brush)App.Current.Resources[key];

    private static Border HairlineDivider() => new()
    {
        Height = 1,
        Background = Res("DividerBrush"),
        SnapsToDevicePixels = true
    };

    private static TextBlock FieldLabel(string text, bool isFirst = false) => new()
    {
        Text = text,
        FontSize = 12,
        FontWeight = FontWeights.SemiBold,
        Foreground = Res("InkSecondary"),
        Margin = new Thickness(0, isFirst ? 0 : 10, 0, 5)
    };

    private static readonly SolidColorBrush PrimaryBg = CreateFrozenBrush(0x00, 0x67, 0xC0);
    private static readonly SolidColorBrush PrimaryHoverBg = CreateFrozenBrush(0x00, 0x5B, 0xA6);

    private static SolidColorBrush CreateFrozenBrush(byte r, byte g, byte b)
    {
        var brush = new SolidColorBrush(Color.FromRgb(r, g, b));
        brush.Freeze();
        return brush;
    }

    private static Button PrimaryButton(string text) => new()
    {
        Content = text,
        Background = PrimaryBg,
        MouseOverBackground = PrimaryHoverBg,
        PressedBackground = PrimaryHoverBg,
        Foreground = Brushes.White,
        BorderThickness = new Thickness(0),
        Height = 32,
        MinWidth = 88,
        Padding = new Thickness(16, 0, 16, 0),
        CornerRadius = new CornerRadius(4),
        FontSize = 13,
        FontWeight = FontWeights.SemiBold
    };

    private static Button SecondaryButton(string text) => new()
    {
        Content = text,
        Appearance = ControlAppearance.Secondary,
        Height = 32,
        MinWidth = 88,
        Padding = new Thickness(16, 0, 16, 0),
        CornerRadius = new CornerRadius(4),
        FontSize = 13
    };

    private static Button DangerButton(string text) => new()
    {
        Content = text,
        Background = Res("DangerBg"),
        MouseOverBackground = Res("DangerHoverBg"),
        PressedBackground = Res("DangerHoverBg"),
        Foreground = Brushes.White,
        BorderThickness = new Thickness(0),
        Height = 32,
        MinWidth = 88,
        Padding = new Thickness(16, 0, 16, 0),
        CornerRadius = new CornerRadius(4),
        FontSize = 13,
        FontWeight = FontWeights.SemiBold
    };

    private static StackPanel FooterRow(params UIElement[] buttons)
    {
        var sp = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            HorizontalAlignment = HorizontalAlignment.Right
        };
        for (var i = 0; i < buttons.Length; i++)
        {
            if (buttons[i] is FrameworkElement fe && i < buttons.Length - 1)
            {
                fe.Margin = new Thickness(0, 0, 8, 0);
            }
            sp.Children.Add(buttons[i]);
        }
        return sp;
    }

    private static SolidColorBrush ParseColorBrush(string? hex)
    {
        if (!string.IsNullOrWhiteSpace(hex) && hex.StartsWith('#') && hex.Length == 7
            && byte.TryParse(hex.AsSpan(1, 2), NumberStyles.HexNumber, null, out var r)
            && byte.TryParse(hex.AsSpan(3, 2), NumberStyles.HexNumber, null, out var g)
            && byte.TryParse(hex.AsSpan(5, 2), NumberStyles.HexNumber, null, out var b))
        {
            var brush = new SolidColorBrush(Color.FromRgb(r, g, b));
            brush.Freeze();
            return brush;
        }
        var fallback = new SolidColorBrush(Color.FromRgb(0x8A, 0x8A, 0x8A));
        fallback.Freeze();
        return fallback;
    }

    [DllImport("dwmapi.dll")]
    private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int attrValue, int attrSize);

    private static Window MakeDialog(
        Window? owner,
        string title,
        double width,
        double height,
        UIElement body,
        UIElement? footer = null,
        bool autoHeight = false)
    {
        var w = new Window
        {
            Title = title,
            Icon = AppIcon,
            Width = width,
            MinWidth = 0,
            MinHeight = 0,
            WindowStartupLocation = owner is not null ? WindowStartupLocation.CenterOwner : WindowStartupLocation.CenterScreen,
            Owner = owner,
            ResizeMode = ResizeMode.NoResize,
            WindowStyle = WindowStyle.SingleBorderWindow,
            Background = Res("CardBg"),
            FontFamily = (FontFamily)App.Current.Resources["UiFont"],
            UseLayoutRounding = true,
            SnapsToDevicePixels = true
        };
        if (autoHeight || height <= 0)
        {
            w.SizeToContent = SizeToContent.Height;
        }
        else
        {
            w.Height = height;
        }
        TextOptions.SetTextFormattingMode(w, TextFormattingMode.Display);
        TextOptions.SetTextRenderingMode(w, TextRenderingMode.ClearType);

        WindowChrome.SetWindowChrome(w, new WindowChrome
        {
            CaptionHeight = 36,
            ResizeBorderThickness = new Thickness(0),
            GlassFrameThickness = new Thickness(0),
            CornerRadius = new CornerRadius(8)
        });

        w.SourceInitialized += (_, _) =>
        {
            var hwnd = new WindowInteropHelper(w).Handle;
            if (hwnd != IntPtr.Zero)
            {
                // Native Windows 11 rounded corners + dark/light border sync
                var cornerPref = 2; // DWMWCP_ROUND
                _ = DwmSetWindowAttribute(hwnd, 33, ref cornerPref, sizeof(int));
                var darkMode = App.IsDarkTheme ? 1 : 0;
                _ = DwmSetWindowAttribute(hwnd, 20, ref darkMode, sizeof(int));
            }
        };

        w.PreviewKeyDown += (_, e) =>
        {
            if (e.Key == Key.Escape)
            {
                e.Handled = true;
                w.Close();
            }
        };
        w.Closing += (_, _) =>
        {
            if (owner is not null)
            {
                if (owner.WindowState == WindowState.Minimized) owner.WindowState = WindowState.Normal;
                owner.Activate();
            }
        };

        var root = new Grid { Background = Res("CardBg") };
        root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); // TitleBar
        root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); // Top divider
        root.RowDefinitions.Add(new RowDefinition { Height = (autoHeight || height <= 0) ? GridLength.Auto : new GridLength(1, GridUnitType.Star) }); // Body
        if (footer is not null)
        {
            root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); // Footer divider
            root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); // Footer
        }

        // Clean native-style draggable title bar
        var titleBar = new Grid { Height = 36, Background = Res("CardBg") };
        titleBar.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        titleBar.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

        var titleText = new TextBlock
        {
            Text = title,
            FontSize = 12,
            Foreground = Res("InkPrimary"),
            VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(16, 0, 8, 0)
        };
        Grid.SetColumn(titleText, 0);
        titleBar.Children.Add(titleText);

        var closeIcon = new System.Windows.Shapes.Path
        {
            Data = Geometry.Parse("M 0,0 L 10,10 M 10,0 L 0,10"),
            Stroke = Res("InkSecondary"),
            StrokeThickness = 1.25,
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center
        };
        var closeBtn = new Button
        {
            Appearance = ControlAppearance.Transparent,
            Background = Brushes.Transparent,
            MouseOverBackground = Res("DangerBg"),
            PressedBackground = Res("DangerHoverBg"),
            BorderThickness = new Thickness(0),
            Width = 44,
            Height = 36,
            Padding = new Thickness(0),
            CornerRadius = new CornerRadius(0),
            Content = closeIcon
        };
        closeBtn.MouseEnter += (_, _) => closeIcon.Stroke = Brushes.White;
        closeBtn.MouseLeave += (_, _) => closeIcon.Stroke = Res("InkSecondary");
        WindowChrome.SetIsHitTestVisibleInChrome(closeBtn, true);
        closeBtn.Click += (_, _) => w.Close();
        Grid.SetColumn(closeBtn, 1);
        titleBar.Children.Add(closeBtn);

        Grid.SetRow(titleBar, 0);
        root.Children.Add(titleBar);

        var topDiv = HairlineDivider();
        Grid.SetRow(topDiv, 1);
        root.Children.Add(topDiv);

        var bodyHost = new Border
        {
            Background = Res("CardBg"),
            Padding = new Thickness(20, 16, 20, 16),
            Child = body
        };
        Grid.SetRow(bodyHost, 2);
        root.Children.Add(bodyHost);

        if (footer is not null)
        {
            var botDiv = HairlineDivider();
            Grid.SetRow(botDiv, 3);
            root.Children.Add(botDiv);

            var footerHost = new Border
            {
                Background = Res("SurfaceSubtleBg"),
                Padding = new Thickness(20, 11, 20, 11),
                Child = footer
            };
            Grid.SetRow(footerHost, 4);
            root.Children.Add(footerHost);
        }

        w.Content = new Border
        {
            BorderBrush = Res("CardBorder"),
            BorderThickness = new Thickness(1),
            Child = root
        };
        return w;
    }

    public static void ShowInfo(Window? owner, string title, string msg)
    {
        Window? dlg = null;
        var text = new TextBlock
        {
            Text = msg,
            TextWrapping = TextWrapping.Wrap,
            Foreground = Res("InkPrimary"),
            FontSize = 13,
            LineHeight = 20
        };
        var ok = PrimaryButton(App.Loc["close"]);
        ok.IsDefault = true;
        ok.Click += (_, _) => dlg?.Close();

        dlg = MakeDialog(owner, title, 390, 0, text, FooterRow(ok), autoHeight: true);
        dlg.ShowDialog();
    }

    public static void ShowAbout(Window? owner)
    {
        Window? dlg = null;
        var isJa = App.Loc.Language.StartsWith("ja", StringComparison.OrdinalIgnoreCase);

        var header = new Grid();
        header.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        header.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(14) });
        header.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

        var logo = new System.Windows.Controls.Image
        {
            Source = HighResAppIcon,
            Width = 44,
            Height = 44,
            VerticalAlignment = VerticalAlignment.Center,
            SnapsToDevicePixels = true
        };
        RenderOptions.SetBitmapScalingMode(logo, BitmapScalingMode.HighQuality);
        Grid.SetColumn(logo, 0);
        header.Children.Add(logo);

        var titleStack = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
        var titleRow = new StackPanel { Orientation = Orientation.Horizontal };
        titleRow.Children.Add(new TextBlock
        {
            Text = App.Loc["app_title"],
            FontSize = 17,
            FontWeight = FontWeights.SemiBold,
            Foreground = Res("InkPrimary"),
            VerticalAlignment = VerticalAlignment.Bottom
        });
        titleRow.Children.Add(new TextBlock
        {
            Text = "v1.0",
            FontSize = 12,
            Foreground = Res("InkMuted"),
            VerticalAlignment = VerticalAlignment.Bottom,
            Margin = new Thickness(8, 0, 0, 2)
        });
        titleStack.Children.Add(titleRow);
        titleStack.Children.Add(new TextBlock
        {
            Text = "Made for Nippon Koei",
            FontSize = 12.5,
            FontWeight = FontWeights.Medium,
            Foreground = Res("AccentBlue"),
            Margin = new Thickness(0, 2, 0, 0)
        });
        Grid.SetColumn(titleStack, 2);
        header.Children.Add(titleStack);

        var divider = new Border
        {
            Height = 1,
            Background = Res("RowDivider"),
            Margin = new Thickness(0, 12, 0, 10)
        };

        var authorText = new TextBlock
        {
            Text = isJa ? "作成者: デイ シュボディープ" : "Made by Subhodeep Dey",
            FontSize = 12.5,
            Foreground = Res("InkPrimary"),
            Margin = new Thickness(0, 0, 0, 3)
        };

        var metaText = new TextBlock
        {
            Text = isJa ? "ローカルSQLite保存 · 英語 / 日本語" : "Local SQLite storage · English / 日本語",
            FontSize = 11.5,
            Foreground = Res("InkMuted")
        };

        var body = new StackPanel();
        body.Children.Add(header);
        body.Children.Add(divider);
        body.Children.Add(authorText);
        body.Children.Add(metaText);

        var ok = PrimaryButton(App.Loc["close"]);
        ok.IsDefault = true;
        ok.Click += (_, _) => dlg?.Close();

        dlg = MakeDialog(owner, App.Loc["about"], 370, 0, body, FooterRow(ok), autoHeight: true);
        dlg.ShowDialog();
    }

    public static bool Confirm(Window? owner, string title, string msg, string? confirmText = null)
    {
        var result = false;
        Window? dlg = null;
        var text = new TextBlock
        {
            Text = msg,
            TextWrapping = TextWrapping.Wrap,
            Foreground = Res("InkPrimary"),
            FontSize = 13,
            LineHeight = 20
        };
        var cancel = SecondaryButton(App.Loc["cancel"]);
        var del = DangerButton(confirmText ?? App.Loc["ok_delete"]);
        cancel.Click += (_, _) => { result = false; dlg?.Close(); };
        del.Click += (_, _) => { result = true; dlg?.Close(); };

        dlg = MakeDialog(owner, title, 370, 0, text, FooterRow(cancel, del), autoHeight: true);
        dlg.ShowDialog();
        return result;
    }

    public static void ShowHelp(Window? owner)
    {
        Window? dlg = null;

        UIElement BuildSection(string headingKey, string bodyKey, bool isFirst, bool isLast)
        {
            var sp = new StackPanel();
            sp.Children.Add(new TextBlock
            {
                Text = App.Loc[headingKey],
                FontSize = 13.5,
                FontWeight = FontWeights.SemiBold,
                Foreground = Res("InkPrimary"),
                Margin = new Thickness(0, 0, 0, 5)
            });
            sp.Children.Add(new TextBlock
            {
                Text = App.Loc[bodyKey],
                FontSize = 12.5,
                Foreground = Res("InkSecondary"),
                TextWrapping = TextWrapping.Wrap,
                LineHeight = 20
            });
            return new Border
            {
                Background = Brushes.Transparent,
                BorderBrush = Res("RowDivider"),
                BorderThickness = isLast ? new Thickness(0) : new Thickness(0, 0, 0, 1),
                Padding = new Thickness(2, isFirst ? 2 : 12, 8, isLast ? 4 : 13),
                Child = sp
            };
        }

        ScrollViewer BuildTabContent(params (string HeadingKey, string BodyKey)[] sections)
        {
            var stack = new StackPanel { Margin = new Thickness(0, 0, 4, 0) };
            for (var i = 0; i < sections.Length; i++)
            {
                var (h, b) = sections[i];
                stack.Children.Add(BuildSection(h, b, isFirst: i == 0, isLast: i == sections.Length - 1));
            }
            return new ScrollViewer
            {
                VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
                Content = stack
            };
        }

        var tabs = new (string LabelKey, ScrollViewer Content)[]
        {
            ("help_tab_basics", BuildTabContent(
                ("help_basics_add_title", "help_basics_add_body"),
                ("help_basics_run_title", "help_basics_run_body"),
                ("help_basics_edit_title", "help_basics_edit_body"),
                ("help_basics_delete_title", "help_basics_delete_body"))),
            ("help_tab_timer", BuildTabContent(
                ("help_timer_planned_title", "help_timer_planned_body"),
                ("help_timer_midnight_title", "help_timer_midnight_body"),
                ("help_timer_idle_title", "help_timer_idle_body"),
                ("help_timer_forgotten_title", "help_timer_forgotten_body"),
                ("help_timer_mini_title", "help_timer_mini_body"))),
            ("help_tab_analytics", BuildTabContent(
                ("help_analytics_history_title", "help_analytics_history_body"),
                ("help_analytics_manual_title", "help_analytics_manual_body"),
                ("help_analytics_graphs_title", "help_analytics_graphs_body"))),
            ("help_tab_data", BuildTabContent(
                ("help_data_catproj_title", "help_data_catproj_body"),
                ("help_data_export_title", "help_data_export_body"),
                ("help_data_prefs_title", "help_data_prefs_body"),
                ("help_data_shortcuts_title", "help_data_shortcuts_body")))
        };

        var tabTexts = new List<TextBlock>();
        var tabIndicators = new List<Border>();
        var tabBar = new StackPanel { Orientation = Orientation.Horizontal };
        var contentHost = new Grid();

        void SelectTab(int idx)
        {
            for (var i = 0; i < tabs.Length; i++)
            {
                var active = i == idx;
                tabs[i].Content.Visibility = active ? Visibility.Visible : Visibility.Collapsed;
                tabTexts[i].FontWeight = active ? FontWeights.SemiBold : FontWeights.Normal;
                tabTexts[i].Foreground = active ? Res("InkPrimary") : Res("InkSecondary");
                tabIndicators[i].Background = active ? Res("AccentBlue") : Brushes.Transparent;
            }
        }

        for (var i = 0; i < tabs.Length; i++)
        {
            var captureIdx = i;
            var txt = new TextBlock { Text = App.Loc[tabs[i].LabelKey], FontSize = 13, HorizontalAlignment = HorizontalAlignment.Center };
            var ind = new Border { Height = 2, CornerRadius = new CornerRadius(1), Margin = new Thickness(0, 6, 0, 0) };
            tabTexts.Add(txt);
            tabIndicators.Add(ind);

            var btn = new Button
            {
                Appearance = ControlAppearance.Transparent,
                BorderThickness = new Thickness(0),
                Padding = new Thickness(12, 6, 12, 0),
                Margin = new Thickness(0, 0, 4, 0),
                Content = new StackPanel { Children = { txt, ind } }
            };
            btn.Click += (_, _) => SelectTab(captureIdx);
            tabBar.Children.Add(btn);
            contentHost.Children.Add(tabs[i].Content);
        }

        var tabHeader = new Border
        {
            BorderBrush = Res("DividerBrush"),
            BorderThickness = new Thickness(0, 0, 0, 1),
            Margin = new Thickness(0, -4, 0, 12),
            Child = tabBar
        };

        var bodyGrid = new Grid();
        bodyGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        bodyGrid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
        Grid.SetRow(tabHeader, 0);
        Grid.SetRow(contentHost, 1);
        bodyGrid.Children.Add(tabHeader);
        bodyGrid.Children.Add(contentHost);

        SelectTab(0);

        var ok = PrimaryButton(App.Loc["close"]);
        ok.IsDefault = true;
        ok.Click += (_, _) => dlg?.Close();

        dlg = MakeDialog(owner, App.Loc["help"], 640, 500, bodyGrid, FooterRow(ok));
        dlg.ShowDialog();
    }

    public static void ShowSettings(Window owner)
    {
        Window? dlg = null;
        var box = new TextBox
        {
            Text = App.Svc.IdleThresholdMinutes.ToString(),
            Height = 32,
            FontSize = 13
        };
        var panel = new StackPanel();
        panel.Children.Add(FieldLabel(App.Loc["idle_threshold"], isFirst: true));
        panel.Children.Add(box);

        async Task SaveAsync()
        {
            if (int.TryParse(box.Text.Trim(), out var v) && v is >= 1 and <= 240)
            {
                App.Svc.IdleThresholdMinutes = v;
                await App.Svc.Settings.SetAsync("idle_minutes", v.ToString());
            }
            dlg?.Close();
        }

        var cancel = SecondaryButton(App.Loc["cancel"]);
        var save = PrimaryButton(App.Loc["save"]);
        save.IsDefault = true;
        cancel.Click += (_, _) => dlg?.Close();
        save.Click += async (_, _) => await SaveAsync();

        dlg = MakeDialog(owner, App.Loc["settings"], 370, 0, panel, FooterRow(cancel, save), autoHeight: true);
        dlg.ShowDialog();
    }

    public static void ShowCategories(Window owner) => ShowCategoriesAndProjects(owner, 0);
    public static void ShowProjects(Window owner) => ShowCategoriesAndProjects(owner, 1);

    public static void ShowCategoriesAndProjects(Window owner, int initialTab = 0)
    {
        Window? dlg = null;

        static Button MakeRowDeleteButton(string tooltip)
        {
            var defaultFg = Res("InkSecondary");
            var hoverBg = App.IsDarkTheme
                ? new SolidColorBrush(Color.FromRgb(0x3D, 0x1F, 0x22))
                : new SolidColorBrush(Color.FromRgb(0xFD, 0xEC, 0xEC));
            hoverBg.Freeze();
            var hoverFg = App.IsDarkTheme
                ? new SolidColorBrush(Color.FromRgb(0xFF, 0x6B, 0x6B))
                : new SolidColorBrush(Color.FromRgb(0xC4, 0x2B, 0x1C));
            hoverFg.Freeze();

            // Crisp vector trash-can icon (immune to WPF-UI SymbolIcon foreground overrides)
            var icon = new System.Windows.Shapes.Path
            {
                Data = Geometry.Parse("M 1.5,3.5 L 12.5,3.5 M 4.5,3.5 L 5,1.5 L 9,1.5 L 9.5,3.5 M 3,3.5 L 3.8,12.5 C 3.9,13.1 4.4,13.5 5,13.5 L 9,13.5 C 9.6,13.5 10.1,13.1 10.2,12.5 L 11,3.5 M 5.8,6.2 L 5.8,10.8 M 8.2,6.2 L 8.2,10.8"),
                Stroke = defaultFg,
                StrokeThickness = 1.25,
                StrokeStartLineCap = PenLineCap.Round,
                StrokeEndLineCap = PenLineCap.Round,
                StrokeLineJoin = PenLineJoin.Round,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center
            };

            var btn = new Button
            {
                Appearance = ControlAppearance.Transparent,
                Background = Brushes.Transparent,
                MouseOverBackground = hoverBg,
                PressedBackground = hoverBg,
                BorderThickness = new Thickness(0),
                Width = 28,
                Height = 28,
                Padding = new Thickness(0),
                CornerRadius = new CornerRadius(5),
                ToolTip = tooltip,
                VerticalAlignment = VerticalAlignment.Center,
                Content = icon
            };
            btn.MouseEnter += (_, _) => icon.Stroke = hoverFg;
            btn.MouseLeave += (_, _) => icon.Stroke = defaultFg;
            return btn;
        }

        static System.Windows.Shapes.Path WhitePlusIcon() => new()
        {
            Data = Geometry.Parse("M 6,0 L 6,12 M 0,6 L 12,6"),
            Stroke = Brushes.White,
            StrokeThickness = 1.8,
            StrokeStartLineCap = PenLineCap.Round,
            StrokeEndLineCap = PenLineCap.Round,
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center
        };

        // --- Categories Tab Content ---
        var catRows = new StackPanel();
        var catInput = new TextBox { PlaceholderText = App.Loc["new_category"] };
        var catAddBtn = new Button
        {
            Background = PrimaryBg,
            MouseOverBackground = PrimaryHoverBg,
            PressedBackground = PrimaryHoverBg,
            Foreground = Brushes.White,
            BorderThickness = new Thickness(0),
            Height = 32,
            Width = 36,
            Padding = new Thickness(0),
            CornerRadius = new CornerRadius(4),
            ToolTip = App.Loc["add_task"],
            Content = WhitePlusIcon()
        };

        async Task ReloadCatsAsync()
        {
            var cats = await Task.Run(() => App.Svc.Cats.ListActiveAsync());
            catRows.Children.Clear();
            if (cats.Count == 0)
            {
                catRows.Children.Add(new TextBlock
                {
                    Text = App.Loc["none"],
                    Foreground = Res("InkMuted"),
                    FontSize = 13,
                    HorizontalAlignment = HorizontalAlignment.Center,
                    Margin = new Thickness(0, 80, 0, 0)
                });
                return;
            }

            for (var i = 0; i < cats.Count; i++)
            {
                var cat = cats[i];
                var isLast = i == cats.Count - 1;
                var rowGrid = new Grid { Height = 38 };
                rowGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
                rowGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
                rowGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

                var dot = new Ellipse
                {
                    Width = 9,
                    Height = 9,
                    Fill = ParseColorBrush(cat.Color),
                    VerticalAlignment = VerticalAlignment.Center,
                    Margin = new Thickness(0, 0, 10, 0)
                };
                Grid.SetColumn(dot, 0);
                rowGrid.Children.Add(dot);

                var nameText = new TextBlock
                {
                    Text = cat.Name,
                    FontSize = 13,
                    Foreground = Res("InkPrimary"),
                    VerticalAlignment = VerticalAlignment.Center,
                    TextTrimming = TextTrimming.CharacterEllipsis
                };
                Grid.SetColumn(nameText, 1);
                rowGrid.Children.Add(nameText);

                var delBtn = MakeRowDeleteButton(App.Loc["ok_delete"]);
                delBtn.Click += async (_, _) =>
                {
                    if (await Task.Run(() => App.Svc.Cats.IsInUseAsync(cat.CategoryId)))
                    {
                        ShowInfo(dlg, App.Loc["category"], App.Loc["category_in_use"]);
                        return;
                    }
                    await Task.Run(() => App.Svc.Cats.DeactivateAsync(cat.CategoryId));
                    await ReloadCatsAsync();
                };
                Grid.SetColumn(delBtn, 2);
                rowGrid.Children.Add(delBtn);

                var rowBorder = new Border
                {
                    Padding = new Thickness(12, 0, 8, 0),
                    Background = Brushes.Transparent,
                    BorderBrush = Res("RowDivider"),
                    BorderThickness = isLast ? new Thickness(0) : new Thickness(0, 0, 0, 1),
                    Child = rowGrid
                };
                rowBorder.MouseEnter += (_, _) => rowBorder.Background = Res("CardBg");
                rowBorder.MouseLeave += (_, _) => rowBorder.Background = Brushes.Transparent;
                catRows.Children.Add(rowBorder);
            }
        }

        async Task AddCatAsync()
        {
            var text = catInput.Text?.Trim();
            if (string.IsNullOrWhiteSpace(text)) return;
            await Task.Run(async () =>
            {
                var n = (await App.Svc.Cats.ListActiveAsync()).Count;
                await App.Svc.Cats.AddAsync(text, Palette[n % Palette.Length]);
            });
            catInput.Text = "";
            await ReloadCatsAsync();
        }

        catAddBtn.Click += async (_, _) => await AddCatAsync();
        catInput.KeyDown += async (_, e) =>
        {
            if (e.Key == Key.Enter) { e.Handled = true; await AddCatAsync(); }
        };

        var catAddBar = new Grid { Margin = new Thickness(0, 0, 0, 12) };
        catAddBar.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        catAddBar.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(8) });
        catAddBar.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        Grid.SetColumn(catInput, 0);
        Grid.SetColumn(catAddBtn, 2);
        catAddBar.Children.Add(catInput);
        catAddBar.Children.Add(catAddBtn);

        var catListFrame = new Border
        {
            Background = Res("SurfaceSubtleBg"),
            BorderBrush = Res("CardBorder"),
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(6),
            Height = 230,
            ClipToBounds = true,
            Child = new ScrollViewer { VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Content = catRows }
        };

        var catPanel = new StackPanel();
        catPanel.Children.Add(catAddBar);
        catPanel.Children.Add(catListFrame);

        // --- Projects Tab Content ---
        var projRows = new StackPanel();
        var projInput = new TextBox { PlaceholderText = App.Loc["new_project"] };
        var projAddBtn = new Button
        {
            Background = PrimaryBg,
            MouseOverBackground = PrimaryHoverBg,
            PressedBackground = PrimaryHoverBg,
            Foreground = Brushes.White,
            BorderThickness = new Thickness(0),
            Height = 32,
            Width = 36,
            Padding = new Thickness(0),
            CornerRadius = new CornerRadius(4),
            ToolTip = App.Loc["add_task"],
            Content = WhitePlusIcon()
        };

        async Task ReloadProjsAsync()
        {
            var projs = await Task.Run(() => App.Svc.Projs.ListActiveAsync());
            projRows.Children.Clear();
            if (projs.Count == 0)
            {
                projRows.Children.Add(new TextBlock
                {
                    Text = App.Loc["none"],
                    Foreground = Res("InkMuted"),
                    FontSize = 13,
                    HorizontalAlignment = HorizontalAlignment.Center,
                    Margin = new Thickness(0, 80, 0, 0)
                });
                return;
            }

            for (var i = 0; i < projs.Count; i++)
            {
                var proj = projs[i];
                var isLast = i == projs.Count - 1;
                var rowGrid = new Grid { Height = 38 };
                rowGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
                rowGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
                rowGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

                var icon = new SymbolIcon
                {
                    Symbol = SymbolRegular.Folder16,
                    FontSize = 14,
                    Foreground = Res("InkSecondary"),
                    VerticalAlignment = VerticalAlignment.Center,
                    Margin = new Thickness(0, 0, 10, 0)
                };
                Grid.SetColumn(icon, 0);
                rowGrid.Children.Add(icon);

                var nameText = new TextBlock
                {
                    Text = proj.Name,
                    FontSize = 13,
                    Foreground = Res("InkPrimary"),
                    VerticalAlignment = VerticalAlignment.Center,
                    TextTrimming = TextTrimming.CharacterEllipsis
                };
                Grid.SetColumn(nameText, 1);
                rowGrid.Children.Add(nameText);

                var delBtn = MakeRowDeleteButton(App.Loc["ok_delete"]);
                delBtn.Click += async (_, _) =>
                {
                    if (await Task.Run(() => App.Svc.Projs.IsInUseAsync(proj.ProjectId)))
                    {
                        ShowInfo(dlg, App.Loc["col_project"], App.Loc["project_in_use"]);
                        return;
                    }
                    await Task.Run(() => App.Svc.Projs.DeactivateAsync(proj.ProjectId));
                    await ReloadProjsAsync();
                };
                Grid.SetColumn(delBtn, 2);
                rowGrid.Children.Add(delBtn);

                var rowBorder = new Border
                {
                    Padding = new Thickness(12, 0, 8, 0),
                    Background = Brushes.Transparent,
                    BorderBrush = Res("RowDivider"),
                    BorderThickness = isLast ? new Thickness(0) : new Thickness(0, 0, 0, 1),
                    Child = rowGrid
                };
                rowBorder.MouseEnter += (_, _) => rowBorder.Background = Res("CardBg");
                rowBorder.MouseLeave += (_, _) => rowBorder.Background = Brushes.Transparent;
                projRows.Children.Add(rowBorder);
            }
        }

        async Task AddProjAsync()
        {
            var text = projInput.Text?.Trim();
            if (string.IsNullOrWhiteSpace(text)) return;
            await Task.Run(() => App.Svc.Projs.AddAsync(text));
            projInput.Text = "";
            await ReloadProjsAsync();
        }

        projAddBtn.Click += async (_, _) => await AddProjAsync();
        projInput.KeyDown += async (_, e) =>
        {
            if (e.Key == Key.Enter) { e.Handled = true; await AddProjAsync(); }
        };

        var projAddBar = new Grid { Margin = new Thickness(0, 0, 0, 12) };
        projAddBar.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        projAddBar.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(8) });
        projAddBar.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        Grid.SetColumn(projInput, 0);
        Grid.SetColumn(projAddBtn, 2);
        projAddBar.Children.Add(projInput);
        projAddBar.Children.Add(projAddBtn);

        var projListFrame = new Border
        {
            Background = Res("SurfaceSubtleBg"),
            BorderBrush = Res("CardBorder"),
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(6),
            Height = 230,
            ClipToBounds = true,
            Child = new ScrollViewer { VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Content = projRows }
        };

        var projPanel = new StackPanel();
        projPanel.Children.Add(projAddBar);
        projPanel.Children.Add(projListFrame);

        // --- Clean Windows 11 Top Tabs ---
        var tabCatIndicator = new Border { Height = 2, CornerRadius = new CornerRadius(1), Margin = new Thickness(0, 6, 0, 0) };
        var tabProjIndicator = new Border { Height = 2, CornerRadius = new CornerRadius(1), Margin = new Thickness(0, 6, 0, 0) };

        var tabCatText = new TextBlock { Text = App.Loc["col_category"], FontSize = 13, HorizontalAlignment = HorizontalAlignment.Center };
        var tabProjText = new TextBlock { Text = App.Loc["col_project"], FontSize = 13, HorizontalAlignment = HorizontalAlignment.Center };

        var tabCatBtn = new Button
        {
            Appearance = ControlAppearance.Transparent,
            BorderThickness = new Thickness(0),
            Padding = new Thickness(14, 6, 14, 0),
            Margin = new Thickness(0, 0, 4, 0),
            Content = new StackPanel { Children = { tabCatText, tabCatIndicator } }
        };
        var tabProjBtn = new Button
        {
            Appearance = ControlAppearance.Transparent,
            BorderThickness = new Thickness(0),
            Padding = new Thickness(14, 6, 14, 0),
            Content = new StackPanel { Children = { tabProjText, tabProjIndicator } }
        };

        void SelectTab(int index)
        {
            var isCat = index == 0;
            catPanel.Visibility = isCat ? Visibility.Visible : Visibility.Collapsed;
            projPanel.Visibility = isCat ? Visibility.Collapsed : Visibility.Visible;

            tabCatText.FontWeight = isCat ? FontWeights.SemiBold : FontWeights.Normal;
            tabCatText.Foreground = isCat ? Res("InkPrimary") : Res("InkSecondary");
            tabCatIndicator.Background = isCat ? Res("AccentBlue") : Brushes.Transparent;

            tabProjText.FontWeight = !isCat ? FontWeights.SemiBold : FontWeights.Normal;
            tabProjText.Foreground = !isCat ? Res("InkPrimary") : Res("InkSecondary");
            tabProjIndicator.Background = !isCat ? Res("AccentBlue") : Brushes.Transparent;
        }

        tabCatBtn.Click += (_, _) => SelectTab(0);
        tabProjBtn.Click += (_, _) => SelectTab(1);

        var tabBar = new StackPanel { Orientation = Orientation.Horizontal };
        tabBar.Children.Add(tabCatBtn);
        tabBar.Children.Add(tabProjBtn);

        var tabHeader = new Border
        {
            BorderBrush = Res("DividerBrush"),
            BorderThickness = new Thickness(0, 0, 0, 1),
            Margin = new Thickness(0, -4, 0, 14),
            Child = tabBar
        };

        var contentHost = new Grid();
        contentHost.Children.Add(catPanel);
        contentHost.Children.Add(projPanel);

        var rootPanel = new StackPanel();
        rootPanel.Children.Add(tabHeader);
        rootPanel.Children.Add(contentHost);

        SelectTab(initialTab);

        dlg = MakeDialog(owner, App.Loc["manage_cat_proj"], 440, 420, rootPanel);
        dlg.Loaded += async (_, _) =>
        {
            await ReloadCatsAsync();
            await ReloadProjsAsync();
        };
        dlg.ShowDialog();
    }

    public static async Task<bool> ShowEditTaskAsync(Window owner, TaskRowVm row)
    {
        var (cats, projs) = await Task.Run(async () =>
            (await App.Svc.Cats.ListActiveAsync(), await App.Svc.Projs.ListActiveAsync()));

        var saved = false;
        Window? dlg = null;

        var catNames = new List<string> { App.Loc["none"] };
        catNames.AddRange(cats.Select(c => c.Name));
        var catIdx = string.IsNullOrWhiteSpace(row.CategoryName) ? 0 : cats.FindIndex(c => c.Name == row.CategoryName) + 1;

        var projNames = new List<string> { App.Loc["none"] };
        projNames.AddRange(projs.Select(p => p.Name));
        var projIdx = string.IsNullOrWhiteSpace(row.ProjectName) ? 0 : projs.FindIndex(p => p.Name == row.ProjectName) + 1;

        var nameBox = new TextBox { Text = row.TaskName };
        var catCombo = new ComboBox { ItemsSource = catNames, SelectedIndex = Math.Max(0, catIdx) };
        var projCombo = new ComboBox { ItemsSource = projNames, SelectedIndex = Math.Max(0, projIdx) };
        var plannedBox = new TextBox { Text = row.PlannedMinutesValue > 0 ? row.PlannedMinutesValue.ToString() : "", PlaceholderText = "60" };
        var remarksBox = new TextBox { Text = row.Remarks ?? "", PlaceholderText = App.Loc["ph_remarks"] };

        var panel = new StackPanel();
        panel.Children.Add(FieldLabel(App.Loc["col_task"], isFirst: true));
        panel.Children.Add(nameBox);
        panel.Children.Add(FieldLabel(App.Loc["col_category"]));
        panel.Children.Add(catCombo);
        panel.Children.Add(FieldLabel(App.Loc["col_project"]));
        panel.Children.Add(projCombo);
        panel.Children.Add(FieldLabel(App.Loc["col_planned"]));
        panel.Children.Add(plannedBox);
        panel.Children.Add(FieldLabel(App.Loc["col_remarks"]));
        panel.Children.Add(remarksBox);

        var cancel = SecondaryButton(App.Loc["cancel"]);
        var save = PrimaryButton(App.Loc["save"]);
        save.IsDefault = true;
        cancel.Click += (_, _) => dlg?.Close();
        save.Click += async (_, _) =>
        {
            var newName = nameBox.Text?.Trim();
            if (string.IsNullOrWhiteSpace(newName)) return;
            long? cid = catCombo.SelectedIndex > 0 ? cats[catCombo.SelectedIndex - 1].CategoryId : null;
            long? pid = projCombo.SelectedIndex > 0 ? projs[projCombo.SelectedIndex - 1].ProjectId : null;
            int? pm = int.TryParse(plannedBox.Text?.Trim(), out var p) && p > 0 ? p : null;
            var rem = remarksBox.Text;
            await Task.Run(() => App.Svc.Tasks.UpdateAsync(row.TaskId, newName, cid, pid, pm, rem));
            saved = true;
            dlg?.Close();
        };

        dlg = MakeDialog(owner, App.Loc["edit_task"], 420, 465, panel, FooterRow(cancel, save));
        dlg.ShowDialog();
        return saved;
    }

    public static async void ShowIdle(Window? owner, IdlePeriod p)
    {
        var mins = Math.Max(1, (int)(p.EndTime - p.StartTime).TotalMinutes);
        var cls = IdleClassification.Break;
        Window? dlg = null;
        var text = new TextBlock
        {
            Text = string.Format(App.Loc["idle_msg"], $"{mins} {App.Loc["min"]}"),
            TextWrapping = TextWrapping.Wrap,
            Foreground = Res("InkPrimary"),
            FontSize = 13,
            LineHeight = 20
        };
        var bBreak = SecondaryButton(App.Loc["idle_break"]);
        var bMeet = SecondaryButton(App.Loc["idle_meeting"]);
        var bWork = PrimaryButton(App.Loc["idle_working"]);
        bWork.Click += (_, _) => { cls = IdleClassification.WasWorking; dlg?.Close(); };
        bBreak.Click += (_, _) => { cls = IdleClassification.Break; dlg?.Close(); };
        bMeet.Click += (_, _) => { cls = IdleClassification.MeetingOutside; dlg?.Close(); };

        dlg = MakeDialog(owner, App.Loc["idle_title"], 460, 0, text, FooterRow(bBreak, bMeet, bWork), autoHeight: true);
        dlg.ShowDialog();

        await App.Svc.Idles.ClassifyAsync(p.IdleId, cls);
        if (cls == IdleClassification.WasWorking && p.TaskId is long tid && tid > 0)
        {
            await App.Svc.History.AddManualAsync(tid, p.StartTime, p.EndTime);
        }
    }

    public static async void ShowForgotten(Window? owner, TimeEntry e)
    {
        var suggested = (await App.Svc.Timer.StateSnapshotAsync())?.LastHeartbeatUtc ?? DateTime.UtcNow;
        var msg = string.Format(App.Loc["forgotten_msg"], e.TaskName,
            e.StartTime.AsLocal().ToString("HH:mm"), suggested.AsLocal().ToString("HH:mm"));
        if (Confirm(owner, App.Loc["forgotten_title"], msg))
        {
            await App.Svc.Timer.CorrectRunningAsync(suggested);
        }
    }

    public static async Task<bool> ShowAddEntryAsync(Window owner)
    {
        var tasks = await App.Svc.Tasks.ListAsync();
        if (tasks.Count == 0) return false;

        var saved = false;
        Window? dlg = null;
        var combo = new ComboBox { ItemsSource = tasks.Select(t => t.TaskName).ToList(), SelectedIndex = 0, Height = 32, FontSize = 13 };
        var startBox = new TextBox { Text = DateTime.Now.AddMinutes(-30).ToString("yyyy-MM-dd HH:mm"), Height = 32, FontSize = 13 };
        var endBox = new TextBox { Text = DateTime.Now.ToString("yyyy-MM-dd HH:mm"), Height = 32, FontSize = 13 };

        var panel = new StackPanel();
        panel.Children.Add(FieldLabel(App.Loc["col_task"], isFirst: true));
        panel.Children.Add(combo);
        panel.Children.Add(FieldLabel(App.Loc["start_time"]));
        panel.Children.Add(startBox);
        panel.Children.Add(FieldLabel(App.Loc["end_time"]));
        panel.Children.Add(endBox);

        var cancel = SecondaryButton(App.Loc["cancel"]);
        var save = PrimaryButton(App.Loc["save"]);
        save.IsDefault = true;
        cancel.Click += (_, _) => dlg?.Close();
        save.Click += async (_, _) =>
        {
            if (DateTime.TryParse(startBox.Text, out var s) && DateTime.TryParse(endBox.Text, out var e))
            {
                await App.Svc.History.AddManualAsync(tasks[combo.SelectedIndex].TaskId, s.ToUniversalTime(), e.ToUniversalTime());
                saved = true;
            }
            dlg?.Close();
        };

        dlg = MakeDialog(owner, App.Loc["add_entry"], 420, 350, panel, FooterRow(cancel, save));
        dlg.ShowDialog();
        return saved;
    }

    public static async Task<bool> ShowEditEntryAsync(Window owner, HistoryRowVm row)
    {
        var cats = await App.Svc.Cats.ListActiveAsync();
        var projs = await App.Svc.Projs.ListActiveAsync();

        var saved = false;
        Window? dlg = null;

        var taskBox = new TextBox { Text = row.Task, Height = 32, FontSize = 13 };
        var catCombo = new ComboBox { ItemsSource = cats.Select(c => c.Name).ToList(), SelectedIndex = cats.FindIndex(c => c.Name == row.CategoryName), Height = 32, FontSize = 13 };
        var projCombo = new ComboBox { ItemsSource = projs.Select(p => p.Name).ToList(), SelectedIndex = projs.FindIndex(p => p.Name == row.ProjectName), Height = 32, FontSize = 13 };
        var plannedBox = new TextBox { Text = row.PlannedMinutes?.ToString() ?? "", Height = 32, FontSize = 13 };
        var remarksBox = new TextBox { Text = row.RemarksRaw ?? "", Height = 32, FontSize = 13 };
        var startBox = new TextBox { Text = row.StartUtc.ToLocalTime().ToString("yyyy-MM-dd HH:mm"), Height = 32, FontSize = 13 };
        var endBox = new TextBox { Text = row.EndUtc.ToLocalTime().ToString("yyyy-MM-dd HH:mm"), Height = 32, FontSize = 13 };

        var panel = new StackPanel();
        panel.Children.Add(FieldLabel(App.Loc["col_task"], isFirst: true));
        panel.Children.Add(taskBox);
        panel.Children.Add(FieldLabel(App.Loc["col_category"]));
        panel.Children.Add(catCombo);
        panel.Children.Add(FieldLabel(App.Loc["col_project"]));
        panel.Children.Add(projCombo);
        panel.Children.Add(FieldLabel(App.Loc["col_planned"]));
        panel.Children.Add(plannedBox);
        panel.Children.Add(FieldLabel(App.Loc["col_remarks"]));
        panel.Children.Add(remarksBox);
        panel.Children.Add(FieldLabel(App.Loc["start_time"]));
        panel.Children.Add(startBox);
        panel.Children.Add(FieldLabel(App.Loc["end_time"]));
        panel.Children.Add(endBox);

        var cancel = SecondaryButton(App.Loc["cancel"]);
        var save = PrimaryButton(App.Loc["save"]);
        save.IsDefault = true;
        cancel.Click += (_, _) => dlg?.Close();
        save.Click += async (_, _) =>
        {
            if (DateTime.TryParse(startBox.Text, out var s) && DateTime.TryParse(endBox.Text, out var e))
            {
                long? cid = catCombo.SelectedIndex >= 0 ? cats[catCombo.SelectedIndex].CategoryId : null;
                long? pid = projCombo.SelectedIndex >= 0 ? projs[projCombo.SelectedIndex].ProjectId : null;
                int? pm = int.TryParse(plannedBox.Text.Trim(), out var p) && p > 0 ? p : null;
                await App.Svc.History.CorrectAsync(
                    row.EntryId,
                    row.TaskId,
                    s.ToUniversalTime(),
                    e.ToUniversalTime(),
                    taskBox.Text.Trim(),
                    cid,
                    pid,
                    pm,
                    string.IsNullOrWhiteSpace(remarksBox.Text) ? null : remarksBox.Text);
                saved = true;
            }
            dlg?.Close();
        };

        var scroll = new ScrollViewer
        {
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
            MaxHeight = 440,
            Content = panel
        };

        dlg = MakeDialog(owner, App.Loc["edit"], 440, 560, scroll, FooterRow(cancel, save));
        dlg.ShowDialog();
        return saved;
    }
}
