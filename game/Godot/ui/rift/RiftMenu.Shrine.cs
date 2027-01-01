using Godot;
using PoC.Engine;

namespace PoC.Game.UI;

/// The hall of the stone tablets, the look of YOUR DECKS and the DECK BUILDER (user's pick 2026-12-26): a sandstone wall under a painted
/// band, sunlit by day, by night with a warm light behind the tablet. What you look at stands in a stone tablet; search and filters are
/// plates of the same stone, the picked choice on them is gold. Paintings: tools/regular_map/shrine.py.
public abstract partial class RiftMenu
{
    // the paintings are 1920 x 1200 (phone 1600 x 720): as high as the screen; a narrower one shows the day's left and the night's right end, a wider one stretches the wall
    const string ShrineCode = @"shader_type canvas_item;
uniform sampler2D day : filter_linear, repeat_disable; uniform sampler2D night : filter_linear, repeat_disable;   // the left 3/4, the right 60 %
uniform vec4 day_part; uniform vec4 night_part;   // (unused here: PlaceLand sets them)
uniform float fit = 1.0;        // how much of the painting's width the screen shows
uniform vec4 glow = vec4(0.0);  // the light behind the night's tablet: middle and reach, in screen parts
uniform float edge = 1.0;       // the darker ends of the wall
uniform float from = 0.4;       // where the night's picture begins in the painting
uniform float burst = 0.0;
" + CrackFn + @"
void fragment() {
  vec2 uv = SCREEN_UV; float d = crack_d(uv, TIME); vec3 c;
  float x = uv.x * fit, y = 1.0 - fit + uv.x * fit;
  if (d < 0.0) {
    c = texture(day, vec2(clamp(x / 0.75, 0.001, 0.999), uv.y)).rgb;
    c = mix(c, vec3(0.416, 0.267, 0.094), 0.3 * edge * smoothstep(0.07, 0.0, uv.x));
    c *= mix(1.0, 0.88, smoothstep(-0.06, 0.0, d));
  } else {
    c = texture(night, vec2(clamp((y - from) / (1.0 - from), 0.001, 0.999), uv.y)).rgb;
    if (glow.z > 0.0) { vec2 g = (uv - glow.xy) / glow.zw; c += (vec3(1.0) - c) * vec3(0.78, 0.47, 0.16) * 0.55 * exp(-dot(g, g)); }
    c = mix(c, vec3(0.016, 0.02, 0.11), 0.5 * edge * smoothstep(0.92, 1.0, uv.x));
    c += vec3(0.55, 0.5, 0.75) * exp(-d * 16.0) * 0.26;
  }
  c += exp(-abs(d) * max(230.0 - 170.0 * burst, 40.0)) * (1.4 + burst * 2.0);
  COLOR = vec4(min(c, vec3(1.0)), 1.0);
}";
    static Shader? shrineShader;

    protected static readonly Color StoneInk = new(0.25f, 0.17f, 0.07f), StoneGold = new(0.48f, 0.29f, 0.024f), Night1 = new(0.95f, 0.96f, 0.99f), Night2 = new(0.79f, 0.81f, 0.92f),
        NightGold = new(1, 0.84f, 0.48f), NightEdge = new(0.027f, 0.04f, 0.11f), NightRed = new(1, 0.61f, 0.54f);

    /// Rift() with the hall instead of its own ground. `tablet`: the one standing in the night, for the light behind it.
    protected void Shrine(Rect2 tablet = default) => Scenery("shrine", tablet);
    void Scenery(string place, Rect2 tablet = default)
    {
        HideGround();
        bool ph = TouchInput.Phone; string file = ph ? place + "_phone" : place;
        bg = new ShaderMaterial { Shader = S(ref shrineShader, ShrineCode) }.P("aspect", W / H).P("top", Top).P("bottom", Bottom).P("fit", Math.Min(1, W / H / (ph ? 1600f / 720 : 1.6f))).P("edge", theatre || champions || clockwork ? 0f : 1f).P("from", clockwork ? 0.25f : 0.4f);
        if (tablet.Size.X > 0) bg.P("glow", new Vector4(tablet.GetCenter().X / W, (tablet.Position.Y + tablet.Size.Y * 0.72f) / H, tablet.Size.X * 0.7f / W, tablet.Size.Y * 0.5f / H));
        var land = new PlaceLand { Name = place.Capitalize(), Size = new Vector2(W, H), Part = _ => default };
        land.Lay(bg, file, file);
        AddChild(land);
    }

