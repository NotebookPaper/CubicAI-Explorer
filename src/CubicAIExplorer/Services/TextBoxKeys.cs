using System.Windows.Input;

namespace CubicAIExplorer.Services;

/// <summary>
/// Which keys belong to a text box while it has keyboard focus. The main window binds
/// Ctrl+C / X / V, Delete, F2, Backspace, Ctrl+N, Ctrl+R and others to file commands;
/// with the caret in the address bar, the filter, a search box or the rename box those
/// keys must edit the text (or do nothing) and never reach the files.
///
/// The rule is the other way round from a list of "keys to hold back": every Ctrl
/// shortcut stays with the text box unless it is one of the few that make sense while
/// typing, as in Explorer's address bar - so a file shortcut added to the window later
/// is held back without anybody remembering to list it here.
/// </summary>
public static class TextBoxKeys
{
    public static bool BelongsToTextBox(Key key, ModifierKeys modifiers)
    {
        // Alt combinations stay with the window: the menu, Alt+Left / Right (back / forward),
        // Alt+Enter, Alt+D. That includes AltGr (Ctrl+Alt), which types characters.
        if (modifiers.HasFlag(ModifierKeys.Alt) || modifiers.HasFlag(ModifierKeys.Windows))
            return false;

        if (modifiers.HasFlag(ModifierKeys.Control))
            return !ReachesWindowWithCtrl(key);

        switch (key)
        {
            // Caret movement and deleting, with or without Shift
            // (Shift+Delete cuts, Shift+Insert pastes).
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
                return true;

            // Letters, digits, Enter, Escape, Tab: the text box's own business, and marking
            // them here would stop the text from being typed. F4 (address bar), F5
            // (refresh), F6 - F8 and F11 (panes, preview, fullscreen) change no file and
            // work from a text box, as F4 / F5 / F6 / F11 do in Explorer.
            default:
                return false;
        }
    }

    // The Ctrl shortcuts that work while typing.
    private static bool ReachesWindowWithCtrl(Key key)
    {
        switch (key)
        {
            // Address bar (Ctrl+Shift+L: the right pane's).
            case Key.L:
            // Tabs: next / previous, new, reopen closed (Ctrl+Shift+T), close.
            case Key.Tab:
            case Key.PageUp:
            case Key.PageDown:
            case Key.T:
            case Key.W:
            case Key.F4:
            // Search.
            case Key.F:
            case Key.E:
            // Panels (Ctrl+1 .. Ctrl+5).
            case Key.D1:
            case Key.D2:
            case Key.D3:
            case Key.D4:
            case Key.D5:
                return true;

            // Everything else - Ctrl+C / X / V / A / Z / Y for the text, and Ctrl+N (new
            // folder), Ctrl+R (copy path), Ctrl+D (duplicate), Ctrl+B (bookmark),
            // Ctrl+Shift+N / A / Z for the files - stays out of the window.
            default:
                return false;
        }
    }
}
