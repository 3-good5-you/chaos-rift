using PoC.Engine;
using Sc = PoC.Check.Scenarios.Sc;

namespace PoC.Check;

/// "Unaffected by" monsters and ATK / DEF changes, effect Tributes (2026-12-23): Yugipedia rulings of Horus LV6, Pole Position, Ectoplasmer.
/// What stays on the field (Equip, Field) stops applying; what resolved before the monster was unaffected stays; costs still take it.
static partial class LabTests
{
    static void Unaffected(Action<string, Action<Action<bool, string>>> T)
    {
        const string Horus = "Horus the Black Flame Dragon LV6", Wild = "Elemental HERO Wildheart", Pole = "Pole Position", Skull = "Summoned Skull", Kuri = "Kuriboh", Axe = "Axe Raider", AoD = "Axe of Despair", BLS = "Black Luster Soldier", BLR = "Black Luster Ritual";
        string[] none = Array.Empty<string>();
        Card Equipped(Sc s, string n, Card m) { var e = SetTrap(s, 0, n, up: true); e.EquippedTo = m; return e; }

        T("UNAFF Shield & Sword, Limiter Removal, Skull Dice, Amazoness Archers", c =>
        {
            var s = T3(new[] { Horus, Axe, "Shield & Sword" }, none); var h = Put(s, 0, Horus); var a = Put(s, 0, Axe); Hand(s, 0, "Shield & Sword"); Use(s, "Shield & Sword");
            c(s.D.Atk(a) == 1150, $"BOARD: switched ({s.D.Atk(a)})"); c(s.D.Atk(h) == 2300 && s.D.Def(h) == 1600, $"Horus LV6 {s.D.Atk(h)}/{s.D.Def(h)}");
            var l = T3(new[] { Pole, Mech, "Gadget Soldier", "Limiter Removal" }, none); SetTrap(l, 0, Pole, up: true); var top = Put(l, 0, Mech); var low = Put(l, 0, "Gadget Soldier"); int t0 = l.D.Atk(top), l0 = l.D.Atk(low); Hand(l, 0, "Limiter Removal"); Use(l, "Limiter Removal");
            c(t0 > l0 && l.D.Atk(low) == 2 * l0, $"BOARD: the lower one doubles ({l0} -> {l.D.Atk(low)})"); c(l.D.Atk(top) == t0, $"the highest doesn't ({t0} -> {l.D.Atk(top)})"); l.EndTurn(); Go(l); c(top.Loc == Loc.Monster, "and isn't destroyed in the End Phase");
            var d = T3(new[] { "Skull Dice" }, new[] { Wild, Axe }); SetTrap(d, 0, "Skull Dice"); var w = Put(d, 1, Wild); var o = Put(d, 1, Axe); Use(d, "Skull Dice"); c(d.D.Atk(o) < 1700, "BOARD: Axe Raider loses ATK"); c(d.D.Atk(w) == 1500, $"Wildheart {d.D.Atk(w)}");
            var r = T3(new[] { "Amazoness Archers", "Amazoness Fighter" }, new[] { Wild, Axe }); SetTrap(r, 0, "Amazoness Archers"); Put(r, 0, "Amazoness Fighter"); r.EndTurn(); Go(r); w = Put(r, 1, Wild); o = Put(r, 1, Axe); ToBattle(r); r.D.RefreshPrompt(); r.Do(Act.Attack, Axe, "Amazoness Fighter");
            c(With(r, "Amazoness Archers") && o.Loc == Loc.Grave, $"BOARD: Archers used, Axe Raider lost the battle at 1200 ({o.Loc})"); c(r.D.Atk(w) == 1500 && w.Var("mustattack") != r.D.Turn, $"Wildheart {r.D.Atk(w)}, must attack {w.Var("mustattack") == r.D.Turn}");
        });
        T("UNAFF one target, protected in the chain (Pole Position chained to it)", c =>
        {
            foreach (var n in new[] { "Rush Recklessly", "Shrink" })
            {
                var s = T3(new[] { n }, new[] { Skull, Pole }); var k = Put(s, 1, Skull); SetTrap(s, 1, Pole).SetTurn = -1; Hand(s, 0, n); s.D.RefreshPrompt(); s.Do(Act.Activate, n);
                bool chained = false; for (int g = 0; g < 60 && s.D.Pending is { Kind: not (Ask.Main or Ask.Battle) } p; g++) if (!chained && p.Player == 1 && Offers(s, Pole)) { chained = true; s.Respond(Pole); } else if (p.Kind == Ask.Respond) s.Pass(); else s.D.Submit(new Command(p.Player, new[] { 0 }));
                c(chained, $"BOARD {n}: Pole Position chained"); c(s.D.Atk(k) == 2500, $"{n}: {s.D.Atk(k)}");
            }
            var e = T3(new[] { "Rush Recklessly", Pole }, new[] { Skull }); var q = Put(e, 1, Skull); Hand(e, 0, "Rush Recklessly"); Use(e, "Rush Recklessly", Skull); SetTrap(e, 0, Pole, up: true); c(e.D.Atk(q) == 3200, $"resolved before Pole Position came: it keeps the 700 ({e.D.Atk(q)})");
        });
        T("UNAFF Equip and Field Spells stop applying, and come back", c =>
        {
            var s = T3(new[] { Pole, Skull, Axe, AoD, "Yami" }, none); var k = Put(s, 0, Skull); var a = Put(s, 0, Axe); Equipped(s, AoD, k); SetTrap(s, 0, "Yami", up: true); c(s.D.Atk(k) == 3700, $"BOARD {s.D.Atk(k)}");
            var pole = SetTrap(s, 0, Pole, up: true); c(s.D.Atk(k) == 2500 && s.D.Def(k) == 1200, $"the highest: {s.D.Atk(k)}/{s.D.Def(k)}"); c(!s.D.AffectedBy(s.D.P(0).FieldZone!).Contains(k), "no link line from the Field Spell"); pole.FaceUp = false; c(s.D.Atk(k) == 3700, "both count again without Pole Position");
            var h = T3(new[] { Horus, "Mountain", "Luster Dragon" }, none); var o = Put(h, 0, Horus); var u = Put(h, 0, "Luster Dragon"); int u0 = h.D.Atk(u); SetTrap(h, 0, "Mountain", up: true); c(h.D.Atk(u) == u0 + 200, "BOARD: Mountain"); c(h.D.Atk(o) == 2300, $"Horus LV6 {h.D.Atk(o)}");
            var m = T3(new[] { Pole, Mech, "Gadget Soldier", "Umi" }, none); var x = Put(m, 0, Mech); var y = Put(m, 0, "Gadget Soldier"); int x0 = m.D.Atk(x), y0 = m.D.Atk(y); SetTrap(m, 0, "Umi", up: true); c(m.D.Atk(x) == x0 - 200 && m.D.Atk(y) == y0 - 200, "BOARD: Umi weakens Machines"); SetTrap(m, 0, Pole, up: true); c(m.D.Atk(x) == x0 && m.D.Atk(y) == y0 - 200, $"only the highest is spared ({m.D.Atk(x)}, {m.D.Atk(y)})");
        });
        T("UNAFF Pole Position loop: highest only through the Equip Spell", c =>
        {
            var s = T3(new[] { Pole, Skull, Axe, AoD, "Dark Hole" }, none); Put(s, 0, Skull); var a = Put(s, 0, Axe); Equipped(s, AoD, a); SetTrap(s, 0, Pole, up: true); int v = s.D.Atk(a); c(v == 2700, $"no way out: every Spell applies ({v})");
            for (int i = 0; i < 5; i++) { s.D.Unaffected(a, s.D.P(0).Spells.First(z => z?.Name == AoD)); c(s.D.Atk(a) == v, "always the same"); }
        });
        T("UNAFF damage calculation and Levels", c =>
        {
            const string Zone = "Otherworld - The \"A\" Zone", Grey = "Alien Grey"; var s = T3(new[] { Zone, Grey }, new[] { Horus, Skull }); var g = Put(s, 0, Grey); var h = Put(s, 1, Horus); var k = Put(s, 1, Skull); SetTrap(s, 0, Zone, up: true);
            c(s.D.CalcAtk(k, g, 2500) == 2200, $"BOARD {s.D.CalcAtk(k, g, 2500)}"); c(s.D.CalcAtk(h, g, 2300) == 2300, $"Horus LV6 {s.D.CalcAtk(h, g, 2300)}");
            var o = T3(new[] { "A Legendary Ocean", "Torpedo Fish", "7 Colored Fish" }, none); var t = Put(o, 0, "Torpedo Fish"); var f = Put(o, 0, "7 Colored Fish"); int lt = o.D.Level(t), lf = o.D.Level(f), at = o.D.Atk(t); SetTrap(o, 0, "A Legendary Ocean", up: true); c(o.D.Level(f) == lf - 1, "BOARD: Levels go down"); c(o.D.Level(t) == lt && o.D.Atk(t) == at, $"Torpedo Fish Level {o.D.Level(t)}, ATK {o.D.Atk(t)}");
        });
        T("UNAFF Ritual Tributes", c =>
        {
            var s = T3(new[] { Horus, Elf, BLS, BLR }, none); Put(s, 0, Horus); Put(s, 0, Elf); Hand(s, 0, BLS, BLR); c(!Can(s, BLR), "Horus LV6 (6) + Mystical Elf (4): Horus can't be used, 4 isn't 8");
            var t = T3(new[] { Horus, Elf, Elf, BLS, BLR }, none); var h = Put(t, 0, Horus); Put(t, 0, Elf); Put(t, 0, Elf); Hand(t, 0, BLS, BLR); c(Can(t, BLR), "two Elves pay"); Use(t, BLR, Horus); c(t.Mon(0, BLS) != null && h.Loc == Loc.Monster && t.D.P(0).Grave.Count(k => k.Name == Elf) == 2, $"both Elves left, Horus stays: Horus {h.Loc}, Elves in the GY {t.D.P(0).Grave.Count(k => k.Name == Elf)}");
            const string Fulfil = "Contract with the Abyss", Ruin = "Demise, King of Armageddon"; var a = T3(new[] { Horus, Elf, Ruin, Fulfil }, none); Put(a, 0, Horus); Put(a, 0, Elf); Hand(a, 0, Ruin, Fulfil); c(!Can(a, Fulfil), "Contract with the Abyss: not with Horus LV6 either");
        });
        T("UNAFF Tributes by an effect, and costs", c =>
        {
            var s = T3(new[] { "Ectoplasmer", Horus }, none); SetTrap(s, 0, "Ectoplasmer", up: true); var h = Put(s, 0, Horus); s.EndTurn(); Go(s); c(h.Loc == Loc.Monster && s.D.P(1).Lp == 8000, $"Ectoplasmer: Horus {h.Loc}, their LP {s.D.P(1).Lp}");
            var e = T3(new[] { "Ectoplasmer", Skull }, none); SetTrap(e, 0, "Ectoplasmer", up: true); Put(e, 0, Skull); e.EndTurn(); Go(e); c(e.D.P(1).Lp == 6750, $"BOARD: Summoned Skull pays ({e.D.P(1).Lp})");
            var p = T3(new[] { "Share the Pain", Elf }, new[] { Horus }); Put(p, 0, Elf); h = Put(p, 1, Horus); Hand(p, 0, "Share the Pain"); if (Can(p, "Share the Pain")) Use(p, "Share the Pain"); c(h.Loc == Loc.Monster, "Share the Pain can't take Horus LV6");
            var k = T3(new[] { "Share the Pain", Horus }, new[] { Elf }); h = Put(k, 0, Horus); Put(k, 1, Elf); Hand(k, 0, "Share the Pain"); Use(k, "Share the Pain"); c(h.Loc == Loc.Grave && k.Mon(1, Elf) == null, "as the cost it goes");
            const string Moth = "Chrysalis Mole", Neo2 = "Neo-Spacian Grand Mole"; var r = T3(new[] { "Cocoon Rebirth", Pole, Moth, Neo2 }, none); SetTrap(r, 0, "Cocoon Rebirth", up: true).Vars["stay"] = 1; SetTrap(r, 0, Pole, up: true); var m = Put(r, 0, Moth); Gy(r, 0, Neo2); Use(r, "Cocoon Rebirth", Moth, Neo2); c(r.Mon(0, Neo2) != null, "BOARD: Summoned"); c(m.Loc == Loc.Grave, $"Cocoon Rebirth's Tribute is a cost: {m.Loc}");
        });
        T("UNAFF what depends on the change that didn't happen", c =>
        {
            const string PB = "Power Bond", CE = "Cyber End Dragon", CD = "Cyber Dragon";
            foreach (var pole in new[] { true, false })
            {
                var s = new Sc(new[] { PB, CD, CD, CD, Pole }, none, classic: false, extra0: new[] { CE }); Go(s); s.EndTurn(); Go(s); s.EndTurn(); Go(s); Hand(s, 0, PB, CD, CD, CD); if (pole) SetTrap(s, 0, Pole, up: true); Use(s, PB);
                int atk = s.D.Atk(s.Mon(0, CE)!); s.EndTurn(); Go(s); c(atk == (pole ? 4000 : 8000) && s.D.P(0).Lp == (pole ? 8000 : 4000), $"Power Bond, Pole Position {pole}: ATK {atk}, LP {s.D.P(0).Lp}");
            }
            var r = T3(new[] { "Riryoku", Axe }, new[] { Skull, Pole }); var a = Put(r, 0, Axe); var k = Put(r, 1, Skull); SetTrap(r, 1, Pole).SetTurn = -1; Hand(r, 0, "Riryoku"); r.D.RefreshPrompt(); r.Do(Act.Activate, "Riryoku"); bool ch = false;
            for (int g = 0; g < 60 && r.D.Pending is { Kind: not (Ask.Main or Ask.Battle) } p; g++) if (!ch && p.Player == 1 && Offers(r, Pole)) { ch = true; r.Respond(Pole); } else if (p.Kind == Ask.Respond) r.Pass(); else r.D.Submit(new Command(p.Player, new[] { p.Text.Contains("Halve") ? p.Options.FindIndex(o => o.Card == k) : 0 }));
            c(ch, "BOARD: Pole Position chained"); c(r.D.Atk(k) == 2500 && r.D.Atk(a) == 1700, $"Riryoku: {r.D.Atk(k)} / {r.D.Atk(a)}");
            var v = T3(new[] { Wild, Axe, AoD, AoD, "Reverse Trap" }, none); var w = Put(v, 0, Wild); var x = Put(v, 0, Axe); Equipped(v, AoD, w); var e2 = v.D.P(0).Deck.First(z => z.Name == AoD); v.D.Place(e2, 0, Loc.Spell); e2.FaceUp = true; e2.EquippedTo = x; SetTrap(v, 0, "Reverse Trap"); Use(v, "Reverse Trap"); c(v.D.Atk(x) == 700 && v.D.Atk(w) == 2500, $"Reverse Trap: Axe Raider {v.D.Atk(x)}, Wildheart {v.D.Atk(w)}");
            var z2 = T3(new[] { Wild, "Strike Slash" }, new[] { Elf }); w = Put(z2, 0, Wild); Def(Put(z2, 1, Elf)); SetTrap(z2, 0, "Strike Slash"); ToBattle(z2); z2.D.RefreshPrompt(); z2.Do(Act.Attack, Wild, Elf); c(With(z2, "Strike Slash") && !z2.D.Allowed(Q.Piercing, w), "Strike Slash: no piercing either");
            const string Veno = "Vennominaga the Deity of Poisonous Snakes"; var y = T3(new[] { Veno, "Yubel" }, none); var ve = Put(y, 0, Veno); var yu = Put(y, 0, "Yubel"); y.EndTurn(); Go(y, "Yes"); c(ve.Loc == Loc.Monster && yu.Loc != Loc.Monster, $"Yubel can't Tribute Vennominaga: {ve.Loc}, Yubel {yu.Loc}");
            var q = T3(new[] { Veno, "Volcanic Queen" }, none); ve = Put(q, 0, Veno); Put(q, 0, "Volcanic Queen"); q.EndTurn(); Go(q, "Yes"); c(ve.Loc == Loc.Monster && q.D.P(0).Lp == 7000, $"nor Volcanic Queen: LP {q.D.P(0).Lp}");
        });
        T("UNAFF locks: attacks, positions, negation", c =>
        {
            foreach (var (n, foe, own) in new[] { ("Gravity Bind", Wild, false), ("Wall of Revealing Light", Wild, true), ("Messenger of Peace", Horus, false), ("Swords of Revealing Light", Horus, true) })
            {
                var s = T3(new[] { foe, Skull }, new[] { n }); var m = Put(s, 0, foe); var k = Put(s, 0, Skull); var l = SetTrap(s, 1, n, up: true); l.Vars["wall"] = 9000; l.Vars["stay"] = 1; s.D.Seq++; ToBattle(s);
                c(!s.D.CanAttack(k), $"BOARD: {n} stops Summoned Skull"); c(s.D.CanAttack(m), $"{n}: {foe} attacks");
            }
            var d = T3(new[] { Wild, Skull }, new[] { "Skill Drain" }); var w = Put(d, 0, Wild); var o = Put(d, 0, Skull); SetTrap(d, 1, "Skill Drain").SetTurn = -1; d.EndTurn(); Go(d); Use(d, "Skill Drain"); c(d.D.Negated(o), "BOARD: Skill Drain"); c(!d.D.Negated(w), "Skill Drain: Wildheart was there first");
            var late = T3(new[] { Wild, Skull }, new[] { "Skill Drain" }); SetTrap(late, 1, "Skill Drain", up: true); w = Put(late, 0, Wild); c(late.D.Negated(w), "Skill Drain was there first: Wildheart is negated");
        });
        T("UNAFF shuffled into the Deck", c =>
        {
            var e = T3(new[] { "EN Shuffle", "Elemental HERO Neos", Pole, "Elemental HERO Avian" }, none); var n = Put(e, 0, "Elemental HERO Neos"); SetTrap(e, 0, Pole, up: true); Hand(e, 0, "EN Shuffle"); if (Can(e, "EN Shuffle")) Use(e, "EN Shuffle", "Elemental HERO Neos"); c(n.Loc == Loc.Monster, $"EN Shuffle: Neos {n.Loc}");
        });
        T("NEGATE Skill Drain chained to a monster's effect", c =>
        {
            foreach (var (n, stays) in new[] { ("Tribe-Infecting Virus", true), ("Cannon Soldier", true), ("Exiled Force", false) })
            {
                var s = T3(new[] { n, Kuri, Axe }, new[] { "Skill Drain", Skull }); Put(s, 0, n); Put(s, 0, Kuri); Hand(s, 0, Axe); var k = Put(s, 1, Skull); SetTrap(s, 1, "Skill Drain").SetTurn = -1; s.D.RefreshPrompt(); s.Do(Act.Activate, n); bool ch = false;
                for (int g = 0; g < 60 && s.D.Pending is { Kind: not (Ask.Main or Ask.Battle) } p; g++) if (!ch && p.Player == 1 && Offers(s, "Skill Drain")) { ch = true; s.Respond("Skill Drain"); } else if (p.Kind == Ask.Respond) s.Pass(); else s.D.Submit(new Command(p.Player, new[] { Math.Max(0, p.Options.FindIndex(q => q.Text == "Fiend" || q.Card?.Name == (stays ? Kuri : Skull))) }));
                c(ch, $"BOARD {n}: Skill Drain chained"); bool did = k.Loc != Loc.Monster || Lp(s, 1) < 7000; c(did == !stays, $"{n}: {(did ? "worked" : "negated")}");
            }
        });
        T("NECRO effects on the GY are negated as a whole", c =>
        {
            const string Valley = "Necrovalley", Chief = "Gravekeeper's Chief";
            foreach (var (n, gy, k, draw) in new[] { ("Pot of Avarice", Skull, 5, 2), ("Fifth Hope", "Elemental HERO Avian", 5, 2), ("Exchange of the Spirit", Skull, 15, 0) }) foreach (bool chief in new[] { false, true })
            {
                bool both = n[0] == 'E'; var s = T3(Enumerable.Repeat(gy, k).Concat(new[] { n, Chief }).ToArray(), new[] { Valley, Chief }.Concat(Enumerable.Repeat(Skull, 15)).ToArray()); for (int i = 0; i < k; i++) { Gy(s, 0, gy); if (both) Gy(s, 1, Skull); }
                SetTrap(s, 1, Valley, up: true); if (chief) { Put(s, 0, Chief); if (both) Put(s, 1, Chief); }
                if (both) SetTrap(s, 0, n).SetTurn = -1; else Hand(s, 0, n); int d0 = s.D.P(0).Deck.Count, h0 = HandN(s, 0) - (both ? 0 : 1); if (!Can(s, n)) { c(false, $"BOARD {n}: not offered"); continue; } Use(s, n);
                int left = s.D.P(0).Grave.Count(g => g.Name == gy); if (chief) c(left < k, $"{n}: works with Gravekeeper's Chief ({left} left)"); else c(left == k && HandN(s, 0) == h0 && s.D.P(0).Deck.Count == d0, $"{n}: GY {left}, hand {h0} -> {HandN(s, 0)}, Deck {d0} -> {s.D.P(0).Deck.Count}");
            }
            foreach (bool chief in new[] { false, true }) { var r = T3(new[] { "Monster Reborn", Skull, Chief }, new[] { Valley }); SetTrap(r, 1, Valley, up: true); Gy(r, 0, Skull); if (chief) Put(r, 0, Chief); Hand(r, 0, "Monster Reborn"); c(Can(r, "Monster Reborn") == chief, $"Monster Reborn, Chief {chief}"); }
            var g2 = T3(new[] { "Beast of Gilfer", Axe, "Offerings to the Doomed" }, new[] { Valley, Skull }); Put(g2, 0, Axe); Put(g2, 1, Skull); var b = Put(g2, 0, "Beast of Gilfer"); SetTrap(g2, 1, Valley, up: true); Hand(g2, 0, "Offerings to the Doomed"); Use(g2, "Offerings to the Doomed", "Beast of Gilfer"); c(b.Loc == Loc.Grave && b.EquippedTo == null, $"Beast of Gilfer: {b.Loc}");
        });
        T("EQUIP a Crystal Beast placed as a Spell drops its Equips; face-down monsters take none", c =>
        {
            const string Cb = "Crystal Beast Topaz Tiger"; var s = T3(new[] { Cb, AoD, "Offerings to the Doomed" }, new[] { Skull }); var m = Put(s, 0, Cb); Put(s, 1, Skull); var e = Equipped(s, AoD, m); Hand(s, 0, "Offerings to the Doomed"); Use(s, "Offerings to the Doomed", Cb, "Yes");
            c(m.Loc == Loc.Spell, $"BOARD: {m.Loc}"); c(e.Loc == Loc.Grave, $"Axe of Despair {e.Loc}");
            var b = T3(new[] { "Brain Jacker" }, new[] { Skull }); var k = Put(b, 1, Skull, set: true); var j = Put(b, 0, "Brain Jacker", set: true); b.D.RefreshPrompt(); b.Do(Act.FlipSummon, "Brain Jacker"); Go(b); c(j.Loc == Loc.Monster && k.Controller == 1, $"Brain Jacker: {j.Loc}, Skull with {k.Controller}");
        });
        T("RULING a Special Summon that has to happen: not activated when it can't", c =>
        {
            const string V = "Vanity's Ruler", Bub = "Elemental HERO Bubbleman", Av = "Elemental HERO Avian", Sh = "Bubble Shuffle", Gal = "Gallis the Star Beast", Rel = "Relieve Monster", Wild = "Wild Fire", Acc = "Blaze Accelerator", Gold = "Golden Rule", Circ = "Magician's Circle", Eq = "The Grave of Enkindling", Tig = "Crystal Beast Topaz Tiger", Elf = "Mystical Elf";
            foreach (bool locked in new[] { false, true })
            {
                Sc S(params string[] mine) { var s = T3(mine, new[] { V, Skull, Axe, "Dark Magician" }); if (locked) Put(s, 1, V); return s; }
                void Is(Sc s, string card, bool can) { bool got = Can(s, card); c(got == can, $"{card}, {(locked ? "no Special Summons" : "free")}: offered {got}"); }
                var a = S(Sh, Bub, Av); Put(a, 0, Bub); Put(a, 1, Skull); Hand(a, 0, Sh, Av); Is(a, Sh, !locked);
                var b = S(Gal); Hand(b, 0, Gal); Is(b, Gal, !locked);
                var w = S(Wild, Acc); SetTrap(w, 0, Acc, up: true); Put(w, 1, Skull); Hand(w, 0, Wild); Is(w, Wild, !locked);
                var g = S(Gold, Tig, "Crystal Beast Amber Mammoth", "Crystal Beast Ruby Carbuncle"); Hand(g, 0, Gold, Tig); Is(g, Gold, !locked);
                bool Asked(Sc s, string trap, string foe, string mine) { SetTrap(s, 0, trap); s.D.RefreshPrompt(); Until(s, 1); s.D.RefreshPrompt(); s.Do(Act.ToBattle); Go(s); s.Do(Act.Attack, foe, mine); for (int i = 0; i < 12 && !s.Has(Ask.Main) && !s.Has(Ask.Battle); i++) { if (Offers(s, trap)) return true; if (s.Has(Ask.Respond)) s.Pass(); else break; } return false; }
                var r = S(Rel, Axe, Kuri); Put(r, 0, Kuri); Put(r, 1, Skull); Hand(r, 0, Axe); bool q = Asked(r, Rel, Skull, Kuri); c(q == !locked, $"Relieve Monster, locked {locked}: offered {q}");
                var m = S(Circ, Elf, Kuri); Put(m, 0, Kuri); Put(m, 1, "Dark Magician"); q = Asked(m, Circ, "Dark Magician", Kuri); c(q == !locked, $"Magician's Circle, locked {locked}: offered {q}");
                var e = S(Eq, Axe, Kuri); Put(e, 0, Kuri); Put(e, 1, Skull); q = Asked(e, Eq, Skull, Kuri); c(q == !locked, $"The Grave of Enkindling, locked {locked}: offered {q}");
            }
        });
        T("MACRO costs that send to the GY can't be paid", c =>
        {
            const string Mc = "Macro Cosmos", Fiend = "Summoned Skull";
            foreach (bool macro in new[] { false, true })
            {
                void Is(string card, string[] with, Action<Sc> set, bool proc = false)
                {
                    var s = T3(with.Append(card).ToArray(), new[] { Mc, Skull, Axe }); if (macro) SetTrap(s, 1, Mc, up: true); set(s); s.D.RefreshPrompt();
                    bool got = s.D.Pending!.Options.Any(o => o.Act == (proc ? Act.Special : Act.Activate) && o.Card?.Name == card); c(got == !macro, $"{card}, Macro Cosmos {macro}: offered {got}");
                }
                Is("Card Trooper", new[] { Axe }, s => Put(s, 0, "Card Trooper"));
                Is("King of the Swamp", new[] { "Polymerization" }, s => Hand(s, 0, "King of the Swamp"));
                Is("Destroyersaurus", new[] { "Jurassic World" }, s => Hand(s, 0, "Destroyersaurus"));
                Is("Puppet Plant", new[] { Axe }, s => { Hand(s, 0, "Puppet Plant"); Put(s, 1, "Axe Raider"); });
                Is("Lady Ninja Yae", new[] { "Harpie Lady" }, s => { Put(s, 0, "Lady Ninja Yae"); Hand(s, 0, "Harpie Lady"); SetTrap(s, 1, Axe); });
                Is("Cranium Fish", new[] { "Cranium Fish" }, s => { Put(s, 0, "Cranium Fish"); Hand(s, 0, "Cranium Fish"); Put(s, 1, Skull, set: true); });
                Is("Emergency Provisions", new[] { Axe }, s => { Hand(s, 0, "Emergency Provisions"); SetTrap(s, 0, Axe, up: true); });
                Is("Orbital Bombardment", new[] { "Alien Shocktrooper" }, s => { SetTrap(s, 0, "Orbital Bombardment"); Put(s, 0, "Alien Shocktrooper"); SetTrap(s, 1, Axe); });
                Is("Familiar-Possessed - Aussa", new[] { "Aussa the Earth Charmer", "Gemini Elf" }, s => { Hand(s, 0, "Familiar-Possessed - Aussa"); Put(s, 0, "Aussa the Earth Charmer"); Put(s, 0, "Gemini Elf"); }, true);
                Is("Volcanic Doomfire", new[] { "Tri-Blaze Accelerator" }, s => { Hand(s, 0, "Volcanic Doomfire"); SetTrap(s, 0, "Tri-Blaze Accelerator", up: true); }, true);
                Is("Elemental HERO Neo Bubbleman", new[] { "Elemental HERO Bubbleman", "Metamorphosis" }, s => { Hand(s, 0, "Elemental HERO Neo Bubbleman", "Metamorphosis"); Put(s, 0, "Elemental HERO Bubbleman"); }, true);
                Is("Jowgen the Spiritualist", new[] { Kuri }, s => { Put(s, 0, "Jowgen the Spiritualist"); Hand(s, 0, Kuri); });
                Is("Return of the Doomed", new[] { Kuri }, s => Hand(s, 0, "Return of the Doomed", Kuri));
                { var s = T3(new[] { "Jinzo - Lord", "Jinzo" }, new[] { "Dimensional Fissure" }); if (macro) SetTrap(s, 1, "Dimensional Fissure", up: true); Hand(s, 0, "Jinzo - Lord"); Put(s, 0, "Jinzo"); s.D.RefreshPrompt(); c(s.D.Pending!.Options.Any(o => o.Act == Act.Special) == !macro, $"Jinzo - Lord, Dimensional Fissure {macro}"); }   // Jinzo turns Macro Cosmos off
                Is("Neos Wiseman", new[] { "Elemental HERO Neos", "Yubel" }, s => { Hand(s, 0, "Neos Wiseman"); Put(s, 0, "Elemental HERO Neos"); Put(s, 0, "Yubel"); }, true);
                Is("Chimeratech Fortress Dragon", new[] { "Cyber Dragon", "Cyber Dragon" }, s => { Put(s, 0, "Cyber Dragon"); Put(s, 0, "Cyber Dragon"); }, true);
                Is("Crystal Raigeki", new[] { "Crystal Beast Topaz Tiger" }, s => { SetTrap(s, 0, "Crystal Raigeki"); SetTrap(s, 0, "Crystal Beast Topaz Tiger", up: true).Vars["asspell"] = 1; Put(s, 1, Skull); });
                Is("Cunning of the Six Samurai", new[] { "The Six Samurai - Zanji" }, s => { Hand(s, 0, "Cunning of the Six Samurai"); Put(s, 0, "The Six Samurai - Zanji"); });
                Is("Vampire Genesis", new[] { "Vampire Lord", "Skull Servant" }, s => { Put(s, 0, "Vampire Genesis"); Hand(s, 0, "Vampire Lord"); Gy(s, 0, "Skull Servant"); });
                foreach (var ex in new[] { "Arcana Force EX - The Light Ruler", "Arcana Force EX - The Dark Ruler" }) Is(ex, new[] { Kuri, Kuri, Kuri }, s => { Hand(s, 0, ex); for (int i = 0; i < 3; i++) Put(s, 0, Kuri); }, true);
            }
        });
        T("RULING no activation when nothing can be Summoned; Dimensional Fissure and Crystal Beasts as Spells", c =>
        {
            const string Sh = "Bubble Shuffle", Bub = "Elemental HERO Bubbleman", Neo2 = "Elemental HERO Neo Bubbleman", Gold = "Golden Rule", Tig = "Crystal Beast Topaz Tiger", Mam = "Crystal Beast Amber Mammoth", Gal = "Gallis the Star Beast", Emp = "Emergency Provisions", Fis = "Dimensional Fissure", Nex = "NEX";
            var a = T3(new[] { Sh, Bub, Neo2 }, new[] { Skull }); Put(a, 0, Bub); Put(a, 1, Skull); Hand(a, 0, Sh, Neo2); c(!Can(a, Sh), "Bubble Shuffle with only Neo Bubbleman");
            var g = T3(new[] { Gold, Tig, Tig, Mam }, new[] { Skull }); Hand(g, 0, Gold); c(!Can(g, Gold), "Golden Rule, none in the hand or GY"); Hand(g, 0, Gold, Tig); c(!Can(g, Gold), "Golden Rule, no other name possible");
            var l = T3(new[] { Gal, Kuri, Kuri, Kuri, Kuri, Kuri }, new[] { Skull }); for (int i = 0; i < 5; i++) Put(l, 0, Kuri); Hand(l, 0, Gal); c(!Can(l, Gal), "Gallis on a full field");
            var f = T3(new[] { Emp, Tig, Fis }, new[] { Skull }); SetTrap(f, 0, Fis, up: true); var t = SetTrap(f, 0, Tig, up: true); t.Vars["asspell"] = 1; Hand(f, 0, Emp); Use(f, Emp, Tig); c(t.Loc == Loc.Grave, $"Dimensional Fissure: a Crystal Beast treated as a Spell goes to the {t.Loc}");
        });
        T("RULING Infernal Dragon, Dark Guardian", c =>
        {
            const string Inf = "Infernal Dragon", V = "Vanity's Ruler", Gua = "Dark Guardian";
            foreach (bool locked in new[] { false, true })
            {
                var s = T3(new[] { Inf, Kuri, "Dark Hole", "Offerings to the Doomed" }, new[] { V }); var i = Put(s, 0, Inf); var k = Put(s, 0, Kuri); if (locked) Put(s, 1, V); Hand(s, 0, "Offerings to the Doomed"); Use(s, "Offerings to the Doomed", Inf, "Yes", Kuri);
                c(locked ? i.Loc == Loc.Grave && k.Loc == Loc.Monster : i.Loc == Loc.Monster && k.Loc == Loc.Grave, $"Infernal Dragon, no Special Summons {locked}: it {i.Loc}, Kuriboh {k.Loc}");
            }
            foreach (bool element in new[] { true, false })
            {
                var g = T3(new[] { Gua }, new[] { "Raigeki", "Shrink", "Dark Hole", Skull }); var d = Put(g, 0, Gua); d.SummonedBy = element ? "Dark Element" : Gua; Until(g, 1); Hand(g, 1, "Raigeki"); Use(g, "Raigeki"); c((d.Loc == Loc.Monster) == element, $"Raigeki, by Dark Element {element}: {d.Loc}");
                var h = T3(new[] { Gua, "Shrink", "Dark Hole" }, new[] { Skull }); d = Put(h, 0, Gua); d.SummonedBy = element ? "Dark Element" : Gua; int full = h.D.Atk(d); var by = h.D.Cards.First(k => k.Name == Skull); c(h.D.Unaffected(d, by) == element, $"another monster's effect, by Dark Element {element}"); c(!h.D.Unaffected(d, h.D.Cards.First(k => k.Name == "Dark Hole" && k.Owner == 0)), "your own Spell still works");
            }
        });
        T("RULING limits on the player bind unaffected monsters too; Staunch Defender", c =>
        {
            const string Hor = "Horus the Black Flame Dragon LV6", Wild = "Elemental HERO Wildheart", Cw = "Clear World", Sd = "Staunch Defender", Be = "Blue-Eyes White Dragon";
            var s = T3(new[] { Hor }, new[] { "Toll" }); var h = Put(s, 0, Hor); SetTrap(s, 1, "Toll", up: true); s.D.P(0).Lp = 500; c(!s.D.CanAttack(h), "Toll, 500 LP: Horus LV6 can't pay"); s.D.P(0).Lp = 600; c(s.D.CanAttack(h), "Toll, 600 LP");
            var w = T3(new[] { Hor, Skull }, new[] { Cw }); h = Put(w, 0, Hor); Put(w, 0, Skull); SetTrap(w, 1, Cw, up: true); c(!w.D.CanAttack(h), "Clear World, DARK: you cannot declare an attack");
            var g = T3(new[] { Hor }, new[] { "Gravekeeper's Servant", "Macro Cosmos" }); SetTrap(g, 1, "Gravekeeper's Servant", up: true); h = Put(g, 0, Hor); c(g.D.CanAttack(h), "Gravekeeper's Servant alone"); SetTrap(g, 1, "Macro Cosmos", up: true); c(!g.D.CanAttack(h), "with Macro Cosmos nothing can be sent: no attack");
            var d = T3(new[] { Sd, Kuri, Be }, new[] { Wild, Skull }); Put(d, 0, Kuri); var b = Put(d, 0, Be); b.Defense = true; SetTrap(d, 0, Sd); Until(d, 1); Put(d, 1, Wild); Put(d, 1, Skull); d.D.RefreshPrompt(); d.Do(Act.ToBattle); Go(d); d.Do(Act.Attack, Skull, Kuri); Until(d, Sd); Go(d, Be, Be);
            c(d.D.Pending!.Options.Any(o => o.Act == Act.ToMain2), $"Staunch Defender: Wildheart is not forced to attack ({d.D.Pending})");
        });
        T("NEGATE Skill Drain and Wildheart: a second Skill Drain, turned face-down", c =>
        {
            const string Wild = "Elemental HERO Wildheart", Dr = "Skill Drain", Bk = "Book of Moon";
            var s = T3(new[] { Wild, Dr, Dr, Bk }, new[] { Skull }); var w = Put(s, 0, Wild); SetTrap(s, 0, Dr); Use(s, Dr); c(!s.D.Negated(w), "first Skill Drain"); SetTrap(s, 0, Dr); Use(s, Dr); c(!s.D.Negated(w), "second Skill Drain");
            Hand(s, 0, Bk); Use(s, Bk, Wild); c(!w.FaceUp, "face-down"); w.FaceUp = true; s.D.RefreshPrompt(); s.D.Seq++; c(s.D.Negated(w), "face-up again: Skill Drain was active first");
        });
        T("NECRO Hero Medal, Litmus Doom Ritual, Cockroach Knight, Fusion materials", c =>
        {
            const string Valley = "Necrovalley", Med = "Hero Medal", Lit = "Litmus Doom Ritual", Sw = "Litmus Doom Swordsman", Ck = "Cockroach Knight", Cy = "Cyber Dragon", Twin = "Cyber Twin Dragon", Mst2 = "Mystical Space Typhoon";
            var s = T3(new[] { Med }, new[] { Valley, Mst2 }); SetTrap(s, 1, Valley, up: true); var m = SetTrap(s, 0, Med); Until(s, 1); Hand(s, 0); Hand(s, 1, Mst2); Use(s, Mst2, Med); c(m.Loc == Loc.Grave && s.D.P(0).Hand.Count == 0, $"Hero Medal {m.Loc}, drew {s.D.P(0).Hand.Count}");
            var l = T3(new[] { Lit, Sw }, new[] { Valley }); SetTrap(l, 1, Valley, up: true); var r = Gy(l, 0, Lit); Gy(l, 0, Sw); Hand(l, 0); if (Can(l, Lit)) Use(l, Lit, Sw); c(r.Loc == Loc.Grave && l.D.P(0).Hand.Count == 0, $"Litmus Doom Ritual {r.Loc}, drew {l.D.P(0).Hand.Count}");
            var k = T3(new[] { Ck }, new[] { Valley, Skull }); SetTrap(k, 1, Valley, up: true); var ck = Put(k, 0, Ck); Put(k, 1, Skull); Hit(k, Ck, Skull); c(ck.Loc == Loc.Grave, $"Cockroach Knight destroyed by battle: {ck.Loc}");
            var f = T3(new[] { Cy, Cy, Cy, Cy, "Polymerization", Twin }, new[] { Valley }); SetTrap(f, 1, Valley, up: true); Hand(f, 0, Cy, Cy, "Polymerization"); var g1 = Gy(f, 0, Cy); var g2 = Gy(f, 0, Cy); f.D.TurnFlags.Add("fusionsupport0"); f.D.RefreshPrompt(); Use(f, "Polymerization", Twin, "Yes"); c(g1.Loc == Loc.Grave && g2.Loc == Loc.Grave, $"Cybernetic Fusion Support: {g1.Loc}, {g2.Loc}");
        });
        T("RULING Relieve Monster, Bubble Shuffle, Wild Fire, Bark of Dark Ruler", c =>
        {
            const string Rel = "Relieve Monster", Bub = "Elemental HERO Bubbleman", Sh = "Bubble Shuffle", Wild = "Wild Fire", Acc = "Blaze Accelerator", Ba = "Bark of Dark Ruler", Wing = "Elemental HERO Flame Wingman";
            Sc Foe(string mine, params string[] hand) { var s = T3(new[] { Rel, Axe, Axe, Kuri }, new[] { Skull }); Hand(s, 0, hand); SetTrap(s, 0, Rel); Until(s, 1); Hand(s, 0, hand); Put(s, 0, mine); Put(s, 1, Skull); s.D.RefreshPrompt(); s.Do(Act.ToBattle); Go(s); s.Do(Act.Attack, Skull, mine); return s; }
            var n = Foe(Axe); bool off = false; for (int i = 0; i < 9 && n.Has(Ask.Respond); i++) { off |= Offers(n, Rel); n.Pass(); } c(!off, "Relieve Monster without a Level 4 in the hand: not offered");
            var y = Foe(Axe, Axe); var on = y.Mon(0, Axe)!; Until(y, Rel); Go(y, Axe, Axe); c(y.D.P(0).MonstersOnField.Count() == 1, $"with one: {string.Join(",", y.D.P(0).MonstersOnField)}");
            var h = T3(new[] { Sh, Bub }, new[] { Skull }); Put(h, 0, Bub); Put(h, 1, Skull); Hand(h, 0, Sh); c(!Can(h, Sh), "Bubble Shuffle without an Elemental HERO in the hand");
            var w = T3(new[] { Wild, Acc }, new[] { Skull }); SetTrap(w, 0, Acc, up: true); Hand(w, 0, Wild); c(!Can(w, Wild), "Wild Fire on an empty field");
            var b = T3(new[] { Ba, Skull }, new[] { Neo }); Put(b, 0, Skull); Put(b, 1, Neo); SetTrap(b, 0, Ba); ToBattle(b); b.Do(Act.Attack, Skull); for (int i = 0; i < 9 && !Offers(b, Ba); i++) b.Pass(); b.Respond(Ba);
            int most = b.D.Pending!.Options.Max(o => int.TryParse(o.Text, out var v) ? v : 0), need = Math.Max(b.Mon(1, Neo)!.Data.Atk, b.Mon(1, Neo)!.Data.Def) / 100 * 100; c(most == need, $"Bark: up to {most}, needed {need}");
        });
        T("UNAFF the CPU keeps an ATK drop its attacker is unaffected by", c =>
        {
            foreach (var trap in new[] { "Skull Dice", "Mask of Weakness" }) foreach (var foe in new[] { Wild, Axe }) foreach (var lvl in new[] { "Classic", "Plus", "Seer" }) foreach (ulong seed in new ulong[] { 1, 20 })
            {
                // real moves only, or Seer can't look ahead
                var s = new Sc(new[] { foe, Elf, Elf, Elf, Elf }, new[] { trap, "Celtic Guardian", Elf, Elf, Elf }, classic: false, seed: seed); Go(s); s.Do(Act.Summon, foe); Go(s); s.EndTurn(); Go(s); s.Do(Act.Summon, "Celtic Guardian"); Go(s); s.Do(Act.SetSpell, trap); Go(s); s.EndTurn(); Go(s);
                bool used = false; s.D.OnEvent += e => used |= e.Kind == EvKind.Activated && e.Card?.Name == trap; var ai = lvl == "Seer" ? Ai.ForLevel(1, seed, 7) : new Ai(1, seed, Enum.Parse<Brain>(lvl));
                if (lvl == "Seer") c(s.SeerBlind() == null, "BOARD: Seer sees it"); s.Do(Act.ToBattle); s.CpuPlays(ai); s.Do(Act.Attack, foe, "Celtic Guardian"); s.CpuPlays(ai);
                if (foe == Wild) c(!used, $"{lvl} {seed}: {trap} into Wildheart"); else if (lvl != "Seer") c(used, $"{lvl} {seed}: {trap} still used on Axe Raider");
            }
        });
    }
}