    // the stone pictures of this screen, let go with it
    readonly Dictionary<string, Texture2D> stones = new();
    Texture2D Stone(string file)
    {
        if (stones.Count == 0) TreeExiting += () => { foreach (var t in stones.Values) t.Dispose(); stones.Clear(); };
        if (!stones.TryGetValue(file, out var got)) stones[file] = got = Now($"res://assets/regular/{file}.webp");
        return got;
    }

    NinePatchRect Slab(Control host, string file, Rect2 r, float pad, int margin, float k)
    {
        var n = new NinePatchRect { Texture = Stone(file), Position = r.Position - new Vector2(pad, pad) * k, Size = r.Size / k + new Vector2(pad, pad) * 2, Scale = new Vector2(k, k), MouseFilter = MouseFilterEnum.Ignore,
            PatchMarginLeft = margin, PatchMarginTop = margin, PatchMarginRight = margin, PatchMarginBottom = margin };
        host.AddChild(n);
        return n;
    }
    /// A standing tablet; `k`: how thick its frame is.
    protected NinePatchRect Tablet(Control host, Rect2 r, bool night, float k = 1) => Slab(host, night ? "stone_night" : "stone_day", r, 24, 84, k);
    /// The flat stone under search and filters.
    protected Control StonePlate(Control host, Rect2 r, float k = 1) => theatre ? Ticket(host, r) : Slab(host, "plate_day", r, 16, 44, k);

    /// A choice on the stone: the picked one a gold plate, the others only their word. Clicks if `act` is given.
    protected Control StoneChoice(Control host, Rect2 r, string text, bool on, Action? act, float size, Color? ink = null, Font? set = null)
    {
        var c = new Control { Position = r.Position, Size = r.Size, MouseFilter = MouseFilterEnum.Ignore };
        host.AddChild(c);
        if (on) Slab(c, theatre ? "curtain_red" : "plate_gold", new Rect2(Vector2.Zero, r.Size), 0, 12, 1);
        var dim = ink ?? StoneInk;
        var col = !on ? dim : theatre ? Candle : new Color(0.1f, 0.07f, 0.03f); Label l;
        if (set == null) l = Exact(c, text, Title, size, col, new Rect2(6, 0, r.Size.X - 12, r.Size.Y));
        else   // its size is settled already
        {
            l = Kit.Put(c, text, set, (int)size, col, new Vector2(0, set == BodyBold ? 0 : size * 0.1f), r.Size, HorizontalAlignment.Center);
            l.VerticalAlignment = VerticalAlignment.Center; l.MouseFilter = MouseFilterEnum.Ignore; l.Size = r.Size;
            if (l.Size.Y > r.Size.Y) l.Position -= new Vector2(0, (l.Size.Y - r.Size.Y) / 2);
        }
        if (act != null) Click(c, () => { UiSound(false); act(); }, h => { if (!on) l.AddThemeColorOverride("font_color", h ? new Color(0.62f, 0.38f, 0.04f) : dim); });
        return c;
    }

    /// Words in a row from `x`, as wide as they are, together no wider than `w` (longer translations get smaller). Returns where the row ends.
    protected float StoneWords(Control host, (string Text, bool On, Action Act)[] words, float x, float y, float w, float h, int size, bool plain = false)
    {
        int n = size + 1; float air = 30; Font f = plain ? BodyBold : Title; float Wide(string s) => f.GetStringSize(Lang.Tr(s), HorizontalAlignment.Left, -1, n).X;
        float All() => words.Sum(q => Wide(q.Text) + air);
        do { n--; if (n < size * 0.78f && f == Title) { f = BodyBold; n = size; } air = n < size * 0.9f ? 22 : 30; } while (n > 11 && All() > w);
        foreach (var (text, on, act) in words) { float q = Wide(text) + air; StoneChoice(host, new Rect2(x, y, q, h), text, on, act, n, null, f); x += q; }
        return x;
    }

