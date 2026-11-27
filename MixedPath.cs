using System.Drawing;

namespace MouseJiggler;

internal sealed class MixedPath(int maxSize, Random? randomSource = null)
{
    private Point anchor;
    private Point? expected;
    private Rectangle previousBounds;

    public void Reset() => expected = null;

    public PointerGlide Next(Point from, Rectangle bounds)
    {
        if (from != expected || bounds != previousBounds)
            anchor = from;
        previousBounds = bounds;

        Random random = randomSource ?? Random.Shared;
        int size = random.Next(1, maxSize + 1);
        var local = Rectangle.Intersect(bounds, Around(anchor, maxSize));
        PointerGlide stroke = random.Next(4) switch
        {
            0 => Square(from, local, size),
            1 => new(from, from, new JigglePath(size, random).Next(from, local, random: true), local, ActivityMode.Random),
            2 => PointerGlide.Create(from, local, size, drift: false),
            _ => PointerGlide.Create(from, local, size, drift: true)
        };
        expected = stroke.At(stroke.DurationMs);
        return stroke with { Bounds = bounds };
    }

    private static PointerGlide Square(Point from, Rectangle bounds, int size)
    {
        int dx = JigglePath.InwardOffset(from.X, bounds.Left, bounds.Right - 1, size) - from.X;
        int dy = JigglePath.InwardOffset(from.Y, bounds.Top, bounds.Bottom - 1, size) - from.Y;
        int side = Math.Min(Math.Abs(dx), Math.Abs(dy));
        var opposite = side == 0 ? new Point(from.X + dx, from.Y + dy)
            : new Point(from.X + Math.Sign(dx) * side, from.Y + Math.Sign(dy) * side);
        return new(from, opposite, from, bounds, ActivityMode.Square);
    }

    private static Rectangle Around(Point point, int size) =>
        new(point.X - size, point.Y - size, size * 2 + 1, size * 2 + 1);
}
