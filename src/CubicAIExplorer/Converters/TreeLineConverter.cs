using System.Globalization;
using System.Windows.Controls;
using System.Windows.Data;

namespace CubicAIExplorer.Converters;

/// <summary>
/// True when a <see cref="TreeViewItem"/> is the last child of its parent, so the
/// classic connector line can stop at the item instead of running on downwards.
/// </summary>
public sealed class TreeLineConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
    {
        if (value is not TreeViewItem item)
            return false;

        var parent = ItemsControl.ItemsControlFromItemContainer(item);
        if (parent == null)
            return false;

        var index = parent.ItemContainerGenerator.IndexFromContainer(item);
        return index >= 0 && index == parent.Items.Count - 1;
    }

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
        => throw new NotSupportedException();
}
