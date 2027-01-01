using Godot;
using PoC.Engine;

namespace PoC.Game.UI;

/// Small pieces from the Menu Lab (2026-11-16) shared by the rebuilt screens: centred text, rounded plates, round
/// rival faces, capsule tags, the gold cup.
public abstract partial class RiftMenu
{
    /// One pill with two halves (Menu Lab pick 2026-11-16): the chosen half ink with gold text. SINGLE DUEL / MATCH on the
    /// rival setup and in the LAN lobby.
    protected void Pill(Control host, Vector2 at, float pw, float h, string[] names, int on, int size, Action<int>? pick)
    {
        var track = new Panel { Position = at, Size = new Vector2(pw, h), MouseFilter = MouseFilterEnum.Ignore };
        track.AddThemeStyleboxOverride("panel", Box(new Color(0, 0, 0, 0.06f), Ink * new Color(1, 1, 1, 0.14f), 1.5f, 99));
        host.AddChild(track);
        var knob = new Panel { Position = at + new Vector2(on * pw / 2 + 4, 4), Size = new Vector2(pw / 2 - 8, h - 8), MouseFilter = MouseFilterEnum.Ignore };
        knob.AddThemeStyleboxOverride("panel", Box(Ink, default, 0, 99, 10, new Color(0, 0, 0, 0.25f), new Vector2(0, 3)));
        host.AddChild(knob);
        for (int i = 0; i < 2; i++)
        {
            int k = i;
            var l = Fit(host, names[i], Title, size, 14, i == on ? GoldLight : Ink * new Color(1, 1, 1, 0.6f), new Rect2(at + new Vector2(i * pw / 2 + 6, 0), new Vector2(pw / 2 - 12, h)));
            if (pick != null) Click(l, () => { if (k != on) pick(k); });
        }
    }

    /// Text centred in a box. Perpetua's capitals sit high in their line box, so they are nudged down a little.
    protected Label Mid(Control host, string s, Font f, int size, Color c, Rect2 r)
    {
        var l = Put(host, s, f, size, c, r.Position + new Vector2(0, Z(size) * 0.12f), r.Size, HorizontalAlignment.Center);
        l.VerticalAlignment = VerticalAlignment.Center;
        return l;
    }

    /// Centred text shrunk to fit the box. Perpetua carries fixed letter spacing, so a long name may never fit by
    /// shrinking: then it switches to the bold body font, which is far narrower.
    protected Label Fit(Control host, string s, Font f, int size, int min, Color c, Rect2 r)
    {
        int start = size;
        while (size > min && f.GetStringSize(Lang.Tr(s), HorizontalAlignment.Left, -1, Z(size)).X > r.Size.X) size--;
        if (f.GetStringSize(Lang.Tr(s), HorizontalAlignment.Left, -1, Z(size)).X > r.Size.X)
        {
            f = BodyBold; size = start;
            while (size > 10 && f.GetStringSize(Lang.Tr(s), HorizontalAlignment.Left, -1, Z(size)).X > r.Size.X) size--;
        }
        var l = Mid(host, s, f, size, c, r);
        l.ClipText = true;
        return l;
    }

    /// A rounded panel.
    protected static Panel Plate(Control host, Rect2 r, StyleBoxFlat s)
    {
        var p = new Panel { Position = r.Position, Size = r.Size, MouseFilter = MouseFilterEnum.Ignore };
        p.AddThemeStyleboxOverride("panel", s);
        host.AddChild(p);
        return p;
    }

    protected static void Diamond(CanvasItem c, Vector2 at, float r, Color col) =>
        c.DrawColoredPolygon(new[] { at + new Vector2(0, -r), at + new Vector2(r, 0), at + new Vector2(0, r), at + new Vector2(-r, 0) }, col);

    /// A duelist's round face with a ring (gold = in focus); `you` = your framed picture.
    protected Control Face(Control host, Vector2 centre, float d, string key, bool ring, float fade = 1)
    {
        var c = new Control { Position = centre - new Vector2(d, d) / 2, Size = new Vector2(d, d), MouseFilter = MouseFilterEnum.Ignore };
        host.AddChild(c);
        if (key == Tournament.You) { c.AddChild(UI.Cosmetics.Framed(Avatar, P.Frame, d)); return c; }
        bool light = OnLight((host.IsInsideTree() ? host.GlobalPosition : host.Position) + centre);
        c.AddChild(new ColorRect { Size = c.Size, Color = ring ? GoldC : (light ? Ink : Silver) * new Color(1, 1, 1, 0.25f), Material = Kit.RoundedMat(1, 0.5f), MouseFilter = MouseFilterEnum.Ignore });
        var p = Pic(c, RivalPanels.FaceTex(RivalPanels.Of(Tournament.Get(key))), new Vector2(3, 3), c.Size - new Vector2(6, 6));
        p.Material = Kit.RoundedMat(1, 0.5f);
        if (fade < 1) p.Modulate = new Color(0.55f, 0.55f, 0.6f, fade);
        return c;
    }

