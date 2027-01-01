using PoC.Engine;
using Sc = PoC.Check.Scenarios.Sc;

namespace PoC.Check;

/// 3.0 expansion, patch 1: every card of the groups Coin / dice and Flip effects against its text and rulings
/// (Yugipedia "Card Rulings"), plus the cards that shared a bug found here. Random cards run over several seeds and
/// compare what the coin / die showed with what happened; both outcomes must have come up.
static partial class LabTests
{
    const string Wind = "Girochin Kuwagata", Fire = "Darkfire Soldier #1", Earth = "Axe Raider", Dragon = "Luster Dragon", Mech = "Mechanicalchaser";

    static Sc B(string[] mine, string[] theirs, ulong seed = 11) => new(mine, theirs, classic: false, seed: seed);

    /// Answer every prompt until the next Main / Battle choice: responses pass, picks take the named cards in order (else the
    /// first ones), Yes, Attack Position, the named option (else the first).
    static Sc Go(Sc s, params string[] want)
    {
        var w = want.ToList();
        for (int g = 0; g < 300 && s.D.Pending is { } p && p.Kind is not (Ask.Main or Ask.Battle); g++)
        {
            int[] ans;
            if (p.Kind == Ask.Respond) ans = new[] { p.Options.Count - 1 };
            else if (p.Kind == Ask.Pick)
            {
                var l = new List<int>();
                foreach (var n in w.ToList())
                {
                    if (l.Count >= p.Max) break;
                    int i = Enumerable.Range(0, p.Options.Count).FirstOrDefault(k => !l.Contains(k) && p.Options[k].Card?.Name == n, -1);
                    if (i >= 0) { l.Add(i); w.Remove(n); }
                }
                for (int i = 0; l.Count < p.Min; i++) if (!l.Contains(i)) l.Add(i);
                ans = l.ToArray();
            }
            else
            {
                int i = p.Options.FindIndex(o => o.Text != null && w.Contains(o.Text));
                if (i >= 0) w.Remove(p.Options[i].Text!);
                ans = new[] { Math.Max(0, i) };
            }
            s.D.Submit(new Command(p.Player, ans));
        }
        return s;
    }

    static bool Acts(Sc s, string card) => s.D.Pending!.Options.Any(o => o.Act == Act.Activate && o.Card?.Name == card);

    static void Hand(Sc s, int p, params string[] names)
    {
        var pl = s.D.P(p);
        foreach (var c in pl.Hand.ToList()) { pl.Hand.Remove(c); c.Loc = Loc.Deck; pl.Deck.Add(c); }
        foreach (var n in names) { var c = pl.Deck.First(k => k.Name == n); pl.Deck.Remove(c); c.Loc = Loc.Hand; pl.Hand.Add(c); }
    }

    /// Player 0 Flip Summons `name` (Set earlier) and its effect runs.
    static Card FlipIt(Sc s, string name, params string[] want)
    {
        var c = Put(s, 0, name, set: true);
        s.D.RefreshPrompt();
        s.Do(Act.FlipSummon, name);
        Go(s, want);
        return c;
    }

    /// The turn player attacks (from Main Phase 1).
    static Sc Hit(Sc s, string a, string t, params string[] want)
    {
        s.D.RefreshPrompt();
        if (s.Has(Ask.Main)) { s.Do(Act.ToBattle); Go(s); }
        s.Do(Act.Attack, a, t);
        return Go(s, want);
    }

    static Card SetTrap(Sc s, int p, string name, bool up = false)
    {
        var c = s.D.P(p).Deck.Concat(s.D.P(p).Hand).First(x => x.Name == name);
        s.D.Place(c, p, c.Data.Is("Field") ? Loc.Field : Loc.Spell); c.FaceUp = up;
        return c;
    }

    static int Dice(Sc s, List<int> into) { s.D.OnEvent += e => { if (e.Kind == EvKind.Die) into.Add(e.Amount); }; return 0; }
    static Sc Use(Sc s, string card, params string[] want) { s.D.RefreshPrompt(); s.Do(Act.Activate, card); return Go(s, want); }