    static readonly string[] SignOrder = { "DARK", "LIGHT", "EARTH", "WATER", "FIRE", "WIND" };
    /// An attribute's sign as printed on the cards; the picked one in a gold ring, the others pale while one is picked.
    protected Control Sign(Control host, Vector2 mid, float r, string attr, bool on, bool pale, Action act)
    {
        var c = new Control { Position = mid - new Vector2(r + 6, r + 6), Size = new Vector2(2 * r + 12, 2 * r + 12), TooltipText = attr, MouseFilter = MouseFilterEnum.Ignore };
        host.AddChild(c);
        bool hov = false;
        c.Draw += () => { if (on || hov) { c.DrawCircle(c.Size / 2, r + 6, new Color(0.42f, 0.27f, 0.03f)); c.DrawCircle(c.Size / 2, r + 4.5f, on ? new Color(0.92f, 0.69f, 0.28f) : new Color(0.97f, 0.89f, 0.7f)); } };
        using var t = new AtlasTexture { Atlas = Stone("signs"), Region = new Rect2(Array.IndexOf(SignOrder, attr) * 96, 0, 96, 96) };
        Pic(c, t, new Vector2(6, 6), new Vector2(2 * r, 2 * r)).Modulate = new Color(1, 1, 1, pale ? 0.5f : 1);
        Click(c, () => { UiSound(false); act(); }, h => { hov = h; c.QueueRedraw(); });
        return c;
    }

    /// The search's glass.
    protected static void Lens(Control host, Vector2 at, float k)
    {
        var c = new Control { Position = at, MouseFilter = MouseFilterEnum.Ignore };
        c.Draw += () => { var ink = StoneInk with { A = 0.8f }; c.DrawArc(Vector2.Zero, 7.5f * k, 0, Mathf.Tau, 28, ink, 2.4f * k, true); c.DrawLine(new Vector2(5.4f, 5.4f) * k, new Vector2(11.6f, 12) * k, ink, 2.8f * k, true); };
        host.AddChild(c);
    }

    /// A line cut into the stone between two parts of a plate.
    protected static void Groove(Control host, float x, float y, float h)
    {
        foreach (var (dx, c) in new[] { (0f, new Color(0.63f, 0.48f, 0.27f, 0.7f)), (1.6f, new Color(1, 0.98f, 0.94f)) })
            host.AddChild(new ColorRect { Position = new Vector2(x + dx, y), Size = new Vector2(1.6f, h), Color = c, MouseFilter = MouseFilterEnum.Ignore });
    }

    /// A card that can't be added: see-through, or, where something lies behind it (`solid`: the tab showed through, user 2026-12-26), under a veil
    /// in the wall's colour.
    protected static void Pale(Control card, bool pale, bool solid)
    {
        if (!solid) { card.Modulate = new Color(1, 1, 1, pale ? 0.42f : 1); return; }
        var veil = card.GetNodeOrNull<Control>("Veil");
        if (veil == null) { if (!pale) return; card.AddChild(veil = new ColorRect { Name = "Veil", Size = card.Size, Color = new Color(0.955f, 0.905f, 0.79f, 0.6f), MouseFilter = MouseFilterEnum.Ignore }); }
        veil.Visible = pale;
    }

