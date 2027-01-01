using Godot;
using PoC.Engine;

namespace PoC.Game.UI;

/// The hall of champions, the look of RECORDS (user's pick 2026-12-27): a green silk room, pale by day, deep at night. The tabs are winner's
/// ribbons, the picked row a cream ribbon with gold edges; ACHIEVEMENTS shows its prize in a lit niche between two gold cups, REPLAYS the rival on
/// a rolled-down screen. Questions come on an award sheet. `champions` puts this place's own back button, page arrows, quiet buttons and
/// sheets into the shared functions (TopBack, StonePager, Solid, Ask, NamePrompt). Paintings: tools/regular_map/champions.py.
public abstract partial class RiftMenu
{
    protected bool champions;
    protected static readonly Color SilkInk = new(0.09f, 0.208f, 0.165f), SilkDim = new(0.298f, 0.416f, 0.353f), SilkGreen = new(0.12f, 0.54f, 0.37f);
    protected static readonly Color Gold0 = new(1, 0.94f, 0.72f), Gold1 = new(0.933f, 0.725f, 0.298f), Gold2 = new(0.79f, 0.54f, 0.173f), GoldEdge = new(0.35f, 0.227f, 0.03f), Silk0 = new(1, 0.992f, 0.957f), Silk1 = new(0.945f, 0.91f, 0.816f), Silk2 = new(0.863f, 0.812f, 0.682f),
        SilkEdge = new(0.54f, 0.478f, 0.314f), SilkThread = new(0.79f, 0.627f, 0.29f), Grey0 = new(0.85f, 0.863f, 0.824f), Grey1 = new(0.667f, 0.698f, 0.65f);

    static Font? award;
    /// Title with its letters a little closer: names in a list.
    protected static Font Award => award ??= Fonts.Spaced(Sys(new[] { "Perpetua Titling MT", "Castellar" }, 700), 3);

    /// Rift() with the hall instead of its own ground.
    protected void Champions() { champions = true; Scenery("champions"); }
    /// Asks for the pictures of the screen about to open (Transition); true once they are read. Other scenes: nothing to wait for.
    public static bool Painted(string scene)
    {
        if (scene.EndsWith("/MainMenu.tscn")) { var s = SkyPictures().ToArray(); Soon(s); return s.All(p => ResourceLoader.LoadThreadedGetStatus(p) != ResourceLoader.ThreadLoadStatus.InProgress); }
        if (scene.EndsWith("/SideDeck.tscn")) { string h = TouchInput.Phone ? "shrine_phone_" : "shrine_"; var s = new[] { h + "day.jpg", h + "night.jpg", "stone_night.webp", "stone_day.webp" }.Take(TouchInput.Phone ? 3 : 4).Select(f => "res://assets/regular/" + f).ToArray(); Soon(s); return s.All(p => ResourceLoader.LoadThreadedGetStatus(p) != ResourceLoader.ThreadLoadStatus.InProgress); }
        bool niche = scene.EndsWith("/Achievements.tscn"), tower = scene.EndsWith("/Options.tscn"); if (!niche && !tower && !scene.EndsWith("/Replays.tscn")) return true;
        string f = "res://assets/regular/champions_" + (TouchInput.Phone ? "phone_" : ""); var all = tower ? ClockPictures().ToList() : new List<string> { f + "day.jpg", f + "night.jpg", "res://assets/regular/champions_key.webp" }; if (niche) all.Add(f + "niche.webp");
        Soon(all.ToArray()); return all.All(p => ResourceLoader.LoadThreadedGetStatus(p) != ResourceLoader.ThreadLoadStatus.InProgress);
    }
    /// A height of the painting (1200, phone 720) on this screen.
    protected float Up(float y) => y * H / (TouchInput.Phone ? 720f : 1200f);
    /// The middle of the night side, and half of its free width.
    protected float SilkMid => TouchInput.Phone ? (CrackX(H * 0.5f) + 60 + W - M) / 2 : W - 370 * Math.Max(Sx, Sy);
    protected float SilkHalf => TouchInput.Phone ? (W - M - CrackX(H * 0.5f) - 60) / 2 : 290 * Sx;

    // ---------------------------------------------------------------- silk and gold

    /// Three shades from top to bottom.
    static void Sheen(CanvasItem c, Rect2 r, Color a, Color b, Color d)
    {
        var (x0, x1, y0, y1, y2) = (r.Position.X, r.End.X, r.Position.Y, r.GetCenter().Y, r.End.Y);
        c.DrawPolygon(new Vector2[] { new(x0, y0), new(x1, y0), new(x1, y1), new(x0, y1) }, new[] { a, a, b, b });
        c.DrawPolygon(new Vector2[] { new(x0, y1), new(x1, y1), new(x1, y2), new(x0, y2) }, new[] { b, b, d, d });
    }
    static readonly StyleBoxFlat silkShade = Box(new Color(0.03f, 0.14f, 0.1f, 0.22f), default, 0, 3, 7, new Color(0.03f, 0.14f, 0.1f, 0.24f), new Vector2(1, 5));

