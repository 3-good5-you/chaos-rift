using Godot;
using PoC.Engine;

namespace PoC.Game.UI;

/// Side deck on a phone (PLAN_ANDROID_SCREENS §3.9, round 1, one layout): the PC screen without the preview column,
/// in the locked deck builder's parts. Light side: SIDE DECK, then MAIN DECK and FUSION DECK as PC zones of small cards
/// (they shrink until both fit; past 34 u the side swipes). Dark side: the match so far, how to swap, the SIDE DECK
/// zone with its 15 slots, UNDO SWAPS + START DUEL n. Tap a card: it lifts and only the cards it can trade with stay
/// bright on the other side; tap one of them = the two swap (they fly). HOLD any card = its sheet (large card, text).
/// The swap rules, the animation and the LAN hand-off are the PC's. Dev: the PC's `--demo --state=picked|swapped`, `--state=sheet`.
public partial class SideDeck
{
    Vector2 sideTile;
    Vector2 TileOf(bool side) => side && sideTile != default ? sideTile : tile;

    void PhoneBuild()
    {
        Rift(0.62f, 0.6f);
        Put(this, "SIDE DECK", Title, 44, Ink, new Vector2(M + 4, 26));
        float lw = 0.6f * W - M - 30;
        // UNDO SWAPS up here, beside the title (in the foot beside START DUEL neither fit in Spanish)
        float uw = Math.Min(360, lw - Title.GetStringSize(Lang.Tr("SIDE DECK"), HorizontalAlignment.Left, -1, Z(44)).X - 40);
        PButton(this, new Rect2(M + lw - uw, 24, uw, CH), "UNDO SWAPS", true, Reset);

        // light: Main + Fusion, one card size that fits both
        var r = new Rect2(M, 108, lw, H - 108 - 14);
        var content = TouchScroll(this, r, out _);
        const float hdr = 40, after = 12;
        int mainN = Math.Max(deck.Main.Count, DeckRules.MinMain), exN = Math.Max(deck.Extra.Count, 1);
        int cols = 10;
        float mw, mh;
        for (; ; cols++)
        {
            mw = (lw - (cols - 1) * Gap) / cols; mh = mw * 1.458f;
            int rows = (mainN + cols - 1) / cols + (exN + cols - 1) / cols;
            if (2 * (hdr + after) + rows * (mh + Gap) + 20 <= r.Size.Y || (lw - cols * Gap) / (cols + 1) < 34) break;
        }
        tile = new Vector2(mw, mh);
        mainCols = cols;
        float y = 0;
        mainHost = PZone(content, "MAIN DECK", $"{deck.Main.Count}", Ink, 0, ref y, lw, (mainN + cols - 1) / cols, tile);
        fusionHost = PZone(content, "FUSION DECK", $"{deck.Extra.Count}", Violet, 0, ref y, lw, (exN + cols - 1) / cols, tile);
        content.CustomMinimumSize = new Vector2(lw, y);

        // dark: the match, the hint, the Side Deck, the foot
        float x0 = CrackX(H * 0.5f) + 50, w = W - M - x0, by = H - M - CH;
        var (won, lost, them) = Lan.On ? (Lan.Wins, Lan.Losses, Lan.TheirName) : (Session.MatchWins, Session.MatchLosses, Session.Rival.Name.ToUpperInvariant());
        Fit(this, $"{Settings.PlayerName.ToUpperInvariant()}   {Ltr($"{won} – {lost}")}   {them}", Title, 24, 15, Silver, new Rect2(x0, 26, w, 36)).HorizontalAlignment = HorizontalAlignment.Left;
        Put(this, "BEST OF 3", Title, 15, Mist, new Vector2(x0, 66));
        // how to swap: one paragraph, wrapped; the Side Deck starts under it
        string how = Lang.Tr("Tap a card, then one on the other side: they swap.") + " " + Lang.Tr("Hold a card to read it.");
        float hh = Body.GetMultilineStringSize(how, HorizontalAlignment.Left, w, Z(17)).Y;
        // wrap set before the size: a label made one-line first keeps its one-line width
        var hint = new Label { AutowrapMode = TextServer.AutowrapMode.WordSmart, Text = how, Position = new Vector2(x0, 94), Size = new Vector2(w, hh + 4), MouseFilter = MouseFilterEnum.Ignore };
        hint.AddThemeFontOverride("font", Body); hint.AddThemeFontSizeOverride("font_size", Z(17)); hint.AddThemeColorOverride("font_color", Mist);
        AddChild(hint);
        float sy = 94 + hh + 18, room = by - 16 - sy - hdr - after;
        int sc = 5;
        float sw, sh;
        for (; ; sc++)
        {
            sw = (w - (sc - 1) * Gap) / sc; sh = sw * 1.458f;
            if ((DeckRules.MaxSide + sc - 1) / sc * (sh + Gap) <= room || sw < 40) break;
        }
        sideTile = new Vector2(sw, sh);
        sideCols = sc;
        sideHost = PZone(this, "SIDE DECK", $"{deck.Side.Count} / {DeckRules.MaxSide}", Teal, x0, ref sy, w, (DeckRules.MaxSide + sc - 1) / sc, sideTile);
        if (Lan.On) waiting = Fit(this, "", Title, 17, 15, Mist, new Rect2(x0, by - 40, w, 28));
        startBtn = PButton(this, new Rect2(x0, by, w, CH), Lang.F("START DUEL {0}", won + lost + 1), false, Next, main: true);
        Render();
        if (Demo.Arg("state") == "sheet") PSheet(Db.Get(deck.Main[0]));   // dev: the hold sheet
    }

