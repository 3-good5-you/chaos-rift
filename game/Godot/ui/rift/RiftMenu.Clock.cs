using Godot;
using PoC.Engine;

namespace PoC.Game.UI;

/// The clock tower, the look of OPTIONS (user's pick 2026-12-27): pale blue boards by day, deep teal at night, a train of gears along the floor.
/// Tabs, buttons and the picked choice are enamel plates with a brass rim, gold = picked; a gear runs along a toothed rail (sliders) and through a
/// brass slot (ON / OFF); questions and pickers stand on an enamel board with a screw in each corner. `clockwork` puts this place's back button,
/// quiet buttons, board and name field into the shared functions (TopBack, Solid, Ask, NamePrompt). Paintings: tools/regular_map/clock.py.
public abstract partial class RiftMenu
{
    protected bool clockwork;
    protected static readonly Color Enamel = new(0.059f, 0.227f, 0.29f), EnamelDim = new(0.173f, 0.298f, 0.345f), OnGold = new(0.11f, 0.08f, 0.024f);
    protected static readonly Color Brass = new(0.29f, 0.18f, 0.03f), Slot = new(0.043f, 0.165f, 0.22f);

    /// Rift() with the tower instead of its own ground.
    protected void ClockTower() { clockwork = true; Scenery("clock"); }
    /// What the screen needs the moment it opens (on GAME), for Painted().
    static IEnumerable<string> ClockPictures()
    {
        string f = "res://assets/regular/clock_";
        foreach (var s in new[] { "day.jpg", "night.jpg" }) yield return f + (TouchInput.Phone ? "phone_" : "") + s;
        foreach (var s in new[] { "key", "gold", "gear", "gear2" }) yield return f + s + ".webp";
        if (!TouchInput.Phone) yield return f + "glass.webp";
    }

    // ---------------------------------------------------------------- plates

    /// The back button: a small enamel face in a brass ring; the title beside it takes you back too.
    void BackDial(Control host, string title)
    {
        bool ph = TouchInput.Phone; float d = ph ? CH : 74; int n = ph ? 40 : 38; var mid = ph ? BackAt + new Vector2(d, d) / 2 : new Vector2(BackAt.X + BackD / 2, 94 * Math.Min(1, Sy) + 2);
        float x = HeadX - (mid.X - d / 2) + (ph ? 0 : 14), wide = title == "" ? 0 : Title.GetStringSize(Lang.Tr(title), HorizontalAlignment.Left, -1, n).X; bool hov = false;
        var c = new Control { Name = "Back", Position = mid - new Vector2(d, d) / 2, Size = new Vector2(title == "" ? d : x + wide, d) }; host.AddChild(c);
        c.Draw += () =>
        {
            var o = new Vector2(d, d) / 2; float r = d / 2;
            c.DrawStyleBox(Box(hov ? Gold0 : Gold1, Brass, 2, (int)r, 7, new Color(0.02f, 0.1f, 0.14f, 0.4f), new Vector2(0, 4)), new Rect2(0, 0, d, d));
            c.DrawCircle(o, r * 0.79f, new Color(0.54f, 0.353f, 0.08f), antialiased: true); c.DrawCircle(o, r * 0.75f, hov ? Colors.White : Silk0, antialiased: true);
            Chevron(c, o - new Vector2(hov ? 3 : 0, 0), -1, d * 0.18f, new Color(0.06f, 0.29f, 0.37f), Math.Max(5, d * 0.08f));
        };
        if (title != "") Exact(c, title, Title, n, Enamel, new Rect2(x, 0, wide + 4, d), HorizontalAlignment.Left);
        Click(c, OnBack, on => { if (on) UiSound(false); hov = on; c.QueueRedraw(); });
        if (host == this) Callable.From(() => { if (IsInstanceValid(c) && c.GetParent() == this) MoveChild(c, -1); }).CallDeferred();
    }

    NinePatchRect Plate(Control host, string file, Rect2 r) => Slab(host, "clock_" + file, r, 12, 28, 1);

