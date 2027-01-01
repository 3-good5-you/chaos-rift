using PoC.Engine;
using Sc = PoC.Check.Scenarios.Sc;

namespace PoC.Check;

/// 3.0 expansion, patch 12: every card of the group "Tribute or send self for effect" against its text.
static partial class LabTests
{
    static void Patch12(Action<string, Action<Action<bool, string>>> T)
    {
        const string Skull = "Summoned Skull", Kuri = "Kuriboh", Mst = "Mystical Space Typhoon", Wall = "Giant Soldier of Stone", Pot = "Pot of Greed", Off = "Offerings to the Doomed", Moon = "Book of Moon", Reborn = "Monster Reborn",
            Axe = "Axe Raider", Hole = "Dark Hole", Jar = "Jar of Greed", Macro = "Macro Cosmos", Fang = "Silver Fang", Peace = "Messenger of Peace", DM = "Dark Magician", Sky = "The Sanctuary in the Sky", Elf12 = "Mystical Elf";
        string[] none = Array.Empty<string>();
        Card Up(Sc s, int p, string n) => SetTrap(s, p, n, up: true);
        void Turn(Sc s, int n = 1) { while (n-- > 0) { s.EndTurn(); Go(s); } }
        Card Trib(Sc s, string card, params string[] want) { Hand(s, s.D.TurnPlayer, card); s.D.RefreshPrompt(); var c = s.D.P(s.D.TurnPlayer).Hand[0]; s.Do(Act.Summon, card); Go(s, want); return c; }
        bool May(Sc s, Act a, string card) { s.D.RefreshPrompt(); return s.D.Pending!.Options.Any(o => o.Act == a && o.Card?.Name == card); }
        // "Must be Special Summoned from your hand by Tributing X", then not revivable (locked) or revivable
        void Proc(Action<bool, string> c, string n, string[] tribute, string wrong, bool revive)
        {
            var s = T3(tribute.Concat(new[] { n, wrong, Reborn }).ToArray(), none); Hand(s, 0, n); Put(s, 0, wrong); c(!May(s, Act.Special, n) && !May(s, Act.Summon, n), $"{n}: not with {wrong}");
            foreach (var t in tribute) Put(s, 0, t); s.D.RefreshPrompt(); s.Do(Act.Special, n); Go(s, tribute); var m = s.Mon(0, n); c(m != null && tribute.All(t => s.Mon(0, t) == null), $"{n}: Tributes {string.Join(", ", tribute)}"); if (m == null) return;
            var f = T3(new[] { n, Reborn }, none); Gy(f, 0, n); Hand(f, 0, Reborn); c(!Can(f, Reborn), $"{n}: not revived before that"); s.D.P(0).Monsters[m.Zone] = null; m.Loc = Loc.Grave; s.D.P(0).Grave.Add(m); foreach (var o in s.D.P(0).Grave.Where(k => k != m).ToList()) { s.D.P(0).Grave.Remove(o); o.Loc = Loc.Deck; s.D.P(0).Deck.Add(o); }
            Hand(s, 0, Reborn); c(Can(s, Reborn) == revive, $"{n}: revived afterwards {revive}");
        }

        T("P12 The Creator Incarnate, Black Dragon's Chick", c =>
        {
            foreach (var (n, big) in new[] { ("The Creator Incarnate", "The Creator"), ("Black Dragon's Chick", "Red-Eyes B. Dragon") })
            { var s = T3(new[] { n, big, Axe, Axe, Kuri, Kuri }, none); Put(s, 0, n); c(!Can(s, n), "nothing in the hand"); Hand(s, 0, big); foreach (var k in new[] { Axe, Axe, Kuri, Kuri }) Put(s, 0, k); Use(s, n); c(s.Mon(0, big) != null && InGy(s, 0, n), $"{n}, full field"); }
            var m = T3(new[] { "Black Dragon's Chick", "Red-Eyes B. Dragon" }, new[] { Macro }); Put(m, 0, "Black Dragon's Chick"); Up(m, 1, Macro); Hand(m, 0, "Red-Eyes B. Dragon"); c(!Can(m, "Black Dragon's Chick"), "can't be sent to the GY under Macro Cosmos");
        });
        T("P12 3-Hump Lacooda", c =>
        {
            const string n = "3-Hump Lacooda"; var s = T3(new[] { n, n, n }, none); Put(s, 0, n); Put(s, 0, n); c(!Can(s, n), "only 2"); var l = Put(s, 0, n, set: true); c(!Can(s, n), "one face-down"); l.FaceUp = true; l.Defense = false; Use(s, n); c(HandN(s, 0) == 3 && s.D.P(0).MonstersOnField.Count() == 1, "2 Tributed, 3 cards");
        });
        T("P12 Ancient Gear Gadjiltron Chimera", c =>
        {
            const string n = "Ancient Gear Gadjiltron Chimera";
            foreach (var g in new[] { "Green Gadget", "Red Gadget", "Yellow Gadget", Axe })
            {
                var s = T3(new[] { n, g }, new[] { Kuri }); Put(s, 0, g); var a = Trib(s, n, g); int atk = g == "Green Gadget" ? 2600 : 2300; c(s.D.Atk(a) == atk, $"{g}: ATK {s.D.Atk(a)}"); Put(s, 1, Kuri); Turn(s, 2); int lp = Lp(s, 1); Hit(s, n, Kuri); c(lp - Lp(s, 1) == atk - 300 + (g == "Yellow Gadget" ? 700 : 0), $"{g}: battle {lp - Lp(s, 1)}");
                Main2(s); Turn(s, 2); lp = Lp(s, 1); if (lp > 3200) { Direct(s, n); c(lp - Lp(s, 1) == atk + (g == "Red Gadget" ? 500 : 0), $"{g}: direct {lp - Lp(s, 1)}"); }
            }
        });
        T("P12 Blazing Hiita, Avalanching Aussa, Storming Wynn, Raging Eria", c =>
        {
            foreach (var (n, a, b) in new[] { ("Blazing Hiita", "Darkfire Soldier #1", "Fireyarou"), ("Avalanching Aussa", Axe, Wall), ("Storming Wynn", "Girochin Kuwagata", "Harpie Lady 1"), ("Raging Eria", "7 Colored Fish", "Mother Grizzly") })
            {
                var s = T3(new[] { n, a, b, a, b, Off }, none); Put(s, 0, n); Hand(s, 0, b); c(!Can(s, n), $"{n}: not itself"); Put(s, 0, a, set: true); Use(s, n, a, b); c(s.Mon(0, b) != null && s.Mon(0, a) == null && !Can(s, n), $"{n}: once per turn");
                Turn(s, 2); Put(s, 0, a); Hand(s, 0, b); if (Can(s, n)) Use(s, n, a, b); int two = s.D.P(0).MonstersOnField.Count(k => k.Name == b); Hand(s, 0, Off); Use(s, Off, n); c(two == 2 && s.Mon(0, b) == null, $"{n}: both leave with it ({two})");
                var t = T3(new[] { n, a, b }, new[] { "Change of Heart" }); Put(t, 0, n); Put(t, 0, a); Hand(t, 0, b); Use(t, n, a, b); Turn(t); Hand(t, 1, "Change of Heart"); Use(t, "Change of Heart", n); c(t.Mon(0, b) == null && t.Mon(1, n) != null, $"{n}: taken by the opponent");
            }
        });
        T("P12 Blue-Eyes Shining Dragon", c =>
        {
            const string n = "Blue-Eyes Shining Dragon", U = "Blue-Eyes Ultimate Dragon", D = "Luster Dragon"; var s = T3(new[] { n, U, D, Axe }, new[] { Off, "Exiled Force" }); Hand(s, 0, n); c(!May(s, Act.Special, n) && !May(s, Act.Summon, n), "needs Ultimate"); Put(s, 0, U); Gy(s, 0, D); s.D.RefreshPrompt(); s.Do(Act.Special, n); Go(s); var b = s.Mon(0, n)!;
            c(s.D.Atk(b) == 3000 + 600, $"+300 per Dragon in the GY ({s.D.Atk(b)})"); Turn(s); Hand(s, 1, Off); s.D.RefreshPrompt(); s.Do(Act.Activate, Off); bool used = With(s, n); c(used && b.Loc == Loc.Monster, "negates a Spell"); Put(s, 1, "Exiled Force"); s.D.RefreshPrompt(); s.Do(Act.Activate, "Exiled Force"); c(With(s, n) && b.Loc == Loc.Monster, "a monster effect");
        });
        T("P12 Cannon Soldier MK-2, Man-Thro' Tro', Shadowpriestess of Ohm, Gravekeeper's Cannonholder, Flame Spirit Ignis: damage", c =>
        {
            foreach (var (n, t, wrong, dmg) in new[] { ("Cannon Soldier MK-2", Axe, "", 1500), ("Man-Thro' Tro'", Axe, "Lancer", 800), ("Shadowpriestess of Ohm", Kuri, "", 800), ("Gravekeeper's Cannonholder", "Gravekeeper's Spy", Axe, 700), ("Flame Spirit Ignis", "Darkfire Soldier #1", "", 200) })
            {
                var s = T3(new[] { n, t, Axe, "Darkfire Soldier #1" }, none); Put(s, 0, n); if (wrong == Axe) { Put(s, 0, Axe); c(!Can(s, n), $"{n}: not {wrong}"); } if (n == "Flame Spirit Ignis") Gy(s, 0, "Darkfire Soldier #1");
                if (n == "Cannon Soldier MK-2") c(!Can(s, n), "2 Tributes"); Put(s, 0, t); Use(s, n, t); c(Lp(s, 1) == 8000 - dmg && s.Mon(0, t) == null, $"{n}: {8000 - Lp(s, 1)}");
            }
        });
        T("P12 Cranium Fish, Thousand-Eyes Jellyfish", c =>
        {
            const string n = "Cranium Fish", K = "Ocean's Keeper", J = "Thousand-Eyes Jellyfish"; var s = T3(new[] { n, K, "7 Colored Fish", Axe }, new[] { Jar, Skull }); Put(s, 0, K); Hand(s, 0, n); s.D.RefreshPrompt(); s.Do(Act.Special, n); Go(s); c(s.Mon(0, n) != null && s.Mon(0, K) == null, "Special Summon");
            SetTrap(s, 1, Jar); Hand(s, 0, Axe); c(!Can(s, n), "a WATER monster"); Hand(s, 0, "7 Colored Fish"); Use(s, n, "7 Colored Fish", Jar); c(InGy(s, 1, Jar) && HandN(s, 0) == 0, "destroys a face-down card"); var a = T3(new[] { n, Axe }, none); Put(a, 0, Axe); Hand(a, 0, n); c(May(a, Act.Summon, n), "may also be Tribute Summoned");
            Proc(c, J, new[] { K }, Axe, false);
        });
        T("P12 Dark Eradicator Warlock, Exxod, Neo-Daedalus, Mazera DeVille, Sorcerer of Dark Magic: only their own Summon", c =>
        {
            Proc(c, "Dark Eradicator Warlock", new[] { DM }, Axe, false); Proc(c, "Exxod, Master of The Guard", new[] { "Hieracosphinx" }, Axe, false); Proc(c, "Ocean Dragon Lord - Neo-Daedalus", new[] { "Levia-Dragon - Daedalus" }, Axe, false); Proc(c, "Sorcerer of Dark Magic", new[] { DM, "Dark Eradicator Warlock" }, Axe, false);
        });
        T("P12 Dark Eradicator Warlock, Exxod, Sorcerer of Dark Magic: effects", c =>
        {
            const string W = "Dark Eradicator Warlock", E = "Exxod, Master of The Guard", D = "Sorcerer of Dark Magic"; var s = T3(new[] { W, Pot, Moon }, new[] { Pot, Axe }); Put(s, 0, W); Hand(s, 0, Pot, Moon); Use(s, Pot); c(Lp(s, 1) == 7000, "a Normal Spell"); Put(s, 1, Axe); Use(s, Moon, Axe); c(Lp(s, 1) == 7000, "not a Quick-Play"); Turn(s); Hand(s, 1, Pot); Use(s, Pot); c(Lp(s, 1) == 6000, "the opponent's too");
            var e = T3(new[] { E, Wall, Kuri }, none); Put(e, 0, E); FlipIt(e, Wall); c(Lp(e, 1) == 7000, "an EARTH Flip Summon"); FlipIt(e, Kuri); c(Lp(e, 1) == 7000, "not a DARK one");
            var t = T3(new[] { D, Pot }, new[] { Jar, Jar }); Put(t, 0, D); SetTrap(t, 1, Jar); Turn(t); Turn(t); Hand(t, 0, Pot); int h = HandN(t, 1); t.D.RefreshPrompt(); t.Do(Act.Activate, Pot); Until(t, Jar); c(With(t, D) && HandN(t, 1) == h && InGy(t, 1, Jar), "negates a Trap");
        });
        T("P12 Mazera DeVille", c =>
        {
            const string n = "Mazera DeVille", Z = "Warrior of Zera", P = "Pandemonium";
            foreach (bool mine in new[] { true, false })
            { var s = T3(new[] { n, Z, P }, new[] { P, Kuri, Axe, Skull, Jar }); Put(s, 0, Z); Hand(s, 0, n); c(!May(s, Act.Special, n), "Pandemonium"); Up(s, mine ? 0 : 1, P); Hand(s, 1, Kuri, Axe, Skull, Jar); s.D.RefreshPrompt(); s.Do(Act.Special, n); Go(s); c(s.Mon(0, n) != null && HandN(s, 1) == (mine ? 1 : 4), $"your Pandemonium {mine}: {HandN(s, 1)} left"); }
        });
        T("P12 Dark Nephthys", c =>
        {
            const string n = "Dark Nephthys"; var s = T3(new[] { n, Kuri, Kuri, Kuri }, new[] { Jar, Mst }); Hand(s, 0, n); Gy(s, 0, Kuri); Gy(s, 0, Kuri); c(!Can(s, n), "3 DARK monsters"); Gy(s, 0, Kuri); SetTrap(s, 1, Jar); Use(s, n); c(s.D.P(0).Banished.Count == 2 && InGy(s, 0, n), "in the GY"); Turn(s, 2); c(s.Mon(0, n) != null && InGy(s, 1, Jar), "back, destroys 1 Spell / Trap");
            var v = T3(new[] { n, Kuri, Kuri, Kuri }, new[] { "Vanity's Ruler" }); Hand(v, 0, n); for (int i = 0; i < 3; i++) Gy(v, 0, Kuri); Use(v, n); var r = Put(v, 1, "Vanity's Ruler"); Turn(v, 2); v.D.P(1).Monsters[r.Zone] = null; r.Loc = Loc.Banished; Turn(v, 2); c(InGy(v, 0, n), "only your next Standby Phase");
            var k = T3(new[] { n, Kuri, Kuri, Kuri }, new[] { "Kycoo the Ghost Destroyer" }); Hand(k, 0, n); for (int i = 0; i < 3; i++) Gy(k, 0, Kuri); Put(k, 1, "Kycoo the Ghost Destroyer"); c(!Can(k, n), "Kycoo: nothing can be banished");
        });
        T("P12 Darklord Zerato", c =>
        {
            const string n = "Darklord Zerato"; string[] darks = { Kuri, Skull, DM, "Dark Blade" }; var s = T3(darks.Concat(new[] { n, "Sangan", Axe, Wall }).ToArray(), new[] { Axe, Skull }); Hand(s, 0, n); Put(s, 0, "Sangan"); foreach (var d in darks.Take(3)) Gy(s, 0, d); c(!May(s, Act.Summon, n), "3 names: 2 Tributes"); Gy(s, 0, "Dark Blade"); c(May(s, Act.Summon, n) && !May(s, Act.Set, n), "4 names: 1 DARK (Tribute Summon only)");
            var o = T3(darks.Concat(new[] { n, "Sangan", Axe, Wall }).ToArray(), none); foreach (var d in darks) Gy(o, 0, d); Put(o, 0, Axe); Hand(o, 0, n); c(!May(o, Act.Summon, n), "not 1 EARTH"); Put(o, 0, Wall); Put(o, 0, "Sangan"); Trib(o, n, Axe, Wall); c(o.Mon(0, n) != null && o.Mon(0, "Sangan") != null, "or any 2");
            var z = Put(s, 0, n); Put(s, 1, Axe); Put(s, 1, Skull); Hand(s, 0, TakeBack(s, Kuri)); Use(s, n, Kuri); c(!s.D.P(1).MonstersOnField.Any() && z.Loc == Loc.Monster, "all their monsters"); s.EndTurn(); Go(s); c(z.Loc == Loc.Grave, "destroyed in the End Phase");
        });
        T("P12 Dreadscythe Harvester, Winged Minion", c =>
        {
            const string n = "Dreadscythe Harvester", W = "Winged Minion", B = "Girochin Kuwagata"; var s = T3(new[] { n, B }, none); var h = Put(s, 0, n); c(!Can(s, n), "not itself"); Put(s, 0, B); Use(s, n); c(s.D.Atk(h) == 2800, "+500"); Turn(s); c(s.D.Atk(h) == 2300, "this turn");
            var w = T3(new[] { W, Skull, Axe }, none); Put(w, 0, W); Put(w, 0, Axe); c(!Can(w, W), "a Fiend"); var k = Put(w, 0, Skull); Use(w, W, Skull); Turn(w, 2); c(Stat(w, k, 3200, 1900), "+700 / +700, stays");
        });
        T("P12 Exiled Force, Golden Flying Fish, Mei-Kou, Master of Barriers", c =>
        {
            const string F = "Exiled Force", G = "Golden Flying Fish", M = "Mei-Kou, Master of Barriers"; var s = T3(new[] { F, G, "7 Colored Fish", M, Hole }, new[] { Skull, Jar, Peace }); Put(s, 0, F); c(!Can(s, F), "another monster"); Put(s, 1, Skull); Use(s, F, Skull); c(InGy(s, 1, Skull) && InGy(s, 0, F), F);
            Put(s, 0, G); c(!Can(s, G), "another Fish"); Put(s, 0, "7 Colored Fish"); SetTrap(s, 1, Jar); Use(s, G, "7 Colored Fish", Jar); c(InGy(s, 1, Jar), G); Put(s, 0, M); c(!Can(s, M), "a Continuous card"); Up(s, 1, Peace); Use(s, M, Peace); c(InGy(s, 1, Peace) && InGy(s, 0, M), M);
        });
        T("P12 Great Dezard", c =>
        {
            const string n = "Great Dezard", R = "Fushioh Richie"; var s = T3(new[] { n, R }, new[] { Kuri, Kuri, Off, Off, Moon }); var d = Put(s, 0, n); Put(s, 1, Kuri); Hit(s, n, Kuri); Turn(s); Hand(s, 1, Off); Use(s, Off, n); c(d.Loc == Loc.Monster && InGy(s, 1, Off), "1 monster: targeting cards are negated"); Turn(s); c(!May(s, Act.Special, R) && !Can(s, n), "not yet Richie"); Put(s, 1, Kuri); Hit(s, n, Kuri); Main2(s);
            if (Can(s, n)) Use(s, n, R); else { s.D.RefreshPrompt(); s.Do(Act.Special, R); Go(s); } c(s.Mon(0, R) != null && InGy(s, 0, n), "2 monsters: Fushioh Richie");
        });
        T("P12 Hand of Nephthys", c =>
        {
            const string n = "Hand of Nephthys", P = "Sacred Phoenix of Nephthys"; var s = T3(new[] { n, P, Kuri }, none); Put(s, 0, n); c(!Can(s, n), "1 other monster"); Put(s, 0, Kuri); Use(s, n, Kuri); c(s.Mon(0, P) != null && s.D.P(0).Grave.Count == 2, "from the Deck");
        });
        T("P12 Herald of Green Light, Herald of Purple Light", c =>
        {
            foreach (var (n, k) in new[] { ("Herald of Green Light", Pot), ("Herald of Purple Light", Jar) })
            {
                var s = T3(new[] { n, "Dancing Fairy", Pot }, new[] { Pot, Jar }); SetTrap(s, 1, Jar); Turn(s); Hand(s, 0, n, "Dancing Fairy"); Hand(s, 1, Pot); int h = HandN(s, 1); s.D.RefreshPrompt();
                s.Do(Act.Activate, k); c(With(s, n, "Dancing Fairy") && HandN(s, 1) == (k == Pot ? 0 : 1) && InGy(s, 0, n) && HandN(s, 0) == 0, $"{n} negates {k}");
                var o = T3(new[] { n }, new[] { Pot }); Turn(o); Hand(o, 0, n); Hand(o, 1, Pot); o.D.RefreshPrompt(); o.Do(Act.Activate, Pot); c(!With(o, n), "needs another Fairy");
            }
        });
        T("P12 Lonefire Blossom", c =>
        {
            const string n = "Lonefire Blossom", P = "Gigaplant"; var s = T3(new[] { n, P, n }, none); Put(s, 0, n); Use(s, n, n, P); c(s.Mon(0, P) != null && InGy(s, 0, n), "itself for a Plant from the Deck");
        });
        T("P12 Metabo Globster, Samsara Kaiser, Skull Knight 2, Zolga: Tributed for a Tribute Summon", c =>
        {
            const string G = "Metabo Globster", K = "Samsara Kaiser", S2 = "Skull Knight 2", Z = "Zolga", So = "Soul Exchange", Air = "Airknight Parshath";
            var s = T3(new[] { G, Skull, Air, G }, none); Put(s, 0, G); Trib(s, Skull, G); c(s.D.P(0).MonstersOnField.Count(m => m.IsToken && m.Defense) == 3, "3 Tokens"); Hand(s, 0, Air); s.D.P(0).NormalSummoned = false; s.D.P(0).Monsters[s.Mon(0, Skull)!.Zone] = null; c(!May(s, Act.Summon, Air), "not for a Tribute Summon");
            var l = T3(new[] { G, Air }, none); Put(l, 0, G); Trib(l, Air, G); c(!l.D.P(0).MonstersOnField.Any(m => m.IsToken), "a DARK monster only");
            var f = T3(new[] { G, Skull, Axe, Axe, Wall }, none); Put(f, 0, G); foreach (var a in new[] { Axe, Axe, Wall }) Put(f, 0, a); Trib(f, Skull, G); c(!f.D.P(0).MonstersOnField.Any(m => m.IsToken), "room for all 3");
            var k = T3(new[] { K, Skull }, none); Put(k, 0, K); Trib(k, Skull, K); c(HandN(k, 0) == 1 && k.D.P(0).Hand[0].Name == K, "Samsara Kaiser back in the hand");
            var q = T3(new[] { S2, S2, Skull, Air }, none); Put(q, 0, S2); Trib(q, Skull, S2); c(q.Mon(0, S2) != null, "another Skull Knight #2"); var r = T3(new[] { S2, S2, Air }, none); Put(r, 0, S2); Trib(r, Air, S2); c(r.Mon(0, S2) == null, "a Fiend only");
            foreach (var (n, lp) in new[] { (Z, 10000), (K, 8000), (G, 8000), (S2, 8000) })
            { var o = T3(new[] { n, S2 }, new[] { So, Skull }); Put(o, 0, n); Turn(o); Hand(o, 1, So, Skull); Use(o, So); o.D.RefreshPrompt(); o.Do(Act.Summon, Skull); Go(o, n); c(o.Mon(1, Skull) != null && Lp(o, 0) == lp && HandN(o, 0) == 0 && !o.D.P(0).MonstersOnField.Any(), $"{n} Tributed by the opponent: {Lp(o, 0)}"); }
        });
        T("P12 Moisture Creature, Swift Birdman Joe", c =>
        {
            const string n = "Moisture Creature", J = "Swift Birdman Joe", B = "Girochin Kuwagata";
            foreach (int k in new[] { 2, 3 }) { var s = T3(new[] { n, Axe, Axe, Wall }, new[] { Jar, Peace }); Put(s, 0, Axe); Put(s, 0, Axe); if (k == 3) Put(s, 0, Wall); SetTrap(s, 1, Jar); Up(s, 1, Peace); Trib(s, n, Axe, Axe, Wall); c(s.Mon(0, n) != null && s.D.P(1).SpellsOnField.Any() == (k == 2), $"{k} Tributes"); }
            foreach (bool wind in new[] { true, false }) { var s = T3(new[] { J, B, Axe, Peace }, new[] { Jar }); Put(s, 0, wind ? B : Axe); SetTrap(s, 1, Jar); Up(s, 0, Peace); Trib(s, J, B); c(HandN(s, 1) == (wind ? 1 : 0) && HandN(s, 0) == (wind ? 1 : 0), $"WIND {wind}"); }
        });
        T("P12 Mormolith, Throwstone Unit", c =>
        {
            const string n = "Mormolith", U = "Throwstone Unit"; var s = T3(new[] { n, Axe }, new[] { Skull, Wall, Elf12 }); var m = Put(s, 0, n); Put(s, 0, Axe); Put(s, 1, Skull); Def(Put(s, 1, Wall)); Def(Put(s, 1, Elf12)); Use(s, n, Axe); c(s.Mon(1, Skull) == null && s.Mon(1, Wall) != null && s.Mon(1, Elf12) != null && m.Loc == Loc.Grave, "DEF 1700 or less, itself too");
            var t = T3(new[] { U, Axe }, new[] { Kuri, Skull }); Put(t, 0, U); Put(t, 0, Axe); Put(t, 1, Skull); c(!Can(t, U), "no DEF 900 or less"); Put(t, 1, Kuri); Use(t, U, Axe, Kuri); c(t.Mon(1, Kuri) == null && t.Mon(1, Skull) != null, "DEF up to its ATK");
        });
        T("P12 Ocean Dragon Lord - Neo-Daedalus: effect", c =>
        {
            const string n = "Ocean Dragon Lord - Neo-Daedalus";
            foreach (var u in new[] { "Umi", "A Legendary Ocean" }) { var s = T3(new[] { n, u, Axe, Kuri }, new[] { Skull, Jar, Pot }); var d = Put(s, 0, n); Put(s, 0, Axe); Hand(s, 0, Kuri); Put(s, 1, Skull); SetTrap(s, 1, Jar); Hand(s, 1, Pot); c(!Can(s, n), "needs Umi"); Up(s, 0, u); Use(s, n); c(d.Loc == Loc.Monster && s.D.FieldCards.Count() == 1 && HandN(s, 0) == 0 && HandN(s, 1) == 0, $"{u}: everything else is gone"); }
        });
        T("P12 Simorgh, Bird of Ancestry", c =>
        {
            const string n = "Simorgh, Bird of Ancestry", B = "Girochin Kuwagata", J = "Swift Birdman Joe"; var s = T3(new[] { n, B, B, Axe, J, n }, new[] { Skull, Jar, J, Axe, Kuri }); Put(s, 0, B); Hand(s, 0, n); c(!May(s, Act.Summon, n), "2 Tributes from the hand"); c(s.D.P(0).Hand[0].IsNormal() && !s.D.P(0).Hand[0].IsEffectMonster(), "a Normal Monster in the hand"); Put(s, 0, B); Put(s, 1, Skull); SetTrap(s, 1, Jar);
            Trib(s, n, B, B, Skull, Jar); c(HandN(s, 1) == 2 && s.Mon(0, n)!.IsEffectMonster(), $"2 WIND: 2 cards back ({HandN(s, 1)})"); Turn(s, 2); Hand(s, 0, J); c(May(s, Act.Summon, J) && s.D.TributesFor(s.D.P(0).Hand[0], set: true) == 1 && s.D.TributesFor(s.D.P(0).Hand[0]) == 0, "WIND monsters: 1 less"); Turn(s); Hand(s, 1, J, Skull); c(May(s, Act.Summon, J) && !May(s, Act.Summon, Skull), "both players, WIND only");
            var t = T3(new[] { n, B, Axe }, new[] { Skull }); Put(t, 0, B); Put(t, 0, Axe); Put(t, 1, Skull); Trib(t, n, B, Axe, Skull); c(t.Mon(1, Skull) != null, "only WIND Tributes");
        });
        T("P12 Sky Scourge Invicil", c =>
        {
            const string n = "Sky Scourge Invicil";
            foreach (var (t, spells, traps) in new[] { ("Shining Angel", true, false), (Skull, false, true), (Axe, false, false) })
            { var s = T3(new[] { n, t, Pot, Reborn }, new[] { Jar }); Put(s, 0, t); SetTrap(s, 1, Jar); Trib(s, n, t); Hand(s, 0, Pot); Use(s, Pot); c((HandN(s, 0) == 0) == spells, $"{t}: Spells negated {spells}"); Hand(s, 1, none); Turn(s); Hand(s, 1, none); Use(s, Jar); c((HandN(s, 1) == 0) == traps, $"{t}: Traps negated {traps}"); }
            var r = T3(new[] { n, Reborn }, none); Gy(r, 0, n); Hand(r, 0, Reborn); c(!Can(r, Reborn), "no Special Summon");
        });
        T("P12 Super-Ancient Dinobeast", c =>
        {
            const string n = "Super-Ancient Dinobeast", D = "Two-Headed King Rex"; var s = T3(new[] { n, D, Reborn, Axe, Wall }, new[] { Reborn }); Put(s, 0, D); Hand(s, 0, n); c(May(s, Act.Summon, n) && !May(s, Act.Set, n), "1 Dinosaur, not Set"); Trib(s, n, D); c(s.Mon(0, n) != null, "Tribute Summoned"); Hand(s, 0, Reborn); Use(s, Reborn, D); c(HandN(s, 0) == 1, "a Dinosaur from your GY: 1 card");
            var t = T3(new[] { n, D, Axe, Wall }, none); Put(t, 0, D); Put(t, 0, Axe); Put(t, 0, Wall); Trib(t, n, Axe, Wall); c(t.Mon(0, D) != null && t.Mon(0, n) != null, "or any 2");
        });
        T("P12 The Agent of Judgment - Saturn", c =>
        {
            const string n = "The Agent of Judgment - Saturn"; var s = T3(new[] { n, Sky, Axe }, none); Put(s, 0, n); Put(s, 0, Axe); s.D.P(1).Lp = 5000; c(!Can(s, n), "no Sanctuary"); Up(s, 0, Sky); Use(s, n); c(Lp(s, 1) == 2000 && !May(s, Act.ToBattle, "") && !s.D.Pending!.Options.Any(o => o.Act == Act.ToBattle), $"the difference, no Battle Phase ({Lp(s, 1)})");
            var t = T3(new[] { n, Sky }, none); Put(t, 0, n); Up(t, 0, Sky); c(!Can(t, n), "equal Life Points");
        });
        T("P12 The Wicked Dreadroot, The Wicked Eraser", c =>
        {
            const string D = "The Wicked Dreadroot", E = "The Wicked Eraser"; var s = T3(new[] { D, Axe, Axe, Wall, Kuri }, new[] { Skull, "Axe of Despair" }); foreach (var a in new[] { Axe, Axe, Wall }) Put(s, 0, a); var k = Put(s, 1, Skull); Trib(s, D, Axe, Axe, Wall); var d = s.Mon(0, D); c(d != null && Stat(s, d, 4000, 4000) && Stat(s, k, 1250, 600), "3 Tributes, the others halved"); Turn(s); Hand(s, 1, "Axe of Despair"); Use(s, "Axe of Despair", Skull); c(s.D.Atk(k) == 1750, $"their boosts too ({s.D.Atk(k)})");
            var e = T3(new[] { E, Axe, Axe, Wall }, new[] { Skull, Jar }); foreach (var a in new[] { Axe, Axe, Wall }) Put(e, 0, a); Put(e, 1, Skull); SetTrap(e, 1, Jar); Trib(e, E, Axe, Axe, Wall); var w = e.Mon(0, E); c(w != null && Stat(e, w, 2000, 2000), "1000 per card of the opponent"); Use(e, E); c(w?.Loc == Loc.Grave && !e.D.FieldCards.Any(), "destroys itself, then the whole field");
        });
    }
    static string TakeBack(Sc s, string n) { var p = s.D.P(0); var c = p.Grave.First(k => k.Name == n); p.Grave.Remove(c); c.Loc = Loc.Deck; p.Deck.Add(c); return n; }
}
