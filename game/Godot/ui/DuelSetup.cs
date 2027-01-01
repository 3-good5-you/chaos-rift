using Godot;
using PoC.Engine;

namespace PoC.Game.UI;

/// Duel, step 2 (Chaos Rift, locked 2026-11-08): the rival stands in the dark; in the light, 1 DUEL TYPE (single duel
/// or match; a tournament round shows the round instead) and 2 YOUR DECK (deck cases, only decks legal under the ban
/// list in force), then START DUEL. The opponent's deck stays hidden. Every kind stands in its own painting: a tournament
/// round in the stadium, a Gauntlet floor on the tower, any other duel in the rival's place (user 2026-12-26).
public partial class DuelSetup : RiftMenu
{
    List<Deck> playable = null!;
    Control modes = null!, decks = null!;

    protected override string? MusicPath => Session.Tour != null ? TournamentScreen.Track : Session.Run != null ? GauntletScreen.Track : Md("solo_gate");

    protected override void Build()
    {
        foreach (var a in OS.GetCmdlineUserArgs())
        {
            if (a.StartsWith("--rival=")) Session.Selected = int.Parse(a[8..]);
            if (a == "--tour") Session.Tour = new Tournament(new Rng(7));
            if (a == "--go") GetTree().CreateTimer(1.5).Timeout += Start;   // dev: press START DUEL (real-game flow tests)
        }
        Demo.Ensure();
        if (Session.Picks.Length == 0) Session.RollPicks();
        if (Session.Selected < 0) Session.Selected = 0;
        playable = Session.Decks.Where(d => DeckRules.IsLegal(d, P)).ToList();
        if (Session.Playing == null || !playable.Contains(Session.Playing)) Session.Playing = playable.FirstOrDefault();
        if (Session.Tour != null) Session.Match = true;   // a tournament round is a best-of-three match (playtest 2026-11-12)
        else if (Session.Mode != GameMode.Regular) Session.Match = false;
        if (Session.Run?.Current is { } g) Session.Selected = Array.FindIndex(Session.Roster, r => r.File == g.Rival);
        // both decks' Field Spell worlds start compiling on this quiet screen, not as the duel opens
        var db = CardDb.Shared;
        WarmWorlds(((Session.ModeDeck ?? Session.Playing)?.Main ?? new()).Concat(db.Deck(Session.Pick.DeckKey).Main).Select(i => db.Get(i).Name));
        if (TouchInput.Phone) { PhoneBuild(); return; }

        Rift(0.6f, 0.54f);
        if (Session.Tour != null) RoundStadium(); else if (Session.Run != null) FloorTower(); else Home();
        TopBack(this);
        var rv = Session.Rival;
        if (NoType)
        {
        var tex = RivalPanels.Portrait(rv);
        float ph = H * 0.7f, pw = ph * tex.GetWidth() / tex.GetHeight();
        Pic(this, tex, new Vector2(W * 0.8f - pw / 2, H - ph), new Vector2(pw, ph));
        Fit(this, rv.Name.ToUpperInvariant(), Title, 54, 28, Silver, new Rect2(W * 0.8f - 300, 70, 600, 70));   // PARADOX BROTHERS ran off the screen
        Put(this, Session.Pick.Tier, Title, 18, Session.TierColor(Session.Pick.Level), new Vector2(W * 0.8f - 300, 142), new Vector2(600, 24), HorizontalAlignment.Center);
        }
        else { AtHome(this, rv, "", W * 0.805f, H * 0.76f, W * 0.36f); NightName(this, W * 0.8f - 300, 600, rv.Name.ToUpperInvariant(), Session.Pick, true); }

        modes = new Control { Size = new Vector2(W, H), MouseFilter = MouseFilterEnum.Ignore };
        decks = new Control { Size = new Vector2(W, H), MouseFilter = MouseFilterEnum.Ignore };
        AddChild(modes); AddChild(decks);
        Modes();
        Decks();
        float cx = (110 + CrackX(H * 0.6f) - 80) / 2;
        Solid(this, new Rect2(cx - 190, H - 124, 380, 76), "START DUEL", Start, true, 0.4f);
    }

    /// The stadium behind a tournament round, paler than in the results: the decks lie on it.
    void RoundStadium() => Stadium(0.62f).P("wash", 1f).P("wash_low", 0.7f).P("shade", 1f);

    /// The rival's place: your decks by day, the rival at night (RiftMenu.Places.cs).
    void Home() { var place = PlaceOf(Session.Rival.File); Land(place, place, 1); }

    /// A tournament round or a Gauntlet floor: no duel type to choose.
    static bool NoType => Session.Tour != null || Session.Run != null;

    /// A Gauntlet floor: your decks against the tower's wall, the rival at home in their hall on the dark side.
    void FloorTower()
    {
        var run = Session.Run!;
        float z = Math.Max(TouchInput.Phone ? 1.15f : 1.5f, (CrackX(0) + 0.015f * H) / TowerW), left = Math.Clamp(CrackX(H) * 0.52f - AxisX * z, CrackX(0) + 0.015f * H - TowerW * z, 0);
        Tower(z, left, false, wash: 1, washLow: 0.66f).Show(H * 0.6f - (HallFoot(Math.Min(run.Index, run.Order.Length - 1)) - 79) * z);
        HomeView(Tournament.Get(Session.Rival.File));
    }
    static string FloorLine(Gauntlet run) => Lang.F("Your LP: {0:N0}   ·   one duel   ·   win: {1}", run.Lp, PrizeText(run.Pays[Math.Min(run.Index, run.Pays.Length - 1)]));

