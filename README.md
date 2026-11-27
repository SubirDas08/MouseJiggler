# Mouse Jiggler

A Windows desktop app with adjustable pointer movement and Windows Keep Awake modes.

## Run

Open the built `MouseJiggler.exe` in `bin\Release\net10.0-windows`. It requires the .NET 10 Desktop Runtime and does not need an installer. To build from source with the .NET 10 SDK or newer:

```powershell
dotnet build -c Release
```

## Controls

1. Pick a **Profile** or set the **Activity** yourself. **Presentation** keeps the PC and display awake; **Long Build** keeps the PC awake but lets the display switch off. Neither moves the pointer, changes presence status, nor overrides Windows lock policies.
2. Set **Size** (1–600 pixels, default 12) and **Move every** for movement activities. **Preset square** and **Random nearby** jump between points. **Smooth Arc** glides along a short curve and retraces it on the next interval. **Gentle Drift** glides out and back in one interval. The preview fits a sample path to the panel without moving the real pointer. Pick a **Monitor**, or use **Follow cursor**. The app waits if the pointer is outside the chosen monitor and never moves it there itself.
3. Optionally enable **Scroll wheel**, **Right-click**, or both. These send real mouse input and are off by default. A scroll moves one wheel notch, alternating directions; when both are enabled, the app alternates between scrolling and right-clicking at the movement interval.
4. Set **Start after** to a delay in seconds (`0` starts immediately), and **Stop after** to the number of seconds to run after activation (`0` runs until stopped). Pauses don't extend the stop timer.
5. Click **Start**. If you enabled optional actions, click **Confirm input** to start the run. Settings remain readable but locked during confirmation and while running. Click **Stop** or press **Esc** while the app has focus to cancel. Locking Windows or closing the app ends the run; it doesn't restart automatically.

**Random Mix** picks a square loop, nearby jump, smooth arc, or gentle drift each interval. It draws a fresh size between 1 pixel and the configured **Size** (values can repeat). **Size** is the maximum distance on each axis from where the run started or where you last moved the pointer. The monitor edge can shorten a move.

The resizable window uses a dark theme on supported versions of Windows. Its minimum size keeps the activity controls, preview, buttons, and status visible; the window scrolls if the display cannot fit that size. In the preview, dashed lines show jumps and solid lines show glides. A filled dot marks the start; an outlined ring marks the end when it differs from the start. The grid fits the selected size rather than representing your monitor or live pointer. Keep Awake activities show what stays awake instead of drawing a path.

When the pointer changes position between checks, the app skips the move or cancels an in-progress glide. It resumes after the pointer stays still between scheduled checks and uses that position as the new starting point. Optional scrolls and clicks occur only after a glide completes. The app does not install input hooks or record keystrokes.

Optional actions are only sent if the app under the pointer is the active window and is not Mouse Jiggler. The app skips actions during a Windows menu, a mouse drag, or while a mouse button or modifier is held. Right-clicking can open a context menu in the other app; Mouse Jiggler does not dismiss it. These actions do not guarantee that Teams stays **Available**.

To save settings for later, type a name into **Profile** and click **Save profile**. Select a saved name to load it; loading never starts a run. Custom profiles are stored locally under `%LOCALAPPDATA%\MouseJiggler`.

Keep private workspace files under `local\`, `private\`, or `data\` at the repository root; Git ignores those folders. Ignore rules do not remove files already tracked by Git.

Click **Collapse** to shrink the window to **Start**, **Stop**, and the status. To expand it again, right-click the title bar (or press **Alt+Space**) and choose **Toggle compact view**. An active run continues when switching views. Starting with optional mouse actions enabled opens the full view for confirmation before any input is sent.

The app starts idle. It uses one Windows Forms timer, does not poll while stopped or during an unlimited Keep Awake run, and does not install a background service.

## Checks

Run the dependency-free movement, timing, and profile checks without moving the real pointer:

```powershell
dotnet run --project .\tests\MouseJiggler.Checks.csproj -c Release
```