    /// The cup and the play sign on the tabs.
    static void CupSign(CanvasItem c, Vector2 o, Color col)
    {
        var bowl = new List<Vector2> { new(-12, -16), new(12, -16) };
        for (int i = 1; i <= 8; i++) { float t = i / 8f; bowl.Add(new Vector2(Mathf.Lerp(12, 2.6f, t * t), Mathf.Lerp(-16, 6, Mathf.Sqrt(t)))); }
        bowl.AddRange(new Vector2[] { new(2.6f, 11), new(9, 11), new(9, 16), new(-9, 16), new(-9, 11), new(-2.6f, 11) });
        for (int i = 8; i >= 1; i--) { float t = i / 8f; bowl.Add(new Vector2(-Mathf.Lerp(12, 2.6f, t * t), Mathf.Lerp(-16, 6, Mathf.Sqrt(t)))); }
        c.DrawColoredPolygon(Moved(bowl.ToArray(), o), col);
        foreach (int m in new[] { -1, 1 }) c.DrawArc(o + new Vector2(m * 11, -8), 8, m < 0 ? Mathf.Pi * 0.55f : -Mathf.Pi * 0.45f, m < 0 ? Mathf.Pi * 1.5f : Mathf.Pi * 0.5f, 14, col, 3, true);
    }
    static void PlaySign(CanvasItem c, Vector2 o, float r, Color col, float ring = 3.4f)
    {
        if (ring > 0) c.DrawArc(o, r, 0, Mathf.Tau, 40, col, ring, true);
        c.DrawColoredPolygon(new[] { o + new Vector2(-r * 0.3f, -r * 0.5f), o + new Vector2(r * 0.55f, 0), o + new Vector2(-r * 0.3f, r * 0.5f) }, col);
    }

    /// ACHIEVEMENTS | REPLAYS on two winner's ribbons, clear wall between them; the open one gold and larger.
    protected void Ribbons(Control host, int on)
    {
        bool ph = TouchInput.Phone; float s = Math.Min(1, Sy), tail = ph ? 28 : 36, x0 = HeadX + (ph ? 26 : 36), end = ph ? CrackX(60) - 74 : HeadX + 1010 * Sx - 36, tight = end - x0 < 560 ? 52 : ph ? 80 : 100;
        if (tight < 60) { x0 -= 8; end += 8; tail = 18; }   // a tablet: shorter tails, still wall between the ribbons
        const float sign = 60; float room = end - x0 - tight; Font f = Award; int n = ph ? 27 : 30;
        float Wide(string q) => f.GetStringSize(Lang.Tr(q), HorizontalAlignment.Left, -1, n).X + sign;
        float All() => RecordTabs.Sum(t => Wide(t.Item1) + 24);
        while (n > 22 && All() > room) n--;
        if (All() > room) { f = BodyBold; n = 27; while (n > 15 && All() > room) n--; }
        float air = Math.Min(130, (room - RecordTabs.Sum(t => Wide(t.Item1))) / 2), x = x0;
        for (int i = 0; i < 2; i++)
        {
            int k = i; bool a = i == on; float w = Wide(RecordTabs[i].Item1) + air, y = ph ? (a ? 12 : 14) : (a ? 18 : 20) * s, h = ph ? (a ? 90 : 84) : (a ? 84 : 70) * s; bool hov = false;
            var c = new Control { Position = new Vector2(x, y), Size = new Vector2(w, h) }; host.AddChild(c);
            c.Draw += () =>
            {
                var (g0, g1, g2) = a ? (Gold0, Gold1, Gold2) : hov ? (Colors.White, Silk0, Silk1) : (Silk0, Silk1, Silk2); var edge = a ? GoldEdge : SilkEdge; float d = ph ? 13 : 16;
                foreach (int m in new[] { -1, 1 })
                {
                    float X = m < 0 ? 0 : w; var end = new Vector2[] { new(X - m * tail, d), new(X + m * tail, d), new(X + m * tail * 0.44f, d + h / 2), new(X + m * tail, d + h), new(X - m * tail, d + h) }; var fold = new Vector2[] { new(X, h), new(X - m * tail, h), new(X - m * tail, h + d) };
                    c.DrawColoredPolygon(end, a ? new Color(0.71f, 0.478f, 0.118f) : new Color(0.765f, 0.706f, 0.55f)); Outline(c, end, edge, 1.6f);
                    c.DrawColoredPolygon(fold, a ? new Color(0.478f, 0.298f, 0.063f) : new Color(0.56f, 0.5f, 0.345f)); Outline(c, fold, edge, 1.2f);
                }
                var r = new Rect2(0, 0, w, h); c.DrawStyleBox(silkShade, r); Sheen(c, r, g0, g1, g2); c.DrawRect(r, edge, false, 1.8f);
                var thread = a ? new Color(1, 0.957f, 0.8f) : SilkThread; foreach (float q in new[] { 8f, h - 8 }) c.DrawLine(new Vector2(0, q), new Vector2(w, q), thread, 2.2f);
                var ink = a ? new Color(0.11f, 0.08f, 0.024f) : new Color(0.29f, 0.25f, 0.15f); var o = new Vector2(air / 2 + 18, h / 2);
                if (k == 0) CupSign(c, o, ink); else PlaySign(c, o, 17, ink);
            };
            Exact(c, RecordTabs[i].Item1, f, n, a ? new Color(0.11f, 0.08f, 0.024f) : new Color(0.29f, 0.25f, 0.15f), new Rect2(air / 2 + sign - 4, 0, w - air / 2 - sign + 4, h), HorizontalAlignment.Left);
            Click(c, () => { if (k == on) return; UiSound(false); Transition.Go(this, RecordTabs[k].Item2); }, o => { if (a) return; hov = o; c.QueueRedraw(); });
            x += w + tight;
        }
    }

