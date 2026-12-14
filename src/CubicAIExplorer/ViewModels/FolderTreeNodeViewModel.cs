using System.Collections.ObjectModel;
using System.Diagnostics;
using System.IO;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.ComponentModel;
using CubicAIExplorer.Models;
using CubicAIExplorer.Services;

namespace CubicAIExplorer.ViewModels;

public partial class FolderTreeNodeViewModel : ObservableObject
{
    private readonly IFileSystemService _fileSystemService;
    private readonly Func<bool>? _showHiddenProvider;
    private bool _hasLoadedChildren;
    private bool _isLoadingChildren;
    private int _childListVersion;

    // Shown with an expander although nobody has looked yet whether there are sub-folders.
    private bool _expanderUnchecked;

    // Collapsed (or under a collapsed folder, or dropped from the tree): nobody sees the
    // children, so their checks wait until the node is expanded again.
    private bool _expanderChecksStopped;

    // Time the first listing may spend finding out which children have sub-folders. On a local
    // disk every child is checked well within it; on a network share (one or more round trips
    // per child) the rest is checked in the background after the children are already shown.
    private const int ExpanderCheckBudgetMs = 200;
    private const int ExpanderCheckBatchSize = 32;

    [ObservableProperty]
    private string _name = string.Empty;

    [ObservableProperty]
    private string _fullPath = string.Empty;

    [ObservableProperty]
    private bool _isExpanded;

    [ObservableProperty]
    private bool _isSelected;

    [ObservableProperty]
    private bool _isPlaceholder;

    /// <summary>
    /// Attributes the parent's listing returned for this folder (0 when unknown, e.g. a drive);
    /// lets the icon be chosen without looking at the folder again.
    /// </summary>
    public FileAttributes Attributes { get; init; }

    public ObservableCollection<FolderTreeNodeViewModel> Children { get; } = [];

    public FolderTreeNodeViewModel(IFileSystemService fileSystemService, Func<bool>? showHiddenProvider = null)
    {
        _fileSystemService = fileSystemService;
        _showHiddenProvider = showHiddenProvider;
    }

    private bool ShowHidden => _showHiddenProvider?.Invoke() ?? false;

    partial void OnIsExpandedChanged(bool value)
    {
        if (!value)
        {
            StopExpanderChecks();
        }
        else if (!_hasLoadedChildren)
        {
            _expanderChecksStopped = false;
            _ = LoadChildrenAsync();
        }
        else
        {
            ResumeExpanderChecks();
        }
    }

    /// <summary>
    /// Stops the background sub-folder checks of this node and everything below it; a check
    /// already on its way to the disk finishes, no new one starts. Expanding the node again
    /// checks what is left.
    /// </summary>
    public void StopExpanderChecks()
    {
        _expanderChecksStopped = true;
        _childListVersion++;
        foreach (var child in Children)
        {
            if (child._hasLoadedChildren)
                child.StopExpanderChecks();
        }
    }

    private void ResumeExpanderChecks()
    {
        _expanderChecksStopped = false;
        _ = CheckExpandersAsync(++_childListVersion);
        foreach (var child in Children)
        {
            if (child.IsExpanded && child._hasLoadedChildren)
                child.ResumeExpanderChecks();
        }
    }

    public async Task LoadChildrenAsync()
    {
        if (_hasLoadedChildren || _isLoadingChildren)
            return;

        _hasLoadedChildren = true;
        _isLoadingChildren = true;
        _expanderUnchecked = false;
        Children.Clear();
        Children.Add(CreatePlaceholder(_fileSystemService));

        try
        {
            var subdirs = await Task.Run(() => LoadChildEntries());
            PopulateChildren(subdirs);
        }
        finally
        {
            _isLoadingChildren = false;
        }
    }

