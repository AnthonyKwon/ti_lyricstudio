using System;
using System.Collections.Generic;
using System.Collections.Specialized;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Generators;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.VisualTree;
using ti_lyricstudio.Models;

namespace ti_lyricstudio.Views.Controls;

/// <summary>
/// A vertical virtualizing panel for items that already know their own height.
/// </summary>
/// <remarks>
/// <see cref="VirtualizingStackPanel"/> estimates the size of every item it has not realized,
/// so its extent and item positions are approximations that shift as the realized window moves.
/// This panel takes the height from <see cref="IMeasuredItem"/> instead, which makes the extent
/// and every item position exact and lets a scroll offset be computed for items that are not
/// realized. See <see cref="GetItemOffset"/>.
/// </remarks>
public class MeasuredVirtualizingPanel : VirtualizingPanel, ILogicalScrollable
{
    /// <summary>Height used for items that do not implement <see cref="IMeasuredItem"/>.</summary>
    public static readonly StyledProperty<double> DefaultItemHeightProperty =
        AvaloniaProperty.Register<MeasuredVirtualizingPanel, double>(nameof(DefaultItemHeight), 24d);

    /// <summary>Extra items realized above and below the viewport.</summary>
    public static readonly StyledProperty<int> CacheItemsProperty =
        AvaloniaProperty.Register<MeasuredVirtualizingPanel, int>(nameof(CacheItems), 2);

    public double DefaultItemHeight
    {
        get => GetValue(DefaultItemHeightProperty);
        set => SetValue(DefaultItemHeightProperty, value);
    }

    public int CacheItems
    {
        get => GetValue(CacheItemsProperty);
        set => SetValue(CacheItemsProperty, value);
    }

    // start offset of every item, with the total height as the last entry
    private double[] _starts = [0];
    private readonly Dictionary<int, Control> _realized = [];
    private readonly Dictionary<object, Stack<Control>> _recyclePool = [];
    private Vector _offset;
    private Size _viewport;
    private Size _extent;

    public event EventHandler? ScrollInvalidated;

    /// <summary>Get the exact offset of an item, whether it is realized or not.</summary>
    public double GetItemOffset(int index) =>
        _starts[Math.Clamp(index, 0, _starts.Length - 1)];

    /// <summary>Get the exact height of an item, whether it is realized or not.</summary>
    public double GetItemHeight(int index) =>
        index < 0 || index >= _starts.Length - 1 ? 0 : _starts[index + 1] - _starts[index];

    #region ILogicalScrollable

    public bool CanHorizontallyScroll { get; set; }
    public bool CanVerticallyScroll { get; set; } = true;
    public bool IsLogicalScrollEnabled => true;
    public Size Extent => _extent;
    public Size Viewport => _viewport;
    public Size ScrollSize => new(double.PositiveInfinity, DefaultItemHeight);
    public Size PageScrollSize => new(double.PositiveInfinity, _viewport.Height);

    public Vector Offset
    {
        get => _offset;
        set
        {
            Vector clamped = new(0, Math.Clamp(value.Y, 0, Math.Max(0, _extent.Height - _viewport.Height)));

            // ignore when the offset did not actually move
            if (clamped == _offset) return;

            _offset = clamped;
            InvalidateMeasure();
        }
    }

    public bool BringIntoView(Control target, Rect targetRect)
    {
        // ignore when the target does not belong to a line of this panel
        int index = IndexOfContaining(target);
        if (index < 0) return false;

        ScrollIntoView(index);
        return true;
    }

    public Control? GetControlInDirection(NavigationDirection direction, Control? from) =>
        GetControl(direction, from, false);

    public void RaiseScrollInvalidated(EventArgs e) => ScrollInvalidated?.Invoke(this, e);

    #endregion

    protected override Size MeasureOverride(Size availableSize)
    {
        IReadOnlyList<object?> items = Items;
        int count = items.Count;

        // rebuild the position table from the heights the items report.
        // this is O(n) per pass, but the heights are plain property reads and
        // rebuilding removes the need to track height changes item by item
        if (_starts.Length != count + 1) _starts = new double[count + 1];

        double total = 0;
        for (int i = 0; i < count; i++)
        {
            _starts[i] = total;
            total += ItemHeight(items[i]);
        }
        _starts[count] = total;

        // a viewport of unknown height cannot virtualize: fall back to the full extent
        double viewportHeight = double.IsInfinity(availableSize.Height) ? total : availableSize.Height;
        _viewport = new Size(availableSize.Width, viewportHeight);
        _extent = new Size(availableSize.Width, total);

        // keep the offset inside the extent, which the lines may have resized
        _offset = new Vector(0, Math.Clamp(_offset.Y, 0, Math.Max(0, total - viewportHeight)));

        // realize exactly the items the viewport covers, plus the cache on both sides
        int first = count == 0 ? 0 : Math.Max(0, IndexAt(_offset.Y) - CacheItems);
        int last = count == 0 ? -1 : Math.Min(count - 1, IndexAt(_offset.Y + viewportHeight) + CacheItems);

        Realize(first, last, items);

        foreach ((int index, Control container) in _realized)
            container.Measure(new Size(availableSize.Width, GetItemHeight(index)));

        RaiseScrollInvalidated(EventArgs.Empty);

        return new Size(availableSize.Width, viewportHeight);
    }

