using PoC.Engine;
using Sc = PoC.Check.Scenarios.Sc;

namespace PoC.Check;

/// 3.0 expansion, patch 10: every card of the groups "Gemini", "Fusion Monsters", "Fusion helpers", "Toon", "Union" and
/// "Ritual" against its text.
static partial class LabTests
{
    static void Patch10(Action<string, Action<Action<bool, string>>> T)
    {
        const string Skull = "Summoned Skull", Kuri = "Kuriboh", Mst = "Mystical Space Typhoon", Wall = "Giant Soldier of Stone", Pot = "Pot of Greed", Off = "Offerings to the Doomed", Moon = "Book of Moon", Reborn = "Monster Reborn", Axe = "Axe Raider",
            Poly = "Polymerization", World = "Toon World", Lancer = "Gemini Lancer", Butter = "Blazewing Butterfly", Hole = "Trap Hole", Sam = "Samsara";
        string[] none = Array.Empty<string>();
        Card Up(Sc s, int p, string n) => SetTrap(s, p, n, up: true);
        void Turn(Sc s, int n = 1) { while (n-- > 0) { s.EndTurn(); Go(s); } }
        Card Extra(Sc s, int p, string n) => s.D.P(p).Extra.First(c => c.Name == n);
        // A Fusion / Ritual Monster straight onto the field, properly Summoned a turn ago
        Card Big(Sc s, int p, string n)
        {
            var c = s.D.P(p).Extra.Concat(s.D.P(p).Deck).Concat(s.D.P(p).Hand).First(k => k.Name == n);
            s.D.Place(c, p, Loc.Monster); c.FaceUp = true; c.Defense = false; c.SummonTurn = s.D.Turn - 2; s.D.Flags[$"proper{c.Uid}"] = 1; s.D.RefreshPrompt();
            return c;
        }
        bool CanSs(Sc s, string card) { s.D.RefreshPrompt(); return s.D.Pending!.Options.Any(o => o.Act == Act.Special && o.Card?.Name == card); }
        bool Fx(Sc s, string card) { s.D.RefreshPrompt(); return Acts(s, card); }

        // ------------------------------------------------------------------ Gemini
        T("P10 Blazewing Butterfly", c =>
        {
            var s = T3(new[] { Butter, Lancer, Butter }, none); Put(s, 0, Butter); Gy(s, 0, Butter); c(!Fx(s, Butter), "a Normal Monster"); Gemini(s, Butter); c(!Fx(s, Butter), "only another Blazewing Butterfly in the GY");
            Gy(s, 0, Lancer); Use(s, Butter, Lancer); var l = s.Mon(0, Lancer); c(l != null && l.IsEffectMonster() && s.Mon(0, Butter) == null, "Gemini Lancer comes with its effect"); c(l != null && s.D.Pierces(l), "and pierces");
        });
        T("P10 Gemini Lancer", c =>
        {
            foreach (bool on in new[] { false, true })
            { var s = T3(new[] { Lancer }, new[] { Kuri }); Put(s, 0, Lancer); if (on) Gemini(s, Lancer); Def(Put(s, 1, Kuri)); Hit(s, Lancer, Kuri); c(Lp(s, 1) == (on ? 8000 - 1600 : 8000), $"piercing {on}: {Lp(s, 1)}"); }
        });
        T("P10 Gemini Summoner", c =>
        {
            const string n = "Gemini Summoner", Big5 = "Gigaplant";
            var s = T3(new[] { n, Lancer, Lancer }, new[] { Skull, Skull }); Put(s, 0, n); Hand(s, 0, Lancer); Turn(s, 2);
            c(s.Mon(0, Lancer) is { Summoned: SummonKind.Normal } && Lp(s, 0) == 7500, $"from the hand ({Lp(s, 0)})");
            var f = T3(new[] { n, Lancer }, none); Put(f, 0, n); var l = Put(f, 0, Lancer); int ev = 0; f.D.OnEvent += e => { if (e.Kind == EvKind.Summoned && e.Card == l && e.Call == 1) ev++; }; Turn(f, 2); c(l.IsEffectMonster() && ev == 1, "one on the field is Gemini Summoned");
            var t = T3(new[] { n, Lancer }, none); Put(t, 0, n); Hand(t, 0, Lancer); t.EndTurn(); Go(t); t.EndTurn(); Go(t, "Set"); var set = t.Mon(0, Lancer); c(set is { FaceUp: false }, "or Set");
            var g = T3(new[] { n, Big5, Kuri }, none); Put(g, 0, n); Put(g, 0, Kuri); Hand(g, 0, Big5); Turn(g); g.EndTurn(); Go(g, Big5, Kuri); c(g.Mon(0, Big5) != null && g.Mon(0, Kuri) == null, "a Level 5+ one with its Tribute");
            var b = T3(new[] { n }, new[] { Skull, Skull }); var me = Put(b, 0, n); Turn(b); Put(b, 1, Skull); Hit(b, Skull, n); c(me.Loc == Loc.Monster && Lp(b, 0) == 7000, "the first battle"); Put(b, 1, Skull); b.D.RefreshPrompt(); b.Do(Act.Attack, Skull, n); Go(b); c(me.Loc == Loc.Grave, "not the second");
        });
        T("P10 Superalloy Beast Raptinus", c =>
        {
            const string n = "Superalloy Beast Raptinus";
            var s = T3(new[] { n, Poly, Lancer, Butter, Lancer }, new[] { Off, Lancer }); Hand(s, 0, Poly, Lancer, Butter); var l = Put(s, 0, Lancer); var o = Put(s, 1, Lancer);
            Use(s, Poly, n, Lancer, Butter); c(s.Mon(0, n) != null, "2 Gemini monsters"); var mine = s.Mon(0, Lancer) ?? o; c(mine.IsEffectMonster() && o.IsEffectMonster() && s.D.Pierces(o), "every Gemini has its effect");
            Turn(s); Hand(s, 1, Off); Use(s, Off, n); c(s.Mon(0, n) == null && !o.IsEffectMonster() && !s.D.Pierces(o), "until it leaves");
            var d = T3(new[] { n, Lancer, Lancer, Moon }, none); var a = Put(d, 0, Lancer); Gemini(d, Lancer); Big(d, 0, n); var b = Put(d, 0, Lancer); Hand(d, 0, Moon); Use(d, Moon, n); c(a.IsEffectMonster() && !b.IsEffectMonster(), "a Gemini Summoned one keeps it");
        });
        T("P10 Toon Gemini Elf, Toon Goblin Attack Force, Toon Cannon Soldier: Toon rules", c =>
        {
            foreach (var n in new[] { "Toon Gemini Elf", "Toon Goblin Attack Force", "Toon Cannon Soldier" })
            {
                var s = T3(new[] { n, World }, new[] { Kuri, "Toon Gemini Elf", Mst }); Hand(s, 0, n); s.D.RefreshPrompt(); s.Do(Act.Summon, n); Go(s); c(!CanHit(s, n), $"{n}: not the turn it is Summoned, but Summoned without Toon World");
                var t = T3(new[] { n, World }, new[] { Kuri, "Toon Gemini Elf", Mst }); Put(t, 0, n); Put(t, 1, Kuri); c(!CanDirect(t, n), $"{n}: no Toon World");
                t = T3(new[] { n, World }, new[] { Kuri, "Toon Gemini Elf", Mst }); Put(t, 0, n); Up(t, 0, World); Put(t, 1, Kuri); c(CanDirect(t, n), $"{n}: direct");
                t = T3(new[] { n, World }, new[] { Kuri, "Toon Gemini Elf", Mst }); Put(t, 0, n); Up(t, 0, World); Put(t, 1, Kuri); Put(t, 1, "Toon Gemini Elf"); c(!CanDirect(t, n) && CanStrike(t, n, Kuri), $"{n}: they have a Toon: no direct attack, any target");
                t = T3(new[] { n, World }, new[] { Mst }); var m = Put(t, 0, n); Up(t, 0, World); Turn(t); Hand(t, 1, Mst); Use(t, Mst, World); c(m.Loc == Loc.Grave, $"{n}: destroyed with Toon World");
            }
            var d = T3(new[] { "Toon Gemini Elf" }, new[] { Kuri, Kuri }); Put(d, 0, "Toon Gemini Elf"); Hand(d, 1, Kuri, Kuri); Direct(d, "Toon Gemini Elf"); c(HandN(d, 1) == 1, "Elf: 1 random discard");
        });
        T("P10 Toon Dark Magician Girl still has to attack a Toon", c =>
        {
            const string n = "Toon Dark Magician Girl"; var t = T3(new[] { n, World }, new[] { Kuri, "Toon Gemini Elf" }); Put(t, 0, n); Up(t, 0, World); Put(t, 1, Kuri); Put(t, 1, "Toon Gemini Elf"); c(!CanStrike(t, n, Kuri) && CanStrike(t, n, "Toon Gemini Elf"), "her text says so");
        });
        T("P10 Toon Goblin Attack Force, Toon Cannon Soldier", c =>
        {
            const string g = "Toon Goblin Attack Force", k = "Toon Cannon Soldier";
            var s = T3(new[] { g }, none); var m = Put(s, 0, g); Direct(s, g); s = Main2(s); c(m.Defense, "Defense at the end of the Battle Phase"); Turn(s, 2); s.D.RefreshPrompt(); c(!s.D.Pending!.Options.Any(o => o.Act == Act.ChangePos), "locked next turn"); Turn(s, 2); s.D.RefreshPrompt(); c(s.D.Pending!.Options.Any(o => o.Act == Act.ChangePos), "then free");
            var t = T3(new[] { k, Kuri }, none); Put(t, 0, k); Put(t, 0, Kuri); Use(t, k, Kuri); c(Lp(t, 1) == 7500 && Fx(t, k), "500, as often as you like"); Use(t, k, k); c(Lp(t, 1) == 7000 && t.Mon(0, k) == null, "itself too");
        });
        T("P10 Toon Defense", c =>
        {
            const string n = "Toon Defense", e = "Toon Gemini Elf";
            var s = T3(new[] { n, e }, new[] { Skull }); Up(s, 0, n); var m = Put(s, 0, e); Turn(s); Put(s, 1, Skull); Hit(s, Skull, e); c(m.Loc == Loc.Monster && Lp(s, 0) == 5500, $"a direct attack ({Lp(s, 0)})");
            var t = T3(new[] { n, Axe }, new[] { Skull }); Up(t, 0, n); m = Put(t, 0, Axe); Turn(t); Put(t, 1, Skull); Hit(t, Skull, Axe); c(m.Loc == Loc.Grave, "not a Toon");
        });

        // ------------------------------------------------------------------ Fusion helpers
        T("P10 The Dark / Earth / Light - Hex-Sealed Fusion", c =>
        {
            const string D = "The Dark - Hex-Sealed Fusion", E = "The Earth - Hex-Sealed Fusion", L = "The Light - Hex-Sealed Fusion", Twin = "Cyber Twin Dragon", Cy = "Cyber Dragon";
            var s = T3(new[] { D, "Sangan", "Sanwitch" }, none); Put(s, 0, D); c(!Fx(s, D), "alone"); Put(s, 0, "Sangan"); Use(s, D, "Sanwitch"); c(s.Mon(0, "Sanwitch") is { Summoned: SummonKind.Special } && s.D.P(0).Grave.Count == 2, "Sanwitch, not a Fusion Summon");
            var w = T3(new[] { D, "Witch of the Black Forest", "Sangan", "Sanwitch" }, none); Put(w, 0, D); Put(w, 0, "Sangan"); Put(w, 0, "Witch of the Black Forest"); Use(w, D, "Sanwitch", "Witch of the Black Forest"); c(w.Mon(0, "Sangan") != null && w.Mon(0, "Sanwitch") != null, "you choose which material");
            var l = T3(new[] { L, Cy, Twin }, none); Put(l, 0, L); Put(l, 0, Cy); Use(l, L, Twin); c(l.Mon(0, Twin) != null, "LIGHT: Cyber Twin Dragon");
            var e = T3(new[] { E, "Robolady", "Super Robolady", "Elemental HERO Ocean", "Elemental HERO Terra Firma" }, none); Put(e, 0, E); Put(e, 0, "Elemental HERO Ocean"); c(!Fx(e, E), "not one that must be Fusion Summoned"); Put(e, 0, "Robolady"); Use(e, E, "Super Robolady"); c(e.Mon(0, "Super Robolady") != null, "EARTH");
            var p = T3(new[] { D, "Sangan", "Sanwitch", Poly }, none); Hand(p, 0, Poly, D, "Sangan"); Use(p, Poly, "Sanwitch"); c(p.Mon(0, "Sanwitch") is { Summoned: SummonKind.Fusion }, "as a substitute with Polymerization");
            var x = NoSpecial(T3(new[] { D, "Sangan", "Sanwitch" }, none)); Put(x, 0, D); Put(x, 0, "Sangan"); c(!Fx(x, D), "not when you can't Special Summon");
        });
        T("P10 \"only with the above Fusion Materials\": no substitute", c =>
        {
            foreach (var (f, a, b, sub) in new[] { ("Dark Balter the Terrible", "Possessed Dark Soul", "Frontier Wiseman", "The Dark - Hex-Sealed Fusion"), ("Ryu Senshi", "Warrior Dai Grepher", "Spirit Ryu", "Goddess with the Third Eye"), ("Fiend Skull Dragon", "Cave Dragon", "Lesser Fiend", "Beastking of the Swamps"), ("Cyber Twin Dragon", "Cyber Dragon", "Cyber Dragon", "The Light - Hex-Sealed Fusion"), ("Dark Magician Girl the Dragon Knight", "Dark Magician Girl", "Luster Dragon", "The Dark - Hex-Sealed Fusion"), ("Rainbow Neos", "Elemental HERO Neos", "Rainbow Dragon", "The Light - Hex-Sealed Fusion") })
            {
                var s = T3(new[] { f, a, b, sub, Poly }, none); Hand(s, 0, Poly, sub, f.StartsWith("Dark Magician") || f == "Rainbow Neos" ? b : a); c(!Fx(s, Poly), $"{f} with {sub}");
                Hand(s, 0, Poly, a, b); Use(s, Poly, f, a, b); c(s.Mon(0, f) != null, $"{f} with its materials");
            }
        });

        // ------------------------------------------------------------------ Fusion monsters
        T("P10 Dark Balter the Terrible", c =>
        {
            const string n = "Dark Balter the Terrible";
            var s = T3(new[] { n }, new[] { Pot, "Sangan" }); Big(s, 0, n); Turn(s); Hand(s, 1, Pot); Use(s, Pot); c(HandN(s, 1) == 0 && Lp(s, 0) == 7000, $"Pot of Greed negated for 1000 ({Lp(s, 0)})");
            var t = T3(new[] { n }, new[] { "Sangan", Kuri }); Big(t, 0, n); Put(t, 1, "Sangan"); Hit(t, n, "Sangan"); c(HandN(t, 1) == 0, "the effect of a monster it destroys");
        });
        T("P10 Dark Blade the Dragon Knight", c =>
        {
            const string n = "Dark Blade the Dragon Knight"; var s = T3(new[] { n }, new[] { Kuri, Axe, Skull, Wall, Pot }); Big(s, 0, n); foreach (var g in new[] { Kuri, Axe, Skull, Wall, Pot }) Gy(s, 1, g);
            ToBattle(s); s.Do(Act.Attack, n); Go(s, Kuri, Axe, Skull); c(s.D.P(1).Banished.Count == 3 && s.D.P(1).Grave.Count == 2, $"3 of 4 monsters ({s.D.P(1).Banished.Count})");
            var v = T3(new[] { n, "Necrovalley" }, new[] { Kuri }); Big(v, 0, n); Up(v, 0, "Necrovalley"); Gy(v, 1, Kuri); Direct(v, n, Kuri); c(InGy(v, 1, Kuri), "Necrovalley");
        });
        T("P10 Elemental HERO Inferno, Elemental HERO Terra Firma", c =>
        {
            const string I = "Elemental HERO Inferno", F = "Elemental HERO Terra Firma", Oc = "Elemental HERO Ocean";
            var s = T3(new[] { I }, new[] { Lancer, Axe }); var i = Big(s, 0, I); Put(s, 1, Lancer); Hit(s, I, Lancer); c(Lp(s, 1) == 8000 - 1500 && s.D.Atk(i) == 2300, $"3300 against WATER ({Lp(s, 1)})");
            s = T3(new[] { I, Reborn, Poly, "Elemental HERO Heat", "Elemental HERO Lady Heat" }, new[] { Axe }); Hand(s, 0, Poly, "Elemental HERO Heat", "Elemental HERO Lady Heat"); Use(s, Poly, I); c(s.Mon(0, I) != null, "Fusion Summon"); 
            var t = T3(new[] { F, Oc, Oc, Reborn, Kuri }, none); var f = Big(t, 0, F); Put(t, 0, Kuri); c(!Fx(t, F), "no HERO"); Put(t, 0, Oc); Use(t, F, Oc); c(t.D.Atk(f) == 4000, $"+1500 ({t.D.Atk(f)})"); Turn(t); c(t.D.Atk(f) == 2500, "until the End Phase");
            var r = T3(new[] { F, Reborn }, none); var e = Extra(r, 0, F); r.D.P(0).Extra.Remove(e); e.Loc = Loc.Grave; r.D.P(0).Grave.Add(e); Hand(r, 0, Reborn); c(!Fx(r, Reborn), "no other way");
        });
        T("P10 Fiend Skull Dragon", c =>
        {
            const string n = "Fiend Skull Dragon", Bug = "Man-Eater Bug";
            var s = T3(new[] { n, Axe }, new[] { Bug }); var f = Big(s, 0, n); Put(s, 1, Bug, set: true); Hit(s, n, Bug, n); c(f.Loc == Loc.Monster, "a Flip monster it destroys");
            s = T3(new[] { n, Axe }, new[] { Bug }); f = Big(s, 0, n); Put(s, 0, Axe); Put(s, 1, Bug, set: true); Hit(s, Axe, Bug, n); c(f.Loc == Loc.Monster, "one another monster destroys");
            var t = T3(new[] { n }, new[] { "Raigeki Break", Pot }); f = Big(t, 0, n); Turn(t); var rb = SetTrap(t, 1, "Raigeki Break"); Hand(t, 1, Pot); Use(t, "Raigeki Break", n, Pot); c(f.Loc == Loc.Monster && rb.Loc == Loc.Grave, "a Trap that targets it");
            c(f.In("Archfiend"), "an Archfiend card");
        });
        T("P10 Gatling Dragon", c =>
        {
            const string n = "Gatling Dragon"; var seen = new HashSet<int>();
            for (ulong seed = 1; seed < 40 && seen.Count < 4; seed++)
            {
                var s = T3(new[] { n }, new[] { Kuri, Axe, Wall }, seed); int heads = 0; s.D.OnEvent += e => { if (e.Kind == EvKind.Coin) heads += e.Arg == 1 || e.Amount == 1 ? 1 : 0; }; Big(s, 0, n); Put(s, 1, Kuri); Put(s, 1, Axe); Put(s, 1, Wall);
                Use(s, n, Kuri, Axe, Wall); int dead = 4 - s.D.AllMonsters.Count(); seen.Add(dead); c(!Fx(s, n), "once per turn"); 
            }
            c(seen.Count == 4, $"0 to 3 monsters ({string.Join(",", seen)})");
        });
        T("P10 Reaper on the Nightmare", c =>
        {
            const string n = "Reaper on the Nightmare";
            var s = T3(new[] { n }, new[] { Skull, Kuri, Kuri }); var r = Big(s, 0, n); Put(s, 1, Skull); Hand(s, 1, Kuri, Kuri); c(CanDirect(s, n), "direct"); Direct(s, n); c(Lp(s, 1) == 7200 && HandN(s, 1) == 1, "random discard");
            s = T3(new[] { n }, new[] { Skull }); r = Big(s, 0, n); Turn(s); Put(s, 1, Skull); Hit(s, Skull, n); c(r.Loc == Loc.Monster, "not destroyed by battle");
            var t = T3(new[] { n }, new[] { "Shrink", "Rush Recklessly" }); r = Big(t, 0, n); Turn(t); Hand(t, 1, "Rush Recklessly"); bool grew = false; t.D.OnEvent += e => { if (e.Kind == EvKind.Resolved && t.D.Atk(r) == 1500) grew = true; }; Use(t, "Rush Recklessly", n); c(r.Loc == Loc.Grave && grew, "destroyed after the effect resolves");
        });
        T("P10 Ryu Senshi", c =>
        {
            const string n = "Ryu Senshi", J = "Jar of Greed";
            var s = T3(new[] { n }, new[] { J, Kuri }); Big(s, 0, n); Turn(s); Hand(s, 1, none); SetTrap(s, 1, J); s.D.RefreshPrompt(); s.Do(Act.Activate, J); int h = HandN(s, 1); c(With(s, n) && HandN(s, 1) == h && Lp(s, 0) == 7000, $"Jar of Greed negated ({Lp(s, 0)})");
            var t = T3(new[] { n }, new[] { Off }); var r = Big(t, 0, n); Turn(t); Hand(t, 1, Off); Use(t, Off, n); c(r.Loc == Loc.Monster, "a Spell that targets it");
        });
        T("P10 Sanwitch, XZ-Tank Cannon, YZ-Tank Dragon", c =>
        {
            const string X = "X-Head Cannon", Y = "Y-Dragon Head", Z = "Z-Metal Tank", XZ = "XZ-Tank Cannon", YZ = "YZ-Tank Dragon";
            var w = T3(new[] { "Sanwitch", "Sangan", "Witch of the Black Forest", Poly }, none); Hand(w, 0, Poly, "Sangan", "Witch of the Black Forest"); Use(w, Poly, "Sanwitch"); c(w.Mon(0, "Sanwitch") != null, "Sanwitch");
            var s = T3(new[] { X, Z, XZ, Kuri, Reborn }, new[] { Mst, Wall }); Put(s, 0, X); c(!CanSs(s, XZ), "one part"); Put(s, 0, Z); s.D.RefreshPrompt(); s.Do(Act.Special, XZ); Go(s); var m = s.Mon(0, XZ); c(m != null && s.D.P(0).Banished.Count == 2, "XZ: parts banished");
            Hand(s, 0, Kuri); Put(s, 1, Wall, set: true); c(!Fx(s, XZ), "no Set Spell/Trap"); var g = SetTrap(s, 1, Mst); Use(s, XZ, Mst); c(g.Loc == Loc.Grave && HandN(s, 0) == 0, "destroyed for a discard");
            var t = T3(new[] { Y, Z, YZ, Kuri }, new[] { Mst, Wall }); Put(t, 0, Y); Put(t, 0, Z); t.D.RefreshPrompt(); t.Do(Act.Special, YZ); Go(t); Hand(t, 0, Kuri); SetTrap(t, 1, Mst); c(!Fx(t, YZ), "no face-down monster"); var k = Put(t, 1, Wall, set: true); Use(t, YZ, Wall); c(k.Loc == Loc.Grave, "YZ: a face-down monster");
        });
        T("P10 Super Robolady", c =>
        {
            const string L = "Super Robolady", Y = "Super Roboyarou";
            var s = T3(new[] { L, Y }, new[] { Wall }); var l = Big(s, 0, L); l.SummonTurn = s.D.Turn; c(!Fx(s, L), "not the turn it is Special Summoned"); l.SummonTurn = s.D.Turn - 2; Use(s, L); c(s.Mon(0, Y) != null && s.D.P(0).Extra.Contains(l) && !Fx(s, Y), "changed, not back the same turn");
            var t = T3(new[] { L }, none); l = Big(t, 0, L); Direct(t, L); c(Lp(t, 1) == 8000 - 2200 && t.D.Atk(l) == 1200, $"+1000 on a direct attack ({Lp(t, 1)})");
            var u = T3(new[] { L }, new[] { Kuri }); Big(u, 0, L); Put(u, 1, Kuri); Hit(u, L, Kuri); c(Lp(u, 1) == 8000 - 900, $"not against a monster ({Lp(u, 1)})");
        });

        // ------------------------------------------------------------------ Union
        foreach (var (n, host, atk, def) in new[] { ("Koitsu", "Aitsu", 3000, 0), ("Burning Beast", "Freezing Beast", 0, 0), ("Freezing Beast", "Burning Beast", 0, 0), ("Des Dendle", "Vampiric Orchis", 0, 0), ("Zombie Tiger", "Decayed Commander", 500, 500), ("Protective Soul Ailin", "Indomitable Fighter Lei Lei", 0, 0), ("Doitsu", "Soitsu", 2500, 0) })
            T($"P10 {n}: Union", c =>
            {
                var s = T3(new[] { n, host, Axe }, new[] { "Blue-Eyes White Dragon" }); var u = Put(s, 0, n); Put(s, 0, Axe); c(!Fx(s, n), "only its host"); var h = Put(s, 0, host); int a = s.D.Atk(h), d = s.D.Def(h);
                Use(s, n, host); c(u.EquippedTo == h && Stat(s, h, a + atk, d + def), $"equipped {s.D.Atk(h)}/{s.D.Def(h)}"); c(!Fx(s, n) || n == "Protective Soul Ailin", "once per turn");
                Turn(s, 2); s.D.RefreshPrompt(); s.Do(Act.Activate, n); Go(s, "Unequip (Union)"); c(u is { Loc: Loc.Monster, Defense: false } || n == "Protective Soul Ailin", "back as a monster");
                var t = T3(new[] { n, host }, new[] { "Blue-Eyes White Dragon" }); u = Put(t, 0, n); h = Put(t, 0, host); Use(t, n, host); if (n is "Koitsu") return; Turn(t); Put(t, 1, "Blue-Eyes White Dragon"); h.Defense = false; Hit(t, "Blue-Eyes White Dragon", host); c(u.Loc == Loc.Grave && h.Loc == Loc.Monster, "destroyed instead");
                var x = T3(new[] { n, host }, none); u = Put(x, 0, n); Put(x, 0, host); Use(x, n, host); Turn(x, 2); NoSpecial(x); c(!Fx(x, n) || n == "Protective Soul Ailin", "can't unequip when you can't Special Summon");
            });
        T("P10 Koitsu, Burning Beast, Freezing Beast, Des Dendle, Zombie Tiger, Protective Soul Ailin: equipped", c =>
        {
            Sc Eq(string n, string host, string[] mine, string[] theirs) { var s = T3(new[] { n, host }.Concat(mine).ToArray(), theirs); Put(s, 0, n); Put(s, 0, host); Use(s, n, host); return s; }
            var k = Eq("Koitsu", "Aitsu", none, new[] { Kuri }); Def(Put(k, 1, Kuri)); Hit(k, "Aitsu", Kuri); c(Lp(k, 1) < 8000, "Koitsu: piercing");
            foreach (var (n, h, up) in new[] { ("Burning Beast", "Freezing Beast", true), ("Freezing Beast", "Burning Beast", false) })
            { var b = Eq(n, h, none, new[] { Mst, Sam }); var f = SetTrap(b, 1, up ? Sam : Mst, up); var o = SetTrap(b, 1, up ? Mst : Sam, !up); Direct(b, h, f.Name); c(f.Loc == Loc.Grave && o.Loc == Loc.Spell, $"{n}: 1 face-{(up ? "up" : "down")} Spell/Trap"); }
            var self = Eq("Burning Beast", "Freezing Beast", none, none); Direct(self, "Freezing Beast"); c(InGy(self, 0, "Burning Beast"), "Burning Beast: the only face-up one is itself");
            var d = Eq("Des Dendle", "Vampiric Orchis", none, new[] { Kuri }); Put(d, 1, Kuri); Hit(d, "Vampiric Orchis", Kuri); c(d.Mon(0, "Wicked Plant Token") is { } tok && Stat(d, tok, 800, 800), "Des Dendle: a Token");
            var z = Eq("Zombie Tiger", "Decayed Commander", none, new[] { Kuri, Axe }); Put(z, 1, Kuri); Hand(z, 1, Axe); Hit(z, "Decayed Commander", Kuri); c(HandN(z, 1) == 0, "Zombie Tiger: discard");
            var a = Eq("Protective Soul Ailin", "Indomitable Fighter Lei Lei", none, none); var lei = a.Mon(0, "Indomitable Fighter Lei Lei")!; Use(a, "Protective Soul Ailin"); c(lei.Defense && !Fx(a, "Protective Soul Ailin"), "Ailin: position, once per turn");
        });
        T("P10 Union Rider", c =>
        {
            const string n = "Union Rider", b = "Burning Beast";
            var s = T3(new[] { n, n }, new[] { b, Axe, "Black Pendant", Mst }); Put(s, 0, n); Put(s, 1, Axe); c(!Fx(s, n), "no Union"); var u = Put(s, 1, b); u.TempAtk = 500; Use(s, n, b);
            c(u is { Loc: Loc.Spell, Controller: 0 } && u.EquippedTo?.Name == n && u.TempAtk == 0, "taken and equipped"); c(!Fx(s, n) && !Fx(s, b), "up to 1, and it can't unequip"); Turn(s); Hand(s, 1, Mst); Use(s, Mst, b); c(InGy(s, 1, b), "to its owner's GY");
            var t = T3(new[] { n }, new[] { b }); Put(t, 0, n); u = Put(t, 1, b); t.D.Linger(int.MaxValue, (q, x, p) => q == Q.ChangeControl && x == u); c(!Fx(t, n), "not one whose control can't change");
        });
        T("P10 Brain Jacker", c =>
        {
            const string n = "Brain Jacker";
            var s = T3(new[] { n }, new[] { Skull, Mst }); var sk = Put(s, 1, Skull); var j = FlipIt(s, n, Skull); c(j is { Loc: Loc.Spell } && j.EquippedTo == sk && sk.Controller == 0, "equipped, control taken"); Turn(s); c(Lp(s, 1) == 8500, $"they gain 500 ({Lp(s, 1)})"); Hand(s, 1, Mst); Use(s, Mst, n); c(sk.Controller == 1, "given back");
            var t = T3(new[] { n }, new[] { Skull, Axe }); j = Put(t, 0, n, set: true); Turn(t); sk = Put(t, 1, Skull); Hit(t, Skull, n, Skull); c(j.Loc == Loc.Grave && sk.Controller == 1, "destroyed by the attack: nothing to equip");
        });
        T("P10 Adhesive Explosive", c =>
        {
            const string n = "Adhesive Explosive";
            var s = T3(new[] { n }, new[] { Skull }); var a = Put(s, 0, n, set: true); Turn(s); var sk = Put(s, 1, Skull); Hit(s, Skull, n); c(a.Loc == Loc.Spell && a.EquippedTo == sk && Lp(s, 0) == 8000, "equipped before damage calculation"); Turn(s); c(sk.Loc == Loc.Monster, "not in your Standby Phase"); Turn(s); c(sk.Loc == Loc.Grave && a.Loc == Loc.Grave, "destroyed in their next one");
            var t = T3(new[] { n }, new[] { Skull }); a = Put(t, 0, n); a.Defense = true; Turn(t); Put(t, 1, Skull); Hit(t, Skull, n); c(a.Loc == Loc.Grave, "face-up: nothing");
        });

        // ------------------------------------------------------------------ Ritual
        const string Zorc = "Dark Master - Zorc", Flame = "Legendary Flame Lord", Resh = "Reshef the Dark Being", Dor = "Elemental Mistress Doriado", Ruin = "Ruin, Queen of Oblivion", Cu = "Cú Chulainn the Awakened", Chaos = "Magician of Black Chaos";
        foreach (var (spell, m) in new[] { ("Contract with the Dark Master", Zorc), ("Incandescent Ordeal", Flame), ("Final Ritual of the Ancients", Resh), ("Doriado's Blessing", Dor), ("Emblem of the Awakening", Cu), ("Black Magic Ritual", Chaos), ("End of the World", Ruin) })
            T($"P10 {spell}", c =>
            {
                var s = T3(new[] { spell, m, Skull, "Dark Magician", Kuri, Axe, Kuri, Kuri, Kuri, Kuri }, none); Hand(s, 0, spell, m, Kuri); c(!Fx(s, spell), "too few Levels"); Hand(s, 0, spell, m, Skull, "Dark Magician"); 
                if (spell == "End of the World") { var e1 = T3(new[] { spell, m, Axe, "Luster Dragon" }, none); Hand(e1, 0, spell, m, Axe, "Luster Dragon"); Use(e1, spell, m); c(e1.Mon(0, m) is { Summoned: SummonKind.Ritual }, "Ruin"); return; }
                Use(s, spell, m, Skull); c(s.Mon(0, m) is { Summoned: SummonKind.Ritual }, "Ritual Summoned");
                var f = T3(new[] { spell, m, Skull, "Dark Magician", Kuri, Kuri, Kuri, Kuri, Kuri }, none); Hand(f, 0, spell, m, Skull, "Dark Magician"); for (int i = 0; i < 5; i++) Put(f, 0, Kuri); Use(f, spell, m, "Dark Magician", Skull); c(f.Mon(0, m) != null, "with every Monster Zone full, one Tribute comes from the field");
            });
        T("P10 Contract with the Abyss, Earth Chant, Advanced Ritual Art", c =>
        {
            const string A = "Contract with the Abyss", E = "Earth Chant", V = "Advanced Ritual Art", Relq = "Relinquished", Low = "Hungry Burger";
            var s = T3(new[] { A, Zorc, "Luster Dragon", Axe, Skull, "Dark Magician", Flame }, none); Hand(s, 0, A, Zorc, "Dark Magician"); c(!Fx(s, A), "7 is not 8"); Hand(s, 0, A, Flame, "Dark Magician"); c(!Fx(s, A), "not DARK"); Hand(s, 0, A, Zorc, "Luster Dragon", Axe); Use(s, A, Zorc); c(s.Mon(0, Zorc) != null, "Zorc with exactly 8");
            var v = T3(new[] { V, Zorc, "Luster Dragon", Axe, Skull }, none); Hand(v, 0, V, Zorc); Use(v, V, Zorc); c(v.Mon(0, Zorc) != null && v.D.P(0).Grave.Where(x => x.Data.IsMonster).Sum(x => x.Data.Level) == 8, "Zorc with Normal Monsters from the Deck");
            var n = T3(new[] { V, Zorc, "Luster Dragon" }, none); Hand(n, 0, V, Zorc); NoSpecial(n); c(!Fx(n, V), "not when you can't Special Summon");
        });
        T("P10 Ritual Monsters: other Summons", c =>
        {
            foreach (var m in new[] { Zorc, Flame, Resh })
            {
                var s = T3(new[] { m, Reborn }, none); var r = Gy(s, 0, m); Hand(s, 0, Reborn); c(!Fx(s, Reborn), $"{m}: never Ritual Summoned"); s.D.Flags[$"proper{r.Uid}"] = 1; Use(s, Reborn, m); c(s.Mon(0, m) != null, $"{m}: revived once properly Summoned");
            }
        });
        T("P10 Cú Chulainn the Awakened", c =>
        {
            var s = T3(new[] { Cu, Axe, Axe, Kuri }, none); var m = Big(s, 0, Cu); Gy(s, 0, Kuri); c(!Fx(s, Cu), "a Normal Monster"); Gy(s, 0, Axe); Use(s, Cu, Axe); c(s.D.Atk(m) == 2200 && s.D.P(0).Banished.Count == 1, $"+1700 ({s.D.Atk(m)})"); Gy(s, 0, Axe); c(!Fx(s, Cu), "once per turn"); Turn(s); c(s.D.Atk(m) == 2200, "their turn"); Turn(s); c(s.D.Atk(m) == 500, "until your next Standby Phase");
            var v = T3(new[] { Cu, Axe, "Necrovalley" }, none); Big(v, 0, Cu); Gy(v, 0, Axe); Up(v, 0, "Necrovalley"); c(!Fx(v, Cu), "Necrovalley");
        });
        T("P10 Dark Master - Zorc", c =>
        {
            var seen = new HashSet<string>();
            for (ulong seed = 1; seed < 40 && seen.Count < 3; seed++)
            {
                var s = T3(new[] { Zorc, Wall }, new[] { Kuri, Axe }, seed); var d = new List<int>(); Dice(s, d); Big(s, 0, Zorc); Put(s, 0, Wall); Put(s, 1, Kuri); Put(s, 1, Axe); Use(s, Zorc, Axe); int a = s.D.P(0).MonstersOnField.Count(), b = s.D.P(1).MonstersOnField.Count();
                c(d.Count == 1 && (d[0] <= 2 ? (a, b) == (2, 0) : d[0] <= 5 ? (a, b) == (2, 1) : (a, b) == (0, 2)), $"roll {d[0]}: {a}/{b}"); seen.Add(d[0] <= 2 ? "low" : d[0] <= 5 ? "mid" : "six"); if (a > 0) c(!Fx(s, Zorc), "once per turn");
            }
            c(seen.Count == 3, "every result seen");
        });
        T("P10 Elemental Mistress Doriado", c =>
        {
            var s = T3(new[] { Dor, "Umi", "Molten Destruction", "Gaia Power" }, none); var m = Big(s, 0, Dor); c(new[] { "LIGHT", "WIND", "WATER", "FIRE", "EARTH" }.All(a => s.D.IsAttr(m, a)) && !s.D.IsAttr(m, "DARK"), "5 Attributes"); Up(s, 0, "Molten Destruction"); c(s.D.Atk(m) == 1700, $"Molten Destruction ({s.D.Atk(m)})");
            var g = T3(new[] { Dor }, new[] { "Aussa the Earth Charmer" }); m = Big(g, 0, Dor); Put(g, 1, "Aussa the Earth Charmer", set: true); g.EndTurn(); Go(g); g.D.RefreshPrompt(); g.Do(Act.FlipSummon, "Aussa the Earth Charmer"); Go(g, Dor); c(m.Controller == 1, "Aussa takes it as an EARTH monster");
        });
        T("P10 Legendary Flame Lord", c =>
        {
            var s = T3(new[] { Flame, Pot, Pot, Pot, Kuri }, new[] { Skull, Axe }); var f = Big(s, 0, Flame); c(!Fx(s, Flame), "no counter");
            for (int i = 0; i < 3; i++) { Hand(s, 0, Pot); Use(s, Pot); }
            Hand(s, 0, none); Put(s, 1, Skull); Put(s, 0, Kuri); c(Fx(s, Flame), "3 counters"); Use(s, Flame); c(s.Mon(1, Skull) == null && s.Mon(0, Kuri) == null && f.Loc == Loc.Monster, "every other monster");
        });
        T("P10 Reshef the Dark Being", c =>
        {
            var s = T3(new[] { Resh, Pot, Kuri }, new[] { Skull }); Big(s, 0, Resh); var sk = Put(s, 1, Skull); Hand(s, 0, Kuri); c(!Fx(s, Resh), "no Spell"); Hand(s, 0, Pot, Kuri); Use(s, Resh, Skull); c(sk.Controller == 0 && InGy(s, 0, Pot), "taken for a Spell"); Turn(s); c(sk.Controller == 1, "until the end of the turn");
        });
        T("P10 Ruin, Queen of Oblivion", c =>
        {
            var s = T3(new[] { Ruin }, new[] { Kuri, Axe, Wall }); Big(s, 0, Ruin); Put(s, 1, Kuri); Put(s, 1, Axe); Put(s, 1, Wall); Hit(s, Ruin, Kuri); c(CanHit(s, Ruin), "a second attack"); s.Do(Act.Attack, Ruin, Axe); Go(s); c(!CanHit(s, Ruin), "not a third");
            var d = T3(new[] { Ruin }, none); Big(d, 0, Ruin); Direct(d, Ruin); c(!CanHit(d, Ruin), "only after destroying a monster");
        });
        T("P10 Ritual Foregone, Ritual Sealing", c =>
        {
            const string F = "Ritual Foregone", L = "Ritual Sealing";
            var s = T3(new[] { F, F, Zorc, Kuri, Resh }, none); Hand(s, 0, F, Kuri); c(!Fx(s, F), "no Ritual Monster"); Hand(s, 0, F, F, Zorc, Resh); Use(s, F, Zorc); var z = s.Mon(0, Zorc); c(z != null && Lp(s, 0) == 7000 && !Fx(s, F), "once per turn"); c(!CanHit(s, Zorc), "can't attack"); Turn(s); c(InGy(s, 0, Zorc), "destroyed in the End Phase");
            var n = NoSpecial(T3(new[] { F, Zorc }, none)); Hand(n, 0, F, Zorc); c(!Fx(n, F), "not when you can't Special Summon");
            var t = T3(new[] { L, Skull }, new[] { Zorc }); SetTrap(t, 0, L); Put(t, 0, Skull); c(!Fx(t, L), "no Ritual Monster"); z = Big(t, 1, Zorc); Use(t, L, Zorc); c(z.Loc == Loc.Grave, "destroyed");
        });
        T("P10 Ritual Raven", c =>
        {
            const string R = "Ritual Raven", K = "Contract with the Dark Master";
            var s = T3(new[] { K, Zorc, R, Kuri, Kuri, Kuri, Kuri, Kuri }, none); Hand(s, 0, K, Zorc, R); Use(s, K, Zorc); c(s.Mon(0, Zorc) != null && InGy(s, 0, R), "alone, the entire Tribute");
            var f = T3(new[] { K, Zorc, R, Kuri, Kuri, Kuri, Kuri, Kuri }, none); Hand(f, 0, K, Zorc, R); for (int i = 0; i < 5; i++) Put(f, 0, Kuri); c(!Fx(f, K), "in the hand with every zone full: no room");
            var l = T3(new[] { "Final Ritual of the Ancients", Resh, R }, none); Hand(l, 0, "Final Ritual of the Ancients", Resh, R); c(!Fx(l, "Final Ritual of the Ancients"), "Reshef is LIGHT");
        });
        T("P10 Samsara", c =>
        {
            const string K = "Contract with the Dark Master";
            var s = T3(new[] { Sam, K, Zorc, Skull, "Sangan" }, none); Up(s, 0, Sam); Hand(s, 0, K, Zorc, Skull, "Sangan"); Use(s, K, Zorc, Skull, "Sangan"); c(s.Mon(0, Zorc) != null && s.D.P(0).Deck.Any(x => x.Name == Skull) && s.D.P(0).Deck.Any(x => x.Name == "Sangan") && InGy(s, 0, K), "into the Deck, not the GY"); c(HandN(s, 0) == 0, "Sangan never reached the GY");
            var t = T3(new[] { Sam, "Toon Cannon Soldier", Kuri }, none); Up(t, 0, Sam); Put(t, 0, "Toon Cannon Soldier"); Put(t, 0, Kuri); Use(t, "Toon Cannon Soldier", Kuri); c(InGy(t, 0, Kuri), "other Tributes");
        });
        T("P10 Spiritual Earth Art - Kurogane, Spiritual Fire Art - Kurenai, Spiritual Wind Art - Miyabi", c =>
        {
            const string K = "Spiritual Earth Art - Kurogane", F = "Spiritual Fire Art - Kurenai", M = "Spiritual Wind Art - Miyabi";
            var s = T3(new[] { K, Wall, Axe }, none); SetTrap(s, 0, K); Put(s, 0, Wall); c(!Fx(s, K), "nothing else in the GY"); Gy(s, 0, Axe); Use(s, K, Wall, Axe); c(s.Mon(0, Axe) != null && InGy(s, 0, Wall), "another EARTH monster");
            var n = NoSpecial(T3(new[] { K, Wall, Axe }, none)); SetTrap(n, 0, K); Put(n, 0, Wall); Gy(n, 0, Axe); c(!Fx(n, K), "not when you can't Special Summon");
            var f = T3(new[] { F, Butter, Axe }, none); SetTrap(f, 0, F); Put(f, 0, Axe); c(!Fx(f, F), "no FIRE"); var b = Put(f, 0, Butter); b.TempAtk = 500; Use(f, F, Butter); c(Lp(f, 1) == 6500, $"its original ATK ({Lp(f, 1)})");
            var w = T3(new[] { M, Wind }, new[] { Skull }); SetTrap(w, 0, M); Put(w, 0, Wind); c(!Fx(w, M), "no target"); Put(w, 1, Skull); Use(w, M, Wind, Skull); c(w.D.P(1).Deck[^1].Name == Skull, "bottom of the Deck");
        });
    }
}
