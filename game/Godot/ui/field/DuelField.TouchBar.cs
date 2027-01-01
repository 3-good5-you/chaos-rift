using Godot;
using PoC.Engine;

namespace PoC.Game.UI;

/// Touch (Android, 2026-12-06; D2 2026-12-10 round 3): a tapped card shows one picture tile per thing it can do, the card
/// drawn as the action leaves it: face-up upright = summon, face-down sideways = set, face-up in a gold glow with a spark
/// = an effect (numbered when there are several), plus a ✕ tile to change your mind. A small caption under each says it
/// in words. The default (first) tile is gold-edged; only a tile plays (no second tap on the card, 2.6.4). A pile with actions gets ACTIONS +
/// VIEW ALL tiles. The row sits above a hand card, beside a card on the table, never over the card info drawer.
public partial class DuelField
{
    Control? touchBar;
    string touchBarKey = "";
    int barTouch = -1;   // the touch that opened the tiles
    int barDismissed = -1;   // the card whose tiles ✕ / Back put away (until the finger picks another card)
    const float TBarH = 84, TBarGap = 12;   // 84 canvas units = 48dp on a phone (TouchInput: 720 tall)
    const float TileW = 124, TileH = 178, TileArt = 132;   // a tile: picture area on top, caption under it

    sealed record TItem(string Text, Action Do, Act? Kind = null, int Fx = 0);

    /// Shows the tiles for `uid` (or hides them with uid < 0). Called from UpdateActionChip every frame; rebuilt only on change.
    void TouchBar(int uid, List<TItem>? items)
    {
        if (uid == barDismissed) { uid = -1; items = null; }
        string key = items == null || uid < 0 ? "" : uid + ":" + string.Join("|", items.Select(i => i.Text));
        if (key == touchBarKey) { if (touchBar != null) PlaceTouchBar(uid); return; }
        touchBarKey = key;
        touchBar?.QueueFree();
        touchBar = null;
        if (key == "") return;
        touchBar = new Control { MouseFilter = MouseFilterEnum.Ignore, ZIndex = 5 };
        barTouch = TouchInput.Touches;
        hud.AddChild(touchBar);
        var d = views[uid].Card.Data;
        var all = items!.Append(new TItem("CANCEL", () => DismissBar(uid))).ToList();
        int fxCount = all.Count(i => i.Kind == Act.Activate && i.Fx > 0);
        float x = 0;
        for (int k = 0; k < all.Count; k++)
        {
            var it = all[k];
            Tile(touchBar, it, d, new Vector2(x, 0), k == 0, fxCount > 1 ? it.Fx : 0);
            x += TileW + TBarGap;
        }
        touchBar.Size = new Vector2(x - TBarGap, TileH);
        // a dark glass plate behind the row: the tiles alone are see-through over the table
        var plate = Box(touchBar, new Rect2(-10, -10, touchBar.Size.X + 20, TileH + 20), Glass(RivalPanels.Gold * new Color(1, 1, 1, 0.6f), 0.25f));
        touchBar.MoveChild(plate, 0);
        PlaceTouchBar(uid);
    }

    void DismissBar(int uid)
    {
        if (dropUid == uid) { EndDrop(false); return; }
        barDismissed = uid;
        Sfx("SE_DUEL_CANCEL");
    }

