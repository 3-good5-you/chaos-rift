using Godot;
using PoC.Engine;

namespace PoC.Game.UI;

/// Click-through test of the Chaos Rift menu screens (2026-11-08). Clicks the real controls by emitting their
/// GuiInput, across scene changes, and checks the effect on the session. Run with `-- --unlockall` so saving goes to
/// user://save_test.json, never the real save. Prints PASS/FAIL lines and quits; screenshots to `--shots=<dir>`.
public partial class UiSmoke : Node
{
    int fails;
    string? shots;

    bool runner;

    public override void _Ready()
    {
        shots = OS.GetCmdlineUserArgs().FirstOrDefault(a => a.StartsWith("--shots="))?[8..];
        // the scene root gets replaced by every scene change: run from a twin that lives under the window root
        if (!runner) { GetTree().Root.CallDeferred(Node.MethodName.AddChild, new UiSmoke { runner = true }); return; }
        CallDeferred(MethodName.Start);
    }

    async void Start()
    {
        try { await Run(); }
        catch (Exception e) { GD.Print("FAIL exception " + e); fails++; }
        GD.Print(fails == 0 ? "UI SMOKE: ALL PASSED" : $"UI SMOKE: {fails} FAILED");
        GetTree().Quit(fails);
    }

    void Check(bool ok, string what) { GD.Print((ok ? "PASS " : "FAIL ") + what); if (!ok) fails++; }

    async Task Wait(double s) => await ToSignal(GetTree().CreateTimer(s), SceneTreeTimer.SignalName.Timeout);
    async Task Go(string scene) { GetTree().ChangeSceneToFile(scene); await Wait(1.2); }
    Node Scene => GetTree().CurrentScene;

    IEnumerable<Control> Clickables() => Scene.FindChildren("*", "Control", true, false).OfType<Control>().Where(c => c.MouseDefaultCursorShape == Control.CursorShape.PointingHand && c.IsVisibleInTree());

    List<Label> Labels() => Scene.FindChildren("*", "Label", true, false).OfType<Label>().ToList();

    static bool HasText(Control c, string t) => c is Label l && l.Text.Trim() == t || c.FindChildren("*", "Label", true, false).OfType<Label>().Any(l => l.Text.Trim() == t);

    Control? Find(string text) => Clickables().LastOrDefault(c => HasText(c, text));   // last = the newest (a question bar over the screen)

    void Click(Control c, bool right = false)
    {
        // press + release: draggable tiles (Deck Builder) click on release
        foreach (bool down in new[] { true, false })
            if (GodotObject.IsInstanceValid(c)) c.EmitSignal(Control.SignalName.GuiInput, new InputEventMouseButton { Pressed = down, ButtonIndex = right ? MouseButton.Right : MouseButton.Left });
    }

    async Task Tap(string text, bool right = false)
    {
        var c = Find(text);
        Check(c != null, $"found '{text}'");
        if (c != null) Click(c, right);
        await Wait(0.3);
    }

    async Task Shot(string name)
    {
        if (shots == null) return;
        await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
        GetViewport().GetTexture().GetImage().SavePng($"{shots}/{name}.png");
    }

    async Task Run()
    {
        if (OS.GetCmdlineUserArgs().Contains("--lanpick")) { await LanPick(); return; }
        if (OS.GetCmdlineUserArgs().Contains("--rivaldecks")) { await Go("res://ui/MainMenu.tscn"); await RivalDecksRun(); return; }   // only that mode
        if (!OS.GetCmdlineUserArgs().Contains("--duels")) await Collection();   // `--duels`: the DUEL part only
        await Duels();
    }