    /// A round ivory seal with a gold ring and an arrow: the back button, and the page arrows.
    Control Seal(Control host, Vector2 mid, float d, int dir, Action act)
    {
        var c = new Control { Position = mid - new Vector2(d, d) / 2, Size = new Vector2(d, d) }; bool hov = false;
        host.AddChild(c);
        c.Draw += () =>
        {
            var o = c.Size / 2; float r = d / 2;
            c.DrawStyleBox(Box(hov ? Colors.White : Silk1.Lerp(Silk0, 0.5f), SilkEdge, 1.8f, (int)r, 7, new Color(0.03f, 0.14f, 0.1f, 0.4f), new Vector2(0, 4)), new Rect2(Vector2.Zero, c.Size));
            c.DrawArc(o, r * 0.8f, 0, Mathf.Tau, 48, hov ? Gold1 : SilkThread, Math.Max(1.8f, d * 0.034f), true);
            Chevron(c, o + new Vector2(dir * (hov ? d * 0.04f : 0), 0), dir, d * 0.19f, new Color(0.114f, 0.353f, 0.26f), Math.Max(4, d * 0.085f));
        };
        Click(c, () => { UiSound(true); act(); }, on => { if (on) UiSound(false); hov = on; c.QueueRedraw(); });
        return c;
    }
    void BackSeal(Control host)
    {
        bool ph = TouchInput.Phone; float d = ph ? CH : 70; var c = Seal(host, ph ? BackAt + new Vector2(d, d) / 2 : new Vector2(BackAt.X + BackD / 2, 61 * Math.Min(1, Sy) + 4), d, -1, OnBack); c.Name = "Back";
        if (host == this) Callable.From(() => { if (IsInstanceValid(c) && c.GetParent() == this) MoveChild(c, -1); }).CallDeferred();
    }

    /// The quiet button of this place, for Solid()'s black one.
    Control SilkKey(Control host, Rect2 r, string s, Action act)
    {
        var c = new Control { Position = r.Position, Size = r.Size }; host.AddChild(c);
        var face = Slab(c, "champions_key", new Rect2(Vector2.Zero, r.Size), 12, 26, 1);
        Fit(c, s, Title, Math.Max(23, (int)(r.Size.Y * 0.3f)), 23, SilkInk, new Rect2(14, 0, r.Size.X - 28, r.Size.Y));
        Click(c, () => { UiSound(true); act(); }, on => { if (on) UiSound(false); face.SelfModulate = on ? new Color(1.12f, 1.1f, 1.04f) : Colors.White; });
        return c;
    }

    // ---------------------------------------------------------------- the list

    /// The ribbon under the picked row; it is moved, the rows stay.
    protected Control RowRibbon(Control host, Vector2 size)
    {
        var c = new Control { Size = size, Visible = false, MouseFilter = MouseFilterEnum.Ignore }; host.AddChild(c);
        c.Draw += () =>
        {
            float w = c.Size.X, h = c.Size.Y; var p = new Vector2[] { new(0, 0), new(w, 0), new(w - 16, h / 2), new(w, h), new(0, h), new(16, h / 2) };
            c.DrawStyleBox(silkShade, new Rect2(6, 6, w - 12, h - 6));
            var a = new Color(1, 0.98f, 0.918f); var b = new Color(0.992f, 0.922f, 0.72f); var m = a.Lerp(b, 0.5f);
            c.DrawPolygon(new[] { p[0], p[1], p[2], p[5] }, new[] { a, a, m, m }); c.DrawPolygon(new[] { p[5], p[2], p[3], p[4] }, new[] { m, m, b, b });
            Outline(c, p, new Color(0.66f, 0.44f, 0.118f), 2); foreach (float y in new[] { 7f, h - 7 }) c.DrawLine(new Vector2(9, y), new Vector2(w - 9, y), new Color(0.88f, 0.647f, 0.24f), 3);
        };
        return c;
    }

    /// The largest size from `size` down to `min` at which all of these fit `w`: one size for a whole list, never one per row.
    protected static int OneSize(IEnumerable<string> texts, Font f, float w, int size, int min)
    {
        var all = texts.Select(t => Lang.Tr(t)).ToList();
        while (size > min && all.Any(t => f.GetStringSize(t, HorizontalAlignment.Left, -1, size).X > w)) size--;
        return size;
    }

