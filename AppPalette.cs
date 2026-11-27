namespace MouseJiggler;

internal static class AppPalette
{
    private static bool Dark => Application.IsDarkModeEnabled && !SystemInformation.HighContrast;

    public static Color Background => Dark ? Color.FromArgb(22, 24, 29) : SystemColors.Control;
    public static Color Surface => Dark ? Color.FromArgb(32, 35, 42) : SystemColors.Window;
    public static Color Plot => Dark ? Color.FromArgb(26, 29, 35) : SystemColors.Control;
    public static Color Text => Dark ? Color.FromArgb(211, 218, 228) : SystemColors.WindowText;
    public static Color ReadOnlyText => Dark ? Color.FromArgb(181, 193, 209) : SystemColors.WindowText;
    public static Color Grid => Dark ? Color.FromArgb(105, 117, 137) : SystemColors.ControlDark;
    public static Color Accent => Dark ? Color.FromArgb(111, 178, 255)
        : SystemInformation.HighContrast ? SystemColors.ControlText : SystemColors.Highlight;
}
