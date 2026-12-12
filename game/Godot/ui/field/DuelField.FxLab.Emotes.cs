using Godot;
using PoC.Engine;

namespace PoC.Game.UI;

/// FX Lab round "emotes" (2026-11-21): row 201 = the set wheel (scroll / Q-E spins between sets) followed by how the sent
/// face shows beside the profiles (glass / sticker / shard / bare / picker chip). Both sides send one so the rival's look is seen too.
/// Lab only: nothing is sent over LAN yet. Faces: the emote sets in res://assets/emotes/<set>/ (2026-11-28: Yugi 16,
/// Dark Magician Girl 20). A missing face falls back to card art.
public partial class DuelField
{
    /// Every face, set by set (id = path under assets/emotes), with what each one says.
    static readonly (string Card, string Say)[] EmStickers =
    {
        ("yugi/yugi_01", "Nice play!"), ("yugi/yugi_02", "Let's go!"), ("yugi/yugi_03", "So sad..."), ("yugi/yugi_04", "Yay!"),
        ("yugi/yugi_05", "Oh!"), ("yugi/yugi_06", "Heh, I see."), ("yugi/yugi_07", "You're done."), ("yugi/yugi_08", "Uh oh."),
        ("yugi/yugi_09", "???"), ("yugi/yugi_10", "Zzz..."), ("yugi/yugi_11", "Not yet!"), ("yugi/yugi_12", "Your move?"),
        ("yugi/yugi_13", "Hehe!"), ("yugi/yugi_14", "Grr..."), ("yugi/yugi_15", "Victory!"), ("yugi/yugi_16", "Hmph."),
        ("dmg/dmg_01", "Waaah!"), ("dmg/dmg_02", "Sniff..."), ("dmg/dmg_03", "Hahaha!"), ("dmg/dmg_04", "Amazing!"),
        ("dmg/dmg_05", "Heh heh."), ("dmg/dmg_06", "Hehe~"), ("dmg/dmg_07", "Love it!"), ("dmg/dmg_08", "Hmm..."),
        ("dmg/dmg_09", "Hmph!"), ("dmg/dmg_10", "Eek!"), ("dmg/dmg_11", "Sip..."), ("dmg/dmg_12", "Grr!"),
        ("dmg/dmg_13", "Yay!"), ("dmg/dmg_14", "Nya~"), ("dmg/dmg_15", "Nice play!"), ("dmg/dmg_16", "Meh."),
        ("dmg/dmg_17", "No way..."), ("dmg/dmg_18", "Hi!"), ("dmg/dmg_19", "Yes!"), ("dmg/dmg_20", "No!"),
    };

    /// A face sticker (null when the file is not there).
    static Texture2D? EmFace(string id)
    {
        var path = $"res://assets/emotes/{id}.png";
        return ResourceLoader.Exists(path) ? Tex(path) : null;
    }
    static bool IsFace(string id) => EmFace(id) != null;
    static readonly Color EmInk = new(0.03f, 0.032f, 0.045f, 0.95f), EmCream = new(1f, 0.95f, 0.84f), EmSilver = new(0.8f, 0.86f, 0.96f),
        EmViolet = new(0.72f, 0.58f, 1f), EmPaper = new(0.97f, 0.94f, 0.87f);
    static Color EmEdge(int side) => side == 0 ? RivalPanels.Gold : EmSilver;

    void EmoteRows(Action<string, string, (string, Func<Task>)[]> add)
    {
        const string G = "EMOTES · PICK ONE PER ROW";
        // the wheel is picked (sets, scroll / Q-E spins); each variant is how the sent face shows beside the profiles
        add(G, "201  Emotes (set wheel + how it shows)", new (string, Func<Task>)[]
        {
            ("A · glass bubble", () => EmSetWheelDemo(0)),
            ("B · die-cut sticker", () => EmSetWheelDemo(1)),
            ("C · rift shard", () => EmSetWheelDemo(2)),
            ("D · no bubble", () => EmSetWheelDemo(3)),
            ("E · picker chip", () => EmSetWheelDemo(4)),
        });
    }

    // ---------------------------------------------------------------- shared pieces

    static StyleBoxFlat EmBox(Color bg, Color edge, int radius, int border = 2, float shadow = 0.5f, int shadowSize = 14) => new()
    {
        BgColor = bg, BorderColor = edge,
        BorderWidthTop = border, BorderWidthBottom = border, BorderWidthLeft = border, BorderWidthRight = border,
        CornerRadiusTopLeft = radius, CornerRadiusTopRight = radius, CornerRadiusBottomLeft = radius, CornerRadiusBottomRight = radius,
        CornerDetail = 10, AntiAliasing = true, ShadowColor = new Color(0, 0, 0, shadow), ShadowSize = shadowSize, ShadowOffset = new Vector2(0, 4),
    };

