using System.Collections.Specialized;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;

namespace CubicAIExplorer.Controls;

/// <summary>
/// Items panel for the Tiles view: lays equally sized items out left to right in rows, like a
/// horizontal <see cref="WrapPanel"/>, but only creates the containers of the rows in view (plus
/// one row above and below). A plain WrapPanel builds a container - template, bindings, icon -
/// for every item of the folder before the first tile shows.
/// <para>
/// All items are taken to have the size of the first one (true for the fixed-size tiles). The
/// panel does its own scrolling (<see cref="IScrollInfo"/>), in pixels, with the same line and
/// wheel steps a ScrollViewer uses for a non-virtualized panel.
/// </para>
/// </summary>
public sealed class VirtualizingWrapPanel : VirtualizingPanel, IScrollInfo
{
    private const double LineScrollAmount = 16;
    private const double WheelScrollAmount = 48;

    private Size _itemSize;
    private int _itemsPerRow = 1;
    private Size _extent;
    private Size _viewport;
    private Point _offset;

    protected override Size MeasureOverride(Size availableSize)
    {
        // Reading InternalChildren is what connects the panel to its generator; it must come first.
        var children = InternalChildren;
        var generator = ItemContainerGenerator;
        var itemCount = generator == null ? 0 : ItemsControl.GetItemsOwner(this)?.Items.Count ?? 0;
        if (generator == null || itemCount == 0)
        {
            UpdateScrollInfo(availableSize, new Size(0, 0));
            return new Size(0, 0);
        }

        if (_itemSize.Width <= 0 || _itemSize.Height <= 0)
        {
            RealizeRange(generator, children, 0, 0);
            var first = children[0].DesiredSize;
            _itemSize = new Size(Math.Max(1, first.Width), Math.Max(1, first.Height));
        }

        // Without a width limit everything goes on one row, as in a WrapPanel.
        _itemsPerRow = double.IsInfinity(availableSize.Width)
            ? itemCount
            : Math.Max(1, (int)Math.Floor(availableSize.Width / _itemSize.Width));
        var rowCount = (itemCount + _itemsPerRow - 1) / _itemsPerRow;
        var extent = new Size(
            double.IsInfinity(availableSize.Width) ? _itemsPerRow * _itemSize.Width : Math.Max(availableSize.Width, _itemSize.Width),
            rowCount * _itemSize.Height);
        UpdateScrollInfo(availableSize, extent);

        // Rows in view, plus one above and one below so keyboard navigation finds its target.
        var firstRow = Math.Max(0, (int)Math.Floor(_offset.Y / _itemSize.Height) - 1);
        var lastRow = double.IsInfinity(_viewport.Height)
            ? rowCount - 1
            : Math.Min(rowCount - 1, (int)Math.Ceiling((_offset.Y + _viewport.Height) / _itemSize.Height));
        var firstIndex = firstRow * _itemsPerRow;
        var lastIndex = Math.Min(itemCount - 1, (lastRow + 1) * _itemsPerRow - 1);

        RealizeRange(generator, children, firstIndex, lastIndex);
        RemoveOutside(generator, children, firstIndex, lastIndex);

        return new Size(
            double.IsInfinity(availableSize.Width) ? extent.Width : availableSize.Width,
            double.IsInfinity(availableSize.Height) ? extent.Height : availableSize.Height);
    }

    protected override Size ArrangeOverride(Size finalSize)
    {
        var children = InternalChildren;
        var generator = ItemContainerGenerator;
        if (generator == null)
            return finalSize;

        for (var i = 0; i < children.Count; i++)
        {
            var itemIndex = generator.IndexFromGeneratorPosition(new GeneratorPosition(i, 0));
            if (itemIndex < 0)
                continue;

            var row = itemIndex / _itemsPerRow;
            var column = itemIndex % _itemsPerRow;
            children[i].Arrange(new Rect(
                column * _itemSize.Width - _offset.X,
                row * _itemSize.Height - _offset.Y,
                _itemSize.Width,
                _itemSize.Height));
        }

        return finalSize;
    }

