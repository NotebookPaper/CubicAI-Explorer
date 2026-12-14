using System.Collections.ObjectModel;
using System.Collections.Specialized;
using System.ComponentModel;

namespace CubicAIExplorer.ViewModels;

/// <summary>
/// An <see cref="ObservableCollection{T}"/> whose whole content can be swapped without one
/// change notification per item: filling a list of thousands of rows with Add made the bound
/// view handle thousands of events on the UI thread, on every load, sort and filter keystroke.
/// </summary>
public sealed class RangeObservableCollection<T> : ObservableCollection<T>
{
    /// <summary>
    /// Replaces the content with <paramref name="items"/>. Listeners see what Clear() followed by
    /// the Adds told them, in at most two Reset notifications: one for the emptied collection
    /// (skipped when it was empty already; it is what makes a bound list drop its selection,
    /// exactly as Clear() did) and one for the new content.
    /// </summary>
    public void ReplaceAll(IEnumerable<T> items)
    {
        CheckReentrancy();

        if (Items.Count > 0)
        {
            Items.Clear();
            RaiseReset();
        }

        foreach (var item in items)
            Items.Add(item);

        if (Items.Count > 0)
            RaiseReset();
    }

    // Clearing an empty collection is not a change; skipping it keeps a folder load to one Reset.
    protected override void ClearItems()
    {
        if (Count > 0)
            base.ClearItems();
    }

    private void RaiseReset()
    {
        OnPropertyChanged(new PropertyChangedEventArgs(nameof(Count)));
        OnPropertyChanged(new PropertyChangedEventArgs("Item[]"));
        OnCollectionChanged(new NotifyCollectionChangedEventArgs(NotifyCollectionChangedAction.Reset));
    }
}