    const string EmRoundFx = @"shader_type canvas_item;
uniform float r = 0.16;
void fragment() { vec2 p = abs(UV - 0.5) - 0.5 + r; float d = length(max(p, 0.0)) - r; COLOR = texture(TEXTURE, UV); COLOR.a *= smoothstep(0.006, -0.006, d); }";

    /// A face sticker as is (its own white die-cut edge), or card art with rounded corners when the face is missing.
    TextureRect EmArt(Control parent, string card, Rect2 r, float round = 0.16f)
    {
        var face = EmFace(card);
        return Tmp(new TextureRect
        {
            Texture = face ?? CardArt.Picture(CardDb.Shared.Named("Kuriboh")), ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
            StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered, Position = r.Position, Size = r.Size, MouseFilter = MouseFilterEnum.Ignore,
            TextureFilter = TextureFilterEnum.LinearWithMipmaps, Material = face == null ? Mat(EmRoundFx, ("r", round)) : null,
        }, parent);
    }

    /// A face standing on its own: a soft drop shadow (the same picture, dark and offset) under it.
    Control EmSticker(Control parent, string card, Vector2 at, float size)
    {
        var c = new Control { Position = at, Size = new Vector2(size, size), MouseFilter = MouseFilterEnum.Ignore };
        parent.AddChild(c);
        var sh = EmArt(c, card, new Rect2(new Vector2(3, 7), new Vector2(size, size)));
        sh.Modulate = new Color(0, 0, 0, 0.45f);
        EmArt(c, card, new Rect2(Vector2.Zero, new Vector2(size, size)));
        return c;
    }

    float EmTextW(string s, int size) => Cond.GetStringSize(s, HorizontalAlignment.Left, -1, size).X;

    /// Grows a piece in from its pivot (no overshoot), then after `life` s fades out in place, easing a little smaller.
    void EmPop(Control c, Vector2 pivot, double life, float tilt = 0)
    {
        c.PivotOffset = pivot; c.Scale = new Vector2(0.6f, 0.6f); c.Modulate = new Color(1, 1, 1, 0); c.Rotation = tilt * 1.6f;
        var tw = c.CreateTween().SetParallel();
        tw.TweenProperty(c, "scale", Vector2.One, 0.24).SetTrans(Tween.TransitionType.Cubic).SetEase(Tween.EaseType.Out);
        tw.TweenProperty(c, "rotation", tilt, 0.24).SetTrans(Tween.TransitionType.Cubic).SetEase(Tween.EaseType.Out);
        tw.TweenProperty(c, "modulate:a", 1f, 0.14);
        var o = c.CreateTween();
        o.TweenInterval(life);
        o.TweenProperty(c, "modulate:a", 0f, 0.3);
        o.Parallel().TweenProperty(c, "scale", new Vector2(0.92f, 0.92f), 0.3).SetEase(Tween.EaseType.In);
        o.TweenCallback(Callable.From(c.QueueFree));
    }

    /// Where a side's emote sits: yours to the right of your profile (past the chat button), the rival's to the left of theirs,
    /// centred on the box and kept on screen. Returns the top-left for a piece of size `s`, and the point (in the piece)
    /// its tail / pivot points from (the profile side).
    (Vector2 At, Vector2 Pivot) EmAnchor(int side, Vector2 s)
    {
        var p = profile[side];
        float y = Mathf.Clamp(p.Position.Y + (p.Size.Y - s.Y) / 2, 8, H - s.Y - 8);
        return side == 0
            ? (new Vector2(p.Position.X + p.Size.X + 14 + 60 + 24, y), new Vector2(-18, s.Y / 2))
            : (new Vector2(p.Position.X - 24 - s.X, y), new Vector2(s.X + 18, s.Y / 2));
    }

    /// The round chat button to the right of your profile: ink circle, a small cream speech glyph.
    Panel EmChatButton(bool tmp = true)
    {
        var p = profile[0];
        var b = (tmp ? TmpBox : (Func<Rect2, StyleBox, Panel>)((r, s) => Box(hud, r, s)))(new Rect2(p.Position + new Vector2(p.Size.X * p.Scale.X + 14, p.Size.Y * p.Scale.Y - 60), new Vector2(60, 60)), EmBox(EmInk, RivalPanels.Gold * new Color(1, 1, 1, 0.7f), 30));
        var g = new Panel { Position = new Vector2(16, 18), Size = new Vector2(28, 19), MouseFilter = MouseFilterEnum.Ignore };
        g.AddThemeStyleboxOverride("panel", EmBox(EmCream, EmCream, 7, 0, 0, 0));
        b.AddChild(g);
        b.AddChild(new Polygon2D { Polygon = new[] { new Vector2(20, 36), new Vector2(28, 36), new Vector2(18, 43) }, Color = EmCream });
        for (int i = 0; i < 3; i++) g.AddChild(new ColorRect { Position = new Vector2(6 + i * 6.5f, 8), Size = new Vector2(3, 3), Color = EmInk, MouseFilter = MouseFilterEnum.Ignore });
        FadeIn(b);
        return b;
    }