    // Creates (or re-measures) the containers of items first..last. The children are always the
    // realized containers in item order, so a new one goes in at its generator position.
    private void RealizeRange(IItemContainerGenerator generator, UIElementCollection children, int first, int last)
    {
        var start = generator.GeneratorPositionFromIndex(first);
        var childIndex = start.Offset == 0 ? start.Index : start.Index + 1;
        var unlimited = new Size(double.PositiveInfinity, double.PositiveInfinity);

        using (generator.StartAt(start, GeneratorDirection.Forward, allowStartAtRealizedItem: true))
        {
            for (var itemIndex = first; itemIndex <= last; itemIndex++, childIndex++)
            {
                if (generator.GenerateNext(out var isNew) is not UIElement child)
                    break;

                if (isNew)
                {
                    if (childIndex >= children.Count)
                        AddInternalChild(child);
                    else
                        InsertInternalChild(childIndex, child);
                    generator.PrepareItemContainer(child);
                }

                child.Measure(unlimited);
            }
        }
    }

    private void RemoveOutside(IItemContainerGenerator generator, UIElementCollection children, int first, int last)
    {
        for (var i = children.Count - 1; i >= 0; i--)
        {
            var position = new GeneratorPosition(i, 0);
            var itemIndex = generator.IndexFromGeneratorPosition(position);
            if (itemIndex >= first && itemIndex <= last)
                continue;

            // Keep the item that has the keyboard focus (or an open rename box): removing it
            // would drop the focus. It is still arranged at its own place, out of view.
            if (children[i].IsKeyboardFocusWithin)
                continue;

            generator.Remove(position, 1);
            RemoveInternalChildRange(i, 1);
        }
    }

    protected override void OnItemsChanged(object sender, ItemsChangedEventArgs args)
    {
        switch (args.Action)
        {
            case NotifyCollectionChangedAction.Remove:
            case NotifyCollectionChangedAction.Replace:
                if (args.ItemUICount > 0)
                    RemoveInternalChildRange(args.Position.Index, args.ItemUICount);
                break;
            case NotifyCollectionChangedAction.Move:
                // Position is where the item went; its container was at OldPosition.
                if (args.ItemUICount > 0)
                    RemoveInternalChildRange(args.OldPosition.Index, args.ItemUICount);
                break;
            case NotifyCollectionChangedAction.Reset:
                // New content (another folder, a new sort): start at the top and size the
                // items again. The base class has already dropped the old containers.
                _offset = default;
                _itemSize = default;
                // Tell the ScrollViewer now: when the new content has the same extent (a new
                // sort, F5) the measure pass sees nothing changed and would leave it showing
                // the old offset.
                ScrollOwner?.InvalidateScrollInfo();
                break;
        }
    }

    protected override void BringIndexIntoView(int index)
    {
        var itemCount = ItemsControl.GetItemsOwner(this)?.Items.Count ?? 0;
        if (index < 0 || index >= itemCount)
            return;

        // Right after new content arrived (or before the first layout) the item size, the
        // number of columns and the extent are not known yet: lay out first.
        if (_itemSize.Height <= 0)
            UpdateLayout();
        if (_itemSize.Height <= 0)
            return;

        var top = index / _itemsPerRow * _itemSize.Height;
        if (top < _offset.Y)
            SetVerticalOffset(top);
        else if (top + _itemSize.Height > _offset.Y + _viewport.Height)
            SetVerticalOffset(top + _itemSize.Height - _viewport.Height);

        // Containers are created in the measure pass; run it now so the caller (keyboard
        // navigation, type-ahead, ScrollIntoView) finds the item's container on return.
        UpdateLayout();
    }

    private void UpdateScrollInfo(Size viewport, Size extent)
    {
        var offset = new Point(
            ClampOffset(_offset.X, extent.Width, viewport.Width),
            ClampOffset(_offset.Y, extent.Height, viewport.Height));
        if (viewport == _viewport && extent == _extent && offset == _offset)
            return;

        _viewport = viewport;
        _extent = extent;
        _offset = offset;
        ScrollOwner?.InvalidateScrollInfo();
    }

