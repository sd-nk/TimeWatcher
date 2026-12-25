using System.ComponentModel;
using System.Windows;

namespace WorkTracker.App.ViewModels;

/// <summary>
/// Shared column widths for one table. The header and every row bind to the same
/// layout, so dragging a column border resizes all of them together.
/// </summary>
public sealed class ColumnLayout : INotifyPropertyChanged
{
    private readonly Dictionary<string, double> _widths = new();
    private readonly Dictionary<string, double> _mins = new();
    private readonly Dictionary<string, double> _maxs = new();

    public static ColumnLayout Create(params (string Key, double Width, double Min, double Max)[] columns)
    {
        var layout = new ColumnLayout();
        foreach (var (key, width, min, max) in columns)
        {
            layout._widths[key] = width;
            layout._mins[key] = min;
            layout._maxs[key] = max;
        }
        return layout;
    }

    public GridLength this[string key] => new(_widths.TryGetValue(key, out var w) ? w : 0);

    public void Resize(string key, double delta)
    {
        if (!_widths.TryGetValue(key, out var current)) return;
        var next = Math.Clamp(current + delta, _mins[key], _maxs[key]);
        if (Math.Abs(next - current) < 0.01) return;
        _widths[key] = next;
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs("Item[]"));
    }

    public event PropertyChangedEventHandler? PropertyChanged;
}
