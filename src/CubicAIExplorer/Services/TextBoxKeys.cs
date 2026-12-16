using System.Windows.Input;

namespace CubicAIExplorer.Services;

/// <summary>
/// Which keys belong to a text box while it has keyboard focus. The main window binds
/// Ctrl+C / X / V, Delete, F2, Backspace and others to file commands; with the caret in
/// the address bar, the filter, a search box or the rename box those keys must edit the
/// text (or do nothing) and never reach the files.
/// </summary>
public static class TextBoxKeys
{
    public static bool BelongsToTextBox(Key key, ModifierKeys modifiers)
    {
        // Alt combinations stay with the window: Alt+Left / Right (back / forward), Alt+Enter, Alt+D.
        if (modifiers.HasFlag(ModifierKeys.Alt) || modifiers.HasFlag(ModifierKeys.Windows))
            return false;

        switch (key)
        {
            // Caret movement and deleting, with or without Ctrl / Shift
            // (Shift+Delete cuts, Ctrl+Insert copies, Shift+Insert pastes).
            case Key.Delete:
            case Key.Back:
            case Key.Home:
            case Key.End:
            case Key.Left:
            case Key.Right:
            case Key.Up:
            case Key.Down:
            case Key.Insert:
                return true;

            // Rename: there is no file to rename while typing.
            case Key.F2:
                return modifiers == ModifierKeys.None;

            // Clipboard, select all, undo / redo - and Ctrl+D, which duplicates files.
            case Key.C:
            case Key.X:
            case Key.V:
            case Key.A:
            case Key.Z:
            case Key.Y:
            case Key.D:
                return modifiers.HasFlag(ModifierKeys.Control);

            default:
                return false;
        }
    }
}
