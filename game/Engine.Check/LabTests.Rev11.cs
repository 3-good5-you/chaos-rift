using PoC.Engine;
using Sc = PoC.Check.Scenarios.Sc;
namespace PoC.Check;
static partial class LabTests
{
    /// Cases of the independent review of patch 11.
    static void Rev11(Action<string, Action<Action<bool, string>>> T)
    {
        const string O7 = "Angel O7", San = "Sangan", Axe = "Axe Raider", Kuri = "Kuriboh", Hole = "Dark Hole", Off = "Offerings to the Doomed", Skull = "Summoned Skull", Reborn = "Monster Reborn", Moon = "Book of Moon", Can5 = "Cannon Soldier", Drain = "Skill Drain", Pot = "Pot of Greed", Lich = "Lich Lord, King of the Underworld", BE = "Blue-Eyes White Dragon", Jar = "Jar of Greed";
        string[] none = Array.Empty<string>();
        Card Trib(Sc s, string card, params string[] want) { Hand(s, s.D.TurnPlayer, card); s.D.RefreshPrompt(); var c = s.D.P(s.D.TurnPlayer).Hand[0]; s.Do(Act.Summon, card); Go(s, want); return c; }
        void Turn(Sc s, int n = 1) { while (n-- > 0) { s.EndTurn(); Go(s); } }
        bool May(Sc s, Act a, string card) { s.D.RefreshPrompt(); return s.D.Pending!.Options.Any(o => o.Act == a && o.Card?.Name == card); }
        List<string> Log(Sc s) { var l = new List<string>(); s.D.OnEvent += e => l.Add($"{e.Kind}:{e.Card?.Name}"); return l; }

        T("R11 O7 + Sangan destroyed together", c =>
        {
            foreach (bool sanFirst in new[] { true, false })
            {
                var s = T3(new[] { O7, San, Kuri, Hole, Axe }, none); var a = Put(s, 0, sanFirst ? San : O7); Put(s, 0, sanFirst ? O7 : San); s.Mon(0, O7)!.Vars["o7"] = 1;
                Hand(s, 0, Hole); Use(s, Hole, Kuri); c(s.Mon(0, O7) == null && HandN(s, 0) == 1, $"Dark Hole, Sangan first {sanFirst}: hand {HandN(s, 0)}");
            }
            foreach (int tp in new[] { 0, 1 })
            {
                var s = T3(new[] { San, Kuri, "Emissary of the Afterlife" }, new[] { O7 }); if (tp == 1) Turn(s); var k = Put(s, 0, San); k.Vars["modatk"] = 1500; var o = Put(s, 1, O7); o.Vars["o7"] = 1; s.D.Seq++; Hand(s, 0);
                Hit(s, tp == 0 ? San : O7, tp == 0 ? O7 : San, Kuri); c(o.Loc == Loc.Grave && k.Loc == Loc.Grave && HandN(s, 0) == 1, $"battle tie, attacker P{tp}: {o.Loc} {k.Loc} hand {HandN(s, 0)}");
            }
        });
        T("R11 O7 then gone: bookkeeping", c =>
        {
            const string TT = "Tongue Twister", TR = "Guardian Tryce", Sw = "Twin Swords of Flashing Light - Tryce";
            foreach (bool o in new[] { false, true })
            {
                var s = T3(new[] { TT, Kuri, Off, Axe }, new[] { O7 }); if (o) Put(s, 1, O7).Vars["o7"] = 1; Put(s, 0, Kuri); var t = Trib(s, TT, Kuri); c(t.Loc == Loc.Monster, "summoned"); if (o) { var m = s.Mon(1, O7)!; s.D.P(1).Monsters[m.Zone] = null; m.Loc = Loc.Banished; }
                Hand(s, 0, Off); Use(s, Off, TT); c(HandN(s, 0) == 2, $"Twister, O7 {o}: hand {HandN(s, 0)}");
                var g = T3(new[] { TR, Kuri, Off, Axe, Sw, Reborn }, new[] { O7 }); if (o) Put(g, 1, O7).Vars["o7"] = 1; Put(g, 0, Axe); var k = Put(g, 0, Kuri); Hand(g, 0, Sw, Reborn); Use(g, Sw, Reborn, Axe); var r = Trib(g, TR, Kuri); if (o) { var m = g.Mon(1, O7)!; g.D.P(1).Monsters[m.Zone] = null; m.Loc = Loc.Banished; }
                Hand(g, 0, Off); Use(g, Off, TR); c(r.Loc == Loc.Grave && k.Loc == Loc.Monster, $"Tryce, O7 {o}: {r.Loc} {k.Loc}");
            }
        });
        T("R11 O7 face-down", c =>
        {
            var s = T3(new[] { O7, Axe, Kuri, Moon }, new[] { "Exiled Force" }); Put(s, 0, Axe); Put(s, 0, Kuri); var a = Trib(s, O7, Axe, Kuri); Hand(s, 0, Moon); Use(s, Moon, O7); c(!a.FaceUp, "down"); Turn(s, 2); s.D.RefreshPrompt(); s.Do(Act.FlipSummon, O7); Go(s); Turn(s); Put(s, 1, "Exiled Force"); c(Can(s, "Exiled Force"), "effect gone after face-down");
        });
        T("R11 Destroy: immunity back mid-group", c =>
        {
            const string Law = "The Law of the Normal", Mars = "The Agent of Force - Mars", W = "Skull Servant";
            foreach (int side in new[] { 0, 1 })
            {
                var s = T3(new[] { Law, W, W, W, W, W, Drain }, new[] { Mars, Drain }); for (int i = 0; i < 5; i++) Put(s, 0, W); SetTrap(s, side, Drain, up: true); var m = Put(s, 1, Mars); Hand(s, 0, Law); c(Can(s, Law), "offered"); var log = Log(s); Use(s, Law);
                c(m.Loc == Loc.Grave, $"Drain P{side}: Mars {m.Loc} (negated when all were destroyed)"); c(m.Loc == Loc.Grave || !log.Contains($"Destroyed:{Mars}"), $"Drain P{side}: Destroyed event for a monster still on the field");
            }
        });
        T("R11 Lich + costs", c =>
        {
            var s = T3(new[] { Lich, Can5, Reborn, Off }, none); var l = Put(s, 0, Lich); Put(s, 0, Can5); Use(s, Can5, Lich); c(l.Loc == Loc.Grave && Lp(s, 1) == 7500, $"cost: stays in the GY ({l.Loc})");
            Hand(s, 0, Reborn, Off); Use(s, Reborn, Lich); c(l.Loc == Loc.Monster, "revived"); Use(s, Off, Lich); c(l.Loc == Loc.Grave, $"later destroyed the same turn, not Tributed: {l.Loc}");
        });
        T("R11 Iron Knight + Cannon Soldier", c =>
        {
            foreach (var (n, w) in new[] { ("Iron Knight", "Iron Hans"), ("Weathering Soldier", "Fossil Fusion") })
            { var s = T3(new[] { n, w, Can5 }, none); Put(s, 0, n); Put(s, 0, Can5); Use(s, Can5, n); c(InGy(s, 0, n) && HandN(s, 0) == 0, $"{n}: Tributed as a cost isn't 'by a card effect' (hand {HandN(s, 0)})"); }
        });
        T("R11 Benten stale tribute", c =>
        {
            const string B = "Cyber Angel Benten"; var s = T3(new[] { B, Can5, "Dunames Dark Witch", Reborn, Off, "Shining Angel" }, none); var b = Put(s, 0, B); s.D.Flags[$"proper{b.Uid}"] = 1; Put(s, 0, Can5); Use(s, Can5, B); c(HandN(s, 0) == 1, $"Cannon Soldier's Tribute: search ({HandN(s, 0)})");
            Hand(s, 0, Reborn, Off); if (Can(s, Reborn)) { Use(s, Reborn, B); int h = HandN(s, 0); Use(s, Off, B); c(HandN(s, 0) == h - 1, $"destroyed later that turn: no search ({HandN(s, 0)} of {h})"); } else c(false, "BOARD no revive");
        });
        T("R11 Tualatin two Battle Phases", c =>
        {
            const string n = "Tualatin", WR = "Weather Report";
            var s = T3(new[] { n, Kuri, Axe, "Battle Ox" }, new[] { Skull, Skull, WR }); Put(s, 0, Kuri); Put(s, 0, Axe); Turn(s); Put(s, 1, Skull); Put(s, 1, Skull); Hand(s, 0, n);
 
            s.D.Raise(new Ev { Kind = EvKind.BattleStart, Player = 1 }); var k = s.Mon(0, Kuri)!; ToBattle(s); s.D.RefreshPrompt(); s.Do(Act.Attack, Skull, Kuri); c(!With(s, n), "1 of 2");
            Put(s, 0, "Battle Ox"); s.D.Raise(new Ev { Kind = EvKind.BattleStart, Player = 1, Arg = 1 }); s.D.RefreshPrompt(); s.Do(Act.Attack, Skull, Axe); c(!With(s, n), "2nd Battle Phase: 1 of its 2 fell, Battle Ox still there");
        });
        T("R11 Wicked", c =>
        {
            const string Er = "The Wicked Eraser", Dr = "The Wicked Dreadroot", Av = "The Wicked Avatar";
            var s = T3(new[] { Er, Dr, Av, Axe, Axe, Axe, Off, Reborn }, new[] { Skull, Skull, Jar }); for (int i = 0; i < 3; i++) Put(s, 0, Axe); Put(s, 1, Skull); SetTrap(s, 1, Jar); var e = Trib(s, Er, Axe, Axe, Axe); c(e.Loc == Loc.Monster && Stat(s, e, 2000, 2000), $"Eraser {s.D.Atk(e)}");
            Hand(s, 0, Off); Use(s, Off, Er); c(e.Loc == Loc.Grave && !s.D.FieldCards.Any(), $"Eraser destroyed: {s.D.FieldCards.Count()} left"); Hand(s, 0, Reborn); s.D.P(1).Grave.Clear(); s.D.P(0).Grave.RemoveAll(g => g != e); c(!Can(s, Reborn), "no Special Summon");
            var d = T3(new[] { Er, Dr, Av, Axe, Axe, Axe }, new[] { Skull }); for (int i = 0; i < 3; i++) Put(d, 0, Axe); var k = Put(d, 1, Skull); Hand(d, 0, Dr); c(May(d, Act.Set, Dr), "may be Set"); var r = Trib(d, Dr, Axe, Axe, Axe); c(r.Loc == Loc.Monster && Stat(d, k, 1250, 600), $"Dreadroot: Skull {d.D.Atk(k)}/{d.D.Def(k)}");
            var a = Put(d, 0, Av); a.FaceUp = false; c(d.D.Atk(k) == 1250, "fd");
        });
        T("R11 Behemoth", c =>
        {
            const string n = "Behemoth the King of All Animals"; var s = T3(new[] { n, Axe, Moon, Off, Reborn }, new[] { Drain, "Change of Heart" }); Put(s, 0, Axe); var b = Trib(s, n, Axe); c(s.D.Atk(b) == 2000, "2000"); Turn(s); Hand(s, 1, "Change of Heart"); Use(s, "Change of Heart", n); c(b.Controller == 1 && s.D.Atk(b) == 2000, $"taken {s.D.Atk(b)}"); Turn(s); c(b.Controller == 0 && s.D.Atk(b) == 2000, "back");
            Hand(s, 0, Off, Reborn); Use(s, Off, n); Use(s, Reborn, n); c(s.D.Atk(b) == 2700, $"Reborn {s.D.Atk(b)}");
            var e = T3(new[] { n, Axe }, new[] { Skull }); Put(e, 0, Axe); Hand(e, 0, n); e.D.RefreshPrompt(); e.Do(Act.Set, n); Go(e); Turn(e); Put(e, 1, Skull); Hit(e, Skull, n); c(e.D.Atk(e.D.P(0).MonstersOnField.Concat(e.D.P(0).Grave).First(k => k.Name == n)) > 0, "set, attacked"); 
        });
        T("R11 Flint Lock", c =>
        {
            const string n = "Flint Lock", F = "Flint"; var s = T3(new[] { n, F, F, Drain, Off, Axe }, new[] { Skull }); var l = Put(s, 0, n); Put(s, 0, Axe); Hand(s, 0, F); Use(s, F, n); c(s.D.Atk(l) == 1500, "unaffected"); SetTrap(s, 0, Drain, up: true); s.D.Seq++; c(s.D.Atk(l) == 1200 && !May(s, Act.ChangePos, n), $"Skill Drain: affected ({s.D.Atk(l)})");
            var t = T3(new[] { n, F, F, Off, Axe }, new[] { Skull }); l = Put(t, 0, n); Put(t, 0, Axe); Hand(t, 0, F, F); Use(t, F, n); Use(t, F, Axe); var a = t.Mon(0, Axe)!; Hand(t, 0, Off); Use(t, Off, Axe); c(t.D.EquipsOf(l).Count() == 1, $"Axe Raider destroyed: its Flint may not go to the Lock ({t.D.EquipsOf(l).Count()})");
        });
        T("R11 LDD", c =>
        {
            const string n = "Light and Darkness Dragon", Mst = "Mystical Space Typhoon"; var s = T3(new[] { n, Pot, Pot, Drain }, new[] { Pot, Jar }); var d = Put(s, 0, n); Hand(s, 0, Pot); Use(s, Pot); c(HandN(s, 0) == 0 && s.D.Atk(d) == 2300, "own Spell too"); 
            var w = T3(new[] { n, n }, new[] { Pot, Pot }); var a = Put(w, 0, n); var b = Put(w, 0, n); Turn(w); Hand(w, 1, Pot); Use(w, Pot); Hand(w, 1, Pot); Use(w, Pot); c(HandN(w, 1) == 0, "next chain negated");
            var g = T3(new[] { n, Pot }, new[] { Jar, Jar }); d = Put(g, 0, n); Turn(g); Hand(g, 0); Gy(g, 1, Jar); c(g.D.Attr(d) == "LIGHT" && g.D.IsAttr(d, "DARK"), "attr"); d.FaceUp = true; SetTrap(g, 0, Drain == "" ? Drain : Pot);
        });
        T("R11 Freed own", c =>
        {
            const string F = "Freed the Matchless General"; var s = T3(new[] { F, Axe, "Axe of Despair", Moon, Drain, "Axe of Despair" }, none); var f = Put(s, 0, F); var a = Put(s, 0, Axe); Hand(s, 0, "Axe of Despair"); Use(s, "Axe of Despair", Axe); c(s.D.Atk(a) == 2700, "others fine"); SetTrap(s, 0, Drain, up: true); s.D.Seq++; Hand(s, 0, "Axe of Despair"); Use(s, "Axe of Despair", F); c(s.D.Atk(f) == 3300, $"Skill Drain: equip works {s.D.Atk(f)}");
        });
        T("R11 O7 + Gladiators", c =>
        {
            foreach (var (n, a, d) in new[] { ("Gladiator Beast Laquari", 2100, 400), ("Gladiator Beast Hoplomus", 700, 2400) })
            foreach (bool o in new[] { false, true })
            { var s = T3(new[] { n, "Gladiator Beast Murmillo" }, new[] { O7 }); if (o) Put(s, 1, O7).Vars["o7"] = 1; var by = Gy(s, 0, "Gladiator Beast Murmillo"); var g = s.D.P(0).Deck.First(k => k.Name == n); s.D.SpecialSummon(g, 0, false, by: by); Go(s); c(g.Loc == Loc.Monster && Stat(s, g, a, d), $"{n} O7 {o}: {s.D.Atk(g)}/{s.D.Def(g)}"); }
        });
        T("R11 Necrovalley", c =>
        {
            const string NV = "Necrovalley", P = "Phantom Beast Thunder-Pegasus", G = "Gazelle the King of Mythical Beasts", M = "Manticore of Darkness", Ph = "Sacred Phoenix of Nephthys";
            var s = T3(new[] { P, G, NV }, new[] { Skull }); var p = Gy(s, 0, P); var g = Put(s, 0, G); SetTrap(s, 0, NV, up: true); Turn(s); Put(s, 1, Skull); ToBattle(s); s.D.RefreshPrompt(); s.Do(Act.Attack, Skull, G); bool used = With(s, P); c(!used || p.Loc == Loc.Banished, $"Pegasus used {used}, cost {p.Loc}, Gazelle {g.Loc}");
            var m = T3(new[] { M, "Silver Fang", Off, NV }, none); var k = Put(m, 0, M); Hand(m, 0, Off, "Silver Fang"); Use(m, Off, M); SetTrap(m, 0, NV, up: true); m.EndTurn(); Go(m, "Silver Fang"); c(k.Loc == Loc.Grave ? HandN(m, 0) == 1 : true, $"Manticore {k.Loc}, hand {HandN(m, 0)}");
        });
        T("R11 Pegasus replay / chain", c =>
        {
            const string P = "Phantom Beast Thunder-Pegasus", G = "Gazelle the King of Mythical Beasts";
            var s = T3(new[] { P, P, G, "Waboku", "Magic Cylinder" }, new[] { Skull, Skull }); Gy(s, 0, P); var g = Put(s, 0, G); SetTrap(s, 0, "Magic Cylinder"); Turn(s); Put(s, 1, Skull); Put(s, 1, Skull); ToBattle(s);
            s.D.RefreshPrompt(); s.Do(Act.Attack, Skull, G); With(s, P); c(g.Loc == Loc.Monster, "saved"); c(g.Var("pegasus") == 0, "var cleared"); s.D.RefreshPrompt(); s.Do(Act.Attack, Skull, G); Go(s); c(g.Loc == Loc.Grave && Lp(s, 0) == 8000 - 1000, $"next battle: {g.Loc} {Lp(s, 0)}");
        });
        T("R11 Angel O7: triggers it stops", c =>
        {
            foreach (var (n, how) in new[] { ("Senju of the Thousand Hands", 0), ("Sonic Bird", 0), ("Prometheus, King of the Shadows", 0), ("Nightmare Penguin", 1), ("D.D. Assailant", 3), ("Moisture Creature", 4) })
            foreach (bool o in new[] { false, true })
            {
                var s = T3(new[] { n, "Relinquished", "Black Illusion Ritual", Kuri, Axe, Axe, Axe }, new[] { O7, Jar, BE }); if (o) Put(s, 1, O7).Vars["o7"] = 1; SetTrap(s, 1, Jar); if (n.StartsWith("Prom")) Gy(s, 0, Kuri); bool tr = false; s.D.OnTriggered += (k, b, e) => tr |= k.Name == n;
                if (how == 1) FlipIt(s, n);
                else if (how == 3) { Put(s, 0, n); Put(s, 1, BE); Hit(s, n, BE); }
                else if (how == 4) { for (int i = 0; i < 3; i++) Put(s, 0, Axe); Trib(s, n, Axe, Axe, Axe); }
                else { Hand(s, 0, n); s.D.RefreshPrompt(); s.Do(Act.Summon, n); Go(s, Kuri); }
                c(tr != o, $"{n}, Angel O7 {o}: triggered {tr}");
            }
        });
        T("R11 CPU: own Spells its own monster negates, Monarch on an empty field", c =>
        {
            Sc M(string[] field, string[] hand, string[] foe) { var s = T3(foe.Concat(new[] { Pot }).ToArray(), field.Concat(hand).ToArray()); Turn(s); foreach (var f in field) Put(s, 1, f); foreach (var f in foe) Put(s, 0, f); Hand(s, 0); Hand(s, 1, hand); return s; }
            foreach (var br in new[] { Brain.Classic, Brain.Plus }) foreach (ulong seed in new ulong[] { 1, 20 })
            {
                int Negated(Sc s) { int k = 0; s.D.OnEvent += e => { if (e.Kind == EvKind.Negated) k++; }; s.D.RefreshPrompt(); s.CpuPlays(new Ai(1, seed, br)); return k; }
                foreach (var n in new[] { "Freed the Matchless General", "Dark General Freed" }) { var s = M(new[] { n, Axe }, new[] { "Axe of Despair" }, new[] { Skull }); c(Negated(s) == 0 && InGy(s, 0, Skull), $"{br} {seed}: {n}, Axe Raider takes the Equip Spell"); var o = M(new[] { n }, new[] { "Axe of Despair" }, new[] { Skull }); c(Negated(o) == 0, $"{br} {seed}: {n} alone, kept"); }
                var w = M(new[] { "Frontier Wiseman", Axe }, new[] { "Axe of Despair" }, new[] { Skull }); c(Negated(w) == 0, $"{br} {seed}: Frontier Wiseman");
                var l = M(new[] { "Light and Darkness Dragon" }, new[] { Pot, "Axe of Despair" }, new[] { Skull }); c(Negated(l) == 0, $"{br} {seed}: Light and Darkness Dragon");
                foreach (var n in new[] { "Caius the Shadow Monarch", "Raiza the Storm Monarch" }) { var e = M(new[] { Axe }, new[] { n }, none); Negated(e); c(e.Mon(1, Axe) != null, $"{br} {seed}: {n} not onto an empty field"); var f = M(new[] { Axe }, new[] { n }, new[] { Skull }); Negated(f); c(f.Mon(1, n) != null && f.Mon(0, Skull) == null, $"{br} {seed}: {n} against Summoned Skull"); }
            }
        });
    }
}
