using PoC.Engine;
using Sc = PoC.Check.Scenarios.Sc;

namespace PoC.Check;

/// 3.0 expansion, patch 20: the 44 cards of the groups "Other Spells/Traps", "Continuous Spell/Trap rules" and "Deck face-up / odd rules" against their text.
static partial class LabTests
{
    static void Patch20(Action<string, Action<Action<bool, string>>> T)
    {
        const string Skull = "Summoned Skull", Kuri = "Kuriboh", Axe = "Axe Raider", Valley = "Necrovalley", BE = "Blue-Eyes White Dragon", Elf = "Mystical Elf", Mst = "Mystical Space Typhoon", Jar = "Jar of Greed", Pot = "Pot of Greed",
            Ookazi = "Ookazi", Wild = "Elemental HERO Wildheart", Gem = "Future Samurai", Viper = "Victory Viper XX03", AoD = "Axe of Despair", CoH = "Change of Heart";
        string[] none = Array.Empty<string>();
        Card Up(Sc s, int p, string n) => SetTrap(s, p, n, up: true);
        void Turn(Sc s, int n = 1) { while (n-- > 0) { s.EndTurn(); Go(s); } }
        bool InGy(Sc s, int p, string n) => s.D.P(p).Grave.Any(k => k.Name == n);
        int Count(Sc s, int p, string n) => s.D.P(p).MonstersOnField.Count(m => m.Name == n);
        bool May(Sc s, Act a, string card) { s.D.RefreshPrompt(); return s.D.Pending!.Options.Any(o => o.Act == a && o.Card?.Name == card); }
        void Play(Sc s, int p, string n, params string[] want) { Hand(s, p, n); Use(s, n, want); }      // a Spell, activated for real

        // ------------------------------------------------------------------ Other Spells/Traps

        T("P20 Acidic Downpour, Wetlands, Yellow Luster Shield", c =>
        {
            var s = T3(new[] { "Acidic Downpour", Axe, Skull }, new[] { Axe }); Up(s, 0, "Acidic Downpour"); var a = Put(s, 0, Axe); var b = Put(s, 1, Axe); var k = Put(s, 0, Skull); c(s.D.Atk(a) == 1200 && s.D.Def(b) == 1550 && s.D.Atk(k) == 2500, "EARTH -500/+400, both sides");
            const string Aqua = "Penguin Soldier"; var w = T3(new[] { "Wetlands", Aqua, "7 Colored Fish", "Mother Grizzly" }, none); Up(w, 0, "Wetlands"); var q = Put(w, 0, Aqua); var f = Put(w, 0, "7 Colored Fish"); c(w.D.Atk(q) == q.Data.Atk + (q.Data.Race == "Aqua" && q.Data.Level <= 2 ? 1200 : 0) && w.D.Atk(f) == 1800, $"Aqua, WATER and Level 2 or lower ({q.Data.Race} {q.Data.Level})");
            var y = T3(new[] { "Yellow Luster Shield", Axe }, new[] { Axe }); Up(y, 0, "Yellow Luster Shield"); var m = Put(y, 0, Axe); var t = Put(y, 1, Axe); c(y.D.Def(m) == 1450 && y.D.Def(t) == 1150, "your monsters +300 DEF");
        });
        T("P20 Adhesion Trap Hole", c =>
        {
            const string n = "Adhesion Trap Hole"; var s = T3(new[] { n }, new[] { Axe, AoD }); SetTrap(s, 0, n); Turn(s); Hand(s, 1, Axe); s.D.RefreshPrompt(); s.Do(Act.Summon, Axe); c(With(s, n), "used"); var m = s.Mon(1, Axe)!; c(s.D.Atk(m) == 850, "halved"); Turn(s, 2); c(s.D.Atk(m) == 850, "for good");
            var j = T3(new[] { n }, new[] { "Cyber Jar", Axe, Axe, Axe, Axe, Axe, Axe }); SetTrap(j, 0, n); Turn(j); Put(j, 1, "Cyber Jar", set: true); foreach (var k in j.D.P(1).Deck.Where(k => k.Name != Axe).ToList()) { j.D.P(1).Deck.Remove(k); j.D.P(1).Deck.Add(k); } j.D.RefreshPrompt(); j.Do(Act.FlipSummon, "Cyber Jar"); bool used = With(j, n);
            var up = j.D.P(1).MonstersOnField.Where(z => z.FaceUp && z.Name == Axe).ToList(); c(used && up.Count > 1 && up.All(z => j.D.Atk(z) == 850), $"all Summoned together ({string.Join(",", up.Select(z => j.D.Atk(z)))})");
            var w = T3(new[] { n }, new[] { Wild }); SetTrap(w, 0, n); Turn(w); Hand(w, 1, Wild); w.D.RefreshPrompt(); w.Do(Act.Summon, Wild); With(w, n); c(w.D.Atk(w.Mon(1, Wild)!) == 1500, "Wildheart is unaffected by Traps");
        });
        T("P20 Barrel Behind the Door", c =>
        {
            const string n = "Barrel Behind the Door"; var s = T3(new[] { n }, new[] { Ookazi }); SetTrap(s, 0, n); Turn(s); Hand(s, 1, Ookazi); s.D.RefreshPrompt(); s.Do(Act.Activate, Ookazi); c(With(s, n), "used"); c(Lp(s, 0) == 8000 && Lp(s, 1) == 7200, $"they take it ({Lp(s, 0)}, {Lp(s, 1)})");
            Hand(s, 1); var o = T3(new[] { n, Ookazi }, none); SetTrap(o, 0, n); Hand(o, 0, Ookazi); o.D.RefreshPrompt(); o.Do(Act.Activate, Ookazi); c(!With(o, n), "not for your own burn");
        });
        T("P20 Card Shuffle", c =>
        {
            const string n = "Card Shuffle"; var s = T3(new[] { n }, none); Up(s, 0, n); int sh = -1; s.D.OnEvent += e => { if (e.Kind == EvKind.Shuffled) sh = e.Player; }; Use(s, n, "Your opponent's"); c(Lp(s, 0) == 7700 && sh == 1, "300 LP, their Deck"); c(!Can(s, n), "once per turn"); Turn(s); c(!Can(s, n), "only in your turn"); Turn(s); c(Can(s, n), "again");
        });
        T("P20 Counter Cleaner", c =>
        {
            const string n = "Counter Cleaner"; var s = T3(new[] { n, "Breaker the Magical Warrior" }, none); var b = Put(s, 0, "Breaker the Magical Warrior"); Hand(s, 0, n); c(!Can(s, n), "no counter on the field"); b.Vars["ctr:spell"] = 1; Use(s, n); c(b.Counters("spell") == 0 && Lp(s, 0) == 7500, "gone for 500 LP");
        });
        T("P20 Creature Seizure", c =>
        {
            const string n = "Creature Seizure"; var s = T3(new[] { n, Axe }, new[] { Kuri, Skull }); Put(s, 0, Axe); Put(s, 1, Kuri); Put(s, 1, Skull); Play(s, 0, n, Axe, Kuri); c(s.Mon(1, Axe) != null && s.Mon(0, Kuri) != null, "swapped, any monster of theirs");
            var f = T3(new[] { n, Axe, Axe, Axe, Axe, Axe }, new[] { Skull, Skull, Skull, Skull, Skull }); for (int i = 0; i < 5; i++) { Put(f, 0, Axe); Put(f, 1, Skull); } Play(f, 0, n); c(Count(f, 1, Axe) == 1 && Count(f, 0, Skull) == 1, "both fields full"); var e = T3(new[] { n, Kuri }, new[] { Skull }); Put(e, 0, Kuri); Put(e, 1, Skull); Hand(e, 0, n); c(!Can(e, n), "you need a Normal Monster");
        });
        T("P20 Curse of Darkness", c => { const string n = "Curse of Darkness"; var s = T3(new[] { n, Pot }, new[] { Pot }); Up(s, 0, n); Play(s, 0, Pot); c(Lp(s, 0) == 7000, "you too"); Turn(s); Play(s, 1, Pot); c(Lp(s, 1) == 7000 && Lp(s, 0) == 7000, "whoever activated it"); });
        T("P20 D. Tribe", c =>
        {
            const string n = "D. Tribe"; var s = T3(new[] { n, Axe, Wild, Skull }, new[] { Axe }); var a = Put(s, 0, Axe); var w = Put(s, 0, Wild); var o = Put(s, 1, Axe); SetTrap(s, 0, n); Use(s, n); c(s.D.Race(a) == "Dragon" && s.D.Race(o) == "Warrior", "yours are Dragons"); c(s.D.Race(w) == "Warrior", "Wildheart is unaffected"); var k = Put(s, 0, Skull); c(s.D.Race(k) == "Fiend", "not one that comes later"); Turn(s); c(s.D.Race(a) == "Warrior", "until the End Phase");
        });
        T("P20 DNA Transplant", c => { const string n = "DNA Transplant"; var s = T3(new[] { n, Axe }, new[] { Skull }); var a = Put(s, 0, Axe); var k = Put(s, 1, Skull); SetTrap(s, 0, n); Use(s, n, "WATER"); c(s.D.Attr(a) == "WATER" && s.D.Attr(k) == "WATER", "all face-up monsters"); s.D.P(0).Spells.First(z => z?.Name == n)!.FaceUp = false; c(s.D.Attr(a) == "EARTH", "while it is face-up"); });
        T("P20 Dark Snake Syndrome", c =>
        {
            const string n = "Dark Snake Syndrome"; var s = T3(new[] { n }, none); Play(s, 0, n); Turn(s, 2); c(Lp(s, 0) == 7800 && Lp(s, 1) == 7800, "200"); Turn(s, 2); c(Lp(s, 0) == 7400 && Lp(s, 1) == 7400, "then 400"); Turn(s, 2); c(Lp(s, 0) == 6600, "then 800");
            var d = T3(new[] { n }, none); Play(d, 0, n); d.D.P(0).Lp = d.D.P(1).Lp = 200; Turn(d, 2); c(d.D.Over && d.D.Winner == -1, $"both at 0: a draw ({d.D.Winner})");
        });
        T("P20 Dora of Fate", c =>
        {
            const string n = "Dora of Fate"; var db = CardDb.Shared; string three = db.ByIdx.Values.First(d => d.IsNormalMonster && d.Level == 3).Name; var s = T3(new[] { n, three, Axe }, new[] { Axe }); Put(s, 1, Axe); SetTrap(s, 0, n); c(!Can(s, n), "only in their turn"); s.EndTurn(); With(s, n, Axe); Go(s);
            var t = T3(new[] { n, three, Axe }, new[] { Axe, Pot }); Put(t, 1, Axe); SetTrap(t, 0, n); Turn(t); Hand(t, 1, Pot); t.D.RefreshPrompt(); t.Do(Act.Activate, Pot); c(With(t, n, Axe), "used"); Turn(t); Hand(t, 0, three); t.D.RefreshPrompt(); t.Do(Act.Summon, three); Go(t); c(Lp(t, 1) == 6000, $"Level 4 x 500 ({Lp(t, 1)})");
            var o = T3(new[] { n, three, Axe }, new[] { Axe, Pot }); Put(o, 1, Axe); SetTrap(o, 0, n); Turn(o); Hand(o, 1, Pot); o.D.RefreshPrompt(); o.Do(Act.Activate, Pot); With(o, n, Axe); Turn(o); Hand(o, 0, Axe); o.D.RefreshPrompt(); o.Do(Act.Summon, Axe); Go(o); c(Lp(o, 1) == 8000, "a Level 4 isn't 1 Level lower");
        });
        T("P20 Final Countdown", c =>
        {
            const string n = "Final Countdown"; var s = T3(new[] { n }, none); int start = s.D.Turn; Play(s, 0, n); c(Lp(s, 0) == 6000, "2000 LP"); for (int i = 0; i < 25 && !s.D.Over; i++) { s.EndTurn(); if (!s.D.Over) Go(s); } c(s.D.Over && s.D.Winner == 0 && s.D.Turn == start + 19, $"won at the end of turn {s.D.Turn} (from {start})");
        });
        foreach (var n in new[] { "Fruits of Kozaky's Studies", "Spellbook Organization" })
            T("P20 " + n, c =>
            {
                var s = T3(new[] { n, Kuri, Axe, Skull }, none); SetTrap(s, 0, n).SetTurn = -1; var d = s.D.P(0).Deck; foreach (var k in new[] { Skull, Axe, Kuri }) { var z = d.First(y => y.Name == k); d.Remove(z); d.Insert(0, z); } Use(s, n, Skull, Kuri, Axe); c(d[0].Name == Skull && d[1].Name == Kuri && d[2].Name == Axe, $"any order ({d[0].Name}, {d[1].Name}, {d[2].Name})");
                foreach (var k in d.Skip(2).ToList()) { d.Remove(k); k.Loc = Loc.Grave; s.D.P(0).Grave.Add(k); } var o = T3(new[] { n }, none); SetTrap(o, 0, n).SetTurn = -1; foreach (var k in o.D.P(0).Deck.Skip(2).ToList()) { o.D.P(0).Deck.Remove(k); k.Loc = Loc.Grave; o.D.P(0).Grave.Add(k); } c(!Can(o, n), "needs 3 cards");
            });
        T("P20 Gem Flash Energy", c => { const string n = "Gem Flash Energy"; var s = T3(new[] { n, "Banner of Courage" }, new[] { "Mass Driver" }); Up(s, 0, n); Up(s, 0, "Banner of Courage"); Up(s, 1, "Mass Driver"); Turn(s); c(Lp(s, 1) == 8000, "not in theirs"); Turn(s); c(Lp(s, 1) == 7400, "2 Continuous Spells x 300"); });
        T("P20 Gift Card, Goblin Thief, Solar Ray", c =>
        {
            var s = T3(new[] { "Gift Card", "Goblin Thief" }, none); SetTrap(s, 0, "Gift Card"); Use(s, "Gift Card"); c(Lp(s, 1) == 11000, "+3000"); Play(s, 0, "Goblin Thief"); c(Lp(s, 1) == 10500 && Lp(s, 0) == 8500, "500 each way");
            var r = T3(new[] { "Solar Ray", Elf, Elf, Axe }, none); SetTrap(r, 0, "Solar Ray"); c(!Can(r, "Solar Ray"), "no LIGHT monster"); Put(r, 0, Elf); Put(r, 0, Elf); Put(r, 0, Axe); Use(r, "Solar Ray"); c(Lp(r, 1) == 6800, "2 x 600");
        });
        T("P20 Greed", c => { const string n = "Greed"; var s = T3(new[] { n, Pot }, new[] { Jar }); Up(s, 0, n); Play(s, 0, Pot); c(Lp(s, 0) == 8000, "not at once"); Turn(s); c(Lp(s, 0) == 7000, "2 x 500 in the End Phase"); Turn(s); c(Lp(s, 1) == 8000, "not for the normal draw"); });
        T("P20 Jade Insect Whistle", c => { const string n = "Jade Insect Whistle", Bug = "Man-Eater Bug"; var s = T3(new[] { n }, new[] { Bug }); Play(s, 0, n); c(s.D.P(1).Deck[0].Name == Bug, "on top of their Deck"); var e = T3(new[] { n }, new[] { Axe }); Hand(e, 0, n); c(!Can(e, n), "no Insect"); });
        T("P20 Level Tuning", c => { const string n = "Level Tuning"; var s = T3(new[] { n, Skull, Kuri }, new[] { Skull }); var m = Put(s, 0, Skull); var k = Put(s, 0, Kuri); var o = Put(s, 1, Skull); Play(s, 0, n); c(s.D.Level(m) == 5 && s.D.Level(k) == 1 && s.D.Level(o) == 6, "yours -1, never below 1"); Turn(s); c(s.D.Level(m) == 6, "until the End Phase"); });
        T("P20 Life Equalizer", c => { const string n = "Life Equalizer"; var s = T3(new[] { n }, none); SetTrap(s, 0, n); s.D.P(0).Lp = 1; s.D.P(1).Lp = 8000; c(!Can(s, n), "7999"); s.D.P(1).Lp = 8001; Use(s, n); c(Lp(s, 0) == 3000 && Lp(s, 1) == 3000, "3000 each"); });
        T("P20 Mass Driver", c =>
        {
            const string n = "Mass Driver"; var s = T3(new[] { n, Kuri, Axe }, new[] { "Barrel Behind the Door" }); Up(s, 0, n); c(!Can(s, n), "nobody to Tribute"); Put(s, 0, Kuri); Put(s, 0, Axe); Use(s, n, Kuri); c(Lp(s, 1) == 7600 && InGy(s, 0, Kuri), "400"); c(Can(s, n), "as often as you like"); SetTrap(s, 1, "Barrel Behind the Door"); s.D.RefreshPrompt(); s.Do(Act.Activate, n); c(With(s, "Barrel Behind the Door"), "it can be answered"); c(Lp(s, 0) == 7600 && Lp(s, 1) == 7600, "and turned back");
        });
        T("P20 Narrow Pass", c =>
        {
            const string n = "Narrow Pass"; var s = T3(new[] { n, Kuri, Axe, Elf, Skull }, new[] { Axe }); SetTrap(s, 0, n); for (int i = 0; i < 3; i++) Put(s, 0, new[] { Kuri, Axe, Elf }[i]); c(!Can(s, n), "3 monsters");
            var t = T3(new[] { n, Kuri, Axe, Elf, Skull }, new[] { Axe }); SetTrap(t, 0, n); Use(t, n); Hand(t, 0, Kuri); t.D.RefreshPrompt(); t.Do(Act.Summon, Kuri); Go(t); Turn(t, 2); Hand(t, 0, Axe); t.D.RefreshPrompt(); t.Do(Act.Set, Axe); Go(t); Turn(t, 2); Hand(t, 0, Elf); c(!May(t, Act.Summon, Elf) && !May(t, Act.Set, Elf), "2 since then, a Set one counts"); Turn(t); Hand(t, 1, Axe); c(May(t, Act.Summon, Axe), "counted per player");
        });
        T("P20 Non-Spellcasting Area", c =>
        {
            const string n = "Non-Spellcasting Area"; var s = T3(new[] { n, Axe, Kuri }, new[] { "Dark Hole", CoH }); Up(s, 0, n); Put(s, 0, Axe); Put(s, 0, Kuri); Turn(s); Play(s, 1, "Dark Hole"); c(s.Mon(0, Axe) != null && s.Mon(0, Kuri) == null, "Normal Monsters only");
        });
        T("P20 Power Capsule", c =>
        {
            const string n = "Power Capsule"; Sc N() { var s = T3(new[] { n, Viper }, new[] { "Royal Oppression" }); Put(s, 0, Viper); Up(s, 1, "Royal Oppression"); return s; }
            var a = N(); Play(a, 0, n, Viper, "It gains 400 ATK"); c(a.D.Atk(a.Mon(0, Viper)!) == 1600, "+400"); var d = N(); Play(d, 0, n, Viper, "Destroy a face-up Spell/Trap", "Royal Oppression"); c(InGy(d, 1, "Royal Oppression"), "destroyed"); var t = T3(new[] { n, Viper }, none); Put(t, 0, Viper); Play(t, 0, n, Viper, "Special Summon an Option Token"); c(t.D.P(0).MonstersOnField.Count(m => m.IsToken) == 1, "Option Token");
            var e = T3(new[] { n }, none); Hand(e, 0, n); c(!Can(e, n), "no Viper"); var g = T3(new[] { n, Viper }, new[] { "Compulsory Evacuation Device" }); Put(g, 0, Viper); SetTrap(g, 1, "Compulsory Evacuation Device"); Hand(g, 0, n); g.D.RefreshPrompt(); g.Do(Act.Activate, n); c(With(g, "Compulsory Evacuation Device", Viper) && !g.D.P(0).MonstersOnField.Any(), "selected at activation: gone, nothing happens");
        });
        T("P20 Pyramid Energy", c => { const string n = "Pyramid Energy"; var s = T3(new[] { n, Axe }, new[] { Axe }); Hand(s, 0, n); c(!Can(s, n), "no monster"); var a = Put(s, 0, Axe); var o = Put(s, 1, Axe); Use(s, n, "+500 DEF"); c(s.D.Def(a) == 1650 && s.D.Atk(a) == 1700 && s.D.Def(o) == 1150, "+500 DEF"); Turn(s); c(s.D.Def(a) == 1150, "until the End Phase"); });
        T("P20 Remove Brainwashing", c => { const string n = "Remove Brainwashing"; var s = T3(new[] { n, CoH }, new[] { Skull, Axe }); Put(s, 1, Skull); Play(s, 0, CoH, Skull); c(s.Mon(0, Skull) != null, "taken"); SetTrap(s, 0, n); Use(s, n); c(s.Mon(1, Skull) != null, "back at once"); var t = T3(new[] { n, CoH }, new[] { Skull }); Up(t, 0, n); Put(t, 1, Skull); Play(t, 0, CoH, Skull); c(t.Mon(1, Skull) != null, "a later take ends at once"); });
        T("P20 Senet Switch", c =>
        {
            const string n = "Senet Switch"; var s = T3(new[] { n, Axe, Kuri }, none); Up(s, 0, n); var a = Put(s, 0, Axe); Put(s, 0, Kuri); int z = a.Zone; Use(s, n, Kuri); c(s.Mon(0, Kuri)!.Zone == 2 && a.Zone == z, $"moved to zone {s.Mon(0, Kuri)!.Zone}"); c(!Can(s, n), "once per turn"); Turn(s, 2); s.D.Flags["blocked0"] = 1 << 1 | 1 << 3; c(!Can(s, n), "a zone that can't be used is no place to go");
        });
        T("P20 Shield Spear", c => { const string n = "Shield Spear"; var s = T3(new[] { n }, new[] { Axe }); var a = Put(s, 1, Axe); SetTrap(s, 0, n); Use(s, n, Axe); c(s.D.Atk(a) == 2100 && s.D.Def(a) == 1550, "+400/+400"); Turn(s); c(s.D.Atk(a) == 1700, "until the end of the turn"); });
        T("P20 Spatial Collapse", c =>
        {
            const string n = "Spatial Collapse"; Sc N(int monsters, params string[] hand) { var s = T3(new[] { n, Kuri, Kuri, Kuri, Kuri, Skull, Axe, Jar, Valley, "Yami" }, new[] { Axe }); Up(s, 0, n); for (int i = 0; i < monsters; i++) Put(s, 0, Kuri); Hand(s, 0, hand); return s; }
            var f = N(4, Skull, Axe, Jar); c(!May(f, Act.Summon, Axe) && !May(f, Act.SetSpell, Jar), "5 cards: no more"); c(May(f, Act.Summon, Skull), "a Tribute Summon stays at 5"); var o = N(3, Axe, Jar); c(May(o, Act.Summon, Axe) && May(o, Act.SetSpell, Jar), "4 cards: one more");
            var q = N(3, "Yami"); Up(q, 0, Valley); c(Can(q, "Yami"), "a Field Spell replaces the old one"); var k = T3(new[] { n, Kuri }, new[] { Axe, Skull, BE }); Up(k, 0, n); for (int i = 0; i < 4; i++) k.D.Place(k.D.P(0).Deck.First(z => z.Name == Elf), 0, Loc.Monster); Turn(k); Put(k, 1, Axe); Hand(k, 0, Kuri); ToBattle(k); Direct1(k, Axe); c(HasKuri(k), "a monster's effect from the hand is no card on the field");
        });
        T("P20 The Gift of Greed", c => { const string n = "The Gift of Greed"; var s = T3(new[] { n }, none); SetTrap(s, 0, n); Use(s, n); c(s.D.P(1).Hand.Count == 2, "2 drawn"); var e = T3(new[] { n }, none); SetTrap(e, 0, n); foreach (var k in e.D.P(1).Deck.Skip(1).ToList()) e.D.P(1).Deck.Remove(k); c(!Can(e, n), "1 card left: they can't draw 2"); });
        T("P20 The Transmigration Prophecy", c =>
        {
            const string n = "The Transmigration Prophecy"; var s = T3(new[] { n, Kuri }, new[] { Skull }); Gy(s, 0, Kuri); Gy(s, 1, Skull); SetTrap(s, 0, n); s.D.RefreshPrompt(); s.Do(Act.Activate, n); Go(s, Kuri, Skull); c(s.D.P(0).Deck.Any(k => k.Name == Kuri) && s.D.P(1).Deck.Any(k => k.Name == Skull), "back into both Decks"); c(!Can(s, n), "gone");
            var v = T3(new[] { n, Kuri, Axe, Valley }, new[] { Skull }); Up(v, 0, Valley); Gy(v, 0, Kuri); Gy(v, 0, Axe); SetTrap(v, 0, n); c(!Can(v, n), "Necrovalley");
        });
        T("P20 Unity", c =>
        {
            const string n = "Unity"; var s = T3(new[] { n, Axe, Elf, Skull }, none); var a = Put(s, 0, Axe); Put(s, 0, Elf); Put(s, 0, Skull, set: true); Hand(s, 0, n); Use(s, n, Axe); c(s.D.Def(a) == 1150 + 2000, $"face-up ones only ({s.D.Def(a)})"); Turn(s); c(s.D.Def(a) == 1150, "until the end of the turn");
        });
        T("P20 Unleash Your Power!", c =>
        {
            const string n = "Unleash Your Power!"; var s = T3(new[] { n, Gem, Gem }, new[] { "Compulsory Evacuation Device" }); var g = Put(s, 0, Gem); Hand(s, 0, n); int sum = 0; s.D.OnEvent += e => { if (e.Kind == EvKind.Summoned) sum++; }; Use(s, n); c(g.IsEffectMonster() && sum == 0, "an Effect Monster, not Summoned"); var late = Put(s, 0, Gem); c(!late.IsEffectMonster(), "not one that comes later"); Turn(s); c(!g.FaceUp && late.FaceUp, "Set in the End Phase");
            var e2 = T3(new[] { n, Axe }, none); Put(e2, 0, Axe); Hand(e2, 0, n); c(!Can(e2, n), "no Gemini");
        });

        foreach (var b in new[] { Brain.Classic, Brain.Plus })
            T($"P20 CPU {b}: Mass Driver, Card Shuffle, Senet Switch, Gift Card, The Gift of Greed", c =>
            {
                int Uses(Sc s, string n) { int k = 0; s.D.OnEvent += e => { if (e.Kind == EvKind.Activated && e.Card?.Name == n) k++; }; s.CpuPlays(new Ai(1, 1, b)); return k; }
                Sc N(string n) { var s = T3(new[] { Skull }, new[] { n, Axe, Kuri }); Turn(s); Up(s, 1, n); Hand(s, 1); return s; }
                var m = N("Mass Driver"); Put(m, 0, Skull); Put(m, 1, Axe); m.D.RefreshPrompt(); c(Uses(m, "Mass Driver") == 0, "keeps its attacker"); var k = N("Mass Driver"); Put(k, 0, Skull); Put(k, 1, Axe); k.D.P(0).Lp = 400; k.D.RefreshPrompt(); Uses(k, "Mass Driver"); if (b == Brain.Plus) c(k.D.Over && k.D.Winner == 1, "but it wins with it");
                foreach (var n in new[] { "Card Shuffle", "Senet Switch" }) { var s = N(n); Put(s, 1, Axe); s.D.RefreshPrompt(); c(Uses(s, n) == 0, $"{n}: nothing to gain"); }
                foreach (var n in new[] { "Gift Card", "The Gift of Greed" }) { var s = T3(new[] { Mst }, new[] { n }); SetTrap(s, 1, n); Hand(s, 0, Mst); int used = 0; s.D.OnEvent += e => { if (e.Kind == EvKind.Activated && e.Card?.Name == n) used++; }; s.D.RefreshPrompt(); s.Do(Act.Activate, Mst); var ai = new Ai(1, 1, b); for (int g = 0; g < 60 && s.D.Pending is { Kind: not Ask.Main } p; g++) if (p.Player == 1) s.D.Submit(ai.Decide(s.D)); else Go1(s); c(used == 0 && InGy(s, 1, n), $"{n}: lost to Mystical Space Typhoon rather than used"); }
            });

        // ------------------------------------------------------------------ Deck face-up / odd rules

        T("P20 Convulsion of Nature", c =>
        {
            const string n = "Convulsion of Nature"; var s = T3(new[] { n, Mst, Pot }, none); var seen = new List<string>(); var d = s.D.P(1).Deck; var bottom = d[^1]; var top = d[0]; s.D.OnEvent += e => { if (e.Kind == EvKind.Revealed && e.Cards is { Count: 1 }) seen.Add(e.Cards[0].Name); };
            Play(s, 0, n); c(s.D.P(1).Deck[0] == bottom && s.D.P(1).Deck[^1] == top, "the Decks are turned over"); c(seen.Contains(bottom.Name), "the top card is seen"); int k1 = seen.Count; Play(s, 0, Pot); c(seen.Count > k1, "and the next one after a draw");
            var bot = s.D.P(1).Deck[^1]; Play(s, 0, Mst, n); c(s.D.P(1).Deck[0] == bot, "turned back once it is gone");
        });
        T("P20 Pole Position", c =>
        {
            const string n = "Pole Position"; var s = T3(new[] { n, Skull, Axe, Axe }, new[] { "Dark Hole", Mst }); Up(s, 0, n).Vars["stay"] = 1; s.D.Flags[$"pole{s.D.P(0).Spells.First(z => z?.Name == n)!.Uid}"] = 1; Put(s, 0, Skull); Put(s, 0, Axe); Turn(s); Play(s, 1, "Dark Hole"); c(s.Mon(0, Skull) != null && s.Mon(0, Axe) == null, "the highest ATK is unaffected by Spells"); Put(s, 0, Axe); Play(s, 1, Mst, n); c(s.Mon(0, Skull) == null && s.Mon(0, Axe) != null, "it is destroyed once Pole Position leaves");
            var t = T3(new[] { n, Skull, Axe }, new[] { "Dark Hole" }); Up(t, 0, n); Put(t, 0, Skull); var a = Put(t, 0, Axe); t.D.Boost(a, 1500); Turn(t); a.TempAtk = 1500; Play(t, 1, "Dark Hole"); c(t.Mon(0, Axe) != null && t.Mon(0, Skull) == null, "by its ATK now, not the printed one");
            var q = T3(new[] { n, Skull, Axe, AoD }, none); Up(q, 0, n); Put(q, 0, Skull); var x = Put(q, 0, Axe); Hand(q, 0, AoD); Use(q, AoD, Axe); c(q.D.Atk(x) == 2700, $"an Equip Spell doesn't loop ({q.D.Atk(x)})");
        });

        // ------------------------------------------------------------------ Continuous Spell/Trap rules

        T("P20 Chain Summoning", c =>
        {
            const string n = "Chain Summoning"; var s = T3(new[] { n, Jar, "Gift Card", Kuri, Axe, Elf, Elf }, none); SetTrap(s, 0, Jar); SetTrap(s, 0, "Gift Card"); Hand(s, 0, n, Kuri, Axe, Elf); c(!Can(s, n), "not as Chain Link 1"); s.D.RefreshPrompt(); s.Do(Act.Activate, Jar); bool w = false, u = false; for (int g = 0; g < 40 && s.D.Pending is { Kind: not Ask.Main }; g++) { if (!w && Offers(s, "Gift Card")) { c(!Offers(s, n), "nor 2"); w = true; s.Respond("Gift Card"); } else if (!u && Offers(s, n)) { u = true; s.Respond(n); } else Go1(s); }
            c(u, "Chain Link 3"); foreach (var m in new[] { Kuri, Axe, Elf }) { s.D.RefreshPrompt(); c(May(s, Act.Summon, m), m); s.Do(Act.Summon, m); Go(s); } Hand(s, 0, Elf); c(!May(s, Act.Summon, Elf), "3 in all");
        });
        T("P20 Kaiser Colosseum", c =>
        {
            const string n = "Kaiser Colosseum"; var s = T3(new[] { n, Axe }, new[] { Axe, Skull, Kuri, "Monster Reborn", BE }); Up(s, 0, n); Put(s, 0, Axe); Turn(s); Put(s, 1, Kuri); Hand(s, 1, Axe, Skull, "Monster Reborn"); Gy(s, 1, BE); c(!May(s, Act.Summon, Axe) && !May(s, Act.Set, Axe), "no more than you control"); c(May(s, Act.Summon, Skull), "a Tribute Summon doesn't exceed it");
            c(!Can(s, "Monster Reborn"), "no Special Summon either"); var e = T3(new[] { n }, new[] { Axe }); Up(e, 0, n); Turn(e); Hand(e, 1, Axe); c(May(e, Act.Summon, Axe), "you control none: no limit"); var y = T3(new[] { n, Axe, Kuri }, none); Up(y, 0, n); Put(y, 0, Axe); Hand(y, 0, Kuri); c(May(y, Act.Summon, Kuri), "you aren't limited");
        });
        T("P20 Linear Accelerator Cannon", c =>
        {
            const string n = "Linear Accelerator Cannon"; var s = T3(new[] { n, Skull, Pot, "Mass Driver", Kuri }, none); Put(s, 0, Skull); Put(s, 0, Kuri); Up(s, 0, "Mass Driver"); Hand(s, 0, n, Pot); Use(s, n, Skull); c(Lp(s, 1) == 6750, "half of 2500"); c(!Can(s, Pot), "no other Spell Card"); c(Can(s, "Mass Driver"), "the effect of a face-up one still works"); Turn(s, 2); Hand(s, 0, Pot); c(Can(s, Pot), "this turn only");
            const string Jam = "Magic Jammer"; var j = T3(new[] { n, Skull, Pot }, new[] { Jam, Kuri }); Put(j, 0, Skull); SetTrap(j, 1, Jam); Hand(j, 1, Kuri); Hand(j, 0, n, Pot); j.D.RefreshPrompt(); j.Do(Act.Activate, n); c(With(j, Jam) && Lp(j, 1) == 8000, "negated"); c(!Can(j, Pot), "it was activated all the same");
        });
        T("P20 Self-Destruct Button", c => { const string n = "Self-Destruct Button"; var s = T3(new[] { n }, none); SetTrap(s, 0, n); s.D.P(0).Lp = 1001; c(!Can(s, n), "6999"); s.D.P(0).Lp = 1000; s.D.RefreshPrompt(); s.Do(Act.Activate, n); Go(s); c(s.D.Over && s.D.Winner == -1, $"a draw ({s.D.Winner})"); });
        T("P20 Xing Zhen Hu", c =>
        {
            const string n = "Xing Zhen Hu"; var s = T3(new[] { n, Mst }, new[] { Jar, "Waboku" }); SetTrap(s, 0, n); SetTrap(s, 1, Jar); c(!Can(s, n), "needs 2 Set cards"); SetTrap(s, 1, "Waboku"); s.D.RefreshPrompt(); s.Do(Act.Activate, n); Go(s, Jar, "Waboku"); Turn(s); c(!Can(s, Jar) && !Can(s, "Waboku"), "neither can be activated"); Turn(s); Play(s, 0, Mst, n); Turn(s); c(Can(s, Jar), "until it leaves");
        });
    }
    static void Direct1(Sc s, string a) { s.D.RefreshPrompt(); var p = s.D.Pending!; s.D.Submit(new Command(p.Player, new[] { p.Options.FindIndex(o => o.Act == Act.Attack && o.Card?.Name == a) })); }
    /// Kuriboh is offered at some window of this attack.
    static bool HasKuri(Sc s) { for (int g = 0; g < 60 && s.D.Pending is { Kind: not (Ask.Main or Ask.Battle) }; g++) { if (Offers(s, "Kuriboh")) return true; Go1(s); } return false; }
}
