using System.Globalization;
using System.Windows.Controls;
using System.Windows.Data;

namespace CubicAIExplorer.Converters;

/// <summary>
/// True when a <see cref="TreeViewItem"/> is the last child of its parent, so the
/// classic connector line can stop at the item instead of running on downwards.
/// Values are (the item, its parent's item count); the count is only there so the
/// result is recomputed when siblings are added or removed.
/// </summary>
public sealed class TreeLineConverter : IMultiValueConverter
{
    public object Convert(object[] values, Type targetType, object parameter, CultureInfo culture)
    {
        if (values.Length == 0 || values[0] is not TreeViewItem item)
            return false;

        var parent = ItemsControl.ItemsControlFromItemContainer(item);
        if (parent == null)
            return false;

        var index = parent.ItemContainerGenerator.IndexFromContainer(item);
        return index >= 0 && index == parent.Items.Count - 1;
    }

    public object[] ConvertBack(object value, Type[] targetTypes, object parameter, CultureInfo culture)
        => throw new NotSupportedException();
}
