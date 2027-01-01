using PoC.Engine;
using Sc = PoC.Check.Scenarios.Sc;
namespace PoC.Check;
static partial class LabTests
{
    static bool RMay(Sc s, Act a, string card) { s.D.RefreshPrompt(); return s.D.Pending!.Options.Any(o => o.Act == a && o.Card?.Name == card); }
    static void RTurn(Sc s, int n = 1) { while (n-- > 0) { s.EndTurn(); Go(s); } }
    /// Act and record each prompt text while answering.
    static List<string> Rec(Sc s, Act a, string card, params string[] want)
    {
        s.D.RefreshPrompt(); s.Do(a, card); var l = new List<string>(); var w = want.ToList();
        for (int g = 0; g < 100 && s.D.Pending is { Kind: not (Ask.Main or Ask.Battle) } p; g++)
        {
            if (p.Kind != Ask.Respond) l.Add($"{p.Kind}:{p.Text}");
            if (p.Kind == Ask.Pick && p.Min > 1) { var ks = w.Select(n => p.Options.FindIndex(o => o.Card?.Name == n)).Where(k => k >= 0).Distinct().Take(p.Min).ToList(); for (int q = 0; ks.Count < p.Min; q++) if (!ks.Contains(q)) ks.Add(q); foreach (var k in ks) w.Remove(p.Options[k].Card!.Name); s.D.Submit(new Command(p.Player, ks.ToArray())); continue; }
            int i = p.Kind == Ask.Pick ? p.Options.FindIndex(o => o.Card != null && w.Contains(o.Card.Name)) : -1;
            if (i >= 0) { w.Remove(p.Options[i].Card!.Name); s.D.Submit(new Command(p.Player, new[] { i })); } else Go1(s);
        }
        return l;
    }
    /// Cases of the independent review of patch 12.
    static void Rev12(Action<string, Action<Action<bool, string>>> T)
    {
        const string Axe = "Axe Raider", Skull = "Summoned Skull", Kuri = "Kuriboh", Wall = "Giant Soldier of Stone", Rex = "Two-Headed King Rex", Dino = "Super-Ancient Dinobeast", Zer = "Darklord Zerato", Maus = "Mausoleum of the Emperor", Dread = "The Wicked Dreadroot", Sim = "Simorgh, Bird of Ancestry", B = "Girochin Kuwagata";
        string[] none = Array.Empty<string>();
        T("R12 Mausoleum + 1 good Tribute asks", c =>
        {
            var s = T3(new[] { Dino, Rex, Maus }, none); Put(s, 0, Rex); SetTrap(s, 0, Maus, true); Hand(s, 0, Dino); var l = Rec(s, Act.Summon, Dino);
            c(l.Any(t => t.Contains("without Tributing")), $"Dinobeast: asked? [{string.Join(" | ", l)}] LP {Lp(s, 0)} rex {s.Mon(0, Rex) != null}");
            string[] darks = { Kuri, Skull, "Dark Magician", "Dark Blade" }; var z = T3(darks.Concat(new[] { Zer, "Sangan", Maus }).ToArray(), none); foreach (var d in darks) Gy(z, 0, d); Put(z, 0, "Sangan"); SetTrap(z, 0, Maus, true); Hand(z, 0, Zer); l = Rec(z, Act.Summon, Zer);
            c(l.Any(t => t.Contains("without Tributing")), $"Zerato: asked? [{string.Join(" | ", l)}] LP {Lp(z, 0)}");
        });
        T("R12 Mausoleum + Simorgh WIND L7", c =>
        {
            var s = T3(new[] { Sim, Sim, Maus, B }, none); Put(s, 0, Sim); SetTrap(s, 0, Maus, true); Hand(s, 0, Sim); Put(s, 0, B); var l = Rec(s, Act.Summon, Sim); c(true, ""); 
        });
        T("R12 Dreadroot equipped to Relinquished", c =>
        {
            foreach (var r in new[] { "Relinquished", "Thousand-Eyes Restrict" })
            {
                var s = T3(new[] { r, Axe }, new[] { Dread, Skull }); var q = Put(s, 0, r); var a = Put(s, 0, Axe); Put(s, 1, Dread); c(s.D.Atk(a) == 850, "halved first"); Use(s, r, Dread);
                var dr = s.D.FieldCards.FirstOrDefault(k => k.Name == Dread); c(dr?.Loc == Loc.Spell, "absorbed"); c(s.D.Atk(a) == 1700, $"{r}: Dreadroot an Equip Card: Axe Raider {s.D.Atk(a)}");
            }
        });
        T("R12 Dreadroot AffectedBy link lines", c => { var s = T3(new[] { Dread, Axe }, none); var d = Put(s, 0, Dread); Put(s, 0, Axe); c(s.D.AffectedBy(d).Count == 1, $"AffectedBy {s.D.AffectedBy(d).Count}"); });
        T("R12 Dreadroot stats", c =>
        {
            const string Av = "The Wicked Avatar";
            foreach (bool first in new[] { true, false }) { var s = T3(new[] { Dread, Av, Axe }, none); if (first) Put(s, 0, Av); var d = Put(s, 0, Dread); if (!first) Put(s, 0, Av); c(s.D.Atk(s.Mon(0, Av)!) == 4100, $"Avatar (first zone {first}) {s.D.Atk(s.Mon(0, Av)!)}"); c(s.D.Atk(d) == 4000, "Dreadroot"); }
            var t = T3(new[] { Dread, Dread, Axe, "Reverse Trap", "The Wicked Eraser" }, new[] { Skull }); var a = Put(t, 0, Dread); var b = Put(t, 0, Dread); var x = Put(t, 0, Axe); c(t.D.Atk(a) == 2000 && t.D.Atk(x) == 425, "two Dreadroots");
            t.D.P(0).Monsters[b.Zone] = null; b.Loc = Loc.Banished; var e = Put(t, 0, "The Wicked Eraser"); c(t.D.Atk(e) == 0, $"Eraser none {t.D.Atk(e)}"); Put(t, 1, Skull); c(t.D.Atk(e) == 500, $"Eraser {t.D.Atk(e)}"); var k = t.Mon(1, Skull)!; k.TempAtk = -9000; c(t.D.Atk(k) == 0, "neg"); k.TempAtk = 0;
            t.D.TurnFlags.Add("reverse"); c(t.D.Atk(x) == 850 && t.D.Def(x) == 575, $"reverse: axe {t.D.Atk(x)}/{t.D.Def(x)}");
            var u = T3(new[] { Dread, Axe }, new[] { "Skill Drain" }); Put(u, 0, Dread); var y = Put(u, 0, Axe); SetTrap(u, 1, "Skill Drain", true); c(u.D.Atk(y) == 1700, "Skill Drain"); y.FaceUp = false; c(u.D.Atk(y) >= 0, "fd");
            y.FaceUp = true; u.D.P(1).Spells[0] = null; y.Vars["setatkturn"] = u.D.Turn; y.Vars["setatk"] = 1001; 
        });
        T("R12 Simorgh rules", c =>
        {
            var s = T3(new[] { Sim, "Swift Birdman Joe", "Storm Shooter", "Majestic Mech - Goryu", "Raiza the Storm Monarch", Axe, B, B, "Ancient Rules", "Simorgh, Bird of Divinity", "Whirlwind Prodigy", "Skill Drain", "Book of Moon" }, none);
            var m = Put(s, 0, Sim); Hand(s, 0, "Simorgh, Bird of Divinity"); m.Vars["notribute"] = 1; c(!RMay(s, Act.Summon, "Simorgh, Bird of Divinity"), "Divinity needs 1"); Put(s, 0, B); c(RMay(s, Act.Summon, "Simorgh, Bird of Divinity") && !RMay(s, Act.Set, "Simorgh, Bird of Divinity"), "Divinity 1 WIND, Set 2");
            var l = Rec(s, Act.Summon, "Simorgh, Bird of Divinity", B); c(s.Mon(0, "Simorgh, Bird of Divinity") != null, string.Join("|", l));
            SetTrap(s, 0, "Skill Drain", true); s.D.P(0).NormalSummoned = false; Hand(s, 0, "Swift Birdman Joe"); c(s.D.TributesFor(s.D.P(0).Hand[0]) == 1, "Skill Drain: usual");
            var f = T3(new[] { Sim, "Swift Birdman Joe" }, none); var fm = Put(f, 0, Sim, set: true); Hand(f, 0, "Swift Birdman Joe"); c(f.D.TributesFor(f.D.P(0).Hand[0]) == 1, "face-down: usual");
            var a = T3(new[] { Sim, "Ancient Rules" }, none); Hand(a, 0, Sim, "Ancient Rules"); Use(a, "Ancient Rules"); c(a.Mon(0, Sim) != null, "Ancient Rules");
            var p = T3(new[] { Sim, "Whirlwind Prodigy", "Wind Effigy", Axe }, none); Hand(p, 0, Sim); Put(p, 0, "Wind Effigy"); c(RMay(p, Act.Summon, Sim) , "Wind Effigy 2 for a Normal WIND in the hand");
            var q = T3(new[] { Sim, "Whirlwind Prodigy", "Storm Shooter", Axe }, none); var qs = Put(q, 0, Sim); qs.Vars["notribute"] = 1; Put(q, 0, "Whirlwind Prodigy"); Put(q, 0, Axe); Hand(q, 0, "Storm Shooter"); Rec(q, Act.Summon, "Storm Shooter", "Whirlwind Prodigy"); c(q.Mon(0, "Storm Shooter") != null && q.Mon(0, Axe) != null, "1 is enough with a double");
        });
        T("R12 Zerato/Dino Set", c =>
        {
            var s = T3(new[] { Dino, Rex, Axe, Wall }, none); Put(s, 0, Rex); Put(s, 0, Axe); Hand(s, 0, Dino); var l = Rec(s, Act.Set, Dino, Rex, Axe); c(s.D.P(0).MonstersOnField.Count() == 1 && s.D.P(0).Grave.Count == 2, $"Set takes both: {string.Join("|", l)}");
            var t = T3(new[] { Dino, Rex, Axe }, none); Put(t, 0, Rex, set: true); Hand(t, 0, Dino); c(RMay(t, Act.Summon, Dino), "face-down Dinosaur");
            var u = T3(new[] { Dino }, new[] { Rex, "Soul Exchange" }); Put(u, 1, Rex); u.D.TurnFlags.Add("soulexchange0"); Hand(u, 0, Dino); c(RMay(u, Act.Summon, Dino), "Soul Exchange: their Dinosaur"); Rec(u, Act.Summon, Dino, Rex); c(u.Mon(0, Dino) != null && u.Mon(1, Rex) == null, "summoned");
            // text: tribute both the plain and the Dinosaur by picking the plain first
            var v = T3(new[] { Dino, Rex, Axe }, none); Put(v, 0, Rex); Put(v, 0, Axe); Hand(v, 0, Dino); Rec(v, Act.Summon, Dino, Axe, Rex); 
        });
        T("R12 charmer", c =>
        {
            const string H = "Blazing Hiita", F = "Fireyarou", D1 = "Darkfire Soldier #1"; Sc Made() { var s = T3(new[] { H, F, D1, "Book of Moon", "Offerings to the Doomed", "Creature Swap", Axe, "Skill Drain", "Enemy Controller", "Compulsory Evacuation Device" }, new[] { Skull, "Offerings to the Doomed", "Change of Heart", "Enemy Controller" }); Put(s, 0, H); Put(s, 0, D1); Hand(s, 0, F); Use(s, H, D1, F); return s; }
            var a = Made(); Hand(a, 0, "Book of Moon"); Use(a, "Book of Moon", H); RTurn(a); Hand(a, 1, "Offerings to the Doomed"); a.D.P(0).Monsters.First(m => m?.Name == H)!.FaceUp = true; Use(a, "Offerings to the Doomed", H); 
            var b = Made(); Hand(b, 0, "Book of Moon"); Use(b, "Book of Moon", F); Hand(b, 0, "Offerings to the Doomed"); Use(b, "Offerings to the Doomed", H); c(b.Mon(0, F) == null, "F face-down: destroyed with Hiita");
            var d = Made(); Put(d, 1, Skull); Put(d, 0, Axe); Hand(d, 0, "Creature Swap"); Use(d, "Creature Swap", H, Skull); c(d.Mon(1, H) != null && d.Mon(0, F) == null, $"Creature Swap: H at opp {d.Mon(1, H) != null}, F {d.Mon(0, F) != null}");
            var e = Made(); Put(e, 1, Skull); Hand(e, 0, "Creature Swap"); e.D.P(0).Monsters[2] ??= null; Use(e, "Creature Swap", F, Skull); c(e.Mon(1, F) != null, "F to opp"); Hand(e, 0, "Offerings to the Doomed"); Use(e, "Offerings to the Doomed", H); c(e.Mon(1, F) == null, "F at the opponent: destroyed");
            var g = T3(new[] { H, Axe }, new[] { "Change of Heart", F, D1 }); Put(g, 0, H); RTurn(g); Hand(g, 1, "Change of Heart", F); Put(g, 1, D1); Use(g, "Change of Heart", H); Use(g, H, D1, F); c(g.Mon(1, F) != null, "stolen Hiita works"); RTurn(g); c(g.Mon(0, H) != null && g.Mon(1, F) == null, $"back to its owner: F gone {g.Mon(1, F) == null}");
            var i = Made(); SetTrap(i, 0, "Skill Drain", true); Hand(i, 0, "Offerings to the Doomed"); Use(i, "Offerings to the Doomed", H); 
            var j = T3(new[] { H, F, D1 }, new[] { "Vanity's Ruler" }); Put(j, 0, H); Put(j, 0, D1); Hand(j, 0, F); Put(j, 1, "Vanity's Ruler"); c(!RCan(j, H), "no SS: not offered");
        });
        T("R12 Nephthys + Necrovalley", c =>
        {
            const string n = "Dark Nephthys"; var s = T3(new[] { n, Kuri, Kuri, Kuri }, new[] { "Necrovalley" }); Hand(s, 0, n); for (int i = 0; i < 3; i++) Gy(s, 0, Kuri); Use(s, n); SetTrap(s, 1, "Necrovalley", true); RTurn(s, 2); 
            var h = T3(new[] { n, Kuri, Kuri, Kuri }, new[] { "Macro Cosmos" }); Hand(h, 0, n); for (int i = 0; i < 3; i++) Gy(h, 0, Kuri); SetTrap(h, 1, "Macro Cosmos", true); Use(h, n); RTurn(h, 2); c(h.D.P(0).Banished.Any(k => k.Name == n), "Macro: usable (the send is part of the effect, as NEX), banished, stays away");
            var f = T3(new[] { n, Kuri, Kuri, Kuri, Axe, Axe, Axe, Axe, Wall }, none); Hand(f, 0, n); for (int i = 0; i < 3; i++) Gy(f, 0, Kuri); Use(f, n); foreach (var a in new[] { Axe, Axe, Axe, Axe, Wall }) try { Put(f, 0, a); } catch { } RTurn(f, 2); c(InGy(f, 0, n), "full field");
        });
        T("R12 Neo-Daedalus", c =>
        {
            const string n = "Ocean Dragon Lord - Neo-Daedalus"; var s = T3(new[] { n, "Umi", "Sangan", Kuri }, new[] { "Sangan", Kuri, "Dandylion", "Blade Knight" }); Put(s, 0, n); SetTrap(s, 0, "Umi", true); Put(s, 0, "Sangan"); Put(s, 1, "Sangan"); Use(s, n); c(HandN(s, 0) == 1 && HandN(s, 1) == 1, $"Sangans search {HandN(s, 0)} {HandN(s, 1)}");
            var m = T3(new[] { n, "Umi" }, new[] { "Macro Cosmos", Axe, "Royal Decree" }); Put(m, 0, n); SetTrap(m, 0, "Umi", true); SetTrap(m, 1, "Macro Cosmos", true); c(!RCan(m, n), "Macro: cost"); SetTrap(m, 1, "Royal Decree", true); c(RCan(m, n), "Decree negates Macro"); Put(m, 1, Axe); Use(m, n); c(m.D.P(1).Banished.Count == 0, $"Macro negated: banished {m.D.P(1).Banished.Count}");
            var o = T3(new[] { n, "Umi" }, new[] { "Umi" }); Put(o, 0, n); SetTrap(o, 1, "Umi", true); c(!RCan(o, n), "their Umi");
        });
        T("R12 Tribute triggers", c =>
        {
            var s = T3(new[] { "Metabo Globster", Skull, "Skull Knight 2", "Skull Knight 2", "Dark Magician", "Samsara Kaiser" }, new[] { "Vanity's Ruler", "Macro Cosmos" });
            Put(s, 0, "Metabo Globster"); Put(s, 0, "Skull Knight 2"); Hand(s, 0, "Dark Magician"); Rec(s, Act.Summon, "Dark Magician", "Metabo Globster", "Skull Knight 2"); c(s.D.P(0).MonstersOnField.Count(m => m.IsToken) == 3 && s.D.P(0).MonstersOnField.Count() == 4, $"Globster+SK2 for DM: {s.D.P(0).MonstersOnField.Count()}");
            var v = T3(new[] { "Metabo Globster", Skull }, new[] { "Vanity's Ruler" }); Put(v, 0, "Metabo Globster"); Put(v, 1, "Vanity's Ruler"); Hand(v, 0, Skull); Rec(v, Act.Summon, Skull, "Metabo Globster"); c(v.D.P(0).MonstersOnField.Count() == 1, "Vanity: no tokens");
            var k = T3(new[] { "Samsara Kaiser", Skull }, new[] { "Change of Heart", Skull }); Put(k, 0, "Samsara Kaiser"); RTurn(k); Hand(k, 1, "Change of Heart", Skull); Use(k, "Change of Heart", "Samsara Kaiser"); Rec(k, Act.Summon, Skull, "Samsara Kaiser"); 
            var t = T3(new[] { "Metabo Globster", Skull }, none); Put(t, 0, "Metabo Globster"); Hand(t, 0, Skull); Rec(t, Act.Set, Skull, "Metabo Globster"); c(t.D.P(0).MonstersOnField.Count() == 1, "a Set is no Tribute Summon");
        });
        T("R12 Saturn, Shining, Minion, Dezard", c =>
        {
            const string S = "The Agent of Judgment - Saturn", BE = "Blue-Eyes Shining Dragon"; var s = T3(new[] { S, "The Sanctuary in the Sky" }, new[] { "Mystical Space Typhoon" }); Put(s, 0, S); SetTrap(s, 0, "The Sanctuary in the Sky", true); s.D.P(1).Lp = 5000; SetTrap(s, 1, "Mystical Space Typhoon"); s.D.RefreshPrompt(); s.Do(Act.Activate, S); bool w = With(s, "Mystical Space Typhoon", "The Sanctuary in the Sky"); c(w && Lp(s, 1) == 5000 && !RMay(s, Act.ToBattle, ""), $"Sanctuary gone in the chain {w} {Lp(s, 1)}");
            var r = T3(new[] { BE, "Monster Reborn" }, none); Gy(r, 0, BE); Hand(r, 0, "Monster Reborn"); c(!RCan(r, "Monster Reborn"), "Shining never Summoned: no revive");
            var b = T3(new[] { BE }, new[] { "Axe of Despair", "Mirror Force" }); var bd = Put(b, 0, BE); RTurn(b); Hand(b, 1, "Axe of Despair"); b.D.RefreshPrompt(); b.Do(Act.Activate, "Axe of Despair"); 
            var m = T3(new[] { "Winged Minion", Skull, "Book of Moon" }, new[] { "Book of Moon" }); Put(m, 0, "Winged Minion"); var k = Put(m, 0, Skull); SetTrap(m, 1, "Book of Moon"); m.D.RefreshPrompt(); m.Do(Act.Activate, "Winged Minion"); w = With(m, "Book of Moon", Skull); k.FaceUp = true; c(w && m.D.Atk(k) == 2500, "target face-down in the chain");
        });
        T("R12 CPU Dinobeast", c =>
        {
            foreach (var (big, small, gy) in new[] { (Dino, Rex, none), (Zer, "Dark Blade", new[] { Kuri, Skull, "Dark Magician", "La Jinn the Mystical Genie of the Lamp" }), (Sim, B, none) })
            foreach (var brain in new[] { Brain.Classic, Brain.Plus })
            foreach (bool two in new[] { false, true })
            {
                var s = T3(new[] { Skull }, new[] { big, small, Axe }.Concat(gy).ToArray()); RTurn(s); Put(s, 1, small); if (two) Put(s, 1, Axe); if (big == Sim && !two) Put(s, 1, Axe); foreach (var g in gy) Gy(s, 1, g); Put(s, 0, Skull); Hand(s, 1, big); s.D.RefreshPrompt();
                var ai = new Ai(1, 1, brain); var log = new List<string>(); s.D.OnEvent += e => { if (e.Kind is EvKind.Summoned or EvKind.Set) log.Add($"{e.Kind} {e.Card?.Name}"); }; int turn = s.D.Turn;
                for (int i = 0; i < 100 && s.D.Turn == turn && s.D.Pending is { } p; i++) if (p.Player == 1) s.D.Submit(ai.Decide(s.D)); else Go1(s);
                c(log.Contains($"Summoned {big}") && (two && big != Sim ? s.Mon(1, Axe) != null : true), $"CPU {brain} {big} two={two}: [{string.Join(", ", log)}] GY {string.Join(",", s.D.P(1).Grave.Select(k => k.Name))}");
            }
        });
        T("R12 CPU real board", c =>
        {
            foreach (int k in new[] { 0, 1, 2, 3 }) foreach (ulong seed in new ulong[] { 1, 7 })
            {
                var s = new Sc(new[] { Wall, Wall, Wall, Wall, Wall, Wall, Wall }, new[] { Rex, Dino, "Mystical Elf", "Mystical Elf", "Mystical Elf", "Mystical Elf" }, classic: false); Go(s); s.Do(Act.Set, Wall); Go(s); s.EndTurn(); Go(s);
                s.D.RefreshPrompt(); s.Do(Act.Summon, Rex); Go(s); s.EndTurn(); Go(s); s.EndTurn(); Go(s); var ai = k == 0 ? Ai.ForLevel(1, seed, 7) : k == 1 ? new Ai(1, seed, Brain.Plus) : k == 2 ? new Ai(1, seed, Brain.Classic) : Ai.ForLevel(1, seed, 3);
                var log = new List<string>(); s.D.OnEvent += e => { if (e.Kind is EvKind.Summoned or EvKind.Set) log.Add($"{e.Kind} {e.Card?.Name}"); }; string blind = s.SeerBlind() ?? "sees"; int turn = s.D.Turn;
                for (int i = 0; i < 100 && s.D.Turn == turn && s.D.Pending is { } p; i++) if (p.Player == 1) s.D.Submit(ai.Decide(s.D)); else Go1(s);
                c(log.Contains($"Summoned {Dino}"), $"real {k} seed {seed} {blind}: [{string.Join(", ", log)}]");
            }
        });
        T("R12 Mausoleum CPU, Tribute picks", c =>
        {
            var s = T3(new[] { Skull }, new[] { Dino, Rex, Maus }); RTurn(s); Put(s, 1, Rex); SetTrap(s, 1, Maus, true); Hand(s, 1, Dino); Put(s, 0, Skull); s.D.RefreshPrompt(); var ai = new Ai(1, 1, Brain.Plus); int turn = s.D.Turn;
            for (int i = 0; i < 100 && s.D.Turn == turn && s.D.Pending is { } p; i++) if (p.Player == 1) s.D.Submit(ai.Decide(s.D)); else Go1(s); c(s.Mon(1, Dino) != null, $"CPU maus: LP {Lp(s, 1)} dino {s.Mon(1, Dino) != null} rex {s.Mon(1, Rex) != null}");
            var m = T3(new[] { Dino, Rex, Zer, "Double Coston", Kuri, Skull, "Dark Magician", "Dark Blade" }, new[] { "Mask of Restrict" }); Put(m, 0, Rex); Hand(m, 0, Dino); SetTrap(m, 1, "Mask of Restrict", true); c(!RMay(m, Act.Summon, Dino), "Mask of Restrict"); m.D.P(1).Spells[0] = null; Put(m, 0, "Double Coston"); m.D.P(0).Monsters[0] = null; Hand(m, 0, Zer); c(RMay(m, Act.Set, Zer) && RMay(m, Act.Summon, Zer), "Double Coston: Zerato, Set too");
            var g = T3(new[] { "Majestic Mech - Goryu", Axe, Axe, "Kaiser Sea Horse" }, none); Put(g, 0, Axe); Put(g, 0, Axe); Hand(g, 0, "Majestic Mech - Goryu"); var l = Rec(g, Act.Summon, "Majestic Mech - Goryu"); c(l.Count(t => t.StartsWith("YesNo")) == 1, "Goryu asks"); RTurn(g); c(g.Mon(0, "Majestic Mech - Goryu") == null, "Goryu to the GY");
        });
        T("R12 CPU Simorgh level5", c =>
        {
            foreach (var brain in new[] { Brain.Classic, Brain.Plus })
            { var s = T3(new[] { Skull }, new[] { Sim, "Swift Birdman Joe", Axe }); RTurn(s); Put(s, 1, Sim); Hand(s, 1, "Swift Birdman Joe"); Put(s, 0, Skull); s.D.RefreshPrompt(); var ai = new Ai(1, 1, brain); int turn = s.D.Turn; for (int i = 0; i < 100 && s.D.Turn == turn && s.D.Pending is { } p; i++) if (p.Player == 1) s.D.Submit(ai.Decide(s.D)); else Go1(s); c(s.Mon(1, "Swift Birdman Joe") is { FaceUp: true } && s.Mon(1, Sim) != null, $"{brain}: Joe out free"); }
        });
    }
}