    /// A button of this place: white enamel, or `red` for what can't be undone.
    protected Control EnamelKey(Control host, Rect2 r, string s, Action act, int size = 23, bool red = false)
    {
        var c = new Control { Position = r.Position, Size = r.Size }; host.AddChild(c); var face = Plate(c, red ? "red" : "key", new Rect2(Vector2.Zero, r.Size));
        KeyWord(c, s, size, red, r.Size); Click(c, () => { UiSound(true); act(); }, on => { if (on) UiSound(false); face.SelfModulate = on ? new Color(1.1f, 1.09f, 1.04f) : Colors.White; });
        return c;
    }
    static void KeyWord(Control c, string s, int size, bool red, Vector2 box)
    {
        var l = Exact(c, s, Award, size, red ? new Color(1, 0.98f, 0.94f) : Enamel, new Rect2(12, 0, box.X - 24, box.Y));
        if (red) Edged(l, new Color(0.35f, 0.06f, 0.08f), 6);
    }

    /// The tabs' signs: a head, two cards, a note, a cog, a screen, a finger.
    static void TabSign(CanvasItem c, string tab, Vector2 o, float q, Color col)
    {
        void At(float turn) => c.DrawSetTransform(o, turn, new Vector2(q, q));
        At(0);
        switch (tab)
        {
            case "PROFILE":
                c.DrawCircle(new Vector2(0, -8), 8.5f, col, antialiased: true);
                c.DrawColoredPolygon(Enumerable.Range(0, 13).Select(i => { float a = Mathf.Pi + i * Mathf.Pi / 12; return new Vector2(17 * MathF.Cos(a), 17 + 15 * MathF.Sin(a)); }).ToArray(), col); break;
            case "GAME": At(-0.24f); c.DrawRect(new Rect2(-13, -16, 19, 27), col, false, 3); At(0.17f); c.DrawRect(new Rect2(-4, -13, 19, 27), col); break;
            case "SOUND":
                c.DrawPolyline(new Vector2[] { new(-7, 11), new(-7, -14), new(14, -18), new(14, 7) }, col, 3.6f, true); c.DrawLine(new Vector2(-7, -11), new Vector2(14, -15), col, 6, true);
                foreach (var p in new Vector2[] { new(-12, 12), new(9, 8) }) c.DrawCircle(p, 6.2f, col, antialiased: true); break;
            case "GRAPHICS":
                c.DrawRect(new Rect2(-18, -15, 36, 25), col, false, 4); c.DrawLine(new Vector2(-9, 17), new Vector2(9, 17), col, 4); c.DrawLine(new Vector2(0, 10), new Vector2(0, 17), col, 4);
                c.DrawColoredPolygon(new Vector2[] { new(-12, 6), new(-4, -4), new(2, 2), new(7, -3), new(13, 6) }, col); break;
            case "TOUCH":
                c.DrawCircle(new Vector2(-0.5f, -14), 4.6f, col, antialiased: true);
                c.DrawColoredPolygon(new Vector2[] { new(-5, -14), new(4, -14), new(4, -3), new(13, 0), new(17, 4), new(17, 8), new(14, 19), new(-3, 19), new(-14, 5), new(-14, 1), new(-10, 0), new(-5, 4) }, col); break;
            default: for (int i = 0; i < 8; i++) { At(i * Mathf.Pi / 4); c.DrawRect(new Rect2(-3.6f, -18, 7.2f, 9), col); } At(0); c.DrawArc(Vector2.Zero, 9.5f, 0, Mathf.Tau, 32, col, 6.5f, true); break;
        }
        c.DrawSetTransform(Vector2.Zero);
    }

    protected TextureRect Wheel(Control host, string file, Vector2 mid, float r)
    {
        float d = r / 74 * 160; var t = Pic(host, Stone("clock_" + file), mid - new Vector2(d, d) / 2, new Vector2(d, d)); t.PivotOffset = new Vector2(d, d) / 2; return t;
    }

