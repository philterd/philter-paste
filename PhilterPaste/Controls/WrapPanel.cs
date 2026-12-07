using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Windows.Foundation;

namespace PhilterPaste.Controls
{
    /// <summary>Lays its children out left to right, wrapping onto a new line when a row is full.</summary>
    public sealed partial class WrapPanel : Panel
    {
        public double Spacing { get; set; } = 6;

        protected override Size MeasureOverride(Size availableSize)
        {
            double x = 0, y = 0, rowHeight = 0, width = 0;
            foreach (var child in Children)
            {
                child.Measure(new Size(availableSize.Width, double.PositiveInfinity));
                var size = child.DesiredSize;
                if (x > 0 && x + size.Width > availableSize.Width)
                {
                    y += rowHeight + Spacing;
                    x = 0;
                    rowHeight = 0;
                }
                x += size.Width + Spacing;
                width = Math.Max(width, x - Spacing);
                rowHeight = Math.Max(rowHeight, size.Height);
            }
            return new Size(width, y + rowHeight);
        }

        protected override Size ArrangeOverride(Size finalSize)
        {
            double x = 0, y = 0, rowHeight = 0;
            foreach (var child in Children)
            {
                var size = child.DesiredSize;
                if (x > 0 && x + size.Width > finalSize.Width)
                {
                    y += rowHeight + Spacing;
                    x = 0;
                    rowHeight = 0;
                }
                child.Arrange(new Rect(x, y, size.Width, size.Height));
                x += size.Width + Spacing;
                rowHeight = Math.Max(rowHeight, size.Height);
            }
            return finalSize;
        }
    }
}