    /// A phone's list: the rows in view now, the others a few a frame once the screen stands (all at once they were most of what opening
    /// and claiming took), their pictures from the workers like those of the first: read here they were 0.3 s a frame (Galaxy A54, 2026-12-27).
    protected async void RowsSoon(Control content, int n, float rowH, object list, Action<int> add)
    {
        int first = Math.Clamp((int)(kept.GetValueOrDefault(list) / rowH), 0, Math.Max(0, n - 6)), last = Math.Min(n, first + 6);
        for (int i = first; i < last; i++) add(i);
        var rest = Enumerable.Range(0, n).Where(i => i < first || i >= last).OrderBy(i => Math.Abs(i - first)).ToList();
        for (int k = 0; k < rest.Count; k++)
        {
            if (k % 3 == 0) do { await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame); if (!IsInstanceValid(content) || !content.IsInsideTree()) return; } while (Transition.Busy);
            int row = rest[k]; Late.While(() => add(row));
        }
    }

    /// How small a line may get before it slides: only a tablet, half as wide as a phone, takes a quarter off.
    protected int Least(int size) => TouchInput.Phone && W < 1400 ? size * 3 / 4 : size;

    /// One line of text; longer than its box it slides to its end and back (names you type, long translations), its size stays. `run` false: it waits at its start.
    protected Action<bool> Slides(Control host, string s, Font f, int size, Color c, Rect2 r, HorizontalAlignment a = HorizontalAlignment.Left, bool run = true, Color? edge = null)
    {
        float wide = f.GetStringSize(Lang.Tr(s), HorizontalAlignment.Left, -1, size).X; bool over = wide > r.Size.X;
        if (!over) { var l0 = Exact(host, s, f, size, c, r, a); if (edge is { } e0) Edged(l0, e0, 8); return _ => { }; }
        var sc = new ScrollContainer { Position = r.Position, Size = r.Size, HorizontalScrollMode = ScrollContainer.ScrollMode.ShowNever, VerticalScrollMode = ScrollContainer.ScrollMode.Disabled, MouseFilter = MouseFilterEnum.Ignore };
        sc.AddThemeStyleboxOverride("panel", new StyleBoxEmpty()); host.AddChild(sc);
        var box = new Control { CustomMinimumSize = new Vector2(wide + 12, r.Size.Y), MouseFilter = MouseFilterEnum.Ignore }; sc.AddChild(box);
        var l = Exact(box, s, f, size, c, new Rect2(4, 0, wide + 8, r.Size.Y), HorizontalAlignment.Left); if (edge is { } e) Edged(l, e, 8);
        int far = (int)(wide + 12 - r.Size.X); bool ar = Lang.Tr(s).Any(ch => ch >= 0x600 && ch < 0x780); int from = ar ? far : 0, to = ar ? 0 : far; Tween? t = null;   // Arabic letters start at the right end
        void Run(bool go)
        {
            t?.Kill(); t = null; if (!IsInstanceValid(sc)) return;
            if (!go) { sc.ScrollHorizontal = from; return; }
            double s_ = Math.Max(0.6, far / 60.0); t = sc.CreateTween().SetLoops();
            foreach (var (x, y) in new[] { (from, to), (to, from) }) { t.TweenInterval(1.4); t.TweenProperty(sc, "scroll_horizontal", y, s_).From(x); }
        }
        if (ar) sc.SetDeferred("scroll_horizontal", from);
        if (run) Callable.From(() => { if (IsInstanceValid(sc)) Run(true); }).CallDeferred();
        return Run;
    }

    /// The gold bar: how far you are.
    protected static void GoldBarAt(Control host, Rect2 r, float f, bool night, Color? slot = null)
    {
        var c = new Control { Position = r.Position, Size = r.Size, MouseFilter = MouseFilterEnum.Ignore }; host.AddChild(c); int k = (int)(r.Size.Y / 2);
        c.Draw += () =>
        {
            c.DrawStyleBox(Box(slot ?? (night ? new Color(0.04f, 0.18f, 0.14f) : new Color(0.706f, 0.8f, 0.706f)), night ? SilkThread : new Color(0.36f, 0.48f, 0.39f), night ? 2 : 1, k), new Rect2(Vector2.Zero, c.Size));
            if (f > 0) c.DrawStyleBox(Box(Gold1, new Color(0.54f, 0.353f, 0.08f), 1, k - 1), new Rect2(1.5f, 1.5f, Math.Max(r.Size.Y, (c.Size.X - 3) * Math.Min(1, f)), c.Size.Y - 3));
        };
    }
    protected static void Tick(CanvasItem c, Vector2 at, Color col, float k = 1) => c.DrawPolyline(new[] { at, at + new Vector2(7, 8) * k, at + new Vector2(21, -9) * k }, col, 5 * k, true);
    /// ✓ YOURS, centred.
    protected Control Yours(Control host, Rect2 r, int size, bool night)
    {
        Font f = Award; float room = r.Size.X - size * 1.6f; int n = size; while (n > 14 && f.GetStringSize(Lang.Tr("YOURS"), HorizontalAlignment.Left, -1, n).X > room) n--;
        float w = f.GetStringSize(Lang.Tr("YOURS"), HorizontalAlignment.Left, -1, n).X, k = size / 23f, x = (r.Size.X - w - 32 * k) / 2; var col = night ? NightGold : new Color(0.1f, 0.416f, 0.282f);
        var c = new Control { Position = r.Position, Size = r.Size, MouseFilter = MouseFilterEnum.Ignore }; host.AddChild(c);
        c.Draw += () => { if (night) Tick(c, new Vector2(x, r.Size.Y / 2), NightEdge, k * 1.02f); Tick(c, new Vector2(x, r.Size.Y / 2), col, k); };
        var l = Exact(c, "YOURS", f, n, col, new Rect2(x + 32 * k, 0, w + 6, r.Size.Y), HorizontalAlignment.Left); if (night) Edged(l, NightEdge, 8);
        return c;
    }

    /// An achievement as a medal: a folded ribbon, a ring, its card's picture struck in the middle; grey until it is done.
    protected void Decoration(Control host, Vector2 mid, Achievements.Def a, bool done)
    {
        var c = new Control { Position = mid, MouseFilter = MouseFilterEnum.Ignore }; host.AddChild(c); const float d = 64;
        var (cloth, stripe, edge) = done ? (new Color(0.12f, 0.54f, 0.37f), new Color(0.957f, 0.9f, 0.72f), new Color(0.047f, 0.29f, 0.196f)) : (new Color(0.663f, 0.7f, 0.65f), new Color(0.84f, 0.86f, 0.816f), new Color(0.49f, 0.53f, 0.48f));
        c.Draw += () =>
        {
            foreach (int m in new[] { 1, -1 })
            {
                Vector2[] P_(params (float X, float Y)[] q) => q.Select(v => new Vector2(-m * v.X, v.Y - 39)).ToArray();
                var strip = P_((25, 0), (3, 0), (-13, 28), (7, 28)); c.DrawColoredPolygon(strip, cloth); c.DrawColoredPolygon(P_((17, 0), (11, 0), (-6, 28), (0, 28)), stripe); Outline(c, strip, edge, 1.4f);
            }
            var o = new Vector2(0, 12); c.DrawCircle(o + new Vector2(2, 5), d / 2, new Color(0.03f, 0.14f, 0.1f, 0.25f), antialiased: true); c.DrawCircle(o, d / 2, done ? new Color(0.88f, 0.647f, 0.24f) : new Color(0.6f, 0.58f, 0.533f), antialiased: true);
        };
        var art = Db.ByName.TryGetValue(a.Card, out var l) ? l[0] : Db.Named("Kuriboh");
        Pic(c, CardArt.Picture(art, true), new Vector2(-d / 2 + 4, 16 - d / 2), new Vector2(d - 8, d - 8)).Material = done ? Kit.RoundedMat(1, 0.5f) : Dulled(1, 0.5f);
        var rim = new Control { MouseFilter = MouseFilterEnum.Ignore }; rim.Draw += () => rim.DrawArc(new Vector2(0, 12), d / 2 - 6, 0, Mathf.Tau, 40, done ? new Color(1, 0.95f, 0.77f) : new Color(0.816f, 0.8f, 0.753f), 1.6f, true); c.AddChild(rim);
    }

    /// A prize, `h` high: PrizeArt in full colour, solid and dull while it isn't earned (`lit` false).
    protected void Trophy(Control host, Vector2 mid, float h, Achievements.Def a, bool lit, bool shadow)
    {
        int had = host.GetChildCount(); PrizeArt(host, mid, h, a, true, shadow);
        if (lit) return;
        switch (a.Kind)
        {
            case Achievements.Prize.Frame: var f = host.GetChild(host.GetChildCount() - 1); ((CanvasItem)f.GetChild(1)).Material = Dulled(1, 0.5f); ((CanvasItem)f.GetChild(2)).Material = Dulled(); break;
            case Achievements.Prize.Dp: for (int i = had; i < host.GetChildCount(); i++) ((CanvasItem)host.GetChild(i)).Modulate = new Color(0.62f, 0.64f, 0.62f); break;
            default: ((CanvasItem)host.GetChild(host.GetChildCount() - 1)).Material = Dulled(a.Kind == Achievements.Prize.Mat ? 1.6f : 0.686f, a.Kind == Achievements.Prize.Mat ? 0.06f : 0); break;
        }
    }

    /// The square picture of who you played: the rival, or a LAN opponent's card back (their picture isn't in a replay).
    static Texture2D Foe(Replay r) => FoeOf(r) is { } rv ? RivalPanels.FaceTex(rv) : UI.Cosmetics.Back(r.Back2, 256);
    protected static RivalPanels.Rival? FoeOf(Replay r) => Session.Roster.FirstOrDefault(x => x.File == r.Rival);
    static readonly Color[] FoeGround = { new(0.42f, 0.6f, 0.9f), new(0.7f, 0.5f, 0.82f), new(0.92f, 0.52f, 0.42f), new(0.86f, 0.48f, 0.52f), new(0.93f, 0.66f, 0.34f), new(0.86f, 0.52f, 0.72f), new(0.44f, 0.7f, 0.66f) };
    protected void Portrait(Control host, Rect2 r, Replay rp, float rim = 6)
    {
        var c = new Control { Position = r.Position, Size = r.Size, ClipContents = false, MouseFilter = MouseFilterEnum.Ignore }; host.AddChild(c); int at = Math.Max(0, Array.FindIndex(Session.Roster, x => x.File == rp.Rival));
        c.Draw += () => { c.DrawStyleBox(silkShade, new Rect2(Vector2.Zero, r.Size)); c.DrawRect(new Rect2(-rim, -rim, r.Size.X + 2 * rim, r.Size.Y + 2 * rim), new Color(0.416f, 0.27f, 0.03f)); c.DrawRect(new Rect2(1.5f - rim, 1.5f - rim, r.Size.X + 2 * rim - 3, r.Size.Y + 2 * rim - 3), new Color(0.91f, 0.714f, 0.3f)); c.DrawRect(new Rect2(-1.5f, -1.5f, r.Size.X + 3, r.Size.Y + 3), new Color(0.416f, 0.27f, 0.03f)); c.DrawRect(new Rect2(Vector2.Zero, r.Size), FoeGround[at % FoeGround.Length]); };
        Pic(c, Foe(rp), Vector2.Zero, r.Size).StretchMode = TextureRect.StretchModeEnum.KeepAspectCovered;
    }

    /// WON on gold, LOST and TIE on grey: a short ribbon ending at `right`.
    protected void Outcome(Control host, float right, float cy, float w, string word, bool won, int size)
    {
        const float h = 42; var c = new Control { Position = new Vector2(right - w, cy - h / 2), Size = new Vector2(w, h), MouseFilter = MouseFilterEnum.Ignore }; host.AddChild(c);
        c.Draw += () =>
        {
            var p = new Vector2[] { new(0, 0), new(w, 0), new(w, h), new(0, h), new(13, h / 2) }; c.DrawStyleBox(silkShade, new Rect2(8, 3, w - 8, h - 3));
            var (a, b) = won ? (new Color(0.98f, 0.85f, 0.53f), Gold2.Lightened(0.08f)) : (Grey0, Grey1); c.DrawPolygon(p, new[] { a, a, b, b, a.Lerp(b, 0.5f) }); Outline(c, p, won ? new Color(0.416f, 0.27f, 0.03f) : new Color(0.49f, 0.53f, 0.48f), 1.6f);
        };
        Exact(c, word, Award, size, won ? new Color(0.11f, 0.08f, 0.024f) : new Color(0.235f, 0.29f, 0.25f), new Rect2(17, 0, w - 22, h));
    }

    // ---------------------------------------------------------------- what stands in the night

    const string CutCode = @"shader_type canvas_item;" + CrackFn + @"