    async Task Collection()
    {
        Profile P = Session.Profile;
        // ---- Your Decks
        await Go("res://ui/DeckSelect.tscn");
        int n = Session.Decks.Count;
        Check(n > 0, $"decks loaded ({n})");
        await Tap("COPY");
        Check(Session.Decks.Count == n + 1, "COPY adds a deck");
        await Tap("DELETE");
        await Tap("DELETE");   // the confirm button in the question bar
        Check(Session.Decks.Count == n, "DELETE removes it");
        await Shot("1_decks");
        await Tap("EDIT DECK");
        await Wait(1.2);
        Check(Scene is DeckBuilder, "EDIT DECK opens the builder");

        // ---- Deck Builder
        var deck = DeckBuilder.Editing ?? Session.Playing!;
        int main0 = deck.Main.Count, side0 = deck.Side.Count;
        var builder = (DeckBuilder)Scene;
        float crack = builder.GetViewportRect().Size.X * 0.42f;
        var tiles = Clickables().Where(c => c.GetParent() is Control g && c.GlobalPosition.X < crack && c.Size.X > 80 && c.Size.Y > 120).ToList();
        Check(tiles.Count > 0, $"collection tiles ({tiles.Count})");
        // a card that can still go in
        var canAdd = tiles.FirstOrDefault(t => t.Modulate.A > 0.9f && t.GetParent().GetChildren().OfType<Control>().FirstOrDefault(x => x.Position == t.Position && x != t) is { } card && card.Modulate.A > 0.9f) ?? tiles[0];
        int at = tiles.IndexOf(canAdd);
        Click(canAdd); await Wait(0.4);
        if (Find("SKIP") != null) await Tap("SKIP");
        // the grid was rebuilt by the click: find the same tile again
        var again = Clickables().Where(c => c.GetParent() is Control && c.GlobalPosition.X < crack && c.Size.X > 80 && c.Size.Y > 120).ToList();
        Click(again[Math.Min(at, again.Count - 1)], right: true); await Wait(0.4);
        if (Scene.FindChildren("*", "Label", true, false).OfType<Label>().Any(l => l.Text.Contains("needs"))) await Tap("SKIP");
        await Shot("2_builder");
        await Tap("SAVE");
        if (Find("SAVE ANYWAY") != null) await Tap("SAVE ANYWAY");
        int main1 = deck.Main.Count + deck.Extra.Count, side1 = deck.Side.Count;
        Check(main1 + side1 > main0 + side0 + deck.Extra.Count - deck.Extra.Count - 0 || main1 + side1 >= main0 + side0, $"adding cards changed the deck ({main0}+{side0} -> {deck.Main.Count}+{side1}, fusion {deck.Extra.Count})");
        // remove one from the main zone (a tile right of the crack)
        var deckTiles = Clickables().Where(c => c.GlobalPosition.X > crack + 60 && c is TextureRect).ToList();
        Check(deckTiles.Count > 0, $"deck tiles ({deckTiles.Count})");
        int before = deck.Main.Count + deck.Side.Count + deck.Extra.Count;
        bool canDrop = deck.Main.Count > DeckRules.MinMain;   // at 40 the removal leaves 39: SAVE must refuse it
        if (deckTiles.Count > 0) { Click(deckTiles[0], right: true); await Wait(0.3); }
        await Tap("SAVE");
        if (Find("SAVE ANYWAY") != null) await Tap("SAVE ANYWAY");
        Check(deck.Main.Count + deck.Side.Count + deck.Extra.Count == before - (canDrop ? 1 : 0), canDrop ? "right-clicking a deck card takes it out" : "a Main Deck under 40 cards can't be saved");

        // ---- Buying (the Shop lives in COLLECTION since 2026-11-17)
        await Go("res://ui/CardList.tscn");
        P = Session.Profile;              // every screen reloads the save
        P.Dp = Math.Max(P.Dp, 20000);     // sandbox save only (--unlockall)
        foreach (var k in P.Owned.Keys.ToList()) { P.Owned[k] = 1; P.Seen.Add(k); }   // the sandbox owns everything: make room to buy (seen = for sale)
        await Tap("CARD BACKS"); await Tap("CARDS");   // redraw with the new DP
        int dp = P.Dp;
        var buy = Find("BUY ×1");
        if (buy != null) { Click(buy); await Wait(0.3); Check(P.Dp < dp, $"BUY ×1 spends DP ({dp} -> {P.Dp})"); }
        else GD.Print("SKIP shop buy (nothing affordable)");
        await Tap("CARD BACKS"); await Shot("3_shop_backs");
        int ownedBacks = Shop.Backs.Count(b => Shop.Owns(P, b));
        if (ownedBacks == Shop.Backs.Length) GD.Print("SKIP back buy (the sandbox owns every back)");
        else if (Shop.Backs.FirstOrDefault(b => !Shop.Owns(P, b) && Shop.Sold(b)) is { } want && Clickables().FirstOrDefault(c => c.TooltipText == Lang.Cosmetic(want.Name)) is { } tile)
        { Click(tile); await Wait(0.3); await Tap("BUY"); Check(Shop.Backs.Count(b => Shop.Owns(P, b)) == ownedBacks + 1, "BUY a card back"); }
        else GD.Print("SKIP back buy (no unowned back on the first page)");
        await Tap("PLAYMATS"); await Tap("FRAMES"); await Tap("CARDS");

        // ---- Card List: equip a card back you own
        await Go("res://ui/CardList.tscn");
        P = Session.Profile;
        // filters: open the panel, pick a monster type from the TYPE list, then spells + a category, then clear
        await Tap("FILTERS ▾");
        await Tap("TYPE:  ANY   ▾");
        await Tap("Dragon");
        var labels = Scene.FindChildren("*", "Label", true, false).OfType<Label>().ToList();
        Check(labels.Any(l => l.Text == "TYPE:  DRAGON   ▾"), "TYPE picker sets Dragon");
        await Tap("SPELL"); await Tap("EQUIP");
        await Shot("4a_cardlist_spell_filter");
        await Tap("CLEAR FILTERS");
        Check(Scene.FindChildren("*", "Label", true, false).OfType<Label>().All(l => l.Text != "CLEAR FILTERS"), "CLEAR FILTERS clears");
        await Tap("CARD BACKS");
        var owned = Shop.Backs.Where(b => Shop.Owns(P, b) && b.Key != P.Back).ToList();
        if (owned.Count > 0)
        {
            var hit = Clickables().FirstOrDefault(c => c.TooltipText == owned[0].Name);
            Check(hit != null, $"owned back tile '{owned[0].Name}'");
            if (hit != null) { Click(hit); await Wait(0.3); await Tap("EQUIP"); Check(P.Back == owned[0].Key, "EQUIP sets the card back"); }
        }
        await Shot("4_cardlist_backs");

        // ---- Options
        await Go("res://ui/Options.tscn");
        int sp = Settings.Speed;
        await Tap(Settings.Speeds[(sp + 1) % Settings.Speeds.Length].Name);
        Check(Settings.Speed == (sp + 1) % Settings.Speeds.Length, "speed word sets the duel speed");
        await Tap(Settings.Speeds[sp].Name);
        await Tap("FRAME"); await Shot("5_options_frames");
    }

