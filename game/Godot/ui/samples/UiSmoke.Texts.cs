using Godot;
using PoC.Engine;

namespace PoC.Game.UI;

/// `--texts [--only=builder,side,collection,records,decks,menu,options,duel] [--phone] [--wide] [--lang=ar] [--shots=dir]` (works with
/// --headless): every text on the menu screens that have no test of their own: none off the screen, cut, or on another one. The card
/// preview with the cards whose names and lines are longest in the language.
public partial class UiSmoke
{
    async Task TextsRun()
    {
        Shape(); bool ph = TouchInput.Phone; string only = Demo.Arg("only") ?? ""; bool Do(string s) => only == "" || only.Split(',').Contains(s);
        await Go("res://ui/MainMenu.tscn"); await Wait(1); Godot.Engine.TimeScale = shots == null ? 3 : 1;
        GD.Print($"screen {GetViewport().GetVisibleRect().Size}, {Lang.Code}");
        string tail = (ph ? "_phone" : "") + "_" + Lang.Code;
        void M(string method, params object?[] args)
        {
            var m = Scene.GetType().GetMethods(Inner | System.Reflection.BindingFlags.Public).First(x => x.Name == method && x.GetParameters().Length == args.Length); m.Invoke(Scene, args);
        }
        async Task Look(string what, bool shot = true) { await Wait(0.4); Texts(what, 1); if (shot) await Shot("tx_" + what.Replace(' ', '_').Replace(',', '_') + tail); }
        var db = CardDb.Shared; var all = db.ByIdx.Values.Where(c => c.Name.Length > 0 && !c.Name.EndsWith("Token") && Session.Profile.Count(c.Idx) > 0).ToList();
        // the longest names, type lines and texts of each kind, in this language, and a few ordinary ones
        string Type(CardData d) => d.IsMonster ? Lang.Tr(d.Attribute) + Lang.Tr(d.Race) + Lang.Tr(d.Frame) : Lang.Tr(d.Kind.ToString()) + Lang.Tr(d.Frame);
        var cards = all.GroupBy(c => c.Kind).SelectMany(g => g.OrderByDescending(c => Lang.Tr(c.Name.ToUpperInvariant()).Length).Take(6).Concat(g.OrderByDescending(c => Type(c).Length).Take(2)).Concat(g.OrderByDescending(c => Lang.Desc(c).Length).Take(2)).Concat(g.OrderBy(c => c.Idx * 7919 % 1013).Take(5))).Distinct().ToList();
        SomeDecks(12); Session.Decks[1].Name = "THE LONGEST DECK NAME 24"; Lan.Close(); Session.LastReplay = null;

        if (Do("menu")) { await Go("res://ui/MainMenu.tscn"); await Wait(9); await Look("main menu"); }
        if (Do("builder"))
        {
            DeckBuilder.Temp = null; DeckBuilder.Editing = Session.Decks[0]; Session.Decks[0].Side.AddRange(cards.Where(c => !c.IsFusion).Take(8).Select(c => c.Idx));
            await Go("res://ui/DeckBuilder.tscn"); await Look("builder");
            if (!ph) foreach (var c in cards) { M("ShowCard", c); await Wait(0.05); Texts($"builder, {c.Name}", 4); }
            if (!ph) await Shot("tx_builder_card" + tail);
        }
        if (Do("side"))
        {
            Session.Match = true; Session.MatchWins = 1; Session.MatchLosses = 0; Session.MatchDeck = Session.Decks[0].Copy(); if (Session.MatchDeck.Side.Count == 0) Session.MatchDeck.Side.AddRange(cards.Where(c => !c.IsFusion).Take(8).Select(c => c.Idx));
            await Go("res://ui/SideDeck.tscn"); await Look("side");
            if (!ph) foreach (var c in cards) { UiSmoke.Do(Get(Scene, "tablet")!, "Show", c); await Wait(0.05); Texts($"side, {c.Name}", 4); }
            else foreach (var c in cards.Take(12)) { M("PSheet", c); await Wait(0.2); Texts($"side sheet, {c.Name}", 2); (typeof(RiftMenu).GetField("CloseSheet", Inner | System.Reflection.BindingFlags.Public)?.GetValue(Scene) as Action)?.Invoke(); await Wait(0.1); }
            Session.Match = false; Session.MatchDeck = null;
        }
        if (Do("collection"))
        {
            await Go("res://ui/CardList.tscn"); await Look("collection cards");
            foreach (var c in cards) { M(ph ? "PDetail" : "Detail", c); await Wait(0.05); Texts($"collection, {c.Name}", 4); }
            await Shot("tx_collection_card" + tail);
            foreach (var word in ph ? new[] { "BACKS", "MATS", "FRAMES" } : new[] { "CARD BACKS", "PLAYMATS", "FRAMES" }) 
            {
                if (ph) { typeof(CardList).GetField("tab", Inner)!.SetValue(Scene, word.ToLowerInvariant()); M("PhoneBuild"); await Wait(0.6); await Look("collection " + word); }
                else if (Find(word) is { } c) { Click(c); await Wait(0.6); await Look("collection " + word); } else Check(false, $"found '{word}'");
            }
        }
        if (Do("records")) foreach (var s in new[] { "Achievements", "Replays" }) { await Go($"res://ui/{s}.tscn"); await Look(s); }
        if (Do("decks")) { await Go("res://ui/DeckSelect.tscn"); await Look("decks"); }
        if (Do("options"))
        {
            await Go("res://ui/Options.tscn"); await Look("options");
            foreach (var word in ph ? new[] { "GAME", "SOUND", "GRAPHICS", "TOUCH" } : new[] { "GAME", "SOUND", "SYSTEM" }) { if (Find(word) is { } c) { Click(c); await Wait(0.5); await Look("options " + word); } else Check(false, $"found '{word}'"); }
            foreach (var m in new[] { "Pictures", "Frames", "AskReset" }) { await Go("res://ui/Options.tscn"); M(m); await Wait(0.3); await Look("options " + m); }
        }
        if (Do("field"))   // the duel: its table and the card panel
        {
            Session.ClearMode(); Session.Tour = null; Session.RollPicks(); Session.Selected = 1; Session.Match = false; Session.MatchDeck = null; Session.RpsCall = false;
            Session.Playing = new Deck("Longest", cards.Where(c => !c.IsFusion).Concat(all.Where(c => c.IsNormalMonster)).Take(45).Select(c => c.Idx), cards.Where(c => c.IsFusion).Take(8).Select(c => c.Idx));
            await Go("res://ui/field/DuelField.tscn"); await Wait(9); if (!ph) await Look("field");
            var duel = (Duel)typeof(DuelField).GetField("D", Inner | System.Reflection.BindingFlags.Public)!.GetValue(Scene)!;
            var panel = ph ? (Control)typeof(DuelField).GetField("detail", Inner)!.GetValue(Scene)! : null;   // a phone's drawer lies over the table
            if (ph) { M("Drawer", true); await Wait(0.6); }
            foreach (var c in duel.P(0).Deck.Concat(duel.P(0).Hand).Concat(duel.P(0).Extra).DistinctBy(c => c.Data.Idx).ToList()) { if (ph) M("Drawer", true); M("Focus", c); await Wait(0.05); Texts($"field, {c.Data.Name}", 1, panel); }
            await Shot("tx_field_card" + tail);
        }
        if (Do("duel"))
        {
            Session.ClearMode(); Session.Tour = null; Session.RollPicks();
            await Go("res://ui/RivalSelect.tscn"); await Look("rivals");
            foreach (int r in new[] { 1, Array.FindIndex(Session.Roster, x => x.File == "paradox") }) { Session.Selected = r; await Go("res://ui/DuelSetup.tscn"); await Look($"setup {Session.Roster[r].File}"); }
            foreach (var m in new[] { GameMode.Chaos, GameMode.Legend, GameMode.Limited }) { Session.Mode = m; Session.Rule = m == GameMode.Limited ? Modes.LimitedRules[0] : null; Session.ModeDeck = m == GameMode.Limited ? Session.Decks[1] : null; await Go("res://ui/DuelSetup.tscn"); await Look($"setup {m}"); }
            Session.ClearMode(); GauntletScreen.Start(); await Go("res://ui/Gauntlet.tscn"); await Wait(1); await Look("gauntlet"); Session.ClearMode(); Session.Profile.Gauntlet = null;
            await Go("res://ui/ChallengeSelect.tscn"); await Wait(1); await Look("challenges");
        }
        Godot.Engine.TimeScale = 1;
    }
}
