using Godot;
using PoC.Engine;

namespace PoC.Game.UI;

/// 2D overlay: card details (left), profiles + LP and the phase steps (right), prompts, toasts, banners.
public partial class DuelField
{
    Control hud = null!;
    TextureRect detailArt = null!;
    CardData? detailFor;
    Label detailName = null!, detailType = null!, detailStars = null!, detailStats = null!, detailDesc = null!, detailHint = null!;
    RichTextLabel detailRich = null!;   // the text as shown, keywords marked; detailDesc stays (invisible) as the measure
    readonly Panel[] profile = new Panel[2];
    readonly Label[] lpText = new Label[2];
    readonly ColorRect[] lpFill = new ColorRect[2], lpTrail = new ColorRect[2];
    const float ProfW = 380, ProfH = 150, DetailW = 380;
    // Phone (D1, 2026-12-10): the profile is a compact LP chip in a screen corner
    static float BarW => Phone ? ChipW - ChipH - 20 : 212;
    const float ChipW = 290, ChipH = 84;
    /// Phone layout (TouchInput.Phone, Android 2026-12-06): profiles drawn smaller, the card picture beside its name
    /// instead of above it, so the text gets the room and a bigger size.
    static bool Phone => TouchInput.Phone;
    static float ArtW => Phone ? 132 : DetailW - 40;
    static float ArtTop => Phone ? 58 : 20;   // phone: the name runs across the top, the picture under it
    static float ArtBottom => ArtTop + ArtW * 1.458f + 12;
    static float TextX => Phone ? 20 + ArtW + 14 : 20;
    static float TextY => Phone ? ArtTop - 40 : ArtBottom;
    float DetailMax => Phone ? H - 28 : H - ProfH - 72;   // phone: the drawer may run the full height
    ShaderMaterial vignette = null!;
    Panel detail = null!;
    ColorRect detailRule = null!;
    Panel toast = null!;
    Label toastText = null!, toastSub = null!;
    Control promptChips = null!;
    int promptToken, toastToken;

    static StyleBoxFlat Glass(Color edge, float glow = 0) => new()
    {
        BgColor = new Color(0.025f, 0.028f, 0.04f, 0.8f), BorderColor = edge,
        BorderWidthTop = 2, BorderWidthBottom = 1, BorderWidthLeft = 1, BorderWidthRight = 1,
        CornerRadiusTopLeft = 18, CornerRadiusTopRight = 18, CornerRadiusBottomLeft = 18, CornerRadiusBottomRight = 18,
        CornerDetail = 8, AntiAliasing = true,
        ShadowColor = glow > 0 ? new Color(edge, glow) : new Color(0, 0, 0, 0.45f), ShadowSize = glow > 0 ? 22 : 18,
    };

    Panel Box(Control parent, Rect2 r, StyleBox style)
    {
        var p = new Panel { Position = r.Position, Size = r.Size, MouseFilter = MouseFilterEnum.Ignore };
        p.AddThemeStyleboxOverride("panel", style);
        parent.AddChild(p);
        return p;
    }

    Label Put(Control parent, string text, Font f, int size, Color c, Vector2 pos, Vector2 box, HorizontalAlignment align = HorizontalAlignment.Left, int outline = 0)
    {
        var l = Text(text, f, size, c, outline, new Color(0, 0, 0, 0.85f));
        l.Position = pos; l.Size = box; l.HorizontalAlignment = align;
        l.SetMeta("box", box.X);   // the label grows to a long text's width; FitText shrinks it back into this
        parent.AddChild(l);
        return l;
    }

