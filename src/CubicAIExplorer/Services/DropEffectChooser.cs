using System.IO;
using System.Windows;

namespace CubicAIExplorer.Services;

/// <summary>
/// Decides what a file drop does, by Explorer's rules: Ctrl copies, Shift moves, and
/// with no key a drop on the same volume moves while a drop on another volume (or a
/// network share) copies. The answer is always one of the effects the drag source
/// allows - anything else makes Windows show the no-drop cursor and refuse the drop.
/// Works on the path strings only; it never touches the disk (it runs on every mouse move).
/// </summary>
public static class DropEffectChooser
{
    public static DragDropEffects Choose(
        DragDropEffects allowedEffects,
        DragDropKeyStates keyStates,
        string? firstSourcePath,
        string? destinationPath)
    {
        if (string.IsNullOrWhiteSpace(firstSourcePath) || string.IsNullOrWhiteSpace(destinationPath))
            return DragDropEffects.None;

        // A folder dropped onto itself.
        if (IsSamePath(firstSourcePath, destinationPath))
            return DragDropEffects.None;

        var canCopy = allowedEffects.HasFlag(DragDropEffects.Copy);
        var canMove = allowedEffects.HasFlag(DragDropEffects.Move);
        if (!canCopy && !canMove)
            return DragDropEffects.None;

        var ctrl = keyStates.HasFlag(DragDropKeyStates.ControlKey);
        var shift = keyStates.HasFlag(DragDropKeyStates.ShiftKey);

        bool wantMove;
        if (ctrl && !shift)
            wantMove = false;
        else if (shift && !ctrl)
            wantMove = true;
        else
            wantMove = IsSameVolume(firstSourcePath, destinationPath);

        if (wantMove && !canMove)
            wantMove = false;
        else if (!wantMove && !canCopy)
            wantMove = true;

        // Moving something into the folder it is already in does nothing in Explorer;
        // here it is refused so the cursor says so.
        if (wantMove && IsSamePath(GetParent(firstSourcePath), destinationPath))
            return DragDropEffects.None;

        return wantMove ? DragDropEffects.Move : DragDropEffects.Copy;
    }

    /// <summary>
    /// A drag without real files (see <see cref="VirtualFileDrop"/>): there is no source
    /// volume to compare, the content is written out fresh - a copy. Move only when that is
    /// all the source allows; it then removes its own item.
    /// </summary>
    public static DragDropEffects ChooseForVirtualFiles(DragDropEffects allowedEffects, string? destinationPath)
    {
        if (string.IsNullOrWhiteSpace(destinationPath))
            return DragDropEffects.None;
        if (allowedEffects.HasFlag(DragDropEffects.Copy))
            return DragDropEffects.Copy;
        return allowedEffects.HasFlag(DragDropEffects.Move) ? DragDropEffects.Move : DragDropEffects.None;
    }

    public static bool IsSameVolume(string sourcePath, string destinationPath)
    {
        var sourceRoot = GetRoot(sourcePath);
        var destinationRoot = GetRoot(destinationPath);
        return sourceRoot.Length > 0
            && string.Equals(sourceRoot, destinationRoot, StringComparison.OrdinalIgnoreCase);
    }

    private static string GetRoot(string path)
    {
        try
        {
            return (Path.GetPathRoot(path) ?? string.Empty).TrimEnd('\\', '/');
        }
        catch (ArgumentException)
        {
            return string.Empty;
        }
    }

    private static string? GetParent(string path)
    {
        try
        {
            return Path.GetDirectoryName(path.TrimEnd('\\', '/'));
        }
        catch (ArgumentException)
        {
            return null;
        }
    }

    private static bool IsSamePath(string? left, string? right)
    {
        return left != null
            && right != null
            && string.Equals(left.TrimEnd('\\', '/'), right.TrimEnd('\\', '/'), StringComparison.OrdinalIgnoreCase);
    }
}