    /// A small capsule label ("YOU", "NEXT").
    protected void Tag(Control host, string text, Vector2 centre, Color bg, Color fg, int size = 12)
    {
        float w = Title.GetStringSize(Lang.Tr(text), HorizontalAlignment.Left, -1, Z(size)).X + 22, h = Z(size) + 12;
        Plate(host, new Rect2(centre - new Vector2(w, h) / 2, new Vector2(w, h)), Box(bg, default, 0, 99));
        Mid(host, text, Title, size, fg, new Rect2(centre - new Vector2(w, h) / 2, new Vector2(w, h)));
    }

    /// A gold cup: bowl, handles, stem and base.
    protected static void Cup(Control host, Vector2 centre, float size)
    {
        var c = new Control { Position = centre - new Vector2(size, size) / 2, Size = new Vector2(size, size), MouseFilter = MouseFilterEnum.Ignore };
        host.AddChild(c);
        c.Draw += () =>
        {
            float s = size;
            var bowl = new List<Vector2> { new(s * 0.22f, s * 0.12f), new(s * 0.78f, s * 0.12f) };
            for (int i = 0; i <= 16; i++) { float a = i / 16f * Mathf.Pi; bowl.Add(new Vector2(s * 0.5f + Mathf.Cos(a) * s * 0.28f, s * 0.3f + Mathf.Sin(a) * s * 0.28f)); }
            c.DrawArc(new Vector2(s * 0.22f, s * 0.32f), s * 0.13f, Mathf.Pi * 0.5f, Mathf.Pi * 1.5f, 20, GoldDeep, s * 0.04f, true);
            c.DrawArc(new Vector2(s * 0.78f, s * 0.32f), s * 0.13f, -Mathf.Pi * 0.5f, Mathf.Pi * 0.5f, 20, GoldDeep, s * 0.04f, true);
            c.DrawColoredPolygon(bowl.ToArray(), GoldC);
            c.DrawRect(new Rect2(s * 0.27f, s * 0.12f, s * 0.46f, s * 0.04f), GoldLight);
            c.DrawColoredPolygon(new[] { new Vector2(s * 0.45f, s * 0.57f), new Vector2(s * 0.55f, s * 0.57f), new Vector2(s * 0.53f, s * 0.74f), new Vector2(s * 0.47f, s * 0.74f) }, GoldDeep);
            c.DrawStyleBox(Box(GoldC, default, 0, 3), new Rect2(s * 0.32f, s * 0.74f, s * 0.36f, s * 0.07f));
            c.DrawStyleBox(Box(GoldDeep, default, 0, 3), new Rect2(s * 0.26f, s * 0.81f, s * 0.48f, s * 0.09f));
            Diamond(c, new Vector2(s * 0.5f, s * 0.33f), s * 0.07f, GoldLight);
        };
    }