    /// The HUD, a piece per step (Prep), hidden until the duel opens.
    IEnumerable<int> HudSteps()
    {
        hud = new Control { Size = new Vector2(W, H), MouseFilter = MouseFilterEnum.Ignore, ZIndex = 10, Visible = false };
        AddChild(hud);
        vignette = Mat(@"shader_type canvas_item;
uniform vec4 col : source_color = vec4(1.0, 0.1, 0.05, 1.0);
uniform float amount = 0.0;
void fragment() { float r = length((UV - 0.5) * vec2(1.6, 1.0)); COLOR = vec4(col.rgb, smoothstep(0.45, 1.0, r) * amount); }");
        hud.AddChild(new ColorRect { Size = new Vector2(W, H), Material = vignette, MouseFilter = MouseFilterEnum.Ignore });

        yield return 0;
        BuildDetail();
        yield return 0;
        float m = Phone ? 14 : 24;
        if (Phone)
        {
            profile[1] = Profile(1, new Vector2(W - ChipW - m, m));
            yield return 0;
            profile[0] = Profile(0, new Vector2(m, H - ChipH - m));
        }
        else
        {
            profile[1] = Profile(1, new Vector2(W - ProfW - m, m));
            yield return 0;
            profile[0] = Profile(0, new Vector2(m, H - ProfH - m));
        }
        yield return 0;
        BuildPhase();
        BuildPrompt();
    }

    // ---- card details (left)

    void BuildDetail()
    {
        // no drop shadow: ClipContents cuts the panel's own shadow at its rectangle, which showed as square corners
        // round the rounded border (2026-12-10)
        var glass = Glass(RivalPanels.Gold * new Color(1, 1, 1, 0.45f));
        glass.ShadowSize = 0;
        detail = Box(hud, new Rect2(Phone ? 14 : 24, Phone ? 14 : 24, DetailW, 200), glass);
        detail.ClipContents = true;
        float artW = ArtW, w = DetailW - 20 - TextX;
        detailArt = new TextureRect { ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize, Position = new Vector2(20, ArtTop), Size = new Vector2(artW, artW * 1.458f), StretchMode = TextureRect.StretchModeEnum.Scale, TextureFilter = TextureFilterEnum.LinearWithMipmaps };
        detail.AddChild(detailArt);
        float y = TextY, x = TextX;
        detailName = Put(detail, "", Cond, 32, Colors.White, Phone ? new Vector2(20, 12) : new Vector2(x, y), new Vector2(DetailW - 40, 40));
        detailName.ClipText = true;
        detailType = Put(detail, "", Ui, 17, RivalPanels.Gold, new Vector2(x, y + 40), new Vector2(w, 24));
        detailStars = Put(detail, "", Ui, 18, new Color(1f, 0.7f, 0.25f), new Vector2(x, y + 64), new Vector2(w, 24));
        detailStats = Put(detail, "", Impact, Phone ? 25 : 30, Colors.White, new Vector2(x, y + 88), new Vector2(w, 40), outline: 6);
        // drawn by a rich label on top, so ATK and DEF can each take their own colour (the Label keeps the layout)
        detailStats.SelfModulate = Colors.Transparent;
        detailStatsRich = new RichTextLabel { BbcodeEnabled = true, ScrollActive = false, AutowrapMode = TextServer.AutowrapMode.Off, MouseFilter = MouseFilterEnum.Ignore,
            Position = detailStats.Position, Size = new Vector2(w, 40) };
        detailStatsRich.AddThemeFontOverride("normal_font", Impact); detailStatsRich.AddThemeFontSizeOverride("normal_font_size", Phone ? 25 : 30);
        detailStatsRich.AddThemeConstantOverride("outline_size", 6); detailStatsRich.AddThemeColorOverride("font_outline_color", new Color(0, 0, 0, 0.85f));
        detail.AddChild(detailStatsRich);
        detailRule = new ColorRect { Position = new Vector2(20, y + 132), Size = new Vector2(DetailW - 40, 1), Color = RivalPanels.Gold * new Color(1, 1, 1, 0.4f) };
        detail.AddChild(detailRule);
        detailDesc = Put(detail, "", Ui, 17, new Color(1, 1, 1, 0.82f), new Vector2(20, y + 142), new Vector2(DetailW - 40, 40));
        detailDesc.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        detailDesc.SelfModulate = Colors.Transparent;
        detailRich = new RichTextLabel { BbcodeEnabled = true, ScrollActive = false, MouseFilter = MouseFilterEnum.Ignore };
        // a text too long at the smallest readable size scrolls: the wheel, or a finger dragged over it
        detailRich.GuiInput += e =>
        {
            // the info slid in under the finger that is still tapping its card: the tap is the card's
            if (TouchInput.On && !TouchInput.Dragging && infoTouch == TouchInput.Touches && e is InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Left } tap)
            { _UnhandledInput(new InputEventMouseButton { ButtonIndex = MouseButton.Left, Pressed = true, Position = tap.GlobalPosition, GlobalPosition = tap.GlobalPosition }); return; }
            if (!detailRich.ScrollActive) return;
            var bar = detailRich.GetVScrollBar();
            if (e is InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.WheelUp or MouseButton.WheelDown } wb) { bar.Value += wb.ButtonIndex == MouseButton.WheelDown ? 40 : -40; detailRich.AcceptEvent(); }
            else if (e is InputEventMouseMotion { ButtonMask: MouseButtonMask.Left } mm) { bar.Value -= mm.Relative.Y; detailRich.AcceptEvent(); }
        };
        // one font for normal and bold: the marks are colour only, so the lines break where the measured Label's do
        detailRich.AddThemeFontOverride("normal_font", Ui); detailRich.AddThemeFontOverride("bold_font", Ui);
        detailRich.AddThemeColorOverride("default_color", new Color(1, 1, 1, 0.82f));
        detailRich.AddThemeConstantOverride("line_separation", 3);
        detail.AddChild(detailRich);
        detailHint = Put(detail, "", Cond, 24, new Color(1, 1, 1, 0.25f), Vector2.Zero, Vector2.Zero);
        detail.Modulate = new Color(1, 1, 1, 0);
        if (Phone) { detail.ZIndex = 5; detail.Position = new Vector2(DrawerOut, detail.Position.Y); }
    }

    // Phone (D1): the card info is a drawer. It slides in from the left when your finger lands on a card and back
    // out when it lands on nothing (Hover), so the board gets the whole screen the rest of the time. The duel's own
    // focus (a rival's summon) only refreshes it: it never opens by itself.
    float DrawerOut => -DetailW - 40;
    bool drawerIn;
    int infoTouch = -1;   // the touch that opened the card info on a card
    void Drawer(bool open)
    {
        if (!Phone || drawerIn == open) return;
        drawerIn = open;
        CreateTween().TweenProperty(detail, "position:x", open ? 14f : DrawerOut, open ? 0.22 : 0.18)
            .SetTrans(Tween.TransitionType.Cubic).SetEase(open ? Tween.EaseType.Out : Tween.EaseType.In);
    }

    Card? detailCard;
    Tween? detailFade;

    /// Card info away (a click on empty table, 2026-12-11): the phone drawer slides out, the PC panel fades until the next card.
    void DetailAway()
    {
        if (Phone) { Drawer(false); return; }
        if (detail.Modulate.A <= 0.01f) return;
        detailFade?.Kill();
        (detailFade = CreateTween()).TweenProperty(detail, "modulate:a", 0f, 0.15);
    }
    RichTextLabel detailStatsRich = null!;

    void SetStats(string text, Color atk, Color def, string atkText, string defText)
    {
        detailStats.Text = text;
        // shrinks to its box: Arabic "هجوم ... دفاع ..." ran past the phone panel's edge
        int fs = Phone ? 25 : 30;
        while (fs > 15 && Shaped(text, Impact, fs) > detailStatsRich.Size.X) fs--;
        detailStatsRich.AddThemeFontSizeOverride("normal_font_size", fs);
        detailStatsRich.Text = text.Length == 0 ? "" : $"[color=#{atk.ToHtml(false)}]{Lang.Tr("ATK")} {atkText}[/color]{(Phone ? "  " : "    ")}[color=#{def.ToHtml(false)}]{Lang.Tr("DEF")} {defText}[/color]";
    }

    static Color StatColor(int now, int printed) => now > printed ? new Color(0.55f, 1f, 0.55f) : now < printed ? new Color(1f, 0.55f, 0.5f) : Colors.White;

    /// The preview shows a face-up monster's current ATK/DEF (boosted green, weakened red), not just its printed ones
    /// (playtest 2026-11-20: the small number on the field card was hard to read). Kept current as the duel plays (Play).
    void DetailStats(Card c)
    {
        var d = c.AsMonster ?? c.Data;
        // what the field shows now (the duel itself can be a few steps ahead of the animations)
        var st = shownCards != null && c.Uid >= 0 && c.Uid < shownCards.Length ? shownCards[c.Uid] : StateOf(c);   // Uid -1: a sandbox search preview
        if (st.Loc != Loc.Monster || !st.Up)
        {
            SetStats($"{Lang.Tr("ATK")} {d.AtkText}    {Lang.Tr("DEF")} {d.DefText}", Colors.White, Colors.White, d.AtkText, d.DefText);
            return;
        }
        int atk = st.Atk, def = st.Df;
        SetStats($"{Lang.Tr("ATK")} {atk}    {Lang.Tr("DEF")} {def}", StatColor(atk, Math.Max(0, d.Atk)), StatColor(def, Math.Max(0, d.Def)), $"{atk}", $"{def}");
    }

    void Focus(Card? c)
    {
        if (c == null) return;
        var d = c.Data;
        detailHint.Visible = false;
        detailFor = d;   // a later hover wins over a picture still decoding
        detailCard = c;
        CardArt.LargeAsync(d, t => { if (detailFor == d && IsInstanceValid(detailArt)) detailArt.Texture = t; });
        detailName.Text = d.Name;
        // A Trap Special Summoned as a monster (Cyber Shadow Gardna, Metal Reflect Slime): its monster stats while it is one
        // (2.5.2 review: the panel showed no ATK/DEF for it).
        if ((c.AsMonster ?? d) is { IsMonster: true } md)
        {
            detailType.Text = $"{Lang.Tr(md.Attribute)}  ·  {Lang.Tr(md.Race).ToUpperInvariant()} / {Lang.Tr(md.Frame).ToUpperInvariant()}";
            detailStars.Text = new string('★', Math.Max(0, md.Level));
            DetailStats(c);
        }
        else
        {
            detailType.Text = $"{Lang.Tr(d.Kind.ToString()).ToUpperInvariant()}  ·  {Lang.Tr(d.Frame).ToUpperInvariant()}";
            detailStars.Text = "";
            SetStats("", Colors.White, Colors.White, "", "");
        }
        // A kept coin's two lines and a borrowed name / copied effect are laid out apart (DuelField.Marks.cs).
        DetailExtraClear();
        detailDesc.Text = DetailText(c);
        // Monster stats take three lines; spells/traps move the rule and text up. The panel fits its content.
        float y = TextY;
        // a Trap that is a monster now (Metal Reflect Slime) shows monster stats: room for them too (2026-12-17 report: its text sat on ATK/DEF)
        float statsEnd = (c.AsMonster ?? d).IsMonster ? y + 132 : y + 74;
        if (Phone) statsEnd = Math.Max(statsEnd, ArtBottom);   // the picture is beside the text
        float ruleY = statsEnd + BorrowRows(c, statsEnd - 2);
        detailRule.Position = new Vector2(20, ruleY);
        detailDesc.Position = new Vector2(20, ruleY + 10);
        // Long official texts shrink to fit above your profile instead of running off the panel; long names shrink too.
        FitText(detailName, 32);
        if (Phone) TypeLine();   // beside the picture: half the width
        float room = DetailMax - (ruleY + 10) - 22;
        var font = detailDesc.GetThemeFont("font");
        int fs = Phone ? 21 : 17, fsMin = Phone ? 18 : 15;   // never smaller than this: past it the text scrolls
        float Need(int size) => font.GetMultilineStringSize(detailDesc.Text, HorizontalAlignment.Left, DetailW - 40, size).Y * 1.4f + CoinNeed(c, size);   // label lines sit looser than the font measures
        while (fs > fsMin && Need(fs) > room) fs--;
        detailDesc.AddThemeFontSizeOverride("font_size", fs);
        float descH = Math.Min(room, Need(fs)), coinH = CoinNeed(c, fs);
        detailDesc.Size = new Vector2(DetailW - 40, descH - coinH);
        detailRich.Text = LabText.Card(detailDesc.Text);
        // the box itself, not detailDesc.Size: a wrapping Label grows to its whole text, so a long one ran off the panel
        detailRich.Position = detailDesc.Position; detailRich.Size = new Vector2(DetailW - 40, descH - coinH);
        detailRich.AddThemeFontSizeOverride("normal_font_size", fs); detailRich.AddThemeFontSizeOverride("bold_font_size", fs);
        // scrolls when the text is still taller than its box at the smallest readable size
        bool scrolls = Need(fs) > room;
        detailRich.ScrollActive = scrolls;
        detailRich.MouseFilter = scrolls ? MouseFilterEnum.Stop : MouseFilterEnum.Ignore;
        detailRich.GetVScrollBar().Value = 0;
        CoinRows(c, ruleY + 10 + descH - coinH, fs);
        float h = Math.Min(DetailMax, ruleY + 10 + descH + 22);
        if (detail.Modulate.A < 0.99f) { detailFade?.Kill(); detail.Size = new Vector2(DetailW, h); (detailFade = CreateTween()).TweenProperty(detail, "modulate:a", 1f, 0.2); }
        else CreateTween().TweenProperty(detail, "size:y", h, 0.2).SetTrans(Tween.TransitionType.Cubic).SetEase(Tween.EaseType.Out);
        detailArt.Modulate = new Color(1, 1, 1, 0.3f);
        CreateTween().TweenProperty(detailArt, "modulate:a", 1f, 0.18);
    }

    // ---- profiles + LP (right)

    Panel Profile(int side, Vector2 at)
    {
        var c = side == 0 ? Pm.You : Pm.Them;
        var p = Box(hud, new Rect2(at, Phone ? new Vector2(ChipW, ChipH) : new Vector2(ProfW, ProfH)), Glass(c * new Color(1, 1, 1, 0.4f)));
        // The round picture in its icon frame: yours as equipped, the rival's (a face crop of the portrait) in the classic one.
        var framed = Cosmetics.Framed(side == 0 ? Settings.Avatar : Lan.On ? Lan.TheirAvatar : null, side == 0 ? Session.Profile.Frame : Lan.On ? Lan.TheirFrame : Shop.DefaultFrame, Phone ? ChipH : ProfH);
        framed.Position = new Vector2(2, 0);
        if (side == 1 && !Lan.On && Watch is not { Rival: null })   // a LAN replay: no rival portrait
        {
            var pic = (TextureRect)framed.GetChild(1);
            var t = RivalPanels.Portrait(Rival);
            pic.Texture = t; pic.StretchMode = TextureRect.StretchModeEnum.Scale;
            pic.Material = Mat(@"shader_type canvas_item;
uniform vec4 region;
void fragment() {
  float m = 1.0 - smoothstep(0.49, 0.5, length(UV - 0.5));
  vec4 c = texture(TEXTURE, region.xy + UV * region.zw);
  COLOR = vec4(c.rgb, c.a * m);
}", ("region", RivalPanels.Face(Rival)));
        }
        p.AddChild(framed);
        if (Phone) { ChipBody(p, side, c); return p; }

        float x = 150;
        Put(p, side == 0 ? Settings.PlayerName.ToUpperInvariant() : ThemName, Impact, 34, c, new Vector2(x, 12), new Vector2(ProfW - x - 16, 44), outline: 6);
        // the label takes the room left of the LP number (wide enough for "نقاط الحياة"), shrinking only if it must
        float room = ProfW - 18 - Impact.GetStringSize("8000", HorizontalAlignment.Left, -1, 56).X - 16 - (x + 2);
        int ls = 22;
        while (ls > 14 && Cond.GetStringSize(Lang.Tr("LP"), HorizontalAlignment.Left, -1, ls).X > room) ls--;
        Put(p, "LP", Cond, ls, RivalPanels.Gold, new Vector2(x + 2, 80 + (22 - ls) * 0.5f), new Vector2(room, 28));
        lpText[side] = Put(p, "8000", Impact, 56, Colors.White, new Vector2(x + 20, 44), new Vector2(ProfW - x - 38, 74), HorizontalAlignment.Right, 8);
        LpBar(p, side, c, new Vector2(x, 122), 12);
        return p;
    }

    void LpBar(Panel p, int side, Color c, Vector2 at, int h)
    {
        int r = h / 2;
        var bar = Box(p, new Rect2(at, new Vector2(BarW, h)), new StyleBoxFlat { BgColor = new Color(0.1f, 0.1f, 0.13f, 1), CornerRadiusTopLeft = r, CornerRadiusTopRight = r, CornerRadiusBottomLeft = r, CornerRadiusBottomRight = r });
        bar.ClipChildren = ClipChildrenMode.AndDraw;
        lpTrail[side] = new ColorRect { Size = new Vector2(BarW, 12), Color = new Color(1f, 0.95f, 0.85f, 0.9f), MouseFilter = MouseFilterEnum.Ignore };
        lpFill[side] = new ColorRect
        {
            Size = new Vector2(BarW, 12), MouseFilter = MouseFilterEnum.Ignore,
            Material = Mat(@"shader_type canvas_item;
uniform vec4 col : source_color;
void fragment() { vec3 c = mix(col.rgb * 0.7, col.rgb * 1.25, UV.x) + vec3(0.25) * smoothstep(0.5, 0.0, UV.y); COLOR = vec4(c, 1.0); }", ("col", c)),
        };
        bar.AddChild(lpTrail[side]); bar.AddChild(lpFill[side]);
    }

    /// Phone LP chip: name over the LP number, the bar along the bottom (all sizes 15 u or more).
    void ChipBody(Panel p, int side, Color c)
    {
        float x = ChipH + 8, w = ChipW - x - 12;
        var name = Put(p, side == 0 ? Settings.PlayerName.ToUpperInvariant() : ThemName, Impact, 20, c, new Vector2(x, 5), new Vector2(w * 0.55f, 28), outline: 4);
        FitText(name, 20, 15);
        Put(p, "LP", Cond, 16, RivalPanels.Gold, new Vector2(x, 36), new Vector2(40, 22));
        lpText[side] = Put(p, "8000", Impact, 44, Colors.White, new Vector2(x, 4), new Vector2(w, 56), HorizontalAlignment.Right, 7);
        LpBar(p, side, c, new Vector2(x, 64), 10);
    }

    void SetLp(int side, int lp, bool anim)
    {
        lpText[side].Text = lp.ToString();
        float w = BarW * Math.Clamp(lp / 8000f, 0f, 1f);
        lpFill[side].Size = new Vector2(w, 12);
        if (!anim) lpTrail[side].Size = new Vector2(w, 12);
    }

    void LpHit(int side, int from, int to, bool direct = false)
    {
        Cue(to > from ? "lp_up" : side == 0 ? (direct ? "lp_down_you_direct" : "lp_down_you") : "lp_down_them");
        float w = BarW * Math.Clamp(to / 8000f, 0f, 1f);
        var tw = CreateTween();
        tw.TweenMethod(Callable.From<int>(x => lpText[side].Text = x.ToString()), from, to, 0.7).SetDelay(0.1);
        CreateTween().TweenProperty(lpFill[side], "size:x", w, 0.3).SetTrans(Tween.TransitionType.Cubic).SetEase(Tween.EaseType.Out);
        CreateTween().TweenProperty(lpTrail[side], "size:x", w, 0.6).SetDelay(0.55).SetTrans(Tween.TransitionType.Cubic).SetEase(Tween.EaseType.InOut);
        bool gain = to > from;
        var col = gain ? new Color(0.5f, 1f, 0.6f) : new Color(1f, 0.38f, 0.3f);
        var ps = profile[side].Size;
        var at = profile[side].Position + new Vector2(side == 0 ? ps.X + 150 : ps.X - 120, side == 0 ? ps.Y / 2 : ps.Y + 30);
        var l = Put(hud, (gain ? "+" : "−") + Math.Abs(to - from), Impact, 64, col, at - new Vector2(150, 40), new Vector2(300, 80), HorizontalAlignment.Center, 10);
        l.PivotOffset = new Vector2(150, 40);
        l.Scale = new Vector2(1.5f, 1.5f);
        var ft = CreateTween().SetParallel();
        ft.TweenProperty(l, "scale", Vector2.One, 0.3).SetTrans(Tween.TransitionType.Back).SetEase(Tween.EaseType.Out);
        ft.TweenProperty(l, "position:y", l.Position.Y + (side == 0 ? -70 : 60), 1.2).SetTrans(Tween.TransitionType.Cubic).SetEase(Tween.EaseType.Out);
        ft.TweenProperty(l, "modulate:a", 0f, 0.5).SetDelay(0.8);
        ft.Chain().TweenCallback(Callable.From(l.QueueFree));
        // Panel jolt, and a red edge pulse when you are hit.
        var home = profile[side].Position;
        var jt = CreateTween();
        for (int i = 0; i < 5; i++) jt.TweenProperty(profile[side], "position", home + new Vector2(i % 2 == 0 ? 8 : -8, 0) * (1 - i / 5f), 0.04);
        jt.TweenProperty(profile[side], "position", home, 0.04);
        if (side == 0 && !gain)
        {
            var vt = CreateTween();
            vt.TweenMethod(Callable.From<float>(a => vignette.SetShaderParameter("amount", a)), 0f, 0.6f, 0.08);
            vt.TweenMethod(Callable.From<float>(a => vignette.SetShaderParameter("amount", a)), 0.6f, 0f, 0.8);
        }
    }

    // ---- prompts, chain toast, banner

    void BuildPrompt()
    {

        toast = Box(hud, new Rect2(W / 2 - 330, 24, 660, 66), Glass(RivalPanels.Gold * new Color(1, 1, 1, 0.6f)));
        toast.Modulate = new Color(1, 1, 1, 0);
        toastText = Put(toast, "", Cond, 28, Colors.White, new Vector2(24, 14), new Vector2(480, 40));
        toastText.ClipText = true;
        toastSub = Put(toast, "", Impact, 28, RivalPanels.Gold, new Vector2(456, 12), new Vector2(180, 40), HorizontalAlignment.Right);
    }

    static string What(Ev? e) => e?.Kind switch
    {
        EvKind.Summoned => "THE SUMMON",
        EvKind.AttackDeclared => "THE ATTACK",
        EvKind.Activated => e.Card?.Name.ToUpperInvariant() ?? "THE ACTIVATION",
        EvKind.Set => "THE SET",
        EvKind.Destroyed => "THE DESTRUCTION",
        EvKind.Damage => "THE DAMAGE",
        EvKind.MainStart => "MAIN PHASE",
        EvKind.BattleStart => "BATTLE PHASE",
        EvKind.EndPhase => "END PHASE",
        EvKind.Standby => "STANDBY PHASE",
        EvKind.Drew => "THE DRAW",
        _ => "THIS",
    };

    /// Cards shown to both players for a moment (discards, reveals): a row of faces under a title.
    void ShowCards(string title, List<Card> cards, double secs)
    {
        const float cw = 120, ch = 175, gap = 12;
        int n = Math.Min(cards.Count, 8);
        float w = Math.Max(420, n * (cw + gap) + 36 - gap), h = ch + 82;
        var p = Box(hud, new Rect2(W / 2 - w / 2, H * 0.4f - h / 2, w, h), Glass(RivalPanels.Gold * new Color(1, 1, 1, 0.8f), 0.25f));
        Put(p, title, Cond, 24, Colors.White, new Vector2(16, 12), new Vector2(w - 32, 32), HorizontalAlignment.Center);
        float x0 = w / 2 - (n * (cw + gap) - gap) / 2;
        for (int i = 0; i < n; i++)
            p.AddChild(new TextureRect { Texture = CardArt.Small(cards[i].Data), ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize, StretchMode = TextureRect.StretchModeEnum.Scale, Size = new Vector2(cw, ch), Position = new Vector2(x0 + i * (cw + gap), 58), MouseFilter = MouseFilterEnum.Ignore });
        p.Modulate = new Color(1, 1, 1, 0);
        var tw = CreateTween();
        tw.TweenProperty(p, "modulate:a", 1f, 0.2);
        tw.TweenInterval(secs);
        tw.TweenProperty(p, "modulate:a", 0f, 0.3);
        tw.TweenCallback(Callable.From(p.QueueFree));
    }

    /// A text's width as a label shapes it (joined Arabic letters measure wrong with GetStringSize).
    static float Shaped(string text, Font f, int size)
    {
        var tl = new TextLine();
        tl.AddString(Lang.Tr(text), f, size, Lang.Code);
        return tl.GetSize().X;
    }

    /// Shrinks a one-line label's font until its text fits its width (long card names, long prompts).
    /// Phone: the type line beside the picture shrinks to 15 at the least, then breaks onto a second line
    /// ("LUZ · LANZADOR DE CONJUROS / NORMAL"); the stars and ATK/DEF move down under it.
    void TypeLine()
    {
        FitText(detailType, 17, 15);
        var f = detailType.GetThemeFont("font");
        float box = (float)detailType.GetMeta("box");   // a Label grows to its text: measure against the box
        string t = Lang.Tr(detailType.Text);
        bool two = f.GetStringSize(t, HorizontalAlignment.Left, -1, 15).X > box;
        if (two)
        {
            // break by hand at the last space that still fits (the Label's autowrap kept one line here)
            var words = t.Split(' ');
            int k = words.Length - 1;
            while (k > 1 && f.GetStringSize(string.Join(' ', words[..k]), HorizontalAlignment.Left, -1, 15).X > box) k--;
            detailType.Text = string.Join(' ', words[..k]).TrimEnd(' ', '·') + "\n" + string.Join(' ', words[k..]).TrimStart(' ', '·');
        }
        detailType.Size = new Vector2(box, two ? 44 : 24);
        float y = TextY + 64 + (two ? 20 : 0);
        detailStars.Position = new Vector2(detailStars.Position.X, y);
        detailStats.Position = detailStatsRich.Position = new Vector2(detailStats.Position.X, y + 24);
    }

    static void FitText(Label l, int max, int min = 16)
    {
        var f = l.GetThemeFont("font");
        float w = l.HasMeta("box") ? (float)l.GetMeta("box") : l.Size.X;
        int size = max;
        while (size > min && f.GetStringSize(Lang.Tr(l.Text), HorizontalAlignment.Left, -1, size).X > w) size--;
        l.AddThemeFontSizeOverride("font_size", size);
        l.Size = new Vector2(w, l.Size.Y);   // back to its box (centred text centres again)
    }

    async void Toast(string text, string sub)
    {
        int token = ++toastToken;
        toastText.Text = text.ToUpperInvariant();
        FitText(toastText, 28);
        toastSub.Text = sub;
        toast.Position = new Vector2(toast.Position.X, 4);
        var tw = CreateTween().SetParallel();
        tw.TweenProperty(toast, "modulate:a", 1f, 0.2);
        tw.TweenProperty(toast, "position:y", 24f, 0.25).SetTrans(Tween.TransitionType.Cubic).SetEase(Tween.EaseType.Out);
        await Wait(1.6);
        if (token == toastToken) CreateTween().TweenProperty(toast, "modulate:a", 0f, 0.3);
    }

    /// Turn / result banner: a slanted band sweeping across the middle of the screen.
    async Task Banner(string text, Color color, string sub)
    {
        var band = new ColorRect
        {
            Size = new Vector2(W + 400, 190), Position = new Vector2(-200, H / 2 - 95), MouseFilter = MouseFilterEnum.Ignore, Rotation = -0.035f, PivotOffset = new Vector2((W + 400) / 2, 95),
            Material = Mat(@"shader_type canvas_item;
uniform vec4 col : source_color;
uniform float t = 0.0;
void fragment() {
  float edge = smoothstep(0.0, 0.25, UV.x) * smoothstep(1.0, 0.75, UV.x);
  float lines = exp(-abs(UV.y - 0.03) * 200.0) + exp(-abs(UV.y - 0.97) * 200.0);
  float sweep = exp(-pow((UV.x - t) * 6.0, 2.0)) * 0.35;
  vec3 c = mix(vec3(0.02, 0.02, 0.03), col.rgb * 0.35, 0.5 - abs(UV.y - 0.5)) + col.rgb * (lines + sweep);
  COLOR = vec4(c, (0.82 + lines) * edge);
}", ("col", color)),
        };
        band.Scale = new Vector2(1, 0);
        var l = Put(band, text, Impact, 104, color, new Vector2(-260, 18), new Vector2(W + 400, 130), HorizontalAlignment.Center, 14);
        var s = Put(band, sub, Cond, 26, new Color(1, 1, 1, 0.7f), new Vector2(0, 140), new Vector2(W + 400, 32), HorizontalAlignment.Center);
        hud.AddChild(band);
        var m = (ShaderMaterial)band.Material;
        var tw = CreateTween().SetParallel();
        tw.TweenProperty(band, "scale:y", 1f, 0.22).SetTrans(Tween.TransitionType.Expo).SetEase(Tween.EaseType.Out);
        tw.TweenProperty(l, "position:x", 0f, 0.45).SetTrans(Tween.TransitionType.Expo).SetEase(Tween.EaseType.Out);
        tw.TweenMethod(Callable.From<float>(x => m.SetShaderParameter("t", x)), -0.2f, 1.2f, 1.1);
        tw.Chain().TweenInterval(0.45);
        tw.Chain().TweenProperty(band, "scale:y", 0f, 0.2).SetTrans(Tween.TransitionType.Expo).SetEase(Tween.EaseType.In);
        tw.Parallel().TweenProperty(l, "position:x", 260f, 0.2).SetTrans(Tween.TransitionType.Expo).SetEase(Tween.EaseType.In);
        tw.Chain().TweenCallback(Callable.From(band.QueueFree));
        await Wait(1.4);
    }
}