    /// Copies of a card already in the deck: a gold tab that slides out from behind the card's foot, and a warm light round the card (user 2026-12-26:
    /// diamonds were confusing, a plate on the card looked like a sticker). It stays with the card; a changed count gives it a knock.
    protected static void InDeck(Control card, int n, bool live)
    {
        int was = card.HasMeta("copies") ? card.GetMeta("copies").AsInt32() : 0;
        if (n == was) return;
        card.SetMeta("copies", n);
        var host = card.GetParent(); var size = card.Size; float show = Math.Max(size.X * 0.19f, TouchInput.Phone ? 22 : 18), h = show + 10, w = size.X * (TouchInput.Phone ? 0.94f : 0.84f), home = size.Y - 10;
        var root = card.HasMeta("tab") ? card.GetMeta("tab").As<Control>() : null; Tween T() => root!.CreateTween().SetParallel();
        if (n == 0)
        {
            card.RemoveMeta("tab");
            var away = T(); away.TweenProperty(root!.GetNode("Tab"), "position:y", home - h, 0.16); away.TweenProperty(root, "modulate:a", 0f, 0.16); away.Chain().TweenCallback(Callable.From(root.QueueFree));
            return;
        }
        bool first = root == null;
        if (first)
        {
            root = new Control { Position = card.Position, Size = size, MouseFilter = MouseFilterEnum.Ignore };
            host.AddChild(root); host.MoveChild(root, card.GetIndex()); card.SetMeta("tab", root);   // behind the card
            var glow = Plate(root, new Rect2(1, 1, size.X - 2, size.Y - 2), tabGlow); glow.Name = "Glow";
            var tab = new Control { Name = "Tab", Position = new Vector2((size.X - w) / 2, home), Size = new Vector2(w, h), PivotOffset = new Vector2(w / 2, h), MouseFilter = MouseFilterEnum.Ignore };
            root.AddChild(tab);
            tab.Draw += () => tab.DrawStyleBox(tabBox, new Rect2(Vector2.Zero, tab.Size));
        }
        var t = root!.GetNode<Control>("Tab");
        if (t.GetChildCount() > 0) { var old = t.GetChild(0); t.RemoveChild(old); old.QueueFree(); }
        Exact(t, Lang.F("{0} IN DECK", n), BodyBold, Math.Max(size.X * 0.135f, 12), new Color(0.14f, 0.09f, 0.02f), new Rect2(2, 10, w - 4, show - 1));
        if (!live) return;
        var go = T();
        if (first) { t.Position = new Vector2(t.Position.X, home - h); root.Modulate = new Color(1, 1, 1, 0); go.TweenProperty(root, "modulate:a", 1f, 0.12); go.TweenProperty(t, "position:y", home, 0.32).SetTrans(Tween.TransitionType.Back).SetEase(Tween.EaseType.Out); }
        else { t.Scale = new Vector2(1.14f, 1.24f); go.TweenProperty(t, "scale", Vector2.One, 0.34).SetTrans(Tween.TransitionType.Back).SetEase(Tween.EaseType.Out); }
        var g = root.GetNode<Control>("Glow"); g.Modulate = new Color(1.6f, 1.5f, 1.3f); go.TweenProperty(g, "modulate", Colors.White, 0.5);
    }
    protected static readonly StyleBoxFlat tabGlow = Box(new Color(1, 0.76f, 0.26f, 0.5f), default, 0, 4, 9, new Color(1, 0.7f, 0.18f, 0.5f)), tabBox = TabBox();
    static StyleBoxFlat TabBox()
    {
        var b = Box(new Color(0.93f, 0.7f, 0.3f), new Color(0.42f, 0.27f, 0.03f), 1.5f, 0, 3, new Color(0.2f, 0.12f, 0.02f, 0.45f), new Vector2(0, 2));
        b.CornerRadiusBottomLeft = b.CornerRadiusBottomRight = 9;
        return b;
    }

    /// A field on the stone or the night: nothing round it, a gold line under it while you type (Godot's own box looked out of place, user 2026-12-26).
    protected static void Bare(LineEdit e, bool night)
    {
        foreach (var part in new[] { "normal", "read_only" }) e.AddThemeStyleboxOverride(part, new StyleBoxEmpty { ContentMarginLeft = 4, ContentMarginRight = 4 });
        var line = new StyleBoxFlat { DrawCenter = false, BorderColor = night ? NightGold : new Color(0.78f, 0.53f, 0.14f), ContentMarginLeft = 4, ContentMarginRight = 4 }; line.BorderWidthBottom = 2;
        e.AddThemeStyleboxOverride("focus", line);
        e.AddThemeColorOverride("selection_color", new Color(0.9f, 0.66f, 0.22f, night ? 0.35f : 0.45f)); e.AddThemeColorOverride("font_selected_color", night ? Colors.White : Ink);
    }

    /// A round button in the back button's lacquer and gold; `glyph` draws its sign in the colour given.
    protected Control RoundKey(Control host, Vector2 mid, float d, Action<Control, Color> glyph, Action act)
    {
        const float pad = 24;
        var c = new Control { Position = mid - new Vector2(d, d) / 2, Size = new Vector2(d, d), PivotOffset = new Vector2(d, d) / 2 };
        host.AddChild(c);
        var size = new Vector2(d + 2 * pad, d + 2 * pad); var mat = new ShaderMaterial { Shader = S(ref pillShader, PillCode) }.P("size", size).P("gold", 0f);
        c.AddChild(new ColorRect { Position = new Vector2(-pad, -pad), Size = size, Material = mat, MouseFilter = MouseFilterEnum.Ignore });
        bool hov = false; var sign = new Control { Size = c.Size, MouseFilter = MouseFilterEnum.Ignore };
        sign.Draw += () => glyph(sign, hov ? Ink : GoldLight);
        c.AddChild(sign);
        Click(c, () => { UiSound(true); act(); }, on => { if (on) UiSound(false); hov = on; mat.P("gold", on ? 1f : 0f); sign.QueueRedraw(); });
        return c;
    }