    /// Deck cases in two rows of five (Menu Lab pick 2026-11-16, Duel screen; LAN lobby 2026-11-19): names fit their
    /// cell, round arrows at the row ends, page dots and "1 - 10 OF 12 DECKS" 60 above `top`. `page` -1 opens on
    /// `current`'s page; `turn(p)` asks for page p; `pick` null = locked (READY). Returns the page shown.
    protected int DeckCases(Control host, List<Deck> list, Deck? current, float left, float right, float top, int page, Action<int> turn, Action<Deck>? pick)
    {
        const int perRow = 5, rows = 2, per = perRow * rows;
        int pages = Math.Max(1, (list.Count + per - 1) / per);
        page = Math.Clamp(current is { } cur && list.IndexOf(cur) is >= 0 and var ix && page < 0 ? ix / per : page, 0, pages - 1);
        int first = page * per, last = Math.Min(list.Count, first + per);
        if (list.Count > 0) Put(host, Lang.F("{0} - {1}  OF  {2} DECKS", first + 1, last, list.Count), Thin, 14, Graphite, new Vector2(left, top - 60), new Vector2(right - left, 22), HorizontalAlignment.Right);
        float arrowW = 56, cellW = (right - left - 2 * arrowW) / perRow, cw = Math.Min(118, cellW * 0.66f), ch = cw * 1.458f, rowH = ch + 80;
        for (int i = first; i < last; i++)
        {
            var d = list[i];
            int k = i - first;
            bool on = d == current;
            var cell = new Vector2(left + arrowW + k % perRow * cellW, top + k / perRow * rowH);
            var at = cell + new Vector2((cellW - cw) / 2, on ? -8 : 0);
            var box = new Control { MouseFilter = MouseFilterEnum.Ignore };
            // READY dims the other decks: faded as one picture, or the backs and shadow showed through the cover card (2026-11-30)
            if (pick == null && !on) { var grp = new CanvasGroup { SelfModulate = new Color(1, 1, 1, 0.45f) }; host.AddChild(grp); grp.AddChild(box); }
            else host.AddChild(box);
            for (int b = 2; b >= 1; b--)
            {
                var back = Pic(box, UI.Cosmetics.Back(P.Back, 256), at + new Vector2(b * cw * 0.05f, -b * cw * 0.04f), new Vector2(cw, ch));
                back.PivotOffset = new Vector2(cw, ch) / 2; back.Rotation = b * 0.04f;
            }
            if (d.CoverCard() >= 0) Card(box, Db.Get(d.CoverCard()), at + new Vector2(cw, ch) / 2, ch, -0.02f, on ? 1.3f : 0.6f).GetChildren().OfType<TextureRect>().Last().Material = UI.Cosmetics.RoundCard();
            int fs = 14;
            string nm = d.Name.ToUpperInvariant();
            while (fs > 11 && BodyBold.GetStringSize(nm, HorizontalAlignment.Left, -1, Z(fs)).X > cellW - 8) fs--;
            var name = Put(box, nm, BodyBold, fs, on ? GoldDeep : Ink, cell + new Vector2(4, ch + 18), new Vector2(cellW - 8, 24), HorizontalAlignment.Center);
            if (BodyBold.GetStringSize(nm, HorizontalAlignment.Left, -1, Z(fs)).X > cellW - 8) Lines(name, cellW - 8, 36);   // still too long: two lines
            else name.ClipText = true;
            Edged(name, Sheet, 7);   // it may lie on a painting
            if (on) Pip(box, cell + new Vector2(cellW / 2, ch + 56), 8);
            if (pick == null) continue;
            var hit = new Control { Position = cell, Size = new Vector2(cellW, ch + 50) };
            host.AddChild(hit);
            Click(hit, () => { UiSound(false); pick(d); });
        }
        float ay = top + (rows * rowH - 80) / 2;
        int shown = page;
        foreach (int dir in new[] { -1, 1 })
        {
            bool live = dir < 0 ? page > 0 : page < pages - 1;
            if (pages <= 1) break;
            var c = new Vector2(dir < 0 ? left + arrowW / 2 - 6 : right - arrowW / 2 + 6, ay);
            var p = new Panel { Position = c - new Vector2(24, 24), Size = new Vector2(48, 48) };
            p.AddThemeStyleboxOverride("panel", live ? Box(Ink, default, 0, 99, 10, new Color(0, 0, 0, 0.25f), new Vector2(0, 3)) : Box(new Color(0, 0, 0, 0.06f), default, 0, 99));
            host.AddChild(p);
            var l = Put(p, dir < 0 ? "‹" : "›", Title, 28, live ? GoldLight : Graphite * new Color(1, 1, 1, 0.35f), new Vector2(0, -6), new Vector2(48, 52), HorizontalAlignment.Center);
            l.VerticalAlignment = VerticalAlignment.Center;
            l.TextDirection = TextDirection.Ltr;
            if (live) Click(p, () => { UiSound(false); turn(shown + dir); });
        }
        if (pages > 1)
            for (int i = 0; i < pages; i++)
            {
                bool on = i == page;
                var c = new Vector2((left + right) / 2 + (i - (pages - 1) / 2f) * 24, top + rows * rowH - 6);
                var dot = new Panel { Position = c - new Vector2(on ? 13 : 4.5f, 4.5f), Size = new Vector2(on ? 26 : 9, 9), MouseFilter = MouseFilterEnum.Ignore };
                dot.AddThemeStyleboxOverride("panel", Box(on ? GoldDeep : Ink * new Color(1, 1, 1, 0.22f), default, 0, 99));
                host.AddChild(dot);
            }
        return page;
    }
}
