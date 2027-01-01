using PoC.Engine;
using static PoC.Check.Scenarios;

namespace PoC.Check;

/// Attacks and chains whose card is gone before the next effect gets to it (user 2026-12-31: Ordeal of a Traveler sent the attacker
/// back to the hand, then Dark Sanctuary still tossed its coin for it), and Morphing Jar #2's reveal.
static partial class LabTests
{
    static void AttackChains(Action<string, Action<Action<bool, string>>> T)
    {
        const string Ordeal = "Ordeal of a Traveler", Sanct = "Dark Sanctuary", Skull = "Summoned Skull", Cyl = "Magic Cylinder", Negate = "Negate Attack", Moon = "Book of Moon", Kuri = "Kuriboh";
        /// Player 0 attacks directly into player 1's face-up `up` cards; player 1 holds only `hand`.
        (Sc S, List<string> Log) Hit(string[] up, string hand, ulong seed)
        {
            var s = T3(new[] { Skull }, up.Append(hand).ToArray(), seed); var log = new List<string>();
            foreach (var u in up) SetTrap(s, 1, u, up: true);
            Hand(s, 1, hand); Put(s, 0, Skull);
            s.D.OnEvent += e => log.Add(e.Kind.ToString());
            Direct(s, Skull);   // answers every question with its first option: "Monster"
            return (s, log);
        }
        T("AT Ordeal sends the attacker back: Dark Sanctuary stays quiet", c =>
        {
            for (ulong seed = 1; seed <= 6; seed++)
            {
                var (s, log) = Hit(new[] { Ordeal, Sanct }, Moon, seed);   // a Spell called as a Monster: wrong
                c(s.D.P(0).Hand.Any(k => k.Name == Skull), $"BOARD {seed}: the attacker is back in the hand");
                c(!log.Contains("Coin") && Lp(s, 0) == 8000 && Lp(s, 1) == 8000, $"{seed}: no coin, no damage ({string.Join(",", log)}; LP {Lp(s, 0)}/{Lp(s, 1)})");
            }
        });
        T("AT Ordeal called right: Dark Sanctuary still has its toss", c =>
        {
            int negated = 0, hit = 0;
            for (ulong seed = 1; seed <= 12; seed++)
            {
                var (s, log) = Hit(new[] { Ordeal, Sanct }, Kuri, seed);
                c(log.Contains("Coin"), $"{seed}: a coin");
                if (Lp(s, 0) == 6750 && Lp(s, 1) == 8000) negated++; else if (Lp(s, 0) == 8000 && Lp(s, 1) == 5500) hit++; else c(false, $"{seed}: LP {Lp(s, 0)}/{Lp(s, 1)}");
            }
            c(negated > 0 && hit > 0, $"both sides of the coin seen ({negated}/{hit})");
        });
        T("AT Negate Attack chained to Magic Cylinder: nothing left to negate, no damage", c =>
        {
            foreach (bool both in new[] { false, true })
            {
                var s = T3(new[] { Skull }, new[] { Cyl, Negate }); SetTrap(s, 1, Cyl); if (both) SetTrap(s, 1, Negate); Put(s, 0, Skull); ToBattle(s); s.D.RefreshPrompt();
                var p = s.D.Pending!; s.D.Submit(new Command(p.Player, new[] { p.Options.FindIndex(o => o.Act == Act.Attack) }));
                foreach (var n in both ? new[] { Cyl, Negate } : new[] { Cyl })
                {
                    for (int g = 0; g < 20 && s.D.Pending is { Kind: not (Ask.Main or Ask.Battle) } && !CanRespond(s, n); g++) Go1(s);
                    c(CanRespond(s, n), $"BOARD {n} offered"); s.Respond(n);
                }
                Go(s);
                c(Lp(s, 1) == 8000 && Lp(s, 0) == (both ? 8000 : 5500), $"{(both ? "chained" : "alone")}: LP {Lp(s, 0)}/{Lp(s, 1)}");
            }
        });
        T("AT Magic Cylinder and Draining Shield: the attacker was turned face-down in the chain", c =>
        {
            foreach (var trap in new[] { Cyl, "Draining Shield" }) foreach (bool moon in new[] { false, true })
            {
                var s = T3(new[] { Skull, Moon }, new[] { trap }); SetTrap(s, 1, trap); var b = SetTrap(s, 0, Moon); Put(s, 0, Skull); ToBattle(s); s.D.RefreshPrompt();
                var p = s.D.Pending!; s.D.Submit(new Command(p.Player, new[] { p.Options.FindIndex(o => o.Act == Act.Attack) }));
                foreach (var n in moon ? new[] { trap, Moon } : new[] { trap })
                {
                    for (int g = 0; g < 20 && s.D.Pending is { Kind: not (Ask.Main or Ask.Battle) } && !CanRespond(s, n); g++) Go1(s);
                    c(CanRespond(s, n), $"BOARD {n} offered"); s.Respond(n);
                }
                Go(s, Skull); int off = 8000 - Lp(s, 0), gain = Lp(s, 1) - 8000;
                c(off == (trap == Cyl && !moon ? 2500 : 0) && gain == (trap != Cyl && !moon ? 2500 : 0), $"{trap}, Book of Moon {moon}: LP {Lp(s, 0)}/{Lp(s, 1)}");
            }
        });
        T("AT a target that left and came back in the same chain is not hit", c =>
        {
            const string Doom = "Offerings to the Doomed", Ctrl = "Enemy Controller", Call = "Call Of The Haunted";
            var s = T3(new[] { Doom, Skull }, new[] { Kuri, Ctrl, Call }); Put(s, 0, Skull); var k = Put(s, 1, Kuri); SetTrap(s, 1, Ctrl); SetTrap(s, 1, Call); Hand(s, 0, Doom); s.D.RefreshPrompt(); s.Do(Act.Activate, Doom);
            var log = new List<string>();
            void To(string n)
            {
                for (int g = 0; g < 30 && s.D.Pending is { Kind: not Ask.Main } p && !CanRespond(s, n); g++)
                {
                    log.Add($"{p.Kind}:{p.Text}[{string.Join("/", p.Options.Select(o => o.ToString()))}]");
                    int i = p.Kind == Ask.Respond ? p.Options.Count - 1 : p.Kind == Ask.Choose ? p.Options.Count - 1 : Math.Max(0, p.Options.FindIndex(o => o.Card == k));
                    s.D.Submit(new Command(p.Player, new[] { i }));
                }
                c(CanRespond(s, n), $"BOARD {n} offered ({string.Join(" | ", log)})"); s.Respond(n);
            }
            To(Ctrl); To(Call); Go(s, Kuri);
            c(k.Loc == Loc.Monster, $"Kuriboh, tributed and back, stays ({k.Loc}; {string.Join(" | ", log)})");
        });
        T("AT Morphing Jar #2 shows every card it digs up at once, and sends on what can't be Summoned", c =>
        {
            const string Jar = "Morphing Jar #2", Asura = "Asura Priest";
            var s = T3(Enumerable.Repeat(Asura, 38).Append(Jar).Append("Battle Ox").ToArray(), Array.Empty<string>()); Put(s, 0, "Battle Ox"); var seen = new List<int>();
            s.D.OnEvent += e => { if (e.Kind == EvKind.Revealed && e.Player == 0) seen.Add(e.Cards!.Count); };
            FlipIt(s, Jar);
            int gy = s.D.P(0).Grave.Count(k => k.Name == Asura);
            c(seen.SequenceEqual(new[] { 2 }) && gy == 2 - s.D.P(0).Monsters.Count(m => m != null), $"2 monsters went in, 2 shown together, the Spirits in the GY (shown {string.Join(",", seen)}, GY {gy})");
        });
    }
}