    void EmPress(Control b)
    {
        b.PivotOffset = b.Size / 2;
        var tw = b.CreateTween();
        tw.TweenProperty(b, "scale", new Vector2(0.88f, 0.88f), 0.07);
        tw.TweenProperty(b, "scale", Vector2.One, 0.18).SetTrans(Tween.TransitionType.Back).SetEase(Tween.EaseType.Out);
        Sfx("SE_DUEL_DECIDE");
    }

    // ---------------------------------------------------------------- how a sent face shows (the styles in row 201)

    /// One emote for a side in a style: a phrase (text) or a sticker (card, caption).
    void EmShow(int style, int side, string? text, (string Card, string Say)? sticker, double life = 2.4)
    {
        Sfx(side == 0 ? "SE_POPUP" : "SE_DUEL_SELECT");
        switch (style)
        {
            case 0: EmGlass(side, text, sticker, life); break;
            case 1: EmCard(side, text, sticker, life); break;
            case 2: EmShard(side, text, sticker, life); break;
            case 3: EmBare(side, text, sticker, life); break;
            default: EmChipShow(side, text, sticker, life); break;
        }
    }

    /// D: no bubble at all. The face stands on the field by itself, bobs once; a phrase is outlined text.
    Control EmBare(int side, string? text, (string Card, string Say)? st, double life)
    {
        var s = text != null ? new Vector2(EmTextW(text, 34) + 20, 50) : new Vector2(170, 170);
        var (at, pivot) = EmAnchor(side, s);
        var root = Tmp(new Control { Position = at, Size = s, MouseFilter = MouseFilterEnum.Ignore });
        if (text != null)
        {
            var l = Put(root, text, Cond, 34, EmCream, Vector2.Zero, s, HorizontalAlignment.Center);
            l.AddThemeColorOverride("font_outline_color", new Color(0, 0, 0, 0.9f));
            l.AddThemeConstantOverride("outline_size", 8);
        }
        else EmArt(root, st!.Value.Card, new Rect2(Vector2.Zero, s));
        EmPop(root, pivot, life);
        return root;
    }

    /// E: the emote shows as it looked on the wheel when you picked it: the hovered face (124 px at 1.2x) on its slice
    /// of the dark ring track, the gold lit disc and glow behind it, a thin gold rim like the ring's outer line.
    /// A phrase is the wheel's lit pill (ink, gold edge).
    void EmChipShow(int side, string? text, (string Card, string Say)? st, double life)
    {
        var edge = EmEdge(side);
        if (text != null)
        {
            var ps = new Vector2(196, 58);
            var (pat, ppivot) = EmAnchor(side, ps);
            var proot = Tmp(new Control { Position = pat, Size = ps, MouseFilter = MouseFilterEnum.Ignore });
            var ch = EmMakeChip(proot, ps / 2, text, null, ps);
            ch.Box.BorderColor = edge; ch.Box.BgColor = new Color(0.13f, 0.11f, 0.06f, 0.97f); ch.Box.ShadowColor = new Color(edge, 0.35f);
            EmPop(proot, ppivot, life);
            return;
        }
        var s = new Vector2(176, 176);
        var (at, pivot) = EmAnchor(side, s);
        var root = Tmp(new Control { Position = at, Size = s, MouseFilter = MouseFilterEnum.Ignore });
        var track = new Panel { Size = s, MouseFilter = MouseFilterEnum.Ignore };   // the ring track under the chip
        track.AddThemeStyleboxOverride("panel", EmBox(new Color(0.02f, 0.02f, 0.03f, 0.8f), new Color(edge, 0.25f), 88, 2, 0.5f, 14));
        root.AddChild(track);
        var lit = new Panel { Position = new Vector2(14, 14), Size = s - new Vector2(28, 28), MouseFilter = MouseFilterEnum.Ignore };   // the lit disc
        lit.AddThemeStyleboxOverride("panel", EmBox(new Color(edge, 0.22f), Colors.Transparent, 74, 0, 0, 0));
        var box = (StyleBoxFlat)lit.GetThemeStylebox("panel");
        box.ShadowColor = new Color(edge, 0.3f); box.ShadowSize = 26; box.ShadowOffset = Vector2.Zero;
        root.AddChild(lit);
        EmSticker(root, st!.Value.Card, (s - new Vector2(148, 148)) / 2, 148);
        EmPop(root, pivot, life);
    }