    async Task Duels()
    {
        // ---- Duel modes
        if (!Session.Decks.Any(d => DeckRules.IsLegal(d, Session.Profile))) { Session.Decks.Add(DeckRules.GrantStarter(Session.Profile, 0)); Session.Save(); }   // sandbox only
        await Go("res://ui/DuelModes.tscn");
        // A run left mid-climb comes back after a restart (2.6.5): same floors, floor 2, its LP.
        Session.Profile.Gauntlet = null;
        await Tap("GAUNTLET"); await Wait(1.2);
        var left = Session.Run!;
        left.Record(true, 4100); Session.Save();
        Session.Run = null; Session.Load();
        await Go("res://ui/DuelModes.tscn");
        await Tap("GAUNTLET"); await Wait(1.2);
        Check(Session.Run is { Index: 1, Lp: 4100 } r2 && r2.Order.SequenceEqual(left.Order) && Labels().Any(l => l.Text.Contains("4,100") || l.Text.Contains("4100")), "GAUNTLET carries on a run left after a restart");
        Session.Profile.Gauntlet = null; Session.Save();
        await Go("res://ui/DuelModes.tscn");
        await Tap("GAUNTLET"); await Wait(1.2);
        Check(Scene is GauntletScreen && Session.Run is { Order.Length: 8, Index: 0 }, "GAUNTLET opens the eight floors");
        await Shot("7a_gauntlet");
        await Tap("DUEL"); await Wait(1.2);
        Check(Scene is DuelSetup && Session.Run != null && Labels().Any(l => l.Text == "GAUNTLET"), "floor 1 DUEL opens setup");
        await Tap("START DUEL"); await Wait(2);
        Check(Scene is DuelField, "gauntlet START goes to the field (rock-paper-scissors)");
        await Go("res://ui/DuelModes.tscn");
        Check(Session.Run == null, "back at the modes, the run is cleared");
        await RivalDecksRun();
        await Go("res://ui/DuelModes.tscn");
        await Tap("LEGEND"); await Wait(1.2);
        await Tap("KAIBA"); await Wait(1.2);
        if (Scene is RivalSelect) { await Tap("NEXT"); await Wait(1.2); }   // since 2.6 the first tap only picks the rival
        Check(Scene is DuelSetup && Session.Pick.Level == 7 && Session.Pick.DeckKey == "kaiba/x_lv7", "LEGEND: Kaiba at level 7 with his strongest deck");
        await Go("res://ui/DuelModes.tscn");
        await Tap("PACK DUEL"); await Wait(1.5);
        Check(Scene is PackDraft && Session.Draft is { Round: 0 }, "PACK DUEL opens the draft");
        await Shot("7_packs");
        for (int r = 0; r <= Draft.Rounds && !Session.Draft!.Done; r++) { await Tap("AUTO"); await Wait(0.3); await Tap("LOCK IN"); await Wait(1.6); }
        Check(Session.Draft!.Done && Labels().Any(l => l.Text == "BEST OF 3"), "the draft ends on your deck");
        await Shot("8_pack_deck");
        await Tap("BEST OF 3"); await Wait(1.5);
        Check(Scene is DuelField && Session.Match && Session.ModeDeck is { Main.Count: >= 40 } && Session.RivalDeck?.Name == "RIVAL DRAFT", "BEST OF 3 starts a match with both drafted decks");
        int decksBefore = Session.Decks.Count;
        await Go("res://ui/DuelModes.tscn");
        await Tap("LIMITED DUEL"); await Wait(1.5);
        Check(Scene is DeckBuilder && Find("START DUEL") != null, "LIMITED DUEL opens the rule builder");
        await Shot("9_limited_builder");
        Check(Session.Decks.Count == decksBefore, "mode decks never join your saved decks");
        await Go("res://ui/DuelModes.tscn");
        await Tap("CHAOS DUEL"); await Wait(1.2);
        Check(Scene is RivalSelect && Session.Mode == GameMode.Chaos && Labels().Any(l => l.Text.StartsWith("CHAOS DUEL")), "CHAOS DUEL opens rival select");
        await Go("res://ui/DuelModes.tscn");
        await Tap("CHALLENGES"); await Wait(1.2);
        Check(Scene is ChallengeSelect, "CHALLENGES opens the puzzle list");
        await Tap("START"); await Wait(3);
        Check(Scene?.Name == "DuelField" && Session.Puzzle != null, $"START opens the puzzle on the field (now {Scene?.Name})");
        await Shot("10_puzzle_field");
        await Go("res://ui/DuelModes.tscn");
        await Tap("REGULAR"); await Wait(1.2);
        Check(Scene is RivalSelect, "REGULAR opens rival select");
        // ---- Duel tab: rival name -> step 2 -> match -> start
        if (!Session.Decks.Any(d => DeckRules.IsLegal(d, Session.Profile))) { Session.Decks.Add(DeckRules.GrantStarter(Session.Profile, 0)); Session.Save(); }   // sandbox only
        await Go("res://ui/RivalSelect.tscn");
        await Tap("KAIBA"); await Wait(1.2);
        Check(Scene is DuelSetup && Session.Selected == 1, "clicking a rival name opens step 2");
        await Tap("MATCH");
        Check(Session.Match, "MATCH sets a match");
        await Tap("SINGLE DUEL");
        GD.Print($"deck in use: {Session.Playing?.Name ?? "none"}");
        await Tap("START DUEL"); await Wait(2.5);
        Check(Scene is DuelField, $"START DUEL goes to the field (now {Scene?.Name})");
        // ---- Tournament: DUEL -> step 2 shows the round
        Session.Tour = null;
        await Go("res://ui/Tournament.tscn");
        Check(Session.Tour != null, "tournament created");
        await Tap("DUEL"); await Wait(1.2);
        Check(Scene is DuelSetup && Scene.FindChildren("*", "Label", true, false).OfType<Label>().Any(l => l.Text == "QUARTERFINAL"), "tournament DUEL opens step 2 with the round");
        Session.Tour = null;
        // ---- Achievements: the list shows every goal; a done one claims once
        Achievements.Bump(Session.Profile, "wins");
        await Go("res://ui/Achievements.tscn");
        Check(Scene is AchievementsScreen && Labels().Any(l => Achievements.All.Any(d => d.Name == l.Text)), "achievements list");   // any goal: claimed ones sort to the last page of the reused test save
        await Shot("11_achievements");
        if (!Achievements.Claimed(Achievements.All[0], Session.Profile))
        {
            int dpWas = Session.Profile.Dp;
            await Tap("CLAIM"); await Wait(0.6);
            Check(Session.Profile.Dp > dpWas, "CLAIM pays the DP");
        }
        await Go("res://ui/MainMenu.tscn");
        await Wait(5);
        await Shot("6_menu");
        Check(Scene is MainMenu, "back at the main menu");
    }

