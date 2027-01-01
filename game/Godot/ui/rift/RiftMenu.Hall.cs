using Godot;
using PoC.Engine;

namespace PoC.Game.UI;

/// The Duel Academy exam hall, LIMITED DUEL's look (user's pick 2026-12-26): today's rule on the blackboard by day, the decks
/// that fit it on the long desk, the picked one on the night side. Shared by LimitedHall, the LAN lobby and the mode lists.
/// Paintings: tools/regular_map/hall.py, 1920 x 1400 with the desk's edge at 844: taller than any screen, so the
/// desk can stand where a screen wants it.
public abstract partial class RiftMenu
{
    const float RoomH = 1400, RoomDesk = 844;
    float deskAt;

    /// PartOf for the hall: as wide as the screen needs, slid up or down until the desk's edge is at `deskAt` (or as near as it goes).
    Vector4 HallPart()
    {
        float s = Math.Max(W / 1920, H / 1200), w = W / (1920 * s), h = H / (RoomH * s);
        return new Vector4(1 - w, Math.Clamp(RoomDesk / RoomH - deskAt / H * h, 0, 1 - h), w, h);
    }

    /// The room behind a whole screen; `desk` = where its edge should be. Returns where it is.
    protected float HallRoom(float desk, Vector2 halo)
    {
        deskAt = desk;
        Land("hall", "hall", 0, halo);
        var p = HallPart();
        return (RoomDesk / RoomH - p.Y) / p.W * H;
    }

    /// The hall as LimitedHall shows it, the board still empty (the mode lists show it washed out). Returns the desk's edge and the board.
    protected (float Desk, Rect2 Board) ExamHall()
    {
        bool phone = TouchInput.Phone;
        float desk = HallRoom(H * (phone ? 0.56f : 0.62f), phone ? new Vector2(0.24f, 0.13f) : new Vector2(0.17f, 0.12f));
        float x0 = phone ? 34 : 70 * Sx, top = phone ? 98 : 146 * Sy, end = desk - (phone ? 26 : 112 * Sy);
        var r = new Rect2(x0, top, CrackX(end) - (phone ? 34 : 90 * Sx) - x0, end - top);
        Blackboard(stage ?? this, r);
        return (desk, r);
    }

    /// The empty blackboard: its frame, chalk and sponge keep their shape at any size.
    protected void Blackboard(Control host, Rect2 r)
    {
        float k = Math.Clamp(r.Size.Y / 440, 0.34f, 1);
        var b = new NinePatchRect { Name = "Board", Texture = GD.Load<Texture2D>("res://assets/regular/hall_board.webp"), Position = r.Position, Size = r.Size / k, Scale = new Vector2(k, k), MouseFilter = MouseFilterEnum.Ignore,
            PatchMarginLeft = 40, PatchMarginTop = 40, PatchMarginRight = 300, PatchMarginBottom = 48 };
        b.TreeExiting += () => { if (b.Texture is { } t) { b.Texture = null; t.Dispose(); } };
        host.AddChild(b);
    }

    // chalk: the letters' edges and insides break up a little, the same on every frame
    const string ChalkCode = @"shader_type canvas_item;
float h2(vec2 p) { vec3 q = fract(vec3(p.xyx) * 0.1031); q += dot(q, q.yzx + 33.33); return fract((q.x + q.y) * q.z); }
void fragment() {
  float n = h2(floor(FRAGCOORD.xy * 0.75)) * 0.6 + h2(floor(FRAGCOORD.xy * 0.31)) * 0.4;
  COLOR.a *= smoothstep(0.02, 0.34, n) * 0.96;
}";
    static Shader? chalkShader;