    /// The pages on the hall's step: "3 / 12" between two round arrows, `mid` = their middle. Returns the setter.
    protected Action<int, int> StonePager(Control host, Vector2 mid, Action<int> turn)
    {
        var page = Exact(host, "999 / 999", Title, 21, Ink, new Rect2(mid - new Vector2(62, 20), new Vector2(124, 40)));
        Control Arrow(int dir) => theatre ? Flag(host, mid + new Vector2(dir * 88, 0), dir, () => turn(dir)) : champions ? Seal(host, mid + new Vector2(dir * 88, 0), 50, dir, () => turn(dir)) : RoundKey(host, mid + new Vector2(dir * 90, 0), 44, (c, col) =>
        {
            var o = c.Size / 2; float a = 8 * dir;   // the right arrow is the next page in every language
            c.DrawPolyline(new[] { o + new Vector2(-a * 0.5f, -8), o + new Vector2(a * 0.6f, 0), o + new Vector2(-a * 0.5f, 8) }, col, 3, true);
        }, () => turn(dir));
        var (prev, next) = (Arrow(-1), Arrow(1));
        return (at, pages) =>
        {
            prev.Visible = next.Visible = page.Visible = pages > 1;
            page.Text = Ltr($"{at + 1} / {pages}");
            foreach (var (c, on) in new[] { (prev, at > 0), (next, at < pages - 1) }) { c.Modulate = new Color(1, 1, 1, on ? 1 : 0.35f); c.MouseFilter = on ? MouseFilterEnum.Pass : MouseFilterEnum.Ignore; }
        };
    }

    /// A scroll bar in gold on the stone.
    protected static void GoldBar(ScrollBar bar)
    {
        bar.CustomMinimumSize = new Vector2(8, 0);
        foreach (var part in new[] { "scroll", "scroll_focus" }) bar.AddThemeStyleboxOverride(part, Box(new Color(0.72f, 0.57f, 0.35f, 0.45f), default, 0, 4));
        foreach (var (part, c) in new[] { ("grabber", new Color(0.82f, 0.57f, 0.18f)), ("grabber_highlight", new Color(0.92f, 0.68f, 0.26f)), ("grabber_pressed", new Color(0.7f, 0.46f, 0.1f)) }) bar.AddThemeStyleboxOverride(part, Box(c, new Color(0.42f, 0.27f, 0.03f), 1, 4));
    }

    /// A name you click to change: as large as fits `w`, `size` at most.
    protected static LineEdit NameField(Control host, string name, Rect2 r, int size, HorizontalAlignment a)
    {
        var e = new LineEdit { Text = name, Position = r.Position, Size = r.Size, Flat = true, MaxLength = 24, SelectAllOnFocus = true, Alignment = a, TooltipText = "Click to rename", VirtualKeyboardEnabled = true };
        void Fits()
        {
            int n = size; var f = Title; bool Over() => f.GetStringSize(e.Text, HorizontalAlignment.Left, -1, n).X > r.Size.X - 16;
            while (n > size * 0.7f && Over()) n--;
            if (Over()) { f = BodyBold; n = size; while (n > 14 && Over()) n--; }   // Title's letters are spaced wide
            e.AddThemeFontOverride("font", f); e.AddThemeFontSizeOverride("font_size", n);
        }
        Fits(); Bare(e, true);
        e.AddThemeColorOverride("font_color", NightGold); e.AddThemeColorOverride("caret_color", NightGold);
        e.AddThemeColorOverride("font_outline_color", NightEdge); e.AddThemeConstantOverride("outline_size", 9);
        e.TextChanged += _ => Fits(); e.TextSubmitted += _ => e.ReleaseFocus();
        host.AddChild(e);
        e.Position = r.Position; e.Size = r.Size;
        return e;
    }

    /// Words on the night wall.
    protected static Label NightText(Control host, string s, Font f, float size, Color c, Rect2 r, HorizontalAlignment a = HorizontalAlignment.Center) => Edged(Exact(host, s, f, size, c, r, a), NightEdge, 8);

    /// The day's tablet with the card you point at (Deck Builder, Side Deck): the card, its name, type line, ATK / DEF and its text with the keywords
    /// marked. It stays on the last card you pointed at. Card and letters are always the same size (user 2026-12-26); a text with no room scrolls, with
    /// the wheel or the gold bar. The screen passes on the mouse's moves (Moved, from _Input).
    protected sealed class TabletCard
    {
        readonly RiftMenu m; readonly Rect2 slab; readonly Control box;
        public CardData? Shown;
        public Action<Control>? Made;   // the text's field, each time a card is shown
        RichTextLabel? text; CardData? waiting, over;
        float pointed; bool going;   // where the card pointed at before lies; on the way to the tablet
        ulong moved, scrolled;

