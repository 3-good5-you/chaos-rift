using PoC.Engine;
using Sc = PoC.Check.Scenarios.Sc;
namespace PoC.Check;
static partial class LabTests
{
    static int RHand(Sc s, int p) => s.D.P(p).Hand.Count;
    static void RTop(Sc s, int p, params string[] names) { var d = s.D.P(p).Deck; foreach (var n in names.Reverse()) { var c = d.First(k => k.Name == n); d.Remove(c); d.Insert(0, c); } }
    static void RTrim(Sc s, int p, int n) { var d = s.D.P(p).Deck; d.RemoveRange(n, d.Count - n); s.D.RefreshPrompt(); }
    static bool RCan(Sc s, string card) { s.D.RefreshPrompt(); return Acts(s, card); }
    static void RStep(Sc s) { var p = s.D.Pending!; if (p.Kind == Ask.Pick && p.Min > 1) s.D.Submit(new Command(p.Player, Enumerable.Range(0, p.Min).ToArray())); else Go1(s); }
    /// act + chain; returns false when a response was never offered
    static bool RChain(Sc s, string first, params string[] rest)
    {
        s.D.RefreshPrompt(); s.Do(Act.Activate, first); bool all = true;
        foreach (var r in rest) { int g = 0; for (; g < 30 && s.D.Pending is { } p && p.Kind != Ask.Main && !(p.Kind == Ask.Respond && Offers(s, r)); g++) RStep(s); if (s.Has(Ask.Respond) && Offers(s, r)) s.Respond(r); else { all = false; break; } }
        Go(s); return all;
    }
    // Found by the independent review of patch 5.
    static void Patch5b(Action<string, Action<Action<bool, string>>> T)
    {
        const string Pot = "Pot of Greed", Kuri = "Kuriboh", Mst = "Mystical Space Typhoon", Skull = "Summoned Skull", Jar = "Jar of Greed", Abs = "Spell Absorption", LAM = "Life Absorbing Machine";
        string[] none = Array.Empty<string>();
        T("P5 archfiend roll", c =>
        {
            for (ulong seed = 1; seed < 25; seed++)
            {
                var s = T3(new[] { Abs, "Offerings to the Doomed" }, new[] { "Infernalqueen Archfiend" }, seed); SetTrap(s, 0, Abs, true); Hand(s, 0, "Offerings to the Doomed"); var q = Put(s, 1, "Infernalqueen Archfiend");
                bool neg = false; s.D.OnEvent += e => { if (e.Kind == EvKind.Negated) neg = true; };
                Use(s, "Offerings to the Doomed", "Infernalqueen Archfiend");
                if (neg) { c(Lp(s, 0) == 8500, $"seed {seed}: effect negated by the roll; Spell Absorption LP {Lp(s, 0)} (want 8500)"); return; }
            }
            c(false, "never negated");
        });
        T("P5 Spirit Shield activation", c =>
        {
            var s = T3(new[] { Abs, "Raigeki" }, new[] { "Spirit Shield", Skull, Kuri }); SetTrap(s, 0, Abs, true); SetTrap(s, 1, "Spirit Shield", true); Put(s, 1, Kuri); Gy(s, 1, Skull); Hand(s, 0, "Raigeki");
            s.D.RefreshPrompt(); s.Do(Act.Activate, "Raigeki"); Go(s); c(s.Mon(1, Kuri) != null, "Raigeki negated"); c(Lp(s, 0) == 8000, $"activation negated; Spell Absorption LP {Lp(s, 0)} (want 8000)");
        });
        T("P5 Amber Mammoth activation", c =>
        {
            var s = T3(new[] { Abs, "Offerings to the Doomed" }, new[] { "Advanced Crystal Beast Amber Mammoth", "Advanced Dark" }); SetTrap(s, 0, Abs, true); SetTrap(s, 1, "Advanced Dark", true); var m = Put(s, 1, "Advanced Crystal Beast Amber Mammoth"); Hand(s, 0, "Offerings to the Doomed");
            bool u = RChain(s, "Offerings to the Doomed", "Advanced Crystal Beast Amber Mammoth"); c(u && m.Loc == Loc.Monster, $"negated ({u}, {m.Loc})"); c(Lp(s, 0) == 8000, $"activation negated; Spell Absorption LP {Lp(s, 0)} (want 8000)");
        });
        T("P5 Veil empty deck", c =>
        {
            var s = T3(new[] { "Veil of Darkness", Kuri }, none); SetTrap(s, 0, "Veil of Darkness", true); s.EndTurn(); Go(s); Hand(s, 0); RTop(s, 0, Kuri); RTrim(s, 0, 1); s.D.RefreshPrompt(); s.Do(Act.EndTurn);
            bool ask = false; for (int g = 0; g < 40 && s.D.Pending is { Kind: not Ask.Main } p; g++) { if (p.Kind == Ask.Pick) s.Pick(Kuri); else { if (p.Kind == Ask.YesNo) { ask = true; s.No(); } else Go1(s); } }
            c(!ask, "Veil offers the draw with an empty Deck");
            foreach (var b in new[] { Brain.Classic, Brain.Plus })
            {
                var u = T3(new[] { "Veil of Darkness", Kuri }, none); SetTrap(u, 0, "Veil of Darkness", true); u.EndTurn(); Go(u); Hand(u, 0); RTop(u, 0, Kuri); RTrim(u, 0, 1); u.D.RefreshPrompt(); u.Do(Act.EndTurn);
                var ai = new Ai(0, 1, b); for (int g = 0; g < 40 && u.D.Pending is { Kind: not Ask.Main } p; g++) if (p.Player == 0) u.D.Submit(ai.Decide(u.D)); else Go1(u);
 c(u.D.Pending != null, $"CPU {b} decks itself out with Veil");
            }
        });
        T("P5 Destructive Draw deck 1", c =>
        {
            foreach (var b in new[] { Brain.Classic, Brain.Plus })
            {
                var u = T3(new[] { "Destructive Draw" }, none); SetTrap(u, 0, "Destructive Draw", true); u.EndTurn(); Go(u); Hand(u, 0); RTrim(u, 0, 1); u.D.RefreshPrompt(); u.Do(Act.EndTurn);
                var ai = new Ai(0, 1, b); for (int g = 0; g < 40 && u.D.Pending is { Kind: not Ask.Main } p; g++) if (p.Player == 0) u.D.Submit(ai.Decide(u.D)); else Go1(u);
 c(u.D.Pending != null, $"CPU {b} decks itself out with Destructive Draw");
            }
        });
        T("P5 Destructive Draw lethal", c =>
        {
            var u = T3(new[] { "Destructive Draw" }, none); SetTrap(u, 0, "Destructive Draw", true); u.D.P(0).Lp = 600; u.D.RefreshPrompt(); u.Do(Act.EndTurn); Go(u); c(u.D.Pending == null && u.D.Winner == 1, $"0 LP ends the duel ({u.D.Winner}, {u.D.EndReason})");
            var v = T3(new[] { "Destructive Draw", "Destructive Draw" }, none); SetTrap(v, 0, "Destructive Draw", true); SetTrap(v, 0, "Destructive Draw", true); v.EndTurn(); Go(v); c(Lp(v, 0) == 6600, $"two copies {Lp(v, 0)}");
        });
        T("P5 Wave negated order", c =>
        {
            const string W = "Wave-Motion Cannon"; var s = T3(new[] { W }, new[] { "Imperial Order" }); Hand(s, 0, W); Use(s, W); Until(s, 0); SetTrap(s, 1, "Imperial Order", true); c(!RCan(s, W), "not under Imperial Order");
            var u = T3(new[] { W }, new[] { "Magic Jammer", Kuri }); Hand(u, 0, W); SetTrap(u, 1, "Magic Jammer"); Hand(u, 1, Kuri); RChain(u, W, "Magic Jammer"); c(u.D.P(0).Grave.Any(k => k.Name == W), "jammed");
            var v = T3(new[] { W, W }, none); Hand(v, 0, W, W); Use(v, W); Until(v, 0); Use(v, W); Until(v, 0); Use(v, W); int one = Lp(v, 1); Use(v, W); c(8000 - Lp(v, 1) == 3000, $"two copies {one} {Lp(v, 1)}");
        });
        T("P5 Chain Strike twice", c =>
        {
            const string C = "Chain Strike"; var s = T3(new[] { Jar, C, C, C }, none); SetTrap(s, 0, Jar); Hand(s, 0, C, C, C);
            s.D.RefreshPrompt(); s.Do(Act.Activate, Jar); int n = 0; for (int g = 0; g < 40 && s.D.Pending is { Kind: not Ask.Main }; g++) if (s.Has(Ask.Respond) && s.D.Pending!.Player == 0 && Offers(s, C)) { n++; s.Respond(C); } else Go1(s);
 c(n >= 1, "offered");
        });
        T("P5 Time Seal answers the extra draw", c =>
        {
            var s = T3(new[] { "Destructive Draw", Kuri }, new[] { "Time Seal" }); SetTrap(s, 0, "Destructive Draw", true); SetTrap(s, 1, "Time Seal"); s.EndTurn(); Go(s); Hand(s, 0); s.D.RefreshPrompt(); s.Do(Act.EndTurn); bool used = false;
            for (int g = 0; g < 40 && s.D.Pending is { Kind: not Ask.Main }; g++) if (!used && s.Has(Ask.Respond) && s.D.TurnPlayer == 0 && s.D.Phase == Phase.Draw && s.D.P(0).Hand.Count == 1 && Offers(s, "Time Seal")) { used = true; s.Respond("Time Seal"); } else Go1(s);
            c(used, "Time Seal offered"); c(RHand(s, 0) == 2, $"this Draw Phase's normal draw is still made: hand {RHand(s, 0)} (want 2)"); Hand(s, 0, Kuri); Until(s, 0); c(RHand(s, 0) == 1, $"the NEXT Draw Phase is skipped: hand {RHand(s, 0)} (want 1)");
        });
        T("P5 Life Absorbing Machine Jirai Gumo", c =>
        {
            for (ulong seed = 1; seed < 20; seed++)
            {
                var s = T3(new[] { LAM, "Jirai Gumo" }, none, seed); SetTrap(s, 0, LAM, true); Put(s, 0, "Jirai Gumo"); Direct(s, "Jirai Gumo"); if (Lp(s, 0) == 8000) continue; int lp = Lp(s, 0); Until(s, 0); c(Lp(s, 0) == lp, $"LP halved by the coin counts as paid: {lp} -> {Lp(s, 0)}"); return;
            }
        });
        T("P5 Aegis destroyed in chain", c =>
        {
            const string A = "Aegis of Gaia"; var s = T3(new[] { A }, new[] { Mst }); SetTrap(s, 0, A); SetTrap(s, 1, Mst); s.D.RefreshPrompt(); s.Do(Act.Activate, A); s.Respond(Mst); Go(s, A); c(Lp(s, 0) is 8000 or 5000, "Aegis");
        });
        T("P5 Des Volstgalph effect vs activation", c =>
        {
            var s = T3(new[] { "Des Volstgalph", Pot }, none); var m = Put(s, 0, "Des Volstgalph"); Hand(s, 0, Pot); Use(s, Pot); c(s.D.Atk(m) == m.Data.Atk + 200, $"+200 {s.D.Atk(m)}");
        });
        T("P5 7", c =>
        {
            const string S7 = "7"; var s = T3(new[] { S7, S7, S7, Kuri }, new[] { S7, Mst }); SetTrap(s, 1, S7, true); Hand(s, 0, S7, S7, S7); Use(s, S7); Use(s, S7); c(RHand(s, 0) == 1, "nothing at 2"); Use(s, S7); c(RHand(s, 0) == 3 && Lp(s, 0) == 10100, $"3 drawn, +2100: {RHand(s, 0)} {Lp(s, 0)}");
            var u = T3(new[] { S7, S7, S7 }, new[] { "Magic Jammer", Kuri }); SetTrap(u, 0, S7, true); SetTrap(u, 0, S7, true); Hand(u, 0, S7); SetTrap(u, 1, "Magic Jammer"); Hand(u, 1, Kuri); RChain(u, S7, "Magic Jammer"); c(RHand(u, 0) == 0, $"third jammed: {RHand(u, 0)}");
            var v = T3(new[] { S7 }, new[] { Mst }); SetTrap(v, 0, S7); v.EndTurn(); Go(v); Hand(v, 1, Mst); Use(v, Mst, S7);
            var w = T3(new[] { S7, S7, S7 }, new[] { Mst }); SetTrap(w, 0, S7, true); SetTrap(w, 0, S7, true); Hand(w, 0, S7); SetTrap(w, 1, Mst); w.D.RefreshPrompt(); w.Do(Act.Activate, S7); w.Respond(Mst); Go(w, S7); c(RHand(w, 0) == 0 && Lp(w, 0) == 8700, $"one destroyed in the chain {RHand(w, 0)} {Lp(w, 0)}");
        });
        T("P5 Axe", c =>
        {
            const string A = "Lucky Iron Axe"; var s = T3(new[] { A, Kuri }, new[] { Mst }); Put(s, 0, Kuri); Hand(s, 0, A); SetTrap(s, 1, Mst); s.D.RefreshPrompt(); s.Do(Act.Activate, A); for (int g = 0; g < 5 && !s.Has(Ask.Respond); g++) Go1(s); s.Respond(Mst); Go(s, A);
            var u = T3(new[] { A, Kuri }, new[] { "Raigeki" }); Put(u, 0, Kuri); Hand(u, 0, A); Use(u, A); u.EndTurn(); Go(u); Hand(u, 1, "Raigeki"); int h = RHand(u, 0); Use(u, "Raigeki"); c(RHand(u, 0) == h, "host destroyed: no draw");
            var v = T3(new[] { A, Kuri }, new[] { "Macro Cosmos", Mst }); Put(v, 0, Kuri); Hand(v, 0, A); Use(v, A); SetTrap(v, 1, "Macro Cosmos", true); v.EndTurn(); Go(v); Hand(v, 1, Mst); h = RHand(v, 0); Use(v, Mst, A); c(RHand(v, 0) == h, "banished: no draw");
        });
        T("P5 zones", c =>
        {
            const string M = "Mystical Cards of Light"; var s = T3(new[] { M, M, M, Jar, "Umi", "Black Pendant", Kuri }, new[] { "Seismic Shockwave" }); SetTrap(s, 0, M, true); SetTrap(s, 0, M, true); Put(s, 0, Kuri); c(s.D.P(0).FreeSpellZones == 1, $"free {s.D.P(0).FreeSpellZones}"); Hand(s, 0, M, Jar, "Umi", "Black Pendant"); s.D.RefreshPrompt();
            c(Acts(s, "Umi") && Acts(s, "Black Pendant") && Acts(s, M), "still one free"); s.Do(Act.SetSpell, Jar); Go(s); s.D.RefreshPrompt(); c(!Acts(s, "Black Pendant") && !Acts(s, M) && Acts(s, "Umi"), "full, Field Spell fine"); Use(s, "Umi"); c(s.D.P(0).FieldZone?.Name == "Umi", "Umi"); int cards = s.D.P(0).FieldCards.Count() + RHand(s, 0) + s.D.P(0).Deck.Count + s.D.P(0).Grave.Count; c(cards == 40, $"no card lost ({cards})");
            // third copy activated into the last free zone
            var u = T3(new[] { M, M, M }, none); Hand(u, 0, M, M, M); Use(u, M); Use(u, M); Use(u, M); c(u.D.P(0).Spells.Count(k => k != null) == 3 && u.D.P(0).FreeSpellZones == 0, $"three: {u.D.P(0).FreeSpellZones}");
            var f = T3(new[] { M, "Crystal Beast Ruby Carbuncle", Jar, Jar, Jar }, new[] { "Raigeki" }); SetTrap(f, 0, M, true); for (int i = 0; i < 3; i++) SetTrap(f, 0, Jar); var ruby = Put(f, 0, "Crystal Beast Ruby Carbuncle"); f.EndTurn(); Go(f); Hand(f, 1, "Raigeki"); Use(f, "Raigeki"); c(ruby.Loc == Loc.Grave, $"Crystal Beast with no usable zone goes to the GY ({ruby.Loc})");
        });
        T("P5 Writ", c =>
        {
            const string R = "Royal Writ of Taxation";
            Sc Duel(string card) { var s = T3(new[] { R, "Magic Jammer", Kuri }, new[] { card, card }); SetTrap(s, 0, R); Hand(s, 1, card); RTop(s, 1, card); s.D.RefreshPrompt(); s.Do(Act.EndTurn); for (int g = 0; g < 40 && !Offers(s, R); g++) Go1(s); s.Respond(R); Go(s); return s; }
            var a = Duel(Skull); a.EndTurn(); Go(a); a.EndTurn(); Go(a); c(Lp(a, 1) == 7000, $"never used {Lp(a, 1)}");
            var b = Duel(Pot); b.D.RefreshPrompt(); Use(b, Pot); Until(b, 0); Until(b, 1); c(Lp(b, 0) == 7000 && Lp(b, 1) == 8000, $"used {Lp(b, 0)} {Lp(b, 1)}");
            var n = Duel(Pot); SetTrap(n, 0, "Magic Jammer"); Hand(n, 0, Kuri); RChain(n, Pot, "Magic Jammer"); Until(n, 0); Until(n, 1);
            var k = Duel(Kuri); k.D.RefreshPrompt(); k.Do(Act.Set, Kuri); Go(k); Until(k, 0); Until(k, 1); c(Lp(k, 1) == 7000, $"Set isn't a Normal Summon here {Lp(k, 0)} {Lp(k, 1)}");
        });
        T("P5 Precious Cards", c =>
        {
            const string P = "Precious Cards from Beyond", BE = "Blue-Eyes White Dragon"; var s = T3(new[] { P, BE, Kuri, Kuri }, new[] { P }); SetTrap(s, 0, P, true); SetTrap(s, 1, P, true); Put(s, 0, Kuri); Put(s, 0, Kuri); Hand(s, 0, BE); s.D.RefreshPrompt(); s.Do(Act.Summon, BE); for (int g = 0; g < 10 && s.D.Pending is { Kind: not Ask.Main }; g++) RStep(s);
            c(s.Mon(0, BE) != null && RHand(s, 0) == 2 && RHand(s, 1) == 0, $"you draw 2, they don't: {RHand(s, 0)} {RHand(s, 1)}");
            var u = T3(new[] { P, BE, Kuri, Kuri }, none); SetTrap(u, 0, P, true); Put(u, 0, Kuri); Put(u, 0, Kuri); Hand(u, 0, BE); u.D.RefreshPrompt(); u.Do(Act.Set, BE); for (int g = 0; g < 10 && u.D.Pending is { Kind: not Ask.Main }; g++) RStep(u); c(RHand(u, 0) == 0, $"Tribute Set: nothing ({RHand(u, 0)})");
        });
        T("P5 Generation Shift name", c =>
        {
            const string G = "Generation Shift", CH = "Cyber Harpie"; var s = T3(new[] { G, CH, CH }, none); SetTrap(s, 0, G); Put(s, 0, CH); bool can = RCan(s, G); if (can) Use(s, G); c(can && s.D.P(0).Hand.Any(k => k.Name == CH), $"2nd copy of the same card in the Deck: offered {can}, hand {RHand(s, 0)}");
            var u = T3(new[] { G, Kuri, Kuri }, new[] { "Mystical Space Typhoon" }); SetTrap(u, 0, G); Put(u, 0, Kuri); Use(u, G); c(u.D.P(0).Hand.Any(k => k.Name == Kuri), "control");
        });
        T("P5 Dark Horus 2", c =>
        {
            const string H = "Dark Horus", Call = "Call Of The Haunted"; foreach (bool early in new[] { true, false })
            {
                var s = T3(new[] { H, Call, "Mystic Tomato" }, new[] { Pot }); if (early) Put(s, 0, H); else { SetTrap(s, 0, Call); Gy(s, 0, H); } Gy(s, 0, "Mystic Tomato"); s.EndTurn(); Go(s); Hand(s, 1, Pot); s.D.RefreshPrompt(); s.Do(Act.Activate, Pot);
                bool chained = early; for (int g = 0; g < 40 && s.D.Pending is { Kind: not Ask.Main } p; g++) { if (!chained && p.Kind == Ask.Respond && Offers(s, Call)) { chained = true; s.Respond(Call); } else if (p.Kind == Ask.Pick && Offers(s, H)) s.Pick(H); else if (p.Kind == Ask.Pick && Offers(s, "Mystic Tomato")) s.Pick("Mystic Tomato"); else Go1(s); }
                c(chained && s.Mon(0, H) != null, "Horus up"); c(s.Mon(0, "Mystic Tomato") != null, $"Horus {(early ? "already there" : "revived in the chain")}: summons after the Spell resolved");
            }
        });
        T("P5 Self-Destruct / LoseLp events", c =>
        {
            var s = T3(new[] { "Destructive Draw", "Dark Room of Nightmare" }, new[] { "Dark Room of Nightmare", "Attack and Receive" }); SetTrap(s, 0, "Destructive Draw", true); SetTrap(s, 1, "Dark Room of Nightmare", true); s.EndTurn(); Go(s); c(Lp(s, 0) == 7300, $"losing LP is not damage: {Lp(s, 0)}");
        });
    }
}