    void EmGlass(int side, string? text, (string Card, string Say)? st, double life)
    {
        var edge = EmEdge(side);
        var s = text != null ? new Vector2(EmTextW(text, 30) + 48, 60) : new Vector2(164, 164);
        var (at, pivot) = EmAnchor(side, s);
        var root = Tmp(new Control { Position = at, Size = s, MouseFilter = MouseFilterEnum.Ignore });
        // the tail first, under the bubble, on the edge facing the profile: filled like it, outlined on its two outer edges
        float ex = side == 0 ? 2 : s.X - 2, tip = side == 0 ? -16 : s.X + 16, my = s.Y / 2;
        var n = new Vector2(side == 0 ? 1 : -1, 0);   // inward
        var a = new Vector2(ex, my - 12); var b = new Vector2(ex, my + 12); var c = new Vector2(tip, my + 4);
        root.AddChild(new Polygon2D { Polygon = new[] { a, b, c }, Color = EmInk });
        root.AddChild(new Line2D { Points = new[] { a + n, c, b + n }, Width = 2, DefaultColor = edge * new Color(1, 1, 1, 0.75f), Antialiased = true, JointMode = Line2D.LineJointMode.Round });
        var body = new Panel { Size = s, MouseFilter = MouseFilterEnum.Ignore };
        body.AddThemeStyleboxOverride("panel", EmBox(EmInk, edge * new Color(1, 1, 1, 0.75f), 22));
        root.AddChild(body);
        root.AddChild(new Polygon2D { Polygon = new[] { a + n * 3 + new Vector2(0, 2), b + n * 3 - new Vector2(0, 2), c + n * 4 }, Color = EmInk });   // hides the border where the tail joins
        if (text != null) Put(body, text, Cond, 30, EmCream, new Vector2(0, 11), new Vector2(s.X, 40), HorizontalAlignment.Center);
        else
        {
            EmArt(body, st!.Value.Card, new Rect2(10, 10, 144, 144));
        }
        EmPop(root, pivot, life);
    }

    void EmCard(int side, string? text, (string Card, string Say)? st, double life)
    {
        var edge = side == 0 ? new Color(0.78f, 0.6f, 0.25f) : new Color(0.42f, 0.46f, 0.56f);
        float tilt = (side == 0 ? -1 : 1) * Mathf.DegToRad(text != null ? 3.5f : 6f);
        if (text != null)
        {
            var s = new Vector2(EmTextW(text, 30) + 64, 62);
            var (at, pivot) = EmAnchor(side, s);
            var plate = Tmp(new Panel { Position = at, Size = s, MouseFilter = MouseFilterEnum.Ignore });
            plate.AddThemeStyleboxOverride("panel", EmBox(EmPaper, new Color(0.1f, 0.09f, 0.08f), 8, 3, 0.55f, 16));
            var inner = new Panel { Position = new Vector2(6, 6), Size = s - new Vector2(12, 12), MouseFilter = MouseFilterEnum.Ignore };
            inner.AddThemeStyleboxOverride("panel", EmBox(Colors.Transparent, edge, 5, 1, 0, 0));
            plate.AddChild(inner);
            // a little card pip on the left, like a set symbol
            var pip = new Panel { Position = new Vector2(16, s.Y / 2 - 9), Size = new Vector2(13, 18), MouseFilter = MouseFilterEnum.Ignore };
            pip.AddThemeStyleboxOverride("panel", EmBox(edge, edge, 2, 0, 0, 0));
            plate.AddChild(pip);
            Put(plate, text, Cond, 30, new Color(0.08f, 0.07f, 0.07f), new Vector2(24, 11), new Vector2(s.X - 30, 40), HorizontalAlignment.Center);
            EmPop(plate, pivot, life, tilt);
        }
        else
        {
            // the face is the sticker: no frame, slapped on tilted with its shadow
            var s = new Vector2(190, 190);
            var (at, pivot) = EmAnchor(side, s);
            var card = Tmp(new Control { Position = at, Size = s, MouseFilter = MouseFilterEnum.Ignore });
            EmSticker(card, st!.Value.Card, Vector2.Zero, s.X);
            EmPop(card, pivot, life, tilt);
            // the slap: a quick ring of light where it lands
            After(0.12, () => EmRing(at + s / 2, edge.Lightened(0.4f), 120));
        }
    }