    /// One tile: the card as the action leaves it, and its caption.
    void Tile(Control parent, TItem it, CardData d, Vector2 at, bool main, int fxNo)
    {
        var t = new Panel { Position = at, Size = new Vector2(TileW, TileH), PivotOffset = new Vector2(TileW, TileH) / 2, MouseFilter = MouseFilterEnum.Stop };
        var edge = main ? RivalPanels.Gold : new Color(1, 1, 1, 0.18f);
        t.AddThemeStyleboxOverride("panel", Pill(new Color(0.03f, 0.032f, 0.045f, 0.9f), edge, 14, 0, main ? new Color(RivalPanels.Gold, 0.45f) : null, main ? 14 : 0, main ? 3 : 1));
        parent.AddChild(t);
        var c = new Vector2(TileW / 2, TileArt / 2 + 6);   // the picture's centre
        const float ch = 112, cw = ch / 1.458f;
        TextureRect Card(Texture2D tex, bool sideways)
        {
            var r = new TextureRect { Texture = tex, ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize, StretchMode = TextureRect.StretchModeEnum.Scale, Size = new Vector2(cw, ch),
                Position = c - new Vector2(cw, ch) / 2, PivotOffset = new Vector2(cw, ch) / 2, Rotation = sideways ? Mathf.Pi / 2 : 0, MouseFilter = MouseFilterEnum.Ignore };
            t.AddChild(r);
            return r;
        }
        void Face(bool sideways)
        {
            var r = Card(CardArt.Small(d), sideways);
            CardArt.LargeAsync(d, tex => { if (IsInstanceValid(r)) r.Texture = tex; });   // HD on a phone: small art looks soft
        }
        switch (it.Kind)
        {
            case Act.Summon or Act.Special or Act.FlipSummon: Face(false); break;
            case Act.Set: Card(backs[0], true); break;                       // face-down Defense
            case Act.SetSpell: Card(backs[0], false); break;                 // face-down in the Spell & Trap Zone
            case Act.ChangePos: Face(!views.Values.Any(v => v.Card.Data == d && v.S.Def && v.S.Loc == Loc.Monster)); break;   // the position it turns to
            case Act.Attack: Face(false); break;   // the card and its caption are enough (user, D3)
            case Act.Activate:
                // an effect / an activation: the card in a gold glow, a spark on its corner (numbered when it has several)
                var glow = new Panel { Size = new Vector2(cw + 20, ch + 20), Position = c - new Vector2(cw + 20, ch + 20) / 2, MouseFilter = MouseFilterEnum.Ignore };
                glow.AddThemeStyleboxOverride("panel", Pill(new Color(RivalPanels.Gold, 0.12f), new Color(RivalPanels.Gold, 0.5f), 10, 0, new Color(RivalPanels.Gold, 0.55f), 16, 1));
                t.AddChild(glow);
                Face(false);
                Spark(t, c + new Vector2(cw / 2 - 2, -ch / 2 + 4), fxNo, false);
                break;
            case null when it.Text == "CANCEL":
                foreach (var a in new[] { Mathf.Pi / 4, -Mathf.Pi / 4 })
                    t.AddChild(new ColorRect { Size = new Vector2(64, 8), Position = c - new Vector2(32, 4), PivotOffset = new Vector2(32, 4), Rotation = a, Color = new Color(1, 1, 1, 0.75f), MouseFilter = MouseFilterEnum.Ignore });
                break;
        }
        // caption: the action's own words, small; long effect names shrink, then wrap onto two lines
        bool words = it.Kind == null && it.Text != "CANCEL";   // a pile's ACTIONS / VIEW ALL: words fill the tile
        var box = words ? new Vector2(TileW - 12, TileH) : new Vector2(TileW - 8, TileH - TileArt - 4);
        var cap = Put(t, it.Text, Cond, 17, main ? RivalPanels.Gold : new Color(1, 1, 1, 0.85f), words ? new Vector2(6, 0) : new Vector2(4, TileArt + 2), box, HorizontalAlignment.Center);
        cap.VerticalAlignment = VerticalAlignment.Center;
        FitWrap(cap, box, words ? 24 : 17, 15);   // Put grew the label to one line's width: fit to the tile's box
        t.MouseEntered += () => t.CreateTween().TweenProperty(t, "scale", new Vector2(1.05f, 1.05f), 0.1);
        t.MouseExited += () => t.CreateTween().TweenProperty(t, "scale", Vector2.One, 0.1);
        // Not by the touch that opened the tiles: on narrow screens they open right under the finger still on the card, and
        // lifting it played one (2026-12-27).
        t.GuiInput += e => { if (e is InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Left } && barTouch != TouchInput.Touches) { UiSound("decide"); it.Do(); } };
    }

    /// The effect mark: a gold four-point spark (a sword-red one for ATTACK), with the effect's number on it when there are several.
    void Spark(Control parent, Vector2 at, int n, bool attack)
    {
        var col = attack ? new Color(1f, 0.45f, 0.3f) : RivalPanels.Gold;
        // a sparkle: a superellipse with smooth inward-curved sides and sharp tips, 64 points, antialiased (8 points looked jagged)
        static float Curve(float v) => Mathf.Sign(v) * Mathf.Pow(Mathf.Abs(v), 2.6f);
        var pts = new Vector2[64];
        for (int i = 0; i < 64; i++) { float t = i * Mathf.Tau / 64; pts[i] = new Vector2(Curve(Mathf.Cos(t)), Curve(Mathf.Sin(t))) * 22; }
        parent.AddChild(new Polygon2D { Polygon = pts.Select(p => p * 1.18f).ToArray(), Color = new Color(0, 0, 0, 0.6f), Position = at, Antialiased = true });
        parent.AddChild(new Polygon2D { Polygon = pts, Color = col, Position = at, Antialiased = true });
        if (n > 0) Put(parent, n.ToString(), Impact, 18, Colors.Black, at - new Vector2(12, 12), new Vector2(24, 24), HorizontalAlignment.Center);
    }

    static readonly Color AttackRed = new(1f, 0.32f, 0.24f);

    // ---------------------------------------------------------------- attacking (D3)

    /// Touch: choosing what to attack. One red-edged band: "CHOOSE A TARGET", then its buttons as segments of the band
    /// itself (DIRECT ATTACK in gold when legal, ✕ at the rounded end), split by thin lines. The targets glow red as on PC.
    /// Back / ✕ cancels. The drawer closes: the targets are the point.
    void AttackBand(int uid, int direct)
    {
        Drawer(false);
        const float bh = TBarH + 8, dw = 230, xw = 96;
        int r = (int)(bh / 2);
        string text = "CHOOSE A TARGET";
        float tw = Math.Max(Shaped(text, Cond, 28) + 64, 260), w = tw + (direct >= 0 ? dw : 0) + xw;
        sheet = Box(hud, new Rect2(W / 2 - w / 2, H * 0.62f, w, bh), Pill(new Color(0.03f, 0.03f, 0.05f, 0.92f), AttackRed, r, 0, new Color(AttackRed, 0.35f), 14, 3));
        sheet.MouseFilter = MouseFilterEnum.Stop;
        sheet.ClipContents = true;
        var cap = Put(sheet, text, Cond, 28, Colors.White, new Vector2(16, 0), new Vector2(tw - 16, bh), HorizontalAlignment.Center);
        cap.VerticalAlignment = VerticalAlignment.Center;
        sheetChips.Clear(); sheetCards.Clear(); sheetLabels.Clear();
        float x = tw;
        if (direct >= 0) { Segment("DIRECT ATTACK", x, dw, true, false, () => Answer(direct)); x += dw; }
        Segment("✕", x, xw, false, true, CancelAttack);
        sheetLabels[^1] = "CANCEL";   // its name for the selftest and --chip

        // A button that is a slice of the band: no box of its own, a divider on its left, the band's round end if last.
        void Segment(string label, float sx, float sw, bool gold, bool last, Action press)
        {
            var seg = new Panel { Position = new Vector2(sx, 0), Size = new Vector2(sw, bh), MouseFilter = MouseFilterEnum.Stop };
            var st = new StyleBoxFlat { BgColor = gold ? RivalPanels.Gold : new Color(1, 1, 1, 0) };
            if (last) { st.CornerRadiusTopRight = st.CornerRadiusBottomRight = r; }
            seg.AddThemeStyleboxOverride("panel", st);
            sheet!.AddChild(seg);
            seg.AddChild(new ColorRect { Size = new Vector2(2, bh), Color = new Color(AttackRed, 0.6f), MouseFilter = MouseFilterEnum.Ignore });
            var l = Put(seg, label, label == "✕" ? Impact : Cond, label == "✕" ? 34 : 26, gold ? Colors.Black : Colors.White, Vector2.Zero, new Vector2(sw - (last ? 8 : 0), bh), HorizontalAlignment.Center);
            l.VerticalAlignment = VerticalAlignment.Center;
            var idle = st.BgColor;
            seg.MouseEntered += () => st.BgColor = gold ? idle.Lightened(0.15f) : new Color(1, 1, 1, 0.1f);
            seg.MouseExited += () => st.BgColor = idle;
            seg.GuiInput += e => { if (e is InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Left }) { UiSound("decide"); press(); } };
            sheetChips.Add(press); sheetLabels.Add(label);
        }
        FadeIn(sheet, 0.2f, new Vector2(0, 20));
    }

    void PlaceTouchBar(int uid)
    {
        // A hand card: the row stands on its top edge. A card on the table: beside it (right, or left past the screen's
        // middle), level with it. Kept on screen, never over the card info drawer.
        var t = views[uid].Root.GlobalTransform;
        float l = float.MaxValue, r = float.MinValue, top = float.MaxValue;
        foreach (var c in CardCorners) { var p = cam.UnprojectPosition(t * c); l = Math.Min(l, p.X); r = Math.Max(r, p.X); top = Math.Min(top, p.Y); }
        var sz = touchBar!.Size;
        // a hand card or a dropped one: the row above it; a card on the table: beside it
        var at = uid == dropUid || views[uid].S.Loc == Loc.Hand ? new Vector2((l + r) / 2 - sz.X / 2, top - 22 - sz.Y)
            : new Vector2((l + r) / 2 < W * 0.6f ? r + 18 : l - 18 - sz.X, top);
        float minX = drawerIn ? detail.Position.X + detail.Size.X + 12 : 10;
        float maxX = Phone ? phaseCircle.Position.X - 12 : W - 10;   // never over the phase circle either
        touchBar.Position = new Vector2(Mathf.Clamp(at.X, minX, maxX - sz.X), Mathf.Clamp(at.Y, 10, H - sz.Y - 10));
    }

    /// While a finger is on the bar the card under it must not take the hover (the bar would move away).
    bool OverTouchBar(Vector2 m) => touchBar != null && touchBar.Visible && touchBar.GetGlobalRect().HasPoint(m);

    /// The tiles for the hovered card: its actions, or a pile's ACTIONS / VIEW ALL. Null = no tiles.
    List<TItem>? TouchItems(int uid)
    {
        var v = views[uid];
        if (acts.TryGetValue(uid, out var l) && v.S.Loc is Loc.Hand or Loc.Monster or Loc.Spell or Loc.Field)
            return l.Select((a, k) =>
            {
                var o = a.Index >= 0 ? ask!.Options[a.Index] : null;
                // an attacker with nobody to hit but the player: the tile says so (tapping it attacks at once, BeginAttack)
                bool onlyDirect = a.Index < 0 && ask!.Options.Where(x => x.Act == Act.Attack && x.Card?.Uid == uid).All(x => x.Target == null);
                return new TItem(onlyDirect ? "DIRECT ATTACK" : a.Name, () => { actSel[uid] = k; bool drop = dropUid == uid; CardLeft(uid); if (drop) EndDrop(true); },
                    o?.Act ?? Act.Attack, o != null ? PoC.Engine.Duel.FxOf(o) : 0);
            }).ToList();
        if (pileActs.ContainsKey((v.S.Side, v.S.Loc)) && PileTop(v.S.Side, v.S.Loc) == v)
        {
            var key = (v.S.Side, v.S.Loc);
            var items = new List<TItem> { new("ACTIONS", () => { pileLook.Remove(key); CardLeft(uid); }) };
            if (Lookable(v.S)) items.Add(new("VIEW ALL", () => { pileLook.Add(key); CardLeft(uid); }));
            return items;
        }
        return null;
    }
}
