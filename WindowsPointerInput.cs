using System.Runtime.InteropServices;

namespace MouseJiggler;

internal static class WindowsPointerInput
{
    private const uint LeftDown = 0x0002, LeftUp = 0x0004, RightDown = 0x0008, RightUp = 0x0010, Wheel = 0x0800;
    private static readonly int InputSize = Marshal.SizeOf<Input>();

    internal enum Result { Sent, Skipped, Blocked, ReleaseFailed }

    public static Result TrySend(PointerAction action, Point expectedPoint, IntPtr appWindow)
    {
        IntPtr foreground = GetForegroundWindow();
        IntPtr hovered = WindowFromPoint(expectedPoint);
        if (foreground == IntPtr.Zero || foreground == appWindow || hovered == IntPtr.Zero ||
            GetAncestor(hovered, 2 /* GA_ROOT */) != foreground)
            return Result.Skipped;

        var thread = new GuiThreadInfo { Size = (uint)Marshal.SizeOf<GuiThreadInfo>() };
        const uint busyFlags = 0x1E; // Move/size, menu, system menu, or popup menu.
        if (!GetGUIThreadInfo(0, ref thread) || (thread.Flags & busyFlags) != 0 ||
            thread.Capture != IntPtr.Zero || ButtonOrModifierHeld() ||
            Cursor.Position != expectedPoint || GetForegroundWindow() != foreground)
            return Result.Skipped;

        if (action is PointerAction.ScrollDown or PointerAction.ScrollUp)
            return SendInput(1, [new(Wheel, action == PointerAction.ScrollUp ? 120 : -120)], InputSize) == 1
                ? Result.Sent : Result.Blocked;

        if (action != PointerAction.RightClick)
            return Result.Skipped;

        bool swapped = GetSystemMetrics(23 /* SM_SWAPBUTTON */) != 0;
        var release = new Input(swapped ? LeftUp : RightUp);
        uint sent = SendInput(2, [new(swapped ? LeftDown : RightDown), release], InputSize);
        return sent switch
        {
            2 => Result.Sent,
            1 when SendInput(1, [release], InputSize) == 0 => Result.ReleaseFailed,
            _ => Result.Blocked
        };
    }

    private static bool ButtonOrModifierHeld() =>
        IsDown(0x01) || IsDown(0x02) || IsDown(0x04) || IsDown(0x05) || IsDown(0x06) ||
        IsDown(0x10) || IsDown(0x11) || IsDown(0x12) || IsDown(0x5B) || IsDown(0x5C);

    private static bool IsDown(int key) => (GetAsyncKeyState(key) & 0x8000) != 0;

    [StructLayout(LayoutKind.Sequential)]
    private struct Input(uint flags, int data = 0)
    {
        public uint Type = 0; // INPUT_MOUSE
        public MouseInput Mouse = new() { Flags = flags, Data = data };
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct MouseInput
    {
        public int X, Y, Data;
        public uint Flags, Time;
        public UIntPtr ExtraInfo;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct GuiThreadInfo
    {
        public uint Size, Flags;
        public IntPtr Active, Focus, Capture, MenuOwner, MoveSize, Caret;
        public int Left, Top, Right, Bottom;
    }

    [DllImport("user32.dll", ExactSpelling = true)]
    private static extern uint SendInput(uint count, [In] Input[] inputs, int inputSize);

    [DllImport("user32.dll", ExactSpelling = true)]
    private static extern IntPtr GetForegroundWindow();

    [DllImport("user32.dll", ExactSpelling = true)]
    private static extern IntPtr WindowFromPoint(Point point);

    [DllImport("user32.dll", ExactSpelling = true)]
    private static extern IntPtr GetAncestor(IntPtr window, uint flags);

    [DllImport("user32.dll", ExactSpelling = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetGUIThreadInfo(uint threadId, ref GuiThreadInfo info);

    [DllImport("user32.dll", ExactSpelling = true)]
    private static extern short GetAsyncKeyState(int key);

    [DllImport("user32.dll", ExactSpelling = true)]
    private static extern int GetSystemMetrics(int index);
}