    /// The tabs down the day side: a plate each, its sign in a gear. The open one is gold and longer. Returns the setter.
    protected Action<int> PlateTabs(Control host, string[] tabs, int on, Action<int> pick)
    {
        bool ph = TouchInput.Phone; float s = Math.Min(1, Sy), x = ph ? 36 : 84, y0 = ph ? Up(122) : 196 * s, step = ph ? Up(100) : 174 * s, h = ph ? CH : 104 * s, r = ph ? 46 : 60 * s, more = ph ? 28 : 34;
        float end = CrackX(y0 + step * (tabs.Length - 1) + h) - (ph ? 22 : 40), w = Math.Min(ph ? 386 : 396, end - x - more), tx = ph ? 104 : 124; var roots = new List<Action<bool, bool>>(); int now = on;
        Font f = Award; int size = ph ? 28 : 31, n = OneSize(tabs, f, w - tx - 30, size, (int)(size * 0.78f)); if (tabs.Any(t => f.GetStringSize(Lang.Tr(t), HorizontalAlignment.Left, -1, n).X > w - tx - 30)) { f = BodyBold; n = OneSize(tabs, f, w - tx - 30, size, 16); }
        for (int i = 0; i < tabs.Length; i++)
        {
            int k = i; var c = new Control { Position = new Vector2(x, y0 + i * step), Size = new Vector2(w, h) }; host.AddChild(c);
            var plate = Plate(c, "key", new Rect2(30, 0, w - 30, h)); var gear = Wheel(c, "gear2", new Vector2(42, h / 2), r); gear.Rotation = i * 0.2f;
            var face = new Control { Size = c.Size, MouseFilter = MouseFilterEnum.Ignore }; c.AddChild(face); bool open = false;
            face.Draw += () =>
            {
                float q = c.Size.X; foreach (float y in new[] { h * 0.22f, h * 0.78f }) { var o = new Vector2(q - 23, y); face.DrawCircle(o, 5, Brass, antialiased: true); face.DrawCircle(o, 3.8f, Gold2, antialiased: true); face.DrawLine(o - new Vector2(3, 0), o + new Vector2(3, 0), Brass, 1.5f); }
                var m = new Vector2(42, h / 2); face.DrawCircle(m, r * 0.58f, new Color(0.416f, 0.26f, 0.06f), antialiased: true); face.DrawCircle(m, r * 0.545f, Silk0, antialiased: true); TabSign(face, tabs[k], m, r / 58, open ? new Color(0.54f, 0.29f, 0.03f) : Enamel);
            };
            var l = Exact(c, tabs[i], f, n, Enamel, new Rect2(tx, 0, w - tx - 26, h), HorizontalAlignment.Left);
            void Show(bool a, bool slide)
            {
                open = a; plate.Texture = Stone(a ? "clock_gold" : "clock_key"); gear.Texture = Stone(a ? "clock_gear" : "clock_gear2"); l.AddThemeColorOverride("font_color", a ? OnGold : Enamel);
                float to = w + (a ? more : 0); void Wide(float v) { c.Size = new Vector2(v, h); plate.Size = new Vector2(v - 30 + 24, h + 24); face.QueueRedraw(); }
                if (!slide || Math.Abs(c.Size.X - to) < 1) { Wide(to); return; }
                var t = Ink_.Only(this, c); t.SetParallel(); t.TweenMethod(Callable.From<float>(Wide), c.Size.X, to, 0.16).SetTrans(Tween.TransitionType.Quad).SetEase(Tween.EaseType.Out); t.TweenProperty(gear, "rotation", gear.Rotation + (a ? 0.7f : -0.7f), 0.25).SetTrans(Tween.TransitionType.Quad).SetEase(Tween.EaseType.Out);
            }
            Show(i == on, false); roots.Add(Show);
            Click(c, () => { if (k == now) return; UiSound(false); pick(k); }, o => { if (o && k != now) UiSound(false); plate.SelfModulate = o && k != now ? new Color(1.08f, 1.08f, 1.04f) : Colors.White; });
        }
        return i => { if (i == now) return; int old = now; now = i; roots[old](false, true); roots[i](true, true); };
    }

    // ---------------------------------------------------------------- rows

    static bool Arabic(string s) => s.Any(ch => ch >= 0x600 && ch < 0x780);

