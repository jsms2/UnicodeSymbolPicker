using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;

namespace UnicodeSymbolPicker;

public sealed class ScrollingName : Decorator
{
    private readonly TranslateTransform offset = new();
    private double lastOverflow = -1;

    public ScrollingName()
    {
        ClipToBounds = true;
        Loaded += (_, _) => InvalidateArrange();
        Unloaded += (_, _) => ResetScroll();
        DataContextChanged += (_, _) => ResetScroll();
    }

    protected override Size MeasureOverride(Size availableSize)
    {
        if (Child is null)
            return new Size();

        Child.Measure(new Size(double.PositiveInfinity, availableSize.Height));
        return new Size(Math.Min(availableSize.Width, Child.DesiredSize.Width), Child.DesiredSize.Height);
    }

    protected override Size ArrangeOverride(Size arrangeSize)
    {
        if (Child is null)
            return arrangeSize;

        double width = Child.DesiredSize.Width;
        double overflow = Math.Max(0, width - arrangeSize.Width);
        double left = Math.Max(0, (arrangeSize.Width - width) / 2);
        Child.RenderTransform = offset;
        Child.Arrange(new Rect(left, 0, width, arrangeSize.Height));

        if (IsLoaded && Math.Abs(overflow - lastOverflow) > 0.1)
        {
            lastOverflow = overflow;
            ApplyScroll(overflow);
        }
        return arrangeSize;
    }

    private void ApplyScroll(double overflow)
    {
        offset.BeginAnimation(TranslateTransform.XProperty, null);
        if (overflow <= 0.5)
            return;

        double end = 0.8 + overflow / 25;
        var animation = new DoubleAnimationUsingKeyFrames
        {
            Duration = TimeSpan.FromSeconds(end + 0.8),
            RepeatBehavior = RepeatBehavior.Forever,
        };
        animation.KeyFrames.Add(new DiscreteDoubleKeyFrame(0, TimeSpan.FromSeconds(0.8)));
        animation.KeyFrames.Add(new LinearDoubleKeyFrame(-overflow, TimeSpan.FromSeconds(end)));
        offset.BeginAnimation(TranslateTransform.XProperty, animation);
    }

    private void ResetScroll()
    {
        offset.BeginAnimation(TranslateTransform.XProperty, null);
        lastOverflow = -1;
        InvalidateArrange();
    }
}
