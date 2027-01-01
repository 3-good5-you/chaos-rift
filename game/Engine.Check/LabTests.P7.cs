using PoC.Engine;
using Sc = PoC.Check.Scenarios.Sc;

namespace PoC.Check;

/// 3.0 expansion, patch 7: every card of the groups "Destroy / remove monsters", "Destroy Spell/Trap" and "Field Spells" against its text.
static partial class LabTests
{
    static void Patch7(Action<string, Action<Action<bool, string>>> T)
    {
        const string Skull = "Summoned Skull", Moon = "Book of Moon", Kuri = "Kuriboh", Mst = "Mystical Space Typhoon", Wall = "Giant Soldier of Stone", Pot = "Pot of Greed", Neo = "Neo the Magic Swordsman", Off = "Offerings to the Doomed",
            Serv = "Skull Servant", Petit = "Petit Dragon", Axe = "Axe of Despair", Fire = "Fireyarou", Wingman = "Elemental HERO Flame Wingman", Avian = "Elemental HERO Avian", Burst = "Elemental HERO Burstinatrix", Poly = "Polymerization", Crow = "D.D. Crow", Fairy = "Dancing Fairy", Topaz = "Crystal Beast Topaz Tiger", Grav = "Gravity Bind", Pin = "Messenger of Peace", Dm = "Dark Magician";
        string[] none = Array.Empty<string>();
        bool Offer(Sc s, string card) { s.D.RefreshPrompt(); return Acts(s, card); }
        bool InGy(Sc s, int p, string n) => s.D.P(p).Grave.Any(x => x.Name == n);
        bool Out(Sc s, int p, string n) => s.D.P(p).Banished.Any(x => x.Name == n);
        void Ban(Sc s, int p, params string[] n) { foreach (var x in n) s.D.Banish(s.D.P(p).Deck.First(c => c.Name == x)); }
        void Turn(Sc s, int n = 1) { while (n-- > 0) { s.EndTurn(); Go(s); } }
        Card Up(Sc s, int p, string n) => SetTrap(s, p, n, up: true);
        // attack and use `card` in the window it opens
        bool Atk(Sc s, string a, string? t, string card, params string[] want) { ToBattle(s); s.D.RefreshPrompt(); if (t == null) s.Do(Act.Attack, a); else s.Do(Act.Attack, a, t); return With(s, card, want); }
        // activate `card` and chain the other player's `resp` once it is on the chain
        bool Chain(Sc s, string card, string[] want, string resp, params string[] rw)
        {
            s.D.RefreshPrompt(); s.Do(Act.Activate, card); var w = want.ToList();
            for (int g = 0; g < 50 && s.D.Pending is { Kind: not (Ask.Main or Ask.Battle) } p && !(p.Kind == Ask.Respond && s.D.Chain.Count > 0 && Offers(s, resp)); g++)
            { int i = p.Kind == Ask.Pick ? p.Options.FindIndex(o => o.Card != null && w.Contains(o.Card.Name)) : -1; if (i >= 0) { w.Remove(p.Options[i].Card!.Name); s.D.Submit(new Command(p.Player, new[] { i })); } else Go1(s); }
            return With(s, resp, rw);
        }

        T("P7 After the Struggle, Anti-Fusion Device", c =>
        {
            var s = T3(new[] { "After the Struggle", Neo, Serv }, new[] { Wall, Kuri }); var n = Put(s, 0, Neo); var v = Put(s, 0, Serv); var w = Put(s, 1, Wall); w.Defense = true; var k = Put(s, 1, Kuri); Hand(s, 0, "After the Struggle"); Use(s, "After the Struggle"); Hit(s, Neo, Wall); c(n.Loc == Loc.Monster && w.Loc == Loc.Monster, "not at once"); Main2(s); c(n.Loc == Loc.Grave && w.Loc == Loc.Grave && v.Loc == Loc.Monster && k.Loc == Loc.Monster, "both that battled, nothing else");
            var t = T3(new[] { "After the Struggle", Neo }, none); Put(t, 0, Neo); Direct(t, Neo); Main2(t); Hand(t, 0, "After the Struggle"); c(!Offer(t, "After the Struggle"), "Main Phase 1 only");
            var a = T3(new[] { "Anti-Fusion Device" }, new[] { Wingman, Neo }); SetTrap(a, 0, "Anti-Fusion Device"); Put(a, 1, Neo); c(!Offer(a, "Anti-Fusion Device"), "no Fusion Monster"); var f = Put(a, 1, Wingman); Use(a, "Anti-Fusion Device"); c(f.Loc == Loc.Grave, "destroyed");
        });
        T("P7 Archfiend's Roar, Celestial Transformation, Physical Double", c =>
        {
            const string Ro = "Archfiend's Roar", Ce = "Celestial Transformation", Ph = "Physical Double";
            var s = T3(new[] { Ro, "Archfiend Soldier", Skull }, none); Gy(s, 0, "Archfiend Soldier"); SetTrap(s, 0, Ro); Use(s, Ro, "Archfiend Soldier"); var m = s.Mon(0, "Archfiend Soldier"); c(m != null && Lp(s, 0) == 7500, $"500 LP: {Lp(s, 0)}"); Hand(s, 0, Skull); s.D.RefreshPrompt(); c(!s.D.Pending!.Options.Any(o => o.Act == Act.Summon && o.Card?.Name == Skull), "can't be Tributed"); Turn(s); c(m!.Loc == Loc.Grave, "End Phase");
            var e = T3(new[] { Ce, Fairy, Neo }, none); Hand(e, 0, Ce, Neo); c(!Offer(e, Ce), "no Fairy"); Hand(e, 0, Ce, Fairy); Use(e, Ce, Fairy); var fa = e.Mon(0, Fairy)!; c(e.D.Atk(fa) == fa.Data.Atk / 2, $"halved {e.D.Atk(fa)}"); Turn(e); c(fa.Loc == Loc.Grave, "End Phase");
            var p = T3(new[] { Ph }, new[] { Skull }); var o = Put(p, 1, Skull); SetTrap(p, 0, Ph); c(!Offer(p, Ph), "not in your turn"); Turn(p); p.D.RefreshPrompt(); bool used = false; Hand(p, 1, none); p.D.Boost(o, 300); p.Do(Act.ToBattle); used = With(p, Ph, Skull); c(used, "their turn"); var tk = p.D.P(0).MonstersOnField.FirstOrDefault(); c(tk != null && p.D.Atk(tk) == 2800 && p.D.Level(tk) == 6 && p.D.Race(tk) == "Fiend", "a copy, with the ATK it has now"); Turn(p); c(!p.D.P(0).MonstersOnField.Any(), "End Phase");
        });
        T("P7 Assault on GHQ, Destruction Ring", c =>
        {
            const string Gh = "Assault on GHQ", Ri = "Destruction Ring";
            var s = T3(new[] { Gh, Neo }, none); var n = Put(s, 0, Neo); SetTrap(s, 0, Gh); int d = s.D.P(1).Deck.Count; Use(s, Gh, Neo); c(n.Loc == Loc.Grave && s.D.P(1).Deck.Count == d - 2 && s.D.P(1).Grave.Count == 2, "destroyed, 2 cards sent");
            var t = T3(new[] { Gh, Neo }, new[] { "Compulsory Evacuation Device" }); Put(t, 0, Neo); SetTrap(t, 0, Gh); SetTrap(t, 1, "Compulsory Evacuation Device"); d = t.D.P(1).Deck.Count; c(Chain(t, Gh, new[] { Neo }, "Compulsory Evacuation Device", Neo), "chained"); c(t.D.P(1).Deck.Count == d, "the monster is gone: nothing sent");
            var r = T3(new[] { Ri, Neo, Kuri }, none); var rn = Put(r, 0, Neo); Put(r, 0, Kuri, set: true); SetTrap(r, 0, Ri); Use(r, Ri, Neo); c(rn.Loc == Loc.Grave && Lp(r, 0) == 7000 && Lp(r, 1) == 7000, "1000 to both");
            var z = T3(new[] { Ri, Neo }, none); Put(z, 0, Neo); SetTrap(z, 0, Ri); z.D.P(0).Lp = z.D.P(1).Lp = 900; Use(z, Ri, Neo); c(z.D.Over && z.D.Winner is not (0 or 1), $"both at 0: a draw ({z.D.Winner})");
        });
        T("P7 Begone, Knave!, Spirit's Invitation", c =>
        {
            const string Be = "Begone, Knave!", In = "Spirit's Invitation", Yata = "Yata-Garasu";
            var s = T3(new[] { Be, Neo }, new[] { Kuri }); Up(s, 0, Be); var n = Put(s, 0, Neo); Direct(s, Neo); c(Lp(s, 1) == 6300 && n.Loc == Loc.Hand, "damage, then back to the hand");
            var t = T3(new[] { Be, Neo }, new[] { Wall }); Up(t, 0, Be); var tn = Put(t, 0, Neo); var w = Put(t, 1, Wall); w.Defense = true; Hit(t, Neo, Wall); c(Lp(t, 0) == 7700 && w.Loc == Loc.Hand && tn.Loc == Loc.Monster, "a monster in Defense Position that inflicts the damage");
            var i = T3(new[] { In, Yata }, new[] { Skull }); Up(i, 0, In); Hand(i, 0, Yata); i.D.RefreshPrompt(); i.Do(Act.Summon, Yata); Go(i); var o = Put(i, 1, Skull); Turn(i); c(o.Loc == Loc.Hand, "Spirit back in the hand: theirs too"); Turn(i); c(Lp(i, 0) == 7500 && i.D.P(0).Spells.Any(x => x?.Name == In), $"500 LP in your Standby Phase: {Lp(i, 0)}"); i.D.P(0).Lp = 400; Turn(i, 2); c(InGy(i, 0, In), "can't pay: destroyed");
        });
        T("P7 traps that bring a monster back: Birthright, Miraculous Descent, Release from Stone, Escape from the Dark Dimension", c =>
        {
            foreach (var (n, m, ban) in new[] { ("Birthright", Neo, false), ("Miraculous Descent", Fairy, true), ("Release from Stone", Wall, true), ("Escape from the Dark Dimension", Skull, true) })
            {
                Sc Mk(params string[] theirs) { var s = T3(new[] { n, m, m, Mst, Off }, theirs); if (ban) Ban(s, 0, m, m); else { Gy(s, 0, m); Gy(s, 0, m); } SetTrap(s, 0, n); return s; }
                var a = Mk(); Use(a, n, m); var x = a.Mon(0, m); c(x != null && (n != "Birthright" || !x.Defense), n + ": Summoned"); Hand(a, 0, Mst); Use(a, Mst, n); c(x!.Loc == (n.StartsWith("Escape") ? Loc.Banished : Loc.Grave), $"{n} destroyed: the monster too ({x.Loc})");
                var b = Mk(); Use(b, n, m); Hand(b, 0, Off); Use(b, Off, m); c(InGy(b, 0, n), n + ": the monster destroyed, the Trap too");
                var d = Mk(); Use(d, n, m); d.D.ToHand(d.Mon(0, m)!, null); Go(d); c(InGy(d, 0, n) == (n == "Birthright"), n + ": the monster back in the hand");
                if (!ban) { var e = Mk(Crow); Hand(e, 1, Crow); c(Chain(e, n, new[] { m }, Crow, m), "Crow chained"); c(e.Mon(0, m) == null && InGy(e, 0, n), n + ": the target is gone, no other one instead"); }
            }
        });
        T("P7 Portable Battery Pack, Hysteric Party, Ninjitsu Art of Transformation", c =>
        {
            const string Pk = "Portable Battery Pack", Hy = "Hysteric Party", Tr = "Ninjitsu Art of Transformation", Aa = "Batteryman AA", Ha = "Harpie Lady";
            var s = T3(new[] { Pk, Aa, Aa, Aa, Off, Off }, none); Gy(s, 0, Aa); SetTrap(s, 0, Pk); c(!Offer(s, Pk), "1 Batteryman"); Gy(s, 0, Aa); Use(s, Pk, Aa, Aa); var b = s.D.P(0).MonstersOnField.ToList(); c(b.Count == 2 && b.All(x => !x.Defense), "2 in Attack Position"); Hand(s, 0, Off, Off); Use(s, Off, Aa); c(!InGy(s, 0, Pk), "one left: stays"); Use(s, Off, Aa); c(InGy(s, 0, Pk), "both gone: destroyed");
            var h = T3(new[] { Hy, Ha, Ha, Ha, Kuri, Mst, Neo, Neo, Neo }, none); for (int i = 0; i < 3; i++) Gy(h, 0, Ha); SetTrap(h, 0, Hy); Hand(h, 0, none); c(!Offer(h, Hy), "no card to discard"); Hand(h, 0, Kuri); for (int i = 0; i < 3; i++) Put(h, 0, Neo); Use(h, Hy, Kuri); c(h.D.P(0).MonstersOnField.Count(x => x.Name == Ha) == 2, "as many as fit"); Hand(h, 0, Mst); Use(h, Mst, Hy); c(!h.D.P(0).MonstersOnField.Any(x => x.Name == Ha), "leaves: destroyed");
            var t = T3(new[] { Tr, "Armed Ninja", "Gazelle the King of Mythical Beasts", "Harpie's Brother", Skull, Mst }, none); Put(t, 0, "Armed Ninja"); SetTrap(t, 0, Tr); Use(t, Tr, "Armed Ninja", "Gazelle the King of Mythical Beasts"); var g = t.Mon(0, "Gazelle the King of Mythical Beasts"); c(g != null && InGy(t, 0, "Armed Ninja"), "Level 1 + 3 = 4"); Hand(t, 0, Mst); Use(t, Mst, Tr); c(g!.Loc == Loc.Grave, "leaves: destroyed");
        });
        T("P7 Blast with Chain", c =>
        {
            const string Bl = "Blast with Chain";
            var s = T3(new[] { Bl, Neo, Mst }, new[] { Skull }); var n = Put(s, 0, Neo); var o = Put(s, 1, Skull); SetTrap(s, 0, Bl); Use(s, Bl, Neo); c(s.D.Atk(n) == 2200, "+500"); Hand(s, 0, Mst); Use(s, Mst, Bl, Skull); c(o.Loc == Loc.Grave, "destroyed while equipped: 1 card");
            var t = T3(new[] { Bl, Neo, Mst }, new[] { Skull }); Put(t, 0, Neo); var to = Put(t, 1, Skull); SetTrap(t, 0, Bl); Hand(t, 0, Mst); Use(t, Mst, Bl, Skull); c(to.Loc == Loc.Monster, "destroyed while Set: nothing");
            var u = T3(new[] { Bl, Neo, Off }, new[] { Skull }); Put(u, 0, Neo); var uo = Put(u, 1, Skull); SetTrap(u, 0, Bl); Use(u, Bl, Neo); Hand(u, 0, Off); Use(u, Off, Neo, Skull); c(uo.Loc == Loc.Monster && InGy(u, 0, Bl), "its monster destroyed: the Trap just goes");
        });
        T("P7 Blasting Fuse, Flash of the Forbidden Spell, Needle Ceiling, Bottomless Shifting Sand", c =>
        {
            const string Fu = "Blasting Fuse", Fl = "Flash of the Forbidden Spell", Ne = "Needle Ceiling", Sa = "Bottomless Shifting Sand";
            var s = T3(new[] { Fu, Neo, Neo, Neo, Neo, Neo }, new[] { Skull, Skull, Skull, Skull, Skull, Mst, Pot }); var fu = SetTrap(s, 0, Fu); for (int i = 0; i < 5; i++) { Put(s, 0, Neo); Put(s, 1, Skull); } c(!Offer(s, Fu), "a zone of the column is empty"); int z = fu.Zone; var o = SetTrap(s, 1, Mst); int oz = o.Zone; s.D.P(1).Spells[oz] = null; s.D.P(1).Spells[4 - z] = o; o.Zone = 4 - z; c(Offer(s, Fu), "all four full"); Use(s, Fu); c(o.Loc == Loc.Grave && s.D.P(0).MonstersOnField.Count() == 4 && s.D.P(1).MonstersOnField.Count() == 4 && s.D.P(0).Monsters[z] == null && s.D.P(1).Monsters[4 - z] == null, "the whole column");
            var f = T3(new[] { Fl }, new[] { Neo, Neo, Neo, Neo, Neo }); Hand(f, 0, Fl); for (int i = 0; i < 4; i++) Put(f, 1, Neo); c(!Offer(f, Fl), "4 monsters"); Put(f, 1, Neo, set: true); Use(f, Fl); c(!f.D.P(1).MonstersOnField.Any(), "5: all destroyed");
            var n = T3(new[] { Ne, Neo, Wall }, new[] { Skull, Kuri }); SetTrap(n, 0, Ne); Put(n, 0, Neo); var w = Put(n, 0, Wall, set: true); Put(n, 1, Skull); c(!Offer(n, Ne), "3 monsters"); Put(n, 1, Kuri); Use(n, Ne); c(w.Loc == Loc.Monster && n.D.AllMonsters.Count() == 1, "all face-up ones");
            var b = T3(new[] { Sa, Neo }, new[] { Skull }); Up(b, 0, Sa); var bn = Put(b, 0, Neo); var bs = Put(b, 1, Skull); Turn(b); c(bs.Loc == Loc.Monster, "not at the end of your turn"); Turn(b); c(bs.Loc == Loc.Grave && bn.Loc == Loc.Monster, "the highest ATK"); c(InGy(b, 0, Sa), "4 or less cards in the hand: destroyed");
        });
        T("P7 Really Eternal Rest, Disarmament, Smashing Ground, Weed Out", c =>
        {
            var s = T3(new[] { "Really Eternal Rest", "Disarmament", Neo, Axe }, new[] { Skull }); var n = Put(s, 0, Neo); var o = Put(s, 1, Skull); SetTrap(s, 0, "Really Eternal Rest"); c(!Offer(s, "Really Eternal Rest"), "no Equips"); Hand(s, 0, Axe); Use(s, Axe, Skull); Use(s, "Really Eternal Rest", "No"); c(o.Loc == Loc.Grave && n.Loc == Loc.Monster, "the equipped one");
            var d = T3(new[] { "Disarmament", Neo, Axe }, none); var dn = Put(d, 0, Neo); SetTrap(d, 0, "Disarmament"); c(!Offer(d, "Disarmament"), "none"); Hand(d, 0, Axe); Use(d, Axe, Neo); Use(d, "Disarmament", "No"); c(InGy(d, 0, Axe) && dn.Loc == Loc.Monster, "Equip destroyed");
            var g = T3(new[] { "Smashing Ground" }, new[] { Skull, Wall, Kuri }); Hand(g, 0, "Smashing Ground"); var gw = Put(g, 1, Wall); c(Offer(g, "Smashing Ground"), "face-up"); Put(g, 1, Skull); Put(g, 1, Kuri, set: true); Use(g, "Smashing Ground"); c(gw.Loc == Loc.Grave && g.D.P(1).MonstersOnField.Count() == 2, "highest DEF");
            var w = T3(new[] { "Weed Out", Serv, "Mokey Mokey", "Spear Dragon", "Goblin Attack Force" }, new[] { "Hyozanryu" }); SetTrap(w, 0, "Weed Out"); c(!Offer(w, "Weed Out"), "no Level 3");
        });
        T("P7 Branch!, Centrifugal Field", c =>
        {
            foreach (var (n, fused) in new[] { ("Branch!", true), ("Branch!", false), ("Centrifugal Field", true) })
            {
                var s = T3(new[] { n, Avian, Burst, Poly, Off, Wingman }, none); Up(s, 0, n); Card w;
                if (fused) { Hand(s, 0, Poly, Avian, Burst); Use(s, Poly, Wingman, Avian, Burst); w = s.Mon(0, Wingman)!; c(w != null, "Fusion Summoned"); } else { Gy(s, 0, Avian); w = Put(s, 0, Wingman); }
                Hand(s, 0, Off); Use(s, Off, Wingman, Burst); c((s.Mon(0, Burst) ?? s.Mon(0, Avian)) != null == fused, $"{n}: a material that was used comes back ({fused})");
            }
            var b = T3(new[] { "Branch!", "Centrifugal Field", Avian, Burst, Poly, Wingman }, new[] { "Dark Magician" }); Up(b, 0, "Centrifugal Field"); Hand(b, 0, Poly, Avian, Burst); Use(b, Poly, Wingman, Avian, Burst); Put(b, 1, Dm); Hit(b, Wingman, Dm); c(b.Mon(0, Burst) == null && b.Mon(0, Avian) == null, "Centrifugal Field: not by battle");
            var e = T3(new[] { "Branch!", Avian, Burst, Poly, Wingman }, new[] { Dm }); Up(e, 0, "Branch!"); Hand(e, 0, Poly, Avian, Burst); Use(e, Poly, Wingman, Avian, Burst); Put(e, 1, Dm); Hit(e, Wingman, Dm, Burst); c((e.Mon(0, Burst) ?? e.Mon(0, Avian)) != null, "Branch!: by battle too");
        });
        T("P7 Branch! with other materials, Physical Double under a lock, Hunting Ground and a protected card", c =>
        {
            const string Tank = "Dyna Tank", Rex = "Uraby", Ph = "Physical Double", Hu = "Harpies' Hunting Ground", Ha = "Harpie Lady";
            string mach = "Jinzo #7";
            var s = T3(new[] { "Branch!", mach, Rex, Poly, Off, Tank }, none); Up(s, 0, "Branch!"); Hand(s, 0, Poly, mach, Rex); Use(s, Poly, Tank, mach, Rex); c(s.Mon(0, Tank) != null, "Fusion Summoned"); Hand(s, 0, Off); Use(s, Off, Tank, Rex); c(s.Mon(0, Rex) != null, "a material the text only describes comes back");
            var p = NoSpecial(T3(new[] { Ph }, new[] { Skull })); Put(p, 1, Skull); SetTrap(p, 0, Ph); Turn(p); p.D.RefreshPrompt(); p.Do(Act.ToBattle); c(!With(p, Ph, Skull), "not offered when you can't Special Summon");
            var h = T3(new[] { Hu, Ha }, new[] { Mst, Grav }); Up(h, 0, Hu); var a = SetTrap(h, 1, Mst); var b = SetTrap(h, 1, Grav); h.D.Linger(int.MaxValue, (q, k, w) => q == Q.Target && k == a); Hand(h, 0, Ha); h.D.RefreshPrompt(); h.Do(Act.Summon, Ha); Go(h, Mst, Grav); c(a.Loc == Loc.Spell && b.Loc == Loc.Grave, "a card that can't be targeted is no choice");
        });
        T("P7 Cloak and Dagger", c =>
        {
            const string Cl = "Cloak and Dagger";
            foreach (string named in new[] { Skull, Neo }) { var s = T3(new[] { Cl }, new[] { Neo }); SetTrap(s, 0, Cl); Use(s, Cl, named); }
            var t = T3(new[] { Cl }, new[] { Neo, Skull }); var cl = Up(t, 0, Cl); var names = t.D.Db.ByIdx.Values.Where(x => x.IsMonster && x.Name.Length > 0).Select(x => x.Name).Distinct().OrderBy(x => x).ToArray(); t.D.Flags[$"cloak{cl.Uid}"] = Array.IndexOf(names, Neo) + 1; Turn(t); Hand(t, 1, Neo); t.D.RefreshPrompt(); t.Do(Act.Summon, Neo); Go(t); c(Out(t, 1, Neo) && Out(t, 0, Cl), "the named monster and the Trap are banished");
        });
        T("P7 Continuous Destruction Punch, Kaminote Blow, Lone Wolf", c =>
        {
            const string Pu = "Continuous Destruction Punch", Ka = "Kaminote Blow", Lo = "Lone Wolf", Monk = "Monk Fighter", Mm = "Master Monk";
            var s = T3(new[] { Pu, Wall, Neo }, new[] { Neo, Skull }); Up(s, 0, Pu); var w = Put(s, 0, Wall); w.Defense = true; Turn(s); var n = Put(s, 1, Neo); Hit(s, Neo, Wall); c(n.Loc == Loc.Grave && Lp(s, 1) == 7700, $"2000 DEF against 1700: destroyed, damage counts ({Lp(s, 1)})"); var k = Put(s, 1, Skull); Hit(s, Skull, Wall); c(k.Loc == Loc.Monster && w.Loc == Loc.Grave, "not when the attacker is stronger");
            var a = T3(new[] { Ka, Monk, Neo }, new[] { Skull }); Hand(a, 0, Ka); Put(a, 0, Neo); c(!Offer(a, Ka), "no Monk"); Put(a, 0, Monk); Use(a, Ka); var o = Put(a, 1, Skull); Hit(a, Monk, Skull); c(o.Loc == Loc.Grave, "destroyed at the end of the Damage Step");
            var l = T3(new[] { Lo, Monk, Neo }, new[] { Skull, "Man-Eater Bug" }); var m = Put(l, 0, Monk); var extra = Put(l, 0, Neo); SetTrap(l, 0, Lo); c(!Offer(l, Lo), "not the only monster"); l.D.P(0).Monsters[extra.Zone] = null; extra.Loc = Loc.Grave; l.D.P(0).Grave.Add(extra); Use(l, Lo); Turn(l); Put(l, 1, Skull); Hit(l, Skull, Monk); c(m.Loc == Loc.Monster, "not destroyed by battle"); var bug = Put(l, 1, "Man-Eater Bug", set: true); Main2(l); l.D.RefreshPrompt(); l.Do(Act.FlipSummon, "Man-Eater Bug"); Go(l, Monk); c(m.Loc == Loc.Monster, "unaffected by their monster effects");
            var x = T3(new[] { Lo, Monk, Neo, "Call Of The Haunted", Mst }, none); Put(x, 0, Monk); Gy(x, 0, Neo); SetTrap(x, 0, Lo); SetTrap(x, 0, "Call Of The Haunted"); c(Chain(x, Lo, none, "Call Of The Haunted", Neo), "Call chained"); c(x.D.P(0).MonstersOnField.Count() == 2 && x.D.P(0).Spells.Any(z => z?.Name == Lo), "2 monsters when it resolves: still works");
        });
        T("P7 Crystal Raigeki, Raigeki Break, Dark Core, Karma Cut, Lightning Vortex, Twister", c =>
        {
            const string Cr = "Crystal Raigeki", Ra = "Raigeki Break", Da = "Dark Core", Ka = "Karma Cut", Li = "Lightning Vortex", Tw = "Twister";
            var s = T3(new[] { Cr, Topaz, Off }, new[] { Skull }); SetTrap(s, 0, Cr); var o = Put(s, 1, Skull); c(!Offer(s, Cr), "no Crystal Beast in the zone"); Put(s, 0, Topaz); Hand(s, 0, Off); Use(s, Off, Topaz); Use(s, Cr, Topaz, Skull); c(o.Loc == Loc.Grave && InGy(s, 0, Topaz), "sent, destroyed");
            var r = T3(new[] { Ra, Kuri }, new[] { Skull }); SetTrap(r, 0, Ra); var ro = Put(r, 1, Skull); Hand(r, 0, none); c(!Offer(r, Ra), "no hand"); Hand(r, 0, Kuri); Use(r, Ra, Kuri, Skull); c(ro.Loc == Loc.Grave && InGy(r, 0, Kuri), "1 card");
            var d = T3(new[] { Da, Kuri }, new[] { Skull }); var dd = Put(d, 1, Skull, set: true); Hand(d, 0, Da, Kuri); c(!Offer(d, Da), "face-down"); dd.FaceUp = true; Use(d, Da, Kuri, Skull); c(dd.Loc == Loc.Banished, "banished");
            var k = T3(new[] { Ka, Kuri }, new[] { Neo, Neo, Neo, Moon }); SetTrap(k, 0, Ka); Hand(k, 0, Kuri); Put(k, 1, Neo); Gy(k, 1, Neo); Gy(k, 1, Neo); Use(k, Ka, Kuri, Neo); c(k.D.P(1).Banished.Count(z => z.Name == Neo) == 3, "and its copies in the GY");
            var k2 = T3(new[] { Ka, Kuri }, new[] { Neo, Neo, Moon }); SetTrap(k2, 0, Ka); Hand(k2, 0, Kuri); Put(k2, 1, Neo); Gy(k2, 1, Neo); SetTrap(k2, 1, Moon); c(Chain(k2, Ka, new[] { Kuri, Neo }, Moon, Neo), "Moon chained"); c(k2.D.P(1).Banished.Count == 0, "face-down: nothing");
            var l = T3(new[] { Li, Kuri }, new[] { Skull, Neo, Wall }); Put(l, 1, Skull); Put(l, 1, Neo); var lw = Put(l, 1, Wall, set: true); Hand(l, 0, Li); c(!Offer(l, Li), "no card to discard"); Hand(l, 0, Li, Kuri); Use(l, Li, Kuri); c(l.D.P(1).MonstersOnField.Single() == lw, "all face-up ones");
            var t = T3(new[] { Tw }, new[] { Grav, Mst }); Hand(t, 0, Tw); SetTrap(t, 1, Mst); c(!Offer(t, Tw), "only a Set card"); Up(t, 1, Grav); Use(t, Tw, Grav); c(InGy(t, 1, Grav) && Lp(t, 0) == 7500, "500 LP");
        });
        T("P7 D.D. Trap Hole, Dark Coffin, Security Orb", c =>
        {
            const string Dd = "D.D. Trap Hole", Co = "Dark Coffin", Or = "Security Orb";
            var s = T3(new[] { Dd, Neo }, new[] { Wall }); SetTrap(s, 0, Dd); var n = Put(s, 0, Neo); Turn(s); Hand(s, 1, Wall); s.D.RefreshPrompt(); s.Do(Act.Set, Wall); c(With(s, Dd, Neo), "offered"); c(Out(s, 1, Wall) && Out(s, 0, Neo), "both banished");
            var t = T3(new[] { Dd }, new[] { Wall }); SetTrap(t, 0, Dd); Turn(t); Hand(t, 1, Wall); t.D.RefreshPrompt(); t.Do(Act.Set, Wall); c(!With(t, Dd), "needs a monster of yours");
            foreach (bool hand in new[] { true, false }) { var d = T3(new[] { Co, Mst }, new[] { Skull, Pot }); SetTrap(d, 0, Co); var o = Put(d, 1, Skull); if (hand) { d.D.Destroy(o); Hand(d, 1, Pot); } else Hand(d, 1, none); Hand(d, 0, Mst); Use(d, Mst, Co); c(hand ? InGy(d, 1, Pot) : o.Loc == Loc.Grave, hand ? "discard" : "monster destroyed"); }
            var u = T3(new[] { Or }, new[] { Skull }); SetTrap(u, 0, Or); Turn(u); var a = Put(u, 1, Skull); c(Atk(u, Skull, null, Or), "on the attack"); c(a.Defense && Lp(u, 0) == 8000, "Defense Position, the attack stops");
            var v = T3(new[] { Or, Mst }, new[] { Mst, Skull }); SetTrap(v, 0, Or); Turn(v); var vs = Put(v, 1, Skull); Hand(v, 1, Mst); Use(v, Mst, Or, Skull); c(vs.Loc == Loc.Grave, "destroyed by their Spell: 1 monster"); var v2 = T3(new[] { Or, Mst }, new[] { Skull }); SetTrap(v2, 0, Or); var v2s = Put(v2, 1, Skull); Hand(v2, 0, Mst); Use(v2, Mst, Or, Skull); c(v2s.Loc == Loc.Monster, "not by your own");
        });
        T("P7 Deck Devastation Virus, Eradicator Epidemic Virus", c =>
        {
            const string De = "Deck Devastation Virus", Er = "Eradicator Epidemic Virus";
            var s = T3(new[] { De, Skull, Neo }, new[] { Neo, Kuri, Kuri, Kuri, Pot, Wall, Skull }); SetTrap(s, 0, De); Put(s, 0, Neo); c(!Offer(s, De), "no DARK with 2000"); Put(s, 0, Skull); var o = Put(s, 1, Wall); var big = Put(s, 1, Neo); Hand(s, 1, Kuri, Pot, Skull); Use(s, De, Skull); c(o.Loc == Loc.Grave && big.Loc == Loc.Monster && InGy(s, 1, Kuri) && s.D.P(1).Hand.Count == 2, "1500 or less, field and hand");
            for (int i = 0; i < 4; i++) { var k = s.D.P(1).Deck.Concat(s.D.P(1).Grave).First(x => x.Name == Kuri); s.D.P(1).Deck.Remove(k); s.D.P(1).Grave.Remove(k); k.Loc = Loc.Deck; s.D.P(1).Deck.Insert(0, k); Turn(s); c((k.Loc == Loc.Grave) == (i < 3), $"their draw {i + 1}: {k.Loc}"); Turn(s); }
            foreach (var kind in new[] { "Spell", "Trap" }) { var e = T3(new[] { Er, Skull, Neo }, new[] { Pot, Grav, Mst, Kuri }); SetTrap(e, 0, Er); Put(e, 0, Skull); SetTrap(e, 1, Mst); SetTrap(e, 1, Grav); Hand(e, 1, Pot, Kuri); e.D.RefreshPrompt(); e.Do(Act.Activate, Er); for (int g = 0; g < 40 && e.D.Pending is { Kind: not (Ask.Main or Ask.Battle) } p; g++) { int i = p.Options.FindIndex(z => z.Text == kind); if (i >= 0) e.D.Submit(new Command(p.Player, new[] { i })); else Go1(e); } c(InGy(e, 1, Mst) == (kind == "Spell") && InGy(e, 1, Pot) == (kind == "Spell") && InGy(e, 1, Grav) == (kind == "Trap") && !InGy(e, 1, Kuri), kind); }
        });
        T("P7 Deck Lockdown, Swords of Concealing Light, Dust Barrier: two Standby Phases", c =>
        {
            const string Lo = "Deck Lockdown", Sw = "Swords of Concealing Light", Du = "Dust Barrier";
            foreach (var n in new[] { Lo, Sw, Du }) { var s = T3(new[] { n }, none); Hand(s, 0, n); Use(s, n); Turn(s, 2); c(!InGy(s, 0, n), n + ": first"); Turn(s, 2); c(InGy(s, 0, n), n + ": second, destroyed"); }
            var l = T3(new[] { Lo, "Reinforcement of the Army", "Celtic Guardian" }, none); Hand(l, 0, Lo, "Reinforcement of the Army"); c(Offer(l, "Reinforcement of the Army"), "before"); Use(l, Lo); Use(l, "Reinforcement of the Army"); c(l.D.P(0).Hand.Count == 0 && l.D.P(0).Deck.Any(x => x.Name == "Celtic Guardian"), "nothing is added");
            var w = T3(new[] { Sw }, new[] { Skull, Neo }); var a = Put(w, 1, Skull); var b = Put(w, 1, Neo); b.Defense = true; Hand(w, 0, Sw); Use(w, Sw); c(!a.FaceUp && a.Defense && !b.FaceUp, "all face-down"); Turn(w); w.D.RefreshPrompt(); c(!w.D.Pending!.Options.Any(o => o.Act is Act.FlipSummon or Act.ChangePos), "can't change");
        });
        T("P7 Dust Barrier", c =>
        {
            const string Du = "Dust Barrier";
            var s = T3(new[] { Du, Neo, Skull, Kuri, "Dark Hole" }, new[] { "Dark Hole", "Smashing Ground", Off, Moon, Axe, "Swords of Concealing Light" }); Up(s, 0, Du); var n = Put(s, 0, Neo); var sk = Put(s, 0, Skull); var k = Put(s, 0, Kuri); Turn(s); Hand(s, 1, Off, Moon, "Swords of Concealing Light", "Dark Hole");
            s.D.RefreshPrompt(); s.Do(Act.Activate, Off); if (s.Has(Ask.Pick)) c(s.D.Pending!.Options.All(o => o.Card == k), "only the Effect Monster can be chosen"); Go(s); Use(s, "Swords of Concealing Light"); c(n.FaceUp && sk.FaceUp, "not turned face-down"); Use(s, "Dark Hole"); c(n.Loc == Loc.Monster && sk.Loc == Loc.Monster, "their Dark Hole");
            var t = T3(new[] { Du, Neo, "Dark Hole", Moon }, none); Up(t, 0, Du); var tn = Put(t, 0, Neo); Hand(t, 0, Moon, "Dark Hole"); c(Offer(t, Moon), "your own Spells still work"); Use(t, "Dark Hole"); c(tn.Loc == Loc.Grave, "your own Dark Hole");
        });
        T("P7 Different Dimension Gate", c =>
        {
            const string Ga = "Different Dimension Gate";
            var s = T3(new[] { Ga, Neo, Mst }, new[] { Wall }); var n = Put(s, 0, Neo); Hand(s, 0, Ga); c(!Offer(s, Ga), "needs one on each side"); var w = Put(s, 1, Wall, set: true); Use(s, Ga, Neo, Wall); c(n.Loc == Loc.Banished && w.Loc == Loc.Banished, "banished"); Hand(s, 0, Mst); Use(s, Mst, Ga); c(n is { Loc: Loc.Monster, Controller: 0, Defense: false, FaceUp: true } && w is { Loc: Loc.Monster, Controller: 1, Defense: true, FaceUp: false }, "back in the same positions");
        });
        T("P7 Eliminating the League, Offering to the Snake Deity, Gemini Trap Hole", c =>
        {
            const string El = "Eliminating the League", Sn = "Offering to the Snake Deity", Ge = "Gemini Trap Hole", Rep = "Cobra Jar";
            var s = T3(new[] { El, Pot, Kuri }, new[] { Neo, Neo, Kuri }); SetTrap(s, 0, El); var n = Put(s, 1, Neo); Hand(s, 0, Kuri); c(!Offer(s, El), "no Spell to discard"); Hand(s, 0, Pot); Hand(s, 1, Neo, Kuri); Use(s, El, Pot, Neo); c(n.Loc == Loc.Grave && s.D.P(1).Hand.Single().Name == Kuri, "and its copy in the hand");
            var o = T3(new[] { Sn, Rep }, new[] { Skull, Mst }); SetTrap(o, 0, Sn); var r = Put(o, 0, Rep); Put(o, 1, Skull); c(!Offer(o, Sn), "they have 1 card"); SetTrap(o, 1, Mst); Use(o, Sn, Rep, Skull, Mst); c(r.Loc == Loc.Grave && InGy(o, 1, Skull) && InGy(o, 1, Mst), "all three");
            var g = T3(new[] { Ge, "Goggle Golem" }, new[] { Skull, Neo }); SetTrap(g, 0, Ge); var gg = Put(g, 0, "Goggle Golem"); Put(g, 1, Neo); g.D.RefreshPrompt(); g.Do(Act.Summon, "Goggle Golem"); Go(g); Turn(g); Put(g, 1, Skull); c(Atk(g, Skull, "Goggle Golem", Ge), "a Gemini that is an Effect Monster"); c(!g.D.P(1).MonstersOnField.Any(), "all destroyed");
            var h = T3(new[] { Ge, "Goggle Golem" }, new[] { Skull }); SetTrap(h, 0, Ge); Put(h, 0, "Goggle Golem"); Turn(h); Put(h, 1, Skull); c(!Atk(h, Skull, "Goggle Golem", Ge), "not while it is a Normal Monster");
        });
        T("P7 Froggy Forcefield, Radiant Mirror Force", c =>
        {
            const string Fr = "Froggy Forcefield", Ra = "Radiant Mirror Force";
            var s = T3(new[] { Fr, "Des Frog", "Frog The Jam", Neo }, new[] { Skull, Neo, Wall }); SetTrap(s, 0, Fr); Put(s, 0, "Des Frog"); Turn(s); Put(s, 1, Skull); Put(s, 1, Neo); var w = Put(s, 1, Wall); w.Defense = true; c(Atk(s, Skull, "Des Frog", Fr), "a Frog attacked"); c(s.D.P(1).MonstersOnField.Single() == w, "Attack Position ones");
            var t = T3(new[] { Fr, "Frog The Jam" }, new[] { Skull }); SetTrap(t, 0, Fr); Put(t, 0, "Frog The Jam"); Turn(t); Put(t, 1, Skull); c(!Atk(t, Skull, "Frog The Jam", Fr), "not Frog The Jam");
            var r = T3(new[] { Ra }, new[] { Skull, Neo, Kuri, Wall }); SetTrap(r, 0, Ra); Turn(r); Put(r, 1, Skull); Put(r, 1, Neo); var rw = Put(r, 1, Wall); rw.Defense = true; c(!Atk(r, Skull, null, Ra), "2 in Attack Position"); Put(r, 1, Kuri); c(Atk(r, Neo, null, Ra), "3"); c(r.D.P(1).MonstersOnField.Single() == rw, "destroyed");
        });
        T("P7 Harpies' Hunting Ground", c =>
        {
            const string Hu = "Harpies' Hunting Ground", Ha = "Harpie Lady";
            var s = T3(new[] { Hu, Ha, Neo }, new[] { Mst, Ha }); Up(s, 0, Hu); var o = SetTrap(s, 1, Mst); Hand(s, 0, Ha); s.D.RefreshPrompt(); s.Do(Act.Summon, Ha); Go(s, Mst); c(o.Loc == Loc.Grave, "Harpie Lady: 1 Spell/Trap"); c(s.D.Atk(s.Mon(0, Ha)!) == 1500, "+200");
            var t = T3(new[] { Hu }, new[] { Ha }); var hu = Up(t, 0, Hu); Turn(t); Hand(t, 1, Ha); t.D.RefreshPrompt(); t.Do(Act.Summon, Ha); int asked = -1; for (int g = 0; g < 20 && t.D.Pending is { Kind: not (Ask.Main or Ask.Battle) } p; g++) { if (p.Kind == Ask.Pick) asked = p.Player; Go1(t); } c(hu.Loc == Loc.Grave, $"their Summon, nothing else there: the Field Spell itself ({asked})");
        });
        T("P7 Impenetrable Formation, Miniaturize, Shattered Axe, Ninjitsu Art of Decoy", c =>
        {
            const string Im = "Impenetrable Formation", Mi = "Miniaturize", Sh = "Shattered Axe", De = "Ninjitsu Art of Decoy", Nin = "Armed Ninja";
            var s = T3(new[] { Im, Wall, Neo, Off }, none); var w = Put(s, 0, Wall); w.Defense = true; Hand(s, 0, Im, Off); Use(s, Im, Wall); c(s.D.Def(w) == 2000, "alone"); var n = Put(s, 0, Neo); c(s.D.Def(w) == 2000, "one in Attack Position"); n.Defense = true; s.D.Seq++; c(s.D.Def(w) == 2700, "all in Defense Position"); Use(s, Off, Wall); c(InGy(s, 0, Im), "gone: destroyed");
            var m = T3(new[] { Mi, Neo, Off }, new[] { Skull, "Battle Ox" }); var o = Put(m, 1, Skull); Put(m, 0, Neo); SetTrap(m, 0, Mi); Use(m, Mi, Skull); c(m.D.Atk(o) == 1500 && m.D.Level(o) == 5, "-1000, Level -1"); m.D.Destroy(o); Go(m); c(InGy(m, 0, Mi), "gone: destroyed");
            var a = T3(new[] { Sh }, new[] { Skull }); var ao = Put(a, 1, Skull); SetTrap(a, 0, Sh); Use(a, Sh, Skull); c(a.D.Atk(ao) == 2500, "not at once"); Turn(a); c(a.D.Atk(ao) == 2500, "not in theirs"); Turn(a); c(a.D.Atk(ao) == 2000, "your Standby Phase"); Turn(a, 2); c(a.D.Atk(ao) == 1500, "again"); a.D.Destroy(ao); Go(a); c(InGy(a, 0, Sh), "destroyed with it");
            var d = T3(new[] { De, Nin, Neo }, new[] { Skull }); var ni = Put(d, 0, Nin); SetTrap(d, 0, De); Use(d, De, Nin); Turn(d); Put(d, 1, Skull); Hit(d, Skull, Nin); c(ni.Loc == Loc.Monster && Lp(d, 0) < 8000, "not destroyed by battle");
        });
        T("P7 Light of Redemption, Primal Seed, Option Hunter", c =>
        {
            const string Li = "Light of Redemption", Pr = "Primal Seed", Op = "Option Hunter", Bls = "Black Luster Soldier - Envoy of the Beginning";
            var s = T3(new[] { Li, Neo, Skull }, none); Ban(s, 0, Skull); Hand(s, 0, Li); c(!Offer(s, Li), "no LIGHT"); Ban(s, 0, Neo); Use(s, Li, Neo); c(s.D.P(0).Hand.Any(x => x.Name == Neo) && Lp(s, 0) == 7200, "800 LP");
            var p = T3(new[] { Pr, Bls, Pot, Mst }, none); Ban(p, 0, Pot, Mst); Hand(p, 0, Pr); c(!Offer(p, Pr), "no Envoy"); Put(p, 0, Bls); Use(p, Pr); c(p.D.P(0).Hand.Count == 2, "2 cards");
            var o = T3(new[] { Op, Neo }, new[] { Skull }); SetTrap(o, 0, Op); Put(o, 0, Neo); Turn(o); Put(o, 1, Skull); c(Atk(o, Skull, Neo, Op), "offered"); c(Lp(o, 0) == 8000 - 800 + 1700, $"{Lp(o, 0)}");
            var b = T3(new[] { Op, Neo, Skull }, none); SetTrap(b, 0, Op); var taken = b.D.P(0).Deck.First(x => x.Name == Neo); b.D.P(0).Deck.Remove(taken); b.D.Place(taken, 1, Loc.Monster); taken.FaceUp = true; Put(b, 0, Skull); c(!Atk(b, Skull, Neo, Op) && taken is { Loc: Loc.Grave, Owner: 0 }, "your card, but they controlled it");
        });
        T("P7 Order to Charge, Order to Smash, Pineapple Blast", c =>
        {
            const string Ch = "Order to Charge", Sm = "Order to Smash", Pi = "Pineapple Blast";
            var s = T3(new[] { Ch, Neo, Kuri }, new[] { Skull }); var o = Put(s, 1, Skull); Put(s, 0, Kuri); Hand(s, 0, Ch); c(!Offer(s, Ch), "no Normal Monster"); Put(s, 0, Neo); Use(s, Ch, Neo, Skull); c(o.Loc == Loc.Grave && InGy(s, 0, Neo), "Tribute, destroy");
            var t = T3(new[] { Sm, Serv, Neo }, new[] { Mst, Grav, Pot }); SetTrap(t, 0, Sm); Put(t, 0, Neo); SetTrap(t, 1, Mst); SetTrap(t, 1, Grav); c(!Offer(t, Sm), "Level 4"); Put(t, 0, Serv); t.D.RefreshPrompt(); t.Do(Act.Activate, Sm); for (int g = 0; g < 40 && t.D.Pending is { Kind: not (Ask.Main or Ask.Battle) } q; g++) { if (q.Kind == Ask.Pick && q.Max == 2) t.D.Submit(new Command(q.Player, new[] { 0, 1 })); else Go1(t); } c(InGy(t, 0, Serv) && InGy(t, 1, Mst) && InGy(t, 1, Grav), "up to 2");
            var p = T3(new[] { Pi, Neo }, new[] { Skull, Wall, Kuri }); SetTrap(p, 0, Pi); Put(p, 1, Skull); Put(p, 1, Wall); Put(p, 1, Kuri); Hand(p, 0, Neo); p.D.RefreshPrompt(); p.Do(Act.Summon, Neo); bool pu = false; for (int g = 0; g < 60 && p.D.Pending is { Kind: not (Ask.Main or Ask.Battle) } q; g++) { if (!pu && q.Kind == Ask.Respond && Offers(p, Pi)) { pu = true; p.Respond(Pi); } else if (q.Kind == Ask.Pick && q.Min == 2) { c(q.Player == 1, "they choose"); p.D.Submit(new Command(1, new[] { 0, 1 })); } else Go1(p); } c(pu, "offered"); c(p.D.P(1).MonstersOnField.Count() == 1, "same number as you");
        });
        T("P7 Pyramid of Light, Rise of the Snake Deity, The Law of the Normal, Triangle Power", c =>
        {
            const string Py = "Pyramid of Light", An = "Andro Sphinx", Ri = "Rise of the Snake Deity", Ve = "Vennominon the King of Poisonous Snakes", Va = "Vennominaga the Deity of Poisonous Snakes", La = "The Law of the Normal", Tr = "Triangle Power";
            var s = T3(new[] { Py, An, Mst, Neo }, none); SetTrap(s, 0, Py); Use(s, Py); var a = Put(s, 0, An); var n = Put(s, 0, Neo); Hand(s, 0, Mst); Use(s, Mst, Py); c(a.Loc == Loc.Banished && n.Loc == Loc.Monster, "destroyed and banished");
            var r = T3(new[] { Ri, Ve, Va, "Dark Hole" }, none); SetTrap(r, 0, Ri); Put(r, 0, Ve); Hand(r, 0, "Dark Hole"); r.D.RefreshPrompt(); r.Do(Act.Activate, "Dark Hole"); c(With(r, Ri, Va), "offered"); c(r.Mon(0, Va) != null, "Vennominaga");
            var q = T3(new[] { Ri, Ve, Va, "Dark Hole" }, none); SetTrap(q, 0, Ri); var qv = Put(q, 0, Ve, set: true); Hand(q, 0, "Dark Hole"); q.D.RefreshPrompt(); q.Do(Act.Activate, "Dark Hole"); c(!With(q, Ri, Va) && qv.Loc == Loc.Grave, "it was face-down");
            var l = T3(new[] { La, Serv, Serv, Serv, Serv, Serv, Pot, Grav }, new[] { Skull, Mst, Kuri }); for (int i = 0; i < 4; i++) Put(l, 0, Serv); SetTrap(l, 0, Grav); Put(l, 1, Skull); SetTrap(l, 1, Mst); Hand(l, 0, La, Pot); Hand(l, 1, Kuri); c(!Offer(l, La), "4"); Put(l, 0, Serv); Use(l, La); c(l.D.FieldCards.All(x => x.Name == Serv) && l.D.FieldCards.Count() == 5 && l.D.Players.All(x => x.Hand.Count == 0), "hands and field, except the five");
            var t = T3(new[] { Tr, Serv, "Mokey Mokey", Neo }, none); var v = Put(t, 0, "Mokey Mokey"); var tn = Put(t, 0, Neo); Hand(t, 0, Tr); Use(t, Tr); c(t.D.Atk(v) == v.Data.Atk + 2000 && t.D.Def(v) == v.Data.Def + 2000 && t.D.Atk(tn) == 1700, "Level 1 Normal Monsters"); Turn(t); c(v.Loc == Loc.Grave && tn.Loc == Loc.Monster, "destroyed in the End Phase");
        });
        T("P7 Dark Magic Attack, Malice Dispersion, Spell Purification, Orbital Bombardment", c =>
        {
            const string Da = "Dark Magic Attack", Ma = "Malice Dispersion", Pu = "Spell Purification", Or = "Orbital Bombardment", Al = "Alien Grey";
            var s = T3(new[] { Da, Dm, Grav }, new[] { Mst, "Umi" }); Hand(s, 0, Da); SetTrap(s, 0, Grav); SetTrap(s, 1, Mst); Up(s, 1, "Umi"); c(!Offer(s, Da), "no Dark Magician"); Put(s, 0, Dm); Use(s, Da); c(!s.D.P(1).FieldCards.Any() && s.D.P(0).Spells.Any(x => x?.Name == Grav), "theirs, Field Spell too");
            var m = T3(new[] { Ma, Kuri, Grav }, new[] { "Royal Decree", Pin }); Hand(m, 0, Ma, Kuri); c(!Offer(m, Ma), "no Continuous Trap: not offered"); Up(m, 0, Grav); Up(m, 1, Pin); Use(m, Ma, Kuri); c(InGy(m, 0, Grav) && !InGy(m, 1, Pin), "Continuous Traps");
            var p = T3(new[] { Pu, Kuri, Grav }, new[] { Pin }); SetTrap(p, 0, Pu); Hand(p, 0, Kuri); c(!Offer(p, Pu), "no Continuous Spell: not offered"); Up(p, 1, Pin); Up(p, 0, Grav); Use(p, Pu, Kuri); c(InGy(p, 1, Pin) && !InGy(p, 0, Grav), "Continuous Spells");
            var o = T3(new[] { Or, Al, Neo }, new[] { Mst }); SetTrap(o, 0, Or); Put(o, 0, Neo); var t = SetTrap(o, 1, Mst); c(!Offer(o, Or), "no Alien"); Put(o, 0, Al); Use(o, Or, Al, Mst); c(t.Loc == Loc.Grave && InGy(o, 0, Al), "Alien sent");
        });
        T("P7 Mystical Wind Typhoon, Straight Flush, Tornado", c =>
        {
            const string My = "Mystical Wind Typhoon", St = "Straight Flush", To = "Tornado";
            var s = T3(new[] { My, Mst, Pot, Grav }, new[] { Grav, "Umi", Mst }); SetTrap(s, 0, My); SetTrap(s, 0, Mst); var o = SetTrap(s, 1, Grav); var u = Up(s, 1, "Umi"); Hand(s, 0, Pot); s.D.RefreshPrompt(); c(!Acts(s, My), "not alone"); s.Do(Act.Activate, Pot); bool at2 = false, at3 = false; int st = 0; for (int g = 0; g < 60 && s.D.Pending is { Kind: not (Ask.Main or Ask.Battle) } p; g++) { if (p.Kind == Ask.Respond && Offers(s, My)) { if (s.D.Chain.Count == 1) at2 = true; if (s.D.Chain.Count == 2 && !at3) { at3 = true; s.Respond(My); continue; } } if (st == 0 && p.Kind == Ask.Respond && s.D.Chain.Count == 1 && Offers(s, Mst)) { st = 1; s.Respond(Mst); continue; } int i = p.Kind == Ask.Pick ? p.Options.FindIndex(z => z.Card == (at3 ? o : u)) : -1; if (i >= 0) s.D.Submit(new Command(p.Player, new[] { i })); else Go1(s); } c(!at2 && at3 && o.Loc == Loc.Grave, $"Chain Link 3 or higher: {at2} {at3} {o.Loc}");
            var f = T3(new[] { St }, new[] { Mst, Mst, Mst, Grav, Pin, "Umi" }); SetTrap(f, 0, St); foreach (var n in new[] { Mst, Mst, Mst, Grav }) SetTrap(f, 1, n); Up(f, 1, "Umi"); c(!Offer(f, St), "4 and a Field Spell"); SetTrap(f, 1, Pin); Use(f, St); c(f.D.P(1).Spells.All(x => x == null) && f.D.P(1).FieldZone != null, "the 5 zones");
            var t = T3(new[] { To }, new[] { Mst, Mst, Mst }); Hand(t, 0, To); SetTrap(t, 1, Mst); SetTrap(t, 1, Mst); c(!Offer(t, To), "2"); SetTrap(t, 1, Mst); Use(t, To); c(t.D.P(1).Spells.Count(x => x != null) == 2, "1 of 3");
        });
        T("P7 Sanguine Swamp, Timidity, Field Barrier", c =>
        {
            const string Sa = "Sanguine Swamp", Ti = "Timidity", Fb = "Field Barrier";
            var s = T3(new[] { Sa, Pot }, new[] { Grav }); SetTrap(s, 0, Sa); Use(s, Sa); var g = SetTrap(s, 1, Grav); s.D.RefreshPrompt(); Turn(s); c(!Offer(s, Grav), "no face-down card can be activated"); Turn(s); c(!InGy(s, 0, Sa), "first Standby Phase"); Turn(s, 2); c(InGy(s, 0, Sa), "second"); var t = T3(new[] { Sa, Mst }, none); SetTrap(t, 0, Sa); SetTrap(t, 0, Mst); Use(t, Sa); c(InGy(t, 0, Sa), "another Spell/Trap of yours: destroyed");
            var m = T3(new[] { Ti, Mst, Mst }, new[] { Grav, Mst }); var o = SetTrap(m, 1, Grav); Hand(m, 0, Ti, Mst); Use(m, Ti); Use(m, Mst, Grav); c(o.Loc == Loc.Spell, "Set cards stay"); Turn(m, 2); Hand(m, 0, Mst); Use(m, Mst, Grav); c(o.Loc == Loc.Grave, "over after their End Phase");
            var f = T3(new[] { Fb, Fb, "Umi", Mst, "Sogen" }, new[] { "Sogen" }); Up(f, 0, "Umi"); Hand(f, 0, Fb, Fb, Mst, "Sogen"); Use(f, Fb); c(!Offer(f, Fb), "only 1"); c(!Offer(f, "Sogen"), "no new Field Spell"); Use(f, Mst, "Umi"); c(f.D.P(0).FieldZone != null, "can't be destroyed"); Turn(f); Hand(f, 1, "Sogen"); c(!Offer(f, "Sogen"), "neither can they");
        });
    }
}
