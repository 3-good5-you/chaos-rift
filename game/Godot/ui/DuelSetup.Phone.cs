using Godot;
using PoC.Engine;

namespace PoC.Game.UI;

/// Duel setup on a phone (PLAN_ANDROID_SCREENS §3.5, round 1, one layout): the LAN lobby's light side for a CPU rival.
/// Light side: back button + where you came from; DUEL TYPE as the SINGLE DUEL / MATCH switch and what a win earns
/// (a mode, tournament round or Gauntlet floor shows its name and line instead); YOUR DECK as the lobby's swipe strip
/// (a mode's own deck: that deck alone + REBUILD). Dark side: the rival standing, name, difficulty; gold START DUEL.
/// Dev: the PC's `--rival=N --tour`, plus `--demo --mode=chaos|pack|...`.
public partial class DuelSetup
{
    float LW => 0.55f * W - M - 30;

    void PhoneBuild()
    {
        Rift(0.6f, 0.55f);
        if (Session.Tour != null) RoundStadium(); else if (Session.Run != null) FloorTower(); else Home();
        TopBack(this, Session.Tour != null ? "TOURNAMENT" : Session.Run != null ? "GAUNTLET" : "RIVALS");
        var page = new Control { Size = new Vector2(W, H), MouseFilter = MouseFilterEnum.Ignore };
        page.SetMeta("dark", true);
        AddChild(page);
        var rv = Session.Rival;
        float x0 = CrackX(H * 0.5f) + 60, w = W - M - x0;
        // the rival stands on the dark side, feet under the button; name and difficulty above
        if (NoType)
        {
        var tex = RivalPanels.Portrait(rv);
        float ph = H * 0.8f, pw = ph * tex.GetWidth() / tex.GetHeight();
        Pic(page, tex, new Vector2(x0 + w / 2 - pw / 2, H - ph), new Vector2(pw, ph));
        Fit(page, rv.Name.ToUpperInvariant(), Title, 40, 22, Silver, new Rect2(x0, 30, w, 56));
        Mid(page, $"{Lang.Tr(Session.Pick.Tier)}  ·  {Lang.Tr("LEVEL")} {Session.Pick.Level}", Title, 17, Session.TierColor(Session.Pick.Level), new Rect2(x0, 88, w, 26));
        }
        else { AtHome(page, rv, "", x0 + w / 2, H * 0.8f, W * 0.38f); NightName(page, x0, w, rv.Name.ToUpperInvariant(), Session.Pick, true); }
        Solid(page, new Rect2(x0, H - M - CH, w, CH), "START DUEL", Start, true, 0.36f);

        modes = new Control { Size = new Vector2(W, H), MouseFilter = MouseFilterEnum.Ignore };
        decks = new Control { Size = new Vector2(W, H), MouseFilter = MouseFilterEnum.Ignore };
        AddChild(modes); AddChild(decks);
        PModes();
        PDecks();
    }