    /// A zone as in the deck builder: pip, name, count, tinted rule; returns the host its cards go in.
    Control PZone(Control host, string name, string count, Color tint, float x, ref float y, float w, int rows, Vector2 size)
    {
        Pip(host, new Vector2(x + 6, y + 12), 9);
        Put(host, name, Title, 18, tint, new Vector2(x + 22, y));
        Put(host, Ltr(count), Title, 18, (host.HasMeta("dark") || host == this ? Silver : Graphite) * new Color(1, 1, 1, 0.85f), new Vector2(x + 22 + Title.GetStringSize(Lang.Tr(name), HorizontalAlignment.Left, -1, Z(18)).X + 24, y));
        Hair(host, new Vector2(x, y + 32), w, tint * new Color(1, 1, 1, 0.35f));
        // room above the first row: a picked card lifts 20 u
        var h = new Control { Position = new Vector2(x, y + 40 + 8), MouseFilter = MouseFilterEnum.Ignore };
        host.AddChild(h);
        y += 48 + rows * (size.Y + Gap) + 12;
        return h;
    }

    /// HOLD a card: the card large and its text (nothing to change here: swaps are taps).
    void PSheet(CardData d)
    {
        var panel = BottomSheet(d.Name.ToUpperInvariant(), H - 40);
        float pw = panel.Size.X, ch = Math.Min(panel.Size.Y - 110 - 50, 470), cw = ch * 0.686f;
        Card(panel, d, new Vector2(40 + cw / 2, 110 + ch / 2), ch, 0, 1f, large: true);
        float tx = 40 + cw + 36, tw = pw - 40 - tx, y = 110;
        string type = d.IsMonster ? $"{Lang.Tr(d.Attribute)}  ·  {Lang.Tr(d.Race)}  ·  {Lang.Tr("LEVEL")} {d.Level}" : $"{Lang.Tr(d.Frame)} {Lang.Tr(d.Kind.ToString())}";
        Fit(panel, type.ToUpperInvariant(), Title, 18, 15, Mist, new Rect2(tx, y, tw, 28)).HorizontalAlignment = HorizontalAlignment.Left; y += 36;
        if (d.IsMonster) { Fit(panel, $"{Lang.Tr("ATK")} {d.AtkText}   {Lang.Tr("DEF")} {d.DefText}", Title, 22, 15, GoldLight, new Rect2(tx, y, tw, 32)).HorizontalAlignment = HorizontalAlignment.Left; y += 44; }
        CardText(panel, d, new Vector2(tx, y), new Vector2(tw, panel.Size.Y - 50 - y), 20, light: false, min: 15);
    }
}
