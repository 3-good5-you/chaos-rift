using Godot;

namespace PoC.Game.UI;

/// Touch screens (Android test builds, 2026-12-06): turns one finger into the mouse the game was built for, so every
/// screen keeps working unchanged. Touch down = hover (card detail shows), tap = left click, drag = left drag,
/// double tap = double click. The Android Back gesture = Esc.
/// Godot's own touch-to-mouse is turned off: it clicks on touch DOWN, before the hover has moved, so the first tap on a
/// hand card would play it. Autoload (project.godot); does nothing on a PC unless run with --touch.
public partial class TouchInput : Node
{
    public static bool On { get; private set; }
    /// Phone layout: the canvas is 1280x720 (wider on long screens) instead of 1920x1080, so everything draws 1.5x as
    /// big; screens that need it lay out for that with `Phone`. PC preview: `--phone` (a 1600x720 window = a 20:9 phone).
    public static bool Phone { get; private set; }

    const float DragPx = 18f, DoubleSec = 0.35f, DoublePx = 40f;
    int finger = -1;
    Vector2 start, last, lastTap = new(-999, -999);
    double lastTapAt = -9;
    bool dragging;
    /// True from a drag's start until the next touch: the game tells a drag's press from a tap's (DuelField.Drag.cs).
    public static bool Dragging { get; private set; }
    /// When a finger last went down or up (seconds): vibration only answers your own touches (Settings.Buzz).
    public static double LastTouch { get; private set; } = -9;
    /// The pointer moves only with a finger (a phone or tablet): hover is picked on touches, not every frame.
    public static bool FingerOnly { get; private set; }
    /// A finger is on the screen now (a hold is timed against it: RiftMenu.TapHold).
    public static bool Down { get; private set; }
    /// Counts the fingers put down: tells a tap from the touch that made something appear under it (DuelField.TouchBar.cs).
    public static int Touches { get; private set; }
    /// Set by a hold that fired: the finger's lift is then no tap.
    public static bool SwallowTap;

    public override void _Ready()
    {
        var args = OS.GetCmdlineUserArgs();
        Phone = OS.HasFeature("android") || OS.HasFeature("ios") || args.Contains("--phone");
        On = Phone || args.Contains("--touch");
        // A real touch screen: the pointer only moves with a finger. `--touchonly` (dev): the PC preview acts the same
        // (the mouse is then a parked finger that never moves), to check what a phone sees.
        FingerOnly = On && (OS.HasFeature("mobile") || args.Contains("--touchonly"));
        if (Phone)
        {
            GetTree().Root.ContentScaleSize = new Vector2I(1280, 720);
            // --phonesize=WxH: the preview window's shape (canvas units: 1560x720 = Galaxy S23, 1280x720 = 16:9, 1280x960 = 4:3 tablet)
            var size = args.FirstOrDefault(a => a.StartsWith("--phonesize="))?[12..].Split('x') is [var w, var h] ? new Vector2I(int.Parse(w), int.Parse(h)) : new Vector2I(1600, 720);
            // --phonescale=1.5: the window that many times the canvas, like a real phone's pixels (a 1080 px tall screen
            // shows the 720 canvas at 1.5x): what made taps land off target on the device (2026-12-10)
            float k = args.FirstOrDefault(a => a.StartsWith("--phonescale="))?[13..] is { } ks ? float.Parse(ks, System.Globalization.CultureInfo.InvariantCulture) : 1f;
            if (args.Contains("--phone")) { DisplayServer.WindowSetMode(DisplayServer.WindowMode.Windowed); DisplayServer.WindowSetSize((Vector2I)((Vector2)size * k)); }
        }
        if (Settings.Filming) { DisplayServer.WindowSetMode(DisplayServer.WindowMode.Windowed); DisplayServer.WindowSetSize(new Vector2I(1920, 1080)); FilmHand.GiveBackFocus(); FilmHand.Start(); }   // the movie writer crops any other shape
        if (!On) { Cursors.Install(GetTree().Root); SetProcess(false); SetProcessInput(false); return; }
        Input.EmulateMouseFromTouch = false;
        ProcessMode = ProcessModeEnum.Always;
        root = GetTree().Root;
    }

    static double Now => Time.GetTicksMsec() / 1000.0;

    public override void _Input(InputEvent e)
    {
        switch (e)
        {
            case InputEventScreenTouch { Pressed: true } t when finger < 0:
                finger = t.Index; start = last = t.Position; LastTouch = Now; dragging = Dragging = false; Down = true; Touches++; SwallowTap = false;
                Motion(t.Position, (MouseButtonMask)0);   // hover first: the game's _Process picks the card under it
                break;
            case InputEventScreenDrag d when d.Index == finger:
                if (!dragging && d.Position.DistanceTo(start) > DragPx) { dragging = Dragging = true; Button(MouseButton.Left, start, true); }
                if (dragging) Motion(d.Position, MouseButtonMask.Left);
                last = d.Position;
                break;
            case InputEventScreenTouch { Pressed: false } t when t.Index == finger:
                finger = -1; LastTouch = Now; Down = false;
                if (SwallowTap && !dragging) { SwallowTap = false; Motion(t.Position, 0); break; }
                if (dragging) { Button(MouseButton.Left, t.Position, false); break; }
                bool dbl = Now - lastTapAt < DoubleSec && t.Position.DistanceTo(lastTap) < DoublePx;
                Button(MouseButton.Left, t.Position, true, dbl);
                Button(MouseButton.Left, t.Position, false);
                lastTapAt = dbl ? -9 : Now; lastTap = t.Position;
                break;
        }
    }

    // No hold = right click any more (2026-12-10, phone test): every screen has its own back / PASS / CANCEL button now,
    // and a slow tap went back a screen.

    public override void _Notification(int what)
    {
        // Android may kill a backgrounded app without warning: write the save on the way out (2026-12-17 audit)
        if (what == NotificationApplicationPaused) { Session.SaveLoaded(); return; }
        if (what != NotificationWMGoBackRequest || !On) return;
        Input.ParseInputEvent(new InputEventAction { Action = "ui_cancel", Pressed = true });
        Input.ParseInputEvent(new InputEventAction { Action = "ui_cancel", Pressed = false });
    }

    static Viewport? root;
    /// _Input gets the touch in canvas units (1280x720 style), but WarpMouse and ParseInputEvent take window pixels and
    /// scale them down again: on a 1080 px tall phone every tap landed at 2/3 of where the finger was (2026-12-10).
    static Vector2 Win(Vector2 canvas) => root == null ? canvas : root.GetFinalTransform() * canvas;

    static Vector2 lastMotion;
    static void Motion(Vector2 at, MouseButtonMask mask)
    {
        at = Win(at);
        Input.WarpMouse(at);
        // Relative too: a finger drag scrolls a text by it (the card info, DuelField.Hud.cs)
        Input.ParseInputEvent(new InputEventMouseMotion { Position = at, GlobalPosition = at, ButtonMask = mask, Relative = mask == 0 ? Vector2.Zero : at - lastMotion });
        lastMotion = at;
    }

    static void Button(MouseButton b, Vector2 at, bool down, bool dbl = false) =>
        Input.ParseInputEvent(new InputEventMouseButton
        {
            ButtonIndex = b, Pressed = down, DoubleClick = dbl, Position = Win(at), GlobalPosition = Win(at),
            ButtonMask = down ? (b == MouseButton.Left ? MouseButtonMask.Left : MouseButtonMask.Right) : (MouseButtonMask)0,
        });
}
