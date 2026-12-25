using System.ComponentModel;
using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using WorkTracker.App.ViewModels;

namespace WorkTracker.App;

/// <summary>Shows the full text as a tooltip only when the TextBlock text is cut off.</summary>
public static class AutoToolTip
{
    public static readonly DependencyProperty IsEnabledProperty = DependencyProperty.RegisterAttached(
        "IsEnabled", typeof(bool), typeof(AutoToolTip), new PropertyMetadata(false, OnIsEnabledChanged));

    public static void SetIsEnabled(DependencyObject d, bool value) => d.SetValue(IsEnabledProperty, value);
    public static bool GetIsEnabled(DependencyObject d) => (bool)d.GetValue(IsEnabledProperty);

    private static readonly DependencyPropertyDescriptor? TextDescriptor =
        DependencyPropertyDescriptor.FromProperty(TextBlock.TextProperty, typeof(TextBlock));

    private static void OnIsEnabledChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is not TextBlock tb) return;
        tb.Loaded -= OnLayoutChanged;
        tb.SizeChanged -= OnSizeChanged;
        tb.DataContextChanged -= OnDataContextChanged;
        TextDescriptor?.RemoveValueChanged(tb, OnTextChanged);
        if (e.NewValue is true)
        {
            tb.Loaded += OnLayoutChanged;
            tb.SizeChanged += OnSizeChanged;
            tb.DataContextChanged += OnDataContextChanged;
            TextDescriptor?.AddValueChanged(tb, OnTextChanged);
            if (tb.IsLoaded) Update(tb);
        }
        else
        {
            tb.ToolTip = null;
        }
    }

    private static void OnLayoutChanged(object? sender, RoutedEventArgs e)
    {
        if (sender is TextBlock tb) Update(tb);
    }

    private static void OnSizeChanged(object? sender, SizeChangedEventArgs e)
    {
        if (sender is TextBlock tb) Update(tb);
    }

    private static void OnDataContextChanged(object? sender, DependencyPropertyChangedEventArgs e)
    {
        if (sender is TextBlock tb) Update(tb);
    }

    private static void OnTextChanged(object? sender, EventArgs e)
    {
        if (sender is TextBlock tb) Update(tb);
    }

    private static void Update(TextBlock tb)
    {
        var text = tb.Text;
        if (string.IsNullOrEmpty(text) || tb.ActualWidth <= 0)
        {
            tb.ToolTip = null;
            return;
        }

        var typeface = new Typeface(tb.FontFamily, tb.FontStyle, tb.FontWeight, tb.FontStretch);
        var formatted = new FormattedText(
            text,
            CultureInfo.CurrentUICulture,
            tb.FlowDirection,
            typeface,
            tb.FontSize,
            Brushes.Black,
            VisualTreeHelper.GetDpi(tb).PixelsPerDip);
        var available = tb.ActualWidth - tb.Padding.Left - tb.Padding.Right;
        tb.ToolTip = formatted.Width > available + 0.5 ? text : null;
    }
}

/// <summary>Lets a Thumb in the table header drag-resize a shared <see cref="ColumnLayout"/> column.</summary>
public static class ColumnResize
{
    public static readonly DependencyProperty LayoutProperty = DependencyProperty.RegisterAttached(
        "Layout", typeof(ColumnLayout), typeof(ColumnResize), new PropertyMetadata(null, OnChanged));

    public static readonly DependencyProperty ColumnProperty = DependencyProperty.RegisterAttached(
        "Column", typeof(string), typeof(ColumnResize), new PropertyMetadata(null, OnChanged));

    public static void SetLayout(DependencyObject d, ColumnLayout? value) => d.SetValue(LayoutProperty, value);
    public static ColumnLayout? GetLayout(DependencyObject d) => (ColumnLayout?)d.GetValue(LayoutProperty);

    public static void SetColumn(DependencyObject d, string? value) => d.SetValue(ColumnProperty, value);
    public static string? GetColumn(DependencyObject d) => (string?)d.GetValue(ColumnProperty);

    private static void OnChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is not Thumb thumb) return;
        thumb.DragDelta -= OnDragDelta;
        thumb.DragDelta += OnDragDelta;
    }

    private static void OnDragDelta(object sender, DragDeltaEventArgs e)
    {
        if (sender is not Thumb thumb) return;
        var layout = GetLayout(thumb);
        var column = GetColumn(thumb);
        if (layout is null || string.IsNullOrEmpty(column)) return;
        layout.Resize(column, e.HorizontalChange);
    }
}