    /// The choices of a setting as words over a brass rail; a gold plate slides to the picked one. Every word's whole height is its button.
    protected void RailChoice(Control host, Rect2 r, PRow row)
    {
        var o = row.Ch!; var c = new Control { Position = r.Position, Size = r.Size, MouseFilter = MouseFilterEnum.Ignore }; host.AddChild(c); int size = TouchInput.Phone ? 24 : 23, n = size; Font f = Award; const float air = 30;
        int Z_(string s) => Arabic(s) && Lang.Code != "ar" ? n + 7 : n;   // the Arabic word among Latin ones looks a size smaller
        float Wide(string s) => f.GetStringSize(Lang.Tr(s), HorizontalAlignment.Left, -1, Z_(s)).X; bool Over() => o.Sum(s => Wide(s) + air) > r.Size.X;
        while (n > size * 0.82f && Over()) n--; if (Over()) { f = BodyBold; n = size; while (n > 15 && Over()) n--; }
        float share = (r.Size.X - o.Sum(Wide)) / o.Length, x = 0, h = r.Size.Y - 10; var cell = o.Select(s => { var q = new Rect2(x, 0, Wide(s) + share, r.Size.Y); x += q.Size.X; return q; }).ToArray();
        c.Draw += () =>
        {
            float y = r.Size.Y - 1; c.DrawStyleBox(Box(Gold1, new Color(0.227f, 0.133f, 0.024f), 1, 3), new Rect2(0, y - 3, r.Size.X, 6));
            foreach (var q in cell) { var m = new Vector2(q.GetCenter().X, y); c.DrawCircle(m, 6.6f, new Color(0.227f, 0.133f, 0.024f), antialiased: true); c.DrawCircle(m, 5.2f, Gold1, antialiased: true); }
        };
        var plate = Plate(c, "gold", new Rect2(0, 0, 100, h)); var words = new Label[o.Length];
        void Paint(bool slide)
        {
            int on = row.Get!(); var to = new Vector2(cell[on].Position.X + 4 - 12, -12); var wide = new Vector2(cell[on].Size.X - 8 + 24, h + 24);
            if (slide) { var t = Ink_.Only(this, plate); t.SetParallel(); t.TweenProperty(plate, "position", to, 0.16).SetTrans(Tween.TransitionType.Quad).SetEase(Tween.EaseType.Out); t.TweenProperty(plate, "size", wide, 0.16); } else { plate.Position = to; plate.Size = wide; }
            for (int i = 0; i < words.Length; i++) { words[i].AddThemeColorOverride("font_color", i == on ? OnGold : Night1); words[i].AddThemeConstantOverride("outline_size", i == on ? 0 : 7); }
        }
        for (int i = 0; i < o.Length; i++)
        {
            int k = i; var hit = new Control { Position = cell[i].Position, Size = cell[i].Size }; c.AddChild(hit); words[i] = Edged(Exact(hit, o[i], f, Z_(o[i]), Night1, new Rect2(0, 0, cell[i].Size.X, h)), NightEdge, 7); if (Arabic(o[i]) && Lang.Code != "ar") words[i].Position -= new Vector2(0, 5);
            Click(hit, () => { UiSound(true); row.Set!(k); if (!IsInstanceValid(c)) return; Paint(true); TouchChanged?.Invoke(); }, on => { if (k != row.Get!()) words[k].AddThemeColorOverride("font_color", on ? NightGold : Night1); });
        }
        Paint(false);
    }

    /// ON / OFF: a gear in a brass slot at the right end, its word beside it.
    protected void GearSwitch(Control host, Rect2 r, PRow row)
    {
        const float w = 150, h = 54; float room = Math.Min(330, r.Size.X); var c = new Control { Position = new Vector2(r.End.X - room, r.Position.Y), Size = new Vector2(room, r.Size.Y) }; host.AddChild(c); float x = room - w - 6, y = r.Size.Y / 2; bool hov = false;
        c.Draw += () =>
        {
            c.DrawStyleBox(Box(hov ? Gold0 : Gold1, new Color(0.227f, 0.133f, 0.024f), 2, (int)(h / 2), 6, new Color(0, 0.05f, 0.08f, 0.4f), new Vector2(0, 4)), new Rect2(x, y - h / 2, w, h));
            c.DrawStyleBox(Box(row.Get!() == 1 ? new Color(0.91f, 0.647f, 0.17f) : Slot, new Color(0.227f, 0.133f, 0.024f), 2, (int)(h / 2) - 6), new Rect2(x + 6, y - h / 2 + 6, w - 12, h - 12));
        };
        float At(int v) => x + (v == 1 ? w - 34 : 34); var gear = Wheel(c, "gear", new Vector2(At(row.Get!()), y), 41);
        var cap = new Control { MouseFilter = MouseFilterEnum.Ignore }; gear.AddChild(cap); cap.Draw += () => { var m = gear.PivotOffset; cap.DrawCircle(m, 18, new Color(0.416f, 0.26f, 0.06f), antialiased: true); cap.DrawCircle(m, 16, Silk0, antialiased: true); };
        var word = Edged(Exact(c, row.Ch![row.Get!()], Award, 26, Night1, new Rect2(0, 0, x - 24, r.Size.Y), HorizontalAlignment.Right), NightEdge, 7);
        void Tint() => word.AddThemeColorOverride("font_color", row.Get!() == 1 ? Night1 : new Color(0.7f, 0.8f, 0.84f)); Tint();
        Click(c, () =>
        {
            UiSound(true); int v = 1 - row.Get!(); row.Set!(v); word.Text = row.Ch![v]; Tint(); c.QueueRedraw();
            var t = Ink_.Only(this, gear); t.SetParallel(); t.TweenProperty(gear, "position:x", At(v) - gear.Size.X / 2, 0.18).SetTrans(Tween.TransitionType.Quad).SetEase(Tween.EaseType.Out); t.TweenProperty(gear, "rotation", v == 1 ? 2f : 0f, 0.18);
            TouchChanged?.Invoke();
        }, on => { if (on) UiSound(false); hov = on; c.QueueRedraw(); });
    }

