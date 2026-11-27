using System.Drawing;

namespace MouseJiggler;

internal sealed class JigglePath(int radius = 12, Random? randomSource = null)
{
    private Point anchor;
    private Point? previous;
    private Rectangle previousBounds;
    private int corner;

    public Point Next(Point current, Rectangle bounds, bool random)
    {
        if (current != previous || bounds != previousBounds)
        {
            anchor = current;
            previousBounds = bounds;
            corner = 0;
        }

        Point target = random ? RandomPoint(current, bounds) : SquarePoint(bounds);
        previous = target;
        return target;
    }

    private Point SquarePoint(Rectangle bounds)
    {
        int x = InwardOffset(anchor.X, bounds.Left, bounds.Right - 1, radius);
        int y = InwardOffset(anchor.Y, bounds.Top, bounds.Bottom - 1, radius);
        corner = (corner + 1) % 4;
        return corner switch
        {
            1 => new(x, anchor.Y),
            2 => new(x, y),
            3 => new(anchor.X, y),
            _ => anchor
        };
    }

    internal static int InwardOffset(int origin, int min, int max, int radius) =>
        max - origin >= radius ? origin + radius : Math.Max(min, origin - radius);

    private Point RandomPoint(Point current, Rectangle bounds)
    {
        int left = Math.Max(bounds.Left, anchor.X - radius);
        int top = Math.Max(bounds.Top, anchor.Y - radius);
        int width = Math.Min(bounds.Right - 1, anchor.X + radius) - left + 1;
        int height = Math.Min(bounds.Bottom - 1, anchor.Y + radius) - top + 1;
        int count = width * height;
        if (count <= 1)
            return current;

        // Sample all points except the current one without retrying.
        int currentIndex = (current.Y - top) * width + current.X - left;
        int index = (randomSource ?? Random.Shared).Next(count - 1);
        if (index >= currentIndex)
            index++;
        return new(left + index % width, top + index / width);
    }
}