    string Earns(bool match)
    {
        var (count, fresh) = Rewards.For(Session.Pick.Level, match);
        return (fresh > 0 ? Lang.F("win {0} card(s), {1} new", count, fresh) : Lang.F("win {0} card(s)", count));
    }

    void Modes()
    {
        if (TouchInput.Phone) { PModes(); return; }
        foreach (var c in modes.GetChildren()) c.QueueFree();
        if (!NoType) Edged(Put(modes, "DUEL TYPE", Title, 20, Graphite, new Vector2(110, 120)));
        if (Session.Mode != GameMode.Regular && !NoType)
        {
            var info = PoC.Engine.Modes.Of(Session.Mode);
            Edged(Put(modes, info.Name, Title, 40, GoldDeep, new Vector2(110, 170)));
            string line = Session.Rule is { } rule ? Lang.F("{0}   ·   both start at {1:N0} LP", rule.Name, rule.Lp) : Lang.Tr(info.Line);
            if (Session.Match) line += "   ·   " + Lang.Tr("best of three");
            Edged(Put(modes, line, Body, 22, Graphite, new Vector2(112, 226)));
            return;
        }
        if (NoType)
        {
            float room = CrackX(200) - 110 - 60;
            var (head, line) = Session.Tour is { } t ? (Tournament.RoundNames[t.Round], "Best of three, side deck between duels. Prizes are paid by where you finish.")
                : (Lang.F("FLOOR {0} OF {1}", Session.Run!.Index + 1, Session.Run.Order.Length), FloorLine(Session.Run));
            Edged(Fit(modes, head, Title, 72, 30, new Color(0.66f, 0.44f, 0.07f), new Rect2(110, 96, room, 90))).HorizontalAlignment = HorizontalAlignment.Left;
            Hair(modes, new Vector2(112, 196), 220, GoldC, 3);
            Fit(modes, line, Body, 22, 14, Bark, new Rect2(112, 212, room, 32)).HorizontalAlignment = HorizontalAlignment.Left;
            return;
        }
        // one pill with two halves (Menu Lab pick 2026-11-16): the chosen half ink with gold text; the rule line under it
        string[] names = { "SINGLE DUEL", "MATCH" };
        string[] sub = { Lang.F("One duel  ·  {0}", Earns(false)), Lang.F("Best of three, side deck between duels  ·  {0}", Earns(true)) };
        var at = new Vector2(110, 162);
        float pw = 520, h = 58;
        Pill(modes, at, pw, h, names, Session.Match ? 1 : 0, 19, k => { Session.Match = k == 1; UiSound(false); Modes(); });
        Edged(Put(modes, sub[Session.Match ? 1 : 0], Body, 19, Brown, at + new Vector2(6, h + 14)));
    }

    int deckPage = -1;   // -1 = open on the page of the deck in use

    void Decks()
    {
        if (TouchInput.Phone) { PDecks(); return; }

        foreach (var c in decks.GetChildren()) c.QueueFree();
        Edged(Put(decks, "YOUR DECK", Title, 20, Graphite, new Vector2(110, 340)));
        if (Session.ModeDeck is { } md)
        {
            // the deck built for this mode: shown, not chosen; REBUILD goes back to the builder
            const float mw = 150; float mh = mw * 1.458f;
            if (md.CoverCard() >= 0) Card(decks, Db.Get(md.CoverCard()), new Vector2(130 + mw / 2, 420 + mh / 2), mh, -0.02f, 1.2f);
            Put(decks, md.Name, Title, 22, GoldDeep, new Vector2(320, 440));
            Put(decks, Lang.F("{0} CARDS   ·   FOR THIS DUEL ONLY", md.Main.Count), Thin, 16, Graphite, new Vector2(322, 476));
            var rb = Put(decks, "REBUILD", Title, 18, GoldDeep, new Vector2(322, 520));
            Click(rb, () => Transition.Go(this, "res://ui/DeckBuilder.tscn"), h => rb.AddThemeColorOverride("font_color", h ? Ink : GoldDeep));
            return;
        }
        if (playable.Count == 0) { Put(decks, "No deck is legal under the ban list in force. Edit one in the Deck Builder.", Body, 22, Graphite, new Vector2(112, 400)); return; }
        deckPage = DeckCases(decks, playable, Session.Playing, 110, CrackX(H * 0.6f) - 80, 402, deckPage, p => { deckPage = p; Decks(); }, d => { Session.Playing = d; Decks(); });
    }

    void Start()
    {
        if (Session.ModeDeck == null && Session.Playing == null) return;
        Session.Save();
        Session.MatchWins = Session.MatchLosses = 0;
        Session.MatchDeck = Session.Match ? (Session.ModeDeck ?? Session.Playing)!.Copy() : null;
        (Session.RivalDeck, Session.RivalSeen) = (null, new CpuSide.Seen());
        Session.RpsCall = true;   // rock-paper-scissors on the field replaces the coin toss (LAN keeps the host's coin)
        Transition.Go(this, "res://ui/field/DuelField.tscn");
    }

    protected override void OnBack() => Transition.Go(this, Session.Tour != null ? "res://ui/Tournament.tscn" : Session.Run != null ? "res://ui/Gauntlet.tscn" : "res://ui/RivalSelect.tscn");
}
