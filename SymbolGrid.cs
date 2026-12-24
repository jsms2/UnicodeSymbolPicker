using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Threading;

namespace UnicodeSymbolPicker;

public sealed class SymbolGrid : ScrollViewer
{
    private readonly Canvas surface = new()
    {
        Background = Brushes.Transparent,
        HorizontalAlignment = HorizontalAlignment.Left,
        VerticalAlignment = VerticalAlignment.Top,
    };
    private readonly Dictionary<int, Button> realized = [];
    private readonly DispatcherTimer scrollTimer;
    private SymbolPreview[] items = [];
    private SymbolPreview[]? beforeDrag;
    private int columns = 1;
    private int? pressedPoint;
    private Point pressPosition;
    private bool dragging;
    private bool arranging;

    public static readonly DependencyProperty TileSizeProperty = DependencyProperty.Register(
        nameof(TileSize), typeof(double), typeof(SymbolGrid),
        new FrameworkPropertyMetadata(56d, (_, _) => { }));

    public static readonly DependencyProperty ItemTemplateProperty = DependencyProperty.Register(
        nameof(ItemTemplate), typeof(DataTemplate), typeof(SymbolGrid));

    public double TileSize
    {
        get => (double)GetValue(TileSizeProperty);
        set => SetValue(TileSizeProperty, value);
    }

    public DataTemplate ItemTemplate
    {
        get => (DataTemplate)GetValue(ItemTemplateProperty);
        set => SetValue(ItemTemplateProperty, value);
    }

    internal event Action<int[]>? OrderChanged;

    public SymbolGrid()
    {
        Content = surface;
        Focusable = false;
        HorizontalContentAlignment = HorizontalAlignment.Left;
        VerticalContentAlignment = VerticalAlignment.Top;
        HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled;
        VerticalScrollBarVisibility = ScrollBarVisibility.Auto;
        SizeChanged += (_, _) => ArrangeTiles(animate: false);
        ScrollChanged += (_, _) => ArrangeTiles(animate: false);
        scrollTimer = new DispatcherTimer(TimeSpan.FromMilliseconds(16), DispatcherPriority.Input,
            (_, _) => AutoScroll(), Dispatcher);
        scrollTimer.Stop();
        Unloaded += (_, _) => CancelDrag();
    }

    internal void SetItems(IEnumerable<SymbolPreview> values, bool resetScroll = false)
    {
        CancelDrag();
        items = values.ToArray();
        if (resetScroll)
            ScrollToTop();
        ArrangeTiles(animate: true);
    }

    private double Extent => TileSize + 4;

    private void ArrangeTiles(bool animate)
    {
        if (arranging || ItemTemplate is null)
            return;
        arranging = true;
        try
        {
            var oldPositions = animate ? realized.ToDictionary(pair => pair.Key,
                pair => pair.Value.TranslatePoint(new Point(), surface)) : [];
            double available = Math.Max(Extent, ActualWidth - SystemParameters.VerticalScrollBarWidth - 2);
            columns = Math.Max(1, (int)(available / Extent));
            surface.Width = available;
            surface.Height = Math.Ceiling((double)items.Length / columns) * Extent;
            int first = Math.Max(0, ((int)(VerticalOffset / Extent) - 1) * columns);
            double visibleHeight = ViewportHeight > 0 ? ViewportHeight : ActualHeight;
            int last = Math.Min(items.Length,
                ((int)Math.Ceiling((VerticalOffset + visibleHeight) / Extent) + 1) * columns);
            var wanted = items.Skip(first).Take(Math.Max(0, last - first))
                .Select(item => item.Symbol.CodePoint).ToHashSet();
            if (dragging && pressedPoint is { } dragged)
                wanted.Add(dragged);
            foreach (int point in realized.Keys.Where(point => !wanted.Contains(point)).ToArray())
            {
                surface.Children.Remove(realized[point]);
                realized.Remove(point);
            }
            for (int index = first; index < last; index++)
                PlaceTile(index, oldPositions, animate);
            if (dragging && pressedPoint is { } active)
            {
                int index = Array.FindIndex(items, item => item.Symbol.CodePoint == active);
                if (index >= 0 && (index < first || index >= last))
                    PlaceTile(index, oldPositions, animate: false);
            }
        }
        finally
        {
            arranging = false;
        }
    }

    private void PlaceTile(int index, Dictionary<int, Point> oldPositions, bool animate)
    {
        SymbolPreview item = items[index];
        int point = item.Symbol.CodePoint;
        if (!realized.TryGetValue(point, out Button? tile))
        {
            tile = (Button)ItemTemplate.LoadContent();
            tile.DataContext = item;
            realized.Add(point, tile);
            surface.Children.Add(tile);
        }
        double left = index % columns * Extent;
        double top = index / columns * Extent;
        Canvas.SetLeft(tile, left);
        Canvas.SetTop(tile, top);
        Canvas.SetZIndex(tile, dragging && pressedPoint == point ? 1 : 0);
        tile.Opacity = dragging && pressedPoint == point ? 0.85 : 1;

        var offset = tile.RenderTransform as TranslateTransform ?? new TranslateTransform();
        tile.RenderTransform = offset;
        if (dragging && pressedPoint == point)
        {
            Point pointer = Mouse.GetPosition(surface);
            offset.BeginAnimation(TranslateTransform.XProperty, null);
            offset.BeginAnimation(TranslateTransform.YProperty, null);
            offset.X = pointer.X - left - TileSize / 2;
            offset.Y = pointer.Y - top - TileSize / 2;
        }
        else if (animate && oldPositions.TryGetValue(point, out Point old))
        {
            Slide(offset, TranslateTransform.XProperty, old.X - left - tile.Margin.Left);
            Slide(offset, TranslateTransform.YProperty, old.Y - top - tile.Margin.Top);
        }
        else if (!animate)
        {
            // Leave ongoing reorder animations running while the viewport scrolls.
            offset.X = 0;
            offset.Y = 0;
        }
    }