    static void Patch1(Action<string, Action<Action<bool, string>>> T)
    {
        const string Raise = "Raigeki", Reborn = "Monster Reborn", Cotb = "Call Of The Haunted", Moon = "Book of Moon", Mst = "Mystical Space Typhoon", Skull = "Summoned Skull";
        ulong[] seeds = Enumerable.Range(1, 16).Select(i => (ulong)i).ToArray();

        // ------------------------------------------------------------------ Coin / dice

        T("P1 Fiend Comedian", c =>
        {
            bool win = false, lose = false;
            foreach (var sd in seeds)
            {
                var s = B(new[] { "Fiend Comedian" }, new[] { Neo, Dragon }, sd);
                Gy(s, 1, Neo); Gy(s, 1, Dragon); SetTrap(s, 0, "Fiend Comedian"); int deck = s.D.P(0).Deck.Count;
                Use(s, "Fiend Comedian", "Heads");
                bool h = s.D.CoinLog[^1].heads; win |= h; lose |= !h;
                c(h ? s.D.P(1).Banished.Count == 2 && s.D.P(1).Grave.Count == 0 && s.D.P(0).Deck.Count == deck
                    : s.D.P(1).Grave.Count == 2 && s.D.P(0).Deck.Count == deck - 2 && s.D.P(0).Grave.Count == 3, $"heads={h}: banished {s.D.P(1).Banished.Count}, deck {deck}->{s.D.P(0).Deck.Count}");
            }
            c(win && lose, "both results seen");
            // ruling: not with fewer cards in your Deck than the opponent has in the GY; not on an empty GY
            var e = B(new[] { "Fiend Comedian" }, none1); SetTrap(e, 0, "Fiend Comedian"); e.D.RefreshPrompt();
            c(!Offers(e, "Fiend Comedian"), "empty GY: not offered");
            Gy(e, 1, Elf); Gy(e, 1, Elf); var pl = e.D.P(0); while (pl.Deck.Count > 1) { var k = pl.Deck[^1]; pl.Deck.Remove(k); pl.Banished.Add(k); k.Loc = Loc.Banished; }
            e.D.RefreshPrompt(); c(!Offers(e, "Fiend Comedian"), "Deck 1, GY 2: not offered");
        });

        T("P1 Kryuel", c =>
        {
            bool win = false, lose = false;
            foreach (var sd in seeds)
            {
                var s = B(new[] { "Kryuel" }, new[] { Dragon }, sd);
                s.EndTurn(); Put(s, 0, "Kryuel"); var d = Put(s, 1, Dragon);
                Hit(s, Dragon, "Kryuel", "Heads");
                bool h = s.D.CoinLog.Count > 0 && s.D.CoinLog[^1].heads; win |= h; lose |= !h;
                c(s.D.CoinLog.Count == 1 && (d.Loc == Loc.Grave) == h, $"coin heads={h}: Luster Dragon in {d.Loc}");
            }
            c(win && lose, "both results seen");
            var r = B(new[] { "Kryuel" }, new[] { Raise, Dragon }); r.EndTurn(); Put(r, 0, "Kryuel"); Use(r, Raise);
            c(r.D.CoinLog.Count == 0, "destroyed by an effect: no coin");
        });

        T("P1 Needle Wall", c =>
        {
            var seen = new HashSet<int>();
            foreach (var sd in Enumerable.Range(1, 24).Select(i => (ulong)i))
            {
                var s = B(new[] { "Needle Wall" }, new[] { Elf, Elf, Elf, Elf, Elf }, sd);
                SetTrap(s, 0, "Needle Wall", up: true);
                for (int i = 0; i < 5; i++) Put(s, 1, Elf);
                var zones = s.D.P(1).Monsters.ToArray(); var mine = Put(s, 0, Elf);
                var dice = new List<int>(); Dice(s, dice);
                s.EndTurn(); c(dice.Count == 0, "no roll in the opponent's Standby"); s.EndTurn();
                int r = dice[^1]; seen.Add(r);
                c(r != 6 && dice.Take(dice.Count - 1).All(k => k == 6), $"only a 6 is rolled again ({string.Join(",", dice)})");
                c(zones[r - 1]!.Loc == Loc.Grave && zones.Count(z => z!.Loc == Loc.Grave) == 1 && mine.Loc == Loc.Monster, $"roll {r}: zone {r} destroyed only");
            }
            c(seen.Count >= 4, $"rolls seen {seen.Count}");
        });

        T("P1 Roulette Barrel", c =>
        {
            int one = 0, four = 0, none = 0;
            foreach (var sd in Enumerable.Range(1, 40).Select(i => (ulong)i))
            {
                var s = B(new[] { "Roulette Barrel" }, new[] { Neo, "Kuriboh" }, sd);
                var rb = Put(s, 0, "Roulette Barrel"); var n = Put(s, 1, Neo); var k = Put(s, 1, "Kuriboh");
                var d = new List<int>(); Dice(s, d); s.D.RefreshPrompt(); s.Do(Act.Activate, "Roulette Barrel"); s.PassAll();
                c(d.Count == 2, $"{d.Count} dice");
                if (d.Contains(1)) { Go(s, "Level 1"); one++; c(k.Loc == Loc.Grave && n.Loc == Loc.Monster, "1: the Level 1 goes"); }
                else if (d.Contains(4)) { Go(s, "Level 4", Neo); four++; c(n.Loc == Loc.Grave && k.Loc == Loc.Monster, "4: the Level 4 goes"); }
                else { Go(s); none++; c(new[] { rb, n, k }.All(m => m.Loc == Loc.Monster), $"{d[0]},{d[1]}: nothing"); }
                s.D.RefreshPrompt(); c(!Acts(s, "Roulette Barrel"), "once per turn");
            }
            c(one > 0 && four > 0 && none > 0, "every result seen");
        });

        foreach (var (arch, fee) in new[] { ("Shadowknight Archfiend", 900), ("Vilepawn Archfiend", 500), ("Desrook Archfiend", 500) })
            T($"P1 {arch}", c =>
            {
                // upkeep: paid at each of your Standby Phases, not the opponent's; too little LP: destroyed, nothing paid
                var s = B(new[] { arch }, none1); var a = Put(s, 0, arch);
                s.EndTurn(); c(s.D.P(0).Lp == 8000, "opponent's Standby is free"); s.EndTurn();
                c(s.D.P(0).Lp == 8000 - fee && a.Loc == Loc.Monster, $"paid {fee} (LP {s.D.P(0).Lp})");
                s.D.P(0).Lp = fee - 100; s.EndTurn().EndTurn(); c(a.Loc == Loc.Grave && s.D.P(0).Lp == fee - 100, $"cannot pay: destroyed, LP kept ({a.Loc}, {s.D.P(0).Lp})");
                // targeted by the opponent: the die is rolled when that effect resolves; 3 negates and destroys it
                bool three = false, other = false;
                foreach (var sd in Enumerable.Range(1, 30).Select(i => (ulong)i))
                {
                    var t = B(new[] { arch }, new[] { Moon }, sd); var m = Put(t, 0, arch); t.EndTurn();
                    var dice = new List<int>(); Dice(t, dice); Use(t, Moon, arch);
                    if (dice.Count != 1) { c(false, $"{dice.Count} rolls"); break; }
                    three |= dice[0] == 3; other |= dice[0] != 3;
                    c(m.FaceUp == (dice[0] == 3) && t.D.P(1).Grave.Any(g => g.Name == Moon), $"roll {dice[0]}: face-up {m.FaceUp}");
                }
                c(three && other, "a 3 and another roll seen");
                // ruling: an activation negated by another card rolls no die
                var j = B(new[] { arch, "Magic Jammer", Elf }, new[] { Moon }); Put(j, 0, arch); SetTrap(j, 0, "Magic Jammer"); j.EndTurn();
                var jd = new List<int>(); Dice(j, jd); j.Do(Act.Activate, Moon); while (j.Has(Ask.Pick)) j.Pick(arch);
                Until(j, "Magic Jammer"); Go(j); c(jd.Count == 0 && j.D.P(0).Grave.Any(k => k.Name == "Magic Jammer"), $"Book of Moon negated by Magic Jammer: no roll ({jd.Count})");
                // your own card: no roll
                var o = B(new[] { arch, Moon }, none1); Put(o, 0, arch); var od = new List<int>(); Dice(o, od); Use(o, Moon, arch); c(od.Count == 0, "own card: no roll");
            });
        T("P1 Shadowknight Archfiend damage", c =>
        {
            var s = B(new[] { "Shadowknight Archfiend" }, none1); s.EndTurn().EndTurn(); Put(s, 0, "Shadowknight Archfiend"); s.D.RefreshPrompt();
            s.Do(Act.ToBattle); Go(s); s.Do(Act.Attack, "Shadowknight Archfiend", "direct"); Go(s);
            c(s.D.P(1).Lp == 7000, $"2000 halved to 1000 (LP {s.D.P(1).Lp})");
            var d = B(new[] { "Shadowknight Archfiend" }, new[] { "Dark Magician" }); d.EndTurn(); Put(d, 0, "Shadowknight Archfiend"); Put(d, 1, "Dark Magician"); Hit(d, "Dark Magician", "Shadowknight Archfiend");
            c(d.D.P(0).Lp == 7500, $"damage to its controller is not halved (LP {d.D.P(0).Lp})");
        });
        T("P1 Vilepawn Archfiend protects", c =>
        {
            var s = B(new[] { "Vilepawn Archfiend", "Shadowknight Archfiend", Neo }, new[] { Dragon }); s.EndTurn();
            var v = Put(s, 0, "Vilepawn Archfiend"); var k = Put(s, 0, "Shadowknight Archfiend"); var n = Put(s, 0, Neo); var a = Put(s, 1, Dragon);
            var t = s.D.AttackTargets(a).ToList(); c(!t.Contains(k) && t.Contains(v) && t.Contains(n), $"targets: {string.Join(",", t)}");
            v.FaceUp = false; c(s.D.AttackTargets(a).Contains(k), "face-down: no protection");
        });

        T("P1 Blowback Dragon", c =>
        {
            bool hit = false, miss = false;
            foreach (var sd in seeds)
            {
                var s = B(new[] { "Blowback Dragon" }, new[] { "Swords of Revealing Light", Neo }, sd);
                Put(s, 0, "Blowback Dragon"); var t = SetTrap(s, 1, "Swords of Revealing Light");
                Use(s, "Blowback Dragon", "Swords of Revealing Light");
                int h = s.D.CoinLog.Count(k => k.heads); hit |= h >= 2; miss |= h < 2;
                c(s.D.CoinLog.Count == 3 && (t.Loc == Loc.Grave) == (h >= 2), $"{h} heads: target in {t.Loc}");
                s.D.RefreshPrompt(); c(!Acts(s, "Blowback Dragon"), "once per turn");
            }
            c(hit && miss, "both results seen");
        });

        T("P1 Sasuke Samurai 4", c =>
        {
            const string S4 = "Sasuke Samurai 4";
            bool win = false, lose = false;
            foreach (var sd in seeds)
            {
                // ruling: start of the Damage Step, before the flip: a face-down monster is destroyed without its Flip effect
                var s = B(new[] { S4 }, new[] { "Man-Eater Bug" }, sd); s.EndTurn().EndTurn();
                var a = Put(s, 0, S4); var bug = Put(s, 1, "Man-Eater Bug", set: true); bool up = false;
                s.D.OnEvent += e => { if (bug.Loc == Loc.Monster && bug.FaceUp) up = true; };
                Hit(s, S4, "Man-Eater Bug", "Heads", S4);
                bool h = s.D.CoinLog[0].heads; win |= h; lose |= !h;
                c(s.D.CoinLog.Count == 1 && bug.Loc == Loc.Grave, $"one coin ({s.D.CoinLog.Count})");
                c(h ? !up && a.Loc == Loc.Monster : a.Loc == Loc.Grave, $"right call={h}: bug flipped {up}, Sasuke in {a.Loc}");
            }
            c(win && lose, "both results seen");
            // attacked while face-down: it missed the start of the Damage Step
            var d = B(new[] { S4 }, new[] { Dragon }); d.EndTurn(); Put(d, 0, S4, set: true); Put(d, 1, Dragon); Hit(d, Dragon, S4);
            c(d.D.CoinLog.Count == 0, $"attacked face-down: no coin ({d.D.CoinLog.Count})");
            var f = B(new[] { S4 }, new[] { Dragon }); f.EndTurn(); Put(f, 0, S4); Put(f, 1, Dragon); Hit(f, Dragon, S4);
            c(f.D.CoinLog.Count == 1, "attacked face-up: coin");
            var x = B(new[] { S4 }, none1); x.EndTurn().EndTurn(); Put(x, 0, S4); x.D.RefreshPrompt(); x.Do(Act.ToBattle); Go(x); x.Do(Act.Attack, S4, "direct"); Go(x);
            c(x.D.CoinLog.Count == 0 && x.D.P(1).Lp == 6800, "direct attack: no coin");
        });

        T("P1 Abare Ushioni", c =>
        {
            foreach (var sd in seeds)
            {
                var s = B(new[] { "Abare Ushioni" }, none1, sd); Put(s, 0, "Abare Ushioni"); Use(s, "Abare Ushioni", "Tails");
                bool right = !s.D.CoinLog[0].heads;
                c(s.D.P(0).Lp == (right ? 8000 : 7000) && s.D.P(1).Lp == (right ? 7000 : 8000), $"right={right}: {s.D.P(0).Lp}/{s.D.P(1).Lp}");
                s.D.RefreshPrompt(); c(!Acts(s, "Abare Ushioni"), "once per turn");
            }
        });

        T("P1 Level Conversion Lab", c =>
        {
            // rulings: a Level change already on it (Cost Down) is overwritten, one applied after still counts, and
            // continuous ones too (A Legendary Ocean); the new Level stays on the field this turn
            int tried = 0;
            foreach (var sd in seeds)
            {
                Sc One(bool before, bool after, out Card sk, out int roll)
                {
                    var s = B(new[] { "Level Conversion Lab", Skull, "Cost Down", "Kuriboh", Elf }, none1, sd);
                    sk = s.D.P(0).Hand.First(k => k.Name == Skull); var dice = new List<int>(); Dice(s, dice);
                    SetTrap(s, 0, "Level Conversion Lab");
                    if (before) Use(s, "Cost Down", "Kuriboh");
                    Use(s, "Level Conversion Lab", Skull);
                    if (after) Use(s, "Cost Down", "Kuriboh");
                    roll = dice[0]; return s;
                }
                var a = One(false, false, out var m, out int r);
                if (r == 1) { c(m.Loc == Loc.Grave, "a 1 sends it to the GY"); continue; }
                tried++;
                c(a.D.Level(m) == r, $"roll {r}: Level {a.D.Level(m)}");
                var b = One(true, false, out m, out r); if (m.Loc == Loc.Hand) c(b.D.Level(m) == r, $"after Cost Down, roll {r}: Level {b.D.Level(m)}");
                var d = One(false, true, out m, out r); if (m.Loc == Loc.Hand) c(d.D.Level(m) == Math.Max(1, r - 2), $"then Cost Down, roll {r}: Level {d.D.Level(m)}");
                if (r <= 4) { a.D.RefreshPrompt(); var am = a.D.P(0).Hand.First(k => k.Name == Skull); if (a.D.Level(am) <= 4) { a.Do(Act.Summon, Skull); Go(a); c(am.Loc == Loc.Monster && a.D.Level(am) <= 4, "Normal Summoned without Tributes, keeps the Level"); a.EndTurn(); c(a.D.Level(am) == 6, "back to 6 next turn"); } }
            }
            c(tried > 5, "enough rolls");
            var o = B(new[] { "Level Conversion Lab", "Amphibian Beast", "A Legendary Ocean" }, none1, 2); SetTrap(o, 0, "A Legendary Ocean", up: true); SetTrap(o, 0, "Level Conversion Lab");
            var ab = o.D.P(0).Hand.FirstOrDefault(k => k.Name == "Amphibian Beast"); var od = new List<int>(); Dice(o, od); Use(o, "Level Conversion Lab", "Amphibian Beast");
            if (ab!.Loc == Loc.Hand) c(o.D.Level(ab) == Math.Max(1, od[0] - 1), $"under A Legendary Ocean, roll {od[0]}: Level {o.D.Level(ab)}");
        });

        T("P1 Prepare to Strike Back", c =>
        {
            const string P = "Prepare to Strike Back";
            var s = B(new[] { P, Neo }, new[] { Dragon }); SetTrap(s, 0, P, up: true); s.EndTurn();
            Put(s, 0, Neo, set: true); Put(s, 1, Dragon); Hit(s, Dragon, Neo); c(s.D.CoinLog.Count == 0, "face-down target: no coin");
            var a = B(new[] { P, Neo }, new[] { Dragon }); SetTrap(a, 0, P, up: true); a.EndTurn(); Put(a, 0, Neo); Put(a, 1, Dragon); Hit(a, Dragon, Neo); c(a.D.CoinLog.Count == 0, "Attack Position target: no coin");
            var w = B(new[] { P, Elf }, new[] { Neo }, 3); SetTrap(w, 0, P, up: true); w.EndTurn(); var e = Put(w, 0, Elf); e.Defense = true; Put(w, 1, Neo); Hit(w, Neo, Elf);
            c(w.D.CoinLog.Count == 1 && w.D.P(0).Lp is 8000 or 7100, $"ATK 1700 into DEF 2000: no effect damage (LP {w.D.P(0).Lp})");
        });

        T("P1 Fire Darts", c =>
        {
            var s = B(new[] { "Fire Darts" }, none1); Hand(s, 0); SetTrap(s, 0, "Fire Darts"); var d = new List<int>(); Dice(s, d); Use(s, "Fire Darts");
            c(d.Count == 3 && s.D.P(1).Lp == 8000 - 100 * d.Sum(), $"{string.Join("+", d)}: LP {s.D.P(1).Lp}");
        });

        T("P1 The Paths of Destiny", c =>
        {
            const string P = "The Paths of Destiny"; bool draw = false;
            foreach (var sd in seeds)
            {
                var s = B(new[] { P }, none1, sd); SetTrap(s, 0, P); Use(s, P); var h = s.D.CoinLog.Select(k => k.heads).ToList();
                c(h.Count == 2 && s.D.P(0).Lp == (h[0] ? 10000 : 6000) && s.D.P(1).Lp == (h[1] ? 10000 : 6000), $"{h[0]}/{h[1]}: {s.D.P(0).Lp}/{s.D.P(1).Lp}");
                // both Tails at 2000 LP: both take it at the same time, a draw
                var l = B(new[] { P }, none1, sd); SetTrap(l, 0, P); l.D.P(0).Lp = l.D.P(1).Lp = 2000; Use(l, P); var g = l.D.CoinLog.Select(k => k.heads).ToList();
                int want = !g[0] && !(g.Count > 1 && g[1]) ? (g.Count > 1 ? -1 : 1) : g[0] && g[1] ? -2 : g[0] ? 0 : 1;
                if (g.Count == 2 && !g[0] && !g[1]) draw = true;
                c(g.Count == 2 && l.D.Winner == want, $"2000 LP, {string.Join("/", g)}: winner {l.D.Winner} (want {want})");
            }
            c(draw, "double Tails seen");
        });

        T("P1 Snipe Hunter", c =>
        {
            bool hit = false, miss = false;
            foreach (var sd in seeds)
            {
                var s = B(new[] { "Snipe Hunter", Elf, Elf }, new[] { Neo }, sd); Put(s, 0, "Snipe Hunter"); var n = Put(s, 1, Neo); int hand = s.D.P(0).Hand.Count;
                var d = new List<int>(); Dice(s, d); Use(s, "Snipe Hunter", Elf, Neo); bool gone = d[0] is not (1 or 6); hit |= gone; miss |= !gone;
                c(s.D.P(0).Hand.Count == hand - 1 && (n.Loc == Loc.Grave) == gone, $"roll {d[0]}: {n.Loc}");
                s.D.RefreshPrompt(); c(Acts(s, "Snipe Hunter"), "no once per turn");
            }
            c(hit && miss, "both results seen");
            var e = B(new[] { "Snipe Hunter" }, none1); Put(e, 0, "Snipe Hunter"); Hand(e, 0); e.D.RefreshPrompt(); c(!e.D.Pending!.Options.Any(o => o.Act == Act.Activate), "empty hand: not offered");
        });

        T("P1 Gambler of Legend", c =>
        {
            var seen = new HashSet<int>();
            foreach (var sd in Enumerable.Range(1, 40).Select(i => (ulong)i))
            {
                var s = B(new[] { "Gambler of Legend" }, new[] { Neo, Dragon }, sd); var g = Put(s, 0, "Gambler of Legend"); Put(s, 1, Neo); Put(s, 1, Dragon);
                int h0 = s.D.P(0).Hand.Count, h1 = s.D.P(1).Hand.Count; Use(s, "Gambler of Legend"); int h = s.D.CoinLog.Count(k => k.heads); seen.Add(h);
                int opp = s.D.P(1).MonstersOnField.Count(), m = s.D.P(0).MonstersOnField.Count();
                var want = h switch { 3 => (0, 1, h0, h1), 2 => (2, 1, h0, h1 - 1), 1 => (2, 0, h0, h1), _ => (2, 1, 0, h1) };
                c((opp, m, s.D.P(0).Hand.Count, s.D.P(1).Hand.Count) == want, $"{h} heads: {(opp, m, s.D.P(0).Hand.Count, s.D.P(1).Hand.Count)} want {want}");
            }
            c(seen.Count == 4, $"results seen: {seen.Count}/4");
        });

        T("P1 Dice Try!", c =>
        {
            bool Can(string card, Action<Sc>? prep = null)
            {
                var s = B(new[] { card, Elf, Elf }, new[] { "Dice Try!" }); if (CardDb.Shared.Named(card).IsMonster) Put(s, 0, card); else if (CardDb.Shared.Named(card).IsTrap) SetTrap(s, 0, card);
                SetTrap(s, 1, "Dice Try!"); prep?.Invoke(s); s.D.RefreshPrompt(); s.Do(Act.Activate, card);
                while (s.D.Pending is { Kind: Ask.Pick or Ask.Choose } p) s.D.Submit(new Command(p.Player, new[] { 0 }));
                return Offers(s, "Dice Try!");
            }
            c(Can("Skull Dice", s => Put(s, 1, Elf)), "Skull Dice"); c(Can("Roulette Barrel"), "Roulette Barrel"); c(Can("Snipe Hunter"), "Snipe Hunter"); c(Can("Level Conversion Lab", s => Hand(s, 0, Elf)), "Level Conversion Lab");
            c(Can("Fire Darts", s => Hand(s, 0)), "Fire Darts");
            c(!Can("Dice Re-Roll"), "Dice Re-Roll rolls no die itself"); c(!Can("Needle Wall"), "Needle Wall's activation rolls no die"); c(!Can("Dangerous Machine Type-6"), "nor Dangerous Machine Type-6's");
            c(!Can("Abare Ushioni"), "a coin is not a die");
            var n = B(new[] { "Roulette Barrel" }, new[] { "Dice Try!" }); var rb = Put(n, 0, "Roulette Barrel"); SetTrap(n, 1, "Dice Try!"); var d = new List<int>(); Dice(n, d); n.D.RefreshPrompt(); n.Do(Act.Activate, "Roulette Barrel"); n.Respond("Dice Try!"); Go(n);
            c(rb.Loc == Loc.Grave && d.Count == 0, "monster effect negated, monster destroyed, no roll");
        });

        T("P1 Dice Re-Roll", c =>
        {
            // ruling: a card that rolls several dice rolls them all again
            foreach (var (card, n) in new[] { ("Roulette Barrel", 2), ("Fire Darts", 3) })
            {
                var s = B(new[] { "Dice Re-Roll", card }, none1); if (card == "Fire Darts") { SetTrap(s, 0, card); } else Put(s, 0, card); SetTrap(s, 0, "Dice Re-Roll"); Hand(s, 0);
                var again = 0; var once = 0; s.D.OnEvent += e => { if (e.Kind == EvKind.Die) { if (e.Arg == 1) again++; else once++; } };
                Use(s, "Dice Re-Roll"); Use(s, card); c(again == n && once == n, $"{card}: {once} rolled, {again} rolled again (want {n})");
            }
            // one time only, and not next turn
            foreach (var wait in new[] { false, true })
            {
                var t = B(new[] { "Dice Re-Roll", "Roulette Barrel", "Roulette Barrel" }, none1); Put(t, 0, "Roulette Barrel"); var b2 = Put(t, 0, "Roulette Barrel"); SetTrap(t, 0, "Dice Re-Roll"); int r = 0; t.D.OnEvent += e => { if (e.Kind == EvKind.Die) r++; };
                Use(t, "Dice Re-Roll"); if (wait) t.EndTurn().EndTurn(); else { Use(t, "Roulette Barrel"); c(r == 4, $"first use: {r} rolls (want 4)"); t.D.RefreshPrompt(); }
                r = 0; c(Acts(t, "Roulette Barrel"), "second Barrel ready"); Use(t, "Roulette Barrel"); c(r == 2, $"{(wait ? "next turn" : "second use")}: {r} rolls (want 2)");
            }
        });

        T("P1 Lucky Chance", c =>
        {
            const string L = "Lucky Chance";
            // effects activated, triggered on a Summon (Arcana Force, its own family) and in battle: call it, right = draw 1
            foreach (var (card, how) in new[] { ("Abare Ushioni", 0), ("Arcana Force III - The Empress", 1), ("Kryuel", 2) })
            {
                bool win = false, lose = false;
                foreach (var sd in seeds)
                {
                    var s = B(new[] { L, card }, new[] { Dragon }, sd); SetTrap(s, 0, L, up: true); int hand;
                    if (how == 0) { Put(s, 0, card); hand = s.D.P(0).Hand.Count; Use(s, card, "Heads", "Heads"); }
                    else if (how == 1) { Hand(s, 0, card); hand = 0; s.D.RefreshPrompt(); s.Do(Act.Summon, card); Go(s, "Heads"); }
                    else { s.EndTurn(); Put(s, 0, card); Put(s, 1, Dragon); hand = s.D.P(0).Hand.Count; Hit(s, Dragon, card, "Heads", "Heads"); }
                    if (s.D.CoinLog.Count != 1) { c(false, $"{card}: {s.D.CoinLog.Count} coins"); break; }
                    bool h = s.D.CoinLog[0].heads; win |= h; lose |= !h;
                    c(s.D.P(0).Hand.Count == hand + (h ? 1 : 0), $"{card}, heads={h}: hand {hand}->{s.D.P(0).Hand.Count}");
                }
                c(win && lose, $"{card}: both results seen");
            }
            var t = B(new[] { L, "Blowback Dragon" }, new[] { Neo }); SetTrap(t, 0, L, up: true); Put(t, 0, "Blowback Dragon"); Put(t, 1, Neo); int asked = 0; int th = t.D.P(0).Hand.Count; t.D.OnEvent += e => { if (t.D.Pending?.Text == "Lucky Chance: call it") asked++; };
            Use(t, "Blowback Dragon", Neo); c(t.D.P(0).Hand.Count == th && asked == 0, "3 coins: nothing");
            // two copies: only the one next to the effect in the chain counts
            foreach (var sd in seeds.Take(6))
            {
                var s = B(new[] { L, L, "Abare Ushioni" }, none1, sd); SetTrap(s, 0, L, up: true); SetTrap(s, 0, L, up: true); Put(s, 0, "Abare Ushioni"); int h0 = s.D.P(0).Hand.Count; Use(s, "Abare Ushioni", "Heads", "Heads", "Heads");
                c(s.D.P(0).Hand.Count == h0 + (s.D.CoinLog[0].heads ? 1 : 0), "two copies: 1 draw at most");
            }
        });

        // ------------------------------------------------------------------ Flip effects

        T("P1 Dragon Manipulator", c =>
        {
            var s = B(new[] { "Dragon Manipulator" }, new[] { Dragon, Neo }); var d = Put(s, 1, Dragon); Put(s, 1, Neo); FlipIt(s, "Dragon Manipulator", Dragon);
            c(d.Controller == 0, "taken"); s.EndTurn(); c(d.Controller == 1, "back at the End Phase");
            var f = B(new[] { "Dragon Manipulator" }, new[] { Dragon, Neo }); var fd = Put(f, 1, Dragon, set: true); Put(f, 1, Neo); FlipIt(f, "Dragon Manipulator"); c(fd.Controller == 1 && f.D.P(0).MonstersOnField.Count() == 1, "face-down Dragon / non-Dragon: nothing");
        });

        T("P1 Mysterious Guard", c =>
        {
            var s = B(new[] { "Mysterious Guard", Earth }, new[] { Neo, Dragon }); Put(s, 0, Earth); var n = Put(s, 1, Neo); var d = Put(s, 1, Dragon); FlipIt(s, "Mysterious Guard", Neo, Dragon);
            c(n.Loc == Loc.Deck && s.D.P(1).Deck[0] == n && d.Loc == Loc.Hand, $"Warrior out: {n.Loc} (top) and {d.Loc}");
            var a = B(new[] { "Mysterious Guard" }, new[] { Neo, Dragon }); var an = Put(a, 1, Neo); var ad = Put(a, 1, Dragon); FlipIt(a, "Mysterious Guard", Neo, Dragon); c(an.Loc == Loc.Deck && ad.Loc == Loc.Monster, "no Warrior: only one");
            var w = B(new[] { "Mysterious Guard", Earth }, new[] { Dragon }); var we = Put(w, 0, Earth); var wd = Put(w, 1, Dragon); FlipIt(w, "Mysterious Guard", Earth, Dragon); c(we.Loc == Loc.Deck && wd.Loc == Loc.Monster, "the only Warrior went first: the second stays");
        });

        T("P1 Cobra Jar", c =>
        {
            var s = B(new[] { "Cobra Jar" }, new[] { Dragon }); FlipIt(s, "Cobra Jar"); var tok = s.D.P(0).MonstersOnField.FirstOrDefault(m => m.IsToken);
            c(tok != null && s.D.Atk(tok) == 1200 && s.D.Def(tok) == 1200 && s.D.Race(tok) == "Reptile" && s.D.Level(tok) == 3, "token 1200/1200 Reptile Level 3");
            s.EndTurn(); Put(s, 1, Dragon); int lp = s.D.P(1).Lp; Hit(s, Dragon, "Poisonous Snake Token"); c(s.D.P(1).Lp == lp - 500, $"battle: 500 to the opponent ({lp}->{s.D.P(1).Lp})");
            var r = B(new[] { "Cobra Jar" }, new[] { Raise }); FlipIt(r, "Cobra Jar"); r.EndTurn(); Use(r, Raise); c(r.D.P(1).Lp == 8000, "destroyed by a card: no damage");
        });

        T("P1 Poison Mummy", c =>
        {
            var s = B(new[] { "Poison Mummy" }, new[] { Dragon }); FlipIt(s, "Poison Mummy"); c(s.D.P(1).Lp == 7500, "Flip Summon: 500");
            var a = B(new[] { "Poison Mummy" }, new[] { Dragon }); a.EndTurn(); var m = Put(a, 0, "Poison Mummy", set: true); Put(a, 1, Dragon); Hit(a, Dragon, "Poison Mummy"); c(a.D.P(1).Lp == 7500 && m.Loc == Loc.Grave, "attacked and destroyed: still 500");
        });

        foreach (var (cat, want, wrong) in new[] { ("A Cat of Ill Omen", "Trap Hole", Yami), ("An Owl of Luck", Yami, "Trap Hole") })
            T($"P1 {cat}", c =>
            {
                foreach (int nv in new[] { 0, 1, 2 })   // no Necrovalley, Necrovalley, Necrovalley negated by Imperial Order (rulings: still on the field)
                {
                    var s = B(new[] { cat, Elf, Elf, Elf, Elf, Elf, Elf, want, wrong }, new[] { "Necrovalley", "Imperial Order" }); var t = s.D.P(0).Deck.First(k => k.Name == want);
                    if (nv > 0) SetTrap(s, 1, "Necrovalley", up: true); if (nv == 2) SetTrap(s, 1, "Imperial Order", up: true);
                    bool shown = false, bad = false; s.D.OnEvent += e => { if (e.Kind == EvKind.Revealed && e.Player == 1 && e.Cards!.Contains(t)) shown = true; };
                    Put(s, 0, cat, set: true); s.D.RefreshPrompt(); s.Do(Act.FlipSummon, cat); while (s.Has(Ask.Respond)) s.Pass();
                    bad = s.D.Pending!.Options.Any(o => o.Card!.Name == wrong); Go(s, want);
                    c(!bad, "only its kind offered"); c(nv > 0 ? t.Loc == Loc.Hand : t.Loc == Loc.Deck && s.D.P(0).Deck[0] == t, $"Necrovalley case {nv}: {t.Loc}"); c(shown, $"case {nv}: shown to the opponent");
                }
            });

        T("P1 Jowls of Dark Demise", c =>
        {
            var s = B(new[] { "Jowls of Dark Demise" }, new[] { Dragon, Elf }); s.EndTurn().EndTurn(); var d = Put(s, 1, Dragon); Put(s, 1, Elf); FlipIt(s, "Jowls of Dark Demise", Dragon);
            c(d.Controller == 0, "taken"); s.D.RefreshPrompt(); s.Do(Act.ToBattle); Go(s); s.Do(Act.Attack, Dragon, "direct"); Go(s); c(s.D.P(1).Lp == 6100, "attacks directly over their Elf"); s.EndTurn(); c(d.Controller == 1, "back");
            s.D.RefreshPrompt(); c(!s.D.CanAttackDirectly(d) || !s.D.P(0).MonstersOnField.Any(), "the direct attack does not outlive the turn");
            var o = B(new[] { "Jowls of Dark Demise" }, new[] { Neo, Dragon }); o.EndTurn(); Put(o, 0, "Jowls of Dark Demise", set: true); var on = Put(o, 1, Neo); Put(o, 1, Dragon, set: true); Hit(o, Neo, "Jowls of Dark Demise", Dragon);
            c(o.D.P(0).MonstersOnField.Any(m => m.Name == Dragon && !m.FaceUp), "attacked: takes a face-down monster"); o.EndTurn(); c(o.D.P(1).MonstersOnField.Any(m => m.Name == Dragon), "back at the end of the opponent's turn");
        });

        T("P1 Gravekeeper's Spy", c =>
        {
            var s = B(new[] { "Gravekeeper's Spy", Elf, Elf, Elf, Elf, Elf, "Gravekeeper's Guard", "Gravekeeper's Chief", Neo }, none1); FlipIt(s, "Gravekeeper's Spy", "Gravekeeper's Guard");
            c(s.Mon(0, "Gravekeeper's Guard") is { FaceUp: true }, "Guard Summoned");
            var o = B(new[] { "Gravekeeper's Spy", Elf, Elf, Elf, Elf, Elf, "Gravekeeper's Guard", "Gravekeeper's Chief", Neo }, none1); Put(o, 0, "Gravekeeper's Spy", set: true); o.D.RefreshPrompt(); o.Do(Act.FlipSummon, "Gravekeeper's Spy"); while (o.Has(Ask.Respond)) o.Pass();
            c(o.D.Pending!.Options.All(k => k.Card!.Name == "Gravekeeper's Guard"), $"only 1500 or less ATK Gravekeeper's: {o.D.Pending}");
        });

        T("P1 Dimension Jar", c =>
        {
            var s = B(new[] { "Dimension Jar", Neo, Neo }, new[] { Dragon, Dragon, Dragon, Dragon, Raise }); s.EndTurn();
            Gy(s, 0, Neo); for (int i = 0; i < 4; i++) Gy(s, 1, Dragon); Gy(s, 1, Raise); Put(s, 0, "Dimension Jar", set: true); Put(s, 1, Elf);
            s.D.RefreshPrompt(); s.Do(Act.ToBattle); Go(s); var who = new List<int>(); s.Do(Act.Attack, Elf, "Dimension Jar");
            for (int g = 0; g < 40 && s.D.Pending is { } p && p.Kind != Ask.Battle; g++)
            {
                if (p.Kind == Ask.Pick) { who.Add(p.Player); c(p.Options.All(o => o.Card!.Data.IsMonster && o.Card.Owner != p.Player) && p.Max <= 3 && p.Min == 0, $"monsters of the other GY, up to 3: {p}"); s.D.Submit(new Command(p.Player, Enumerable.Range(0, p.Max).ToArray())); }
                else Go1(s);
            }
            c(who.SequenceEqual(new[] { 1, 0 }), $"turn player chooses first ({string.Join(",", who)})"); c(s.D.P(1).Banished.Count == 3 && s.D.P(0).Banished.Count is 1 or 2, $"3 of theirs, all of yours banished ({s.D.P(1).Banished.Count}, {s.D.P(0).Banished.Count})");
        });

        T("P1 Dark Cat with White Tail", c =>
        {
            const string D = "Dark Cat with White Tail";
            var s = B(new[] { D, Earth }, new[] { Neo, Dragon, Elf }); var e = Put(s, 0, Earth); var n = Put(s, 1, Neo); var d = Put(s, 1, Dragon); var x = Put(s, 1, Elf); FlipIt(s, D, Neo, Dragon, Earth);
            c(n.Loc == Loc.Hand && d.Loc == Loc.Hand && x.Loc == Loc.Monster && e.Loc == Loc.Hand, "2 of theirs + 1 of yours");
            // rulings: at least 2 of theirs and 1 of yours, else nothing
            var o = B(new[] { D }, new[] { Neo }); var on = Put(o, 1, Neo); var od = FlipIt(o, D); c(on.Loc == Loc.Monster && od.Loc == Loc.Monster, "they control 1: nothing");
            var a = B(new[] { D }, new[] { Neo, Dragon }); a.EndTurn(); Put(a, 0, D, set: true); var a1 = Put(a, 1, Neo); var a2 = Put(a, 1, Dragon); Hit(a, Dragon, D); c(a1.Loc == Loc.Monster && a2.Loc == Loc.Monster, "destroyed as your only monster: nothing");
        });

        T("P1 Arsenal Summoner", c =>
        {
            var no = new[] { "Celtic Guardian", "Winged Dragon, Guardian of the Fortress #1", "Winged Dragon, Guardian of the Fortress #2", "Guardian of the Labyrinth", "The Reliable Guardian" };
            var s = B(new[] { "Arsenal Summoner", Elf, Elf, Elf, Elf, Elf, "Guardian Sphinx", "Guardian of the Throne Room", "Skull Guardian", "Trap Hole" }.Concat(no).ToArray(), none1);
            Put(s, 0, "Arsenal Summoner", set: true); s.D.RefreshPrompt(); s.Do(Act.FlipSummon, "Arsenal Summoner"); while (s.Has(Ask.Respond)) s.Pass();
            var l = s.D.Pending!.Options.Select(o => o.Card!.Name).OrderBy(k => k).ToList(); c(l.SequenceEqual(new[] { "Guardian Sphinx", "Guardian of the Throne Room", "Skull Guardian" }.OrderBy(k => k)), $"offered: {string.Join(",", l)}");
            Go(s, "Guardian Sphinx"); c(s.D.P(0).Hand.Any(k => k.Name == "Guardian Sphinx"), "added");
        });
        T("P1 Iron Blacksmith Kotetsu", c =>
        {
            var s = B(new[] { "Iron Blacksmith Kotetsu", Elf, Elf, Elf, Elf, Elf, "Axe of Despair", Raise }, none1); FlipIt(s, "Iron Blacksmith Kotetsu", "Axe of Despair"); c(s.D.P(0).Hand.Any(k => k.Name == "Axe of Despair") && s.D.P(0).Hand.All(k => k.Name != Raise), "Equip Spell added");
        });
        T("P1 Gale Lizard", c =>
        {
            var s = B(new[] { "Gale Lizard" }, new[] { Neo }); var n = Put(s, 1, Neo, set: true); var g = FlipIt(s, "Gale Lizard", Neo); c(n.Loc == Loc.Hand && n.Controller == 1 && g.Loc == Loc.Monster, "their Set monster returned");
            var a = B(new[] { "Gale Lizard" }, new[] { Dragon }); a.EndTurn(); var ag = Put(a, 0, "Gale Lizard", set: true); var d = Put(a, 1, Dragon); Hit(a, Dragon, "Gale Lizard", Dragon); c(d.Loc == Loc.Hand && ag.Loc == Loc.Grave, "attacked: attacker returned after the battle");
        });
        T("P1 Crimson Ninja", c =>
        {
            foreach (var (t, up, dies) in new[] { ("Trap Hole", false, true), ("Swords of Revealing Light", false, false), ("Skill Drain", true, true) })
            {
                var s = B(new[] { "Crimson Ninja" }, new[] { t }); var k = SetTrap(s, 1, t, up); if (t == "Skill Drain") s.D.Flags[$"neg{k.Uid}"] = 1; bool shown = false; s.D.OnEvent += e => { if (e.Kind == EvKind.Revealed) shown = true; };
                FlipIt(s, "Crimson Ninja", t); c((k.Loc == Loc.Grave) == dies && (up || shown) && (dies || !k.FaceUp), $"{t}: {k.Loc}, shown {shown}");
            }
        });
        T("P1 Witch Doctor of Chaos", c =>
        {
            foreach (int side in new[] { 0, 1 }) { var s = B(new[] { "Witch Doctor of Chaos", Neo }, new[] { Neo, Raise }); var n = Gy(s, side, Neo); Gy(s, 1, Raise); FlipIt(s, "Witch Doctor of Chaos", Neo); c(n.Loc == Loc.Banished, $"side {side}: banished"); }
            var v = B(new[] { "Witch Doctor of Chaos" }, new[] { Neo, "Necrovalley" }); var vn = Gy(v, 1, Neo); SetTrap(v, 1, "Necrovalley", up: true); FlipIt(v, "Witch Doctor of Chaos", Neo); c(vn.Loc == Loc.Grave, "Necrovalley: stays");
        });
        T("P1 Night Assailant", c =>
        {
            const string N = "Night Assailant";
            var s = B(new[] { N }, new[] { Neo }); var n = Put(s, 1, Neo); FlipIt(s, N, Neo); c(n.Loc == Loc.Grave, "FLIP: destroys");
            // sent from the hand (discard cost): another Night Assailant may be chosen, never itself
            var d = B(new[] { N, N, "Snipe Hunter", "Man-Eater Bug" }, new[] { Neo }); Put(d, 0, "Snipe Hunter"); Put(d, 1, Neo); var old = d.D.P(0).Hand.First(k => k.Name == N); d.D.P(0).Hand.Remove(old); old.Loc = Loc.Grave; d.D.P(0).Grave.Add(old); old.FaceUp = true;
            Use(d, "Snipe Hunter", N, N, Neo); c(d.D.P(0).Hand.Contains(old) && d.D.P(0).Grave.Count(k => k.Name == N) == 1, $"the other copy came back (hand {string.Join(",", d.D.P(0).Hand)})");
            // both discarded together (Graceful Charity): each brings back the other
            var g = B(new[] { "Graceful Charity", N, N, Elf, Elf }, none1); Use(g, "Graceful Charity", N, N, N, N); c(g.D.P(0).Hand.Count(k => k.Name == N) == 2, $"two discarded together: both back ({g.D.P(0).Hand.Count(k => k.Name == N)})");
            var a = B(new[] { N, "Snipe Hunter" }, new[] { Neo }); Put(a, 0, "Snipe Hunter"); Put(a, 1, Neo); Use(a, "Snipe Hunter", N, Neo); c(a.D.P(0).Grave.Any(k => k.Name == N), "alone: stays in the GY");
        });
        T("P1 Sonic Jammer", c =>
        {
            var s = B(new[] { "Sonic Jammer", "Dian Keto the Cure Master" }, new[] { "Dian Keto the Cure Master", "Trap Hole" }); FlipIt(s, "Sonic Jammer"); c(Offers(s, "Dian Keto the Cure Master"), "your Spells still work"); s.EndTurn();
            c(!s.D.Pending!.Options.Any(o => o.Act == Act.Activate && o.Card!.Data.IsSpell), "their turn: no Spells"); s.EndTurn().EndTurn(); c(s.D.Pending!.Options.Any(o => o.Act == Act.Activate && o.Card!.Data.IsSpell), "the turn after: Spells again");
        });
        T("P1 Desertapir", c =>
        {
            var s = B(new[] { "Desertapir", "Desertapir" }, new[] { Neo }); Put(s, 0, "Desertapir"); var n = Put(s, 1, Neo); Put(s, 0, "Desertapir", set: true); s.D.RefreshPrompt(); s.Do(Act.FlipSummon, "Desertapir"); while (s.Has(Ask.Respond)) s.Pass();
            c(s.D.Pending!.Options.All(o => o.Card!.Name == Neo), "never a Desertapir"); Go(s, Neo); c(!n.FaceUp && n.Defense, "face-down Defense");
        });
        T("P1 Hade-Hane", c =>
        {
            var s = B(new[] { "Hade-Hane" }, new[] { Neo, Dragon, Elf }); Put(s, 1, Neo); Put(s, 1, Dragon, set: true); Put(s, 1, Elf); FlipIt(s, "Hade-Hane", Neo, Dragon, Elf); c(!s.D.P(1).MonstersOnField.Any() && s.Mon(0, "Hade-Hane") != null, "3 returned");
            var z = B(new[] { "Hade-Hane" }, new[] { Neo }); Put(z, 1, Neo); FlipIt(z, "Hade-Hane"); c(z.Mon(1, Neo) != null, "zero is allowed");
        });
        T("P1 Nobleman-Eater Bug", c =>
        {
            var s = B(new[] { "Nobleman-Eater Bug" }, new[] { Neo, Dragon, Elf }); Put(s, 1, Neo); Put(s, 1, Dragon); Put(s, 1, Elf); FlipIt(s, "Nobleman-Eater Bug", Neo, Dragon); c(s.D.P(1).MonstersOnField.Count() == 1 && s.D.P(0).MonstersOnField.Count() == 1, "2 destroyed");
            var a = B(new[] { "Nobleman-Eater Bug" }, none1); var b = FlipIt(a, "Nobleman-Eater Bug"); c(b.Loc == Loc.Grave, "alone: destroys itself (ruling)");
        });
        T("P1 Rafflesia Seduction", c =>
        {
            var s = B(new[] { "Rafflesia Seduction" }, new[] { Neo, Dragon }); var n = Put(s, 1, Neo); Put(s, 1, Dragon, set: true); Put(s, 0, "Rafflesia Seduction", set: true); s.D.RefreshPrompt(); s.Do(Act.FlipSummon, "Rafflesia Seduction"); while (s.Has(Ask.Respond)) s.Pass();
            c(s.D.Pending!.Options.All(o => o.Card == n), "face-up only"); Go(s, Neo); c(n.Controller == 0, "taken"); s.EndTurn(); c(n.Controller == 1, "back");
        });

        foreach (var (ch, prey) in new[] { ("Wynn the Wind Charmer", Wind), ("Aussa the Earth Charmer", Earth), ("Hiita the Fire Charmer", Fire), ("Eria the Water Charmer", "Fairy of the Fountain") })
            T($"P1 {ch}", c =>
            {
                Sc Start(out Card w, out Card t, params string[] more) { var s = B(new[] { ch }.Concat(more).ToArray(), new[] { prey, Neo, Moon, Raise, "Compulsory Evacuation Device", "Penguin Soldier", Skull }); t = Put(s, 1, prey); Put(s, 1, Neo); w = FlipIt(s, ch, prey); return s; }
                var a = Start(out var wy, out var tk); c(tk.Controller == 0, "taken"); a.EndTurn().EndTurn().EndTurn(); c(tk.Controller == 0, "kept turn after turn while face-up"); a.D.RefreshPrompt();
                var m = Start(out wy, out tk); m.EndTurn(); Use(m, Moon, ch); c(!wy.FaceUp && tk.Controller == 1, $"{ch} turned face-down: control ends (controller {tk.Controller})");
                foreach (var to in new[] { Loc.Grave, Loc.Hand, Loc.Banished, Loc.Deck })
                { var l = Start(out wy, out tk); l.D.MoveTo(wy, to).GetAwaiter(); c(tk.Controller == 1, $"{ch} to the {to}: control ends (controller {tk.Controller})"); }
                var set = B(new[] { ch }, new[] { prey }); var hid = Put(set, 1, prey, set: true); FlipIt(set, ch); c(hid.Controller == 1, "a face-down monster is no target");
                var dead = B(new[] { ch }, new[] { prey, "Blue-Eyes White Dragon" }); dead.EndTurn(); var dw = Put(dead, 0, ch, set: true); var dp = Put(dead, 1, prey); Put(dead, 1, "Blue-Eyes White Dragon"); int moves = 0; dead.D.OnEvent += e => { if (e.Kind == EvKind.ControlChanged) moves++; };
                Hit(dead, "Blue-Eyes White Dragon", ch); c(dw.Loc == Loc.Grave && dp.Controller == 1 && moves == 0, $"destroyed by the attack: takes nothing ({moves} control changes)");
                // ruling: Skill Drain later does not undo it
                var sk = Start(out wy, out tk, "Skill Drain"); SetTrap(sk, 0, "Skill Drain", up: true); sk.EndTurn(); c(tk.Controller == 0, "Skill Drain after it: kept");
            });

        T("P1 White Ninja", c =>
        {
            var s = B(new[] { "White Ninja" }, new[] { Neo, Dragon }); var n = Put(s, 1, Neo, set: true); var d = Put(s, 1, Dragon); FlipIt(s, "White Ninja", Neo); c(n.Loc == Loc.Grave && d.Loc == Loc.Monster, "Defense Position monster destroyed");
            var a = B(new[] { "White Ninja" }, new[] { Neo }); var an = Put(a, 1, Neo); FlipIt(a, "White Ninja"); c(an.Loc == Loc.Monster, "Attack Position is no target");
        });
        T("P1 Guard Dog", c =>
        {
            const string G = "Guard Dog";
            // flipped by their attack: no Special Summon for the rest of their turn, from either GY
            var s = B(new[] { G, Skull }, new[] { Reborn, Cotb, Neo, Dragon, "Scapegoat" }); s.EndTurn(); Gy(s, 0, Skull); Gy(s, 1, Neo); SetTrap(s, 1, Cotb); SetTrap(s, 1, "Scapegoat"); Put(s, 0, G, set: true); Put(s, 1, Dragon);
            s.D.RefreshPrompt(); c(Acts(s, Reborn) && Acts(s, Cotb) && Acts(s, "Scapegoat"), "before the flip: all offered"); s.Do(Act.ToBattle); Go(s); s.Do(Act.Attack, Dragon, G); Go(s); s.Do(Act.ToMain2); Go(s); s.D.RefreshPrompt();
            c(!Acts(s, Cotb), "Call of the Haunted not offered"); c(!Acts(s, Reborn), "Monster Reborn not offered (their GY and yours)"); c(!Acts(s, "Scapegoat"), "Scapegoat not offered");
            c(s.D.CanSpecialSummon(s.D.P(1).Grave.First(k => k.Name == Neo), 0), "you may still Special Summon, also from their GY");
            // Call of the Haunted already on the chain when the lock comes: it does not stay on the field for nothing
            s.EndTurn().EndTurn(); s.D.RefreshPrompt(); c(Acts(s, Cotb), "next turn: offered again");
        });
        T("P1 Call Of The Haunted finds nothing: it leaves", c =>
        {
            var s = B(new[] { "Disappear" }, new[] { Cotb, Neo }); s.EndTurn(); Gy(s, 1, Neo); var k = SetTrap(s, 1, Cotb); SetTrap(s, 0, "Disappear"); s.D.RefreshPrompt(); s.Do(Act.Activate, Cotb); Until(s, "Disappear");
            Go(s, Neo); c(s.D.P(1).Banished.Any(m => m.Name == Neo), "its only monster banished first"); c(k.Loc == Loc.Grave, $"Call of the Haunted in {k.Loc}");
        });
        T("P1 Searchlightman", c =>
        {
            const string L = "Searchlightman";
            var s = B(new[] { L, Neo }, new[] { Dragon, Elf, "Trap Hole", Moon, "Stealth Bird" }); s.EndTurn(); Put(s, 0, L, set: true); Put(s, 0, Neo); Put(s, 1, Dragon); var sb = Put(s, 1, "Stealth Bird"); Hit(s, Dragon, L); s.Do(Act.ToMain2); Go(s); s.D.RefreshPrompt();
            c(!s.D.Pending!.Options.Any(o => o.Act is Act.Set or Act.SetSpell), "nothing can be Set"); c(s.D.Pending.Options.Any(o => o.Act == Act.Summon), "Normal Summon still works");
            if (s.D.Pending.Options.Any(o => o.Act == Act.Activate && o.Card == sb)) Use(s, "Stealth Bird"); c(sb.FaceUp, "Stealth Bird cannot turn itself face-down");
            if (Offers(s, Moon)) Use(s, Moon, Neo); c(s.Mon(0, Neo) is { FaceUp: true }, "nor Book of Moon flip a monster"); s.EndTurn(); s.D.RefreshPrompt(); c(s.D.Pending!.Options.Any(o => o.Act == Act.Set), "you may Set on your turn");
        });
        T("P1 Whirlwind Weasel", c =>
        {
            const string W = "Whirlwind Weasel";
            var s = B(new[] { W, Raise }, new[] { Dragon, "Dian Keto the Cure Master", "Trap Hole" }); s.EndTurn(); Put(s, 0, W, set: true); Put(s, 1, Dragon); Hit(s, Dragon, W); s.Do(Act.ToMain2); Go(s); s.D.RefreshPrompt();
            c(!s.D.Pending!.Options.Any(o => o.Act == Act.Activate), "no Spells / Traps this turn"); s.EndTurn(); s.D.RefreshPrompt(); c(Offers(s, Raise), "yours work");
            var m = B(new[] { W, Neo }, new[] { "Trap Hole" }); SetTrap(m, 1, "Trap Hole"); FlipIt(m, W); m.D.RefreshPrompt(); Hand(m, 0, Neo); m.D.RefreshPrompt(); m.Do(Act.Summon, Neo); c(!Offers(m, "Trap Hole"), "their Set Trap Hole is locked too"); Go(m);
        });
        T("P1 Crystal Seer", c =>
        {
            var s = B(new[] { "Crystal Seer", Elf, Elf, Elf, Elf, Elf, Neo, Dragon }, none1); var shown = new HashSet<int>(); s.D.OnEvent += e => { if (e.Kind == EvKind.Revealed && e.Cards!.Any(k => k.Name == Dragon)) shown.Add(e.Player); };
            FlipIt(s, "Crystal Seer", Neo); c(s.D.P(0).Hand.Any(k => k.Name == Neo) && s.D.P(0).Deck[^1].Name == Dragon, "one to the hand, the other to the bottom"); c(shown.Count == 2, $"both players see both cards ({shown.Count})");
            // rulings: with 1 card in the Deck nothing happens; under Deck Lockdown the chosen card goes to the GY
            var o = B(new[] { "Crystal Seer" }, none1); var pl = o.D.P(0); Put(o, 0, "Crystal Seer", set: true); while (pl.Deck.Count > 1) { var k = pl.Deck[^1]; pl.Deck.Remove(k); pl.Banished.Add(k); k.Loc = Loc.Banished; } int h = pl.Hand.Count;
            o.D.RefreshPrompt(); o.Do(Act.FlipSummon, "Crystal Seer"); Go(o); c(pl.Deck.Count == 1 && pl.Hand.Count == h, "1 card in the Deck: nothing");
            var l = B(new[] { "Crystal Seer", Elf, Elf, Elf, Elf, Elf, Neo, Dragon }, new[] { "Deck Lockdown" }); SetTrap(l, 1, "Deck Lockdown", up: true); FlipIt(l, "Crystal Seer", Neo); c(l.D.P(0).Grave.Any(k => k.Name == Neo) && l.D.P(0).Deck[^1].Name == Dragon, "Deck Lockdown: to the GY");
        });
        T("P1 Gravitic Orb", c =>
        {
            var s = B(new[] { "Gravitic Orb" }, new[] { Neo, Dragon, Elf }); var n = Put(s, 1, Neo); var d = Put(s, 1, Dragon); d.Defense = true; var e = Put(s, 1, Elf, set: true); var g = FlipIt(s, "Gravitic Orb"); c(n.Defense && !d.Defense && e.Defense && !e.FaceUp && !g.Defense, "all their face-up monsters turned");
        });
        T("P1 Phantom Cricket", c =>
        {
            var s = B(new[] { "Phantom Cricket" }, new[] { Neo, Dragon }); var n = Put(s, 1, Neo, set: true); var d = Put(s, 1, Dragon); FlipIt(s, "Phantom Cricket", Neo); c(n.Loc == Loc.Deck && s.D.P(1).Deck[0] == n && d.Loc == Loc.Monster, "face-down one on top of the Deck");
        });
        T("P1 Magnetic Mosquito", c =>
        {
            var s = B(new[] { "Magnetic Mosquito", Mech }, new[] { Mech, Mech, Neo }); var a = Put(s, 0, Mech); var b = Put(s, 1, Mech); var h = Put(s, 1, Mech, set: true); var n = Put(s, 1, Neo); FlipIt(s, "Magnetic Mosquito"); c(a.Loc == Loc.Grave && b.Loc == Loc.Grave && h.Loc == Loc.Monster && n.Loc == Loc.Monster, "all face-up Machines, both sides");
        });
        T("P1 Batteryman Micro-Cell", c =>
        {
            const string M = "Batteryman Micro-Cell";
            var s = B(new[] { M, Elf, Elf, Elf, Elf, Elf, "Batteryman AA", Neo }, new[] { Dragon }); var m = FlipIt(s, M, "Batteryman AA"); c(s.Mon(0, "Batteryman AA") != null, "Batteryman Summoned"); s.EndTurn(); Put(s, 1, Dragon); int h = s.D.P(0).Hand.Count; Hit(s, Dragon, M); c(m.Loc == Loc.Grave && s.D.P(0).Hand.Count == h + 1, $"destroyed in battle: draws ({h}->{s.D.P(0).Hand.Count})");
            var a = B(new[] { M, Elf, Elf, Elf, Elf, Elf, Elf, Elf, "Batteryman AA" }, new[] { Dragon }); a.EndTurn(); Put(a, 0, M, set: true); Put(a, 1, Dragon); h = a.D.P(0).Hand.Count; Hit(a, Dragon, M, "Batteryman AA"); c(a.D.P(0).Hand.Count == h + 1 && a.Mon(0, "Batteryman AA") != null, $"flipped by that same attack: both ({h}->{a.D.P(0).Hand.Count})");
            var n = B(new[] { M }, new[] { Dragon }); n.EndTurn(); Put(n, 0, M); Put(n, 1, Dragon); h = n.D.P(0).Hand.Count; Hit(n, Dragon, M); c(n.D.P(0).Hand.Count == h, "never face-down: no draw");
            var r = B(new[] { M, Elf, Elf, Elf, Elf, Elf, "Batteryman AA" }, new[] { Raise }); FlipIt(r, M, "Batteryman AA"); r.EndTurn(); h = r.D.P(0).Hand.Count; Use(r, Raise); c(r.D.P(0).Hand.Count == h, "destroyed by a card: no draw");
            var f = B(new[] { M, "Ceasefire", Elf, Elf, Elf, Elf, "Batteryman AA" }, new[] { Dragon }); var fm = Put(f, 0, M, set: true); SetTrap(f, 0, "Ceasefire"); Use(f, "Ceasefire"); c(fm.FaceUp && f.Mon(0, "Batteryman AA") == null, "Ceasefire: no Flip effect"); f.EndTurn(); Put(f, 1, Dragon); h = f.D.P(0).Hand.Count; Hit(f, Dragon, M); c(f.D.P(0).Hand.Count == h + 1, "...but it was turned face-up: draws (ruling)");
        });
        T("P1 DUCKER Mobile Cannon", c =>
        {
            var s = B(new[] { "DUCKER Mobile Cannon", Neo, Skull }, none1); var n = Gy(s, 0, Neo); Gy(s, 0, Skull); Put(s, 0, "DUCKER Mobile Cannon", set: true); s.D.RefreshPrompt(); s.Do(Act.FlipSummon, "DUCKER Mobile Cannon"); while (s.Has(Ask.Respond)) s.Pass(); c(s.D.Pending!.Options.All(o => o.Card == n), "Level 4 only"); Go(s, Neo); c(n.Loc == Loc.Hand, "back to the hand");
        });

        // ------------------------------------------------------------------ the same bugs on other cards

        T("P1 sibling Giant Kozaky", c =>
        {
            var s = B(new[] { "Giant Kozaky", "Kozaky" }, new[] { Raise }); Put(s, 0, "Kozaky"); Put(s, 0, "Giant Kozaky"); s.EndTurn(); Use(s, Raise); c(s.D.P(0).Lp == 5500, $"destroyed: 2500 to its controller (LP {s.D.P(0).Lp})");
        });
        T("P1 sibling Kozaky's Self-Destruct Button", c =>
        {
            var s = B(new[] { "Kozaky's Self-Destruct Button" }, new[] { Mst }); SetTrap(s, 0, "Kozaky's Self-Destruct Button"); s.EndTurn(); Use(s, Mst, "Kozaky's Self-Destruct Button"); c(s.D.P(1).Lp == 7000, $"Set card destroyed: 1000 to the destroyer (LP {s.D.P(1).Lp})");
        });
        foreach (var (card, after) in new[] { ("Aegis of Gaia", 8000), ("Destructive Draw", 5000) })
            T($"P1 sibling {card}", c =>
            {
                var s = B(new[] { card }, new[] { Mst, "Giant Trunade" }); SetTrap(s, 0, card); Use(s, card); int lp = s.D.P(0).Lp; s.D.P(0).Lp = lp = 11000; s.EndTurn(); lp = s.D.P(0).Lp; Use(s, Mst, card); c(s.D.P(0).Lp == lp - 3000, $"removed: 3000 damage ({lp}->{s.D.P(0).Lp})");
                var t = B(new[] { card }, new[] { "Giant Trunade" }); SetTrap(t, 0, card); Use(t, card); t.EndTurn(); lp = t.D.P(0).Lp; Use(t, "Giant Trunade"); c(t.D.P(0).Lp == lp - 3000, $"returned to the hand: 3000 too ({lp}->{t.D.P(0).Lp})");
            });
        T("P1 sibling Smoke Grenade of the Thief", c =>
        {
            var s = B(new[] { "Smoke Grenade of the Thief", Neo }, new[] { Mst, Dragon }); Put(s, 0, Neo); Use(s, "Smoke Grenade of the Thief", Neo); s.EndTurn(); int h = s.D.P(1).Hand.Count; Use(s, Mst, "Smoke Grenade of the Thief", Dragon); c(s.D.P(1).Hand.Count == h - 2, $"their hand loses 1 more ({h}->{s.D.P(1).Hand.Count})");
        });
        T("P1 sibling Nitro Unit", c =>
        {
            var s = B(new[] { "Nitro Unit", Skull }, new[] { Neo }); s.EndTurn().EndTurn(); Put(s, 1, Neo); Put(s, 0, Skull); Use(s, "Nitro Unit", Neo); Hit(s, Skull, Neo); c(s.D.P(1).Lp == 8000 - 800 - 1700, $"battle 800 + Neo's 1700 (LP {s.D.P(1).Lp})");
        });
        T("P1 sibling Dark Coffin", c =>
        {
            var s = B(new[] { "Dark Coffin" }, new[] { Mst }); SetTrap(s, 0, "Dark Coffin"); s.EndTurn(); int h = s.D.P(1).Hand.Count; Use(s, Mst, "Dark Coffin"); c(s.D.P(1).Hand.Count == h - 2, $"the opponent discards ({h}->{s.D.P(1).Hand.Count})");
        });
        T("P1 sibling Security Orb", c =>
        {
            var s = B(new[] { "Security Orb" }, new[] { Mst, Neo }); SetTrap(s, 0, "Security Orb"); s.EndTurn(); var n = Put(s, 1, Neo); Use(s, Mst, "Security Orb", Neo); c(n.Loc == Loc.Grave, "Set card destroyed: destroys a monster");
        });
        T("P1 sibling Alien Grey", c =>
        {
            const string A = "Alien Grey";
            var s = B(new[] { A }, new[] { Dragon }); s.EndTurn(); Put(s, 0, A, set: true); Put(s, 1, Dragon); int h = s.D.P(0).Hand.Count; Hit(s, Dragon, A); c(s.D.P(0).Hand.Count == h + 1, "flipped by that same attack: draws");
            var n = B(new[] { A }, new[] { Dragon }); n.EndTurn(); Put(n, 0, A); Put(n, 1, Dragon); h = n.D.P(0).Hand.Count; Hit(n, Dragon, A); c(n.D.P(0).Hand.Count == h, "never face-down: no draw");
        });
        T("P1 sibling Call Of The Haunted / Premature Burial returned to the hand", c =>
        {
            foreach (var card in new[] { Cotb, "Premature Burial" })
            {
                var s = B(new[] { card, Neo }, new[] { "Giant Trunade" }); var n = Gy(s, 0, Neo); if (card == Cotb) SetTrap(s, 0, card); Use(s, card, Neo); c(n.Loc == Loc.Monster, "revived"); s.EndTurn(); Use(s, "Giant Trunade");
                c(n.Loc == (card == Cotb ? Loc.Grave : Loc.Monster), $"{card} to the hand: the monster is in {n.Loc}");
            }
        });
        T("P1 sibling own LeftField event reaches a card in the Deck", c =>
        {
            const string S = "Serpentine Princess";
            var s = B(new[] { "Mysterious Guard" }, new[] { S, Elf, Elf, Elf, Elf, Elf, "Kuriboh" }); var p = Put(s, 1, S); FlipIt(s, "Mysterious Guard", S, "Kuriboh"); c(p.Loc == Loc.Deck, "returned to the Deck"); c(s.Mon(1, "Kuriboh") != null, "a Level 3 or lower monster comes out");
        });
        T("P1 sibling Darkbishop / Infernalqueen / Skull Archfiend / Terrorking roll when the effect resolves", c =>
        {
            foreach (var (arch, hits) in new[] { ("Darkbishop Archfiend", new[] { 1, 3, 6 }), ("Infernalqueen Archfiend", new[] { 2, 5 }), ("Skull Archfiend of Lightning", new[] { 1, 3, 6 }), ("Terrorking Archfiend", new[] { 2, 5 }) })
            {
                var seen = new HashSet<bool>();
                foreach (var sd in seeds)
                {
                    var s = B(new[] { arch, "Magic Jammer", Elf }, new[] { Moon }, sd); s.EndTurn(); var m = Put(s, 0, arch); var d = new List<int>(); Dice(s, d); Use(s, Moon, arch);
                    if (d.Count != 1) { c(false, $"{arch}: {d.Count} rolls"); break; }
                    seen.Add(hits.Contains(d[0])); c(m.FaceUp == hits.Contains(d[0]), $"{arch} roll {d[0]}: face-up {m.FaceUp}");
                }
                c(seen.Count == 2, $"{arch}: both results seen");
                var j = B(new[] { arch, "Magic Jammer", Elf }, new[] { Moon }); j.EndTurn(); Put(j, 0, arch); SetTrap(j, 0, "Magic Jammer"); j.D.RefreshPrompt(); var jd = new List<int>(); Dice(j, jd); j.Do(Act.Activate, Moon); while (j.Has(Ask.Pick)) j.Pick(arch); Until(j, "Magic Jammer"); Go(j); c(jd.Count == 0 && j.D.P(0).Grave.Any(k => k.Name == "Magic Jammer"), $"{arch}: negated by Magic Jammer, no roll");
            }
        });
        T("P1 sibling control taken during the End Phase ends in it", c =>
        {
            var s = B(new[] { "Jowls of Dark Demise", "Ceasefire", "Desert Sunlight" }, new[] { Neo }); s.EndTurn().EndTurn(); var n = Put(s, 1, Neo); Put(s, 0, "Jowls of Dark Demise", set: true); SetTrap(s, 0, "Desert Sunlight"); s.D.RefreshPrompt(); s.Do(Act.EndTurn);
            for (int g = 0; g < 20 && s.D.Phase != Phase.End && s.Has(Ask.Respond); g++) s.Pass();
            if (s.D.Phase != Phase.End || !Offers(s, "Desert Sunlight")) { c(false, $"not reached: {s.D.Phase} {s.D.Pending}"); return; }
            bool took = false; s.D.OnEvent += e => { if (e.Kind == EvKind.ControlChanged && e.Player == 0) took = true; }; s.Respond("Desert Sunlight"); Go(s, Neo); c(took, "taken in the End Phase"); c(n.Controller == 1, $"back before the next turn (controller {n.Controller})");
        });
        T("P1 sibling Token cards under Guard Dog", c =>
        {
            foreach (var (card, prep) in new (string, Action<Sc>?)[] { ("Scapegoat", null), ("Stray Lambs", null), ("Fires of Doomsday", null), ("Multiply", s => Put(s, 1, "Kuriboh")), ("Multiplication of Ants", s => Put(s, 1, "Basic Insect")), ("Tricky Spell 4", s => Put(s, 1, "The Tricky")) })
            {
                var s = B(new[] { "Guard Dog", Elf }, new[] { card, Dragon, "Kuriboh", "Basic Insect", "The Tricky" }); s.EndTurn(); SetTrap(s, 1, card); Put(s, 0, Elf); Put(s, 0, "Guard Dog", set: true); Put(s, 1, Dragon); prep?.Invoke(s); s.D.RefreshPrompt();
                c(Acts(s, card), $"{card}: offered before"); Hit(s, Dragon, "Guard Dog"); if (s.Has(Ask.Battle)) { s.Do(Act.ToMain2); Go(s); } s.D.RefreshPrompt(); c(!Acts(s, card), $"{card}: not offered after the flip");
            }
        });
        T("P1 sibling Searchlightman: Cyber Jar brings theirs out face-up", c =>
        {
            var s = B(new[] { "Searchlightman", "Cyber Jar" }, new[] { Dragon, Elf, Elf, Elf, Elf, Elf, Elf, Elf, Elf, Elf, Elf }); s.EndTurn(); Put(s, 0, "Searchlightman", set: true); Put(s, 0, "Cyber Jar", set: true); Put(s, 1, Dragon); Put(s, 1, Elf);
            Hit(s, Dragon, "Searchlightman"); s.Do(Act.Attack, Elf, "Cyber Jar"); Go(s, Enumerable.Repeat("Face-down Defense", 20).ToArray()); c(s.D.P(1).MonstersOnField.Any() && s.D.P(1).MonstersOnField.All(m => m.FaceUp), $"theirs all face-up ({s.D.P(1).MonstersOnField.Count()})");
        });
        T("P1 sibling Special Summon locks by summoner", c =>
        {
            // "you cannot Special Summon this turn" also covers the opponent's GY (Monster Reborn on their monster), and only you
            foreach (var card in new[] { "Scapegoat", "Fires of Doomsday" })
            {
                var s = B(new[] { card }, new[] { Neo }); var n = Gy(s, 1, Neo); if (card == "Scapegoat") { } Use(s, card); c(!s.D.CanSpecialSummon(n, 0), $"{card}: you cannot take their monster from the GY"); c(s.D.CanSpecialSummon(n, 1), $"{card}: they still can");
            }
        });
        Patch1Review(T);
    }

