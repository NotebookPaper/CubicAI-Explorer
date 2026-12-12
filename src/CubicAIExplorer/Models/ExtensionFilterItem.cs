using CommunityToolkit.Mvvm.ComponentModel;

namespace CubicAIExplorer.Models;

/// <summary>
/// One row of the Filters panel: a file extension present in the current folder,
/// how many files have it, and whether the list is currently narrowed to it.
/// </summary>
public sealed partial class ExtensionFilterItem : ObservableObject
{
    public ExtensionFilterItem(string extension, int count)
    {
        Extension = extension;
        Count = count;
    }

    /// <summary>Lower-case extension including the dot; empty for files without one.</summary>
    public string Extension { get; }

    public int Count { get; }

    public string DisplayText => $"{(Extension.Length == 0 ? "No Extension" : Extension)} ({Count})";

    [ObservableProperty]
    private bool _isChecked;
}
