namespace CubicAIExplorer.Services;

public sealed class NavigationService
{
    private readonly Stack<string> _backStack = new();
    private readonly Stack<string> _forwardStack = new();
    private string? _currentPath;

    public string? CurrentPath => _currentPath;
    public bool CanGoBack => _backStack.Count > 0;
    public bool CanGoForward => _forwardStack.Count > 0;
    public string? BackPath => _backStack.Count > 0 ? _backStack.Peek() : null;
    public string? ForwardPath => _forwardStack.Count > 0 ? _forwardStack.Peek() : null;

    public event EventHandler<string>? Navigated;

    public void NavigateTo(string path)
    {
        if (_currentPath == path) return;

        if (_currentPath != null)
            _backStack.Push(_currentPath);

        _forwardStack.Clear();
        _currentPath = path;
        Navigated?.Invoke(this, path);
    }

    /// <summary>Folders Back would visit, nearest first (the Back button's drop-down list).</summary>
    public IReadOnlyList<string> BackHistory => _backStack.ToArray();

    /// <summary>Folders Forward would visit, nearest first.</summary>
    public IReadOnlyList<string> ForwardHistory => _forwardStack.ToArray();

    /// <summary>Goes back <paramref name="steps"/> entries, raising <see cref="Navigated"/> once.</summary>
    public string? GoBack(int steps = 1)
    {
        if (!CanGoBack || steps < 1) return null;

        Shift(_backStack, _forwardStack, steps);
        Navigated?.Invoke(this, _currentPath!);
        return _currentPath;
    }

    /// <summary>Goes forward <paramref name="steps"/> entries, raising <see cref="Navigated"/> once.</summary>
    public string? GoForward(int steps = 1)
    {
        if (!CanGoForward || steps < 1) return null;

        Shift(_forwardStack, _backStack, steps);
        Navigated?.Invoke(this, _currentPath!);
        return _currentPath;
    }

    private void Shift(Stack<string> from, Stack<string> to, int steps)
    {
        for (var i = 0; i < steps && from.Count > 0; i++)
        {
            if (_currentPath != null)
                to.Push(_currentPath);

            _currentPath = from.Pop();
        }
    }
}