    /// Boards the independent reviews of patch 1 added.
    static void Patch1Review(Action<string, Action<Action<bool, string>>> T)
    {
        const string Raise = "Raigeki", Reborn = "Monster Reborn", Cotb = "Call Of The Haunted", PB = "Premature Burial", Moon = "Book of Moon", Mst = "Mystical Space Typhoon", GT = "Giant Trunade", Skull = "Summoned Skull", G = "Guard Dog", L = "Searchlightman", W = "Wynn the Wind Charmer";
        ulong[] seeds = Enumerable.Range(1, 16).Select(i => (ulong)i).ToArray();
        static bool Special(Sc s, string card) { s.D.RefreshPrompt(); return s.D.Pending!.Options.Any(o => o.Act == Act.Special && o.Card?.Name == card); }

        T("P1R Summon to the other side: the lock is on who Summons", c =>
        {
            foreach (var guard in new[] { "Vanity's Ruler", G }) foreach (var big in new[] { "Lava Golem", "Grinder Golem", "Alien Skull" })
            {
                var s = B(new[] { big, "Vanity's Ruler", G }, new[] { "Kuriboh", "Kuriboh" }); Hand(s, 0, big); Put(s, 1, "Kuriboh"); Put(s, 1, "Kuriboh");
                if (guard == G) FlipIt(s, G); else Put(s, 0, guard);
                c(Special(s, big), $"{guard}/{big}: offered"); s.Do(Act.Special, big); Go(s); c(s.Mon(1, big) != null, $"your {guard} does not stop your {big}");
            }
            var o = B(new[] { G, Elf }, new[] { "Lava Golem", "Ojama Trio", Dragon, "Foolish Revival", Reborn }); o.EndTurn(); Hand(o, 1, "Lava Golem", Reborn); SetTrap(o, 1, "Foolish Revival"); Gy(o, 0, Elf); SetTrap(o, 1, "Ojama Trio"); Put(o, 0, G, set: true); Put(o, 0, Elf); Put(o, 1, Dragon);
            Hit(o, Dragon, G); if (o.Has(Ask.Battle)) { o.Do(Act.ToMain2); Go(o); } c(!Special(o, "Lava Golem"), "locked: no Lava Golem"); foreach (var k in new[] { "Foolish Revival", "Ojama Trio", Reborn }) c(!Acts(o, k), $"locked: no {k}");
            var m = B(new[] { G, "Ojama Trio", "Foolish Revival" }, new[] { Neo }); var n = Gy(m, 1, Neo); SetTrap(m, 0, "Ojama Trio"); SetTrap(m, 0, "Foolish Revival"); FlipIt(m, G); m.D.RefreshPrompt(); c(Acts(m, "Foolish Revival"), "your Foolish Revival is offered"); Use(m, "Foolish Revival"); c(n.Loc == Loc.Monster && n.Controller == 1, "...and works"); Use(m, "Ojama Trio"); c(m.D.P(1).MonstersOnField.Count() == 4, "your Ojama Trio makes 3 Tokens");
            var v = B(new[] { G, Dragon }, new[] { "Nimble Musasabi", "Nimble Musasabi", "Nimble Musasabi", Elf, Elf, Elf, Elf, Elf, Elf }); v.EndTurn().EndTurn(); foreach (var k in v.D.P(1).Hand.Where(k => k.Name == "Nimble Musasabi").ToList()) { v.D.P(1).Hand.Remove(k); k.Loc = Loc.Deck; v.D.P(1).Deck.Add(k); }
            Put(v, 1, "Nimble Musasabi"); Put(v, 0, Dragon); FlipIt(v, G); Hit(v, Dragon, "Nimble Musasabi", "Nimble Musasabi", "Nimble Musasabi"); c(v.D.P(0).MonstersOnField.Count() == 2, $"locked Musasabi brings none ({v.D.P(0).MonstersOnField.Count()})");
        });
        T("P1R Vanity's Ruler: their Common Soul", c =>
        {
            const string A = "Neo-Spacian Aqua Dolphin";
            var s = B(new[] { "Vanity's Ruler" }, new[] { "Common Soul", A }); Put(s, 0, "Vanity's Ruler"); s.EndTurn(); Hand(s, 1, A); SetTrap(s, 1, "Common Soul"); s.D.RefreshPrompt(); if (Acts(s, "Common Soul")) Use(s, "Common Soul", "Vanity's Ruler", A); c(s.Mon(0, A) == null, "locked: no Summon to your field either");
        });
        T("P1R Tokens under Guardian Dreadscythe", c =>
        {
            foreach (var card in new[] { "Scapegoat", "Fires of Doomsday", "Stray Lambs", "Fiend's Sanctuary" }) foreach (var up in new[] { true, false })
            { var s = B(new[] { "Guardian Dreadscythe", card, Elf }, none1); Put(s, 0, up ? "Guardian Dreadscythe" : Elf); SetTrap(s, 0, card); Go(s); s.D.RefreshPrompt(); c(Acts(s, card) == !up, $"{card}, Dreadscythe {up}: offered {Acts(s, card)}"); }
        });
        T("P1R left the field while negated", c =>
        {
            foreach (var card in new[] { "Aegis of Gaia", "Destructive Draw" })
            {
                var t = B(new[] { card, Elf }, new[] { "Royal Decree", Mst }); SetTrap(t, 0, card); SetTrap(t, 1, "Royal Decree"); Use(t, card); t.EndTurn(); int lp = t.D.P(0).Lp; Use(t, "Royal Decree"); Use(t, Mst, card); c(t.D.P(0).Grave.Any(k => k.Name == card) && t.D.P(0).Lp == lp, $"{card} under Royal Decree: {lp}->{t.D.P(0).Lp}");
                var u = B(new[] { card, Elf }, new[] { Mst }); SetTrap(u, 0, card); Use(u, card); u.EndTurn(); lp = u.D.P(0).Lp; Use(u, Mst, card); c(u.D.P(0).Lp == lp - 3000, $"{card} not negated: {lp}->{u.D.P(0).Lp}");
            }
            var v = B(new[] { "White Veil", Elf }, new[] { "Magic Jammer", Elf }); Put(v, 0, Elf); SetTrap(v, 1, "Magic Jammer"); v.D.RefreshPrompt(); v.Do(Act.Activate, "White Veil"); while (v.Has(Ask.Pick)) v.Pick(Elf); v.Respond("Magic Jammer"); Go(v); c(v.D.P(0).Lp == 8000, $"White Veil negated: LP {v.D.P(0).Lp}");
            var y = B(new[] { "Spiritual Energy Settle Machine", "Yata-Garasu" }, new[] { "Magic Jammer", Elf }); var yata = Put(y, 0, "Yata-Garasu"); SetTrap(y, 1, "Magic Jammer"); y.D.RefreshPrompt(); y.Do(Act.Activate, "Spiritual Energy Settle Machine"); y.Respond("Magic Jammer"); Go(y); c(yata.Loc == Loc.Monster, "Settle Machine negated: the Spirit stays");
            var j = B(new[] { Cotb, "Jinzo" }, new[] { Mst }); var jin = Gy(j, 0, "Jinzo"); SetTrap(j, 0, Cotb); Use(j, Cotb, "Jinzo"); j.EndTurn(); Use(j, Mst, Cotb); c(jin.Loc == Loc.Monster && j.D.P(0).Grave.Any(k => k.Name == Cotb), "Call of the Haunted on Jinzo destroyed: Jinzo stays");
        });
        T("P1R Premature Burial back the same turn", c =>
        {
            var s = B(new[] { PB, Elf }, none1); var n = Gy(s, 0, Elf); var pb = s.D.P(0).Hand.Concat(s.D.P(0).Deck).First(k => k.Name == PB); s.D.Place(pb, 0, Loc.Spell); s.D.Destroy(pb).GetAwaiter(); s.D.ToHand(pb).GetAwaiter(); Use(s, PB, Elf); c(n.Loc == Loc.Monster, "revived"); s.D.ToHand(pb).GetAwaiter(); c(n.Loc == Loc.Monster, "only returned to the hand now: the monster stays");
        });
        T("P1R Jowls with full zones", c =>
        {
            const string J = "Jowls of Dark Demise";
            var s = B(new[] { J, "Desert Sunlight", Elf, Elf, Elf, Elf, Elf }, new[] { Neo, Dragon }); SetTrap(s, 0, "Desert Sunlight"); s.EndTurn(); Put(s, 0, J, set: true); for (int i = 0; i < 4; i++) Put(s, 0, Elf); var n = Put(s, 1, Neo); s.D.RefreshPrompt();
            s.Do(Act.ToBattle); for (int g = 0; g < 9 && !Offers(s, "Desert Sunlight"); g++) s.Pass(); s.Respond("Desert Sunlight"); Go(s, Neo); c(n.Controller == 1 && !s.D.CanAttackDirectly(n), "not taken: it cannot attack you directly");
        });
        T("P1R flipped by the attack, destroyed and revived before the Flip effect", c =>
        {
            const string M = "Batteryman Micro-Cell";
            foreach (var card in new[] { W, M })
            {
                var s = B(new[] { card, Cotb, Elf, Elf, Elf, Elf, "Batteryman AA" }, new[] { Wind, "Blue-Eyes White Dragon", Neo }); SetTrap(s, 0, Cotb); s.EndTurn(); var w = Put(s, 0, card, set: true); var t = Put(s, 1, Wind); Put(s, 1, "Blue-Eyes White Dragon"); s.D.RefreshPrompt();
                s.Do(Act.ToBattle); Go(s); s.Do(Act.Attack, "Blue-Eyes White Dragon", card);
                for (int g = 0; g < 30 && s.Has(Ask.Respond) && !(Offers(s, Cotb) && w.Loc == Loc.Grave); g++) s.Pass();
                c(Offers(s, Cotb), "window reached"); s.Respond(Cotb); Go(s, card, Wind); c(w.Loc == Loc.Monster, "revived"); c(card != W || t.Controller == 1, "the revived Wynn takes nothing"); c(w.Var("turnedup") == 0, "a new copy: never flipped");
            }
        });
        T("P1R nowhere to go back to", c =>
        {
            var s = B(new[] { W, Moon }, new[] { Wind, Neo, Neo, Neo, Dragon, Dragon }); var t = Put(s, 1, Wind); FlipIt(s, W, Wind); for (int i = 0; i < 3; i++) Put(s, 1, Neo); Put(s, 1, Dragon); Put(s, 1, Dragon); c(t.Controller == 0, "taken"); Use(s, Moon, W); c(t.Loc == Loc.Grave, $"their zones full: to the GY ({t.Loc}, {t.Controller})");
        });
        T("P1R Searchlightman: no way round it", c =>
        {
            Sc Lit(params string[] more) { var b = B(new[] { L, Neo }, new[] { Dragon }.Concat(more).ToArray()); b.EndTurn(); Put(b, 0, L, set: true); Put(b, 0, Neo); Put(b, 1, Dragon); return b; }
            var s = Lit(Moon, "Swords of Concealing Light", "Stealth Bird", "Sauropod Brachion"); Hand(s, 1, Moon, "Swords of Concealing Light"); Put(s, 1, "Stealth Bird"); Put(s, 1, "Sauropod Brachion", set: true); s.D.RefreshPrompt(); foreach (var k in new[] { Moon, "Swords of Concealing Light", "Stealth Bird" }) c(Acts(s, k), $"{k}: offered before");
            Hit(s, Dragon, L); s.Do(Act.ToMain2); Go(s); s.D.RefreshPrompt(); c(!Acts(s, Moon), "no Book of Moon"); c(!Acts(s, "Stealth Bird"), "no Stealth Bird"); s.Do(Act.FlipSummon, "Sauropod Brachion"); Go(s); c(s.Mon(0, Neo) is { FaceUp: true }, "Sauropod turns nothing face-down");
            Use(s, "Swords of Concealing Light"); c(s.Mon(0, Neo) is { FaceUp: true }, "Swords of Concealing Light turns nothing face-down");
            var h = B(new[] { L, Dragon }, new[] { "Magical Hats", Neo, Elf, Raise, Moon, Mst }); h.EndTurn().EndTurn(); SetTrap(h, 1, "Magical Hats"); Put(h, 1, Neo); Put(h, 0, Dragon); FlipIt(h, L); h.D.RefreshPrompt(); h.Do(Act.ToBattle); bool hats = false;
            for (int r = 0; r < 2; r++) { for (int g = 0; g < 9 && h.Has(Ask.Respond); g++) { hats |= Offers(h, "Magical Hats"); h.Pass(); } if (r == 0 && h.Has(Ask.Battle)) h.Do(Act.Attack, Dragon, Neo); } c(!hats, "no Magical Hats");
            // the player who flipped it may still Set
            var y = B(new[] { L, Moon }, new[] { Neo }); var n = Put(y, 1, Neo); FlipIt(y, L); Use(y, Moon, Neo); c(!n.FaceUp, "your own Book of Moon works");
        });
        T("P1R Night Assailant and Necrovalley", c =>
        {
            const string N = "Night Assailant", M = "Man-Eater Bug";
            foreach (var valley in new[] { true, false })
            { var v = B(new[] { N, M, "Snipe Hunter" }, new[] { Neo, "Necrovalley" }); var m = Gy(v, 0, M); Hand(v, 0, N); Put(v, 0, "Snipe Hunter"); Put(v, 1, Neo); if (valley) SetTrap(v, 1, "Necrovalley", up: true); Use(v, "Snipe Hunter", N, M, Neo); c(m.Loc == (valley ? Loc.Grave : Loc.Hand), $"discarded as a cost, Necrovalley {valley}: {m.Loc}"); }
        });
        T("P1R Lucky Chance: a copy on each side, chained, negated", c =>
        {
            const string C = "Lucky Chance", A = "Abare Ushioni";
            foreach (var user in new[] { 0, 1 }) foreach (var sd in seeds.Take(8))
            {
                var s = B(new[] { C, A }, new[] { C, A }, sd); if (user == 1) s.EndTurn(); SetTrap(s, 0, C, true); SetTrap(s, 1, C, true); Put(s, user, A); int h0 = s.D.P(0).Hand.Count, h1 = s.D.P(1).Hand.Count;
                Use(s, A, "Heads", "Heads", "Heads"); int w = s.D.CoinLog[0].heads ? 1 : 0; c(s.D.P(0).Hand.Count == h0 + w && s.D.P(1).Hand.Count == h1 + w, $"player {user} tosses, heads {w}: draws {s.D.P(0).Hand.Count - h0}/{s.D.P(1).Hand.Count - h1}");
            }
            foreach (var sd in seeds.Take(8))
            {
                var t = B(new[] { C, A, A }, none1, sd); SetTrap(t, 0, C); Put(t, 0, A); Put(t, 0, A); t.EndTurn().EndTurn(); int h = t.D.P(0).Hand.Count; t.D.RefreshPrompt(); t.Do(Act.Activate, A); c(Offers(t, C), "can be chained"); t.Respond(C); Go(t, "Heads"); c(t.D.P(0).Hand.Count == h, "chained to it: not for that effect");
                Use(t, A, "Heads", "Heads"); c(t.D.P(0).Hand.Count == h + (t.D.CoinLog[1].heads ? 1 : 0), "but for the next chain");
            }
            var r = B(new[] { C, A, "Royal Decree" }, none1); SetTrap(r, 0, C, true); SetTrap(r, 0, "Royal Decree", true); Put(r, 0, A); foreach (var _ in new[] { 0 }) { int h = r.D.P(0).Hand.Count; Use(r, A, "Heads", "Heads"); c(r.D.P(0).Hand.Count == h, "negated: nothing"); }
        });
        T("P1R Dice Re-Roll with Dice Dungeon: both dice again", c =>
        {
            { var s = B(new[] { "Dice Dungeon", "Dice Re-Roll", Elf }, new[] { Elf }); s.EndTurn().EndTurn(); SetTrap(s, 0, "Dice Dungeon", true); SetTrap(s, 0, "Dice Re-Roll"); Put(s, 1, Elf); Put(s, 0, Elf); int again = 0, all = 0; s.D.OnEvent += e => { if (e.Kind == EvKind.Die) { all++; if (e.Arg == 1) again++; } }; Use(s, "Dice Re-Roll"); s.D.RefreshPrompt(); s.Do(Act.ToBattle); Go(s, "Yes"); c(all == 4 && again == 2, $"{all} rolls, {again} again"); }
        });
        T("P1R Levels: Level Conversion Lab, Cost Down, Level Tuning", c =>
        {
            bool ran = false;
            foreach (var sd in seeds)
            {
                var s = B(new[] { "Level Conversion Lab", Skull, Reborn, Elf }, none1, sd); Hand(s, 0, Skull, Reborn); var sk = s.D.P(0).Hand.First(k => k.Name == Skull); var d = new List<int>(); Dice(s, d); SetTrap(s, 0, "Level Conversion Lab"); Use(s, "Level Conversion Lab", Skull); if (d[0] is 1 or 6) continue; ran = true;
                c(s.D.Level(sk) == d[0], "in the hand"); s.D.Discard(0, new[] { sk }).GetAwaiter(); Go(s); Use(s, Reborn, Skull); c(sk.Loc == Loc.Monster && s.D.Level(sk) == 6, $"rolled {d[0]}, discarded, revived: Level {s.D.Level(sk)}");
            }
            c(ran, "case reached");
            var t = B(new[] { "Cost Down", "Cost Down", "Level Tuning", Skull, Elf, Elf, Elf }, none1); Hand(t, 0, "Cost Down", "Level Tuning", Skull, Elf); var m = t.D.P(0).Hand.First(k => k.Name == Skull); Use(t, "Cost Down", Elf); c(t.D.Level(m) == 4, "Cost Down"); t.D.RefreshPrompt(); t.Do(Act.Summon, Skull); Go(t); Use(t, "Level Tuning"); c(t.D.Level(m) == 3, $"then Level Tuning: {t.D.Level(m)}");
            var u = B(new[] { "Cost Down", "Cost Down", Skull, Elf, Elf, Elf, Elf }, none1); Hand(u, 0, "Cost Down", "Cost Down", Skull, Elf, Elf); m = u.D.P(0).Hand.First(k => k.Name == Skull); Use(u, "Cost Down", Elf); Use(u, "Cost Down", Elf); c(u.D.Level(m) == 2, $"two Cost Downs: {u.D.Level(m)}");
        });
        T("P1R Dice Try! and Knight of Twin Swords", c =>
        {
            const string K = "Knight of Twin Swords";
            foreach (var hand in new[] { true, false })
            { var s = B(new[] { K, "Roulette Barrel" }, new[] { "Dice Try!" }); Hand(s, 0, K); if (hand) Put(s, 0, "Roulette Barrel"); else Put(s, 0, K); SetTrap(s, 1, "Dice Try!"); s.D.RefreshPrompt(); s.Do(Act.Activate, K); c(Offers(s, "Dice Try!") == !hand, $"{(hand ? "its Summon from the hand" : "its 3 dice")}: offered {Offers(s, "Dice Try!")}"); }
        });
        T("P1R both destroyed in battle", c =>
        {
            foreach (var card in new[] { "Kryuel", "Newdoria" }) foreach (var attacks in new[] { false, true })
            {
                int seen = 0;
                foreach (var sd in seeds)
                {
                    var s = B(new[] { card }, new[] { Neo, Elf }, sd); s.EndTurn(); if (attacks) s.EndTurn(); var k = Put(s, 0, card); var n = Put(s, 1, Neo); var e = Put(s, 1, Elf); n.TempAtk = s.D.Atk(k) - 1700; Hit(s, attacks ? card : Neo, attacks ? Neo : card, "Heads", Neo);
                    c(k.Loc == Loc.Grave && n.Loc == Loc.Grave, "both gone"); bool hit = card == "Newdoria" || s.D.CoinLog[0].heads; if (hit) seen++; c(e.Loc == (hit ? Loc.Grave : Loc.Monster), $"{card} attacks {attacks}: the other monster is {e.Loc}");
                }
                c(seen > 0, "effect seen");
            }
        });
        T("P1R D.D. Assailant and its killer both destroyed", c =>
        {
            const string D = "D.D. Assailant";
            var s = B(new[] { D }, new[] { Neo }); var d = Put(s, 0, D); var n = Put(s, 1, Neo); n.TempAtk = s.D.Atk(d) - 1700; s.EndTurn(); n.TempAtk = s.D.Atk(d) - 1700; Hit(s, Neo, D); c(n.Loc == Loc.Banished && d.Loc == Loc.Banished, $"both banished ({n.Loc}, {d.Loc})");
        });
        // ---- second review: every board from both seats
        foreach (var me in new[] { 0, 1 })
        {
            int op = 1 - me; Sc N(string[] mine, string[] theirs) { var s = me == 0 ? B(mine, theirs) : B(theirs, mine); if (me == 1) s.EndTurn(); return Go(s); }
            T($"P1R2 seat {me} Summon to the other side: rules about the field", c =>
            {
                const string R = "Rivalry of Warlords", F = "Foolish Revival", O = "Ojama Trio";
                foreach (var owner in new[] { me, op })
                {
                    var s = N(new[] { O, Dragon, R }, new[] { Earth, R }); SetTrap(s, me, O); Put(s, me, Dragon); SetTrap(s, owner, R, true); s.D.RefreshPrompt(); c(Acts(s, O), "Rivalry, their field empty: Ojama Trio offered"); Use(s, O); c(s.D.P(op).MonstersOnField.Count() == 3, "3 Tokens");
                    var t = N(new[] { O, R }, new[] { Earth, R }); SetTrap(t, me, O); Put(t, op, Earth); SetTrap(t, owner, R, true); t.D.RefreshPrompt(); c(!Acts(t, O), "Rivalry, they have a Warrior: no Ojama Trio");
                    var u = N(new[] { F, Dragon, R }, new[] { Earth, R }); SetTrap(u, me, F); Put(u, me, Dragon); var w = Gy(u, op, Earth); SetTrap(u, owner, R, true); u.D.RefreshPrompt(); c(Acts(u, F), "Foolish Revival on a Warrior"); Use(u, F); c(w.Loc == Loc.Monster && w.Controller == op, "...works");
                    var v = N(new[] { F, R }, new[] { Earth, Dragon, R }); SetTrap(v, me, F); Put(v, op, Dragon); Gy(v, op, Earth); SetTrap(v, owner, R, true); v.D.RefreshPrompt(); c(!Acts(v, F), "Foolish Revival on a Warrior beside their Dragon: no");
                }
                var k = N(new[] { O, Dragon }, new[] { Earth, "Kaiser Colosseum" }); SetTrap(k, me, O); Put(k, me, Dragon); Put(k, op, Earth); SetTrap(k, op, "Kaiser Colosseum", true); k.D.RefreshPrompt(); c(Acts(k, O), "their own Kaiser Colosseum doesn't limit them");
                var l = N(new[] { F, F, F, Neo, "Summon Limit" }, new[] { Earth, Dragon, Mech }); SetTrap(l, me, "Summon Limit", true); foreach (var g in new[] { Earth, Dragon, Mech }) Gy(l, op, g); for (int i = 0; i < 3; i++) { var f = l.D.P(me).Deck.Concat(l.D.P(me).Hand).First(z => z.Name == F); l.D.Place(f, me, Loc.Spell); f.FaceUp = false; }
                int n = 0; for (l.D.RefreshPrompt(); n < 3 && Acts(l, F); l.D.RefreshPrompt()) { Use(l, F); n++; } c(n == 2, $"Summon Limit: {n} Foolish Revivals");
            });
            T($"P1R2 seat {me} Goddess Verdande's Guidance: they Set it", c =>
            {
                const string V = "Goddess Verdande's Guidance", Van = "Vanity's Ruler";
                foreach (var how in new[] { "", "mine", "theirs", "noset", "noset trap" })
                {
                    var s = N(new[] { V, Van }, new[] { Van, Neo, "Trap Hole" }); SetTrap(s, me, V, true); if (how == "mine") Put(s, me, Van); if (how == "theirs") Put(s, op, Van); if (how.StartsWith("noset")) s.D.TurnFlags.Add($"noset{op}");
                    var pl = s.D.P(op); var top = pl.Deck.Concat(pl.Hand).First(z => z.Name == (how == "noset trap" ? "Trap Hole" : Neo)); pl.Deck.Remove(top); pl.Hand.Remove(top); top.Loc = Loc.Deck; pl.Deck.Insert(0, top);
                    Use(s, V, how == "noset trap" ? "Trap" : "Monster"); bool set = how is "" or "theirs"; c(set ? top.OnField && !top.FaceUp : !top.OnField || top.FaceUp, $"'{how}': {top.Loc} up {top.FaceUp}"); c(how != "mine" || top.Loc == Loc.Deck, "your Vanity's Ruler locks them");
                }
            });
            T($"P1R2 seat {me} negated when they leave together", c =>
            {
                foreach (var way in new[] { "Heavy Storm", GT }) foreach (var (who, first) in new[] { (me, true), (me, false), (op, false) })
                {
                    var s = N(new[] { Cotb, Neo, way, "Royal Decree" }, new[] { "Royal Decree" }); var n = Gy(s, me, Neo); var d = first ? SetTrap(s, me, "Royal Decree") : null; SetTrap(s, me, Cotb); Hand(s, me, way); Use(s, Cotb, Neo); d ??= SetTrap(s, who, "Royal Decree"); d.FaceUp = true;
                    Use(s, way); c(n.Loc == Loc.Monster && !d.OnField, $"{way}, Decree {(who == me ? first ? "left" : "right" : "theirs")}: {n.Loc}");
                }
            });
            T($"P1R2 seat {me} Lava Golem and the like: no Normal Summon or Set", c =>
            {
                foreach (var card in new[] { "Lava Golem", "Volcanic Queen", "Grinder Golem", "Alien Skull" })
                { var s = N(new[] { card, Neo }, new[] { "Kuriboh", "Kuriboh" }); Put(s, op, "Kuriboh"); Put(s, op, "Kuriboh"); Hand(s, me, card, Neo); s.D.RefreshPrompt(); s.Do(Act.Special, card); Go(s); s.D.RefreshPrompt(); c(!s.D.Pending!.Options.Any(o => o.Act is Act.Summon or Act.Set), card); c(!s.D.P(op).NormalSummoned, $"{card}: theirs isn't used up"); }
                var l = N(new[] { "Stray Lambs", Neo, Dragon }, none1); Put(l, me, Dragon, set: true); Hand(l, me, "Stray Lambs", Neo); Use(l, "Stray Lambs"); l.D.RefreshPrompt(); c(!l.D.Pending!.Options.Any(o => o.Act is Act.Summon or Act.FlipSummon), "Stray Lambs: no Normal or Flip Summon"); c(l.D.Pending!.Options.Any(o => o.Act == Act.Set), "a Set is allowed");
            });
            T($"P1R2 seat {me} Castle of Dark Illusions, Royal Keeper: destroyed by the attack that flipped them", c =>
            {
                foreach (var card in new[] { "Castle of Dark Illusions", "Royal Keeper" })
                { var s = N(new[] { Skull }, new[] { card }); s.EndTurn().EndTurn(); Put(s, me, Skull).TempAtk = 3000; var k = Put(s, op, card, set: true); Hit(s, Skull, card); c(k.Loc == Loc.Grave && k.Var("castle") == 0 && k.TempAtk == 0, $"{card}: nothing sticks to it in the GY"); }
            });
            T($"P1R2 seat {me} Malfunction Sets the Trap back", c =>
            {
                foreach (var card in new[] { "Aegis of Gaia", Cotb })
                {
                    var s = N(new[] { card, Neo, Mst }, new[] { "Malfunction" }); var a = SetTrap(s, me, card); SetTrap(s, op, "Malfunction"); var n = Gy(s, me, Neo); s.D.RefreshPrompt(); s.Do(Act.Activate, card); s.Respond("Malfunction"); Go(s); c(a.Loc == Loc.Spell && !a.FaceUp, $"{card}: Set again ({a.Loc})"); if (a.Loc != Loc.Spell) continue;
                    s.EndTurn().EndTurn(); Use(s, card, Neo); int lp = s.D.P(me).Lp; Hand(s, me, Mst); Use(s, Mst, card); c(card == Cotb ? n.Loc == Loc.Grave : s.D.P(me).Lp == lp - 3000, $"{card} used later, then destroyed: works as normal");
                }
            });
            T($"P1R2 seat {me} a Trap in answer to a cost is no cost", c =>
            {
                const string Br = "Broww, Huntsman of Dark World", TD = "Tribute to The Doomed";
                var s = N(new[] { TD, Neo, Br }, new[] { "Mind Crush", Neo }); Hand(s, me, TD, Neo, Br); Put(s, op, Neo); SetTrap(s, op, "Mind Crush"); s.D.RefreshPrompt(); int draws = 0; bool used = false; s.D.OnEvent += e => { if (e.Kind == EvKind.Drew && e.Player == me) draws++; }; s.Do(Act.Activate, TD);
                for (int g = 0; g < 60 && s.D.Pending is { } p && p.Kind is not (Ask.Main or Ask.Battle); g++)
                {
                    if (p.Kind == Ask.Respond && !used && s.D.Chain.Count == 0 && Offers(s, "Mind Crush")) { used = true; s.Respond("Mind Crush"); continue; }
                    int i = p.Kind == Ask.Respond ? p.Options.Count - 1 : Math.Max(0, p.Options.FindIndex(o => (o.Card?.Name ?? o.Text) == (p.Player == me ? Neo : Br))); s.D.Submit(new Command(p.Player, new[] { i }));
                }
                c(used && draws == 1, $"used {used}, Broww draws {draws}");
            });
        }
        T("P1R Prepare to Strike Back: both results", c =>
        {
            const string P = "Prepare to Strike Back"; bool win = false, lose = false;
            foreach (var o in new[] { 0, 1 }) foreach (var sd in seeds.Take(8))
            { var s = o == 0 ? B(new[] { P, Neo }, new[] { Skull }, sd) : B(new[] { Skull }, new[] { P, Neo }, sd); s.EndTurn(); if (o == 1) s.EndTurn(); SetTrap(s, o, P, true); var n = Put(s, o, Neo); n.Defense = true; Put(s, 1 - o, Skull); Hit(s, Skull, Neo, "Heads"); bool h = s.D.CoinLog[0].heads; win |= h; lose |= !h; c(s.D.P(o).Lp == (h ? 7200 : 6500) && n.Loc == Loc.Grave, $"owner {o}, heads {h}: LP {s.D.P(o).Lp}"); }
            c(win && lose, "both seen");
        });
    }

    static readonly string[] none1 = Array.Empty<string>();
    const string Yami = "Yami";
    static void Go1(Sc s) { var p = s.D.Pending!; s.D.Submit(new Command(p.Player, new[] { p.Kind == Ask.Respond ? p.Options.Count - 1 : 0 })); }
}