    /// A soft ring that grows and fades at a screen point.
    void EmRing(Vector2 at, Color c, float r)
    {
        var ring = Tmp(new Line2D { Width = 3, DefaultColor = c, Antialiased = true, Position = at });
        var pts = new Vector2[49];
        for (int i = 0; i < pts.Length; i++) pts[i] = Vector2.FromAngle(i * Mathf.Tau / 48) * r;
        ring.Points = pts;
        ring.Scale = new Vector2(0.5f, 0.5f);
        var tw = ring.CreateTween().SetParallel();
        tw.TweenProperty(ring, "scale", new Vector2(1.15f, 1.15f), 0.45).SetEase(Tween.EaseType.Out).SetTrans(Tween.TransitionType.Cubic);
        tw.TweenProperty(ring, "modulate:a", 0f, 0.45);
    }

    /// An irregular cut-glass outline in a w x h box (same cut each time for a side, so it reads as one style).
    static Vector2[] EmShardPts(float w, float h, int side)
    {
        var p = new[] { new Vector2(0, 0.22f), new Vector2(0.06f, 0), new Vector2(0.62f, 0.04f), new Vector2(0.97f, 0), new Vector2(1, 0.58f), new Vector2(0.94f, 1), new Vector2(0.3f, 0.96f), new Vector2(0.02f, 1) };
        return p.Select(v => new Vector2((side == 0 ? v.X : 1 - v.X) * w, v.Y * h)).ToArray();
    }

    void EmShard(int side, string? text, (string Card, string Say)? st, double life)
    {
        var glow = side == 0 ? new Color(1f, 0.86f, 0.55f) : EmViolet;
        var s = text != null ? new Vector2(EmTextW(text, 30) + 60, 62) : new Vector2(210, 96);
        // a face breaks out 92 px over the top edge: anchor the whole height so it stays on screen
        float up = text != null ? 0 : 92;
        var (at, pivot) = EmAnchor(side, s + new Vector2(0, up));
        at.Y += up; pivot.Y -= up;
        var root = Tmp(new Control { Position = at, Size = s, MouseFilter = MouseFilterEnum.Ignore });
        var pts = EmShardPts(s.X, s.Y, side);
        var closed = pts.Append(pts[0]).ToArray();
        root.AddChild(new Line2D { Points = closed, Width = 12, DefaultColor = new Color(glow, 0.16f), Antialiased = true, JointMode = Line2D.LineJointMode.Round });
        if (text != null)
        {
            root.AddChild(new Polygon2D { Polygon = pts, VertexColors = pts.Select(v => new Color(0.02f, 0.02f, 0.035f, 0.96f).Lerp(new Color(0.09f, 0.07f, 0.14f, 0.96f), v.Y / s.Y)).ToArray(), Antialiased = true });
            Put(root, text.ToUpperInvariant(), Cond, 28, EmSilver.Lerp(Colors.White, 0.4f), new Vector2(0, 12), new Vector2(s.X, 40), HorizontalAlignment.Center);
        }
        else
        {
            // a dark shard behind; the face breaks out of it, over the top edge
            root.AddChild(new Polygon2D { Polygon = pts, VertexColors = pts.Select(v => new Color(0.02f, 0.02f, 0.035f, 0.96f).Lerp(new Color(0.12f, 0.08f, 0.2f, 0.96f), v.Y / s.Y)).ToArray(), Antialiased = true });
        }
        root.AddChild(new Line2D { Points = closed, Width = 2, DefaultColor = glow, Antialiased = true, JointMode = Line2D.LineJointMode.Round });
        if (st != null) EmSticker(root, st.Value.Card, new Vector2(s.X / 2 - 74, -92), 148);
        // a glint that runs along the top edge once
        var glint = new Line2D { Points = new[] { pts[1], pts[2] }, Width = 3, DefaultColor = new Color(1, 1, 1, 0), Antialiased = true };
        root.AddChild(glint);
        var g = glint.CreateTween();
        g.TweenInterval(0.25);
        g.TweenProperty(glint, "default_color:a", 0.9f, 0.12);
        g.TweenProperty(glint, "default_color:a", 0f, 0.4);
        // it arrives cut loose: from the side, turning in, two splinters fly off
        EmPop(root, pivot, life, 0);
        root.Position += new Vector2(side == 0 ? -40 : 40, 0);
        root.CreateTween().TweenProperty(root, "position:x", at.X, 0.3).SetTrans(Tween.TransitionType.Expo).SetEase(Tween.EaseType.Out);
        for (int i = 0; i < 2; i++)
        {
            var sp = Tmp(new Polygon2D { Polygon = new[] { Vector2.Zero, new Vector2(10, 3), new Vector2(3, 12) }, Color = glow, Position = at + (side == 0 ? new Vector2(s.X, 8 + i * 30) : new Vector2(0, 8 + i * 30)) });
            var tw = sp.CreateTween().SetParallel();
            tw.TweenProperty(sp, "position", sp.Position + new Vector2((side == 0 ? 1 : -1) * (40 + i * 18), -18 + i * 30), 0.5).SetEase(Tween.EaseType.Out);
            tw.TweenProperty(sp, "rotation", 3f, 0.5);
            tw.TweenProperty(sp, "modulate:a", 0f, 0.5);
        }
    }

