using System.Drawing.Drawing2D;

namespace MouseJiggler;

internal sealed class PathPreview : UserControl
{
    private readonly Label caption = new();
    private readonly Label title = new();
    private readonly Label description = new();
    private readonly Label extent = new();
    private readonly Label markers = new();
    private readonly Label lineKey = new();
    private readonly Label powerDetails = new();
    private readonly PlotSurface plot = new();
    private readonly Font headingFont = new(DefaultFont.FontFamily, 15f, FontStyle.Bold);
    private ActivityMode mode = ActivityMode.Square;
    private int size;
    private Point previewEnd;
    private List<PreviewStroke> strokes = [];

    private sealed record PreviewStroke(Point[] Points, bool IsJump);

    public PathPreview()
    {
        AutoSize = true;
        AutoSizeMode = AutoSizeMode.GrowAndShrink;
        ApplyPalette();
        BorderStyle = BorderStyle.FixedSingle;
        AccessibleName = "Activity preview";

        var card = new TableLayoutPanel
        {
            AutoSize = true, Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 8, Padding = new(16)
        };
        card.ColumnStyles.Add(new(SizeType.Percent, 100));
        for (int i = 0; i < card.RowCount; i++)
            card.RowStyles.Add(new(SizeType.AutoSize));
        Controls.Add(card);

        AddLabel(card, caption, 0, 0);
        AddLabel(card, title, 1, 4);
        title.Font = headingFont;
        AddLabel(card, description, 2, 6);
        AddLabel(card, extent, 3, 5);
        plot.Dock = DockStyle.Fill;
        plot.MinimumSize = new(0, 190);
        plot.Margin = new(0, 10, 0, 8);
        plot.AccessibleName = "Sample path diagram";
        plot.AccessibleRole = AccessibleRole.Graphic;
        plot.Paint += (_, e) => DrawPlot(e.Graphics, plot.ClientRectangle, plot.DeviceDpi / 96f);
        card.Controls.Add(plot, 0, 4);
        AddLabel(card, markers, 5, 0);
        AddLabel(card, lineKey, 6, 4);
        AddLabel(card, powerDetails, 7, 12);
    }

    private sealed class PlotSurface : Panel
    {
        public PlotSurface()
        {
            DoubleBuffered = true;
            ResizeRedraw = true;
        }
    }

    private static void AddLabel(TableLayoutPanel layout, Label label, int row, int gap)
    {
        label.AutoSize = true;
        label.UseMnemonic = false;
        label.Dock = DockStyle.Fill;
        label.Margin = new(0, gap, 0, 0);
        layout.Controls.Add(label, 0, row);
    }

    private string ActivityTitle => mode switch
    {
        ActivityMode.Square => "Preset square",
        ActivityMode.Random => "Random nearby",
        ActivityMode.SmoothArc => "Smooth Arc",
        ActivityMode.GentleDrift => "Gentle Drift",
        ActivityMode.RandomMix => "Random Mix",
        ActivityMode.KeepSystemAwake => "Keep PC awake",
        _ => "Keep PC and display awake"
    };

    private string Description => mode switch
    {
        ActivityMode.Square => "Jumps between four corners.",
        ActivityMode.Random => "Jumps to nearby points.",
        ActivityMode.SmoothArc => "Glides along a curve, then retraces it.",
        ActivityMode.GentleDrift => "Glides out and back in one move.",
        ActivityMode.RandomMix => "Mixes jumps, loops, arcs and drifts.",
        ActivityMode.KeepSystemAwake => "The display can still turn off.",
        _ => "The display is also kept on."
    };

    private string Extent => mode switch
    {
        ActivityMode.Square => $"{size} px per side",
        ActivityMode.GentleDrift => $"Up to {size} px from start",
        _ => $"Up to {size} px per axis"
    };

    public void UpdatePath(ActivityMode newMode, int newSize)
    {
        if (mode == newMode && size == newSize)
            return;

        mode = newMode;
        size = newSize;
        bool movement = mode.MovesPointer();
        strokes = movement ? BuildSample() : [];
        previewEnd = strokes.Count == 0 ? Point.Empty : strokes[^1].Points[^1];
        caption.Text = movement ? "PATH PREVIEW  /  SAMPLE, NOT LIVE" : "ACTIVITY PREVIEW";
        title.Text = ActivityTitle;
        description.Text = Description;
        extent.Text = Extent;
        markers.Text = previewEnd == Point.Empty ? "Dot: start and end" : "Dot: start  /  Ring: end";
        lineKey.Text = mode == ActivityMode.RandomMix ? "Dashed line: jump  /  Solid line: glide"
            : mode.IsGlide() ? "Solid line: glide" : "Dashed line: jump";
        powerDetails.Text = mode == ActivityMode.KeepSystemAwake
            ? "PC: kept awake\nDisplay: follows Windows power settings\nPointer: no movement"
            : "PC: kept awake\nDisplay: kept on\nPointer: no movement";
        extent.Visible = plot.Visible = markers.Visible = lineKey.Visible = movement;
        powerDetails.Visible = !movement;
        plot.Invalidate();
    }

