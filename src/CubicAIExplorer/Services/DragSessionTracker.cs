namespace CubicAIExplorer.Services;

/// <summary>What was read from the data of one drag, once, while it is over the window.</summary>
public sealed class DragSessionInfo
{
    /// <summary>The first real file or folder of the drag (CF_HDROP), or null.</summary>
    public string? FirstPath { get; init; }

    /// <summary>No real files, but file contents offered by the source (zip folder item, attachment).</summary>
    public bool HasVirtualFiles { get; init; }

    /// <summary>The refusal of this drag is already in dragdrop.log.</summary>
    public bool RefusalLogged { get; set; }
}

/// <summary>
/// DragOver arrives on every mouse move, and reading a drag's file list asks the program
/// the files come from. The list is therefore read once per drag. "The same drag" cannot
/// be told from the data object alone - WPF may hand out a new wrapper for every event -
/// so an event also belongs to the running drag when it follows the previous one closely
/// (Windows keeps calling DragOver while a drag rests on a window). A drop ends the drag.
/// </summary>
public sealed class DragSessionTracker
{
    /// <summary>A pause between drag events longer than this starts a new reading.</summary>
    public const int SessionGapMs = 1000;

    private WeakReference<object>? _data;
    private long _lastEventMs;
    private DragSessionInfo? _info;

    public DragSessionInfo Get(object data, long nowMs, Func<DragSessionInfo> read)
    {
        var sameDrag = _info != null
            && ((_data != null && _data.TryGetTarget(out var known) && ReferenceEquals(known, data))
                || nowMs - _lastEventMs <= SessionGapMs);
        _lastEventMs = nowMs;
        if (!sameDrag)
        {
            _info = read();
            _data = new WeakReference<object>(data);
        }

        return _info!;
    }

    public void End()
    {
        _info = null;
        _data = null;
    }
}
