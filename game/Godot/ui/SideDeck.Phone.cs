using Godot;
using PoC.Engine;

namespace PoC.Game.UI;

/// Side deck on a phone or tablet: the PC's hall without the large card. By day MAIN and FUSION, at night the score, the Side Deck in its tablet and
/// START DUEL n. Tap a card: it rises and only the cards it can trade with stay bright on the other side; tap one of them = the two swap.
/// HOLD any card = its sheet (large card, text). Rules, animation and the LAN hand-off are the PC's.
/// Dev: the PC's `--demo --state=picked|swapped`, `--state=sheet`.
public partial class SideDeck
{
    void PhoneBuild()
    {
        const float top = 108, edge = 30;
        Rift(0.612f, 0.578f);
        float x0 = CrackX(top) + 14, w = W - edge - x0, by = H - edge - CH, lw = CrackX(H) - 27 - M;
        var nt = new Rect2(x0, top, w, by - 42 - top);
        Shrine(nt);
        Tablet(this, nt, true, 0.72f);
        // UNDO SWAPS beside the title (beside START DUEL neither fits in Spanish)
        float uw = Math.Min(294, lw * 0.36f), tw = lw - uw - 24, low = Lang.Code == "ar" ? 4 : 0;   // Arabic letters reach lower
        Exact(this, "SIDE DECK", Title, 40, Ink, new Rect2(M + 4, 34 - low, tw, 44), HorizontalAlignment.Left);
        Edged(Exact(this, "Tap: swap  ·  Hold: see card", Body, 21, StoneInk, new Rect2(M + 5, 78 + low / 2, tw, 28), HorizontalAlignment.Left), Sheet, 6);
        undoBtn = Solid(this, new Rect2(M + lw - uw, 16, uw, CH - 8), "UNDO SWAPS", Reset, false, 0.3f);
        Day(new Rect2(M, 112, lw, H - 14 - 112), 34, 0, 10, 6, 8, 44, 20);
        Score(new Rect2(x0, 10, w, 62), w < 460 ? 34 : 42, new Rect2(x0, 74, w, 28), 17);
        Night(new Rect2(x0 + 34, top + 24, w - 68, nt.Size.Y - 24 - 32), 36, 8, 20);
        startBtn = Solid(this, new Rect2(x0 + 6, by, w - 12, CH), Lang.F("START DUEL {0}", Duel1), Next, true, 0.36f);
        toldAt = new Rect2(x0, by - 37, w, 32);
        if (Demo.Arg("state") == "sheet") PSheet(Db.Get(deck.Main[0]));   // dev: the hold sheet
    }

    /// HOLD a card: the card large and its text (nothing to change here: swaps are taps).
    void PSheet(CardData d)
    {
        var panel = BottomSheet(d.Name.ToUpperInvariant(), H - 40, look: Stuff.Night);
        float pw = panel.Size.X, ch = Math.Min(panel.Size.Y - 110 - 50, 470), cw = ch * 0.686f;
        Card(panel, d, new Vector2(40 + cw / 2, 110 + ch / 2), ch, 0, 1f, large: true);
        float tx = 40 + cw + 36, tw = pw - 40 - tx, y = 110;
        string type = d.IsMonster ? $"{Lang.Tr(d.Attribute)}  ·  {Lang.Tr(d.Race)}  ·  {Lang.Tr("LEVEL")} {d.Level}" : $"{Lang.Tr(d.Frame)} {Lang.Tr(d.Kind.ToString())}";
        Fit(panel, type.ToUpperInvariant(), Title, 18, 15, Mist, new Rect2(tx, y, tw, 28)).HorizontalAlignment = HorizontalAlignment.Left; y += 36;
        if (d.IsMonster) { Fit(panel, $"{Lang.Tr("ATK")} {d.AtkText}   {Lang.Tr("DEF")} {d.DefText}", Title, 22, 15, GoldLight, new Rect2(tx, y, tw, 32)).HorizontalAlignment = HorizontalAlignment.Left; y += 44; }
        CardText(panel, d, new Vector2(tx, y), new Vector2(tw, panel.Size.Y - 50 - y), 20, light: false, min: 20);   // one size for every card, a long text scrolls
    }
}