    /// <summary>
    /// Re-reads this node's children from disk (e.g. after the hidden-files
    /// setting changed), preserving already-expanded descendants where possible.
    /// </summary>
    public async Task ReloadChildrenAsync()
    {
        if (!_hasLoadedChildren || _isLoadingChildren)
            return;

        _isLoadingChildren = true;
        try
        {
            var previous = Children.Where(c => !c.IsPlaceholder)
                .ToDictionary(c => c.FullPath, StringComparer.OrdinalIgnoreCase);
            // The kept nodes are not looked at again here: checking them would be thrown away.
            var subdirs = await Task.Run(() => LoadChildEntries(previous.ContainsKey));

            Children.Clear();
            foreach (var (dir, hasSubdirs) in subdirs)
            {
                if (previous.TryGetValue(dir.FullPath, out var existing))
                {
                    Children.Add(existing);
                    if (existing.IsExpanded)
                        _ = existing.ReloadChildrenAsync();
                }
                else
                {
                    Children.Add(CreateChildNode(dir, hasSubdirs));
                }
            }

            // Also picks up the kept children an interrupted check had not reached yet.
            _ = CheckExpandersAsync(++_childListVersion);
        }
        finally
        {
            _isLoadingChildren = false;
        }
    }

    public static FolderTreeNodeViewModel CreateDriveNode(IFileSystemService fs, string name, string path,
        Func<bool>? showHiddenProvider = null)
    {
        var node = new FolderTreeNodeViewModel(fs, showHiddenProvider)
        {
            Name = name,
            FullPath = path
        };
        node.Children.Add(CreatePlaceholder(fs));
        return node;
    }

    private static FolderTreeNodeViewModel CreatePlaceholder(IFileSystemService fs)
        => new(fs) { Name = "Loading...", IsPlaceholder = true };

    // HasSubdirs is null for the children there was no time to check (see ExpanderCheckBudgetMs)
    // and for those skipCheck picks out.
    private List<(FileSystemItem Item, bool? HasSubdirs)> LoadChildEntries(Func<string, bool>? skipCheck = null)
    {
        var showHidden = ShowHidden;
        var subdirs = _fileSystemService.GetSubDirectories(FullPath, showHidden);
        var entries = new List<(FileSystemItem Item, bool? HasSubdirs)>(subdirs.Count);
        var timer = Stopwatch.StartNew();
        foreach (var dir in subdirs)
        {
            bool? hasSubdirs = skipCheck?.Invoke(dir.FullPath) != true && timer.ElapsedMilliseconds < ExpanderCheckBudgetMs
                ? _fileSystemService.HasSubDirectories(dir.FullPath, showHidden)
                : null;
            entries.Add((dir, hasSubdirs));
        }

        return entries;
    }

    // Children that could not be checked in time start with an expander (as Explorer does for
    // network folders) and lose it here if they turn out to have no sub-folders, so the tree
    // ends up exactly as if every child had been checked before it was shown.
    private async Task CheckExpandersAsync(int version)
    {
        if (_expanderChecksStopped)
            return;

        var nodes = Children.Where(static c => c._expanderUnchecked).ToList();
        if (nodes.Count == 0)
            return;

        var showHidden = ShowHidden;
        try
        {
            foreach (var batch in nodes.Chunk(ExpanderCheckBatchSize))
            {
                var hasSubdirs = await Task.Run(() => batch
                    .AsParallel().AsOrdered().WithDegreeOfParallelism(4)
                    .Select(node => _fileSystemService.HasSubDirectories(node.FullPath, showHidden))
                    .ToArray());

                // The child list was reloaded meanwhile (that reload does its own checks), or
                // the node was collapsed (expanding it again checks the rest).
                if (version != _childListVersion)
                    return;

                for (var i = 0; i < batch.Length; i++)
                {
                    var node = batch[i];
                    node._expanderUnchecked = false;
                    if (!hasSubdirs[i] && !node._hasLoadedChildren && !node.IsExpanded)
                        node.Children.Clear();
                }
            }
        }
        catch
        {
            // Best effort: an expander that should have gone goes when the node is expanded.
        }
    }

    private FolderTreeNodeViewModel CreateChildNode(FileSystemItem dir, bool? hasSubdirs)
    {
        var child = new FolderTreeNodeViewModel(_fileSystemService, _showHiddenProvider)
        {
            Name = dir.Name,
            FullPath = dir.FullPath,
            Attributes = dir.Attributes,
            _expanderUnchecked = hasSubdirs == null
        };
        if (hasSubdirs != false)
            child.Children.Add(CreatePlaceholder(_fileSystemService));
        return child;
    }

    private void PopulateChildren(List<(FileSystemItem Item, bool? HasSubdirs)> subdirs)
    {
        Children.Clear();

        foreach (var (dir, hasSubdirs) in subdirs)
            Children.Add(CreateChildNode(dir, hasSubdirs));

        _ = CheckExpandersAsync(++_childListVersion);
    }
}
