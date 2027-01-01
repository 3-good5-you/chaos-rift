using PoC.Engine;
using Sc = PoC.Check.Scenarios.Sc;

namespace PoC.Check;

/// 3.0 expansion, patch 9: every card of the groups "Spell Counters", "Other counters" and "A-Counters (Alien)" against its text.
static partial class LabTests
{
    static void Patch9(Action<string, Action<Action<bool, string>>> T)
    {
        const string Skull = "Summoned Skull", Kuri = "Kuriboh", Mst = "Mystical Space Typhoon", Pot = "Pot of Greed", Jar = "Jar of Greed", Jam = "Magic Jammer", Moon = "Book of Moon", Off = "Offerings to the Doomed", Macro = "Macro Cosmos",
            Reborn = "Monster Reborn", Valley = "Necrovalley", Lib = "Royal Magical Library", Brk = "Breaker the Magical Warrior", Buster = "Buster Blader", Wall = "Giant Soldier of Stone", Hole = "Dark Hole", Fang = "Silver Fang", Goblin = "Blindly Loyal Goblin",
            White = "Skilled White Magician", App = "Apprentice Magician", Stone = "Pitch-Black Power Stone", Puppet = "Magical Marionette", Blast = "Blast Magician", Cerb = "Mythical Beast Cerberus", Red = "Dark Red Enchanter", Exem = "Magical Exemplar",
            Flame = "Legendary Flame Lord", Tower = "Tower of Babel", Valk = "Dark Valkyria", Egg = "Miracle Jurassic Egg", Uraby = "Uraby", Rex = "Two-Headed King Rex", Tyranno = "Ultimate Tyranno",
            Altus = "Cloudian - Altus", Sheep = "Cloudian - Sheep Cloud", Ball = "Cloudian - Smoke Ball", Storm = "Cloudian - Storm Dragon",
            Warrior = "Alien Warrior", Grey = "Alien Grey", Hunter = "Alien Hunter", Hypno = "Alien Hypno", Mars = "Alien Mars", Mother = "Alien Mother", Psychic = "Alien Psychic", ASkull = "Alien Skull", Telepath = "Alien Telepath",
            Gang = "Cosmic Horror Gangi'el", Beam = "Brainwashing Beam", Mass = "Mass Hypnosis", Incub = "\"A\" Cell Incubator", Scatter = "\"A\" Cell Scatter Burst", Deton = "Detonator Circle \"A\"", Warp = "Interdimensional Warp";
        string[] none = Array.Empty<string>();
        void Ctr(Card c, int n, string kind = "spell") => c.Vars["ctr:" + kind] = n;
        int Sp(Card c) => c.Counters("spell");
        int A(Card c) => c.Counters("a");
        int Fog(Card c) => c.Counters("fog");
        bool CanSs(Sc s, string card) { s.D.RefreshPrompt(); return s.D.Pending!.Options.Any(o => o.Act == Act.Special && o.Card?.Name == card); }
        bool CanNs(Sc s, string card, Act a = Act.Summon) { s.D.RefreshPrompt(); return s.D.Pending!.Options.Any(o => o.Act == a && o.Card?.Name == card); }
        void Ss(Sc s, string card, params string[] want) { s.D.RefreshPrompt(); s.Do(Act.Special, card); Go(s, want); }
        void Ns(Sc s, string card, params string[] want) { Hand(s, s.D.TurnPlayer, card); s.D.RefreshPrompt(); s.Do(Act.Summon, card); Go(s, want); }
        // a card `owner` owns on `side`'s field
        Card On(Sc s, int owner, int side, string name) { var c = Put(s, owner, name); s.D.Place(c, side, Loc.Monster); c.FaceUp = true; c.Defense = false; return c; }
        void Fill(Sc s, int p) { while (s.D.FreeMonsterZones(p) > 0) Put(s, p, Elf); s.D.RefreshPrompt(); }
        int FxAt(Sc s, string card, string text) { s.D.RefreshPrompt(); return s.D.Pending!.Options.FindIndex(o => o.Act == Act.Activate && o.Card?.Name == card && o.Text?.Contains(text) == true); }
        void Fx(Sc s, string card, string text, params string[] want) { int i = FxAt(s, card, text); if (i < 0) throw new Exception($"no '{text}' of {card} in {s.D.Pending}"); s.D.Submit(new Command(s.D.Pending!.Player, new[] { i })); Go(s, want); }
        // what the next Pick offers (names), not answered
        List<string> Choice(Sc s) { for (int g = 0; g < 40 && s.D.Pending is { Kind: not (Ask.Pick or Ask.Main or Ask.Battle) }; g++) Go1(s); return s.Has(Ask.Pick) ? s.D.Pending!.Options.Where(o => o.Card != null).Select(o => o.Card!.Name).ToList() : new(); }
        void Pos(Sc s, Card m, bool defense, Card? by = null) => s.D.ChangePosition(m, defense, by: by).GetAwaiter().GetResult();
        void Drain(Sc s, int p) { SetTrap(s, p, "Skill Drain", up: true); s.D.RefreshPrompt(); }

        // ------------------------------------------------------------------ 17 Spell Counters

        foreach (var (n, per, max) in new[] { (Puppet, 1, 99), (White, 1, 3), (Blast, 1, 99), (Cerb, 1, 99), (Red, 1, 99), (Exem, 2, 99), (Flame, 1, 99) })
            T($"P9 {n}: Spell Counters", c =>
            {
                var s = T3(new[] { n, Pot, Pot, Jar, "Messenger of Peace" }, new[] { Pot, Jam, Kuri }); var m = Put(s, 0, n); Hand(s, 0, Pot); Use(s, Pot); c(Sp(m) == per, $"your Spell: {Sp(m)}");
                SetTrap(s, 0, Jar); Use(s, Jar); c(Sp(m) == per, "not for a Trap");
                Hand(s, 1, Kuri); SetTrap(s, 1, Jam); Hand(s, 0, Pot); Chain(s, Pot, Jam); c(InGy(s, 1, Jam) && Sp(m) == per, $"not for a negated activation: {Sp(m)}");
                Until(s, 1); Hand(s, 1, Pot); Use(s, Pot); c(Sp(m) == Math.Min(max, 2 * per), $"their Spell: {Sp(m)}");
                var t = T3(new[] { n, Pot, "Messenger of Peace" }, none); m = Put(t, 0, n); Ctr(m, 3); Hand(t, 0, "Messenger of Peace"); Use(t, "Messenger of Peace"); c(Sp(m) == Math.Min(max, 3 + per), $"max. {max}: {Sp(m)}");
                var d = T3(new[] { n, Pot }, new[] { Moon }); m = Put(d, 0, n, set: true); Hand(d, 0, Pot); Use(d, Pot); c(Sp(m) == 0, "not while face-down");
                m.FaceUp = true; m.Defense = false; Ctr(m, 2); Hand(d, 0, none); SetTrap(d, 1, Moon); Until(d, 1); Use(d, Moon, n); c(!m.FaceUp && Sp(m) == 0, "turned face-down it loses them");
            });
        T("P9 Magical Marionette", c =>
        {
            var s = T3(new[] { Puppet }, new[] { Wall }); var m = Put(s, 0, Puppet); var w = Put(s, 1, Wall, set: true); Ctr(m, 1); c(!Can(s, Puppet), "1 counter"); Ctr(m, 3); c(s.D.Atk(m) == 2600, $"+200 each: {s.D.Atk(m)}"); Use(s, Puppet, Wall); c(w.Loc == Loc.Grave && Sp(m) == 1, "a face-down one destroyed for 2");
        });
        T("P9 Skilled White Magician", c =>
        {
            foreach (int from in new[] { 0, 1, 2 })
            {
                var s = T3(new[] { White, Buster }, none); var m = Put(s, 0, White); Fill(s, 0); if (from == 1) Hand(s, 0, Buster); else if (from == 2) Gy(s, 0, Buster);
                Ctr(m, 2); c(!Can(s, White), "2 counters"); Ctr(m, 3); Use(s, White); c(m.Loc == Loc.Grave && s.Mon(0, Buster) != null, $"Buster Blader, all zones full (from {from})");
            }
            var t = T3(new[] { White }, none); Ctr(Put(t, 0, White), 3); c(!Can(t, White), "no Buster Blader");
            var u = T3(new[] { White, Buster }, none); Ctr(Put(u, 0, White), 3); c(Can(u, White) && !Can(NoTribute(u), White), "cannot be Tributed");
            var v = NoSpecial(T3(new[] { White, Buster }, none)); Ctr(Put(v, 0, White), 3); c(!Can(v, White), "not when you can't Special Summon");
            var x = T3(new[] { Buster }, new[] { White }); var st = On(x, 1, 0, White); Ctr(st, 3); Use(x, White); c(st.Loc == Loc.Grave && x.Mon(0, Buster) != null, "a stolen one uses your Deck");
        });
        T("P9 Apprentice Magician: Summoned", c =>
        {
            var s = T3(new[] { App, White, Brk, Lib, Kuri, Stone }, new[] { Cerb, Puppet }); Ctr(Put(s, 0, White), 3); var b = Put(s, 0, Brk); Put(s, 0, Kuri); Put(s, 1, Cerb); Put(s, 1, Puppet, set: true); SetTrap(s, 0, Stone, up: true); Hand(s, 0, App);
            s.D.RefreshPrompt(); s.Do(Act.Summon, App); var l = Choice(s); c(l.OrderBy(k => k).SequenceEqual(new[] { Brk, Cerb, Stone }), $"only cards that can hold another one: {string.Join(", ", l)}"); Go(s, Brk); c(Sp(b) == 1, "placed");
            var t = T3(new[] { App, Kuri }, none); Put(t, 0, Kuri); Ns(t, App); c(t.Mon(0, App) != null && t.Has(Ask.Main), "nothing to place it on");
            var f = T3(new[] { App, Lib }, none); var lib = Put(f, 0, Lib); FlipIt(f, App, Lib); c(Sp(lib) == 1, "Flip Summoned");
        });
        T("P9 Apprentice Magician: destroyed by battle", c =>
        {
            foreach (int k in new[] { 0, 1, 2 })
            {
                var s = T3(new[] { App, App, Macro, Elf }, new[] { Skull }); if (k == 1) SetTrap(s, 0, Macro, up: true); if (k == 2) NoSpecial(s); Put(s, 0, App); Until(s, 1); Put(s, 1, Skull); Hit(s, Skull, App, "Yes", App);
                var m = s.D.P(0).MonstersOnField.FirstOrDefault(); c(k == 2 ? m == null : m is { Name: App, FaceUp: false, Defense: true }, $"case {k}: {m}");
            }
            var t = T3(new[] { App, App }, new[] { Off }); var a = Put(t, 0, App); Until(t, 1); Hand(t, 1, Off); Use(t, Off, App); c(a.Loc == Loc.Grave && !t.D.P(0).MonstersOnField.Any(), "not by an effect");
            var u = T3(new[] { App, App, Skull }, none); Put(u, 0, Skull); Fill(u, 0); On(u, 0, 1, App); Hit(u, Skull, App); c(InGy(u, 0, App) && u.D.P(0).MonstersOnField.Count() == 5, "their control, your zones full");
        });
        T("P9 Pitch-Black Power Stone", c =>
        {
            var s = T3(new[] { Stone, Brk, Lib }, none); var st = SetTrap(s, 0, Stone); Use(s, Stone); c(st.FaceUp && Sp(st) == 3, $"activated with {Sp(st)}"); c(!Can(s, Stone), "nothing can hold one");
            var b = Put(s, 0, Brk); Use(s, Stone, Brk); c(Sp(b) == 1 && Sp(st) == 2, "one moved"); var l = Put(s, 0, Lib); c(!Can(s, Stone), "once per turn"); Until(s, 1); c(!s.D.CanActivate(st, 0, 1) && !s.D.CanActivate(st, 0), "not in their turn"); Until(s, 0); Use(s, Stone, Lib); c(Sp(l) == 1 && Sp(st) == 1, "the next turn"); Until(s, 1); Until(s, 0); Use(s, Stone, Lib); c(Sp(l) == 2 && st.Loc == Loc.Grave, "the last one: destroyed");
            var t = T3(new[] { Stone, Brk }, new[] { Mst }); st = SetTrap(t, 0, Stone); l = Put(t, 0, Brk); Use(t, Stone); SetTrap(t, 1, Mst); Chain(t, Stone, Mst); c(st.Loc == Loc.Grave && Sp(l) == 0, $"destroyed in response: nothing moves ({st.Loc} {Sp(l)})");
            var u = T3(new[] { Stone, "Exhausting Spell" }, none); st = SetTrap(u, 0, Stone); Use(u, Stone); SetTrap(u, 0, "Exhausting Spell"); Use(u, "Exhausting Spell"); c(st.Loc == Loc.Grave, "destroyed when another card removes them");
        });
        T("P9 Mega Ton Magical Cannon", c =>
        {
            const string n = "Mega Ton Magical Cannon";
            var s = T3(new[] { n, Puppet, Blast }, new[] { Skull, Wall, Mst, Lib }); var a = Put(s, 0, Puppet); var b = Put(s, 0, Blast); Hand(s, 0, n); Ctr(a, 6); Ctr(b, 4); c(!Can(s, n), "nothing on their side"); Put(s, 1, Skull); Put(s, 1, Wall, set: true); SetTrap(s, 1, Mst); var l = Put(s, 1, Lib); Ctr(b, 3); Ctr(l, 3); c(!Can(s, n), "9 of yours"); Ctr(b, 5); Use(s, n);
            c(!s.D.P(1).FieldCards.Any() && s.D.P(0).MonstersOnField.Count() == 2 && Sp(a) + Sp(b) == 3, $"their field gone, {Sp(a) + Sp(b)} left");   // 11 - 10, and each gets one for the Cannon itself
        });
        T("P9 Exhausting Spell", c =>
        {
            const string n = "Exhausting Spell";
            var s = T3(new[] { n, Puppet }, new[] { Lib }); SetTrap(s, 0, n); var a = Put(s, 0, Puppet); var b = Put(s, 1, Lib); c(!Can(s, n), "none on the field"); Ctr(a, 4); Ctr(b, 2); Ctr(a, 1, "fog"); Use(s, n); c(Sp(a) == 0 && Sp(b) == 0 && Fog(a) == 1, "both sides, only Spell Counters");
        });
        T("P9 Magical Plant Mandragola", c =>
        {
            var s = T3(new[] { "Magical Plant Mandragola", Brk, White, Kuri }, new[] { Lib, Puppet }); var b = Put(s, 0, Brk); Ctr(b, 1); var w = Put(s, 0, White, set: true); var k = Put(s, 0, Kuri); var l = Put(s, 1, Lib); var p = Put(s, 1, Puppet);
            var m = FlipIt(s, "Magical Plant Mandragola"); c(Sp(l) == 1 && Sp(p) == 1 && Sp(b) == 1 && Sp(w) == 0 && Sp(k) == 0 && Sp(m) == 0, $"{Sp(l)} {Sp(p)} {Sp(b)} {Sp(w)} {Sp(k)} {Sp(m)}");
        });
        T("P9 Armor Exe", c =>
        {
            const string n = "Armor Exe";
            var s = T3(new[] { n, Lib }, none); var l = Put(s, 0, Lib); Ctr(l, 3); Ns(s, n); c(s.Mon(0, n) is { } e0 && !CanHit(s, n), "not in the turn it is Summoned"); Until(s, 1); c(Sp(l) == 2, $"their Standby Phase: {Sp(l)}"); Until(s, 0); c(Sp(l) == 1 && s.Mon(0, n) != null && CanDirect(s, n), "yours; it attacks"); Main2(s); s.EndTurn(); Go(s, "No"); c(s.Mon(0, n) == null && Sp(l) == 1, "not paid: destroyed");
            var t = T3(new[] { n }, new[] { Lib }); Put(t, 0, n); l = Put(t, 1, Lib); Ctr(l, 3); Until(t, 1); c(InGy(t, 0, n) && Sp(l) == 3, "their counters don't pay");
        });
        T("P9 Miracle Restoring", c =>
        {
            const string n = "Miracle Restoring";
            foreach (var who in new[] { "Dark Magician", Buster })
            {
                var s = T3(new[] { n, Puppet, who }, none); SetTrap(s, 0, n); var p = Put(s, 0, Puppet); Ctr(p, 2); c(!Can(s, n), "empty GY"); Gy(s, 0, who); Ctr(p, 1); c(!Can(s, n), "1 counter"); Ctr(p, 2); Use(s, n, who); c(s.Mon(0, who) != null && Sp(p) == 0, who);
            }
            var t = NoSpecial(T3(new[] { n, Puppet, Buster }, none)); SetTrap(t, 0, n); Ctr(Put(t, 0, Puppet), 2); Gy(t, 0, Buster); c(!Can(t, n), "not when you can't Special Summon");
        });
        T("P9 Anti-Spell", c =>
        {
            foreach (int k in new[] { 2, 1 })
            {
                var s = T3(new[] { "Anti-Spell", Puppet }, new[] { Pot, Jar }); SetTrap(s, 0, "Anti-Spell"); var p = Put(s, 0, Puppet); Until(s, 1); Ctr(p, k); Hand(s, 1, Pot); s.D.RefreshPrompt(); s.Do(Act.Activate, Pot);
                bool used = With(s, "Anti-Spell"); c(used == (k == 2), $"{k} counters: {used}"); c(HandN(s, 1) == (k == 2 ? 0 : 2) && InGy(s, 1, Pot) && Sp(p) == (k == 2 ? 0 : 2), $"{k}: hand {HandN(s, 1)}, {Sp(p)} counters");
               
            }
            var t = T3(new[] { "Anti-Spell", Puppet }, new[] { Jar }); SetTrap(t, 0, "Anti-Spell"); Ctr(Put(t, 0, Puppet), 2); Until(t, 1); SetTrap(t, 1, Jar); t.D.RefreshPrompt(); t.Do(Act.Activate, Jar); c(!With(t, "Anti-Spell"), "not a Trap");
        });
        T("P9 Legendary Flame Lord", c =>
        {
            const string Ord = "Incandescent Ordeal";
            var s = T3(new[] { Flame, Ord, Puppet, Reborn }, new[] { Skull, Wall, Mst }); Hand(s, 0, Flame, Ord, Elf); c(!CanNs(s, Flame) && !Can(s, Ord), "Levels 4 of 7"); Hand(s, 0, Flame, Ord, Elf, Elf); Use(s, Ord, Flame, Elf, Elf); var f = s.Mon(0, Flame); c(f != null, "Ritual Summoned"); if (f == null) return;
            Put(s, 0, Puppet); Put(s, 1, Skull); Put(s, 1, Wall, set: true); var b = SetTrap(s, 1, Mst); Ctr(f, 2); c(!Can(s, Flame), "2 counters"); Ctr(f, 4); Use(s, Flame); c(s.D.Players.SelectMany(p => p.MonstersOnField).Single() == f && Sp(f) == 1 && b.OnField, "every other monster");
            var t = T3(new[] { Flame, Reborn }, none); Gy(t, 0, Flame); Hand(t, 0, Reborn); c(!Can(t, Reborn), "only by Ritual Summon");
        });
        T("P9 Tower of Babel", c =>
        {
            foreach (int by in new[] { 0, 1 })
            {
                var s = T3(new[] { Tower, Pot }, new[] { Pot }); var w = SetTrap(s, 0, Tower, up: true); Ctr(w, 2); if (by == 1) Until(s, 1); Hand(s, by, Pot); Use(s, Pot); c(Sp(w) == 3 && w.OnField, "the 3rd"); Gy(s, by, Elf); s.D.P(by).Deck.Add(s.D.P(by).Grave.First(k => k.Name == Pot)); s.D.P(by).Grave.RemoveAll(k => k.Name == Pot); s.D.P(by).Deck[^1].Loc = Loc.Deck; Hand(s, by, Pot); Use(s, Pot);
                c(w.Loc == Loc.Grave && Lp(s, by) == 5000 && Lp(s, 1 - by) == 8000, $"the 4th, by {by}: {Lp(s, 0)}/{Lp(s, 1)}");
            }
            var t = T3(new[] { Tower, App }, none); var tw = SetTrap(t, 0, Tower, up: true); Ctr(tw, 3); Ns(t, App, Tower); c(tw.Loc == Loc.Grave && Lp(t, 0) == 8000 && Lp(t, 1) == 8000, "the 4th by a monster: destroyed, no damage");
            var u = T3(new[] { Tower, Pot, Kuri }, new[] { Jam, Kuri }); tw = SetTrap(u, 0, Tower, up: true); Ctr(tw, 3); Hand(u, 0, Pot); Hand(u, 1, Kuri); SetTrap(u, 1, Jam); Chain(u, Pot, Jam); c(Sp(tw) == 3 && tw.OnField, "not for a negated Spell Card");
        });
        T("P9 Blast Magician", c =>
        {
            var s = T3(new[] { Blast }, new[] { Skull, Wall, Fang }); var m = Put(s, 0, Blast); var sk = Put(s, 1, Skull); Put(s, 1, Wall, set: true); Ctr(m, 1); c(!Can(s, Blast), "700: no target"); var fang = Put(s, 1, Fang); Ctr(m, 4);
            s.D.RefreshPrompt(); s.Do(Act.Activate, Blast); for (int g = 0; g < 9 && s.Has(Ask.Respond); g++) Go1(s); var o = s.D.Pending!.Options.Select(k => k.Text).ToList(); c(o.Count == 3 && o[2]!.StartsWith("2 "), $"2 to 4: {string.Join(" | ", o)}"); Go(s, "4 (ATK 2800 or less)", Skull); c(sk.Loc == Loc.Grave && Sp(m) == 0 && fang.OnField, "2500 for 4");
        });
        T("P9 Mythical Beast Cerberus", c =>
        {
            var s = T3(new[] { Cerb, Neo }, new[] { Kuri, Kuri, Skull }); var m = Put(s, 0, Cerb); Put(s, 0, Neo); Ctr(m, 2); c(s.D.Atk(m) == 2400, "+500 each"); Put(s, 1, Kuri); Put(s, 1, Kuri); Hit(s, Neo, Kuri); Main2(s); c(Sp(m) == 2, "it didn't battle"); Until(s, 1); Until(s, 0); Hit(s, Cerb, Kuri); c(Sp(m) == 2, "until the end of the Battle Phase"); Main2(s); c(Sp(m) == 0, "it battled");
            Ctr(m, 3); Until(s, 1); Put(s, 1, Skull); Hit(s, Skull, Cerb); Main2(s); c(m.OnField && Sp(m) == 0, $"attacked: {m.Loc} {Sp(m)}");
        });
        T("P9 Dark Red Enchanter", c =>
        {
            var s = T3(new[] { Red, Kuri, Reborn }, new[] { Neo }); Put(s, 0, Kuri); Ns(s, Red); var m = s.Mon(0, Red)!; c(Sp(m) == 2 && s.D.Atk(m) == 2300, $"2 counters: {s.D.Atk(m)}"); c(!Can(s, Red), "empty hand"); Hand(s, 1, Neo, Elf); Use(s, Red); c(HandN(s, 1) == 1 && Sp(m) == 0, "1 discarded"); Ctr(m, 4); c(!Can(s, Red), "once per turn");
            var t = T3(new[] { Red, Reborn }, none); Gy(t, 0, Red); Hand(t, 0, Reborn); Use(t, Reborn, Red); c(Sp(t.Mon(0, Red)!) == 0, "none when Special Summoned");
        });
        T("P9 Magical Exemplar", c =>
        {
            var s = T3(new[] { Exem, App, App, Kuri }, none); var m = Put(s, 0, Exem); Hand(s, 0, Kuri); Gy(s, 0, App); Ctr(m, 1); c(!Can(s, Exem), "no Level 1 Spellcaster"); Ctr(m, 5); Use(s, Exem, "2", App); c(s.Mon(0, App) != null && Sp(m) == 4, $"Level 2 from the GY for 2, which places one ({Sp(m)})"); Hand(s, 0, App); c(!Can(s, Exem), "once per turn");
            var t = T3(new[] { Exem }, none); m = Put(t, 0, Exem); Ctr(m, 4); Hand(t, 0, Elf); c(Can(t, Exem), "Level 4 in the hand"); Fill(t, 0); c(!Can(t, Exem), "no free zone");
            var u = NoSpecial(T3(new[] { Exem }, none)); Ctr(Put(u, 0, Exem), 4); Hand(u, 0, Elf); c(!Can(u, Exem), "not when you can't Special Summon");
        });
        T("P9 Dark Valkyria", c =>
        {
            const string Pl = "Place a Spell Counter", Rm = "Remove";
            var s = T3(new[] { Valk, Valk }, new[] { Wall, Moon }); var v = Put(s, 0, Valk); var w = Put(s, 1, Wall, set: true); Ctr(v, 1); c(!Can(s, Valk), "a Normal Monster"); Ctr(v, 0); Gemini(s, Valk); c(FxAt(s, Valk, Rm) < 0, "no counter yet"); Fx(s, Valk, Pl); c(Sp(v) == 1 && s.D.Atk(v) == 2100, $"1 counter, {s.D.Atk(v)}"); c(FxAt(s, Valk, Pl) < 0, "only once"); Fx(s, Valk, Rm, Wall); c(w.Loc == Loc.Grave && Sp(v) == 0 && FxAt(s, Valk, Pl) < 0, "destroys");
            Until(s, 1); SetTrap(s, 1, Moon); Use(s, Moon, Valk); Until(s, 0); s.D.RefreshPrompt(); s.Do(Act.FlipSummon, Valk); Go(s); c(!Can(s, Valk), "Normal again"); Gemini(s, Valk); c(FxAt(s, Valk, Pl) >= 0, "a new stay face-up: once more");
            var t = T3(new[] { Valk }, new[] { Moon }); v = Put(t, 0, Valk); Gemini(t, Valk); SetTrap(t, 1, Moon); int i = FxAt(t, Valk, Pl); t.D.Submit(new Command(0, new[] { i })); c(With(t, Moon, Valk) && !v.FaceUp && Sp(v) == 0, "face-down in response: no counter");
        });

        // ------------------------------------------------------------------ 14 other counters

        T("P9 Ambush Fangs", c =>
        {
            const string n = "Ambush Fangs", Cobra = "Venom Cobra";
            foreach (int k in new[] { 0, 1, 2 })
            {
                var s = T3(new[] { n, Cobra, Kuri }, new[] { Skull, Neo }); SetTrap(s, 0, n); var m = Put(s, 0, k == 1 ? Kuri : Cobra, set: k == 2); Until(s, 1); var a = Put(s, 1, Skull); Put(s, 1, Neo); s.D.RefreshPrompt(); s.Do(Act.ToBattle); Go(s); s.Do(Act.Attack, Skull, m.Name);
                bool used = With(s, n); c(used == (k == 0), $"case {k}: {used}"); if (k == 0) c(m.OnField && a.Counters("venom") == 1 && Lp(s, 0) == 8000 && !CanHit(s, Neo), "attack negated, Battle Phase over, 1 Venom Counter");
            }
        });
        T("P9 B.E.S. Big Core", c =>
        {
            const string n = "B.E.S. Big Core";
            var s = T3(new[] { n, Kuri, Reborn }, new[] { "Blue-Eyes White Dragon", Kuri }); Put(s, 0, Kuri); Ns(s, n); var m = s.Mon(0, n)!; c(m.Counters() == 3, $"{m.Counters()} counters"); Put(s, 1, Kuri); Hit(s, n, Kuri); c(m.Counters() == 2, "it attacked"); Until(s, 1); Put(s, 1, "Blue-Eyes White Dragon"); Hit(s, "Blue-Eyes White Dragon", n); c(m.OnField && m.Counters() == 1 && Lp(s, 0) == 7300, "attacked: not destroyed"); Ctr(m, 0, ""); Until(s, 0); Until(s, 1); Hit(s, "Blue-Eyes White Dragon", n); c(m.Loc == Loc.Grave, "no counter left: destroyed");
            var t = T3(new[] { n, Reborn }, none); Gy(t, 0, n); Hand(t, 0, Reborn); Use(t, Reborn, n); c(t.Mon(0, n)!.Counters() == 0, "none when Special Summoned");
        });
        T("P9 B.E.S. Covered Core", c =>
        {
            const string n = "B.E.S. Covered Core"; bool win = false, lose = false;
            for (ulong seed = 1; seed <= 8; seed++)
            {
                var s = T3(new[] { n, Kuri, Kuri }, new[] { Skull, Kuri }, seed); Put(s, 0, Kuri); Put(s, 0, Kuri); Ns(s, n); var m = s.Mon(0, n)!; c(m.Counters() == 2, "2 counters"); Put(s, 1, Kuri); Hit(s, n, Kuri); c(s.D.CoinLog.Count == 1, "1 coin"); if (s.D.CoinLog.Count == 0) return; bool h = s.D.CoinLog[^1].heads; win |= h; lose |= !h; c(m.Counters() == (h ? 2 : 1), $"called right {h}: {m.Counters()}");
                Ctr(m, 0, ""); Until(s, 1); Put(s, 1, Skull).Vars["modatk"] = 1000; int coins = s.D.CoinLog.Count; Hit(s, Skull, n); c(m.Loc == Loc.Grave && s.D.CoinLog.Count == coins, "no counter: destroyed without a coin");
            }
            c(win && lose, "both results came up");
        });
        foreach (var n in new[] { "Cloudian - Acid Cloud", Altus, "Cloudian - Cirrostratus", "Cloudian - Turbulence", Storm })
            T($"P9 {n}: Fog Counters, battle, Defense Position", c =>
            {
                var s = T3(new[] { n, Sheep, Reborn, Ball }, new[] { Sheep, Ball, Skull }); Put(s, 0, Sheep); Put(s, 1, Sheep); Put(s, 1, Ball, set: true);
                if (n == Storm) { Hand(s, 0, n); c(!CanNs(s, n) && !CanNs(s, n, Act.Set) && !CanSs(s, n), "no Normal Summon"); Gy(s, 0, Ball); Ss(s, n); c(s.D.P(0).Banished.Count == 1, "1 banished"); } else Ns(s, n);
                var m = s.Mon(0, n)!; if (n != Storm) c(Fog(m) == 3, $"3 face-up Cloudians: {Fog(m)}"); Until(s, 1); Put(s, 1, Skull); Hit(s, Skull, n); c(m.OnField && Lp(s, 0) < 8000, "not destroyed by battle"); Until(s, 0); s.D.RefreshPrompt(); s.Do(Act.ChangePos, n); Go(s); c(m.Loc == Loc.Grave, "Defense Position: destroyed");
                if (n == Storm) return;
                Hand(s, 0, Reborn); Use(s, Reborn, n); c(s.Mon(0, n) is { } b && Fog(b) == 0, "none when Special Summoned");
            });
        T("P9 Cloudian - Acid Cloud", c =>
        {
            const string n = "Cloudian - Acid Cloud"; var s = T3(new[] { n }, new[] { Mst }); var m = Put(s, 0, n); var b = SetTrap(s, 1, Mst); Ctr(m, 1, "fog"); c(!Can(s, n), "1"); Ctr(m, 3, "fog"); Use(s, n, Mst); c(b.Loc == Loc.Grave && Fog(m) == 1, "a Spell/Trap for 2"); Ctr(m, 3, "fog"); c(!Can(s, n), "nothing to destroy");
        });
        T("P9 Cloudian - Altus", c =>
        {
            var s = T3(new[] { Altus }, new[] { Neo, Skull }); var m = Put(s, 0, Altus); var o = Put(s, 1, Skull); Hand(s, 1, Neo); Ctr(m, 1, "fog"); Ctr(o, 1, "fog"); c(!Can(s, Altus), "2"); Ctr(o, 3, "fog"); Use(s, Altus, Skull, Skull, Altus); c(HandN(s, 1) == 0 && Fog(m) + Fog(o) == 1, $"3 from anywhere: {Fog(m)}+{Fog(o)}"); Ctr(o, 3, "fog"); c(!Can(s, Altus), "empty hand");
        });
        T("P9 Cloudian - Cirrostratus", c =>
        {
            const string n = "Cloudian - Cirrostratus"; var s = T3(new[] { n }, new[] { Wall }); var m = Put(s, 0, n); var w = Put(s, 1, Wall, set: true); Ctr(m, 1, "fog"); c(!Can(s, n), "1"); Ctr(m, 2, "fog"); Use(s, n, Wall); c(w.Loc == Loc.Grave && Fog(m) == 0, "a monster for 2");
        });
        T("P9 Cloudian - Turbulence", c =>
        {
            const string n = "Cloudian - Turbulence";
            var s = T3(new[] { n, Ball }, none); var m = Put(s, 0, n); c(!Can(s, n), "0"); Ctr(m, 2, "fog"); Use(s, n); c(s.Mon(0, Ball) != null && Fog(m) == 1, "from the Deck"); c(!Can(s, n), "no more Smoke Ball");
            var t = T3(new[] { n }, new[] { Ball }); m = Put(t, 0, n); Ctr(m, 1, "fog"); c(!Can(t, n), "not from their Deck"); Gy(t, 1, Ball); Use(t, n); c(t.Mon(0, Ball) != null, "from their GY"); Ctr(m, 1, "fog"); Fill(t, 0); c(!Can(t, n), "no zone");
        });
        T("P9 Cloudian - Storm Dragon", c =>
        {
            var s = T3(new[] { Storm }, new[] { Wall, Skull }); Put(s, 0, Storm); var w = Put(s, 1, Wall, set: true); var k = Put(s, 1, Skull); Use(s, Storm, Wall, Skull); c(Fog(w) == 0 && Fog(k) == 1, $"a face-up one: {Fog(w)} {Fog(k)}"); c(!Can(s, Storm), "once per turn");
        });
        foreach (var (n, cost) in new[] { (Storm, new[] { Sheep }), ("Fenrir", new[] { Sheep, Ball }), ("Gaia Plate the Earth Giant", new[] { Wall, Wall }), ("Spell Striker", new[] { Pot }), ("Gigantes", new[] { Wall }), ("Inferno", new[] { "Fireyarou" }), ("Silpheed", new[] { "Harpie's Brother" }), ("Enishi, Shien's Chancellor", new[] { "The Six Samurai - Kamon", "The Six Samurai - Zanji" }), ("Evil Dragon Ananta", new[] { Grey }) })
            T($"P9 {n}: nothing can be banished under Necrovalley", c =>
            {
                var s = T3(cost.Prepend(n).Append(Valley).ToArray(), none); Hand(s, 0, n); foreach (var g in cost) Gy(s, 0, g); c(CanSs(s, n), "Special Summoned by banishing"); SetTrap(s, 0, Valley, up: true); c(!CanSs(s, n), "not free under Necrovalley");
            });
        T("P9 Cloudian Squall", c =>
        {
            var s = T3(new[] { "Cloudian Squall", Neo }, new[] { Skull, Wall }); Hand(s, 0, "Cloudian Squall"); Use(s, "Cloudian Squall"); var a = Put(s, 0, Neo); var b = Put(s, 1, Skull); var d = Put(s, 1, Wall, set: true); Until(s, 1); c(Fog(a) == 0, "not in theirs"); Until(s, 0); c(Fog(a) == 1 && Fog(b) == 1 && Fog(d) == 0, $"{Fog(a)} {Fog(b)} {Fog(d)}");
        });
        T("P9 Des Mosquito", c =>
        {
            const string n = "Des Mosquito";
            var s = T3(new[] { n, n, Reborn, Off }, new[] { Skull }); Ns(s, n); var m = s.Mon(0, n)!; c(m.Counters() == 2 && s.D.Atk(m) == 1500, $"Normal: {s.D.Atk(m)}"); Until(s, 1); Put(s, 1, Skull); Hit(s, Skull, n); c(m.OnField && m.Counters() == 1 && Lp(s, 0) == 7000, "a counter instead"); Until(s, 0); Until(s, 1); Hit(s, Skull, n); Until(s, 0); Until(s, 1); Hit(s, Skull, n); c(m.Loc == Loc.Grave, "then destroyed");
            Until(s, 0); Hand(s, 0, Reborn); Use(s, Reborn, n); c(m.Counters() == 2, "Special Summoned"); Hand(s, 0, Off); Use(s, Off, n); c(m.Loc == Loc.Grave, "an effect destroys it");
            var t = T3(new[] { n }, none); c(FlipIt(t, n).Counters() == 0, "none when Flip Summoned");
        });
        T("P9 Metal Shooter", c =>
        {
            const string n = "Metal Shooter";
            var s = T3(new[] { n, Kuri, Off, Hole, Reborn }, new[] { Skull }); Put(s, 0, Kuri); Ns(s, n); var m = s.Mon(0, n)!; c(m.Counters() == 2 && s.D.Atk(m) == 2400, $"{s.D.Atk(m)}"); Hand(s, 0, Off, Hole); Use(s, Off, n); c(m.OnField && m.Counters() == 1, "1 counter instead"); Put(s, 1, Skull); Until(s, 1); Hit(s, Skull, n); c(m.Loc == Loc.Grave, "battle destroys it");
            var t = T3(new[] { n, Reborn, Hole }, none); Gy(t, 0, n); Hand(t, 0, Reborn, Hole); Use(t, Reborn, n); c(t.Mon(0, n)!.Counters() == 0, "none when Special Summoned"); Use(t, Hole); c(InGy(t, 0, n), "no counter: destroyed");
        });
        T("P9 Fog Control", c =>
        {
            const string n = "Fog Control";
            var s = T3(new[] { n, Sheep }, new[] { Skull }); Hand(s, 0, n); var o = Put(s, 1, Skull, set: true); c(!Can(s, n), "no Cloudian"); Put(s, 0, Sheep); c(!Can(s, n), "nobody left to hold them"); o.FaceUp = true; o.Defense = false; Use(s, n, Sheep, Skull); c(Fog(o) == 3 && InGy(s, 0, Sheep), $"{Fog(o)}");
        });
        T("P9 Raging Cloudian", c =>
        {
            const string n = "Raging Cloudian";
            var s = T3(new[] { n, Altus }, new[] { Moon, "Enemy Controller", Wall }); SetTrap(s, 0, n); var m = Put(s, 0, Altus); s.D.RefreshPrompt(); s.Do(Act.ChangePos, Altus); c(With(s, n), "destroyed by its own effect"); c(m is { Loc: Loc.Monster, Defense: false } && Fog(m) == 1, $"back in Attack Position with {Fog(m)}"); if (m.Loc != Loc.Monster) return;
            Until(s, 1); Hand(s, 1, Moon, "Enemy Controller"); Use(s, Moon, Altus); c(m.FaceUp && !m.Defense && m.OnField, "Book of Moon doesn't turn it"); Use(s, "Enemy Controller", Altus); c(m.OnField && !m.Defense, "nor Enemy Controller"); Until(s, 0); s.D.RefreshPrompt(); s.Do(Act.ChangePos, Altus); Go(s); c(m.Loc == Loc.Grave, "you can still change it");
            var t = T3(new[] { n, Altus, Hole }, none); SetTrap(t, 0, n); Put(t, 0, Altus); Hand(t, 0, Hole); t.D.RefreshPrompt(); t.Do(Act.Activate, Hole); c(!With(t, n), "not by another effect");
            var u = NoSpecial(T3(new[] { n, Altus }, none)); SetTrap(u, 0, n); Put(u, 0, Altus); u.D.RefreshPrompt(); u.Do(Act.ChangePos, Altus); c(!With(u, n), "not when you can't Special Summon");
        });
        T("P9 Miracle Jurassic Egg: counters", c =>
        {
            var s = T3(new[] { Egg, Uraby, Rex, Uraby, Rex, Uraby, Tyranno, Off, Hole }, new[] { Rex, "Mirror Force", "Mystik Wok" }); var e = Put(s, 0, Egg); Put(s, 0, Uraby); Hand(s, 0, Off); Use(s, Off, Uraby); c(e.Counters() == 2, $"one: {e.Counters()}");
            Put(s, 0, Rex); Put(s, 0, Uraby); s.D.Destroy(s.D.P(0).MonstersOnField.Where(x => x != e).ToList()).GetAwaiter().GetResult(); c(e.Counters() == 4, $"two at the same time: once ({e.Counters()})");
            Hand(s, 0, Uraby, Rex); s.D.Discard(0, s.D.P(0).Hand.ToList(), null!).GetAwaiter().GetResult(); c(e.Counters() == 6, $"two discarded together ({e.Counters()})"); s.D.Destroy(new[] { Put(s, 1, Rex) }).GetAwaiter().GetResult(); c(e.Counters() == 6, "their GY doesn't count");
            var t = T3(new[] { Egg, Uraby, Rex, Tyranno, Macro }, none); e = Put(t, 0, Egg); Put(t, 0, Uraby); Put(t, 0, Rex); Hand(t, 0, Tyranno); t.D.RefreshPrompt(); t.Do(Act.Summon, Tyranno); Go(t, Uraby, Rex); c(e.Counters() == 2, $"two Tributes for one Summon ({e.Counters()})");
        });
        T("P9 Miracle Jurassic Egg: Tribute, banishing", c =>
        {
            var s = T3(new[] { Egg, Uraby, Tyranno }, none); var e = Put(s, 0, Egg); Ctr(e, 2, ""); c(!Can(s, Egg), "Level 2: none"); Ctr(e, 4, ""); Use(s, Egg); c(s.Mon(0, Uraby) != null && e.Loc == Loc.Grave, "Level 4 or lower");
            var t = T3(new[] { Egg, Uraby, Tyranno }, none); Ctr(Put(t, 0, Egg), 8, ""); Use(t, Egg, Tyranno); c(t.Mon(0, Tyranno) != null, "Level 8");
            var u = T3(new[] { Egg, Macro }, new[] { "Dimensional Prison", Skull }); e = Put(u, 0, Egg); u.D.Banish(e, e).GetAwaiter().GetResult(); c(e is { Loc: Loc.Monster }, "cannot be banished"); SetTrap(u, 0, Macro, up: true); u.D.Destroy(new[] { e }).GetAwaiter().GetResult(); c(e.Loc == Loc.Grave, $"Macro Cosmos: to the GY ({e.Loc})");
            var x = T3(new[] { Uraby }, new[] { Egg }); e = On(x, 1, 0, Egg); Ctr(e, 4, ""); Use(x, Egg); c(e.Loc == Loc.Grave && x.Mon(0, Uraby) != null, "a stolen one uses your Deck");
        });

        // ------------------------------------------------------------------ 19 A-Counters

        foreach (var n in new[] { Warrior, Grey, ASkull, Telepath, Gang })
            T($"P9 {n}: -300 ATK/DEF per A-Counter in battle", c =>
            {
                int drain = n == Gang ? 0 : 300;   // its name isn't "Alien"
                var s = T3(new[] { n, Kuri }, new[] { "Blue-Eyes White Dragon", Wall }); var m = Put(s, 0, n); Put(s, 0, Kuri); int own = s.D.Atk(m); Until(s, 1); var b = Put(s, 1, "Blue-Eyes White Dragon"); Ctr(b, 1, "a"); c(s.D.Atk(b) == 3000, "only in battle"); Hit(s, b.Name, n); c(Lp(s, 0) == 8000 - (3000 - drain - own), $"-{drain} against {own}: {Lp(s, 0)}"); c(s.D.Atk(b) == 3000, "over"); Until(s, 0); Until(s, 1); int lp = Lp(s, 0); Hit(s, b.Name, Kuri); c(Lp(s, 0) == lp - 2700, $"not against another monster ({lp} to {Lp(s, 0)})");
            });
        T("P9 \"A\" Cell Breeding Device", c =>
        {
            const string n = "\"A\" Cell Breeding Device";
            var s = T3(new[] { n }, new[] { Skull, Wall }); Hand(s, 0, n); Use(s, n); var k = Put(s, 1, Skull); var w = Put(s, 1, Wall, set: true); Until(s, 1); c(A(k) == 0, "not in theirs"); Until(s, 0); c(A(k) == 1 && A(w) == 0, $"your Standby Phase: {A(k)}");
        });
        T("P9 \"A\" Cell Incubator", c =>
        {
            var s = T3(new[] { Incub, Telepath, Beam, "Counter Cleaner", Off }, new[] { Skull, Mst, Mst, Wall, Neo }); Hand(s, 0, Incub); Use(s, Incub); var i = s.D.P(0).FieldCards.First(x => x.Name == Incub); Put(s, 0, Telepath); var k = Put(s, 1, Skull); var nn = Put(s, 1, Neo); Put(s, 1, Wall, set: true); SetTrap(s, 1, Mst); Ctr(k, 3, "a"); Use(s, Telepath, Skull, Mst); c(A(i) == 1 && A(k) == 2, $"1 removed: {A(i)}");
            Ctr(nn, 2, "a"); Ctr(i, 2, "a"); Until(s, 1); c(A(i) == 2, "nothing removed"); Hand(s, 1, Mst); Use(s, Mst, Incub, Neo, Skull); c(A(nn) == 3 && A(k) == 3 && i.Loc == Loc.Grave, $"2 distributed: {A(nn)} {A(k)}");
            var t = T3(new[] { Incub, Off }, new[] { Skull }); i = SetTrap(t, 0, Incub, up: true); k = Put(t, 1, Skull); Ctr(k, 2, "a"); Hand(t, 0, Off); Use(t, Off, Skull); c(A(i) == 0, "a monster that leaves with its counters: not removed by an effect");
        });
        T("P9 \"A\" Cell Scatter Burst", c =>
        {
            var s = T3(new[] { Scatter, Grey, Warrior }, new[] { Skull, Neo, Moon }); Hand(s, 0, Scatter); var g = Put(s, 0, Grey); c(!Can(s, Scatter), "no monster of theirs"); var k = Put(s, 1, Skull, set: true); c(!Can(s, Scatter), "only a face-down one"); k.FaceUp = true; k.Defense = false; var o = Put(s, 1, Neo); g.FaceUp = false; c(!Can(s, Scatter), "a face-down Alien"); g.FaceUp = true; Use(s, Scatter, Grey, Skull, Neo); c(g.Loc == Loc.Grave && A(k) == 1 && A(o) == 1, $"Level 2: {A(k)}+{A(o)}");
            var t = T3(new[] { Scatter, Warrior }, new[] { Skull }); Hand(t, 0, Scatter); var w = Put(t, 0, Warrior); k = Put(t, 1, Skull); t.D.Linger(int.MaxValue, (q, x, p) => q == Q.DestroyByEffect && x == w); Use(t, Scatter, Warrior); c(w.OnField && A(k) == 0, "not destroyed: no counters");
        });
        T("P9 Alien Grey", c =>
        {
            var s = T3(new[] { Grey, Off }, new[] { Skull, Wall }); var k = Put(s, 1, Skull); var w = Put(s, 1, Wall, set: true); var g = FlipIt(s, Grey, Wall, Skull); c(A(k) == 1 && A(w) == 0, "FLIP: a face-up monster"); Until(s, 1); int h = HandN(s, 0); Hit(s, Skull, Grey); c(g.Loc == Loc.Grave && HandN(s, 0) == h + 1, "draws when destroyed by battle");
            var t = T3(new[] { Grey, Off }, new[] { Skull }); Put(t, 0, Grey); Until(t, 1); Put(t, 1, Skull); h = HandN(t, 0); Hit(t, Skull, Grey); c(HandN(t, 0) == h, "never flipped: no draw");
            var u = T3(new[] { Grey }, new[] { Skull }); g = Put(u, 0, Grey, set: true); Until(u, 1); k = Put(u, 1, Skull); h = HandN(u, 0); Hit(u, Skull, Grey, Skull); c(g.Loc == Loc.Grave && A(k) == 1 && HandN(u, 0) == h + 1, $"flipped by the attack: {A(k)} counter, {HandN(u, 0) - h} card");
            var v = T3(new[] { Grey, Off }, none); FlipIt(v, Grey); Hand(v, 0, Off); Use(v, Off, Grey); c(HandN(v, 0) == 0, "not by an effect");
        });
        T("P9 Alien Hunter", c =>
        {
            foreach (int k in new[] { 1, 0 })
            {
                var s = T3(new[] { Hunter }, new[] { Neo, Kuri, Kuri }); Put(s, 0, Hunter); var o = Put(s, 1, Kuri); Put(s, 1, Kuri); Ctr(o, k, "a"); Hit(s, Hunter, Kuri); c(CanHit(s, Hunter) == (k == 1), $"{k} counters"); if (k == 0) continue; Hit(s, Hunter, Kuri); c(!CanHit(s, Hunter), "the second one had none");
            }
        });
        T("P9 Alien Hypno", c =>
        {
            var s = T3(new[] { Hypno, Off }, new[] { Skull, Neo }); var h = Put(s, 0, Hypno); var k = Put(s, 1, Skull); c(!Can(s, Hypno), "a Normal Monster"); Gemini(s, Hypno); c(!Can(s, Hypno), "no A-Counter"); Ctr(k, 2, "a"); Use(s, Hypno, Skull); c(k.Controller == 0, "taken"); Until(s, 1); c(k is { Controller: 0, Loc: Loc.Monster } && A(k) == 1, $"your End Phase: {A(k)}"); Until(s, 0); c(A(k) == 1, "not in theirs"); Until(s, 1); c(k.Loc == Loc.Grave, "the last one: destroyed");
            var t = T3(new[] { Hypno, Off }, new[] { Skull }); h = Put(t, 0, Hypno); k = Put(t, 1, Skull); Ctr(k, 3, "a"); Gemini(t, Hypno); Use(t, Hypno, Skull); Hand(t, 0, Off); Use(t, Off, Hypno); c(k is { Controller: 1, Loc: Loc.Monster }, "back when Hypno leaves");
            var u = T3(new[] { Hypno, "Counter Cleaner" }, new[] { Skull }); Put(u, 0, Hypno); k = Put(u, 1, Skull); Ctr(k, 3, "a"); Gemini(u, Hypno); Use(u, Hypno, Skull); Hand(u, 0, "Counter Cleaner"); Use(u, "Counter Cleaner"); c(k.Loc == Loc.Grave, "removed by another card: destroyed");
            var v = T3(new[] { Hypno }, new[] { Skull, Goblin }); Put(v, 0, Hypno); Gemini(v, Hypno); var g = Put(v, 1, Goblin); Ctr(g, 1, "a"); c(!Can(v, Hypno), "control cannot switch"); Ctr(Put(v, 1, Skull), 1, "a"); c(Can(v, Hypno), "Skull can"); Fill(v, 0); c(!Can(v, Hypno), "no zone");
        });
        T("P9 Alien Mars", c =>
        {
            var s = T3(new[] { Mars, Puppet, Mars }, new[] { Puppet, Mars }); var m = Put(s, 0, Mars); var p = Put(s, 0, Puppet); var o = Put(s, 1, Puppet); Ctr(p, 2); Ctr(o, 2); Ctr(o, 1, "a"); c(s.D.Atk(p) == 2400 && s.D.Atk(o) == 2000, $"negated only with an A-Counter: {s.D.Atk(p)} {s.D.Atk(o)}"); Ctr(p, 1, "a"); c(s.D.Atk(p) == 2000, "yours too"); Ctr(m, 1, "a"); c(s.D.Atk(p) == 2000 && !s.D.Negated(m), "not Alien Mars"); m.FaceUp = false; c(s.D.Atk(p) == 2400, "only while face-up");
        });
        T("P9 Alien Mother", c =>
        {
            foreach (int k in new[] { 1, 0, 2 })
            {
                var s = T3(new[] { Mother, Off, Neo }, new[] { Neo, "Dimensional Fissure" }); var m = Put(s, 0, Mother); var o = Put(s, 1, Neo); if (k > 0) Ctr(o, 1, "a"); if (k == 2) Fill(s, 0); Hit(s, Mother, Neo); c(o.Loc == Loc.Grave, "destroyed"); Main2(s); c((o is { Loc: Loc.Monster, Controller: 0 }) == (k == 1), $"case {k}: {o.Loc}"); if (k != 1) continue;
                Hand(s, 0, Off); Use(s, Off, Mother); c(m.Loc == Loc.Grave && o.Loc == Loc.Grave && s.D.P(1).Grave.Contains(o), "Mother gone: it is destroyed");
            }
            var t = T3(new[] { Mother, Off }, new[] { Neo }); Put(t, 0, Mother); var n = Put(t, 1, Neo); Ctr(n, 1, "a"); Hit(t, Mother, Neo); Main2(t); t.D.ToHand(n).GetAwaiter().GetResult(); t.D.Place(n, 1, Loc.Monster); n.FaceUp = true; Hand(t, 0, Off); Use(t, Off, Mother); c(n.OnField, "it left and came back: a new monster");
            var u = T3(new[] { Mother, Off, Neo }, new[] { Neo, Skull }); var own = On(u, 0, 1, Neo); Put(u, 0, Mother); Ctr(own, 1, "a"); Hit(u, Mother, Neo); Main2(u); c(own is { Loc: Loc.Monster, Controller: 0 }, $"sent to your own GY ({own.Loc})");
        });
        T("P9 Alien Psychic", c =>
        {
            var s = T3(new[] { Psychic, Neo }, new[] { Skull, Neo }); Ns(s, Psychic); var p = s.Mon(0, Psychic)!; c(p.Defense && p.FaceUp, "Normal Summon: Defense Position"); var n = Put(s, 0, Neo); Ctr(n, 1, "a"); c(!CanHit(s, Neo), "yours with a counter neither"); Main2(s); Until(s, 1); Ctr(Put(s, 1, Skull), 1, "a"); Put(s, 1, Neo); c(!CanHit(s, Skull) && CanHit(s, Neo), "Skull can't, Neo can");
            var t = T3(new[] { Psychic }, none); c(FlipIt(t, Psychic).Defense, "Flip Summon");
        });
        T("P9 Alien Skull", c =>
        {
            var s = T3(new[] { ASkull, Neo, "Ultimate Offering" }, new[] { Skull, Kuri }); Hand(s, 0, ASkull, Neo); Put(s, 1, Skull); var k = Put(s, 1, Kuri, set: true); c(!CanSs(s, ASkull), "no face-up Level 3 or lower"); k.FaceUp = true; Fill(s, 1); SetTrap(s, 0, "Ultimate Offering", up: true); Ss(s, ASkull, Kuri); var a = s.Mon(1, ASkull); c(a != null && A(a) == 1 && InGy(s, 1, Kuri), "to their field with 1 A-Counter"); c(!CanNs(s, Neo) && !CanNs(s, Neo, Act.Set) && !Can(s, "Ultimate Offering"), "no Normal Summon or Set"); Until(s, 1); Until(s, 0); c(CanNs(s, Neo), "the next turn");
            var t = T3(new[] { ASkull, Neo }, new[] { Kuri }); Put(t, 1, Kuri); Ns(t, Neo); Hand(t, 0, ASkull); c(!CanSs(t, ASkull), "not after a Normal Summon");
            var u = NoSpecial(T3(new[] { ASkull }, new[] { Kuri })); Put(u, 1, Kuri); Hand(u, 0, ASkull); c(!CanSs(u, ASkull), "not when you can't Special Summon");
            var v = T3(new[] { ASkull }, none); Ns(v, ASkull); c(v.Mon(0, ASkull) is { } x && A(x) == 0, "Normal Summoned: no counter");
        });
        T("P9 Alien Telepath", c =>
        {
            var s = T3(new[] { Telepath }, new[] { Skull, Mst, Jar }); var m = Put(s, 0, Telepath); var k = Put(s, 1, Skull); Ctr(k, 2, "a"); c(!Can(s, Telepath), "no Spell/Trap"); var b = SetTrap(s, 1, Mst); SetTrap(s, 1, Jar); Ctr(m, 1, "a"); Ctr(k, 0, "a"); c(!Can(s, Telepath), "only a counter of yours"); Ctr(k, 2, "a"); Use(s, Telepath, Skull, Mst); c(b.Loc == Loc.Grave && A(k) == 1, "1 counter: destroys"); c(!Can(s, Telepath), "once per turn");
        });
        T("P9 Alien Warrior", c =>
        {
            var s = T3(new[] { Warrior, Off }, new[] { Skull }); Put(s, 0, Warrior); Until(s, 1); var k = Put(s, 1, Skull); Hit(s, Skull, Warrior); c(A(k) == 2, $"2 on the attacker: {A(k)}");
            var t = T3(new[] { Warrior }, new[] { Skull }); Put(t, 0, Warrior); k = Put(t, 1, Skull); Hit(t, Warrior, Skull); c(A(k) == 2, "it attacked");
            var u = T3(new[] { Warrior, Macro }, new[] { Skull }); SetTrap(u, 0, Macro, up: true); Put(u, 0, Warrior); k = Put(u, 1, Skull); Hit(u, Warrior, Skull); c(A(k) == 0, "banished instead");
        });
        T("P9 Brainwashing Beam", c =>
        {
            var s = T3(new[] { Beam, Mst }, new[] { Skull, Off, Mst }); SetTrap(s, 0, Beam); var k = Put(s, 1, Skull); c(!Can(s, Beam), "no A-Counter"); Ctr(k, 2, "a"); Use(s, Beam, Skull); var b = s.D.P(0).FieldCards.First(x => x.Name == Beam); c(k.Controller == 0 && b.OnField, "taken"); Until(s, 1); c(A(k) == 1 && k.Controller == 0, "your End Phase"); Until(s, 0); c(A(k) == 1, "not theirs"); Until(s, 1); c(b.Loc == Loc.Grave && k is { Controller: 1, Loc: Loc.Monster }, $"last counter: the Beam is destroyed, control returns ({b.Loc}, {k.Controller})");
            var t = T3(new[] { Beam, Off }, new[] { Skull }); SetTrap(t, 0, Beam); k = Put(t, 1, Skull); Ctr(k, 2, "a"); Use(t, Beam, Skull); Hand(t, 0, Off); Use(t, Off, Skull); c(InGy(t, 0, Beam), "the monster destroyed: the Beam too");
            var u = T3(new[] { Beam }, new[] { Skull, Mst }); SetTrap(u, 0, Beam); k = Put(u, 1, Skull); Ctr(k, 3, "a"); Use(u, Beam, Skull); Until(u, 1); Hand(u, 1, Mst); Use(u, Mst, Beam); c(k.Controller == 1 && k.OnField, "the Beam destroyed: control returns");
            var v = T3(new[] { Beam }, new[] { Skull, Mst }); SetTrap(v, 0, Beam); k = Put(v, 1, Skull); Ctr(k, 3, "a"); SetTrap(v, 1, Mst); Chain(v, Beam, Mst); c(k.Controller == 1, "destroyed in response");
            var w = T3(new[] { Beam }, new[] { Goblin }); SetTrap(w, 0, Beam); Ctr(Put(w, 1, Goblin), 1, "a"); c(!Can(w, Beam), "control cannot switch");
        });
        T("P9 Cell Explosion Virus", c =>
        {
            const string n = "Cell Explosion Virus";
            foreach (int k in new[] { 1, 0 })
            {
                var s = T3(new[] { n, Neo }, new[] { Skull, Neo, Wall }); SetTrap(s, 0, n); var own = Put(s, 0, Neo); Until(s, 1); var a = Put(s, 1, Skull); var b = Put(s, 1, Neo); var d = Def(Put(s, 1, Wall)); Ctr(a, k, "a"); s.D.RefreshPrompt(); s.Do(Act.ToBattle); Go(s); s.Do(Act.Attack, Skull, Neo); bool used = With(s, n); c(used == (k == 1), $"{k} counters: {used}"); if (k == 1) c(!a.OnField && !b.OnField && d.OnField && own.OnField, "their Attack Position monsters");
            }
        });
        T("P9 Corruption Cell \"A\"", c =>
        {
            const string n = "Corruption Cell \"A\"";
            var s = T3(new[] { n, Neo }, new[] { Skull }); Hand(s, 0, n); Put(s, 0, Neo); var k = Put(s, 1, Skull, set: true); c(!Can(s, n), "no face-up monster of theirs"); k.FaceUp = true; Use(s, n); c(A(k) == 1, "1");
            var t = T3(new[] { n }, new[] { Skull }); Hand(t, 0, n); k = Put(t, 1, Skull); t.D.Linger(int.MaxValue, (q, x, p) => q == Q.AffectedBySpell && x == k); Use(t, n); c(A(k) == 0, "not on a monster unaffected by Spells");
        });
        T("P9 Cosmic Horror Gangi'el", c =>
        {
            var s = T3(new[] { Gang }, new[] { Skull, Neo, Wall }); Hand(s, 0, Gang); Put(s, 0, Elf); c(!CanNs(s, Gang), "1 of your own"); var o = On(s, 1, 0, Neo); s.D.RefreshPrompt(); c(CanNs(s, Gang), "1 they own, or both"); s.Do(Act.Summon, Gang); Go(s, Neo); var g = s.Mon(0, Gang); c(g != null && o.Loc == Loc.Grave && s.Mon(0, Elf) != null, "1 Tribute they own"); if (g == null) return;
            var w = Put(s, 1, Wall, set: true); c(!Can(s, Gang), "only a face-down one"); var k = Put(s, 1, Skull); Use(s, Gang, Wall, Skull); c(A(k) == 1 && A(w) == 0 && !Can(s, Gang), "1 A-Counter once per turn");
            var t = T3(new[] { Gang }, new[] { Neo }); Hand(t, 0, Gang); On(t, 1, 0, Neo); c(CanNs(t, Gang) && !CanNs(t, Gang, Act.Set), "a Set needs 2"); Put(t, 0, Elf); c(CanNs(t, Gang, Act.Set), "2: it can be Set");
        });
        T("P9 Detonator Circle \"A\"", c =>
        {
            var s = T3(new[] { Deton, Neo }, new[] { Skull }); SetTrap(s, 0, Deton); var k = Put(s, 1, Skull); c(!Can(s, Deton), "no A-Counter"); Ctr(k, 1, "a"); Use(s, Deton); c(k.Loc == Loc.Grave && Lp(s, 0) == 7000 && Lp(s, 1) == 7000, $"{Lp(s, 0)} {Lp(s, 1)}");
            var t = T3(new[] { Deton }, new[] { Skull }); SetTrap(t, 0, Deton); k = Put(t, 1, Skull); Ctr(k, 1, "a"); t.D.Linger(int.MaxValue, (q, x, p) => q == Q.DestroyByEffect && x == k); Use(t, Deton); c(k.OnField && Lp(t, 0) == 8000, "not destroyed: no damage");
            var u = T3(new[] { Deton }, new[] { Skull }); SetTrap(u, 0, Deton); Ctr(Put(u, 1, Skull), 1, "a"); u.D.P(0).Lp = u.D.P(1).Lp = 1000; Use(u, Deton); c(u.D.Over && u.D.Winner is not (0 or 1), $"both at 0: a draw ({u.D.Winner})");
        });
        T("P9 Interdimensional Warp", c =>
        {
            var s = T3(new[] { Warp, Kuri }, new[] { Skull }); SetTrap(s, 0, Warp); var k = Put(s, 1, Skull); Ctr(k, 1, "a"); c(!Can(s, Warp), "no monster of yours"); var m = Put(s, 0, Kuri); Ctr(k, 0, "a"); c(!Can(s, Warp), "no A-Counter"); Ctr(k, 1, "a"); Fill(s, 0); Fill(s, 1); Use(s, Warp, Kuri, Skull); c(m.Controller == 1 && k.Controller == 0 && A(k) == 1, $"switched with full zones: {m.Controller} {k.Controller}"); Until(s, 1); c(m.Controller == 1 && k.Controller == 0, "for good");
            var t = T3(new[] { Warp, Kuri }, new[] { Skull, Off }); SetTrap(t, 0, Warp); m = Put(t, 0, Kuri); k = Put(t, 1, Skull); Ctr(k, 1, "a"); Until(t, 1); SetTrap(t, 1, Off); t.D.RefreshPrompt(); Until(t, 0); t.D.RefreshPrompt(); t.Do(Act.Activate, Warp); c(t.Has(Ask.Pick), "both are selected at activation"); Go(t, Kuri, Skull); c(m.Controller == 1, "switched");
            var g = T3(new[] { Warp, Goblin, Kuri }, new[] { Skull }); SetTrap(g, 0, Warp); Put(g, 0, Goblin); Ctr(Put(g, 1, Skull), 1, "a"); c(!Can(g, Warp), "your only one cannot switch");
        });
        T("P9 Mass Hypnosis", c =>
        {
            var s = T3(new[] { Mass, Warrior }, new[] { Skull, Neo, Wall, Kuri }); SetTrap(s, 0, Mass); var l = new[] { Put(s, 1, Skull), Put(s, 1, Neo), Put(s, 1, Kuri) }; var w = Put(s, 1, Wall); foreach (var x in l) Ctr(x, 1, "a"); c(!Can(s, Mass), "no Alien"); var a = Put(s, 0, Warrior, set: true); c(!Can(s, Mass), "a face-down Alien"); a.FaceUp = true; Use(s, Mass, Skull, Neo, Kuri); c(l.All(x => x.Controller == 0) && w.Controller == 1, $"{l.Count(x => x.Controller == 0)} taken"); var b = s.D.P(0).FieldCards.First(x => x.Name == Mass); Until(s, 1); c(b.Loc == Loc.Grave && l.All(x => x.Controller == 1 && x.OnField), "End Phase: destroyed, control returns");
            var t = T3(new[] { Mass, Warrior }, new[] { Skull }); SetTrap(t, 0, Mass); Ctr(Put(t, 1, Skull), 1, "a"); Put(t, 0, Warrior); Fill(t, 0); c(!Can(t, Mass), "no zone");
        });

        // ------------------------------------------------------------------ released cards that shared a bug

        T("P9 Creature Swap: full zones, a monster whose control cannot switch", c =>
        {
            const string n = "Creature Swap";
            var s = T3(new[] { n, Kuri }, new[] { Skull }); Hand(s, 0, n); var m = Put(s, 0, Kuri); var k = Put(s, 1, Skull); Fill(s, 0); Fill(s, 1); Use(s, n, Kuri, Skull); c(m.Controller == 1 && k.Controller == 0, $"{m.Controller} {k.Controller}");
            var t = T3(new[] { n, Kuri }, new[] { Goblin }); Hand(t, 0, n); m = Put(t, 0, Kuri); var g = Put(t, 1, Goblin); if (Can(t, n)) Use(t, n, Kuri, Goblin); c(m.Controller == 0 && g.Controller == 1, "neither switches");
        });
        T("P9 Venom Snake, Counter Cleaner", c =>
        {
            var s = T3(new[] { "Venom Snake" }, new[] { Skull }); Put(s, 0, "Venom Snake"); var k = Put(s, 1, Skull, set: true); c(!Can(s, "Venom Snake"), "not on a face-down monster"); k.FaceUp = true; Use(s, "Venom Snake"); c(k.Counters("venom") == 1, "face-up");
            var t = T3(new[] { "Counter Cleaner", Incub, Puppet }, new[] { Skull }); var i = SetTrap(t, 0, Incub, up: true); var p = Put(t, 0, Puppet); k = Put(t, 1, Skull); Ctr(p, 2); Ctr(k, 2, "a"); Ctr(k, 1, "fog"); Hand(t, 0, "Counter Cleaner"); Use(t, "Counter Cleaner"); c(A(k) == 0 && Fog(k) == 0 && Sp(p) <= 1 && Lp(t, 0) == 7500, $"all removed: {A(k)} {Fog(k)} {Sp(p)}"); c(A(i) == 1, $"the Incubator counts it once: {A(i)}");
        });
    }
}