    /// A slider: the gear rolls along a toothed rail, gold under it as far as it is turned up. The whole row is its thumb.
    protected void RackSlider(Control host, Rect2 r, PRow row)
    {
        var c = new Control { Position = r.Position, Size = r.Size, MouseFilter = MouseFilterEnum.Stop, MouseDefaultCursorShape = CursorShape.PointingHand }; host.AddChild(c);
        const float R = 44; float x0 = R, x1 = r.Size.X - 104, cy = r.Size.Y / 2, rail = cy + 26; var steel = new Color(0.72f, 0.784f, 0.816f); int teeth = (int)((x1 - x0) / 15);
        var val = NightText(c, "", Award, 32, NightGold, new Rect2(x1 + 24, cy - 24, r.Size.X - x1 - 24, 48), HorizontalAlignment.Right);
        c.Draw += () =>
        {
            float v = row.GetF!(), w = x1 - x0, q = w / teeth; c.DrawRect(new Rect2(x0, rail, w, 10), steel);
            for (int i = 0; i < teeth; i++) { float a = x0 + i * q; c.DrawColoredPolygon(new Vector2[] { new(a + q * 0.2f, rail + 1), new(a + q * 0.38f, rail - 8), new(a + q * 0.72f, rail - 8), new(a + q * 0.9f, rail + 1) }, steel.Lightened(0.35f)); }
            c.DrawRect(new Rect2(x0, rail, w, 10), new Color(0.04f, 0.11f, 0.15f), false, 1.4f); c.DrawStyleBox(Box(new Color(0.024f, 0.133f, 0.19f), new Color(0.01f, 0.07f, 0.1f), 1, 5), new Rect2(x0, rail + 14, w, 10));
            if (v > 0) c.DrawStyleBox(Box(Gold1, new Color(0.227f, 0.133f, 0.024f), 1, 5), new Rect2(x0, rail + 14, Math.Max(10, w * v), 10));
        };
        var gear = Wheel(c, "gear", new Vector2(x0, rail - 8 - R + 5), R);
        void Set() { float v = row.GetF!(), x = Mathf.Lerp(x0, x1, v); gear.Position = new Vector2(x - gear.Size.X / 2, gear.Position.Y); gear.Rotation = (x - x0) / R; val.Text = $"{(int)Math.Round(v * 100)}"; c.QueueRedraw(); }
        void At(float px) { row.SetF!(Mathf.Clamp((px - x0) / (x1 - x0), 0, 1)); Set(); TouchChanged?.Invoke(); }
        c.GuiInput += e =>
        {
            if (e is InputEventMouseButton { ButtonIndex: MouseButton.Left, Pressed: true } mb) At(mb.Position.X);
            else if (e is InputEventMouseMotion { ButtonMask: MouseButtonMask.Left } mm) At(mm.Position.X);
        };
        c.MouseEntered += () => gear.SelfModulate = new Color(1.12f, 1.1f, 1.04f); c.MouseExited += () => gear.SelfModulate = Colors.White; Set();
    }

    // ---------------------------------------------------------------- the clock itself

    /// The tower's face, `r` in radius; your picture stands in its middle.
    protected void TowerFace(Control host, Vector2 mid, float r) { float d = r / 292 * 800; Pic(host, Stone("clock_dial"), mid - new Vector2(d, d) / 2, new Vector2(d, d)); }