        public TabletCard(RiftMenu menu)
        {
            m = menu; slab = new Rect2(40 * m.Sx, 128 * m.Sy, 464 * m.Sx, 930 * m.Sy);
            m.Tablet(m, slab, false);
            m.AddChild(box = new Control { Position = slab.Position, Size = slab.Size, MouseFilter = MouseFilterEnum.Ignore });
        }

        public void Moved() => moved = Time.GetTicksMsec();
        public void Off() => waiting = over = null;
        static bool Long(RichTextLabel t) => t.GetContentHeight() > t.Size.Y + 1;

        /// Pointing at a card shows it. While the one shown has more text than fits, the wheel over it scrolls that text (Scroll); and on the way to the
        /// tablet, going left from card to card, nothing changes until the mouse rests on one, however slowly it goes.
        public void Point(CardData d, float x)
        {
            over = d;
            bool left = x < pointed - 4 || going && x < pointed + 4; pointed = x;
            going = left && d != Shown && text is { } t && IsInstanceValid(t) && Long(t);
            if (!going) { waiting = null; Show(d); return; }
            waiting = d; Moved();
            Rest(d);
        }
        async void Rest(CardData d)
        {
            while (IsInstanceValid(m) && m.IsInsideTree() && waiting == d)
            {
                if (Time.GetTicksMsec() - moved >= 350) { going = false; Show(d); return; }
                await m.ToSignal(m.GetTree().CreateTimer(0.05), SceneTreeTimer.SignalName.Timeout);
            }
        }

        /// The wheel over the card shown moves its text, if that has more to read; at its end a pause later the wheel turns the page again.
        public bool Scroll(int dir)
        {
            if (over == null || over != Shown || text is not { } t || !IsInstanceValid(t) || !Long(t)) return false;
            var bar = t.GetVScrollBar(); double was = bar.Value; bar.Value += dir * 54; ulong now = Time.GetTicksMsec();
            if (Math.Abs(bar.Value - was) > 1) { scrolled = now; return true; }
            return now - scrolled < 500;
        }

        public void Show(CardData d)
        {
            waiting = null;
            if (Shown == d) return;
            Shown = d;
            foreach (var c in box.GetChildren()) c.QueueFree();
            float Sy = m.Sy, w = slab.Size.X - 92, x = 46, ch = Math.Min(437 * Sy, w / 0.686f), y = 34 * Sy;
            m.Card(box, d, new Vector2(slab.Size.X / 2, y + ch / 2), ch, 0, 0.8f, large: true);
            y += ch + 10;
            Exact(box, d.Name.ToUpperInvariant(), Title, 22, StoneGold, new Rect2(x, y, w, 34)); y += 34;
            string line = d.IsMonster ? $"{Lang.Tr(d.Attribute)}  ·  {Lang.Tr(d.Race)} / {Lang.Tr(d.Frame)}  ·  ★{d.Level}" : $"{Lang.Tr(d.Kind.ToString())}  ·  {Lang.Tr(d.Frame)}";
            Exact(box, line, Body, 19, new Color(0.36f, 0.28f, 0.19f), new Rect2(x, y, w, 28)); y += 29;
            if (d.IsMonster) { Exact(box, $"{Lang.Tr("ATK")} {d.AtkText}    {Lang.Tr("DEF")} {d.DefText}", BodyBold, 23, Ink, new Rect2(x, y, w, 32)); y += 32; }
            y += Lang.Code == "ar" ? 8 : 5;   // Arabic letters reach lower
            Hair(box, new Vector2(slab.Size.X / 2 - 50, y), 100, GoldDeep); y += 12;
            text = new RichTextLabel { BbcodeEnabled = true, Text = "[center]" + LabText.Card(Lang.Desc(d), true) + "[/center]", Position = new Vector2(x, y), Size = new Vector2(w, slab.Size.Y - 36 * Sy - y), MouseFilter = MouseFilterEnum.Stop };
            text.AddThemeFontOverride("normal_font", BodyRegular); text.AddThemeFontOverride("bold_font", BodyBold);
            text.AddThemeFontSizeOverride("normal_font_size", 20); text.AddThemeFontSizeOverride("bold_font_size", 20); text.AddThemeConstantOverride("line_separation", 3);
            text.AddThemeColorOverride("default_color", Ink);
            GoldBar(text.GetVScrollBar());
            box.AddChild(text);
            Made?.Invoke(text);
        }
    }
}