    private static double ClampOffset(double offset, double extent, double viewport)
    {
        if (double.IsNaN(offset) || double.IsInfinity(viewport))
            return 0;

        return Math.Max(0, Math.Min(offset, extent - viewport));
    }

    // --- IScrollInfo ---

    public bool CanHorizontallyScroll { get; set; }
    public bool CanVerticallyScroll { get; set; }
    public ScrollViewer? ScrollOwner { get; set; }
    public double ExtentWidth => _extent.Width;
    public double ExtentHeight => _extent.Height;
    public double ViewportWidth => _viewport.Width;
    public double ViewportHeight => _viewport.Height;
    public double HorizontalOffset => _offset.X;
    public double VerticalOffset => _offset.Y;

    public void LineUp() => SetVerticalOffset(_offset.Y - LineScrollAmount);
    public void LineDown() => SetVerticalOffset(_offset.Y + LineScrollAmount);
    public void LineLeft() => SetHorizontalOffset(_offset.X - LineScrollAmount);
    public void LineRight() => SetHorizontalOffset(_offset.X + LineScrollAmount);
    public void PageUp() => SetVerticalOffset(_offset.Y - _viewport.Height);
    public void PageDown() => SetVerticalOffset(_offset.Y + _viewport.Height);
    public void PageLeft() => SetHorizontalOffset(_offset.X - _viewport.Width);
    public void PageRight() => SetHorizontalOffset(_offset.X + _viewport.Width);
    public void MouseWheelUp() => SetVerticalOffset(_offset.Y - WheelScrollAmount);
    public void MouseWheelDown() => SetVerticalOffset(_offset.Y + WheelScrollAmount);
    public void MouseWheelLeft() => SetHorizontalOffset(_offset.X - WheelScrollAmount);
    public void MouseWheelRight() => SetHorizontalOffset(_offset.X + WheelScrollAmount);

    public void SetHorizontalOffset(double offset)
    {
        offset = ClampOffset(offset, _extent.Width, _viewport.Width);
        if (offset == _offset.X)
            return;

        _offset.X = offset;
        ScrollOwner?.InvalidateScrollInfo();
        InvalidateArrange();
    }

    public void SetVerticalOffset(double offset)
    {
        offset = ClampOffset(offset, _extent.Height, _viewport.Height);
        if (offset == _offset.Y)
            return;

        _offset.Y = offset;
        ScrollOwner?.InvalidateScrollInfo();
        // Other rows come into view: they are created in the measure pass.
        InvalidateMeasure();
    }

    public Rect MakeVisible(Visual visual, Rect rectangle)
    {
        if (rectangle.IsEmpty || visual == null || ReferenceEquals(visual, this) || !IsAncestorOf(visual))
            return Rect.Empty;

        // In panel coordinates, i.e. relative to the top-left corner of the viewport.
        var bounds = visual.TransformToAncestor(this).TransformBounds(rectangle);
        var newX = OffsetToShow(_offset.X, bounds.Left, bounds.Right, _viewport.Width);
        var newY = OffsetToShow(_offset.Y, bounds.Top, bounds.Bottom, _viewport.Height);
        var oldOffset = _offset;
        SetHorizontalOffset(newX);
        SetVerticalOffset(newY);

        bounds.Offset(oldOffset.X - _offset.X, oldOffset.Y - _offset.Y);
        bounds.Intersect(new Rect(0, 0, _viewport.Width, _viewport.Height));
        return bounds;
    }

    // Smallest change of the offset that brings [start, end] (viewport coordinates) into view.
    private static double OffsetToShow(double offset, double start, double end, double viewport)
    {
        if (double.IsInfinity(viewport))
            return offset;
        if (start < 0 || end - start > viewport)
            return offset + start;
        if (end > viewport)
            return offset + end - viewport;
        return offset;
    }
}
