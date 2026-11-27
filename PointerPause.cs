using System.Drawing;

namespace MouseJiggler;

internal sealed class PointerPause
{
    private Point? expected;

    public bool CanMove(Point current, Rectangle allowedBounds)
    {
        bool unchanged = expected is null || current == expected;
        expected = current;
        return unchanged && allowedBounds.Contains(current);
    }

    public void MovedTo(Point target) => expected = target;
}