    /// Something that belongs to one tab only: `at` = where the picture's point `foot` lands, `k` its scale.
    protected TextureRect Piece(Control host, string file, Vector2 size, Vector2 foot, Vector2 at, float k) => Pic(host, Stone("clock_" + file), at - foot * k, size * k);

    /// A red plate that fills while pressed and acts after `secs`; letting go or sliding off empties it. The clock over it runs along.
    protected Control HoldPlate(Control host, Rect2 r, string s, float secs, Vector2 clock, float R, Action act)
    {
        var c = new Control { Position = r.Position, Size = r.Size }; host.AddChild(c); var under = Plate(c, "red", new Rect2(Vector2.Zero, r.Size)); under.SelfModulate = new Color(0.48f, 0.42f, 0.46f);
        var fill = new Control { ClipContents = true, Position = new Vector2(0, -12), MouseFilter = MouseFilterEnum.Ignore }; c.AddChild(fill); Plate(fill, "red", new Rect2(new Vector2(0, 12), r.Size)); KeyWord(c, s, 24, true, r.Size);
        var face = new Control { Position = clock, MouseFilter = MouseFilterEnum.Ignore }; host.AddChild(face); float p = 0; Tween? tw = null;
        Vector2 On(float t, float d) { float a = t * Mathf.Tau - Mathf.Pi / 2; return new Vector2(d * MathF.Cos(a), d * MathF.Sin(a)); }
        face.Draw += () =>
        {
            var dark = new Color(0.137f, 0.137f, 0.18f); int e = (int)(R + 14); face.DrawStyleBox(Box(Gold1, new Color(0.227f, 0.133f, 0.024f), 2, e, 8, new Color(0, 0.05f, 0.08f, 0.35f), new Vector2(2, 7)), new Rect2(-e, -e, 2 * e, 2 * e));
            face.DrawCircle(Vector2.Zero, R + 1.5f, new Color(0.54f, 0.353f, 0.08f), antialiased: true); face.DrawCircle(Vector2.Zero, R, Silk0, antialiased: true);
            if (p > 0.004f) { int n = Math.Max(2, (int)(p * 60)); face.DrawColoredPolygon(Enumerable.Range(0, n + 1).Select(i => On(p * i / n, R - 2)).Prepend(Vector2.Zero).ToArray(), new Color(0.88f, 0.4f, 0.35f)); }
            for (int i = 0; i < 36; i++) face.DrawLine(On(i / 36f, R * 0.95f), On(i / 36f, R * (i % 12 == 0 ? 0.8f : 0.88f)), dark, i % 12 == 0 ? 6 : 2, true);
            var tip = On(p, R * 0.9f); var side = On(p + 0.25f, 9); face.DrawColoredPolygon(new[] { side, tip, -side }, new Color(0.11f, 0.165f, 0.2f)); face.DrawCircle(Vector2.Zero, 14, new Color(0.227f, 0.133f, 0.024f), antialiased: true); face.DrawCircle(Vector2.Zero, 12, Gold1, antialiased: true);
        };
        for (int i = 0; i < 3; i++) { var at = On(i / 3f, R * 0.52f); Exact(face, i == 0 ? "3" : i.ToString(), Award, 30, new Color(0.137f, 0.137f, 0.18f), new Rect2(at - new Vector2(24, 22), new Vector2(48, 44))); }
        void Show(float v) { p = v; fill.Size = new Vector2(v <= 0 ? 0 : 6 + (r.Size.X - 12) * v + (v >= 1 ? 18 : 0), r.Size.Y + 24); face.QueueRedraw(); }
        void Stop() { tw?.Kill(); tw = null; Show(0); }
        c.MouseDefaultCursorShape = CursorShape.PointingHand;
        c.GuiInput += e =>
        {
            if (e is not InputEventMouseButton { ButtonIndex: MouseButton.Left } mb) return;
            if (!mb.Pressed) { Stop(); return; }
            if (tw != null) return;
            UiSound(false); tw = c.CreateTween(); tw.TweenMethod(Callable.From<float>(Show), 0f, 1f, secs); tw.TweenCallback(Callable.From(() => { tw = null; UiSound(true); act(); }));
        };
        c.MouseExited += Stop; Show(Demo.Arg("state") == "resethold" ? 0.55f : 0);   // dev shot: half held
        return c;
    }
}
