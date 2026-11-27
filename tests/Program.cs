using System.Drawing;
using MouseJiggler;

var schedule = new JiggleSchedule(delaySeconds: 2, durationSeconds: 7, intervalSeconds: 3);
Check(schedule.Tick(0) == new ScheduleUpdate(RunPhase.Waiting, false, 1000, 2), "Delayed start countdown");
Check(!schedule.Tick(1999).Move, "No movement before start");
Check(schedule.Tick(2000).Move, "Move at scheduled start");
Check(!schedule.Tick(4999).Move && schedule.Tick(5000).Move, "Configured movement interval");
Check(schedule.Tick(8000) == new ScheduleUpdate(RunPhase.Running, true, 1000, 1), "Wake at stop before next move");
Check(schedule.Tick(9000) == new ScheduleUpdate(RunPhase.Finished, false, 0, null), "Duration runs from scheduled start");
var coincident = new JiggleSchedule(0, 3, 3);
Check(coincident.Tick(0).Move && !coincident.Tick(3000).Move, "Stop wins when a move is also due");
var unlimited = new JiggleSchedule(0, 0, 5);
Check(unlimited.Tick(0).Move && unlimited.Tick(60_000).Phase == RunPhase.Running, "Immediate start with no automatic stop");
Check(!unlimited.Tick(60_001).Move, "Late timer events do not replay missed moves");
var awake = new JiggleSchedule(2, 1, null);
Check(awake.Tick(1999) == new ScheduleUpdate(RunPhase.Waiting, false, 1, 1), "Keep Awake honors the delay");
Check(awake.Tick(2000) == new ScheduleUpdate(RunPhase.Running, false, 1000, 1), "Timed Keep Awake never schedules moves");
Check(awake.Tick(3000).Phase == RunPhase.Finished, "Keep Awake expires");
Check(new JiggleSchedule(0, 0, null).Tick(0) == new ScheduleUpdate(RunPhase.Running, false, 0, null),
    "Unlimited Keep Awake needs no timer after activation");

var bounds = new Rectangle(-1920, -100, 1920, 1080);
var origin = new Point(-1, -100);
var path = new JigglePath();
Point point = origin;
foreach (Point expected in new Point[] { new(-13, -100), new(-13, -88), new(-1, -88), origin })
{
    point = path.Next(point, bounds, random: false);
    Check(point == expected && bounds.Contains(point), "Preset completes a square at the monitor edge");
}

Check(path.Next(new(-100, 0), bounds, random: false) == new Point(-88, 0), "Manual movement resets the anchor");
path = new();
point = origin;
for (int i = 0; i < 1000; i++)
{
    Point next = path.Next(point, bounds, random: true);
    Check(next != point && bounds.Contains(next), "Random mode moves without leaving the monitor");
    Check(Math.Abs(next.X - origin.X) <= 12 && Math.Abs(next.Y - origin.Y) <= 12, "Random mode does not drift");
    point = next;
}

var larger = new JigglePath(42);
Check(larger.Next(origin, bounds, random: false) == new Point(-43, -100), "Square uses the selected size");
var tiny = new Rectangle(3, 5, 1, 1);
Check(larger.Next(tiny.Location, tiny, random: true) == tiny.Location, "Random path fits a single-pixel area");
var arc = PointerGlide.Create(origin, bounds, 42, drift: false);
Check(arc.At(0) == origin && arc.At(500) == new Point(-43, -58), "Arc starts and ends at the expected points at the monitor edge");
var curved = arc.At(arc.DurationMs / 2);
Check(curved.X < -22 && curved.Y < -79, "Arc midpoint bends away from the straight diagonal");
Check(arc.Reverse().At(arc.DurationMs) == origin, "Reverse arc returns to its anchor instead of drifting");
var drift = PointerGlide.Create(origin, bounds, 42, drift: true);
Check(drift.At(0) == origin && drift.At(drift.DurationMs / 2) == new Point(-43, -100) &&
    drift.At(drift.DurationMs) == origin, "Gentle Drift moves out and back within one interval");
Check(Enumerable.Range(0, drift.DurationMs + 1).All(ms => bounds.Contains(arc.At(ms)) && bounds.Contains(drift.At(ms))),
    "Glides remain within the monitor for every sample");
