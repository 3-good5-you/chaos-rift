using PoC.Engine;
using Sc = PoC.Check.Scenarios.Sc;

namespace PoC.Check;

/// 3.0 expansion, patch 14: the first 56 cards of the group "Battle-result effects" against their text.
static partial class LabTests
{
    static void Patch14(Action<string, Action<Action<bool, string>>> T)
    {
        const string Skull = "Summoned Skull", Kuri = "Kuriboh", Mst = "Mystical Space Typhoon", Wall = "Giant Soldier of Stone", Pot = "Pot of Greed", Off = "Offerings to the Doomed", Moon = "Book of Moon", Reborn = "Monster Reborn",
            Axe = "Axe Raider", Jar = "Jar of Greed", Macro = "Macro Cosmos", Drain = "Skill Drain", San = "Sangan", Valley = "Necrovalley", Peace = "Messenger of Peace", CoH = "Change of Heart", Bug = "Man-Eater Bug", Lava = "Lava Golem",
            Trex = "Two-Headed King Rex", Beetle = "Girochin Kuwagata", Kycoo = "Kycoo the Ghost Destroyer", Wlk = "Waboku";
        string[] none = Array.Empty<string>();
        Card Up(Sc s, int p, string n) => SetTrap(s, p, n, up: true);
        void Turn(Sc s, int n = 1) { while (n-- > 0) { s.EndTurn(); Go(s); } }
        bool May(Sc s, Act a, string card) { s.D.RefreshPrompt(); return s.D.Pending!.Options.Any(o => o.Act == a && o.Card?.Name == card); }
        // `n` (yours) and `t` (theirs) fight to a tie: they attack (you on turn 3, or they the turn after)
        void Tie(Sc s, Card a, Card b, bool mine, params string[] want) { if (!mine) Turn(s); b.TempAtk += s.D.Atk(a) - s.D.Atk(b); if (mine) Hit(s, a.Name, b.Name, want); else Hit(s, b.Name, a.Name, want); }
        // your `n` fights and dies to a 4000 ATK Skull, attacked (or attacking)
        Card Dies(Sc s, string n, bool attacks = false, bool set = false, params string[] want)
        { var m = s.Mon(0, n) ?? Put(s, 0, n, set: set); var k = s.Mon(1, Skull) ?? Put(s, 1, Skull); if (!attacks && s.D.TurnPlayer == 0) Turn(s); k.TempAtk = 1500; if (attacks) Hit(s, n, Skull, want); else Hit(s, Skull, n, want); return m; }
        int Dmg(Sc s, int p, Action a) { int lp = Lp(s, p); a(); return lp - Lp(s, p); }

        // ------------------------------------------------------------------ it destroys a monster by battle

        T("P14 Absorbing Kid from the Sky, Needle Burrower, Fossil Tusker: destroyed and sent to the GY", c =>
        {
            foreach (var (n, who, amt) in new[] { ("Absorbing Kid from the Sky", 0, -1200), ("Needle Burrower", 1, 2000), ("Fossil Tusker", 1, 400) })
            {
                foreach (bool mine in new[] { true, false })
                { var s = T3(new[] { n }, new[] { Axe }); Put(s, 0, n); var a = Put(s, 1, Axe); if (!mine) Turn(s); a.TempAtk = -1700; int bat = s.D.Atk(s.Mon(0, n)!); int d = Dmg(s, who, () => Hit(s, mine ? n : Axe, mine ? Axe : n)); c(InGy(s, 1, Axe) && d - (who == 1 ? bat : 0) == amt, $"{n}, attacks {mine}: {d}"); }
                var k = T3(new[] { n }, new[] { Axe, Macro }); Put(k, 0, n); Up(k, 1, Macro); Def(Put(k, 1, Axe)); c(Dmg(k, who, () => Hit(k, n, Axe)) == 0 && k.D.P(1).Banished.Count == 1, $"{n}: Macro Cosmos, not sent to the GY");
                var z = T3(new[] { n }, new[] { Axe, Drain }); Put(z, 0, n); Up(z, 1, Drain); Def(Put(z, 1, Axe)); c(Dmg(z, who, () => Hit(z, n, Axe)) == 0, $"{n}: negated");
                var l = T3(new[] { n }, none); Put(l, 0, n); var tok = l.D.MakeToken("Sheep Token", 1, 0, 0); l.D.Place(tok, 1, Loc.Monster); tok.FaceUp = tok.Defense = true; Hit(l, n, "Sheep Token"); c(!l.D.P(1).MonstersOnField.Any() && Lp(l, who) == 8000, $"{n}: a Token isn't sent to the GY");
                var e = T3(new[] { n }, new[] { Kuri }); Put(e, 0, n); var kb = Put(e, 1, Kuri); Tie(e, e.Mon(0, n)!, kb, false); int lv = who == 0 ? -300 : n == "Fossil Tusker" ? 400 : 500; c(8000 - Lp(e, who) == lv && InGy(e, 0, n), $"{n}: both destroyed ({8000 - Lp(e, who)})");
            }
        });
        T("P14 Andro Sphinx (and Sphinx Teleia)", c =>
        {
            const string P = "Pyramid of Light"; foreach (var (n, half) in new[] { ("Andro Sphinx", 850), ("Sphinx Teleia", 575) })
            {
                var s = T3(new[] { n, P, Reborn, Moon }, new[] { Axe, Skull, Axe }); Hand(s, 0, n); c(!May(s, Act.Special, n), $"{n}: Pyramid of Light"); Up(s, 0, P); s.D.P(0).Lp = 500; c(!May(s, Act.Special, n), "500 LP can't pay"); s.D.P(0).Lp = 8000; Put(s, 1, Axe);
                s.D.RefreshPrompt(); s.Do(Act.Special, n); Go(s); var m = s.Mon(0, n)!; c(m != null && Lp(s, 0) == 7500 && !CanHit(s, n), $"{n}: paid 500, no attack this turn"); Main2(s); Turn(s, 2); Def(s.Mon(1, Axe)!); c(Dmg(s, 1, () => Hit(s, n, Axe)) == half, $"{n}: half of the {(half == 850 ? "ATK" : "DEF")}");
                Turn(s); var k = Put(s, 1, Axe); k.TempAtk = 0; int before = Lp(s, 1); int gap = s.D.Atk(m!) - 1700; Hit(s, Axe, n); c(before - Lp(s, 1) == gap, $"{n}: an Attack Position monster ({before - Lp(s, 1)} / {gap})");
                var g = T3(new[] { n, Reborn }, none); Gy(g, 0, n); Hand(g, 0, Reborn); c(!Can(g, Reborn), $"{n}: not from the GY");
                var f = T3(new[] { n }, new[] { Axe }); Put(f, 1, Axe); FlipIt(f, n); c(CanHit(f, n), $"{n}: a Flip Summon may attack");
            }
        });
        T("P14 Aquarian Alessa", c =>
        {
            const string n = "Aquarian Alessa"; var s = T3(new[] { n }, new[] { Kuri, Axe, Pot }); Put(s, 0, n); Put(s, 1, Kuri); Hand(s, 1, Axe, Pot); Hit(s, n, Kuri); c(HandN(s, 1) == 2, "a Normal Monster"); Main2(s); Turn(s, 2); int h = HandN(s, 1); Gemini(s, n); Put(s, 1, TakeBackP(s, 1, Kuri)); Hit(s, n, Kuri); c(HandN(s, 1) == h - 1, "Gemini Summoned: 1 random card");
            foreach (bool mine in new[] { true, false }) { var t = T3(new[] { n }, new[] { Kuri, Axe }); var a = Put(t, 0, n); a.Vars["gemini"] = 1; var k = Put(t, 1, Kuri); Hand(t, 1, Axe); if (!mine) Turn(t); int hh = HandN(t, 1); k.TempAtk = 1200; if (mine) Hit(t, n, Kuri); else Hit(t, Kuri, n); c(HandN(t, 1) == hh && a.Loc == Loc.Grave, $"both destroyed (attacks {mine}): a Normal Monster in the GY"); }
        });
        T("P14 Blue Thunder T-45", c =>
        {
            const string n = "Blue Thunder T-45", Tk = "Thunder Option Token"; var s = T3(new[] { n, Skull, Off }, new[] { Kuri, Kuri }); Put(s, 0, n); Put(s, 1, Kuri); Hit(s, n, Kuri, "Defense Position"); var t = s.Mon(0, Tk); c(t is { Defense: true } && Stat(s, t, 1500, 1500) && s.D.Level(t) == 4 && s.D.Attr(t) == "LIGHT" && s.D.Race(t) == "Machine", "the Token, either position");
            Main2(s); Turn(s, 2); Hand(s, 0, Skull); s.D.P(0).Monsters[s.Mon(0, n)!.Zone] = null; c(!May(s, Act.Summon, Skull), "no Tribute for a Tribute Summon");
            var m = T3(new[] { n }, new[] { Kuri, Macro }); Put(m, 0, n); Up(m, 1, Macro); Put(m, 1, Kuri); Hit(m, n, Kuri); c(m.Mon(0, Tk) != null, "banished instead: still destroyed");
            var f = T3(new[] { n, Axe, Axe, Axe, Wall }, new[] { Kuri }); foreach (var o in new[] { n, Axe, Axe, Axe, Wall }) Put(f, 0, o); Put(f, 1, Kuri); Hit(f, n, Kuri); c(f.Mon(0, Tk) == null, "no free zone"); var x = NoSpecial(T3(new[] { n }, new[] { Kuri })); Put(x, 0, n); Put(x, 1, Kuri); Hit(x, n, Kuri); c(x.Mon(0, Tk) == null, "no Special Summon");
        });
        T("P14 Brain Crusher", c =>
        {
            const string n = "Brain Crusher"; var s = T3(new[] { n }, new[] { Axe, Kuri }); Put(s, 0, n); Put(s, 1, Axe); Gy(s, 1, Kuri); Hit(s, n, Axe); s.EndTurn(); c(s.D.Pending is { Kind: Ask.Pick } p && p.Options.Count == 1 && p.Options[0].Card!.Name == Axe, "only the one it destroyed"); Go(s, Axe); c(s.Mon(0, Axe) != null, "in the End Phase");
            var o = T3(new[] { n }, new[] { Axe }); Put(o, 0, n); Put(o, 1, Axe).TempAtk = -500; Turn(o); o.Mon(1, Axe)!.TempAtk = -500; Hit(o, Axe, n); o.EndTurn(); Go(o, Axe); c(o.Mon(0, Axe) != null, "also in the opponent's turn");
            var d = T3(new[] { n, Axe, CoH }, none); Put(d, 0, n); var a = d.D.P(0).Deck.First(k => k.Name == Axe); d.D.Place(a, 1, Loc.Monster); a.FaceUp = true; Hit(d, n, Axe); d.EndTurn(); Go(d, Axe); c(d.Mon(0, Axe) != null, "a monster of yours they controlled");
            var v = T3(new[] { n, Valley }, new[] { Axe }); Put(v, 0, n); Up(v, 0, Valley); Put(v, 1, Axe); Hit(v, n, Axe); v.EndTurn(); Go(v, Axe); c(v.Mon(0, Axe) == null, "Necrovalley"); var m = T3(new[] { n, Moon }, new[] { Axe, Macro }); Put(m, 0, n); Up(m, 1, Macro); Put(m, 1, Axe); Hit(m, n, Axe); m.EndTurn(); c(m.D.Pending is not { Kind: Ask.Pick }, "not in the GY");
            // taken with Change of Heart: the thief destroyed it; once it is back, its owner did not
            var h = T3(new[] { CoH }, new[] { n, Axe }); Put(h, 1, n); Put(h, 1, Axe); Hand(h, 0, CoH); Use(h, CoH, n); Hit(h, n, Axe); h.EndTurn(); Go(h, Axe); c(h.Mon(1, Axe) == null || h.Mon(0, Axe) != null, "while you controlled it");
        });
        T("P14 Darkblaze Dragon", c =>
        {
            const string n = "Darkblaze Dragon"; var s = T3(new[] { n, Reborn, Moon }, new[] { Axe, Kuri }); Gy(s, 0, n); Hand(s, 0, Reborn, Moon); Put(s, 1, Axe); Use(s, Reborn, n); var d = s.Mon(0, n)!; c(Stat(s, d, 2400, 2000), $"doubled ({s.D.Atk(d)})"); c(Dmg(s, 1, () => Hit(s, n, Axe)) == 700 + 1700, "the destroyed monster's ATK"); Main2(s); Use(s, Moon, n); d.FaceUp = true; c(Stat(s, d, 1200, 1000), "turned face-down: as printed");
            var h = T3(new[] { n, "Polymerization" }, none); var g = Gy(h, 0, n); h.D.P(0).Grave.Remove(g); g.Loc = Loc.Deck; h.D.P(0).Deck.Add(g); Hand(h, 0, n); h.D.SpecialSummon(h.D.P(0).Hand[0], 0); Go(h); c(Stat(h, h.Mon(0, n)!, 1200, 1000), "from the hand: as printed");
            var z = T3(new[] { n, Reborn, Drain }, none); Gy(z, 0, n); Up(z, 0, Drain); Hand(z, 0, Reborn); Use(z, Reborn, n); c(Stat(z, z.Mon(0, n)!, 1200, 1000), "negated");
        });
        T("P14 Darknight Parshath", c =>
        {
            const string n = "Darknight Parshath"; var s = T3(new[] { n, Kuri, Skull, Axe }, new[] { Axe }); var d = Put(s, 0, n); Gy(s, 0, Kuri); Gy(s, 0, Skull); Gy(s, 0, Axe); c(s.D.Atk(d) == 2100, "+100 per DARK in your GY"); Put(s, 1, Axe); Hit(s, n, Axe, Kuri); c(HandN(s, 0) == 1 && s.D.P(0).Banished.Count == 1 && s.D.Atk(d) == 2000, "banish 1, draw 1");
            var o = T3(new[] { n, Kuri }, new[] { Axe }); Put(o, 0, n); Gy(o, 0, Kuri); Put(o, 1, Axe); Hit(o, n, Axe); c(HandN(o, 0) == 0 && InGy(o, 0, Kuri), "optional");
            foreach (var lk in new[] { Kycoo, Valley, "Protector of the Sanctuary" }) { var k = T3(new[] { n, Kuri }, new[] { Axe, lk }); Put(k, 0, n); Gy(k, 0, Kuri); if (lk == Valley) Up(k, 1, lk); else Put(k, 1, lk); Put(k, 1, Axe); Hit(k, n, Axe, Kuri); c(k.D.P(0).Banished.Count == 0 && InGy(k, 0, Kuri), $"not under {lk}"); }
        });
        T("P14 Divine Dragon - Excelion", c =>
        {
            const string n = "Divine Dragon - Excelion", E1 = "+1000 ATK", E2 = "Attack again after destroying", E3 = "Burn the destroyed monster's ATK";
            Sc Up3(int gy, params string[] pick) { var s = T3(new[] { n, n, n, Kuri, Moon }, new[] { Kuri, "Neo the Magic Swordsman", Axe }); for (int i = 0; i < gy; i++) Gy(s, 0, n); Hand(s, 0, n); Put(s, 0, Kuri); s.D.RefreshPrompt(); s.Do(Act.Summon, n); Go(s, pick); return s; }
            var z = Up3(0); c(Stat(z, z.Mon(0, n)!, 1500, 900), "none in the GY"); var a = Up3(1, E1); c(s2(a) == 2500, "+1000"); static int s2(Sc q) => q.D.Atk(q.Mon(0, "Divine Dragon - Excelion")!);
            var b = Up3(1, E2); Put(b, 1, Kuri); Put(b, 1, Axe).TempAtk = -400; Hit(b, n, Kuri); c(CanHit(b, n), "again in a row"); Hit(b, n, Axe); c(!CanHit(b, n), "once"); var b2 = Up3(1, E2); c(Dmg(b2, 1, () => Direct(b2, n)) == 1500 && !CanHit(b2, n), "not after a direct attack");
            var d = Up3(2, E1, E3); Put(d, 1, Axe); c(Dmg(d, 1, () => Hit(d, n, Axe)) == 800 + 1700 && !CanHit(d, n), "2 of them"); d.D.Phase.ToString();
            foreach (bool mine in new[] { true, false }) { var t = Up3(1, E3); Tie(t, t.Mon(0, n)!, Put(t, 1, Axe), mine); c(Lp(t, 1) == 8000 && InGy(t, 1, Axe), $"both destroyed, attacks {mine}: it lost the effect with the field"); }
        });
        T("P14 Divine Knight Ishzark", c =>
        {
            const string n = "Divine Knight Ishzark"; var s = T3(new[] { n }, new[] { San, Kuri }); Put(s, 0, n); var g = Put(s, 1, San); Hit(s, n, San); c(g.Loc == Loc.Banished && HandN(s, 1) == 0, "banished, never in the GY (Sangan)");
            foreach (bool mine in new[] { true, false }) { var t = T3(new[] { n }, new[] { Axe }); var m = Put(t, 0, n); var a = Put(t, 1, Axe); Tie(t, m, a, mine); c(a.Loc == Loc.Banished && m.Loc == Loc.Grave, $"both destroyed, attacks {mine}"); }
            var d = T3(new[] { n }, new[] { Axe, Drain }); Put(d, 0, n); Up(d, 1, Drain); var x = Put(d, 1, Axe); Hit(d, n, Axe); c(x.Loc == Loc.Grave, "negated"); var v = T3(new[] { n }, new[] { Axe, Valley }); Put(v, 0, n); Up(v, 1, Valley); var y = Put(v, 1, Axe); Hit(v, n, Axe); c(y.Loc == Loc.Banished, "from the field: Necrovalley doesn't matter");
        });
        T("P14 Element Doom, Element Soldier", c =>
        {
            const string D = "Element Doom", S = "Element Soldier"; foreach (var n in new[] { D, S }) foreach (bool earth in new[] { true, false })
            { var s = T3(new[] { n, Wall }, new[] { San, Axe }); Put(s, 0, n); if (earth) Put(s, 0, Wall); Put(s, 1, San); Hit(s, n, San, San); c(HandN(s, 1) == (earth ? 0 : 1), $"{n}, EARTH {earth}: Sangan"); }
            var w = T3(new[] { D, Beetle }, new[] { Kuri, San }); Put(w, 0, D); Put(w, 0, Beetle); Put(w, 1, Kuri); Put(w, 1, San); Hit(w, D, Kuri); c(CanHit(w, D), "WIND: once again"); Hit(w, D, San); c(!CanHit(w, D), "in a row, once"); var nw = T3(new[] { D }, new[] { Kuri, San }); Put(nw, 0, D); Put(nw, 1, Kuri); Put(nw, 1, San); Hit(nw, D, Kuri); c(!CanHit(nw, D), "no WIND");
            foreach (bool water in new[] { true, false }) { var s = T3(new[] { CoH, "7 Colored Fish" }, new[] { S }); var m = Put(s, 1, S); if (water) Put(s, 0, "7 Colored Fish"); Hand(s, 0, CoH); if (Can(s, CoH)) Use(s, CoH, S); c((m.Controller == 0) == !water, $"WATER {water}: control"); }
        });
        T("P14 Guardian Baou", c =>
        {
            const string n = "Guardian Baou", B = "Wicked-Breaking Flamberge - Baou"; var s = T3(new[] { n, B, Reborn, n, Kuri }, new[] { San, Kuri }); Hand(s, 0, n); c(!May(s, Act.Summon, n), "no Normal Summon without the Flamberge"); Gy(s, 0, n); Hand(s, 0, Reborn); c(!Can(s, Reborn), "no Special Summon");
            var f = Put(s, 0, n, set: true); f.SetTurn = 0; c(!May(s, Act.FlipSummon, n), "no Flip Summon"); Put(s, 0, Kuri); var fl = Up(s, 0, B); fl.EquippedTo = s.Mon(0, Kuri); c(May(s, Act.FlipSummon, n) && Can(s, Reborn), "with it: both"); s.Do(Act.FlipSummon, n); Go(s); var g = s.Mon(0, n)!;
            Put(s, 1, San); g.TempAtk = 1000; Hit(s, n, San, San); c(s.D.Atk(g) == 2800 && HandN(s, 1) == 0, $"+1000 ({s.D.Atk(g)}), Sangan negated");
            var m = T3(new[] { n }, new[] { Kuri, Macro }); var gm = Put(m, 0, n); Up(m, 1, Macro); Put(m, 1, Kuri); Hit(m, n, Kuri); c(m.D.Atk(gm) == 800, "not sent to the GY");
            foreach (var (gd, w) in new[] { ("Guardian Elma", "Butterfly Dagger - Elma"), ("Guardian Grarl", "Gravity Axe - Grarl"), ("Guardian Kay'est", "Rod of Silence - Kay'est"), ("Guardian Tryce", "Twin Swords of Flashing Light - Tryce"), ("Guardian Ceal", "Shooting Star Bow - Ceal") }) { var e = T3(new[] { gd, w, Kuri }, none); Put(e, 0, gd, set: true); c(!May(e, Act.FlipSummon, gd), $"{gd}: no Flip Summon"); Put(e, 0, Kuri); Up(e, 0, w).EquippedTo = e.Mon(0, Kuri); c(May(e, Act.FlipSummon, gd), $"{gd}: with {w}"); }
        });
        T("P14 Dark Ruler Ha Des, Harpie Lady 2", c =>
        {
            const string H = "Dark Ruler Ha Des", L = "Harpie Lady 2"; foreach (var n in new[] { Skull, Axe, H }) { var s = T3(new[] { H, Skull, Axe, H }, new[] { San }); if (n != H) Put(s, 0, H); Put(s, 0, n); Put(s, 1, San); Hit(s, n, San, San); c(HandN(s, 1) == (n == Axe ? 1 : 0), $"{n} destroys Sangan"); }
            var o = T3(new[] { San }, new[] { H, Axe }); Put(o, 1, H); Put(o, 1, Axe).TempAtk = -1700; Put(o, 0, San); Hit(o, San, Axe); Main2(o); Turn(o); Hit(o, H, San, San); c(HandN(o, 0) == 0, "in the opponent's hands"); var g = T3(new[] { H, Reborn }, none); Gy(g, 0, H); Hand(g, 0, Reborn); c(!Can(g, Reborn), "not from the GY");
            foreach (var n in new[] { L, Skull }) { var s = T3(new[] { L, Skull }, new[] { Bug, San }); Put(s, 0, L); if (n == Skull) Put(s, 0, Skull); Put(s, 1, Bug, set: true); Hit(s, n, Bug, L); c((s.Mon(0, L) != null) == (n == L), $"{n} destroys Man-Eater Bug"); }
            var e = T3(new[] { L }, new[] { San }); Put(e, 0, L); Put(e, 1, San); Hit(e, L, San, San); c(HandN(e, 1) == 1, "Flip monsters only"); c(Scripts.NameOf(e.Mon(0, L)!) == "Harpie Lady", "always Harpie Lady");
        });
        T("P14 Helping Robo for Combat", c =>
        {
            const string n = "Helping Robo for Combat"; var s = T3(new[] { n, Pot, Mst }, new[] { Axe }); Put(s, 0, n); Def(Put(s, 1, Axe)); Hand(s, 0, Pot); OnTop(s, 0, Mst); int d = DeckN(s, 0); Hit(s, n, Axe, Pot); c(Holds(s, 0, Mst) && HandN(s, 0) == 1 && DeckN(s, 0) == d && s.D.P(0).Deck[^1].Name == Pot, "draw 1, then 1 to the bottom");
            var p = T3(new[] { n, Pot }, new[] { Axe, "Protector of the Sanctuary" }); Put(p, 0, n); Put(p, 1, "Protector of the Sanctuary"); Def(Put(p, 1, Axe)); Hand(p, 0, Pot); Hit(p, n, Axe, Pot); c(HandN(p, 0) == 1, "no draw: nothing goes back");
        });

        // ------------------------------------------------------------------ it is destroyed by battle

        T("P14 Birdface, Gokipon, Howling Insect", c =>
        {
            foreach (var (n, get, bad) in new[] { ("Birdface", "Harpie Lady 1", Beetle), ("Gokipon", "Gokipon", Beetle), ("Howling Insect", "Howling Insect", Beetle) })
            {
                bool field = n == "Howling Insect"; Sc N(params string[] theirs) => T3(new[] { n, get, bad, Off }, new[] { Skull }.Concat(theirs).ToArray());
                foreach (bool att in new[] { true, false }) { var s = N(); Dies(s, n, attacks: att, want: get); c(field ? s.Mon(0, get) != null : Holds(s, 0, get), $"{n}, attacks {att}"); }
                var b = N(); Dies(b, n, want: bad); c(!Holds(b, 0, bad) && b.Mon(0, bad) == null, $"{n}: optional, not {bad}"); var fd = N(); Dies(fd, n, set: true, want: get); c(field ? fd.Mon(0, get) != null : Holds(fd, 0, get), $"{n}: attacked face-down");
                var m = N(Macro); Up(m, 1, Macro); Dies(m, n, want: get); c(!Holds(m, 0, get) && m.Mon(0, get) == null, $"{n}: banished"); var e = N(); Put(e, 0, n); Hand(e, 0, Off); Use(e, Off, n); c(HandN(e, 0) == 0 && !e.D.P(0).MonstersOnField.Any(), $"{n}: not by a card effect"); var dr = N(Drain); Up(dr, 1, Drain); Dies(dr, n, want: get); c(field ? dr.Mon(0, get) != null : Holds(dr, 0, get), $"{n}: Skill Drain doesn't reach the GY");
            }
        });
        T("P14 D.D. Assailant", c =>
        {
            const string n = "D.D. Assailant"; foreach (bool att in new[] { true, false }) { var s = T3(new[] { n }, new[] { Skull }); var a = Dies(s, n, attacks: att); c(a.Loc == Loc.Banished && s.D.P(1).Banished.Count == 1, $"attacks {att}"); }
            var m = T3(new[] { n }, new[] { Skull, Macro }); Up(m, 0 + 1, Macro); Dies(m, n); c(m.D.P(1).Banished.Count == 1, "Macro Cosmos doesn't stop it"); var v = T3(new[] { n }, new[] { Skull, Valley }); Up(v, 1, Valley); var va = Dies(v, n); c(va.Loc == Loc.Banished && v.D.P(1).Banished.Count == 1, "from the field: nor Necrovalley");
            var z = T3(new[] { n }, new[] { Skull, Drain }); Up(z, 1, Drain); var za = Dies(z, n); c(za.Loc == Loc.Grave && z.Mon(1, Skull) != null, "Skill Drain does"); var h = T3(new[] { n }, new[] { Skull, "Dark Ruler Ha Des" }); Put(h, 1, "Dark Ruler Ha Des"); Dies(h, n); c(h.Mon(1, Skull) != null && InGy(h, 0, n), "so does Ha Des");
            foreach (bool mine in new[] { true, false }) { var t = T3(new[] { n }, new[] { Axe }); var a = Put(t, 0, n); var b = Put(t, 1, Axe); Tie(t, a, b, mine); c(a.Loc == Loc.Banished && b.Loc == Loc.Banished, $"both destroyed, attacks {mine} ({a.Loc}, {b.Loc})"); }
            var w = T3(new[] { n }, new[] { Skull, CoH }); Put(w, 0, n); Turn(w); Hand(w, 1, CoH); Use(w, CoH, n); var q = w.D.P(0).Deck.First(k => k.Name == "Mystical Elf"); w.D.Place(q, 0, Loc.Monster); q.FaceUp = true; q.TempAtk = 3000; Hit(w, n, "Mystical Elf"); c(q.Loc == Loc.Banished && InB(w, 0, n), "taken by the opponent: your monster is the opponent's");
            var o = T3(new[] { n, Off }, new[] { Skull }); Put(o, 0, n); Put(o, 1, Skull); Hand(o, 0, Off); Use(o, Off, n); c(InGy(o, 0, n), "not by a card effect"); static bool InB(Sc s, int p, string k) => s.D.P(p).Banished.Any(b => b.Name == k);
        });
        T("P14 Destruction Cyclone, Firestorm Prominence", c =>
        {
            foreach (var (n, same) in new[] { ("Destruction Cyclone", Beetle), ("Firestorm Prominence", "Darkfire Soldier #1") })
            {
                var s = T3(new[] { n, same, Axe }, new[] { Skull, same, same }); Put(s, 0, same); Put(s, 0, Axe); Put(s, 1, same); Put(s, 1, same, set: true); Dies(s, n); c(s.D.AllMonsters.Count() == 2 && s.D.AllMonsters.All(m => m.Name == same && m.FaceUp), $"{n}: all face-down and other monsters ({string.Join(", ", s.D.AllMonsters)})");
                var o = T3(new[] { n, Axe, Off }, none); Put(o, 0, n); Put(o, 0, Axe); Hand(o, 0, Off); Use(o, Off, n); c(o.Mon(0, Axe) != null, $"{n}: by battle only");
                // the monster dying beside it is destroyed by the battle: its own "destroyed by battle" effect works
                foreach (bool mine in new[] { true, false }) { var t = T3(new[] { n }, new[] { "Shining Angel", "Shining Angel" }); var a = Put(t, 0, n); var b = Put(t, 1, "Shining Angel"); Tie(t, a, b, mine, "Shining Angel"); c(a.Loc == Loc.Grave && b.Loc == Loc.Grave && !t.D.P(1).Deck.Any(k => k.Name == "Shining Angel"), $"{n} and Shining Angel both destroyed, attacks {mine}"); }
            }
        });
        T("P14 Fox Fire", c =>
        {
            const string n = "Fox Fire"; foreach (bool att in new[] { true, false }) foreach (bool set in new[] { false, true })
            { if (att && set) continue; var s = T3(new[] { n }, new[] { Skull }); var f = Dies(s, n, attacks: att, set: set); c(f.Loc == Loc.Grave, "BOARD destroyed"); s.EndTurn(); Go(s); c((f.Loc == Loc.Monster) == !set, $"attacks {att}, set {set}: back in the End Phase"); }
            var z = T3(new[] { n }, new[] { Skull, Drain }); Up(z, 1, Drain); var zf = Dies(z, n); z.EndTurn(); Go(z); c(zf.Loc == Loc.Monster, "Skill Drain doesn't reach the GY"); var v = T3(new[] { n }, new[] { Skull, Valley }); Up(v, 1, Valley); var vf = Dies(v, n); v.EndTurn(); Go(v); c(vf.Loc == Loc.Grave, "Necrovalley");
            var r = T3(new[] { n }, new[] { Skull, Reborn, Off }); var rf = Dies(r, n); Main2(r); Hand(r, 1, Reborn, Off); Use(r, Reborn, n); Use(r, Off, n); c(rf.Loc == Loc.Grave, "BOARD revived, then destroyed by a card"); r.EndTurn(); Go(r); c(rf.Loc == Loc.Grave, "not the same stay in the GY");
            var m = T3(new[] { n, Moon }, new[] { Skull, Axe }); var mf = Def(Put(m, 0, n)); Put(m, 1, Skull); var ax = Put(m, 1, Axe); SetTrap(m, 0, Moon); Turn(m); ax.TempAtk = -1700; Hit(m, Axe, n); c(mf.Loc == Loc.Monster, "BOARD survives the first attack"); m.D.TurnDown(mf); Hit(m, Skull, n); m.EndTurn(); Go(m); c(mf.Loc == Loc.Grave, "face-down at the second attack");
            var t = T3(new[] { n, Skull }, none); Put(t, 0, n); Hand(t, 0, Skull); c(!May(t, Act.Summon, Skull), "no Tribute for a Tribute Summon");
        });
        T("P14 Gigantes", c =>
        {
            const string n = "Gigantes"; var s = T3(new[] { n, Wall, Peace, Axe }, new[] { Skull, Jar, Valley, Kuri }); Hand(s, 0, n); Gy(s, 0, Wall); c(May(s, Act.Special, n) && !May(s, Act.Summon, n) && !May(s, Act.Set, n), "by banishing 1 EARTH"); s.Do(Act.Special, n); Go(s, Wall); c(s.D.P(0).Banished.Count == 1, "banished"); SetTrap(s, 0, Peace); SetTrap(s, 1, Jar); Up(s, 1, Valley); Dies(s, n); c(!s.D.FieldCards.Any(k => k.Loc != Loc.Monster), "every Spell and Trap");
            var o = T3(new[] { n, Off }, new[] { Jar }); Put(o, 0, n); SetTrap(o, 1, Jar); Hand(o, 0, Off); Use(o, Off, n); c(o.D.P(1).SpellsOnField.Any(), "by battle only");
        });
        T("P14 Harvest Angel of Wisdom", c =>
        {
            const string n = "Harvest Angel of Wisdom", J = "Magic Jammer"; var s = T3(new[] { n, J, Jar }, new[] { Skull }); Gy(s, 0, J); Gy(s, 0, Jar); Dies(s, n, want: J); c(Holds(s, 0, J), "a Counter Trap"); var o = T3(new[] { n, J, Jar }, new[] { Skull }); Gy(o, 0, Jar); Dies(o, n, want: Jar); c(!Holds(o, 0, Jar), "not another Trap");
            var v = T3(new[] { n, J }, new[] { Skull, Valley }); Up(v, 1, Valley); Gy(v, 0, J); Dies(v, n, want: J); c(InGy(v, 0, J), "Necrovalley"); var m = T3(new[] { n, J }, new[] { Skull, Macro }); Up(m, 1, Macro); Gy(m, 0, J); Dies(m, n, want: J); c(!Holds(m, 0, J), "banished");
        });
        T("P14 Black Ptera", c =>
        {
            const string n = "Black Ptera"; var s = T3(new[] { n }, new[] { Skull }); var p = Dies(s, n); c(p.Loc == Loc.Grave, $"destroyed by battle: it stays ({p.Loc})"); var o = T3(new[] { n, Off }, none); Put(o, 0, n); Hand(o, 0, Off); Use(o, Off, n); c(Holds(o, 0, n), "by a card effect: back to the hand");
            var t = T3(new[] { n, Skull }, none); Put(t, 0, n); Hand(t, 0, Skull); t.D.RefreshPrompt(); t.Do(Act.Summon, Skull); Go(t, n); c(Holds(t, 0, n) && t.Mon(0, Skull) != null, "Tributed"); var d = T3(new[] { n, Off }, none); Put(d, 0, n, set: true); Hand(d, 0, "Mystical Elf"); d.D.Destroy(d.Mon(0, n)!, d.D.P(0).Hand[0]); Go(d); c(Holds(d, 0, n), "face-down too");
            var h = T3(new[] { n, "Monster Reincarnation", Kuri }, none); Gy(h, 0, Kuri); Hand(h, 0, "Monster Reincarnation", n); Use(h, "Monster Reincarnation", n, Kuri); c(InGy(h, 0, n), "not from the hand"); var v = T3(new[] { n, Off, Valley }, none); Put(v, 0, n); Up(v, 0, Valley); Hand(v, 0, Off); Use(v, Off, n); c(InGy(v, 0, n), "Necrovalley");
        });
        T("P14 Grave Protector", c =>
        {
            const string n = "Grave Protector"; var s = T3(new[] { n, Skull }, new[] { San, Kuri }); Put(s, 0, n); Put(s, 0, Skull); var g = Put(s, 1, San); int gys = 0; s.D.OnEvent += e => { if (e.Kind == EvKind.ToGrave && e.Card == g) gys++; }; Hit(s, Skull, San, San); c(g.Loc == Loc.Deck && gys == 0 && HandN(s, 1) == 0, $"into the Deck, never in the GY ({g.Loc}, {gys}, hand {HandN(s, 1)})");
            var self = T3(new[] { n }, new[] { Skull }); var p = Dies(self, n); c(p.Loc == Loc.Deck, "also itself"); var fd = T3(new[] { n, Skull }, new[] { Axe }); Put(fd, 0, n, set: true); Put(fd, 0, Skull); var a = Put(fd, 1, Axe); Hit(fd, Skull, Axe); c(a.Loc == Loc.Grave, "face-down: no");
            var x = T3(new[] { n, Skull }, new[] { Axe, Drain }); Put(x, 0, n); Put(x, 0, Skull); Up(x, 1, Drain); var b = Put(x, 1, Axe); Hit(x, Skull, Axe); c(b.Loc == Loc.Grave, "negated: no"); var o = T3(new[] { n, Off }, new[] { Axe }); Put(o, 0, n); var k = Put(o, 1, Axe); Hand(o, 0, Off); Use(o, Off, Axe); c(k.Loc == Loc.Grave, "by a card effect: no");
            var t = T3(new[] { n, Skull }, new[] { Axe }); Put(t, 0, n); var sk = Put(t, 0, Skull); var ax = Put(t, 1, Axe); Tie(t, sk, ax, true); c(sk.Loc == Loc.Deck && ax.Loc == Loc.Deck && t.D.P(0).Deck.Contains(sk) && t.D.P(1).Deck.Contains(ax), "both destroyed: each in its owner's Deck");
        });

        T("P14 Chthonian Blast between the two monsters of a tie", c =>
        {
            const string C = "Chthonian Blast"; foreach (bool other in new[] { true, false })
            { var s = T3(new[] { Axe, C }, new[] { Axe, Skull }); var a = Put(s, 0, Axe); var b = Put(s, 1, Axe); if (other) Put(s, 1, Skull); SetTrap(s, 0, C); Turn(s); s.D.RefreshPrompt(); Hit0(s); bool used = With(s, C); c(a.Loc == Loc.Grave && b.Loc == Loc.Grave && used == other && (s.Mon(1, Skull) == null) && Lp(s, 0) == (other ? 6750 : 8000), $"the other monster, not the dying one ({used}, {Lp(s, 0)})"); }
            void Hit0(Sc s) { ToBattle(s); s.D.RefreshPrompt(); s.Do(Act.Attack, Axe, Axe); }
        });

        // ------------------------------------------------------------------ it inflicts battle damage

        T("P14 Aswan Apparition", c =>
        {
            const string n = "Aswan Apparition"; var s = T3(new[] { n, Jar, Pot }, none); Put(s, 0, n); Gy(s, 0, Jar); Gy(s, 0, Pot); Direct(s, n, Jar); c(s.D.P(0).Deck[0].Name == Jar && InGy(s, 0, Pot), "a Trap on top of the Deck"); var o = T3(new[] { n, Jar }, none); Put(o, 0, n); Gy(o, 0, Jar); Direct(o, n); c(InGy(o, 0, Jar), "optional");
            var v = T3(new[] { n, Jar }, new[] { Valley }); Put(v, 0, n); Up(v, 1, Valley); Gy(v, 0, Jar); Direct(v, n, Jar); c(InGy(v, 0, Jar), "Necrovalley"); var w = T3(new[] { n, Jar }, new[] { Wlk }); Put(w, 0, n); Gy(w, 0, Jar); w.D.TurnFlags.Add("nobattledamage1"); Direct(w, n, Jar); c(InGy(w, 0, Jar), "no damage, no effect");
        });
        T("P14 Aztekipede, Doom Dozer", c =>
        {
            foreach (var (n, k) in new[] { ("Aztekipede, the Worm Warrior", 1), ("Doom Dozer", 2) })
            {
                var s = T3(new[] { n, Beetle, "Howling Insect", Axe, Reborn }, new[] { Pot }); Hand(s, 0, n); Gy(s, 0, Axe); if (k == 2) Gy(s, 0, Beetle); c(!May(s, Act.Special, n) && !May(s, Act.Summon, n) && !May(s, Act.Set, n), $"{n}: {k} Insects"); if (k == 1) Gy(s, 0, Beetle); else Gy(s, 0, "Howling Insect");
                s.D.RefreshPrompt(); s.Do(Act.Special, n); Go(s, Beetle, "Howling Insect"); var m = s.Mon(0, n)!; c(s.D.P(0).Banished.Count == k && InGy(s, 0, Axe), $"{n}: banished {k}"); OnTop(s, 1, Pot); Direct(s, n); c(InGy(s, 1, Pot) && s.D.P(1).Grave.Count == 1, $"{n}: the top card of their Deck");
                Main2(s); s.D.P(0).Monsters[m.Zone] = null; m.Loc = Loc.Grave; s.D.P(0).Grave.Add(m); foreach (var o in s.D.P(0).Grave.Where(q => q != m).ToList()) { s.D.P(0).Grave.Remove(o); o.Loc = Loc.Deck; s.D.P(0).Deck.Add(o); } Hand(s, 0, Reborn); s.D.P(1).Grave.Clear(); c(!Can(s, Reborn), $"{n}: no other way, also after its Summon");
            }
        });
        T("P14 Brron, Mad King of Dark World", c =>
        {
            const string n = "Brron, Mad King of Dark World", B = "Broww, Huntsman of Dark World"; var s = T3(new[] { n, B, Pot }, none); Put(s, 0, n); Hand(s, 0, B, Pot); Direct(s, n, B); c(InGy(s, 0, B) && HandN(s, 0) == 2, "discards 1: Broww draws (a card effect, not a cost)"); var o = T3(new[] { n, Pot }, none); Put(o, 0, n); Hand(o, 0, Pot); Direct(o, n); c(HandN(o, 0) == 1, "optional");
            var t = T3(new[] { n, Pot }, new[] { Axe }); Put(t, 0, n); Def(Put(t, 1, Axe)); Hand(t, 0, Pot); Hit(t, n, Axe, Pot); c(HandN(t, 0) == 1, "no damage");
        });
        T("P14 Dark Scorpion - Cliff the Trap Remover, Dark Scorpion Burglars", c =>
        {
            const string C = "Dark Scorpion - Cliff the Trap Remover", B = "Dark Scorpion Burglars", D = "Destroy 1 Spell/Trap", M = "Mill the top 2 of their Deck", No = "Nothing";
            var s = T3(new[] { C }, new[] { Jar }); Put(s, 0, C); SetTrap(s, 1, Jar); Direct(s, C, D, Jar); c(InGy(s, 1, Jar) && s.D.P(1).Grave.Count == 1, D); var m = T3(new[] { C }, new[] { Jar }); Put(m, 0, C); SetTrap(m, 1, Jar); Direct(m, C, M); c(m.D.P(1).Grave.Count == 2 && !InGy(m, 1, Jar), M); var z = T3(new[] { C }, none); Put(z, 0, C); Direct(z, C, No); c(z.D.P(1).Grave.Count == 0, "optional");
            List<string> Opts(Sc q) { ToBattle(q); q.D.RefreshPrompt(); var p = q.D.Pending!; q.D.Submit(new Command(p.Player, new[] { p.Options.FindIndex(o => o.Act == Act.Attack && o.Target == null) })); while (q.Has(Ask.Respond)) q.Pass(); return q.D.Pending is { Kind: Ask.Choose } a ? a.Options.Select(o => o.Text!).ToList() : new(); }
            var e = T3(new[] { C }, none); Put(e, 0, C); c(Opts(e).SequenceEqual(new[] { M, No }), "no Spell / Trap: not offered"); var one = T3(new[] { C }, new[] { Jar }); Put(one, 0, C); SetTrap(one, 1, Jar); TrimDeck(one, 1, 1); c(Opts(one).SequenceEqual(new[] { D, No }), "1 card in their Deck: no mill"); var own = T3(new[] { C, Jar }, none); Put(own, 0, C); SetTrap(own, 0, Jar); c(Opts(own).SequenceEqual(new[] { M, D, No }), "your own Trap only: the CPU's first choice isn't to destroy it");
            var b = T3(new[] { B }, new[] { Pot, Mst, Jar }); Put(b, 0, B); Direct(b, B, Mst); c(InGy(b, 1, Mst) && b.D.P(1).Grave.Count == 1, "Burglars: 1 Spell of their choice"); var n = T3(new[] { B }, new[] { Jar }); Put(n, 0, B); Direct(n, B); c(n.D.P(1).Grave.Count == 0, "no Spell in their Deck");
        });
        T("P14 Decayed Commander", c =>
        {
            const string n = "Decayed Commander", Z = "Zombie Tiger"; var s = T3(new[] { n, Z }, new[] { Pot, Axe }); Hand(s, 0, n, Z); Hand(s, 1, Pot); s.D.RefreshPrompt(); s.Do(Act.Summon, n); Go(s, Z); c(s.Mon(0, Z) != null, "Zombie Tiger from the hand"); Direct(s, n); c(HandN(s, 1) == 0, "direct attack: 1 random card");
            var o = T3(new[] { n, Z }, new[] { Pot, Kuri }); Hand(o, 0, n, Z); Hand(o, 1, Pot); o.D.RefreshPrompt(); o.Do(Act.Summon, n); Go(o); c(o.Mon(0, Z) == null, "optional"); Put(o, 1, Kuri); Hit(o, n, Kuri); c(HandN(o, 1) == 1 && Lp(o, 1) == 7300, "not through a battle"); var f = T3(new[] { n, Z }, none); Hand(f, 0, Z); FlipIt(f, n, Z); c(f.Mon(0, Z) == null, "not a Flip Summon");
        });
        T("P14 Elemental HERO Poison Rose, Elemental HERO Voltic", c =>
        {
            const string P = "Elemental HERO Poison Rose", V = "Elemental HERO Voltic", R = "Rose Bud", K = "Elemental HERO Knospe", Av = "Elemental HERO Avian"; var s = T3(new[] { P, P, R, K, Reborn, Axe }, new[] { Skull }); Hand(s, 0, P, R); c(!May(s, Act.Summon, P) && !May(s, Act.Set, P) && !Can(s, R), "only with Rose Bud, for Knospe"); Put(s, 0, K); Use(s, R, K, P); var m = s.Mon(0, P)!; c(m != null && InGy(s, 0, K), "Special Summoned");
            Direct(s, P); c(Stat(s, m!, 2100, 1800), "+200 / -200"); Main2(s); Turn(s, 2); Direct(s, P); c(Stat(s, m!, 2300, 1600), "each time"); Main2(s); Put(s, 0, Axe); Put(s, 1, Skull); Turn(s); c(CanStrike(s, Skull, P) && !CanStrike(s, Skull, Axe) && !CanDirect(s, Skull), "the only attack target"); Put(s, 0, P); c(CanStrike(s, Skull, P) && !CanStrike(s, Skull, Axe) && !CanDirect(s, Skull), "two of them: either one, never a direct attack");
            var g = T3(new[] { P, Reborn }, none); Gy(g, 0, P); Hand(g, 0, Reborn); c(!Can(g, Reborn), "no other Special Summon");
            var v = T3(new[] { V, Av, Axe }, none); Put(v, 0, V); foreach (var b in new[] { Av, Axe }) { var q = Gy(v, 0, b); v.D.P(0).Grave.Remove(q); q.Loc = Loc.Banished; v.D.P(0).Banished.Add(q); q.FaceUp = true; } Direct(v, V, Axe); c(v.Mon(0, Axe) == null && v.Mon(0, Av) == null, "Voltic: HEROes only, optional"); Main2(v); Turn(v, 2); Direct(v, V, Av); c(v.Mon(0, Av) != null, "Voltic: a banished Elemental HERO");
        });
        T("P14 Fushi No Tori", c =>
        {
            const string n = "Fushi No Tori"; var s = T3(new[] { n, Reborn }, none); Hand(s, 0, n); s.D.RefreshPrompt(); s.Do(Act.Summon, n); Go(s); Direct(s, n); c(Lp(s, 0) == 9200 && Lp(s, 1) == 6800, "gains the Battle Damage"); s.EndTurn(); Go(s); c(Holds(s, 0, n), "back to the hand"); var g = T3(new[] { n, Reborn }, none); Gy(g, 0, n); Hand(g, 0, Reborn); c(!Can(g, Reborn), "no Special Summon");
            var f = T3(new[] { n }, new[] { Kuri, CoH }); FlipIt(f, n); f.EndTurn(); Go(f); c(Holds(f, 0, n), "Flip Summoned"); var a = T3(new[] { n }, new[] { Kuri }); Put(a, 0, n, set: true).Defense = true; Put(a, 1, Kuri).TempAtk = -300; Turn(a); a.Mon(1, Kuri)!.TempAtk = -300; Hit(a, Kuri, n); c(a.Mon(0, n) is { FaceUp: true }, "BOARD flipped by the attack"); a.EndTurn(); Go(a); c(Holds(a, 0, n), "flipped by an attack");
        });
        T("P14 Goblin Elite Attack Force, Goblin Recon Squad", c =>
        {
            const string E = "Goblin Elite Attack Force", R = "Goblin Recon Squad"; foreach (var n in new[] { E, R })
            {
                var s = T3(new[] { n, Moon }, new[] { Pot }); var g = Put(s, 0, n); Direct(s, n); c(!g.Defense, "BOARD still in Attack"); Main2(s); c(g.Defense && !May(s, Act.ChangePos, n), $"{n}: Defense at the end of the Battle Phase"); Turn(s, 2); c(g.Defense && !May(s, Act.ChangePos, n), $"{n}: locked in your next turn"); Turn(s, 2); c(May(s, Act.ChangePos, n), $"{n}: then free");
                var z = T3(new[] { n, Drain }, none); var q = Put(z, 0, n); Up(z, 0, Drain); Direct(z, n); Main2(z); c(!q.Defense, $"{n}: negated"); var i = T3(new[] { n, Axe }, none); var idle = Put(i, 0, n); Put(i, 0, Axe); Direct(i, Axe); Main2(i); c(!idle.Defense, $"{n}: only if it attacked");
            }
            var a = T3(new[] { R }, new[] { Pot }); Put(a, 0, R); Hand(a, 1, Pot); Direct(a, R); c(InGy(a, 1, Pot), "a Spell goes to the GY"); var b = T3(new[] { R }, new[] { Axe }); Put(b, 0, R); Hand(b, 1, Axe); Direct(b, R); c(HandN(b, 1) == 1, "a monster stays"); var o = T3(new[] { R }, new[] { Pot }); Put(o, 0, R); Hand(o, 1, Pot); Direct(o, R, "No"); c(HandN(o, 1) == 1, "you can: optional"); var k = T3(new[] { R }, new[] { Pot, Kuri }); Put(k, 0, R); Put(k, 1, Kuri); Hand(k, 1, Pot); Hit(k, R, Kuri); c(HandN(k, 1) == 1, "direct attacks only");
        });
        T("P14 Goe Goe the Gallant Ninja", c =>
        {
            const string n = "Goe Goe the Gallant Ninja"; foreach (int k in new[] { 4, 5 })
            { var s = T3(new[] { n }, new[] { Pot, Axe, Kuri, Jar, Mst }); Put(s, 0, n); Hand(s, 1, new[] { Pot, Axe, Kuri, Jar, Mst }.Take(k).ToArray()); int evs = 0; s.D.OnEvent += e => { if (e.Kind == EvKind.Discarded) { evs++; c(e.Amount == 2, "both at once"); } }; Direct(s, n); c(HandN(s, 1) == (k == 5 ? 3 : 4) && evs == (k == 5 ? 1 : 0), $"{k} cards: {HandN(s, 1)} left"); }
        });
        T("P14 Gravekeeper's Vassal", c =>
        {
            const string n = "Gravekeeper's Vassal", Dl = "Des Wombat"; int bat = 0, eff = 0; var s = T3(new[] { n }, none); Put(s, 0, n); s.D.OnEvent += e => { if (e.Kind == EvKind.BattleDamage) bat++; if (e.Kind == EvKind.Damage && !e.Battle) eff += e.Amount; }; Direct(s, n); c(Lp(s, 1) == 7300 && bat == 0 && eff == 700, $"effect damage ({bat}, {eff})");
            var w = T3(new[] { n, Axe }, new[] { Dl }); Put(w, 0, n); Put(w, 0, Axe); Def(Put(w, 1, Dl)); w.Mon(0, n)!.Vars["direct"] = w.D.Turn; w.Mon(0, Axe)!.Vars["direct"] = w.D.Turn; Direct(w, n); c(Lp(w, 1) == 8000, "Des Wombat: no effect damage"); Direct(w, Axe); c(Lp(w, 1) == 6300, "...battle damage lands");
            var d = T3(new[] { n }, new[] { Skull }); Put(d, 0, n); Dies(d, n); int lost = 8000 - Lp(d, 0); c(lost == 3300, $"the damage you take is battle damage ({lost})"); var z = T3(new[] { n, Drain }, none); Put(z, 0, n); Up(z, 0, Drain); int zb = 0; z.D.OnEvent += e => { if (e.Kind == EvKind.BattleDamage) zb++; }; Direct(z, n); c(zb == 1, "negated: battle damage");
        });
        T("P14 Great Phantom Thief", c =>
        {
            const string n = "Great Phantom Thief"; var s = T3(new[] { n }, new[] { Pot, Pot, Axe }); Put(s, 0, n); Hand(s, 1, Pot, Pot, Axe); Direct(s, n, Pot); c(HandN(s, 1) == 1 && Holds(s, 1, Axe), "every copy of it"); var m = T3(new[] { n }, new[] { Pot, Axe, Kuri }); Put(m, 0, n); Hand(m, 1, Axe); Direct(m, n, Kuri); c(HandN(m, 1) == 1, "a wrong name: nothing");
            var e = T3(new[] { n }, none); Put(e, 0, n); bool asked = false; ToBattle(e); e.D.RefreshPrompt(); e.Do(Act.Attack, n); while (e.Has(Ask.Respond)) e.Pass(); asked = e.Has(Ask.Choose); c(!asked, "no hand to look at");
            var h = T3(new[] { n }, new[] { "Harpie Lady 1", "Harpie Lady" }); Put(h, 0, n); Hand(h, 1, "Harpie Lady 1", "Harpie Lady"); Direct(h, n, "Harpie Lady"); c(HandN(h, 1) == 0, "Harpie Lady 1 is a Harpie Lady");
        });

        // ------------------------------------------------------------------ during the battle

        T("P14 Amazoness Fighter (and Monk Fighter)", c =>
        {
            foreach (var n in new[] { "Amazoness Fighter", "Monk Fighter" })
            {
                foreach (bool att in new[] { true, false }) { var s = T3(new[] { n }, new[] { Skull }); var m = Dies(s, n, attacks: att); c(m.Loc == Loc.Grave && Lp(s, 0) == 8000, $"{n}, attacks {att}: no damage"); }
                var w = T3(new[] { n }, new[] { Wall }); var a = Put(w, 0, n); var b = Def(Put(w, 1, Wall)); c(w.D.BattleLoss(a, b) == 0, $"{n}: the CPU knows"); Hit(w, n, Wall); c(Lp(w, 0) == 8000, $"{n}: into a wall"); var z = T3(new[] { n }, new[] { Skull, Drain }); Up(z, 1, Drain); Dies(z, n); c(Lp(z, 0) < 8000, $"{n}: negated"); var o = T3(new[] { n, Kuri }, new[] { Skull }); Put(o, 0, n); Dies(o, Kuri); c(Lp(o, 0) == 8000 - 3700, $"{n}: its own battles only"); var k = T3(new[] { n }, new[] { Kuri }); Put(k, 0, n); Put(k, 1, Kuri); int atk = k.D.Atk(k.Mon(0, n)!); Hit(k, n, Kuri); c(Lp(k, 1) == 8300 - atk, $"{n}: the opponent takes theirs");
            }
        });
        T("P14 Bitelon", c =>
        {
            const string n = "Bitelon"; var s = T3(new[] { n }, new[] { Wall, Skull }); Put(s, 0, n); Def(Put(s, 1, Wall)); Hit(s, n, Wall); c(Lp(s, 1) == 7600, "2400 on 2000 DEF"); var o = T3(new[] { n, Drain }, new[] { Wall }); Put(o, 0, n); Up(o, 0, Drain); Def(Put(o, 1, Wall)); Hit(o, n, Wall); c(Lp(o, 1) == 8000, "negated");
        });
        T("P14 Black Veloci, Cat's Ear Tribe", c =>
        {
            const string V = "Black Veloci", C = "Cat's Ear Tribe"; var s = T3(new[] { V }, new[] { Axe }); Put(s, 0, V); var x = Put(s, 1, Axe); Hit(s, V, Axe); c(Lp(s, 1) == 7500 && s.D.Atk(s.Mon(0, V)!) == 1800, "attacks: +400"); var a = T3(new[] { V }, new[] { Axe }); Put(a, 0, V); Put(a, 1, Axe); Turn(a); Hit(a, Axe, V); c(Lp(a, 0) == 7700 && InGy(a, 0, V), "attacked: -400"); var d = T3(new[] { V }, none); Put(d, 0, V); Direct(d, V); c(Lp(d, 1) == 6200, "a direct attack: no change");
            foreach (var (boost, dmg) in new[] { (0, 0), (500, 500), (-1000, 0) }) { var t = T3(new[] { C }, new[] { Axe }); var e = Put(t, 0, C); Put(t, 1, Axe); Turn(t); t.Mon(1, Axe)!.TempAtk = boost; Hit(t, Axe, C); c(8000 - Lp(t, 0) == dmg && (boost < 0 ? InGy(t, 1, Axe) : InGy(t, 0, C)), $"original ATK 200, {boost} stays: {8000 - Lp(t, 0)}"); }
            var r = T3(new[] { C }, new[] { Axe }); Put(r, 0, C); Put(r, 1, Axe); r.Mon(0, C)!.TempAtk = 0; Hit(r, C, Axe); c(Lp(r, 0) == 6500, "not in your turn"); var q = T3(new[] { C }, new[] { Axe }); Put(q, 0, C, set: true); Put(q, 1, Axe); Turn(q); Hit(q, Axe, C); c(InGy(q, 0, C) && Lp(q, 0) == 8000, "face-down: flipped first");
        });
        T("P14 Chain Thrasher, Chainsaw Insect", c =>
        {
            const string n = "Chain Thrasher", S = "Chainsaw Insect"; foreach (int k in new[] { 0, 1, 2 }) { var s = T3(new[] { n, n, n }, none); for (int i = 0; i < k; i++) Gy(s, 0, n); Put(s, 0, n); int hits = 0; while (hits < 5 && CanHit(s, n)) { Direct(s, n); hits++; } c(hits == k + 1, $"{k} in the GY: {hits} attacks"); }
            foreach (bool att in new[] { true, false }) { var s = T3(new[] { S }, new[] { Axe }); Put(s, 0, S); Put(s, 1, Axe); if (!att) Turn(s); int h = HandN(s, 1), m = HandN(s, 0); Hit(s, att ? S : Axe, att ? Axe : S); c(HandN(s, 1) == h + 1 && HandN(s, 0) == m, $"attacks {att}: the opponent draws 1"); }
            var d = T3(new[] { S }, none); Put(d, 0, S); Direct(d, S); c(HandN(d, 1) == 1, "a direct attack"); var z = T3(new[] { S, Drain }, none); Put(z, 0, S); Up(z, 0, Drain); Direct(z, S); c(HandN(z, 1) == 0, "negated");
        });
        T("P14 Decoy Dragon", c =>
        {
            const string n = "Decoy Dragon", B = "Blue-Eyes White Dragon"; var s = T3(new[] { n, B, "Luster Dragon" }, new[] { Skull }); var d = Put(s, 0, n); Gy(s, 0, B); Gy(s, 0, "Luster Dragon"); Put(s, 1, Skull); Turn(s); s.D.RefreshPrompt(); Hit(s, Skull, n, B, "Attack Position"); c(s.Mon(0, B) != null && InGy(s, 1, Skull) && Lp(s, 1) == 7500 && d.Loc == Loc.Monster, $"Blue-Eyes takes the attack ({Lp(s, 1)}, {d.Loc})");
            var o = T3(new[] { n, "Luster Dragon" }, new[] { Skull }); Gy(o, 0, "Luster Dragon"); Dies(o, n); c(InGy(o, 0, n), "Level 7 or higher only"); var v = T3(new[] { n, B }, new[] { Skull, Valley }); Up(v, 1, Valley); Gy(v, 0, B); Dies(v, n); c(v.Mon(0, B) == null, "Necrovalley"); var f = T3(new[] { n, B }, new[] { Skull }); Gy(f, 0, B); Dies(f, n, set: true); c(f.Mon(0, B) == null, "not while face-down");
        });
        T("P14 Disciple of the Forbidden Spell", c =>
        {
            const string n = "Disciple of the Forbidden Spell"; Sc N(int gy, params string[] w) { var s = T3(new[] { n, n, n, Moon }, new[] { Skull, Axe, Bug }); for (int i = 0; i < gy; i++) Gy(s, 0, n); Hand(s, 0, n); s.D.RefreshPrompt(); s.Do(Act.Summon, n); Go(s, w); return s; }
            var a = N(1, "DARK"); Put(a, 1, Skull); Hit(a, n, Skull); c(InGy(a, 1, Skull) && a.Mon(0, n) != null && Lp(a, 0) == 8000, "DARK declared: destroyed without damage calculation"); var b = N(1, "DARK"); Put(b, 1, Axe); Hit(b, n, Axe); c(b.Mon(0, n) == null && InGy(b, 1, Axe), "another Attribute: a normal battle"); var z = N(0); Put(z, 1, Skull); Hit(z, n, Skull); c(InGy(z, 0, n), "none in the GY");
            var two = N(2, "DARK", "EARTH"); Put(two, 1, Axe); two.Mon(0, n)!.TempAtk = -500; Hit(two, n, Axe); c(InGy(two, 1, Axe), "2 declared"); var d = N(1, "DARK"); Put(d, 1, Skull); Turn(d); Hit(d, Skull, n); c(d.Mon(0, n) == null && d.Mon(1, Skull) != null, "only when it attacks");
            var m = N(1, "DARK"); var x = m.Mon(0, n)!; m.D.TurnDown(x); x.FaceUp = true; x.Defense = false; Put(m, 1, Skull); Hit(m, n, Skull); c(x.Loc == Loc.Grave, "turned face-down: forgotten");
        });
        T("P14 Getsu Fuhma", c =>
        {
            const string n = "Getsu Fuhma"; foreach (var (t, hit) in new[] { (Skull, true), ("Armored Zombie", true), (Axe, false) }) { var s = T3(new[] { n }, new[] { t }); Put(s, 0, n); var k = Def(Put(s, 1, t)); k.TempDef = 1000; Hit(s, n, t); c((k.Loc == Loc.Grave) == hit, $"{t} at the end of the Damage Step: {k.Loc}"); }
            var a = T3(new[] { n }, new[] { Skull }); Dies(a, n); c(InGy(a, 0, n) && InGy(a, 1, Skull), "attacked, and also destroyed itself"); var z = T3(new[] { n }, new[] { Skull, Drain }); Put(z, 0, n); Up(z, 1, Drain); var q = Def(Put(z, 1, Skull)); q.TempDef = 2000; Hit(z, n, Skull); c(q.Loc == Loc.Monster, "negated");
        });

        // ------------------------------------------------------------------ the rest

        T("P14 Blizzard Dragon", c =>
        {
            const string n = "Blizzard Dragon"; var s = T3(new[] { n }, new[] { Skull, Axe, Moon }); Put(s, 0, n); c(!Can(s, n), "a target"); var k = Put(s, 1, Skull); Use(s, n, Skull); c(!Can(s, n), "once per turn"); Turn(s); c(!CanHit(s, Skull) && !May(s, Act.ChangePos, Skull), "no attack, no position change"); Main2(s); c(!May(s, Act.ChangePos, Skull), "...in both Main Phases"); Turn(s, 2); c(CanHit(s, Skull), "until the end of their next turn");
            var d = T3(new[] { n }, new[] { Skull }); Put(d, 0, n); Put(d, 1, Skull, set: true); Use(d, n, Skull); Turn(d); c(!May(d, Act.FlipSummon, Skull), "a face-down monster: no Flip Summon"); var m = T3(new[] { n }, new[] { Skull }); Put(m, 0, n); var x = Put(m, 1, Skull); Use(m, n, Skull); m.D.TurnDown(x); x.FaceUp = true; x.Defense = false; Turn(m); c(CanHit(m, Skull), "turned face-down since: free");
        });
        T("P14 Cyber Dinosaur, Dragon Ice (and Phantom Dragon)", c =>
        {
            const string C = "Cyber Dinosaur", D = "Dragon Ice", P = "Phantom Dragon", CD = "Cyber Dragon"; foreach (var n in new[] { C, D, P })
            {
                // player 1 Special Summons Cyber Dragon from the hand, facing your monster
                Sc N(params string[] hand) { var s = T3(new[] { n, n, Axe, Pot, Valley }, new[] { CD, Reborn, Axe, Lava, Kuri }); Put(s, 0, Axe); Turn(s); Hand(s, 0, hand); return s; }
                var a = N(n, Pot); Hand(a, 1, CD); a.D.RefreshPrompt(); a.Do(Act.Special, CD); c(With(a, n, Pot) && a.Mon(0, n) != null && HandN(a, 0) == (n == D ? 0 : 1), $"{n}: answers a Special Summon from the hand");
                var g = N(n, Pot); Gy(g, 1, Kuri); Hand(g, 1, Reborn); g.D.RefreshPrompt(); g.Do(Act.Activate, Reborn); c(With(g, n, Kuri, Pot) == (n != C), $"{n}: a Special Summon from the GY"); var o = N(n, Pot); Hand(o, 1, Axe); o.D.RefreshPrompt(); o.Do(Act.Summon, Axe); c(!With(o, n), $"{n}: not a Normal Summon");
                var l = T3(new[] { n, Axe, Kuri, Pot }, new[] { Lava }); Put(l, 0, Axe); Put(l, 0, Kuri); Turn(l); Hand(l, 0, n, Pot); Hand(l, 1, Lava); l.D.RefreshPrompt(); c(May(l, Act.Special, Lava), "BOARD Lava Golem"); l.Do(Act.Special, Lava); l.Pick(Axe, Kuri); c(With(l, n, Pot) && l.Mon(0, n) != null, $"{n}: Lava Golem on your own field");
                var m = T3(new[] { n, CD, Pot }, new[] { Axe }); Put(m, 1, Axe); Hand(m, 0, n, CD, Pot); m.D.RefreshPrompt(); m.Do(Act.Special, CD); c(!With(m, n), $"{n}: not your own Special Summon");
            }
            Sc Ice(string where, string[] hand, bool valley = false) { var s = T3(new[] { D, D, Axe, Pot, Valley }, new[] { CD, D }); Put(s, 0, Axe); if (valley) Up(s, 0, Valley); Turn(s); if (where == "gy") Gy(s, 0, D); Hand(s, 0, hand); Hand(s, 1, CD); s.D.RefreshPrompt(); s.Do(Act.Special, CD); return s; }
            var i = Ice("gy", new[] { Pot }); c(With(i, D, Pot) && i.Mon(0, D) != null && HandN(i, 0) == 0, "Dragon Ice from the GY"); c(!With(Ice("gy", none), D), "needs a card to discard"); c(!With(Ice("hand", new[] { D }), D), "...another card"); c(!With(Ice("gy", new[] { Pot }, true), D), "Necrovalley");
            var two = Ice("gy", new[] { D, Pot }); c(With(two, D, Pot) && two.D.AllMonsters.Count(k => k.Name == D) == 1, "BOARD one is there"); if (InGy(two, 0, D)) TakeBack(two, D); Turn(two); Hand(two, 0, D); c(!May(two, Act.Summon, D) && May(two, Act.Set, D), "only 1 on the field: no second Summon"); Turn(two); Hand(two, 1, D); c(!May(two, Act.Summon, D), "...on either side");
        });
        T("P14 Green Baboon, Defender of the Forest", c =>
        {
            const string n = "Green Baboon, Defender of the Forest", B = "Silver Fang", F = "Fissure"; Sc N(string where, string mon, bool set = false, params string[] theirs)
            { var s = T3(new[] { n, B, Axe, Valley }, new[] { F, Off, Bug, Skull, "Nobleman of Crossout", "Raigeki" }.Concat(theirs).ToArray()); Put(s, 0, mon, set: set); if (where == "gy") Gy(s, 0, n); Turn(s); Hand(s, 0, where == "hand" ? new[] { n } : none); return s; }
            foreach (var w in new[] { "hand", "gy" }) { var s = N(w, B); Hand(s, 1, Off); s.D.RefreshPrompt(); s.Do(Act.Activate, Off); c(With(s, n, B) && s.Mon(0, n) != null && Lp(s, 0) == 7000, $"from the {w}: pays 1000"); }
            var x = N("hand", Axe); Hand(x, 1, Off); x.D.RefreshPrompt(); x.Do(Act.Activate, Off); c(!With(x, n, Axe), "a Beast"); var d = N("hand", B, true); Hand(d, 1, "Raigeki"); d.D.RefreshPrompt(); d.Do(Act.Activate, "Raigeki"); c(!With(d, n) && InGy(d, 0, B), "a face-up one"); var b = N("hand", B); Put(b, 1, Skull); ToBattle(b); b.D.RefreshPrompt(); b.Do(Act.Attack, Skull, B); c(!With(b, n) && InGy(b, 0, B), "not by battle (Damage Step)");
            var p = N("hand", B); p.D.P(0).Lp = 1000; Hand(p, 1, Off); p.D.RefreshPrompt(); p.Do(Act.Activate, Off); c(!With(p, n, B), "1000 LP can't pay"); var v = N("gy", B); Up(v, 0, Valley); Hand(v, 1, Off); v.D.RefreshPrompt(); v.Do(Act.Activate, Off); c(!With(v, n, B), "Necrovalley");
            // "you control": your Beast on their side, their Beast on yours
            var t = T3(new[] { n, B, Off }, new[] { B, Off }); var own = t.D.P(0).Deck.First(k => k.Name == B); t.D.Place(own, 1, Loc.Monster); own.FaceUp = true; Hand(t, 0, n, Off); t.D.RefreshPrompt(); t.Do(Act.Activate, Off); c(!With(t, n, B) && own.Loc == Loc.Grave, "the opponent controlled it"); var th = t.D.P(1).Deck.First(k => k.Name == B); t.D.Place(th, 0, Loc.Monster); th.FaceUp = true; Hand(t, 0, n, TakeBack(t, Off)); t.D.RefreshPrompt(); t.Do(Act.Activate, Off); c(With(t, n, B), "a stolen Beast");
        });
    }
    static string TakeBackP(Sc s, int p, string n) { var pl = s.D.P(p); var c = pl.Grave.First(k => k.Name == n); pl.Grave.Remove(c); c.Loc = Loc.Deck; pl.Deck.Add(c); return n; }
}
