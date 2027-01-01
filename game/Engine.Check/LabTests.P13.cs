using PoC.Engine;
using Sc = PoC.Check.Scenarios.Sc;

namespace PoC.Check;

/// 3.0 expansion, patch 13: every card of the group "Summon conditions / Special Summon" against its text.
static partial class LabTests
{
    static void Patch13(Action<string, Action<Action<bool, string>>> T)
    {
        const string Skull = "Summoned Skull", Kuri = "Kuriboh", Mst = "Mystical Space Typhoon", Reborn = "Monster Reborn", Jar = "Jar of Greed", Hole = "Dark Hole", Coh = "Change of Heart", Moon = "Book of Moon", Valley = "Necrovalley", Macro = "Macro Cosmos",
            Duo = "Delinquent Duo", Charity = "Graceful Charity", DM = "Dark Magician", Axe = "Axe Raider", Wall = "Giant Soldier of Stone", Drain = "Skill Drain", Fang = "Silver Fang", Lord = "Luster Dragon", Restrict = "Mask of Restrict";
        string[] none = Array.Empty<string>();
        Card Up(Sc s, int p, string n) => SetTrap(s, p, n, up: true);
        void Turn(Sc s, int n = 1) { while (n-- > 0) { s.EndTurn(); Go(s); } }
        bool May(Sc s, Act a, string card) { s.D.RefreshPrompt(); return s.D.Pending!.Options.Any(o => o.Act == a && o.Card?.Name == card); }
        Card? Sp(Sc s, string card, params string[] want) { int p = s.D.TurnPlayer; s.D.RefreshPrompt(); s.Do(Act.Special, card); Go(s, want); return s.Mon(p, card); }
        Card NS(Sc s, string card, params string[] want) { int p = s.D.TurnPlayer; Hand(s, p, s.D.P(p).Hand.Select(h => h.Name).Append(card).ToArray()); var c = s.D.P(p).Hand.Last(); s.D.RefreshPrompt(); s.Do(Act.Summon, card); Go(s, want); return c; }
        int Ban(Sc s, int p) => s.D.P(p).Banished.Count;
        int Mons(Sc s, int p, string n) => s.D.P(p).MonstersOnField.Count(m => m.Name == n);
        // revived from the GY by Monster Reborn (never properly Summoned): allowed?
        bool Revive(string n) { var s = T3(new[] { n, Reborn }, none); Gy(s, 0, n); Hand(s, 0, Reborn); return Can(s, Reborn); }
        List<string> Pick(Sc s, Action go) { s.D.RefreshPrompt(); go(); for (int g = 0; g < 40 && s.D.Pending is { Kind: not (Ask.Pick or Ask.Main or Ask.Battle) }; g++) Go1(s); return s.Has(Ask.Pick) ? s.D.Pending!.Options.Select(o => o.Card?.Name ?? o.Text ?? "").ToList() : new(); }

        T("P13 Anteatereatingant", c =>
        {
            const string n = "Anteatereatingant"; var s = T3(new[] { n, Jar, Mst }, new[] { Jar, Mst }); Hand(s, 0, n); SetTrap(s, 0, Jar); c(!May(s, Act.Special, n) && !May(s, Act.Summon, n) && !May(s, Act.Set, n), "only 1 Spell/Trap"); SetTrap(s, 0, Mst); SetTrap(s, 1, Jar); SetTrap(s, 1, Mst);
            var a = Sp(s, n, Jar, Mst); c(a != null && InGy(s, 0, Jar) && InGy(s, 0, Mst), "2 sent"); if (a == null) return; Use(s, n, Jar); c(InGy(s, 1, Jar) && Can(s, n), "destroys 1, again"); Use(s, n, Mst); c(InGy(s, 1, Mst) && !Can(s, n) && !CanDirect(s, n), "no attack this turn"); Main2(s); Turn(s, 2); c(CanDirect(s, n), "next turn it attacks"); c(!Revive(n), "not revived");
            var m = T3(new[] { n, Jar, Mst }, new[] { Macro }); Hand(m, 0, n); SetTrap(m, 0, Jar); SetTrap(m, 0, Mst); Up(m, 1, Macro); c(!May(m, Act.Special, n), "Macro Cosmos: can't be sent to the GY");
        });
        T("P13 Athena", c =>
        {
            const string n = "Athena", Shine = "Mystical Shine Ball", Hya = "Shining Angel"; var s = T3(new[] { n, Shine, Hya, Shine, n }, none); Put(s, 0, n); Gy(s, 0, Hya); c(!Can(s, n), "no other Fairy"); Put(s, 0, n); c(!Can(s, n), "not another Athena"); Put(s, 0, Shine, set: true); c(!Can(s, n), "face-down");
            var k = s.Mon(0, Shine)!; k.FaceUp = true; k.Defense = false; int lp = Lp(s, 1); Use(s, n, Shine, Hya); c(s.Mon(0, Hya) != null && InGy(s, 0, Shine), "Summons Shining Angel"); c(lp - Lp(s, 1) == 1200, $"both Athenas: 600 each ({lp - Lp(s, 1)})");
            var o = T3(new[] { n }, new[] { Hya, Kuri }); Put(o, 0, n); Turn(o); lp = Lp(o, 1); NS(o, Hya); c(lp - Lp(o, 1) == 600, "also for the opponent's Fairy"); var q = T3(new[] { n }, new[] { Kuri }); Put(q, 0, n); Turn(q); lp = Lp(q, 1); NS(q, Kuri); c(lp == Lp(q, 1), "Kuriboh: nothing");
            var m = T3(new[] { n, Shine, Hya }, new[] { Macro }); Put(m, 0, n); Put(m, 0, Shine); Gy(m, 0, Hya); Up(m, 1, Macro); c(!Can(m, n), "Macro Cosmos"); var self = T3(new[] { n }, none); lp = Lp(self, 1); Put(self, 0, Skull0(self)); static string Skull0(Sc s) => s.D.P(0).Deck.First(x => x.Data.IsMonster).Name;
        });
        foreach (var (n, ok, bad) in new[] { ("Heavens", Elf, Kuri), ("Stormwinds", "Harpie Lady 1", Kuri), ("Torrent", "7 Colored Fish", Kuri), ("Drought", Axe, Kuri), ("Inferno", "Darkfire Soldier #1", Kuri), ("Abyss", Kuri, Elf) })
            T("P13 Barrier Statue of the " + n, c =>
            {
                string st = "Barrier Statue of the " + n; var s = T3(new[] { st, ok, bad, Reborn }, new[] { ok, bad, Reborn }); Put(s, 0, st); Hand(s, 0, Reborn); Gy(s, 0, bad); c(!Can(s, Reborn), $"no {bad}"); Gy(s, 0, ok); c(Pick(s, () => s.Do(Act.Activate, Reborn)) is var l && l.Contains(ok) && !l.Contains(bad), $"only {ok}"); Go(s, ok); c(s.Mon(0, ok) != null, "Summoned");
                Turn(s); Hand(s, 1, Reborn); foreach (var g in s.D.P(1).Grave.Concat(s.D.P(0).Grave).Where(g => g.Name != bad).ToList()) { s.D.P(g.Owner).Grave.Remove(g); g.Loc = Loc.Deck; s.D.P(g.Owner).Deck.Add(g); } c(!Can(s, Reborn), "also the opponent"); s.Mon(0, st)!.FaceUp = false; c(Can(s, Reborn), "not face-down");
            });
        T("P13 Batteryman Charger", c =>
        {
            const string n = "Batteryman Charger", A = "Batteryman AA"; var s = T3(new[] { n, A, Kuri, n }, none); Put(s, 0, Kuri); var b = NS(s, n, Kuri, A); c(s.Mon(0, A) != null, "from the Deck"); c(s.D.Atk(b) == 1800 + 600 && s.D.Def(b) == 1200 + 600, $"+300 per Thunder ({s.D.Atk(b)})");
            var r = T3(new[] { n, A, Reborn }, none); Gy(r, 0, n); Hand(r, 0, Reborn, A); Use(r, Reborn, n, A); c(r.Mon(0, n) != null && r.Mon(0, A) == null, "only when Normal Summoned");
        });
        T("P13 Batteryman Industrial Strength", c =>
        {
            const string n = "Batteryman Industrial Strength", A = "Batteryman AA", C = "Batteryman C"; var s = T3(new[] { n, A, C, A, Jar }, new[] { Skull, Jar, Valley }); Hand(s, 0, n); Gy(s, 0, A); c(!May(s, Act.Special, n) && !May(s, Act.Summon, n), "1 only"); Gy(s, 0, C); c(Sp(s, n, A, C) != null && Ban(s, 0) == 2, "2 banished");
            Put(s, 1, Skull); SetTrap(s, 1, Jar); c(!Can(s, n), "no Thunder left"); Gy(s, 0, A); Up(s, 1, Valley); c(!Can(s, n), "not for free under Necrovalley"); s.D.P(1).FieldZone!.FaceUp = false; Use(s, n, A, Skull, Jar); c(InGy(s, 1, Skull) && InGy(s, 1, Jar) && Ban(s, 0) == 3 && !Can(s, n), "destroys a monster and a Trap, once"); c(!Revive(n), "not revived");
        });
        T("P13 Fear from the Dark", c =>
        {
            const string n = "Fear from the Dark"; var s = T3(new[] { n, Kuri }, new[] { Duo, Kuri }); Turn(s); Hand(s, 0, n); Hand(s, 1, Duo); Use(s, Duo, n); c(s.Mon(0, n) != null && Mons(s, 0, n) == 1, "Delinquent Duo"); var o = T3(new[] { n, Charity }, none); Hand(o, 0, n, Charity); Use(o, Charity, n); c(InGy(o, 0, n) && o.Mon(0, n) == null, "not by its own side");
            var d = T3(new[] { n }, new[] { "Needle Worm" }); OnTop(d, 0, n); Turn(d); Put(d, 1, "Needle Worm", set: true); d.D.RefreshPrompt(); d.Do(Act.FlipSummon, "Needle Worm"); Go(d); c(d.Mon(0, n) != null, "from the Deck");
            var f = T3(new[] { n }, new[] { Hole }); Put(f, 0, n); Turn(f); Hand(f, 1, Hole); Use(f, Hole); c(f.Mon(0, n) == null, "not from the field");
        });
        T("P13 Chaos Sorcerer", c =>
        {
            const string n = "Chaos Sorcerer"; var s = T3(new[] { n, Elf, Kuri, n }, new[] { Skull, Kuri }); Hand(s, 0, n); Gy(s, 0, Kuri); c(!May(s, Act.Special, n), "no LIGHT"); Gy(s, 0, Elf); c(Sp(s, n) != null && Ban(s, 0) == 2, "Summoned"); Put(s, 1, Skull); var k = Put(s, 1, Kuri, set: true); var l = Pick(s, () => { s.D.RefreshPrompt(); s.Do(Act.Activate, n); }); c(l.Contains(Skull) && !l.Contains(Kuri), "face-up only"); Go(s, Skull);
            c(s.D.P(1).Banished.Any(b => b.Name == Skull) && !Can(s, n) && !CanHit(s, n), "banished, once, no attack"); var a = T3(new[] { n }, new[] { Skull, Axe }); Put(a, 0, n); Put(a, 1, Axe); Put(a, 1, Skull); Hit(a, n, Axe); Main2(a); c(!Can(a, n), "not after attacking"); c(!Revive(n), "not revived");
        });
        T("P13 D.D. Survivor", c =>
        {
            const string n = "D.D. Survivor", Off = "Offerings to the Doomed", Ban1 = "Chaos Sorcerer"; Sc Mk(bool down, string? also = null) { var s = T3(new[] { n, Kuri }, new[] { "Dimensional Fissure", Hole, Moon, Drain, Coh }); var d = Put(s, 0, n); Up(s, 1, "Dimensional Fissure"); if (also != null) Up(s, 1, also); Turn(s); if (down) { Hand(s, 1, Moon); Use(s, Moon, n); } Hand(s, 1, Hole); Use(s, Hole); c(d.Loc == Loc.Banished, "BOARD banished"); return s; }
            var a = Mk(false); Turn(a); c(a.Mon(0, n) != null, "back in the End Phase"); var b = Mk(true); Turn(b); c(b.Mon(0, n) == null, "banished face-down: stays banished"); var k = Mk(false, Drain); Turn(k); c(k.Mon(0, n) != null, "the effect is in the banished pile: Skill Drain doesn't stop it");
            var t = T3(new[] { n }, new[] { "Dimensional Fissure", Hole, Coh }); var u = Put(t, 0, n); Up(t, 1, "Dimensional Fissure"); Turn(t); Hand(t, 1, Coh, Hole); Use(t, Coh, n); c(u.Controller == 1, "BOARD taken"); Use(t, Hole); Turn(t); c(t.Mon(0, n) == null && t.Mon(1, n) == null, "banished from the opponent's side");
        });
        T("P13 D.D. Scout Plane (released): back in the End Phase", c =>
        {
            const string n = "D.D. Scout Plane"; var s = T3(new[] { n }, new[] { "Dimensional Fissure", Hole }); Put(s, 0, n); Up(s, 1, "Dimensional Fissure"); Turn(s); Hand(s, 1, Hole); Use(s, Hole); c(Ban(s, 0) == 1, "BOARD banished"); Turn(s); c(s.Mon(0, n) is { Defense: false }, "face-up Attack Position");
        });
        T("P13 Evil HERO Infernal Gainer (released): back on the 2nd Standby Phase", c =>
        {
            const string n = "Evil HERO Infernal Gainer"; var s = T3(new[] { n, Skull }, none); Put(s, 0, n); Put(s, 0, Skull); Use(s, n, Skull); c(Ban(s, 0) == 1, "BOARD banished"); Turn(s, 2); c(s.Mon(0, n) == null, "not yet"); Turn(s, 2); c(s.Mon(0, n) != null, "back");
        });
        T("P13 D.D.M. - Different Dimension Master", c =>
        {
            const string n = "D.D.M. - Different Dimension Master"; var s = T3(new[] { n, Mst, Skull, Kuri, Mst }, none); Put(s, 0, n); Hand(s, 0, Mst, Mst); c(!Can(s, n), "nothing banished"); var b = Gy(s, 0, Skull); s.D.P(0).Grave.Remove(b); b.Loc = Loc.Banished; b.FaceUp = false; s.D.P(0).Banished.Add(b); c(!Can(s, n), "banished face-down"); b.FaceUp = true;
            Use(s, n, Mst, Skull); c(s.Mon(0, Skull) != null && HandN(s, 0) == 1 && !Can(s, n), "discards a Spell, Summons, once per turn");
        });
        T("P13 Dark Armed Dragon", c =>
        {
            const string n = "Dark Armed Dragon"; var s = T3(new[] { n, Kuri, Kuri, Kuri, Skull }, new[] { Skull, Jar, Valley }); Hand(s, 0, n); Gy(s, 0, Kuri); Gy(s, 0, Kuri); c(!May(s, Act.Special, n), "2 DARK"); Gy(s, 0, Kuri); Gy(s, 0, Skull); c(!May(s, Act.Special, n), "4 DARK"); var k = s.D.P(0).Grave.Last(); s.D.P(0).Grave.Remove(k); k.Loc = Loc.Deck; s.D.P(0).Deck.Add(k);
            c(Sp(s, n) != null && Ban(s, 0) == 0, "exactly 3"); Put(s, 1, Skull); SetTrap(s, 1, Jar); Up(s, 1, Valley); c(!Can(s, n), "not for free under Necrovalley"); s.D.P(1).FieldZone!.FaceUp = false; Use(s, n, Kuri, Skull); Use(s, n, Kuri, Jar); c(InGy(s, 1, Skull) && InGy(s, 1, Jar) && Ban(s, 0) == 2 && Can(s, n), "twice in a turn"); c(!Revive(n), "not revived");
        });
        T("P13 Dark Dust Spirit, Tsukuyomi", c =>
        {
            const string n = "Dark Dust Spirit", Y = "Tsukuyomi"; var s = T3(new[] { n, Kuri }, new[] { Skull, Axe, Wall }); Put(s, 0, Kuri); Put(s, 1, Axe); Put(s, 1, Wall, set: true); NS(s, n, Kuri); c(s.Mon(1, Axe) == null && s.Mon(1, Wall) != null && s.Mon(0, n) != null, "destroys the other face-up ones"); Turn(s); c(Holds(s, 0, n), "back in the End Phase"); c(!Revive(n) && !Revive(Y), "not Special Summoned");
            var y = T3(new[] { Y }, new[] { Skull }); var k = Put(y, 1, Skull); NS(y, Y, Skull); c(!k.FaceUp && k.Defense, "Skull face-down"); Turn(y); c(Holds(y, 0, Y), "back"); var f = T3(new[] { Y }, new[] { Skull, Axe }); Put(f, 0, Y, set: true); Put(f, 1, Skull); var x = Put(f, 1, Axe); Turn(f); Hit(f, Skull, Y, Axe); c(!x.FaceUp || f.D.P(1).MonstersOnField.Any(m => !m.FaceUp), "flipped by an attack too");
            var o = T3(new[] { Y }, none); var me = NS(o, Y); c(!me.FaceUp, "alone: itself");
        });
        T("P13 Dark Grepher", c =>
        {
            const string n = "Dark Grepher", Goldd = "Goldd, Wu-Lord of Dark World"; var s = T3(new[] { n, Goldd, Kuri, Skull, DM }, none); Hand(s, 0, n, Kuri); c(!May(s, Act.Special, n) && May(s, Act.Summon, n), "no Level 5+ DARK"); Hand(s, 0, n, Goldd); c(Sp(s, n) != null && InGy(s, 0, Goldd) && s.Mon(0, Goldd) == null, "Goldd discarded to Summon it: not by a card effect");
            c(!Can(s, n), "no DARK in the hand"); Hand(s, 0, Kuri); Use(s, n, Kuri, DM); c(InGy(s, 0, Kuri) && InGy(s, 0, DM), "discards, sends Dark Magician"); Hand(s, 0, Skull); c(!Can(s, n), "once per turn");
        });
        T("P13 Dark Horus", c =>
        {
            const string n = "Dark Horus", D4 = "Kuriboh", W = "Neo the Magic Swordsman", L4 = "Vorse Raider"; var s = T3(new[] { n, L4, Mst, "Dark Dust Spirit" }, new[] { "Pot of Greed", "Pot of Greed" }); Put(s, 0, n); Gy(s, 0, L4); Hand(s, 0, Mst); SetTrap(s, 1, "Pot of Greed"); Use(s, Mst); c(s.Mon(0, L4) == null, "not in its own turn"); Turn(s); Hand(s, 1, "Pot of Greed"); Use(s, "Pot of Greed", L4); c(s.Mon(0, L4) != null, "opponent's Main Phase");
            var t = T3(new[] { n, Tsuk() }, new[] { "Pot of Greed" }); Put(t, 0, n); Gy(t, 0, Tsuk()); Turn(t); Hand(t, 1, "Pot of Greed"); var l = Pick(t, () => { t.D.RefreshPrompt(); t.Do(Act.Activate, "Pot of Greed"); }); c(l.Count == 0, $"Tsukuyomi can't be Special Summoned: not asked ({string.Join(",", l)})"); static string Tsuk() => "Tsukuyomi";
        });
        T("P13 Desert Twister, Frost and Flame Dragon", c =>
        {
            foreach (var (n, gy, hit) in new[] { ("Desert Twister", new[] { "Harpie Lady 1", "Harpie Lady 1", Axe }, Jar), ("Frost and Flame Dragon", new[] { "Darkfire Soldier #1", "7 Colored Fish", "7 Colored Fish" }, Skull) })
            {
                var s = T3(gy.Concat(new[] { n, Kuri, Kuri }).ToArray(), new[] { Jar, Skull }); Hand(s, 0, n, Kuri, Kuri); Gy(s, 0, gy[0]); Gy(s, 0, gy[1]); c(!May(s, Act.Special, n), $"{n}: 2 are not enough"); Gy(s, 0, gy[2]); c(Sp(s, n) != null && Ban(s, 0) == 3, $"{n}: 3 banished"); SetTrap(s, 1, Jar); Put(s, 1, Skull);
                Use(s, n, Kuri, hit); c(InGy(s, 1, hit) && HandN(s, 0) == 1 && !Can(s, n), $"{n}: destroys {hit}, once"); c(!Revive(n), $"{n}: not revived");
            }
        });
        T("P13 must be Summoned its own way: not by another card from the hand", c =>
        {
            const string n = "Desert Twister", Sh = "Doom Shaman"; var s = T3(new[] { Sh, n, Kuri }, none); var d = Put(s, 0, Sh); d.Vars["gemini"] = 1; Hand(s, 0, n); c(!Can(s, Sh), "Doom Shaman can't bring Desert Twister from the hand"); Hand(s, 0, Kuri); c(Can(s, Sh), "Kuriboh it can");
            var g = T3(new[] { "Gearfried the Iron Knight", "Gearfried the Swordmaster", "Release Restraint" }, none); Put(g, 0, "Gearfried the Iron Knight"); Hand(g, 0, "Release Restraint"); Use(g, "Release Restraint", "Gearfried the Iron Knight"); c(g.Mon(0, "Gearfried the Swordmaster") != null, "by the card its text names");
        });
        T("P13 Diabolos, King of the Abyss", c =>
        {
            const string n = "Diabolos, King of the Abyss", Dbl = "Double Coston"; var s = T3(new[] { n, Kuri, Elf, Kuri, Reborn }, none); Hand(s, 0, n); Put(s, 0, Kuri); Put(s, 0, Elf); c(!May(s, Act.Summon, n), "a LIGHT Tribute doesn't do"); Put(s, 0, Kuri); s.D.RefreshPrompt(); s.Do(Act.Summon, n); Go(s, Kuri, Kuri); c(s.Mon(0, n) != null && s.Mon(0, Elf) != null, "2 DARK"); c(!Revive(n), "not Special Summoned");
            var w = T3(new[] { n, Kuri, Kuri, "DNA Transplant" }, none); Hand(w, 0, n); Put(w, 0, Kuri); Put(w, 0, Kuri); w.D.Linger(99, (q, x, p) => false); SetTrap(w, 0, "DNA Transplant", up: true).Vars["attr"] = 1; w.D.RefreshPrompt(); bool light = w.D.FaceUpMonsters.All(m => !w.D.IsAttr(m, "DARK")); if (light) c(!May(w, Act.Summon, n), "no longer DARK on the field");
            var b = T3(new[] { n, Dbl, Elf }, none); Hand(b, 0, n); Put(b, 0, Dbl); Put(b, 0, Elf); b.D.RefreshPrompt(); var l = Pick(b, () => b.Do(Act.Summon, n)); c(l.Contains(Dbl) && !l.Contains(Elf), $"Double Coston, not Mystical Elf ({string.Join(",", l)})");
            var t = T3(new[] { n, "Cannon Soldier", "Black Luster Soldier", "Black Luster Ritual", "Obelisk the Tormentor", Kuri, Kuri }, none); Put(t, 0, n); Put(t, 0, "Cannon Soldier"); var o = Pick(t, () => { t.D.RefreshPrompt(); t.Do(Act.Activate, "Cannon Soldier"); }); c(o.Count > 0 && !o.Contains(n), $"not for Cannon Soldier's cost ({string.Join(",", o)})"); Go(t);
            var r = T3(new[] { n, DM, Kuri }, none); Put(r, 0, n); Put(r, 0, Kuri); Hand(r, 0, DM); c(May(r, Act.Summon, DM), "for a Tribute Summon it may");
            var x = T3(new[] { n }, new[] { Skull, Kuri }); Put(x, 0, n); OnTop(x, 1, Skull, Kuri); x.EndTurn(); for (int g = 0; g < 30 && !(x.D.Pending is { } p && p.Options.Any(q => q.Text == "Bottom")); g++) Go1(x); int bi = x.D.Pending!.Options.FindIndex(q => q.Text == "Bottom"); c(bi >= 0, "asked in their Draw Phase"); if (bi < 0) return; x.D.Submit(new Command(x.D.Pending!.Player, new[] { bi })); Go(x); c(Holds(x, 1, Kuri) && x.D.P(1).Deck.Last().Name == Skull, "Skull to the bottom before the draw");
        });
        T("P13 Don Turtle", c =>
        {
            const string n = "Don Turtle"; var s = T3(new[] { n, n, n }, none); Hand(s, 0, n, n, n); s.D.RefreshPrompt(); s.Do(Act.Summon, n); Go(s, n, n); c(Mons(s, 0, n) == 3, $"3 on the field ({Mons(s, 0, n)})"); var f = T3(new[] { n, n }, none); Put(f, 0, n, set: true); Hand(f, 0, n); f.D.RefreshPrompt(); f.Do(Act.FlipSummon, n); Go(f, n); c(Mons(f, 0, n) == 2, "Flip Summon too");
        });
        T("P13 Doom Shaman, Il Blud", c =>
        {
            foreach (var (n, m, o) in new[] { ("Doom Shaman", Kuri, Elf), ("Il Blud", "Dragon Zombie", Kuri) })
            {
                var s = T3(new[] { n, m, o, m, Hole }, new[] { m, "Offerings to the Doomed" }); var b = Put(s, 0, n); Gy(s, 0, m); Gy(s, 1, m); c(!Can(s, n), $"{n}: a Normal Monster first"); s.D.RefreshPrompt(); s.Do(Act.Summon, n); Go(s); c(Can(s, n), $"{n}: Gemini Summoned"); Use(s, n, m); c(Mons(s, 0, m) == 1 && !Can(s, n), $"{n}: Summons {m}");
                Put(s, 0, m); Turn(s); Hand(s, 1, "Offerings to the Doomed"); Use(s, "Offerings to the Doomed", n); c(b.Loc == Loc.Grave && Mons(s, 0, m) == 1, $"{n}: the one it Summoned is destroyed, not the other");
            }
        });
        T("P13 Dragonic Knight", c =>
        {
            const string n = "Dragonic Knight", Ftb = "Exiled Force", Tok = "Scapegoat"; var s = T3(new[] { n, Skull }, new[] { Ftb }); Put(s, 0, Skull); Hand(s, 0, n); Turn(s); Put(s, 1, Ftb); s.D.RefreshPrompt(); s.Do(Act.Activate, Ftb); bool u = With(s, n); c(u && s.Mon(0, n) != null && InGy(s, 0, Skull), "Exiled Force's target sent, Dragonic Knight comes");
            var m = T3(new[] { n, Skull }, new[] { Ftb, Macro }); Put(m, 0, Skull); Hand(m, 0, n); Up(m, 1, Macro); Turn(m); Put(m, 1, Ftb); m.D.RefreshPrompt(); m.Do(Act.Activate, Ftb); c(!With(m, n), "Macro Cosmos: can't send it to the GY");
            var f = T3(new[] { n, Jar, Kuri, Kuri, Kuri, Kuri, Kuri }, new[] { "Desert Twister", Kuri }); SetTrap(f, 0, Jar); for (int i = 0; i < 5; i++) Put(f, 0, Kuri); Hand(f, 0, n); Turn(f); Put(f, 1, "Desert Twister"); Hand(f, 1, Kuri); f.D.RefreshPrompt(); f.Do(Act.Activate, "Desert Twister"); c(!With(f, n), "a Trap targeted, no free Monster Zone");
        });
        T("P13 Elemental HERO Stratos", c =>
        {
            const string n = "Elemental HERO Stratos", Sp1 = "Elemental HERO Sparkman"; var s = T3(new[] { n, Sp1 }, new[] { Jar, Mst }); s.D.RefreshPrompt(); Hand(s, 0, n); s.D.RefreshPrompt(); s.Do(Act.Summon, n); for (int g = 0; g < 20 && s.D.Pending is { Kind: not (Ask.Choose or Ask.Main) }; g++) Go1(s); var l = s.D.Pending!.Options.Select(o => o.Text ?? "").ToList(); c(l.Count == 2 && l[0].StartsWith("Add"), $"nothing to destroy: not offered ({string.Join("|", l)})");
            var a = T3(new[] { n, Sp1 }, none); NS(a, n, "Add a HERO from your Deck", Sp1); c(Holds(a, 0, Sp1), "adds Sparkman"); var d = T3(new[] { n, Sp1, Sp1 }, new[] { Jar, Mst, Jar }); Put(d, 0, Sp1); SetTrap(d, 1, Jar); SetTrap(d, 1, Mst); Hand(d, 0, n); d.D.RefreshPrompt(); d.Do(Act.Summon, n); Go(d, "Destroy up to 1 Spells/Traps", Jar); c(InGy(d, 1, Jar) && !InGy(d, 1, Mst) && HandN(d, 0) == 0, "1 other HERO: 1 destroyed");
        });
        T("P13 Evil Dragon Ananta", c =>
        {
            const string n = "Evil Dragon Ananta", R = "Don Turtle"; var s = T3(new[] { n, R, R, Kuri }, new[] { Skull }); Hand(s, 0, n); c(!May(s, Act.Special, n) && !May(s, Act.Summon, n), "no Reptile"); Gy(s, 0, R); Put(s, 0, R); Put(s, 0, Kuri); var a = Sp(s, n); c(a != null && s.D.Atk(a) == 1200 && s.D.Def(a) == 1200 && Ban(s, 0) == 2 && s.Mon(0, Kuri) != null, "all Reptiles: 1200"); Put(s, 1, Skull); s.EndTurn(); Go(s, Skull); c(InGy(s, 1, Skull), "End Phase: destroys 1"); c(!Revive(n), "not revived");
        });
        T("P13 Felgrand Dragon", c =>
        {
            const string n = "Felgrand Dragon"; c(!Revive(n), "never on the field"); var s = T3(new[] { n, Reborn, Skull, Hole }, none); Put(s, 0, n); Hand(s, 0, Hole, Reborn); Use(s, Hole); Gy(s, 0, Skull); Use(s, Reborn, n, Skull); var f = s.Mon(0, n); c(f != null && s.D.Atk(f) == 2800 + 1200, $"revived, +200 x 6 ({(f == null ? 0 : s.D.Atk(f))})");
            var g = T3(new[] { n, Charity, Reborn, Kuri }, none); Hand(g, 0, n, Charity, Kuri); Use(g, Charity, n, Kuri); Hand(g, 0, Reborn); var l = Pick(g, () => { g.D.RefreshPrompt(); g.Do(Act.Activate, Reborn); }); c(!l.Contains(n), "discarded: no");
        });
        T("P13 Field-Commander Rahz", c =>
        {
            const string n = "Field-Commander Rahz"; var s = T3(new[] { n, Axe, n }, none); NS(s, n, Axe); c(s.D.P(0).Deck[0].Name == Axe, "Axe Raider on top"); var r = T3(new[] { n, Axe, Reborn }, none); Gy(r, 0, n); Hand(r, 0, Reborn); Use(r, Reborn, n, Axe); c(r.D.P(0).Deck[0].Name == Axe, "Special Summon too");
        });
        T("P13 Flame Ogre, Vanity's Fiend", c =>
        {
            var s = T3(new[] { "Flame Ogre", Kuri, Kuri }, none); Put(s, 0, Kuri); Put(s, 0, Kuri); NS(s, "Flame Ogre", Kuri, Kuri); c(s.Mon(0, "Flame Ogre") != null && HandN(s, 0) == 1, "draws 1"); c(!Revive("Flame Ogre") && !Revive("Vanity's Fiend"), "not Special Summoned");
            var v = T3(new[] { "Vanity's Fiend", Reborn, Kuri }, new[] { Reborn }); var f = Put(v, 0, "Vanity's Fiend"); Gy(v, 0, Kuri); Hand(v, 0, Reborn); c(!Can(v, Reborn), "I can't"); Turn(v); Hand(v, 1, Reborn); c(!Can(v, Reborn), "nor the opponent"); f.FaceUp = false; c(Can(v, Reborn), "face-down");
        });
        T("P13 Gigaplant", c =>
        {
            const string n = "Gigaplant", Ins = "Petit Moth"; var s = T3(new[] { n, Ins, Ins, Kuri }, new[] { Valley }); Put(s, 0, n); Gy(s, 0, Ins); Gy(s, 0, Kuri); c(!Can(s, n), "a Normal Monster first"); s.D.RefreshPrompt(); s.Do(Act.Summon, n); Go(s); Up(s, 1, Valley); c(!Can(s, n), "Necrovalley"); s.D.P(1).FieldZone!.FaceUp = false; Use(s, n, Ins); c(s.Mon(0, Ins) != null && !Can(s, n), "from the GY, once");
        });
        T("P13 Goldd, Sillva", c =>
        {
            const string G = "Goldd, Wu-Lord of Dark World", V = "Sillva, Warlord of Dark World"; foreach (var n in new[] { G, V }) { var o = T3(new[] { n, Charity, Kuri }, none); Hand(o, 0, n, Charity, Kuri); Use(o, Charity, n, Kuri); c(o.Mon(0, n) != null, $"{n}: discarded by my own effect"); }
            var s = T3(new[] { G }, new[] { Duo, Skull, Jar }); Put(s, 1, Skull); SetTrap(s, 1, Jar); Turn(s); Hand(s, 0, G); Hand(s, 1, Duo); s.D.RefreshPrompt(); s.Do(Act.Activate, Duo); for (int g = 0; g < 60 && !(s.D.Pending is { Kind: Ask.Pick, Max: 2 }); g++) Go1(s); if (s.D.Pending is { Max: 2 } p) s.D.Submit(new Command(p.Player, new[] { p.Options.FindIndex(o => o.Card?.Name == Skull), p.Options.FindIndex(o => o.Card?.Name == Jar) })); Go(s); c(s.Mon(0, G) != null && InGy(s, 1, Skull) && InGy(s, 1, Jar), "Goldd: 2 cards destroyed");
            foreach (int k in new[] { 1, 2, 3 }) { var v = T3(new[] { V }, new[] { Duo, Kuri, Skull, Axe }); Turn(v); Hand(v, 0, V); Hand(v, 1, new[] { Duo, Kuri, Skull, Axe }.Take(k + 1).ToArray()); Use(v, Duo); c(v.Mon(0, V) != null && HandN(v, 1) == (k >= 2 ? k - 2 : k), $"Sillva: {k} in their hand -> {HandN(v, 1)}"); }
        });
        T("P13 Guardian of Order", c =>
        {
            const string n = "Guardian of Order"; var s = T3(new[] { n, n, Elf, Elf }, none); Hand(s, 0, n); Put(s, 0, Elf); c(!May(s, Act.Special, n), "1 LIGHT"); Put(s, 0, Elf); c(Sp(s, n) != null, "2 LIGHT"); Hand(s, 0, n); c(!May(s, Act.Special, n) && !May(s, Act.Summon, n), "only 1");
        });
        T("P13 King Tiger Wanghu", c =>
        {
            const string n = "King Tiger Wanghu"; var s = T3(new[] { n, Elf, Axe, Kuri, Reborn }, new[] { Kuri }); Put(s, 0, n); NS(s, Elf); c(InGy(s, 0, Elf), "my own Mystical Elf too"); Hand(s, 0, Reborn); Use(s, Reborn, Elf); c(InGy(s, 0, Elf), "Special Summon"); Turn(s); NS(s, Kuri); c(InGy(s, 1, Kuri), "the opponent's"); Turn(s); NS(s, Axe); c(s.Mon(0, Axe) != null, "1700 stays"); var f = Put(s, 0, Kuri, set: true); Turn(s, 2); s.D.RefreshPrompt(); s.Do(Act.FlipSummon, Kuri); Go(s); c(f.Loc == Loc.Monster, "not a Flip Summon");
        });
        T("P13 Kuraz the Light Monarch", c =>
        {
            const string n = "Kuraz the Light Monarch"; var s = T3(new[] { n, Kuri, Jar }, new[] { Skull }); Put(s, 0, Kuri); Put(s, 1, Skull); SetTrap(s, 0, Jar); Hand(s, 0, n); int h1 = HandN(s, 1); s.D.RefreshPrompt(); s.Do(Act.Summon, n); for (int g = 0; g < 30 && !(s.D.Pending is { Kind: Ask.Pick, Max: 2 }); g++) Go1(s); var p = s.D.Pending!; s.D.Submit(new Command(p.Player, new[] { p.Options.FindIndex(o => o.Card?.Name == Skull), p.Options.FindIndex(o => o.Card?.Name == Jar) })); Go(s);
            c(InGy(s, 1, Skull) && InGy(s, 0, Jar) && HandN(s, 0) == 1 && HandN(s, 1) == h1 + 1, $"each draws 1 ({HandN(s, 0)}, {HandN(s, 1)})"); c(!CanDirect(s, n), "no attack that turn");
            var f = T3(new[] { n }, none); Put(f, 0, n, set: true); f.D.RefreshPrompt(); f.Do(Act.FlipSummon, n); Go(f); c(CanDirect(f, n), "Flip Summoned it may attack"); var v = T3(new[] { n, Kuri }, new[] { Valley }); Put(v, 0, Kuri); Up(v, 1, Valley); int h = HandN(v, 1); NS(v, n, Kuri, Valley); c(HandN(v, 1) == h + (InGy(v, 1, Valley) ? 1 : 0), "Field Spell");
        });
        T("P13 Mezuki", c =>
        {
            const string n = "Mezuki", Z = "Dragon Zombie"; var s = T3(new[] { n, Z, n }, new[] { Valley }); Gy(s, 0, n); c(!Can(s, n), "alone"); Gy(s, 0, Z); Up(s, 1, Valley); c(!Can(s, n), "Necrovalley"); s.D.P(1).FieldZone!.FaceUp = false; Use(s, n, Z); c(s.Mon(0, Z) != null && Ban(s, 0) == 1, "Dragon Zombie back");
        });
        T("P13 Peten the Dark Clown", c =>
        {
            const string n = "Peten the Dark Clown"; var s = T3(new[] { n, n, Hole }, new[] { Valley }); Put(s, 0, n); Hand(s, 0, Hole); Use(s, Hole, n); c(Mons(s, 0, n) == 1 && Ban(s, 0) == 1, "another from the Deck"); var v = T3(new[] { n, n, Hole }, new[] { Valley }); Put(v, 0, n); Hand(v, 0, Hole); Up(v, 1, Valley); Use(v, Hole, n); c(Mons(v, 0, n) == 0 && Ban(v, 0) == 0, "Necrovalley: not for free");
        });
        T("P13 Princess Pikeru, Princess Curran", c =>
        {
            foreach (var (n, w) in new[] { ("Princess Pikeru", "White Magician Pikeru"), ("Princess Curran", "Ebon Magician Curran") }) { var s = T3(new[] { n, Kuri }, new[] { Skull, Kuri }); Hand(s, 0, n); c(!May(s, Act.Summon, n) && !May(s, Act.Set, n) && !Revive(n), $"{n}: only by Trial of the Princesses"); Put(s, 0, n); Put(s, 0, Kuri, set: true); Put(s, 1, Skull); Put(s, 1, Kuri); int a = Lp(s, 0), b = Lp(s, 1); s.EndTurn(); Go(s); c(a == Lp(s, 0) && b == Lp(s, 1), $"{n}: not in their Standby Phase"); a = Lp(s, 0); b = Lp(s, 1); s.EndTurn(); Go(s); c(n.Contains("Pikeru") ? Lp(s, 0) - a == 1600 : b - Lp(s, 1) == 1200, $"{n}: Standby Phase {Lp(s, 0) - a} / {b - Lp(s, 1)}"); }
        });
        T("P13 Sacred Crane, Vampiric Orchis, Witch Doctor of Sparta", c =>
        {
            var s = T3(new[] { "Sacred Crane", Reborn }, none); Gy(s, 0, "Sacred Crane"); Hand(s, 0, Reborn); Use(s, Reborn, "Sacred Crane"); c(HandN(s, 0) == 1, "Sacred Crane draws"); var k = T3(new[] { "Sacred Crane" }, none); NS(k, "Sacred Crane"); c(HandN(k, 0) == 0, "not Normal Summoned");
            var o = T3(new[] { "Vampiric Orchis", "Des Dendle" }, none); Hand(o, 0, "Vampiric Orchis", "Des Dendle"); o.D.RefreshPrompt(); o.Do(Act.Summon, "Vampiric Orchis"); Go(o, "Des Dendle"); c(o.Mon(0, "Des Dendle") != null, "Des Dendle");
            const string W = "Witch Doctor of Sparta"; var w = T3(new[] { W, "Peten the Dark Clown", "Peten the Dark Clown", Reborn, "Vampiric Orchis" }, none); Put(w, 0, W); int lp = Lp(w, 1); Gy(w, 0, "Vampiric Orchis"); Hand(w, 0, Reborn); Use(w, Reborn, "Vampiric Orchis"); c(lp == Lp(w, 1), "from the GY: no"); Put(w, 0, "Peten the Dark Clown"); w.D.RefreshPrompt(); var t = T3(new[] { W, "Batteryman Charger", "Batteryman AA" }, none); Put(t, 0, W); lp = Lp(t, 1); Put(t, 0, Fang0(t)); NS(t, "Batteryman Charger", Fang0(t), "Batteryman AA"); c(t.Mon(0, "Batteryman AA") != null && lp - Lp(t, 1) == 500, $"from the Deck: 500 ({lp - Lp(t, 1)})"); static string Fang0(Sc s) => Elf;
        });
        T("P13 Sky Scourge Enrise, Sky Scourge Norleras", c =>
        {
            const string E = "Sky Scourge Enrise", N = "Sky Scourge Norleras", F = "Shining Angel"; var s = T3(new[] { E, F, F, F, Kuri }, new[] { Skull }); Hand(s, 0, E); Gy(s, 0, F); Gy(s, 0, F); Gy(s, 0, Kuri); c(!May(s, Act.Special, E), "2 Fairies"); Gy(s, 0, F); c(Sp(s, E) != null && Ban(s, 0) == 4, "Enrise: 4 banished"); Put(s, 1, Skull); Use(s, E, Skull); c(Ban(s, 1) == 1 && !Can(s, E) && !CanDirect(s, E), "banishes 1, no attack");
            var n = T3(new[] { N, F, Kuri, Kuri, Kuri, Axe }, new[] { Skull, Jar, Kuri }); Hand(n, 0, N); Gy(n, 0, F); for (int i = 0; i < 3; i++) Gy(n, 0, Kuri); c(Sp(n, N) != null && Ban(n, 0) == 4, "Norleras"); Put(n, 1, Skull); SetTrap(n, 1, Jar); Hand(n, 0, Axe); Hand(n, 1, Kuri); int lp = Lp(n, 0); Use(n, N); c(lp - Lp(n, 0) == 1000 && !n.D.FieldCards.Any() && HandN(n, 1) == 0 && HandN(n, 0) == 1, "all sent, draws 1"); c(!Revive(E) && !Revive(N), "not revived");
        });
        T("P13 The Agent of Creation - Venus", c =>
        {
            const string n = "The Agent of Creation - Venus", B = "Mystical Shine Ball"; var s = T3(new[] { n, B, B, B }, none); Put(s, 0, n); Hand(s, 0, B); int lp = Lp(s, 0); for (int i = 0; i < 3; i++) Use(s, n, B); c(Mons(s, 0, B) == 3 && lp - Lp(s, 0) == 1500 && !Can(s, n), "3 of them, 1500 LP");
        });
        T("P13 The Dark Creator", c =>
        {
            const string n = "The Dark Creator"; var s = T3(new[] { n, Kuri, Kuri, Kuri, Skull, "Flame Ogre", "Tsukuyomi", "Tsukuyomi" }, new[] { Valley }); Hand(s, 0, n); for (int i = 0; i < 3; i++) Gy(s, 0, Kuri); Gy(s, 0, Skull); c(!May(s, Act.Special, n), "4 DARK"); Gy(s, 0, "Tsukuyomi"); c(Sp(s, n) != null, "5 DARK, no monsters"); Up(s, 1, Valley); c(!Can(s, n), "Necrovalley"); s.D.P(1).FieldZone!.FaceUp = false; Use(s, n, Kuri, Skull); c(s.Mon(0, Skull) != null && Ban(s, 0) == 1 && !Can(s, n), "banishes 1, Summons Skull");
            var t = T3(new[] { n, "Tsukuyomi", "Tsukuyomi", Kuri }, none); Put(t, 0, n); Gy(t, 0, "Tsukuyomi"); Gy(t, 0, "Tsukuyomi"); c(!Can(t, n), "only monsters that can't be Special Summoned"); Gy(t, 0, Kuri); var l = Pick(t, () => { t.D.RefreshPrompt(); t.Do(Act.Activate, n); }); c(!l.Contains(Kuri), $"Kuriboh, the only target, isn't offered to banish ({string.Join(",", l)})"); Go(t, "Tsukuyomi", Kuri); c(t.Mon(0, Kuri) != null, "Kuriboh back"); c(!Revive(n), "not revived");
        });
        T("P13 The Immortal Bushi", c =>
        {
            const string n = "The Immortal Bushi", Gil = "Gilford the Lightning"; var s = T3(new[] { n, Axe, Kuri }, none); Gy(s, 0, n); Gy(s, 0, Axe); Turn(s, 2); c(s.Mon(0, n) != null, "back in the Standby Phase"); var k = T3(new[] { n, Kuri }, none); Gy(k, 0, n); Gy(k, 0, Kuri); Turn(k, 2); c(k.Mon(0, n) == null, "not with a Fiend in the GY"); var m = T3(new[] { n, Kuri }, none); Gy(m, 0, n); Put(m, 0, Kuri); Turn(m, 2); c(m.Mon(0, n) == null, "not with a monster on my field");
            var t = T3(new[] { n, Skull, "Freed the Matchless General", "Cannon Soldier" }, none); Put(t, 0, n); Hand(t, 0, Skull); c(!May(t, Act.Summon, Skull), "not for Summoned Skull"); Hand(t, 0, "Freed the Matchless General"); c(May(t, Act.Summon, "Freed the Matchless General"), "for a Warrior"); Put(t, 0, "Cannon Soldier"); var o = Pick(t, () => { t.D.RefreshPrompt(); t.Do(Act.Activate, "Cannon Soldier"); }); c(!o.Contains(n), "not for a cost");
        });
        T("P13 Theinen the Great Sphinx", c =>
        {
            const string n = "Theinen the Great Sphinx", A = "Andro Sphinx", Te = "Sphinx Teleia"; foreach (bool deck in new[] { false, true }) { var s = T3(new[] { n, A, Te, Hole }, none); Put(s, 0, A); Put(s, 0, Te); if (deck) Hand(s, 0, Hole); else Hand(s, 0, Hole, n); int lp = Lp(s, 0); Use(s, Hole); var t = s.Mon(0, n); c(t != null && s.D.Atk(t) == 6500 && lp - Lp(s, 0) == 1000, $"both destroyed (deck {deck})"); if (t == null) continue; Turn(s); c(s.D.Atk(t) == 3500, "only this turn"); }
            var o = T3(new[] { n, A, Te, Mst, Hole }, new[] { "Offerings to the Doomed" }); Put(o, 0, A); Put(o, 0, Te); Hand(o, 0, n); foreach (var x in new[] { A, Te }) { var q = "Offerings to the Doomed"; } Hand(o, 0, n, Hole); var a = o.Mon(0, A)!; o.D.P(0).Monsters[a.Zone] = null; a.Loc = Loc.Grave; o.D.P(0).Grave.Add(a); Use(o, Hole); c(o.Mon(0, n) == null, "only one of them");
            var c2 = T3(new[] { n, A, Te }, new[] { Hole, Coh }); Put(c2, 0, A); Put(c2, 0, Te); Hand(c2, 0, n); Turn(c2); Hand(c2, 1, Coh, Hole); Use(c2, Coh, A); Use(c2, Hole); c(c2.Mon(0, n) == null, "one was on the opponent's side"); c(!Revive(n), "not revived");
        });
        T("P13 Voltanis the Adjudicator", c =>
        {
            const string n = "Voltanis the Adjudicator", Jam = "Magic Jammer", F = "Shining Angel"; var s = T3(new[] { n, Jam, F, F, Kuri, Axe }, new[] { "Pot of Greed", Skull, Jar, Axe }); Put(s, 0, F); Put(s, 0, F, set: true); Put(s, 0, Axe); SetTrap(s, 0, Jam); Put(s, 1, Skull); SetTrap(s, 1, Jar); Put(s, 1, Axe); Turn(s); Hand(s, 0, n, Kuri); Hand(s, 1, "Pot of Greed"); s.D.RefreshPrompt(); s.Do(Act.Activate, "Pot of Greed"); for (int g = 0; g < 20 && !CanRespond(s, Jam); g++) Go1(s); s.Respond(Jam);
            bool asked = false; for (int g = 0; g < 40 && !asked && s.D.Pending is { Kind: not Ask.Main }; g++) { if (s.D.Pending!.Text.StartsWith("Tribute all")) { asked = true; break; } var p = s.D.Pending!; int i = p.Options.FindIndex(o => o.Card?.Name == Kuri); if (p.Kind == Ask.Pick && i >= 0) s.D.Submit(new Command(p.Player, new[] { i })); else Go1(s); } c(asked, "offered after the Counter Trap"); if (!asked) return;
            int max = 0; for (int g = 0; g < 40 && s.D.Pending is { Kind: not Ask.Main } p; g++) { if (p.Kind == Ask.Pick && p.Text.StartsWith("Destroy up to")) { max = p.Max; s.D.Submit(new Command(p.Player, new[] { 0, 1 })); } else Go1(s); } c(s.Mon(0, n) != null && s.D.P(0).MonstersOnField.Count() == 1 && max == 2, $"2 Fairies, one face-down: up to {max}"); c(s.D.P(1).FieldCards.Count() == 1, "2 destroyed");
        });
        T("P13 White-Horned Dragon", c =>
        {
            const string n = "White-Horned Dragon"; Sc Mk(params string[] up) { var s = T3(new[] { n, Kuri }, new[] { "Pot of Greed", Mst, Jar, Valley, "Kycoo the Ghost Destroyer" }); Put(s, 0, Kuri); Gy(s, 1, "Pot of Greed"); Gy(s, 1, Mst); Gy(s, 1, Jar); foreach (var u in up) if (u == Valley) Up(s, 1, u); else Put(s, 1, u); Hand(s, 0, n); s.D.RefreshPrompt(); s.Do(Act.Summon, n); for (int g = 0; g < 40 && s.D.Pending is { Kind: not Ask.Main } p; g++) { if (p.Kind == Ask.Pick && p.Text.StartsWith("Banish up to")) s.D.Submit(new Command(p.Player, Enumerable.Range(0, p.Options.Count).ToArray())); else Go1(s); } return s; }
            var a = Mk(); c(a.D.Atk(a.Mon(0, n)!) == 2800 && Ban(a, 1) == 2, "2 Spells: +600"); var v = Mk(Valley); c(v.D.Atk(v.Mon(0, n)!) == 2200 && Ban(v, 1) == 0, "Necrovalley"); var k = Mk("Kycoo the Ghost Destroyer"); c(k.D.Atk(k.Mon(0, n)!) == 2200 && Ban(k, 1) == 0, "their Kycoo");
        });
    }
}
