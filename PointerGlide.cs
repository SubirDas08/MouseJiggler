using System.Drawing;

namespace MouseJiggler;

internal readonly record struct PointerGlide(Point Start, Point Control, Point End, Rectangle Bounds, ActivityMode Style)
{
    public const int FrameMs = 25;
    public int DurationMs => Style switch
    {
        ActivityMode.Random => 0,
        ActivityMode.Square => 600,
        ActivityMode.GentleDrift => 400,
        _ => 325
    };

    public static PointerGlide Create(Point start, Rectangle bounds, int size, bool drift)
    {
        int x = JigglePath.InwardOffset(start.X, bounds.Left, bounds.Right - 1, size);
        int y = JigglePath.InwardOffset(start.Y, bounds.Top, bounds.Bottom - 1, size);
        Point end = new(x, !drift || x == start.X ? y : start.Y);
        return new(start, new(x, start.Y), end, bounds, drift ? ActivityMode.GentleDrift : ActivityMode.SmoothArc);
    }

    public PointerGlide Reverse() => new(End, Control, Start, Bounds, Style);

    public Point At(long elapsedMs)
    {
        if (Style == ActivityMode.Random)
            return End;

        double t = Math.Clamp((double)elapsedMs / DurationMs, 0, 1);
        if (Style == ActivityMode.Square)
        {
            double progress = t * 4;
            int edge = Math.Min(3, (int)progress);
            Point opposite = Control;
            Point horizontal = new(opposite.X, Start.Y);
            Point vertical = new(Start.X, opposite.Y);
            (Point from, Point to) = edge switch
            {
                0 => (Start, horizontal),
                1 => (horizontal, opposite),
                2 => (opposite, vertical),
                _ => (vertical, Start)
            };
            double alongEdge = Ease(progress - edge);
            return new(Interpolate(from.X, to.X, alongEdge), Interpolate(from.Y, to.Y, alongEdge));
        }

        if (Style == ActivityMode.GentleDrift)
        {
            t = t <= 0.5 ? t * 2 : (1 - t) * 2;
            t = Ease(t);
            return new(Interpolate(Start.X, End.X, t), Interpolate(Start.Y, End.Y, t));
        }

        t = Ease(t);
        return new(
            Interpolate(InterpolateExact(Start.X, Control.X, t), InterpolateExact(Control.X, End.X, t), t),
            Interpolate(InterpolateExact(Start.Y, Control.Y, t), InterpolateExact(Control.Y, End.Y, t), t));
    }

    private static double Ease(double t) => t * t * (3 - 2 * t);
    private static double InterpolateExact(double from, double to, double t) => from + (to - from) * t;
    private static int Interpolate(double from, double to, double t) => (int)Math.Round(InterpolateExact(from, to, t));
}
