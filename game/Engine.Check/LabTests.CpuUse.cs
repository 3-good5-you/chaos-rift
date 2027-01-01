using PoC.Engine;
using Sc = PoC.Check.Scenarios.Sc;

namespace PoC.Check;

/// 2026-12-23 (user: "fix cpu"): cards the CPU held although the board asked for them, one board per kind of card.
static partial class LabTests
{
    static void CpuUse(Action<string, Action<Action<bool, string>>> T)
    {
        const string Skull = "Summoned Skull", Kuri = "Kuriboh", Axe = "Axe Raider", Elf = "Mystical Elf", Raider = "Vorse Raider";
        var brains = new (Brain b, ulong s)[] { (Brain.Plus, 1), (Brain.Plus, 20) };
        // the CPU's own turn 4: its board, its hand, your board
        Sc Turn(string[] field, string[] hand, string[] theirs, params string[] extra)
        {
            var s = T3(theirs.Append(Kuri).ToArray(), field.Concat(hand).Concat(extra).ToArray()); s.EndTurn(); Go(s);
            foreach (var n in field) Put(s, 1, n); foreach (var n in theirs) Put(s, 0, n);
            Hand(s, 1, hand); s.D.RefreshPrompt(); return s;
        }
        // names the CPU activated / Summoned / Set until its turn ends; you answer nothing
        List<string> Plays(Sc s, Ai ai)
        {
            var log = new List<string>(); int turn = s.D.Turn;
            s.D.OnEvent += e => { if (e.Kind == EvKind.Activated && e.Player == 1) log.Add("use " + e.Card!.Name); };
            for (int g = 0; g < 300 && !s.D.Over && s.D.Turn == turn; g++)
            {
                var p = s.D.Pending!; if (p.Player != 1) { Go1(s); continue; }
                var cmd = ai.Decide(s.D); int k = cmd.Picks is { Length: > 0 } pk ? pk[0] : -1;   // once: a second Decide would find the play marked done
                if (p.Kind == Ask.Main && k >= 0 && p.Options[k] is { Act: Act.Summon or Act.Set, Card: { } c }) log.Add(p.Options[k].Act + " " + c.Name);
                s.D.Submit(cmd);
            }
            return log;
        }
        void Uses(Action<bool, string> c, string card, Func<Sc> board, bool want = true)
        {
            foreach (var (b, sd) in brains) { var l = Plays(board(), new Ai(1, sd, b)); c(l.Contains("use " + card) == want, $"{b}/{sd}: {(want ? "holds" : "wastes")} it [{string.Join(", ", l)}]"); }
        }

        T("CPU use: Blizzard Dragon freezes a monster it can't beat, for free", c => Uses(c, "Blizzard Dragon", () => Turn(new[] { "Blizzard Dragon" }, new string[0], new[] { Skull })));
        T("CPU use: Storm Shooter returns the card in its column, not when there is none", c =>
        {
            Sc Col(bool same) { var s = Turn(new[] { "Storm Shooter" }, new string[0], new[] { Skull }); var m = s.Mon(1, "Storm Shooter")!; var t = s.Mon(0, Skull)!; int want = same ? 4 - m.Zone : (4 - m.Zone + 1) % 5; var f = s.D.P(0).Monsters; f[t.Zone] = null; f[want] = t; t.Zone = want; s.D.RefreshPrompt(); return s; }
            foreach (var (b, sd) in brains) { var s = Col(true); Plays(s, new Ai(1, sd, b)); c(s.Mon(0, Skull) == null, $"{b}/{sd}: Summoned Skull stays"); }
        });
        T("CPU use: Snipe Hunter shoots a big monster with a spare card", c => Uses(c, "Snipe Hunter", () => Turn(new[] { "Snipe Hunter" }, new[] { Kuri, Kuri }, new[] { Skull })));
        T("CPU use: burn by Tribute when it wins the Duel", c =>
        {
            foreach (var n in new[] { "Shadowpriestess of Ohm", "Man-Thro' Tro'", "Toon Cannon Soldier" })
                foreach (var (b, sd) in brains)
                {
                    string food = n == "Shadowpriestess of Ohm" ? Skull : Axe;
                    var s = Turn(new[] { n, food }, new string[0], new[] { Skull }); s.D.P(0).Lp = 500; var fl = Plays(s, new Ai(1, sd, b)); c(s.D.Over && s.D.Winner == 1, $"{b}/{sd}: {n} does not finish [{string.Join(", ", fl)}] LP {s.D.P(0).Lp}");
                    var k = Turn(new[] { n, food }, new string[0], new[] { Skull }); var l = Plays(k, new Ai(1, sd, b)); c(!l.Contains("use " + n), $"{b}/{sd}: {n} feeds its board away at 8000 LP");
                }
            foreach (var (b, sd) in brains)
            {
                var s = Turn(new[] { Raider }, new[] { "Linear Accelerator Cannon" }, new[] { Skull }); s.D.P(0).Lp = 900; Plays(s, new Ai(1, sd, b)); c(s.D.Over && s.D.Winner == 1, $"{b}/{sd}: Linear Accelerator Cannon does not finish");
                var k = Turn(new[] { Raider }, new[] { "Linear Accelerator Cannon" }, new[] { Skull }); var l = Plays(k, new Ai(1, sd, b)); c(!l.Contains("use Linear Accelerator Cannon"), $"{b}/{sd}: Linear Accelerator Cannon at 8000 LP");
            }
        });
        T("CPU use: Dark Red Enchanter makes you discard once its fight is over", c =>
        {
            foreach (var (b, sd) in brains)
            {
                var s = Turn(new string[0], new[] { "Dark Red Enchanter" }, new[] { Skull }, Kuri); s.D.P(0).Hand.Clear(); Hand(s, 0, Kuri); s.D.RefreshPrompt();
                var l = Plays(s, new Ai(1, sd, b)); c(l.Contains("Summon Dark Red Enchanter") ? l.Contains("use Dark Red Enchanter") : true, $"{b}/{sd}: counters unused [{string.Join(", ", l)}]");
            }
        });
        T("CPU use: Nitro Unit on a monster it is about to destroy, not on one it cannot", c =>
        {
            Uses(c, "Nitro Unit", () => Turn(new[] { Raider }, new[] { "Nitro Unit" }, new[] { Axe }));
            Uses(c, "Nitro Unit", () => Turn(new[] { Kuri }, new[] { "Nitro Unit" }, new[] { Skull }), want: false);
            Uses(c, "Nitro Unit", () => Turn(new[] { Raider }, new[] { "Nitro Unit" }, new[] { "Marshmallon" }), want: false);
        });
        T("CPU use: burn counts what it really does (Castle Gate, Flame Spirit Ignis, Prime Material Dragon)", c =>
        {
            foreach (var (b, sd) in brains)
            {
                var g = Turn(new[] { "Castle Gate", Raider }, new string[0], new[] { Skull }); g.D.P(0).Lp = 1900; Plays(g, new Ai(1, sd, b)); c(g.D.Over && g.D.Winner == 1, $"{b}/{sd}: Castle Gate has 1900 to burn and passes");
                var i = Turn(new[] { "Flame Spirit Ignis", "UFO Turtle" }, new string[0], new[] { Skull }, Enumerable.Repeat("UFO Turtle", 10).ToArray()); for (int k = 0; k < 10; k++) Gy(i, 1, "UFO Turtle"); i.D.P(0).Lp = 900; i.D.RefreshPrompt();
                Plays(i, new Ai(1, sd, b)); c(i.D.Over && i.D.Winner == 1, $"{b}/{sd}: Ignis with 10 FIRE monsters in the GY passes at 900 LP");
                var h = Turn(new[] { Raider }, new[] { "Linear Accelerator Cannon" }, new[] { "Prime Material Dragon" }); h.D.P(0).Lp = 900; var l = Plays(h, new Ai(1, sd, b)); c(!l.Contains("use Linear Accelerator Cannon"), $"{b}/{sd}: burns into Prime Material Dragon");
            }
        });
        // 2026-12-23: 330 rival decks run Smashing Ground and 156 Lightning Vortex; the rules never played either
        T("CPU use: Smashing Ground and Lightning Vortex clear what it can't beat", c =>
        {
            Uses(c, "Smashing Ground", () => Turn(new[] { Axe }, new[] { "Smashing Ground" }, new[] { Skull }));
            Uses(c, "Smashing Ground", () => Turn(new[] { Raider }, new[] { "Smashing Ground" }, new[] { Skull }));
            Uses(c, "Lightning Vortex", () => Turn(new[] { Axe }, new[] { "Lightning Vortex", Kuri, Kuri }, new[] { Skull, Raider }));
            Uses(c, "Burst Stream of Destruction", () => Turn(new[] { "Blue-Eyes White Dragon" }, new[] { "Burst Stream of Destruction" }, new[] { Skull, Raider }));
            Uses(c, "Dark Magic Attack", () => { var s = T3(new[] { "Mirror Force", Kuri }, new[] { "Dark Magician", "Dark Magic Attack" }); s.EndTurn(); Go(s); Put(s, 1, "Dark Magician"); SetTrap(s, 0, "Mirror Force"); Hand(s, 1, "Dark Magic Attack"); s.D.RefreshPrompt(); return s; });
        });
        T("CPU use: Smashing Ground and Lightning Vortex kept when there is nothing to gain", c =>
        {
            Uses(c, "Smashing Ground", () => Turn(new[] { Skull }, new[] { "Smashing Ground" }, new[] { Axe }), want: false);               // Summoned Skull beats it in battle
            Uses(c, "Lightning Vortex", () => Turn(new[] { Skull }, new[] { "Lightning Vortex", Kuri, Kuri }, new[] { Axe }), want: false);
            Uses(c, "Smashing Ground", () => Turn(new[] { Axe }, new[] { "Smashing Ground" }, new[] { "Horus the Black Flame Dragon LV6" }), want: false);               // card effects can't destroy it
            Uses(c, "Lightning Vortex", () => Turn(new[] { Axe }, new[] { "Lightning Vortex", Kuri, Kuri }, new[] { "Horus the Black Flame Dragon LV6" }), want: false);
        });
        T("CPU use: The Secret of the Bandit before an open attack, not into a wall", c =>
        {
            Sc O(string[] theirs) { var s = Turn(new[] { Raider }, new[] { "The Secret of the Bandit" }, theirs); Hand(s, 0, Kuri); s.D.RefreshPrompt(); return s; }
            Uses(c, "The Secret of the Bandit", () => O(new string[0])); Uses(c, "The Secret of the Bandit", () => O(new[] { Skull }), want: false);
        });
        T("CPU use: sets the monster that survives or replaces itself when nothing beats yours", c =>
        {
            foreach (var n in new[] { "Spirit Reaper", "Apprentice Magician", "Howling Insect", "Peten the Dark Clown" })
                foreach (var (b, sd) in brains)
                {
                    var l = Plays(Turn(new string[0], new[] { n, "Neo the Magic Swordsman" }, new[] { Skull }, n), new Ai(1, sd, b)); c(l.Contains("Set " + n), $"{b}/{sd}: {n} vs Neo: [{string.Join(", ", l)}]");
                    var w = Plays(Turn(new string[0], new[] { n, Raider }, new[] { Axe }, n), new Ai(1, sd, b)); c(w.Contains("Summon " + Raider), $"{b}/{sd}: {n} over Vorse Raider that beats Axe Raider: [{string.Join(", ", w)}]");
                }
        });
        T("CPU use: Goblin Out of the Frying Pan answers Raigeki, not Pot of Greed", c =>
        {
            foreach (var (sp, want) in new[] { ("Raigeki", true), ("Giant Trunade", true), ("Upstart Goblin", false) }) foreach (var (b, sd) in brains)
            {
                var s = T3(new[] { sp }, new[] { Skull, "Goblin Out of the Frying Pan" }); Put(s, 1, Skull); SetTrap(s, 1, "Goblin Out of the Frying Pan"); Hand(s, 0, sp); s.D.RefreshPrompt(); s.Do(Act.Activate, sp);
                bool used = false; for (int g = 0; g < 20 && s.Has(Ask.Respond); g++) { var p = s.D.Pending!; if (p.Player == 1) { var o = new Ai(1, sd, b).Decide(s.D); used |= p.Options[o.Picks[0]].Act == Act.Activate; s.D.Submit(o); } else s.Pass(); }
                c(used == want, $"{b}/{sd}: {sp} used={used}");
            }
        });
    }
}