var vertical = PointerGlide.Create(new(3, 5), new Rectangle(3, 5, 1, 10), 6, drift: true);
Check(vertical.At(vertical.DurationMs / 2) == new Point(3, 11), "Drift falls back to vertical movement when necessary");
const int mixSize = 23;
var mix = new MixedPath(mixSize, new Random(39));
var styles = new HashSet<ActivityMode>();
var squareSizes = new HashSet<int>();
point = origin;
for (int i = 0; i < 250; i++)
{
    PointerGlide stroke = mix.Next(point, bounds);
    styles.Add(stroke.Style);
    for (int ms = 0; ms <= stroke.DurationMs; ms += PointerGlide.FrameMs)
    {
        Point frame = stroke.At(ms);
        Check(bounds.Contains(frame) && Near(frame, origin, mixSize) && Near(frame, point, mixSize),
            "Mixed movement respects the monitor, anchor, and per-move size cap");
    }
    if (stroke.Style == ActivityMode.Square)
    {
        var firstCorner = stroke.At(stroke.DurationMs / 4);
        var oppositeCorner = stroke.At(stroke.DurationMs / 2);
        squareSizes.Add(Math.Abs(firstCorner.X - point.X));
        Check(firstCorner.Y == point.Y && oppositeCorner.X == firstCorner.X &&
            Math.Abs(oppositeCorner.Y - point.Y) == Math.Abs(firstCorner.X - point.X) &&
            stroke.At(stroke.DurationMs) == point, "Mixed square actually traces a closed square");
    }
    point = stroke.At(stroke.DurationMs);
}
Check(styles.SetEquals([ActivityMode.Random, ActivityMode.Square, ActivityMode.SmoothArc, ActivityMode.GentleDrift]),
    "Random Mix uses all four movement styles");
Check(squareSizes.Count > 1, "The same style uses different sizes at different intervals");
Point newAnchor = new(-256, 200);
var movedMix = mix.Next(newAnchor, bounds);
Check(Near(movedMix.At(movedMix.DurationMs), newAnchor, mixSize), "Manual movement reanchors the mix");
var wideBounds = new Rectangle(0, 0, 3840, 2160);
var wideStart = new Point(1920, 1080);
var wideMix = new MixedPath(JigglerProfile.MaxSize, new Random(39));
bool movedBeyondOldLimit = false;
point = wideStart;
for (int i = 0; i < 50; i++)
{
    PointerGlide stroke = wideMix.Next(point, wideBounds);
    for (int ms = 0; ms <= stroke.DurationMs; ms += PointerGlide.FrameMs)
    {
        Point frame = stroke.At(ms);
        Check(wideBounds.Contains(frame) && Near(frame, wideStart, 600), "Large moves stay within the configured area");
        movedBeyondOldLimit |= !Near(frame, point, 60);
    }
    point = stroke.At(stroke.DurationMs);
}
Check(movedBeyondOldLimit, "Random Mix can use larger movements on a 4K monitor");
var pause = new PointerPause();
var otherScreen = new Point(2, 50);
Check(!pause.CanMove(otherScreen, bounds), "Never move a pointer outside the selected monitor");
Check(!pause.CanMove(origin, bounds) && pause.CanMove(origin, bounds), "Wait until the pointer is stable on the selected monitor");
pause.MovedTo(new(-13, -100));
Check(pause.CanMove(new(-13, -100), bounds), "App movement does not trigger a pause");
Check(!pause.CanMove(new(-80, -100), bounds) && !pause.CanMove(new(-80, -99), bounds) &&
    pause.CanMove(new(-80, -99), bounds), "Manual movement pauses until it settles");

Check(new PointerActions(false, false).Next == PointerAction.None, "Extra actions default to off");
var actions = new PointerActions(true, true);
foreach (PointerAction expected in new[] { PointerAction.ScrollDown, PointerAction.RightClick, PointerAction.ScrollUp, PointerAction.RightClick })
{
    Check(actions.Next == expected && actions.Next == expected, "Actions alternate and a skipped action stays pending");
    actions.Advance();
}
var clickOnly = new PointerActions(false, true);
clickOnly.Advance();
Check(clickOnly.Next == PointerAction.RightClick, "Right-click alone never scrolls");
var scrollOnly = new PointerActions(true, false);
scrollOnly.Advance();
Check(scrollOnly.Next == PointerAction.ScrollUp, "Scroll alone reverses directions without clicking");

string file = Path.Combine(Path.GetTempPath(), $"MouseJiggler-{Guid.NewGuid():N}.json");
try
{
    File.WriteAllText(file, """
        [{"Name":"Existing","Mode":1,"Interval":17,"Delay":3,"Duration":60,"Size":42,"Monitor":"DISPLAY2"}]
        """);
    var existing = JigglerProfile.Load(file).Single();
    Check(existing is { Name: "Existing", Scroll: false, RightClick: false }, "Existing profiles load with actions off");
    JigglerProfile profile = new("Two monitors", ActivityMode.RandomMix, 17, 3, 60, 600, "DISPLAY2", Scroll: true, RightClick: true);
    JigglerProfile.Save(file, [profile]);
    Check(JigglerProfile.Load(file).SequenceEqual([profile]), "Saved profile restores every setting");
    JigglerProfile.Save(file, [profile, profile with { Name = "two MONITORS" }]);
    try
    {
        JigglerProfile.Load(file);
        throw new InvalidOperationException("Duplicate profile names were accepted.");
    }
    catch (InvalidDataException) { }
}
finally
{
    File.Delete(file);
}

Console.WriteLine("Movement, timer, mouse action, and saved profile checks passed.");

static void Check(bool condition, string description)
{
    if (!condition)
        throw new InvalidOperationException(description);
}

static bool Near(Point a, Point b, int limit) => Math.Abs(a.X - b.X) <= limit && Math.Abs(a.Y - b.Y) <= limit;