    /// DUEL TYPE: the switch and what a win earns; a mode / round / floor: its name and line.
    void PModes()
    {
        foreach (var c in modes.GetChildren()) c.QueueFree();
        float x = M, w = LW;
        if (!NoType) Edged(Put(modes, "DUEL TYPE", Title, 16, Graphite, new Vector2(x + 4, 124)));
        string? name = null, line = null;
        if (Session.Tour is { } t) (name, line) = (Tournament.RoundNames[t.Round], Lang.Tr("Best of three, side deck between duels. Prizes are paid by where you finish."));
        else if (Session.Run is { } run) (name, line) = (Lang.F("FLOOR {0} OF {1}", run.Index + 1, run.Order.Length), FloorLine(run));
        else if (Session.Mode != GameMode.Regular)
        {
            var info = PoC.Engine.Modes.Of(Session.Mode);
            name = info.Name;
            line = Session.Rule is { } rule ? Lang.F("{0}   ·   both start at {1:N0} LP", rule.Name, rule.Lp) : Lang.Tr(info.Line);
            if (Session.Match) line += "   ·   " + Lang.Tr("best of three");
        }
        if (name != null)
        {
            if (NoType) Edged(Fit(modes, name, Title, 46, 24, new Color(0.66f, 0.44f, 0.07f), new Rect2(x + 2, 126, w, 60))).HorizontalAlignment = HorizontalAlignment.Left;
            else Edged(Fit(modes, name, Title, 28, 20, GoldDeep, new Rect2(x, 150, w, 40))).HorizontalAlignment = HorizontalAlignment.Left;
            var l = Edged(Put(modes, line!, Body, 17, Graphite, new Vector2(x + 2, 192), new Vector2(w, 0)));   // two lines end above YOUR DECK
            Lines(l, w);
            return;
        }
        Seg(modes, new Rect2(x, 152, w, CH), new PRow("", new[] { "SINGLE DUEL", "MATCH" }, () => Session.Match ? 1 : 0, k =>
        {
            Session.Match = k == 1;
            Callable.From(PModes).CallDeferred();
        }), true);
        float head = Title.GetStringSize(Lang.Tr("DUEL TYPE"), HorizontalAlignment.Left, -1, Z(16)).X + 28;
        string earn = Session.Match ? Lang.F("Best of three, side deck between duels  ·  {0}", Earns(true)) : Lang.F("One duel  ·  {0}", Earns(false));
        Edged(Fit(modes, earn, BodyBold, 18, 15, Brown, new Rect2(x + head, 120, w - 4 - head, 28))).HorizontalAlignment = HorizontalAlignment.Right;   // beside the heading, as in the lobby
    }

    /// YOUR DECK: the swipe strip of legal decks, or the mode's own deck + REBUILD.
    void PDecks()
    {
        foreach (var c in decks.GetChildren()) c.QueueFree();
        float x = M, w = LW, top = 262, bottom = H - 14;
        Edged(Put(decks, "YOUR DECK", Title, 16, Graphite, new Vector2(x + 4, top)));
        float y = top + 34, ch = Math.Min(H * 0.375f, bottom - y - 56), cw = ch * 0.686f;
        if (Session.ModeDeck is { } md)
        {
            if (md.CoverCard() >= 0) Card(decks, Db.Get(md.CoverCard()), new Vector2(x + cw / 2 + 6, y + 8 + ch / 2), ch, -0.02f, 1.2f, large: true);
            float tx = x + cw + 34, tw = w - (tx - x);
            Fit(decks, md.Name, Title, 24, 15, GoldDeep, new Rect2(tx, y + 20, tw, 36)).HorizontalAlignment = HorizontalAlignment.Left;
            Lines(Put(decks, Lang.F("{0} CARDS   ·   FOR THIS DUEL ONLY", md.Main.Count), Body, 18, Graphite, new Vector2(tx, y + 62), new Vector2(tw, 0)), tw);
            PButton(decks, new Rect2(tx, y + ch - CH, Math.Min(300, tw), CH), "REBUILD", true, () => Transition.Go(this, "res://ui/DeckBuilder.tscn"));
            return;
        }
        if (playable.Count == 0)
        {
            Lines(Put(decks, "No deck is legal under the ban list in force. Edit one in the Deck Builder.", Body, 20, Graphite, new Vector2(x + 4, y + 6), new Vector2(w - 8, 0)), w - 8);
            return;
        }
        y += 16; ch -= 16;
        Fit(decks, Lang.F(playable.Count == 1 ? "{0} DECK" : "{0} DECKS", playable.Count), Title, 15, 15, Graphite, new Rect2(x + w - 200, top, 196, 26)).HorizontalAlignment = HorizontalAlignment.Right;
        DeckStrip(decks, x, w, y, bottom, ch, playable, Session.Playing, false, d => { Session.Playing = d; PDecks(); });
    }
}