void fragment() { COLOR.a *= smoothstep(0.002, 0.016, crack_d(SCREEN_UV, TIME)); }";
    static Shader? cutShader;
    /// The lit niche with its shelf and cups, cut off where the day begins. Returns where a prize stands and how large things are there.
    protected (Vector2 Mid, float K) Niche(Control host)
    {
        bool ph = TouchInput.Phone; float shelf = ph ? 400 : 640, k = ph ? Math.Min(1, SilkHalf / 250) : Sy, y = Up(shelf) - shelf * k, w = 1000 * k; var t = Stone(ph ? "champions_phone_niche" : "champions_niche");
        Pic(host, t, new Vector2(SilkMid - w / 2, y), new Vector2(w, w * t.GetHeight() / t.GetWidth())).Material = new ShaderMaterial { Shader = S(ref cutShader, CutCode) }.P("aspect", W / H).P("top", Top).P("bottom", Bottom);
        return (new Vector2(SilkMid, y), k);
    }

    const string BeamCode = @"shader_type canvas_item; uniform float aspect = 1.2; uniform float dull = 0.0;
void fragment() {
  vec2 p = (UV - vec2(0.5, 0.52)) * vec2(aspect, 1.0); float r = length(p), a = atan(p.y, p.x) * 2.8648; vec3 c = mix(vec3(0.3, 0.54, 0.97), vec3(0.094, 0.165, 0.486), smoothstep(0.1, 0.95, r));
  float e = fwidth(a) * 0.7, s = abs(fract(a) - 0.5); c = mix(c, vec3(0.56, 0.815, 1.0), 0.24 * smoothstep(0.25 - e, 0.25 + e, s) * smoothstep(0.0, 0.05, r));
  COLOR = vec4(mix(c, vec3(0.7, 0.735, 0.79) + 0.04 * step(0.25, s), dull), 1.0);
}";
    const string DuskCode = @"shader_type canvas_item; void fragment() { COLOR = vec4(0.047, 0.086, 0.314, 0.72 * UV.y); }";
    static Shader? beamShader, duskShader;
    protected enum Reel { Plays, Old, Empty }
    /// The rolled-down screen: who you played, and under it the duel as a line with one mark for every turn. Old: faded, no line. Returns its foot.
    protected float RolledScreen(Control host, Replay? r, Reel reel)
    {
        bool ph = TouchInput.Phone; float w = ph ? Math.Min(420, 2 * SilkHalf - 60) : 520 * Math.Min(Sx, Sy), h = ph ? 262 : 420 * Sy, k = w / 520, line = ph ? 46 : 58 * k, x = SilkMid - w / 2, y = Up(ph ? 54 : 104); var at = new Rect2(x, y, w, h + line);
        var c = new Control { Position = at.Position, Size = at.Size, MouseFilter = MouseFilterEnum.Ignore }; host.AddChild(c); float m = 16 * k, foot = h + line; int turns = Math.Max(1, r?.Turns ?? 1);
        StyleBoxFlat Rod(float d) => Box(Gold1, new Color(0.29f, 0.18f, 0.03f), 2, (int)(d / 2), 4, new Color(0, 0.05f, 0.03f, 0.4f), new Vector2(0, 3));
        c.Draw += () =>
        {
            c.DrawStyleBox(Box(new Color(0.93f, 0.95f, 0.96f), new Color(0.55f, 0.6f, 0.627f), 1.6f, 0, 14, new Color(0, 0.05f, 0.03f, 0.5f), new Vector2(4, 9)), new Rect2(0, -8, w, foot + 8));
            float d = 30 * k, ry = -19 * k - 4; c.DrawStyleBox(Rod(d), new Rect2(-20, ry - d / 2, w + 40, d)); c.DrawLine(new Vector2(-12, ry - d * 0.2f), new Vector2(w + 12, ry - d * 0.2f), Gold0 with { A = 0.8f }, 3 * k);
            foreach (float X in new[] { -22f, w + 22 }) c.DrawStyleBox(Rod(38 * k), new Rect2(X - 19 * k, ry - 19 * k, 38 * k, 38 * k));
            c.DrawStyleBox(Rod(15 * k), new Rect2(-8, foot - 6, w + 16, 15 * k));
            if (!ph) { var o = new Vector2(w / 2, foot - 6 + 15 * k); c.DrawLine(o, o + new Vector2(0, 28), new Color(0.91f, 0.784f, 0.47f), 3, true); var g = new[] { o + new Vector2(-8, 27), o + new Vector2(8, 27), o + new Vector2(11, 50), o + new Vector2(-11, 50) }; c.DrawColoredPolygon(g, Gold1); Outline(c, g, new Color(0.29f, 0.18f, 0.03f), 1.3f); }
            float ty = h + line / 2 - 7, x0 = reel == Reel.Plays ? 66 * k : 34 * k, x1 = w - 34 * k; c.DrawStyleBox(Box(reel == Reel.Plays ? new Color(0.72f, 0.776f, 0.753f) : new Color(0.827f, 0.863f, 0.855f), default, 0, 4), new Rect2(x0, ty - 3.5f, x1 - x0, 7));
            if (reel != Reel.Plays) return;
            var dark = new Color(0.09f, 0.208f, 0.165f); c.DrawColoredPolygon(new Vector2[] { new(24 * k, ty - 13 * k), new(46 * k, ty), new(24 * k, ty + 13 * k) }, dark);
            float dot = Math.Min(5.5f * k + 0.8f, (x1 - x0) / turns * 0.34f); for (int i = turns - 1; i > 0; i--) c.DrawCircle(new Vector2(Mathf.Lerp(x0, x1, i / (float)(turns - 1)), ty), dot, new Color(0.498f, 0.58f, 0.537f), antialiased: true);
            c.DrawCircle(new Vector2(x0, ty), 13 * k, new Color(0.416f, 0.27f, 0.03f), antialiased: true); c.DrawCircle(new Vector2(x0, ty), 10.5f * k, Gold1, antialiased: true);
        };
        var pic = new Control { Position = new Vector2(m, m * 0.6f), Size = new Vector2(w - 2 * m, h - m), ClipContents = true, MouseFilter = MouseFilterEnum.Ignore }; c.AddChild(pic); var ps = pic.Size;
        if (reel == Reel.Empty)
        {
            pic.Draw += () => { pic.DrawRect(new Rect2(Vector2.Zero, ps), new Color(0.85f, 0.89f, 0.886f)); PlaySign(pic, ps / 2, 66 * k, new Color(0.68f, 0.74f, 0.725f), 9 * k); };
            return Up(ph ? 54 : 104) + foot;
        }
        bool old = reel == Reel.Old; pic.AddChild(new ColorRect { Size = ps, Material = new ShaderMaterial { Shader = S(ref beamShader, BeamCode) }.P("aspect", ps.X / ps.Y).P("dull", old ? 1f : 0f), MouseFilter = MouseFilterEnum.Ignore });
        TextureRect who;
        if (FoeOf(r!) is { } rv)
        {
            // head and shoulders, every face as large and in the middle; hats and hair whole, unless the face would hang too low
            var t = RivalPanels.Portrait(rv); var f = RivalPanels.Face(rv); float z = ps.Y * (RivalPanels.HasPortrait(rv) ? 0.45f : 1) / (f.Z * t.GetWidth()); z = Math.Max(z, 0.001f); var size = new Vector2(t.GetWidth(), t.GetHeight()) * z;
            float top = Math.Min(ps.Y * 0.04f, ps.Y * 0.8f - (f.Y + f.W) * size.Y), low = ps.Y - size.Y; who = Pic(pic, t, new Vector2(ps.X / 2 - (f.X + f.Z / 2) * size.X, Math.Max(top, low)), size);
        }
        else { float bh = ps.Y * 0.86f, bw = bh / 1.458f; who = Pic(pic, UI.Cosmetics.Back(r!.Back2), new Vector2((ps.X - bw) / 2, ps.Y * 0.07f), new Vector2(bw, bh)); }
        if (old) { who.Material = Dulled(); who.Modulate = new Color(1, 1, 1, 0.55f); } else pic.AddChild(new ColorRect { Position = new Vector2(0, ps.Y - 90 * k), Size = new Vector2(ps.X, 90 * k), Material = new ShaderMaterial { Shader = S(ref duskShader, DuskCode) }, MouseFilter = MouseFilterEnum.Ignore });
        return Up(ph ? 54 : 104) + foot;
    }

    // ---------------------------------------------------------------- questions

    /// What stands on the sheet is written in.
    Color SheetInk => clockwork ? Enamel : SilkInk;
    /// The award sheet: cream paper with a gold edge over the dimmed hall; in the clock tower its enamel board. The phone's name box lies at the top, over the keyboard. Back, ESC or a press beside it (`beside`) closes it.
    protected Control AwardSheet(Vector2 size, float? top = null, bool beside = true)
    {
        CloseSheet?.Invoke(); CloseToast();
        var root = new Control { Name = "Sheet", Size = new Vector2(W, H), ZIndex = 15 }; root.SetMeta("dark", true); AddChild(root); toast = root;
        void Close() { if (IsInstanceValid(root)) root.Name = "Closed"; if (toast == root) CloseToast(); else if (IsInstanceValid(root)) root.QueueFree(); CloseSheet = null; }
        CloseSheet = Close;
        var dim = new ColorRect { Size = root.Size, Color = clockwork ? new Color(0.016f, 0.1f, 0.14f, 0.72f) : new Color(0.016f, 0.094f, 0.06f, 0.66f), MouseFilter = MouseFilterEnum.Stop }; root.AddChild(dim); Click(dim, () => { if (beside) Close(); }); dim.MouseFilter = MouseFilterEnum.Stop; dim.MouseDefaultCursorShape = CursorShape.Arrow;
        var p = new Control { Position = new Vector2((W - size.X) / 2, top ?? (H - size.Y) / 2), Size = size, MouseFilter = MouseFilterEnum.Stop }; root.AddChild(p); Slab(p, clockwork ? "clock_board" : "champions_paper", new Rect2(Vector2.Zero, size), 24, clockwork ? 84 : 60, 1);
        return p;
    }

    /// Ask() on the award sheet; `who`: whose picture hangs beside the question.
    protected void AskOnPaper(string text, Replay? who, params (string Label, Action Do)[] choices)
    {
        bool ph = TouchInput.Phone; const float a = 196; float left = who == null ? 50 : 56 + a + 34, w = Math.Min(W - 2 * M, 900), tw = w - left - 50, bh = ph ? CH : 66, need = Body.GetMultilineStringSize(Lang.Tr(text), HorizontalAlignment.Center, tw, 32).Y + 8, h = Math.Max(340, 60 + need + 30 + bh + 46);
        var p = AwardSheet(new Vector2(w, h));
        if (who != null) Portrait(p, new Rect2(56, (h - a) / 2, a, a), who, 11);
        float free = h - 46 - bh - 24 - 44; var l = Kit.Put(p, text, Body, 32, SheetInk, new Vector2(left, 44 + (free - need) / 2), new Vector2(tw, need), HorizontalAlignment.Center, wrap: true); l.VerticalAlignment = VerticalAlignment.Center; toastText = l;
        float gap = 22, bw = Math.Min(240, (tw - gap * (choices.Length - 1)) / Math.Max(1, choices.Length)), x = left + (tw - choices.Length * bw - gap * (choices.Length - 1)) / 2;
        for (int i = 0; i < choices.Length; i++) { var (label, act) = choices[i]; Solid(p, new Rect2(x, h - 46 - bh, bw, bh), label, () => { CloseSheet = null; act(); }, i == 0, 0.32f); x += bw + gap; }
        var mine = toast; if (choices.Length == 0) GetTree().CreateTimer(1.6).Timeout += () => { if (IsInstanceValid(this) && !toastKeep && toast == mine) CloseSheet?.Invoke(); };
    }

    /// NamePrompt() on the award sheet.
    void NameOnPaper(string title, string start, Action<string> done, int max)
    {
        bool ph = TouchInput.Phone; float w = ph ? W - 60 : 980, h = ph ? 240 : 380; var p = AwardSheet(new Vector2(w, h), ph ? 14 : null); const float bw = 220;
        Exact(p, title, Title, ph ? 28 : 32, SheetInk, new Rect2(60, ph ? 36 : 54, w - 120, 46));
        var at = ph ? new Rect2(40 + bw + 24, 98, w - 2 * (40 + bw + 24), CH + 6) : new Rect2(80, 126, w - 160, 84); var close = CloseSheet!;
        StyleBoxFlat White(Color c) { var b = Box(Colors.White, c, 3, 4); b.ContentMarginLeft = b.ContentMarginRight = 16; return b; }
        var e = new LineEdit { Text = start, Position = at.Position, Size = at.Size, MaxLength = max, SelectAllOnFocus = true, Alignment = HorizontalAlignment.Center, VirtualKeyboardEnabled = true };
        e.AddThemeStyleboxOverride("normal", White(new Color(0.66f, 0.44f, 0.118f))); e.AddThemeStyleboxOverride("focus", new StyleBoxEmpty());
        e.AddThemeFontOverride("font", Award); e.AddThemeFontSizeOverride("font_size", 34); foreach (var part in new[] { "font_color", "caret_color", "font_selected_color" }) e.AddThemeColorOverride(part, SheetInk); e.AddThemeColorOverride("selection_color", clockwork ? new Color(0.66f, 0.863f, 0.91f) : new Color(0.75f, 0.89f, 0.8f)); e.AddThemeConstantOverride("caret_width", 3);
        p.AddChild(e); e.Position = at.Position; e.Size = at.Size;
        void Ok() { var t = e.Text.Trim(); close(); if (t.Length > 0) done(t); }
        e.TextSubmitted += _ => Ok(); e.GuiInput += ev => { if (ev.IsActionPressed("ui_cancel")) { close(); e.AcceptEvent(); } };
        if (ph) { Solid(p, new Rect2(40, 101, bw, CH), "CANCEL", close, false, 0.3f); Solid(p, new Rect2(w - 40 - bw, 101, bw, CH), "OK", Ok, true, 0.33f); }
        else { Solid(p, new Rect2(w / 2 - 265, 262, 250, 68), "OK", Ok, true); Solid(p, new Rect2(w / 2 + 15, 262, 250, 68), "CANCEL", close, false); }
        e.GrabFocus();
    }

    /// A word that rises over the night side and goes (a claimed prize).
    protected void Rises(string s)
    {
        var l = NightText(this, s, Title, TouchInput.Phone ? 34 : 40, NightGold, new Rect2(SilkMid - SilkHalf, H * 0.27f, 2 * SilkHalf, 60)); l.ZIndex = 41;
        var tw = l.CreateTween(); tw.TweenProperty(l, "position:y", l.Position.Y - 36, 1.2).SetTrans(Tween.TransitionType.Quad).SetEase(Tween.EaseType.Out); tw.Parallel().TweenProperty(l, "modulate:a", 0f, 0.5).SetDelay(0.7); tw.TweenCallback(Callable.From(l.QueueFree));
    }
}
