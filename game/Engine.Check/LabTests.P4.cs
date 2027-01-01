using PoC.Engine;
using Sc = PoC.Check.Scenarios.Sc;

namespace PoC.Check;

/// 3.0 expansion, patch 4: every card of the group "Stat changes (ATK/DEF)" against its text, plus what they share: a monster
/// turned face-down loses the changes made to it, "attacked this turn" also counts after the Battle Phase, monsters destroyed
/// together count once, and a Crystal Beast in the Spell & Trap Zone is a Continuous Spell.
static partial class LabTests
{
    static bool Stat(Sc s, Card m, int atk, int def) => s.D.Atk(m) == atk && s.D.Def(m) == def;

    static void Patch4(Action<string, Action<Action<bool, string>>> T)
    {
        const string Skull = "Summoned Skull", Moon = "Book of Moon", Reborn = "Monster Reborn", Kuri = "Kuriboh", Mst = "Mystical Space Typhoon", Wall = "Giant Soldier of Stone", Pot = "Pot of Greed", Neo = "Neo the Magic Swordsman",
            Fang = "Silver Fang", Harpie = "Harpie's Brother", Drain = "Skill Drain", Hole = "Raigeki", Mach = "Mechanicalchaser", Topaz = "Crystal Beast Topaz Tiger", Tort = "Crystal Beast Emerald Tortoise", Fire = "Fireyarou", Bug = "Man-Eater Bug";
        const string Off = "Offerings to the Doomed";
        string[] none = Array.Empty<string>();
        void Kill(Sc s, Card m, params string[] want) { Hand(s, 0, Off); Use(s, Off, want.Prepend(m.Name).ToArray()); }
        void Is(Action<bool, string> c, Sc s, Card m, int atk, int def, string what) => c(Stat(s, m, atk, def), $"{what}: {m.Name} {s.D.Atk(m)}/{s.D.Def(m)}, want {atk}/{def}");
        void Down(Sc s, Card m) { s.D.TurnDown(m); s.D.RefreshPrompt(); }
        void Up1(Card m) => m.FaceUp = true;
        void Ban(Sc s, int p, params string[] n) { foreach (var x in n) s.D.Banish(s.D.P(p).Deck.First(c => c.Name == x)); }

        T("P4 ATK and DEF counted from the field, hand, GY and banished cards", c =>
        {
            var a = T3(new[] { "Arsenal Bug", "Arsenal Bug", Kuri }, new[] { "Arsenal Bug" }); var m = Put(a, 0, "Arsenal Bug"); Put(a, 0, Kuri); var o = Put(a, 1, "Arsenal Bug"); Is(c, a, m, 1000, 1000, "their Insect doesn't count"); var m2 = Put(a, 0, "Arsenal Bug"); Is(c, a, m, 2000, 2000, "two"); Down(a, m2); Is(c, a, m, 1000, 1000, "the other face-down");
            var b = T3(new[] { "Batteryman AA", "Batteryman AA", "Batteryman AA" }, new[] { "Batteryman AA" }); var x = Put(b, 0, "Batteryman AA"); var y = Put(b, 0, "Batteryman AA"); Put(b, 1, "Batteryman AA"); Is(c, b, x, 2000, 0, "2 in Attack"); y.Defense = true; Is(c, b, x, 0, 0, "mixed"); x.Defense = true; Is(c, b, x, 0, 2000, "2 in Defense"); Down(b, y); Is(c, b, x, 0, 1000, "face-down one ignored");
            var d = T3(new[] { "Batteryman C", "Batteryman C", Mach, Kuri }, new[] { Mach }); var c1 = Put(d, 0, "Batteryman C"); var ma = Put(d, 0, Mach); var th = Put(d, 1, Mach); Is(c, d, ma, 2350, 800, "1 C"); var c2 = Put(d, 0, "Batteryman C"); Is(c, d, ma, 2850, 800, "2 C"); Is(c, d, th, 1850, 800, "not theirs"); c1.Defense = true; Is(c, d, ma, 1850, 800, "mixed"); c2.Defense = true; Is(c, d, ma, 1850, 1800, "2 C in Defense");
            var e = T3(new[] { "Beelze Frog", "T.A.D.P.O.L.E.", "T.A.D.P.O.L.E." }, new[] { "T.A.D.P.O.L.E." }); var f = Put(e, 0, "Beelze Frog"); Gy(e, 0, "T.A.D.P.O.L.E."); Gy(e, 0, "T.A.D.P.O.L.E."); Gy(e, 1, "T.A.D.P.O.L.E."); Is(c, e, f, 1800, 800, "2 in your GY");
            var g = T3(new[] { "Boot-Up Soldier - Dread Dynamo", "Green Gadget" }, new[] { "Red Gadget" }); var dy = Put(g, 0, "Boot-Up Soldier - Dread Dynamo"); Put(g, 1, "Red Gadget"); Is(c, g, dy, 0, 2000, "their Gadget"); var gg = Put(g, 0, "Green Gadget"); Is(c, g, dy, 2000, 2000, "your Gadget"); Down(g, gg); Is(c, g, dy, 0, 2000, "face-down Gadget");
            var h = T3(new[] { "Cybernetic Cyclopean", Kuri }, none); var cy = Put(h, 0, "Cybernetic Cyclopean"); foreach (var z in h.D.P(0).Hand.ToList()) h.D.ToGrave(z, z); Is(c, h, cy, 2400, 200, "no hand"); Hand(h, 0, Kuri); Is(c, h, cy, 1400, 200, "a card in the hand");
            var i = T3(new[] { "Elemental HERO Heat", "Elemental HERO Avian" }, new[] { "Elemental HERO Avian" }); var he = Put(i, 0, "Elemental HERO Heat"); Put(i, 1, "Elemental HERO Avian"); Is(c, i, he, 1800, 1200, "itself"); Put(i, 0, "Elemental HERO Avian"); Is(c, i, he, 2000, 1200, "and Avian");
            var j = T3(new[] { "Grass Phantom", "Grass Phantom", "Grass Phantom" }, new[] { "Grass Phantom" }); var gp = Put(j, 0, "Grass Phantom"); Gy(j, 0, "Grass Phantom"); Gy(j, 1, "Grass Phantom"); Is(c, j, gp, 1500, 1000, "1 in your GY");
            var k = T3(new[] { "Gren Maju Da Eiza", "Lost Guardian", Wall, Wall, Kuri, Pot }, new[] { Wall }); var gm = Put(k, 0, "Gren Maju Da Eiza"); var lg = Put(k, 0, "Lost Guardian"); Is(c, k, gm, 0, 0, "nothing banished"); Is(c, k, lg, 100, 0, "nothing banished"); Ban(k, 0, Wall, Wall, Kuri, Pot); Ban(k, 1, Wall); Is(c, k, gm, 1600, 1600, "4 of yours"); Is(c, k, lg, 100, 1400, "2 Rocks");
            var l = T3(new[] { "Machine King Prototype", Mach }, new[] { Mach }); var mk = Put(l, 0, "Machine King Prototype"); Is(c, l, mk, 1600, 1500, "alone"); Put(l, 0, Mach); Put(l, 1, Mach); Is(c, l, mk, 1800, 1700, "2 other Machines");
            var n = T3(new[] { "Parasitic Ticky", "Scapegoat" }, none); var pt = Put(n, 0, "Parasitic Ticky"); Is(c, n, pt, 0, 0, "no Tokens"); Hand(n, 0, "Scapegoat"); Use(n, "Scapegoat"); Is(c, n, pt, 2000, 2000, "4 Tokens");
            var p = T3(new[] { "The Calculator", Skull, Kuri }, new[] { Skull }); var ca = Put(p, 0, "The Calculator"); Is(c, p, ca, 600, 0, "alone"); Put(p, 1, Skull); var sk = Put(p, 0, Skull); Is(c, p, ca, 2400, 0, "Levels 2 + 6"); Down(p, sk); Is(c, p, ca, 600, 0, "face-down one"); ca.Vars["modlevel"] = 1; Is(c, p, ca, 900, 0, "its own changed Level");
            var q = T3(new[] { "Ultimate Baseball Kid", Fire }, new[] { Fire }); var bk = Put(q, 0, "Ultimate Baseball Kid"); Put(q, 0, Fire); Put(q, 1, Fire); Is(c, q, bk, 2500, 1000, "2 other FIRE");
            Use(q, "Ultimate Baseball Kid", Fire); c(Lp(q, 1) == 7500 && q.D.P(0).Grave.Any(z => z.Name == Fire), $"500 damage: {Lp(q, 1)}"); q.D.RefreshPrompt(); c(!Acts(q, "Ultimate Baseball Kid"), "their FIRE monster can't pay");
        });
        T("P4 Harpie Lady 1, Phantom Beast Cross-Wing, Element Valkyrie, Goggle Golem, Dawnbreak Gardna", c =>
        {
            var a = T3(new[] { "Harpie Lady 1", Harpie, Kuri, "Elegant Egotist", "Harpie Lady Sisters" }, new[] { Harpie }); var h = Put(a, 0, "Harpie Lady 1"); var b1 = Put(a, 0, Harpie); var b2 = Put(a, 1, Harpie); Is(c, a, h, 1600, 1400, "itself"); Is(c, a, b1, 2100, 600, "yours"); Is(c, a, b2, 2100, 600, "theirs"); Hand(a, 0, "Elegant Egotist"); a.D.RefreshPrompt(); c(Acts(a, "Elegant Egotist"), "is a Harpie Lady"); Down(a, h); Is(c, a, b1, 1800, 600, "face-down");
            var d = T3(new[] { "Phantom Beast Cross-Wing", "Gazelle the King of Mythical Beasts", Fang }, new[] { "Gazelle the King of Mythical Beasts" }); var g1 = Put(d, 0, "Gazelle the King of Mythical Beasts"); var g2 = Put(d, 1, "Gazelle the King of Mythical Beasts"); var fa = Put(d, 0, Fang); Is(c, d, g1, 1500, 1200, "not in the GY yet"); Gy(d, 0, "Phantom Beast Cross-Wing"); Is(c, d, g1, 1800, 1200, "yours"); Is(c, d, g2, 1800, 1200, "theirs"); Is(c, d, fa, 1200, 800, "not Silver Fang");
            var e = T3(new[] { "Element Valkyrie", Fire, "Mother Grizzly" }, none); var v = Put(e, 0, "Element Valkyrie"); Is(c, e, v, 1500, 1200, "alone"); Put(e, 0, Fire); Is(c, e, v, 2000, 1200, "FIRE"); c(!e.D.Forbidden(Q.ChangeControl, v), "can be taken"); Put(e, 0, "Mother Grizzly"); c(e.D.Forbidden(Q.ChangeControl, v), "WATER: can't be taken");
            foreach (var (n, at, de) in new[] { ("Goggle Golem", 2100, 500), ("Dawnbreak Gardna", 1500, 2300) })
            {
                var s = T3(new[] { n, Moon }, none); var m = Put(s, 0, n); Is(c, s, m, m.Data.Atk, m.Data.Def, "a Normal Monster"); Gemini(s, n); Is(c, s, m, at, de, "Gemini Summoned"); Down(s, m); Up1(m); Is(c, s, m, m.Data.Atk, m.Data.Def, "turned down and up again");
            }
        });
        T("P4 Dweller in the Depths and other cards that count or use Continuous Spells", c =>
        {
            var s = T3(new[] { "Dweller in the Depths", Topaz, "Messenger of Peace", "Swords of Revealing Light", Off }, new[] { "Messenger of Peace" }); var d = Put(s, 0, "Dweller in the Depths"); Put(s, 1, "Messenger of Peace"); Is(c, s, d, 1500, 700, "none of yours"); SetTrap(s, 0, "Messenger of Peace", up: true); Is(c, s, d, 1800, 700, "1");
            var t = Put(s, 0, Topaz); Kill(s, t); c(t.Loc == Loc.Spell, "the Crystal Beast stays"); Is(c, s, d, 2100, 700, "a Crystal Beast is a Continuous Spell");
            var g = T3(new[] { "Gravi-Crush Dragon", Topaz, Off }, new[] { Kuri }); Put(g, 0, "Gravi-Crush Dragon"); var k = Put(g, 1, Kuri); var tt = Put(g, 0, Topaz); Kill(g, tt); g.D.RefreshPrompt(); c(Acts(g, "Gravi-Crush Dragon"), "Gravi-Crush Dragon can send it"); if (Acts(g, "Gravi-Crush Dragon")) Use(g, "Gravi-Crush Dragon", Topaz, Kuri); c(tt.Loc == Loc.Grave && k.Loc == Loc.Grave, "and destroys");
            var p = T3(new[] { "Spell Purification", Topaz, Off, Kuri }, none); var q = Put(p, 0, Topaz); Kill(p, q); SetTrap(p, 0, "Spell Purification"); Hand(p, 0, Kuri); Use(p, "Spell Purification", Kuri); c(q.Loc == Loc.Grave, "Spell Purification destroys it");
        });
        T("P4 Blade Rabbit, Dream Clown: only from Attack to Defense Position", c =>
        {
            foreach (var n in new[] { "Blade Rabbit", "Dream Clown" })
            {
                var s = T3(new[] { n }, new[] { Kuri, Kuri }); var m = Put(s, 0, n); var k = Put(s, 1, Kuri); m.SummonTurn = -1; s.D.RefreshPrompt(); s.Do(Act.ChangePos, n); Go(s, Kuri); c(k.Loc == Loc.Grave, n + " destroys 1");
                var k2 = Put(s, 1, Kuri); m.PositionChangedThisTurn = false; s.D.RefreshPrompt(); s.Do(Act.ChangePos, n); Go(s); c(k2.Loc == Loc.Monster, n + ": not when it goes to Attack Position"); Down(s, m); s.D.ChangePosition(m, true, true); Go(s, Kuri); c(k2.Loc == Loc.Monster, n + ": not from face-down to face-up Defense Position");
                var t = T3(new[] { n, Moon }, new[] { Kuri }); Put(t, 0, n); var k3 = Put(t, 1, Kuri); Hand(t, 0, Moon); Use(t, Moon, n); c(k3.Loc == Loc.Monster, n + ": not face-down");
            }
        });
        T("P4 Crystal Beast Emerald Tortoise", c =>
        {
            var s = T3(new[] { Tort, Neo, Wall }, new[] { Kuri }); Put(s, 0, Tort); var n = Put(s, 0, Neo); Put(s, 0, Wall); s.D.RefreshPrompt(); c(!Acts(s, Tort), "nobody attacked yet"); Direct(s, Neo); Main2(s);
            c(Acts(s, Tort), "Main Phase 2: offered"); if (Acts(s, Tort)) { Use(s, Tort, Neo); c(n.Defense, "Defense Position"); } s.D.RefreshPrompt(); c(!Acts(s, Tort), "once"); s.EndTurn(); Go(s); n.Defense = false; s.EndTurn(); Go(s); s.D.RefreshPrompt(); c(!Acts(s, Tort), "not for last turn's attack");
            var t = T3(new[] { Tort, Off }, none); var m = Put(t, 0, Tort); Kill(t, m); c(m.Loc == Loc.Spell && m.FaceUp, "placed as a Spell"); var u = T3(new[] { Tort }, none); var d = Put(u, 0, Tort); Down(u, d); u.D.Destroy(d); Go(u); c(d.Loc == Loc.Grave, "face-down: GY");
        });
        T("P4 after the Battle Phase a monster still has attacked (Black Luster Soldier, Doom Lord, Obelisk, Chain Material)", c =>
        {
            const string Bls = "Black Luster Soldier - Envoy of the Beginning", Doom = "Destiny HERO - Doom Lord", Obe = "Obelisk the Tormentor", Mat = "Chain Material";
            foreach (var n in new[] { Bls, Doom, Obe })
            {
                Sc B4() { var z = T3(new[] { n, Kuri, Kuri }, new[] { Kuri, Kuri }); Put(z, 0, n); Put(z, 0, Kuri); Put(z, 0, Kuri); return z; }
                var a = B4(); Put(a, 1, Kuri); a.D.RefreshPrompt(); c(Acts(a, n), n + " before attacking"); var s = B4(); Direct(s, n); Main2(s); Put(s, 1, Kuri); s.D.RefreshPrompt(); c(!Acts(s, n), n + " after attacking");
            }
            var t = T3(new[] { Mat, Neo }, none); Put(t, 0, Neo); SetTrap(t, 0, Mat); t.D.RefreshPrompt(); c(Acts(t, Mat), "Chain Material before"); Direct(t, Neo); Main2(t); c(!Acts(t, Mat), "Chain Material after");
        });
        T("P4 Cobraman Sakuzy, Grave Ohja, Silent Insect", c =>
        {
            const string Cob = "Cobraman Sakuzy", Oh = "Grave Ohja", Ins = "Silent Insect";
            var s = T3(new[] { Cob }, new[] { Mst, Hole }); var m = Put(s, 0, Cob); SetTrap(s, 1, Mst); SetTrap(s, 1, Hole); Use(s, Cob); c(!m.FaceUp && m.Defense, "face-down"); int seen = 0; s.D.OnEvent += e => { if (e.Kind == EvKind.Revealed && e.Player == 0) seen = Math.Max(seen, e.Cards!.Count); }; s.EndTurn(); Go(s); s.EndTurn(); Go(s); s.D.RefreshPrompt(); s.Do(Act.FlipSummon, Cob); Go(s); c(seen == 2, $"looks at both Set cards: {seen}"); c(s.D.P(1).Spells.Count(z => z is { FaceUp: false }) == 2, "they stay Set"); s.D.RefreshPrompt(); c(Acts(s, Cob), "and down again");
            var g = T3(new[] { Oh, Bug, Kuri }, new[] { Skull }); var oh = Put(g, 0, Oh); var bug = Put(g, 0, Bug, set: true); Put(g, 1, Skull); g.EndTurn(); Go(g); c(!CanStrike(g, Skull, Oh) && CanStrike(g, Skull, Bug), "behind a face-down monster"); 
            var g2 = T3(new[] { Oh, Kuri }, new[] { Skull }); Put(g2, 0, Oh); Put(g2, 0, Kuri); Put(g2, 1, Skull); g2.EndTurn(); Go(g2); c(CanStrike(g2, Skull, Oh), "no face-down monster");
            var g3 = T3(new[] { Oh, Kuri }, none); Put(g3, 0, Oh); var kf = Put(g3, 0, Kuri, set: true); kf.SetTurn = -1; g3.D.RefreshPrompt(); g3.Do(Act.FlipSummon, Kuri); Go(g3); c(Lp(g3, 1) == 7700, $"Flip Summon: {Lp(g3, 1)}");
            var i = T3(new[] { Ins, "Messenger of Peace" }, new[] { "Gravity Bind", "Swords of Revealing Light", Skull }); Hand(i, 0, Ins); i.D.RefreshPrompt(); i.Do(Act.Summon, Ins); Go(i); var im = i.Mon(0, Ins)!; c(im.Defense && im.FaceUp, "to Defense Position"); var gb = SetTrap(i, 1, "Gravity Bind", up: true); var mp = SetTrap(i, 0, "Messenger of Peace", up: true); var sw = SetTrap(i, 1, "Swords of Revealing Light", up: true); c(i.D.Negated(gb) && i.D.Negated(mp) && !i.D.Negated(sw), "Continuous Spells and Traps only, both sides"); Down(i, im); c(!i.D.Negated(gb), "face-down: back on");
        });
        T("P4 Cybernetic Magician, Dark Crusader, Dimensional Alchemist, Diskblade Rider", c =>
        {
            const string Mag = "Cybernetic Magician", Cru = "Dark Crusader", Al = "Dimensional Alchemist", Disk = "Diskblade Rider";
            var s = T3(new[] { Mag, Kuri, Pot }, new[] { Skull }); var m = Put(s, 0, Mag); var o = Put(s, 1, Skull); foreach (var z in s.D.P(0).Hand.ToList()) s.D.ToGrave(z, z); s.D.RefreshPrompt(); c(!Acts(s, Mag), "no card to discard"); Hand(s, 0, Pot); Use(s, Mag, Pot, Skull); Is(c, s, o, 2000, 1200, "becomes 2000"); c(s.D.P(0).Grave.Any(z => z.Name == Pot), "discarded"); s.EndTurn(); Go(s); Is(c, s, o, 2500, 1200, "after the End Phase");
            var d = T3(new[] { Cru, Kuri, Kuri, Wall }, none); var cr = Put(d, 0, Cru); foreach (var z in d.D.P(0).Hand.ToList()) d.D.ToGrave(z, z); Hand(d, 0, Wall); d.D.RefreshPrompt(); c(!Acts(d, Cru), "no DARK monster"); Hand(d, 0, Kuri, Kuri); Use(d, Cru, Kuri); Use(d, Cru, Kuri); Is(c, d, cr, 2400, 200, "twice"); d.EndTurn(); Go(d); Is(c, d, cr, 2400, 200, "stays"); Down(d, cr); Up1(cr); Is(c, d, cr, 1600, 200, "gone after face-down");
            var a = T3(new[] { Al, Kuri, Off }, none); var al = Put(a, 0, Al); var top = a.D.P(0).Deck[0]; Use(a, Al); c(top.Loc == Loc.Banished, "top card banished"); Is(c, a, al, 1800, 200, "+500"); a.D.RefreshPrompt(); c(!Acts(a, Al), "once"); a.EndTurn(); Go(a); Is(c, a, al, 1300, 200, "until the End Phase"); a.EndTurn(); Go(a); Ban(a, 0, Kuri); Kill(a, al, Kuri); c(a.D.P(0).Hand.Any(z => z.Name == Kuri), "a banished monster back to the hand");
            var b = T3(new[] { Al, Kuri }, none); var al2 = Put(b, 0, Al); Ban(b, 0, Kuri); b.D.TakeControl(al2, 1); b.D.Destroy(al2); Go(b, Kuri); c(al2.Loc == Loc.Grave && !b.D.P(0).Hand.Any(z => z.Name == Kuri), "destroyed on the opponent's side: nothing");
            var r = T3(new[] { Disk, "Trap Hole", "Gravity Bind", Pot }, new[] { "Trap Hole" }); var di = Put(r, 0, Disk); Gy(r, 0, "Gravity Bind"); Gy(r, 0, Pot); Gy(r, 1, "Trap Hole"); r.D.RefreshPrompt(); c(!Acts(r, Disk), "needs a Normal Trap in your GY"); Gy(r, 0, "Trap Hole"); Use(r, Disk, "Trap Hole"); c(r.D.P(0).Banished.Count == 1, "banished"); Is(c, r, di, 2200, 1500, "+500"); r.EndTurn(); Go(r); Is(c, r, di, 2200, 1500, "the opponent's turn"); r.EndTurn(); Go(r); Is(c, r, di, 1700, 1500, "then over");
        });
        T("P4 Firebird, Maji-Gire Panda: once for monsters destroyed together", c =>
        {
            foreach (var (n, prey, atk) in new[] { ("Firebird", Harpie, 1000), ("Maji-Gire Panda", Fang, 1000) })
            {
                var s = T3(new[] { n, prey, prey, prey, Kuri }, new[] { prey }); var m = Put(s, 0, n); var a = Put(s, 0, prey); var b = Put(s, 0, prey); var d = Put(s, 0, prey); var k = Put(s, 0, Kuri); var o = Put(s, 1, prey); int def = m.Data.Def;
                s.D.Destroy(new[] { a, b }); Go(s); Is(c, s, m, atk + 500, def, "2 together"); s.D.Destroy(d); Go(s); Is(c, s, m, atk + 1000, def, "1 more"); s.D.Destroy(k); Go(s); Is(c, s, m, atk + 1000, def, "another Type"); s.D.Destroy(o); Go(s); Is(c, s, m, atk + (n == "Firebird" ? 1000 : 1500), def, "the opponent's");
                Down(s, m); Up1(m); Is(c, s, m, atk, def, "after face-down");
                var u = T3(new[] { n, prey }, new[] { prey }); var mm = Put(u, 0, n); var x = Put(u, 0, prey); var y = Put(u, 1, prey); x.Attacks = 0; Hit(u, prey, prey); c(x.Loc == Loc.Grave && y.Loc == Loc.Grave, "double knock-out"); Is(c, u, mm, atk + 500, def, "both in one battle");
                var w = T3(new[] { n }, new[] { prey }); var mw = Put(w, 0, n); var t = Put(w, 1, prey); w.D.TakeControl(t, 0); w.D.Destroy(t); Go(w); Is(c, w, mw, atk + 500, def, "a stolen one on your side");
            }
        });
        T("P4 Giant Kozaky", c =>
        {
            const string Gk = "Giant Kozaky";
            var s = T3(new[] { Gk, "Kozaky" }, new[] { "Kozaky" }); Put(s, 1, "Kozaky"); var g = Put(s, 0, Gk); s.EndTurn(); Go(s); c(g.Loc == Loc.Monster, "their Kozaky is enough"); s.D.Destroy(s.Mon(1, "Kozaky")!); Go(s); c(g.Loc == Loc.Grave && Lp(s, 0) == 5500 && Lp(s, 1) == 8000, $"destroyed, 2500 to its controller: {Lp(s, 0)}/{Lp(s, 1)}");
            var t = T3(new[] { Gk, "Kozaky" }, none); Put(t, 0, "Kozaky"); var h = Put(t, 0, Gk); t.D.TakeControl(h, 1); t.D.Destroy(h); Go(t); c(Lp(t, 1) == 5500 && Lp(t, 0) == 8000, "its current controller"); var u = T3(new[] { Gk, "Kozaky" }, none); Put(u, 0, "Kozaky"); var d = Put(u, 0, Gk, set: true); u.D.Destroy(d); Go(u); c(Lp(u, 0) == 8000, "face-down: no damage");
            var v = T3(new[] { Gk, "Kozaky" }, new[] { "Macro Cosmos" }); Put(v, 0, "Kozaky"); var q = Put(v, 0, Gk); SetTrap(v, 1, "Macro Cosmos", up: true); v.D.Destroy(q); Go(v); c(q.Loc == Loc.Banished && Lp(v, 0) == 5500, $"Macro Cosmos: {Lp(v, 0)}");
        });
        T("P4 Great Maju Garzett", c =>
        {
            const string G = "Great Maju Garzett";
            Sc Sum(string trib) { var s = T3(new[] { G, trib, Drain }, none); Put(s, 0, trib); Hand(s, 0, G); s.D.RefreshPrompt(); s.Do(Act.Summon, G); Go(s, trib); return s; }
            var a = Sum(Neo); var m = a.Mon(0, G)!; Is(c, a, m, 3400, 0, "twice 1700"); a.EndTurn(); Go(a); Is(c, a, m, 3400, 0, "stays"); Down(a, m); Up1(m); Is(c, a, m, 0, 0, "after face-down");
            var b = Sum("Gren Maju Da Eiza"); Is(c, b, b.Mon(0, G)!, 0, 0, "Tributed a ? ATK monster"); a.D.Boost(m, 500); c(a.D.Atk(m) == 500, $"nothing below 0: {a.D.Atk(m)}"); b.D.Boost(b.Mon(0, G)!, 500); c(b.D.Atk(b.Mon(0, G)!) == 500, $"? counts as 0: {b.D.Atk(b.Mon(0, G)!)}");
        });
        T("P4 Imprisoned Queen Archfiend", c =>
        {
            const string Q1 = "Imprisoned Queen Archfiend", Pan = "Pandemonium", Fi = "Vilepawn Archfiend";
            Sc My(Sc s, params string[] w) { s.EndTurn(); Go(s); s.EndTurn(); Go(s, w); return s; }
            var s = T3(new[] { Q1 }, none); var m = Put(s, 0, Q1); s.EndTurn(); Go(s); c(Lp(s, 0) == 8000, "not in their Standby Phase"); s.EndTurn(); Go(s); c(Lp(s, 0) == 7000 && m.Loc == Loc.Monster, $"pays: {Lp(s, 0)}"); s.D.P(0).Lp = 900; My(s); c(m.Loc == Loc.Grave && Lp(s, 0) == 900, "can't pay: destroyed");
            var t = T3(new[] { Q1, Fi, Skull }, none); var f = Put(t, 0, Fi); Gy(t, 0, Q1); My(t, Fi); Is(c, t, f, f.Data.Atk, f.Data.Def, "no Pandemonium"); 
            var u = T3(new[] { Q1, Fi, Pan }, none); var g = Put(u, 0, Fi); Gy(u, 0, Q1); Hand(u, 0, Pan); Use(u, Pan); My(u, Fi); Is(c, u, g, g.Data.Atk + 1000, g.Data.Def, "+1000"); u.EndTurn(); Go(u); Is(c, u, g, g.Data.Atk, g.Data.Def, "until the End Phase");
        });
        T("P4 Man Beast of Ares", c =>
        {
            const string A = "Man Beast of Ares", Ring = "Ring of Destruction", Jar = "Jar of Greed";
            var s = T3(new[] { A, A, Pot, Pot, Pot }, new[] { Jar }); var m = Put(s, 0, A); var n = Put(s, 0, A); Hand(s, 0, Pot, Pot); Use(s, Pot); Is(c, s, m, 500, 500, "a chain of 1"); SetTrap(s, 1, Jar); s.D.RefreshPrompt(); s.Do(Act.Activate, Pot); With(s, Jar); Is(c, s, m, 1000, 500, "a chain of 2"); Is(c, s, n, 1000, 500, "the second one too");
            if (s.D.P(0).Deck.Any(z => z.Name == Pot)) Hand(s, 0, Pot); Use(s, Pot); Is(c, s, m, 1000, 500, "a chain of 1 after it");
            var t = T3(new[] { A, Reborn }, new[] { Jar }); Gy(t, 0, A); Hand(t, 0, Reborn); SetTrap(t, 1, Jar); t.D.RefreshPrompt(); t.Do(Act.Activate, Reborn); With(t, Jar, A); var r = t.Mon(0, A); c(r != null, "revived"); if (r != null) Is(c, t, r, 1000, 500, "it is there when the chain is over");
        });
        T("P4 Maniacal Servant, Necroface, Plague Wolf, Prometheus, Sea Koala", c =>
        {
            const string Ser = "Maniacal Servant", Nec = "Necroface", Wolf = "Plague Wolf", Pro = "Prometheus, King of the Shadows", Koa = "Sea Koala";
            var s = T3(new[] { Ser, Kuri, Kuri, Wall }, none); var m = Put(s, 0, Ser); Gy(s, 0, Kuri); Gy(s, 0, Kuri); Gy(s, 0, Wall); s.EndTurn(); Go(s, Kuri, Kuri); int n = s.D.P(0).Banished.Count; c(n > 0 && s.D.P(0).Banished.All(z => z.Name == Kuri), $"DARK monsters banished: {n}"); Is(c, s, m, 600, 1000 + 500 * n, "+500 DEF each"); s.EndTurn(); Go(s); Is(c, s, m, 600, 1000, "until the End Phase");
            var a = T3(new[] { Nec, Nec, Kuri, Pot }, new[] { Wall }); Ban(a, 0, Kuri, Pot); Ban(a, 1, Wall); Hand(a, 0, Nec); a.D.RefreshPrompt(); a.Do(Act.Summon, Nec); Go(a); var ne = a.Mon(0, Nec)!; Is(c, a, ne, 1500, 1800, "3 cards"); c(a.D.Players.All(p => p.Banished.Count == 0), "all back");
            foreach (bool two in new[] { false, true })
            {
                var b = T3(new[] { Nec, Nec, Nec }, none); var d = b.D.P(0).Deck; var second = d.First(z => z.Name == Nec); var first = d.Last(z => z.Name == Nec); d.Remove(first); b.D.P(0).Hand.Add(first); first.Loc = Loc.Hand;
                foreach (var z in d.Where(z => z.Name == Nec).ToList()) { d.Remove(z); if (z == second && two) d.Insert(1, z); else d.Add(z); }
                int d0 = d.Count, d1 = b.D.P(1).Deck.Count, e = two ? 10 : 5; b.D.Banish(first); Go(b); c(d0 - d.Count == e && d1 - b.D.P(1).Deck.Count == e, $"banished, second Necroface on top {two}: {d0 - d.Count} and {d1 - b.D.P(1).Deck.Count}, want {e}"); c(b.D.Flags.GetValueOrDefault("necroface") == 0, "counter back to 0");
            }
            var w = T3(new[] { Wolf }, none); var wo = Put(w, 0, Wolf); Use(w, Wolf); Is(c, w, wo, 2000, 1000, "doubled"); w.D.RefreshPrompt(); c(!Acts(w, Wolf), "once"); w.EndTurn(); Go(w); c(wo.Loc == Loc.Grave, "destroyed in the End Phase"); var w2 = T3(new[] { Wolf }, none); var wp = Put(w2, 0, Wolf); w2.EndTurn(); Go(w2); c(wp.Loc == Loc.Monster, "not used: stays");
            var p = T3(new[] { Pro, Kuri, Kuri, Wall, Reborn }, none); Gy(p, 0, Kuri); Gy(p, 0, Wall); Hand(p, 0, Pro); p.D.RefreshPrompt(); p.Do(Act.Summon, Pro); Go(p, Kuri); var pr = p.Mon(0, Pro)!; Is(c, p, pr, 1600, 800, "1 DARK monster"); p.EndTurn(); Go(p); Is(c, p, pr, 1200, 800, "until the end of the turn");
            var k = T3(new[] { Koa, Fang }, new[] { Skull }); Put(k, 0, Koa); var o = Put(k, 1, Skull); k.D.RefreshPrompt(); c(!Acts(k, Koa), "needs another Beast"); var fg = Put(k, 0, Fang); k.D.RefreshPrompt(); Use(k, Koa, Skull); Is(c, k, o, 0, 1200, "0"); k.D.RefreshPrompt(); c(!Acts(k, Koa), "once"); k.EndTurn(); Go(k); Is(c, k, o, 2500, 1200, "back");
        });
        T("P4 turned face-down: ATK, DEF and Level changes are gone, and nothing is undone twice", c =>
        {
            var s = T3(new[] { Skull, Moon, "Orgoth the Relentless" }, none); var m = Put(s, 0, Skull); s.D.Boost(m, 700, 700); Hand(s, 0, Moon); Use(s, Moon, Skull); Up1(m); Is(c, s, m, 2500, 1200, "a boost for the turn");
            var o = Put(s, 0, "Orgoth the Relentless"); Use(s, "Orgoth the Relentless"); c(s.D.Atk(o) > o.Data.Atk, "Orgoth rolled"); Down(s, o); Up1(o); Is(c, s, o, o.Data.Atk, o.Data.Def, "face-down"); s.EndTurn(); Go(s); s.EndTurn(); Go(s); Is(c, s, o, o.Data.Atk, o.Data.Def, "after the time ran out");
        });
        T("P4 Bark of Dark Ruler", c =>
        {
            const string Ba = "Bark of Dark Ruler";
            var s = T3(new[] { Ba, Skull }, new[] { Neo }); Put(s, 0, Skull); var f = Put(s, 1, Neo); SetTrap(s, 0, Ba); s.D.RefreshPrompt(); c(!Acts(s, Ba), "not outside the Damage Step"); ToBattle(s); s.Do(Act.Attack, Skull); bool used = With(s, Ba); c(used, "offered in the Damage Step"); c(Lp(s, 0) == 7900, $"100 LP paid: {Lp(s, 0)}"); c(Lp(s, 1) == 8000 - 900, $"100 less ATK: {Lp(s, 1)}");
            var t = T3(new[] { Ba, Neo }, new[] { Kuri }); Put(t, 0, Neo); Put(t, 1, Kuri); SetTrap(t, 0, Ba); ToBattle(t); t.Do(Act.Attack, Neo); c(!With(t, Ba), "not for a Warrior");
        });
    }
    /// From the Battle Phase on to Main Phase 2.
    static Sc Main2(Sc s) { s.D.RefreshPrompt(); if (s.D.Pending!.Options.Any(o => o.Act == Act.ToMain2)) { s.Do(Act.ToMain2); Go(s); } s.D.RefreshPrompt(); return s; }
}