    // ---------------------------------------------------------------- the wheel (row 201)

    /// A chip on a picker: a phrase pill or a round sticker; `Lit` lights it as hovered.
    sealed class EmChip { public Panel P = null!; public StyleBoxFlat Box = null!; public string? Text; public (string Card, string Say)? Sticker; public bool Face; }

    EmChip EmMakeChip(Control parent, Vector2 center, string? text, (string Card, string Say)? st, Vector2 size, float round = 0.5f, int fontSize = 24)
    {
        bool face = text == null && IsFace(st!.Value.Card);
        var box = face ? EmBox(Colors.Transparent, Colors.Transparent, (int)(size.Y / 2), 0, 0, 0) : EmBox(EmInk, new Color(1, 1, 1, 0.16f), round < 0.5f ? 16 : (int)(size.Y / 2), 2, 0.45f, 10);
        var p = new Panel { Position = center - size / 2, Size = size, MouseFilter = MouseFilterEnum.Ignore, PivotOffset = size / 2 };
        p.AddThemeStyleboxOverride("panel", box);
        parent.AddChild(p);
        if (text != null) Put(p, text, Cond, fontSize, EmCream, new Vector2(0, size.Y / 2 - fontSize * 0.68f), new Vector2(size.X, fontSize * 1.35f), HorizontalAlignment.Center);
        else if (face) EmSticker(p, st!.Value.Card, Vector2.Zero, size.X);
        else EmArt(p, st!.Value.Card, new Rect2(5, 5, size.X - 10, size.Y - 10), round);
        return new EmChip { P = p, Box = box, Text = text, Sticker = st, Face = face };
    }

    void EmLit(EmChip c, bool on)
    {
        if (c.Face)   // a face: a soft gold disc behind it and a bigger pop
        {
            c.Box.BgColor = on ? new Color(RivalPanels.Gold, 0.22f) : Colors.Transparent;
            c.Box.ShadowColor = on ? new Color(RivalPanels.Gold, 0.3f) : Colors.Transparent; c.Box.ShadowSize = on ? 26 : 0; c.Box.ShadowOffset = Vector2.Zero;
            c.P.CreateTween().TweenProperty(c.P, "scale", on ? new Vector2(1.2f, 1.2f) : Vector2.One, 0.14).SetTrans(Tween.TransitionType.Cubic).SetEase(Tween.EaseType.Out);
            if (on) Sfx("SE_DUEL_SELECT");
            return;
        }
        c.Box.BorderColor = on ? RivalPanels.Gold : new Color(1, 1, 1, 0.16f);
        c.Box.BgColor = on ? new Color(0.13f, 0.11f, 0.06f, 0.97f) : EmInk;
        c.Box.ShadowColor = on ? new Color(RivalPanels.Gold, 0.35f) : new Color(0, 0, 0, 0.45f);
        c.P.CreateTween().TweenProperty(c.P, "scale", on ? new Vector2(1.1f, 1.1f) : Vector2.One, 0.12).SetTrans(Tween.TransitionType.Cubic).SetEase(Tween.EaseType.Out);
        if (on) Sfx("SE_DUEL_SELECT");
    }

    // ---------------------------------------------------------------- sets on the ring

    /// The wheel's pages: each set cut into pages of up to eight faces (indexes into EmStickers); the first face is the page icon.
    /// Yugi = 2 pages (0-15), Dark Magician Girl = 3 pages (16-35, the last one 4 faces).
    /// ponytail: every set is on the wheel; equipping sets from Cosmetics comes with the real (non-lab) emotes.
    static readonly int[][] EmSets = new[] { (0, 16), (16, 20) }
        .SelectMany(s => Enumerable.Range(s.Item1, s.Item2).Chunk(8)).ToArray();