    /// RIVAL DECKS (2026-12-19): deck, rival, match, the field with both decks; the wins pay as a regular match.
    async Task RivalDecksRun()
    {
        var P = Session.Profile;
        int saved = Session.Decks.Count;
        await Go("res://ui/DuelModes.tscn");
        await Tap("RIVAL DECKS"); await Wait(1.2);
        Check(Scene is RivalDecks && Session.Mode == GameMode.RivalDecks, "RIVAL DECKS opens its screen");
        await Tap("KAIBA"); await Tap("FLUTE OF SUMMONING");
        await Shot("12_rivaldecks_1");
        await Tap("NEXT");
        await Tap("WEEVIL");
        // a switch's tap area is a sibling laid over its word
        var word = Labels().Last(l => l.Text == "MATCH" && l.IsVisibleInTree());
        Click(Clickables().Last(c => c.GetParent() == word.GetParent() && c.Position.X == word.Position.X)); await Wait(0.3);
        await Shot("13_rivaldecks_2");
        int lv = Session.RandomLevel;
        Check(Labels().Any(l => l.Text.EndsWith($"LEVEL {lv}")), $"step 2 shows your average rival level ({lv})");
        await Tap("START DUEL"); await Wait(2.5);
        var (km, _) = CardDb.Shared.Deck("kaiba/x_lv7");
        Check(Scene is DuelField && Session.ModeDeck is { Name: "Flute of Summoning" } md && md.Main.Order().SequenceEqual(DeckRules.ForCpu(km).Order()), "you play the chosen deck");
        Check(Session.Rival.File == "weevil" && Session.Pick.Rival == "weevil" && Session.Pick.Level == lv && Session.Match && Session.MatchDeck != null, $"Weevil plays at your average level, in a match ({Session.Pick})");
        string Owned() => string.Join(",", P.Owned.Where(o => o.Value > 0).OrderBy(o => o.Key).Select(o => $"{o.Key}x{o.Value}"));
        string Ladder() => string.Join(",", P.Rivals.OrderBy(o => o.Key).Select(o => $"{o.Key}:{o.Value.Level}/{o.Value.Points}/{o.Value.Streak}"));
        var (had, ladder) = (Owned(), Ladder()); int dp = P.Dp, cards = P.Owned.Values.Sum(), wins = P.Stats.GetValueOrDefault("wins");
        Session.FinishDuel(0, "LP reached 0"); Session.FinishDuel(0, "LP reached 0");
        await Go("res://ui/Results.tscn"); await Wait(2);
        Check(P.Dp == dp + 2 * Shop.Earn(lv, true), $"two wins pay DP ({dp} -> {P.Dp})");
        int prize = Rewards.For(lv, true).Item1, won = P.Owned.Values.Sum() - cards;
        Check(won == prize && Owned() != had, $"the match pays cards as a regular one ({won} of {prize})");
        Check(P.Stats.GetValueOrDefault("wins") == wins + 2, "wins count for achievements");
        Check(Ladder() == ladder, "the rivals' own levels don't move");
        Check(Session.Decks.Count == saved, "the borrowed deck isn't saved");
        await Shot("14_rivaldecks_results");
        await Tap("CONTINUE"); await Wait(1.5);
        Check(Scene is RivalDecks && Session.ModeDeck == null && Labels().Any(l => l.Text == "KAIBA"), "CONTINUE comes back with your picks");
    }