    protected override Size ArrangeOverride(Size finalSize)
    {
        foreach ((int index, Control container) in _realized)
            container.Arrange(new Rect(0, _starts[index] - _offset.Y, finalSize.Width, GetItemHeight(index)));

        return finalSize;
    }

    protected override void OnItemsChanged(IReadOnlyList<object?> items, NotifyCollectionChangedEventArgs e)
    {
        // positions and containers are both rebuilt from scratch on the next pass
        UnrealizeAll();
        InvalidateMeasure();
    }

    protected override Control? ScrollIntoView(int index)
    {
        // ignore when the index is out of range
        if (index < 0 || index >= _starts.Length - 1) return null;

        double start = _starts[index];
        double end = start + GetItemHeight(index);

        // move the minimum distance that brings the item fully into view
        double offset = _offset.Y;
        if (start < offset) offset = start;
        else if (end > offset + _viewport.Height) offset = end - _viewport.Height;

        Offset = new Vector(0, offset);

        // the caller expects the container back, so realize it before returning
        UpdateLayout();
        return ContainerFromIndex(index);
    }

    protected override Control? ContainerFromIndex(int index) => _realized.GetValueOrDefault(index);

    protected override int IndexFromContainer(Control container)
    {
        foreach ((int index, Control realized) in _realized)
            if (ReferenceEquals(realized, container)) return index;

        return -1;
    }

    protected override IEnumerable<Control> GetRealizedContainers() => _realized.Values;

    protected override Control? GetControl(NavigationDirection direction, IInputElement? from, bool wrap)
    {
        int count = Items.Count;
        if (count == 0) return null;

        int fromIndex = IndexOfContaining(from as Visual);
        int index = direction switch
        {
            NavigationDirection.First => 0,
            NavigationDirection.Last => count - 1,
            NavigationDirection.Up or NavigationDirection.Previous => fromIndex - 1,
            NavigationDirection.Down or NavigationDirection.Next => fromIndex + 1,
            NavigationDirection.PageUp => IndexAt(Math.Max(0, GetItemOffset(fromIndex) - _viewport.Height)),
            NavigationDirection.PageDown => IndexAt(GetItemOffset(fromIndex) + _viewport.Height),
            _ => -1,
        };

        // ignore when there is no line to move to
        if (fromIndex < 0 && direction is not (NavigationDirection.First or NavigationDirection.Last)) return null;

        // walk around the ends only when asked to
        if (index < 0) index = wrap ? count - 1 : -1;
        else if (index >= count) index = wrap ? 0 : -1;
        if (index < 0) return null;

        // realize the line so the caller has something to focus
        return ScrollIntoView(index);
    }

    /// <summary>Get the index of the line that owns the given control, or -1.</summary>
    private int IndexOfContaining(Visual? control)
    {
        while (control != null)
        {
            if (control is Control candidate && IndexFromContainer(candidate) is var index and >= 0) return index;
            control = control.GetVisualParent();
        }

        return -1;
    }

    private double ItemHeight(object? item) =>
        item is IMeasuredItem measured && measured.CalculatedHeight > 0
            ? measured.CalculatedHeight
            : DefaultItemHeight;

    /// <summary>Get the index of the item covering the given offset.</summary>
    private int IndexAt(double position)
    {
        int count = _starts.Length - 1;
        if (count <= 0) return 0;

        int found = Array.BinarySearch(_starts, 0, count, position);
        if (found < 0) found = ~found - 1;

        return Math.Clamp(found, 0, count - 1);
    }

    private void Realize(int first, int last, IReadOnlyList<object?> items)
    {
        // ignore when the generator is not assigned
        ItemContainerGenerator? generator = ItemContainerGenerator;
        if (generator == null) return;

        // drop every container that left the realized range
        List<int>? stale = null;
        foreach (int index in _realized.Keys)
            if (index < first || index > last)
                (stale ??= []).Add(index);

        if (stale != null)
            foreach (int index in stale)
                Unrealize(index);

        // bring in every container that entered it
        for (int index = first; index <= last; index++)
        {
            if (_realized.ContainsKey(index)) continue;

            object? item = items[index];
            Control container;

            // the item is its own container
            if (!generator.NeedsContainer(item, index, out object? recycleKey))
                container = (Control)item!;
            // reuse a container of the same kind when one is free
            else if (recycleKey != null &&
                     _recyclePool.TryGetValue(recycleKey, out Stack<Control>? pool) && pool.Count > 0)
                container = pool.Pop();
            else
                container = generator.CreateContainer(item, index, recycleKey);

            generator.PrepareItemContainer(container, item, index);
            AddInternalChild(container);
            generator.ItemContainerPrepared(container, item, index);

            _realized[index] = container;
        }
    }

    private void Unrealize(int index)
    {
        // ignore when the index holds no container
        if (!_realized.Remove(index, out Control? container)) return;

        ItemContainerGenerator? generator = ItemContainerGenerator;
        generator?.ClearItemContainer(container);
        RemoveInternalChild(container);

        // keep the container around for the next item that needs one
        if (generator == null || index >= Items.Count) return;
        if (!generator.NeedsContainer(Items[index], index, out object? recycleKey) || recycleKey == null) return;

        if (!_recyclePool.TryGetValue(recycleKey, out Stack<Control>? pool))
            _recyclePool[recycleKey] = pool = new Stack<Control>();

        pool.Push(container);
    }

    private void UnrealizeAll()
    {
        foreach (int index in new List<int>(_realized.Keys))
            Unrealize(index);
    }
}
