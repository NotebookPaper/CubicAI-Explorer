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
            // A folder that cannot be read expands to nothing, as before.
            var subdirs = await Task.Run(() => LoadChildEntries());
            PopulateChildren(subdirs ?? []);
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
            var kept = Children.Where(c => !c.IsPlaceholder)
                .Select(c => c.FullPath)
                .ToHashSet(StringComparer.OrdinalIgnoreCase);
            // The kept nodes are not looked at again here: checking them would be thrown away.
            var subdirs = await Task.Run(() => LoadChildEntries(kept.Contains));

            // The folder could not be read (share gone): the nodes stay as they are. Merging
            // an empty list would remove every child, and the selected one with them.
            if (subdirs == null)
                return;

            MergeChildren(subdirs);
            foreach (var child in Children)
            {
                if (child.IsExpanded && kept.Contains(child.FullPath))
                    _ = child.ReloadChildrenAsync();
            }

            // Also picks up the kept children an interrupted check had not reached yet.
            _ = CheckExpandersAsync(++_childListVersion);
        }
        finally
        {
            _isLoadingChildren = false;
        }
    }

    /// <summary>
    /// Brings this node in line with a listing of its folder that somebody else already made
    /// (the file list showing it): no disk access here, apart from the background sub-folder
    /// check of the folders that are new.
    /// </summary>
    public void SyncChildren(IEnumerable<FileSystemItem> folders)
    {
        if (IsPlaceholder || _isLoadingChildren)
            return;

        var subdirs = folders
            .OrderBy(static item => item.Name, NaturalStringComparer.Instance)
            .Select(static item => (item, (bool?)null))
            .ToList();

        if (!_hasLoadedChildren)
        {
            // Never expanded: only the expander can be out of date.
            _expanderUnchecked = false;
            if (subdirs.Count == 0)
                Children.Clear();
            else if (Children.Count == 0)
                Children.Add(CreatePlaceholder(_fileSystemService));
            return;
        }

        if (MergeChildren(subdirs))
            _ = CheckExpandersAsync(++_childListVersion);
    }

    /// <summary>
    /// After a file operation changed this folder: re-reads the children if they are loaded
    /// (one listing), otherwise only finds out whether the node needs an expander.
    /// </summary>
    public async Task RefreshAsync()
    {
        if (IsPlaceholder || _isLoadingChildren)
            return;

        if (_hasLoadedChildren)
        {
            await ReloadChildrenAsync();
            return;
        }

        var showHidden = ShowHidden;
        bool hasSubdirs;
        try
        {
            hasSubdirs = await Task.Run(() => _fileSystemService.HasSubDirectories(FullPath, showHidden));
        }
        catch
        {
            return;
        }

        if (_hasLoadedChildren || _isLoadingChildren)
            return;

        _expanderUnchecked = false;
        if (!hasSubdirs)
            Children.Clear();
        else if (Children.Count == 0)
            Children.Add(CreatePlaceholder(_fileSystemService));
    }

    // Makes Children match the listing while the nodes that stay are left where they are: a
    // Clear would take the selected node's container away, and the TreeView then selects (and
    // the window browses to) its parent. Returns whether a node was added.
    private bool MergeChildren(List<(FileSystemItem Item, bool? HasSubdirs)> subdirs)
    {
        var wanted = subdirs.Select(static s => s.Item.FullPath).ToHashSet(StringComparer.OrdinalIgnoreCase);
        for (var i = Children.Count - 1; i >= 0; i--)
        {
            var child = Children[i];
            if (child.IsPlaceholder || !wanted.Contains(child.FullPath))
            {
                child.StopExpanderChecks();
                Children.RemoveAt(i);
            }
        }

        var existing = Children.ToDictionary(static c => c.FullPath, StringComparer.OrdinalIgnoreCase);
        var added = false;
        for (var i = 0; i < subdirs.Count; i++)
        {
            var (dir, hasSubdirs) = subdirs[i];
            if (!existing.TryGetValue(dir.FullPath, out var node))
            {
                Children.Insert(i, CreateChildNode(dir, hasSubdirs));
                added = true;
                continue;
            }

            if (!ReferenceEquals(Children[i], node))
                Children.Move(Children.IndexOf(node), i);

            // Renamed in case only.
            if (!string.Equals(node.Name, dir.Name, StringComparison.Ordinal))
            {
                node.Name = dir.Name;
                node.FullPath = dir.FullPath;
            }
        }

        return added;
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
    // Null when the folder could not be read.
    private List<(FileSystemItem Item, bool? HasSubdirs)>? LoadChildEntries(Func<string, bool>? skipCheck = null)
    {
        var showHidden = ShowHidden;
        var subdirs = _fileSystemService.TryGetSubDirectories(FullPath, showHidden);
        if (subdirs == null)
            return null;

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