    private static void Slide(TranslateTransform offset, DependencyProperty property, double distance)
    {
        offset.SetValue(property, 0d);
        offset.BeginAnimation(property, new DoubleAnimation(distance, 0, TimeSpan.FromMilliseconds(190))
        {
            EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut },
            FillBehavior = FillBehavior.Stop,
        });
    }

    protected override void OnPreviewMouseLeftButtonDown(MouseButtonEventArgs e)
    {
        base.OnPreviewMouseLeftButtonDown(e);
        var tile = FindTile(e.OriginalSource as DependencyObject);
        if (tile?.DataContext is not SymbolPreview preview)
            return;
        pressedPoint = preview.Symbol.CodePoint;
        pressPosition = e.GetPosition(this);
        beforeDrag = items.ToArray();
        e.Handled = true;
        if (!CaptureMouse())
            CancelDrag();
    }

    protected override void OnPreviewMouseMove(MouseEventArgs e)
    {
        base.OnPreviewMouseMove(e);
        if (pressedPoint is null)
            return;
        if (e.LeftButton != MouseButtonState.Pressed)
        {
            CancelDrag();
            return;
        }
        Vector delta = e.GetPosition(this) - pressPosition;
        if (!dragging && (Math.Abs(delta.X) >= SystemParameters.MinimumHorizontalDragDistance
            || Math.Abs(delta.Y) >= SystemParameters.MinimumVerticalDragDistance))
        {
            dragging = true;
            scrollTimer.Start();
        }
        if (dragging)
            MoveAtPointer();
        e.Handled = true;
    }

    private void MoveAtPointer()
    {
        if (pressedPoint is not { } point || items.Length == 0)
            return;
        Point location = Mouse.GetPosition(surface);
        Point viewport = Mouse.GetPosition(this);
        if (viewport.X < 0 || viewport.X > ActualWidth || viewport.Y < -30 || viewport.Y > ActualHeight + 30)
            return;
        int source = Array.FindIndex(items, item => item.Symbol.CodePoint == point);
        int column = Math.Clamp((int)(location.X / Extent), 0, columns - 1);
        int target = Math.Clamp((int)(Math.Max(0, location.Y) / Extent) * columns + column, 0, items.Length - 1);
        if (source != target)
        {
            var order = items.ToList();
            SymbolPreview moving = order[source];
            order.RemoveAt(source);
            order.Insert(target, moving);
            items = order.ToArray();
        }
        ArrangeTiles(animate: source != target);
    }

    private void AutoScroll()
    {
        Point pointer = Mouse.GetPosition(this);
        if (pointer.X < 0 || pointer.X > ActualWidth)
            return;
        const double edge = 42;
        double distance = pointer.Y < edge ? pointer.Y - edge
            : pointer.Y > ActualHeight - edge ? pointer.Y - ActualHeight + edge : 0;
        if (distance != 0)
        {
            ScrollToVerticalOffset(VerticalOffset + Math.Clamp(distance * 0.35, -22, 22));
            UpdateLayout();
            MoveAtPointer();
        }
    }

    protected override void OnPreviewMouseLeftButtonUp(MouseButtonEventArgs e)
    {
        base.OnPreviewMouseLeftButtonUp(e);
        if (pressedPoint is not { } point)
            return;
        bool wasDragging = dragging;
        Point pointer = e.GetPosition(this);
        bool inside = new Rect(RenderSize).Contains(pointer);
        SymbolPreview[] original = beforeDrag ?? items;
        Button? clicked = realized.GetValueOrDefault(point);
        EndCapture();
        e.Handled = true;
        if (!inside)
            items = original;
        ArrangeTiles(animate: wasDragging);
        if (wasDragging && inside && !original.SequenceEqual(items))
            OrderChanged?.Invoke(items.Select(item => item.Symbol.CodePoint).ToArray());
        else if (!wasDragging && inside)
            clicked?.RaiseEvent(new RoutedEventArgs(Button.ClickEvent, clicked));
    }

    protected override void OnLostMouseCapture(MouseEventArgs e)
    {
        base.OnLostMouseCapture(e);
        if (pressedPoint is not null)
            CancelDrag();
    }

    private void CancelDrag()
    {
        if (beforeDrag is { } original)
            items = original;
        bool animate = dragging;
        EndCapture();
        if (animate)
            ArrangeTiles(animate: true);
    }

    private void EndCapture()
    {
        scrollTimer.Stop();
        pressedPoint = null;
        beforeDrag = null;
        dragging = false;
        if (IsMouseCaptured)
            ReleaseMouseCapture();
    }

    private Button? FindTile(DependencyObject? child)
    {
        while (child is not null && child != surface)
        {
            if (child is Button { DataContext: SymbolPreview } button)
                return button;
            child = child is FrameworkContentElement content ? content.Parent : VisualTreeHelper.GetParent(child);
        }
        return null;
    }
}
