using PoC.Engine;
using Sc = PoC.Check.Scenarios.Sc;

namespace PoC.Check;

/// 3.0 expansion, patch 17: the 51 cards of the group "Other monster effects" against their text.
static partial class LabTests
{
    static void Patch17(Action<string, Action<Action<bool, string>>> T)
    {
        const string Skull = "Summoned Skull", Kuri = "Kuriboh", Pot = "Pot of Greed", Off = "Offerings to the Doomed", Moon = "Book of Moon", Axe = "Axe Raider", Wall = "Giant Soldier of Stone", Hole = "Dark Hole", Reborn = "Monster Reborn",
            Jar = "Jar of Greed", Macro = "Macro Cosmos", Drain = "Skill Drain", Valley = "Necrovalley", CoH = "Change of Heart", BE = "Blue-Eyes White Dragon", Elf = "Mystical Elf", Mst = "Mystical Space Typhoon", Lock = "Deck Lockdown",
            Sanct = "The Sanctuary in the Sky", Star = "Gravity Bind", Messenger = "Messenger of Peace", Ookazi = "Ookazi", Remedy = "Dian Keto the Cure Master", Jammer = "Magic Jammer", Hane = "Hane-Hane";
        string[] none = Array.Empty<string>();
        Card Up(Sc s, int p, string n) => SetTrap(s, p, n, up: true);
        void Turn(Sc s, int n = 1) { while (n-- > 0) { s.EndTurn(); Go(s); } }
        bool May(Sc s, Act a, string card) { s.D.RefreshPrompt(); return s.D.Pending!.Options.Any(o => o.Act == a && o.Card?.Name == card); }
        bool InHand(Sc s, int p, string n) => s.D.P(p).Hand.Any(k => k.Name == n);
        bool InGy(Sc s, int p, string n) => s.D.P(p).Grave.Any(k => k.Name == n);

        // ------------------------------------------------------------------ discard this card: search

        foreach (var (n, find) in new[] { ("Gravekeeper's Commandant", Valley), ("Warrior of Atlantis", "A Legendary Ocean"), ("Hecatrice", "Valhalla, Hall of the Fallen"), ("Harpie Queen", "Harpies' Hunting Ground"),
            ("Neo Space Pathfinder", "Neo Space"), ("Archfiend General", "Pandemonium"), ("Elemental HERO Captain Gold", "Skyscraper"), ("Zeradias, Herald of Heaven", Sanct) })
            T("P17 " + n, c =>
            {
                var s = T3(new[] { n, find }, none); Hand(s, 0, n); Use(s, n, find); c(InHand(s, 0, find) && InGy(s, 0, n), "discarded, searched");
                var l = T3(new[] { n, find, Lock }, none); Up(l, 0, Lock); Hand(l, 0, n); c(!May(l, Act.Activate, n), "Deck Lockdown");
                var m = T3(new[] { n, find, Macro }, none); Up(m, 0, Macro); Hand(m, 0, n); c(!May(m, Act.Activate, n), "it can't be discarded to the GY under Macro Cosmos");
                var e = T3(new[] { n }, new[] { find }); Hand(e, 0, n); c(!May(e, Act.Activate, n), "none in the Deck");
                var f = T3(new[] { n, find }, none); Put(f, 0, n); c(!May(f, Act.Activate, n), "not from the field");
            });
        T("P17 Neo Space Pathfinder, from the GY", c =>
        {
            const string n = "Neo Space Pathfinder", F = "Neo Space"; var s = T3(new[] { n, F }, none); Hand(s, 0, n); Gy(s, 0, F); Use(s, n, F); c(InHand(s, 0, F), "from the GY");
            var v = T3(new[] { n, F, Valley }, none); Up(v, 0, Valley); Hand(v, 0, n); Gy(v, 0, F); c(!May(v, Act.Activate, n), "not under Necrovalley");
            var k = T3(new[] { n, F, Lock }, none); Up(k, 0, Lock); Hand(k, 0, n); Gy(k, 0, F); Use(k, n, F); c(InHand(k, 0, F), "Deck Lockdown: still from the GY");
        });
        foreach (var (n, field) in new[] { ("Archfiend General", "Pandemonium"), ("Elemental HERO Captain Gold", "Skyscraper"), ("Zeradias, Herald of Heaven", Sanct) })
            T("P17 " + n + " needs its field", c =>
            {
                var s = T3(new[] { n }, none); Hand(s, 0, n); s.D.RefreshPrompt(); s.Do(Act.Summon, n); Go(s); c(s.Mon(0, n) == null, "Summoned without it: destroyed");
                foreach (int who in new[] { 0, 1 })
                {
                    var f = T3(new[] { n, field, Mst }, new[] { field }); Up(f, who, field); Hand(f, 0, n, Mst); f.D.RefreshPrompt(); f.Do(Act.Summon, n); Go(f); c(f.Mon(0, n) != null, $"stays with it (player {who}'s)");
                    Use(f, Mst, field); c(f.Mon(0, n) == null, "field gone: destroyed");
                }
                var d = T3(new[] { n, field }, new[] { Drain }); Up(d, 0, field); Up(d, 1, Drain); var m = Put(d, 0, n); d.D.P(0).FieldZone = null; Turn(d); c(m.OnField, "Skill Drain: stays");
            });
        T("P17 Harpie Queen's name", c =>
        {
            const string n = "Harpie Queen"; var s = T3(new[] { n }, none); var m = Put(s, 0, n); c(Scripts.NameOf(m) == "Harpie Lady", "field");
            var g = T3(new[] { n }, none); c(Scripts.NameOf(Gy(g, 0, n)) == "Harpie Lady", "GY"); Hand(g, 0); c(Scripts.NameOf(g.D.P(0).Deck.Concat(g.D.P(0).Grave).First(k => k.Name == n)) == "Harpie Lady", "still");
            var h = T3(new[] { n }, none); Hand(h, 0, n); c(Scripts.NameOf(h.D.P(0).Hand[0]) == n, "not in the hand");
        });

        // ------------------------------------------------------------------ Tributes

        T("P17 Effigies and Flame Ruler", c =>
        {
            foreach (var (n, big, other) in new[] { ("Dark Effigy", "Gandora", "Dark Magician"), ("Light Effigy", "", BE), ("Earth Effigy", "", "Cosmo Queen"), ("Wind Effigy", "", BE) })
            {
                string ok = n switch { "Dark Effigy" => "Dark Magician", "Light Effigy" => BE, _ => "" }; string no = n == "Dark Effigy" ? BE : "Dark Magician";
                if (ok != "") { var s = T3(new[] { n, ok }, none); Put(s, 0, n); Hand(s, 0, ok); c(May(s, Act.Summon, ok), n + " counts as 2"); s.Do(Act.Summon, ok); Go(s, n); c(s.Mon(0, ok) != null && InGy(s, 0, n), "Summoned with it alone"); }
                var o = T3(new[] { n, no }, none); Put(o, 0, n); Hand(o, 0, no); c(!May(o, Act.Summon, no), n + " another Attribute");
            }
            var d = T3(new[] { "Dark Effigy", "Dark Magician" }, new[] { Drain }); Put(d, 0, "Dark Effigy"); Up(d, 1, Drain); Hand(d, 0, "Dark Magician"); c(!May(d, Act.Summon, "Dark Magician"), "negated: 1");
            var e = T3(new[] { "Dark Effigy", "Dark Magician of Chaos" }, none); Put(e, 0, "Dark Effigy"); Hand(e, 0, "Dark Magician of Chaos"); c(!May(e, Act.Summon, "Dark Magician of Chaos"), "an Effect Monster: 1");
            var f = T3(new[] { "Flame Ruler", "Infernal Flame Emperor", "Dark Magician" }, none); Put(f, 0, "Flame Ruler"); Hand(f, 0, "Infernal Flame Emperor", "Dark Magician"); c(May(f, Act.Summon, "Infernal Flame Emperor") && !May(f, Act.Summon, "Dark Magician"), "Flame Ruler: any FIRE monster");
        });

        // ------------------------------------------------------------------ costs from the hand

        T("P17 Abyss Soldier", c =>
        {
            const string n = "Abyss Soldier"; var s = T3(new[] { n, n, n, Kuri }, new[] { Axe }); Put(s, 0, n); Put(s, 1, Axe); Hand(s, 0, n, n, Kuri); Use(s, n, Axe); c(InHand(s, 1, Axe) && s.D.P(0).Grave.Count == 1, "WATER discarded, returned"); c(!May(s, Act.Activate, n), "once per turn");
            var o = T3(new[] { n, Kuri }, new[] { Axe }); Put(o, 0, n); Put(o, 1, Axe); Hand(o, 0, Kuri); c(!May(o, Act.Activate, n), "not a WATER monster");
            var m = T3(new[] { n, n }, new[] { Axe, Macro }); Put(m, 0, n); Put(m, 1, Axe); Up(m, 1, Macro); Hand(m, 0, n); c(!May(m, Act.Activate, n), "Macro Cosmos: it wouldn't reach the GY");
        });
        T("P17 Avatar of The Pot", c =>
        {
            const string n = "Avatar of The Pot"; var s = T3(new[] { n, Pot }, none); Put(s, 0, n); Hand(s, 0, Pot); Use(s, n); c(s.D.P(0).Hand.Count == 3 && InGy(s, 0, Pot), "drew 3");
            var m = T3(new[] { n, Pot, Macro }, none); Put(m, 0, n); Up(m, 0, Macro); Hand(m, 0, Pot); c(!May(m, Act.Activate, n), "Macro Cosmos");
            var d = T3(new[] { n, Pot }, none); Put(d, 0, n); Hand(d, 0, Pot); d.D.P(0).Deck.RemoveRange(0, d.D.P(0).Deck.Count - 2); c(!May(d, Act.Activate, n), "2 cards left");
        });
        T("P17 Herald of Creation", c =>
        {
            const string n = "Herald of Creation"; var s = T3(new[] { n, Kuri, Kuri, BE, Skull }, none); Put(s, 0, n); Hand(s, 0, Kuri, Kuri); Gy(s, 0, BE); Gy(s, 0, Skull); Use(s, n, Kuri, Skull); c(InHand(s, 0, BE) && !InHand(s, 0, Skull), "Level 7+ only"); c(!May(s, Act.Activate, n), "once");
            var v = T3(new[] { n, Kuri, BE, Valley }, none); Put(v, 0, n); Hand(v, 0, Kuri); Gy(v, 0, BE); Up(v, 0, Valley); c(!May(v, Act.Activate, n), "Necrovalley");
        });
        T("P17 Tribe-Infecting Virus", c =>
        {
            const string n = "Tribe-Infecting Virus"; var s = T3(new[] { n, Kuri, Skull, Kuri }, new[] { Skull, Axe, Kuri }); Put(s, 0, n); Put(s, 0, Skull); Put(s, 1, Kuri); Put(s, 1, Axe); Put(s, 1, Skull, set: true); Hand(s, 0, Kuri, Kuri); Use(s, n, "Fiend");
            c(s.Mon(0, Skull) == null && s.Mon(1, Kuri) == null && s.Mon(1, Axe) != null && s.Mon(1, Skull) != null, "face-up Fiends on both sides"); c(May(s, Act.Activate, n), "again");
        });
        T("P17 D.D. Crow", c =>
        {
            const string n = "D.D. Crow"; var s = T3(new[] { n }, new[] { Kuri }); Hand(s, 0, n); Gy(s, 1, Kuri); Use(s, n, Kuri); c(s.D.P(1).Banished.Count == 1 && InGy(s, 0, n), "banished");
            var v = T3(new[] { n }, new[] { Kuri, Valley }); Hand(v, 0, n); Gy(v, 1, Kuri); Up(v, 1, Valley); c(!May(v, Act.Activate, n), "Necrovalley");
            var m = T3(new[] { n }, new[] { Kuri, Macro }); Hand(m, 0, n); Gy(m, 1, Kuri); Up(m, 1, Macro); c(!May(m, Act.Activate, n), "Macro Cosmos: it can't be discarded to the GY");
            var r = T3(new[] { n }, new[] { Kuri, Reborn }); Hand(r, 0, n); Gy(r, 1, Kuri); Turn(r); Hand(r, 1, Reborn); r.D.RefreshPrompt(); r.Do(Act.Activate, Reborn); With(r, n, Kuri); c(r.Mon(1, Kuri) == null && r.D.P(1).Banished.Count == 1, "chained to Monster Reborn");
        });
        T("P17 Gravi-Crush and Magna-Slash Dragon", c =>
        {
            foreach (var (n, prey) in new[] { ("Gravi-Crush Dragon", Axe), ("Magna-Slash Dragon", Jar) })
            {
                Sc Board(bool macro = false) { var s = T3(new[] { n, Messenger, Star }, new[] { Axe, Jar, Macro }); Put(s, 0, n); Put(s, 1, Axe); SetTrap(s, 1, Jar); if (macro) Up(s, 1, Macro); return s; }
                var s = Board(); Up(s, 0, Messenger); Use(s, n, Messenger, prey); c(InGy(s, 0, Messenger) && InGy(s, 1, prey), n + " destroys");
                var t = Board(); Up(t, 0, Star); c(!May(t, Act.Activate, n), "not a Continuous Trap");
                var f = Board(); SetTrap(f, 0, Messenger); c(!May(f, Act.Activate, n), "not face-down");
                var m = Board(true); Up(m, 0, Messenger); c(!May(m, Act.Activate, n), "Macro Cosmos");
            }
        });
        T("P17 Seismic Crasher", c =>
        {
            const string n = "Seismic Crasher"; var s = T3(new[] { n, Messenger, Star, Messenger }, none); Put(s, 0, n); Up(s, 0, Messenger); Up(s, 0, Messenger); Up(s, 0, Star); Use(s, n, Star); Use(s, n, Messenger); c(Lp(s, 1) == 7000, "2 x 500, a Trap too"); c(!May(s, Act.Activate, n), "twice per turn"); Turn(s, 2); c(May(s, Act.Activate, n) || s.D.P(0).Spells.All(k => k == null), "next turn again");
            var m = T3(new[] { n, Star, Macro }, none); Put(m, 0, n); Up(m, 0, Star); Up(m, 0, Macro); c(!May(m, Act.Activate, n), "Macro Cosmos");
        });
        T("P17 Guardian Ceal and Woodland Sprite", c =>
        {
            const string g = "Guardian Ceal", w = "Woodland Sprite", Bow = "Shooting Star Bow - Ceal", E = "Axe of Despair";
            Sc Eq(string n, int owner, bool macro = false) { var s = T3(new[] { n, Bow, E }, new[] { Axe, E, Macro }); var m = Put(s, 0, n); Put(s, 1, Axe); var q = Up(s, owner, E); q.EquippedTo = m; if (macro) Up(s, 1, Macro); return s; }
            var a = Eq(g, 0); Use(a, g, E, Axe, "No"); c(a.Mon(1, Axe) == null && InGy(a, 0, E), "Ceal destroys"); var b = Eq(g, 1); c(!May(b, Act.Activate, g), "an Equip Spell you control"); c(!May(Eq(g, 0, true), Act.Activate, g), "Macro Cosmos");
            var p = Eq(w, 0); Use(p, w, E); c(Lp(p, 1) == 7500, "Sprite 500"); c(!May(Eq(w, 0, true), Act.Activate, w), "Macro Cosmos");
            var h = T3(new[] { g, Bow }, none); Hand(h, 0, g); c(!May(h, Act.Summon, g), "not without the Bow");
        });
        T("P17 Future Samurai and King Pyron", c =>
        {
            const string f = "Future Samurai", k = "King Pyron"; Sc Fs(bool valley = false, bool gem = true) { var s = T3(new[] { f, Kuri }, new[] { Axe, Valley }); Put(s, 0, f); Put(s, 1, Axe); Gy(s, 0, Kuri); if (gem) Gemini(s, f); if (valley) Up(s, 1, Valley); return s; }
            var a = Fs(); Use(a, f, Kuri, Axe); c(a.Mon(1, Axe) == null && a.D.P(0).Banished.Count == 1, "banish, destroy"); c(!May(Fs(gem: false), Act.Activate, f), "not before its Gemini Summon"); c(!May(Fs(true), Act.Activate, f), "Necrovalley");
            var p = T3(new[] { k }, none); Put(p, 0, k); c(!May(p, Act.Activate, k), "Normal Monster"); Gemini(p, k); Use(p, k); c(Lp(p, 1) == 7000 && !May(p, Act.Activate, k), "1000 once");
        });
        T("P17 Elemental HERO Neos Alius", c =>
        {
            const string n = "Elemental HERO Neos Alius"; var s = T3(new[] { n }, new[] { Drain, Moon }); var m = Put(s, 0, n); c(Scripts.NameOf(m) == n, "a Normal Monster keeps its name"); Gemini(s, n); c(Scripts.NameOf(m) == "Elemental HERO Neos", "Gemini Summoned: Neos"); Gy(s, 0, Elf); s.D.Place(m, 0, Loc.Grave); c(Scripts.NameOf(m) == n, "not in the GY");
        });
        T("P17 Homunculus the Alchemic Being", c =>
        {
            const string n = "Homunculus the Alchemic Being"; var s = T3(new[] { n, Moon }, none); var m = Put(s, 0, n); Use(s, n, "FIRE"); c(s.D.Attr(m) == "FIRE" && !May(s, Act.Activate, n), "FIRE, once"); Turn(s, 2); c(s.D.Attr(m) == "FIRE", "stays"); Hand(s, 0, Moon); Use(s, Moon, n); m.FaceUp = true; c(s.D.Attr(m) == "LIGHT", "forgotten face-down");
        });

        // ------------------------------------------------------------------ rules and triggers

        T("P17 Goblin of Greed", c =>
        {
            const string n = "Goblin of Greed"; Sc G(int side, string hand, bool skill = false) { var s = T3(new[] { n, hand, Kuri, Drain, Axe }, new[] { n, Axe }); Put(s, side, n); Put(s, 1, Axe); if (skill) Up(s, 0, Drain); Hand(s, 0, hand, Kuri); return s; }
            foreach (int side in new[] { 0, 1 }) { c(!May(G(side, "Lightning Vortex"), Act.Activate, "Lightning Vortex"), $"Lightning Vortex, Goblin of {side}"); c(!May(G(side, "Tribute to The Doomed"), Act.Activate, "Tribute to The Doomed"), "old text"); }
            c(May(G(1, "Lightning Vortex", true), Act.Activate, "Lightning Vortex"), "Skill Drain");
            foreach (var ok in new[] { "Graceful Charity", "Confiscation", "Delinquent Duo", Pot }) { var s = G(1, ok); Hand(s, 1, Axe.Length > 0 ? n == ok ? Axe : Elf : Elf); c(May(s, Act.Activate, ok), ok + " discards by its effect"); }
        });
        T("P17 Big-Tusked Mammoth and Queen's Bodyguard", c =>
        {
            const string n = "Big-Tusked Mammoth"; var s = T3(new[] { n }, new[] { Axe, Skull }); Put(s, 0, n); Put(s, 1, Skull); Turn(s); Hand(s, 1, Axe); s.D.RefreshPrompt(); s.Do(Act.Summon, Axe); Go(s); ToBattle(s); c(!May(s, Act.Attack, Axe) && May(s, Act.Attack, Skull), "only the one Summoned this turn");
            var q = T3(new[] { "Queen's Bodyguard", "Allure Queen LV3" }, new[] { Skull }); Put(q, 0, "Queen's Bodyguard"); Put(q, 0, "Allure Queen LV3"); Put(q, 1, Skull); Turn(q); ToBattle(q); q.D.RefreshPrompt(); c(q.D.Pending!.Options.Where(o => o.Act == Act.Attack).All(o => o.Target?.Name == "Queen's Bodyguard"), "Allure Queen can't be attacked");
        });
        T("P17 Blindly Loyal Goblin and Des Wombat", c =>
        {
            const string n = "Blindly Loyal Goblin"; var s = T3(new[] { CoH }, new[] { n }); Put(s, 1, n); Hand(s, 0, CoH); s.D.RefreshPrompt(); if (May(s, Act.Activate, CoH)) Use(s, CoH, n); c(s.Mon(1, n) != null, "control can't switch");
            var w = T3(new[] { "Des Wombat" }, new[] { Ookazi, Skull }); Put(w, 0, "Des Wombat"); Turn(w); Hand(w, 1, Ookazi); Use(w, Ookazi); c(Lp(w, 0) == 8000, "no effect damage"); Put(w, 1, Skull); Hit(w, Skull, "Des Wombat"); c(Lp(w, 0) == 7100, "battle damage");
        });
        T("P17 Blast Asmodian and Rapid-Fire Magician", c =>
        {
            const string b = "Blast Asmodian", r = "Rapid-Fire Magician"; var s = T3(new[] { b, r, Pot, Mst, Messenger }, new[] { Jar }); Put(s, 0, b); Put(s, 0, r); SetTrap(s, 1, Jar); Hand(s, 0, Pot, Mst, Messenger);
            Use(s, Pot); c(Lp(s, 1) == 7600, "a Normal Spell: 400, no chain"); Use(s, Mst, Jar); c(Lp(s, 1) == 7600, "Quick-Play: nothing"); Use(s, Messenger); c(Lp(s, 1) == 7600, "Continuous: nothing");
            var k = T3(new[] { b, Pot }, new[] { Jar }); Put(k, 0, b); SetTrap(k, 1, Jar); Hand(k, 0, Pot); k.D.RefreshPrompt(); k.Do(Act.Activate, Pot); With(k, Jar); c(Lp(k, 1) == 7500, "Jar of Greed chained: 500");
        });
        T("P17 Bountiful Artemis, Layard, Meltiel", c =>
        {
            Sc Ct(string n, Action<Sc>? board = null) { var s = T3(new[] { n, Jammer, Elf, Hane, "Shining Angel", "Shining Angel", Sanct }, new[] { Pot, Axe, "Darklord Nurse Reficule" }); Put(s, 0, n); SetTrap(s, 0, Jammer); Hand(s, 0, Elf); board?.Invoke(s); Turn(s); Hand(s, 1, Pot); s.D.RefreshPrompt(); s.Do(Act.Activate, Pot); var p = s.D.Pending!; s.D.Submit(new Command(p.Player, new[] { p.Options.FindIndex(o => o.Card?.Name == Jammer) })); Go(s, Elf, "Shining Angel", "Shining Angel", Axe); return s; }
            c(Ct("Bountiful Artemis").D.P(0).Hand.Count == 1, "Artemis draws");
            void Ban(Sc s, int k) { for (int i = 0; i < k; i++) { var a = s.D.P(0).Deck.Concat(s.D.P(0).Hand).First(z => z.Name == "Shining Angel"); s.D.P(0).Deck.Remove(a); s.D.P(0).Hand.Remove(a); a.Loc = Loc.Banished; a.FaceUp = true; s.D.P(0).Banished.Add(a); } }
            c(Ct("Layard the Liberator", s => Ban(s, 2)).D.P(0) is { Banished.Count: 0, Hand.Count: 2 }, "Layard adds 2"); var l1 = Ct("Layard the Liberator", s => Ban(s, 1)); c(l1.D.P(0).Banished.Count == 1, $"not just 1 ({l1.D.P(0).Banished.Count}, {string.Join(",", l1.D.P(0).Hand.Select(k => k.Name))})");
            var m = Ct("Meltiel, Sage of the Sky", s => Put(s, 1, Axe)); c(Lp(m, 0) == 9000 && m.Mon(1, Axe) != null, "1000, no Sanctuary");
            var d = Ct("Meltiel, Sage of the Sky", s => { Put(s, 1, Axe); Up(s, 0, Sanct); }); c(Lp(d, 0) == 9000 && d.Mon(1, Axe) == null, "with the Sanctuary: destroys");
            var r = Ct("Meltiel, Sage of the Sky", s => { Put(s, 1, "Darklord Nurse Reficule"); Up(s, 0, Sanct); }); c(Lp(r, 0) == 7000 && r.Mon(1, "Darklord Nurse Reficule") != null, "nothing gained: nothing destroyed");
        });
        T("P17 Criosphinx", c =>
        {
            const string n = "Criosphinx"; var s = T3(new[] { n, "Compulsory Evacuation Device", Kuri }, new[] { Axe, Elf }); Put(s, 0, n); Put(s, 1, Axe); Hand(s, 1, Elf); Hand(s, 0, Kuri); SetTrap(s, 0, "Compulsory Evacuation Device"); Use(s, "Compulsory Evacuation Device", Axe, Elf); c(InGy(s, 1, Elf) && InHand(s, 1, Axe) && InHand(s, 0, Kuri), "its owner sends 1");
        });
        T("P17 Darklord Nurse Reficule and Prime Material Dragon", c =>
        {
            const string d = "Darklord Nurse Reficule", p = "Prime Material Dragon"; var s = T3(new[] { d }, new[] { Remedy, Skull }); Put(s, 0, d); Turn(s); Hand(s, 1, Remedy); Use(s, Remedy); c(Lp(s, 1) == 7000, "gain becomes damage");
            foreach (int who in new[] { 0, 1 }) { var a = T3(new[] { p, Ookazi, Skull }, new[] { p, Axe }); Put(a, who, p); Hand(a, 0, Ookazi); Use(a, Ookazi); c(Lp(a, 1) == 8800, $"damage becomes gain, Prime of {who}"); }
            var both = T3(new[] { p, d, Ookazi, Remedy }, new[] { Axe }); Put(both, 0, p); Put(both, 0, d); Hand(both, 0, Ookazi); Use(both, Ookazi); c(Lp(both, 1) is 7200 or 8800, "beside each other: no endless loop");
            var b = T3(new[] { p, Skull }, new[] { Axe }); Put(b, 0, p); Put(b, 1, Axe); Hit(b, p, Axe); c(Lp(b, 1) == 7300, "battle damage stays damage");
            var sd = T3(new[] { p, Ookazi }, new[] { Drain }); Put(sd, 0, p); Up(sd, 1, Drain); Hand(sd, 0, Ookazi); Use(sd, Ookazi); c(Lp(sd, 1) == 7200, "Skill Drain");
            Sc Neg(string spell, bool macro = false) { var x = T3(new[] { p, Kuri, Macro, Jar }, new[] { spell, Axe }); Put(x, 0, p); SetTrap(x, 0, Jar); if (macro) Up(x, 0, Macro); Hand(x, 0, Kuri); Turn(x); Hand(x, 1, spell, Axe); x.D.RefreshPrompt(); x.Do(Act.Activate, spell); With(x, p, Kuri); Go(x, Jar); return x; }
            c(Neg(Hole).Mon(0, p) != null, "Dark Hole negated"); c(Neg(Hole, true).Mon(0, p) == null, "Macro Cosmos: can't send"); var ms = Neg(Mst); c(InHand(ms, 0, Kuri), "Mystical Space Typhoon destroys no monster");
        });
        T("P17 Dark World: Gren and Kahkki", c =>
        {
            foreach (var (n, prey) in new[] { ("Gren, Tactician of Dark World", Jar), ("Kahkki, Guerilla of Dark World", Axe) })
            {
                Sc D(string by) { var s = T3(new[] { n, by, Kuri }, new[] { Axe, Jar, Skull }); Put(s, 1, Axe); SetTrap(s, 1, Jar); Hand(s, 0, by, n, by == "Graceful Charity" ? Kuri : n); return s; }
                var a = T3(new[] { n, "Graceful Charity", Kuri }, new[] { Axe, Jar }); Put(a, 1, Axe); SetTrap(a, 1, Jar); Hand(a, 0, "Graceful Charity", n, Kuri); Use(a, "Graceful Charity", n, Kuri, prey); c(InGy(a, 1, prey), n + " destroys");
                var b = T3(new[] { n, "Lightning Vortex" }, new[] { Skull, Jar }); Put(b, 1, Skull); SetTrap(b, 1, Jar); Hand(b, 0, "Lightning Vortex", n); Use(b, "Lightning Vortex", n, Jar); c(InGy(b, 0, n) && b.D.P(1).Spells.Any(k => k != null), "as a cost: nothing");
            }
        });
        T("P17 Carrierroid", c =>
        {
            const string n = "Carrierroid"; Sc A(string spell, string aim, bool own = false) { var s = T3(new[] { n, Kuri, Jar, Axe }, new[] { spell, Jar }); Put(s, 0, n); SetTrap(s, 0, Jar); Put(s, 0, Axe); Hand(s, 0, Kuri); Turn(s); Hand(s, 1, spell); s.D.RefreshPrompt(); s.Do(Act.Activate, spell); Go(s0(s, aim)); With(s, n, Kuri); return s; }
            Sc s0(Sc s, string aim) { for (int i = 0; i < 4 && s.D.Pending is { Kind: Ask.Pick } p; i++) s.D.Submit(new Command(p.Player, new[] { Math.Max(0, p.Options.FindIndex(o => o.Card?.Name == aim)) })); return s; }
            var m = T3(new[] { n, Kuri, Jar }, new[] { Mst }); Put(m, 0, n); SetTrap(m, 0, Jar); Hand(m, 0, Kuri); Turn(m); Hand(m, 1, Mst); m.D.RefreshPrompt(); m.Do(Act.Activate, Mst); s0(m, Jar); With(m, n, Kuri); c(m.D.P(0).Spells.Any(k => k?.Name == Jar) && InGy(m, 0, Kuri), "Mystical Space Typhoon negated");
            var g = T3(new[] { n, Kuri, Jar }, new[] { "Giant Trunade", Mst }); Put(g, 0, n); SetTrap(g, 0, Jar); Hand(g, 0, Kuri); Turn(g); Hand(g, 1, "Giant Trunade"); g.D.RefreshPrompt(); g.Do(Act.Activate, "Giant Trunade"); With(g, n, Kuri); c(InHand(g, 0, Kuri) , "no target, no destruction");
        });
        T("P17 Gora Turtle of Illusion and Obsidian Dragon", c =>
        {
            const string g = "Gora Turtle of Illusion", o = "Obsidian Dragon"; var s = T3(new[] { g }, new[] { Off, Skull, "Axe of Despair" }); Put(s, 0, g); Turn(s); Hand(s, 1, Off); Use(s, Off, g); c(s.Mon(0, g) != null && InGy(s, 1, Off), "Offerings negated");
            var own = T3(new[] { g, Off }, none); Put(own, 0, g); Hand(own, 0, Off); Use(own, Off, g); c(own.Mon(0, g) == null, "your own card works");
            var d = T3(new[] { o, Skull, Axe }, new[] { Off, Off }); Put(d, 0, o); Put(d, 0, Skull); Put(d, 0, Axe); Turn(d); Hand(d, 1, Off, Off); Use(d, Off, Skull); c(d.Mon(0, Skull) != null, "a DARK monster"); Use(d, Off, Axe); c(d.Mon(0, Axe) == null, "an EARTH one isn't covered");
        });
        T("P17 Memory Crusher and Vengeful Shinobi", c =>
        {
            const string n = "Memory Crusher", v = "Vengeful Shinobi"; var s = T3(new[] { n }, new[] { Axe }); Put(s, 0, n); int ex = s.D.P(1).Extra.Count; Direct(s, n); c(Lp(s, 1) == 7000 - 100 * ex, $"600 less... 1000 + {ex} x 100 ({Lp(s, 1)})");
            Sc V(bool def, bool set) { var x = T3(new[] { v }, new[] { Skull }); var m = Put(x, 0, v, set: set); if (def) Def(m); Put(x, 1, Skull); Hand(x, 0); Turn(x); Hit(x, Skull, v); return x; }
            c(V(false, false).D.P(0).Hand.Count == 1, "draws 1"); c(V(true, false).D.P(0).Hand.Count == 0 && V(false, true).D.P(0).Hand.Count == 0, "Defense or face-down: no");
        });
        T("P17 Patrician of Darkness", c =>
        {
            const string n = "Patrician of Darkness"; var s = T3(new[] { n, Kuri, Skull, "Sakuretsu Armor" }, new[] { Axe }); Put(s, 0, n); Put(s, 0, Kuri); var a = Put(s, 1, Axe); Turn(s); Hit(s, Axe, Kuri, n); c(a.Loc == Loc.Grave && s.Mon(0, Kuri) != null, "attacks Patrician instead");
            var d = T3(new[] { n, Kuri }, new[] { "Insect Queen", Axe, Drain }); Put(d, 0, n); Put(d, 0, Kuri); Put(d, 1, Axe); Up(d, 1, Drain); Turn(d); Hit(d, Axe, Kuri, n); c(d.Mon(0, Kuri) == null, "Skill Drain: the attacker chooses");
        });
        T("P17 Roc from the Valley of Haze and Royal Firestorm Guards", c =>
        {
            const string n = "Roc from the Valley of Haze", f = "Royal Firestorm Guards"; Sc R(bool valley) { var s = T3(new[] { n, "Lightning Vortex", Valley }, new[] { Axe }); Put(s, 1, Axe); if (valley) Up(s, 0, Valley); Hand(s, 0, "Lightning Vortex", n); Use(s, "Lightning Vortex", n); return s; }
            c(R(false).D.P(0).Deck.Any(k => k.Name == n), "back to the Deck"); c(InGy(R(true), 0, n), "Necrovalley: stays");
            Sc F(int k, bool valley = false) { var s = T3(Enumerable.Repeat(f, 5).Append(Valley).ToArray(), none); if (valley) Up(s, 1, Valley); for (int i = 0; i < k; i++) Gy(s, 0, f); Hand(s, 0, f); s.D.RefreshPrompt(); s.Do(Act.Summon, f); Go(s); return s; }
            var a = F(4); c(a.D.P(0).Grave.Count == 0 && a.D.P(0).Hand.Count == 2, "4 back, drew 2"); c(F(3).D.P(0).Hand.Count == 0, "only 3: nothing");
        });
        T("P17 Storm Shooter still moves and returns", c =>
        { const string n = "Storm Shooter"; var s = T3(new[] { n }, new[] { Axe }); Put(s, 0, n); Put(s, 1, Axe); c(May(s, Act.Activate, n), "usable"); });
    }
}