    private List<PreviewStroke> BuildSample()
    {
        var bounds = new Rectangle(-size, -size, size * 2 + 1, size * 2 + 1);
        var current = Point.Empty;
        if (mode == ActivityMode.RandomMix)
        {
            var mix = new MixedPath(size, new Random(39));
            var result = new List<PreviewStroke>();
            for (int i = 0; i < 6; i++)
            {
                PointerGlide next = mix.Next(current, bounds);
                var stroke = SampleGlide(next);
                result.Add(stroke);
                current = stroke.Points[^1];
            }
            return result;
        }

        if (mode.IsGlide())
            return [SampleGlide(PointerGlide.Create(current, bounds, size, mode == ActivityMode.GentleDrift))];

        bool random = mode == ActivityMode.Random;
        var sample = new JigglePath(size, new Random(39));
        var points = new Point[random ? 7 : 5];
        for (int i = 1; i < points.Length; i++)
            points[i] = sample.Next(points[i - 1], bounds, random);
        return [new(points, true)];
    }

    private static PreviewStroke SampleGlide(PointerGlide glide)
    {
        if (glide.DurationMs == 0)
            return new([glide.Start, glide.End], true);

        var points = new Point[25];
        for (int i = 0; i < points.Length; i++)
            points[i] = glide.At(i * glide.DurationMs / (points.Length - 1));
        return new(points, false);
    }

    private void DrawPlot(Graphics g, Rectangle plot, float unit)
    {
        if (strokes.Count == 0)
            return;

        var origin = new PointF(plot.Left + plot.Width / 2f, plot.Top + plot.Height / 2f);
        float radius = Math.Min(plot.Width, plot.Height) / 2f - 12 * unit;
        if (radius <= 0)
            return;
        float scale = radius / Math.Max(1, size);
        using var grid = new Pen(AppPalette.Grid, unit) { DashStyle = DashStyle.Dot };
        for (int i = -2; i <= 2; i++)
        {
            float offset = radius * i / 2;
            g.DrawLine(grid, origin.X + offset, origin.Y - radius, origin.X + offset, origin.Y + radius);
            g.DrawLine(grid, origin.X - radius, origin.Y + offset, origin.X + radius, origin.Y + offset);
        }

        SmoothingMode previous = g.SmoothingMode;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        Color accent = AppPalette.Accent;
        using var solid = new Pen(accent, 2 * unit) { LineJoin = LineJoin.Round };
        using var dashed = new Pen(AppPalette.Text, 1.5f * unit) { DashStyle = DashStyle.Dash };
        using var jumpMarker = new SolidBrush(AppPalette.Text);
        PointF Map(Point p) => new(origin.X + p.X * scale, origin.Y + p.Y * scale);
        foreach (PreviewStroke stroke in strokes)
        {
            PointF[] points = Array.ConvertAll(stroke.Points, Map);
            g.DrawLines(stroke.IsJump ? dashed : solid, points);
            if (stroke.IsJump)
            {
                for (int i = 1; i < points.Length - 1; i++)
                    g.FillEllipse(jumpMarker, points[i].X - unit, points[i].Y - unit, 2 * unit, 2 * unit);
            }
        }

        float marker = 3.5f * unit;
        if (previewEnd != Point.Empty)
        {
            PointF end = Map(previewEnd);
            using var background = new SolidBrush(AppPalette.Plot);
            g.FillEllipse(background, end.X - marker, end.Y - marker, marker * 2, marker * 2);
            g.DrawEllipse(solid, end.X - marker, end.Y - marker, marker * 2, marker * 2);
        }
        using var start = new SolidBrush(accent);
        g.FillEllipse(start, origin.X - marker, origin.Y - marker, marker * 2, marker * 2);
        g.SmoothingMode = previous;
    }

    protected override void OnSystemColorsChanged(EventArgs e)
    {
        base.OnSystemColorsChanged(e);
        ApplyPalette();
    }

    private void ApplyPalette()
    {
        BackColor = AppPalette.Surface;
        ForeColor = AppPalette.Text;
        plot.BackColor = AppPalette.Plot;
        plot.Invalidate();
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
            headingFont.Dispose();
        base.Dispose(disposing);
    }
}