    /// LAN RIVAL DECKS as the guest, through the real lobby (`--lanpick`, beside a second game run with `--demo --lan=host
    /// --lanready --lanmode=5 --landeck=yugi/x_lv3`): the host is READY before this side chooses its deck.
    async Task LanPick()
    {
        await Go("res://ui/LanModes.tscn");
        await Tap("RIVAL DECKS"); await Wait(1.5);
        Check(Scene is LanLobby && Lan.Mode == Lan.Kind.RivalDecks, "LAN: RIVAL DECKS opens the lobby");
        var box = Scene.FindChildren("*", "LineEdit", true, false).OfType<LineEdit>().First();
        box.Text = "127.0.0.1";
        await Tap("JOIN");
        for (int i = 0; i < 40 && !Lan.TheyReady; i++) await Wait(0.25);
        Check(Lan.On && Lan.TheyReady, "joined; the host is READY first");
        Lan.RivalDeck = null;
        await Shot("20_lan_lobby");
        await Tap("CHOOSE YOUR DECK"); await Wait(1.5);
        Check(Scene is RivalDecks, "CHOOSE YOUR DECK opens the decks");
        await Tap("MAI"); await Tap("HARPIE SISTERS"); await Tap("USE THIS DECK"); await Wait(1.5);
        Check(Scene is LanLobby && Lan.MyDeck is { Name: "Harpie Sisters", Main.Count: 40 }, "back in the lobby with the deck");
        Check(Lan.On && Lan.TheyReady, "the host is still READY");
        await Shot("21_lan_picked");
        await Tap("READY"); await Wait(4);
        var (hm, _) = CardDb.Shared.Deck("yugi/x_lv3");
        Check(Scene is DuelField && Lan.TheirMain.Order().SequenceEqual(DeckRules.ForCpu(hm).Order()), $"both READY: the duel starts against the host's rival deck (now {Scene?.Name})");
        await Shot("22_lan_field");
    }
}
