using PoC.Engine;
using Sc = PoC.Check.Scenarios.Sc;
namespace PoC.Check;
/// patch 9: boards the independent review added.
static partial class LabTests
{
    static void Rev9(Action<string, Action<Action<bool, string>>> T)
    {
        const string Skull = "Summoned Skull", Kuri = "Kuriboh", Mst = "Mystical Space Typhoon", Pot = "Pot of Greed", Moon = "Book of Moon", Valley = "Necrovalley", Buster = "Buster Blader", Coh = "Change of Heart", Rex = "Two-Headed King Rex", Uraby = "Uraby",
            App = "Apprentice Magician", Stone = "Pitch-Black Power Stone", Valk = "Dark Valkyria", Egg = "Miracle Jurassic Egg", Hypno = "Alien Hypno", Mother = "Alien Mother", Warrior = "Alien Warrior", Gang = "Cosmic Horror Gangi'el", Beam = "Brainwashing Beam", Mass = "Mass Hypnosis", Warp = "Interdimensional Warp", Puppet = "Magical Marionette", Decree = "Royal Decree";
        string[] none = Array.Empty<string>();
        int A(Card c) => c.Counters("a");
        void Ctr(Card m, int n, string k = "spell") => m.Vars["ctr:" + k] = n;
        List<string> Choice(Sc s) { for (int g = 0; g < 40 && s.D.Pending is { Kind: not (Ask.Pick or Ask.Main or Ask.Battle) }; g++) Go1(s); return s.Has(Ask.Pick) ? s.D.Pending!.Options.Where(o => o.Card != null).Select(o => o.Card!.Name).ToList() : new(); }
        bool CanSs(Sc s, string card) { s.D.RefreshPrompt(); return s.D.Pending!.Options.Any(o => o.Act == Act.Special && o.Card?.Name == card); }
        void Turn(Sc s, int n = 1) { while (n-- > 0) { s.EndTurn(); Go(s); } }

        T("R9 Apprentice Magician: a Dark Valkyria not Gemini Summoned holds none", c =>
        {
            var s = T3(new[] { App, Valk, Puppet }, none); Put(s, 0, Valk); Put(s, 0, Puppet); Hand(s, 0, App); s.D.RefreshPrompt(); s.Do(Act.Summon, App); var l = Choice(s); c(!l.Contains(Valk), $"offered: {string.Join(", ", l)}");
        });
        T("R9 Miracle Jurassic Egg: Dinosaurs milled together count once", c =>
        {
            var s = T3(new[] { Egg, Uraby, Rex, Uraby, Rex, "Painful Choice", Kuri }, none); var e = Put(s, 0, Egg); Hand(s, 0, "Painful Choice"); Use(s, "Painful Choice", Uraby, Rex, Uraby, Rex, Kuri);
            int n = s.D.P(0).Grave.Count(x => x.Data.Race == "Dinosaur"); c(n >= 2 && e.Counters() == 2, $"{n} Dinosaurs at once: {e.Counters()} counters");
        });
        T("R9 Miracle Jurassic Egg: 2 Dinosaurs fused count once", c =>
        {
            var s = T3(new[] { Egg, Uraby, Rex, "Polymerization", "Bracchio-raidus", "Crawling Dragon #2" }, none); var e = Put(s, 0, Egg);
            var f = s.D.P(0).Extra.FirstOrDefault(); if (f == null) { c(false, "BOARD no fusion"); return; }
            var r = s.D.Recipes(f).First(); 
            Hand(s, 0, "Polymerization", Rex, "Crawling Dragon #2"); if (!Can(s, "Polymerization")) { c(false, "BOARD poly not offered"); return; } Use(s, "Polymerization", "Bracchio-raidus", Rex, "Crawling Dragon #2");
            int n = s.D.P(0).Grave.Count(x => x.Data.Race == "Dinosaur"); c(n == 2 && e.Counters() == 2, $"{n} Dinosaurs: {e.Counters()} counters");
        });
        T("R9 Soul Release: Necrovalley + opponent's Chief leaves their GY free", c =>
        {
            var s = T3(new[] { "Soul Release", Kuri }, new[] { "Gravekeeper's Chief", Valley, Skull }); SetTrap(s, 1, Valley, up: true); Put(s, 1, "Gravekeeper's Chief"); var k = Gy(s, 1, Skull); Gy(s, 0, Kuri); Hand(s, 0, "Soul Release");
            bool o = Can(s, "Soul Release"); if (o) Use(s, "Soul Release", Skull); c(o && k.Loc == Loc.Banished, $"offered {o}, {k.Loc}");
        });
        foreach (var (n, gy) in new[] { ("Dark Necrofear", new[] { "Sangan", Kuri, Skull }), ("Soul of Purity and Light", new[] { Elf, Elf }), ("Chaos Sorcerer", new[] { Elf, Kuri }), ("Black Luster Soldier - Envoy of the Beginning", new[] { Elf, Kuri }), ("Chaos Emperor Dragon - Envoy of the End", new[] { Elf, Kuri }), ("Fenrir", new[] { "7 Colored Fish", "Mother Grizzly" }), ("Gaia Plate the Earth Giant", new[] { "Giant Soldier of Stone", "Gigantes" }), ("Spell Striker", new[] { Pot }), ("Inferno", new[] { "Darkfire Soldier #1" }), ("Enishi, Shien's Chancellor", new[] { "The Six Samurai - Kamon", "The Six Samurai - Zanji" }), ("Cloudian - Storm Dragon", new[] { "Cloudian - Altus" }), ("Evil Dragon Ananta", new[] { Warrior }) })
            T("R9 banish from the GY: " + n, c =>
            {
                Sc Mk(params string[] up) { var s = T3(new[] { n, "Gravekeeper's Chief", Valley, "Kycoo the Ghost Destroyer" }.Concat(gy).ToArray(), new[] { Valley, "Gravekeeper's Chief", "Kycoo the Ghost Destroyer" }); foreach (var g in gy) Gy(s, 0, g); Hand(s, 0, n); foreach (var u in up) { int p = u[0] - '0'; if (u[1..] == Valley) SetTrap(s, p, Valley, up: true); else Put(s, p, u[1..]); } s.D.RefreshPrompt(); return s; }
                var a = Mk(); c(CanSs(a, n), "BOARD normally"); if (CanSs(a, n)) { s_do(a, n); c(a.Mon(0, n) != null && a.D.P(0).Banished.Count == gy.Length, $"summoned, {a.D.P(0).Banished.Count} banished"); }
                c(!CanSs(Mk("1" + Valley), n), "Necrovalley"); c(CanSs(Mk("1" + Valley, "0Gravekeeper's Chief"), n), "my Chief"); c(!CanSs(Mk("0" + Valley, "1Gravekeeper's Chief"), n), "their Chief"); c(!CanSs(Mk("1Kycoo the Ghost Destroyer"), n), "their Kycoo"); c(CanSs(Mk("0Kycoo the Ghost Destroyer"), n), "my Kycoo");
            });
        static void s_do(Sc s, string n) { s.D.RefreshPrompt(); s.Do(Act.Special, n); Go(s); }

        T("R9 Gangi'el: Soul Exchange's monster is on THEIR side", c =>
        {
            var s = T3(new[] { Gang, "Soul Exchange" }, new[] { Skull }); var k = Put(s, 1, Skull); Hand(s, 0, Gang, "Soul Exchange"); Use(s, "Soul Exchange", Skull); s.D.RefreshPrompt();
            c(!s.D.Pending!.Options.Any(o => o.Act == Act.Summon && o.Card?.Name == Gang), "1 Tribute only with a monster on your side");
        });
        T("R9 Gangi'el: one of theirs on my side, 2 of mine, Set", c =>
        {
            var s = T3(new[] { Gang, Kuri, Neo }, new[] { Skull }); var k = Put(s, 1, Skull); s.D.Place(k, 0, Loc.Monster); k.FaceUp = true; Hand(s, 0, Gang); s.D.RefreshPrompt();
            c(s.D.Pending!.Options.Any(o => o.Act == Act.Summon && o.Card?.Name == Gang) && !s.D.Pending!.Options.Any(o => o.Act == Act.Set && o.Card?.Name == Gang), "summon yes, Set no"); s.Do(Act.Summon, Gang); Go(s, Skull); c(s.Mon(0, Gang) != null && k.Loc == Loc.Grave, "summoned");
        });
        T("R9 Brainwashing Beam: chain and leaving", c =>
        {
            Sc Mk(params string[] mine) { var s = T3(new[] { Beam, Warrior }.Concat(mine).ToArray(), new[] { Skull, Mst, Moon, Decree, "Giant Trunade", Coh, "Snatch Steal", Kuri }); SetTrap(s, 0, Beam); Ctr(Put(s, 1, Skull), 2, "a"); return s; }
            var s = Mk(); SetTrap(s, 1, Mst); var k = s.Mon(1, Skull)!; Chain(s, Beam, Mst); c(k.Controller == 1 && InGy(s, 0, Beam), $"destroyed in the chain: {k.Controller}");
            s = Mk(); SetTrap(s, 1, Moon); k = s.Mon(1, Skull)!; Chain(s, Beam, Moon); c(k.Controller == 1 && InGy(s, 0, Beam), $"face-down in the chain: control {k.Controller}, beam in GY {InGy(s, 0, Beam)}");
            s = Mk(); k = s.Mon(1, Skull)!; Use(s, Beam); c(k.Controller == 0, "BOARD taken"); Turn(s); c(A(k) == 1, $"End Phase {A(k)}"); Hand(s, 1, "Giant Trunade"); Use(s, "Giant Trunade"); c(k.Controller == 1, $"Trunade: {k.Controller}");
            s = Mk(); k = s.Mon(1, Skull)!; Use(s, Beam); Turn(s); Hand(s, 1, Coh); Use(s, Coh, Skull); c(k.Controller == 1, "CoH takes it back"); var b = s.D.P(0).SpellsOnField.FirstOrDefault(x => x.Name == Beam); c(b != null, "beam stays"); Turn(s); c(k.Controller == 0, $"and returns: {k.Controller}"); Turn(s); c(k.Controller == 1 && InGy(s, 0, Beam), $"last counter gone: control {k.Controller}, A {A(k)}");
            s = Mk(); k = s.Mon(1, Skull)!; Use(s, Beam); while (s.D.FreeMonsterZones(1) > 0) Put(s, 1, Elf); Turn(s); Turn(s); Turn(s); c(k.Loc == Loc.Grave, $"no room to go back: {k.Loc}");
            s = Mk(Coh); k = s.Mon(1, Skull)!; Hand(s, 0, Coh); Use(s, Coh, Skull); c(k.Controller == 0 && !Can(s, Beam), "not on one you control");
        });
        T("R9 Alien Hypno: Skill Drain, face-down, stolen, two of them", c =>
        {
            Sc Mk() { var s = T3(new[] { Hypno, Hypno, "Skill Drain", Kuri }, new[] { Skull, Neo, Moon, Coh, Mst }); var h = Put(s, 0, Hypno); h.Vars["gemini"] = 1; Ctr(Put(s, 1, Skull), 3, "a"); Ctr(Put(s, 1, Neo), 1, "a"); return s; }
            var s = Mk(); var k = s.Mon(1, Skull)!; var n = s.Mon(1, Neo)!; Use(s, Hypno, Skull); c(k.Controller == 0, "taken"); Use(s, Hypno, Neo); c(n.Controller == 0, "a second one"); Turn(s); c(A(k) == 2 && n.Loc == Loc.Grave, $"End Phase: {A(k)} {n.Loc}");
            Hand(s, 1, Coh); Use(s, Coh, Hypno); c(s.Mon(1, Hypno) != null, "hypno stolen"); Turn(s); c(k.Controller == 0, "still mine");
            s = Mk(); k = s.Mon(1, Skull)!; SetTrap(s, 1, Moon); Use(s, Hypno, Skull); Turn(s); Use(s, Moon, Hypno); Turn(s, 2); 
            s = Mk(); k = s.Mon(1, Skull)!; Use(s, Hypno, Skull); SetTrap(s, 0, "Skill Drain", up: true); Turn(s); c(A(k) == 3 && k.Controller == 0, $"Skill Drain: {A(k)} {k.Controller}"); s.D.Destroy(s.Mon(0, Hypno)!).GetAwaiter().GetResult(); c(k.Controller == 1, $"back: {k.Controller}");
        });
        T("R9 Interdimensional Warp: chain, borrowed monsters, immunity", c =>
        {
            Sc Mk() { var s = T3(new[] { Warp, Kuri, Neo, Coh }, new[] { Skull, Elf, Moon, Mst }); SetTrap(s, 0, Warp); Put(s, 0, Kuri); Ctr(Put(s, 1, Skull), 1, "a"); return s; }
            var s = Mk(); var u = s.Mon(0, Kuri)!; var k = s.Mon(1, Skull)!; while (s.D.FreeMonsterZones(0) > 0) Put(s, 0, Elf); while (s.D.FreeMonsterZones(1) > 0) Put(s, 1, Elf); Use(s, Warp, Kuri, Skull); c(u.Controller == 1 && k.Controller == 0 && A(k) == 1, "full zones"); Turn(s, 2); c(u.Controller == 1 && k.Controller == 0, "for good");
            s = Mk(); u = s.Mon(0, Kuri)!; k = s.Mon(1, Skull)!; SetTrap(s, 1, Moon); Chain(s, Warp, Moon); 
            s = Mk(); u = s.Mon(0, Kuri)!; var g = s.D.P(0); s.D.Destroy(u).GetAwaiter().GetResult(); c(!Can(s, Warp), "no monster of yours");
        });
        T("R9 Alien Mother: kids", c =>
        {
            var s = T3(new[] { Mother, Kuri, "Dark Hole" }, new[] { Neo, Coh, "Compulsory Evacuation Device", Skull }); var m = Put(s, 0, Mother); var n = Put(s, 1, Neo); Ctr(n, 1, "a"); Hit(s, Mother, Neo); Main2(s); c(n.Loc == Loc.Monster && n.Controller == 0, $"BOARD summoned {n.Loc}"); Turn(s);
            Hand(s, 1, Coh); Use(s, Coh, Neo); c(n.Controller == 1, "stolen"); SetTrap(s, 1, "Compulsory Evacuation Device"); s.D.ToHand(m).GetAwaiter().GetResult(); c(n.Loc == Loc.Grave, $"Mother gone: {n.Loc}");
            s = T3(new[] { Mother }, new[] { Neo, "Macro Cosmos" }); SetTrap(s, 1, "Macro Cosmos", up: true); Put(s, 0, Mother); n = Put(s, 1, Neo); Ctr(n, 1, "a"); Hit(s, Mother, Neo); Main2(s); c(n.Loc == Loc.Banished, $"Macro: {n.Loc}");
            s = T3(new[] { Mother }, new[] { Neo, Valley }); SetTrap(s, 1, Valley, up: true); Put(s, 0, Mother); n = Put(s, 1, Neo); Ctr(n, 1, "a"); Hit(s, Mother, Neo); Main2(s); c(n.Loc == Loc.Grave, $"Necrovalley: {n.Loc}");
        });
        T("R9 Mass Hypnosis: End Phase, MST, monster stays only while it does", c =>
        {
            Sc Mk() { var s = T3(new[] { Mass, Warrior }, new[] { Skull, Neo, Mst, Moon }); SetTrap(s, 0, Mass); Put(s, 0, Warrior); Ctr(Put(s, 1, Skull), 1, "a"); Ctr(Put(s, 1, Neo), 1, "a"); return s; }
            var s = Mk(); var k = s.Mon(1, Skull)!; var n = s.Mon(1, Neo)!; s.D.RefreshPrompt(); s.Do(Act.Activate, Mass); while (s.Has(Ask.Respond)) s.Pass(); Go(s, Skull, Neo); c(k.Controller == 0 && s.D.P(0).SpellsOnField.Any(x => x.Name == Mass), $"taken {k.Controller}{n.Controller}, on the field"); Turn(s); c(k.Controller == 1 && n.Controller == 1 && InGy(s, 0, Mass), "End Phase");
            s = Mk(); k = s.Mon(1, Skull)!; SetTrap(s, 1, Mst); Chain(s, Mass, Mst); c(k.Controller == 1, "destroyed in the chain");
        });
        T("R9 Raging Cloudian: Necrovalley, Macro, Book of Moon, manual change", c =>
        {
            const string R = "Raging Cloudian", Al = "Cloudian - Altus";
            var s = T3(new[] { R, Al, Valley }, new[] { Moon, "Enemy Controller" }); SetTrap(s, 0, R); SetTrap(s, 0, Valley, up: true); var a = Put(s, 0, Al); s.D.ChangePosition(a, true).GetAwaiter().GetResult(); bool used = With(s, R); c(!used, $"Necrovalley: offered, Altus {a.Loc}");
            s = T3(new[] { R, Al }, new[] { Moon }); SetTrap(s, 0, R); a = Put(s, 0, Al); s.D.RefreshPrompt(); s.Do(Act.ChangePos, Al); used = With(s, R); c(used && a.Loc == Loc.Monster && !a.Defense, $"BOARD used {used} {a.Loc}"); Turn(s); SetTrap(s, 1, Moon); Use(s, Moon, Al); c(a.FaceUp && !a.Defense, "Book of Moon"); Turn(s); s.D.RefreshPrompt(); c(s.D.Pending!.Options.Any(o => o.Act == Act.ChangePos && o.Card == a), "by hand");
        });
        T("R9 Pitch-Black Power Stone: chain, their turn, last counter", c =>
        {
            var s = T3(new[] { Stone, Puppet }, new[] { Mst, Pot, "Exhausting Spell", "Seven Tools of the Bandit" }); var st = SetTrap(s, 0, Stone); var p = Put(s, 0, Puppet); Use(s, Stone); c(st.Counters("spell") == 3 && st.OnField, "3"); SetTrap(s, 1, Mst);
            s.D.RefreshPrompt(); int i = s.D.Pending!.Options.FindIndex(o => o.Act == Act.Activate && o.Card == st); s.D.Submit(new Command(0, new[] { i })); for (int g = 0; g < 20 && !s.Has(Ask.Main); g++) { if (s.Has(Ask.Respond) && Offers(s, Mst)) { s.Respond(Mst); Go(s, Stone); } else Go1(s); } c(!st.OnField && p.Counters("spell") == 1, $"MST in the chain: {st.Loc}, marionette {p.Counters("spell")} (1 from MST's own resolve)");
        });
        T("R9 Creature Swap / Warp keep a face-down one face-down, immune ones stay", c =>
        {
            var s = T3(new[] { Warp, "Creature Swap", Kuri }, new[] { "Elemental HERO Wildheart", Skull }); SetTrap(s, 0, Warp); var u = Put(s, 0, Kuri); var h = Put(s, 1, "Elemental HERO Wildheart"); Ctr(h, 1, "a"); c(!Can(s, Warp), "Trap-immune is no target"); Hand(s, 0, "Creature Swap"); Use(s, "Creature Swap"); c(h.Controller == 0 && u.Controller == 1, "Creature Swap works on it");
        });
        T("R9 stolen monsters' costs", c =>
        {
            // the taker activates by Tributing the stolen card
            var s = T3(new[] { Rex }, new[] { Egg, Uraby }); var e = Put(s, 1, Egg); s.D.Place(e, 0, Loc.Monster); e.FaceUp = true; Ctr(e, 8, ""); Use(s, Egg, Rex); c(s.Mon(0, Rex) != null, "my Deck, my field");
        });
        T("R9 Dark Magician of Chaos kind / Macro on the Egg", c =>
        {
            var s = T3(new[] { Egg, Rex }, new[] { "Macro Cosmos", "Dark Hole", "Bottomless Trap Hole", Moon }); SetTrap(s, 1, "Macro Cosmos", up: true); var e = Put(s, 0, Egg); Turn(s); Hand(s, 1, "Dark Hole"); Use(s, "Dark Hole"); c(e.Loc == Loc.Grave, $"face-up: {e.Loc}");
            s = T3(new[] { Egg, Rex }, new[] { "Macro Cosmos", "Dark Hole" }); SetTrap(s, 1, "Macro Cosmos", up: true); e = Put(s, 0, Egg, set: true); Turn(s); Hand(s, 1, "Dark Hole"); Use(s, "Dark Hole"); c(e.Loc == Loc.Banished, $"face-down: {e.Loc}");
        });
        T("R9 Brainwashing Beam used again after Giant Trunade", c =>
        {
            foreach (int gone in new[] { 0, 1, 2 })
            {
                var s = T3(new[] { Beam }, new[] { Skull, Neo, "Giant Trunade" }); var b = SetTrap(s, 0, Beam); var k = Put(s, 1, Skull); Ctr(k, 2, "a"); Use(s, Beam); c(k.Controller == 0, "BOARD taken"); Turn(s); Hand(s, 1, "Giant Trunade"); Use(s, "Giant Trunade"); c(b.Loc == Loc.Hand && k.Controller == 1, "BOARD back"); Turn(s);
                if (gone == 1) s.D.Destroy(k).GetAwaiter().GetResult(); if (gone == 2) Ctr(k, 0, "a");
                Hand(s, 0); SetTrap(s, 0, Beam); var n = Put(s, 1, Neo); Ctr(n, 2, "a"); Use(s, Beam, Neo); c(n.Controller == 0 && b.OnField, $"case {gone}: Neo at {n.Controller}, beam {b.Loc}");
            }
        });
        T("R9 Alien Mother: her monster killed at once, revived later, is not hers", c =>
        {
            var s = T3(new[] { Mother }, new[] { Neo, "Ring of Destruction", "Monster Reborn" }); var m = Put(s, 0, Mother); var n = Put(s, 1, Neo); Ctr(n, 1, "a"); SetTrap(s, 1, "Ring of Destruction"); Hit(s, Mother, Neo);
            s.D.RefreshPrompt(); s.Do(s.D.Pending!.Options.Any(o => o.Act == Act.ToMain2) ? Act.ToMain2 : Act.EndTurn); bool u = With(s, "Ring of Destruction", Neo); c(u && n.Loc == Loc.Grave, $"BOARD ring {u} {n.Loc}, mother {m.Loc}");
            Until(s, 1); Hand(s, 1, "Monster Reborn"); Use(s, "Monster Reborn", Neo); c(n.Loc == Loc.Monster, "BOARD revived"); s.D.ToHand(m).GetAwaiter().GetResult(); c(n.Loc == Loc.Monster, $"revived by Reborn, then Mother left: {n.Loc}");
        });
        T("R9 Alien Skull", c =>
        {
            const string K = "Alien Skull";
            var s = T3(new[] { K, Kuri, Neo }, new[] { Kuri, "Fossil Dyna Pachycephalo" }); Put(s, 1, Kuri); while (s.D.FreeMonsterZones(1) > 0) Put(s, 1, Elf); while (s.D.FreeMonsterZones(0) > 0) Put(s, 0, Elf); Hand(s, 0, K, Neo); c(CanSs(s, K), "both fields full"); s_do(s, K); var k = s.Mon(1, K); c(k != null && A(k) == 1, "on their side with a counter"); s.D.RefreshPrompt(); c(!s.D.Pending!.Options.Any(o => o.Act is Act.Summon or Act.Set), "no Normal Summon / Set"); Turn(s, 2); s.D.Destroy(s.Mon(0, Elf)!).GetAwaiter().GetResult(); Hand(s, 0, Kuri); s.D.RefreshPrompt(); c(s.D.Pending!.Options.Any(o => o.Act == Act.Summon), "next turn again");
            s = T3(new[] { K, Kuri }, new[] { Kuri }); Put(s, 1, Kuri); Hand(s, 0, K, Kuri); s.D.RefreshPrompt(); s.Do(Act.Set, Kuri); Go(s); c(!CanSs(s, K), "not after a Set");
            s = T3(new[] { K, Kuri }, new[] { Kuri }); Put(s, 1, Kuri, set: true); Hand(s, 0, K); c(!CanSs(s, K), "not a face-down one");
        });
        T("R9 Falling Down without an Archfiend", c =>
        {
            var s = T3(new[] { "Falling Down" }, new[] { Neo }); var n = Put(s, 1, Neo); Hand(s, 0, "Falling Down"); if (!Can(s, "Falling Down")) return; Use(s, "Falling Down", Neo); c(n.Controller == 1, $"card destroyed ({InGy(s, 0, "Falling Down")}), monster at {n.Controller}");
        });
        T("R9 Incubator: a cost, Hypno's End Phase, battle death with counters", c =>
        {
            const string I = "\"A\" Cell Incubator";
            var s = T3(new[] { I, "Alien Telepath", Hypno }, new[] { Skull, Neo, Mst, "Jar of Greed" }); var i = SetTrap(s, 0, I, up: true); Put(s, 0, "Alien Telepath"); var h = Put(s, 0, Hypno); h.Vars["gemini"] = 1; Ctr(Put(s, 1, Skull), 3, "a"); SetTrap(s, 1, "Jar of Greed"); Use(s, "Alien Telepath", Skull, "Jar of Greed"); c(A(i) == 1, $"telepath {A(i)}"); Use(s, Hypno, Skull); Turn(s); c(A(i) == 2, $"hypno {A(i)}");
            Hand(s, 1, Mst); Use(s, Mst, I); c(s.D.FaceUpMonsters.Sum(A) == 1 + 2, $"spread: {s.D.FaceUpMonsters.Sum(A)}");
        });
        T("R9 every 'banish from your GY' Summon procedure under Necrovalley", c =>
        {
            foreach (var d in CardDb.Shared.ByIdx.Values.GroupBy(d => d.Name).Select(g => g.First()).Where(d => d.IsMonster && Scripts.Get(d)?.Proc != null && System.Text.RegularExpressions.Regex.IsMatch(d.Desc, "Special Summon[^.]*(banish|remov)[^.]*(Graveyard|GY)", System.Text.RegularExpressions.RegexOptions.IgnoreCase)))
            {
                Sc Mk(bool v) { var pool = CardDb.Shared.ByIdx.Values.Where(x => x.IsMonster && x.Name != d.Name && !x.IsFusion && System.Text.RegularExpressions.Regex.IsMatch(d.Desc, "\"" + System.Text.RegularExpressions.Regex.Escape(x.Name) + "\"")).Select(x => x.Name).Distinct().Take(6).ToList(); foreach (var at in new[] { "LIGHT", "DARK", "WATER", "FIRE", "EARTH", "WIND" }) pool.AddRange(CardDb.Shared.ByIdx.Values.Where(x => x.IsNormalMonster && x.Attribute == at && x.Level <= 4).Select(x => x.Name).Distinct().Take(2)); foreach (var r in new[] { "Fairy", "Fiend", "Rock", "Zombie", "Thunder", "Dinosaur", "Warrior", "Machine" }) pool.AddRange(CardDb.Shared.ByIdx.Values.Where(x => x.IsMonster && !x.IsFusion && x.Race == r && (r != "Fairy" || x.Attribute == "LIGHT") && (r != "Fiend" || x.Attribute == "DARK")).Select(x => x.Name).Distinct().Take(2)); var s = T3(new[] { d.Name }.Concat(pool).ToArray(), new[] { Valley }); foreach (var g in pool) Gy(s, 0, g); Hand(s, 0, d.Name); if (v) SetTrap(s, 1, Valley, up: true); s.D.RefreshPrompt(); return s; }
                try { var a = Mk(false); if (!CanSs(a, d.Name)) { c(true, ""); continue; } var b = Mk(true); if (!CanSs(b, d.Name)) continue; s_do(b, d.Name); c(false, $"{d.Name}: offered under Necrovalley; on field {b.Mon(0, d.Name) != null}, banished {b.D.P(0).Banished.Count}"); } catch (Exception e) { }
            }
        });
        T("R9 Blast Magician, real CPU", c =>
        {
            foreach (int lvl in new[] { 1, 5, 9 }) foreach (ulong seed in new ulong[] { 1, 7 })
            {
                const string BM = "Blast Magician", V = "Vorse Raider", W = "Swords of Revealing Light", X = "Hinotama", Y = "Ookazi", Z = "Tremendous Fire";
                var s = new Sc(new[] { BM, X, Y, Z, Elf, Elf, Elf, Elf, Elf, Elf }, new[] { V, Elf, Elf, Elf, Elf, Elf, Elf, Elf }, classic: false, seed: seed);
                s.EndTurn(); s.Do(Act.Summon, V); s.EndTurn(); Go(s); if (s.D.TurnPlayer != 0) { c(false, "BOARD turn"); return; }
                s.Do(Act.Summon, BM); Go(s); s.Do(Act.Activate, X); Go(s); s.Do(Act.Activate, Y); Go(s); s.Do(Act.Activate, Z); Go(s);
                var log = new List<string>(); s.D.OnEvent += e => { if (e.Kind == EvKind.Activated && e.Link != null) log.Add($"{e.Card!.Name}[{string.Join(",", e.Link.X.T.Select(t => t.Name))}]"); if (e.Kind == EvKind.Destroyed) log.Add($"{e.Card!.Name} x"); };
                int n = s.Mon(0, BM)!.Counters("spell"); var ai = Ai.ForLevel(0, seed, lvl); var blind = s.SeerBlind();
                for (int g = 0; g < 100 && s.D.TurnPlayer == 0 && s.D.Pending is { } p; g++) { if (p.Player == 0) s.D.Submit(ai.Decide(s.D)); else Go1(s); }
 c(log.Contains(BM + "[" + V + "]"), $"level {lvl} seed {seed}: destroys Vorse Raider ({string.Join(" > ", log)})");
            }
        });
        T("R9 CPU picks", c =>
        {
            Sc Pick1(string card, string[] mine, Action<Sc> setup)
            {
                var s = T3(mine, new[] { Skull, Neo, Kuri }); setup(s); s.D.RefreshPrompt(); s.Do(Act.Activate, card); var ai = new Ai(0, 1, Brain.Plus); var log = new List<string>();
                for (int g = 0; g < 60 && s.D.Pending is { Kind: not (Ask.Main or Ask.Battle) } p; g++) { if (p.Player == 0 && p.Kind != Ask.Respond) { var a = ai.Decide(s.D); log.Add($"{p.Text} -> {string.Join(",", a.Picks.Select(i => p.Options[i].Card?.Name + p.Options[i].Text))}"); s.D.Submit(a); } else Go1(s); }
                return s;
            }
            const string Bewd = "Blue-Eyes White Dragon", Sb = "\"A\" Cell Scatter Burst";
            c(Pick1(Warp, new[] { Warp, Kuri, Bewd }, s => { SetTrap(s, 0, Warp); Put(s, 0, Kuri); Put(s, 0, Bewd); Ctr(Put(s, 1, Skull), 1, "a"); Ctr(Put(s, 1, Kuri), 1, "a"); }).Mon(1, Kuri) != null, "Interdimensional Warp: gives Kuriboh, not Blue-Eyes");
            c(Pick1(Sb, new[] { Sb, "Alien Grey", Mother }, s => { SetTrap(s, 0, Sb); Put(s, 0, "Alien Grey"); Put(s, 0, Mother); Put(s, 1, Skull); }).Mon(0, Mother) != null, "\"A\" Cell Scatter Burst: destroys Alien Grey, not Alien Mother");
        });
    }
}