    /// `rule` in chalk on the board at `r`: its name underlined, its text, the LP where the text doesn't tell them.
    /// A low board (a phone's lobby) has the name and the text only.
    protected void ChalkRule(Control host, Rect2 r, Modes.Rule rule)
    {
        var white = new Color(0.957f, 0.973f, 0.94f); var yellow = new Color(1, 0.878f, 0.54f); var pink = new Color(1, 0.816f, 0.66f);
        var chalk = new ShaderMaterial { Shader = S(ref chalkShader, ChalkCode) };
        bool low = r.Size.Y < 150;
        float h = r.Size.Y, pad = low ? 18 : 54 * h / 480, x = r.Position.X + pad, w = r.Size.X - 2 * pad, y = r.Position.Y;
        void Text(string s, float size, Color c, float at, float room, Font f) { var l = Exact(host, s, f, size, c, new Rect2(x, y + at * h, w, room * h)); l.Material = chalk; }
        void Wrapped(string s, float size, float at, float room)
        {
            int n = (int)size, min = TouchInput.Phone ? 14 : 12;
            while (n > min && Body.GetMultilineStringSize(s, HorizontalAlignment.Center, w, n).Y > room * h) n--;
            // lines of about the same length, no word left alone on the last one: the narrowest box that needs no line more
            float all = Body.GetMultilineStringSize(s, HorizontalAlignment.Center, w, n).Y, bw = w;
            while (bw > w * 0.5f && Body.GetMultilineStringSize(s, HorizontalAlignment.Center, bw - 8, n) is var q && q.Y <= all && q.X <= bw - 8) bw -= 8;
            bw = Math.Min(w, bw + 6);
            var l = Kit.Put(host, s, Body, n, white, new Vector2(x + (w - bw) / 2, y + at * h), new Vector2(bw, room * h), HorizontalAlignment.Center, wrap: true);
            l.Size = new Vector2(bw, room * h); l.VerticalAlignment = VerticalAlignment.Center; l.MouseFilter = MouseFilterEnum.Ignore; l.Material = chalk;
        }
        string text = Lang.Duel(rule.Text);
        if (low) { Text(rule.Name, 21, yellow, 0.12f, 0.27f, Title); Wrapped(text, 17, 0.38f, 0.46f); return; }
        bool lp = !rule.Text.Contains(rule.Lp.ToString());
        Text("TODAY'S RULE", h * 0.056f, yellow, 0.11f, 0.09f, Title);
        Text(rule.Name, h * 0.125f, white, 0.22f, 0.17f, Title);
        var line = new Line2D { Width = Math.Max(2.5f, h * 0.0105f), DefaultColor = yellow, Material = chalk, BeginCapMode = Line2D.LineCapMode.Round, EndCapMode = Line2D.LineCapMode.Round };
        for (int i = 0; i <= 24; i++) line.AddPoint(new Vector2(x + w * i / 24f, y + h * (0.425f + 0.006f * MathF.Sin(i * 0.5f))));
        host.AddChild(line);
        Wrapped(text, h * 0.078f, 0.47f, lp ? 0.23f : 0.33f);
        if (lp) Text(Lang.F("BOTH PLAYERS START AT {0:N0} LP", rule.Lp), h * 0.058f, pink, 0.74f, 0.1f, Title);
    }

    /// A sentence straight on the painting, in lines that fit `r`.
    protected static void Told(Control host, string s, int size, Rect2 r, bool middle = false)
    {
        var l = Edged(Kit.Put(host, s, Body, size, Ink, r.Position, r.Size, HorizontalAlignment.Left, wrap: true), Sheet, 7);
        l.Size = r.Size; l.MouseFilter = MouseFilterEnum.Ignore;
        if (middle) l.VerticalAlignment = VerticalAlignment.Center;
    }

    /// A deck as a stack: two of your card backs and its cover, top left at `at`.
    protected void DeckStack(Control host, Deck d, Vector2 at, float ch, bool on, bool large = false)
    {
        float cw = ch * 0.686f;
        if (on)
        {
            var glow = new Panel { Position = at - new Vector2(4, 4), Size = new Vector2(cw, ch) + new Vector2(8, 8), MouseFilter = MouseFilterEnum.Ignore };
            glow.AddThemeStyleboxOverride("panel", Box(new Color(1, 0.76f, 0.24f), default, 0, 8, 14, new Color(1, 0.76f, 0.24f, 0.65f)));
            host.AddChild(glow);
        }
        for (int b = 2; b >= 1; b--)
        {
            var back = Pic(host, UI.Cosmetics.Back(P.Back, 256), at + new Vector2(b * cw * 0.04f, -b * cw * 0.03f), new Vector2(cw, ch));
            back.PivotOffset = new Vector2(cw, ch) / 2; back.Rotation = b * 0.02f;
        }
        if (d.CoverCard() is >= 0 and var c) Card(host, Db.Get(c), at + new Vector2(cw, ch) / 2, ch, 0, on ? 1.2f : 0.7f, large: large).GetChildren().OfType<TextureRect>().Last().Material = UI.Cosmetics.RoundCard();   // the same corners as the backs under it
    }

    /// A name on a paper label on the desk; a long one in two smaller lines.
    protected void PaperTag(Control host, string s, Rect2 r, bool on)
    {
        Plate(host, r, Box(on ? new Color(1, 0.81f, 0.37f) : new Color(0.965f, 0.918f, 0.816f), new Color(0.415f, 0.29f, 0.17f), 1.5f, 6, 4, new Color(0.05f, 0.03f, 0.08f, 0.3f), new Vector2(0, 3)));
        var ink = new Color(0.165f, 0.11f, 0.07f); var at = r.Position + new Vector2(5, 0); var box = r.Size - new Vector2(10, 0);
        if (BodyBold.GetStringSize(Lang.Tr(s), HorizontalAlignment.Left, -1, 12).X <= box.X) { Exact(host, s, Title, TouchInput.Phone ? 17 : 15 * Sy, ink, new Rect2(at, box)); return; }
        int n = 13; while (n > 9 && BodyBold.GetMultilineStringSize(s, HorizontalAlignment.Center, box.X, n).Y > box.Y) n--;
        var l = Kit.Put(host, s, BodyBold, n, ink, at, box, HorizontalAlignment.Center, wrap: true);
        l.Size = box; l.VerticalAlignment = VerticalAlignment.Center; l.MouseFilter = MouseFilterEnum.Ignore;
    }

