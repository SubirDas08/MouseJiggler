using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Security;
using Timer = System.Windows.Forms.Timer;

namespace MouseJiggler;

internal sealed class JigglerForm : Form
{
    private readonly ComboBox profiles = new() { DropDownStyle = ComboBoxStyle.DropDown, MaxLength = JigglerProfile.MaxNameLength };
    private readonly Button save = new() { Text = "Sa&ve profile", AutoSize = true };
    private readonly ComboBox mode = new() { DropDownStyle = ComboBoxStyle.DropDownList };
    private readonly ComboBox monitor = new() { DropDownStyle = ComboBoxStyle.DropDownList };
    private readonly TrackBar size = new() { Minimum = JigglerProfile.MinSize, Maximum = JigglerProfile.MaxSize,
        Value = 12, TickStyle = TickStyle.None, AutoSize = false, Height = 26 };
    private readonly Label sizeLabel = new() { AutoSize = true, Anchor = AnchorStyles.Left };
    private readonly PathPreview preview = new() { Dock = DockStyle.Fill, TabStop = false, Margin = new(10, 0, 0, 0) };
    private readonly CheckBox scroll = new() { Text = "S&croll wheel", AutoSize = true };
    private readonly CheckBox rightClick = new() { Text = "Right-cli&ck", AutoSize = true };
    private readonly FlowLayoutPanel actions = new() { AutoSize = true, Margin = Padding.Empty };
    private readonly NumericUpDown interval = Number(5, 1, JigglerProfile.MaxInterval);
    private readonly NumericUpDown delay = Number(0, 0, JigglerProfile.MaxTimer);
    private readonly NumericUpDown duration = Number(0, 0, JigglerProfile.MaxTimer);
    private readonly Button start = new() { Text = "&Start", AutoSize = true };
    private readonly Button stop = new() { Text = "S&top", AutoSize = true, Enabled = false };
    private readonly Button confirm = new() { Text = "Confirm &input", AutoSize = true, Visible = false };
    private readonly Button collapse = new() { Text = "Co&llapse", AutoSize = true };
    private readonly Label status = new() { Text = "Ready.", AutoSize = true, Dock = DockStyle.Fill, Padding = new(12, 8, 12, 8) };
    private readonly TableLayoutPanel page = new()
    {
        AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, ColumnCount = 1, RowCount = 4,
        Dock = DockStyle.Top, Padding = new(20)
    };
    private readonly TableLayoutPanel settingsCard = new()
    {
        AutoSize = true, ColumnCount = 2, RowCount = 11, Dock = DockStyle.Fill,
        Padding = new(14), Margin = new(0, 0, 10, 0), BorderStyle = BorderStyle.FixedSingle
    };
    private readonly Label heading = new()
    {
        Text = "Mouse Jiggler", AutoSize = true, Margin = new(0, 0, 0, 12), Dock = DockStyle.Fill
    };
    private readonly TableLayoutPanel body = new() { Dock = DockStyle.Fill, ColumnCount = 2, Margin = Padding.Empty };
    private readonly Dictionary<Control, SettingsValue> settingsValues = [];
    private readonly Font titleFont = new(DefaultFont.FontFamily, 23f, FontStyle.Bold);
    private readonly Font sectionFont = new(DefaultFont.FontFamily, 12f, FontStyle.Bold);
    private readonly Timer timer = new();
    private readonly Stopwatch clock = new();
    private readonly string profileFile = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "MouseJiggler", "profiles.json");
    private List<JigglerProfile> savedProfiles = [];
    private JiggleSchedule? schedule;
    private JigglePath path = new();
    private PointerPause pointerPause = new();
    private MixedPath? mixedPath;
    private PointerGlide? glide;
    private PointerGlide? lastArc;
    private long glideStart;
    private PointerActions pointerActions = new(false, false);
    private JigglerProfile? active;
    private bool canSaveProfiles = true;
    private bool sessionNotifications;
    private bool keepingAwake;
    private MoveState movementState;
    private bool actionSkipped;
    private JigglerProfile? pendingInput;
    private bool compact;
    private bool wasMaximized;
    private Size expandedSize;

    private const uint Continuous = 0x80000000;
    private const uint SystemRequired = 0x00000001;
    private const uint DisplayRequired = 0x00000002;
    private const int SessionChangeMessage = 0x02B1;
    private const int SessionLock = 0x7;
    private const int MinimumClientWidth = 720;
    private const int MinimumClientHeight = 582;
    private const int CompactClientWidth = 360;
    private const int CompactClientHeight = 140;
    private const int SystemCommandMessage = 0x0112;
    private const int CompactViewCommand = 0x1000;
    private const uint SetRedrawMessage = 0x000B;
    private const uint RedrawPage = 0x0001 | 0x0080; // RDW_INVALIDATE | RDW_ALLCHILDREN

    private enum MoveState { Ready, ManualMovement, OutsideMonitor, MonitorUnavailable }

    private sealed record MonitorChoice(string? DeviceName, string Label)
    {
        public override string ToString() => Label;
    }

    private sealed class SettingsValue : Panel
    {
        private readonly Control editor;
        private readonly Func<string> readValue;
        private readonly Label summary = new()
        {
            Dock = DockStyle.Fill, UseMnemonic = false, TextAlign = ContentAlignment.MiddleLeft,
            Padding = new(3, 0, 3, 0), Margin = Padding.Empty, Visible = false
        };

        public SettingsValue(Control editor, Func<string> readValue)
        {
            this.editor = editor;
            this.readValue = readValue;
            AutoSize = true;
            AutoSizeMode = AutoSizeMode.GrowAndShrink;
            Dock = DockStyle.Fill;
            Margin = editor.Margin;
            editor.Margin = Padding.Empty;
            editor.Dock = DockStyle.Fill;
            Controls.Add(editor);
            Controls.Add(summary);
            editor.TextChanged += (_, _) => RefreshSummary();
            RefreshSummary();
        }

        public override Size GetPreferredSize(Size proposedSize)
        {
            Size editorSize = editor.GetPreferredSize(proposedSize);
            int width = proposedSize.Width > 0 ? proposedSize.Width : Width;
            int summaryHeight = summary.GetPreferredSize(new Size(width, 0)).Height;
            return new Size(editorSize.Width, Math.Max(editorSize.Height, summaryHeight));
        }

        public void RefreshSummary()
        {
            string value = readValue();
            if (summary.Text == value)
                return;
            summary.Text = value;
            Parent?.PerformLayout(this, nameof(PreferredSize));
        }

        public void SetEditable(bool editable)
        {
            RefreshSummary();
            editor.Enabled = editor.Visible = editable;
            summary.Visible = !editable;
        }

        public void ApplyPalette() => summary.ForeColor = AppPalette.ReadOnlyText;
    }

    public JigglerForm()
    {
        SuspendLayout();
        Text = "Mouse Jiggler";
        AutoScaleDimensions = new(96, 96);
        AutoScaleMode = AutoScaleMode.Dpi;
        ClientSize = new(840, 600);
        StartPosition = FormStartPosition.CenterScreen;

        var viewport = new Panel { Dock = DockStyle.Fill, AutoScroll = true };
        Controls.Add(viewport);
        viewport.Controls.Add(page);
        page.ColumnStyles.Add(new(SizeType.Percent, 100));
        page.RowStyles.Add(new(SizeType.AutoSize));
        page.RowStyles.Add(new(SizeType.Absolute, 390));
        page.RowStyles.Add(new(SizeType.AutoSize));
        page.RowStyles.Add(new(SizeType.AutoSize));

        heading.Font = titleFont;
        page.Controls.Add(heading, 0, 0);

        body.ColumnStyles.Add(new(SizeType.Percent, 47));
        body.ColumnStyles.Add(new(SizeType.Percent, 53));
        page.Controls.Add(body, 0, 1);

        TableLayoutPanel layout = settingsCard;
        layout.ColumnStyles.Add(new(SizeType.AutoSize));
        layout.ColumnStyles.Add(new(SizeType.Percent, 100));
        body.Controls.Add(layout, 0, 0);
        body.Controls.Add(preview, 1, 0);

        mode.Items.AddRange(["Preset square", "Random nearby", "Keep PC awake", "Keep PC and display awake", "Smooth Arc", "Gentle Drift", "Random Mix"]);
        mode.SelectedIndex = 0;
        RefreshMonitors(null);
        AddFullRow(layout, 0, new Label
        {
            Text = "Activity settings", Font = sectionFont, AutoSize = true, Margin = new(0, 0, 0, 10)
        });
        AddSetting(layout, 1, "&Profile", profiles, () => string.IsNullOrWhiteSpace(profiles.Text) ? "No profile selected" : profiles.Text);
        AddSetting(layout, 2, "&Activity", mode, () => mode.Text);
        AddSetting(layout, 3, "&Monitor", monitor, () => SelectedMode.MovesPointer() ? monitor.Text : "Not used");
        AddSetting(layout, 4, sizeLabel, size);
        size.AccessibleName = "Movement size in pixels";
        actions.Controls.AddRange([scroll, rightClick]);
        AddFullRow(layout, 5, WrapSetting(actions, () => SelectedMode.MovesPointer()
            ? $"Scroll wheel: {(scroll.Checked ? "On" : "Off")}  /  Right-click: {(rightClick.Checked ? "On" : "Off")}"
            : "Mouse actions: not used"));
        AddFullRow(layout, 6, new Label
        {
            Text = "Timing", Font = sectionFont, AutoSize = true, Margin = new(0, 12, 0, 7)
        });
        AddSetting(layout, 7, "Move &every (seconds)", interval, () => SelectedMode.MovesPointer() ? interval.Text : "Not used");
        AddSetting(layout, 8, "Start &after (seconds)", delay, () => delay.Text);
        AddSetting(layout, 9, "Stop afte&r (seconds)", duration, () => duration.Text);
        AddFullRow(layout, 10, new Label
        {
            Text = "0 starts immediately or runs until stopped.\nType a profile name to save these settings.",
            AutoSize = true, Dock = DockStyle.Fill, Margin = new(3, 8, 3, 2)
        });

        var buttons = new FlowLayoutPanel { AutoSize = true, WrapContents = false, Dock = DockStyle.Fill, Margin = new(0, 14, 0, 6) };
        foreach (Button button in new[] { start, stop, save, collapse, confirm })
            button.Padding = new(9, 3, 9, 3);
        buttons.Controls.AddRange([start, stop, save, collapse, confirm]);
        page.Controls.Add(buttons, 0, 2);
        status.Dock = DockStyle.Top;
        status.Margin = Padding.Empty;
        page.Controls.Add(status, 0, 3);

        AcceptButton = start;
        CancelButton = stop;
        stop.DialogResult = DialogResult.None;
        start.Click += (_, _) => RequestStart();
        confirm.Click += (_, _) =>
        {
            if (pendingInput is JigglerProfile settings)
                StartRun(settings);
        };
        stop.Click += (_, _) => StopRun("Stopped.");
        collapse.Click += (_, _) => SetCompact(true);
        save.Click += (_, _) => SaveProfile();
        profiles.SelectionChangeCommitted += (_, _) => ApplyProfile();
        mode.SelectedIndexChanged += (_, _) => UpdateSettings();
        size.ValueChanged += (_, _) => UpdatePreview();
        scroll.CheckedChanged += (_, _) => settingsValues[actions].RefreshSummary();
        rightClick.CheckedChanged += (_, _) => settingsValues[actions].RefreshSummary();
        monitor.DropDown += (_, _) => RefreshMonitors(SelectedMonitor);
        timer.Tick += (_, _) => AdvanceRun();
        LoadProfiles();
        UpdateSettings();
        ApplyPalette();
        ResumeLayout(performLayout: true);
    }

    protected override void OnLoad(EventArgs e)
    {
        FitToWorkingArea(Screen.FromControl(this).WorkingArea);
        base.OnLoad(e);
    }

    protected override void OnDpiChanged(DpiChangedEventArgs e)
    {
        base.OnDpiChanged(e);
        FitToWorkingArea(Screen.FromRectangle(e.SuggestedRectangle).WorkingArea);
    }

    protected override void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e);
        IntPtr menu = GetSystemMenu(Handle, false);
        if (menu == IntPtr.Zero || !AppendMenu(menu, 0, CompactViewCommand, "Toggle compact view"))
            Trace.TraceWarning("Windows could not add the compact view command to the title-bar menu.");
    }

    private void SetCompact(bool value)
    {
        if (value == compact || (value && pendingInput is not null))
            return;

        Rectangle workArea = Screen.FromControl(this).WorkingArea;
        if (value)
        {
            wasMaximized = WindowState == FormWindowState.Maximized;
            if (wasMaximized)
                WindowState = FormWindowState.Normal;
            expandedSize = new(Width * 96 / DeviceDpi, Height * 96 / DeviceDpi);
        }

        compact = value;
        SuspendLayout();
        page.SuspendLayout();
        try
        {
            heading.Visible = body.Visible = save.Visible = collapse.Visible = !compact;
            ShowIcon = MaximizeBox = !compact;
            page.RowStyles[1].Height = compact ? 0 : LogicalToDeviceUnits(390);
            FitToWorkingArea(workArea);
            Size target = compact ? MinimumSize : LogicalToDeviceUnits(expandedSize);
            Size = new(Math.Min(target.Width, workArea.Width), Math.Min(target.Height, workArea.Height));
            Location = new(Math.Clamp(Left, workArea.Left, workArea.Right - Width),
                Math.Clamp(Top, workArea.Top, workArea.Bottom - Height));
            if (!compact && wasMaximized)
                WindowState = FormWindowState.Maximized;
        }
        finally
        {
            page.ResumeLayout(performLayout: true);
            ResumeLayout(performLayout: true);
        }
    }

    private void FitToWorkingArea(Rectangle workingArea)
    {
        int contentWidth = LogicalToDeviceUnits(compact ? CompactClientWidth : MinimumClientWidth);
        page.MinimumSize = new(contentWidth, 0);
        int contentHeight = LogicalToDeviceUnits(compact ? CompactClientHeight : MinimumClientHeight);
        Size required = SizeFromClientSize(new(contentWidth, contentHeight));
        MinimumSize = new(Math.Min(required.Width, workingArea.Width), Math.Min(required.Height, workingArea.Height));
        if (WindowState == FormWindowState.Normal)
            Size = new(Math.Min(Width, workingArea.Width), Math.Min(Height, workingArea.Height));
    }

    protected override void OnSystemColorsChanged(EventArgs e)
    {
        base.OnSystemColorsChanged(e);
        ApplyPalette();
    }

    private void ApplyPalette()
    {
        BackColor = AppPalette.Background;
        ForeColor = AppPalette.Text;
        settingsCard.BackColor = status.BackColor = AppPalette.Surface;
        foreach (SettingsValue value in settingsValues.Values)
            value.ApplyPalette();
    }

    private static NumericUpDown Number(int value, int min, int max) =>
        new() { Minimum = min, Maximum = max, Value = value };

    private void AddSetting(TableLayoutPanel layout, int row, string label, Control field, Func<string> readValue) =>
        AddSetting(layout, row, new Label { Text = label, AutoSize = true, Anchor = AnchorStyles.Left }, field, readValue);

    private void AddSetting(TableLayoutPanel layout, int row, Label label, Control field, Func<string>? readValue = null)
    {
        layout.Controls.Add(label, 0, row);
        field.AccessibleName = label.Text.Replace("&", "");
        field.Dock = DockStyle.Fill;
        layout.Controls.Add(readValue is null ? field : WrapSetting(field, readValue), 1, row);
    }

    private Control WrapSetting(Control editor, Func<string> readValue)
    {
        var value = new SettingsValue(editor, readValue);
        settingsValues.Add(editor, value);
        return value;
    }

    private static void AddFullRow(TableLayoutPanel layout, int row, Control control)
    {
        layout.Controls.Add(control, 0, row);
        layout.SetColumnSpan(control, 2);
    }

    private ActivityMode SelectedMode => (ActivityMode)mode.SelectedIndex;
    private string? SelectedMonitor => (monitor.SelectedItem as MonitorChoice)?.DeviceName;

    private void RefreshMonitors(string? selected)
    {
        monitor.Items.Clear();
        monitor.Items.Add(new MonitorChoice(null, "Follow cursor"));
        int index = 0;
        foreach (Screen screen in Screen.AllScreens)
        {
            string name = screen.DeviceName;
            int position = monitor.Items.Add(new MonitorChoice(name,
                $"{name} ({screen.Bounds.Width} x {screen.Bounds.Height}){(screen.Primary ? " - Primary" : "")}"));
            if (name == selected)
                index = position;
        }
        if (selected is not null && index == 0)
            index = monitor.Items.Add(new MonitorChoice(selected, $"{selected} (disconnected)"));
        monitor.SelectedIndex = index;
    }

    private void LoadProfiles()
    {
        try
        {
            savedProfiles = JigglerProfile.Load(profileFile);
        }
        catch (FileNotFoundException) { }
        catch (DirectoryNotFoundException) { }
        catch (Exception ex) when (IsProfileError(ex))
        {
            canSaveProfiles = false;
            status.Text = $"Saved profiles could not be loaded: {ex.Message}";
        }
        RefreshProfiles();
    }

    private void RefreshProfiles()
    {
        profiles.Items.Clear();
        profiles.Items.AddRange([JigglerProfile.Presentation, JigglerProfile.LongBuild, .. savedProfiles]);
    }

    private void ApplyProfile()
    {
        if (profiles.SelectedItem is not JigglerProfile profile)
            return;

        mode.SelectedIndex = (int)profile.Mode;
        interval.Value = profile.Interval;
        delay.Value = profile.Delay;
        duration.Value = profile.Duration;
        size.Value = profile.Size;
        scroll.Checked = profile.Scroll;
        rightClick.Checked = profile.RightClick;
        RefreshMonitors(profile.Monitor);
        status.Text = $"Loaded {profile.Name}. Click Start to activate.";
    }

    private JigglerProfile CaptureProfile(string name) =>
        new(name, SelectedMode, (int)interval.Value, (int)delay.Value, (int)duration.Value, size.Value, SelectedMonitor,
            scroll.Enabled && scroll.Checked, rightClick.Enabled && rightClick.Checked);

    private void SaveProfile()
    {
        string name = profiles.Text.Trim();
        if (string.IsNullOrEmpty(name) || JigglerProfile.IsBuiltIn(name))
        {
            status.Text = "Enter a new profile name. Built-in profiles cannot be overwritten.";
            profiles.Focus();
            return;
        }

        var updated = new List<JigglerProfile>(savedProfiles);
        int index = updated.FindIndex(p => StringComparer.OrdinalIgnoreCase.Equals(p.Name, name));
        var profile = CaptureProfile(name);
        if (index >= 0)
        {
            if (MessageBox.Show(this, $"Replace the saved settings for {updated[index].Name}?", Text,
                MessageBoxButtons.YesNo, MessageBoxIcon.Question, MessageBoxDefaultButton.Button2) != DialogResult.Yes)
                return;
            updated[index] = profile;
        }
        else
            updated.Add(profile);

        try
        {
            JigglerProfile.Save(profileFile, updated);
        }
        catch (Exception ex) when (IsProfileError(ex))
        {
            status.Text = $"Could not save the profile: {ex.Message}";
            return;
        }

        savedProfiles = updated;
        RefreshProfiles();
        profiles.SelectedItem = profile;
        status.Text = $"Saved {profile.Name}.";
    }

    private static bool IsProfileError(Exception ex) =>
        ex is IOException or InvalidDataException or UnauthorizedAccessException or SecurityException or System.Text.Json.JsonException;

    private void UpdatePreview()
    {
        sizeLabel.Text = $"Si&ze ({size.Value} px)";
        preview.UpdatePath(SelectedMode, size.Value);
    }

    private void RequestStart()
    {
        JigglerProfile settings = CaptureProfile("");
        if (settings.Scroll || settings.RightClick)
        {
            SetCompact(false);
            pendingInput = settings;
            UpdateSettings("Confirm to send real mouse input to the active app under the pointer. Right-clicking can open menus.");
            stop.Focus();
            return;
        }
        StartRun(settings);
    }

    private void StartRun(JigglerProfile settings)
    {
        pendingInput = null;
        if (!sessionNotifications)
            sessionNotifications = WTSRegisterSessionNotification(Handle, 0);
        if (!sessionNotifications)
        {
            UpdateSettings("Cannot start: Windows session lock notifications are unavailable.");
            return;
        }

        active = settings;
        schedule = new(active.Delay, active.Duration, active.IsMovement ? active.Interval : null);
        path = new(active.Size);
        pointerPause = new();
        mixedPath = settings.Mode == ActivityMode.RandomMix ? new MixedPath(settings.Size) : null;
        glide = lastArc = null;
        pointerActions = new(settings.Scroll, settings.RightClick);
        movementState = MoveState.Ready;
        actionSkipped = false;
        UpdateSettings();
        stop.Focus();
        clock.Restart();
        AdvanceRun();
    }

    private void AdvanceRun()
    {
        timer.Stop();
        if (schedule is null || active is not JigglerProfile settings)
            return;

        long elapsed = clock.ElapsedMilliseconds;
        ScheduleUpdate update = schedule.Tick(elapsed);
        if (update.Phase == RunPhase.Finished)
        {
            StopRun("Stopped (timer finished).");
            return;
        }

        if (update.Phase == RunPhase.Running && !settings.IsMovement && !keepingAwake)
        {
            uint flags = Continuous | SystemRequired;
            if (settings.Mode == ActivityMode.KeepDisplayAwake)
                flags |= DisplayRequired;
            if (SetThreadExecutionState(flags) == 0)
            {
                StopRun("Stopped: Windows did not accept the Keep Awake request.");
                return;
            }
            keepingAwake = true;
        }

        if (glide is PointerGlide stroke)
        {
            if (!AdvanceGlide(settings, stroke, elapsed))
                return;
        }
        else if (update.Move && !MovePointer(settings, elapsed))
        {
            return;
        }

        string message = update.Phase == RunPhase.Waiting ? $"Starts in {update.SecondsLeft} s." :
            RunningStatus(settings) + (update.SecondsLeft is int seconds ? $" Stops in {seconds} s." : "");
        if (status.Text != message)
            status.Text = message;

        if (update.WakeInMs > 0)
        {
            timer.Interval = glide is null ? update.WakeInMs : Math.Min(update.WakeInMs, PointerGlide.FrameMs);
            timer.Start();
        }
    }

    private static Screen? FindScreen(JigglerProfile settings, Point point) =>
        settings.Monitor is string device
            ? Screen.AllScreens.FirstOrDefault(candidate => candidate.DeviceName == device)
            : Screen.FromPoint(point);

    private bool MovePointer(JigglerProfile settings, long elapsed)
    {
        Point from = Cursor.Position;
        Screen? screen = FindScreen(settings, from);
        if (screen is null)
        {
            lastArc = null;
            mixedPath?.Reset();
            movementState = MoveState.MonitorUnavailable;
            return true;
        }

        Rectangle bounds = screen.Bounds;
        if (!pointerPause.CanMove(from, bounds))
        {
            lastArc = null;
            mixedPath?.Reset();
            if (movementState == MoveState.Ready)
                path = new(settings.Size);
            movementState = bounds.Contains(from) ? MoveState.ManualMovement : MoveState.OutsideMonitor;
            return true;
        }

        if (movementState == MoveState.MonitorUnavailable)
            path = new(settings.Size);
        movementState = MoveState.Ready;
        if (mixedPath is not null)
        {
            PointerGlide stroke = mixedPath.Next(from, bounds);
            if (stroke.DurationMs == 0)
                return PositionPointer(from, stroke.End) && SendOptionalAction(stroke.End);

            glide = stroke;
            glideStart = elapsed;
            return true;
        }

        if (settings.Mode.IsGlide())
        {
            glide = lastArc is PointerGlide arc && arc.End == from && arc.Bounds == bounds ? arc.Reverse()
                : PointerGlide.Create(from, bounds, settings.Size, settings.Mode == ActivityMode.GentleDrift);
            glideStart = elapsed;
            return true;
        }

        Point to = path.Next(from, bounds, settings.Mode == ActivityMode.Random);
        return PositionPointer(from, to) && SendOptionalAction(to);
    }

    private bool AdvanceGlide(JigglerProfile settings, PointerGlide stroke, long elapsed)
    {
        Point from = Cursor.Position;
        Screen? screen = FindScreen(settings, from);
        bool canMove = pointerPause.CanMove(from, stroke.Bounds);
        if (screen is null || screen.Bounds != stroke.Bounds || !canMove)
        {
            glide = lastArc = null;
            mixedPath?.Reset();
            movementState = screen is null ? MoveState.MonitorUnavailable
                : !screen.Bounds.Contains(from) ? MoveState.OutsideMonitor : MoveState.ManualMovement;
            return true;
        }

        long time = elapsed - glideStart;
        Point to = stroke.At(time);
        if (!PositionPointer(from, to))
            return false;
        if (time < stroke.DurationMs)
            return true;

        glide = null;
        lastArc = settings.Mode == ActivityMode.SmoothArc ? stroke : null;
        return SendOptionalAction(to);
    }

    private bool PositionPointer(Point from, Point to)
    {
        if (to != from && !SetCursorPos(to.X, to.Y))
        {
            StopRun("Stopped: Windows blocked cursor movement.");
            return false;
        }
        pointerPause.MovedTo(to);
        return true;
    }

    private bool SendOptionalAction(Point to)
    {
        PointerAction next = pointerActions.Next;
        if (next == PointerAction.None)
            return true;

        WindowsPointerInput.Result action = WindowsPointerInput.TrySend(next, to, Handle);
        actionSkipped = action == WindowsPointerInput.Result.Skipped;
        if (action == WindowsPointerInput.Result.Sent)
            pointerActions.Advance();
        else if (!actionSkipped)
        {
            StopRun(action == WindowsPointerInput.Result.ReleaseFailed
                ? "Stopped: Windows blocked button release. Press and release the secondary mouse button."
                : "Stopped: Windows did not send all of the requested mouse input.");
            return false;
        }
        return true;
    }

    private string RunningStatus(JigglerProfile settings) => settings.Mode switch
    {
        ActivityMode.KeepSystemAwake => "Keeping the PC awake. The display can turn off.",
        ActivityMode.KeepDisplayAwake => "Keeping the PC and display awake.",
        _ => movementState switch
        {
            MoveState.MonitorUnavailable => "Paused: selected monitor is disconnected.",
            MoveState.OutsideMonitor => "Paused: move the pointer to the selected monitor.",
            MoveState.ManualMovement => "Paused: pointer moved. Resumes when it stays still between checks.",
            _ when actionSkipped => "Optional action skipped. Hover over the active app and release any buttons or modifiers.",
            _ when pointerActions.Next != PointerAction.None => "Moving the pointer with optional mouse actions.",
            _ => "Moving the pointer."
        }
    };

    private bool ReleaseKeepAwake()
    {
        if (keepingAwake && SetThreadExecutionState(Continuous) == 0)
            return false;
        keepingAwake = false;
        return true;
    }

    protected override void WndProc(ref Message message)
    {
        if (message.Msg == SystemCommandMessage && (message.WParam.ToInt64() & 0xFFF0) == CompactViewCommand)
        {
            SetCompact(!compact);
            return;
        }
        if (message.Msg == SessionChangeMessage && message.WParam == SessionLock && schedule is not null)
            StopRun("Stopped: Windows session locked.");
        base.WndProc(ref message);
    }

    private void StopRun(string message)
    {
        timer.Stop();
        clock.Reset();
        schedule = null;
        active = null;
        mixedPath = null;
        glide = lastArc = null;
        pendingInput = null;
        bool released = ReleaseKeepAwake();
        UpdateSettings(released ? message : $"{message} Windows could not clear Keep Awake. Retry Stop or close the app.");
        start.Focus();
    }

    private void UpdateSettings(string? newStatus = null)
    {
        bool running = schedule is not null;
        bool pending = pendingInput is not null;
        bool editable = !running && !pending;
        bool movementEditable = editable && SelectedMode.MovesPointer();
        // Native editors can repaint as their visibility changes, even while layout is suspended.
        IntPtr window = page.IsHandleCreated && page.Visible ? page.Handle : IntPtr.Zero;
        if (window != IntPtr.Zero)
            SendMessage(window, SetRedrawMessage, IntPtr.Zero, IntPtr.Zero);
        page.SuspendLayout();
        settingsCard.SuspendLayout();
        try
        {
            settingsValues[profiles].SetEditable(editable);
            settingsValues[mode].SetEditable(editable);
            settingsValues[monitor].SetEditable(movementEditable);
            settingsValues[interval].SetEditable(movementEditable);
            settingsValues[delay].SetEditable(editable);
            settingsValues[duration].SetEditable(editable);
            settingsValues[actions].SetEditable(movementEditable);
            size.Enabled = movementEditable;
            start.Enabled = editable && !keepingAwake;
            stop.Enabled = running || pending || keepingAwake;
            save.Enabled = editable && canSaveProfiles;
            collapse.Enabled = !pending;
            confirm.Visible = pending;
            if (newStatus is not null)
                status.Text = newStatus;
            UpdatePreview();
        }
        finally
        {
            try
            {
                settingsCard.ResumeLayout(performLayout: true);
                page.ResumeLayout(performLayout: true);
            }
            finally
            {
                if (window != IntPtr.Zero)
                {
                    SendMessage(window, SetRedrawMessage, new IntPtr(1), IntPtr.Zero);
                    if (!RedrawWindow(window, IntPtr.Zero, IntPtr.Zero, RedrawPage))
                        Trace.TraceWarning("Windows could not request a settings repaint.");
                }
            }
        }
    }

    protected override void OnHandleDestroyed(EventArgs e)
    {
        if (sessionNotifications)
        {
            if (!WTSUnRegisterSessionNotification(Handle))
                Trace.TraceWarning("Windows could not unregister session lock notifications.");
            sessionNotifications = false;
        }
        if (RecreatingHandle && schedule is not null)
            StopRun("Stopped: the app window was recreated.");
        base.OnHandleDestroyed(e);
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            timer.Dispose();
            titleFont.Dispose();
            sectionFont.Dispose();
            if (!ReleaseKeepAwake())
                Trace.TraceWarning("Windows could not clear Keep Awake before exit.");
        }
        base.Dispose(disposing);
    }

    [DllImport("user32.dll", ExactSpelling = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool SetCursorPos(int x, int y);

    [DllImport("user32.dll", ExactSpelling = true)]
    private static extern IntPtr GetSystemMenu(IntPtr window, [MarshalAs(UnmanagedType.Bool)] bool revert);

    [DllImport("user32.dll", EntryPoint = "AppendMenuW", CharSet = CharSet.Unicode, ExactSpelling = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool AppendMenu(IntPtr menu, uint flags, nuint item, string text);

    [DllImport("user32.dll", EntryPoint = "SendMessageW", ExactSpelling = true)]
    private static extern IntPtr SendMessage(IntPtr window, uint message, IntPtr wParam, IntPtr lParam);

    [DllImport("user32.dll", ExactSpelling = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool RedrawWindow(IntPtr window, IntPtr updateRect, IntPtr updateRegion, uint flags);

    [DllImport("kernel32.dll", ExactSpelling = true)]
    private static extern uint SetThreadExecutionState(uint flags);

    [DllImport("wtsapi32.dll", ExactSpelling = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool WTSRegisterSessionNotification(IntPtr window, uint flags);

    [DllImport("wtsapi32.dll", ExactSpelling = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool WTSUnRegisterSessionNotification(IntPtr window);
}
