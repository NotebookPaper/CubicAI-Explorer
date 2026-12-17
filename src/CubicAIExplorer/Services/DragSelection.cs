using System.Windows.Input;

namespace CubicAIExplorer.Services;

/// <summary>
/// A list with extended selection collapses the selection to the pressed item on
/// mouse-down. Pressing one of several selected items is how a drag of all of them
/// starts, so that press must leave the selection alone; the collapse happens on
/// mouse-up instead, if no drag followed (as in Explorer).
/// </summary>
public static class DragSelection
{
    public static bool KeepsSelectionOnPress(bool pressedItemIsSelected, int selectedCount, int clickCount, ModifierKeys modifiers)
    {
        // Ctrl / Shift presses change the selection themselves; a double-click opens the item.
        return pressedItemIsSelected
            && selectedCount > 1
            && clickCount == 1
            && modifiers == ModifierKeys.None;
    }
}