    /// An empty place with a plus: a deck of your own for this rule (`word`: REBUILD = the one you made). `build` null = not now, faded.
    protected Control NewDeckTile(Control host, Rect2 card, float tagH, bool on, Action? build, string word = "BUILD NEW")
    {
        var c = new Control { Position = card.Position, Size = card.Size + new Vector2(0, tagH + 14) };
        host.AddChild(c);
        bool hov = false;
        var face = new Control { Size = card.Size, MouseFilter = MouseFilterEnum.Ignore };
        face.Draw += () =>
        {
            var ink = hov || on ? GoldDeep : new Color(0.29f, 0.22f, 0.17f); var s = card.Size;
            face.DrawStyleBox(Box(new Color(1, 1, 1, hov || on ? 0.62f : 0.42f), default, 0, 8), new Rect2(Vector2.Zero, s));
            foreach (var (a, b) in new[] { (Vector2.Zero, new Vector2(s.X, 0)), (new Vector2(s.X, 0), s), (s, new Vector2(0, s.Y)), (new Vector2(0, s.Y), Vector2.Zero) }) face.DrawDashedLine(a, b, ink, 3, 10);
            float q = s.X * 0.18f; var m = s / 2;
            face.DrawLine(m - new Vector2(q, 0), m + new Vector2(q, 0), ink, 6, true); face.DrawLine(m - new Vector2(0, q), m + new Vector2(0, q), ink, 6, true);
        };
        c.AddChild(face);
        PaperTag(c, word, new Rect2(-4, card.Size.Y + 14, card.Size.X + 8, tagH), on);
        if (build == null) { c.Modulate = new Color(1, 1, 1, 0.5f); return c; }
        Click(c, () => { UiSound(true); build(); }, h => { hov = h; face.QueueRedraw(); });
        return c;
    }

    /// Decks lying on the desk in one row between `x0` and `x1` (PC), five at a time; more turn with the two arrows ending at `arrows` (over the row's
    /// right end if not given). `pick` null = locked: the others are dimmed. `word` = the first place is BUILD NEW / REBUILD (`build`). Returns the page shown.
    protected int DeskDecks(Control host, List<Deck> decks, Deck? current, float x0, float x1, float y, float ch, int page, Action<int> turn, Action<Deck>? pick, Action? build = null, Vector2? arrows = null, string? word = null)
    {
        const int per = 5; int slots = build != null || word != null ? per + 1 : per, first = slots - per, pages = Math.Max(1, (decks.Count + per - 1) / per);
        page = Math.Clamp(page < 0 && current != null ? decks.IndexOf(current) / per : page, 0, pages - 1);
        float step = (x1 - x0) / slots; ch = Math.Min(ch, (step - 14) / 0.686f); float cw = ch * 0.686f, tagH = 38 * Sy;
        if (slots > per) NewDeckTile(host, new Rect2(x0, y, cw, ch), tagH, decks.Count == 0 && build != null, build, word ?? "BUILD NEW");
        for (int i = page * per; i < Math.Min(decks.Count, (page + 1) * per); i++)
        {
            var d = decks[i]; bool on = d == current; float x = x0 + (i % per + first) * step;
            var box = new Control { MouseFilter = MouseFilterEnum.Ignore };
            if (pick == null && !on) { var g = new CanvasGroup { SelfModulate = new Color(1, 1, 1, 0.5f) }; host.AddChild(g); g.AddChild(box); } else host.AddChild(box);
            DeckStack(box, d, new Vector2(x, y), ch, on);
            PaperTag(box, d.Name.ToUpperInvariant(), new Rect2(x - 4, y + ch + 14, cw + 8, tagH), on);
            if (pick == null) continue;
            var hit = new Control { Position = new Vector2(x - 4, y - 6), Size = new Vector2(cw + 12, ch + 20 + tagH) };
            host.AddChild(hit); Click(hit, () => { UiSound(false); pick(d); });
        }
        int shown = page;
        if (pages > 1)
            foreach (int dir in new[] { -1, 1 })
            {
                bool live = dir < 0 ? page > 0 : page < pages - 1; float q = 42 * Sy; var end = arrows ?? new Vector2(x0 + (slots - 1) * step + cw, y - q - 16 * Sy);
                var p = Plate(host, new Rect2(end - new Vector2(dir < 0 ? 2 * q + 10 : q, 0), new Vector2(q, q)), Box(live ? Ink : new Color(0, 0, 0, 0.14f), default, 0, 99));
                p.Name = dir < 0 ? "Earlier" : "Later";
                p.Draw += () => { var c = p.Size / 2; float a = q * 0.16f * dir; p.DrawPolyline(new[] { c + new Vector2(-a, -q * 0.2f), c + new Vector2(a, 0), c + new Vector2(-a, q * 0.2f) }, live ? GoldLight : Ink with { A = 0.4f }, 3, true); };
                if (live) { p.MouseFilter = MouseFilterEnum.Stop; Click(p, () => { UiSound(false); turn(shown + dir); }); }
            }
        return page;
    }
}