    /// D (inner = false): hub shows the set icon + dots, the wheel spins a set out and the next in.
    /// E (inner = true): a thin inner ring of set icons round a small hub; hovering one swaps the outer faces.
    async Task EmSetWheelDemo(int style, bool inner = false)
    {
        var btn = EmChatButton();
        await Wait(0.6);
        EmPress(btn);
        var root = Tmp(new Control { Size = new Vector2(W, H), MouseFilter = MouseFilterEnum.Ignore });
        root.AddChild(new ColorRect { Size = new Vector2(W, H), Color = new Color(0, 0, 0, 0.55f), MouseFilter = MouseFilterEnum.Ignore });
        var c = new Vector2(W / 2, H / 2);
        float R = inner ? 330 : 300, chipS = inner ? 112 : 124, hubR = inner ? 70 : 92;
        Vector2[] Circle(float r) { var v = new Vector2[97]; for (int i = 0; i < v.Length; i++) v[i] = Vector2.FromAngle(i * Mathf.Tau / 96) * r; return v; }
        root.AddChild(new Line2D { Width = 60, DefaultColor = new Color(0.02f, 0.02f, 0.03f, 0.55f), Antialiased = true, Position = c, Points = Circle(R) });
        root.AddChild(new Line2D { Width = 1.5f, DefaultColor = new Color(RivalPanels.Gold, 0.25f), Antialiased = true, Position = c, Points = Circle(R * 1.11f) });
        if (inner) root.AddChild(new Line2D { Width = 88, DefaultColor = new Color(0.02f, 0.02f, 0.03f, 0.6f), Antialiased = true, Position = c, Points = Circle(172) });

        var hub = new Panel { Position = c - new Vector2(hubR, hubR), Size = new Vector2(hubR * 2, hubR * 2), MouseFilter = MouseFilterEnum.Ignore };
        hub.AddThemeStyleboxOverride("panel", EmBox(EmInk, new Color(1, 1, 1, 0.12f), (int)hubR, 2, 0.5f, 24));
        root.AddChild(hub);
        float iconS = inner ? 96 : 112;
        Control? icon = null;
        void Icon(int set)
        {
            icon?.QueueFree();
            icon = EmSticker(hub, EmStickers[EmSets[set][0]].Card, new Vector2(hubR - iconS / 2, inner ? hubR - iconS / 2 : 22), iconS);
            icon.PivotOffset = new Vector2(iconS / 2, iconS / 2);
        }
        // the dots under the icon (D only): the active one is a gold pill
        var dots = new List<Panel>();
        if (!inner)
            for (int i = 0; i < EmSets.Length; i++)
            {
                var d = new Panel { Size = new Vector2(10, 10), Position = new Vector2(hubR - 5 - (EmSets.Length - 1) * 10 + i * 20, 146), MouseFilter = MouseFilterEnum.Ignore };
                d.AddThemeStyleboxOverride("panel", EmBox(new Color(1, 1, 1, 0.3f), Colors.Transparent, 5, 0, 0, 0));
                hub.AddChild(d); dots.Add(d);
            }
        void Dots(int set)
        {
            for (int i = 0; i < dots.Count; i++)
            {
                var box = (StyleBoxFlat)dots[i].GetThemeStylebox("panel");
                box.BgColor = i == set ? RivalPanels.Gold : new Color(1, 1, 1, 0.3f);
                dots[i].CreateTween().TweenProperty(dots[i], "scale", i == set ? new Vector2(1.35f, 1.35f) : Vector2.One, 0.16);
                dots[i].PivotOffset = new Vector2(5, 5);
            }
        }

        // the set icons on the inner ring (E only)
        var setChips = new List<EmChip>();
        if (inner)
            for (int i = 0; i < EmSets.Length; i++)
            {
                var at = c + Vector2.FromAngle(-Mathf.Pi / 2 + i * Mathf.Tau / EmSets.Length) * 172;
                var ch = EmMakeChip(root, at, null, EmStickers[EmSets[i][0]], new Vector2(70, 70));
                ch.P.Modulate = new Color(1, 1, 1, 0.55f);
                setChips.Add(ch);
            }

        var arcR = inner ? 238f : 106f;
        var arc = new Line2D { Width = 5, DefaultColor = RivalPanels.Gold, Antialiased = true, Position = c, BeginCapMode = Line2D.LineCapMode.Round, EndCapMode = Line2D.LineCapMode.Round, Modulate = new Color(1, 1, 1, 0) };
        var ap = new Vector2[13];
        for (int i = 0; i < ap.Length; i++) ap[i] = Vector2.FromAngle(Mathf.DegToRad(-20 + i * 40f / 12)) * arcR;
        arc.Points = ap;
        root.AddChild(arc);

        int n = 8;   // faces on the current page
        float Ang(int i) => -Mathf.Pi / 2 + i * Mathf.Tau / n;
        void Orbit(Tween tw, Panel p, float from, float to, double dur, float rFrom, float rTo) =>
            tw.TweenMethod(Callable.From<float>(k => p.Position = c + Vector2.FromAngle(Mathf.Lerp(from, to, k)) * Mathf.Lerp(rFrom, rTo, k) - p.Size / 2), 0f, 1f, dur)
              .SetTrans(Tween.TransitionType.Cubic).SetEase(Tween.EaseType.Out);

        var chips = new List<EmChip>();
        int cur = -1;
        // swap the ring to `set`; dir +1 spins clockwise (scroll down / E), -1 the other way
        void Fill(int set, int dir)
        {
            bool first = cur < 0;
            float step = Mathf.Tau / n * dir;
            for (int i = 0; i < chips.Count; i++)
            {
                var p = chips[i].P; float a0 = Ang(i);
                var tw = p.CreateTween().SetParallel();
                tw.TweenMethod(Callable.From<float>(k => p.Position = c + Vector2.FromAngle(a0 + step * k) * R - p.Size / 2), 0f, 1f, 0.18);
                tw.TweenProperty(p, "modulate:a", 0f, 0.15);
                tw.Chain().TweenCallback(Callable.From(p.QueueFree));
            }
            chips = new List<EmChip>();
            n = EmSets[set].Length;
            for (int i = 0; i < n; i++)
            {
                var ch = EmMakeChip(root, c, null, EmStickers[EmSets[set][i]], new Vector2(chipS, chipS));
                chips.Add(ch);
                ch.P.Modulate = new Color(1, 1, 1, 0); ch.P.Scale = new Vector2(0.7f, 0.7f);
                double d = (first ? 0 : 0.08) + i * 0.02;
                var tw = ch.P.CreateTween().SetParallel();
                Orbit(tw, ch.P, Ang(i) - (first ? 0 : step), Ang(i), 0.28, first ? R / 2 : R, R);
                tw.TweenProperty(ch.P, "scale", Vector2.One, 0.28).SetDelay(d);
                tw.TweenProperty(ch.P, "modulate:a", 1f, 0.15).SetDelay(d);
            }
            if (!first)
            {
                Sfx("SE_DUEL_SELECT");
                if (!inner)   // the hub icon turns over like a card
                {
                    var flip = icon!.CreateTween();
                    flip.TweenProperty(icon, "scale:x", 0f, 0.09);
                    flip.TweenCallback(Callable.From(() => { Icon(set); icon!.Scale = new Vector2(0, 1); icon.CreateTween().TweenProperty(icon, "scale:x", 1f, 0.12).SetTrans(Tween.TransitionType.Cubic).SetEase(Tween.EaseType.Out); }));
                }
                else Icon(set);
            }
            else Icon(set);
            Dots(set);
            for (int i = 0; i < setChips.Count; i++)
            {
                if (i == cur && i != set) EmLit(setChips[i], false);
                setChips[i].P.Modulate = new Color(1, 1, 1, i == set ? 1 : 0.55f);
            }
            if (inner && !first) EmLit(setChips[set], true);
            arc.Modulate = new Color(1, 1, 1, 0);
            cur = set;
        }

        EmChip? lit = null;
        async Task Hover(int i)
        {
            if (lit != null) EmLit(lit, false);
            lit = chips[i]; EmLit(lit, true);
            arc.Modulate = Colors.White;
            arc.CreateTween().TweenProperty(arc, "rotation", Ang(i), 0.16).SetTrans(Tween.TransitionType.Cubic).SetEase(Tween.EaseType.Out);
            await Wait(0.5);
        }
        async Task Swap(int set, int dir)
        {
            if (lit != null) { EmLit(lit, false); lit = null; }
            Fill(set, dir);
            await Wait(0.75);
        }

        Fill(0, 1);
        FadeIn(root, 0.15f);
        await Wait(0.45);
        await Hover(0); await Hover(3);
        if (!inner)
        {
            await Swap(1, 1); await Hover(2);   // scroll down
            await Swap(2, 1);                   // scroll down
            await Swap(1, -1); await Hover(5);  // scroll back up
        }
        else
        {
            await Swap(1, 1); await Hover(4);   // cursor dips onto the second set icon, then back out
            await Swap(3, -1); await Hover(6);
        }
        Sfx("SE_DUEL_DECIDE");
        var send = lit!;
        send.P.CreateTween().TweenProperty(send.P, "scale", new Vector2(0.9f, 0.9f), 0.06);
        await Wait(0.08);
        // the wheel settles away: shrinks a touch toward the centre as it fades
        root.PivotOffset = c;
        var shut = root.CreateTween().SetParallel();
        shut.TweenProperty(root, "modulate:a", 0f, 0.2);
        shut.TweenProperty(root, "scale", new Vector2(0.94f, 0.94f), 0.2).SetTrans(Tween.TransitionType.Cubic).SetEase(Tween.EaseType.Out);
        EmShow(style, 0, null, send.Sticker);
        await Wait(1.6);
        EmShow(style, 1, null, EmStickers[20]);   // the rival answers with a Dark Magician Girl face
        await Wait(3.0);
    }
}
