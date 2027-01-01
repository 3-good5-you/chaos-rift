using PoC.Engine;
using Sc = PoC.Check.Scenarios.Sc;

namespace PoC.Check;

/// Cases of the independent review of patch 19 (Hand / discard, Attack / battle control, the new windows).
static partial class LabTests
{
    /// Plays on, passing, and notes every Respond prompt `player` gets as "event kind: cards offered".
    static List<string> Asked19(Sc s, int player)
    {
        var l = new List<string>();
        for (int g = 0; g < 200 && s.D.Pending is { Kind: not (Ask.Main or Ask.Battle) } p; g++)
        {
            if (p.Kind == Ask.Respond && p.Player == player) l.Add($"{s.D.Window?.Kind}: {string.Join(",", p.Options.Where(o => o.Card != null).Select(o => o.Card!.Name))}");
            Go1(s);
        }
        return l;
    }

    static void Atk19(Sc s, string a, string? t)
    {
        ToBattle(s); s.D.RefreshPrompt(); var p = s.D.Pending!;
        s.D.Submit(new Command(p.Player, new[] { p.Options.FindIndex(o => o.Act == Act.Attack && o.Card?.Name == a && o.Target?.Name == t) }));
    }

    static void Rev19(Action<string, Action<Action<bool, string>>> T)
    {
        const string Skull = "Summoned Skull", Kuri = "Kuriboh", Axe = "Axe Raider", BE = "Blue-Eyes White Dragon", Jar = "Jar of Greed", Pot = "Pot of Greed", Moon = "Book of Moon", Wild = "Elemental HERO Wildheart",
            Mst = "Mystical Space Typhoon", Rota = "Reinforcement of the Army", Ball = "Thunder Ball", Macro = "Macro Cosmos", Comp = "Compulsory Evacuation Device";
        string[] none = Array.Empty<string>();
        void Turn(Sc s, int n = 1) { while (n-- > 0) { s.EndTurn(); Go(s); } }
        bool InHand(Sc s, int p, string n) => s.D.P(p).Hand.Any(k => k.Name == n);
        int H(Sc s, int p) => s.D.P(p).Hand.Count;

        // ---- Tragedy: "a face-up Attack Position monster ... is changed to face-up Defense Position"
        T("R19 Tragedy: a Set monster turned up by an attack was not in Attack Position", c =>
        {
            var s = T3(new[] { "Tragedy", Axe }, new[] { Elf, Skull }); SetTrap(s, 0, "Tragedy"); Put(s, 0, Axe); Put(s, 1, Elf, set: true); Def(Put(s, 1, Skull)); int turned = 0; s.D.OnEvent += e => { if (e.Kind == EvKind.PositionChanged && e.Arg == 2) turned++; };
            Atk19(s, Axe, Elf); bool used = With(s, "Tragedy"); c(turned == 1, "BOARD: turned face-up by the attack"); c(!used, $"offered; their field: {s.D.P(1).MonstersOnField.Count()} of 2 left");
        });
        T("R19 Tragedy: Attack to Defense by the attacker's own effect", c =>
        {
            var s = T3(new[] { "Tragedy", Elf }, new[] { "Spear Dragon" }); SetTrap(s, 0, "Tragedy"); Def(Put(s, 0, Elf)); Turn(s); Put(s, 1, "Spear Dragon"); Atk19(s, "Spear Dragon", Elf); c(With(s, "Tragedy"), "offered"); c(s.Mon(1, "Spear Dragon") == null, "destroyed");
        });

        // ---- the new windows: a player with a free Trap is asked only because the other one HOLDS / has Set the card
        foreach (var (n, how) in new[] { (Ball, "in their hand"), ("Flashbang", "Set"), ("Inferno Tempest", "Set") })
            T($"R19 {n} {how} gives nothing away", c =>
            {
                List<string> Run(bool there)
                {
                    var s = T3(new[] { Jar, BE }, new[] { n, Jar }); Put(s, 0, BE); SetTrap(s, 0, Jar);
                    if (n == Ball) Hand(s, 1, there ? n : Jar); else SetTrap(s, 1, there ? n : Jar);
                    Atk19(s, BE, null); return Asked19(s, 0);
                }
                var (w, o) = (Run(true), Run(false)); c(w.SequenceEqual(o), $"with it you are asked at [{string.Join(" | ", w.Except(o))}], without it not");
            });
        T("R19 Drastic Drop Off Set gives nothing away", c =>
        {
            List<string> Run(bool there) { var s = T3(new[] { Jar, Rota, Axe }, new[] { "Drastic Drop Off", Jar }); SetTrap(s, 0, Jar); SetTrap(s, 1, there ? "Drastic Drop Off" : Jar); Hand(s, 0, Rota); s.D.RefreshPrompt(); s.Do(Act.Activate, Rota); return Asked19(s, 0); }
            var (w, o) = (Run(true), Run(false)); c(w.SequenceEqual(o), $"with it you are asked at [{string.Join(" | ", w)}], without it [{string.Join(" | ", o)}]");
        });
        T("R19 Tragedy Set gives nothing away", c =>
        {
            List<string> Run(bool there) { var s = T3(new[] { Jar, Skull }, new[] { "Tragedy", Jar }); SetTrap(s, 0, Jar); SetTrap(s, 1, there ? "Tragedy" : Jar); var k = Put(s, 0, Skull); s.D.RefreshPrompt(); s.Do(Act.ChangePos, Skull); return Asked19(s, 0); }
            var (w, o) = (Run(true), Run(false)); c(w.SequenceEqual(o), $"with it you are asked at [{string.Join(" | ", w)}], without it [{string.Join(" | ", o)}]");
        });

        // ---- Covering Fire
        T("R19 Covering Fire, then Book of Moon", c =>
        {
            const string n = "Covering Fire"; var s = T3(new[] { n, Axe, Skull, Moon }, new[] { Elf }); var a = Put(s, 0, Axe); Put(s, 0, Skull); SetTrap(s, 0, n); Turn(s); Put(s, 1, Elf).Defense = false; SetTrap(s, 0, Moon); Atk19(s, Elf, Axe);
            bool cov = false, moon = false; for (int g = 0; g < 60 && s.D.Pending is { Kind: not (Ask.Main or Ask.Battle) } p; g++) { if (p.Kind == Ask.Respond && !cov && Offers(s, n)) { cov = true; s.Respond(n); } else if (p.Kind == Ask.Respond && cov && !moon && s.D.Atk(a) > 1700 && Offers(s, Moon)) { moon = true; s.Respond(Moon); } else if (p.Kind == Ask.Pick && moon && p.Options.FindIndex(o => o.Card == a) is >= 0 and var i) s.D.Submit(new Command(p.Player, new[] { i })); else Go1(s); }
            c(cov && moon && !a.FaceUp, $"BOARD (used {cov}, {moon}, face-up {a.FaceUp})"); a.FaceUp = true; c(s.D.Atk(a) == 1700, $"turned up again this turn it has {s.D.Atk(a)}, not 1700");
        });
        // ---- unaffected by Traps
        T("R19 Wildheart is unaffected by Curse of Aging", c =>
        {
            var s = T3(new[] { "Curse of Aging", Kuri }, new[] { Wild, Axe }); var w = Put(s, 1, Wild); var a = Put(s, 1, Axe); Hand(s, 0, Kuri); SetTrap(s, 0, "Curse of Aging"); Use(s, "Curse of Aging"); c(s.D.Atk(a) == 1200, "BOARD"); c(s.D.Atk(w) == 1500, $"Wildheart {s.D.Atk(w)}");
        });
        T("R19 Wildheart is unaffected by your Covering Fire", c =>
        {
            const string n = "Covering Fire"; var s = T3(new[] { n, Wild, Skull }, new[] { BE }); Put(s, 0, Wild); Put(s, 0, Skull); SetTrap(s, 0, n); Turn(s); Put(s, 1, BE); Atk19(s, BE, Wild); bool used = With(s, n, Skull); c(!used || s.Mon(1, BE) != null, "it gained the ATK of Summoned Skull");
        });

        // ---- A Feint Plan
        T("R19 A Feint Plan: no Set monster, only one that can't be attacked", c =>
        {
            const string F = "The Legendary Fisherman"; Sc N(bool plan) { var s = T3(new[] { "A Feint Plan", Axe }, new[] { F, "Umi" }); Put(s, 0, Axe); Put(s, 1, F); SetTrap(s, 1, "Umi", up: true); SetTrap(s, 0, "A Feint Plan"); if (plan) Use(s, "A Feint Plan"); return s; }
            c(CanDirect(N(false), Axe), "BOARD: direct past Fisherman"); c(CanDirect(N(true), Axe), "A Feint Plan only speaks of face-down monsters");
        });

        // ---- Drastic Drop Off
        T("R19 Drastic Drop Off: two cards added together, they choose which", c =>
        {
            const string n = "Drastic Drop Off", Tw = "Thunder Dragon"; var s = T3(new[] { n }, new[] { Tw, Tw, Tw }); SetTrap(s, 0, n); Turn(s); Hand(s, 1, Tw); s.D.RefreshPrompt(); s.Do(Act.Activate, Tw); bool used = false; int offered = 0;
            for (int g = 0; g < 60 && s.D.Pending is { Kind: not Ask.Main } p; g++) { if (p.Kind == Ask.Respond && Offers(s, n)) { used = true; s.Respond(n); } else { if (used && p.Kind == Ask.Pick) offered = p.Options.Count; if (p.Kind == Ask.Pick && p.Max > 1) s.D.Submit(new Command(p.Player, Enumerable.Range(0, Math.Min(2, p.Options.Count)).ToArray())); else Go1(s); } }
            c(used, "used"); c(H(s, 1) == 1, $"one of the two goes ({H(s, 1)} left)");
        });
        T("R19 Drastic Drop Off: Cyber Jar's cards are added from the Deck", c =>
        {
            const string n = "Drastic Drop Off"; var s = T3(new[] { n }, new[] { "Cyber Jar", Pot, Pot, Pot, Pot, Pot }); SetTrap(s, 0, n); Turn(s); OnTop(s, 1, Pot, Pot, Pot); Put(s, 1, "Cyber Jar", set: true); s.D.RefreshPrompt(); s.Do(Act.FlipSummon, "Cyber Jar"); bool w = With(s, n); c(s.D.P(1).Grave.Any(k => k.Name == Pot), "the added card is discarded"); c(w, "not offered");
        });

        // ---- Degenerate Circuit
        T("R19 Degenerate Circuit: whose monster, costs, Set, Tokens, Fusions", c =>
        {
            const string n = "Degenerate Circuit"; var st = T3(new[] { n, Comp }, new[] { Skull }); SetTrap(st, 0, n, up: true); var k = Put(st, 0, st.D.P(0).Deck.First(z => z.Name == Elf).Name); k.FaceUp = false; k.Defense = true; SetTrap(st, 0, Comp); Use(st, Comp, Elf); c(k.Loc == Loc.Banished, $"a Set one of your own ({k.Loc})");
            var u = T3(new[] { n, Comp }, new[] { "Miracle Jurassic Egg" }); SetTrap(u, 0, n, up: true); var egg = Put(u, 1, "Miracle Jurassic Egg"); SetTrap(u, 0, Comp); Use(u, Comp, "Miracle Jurassic Egg"); c(egg.Loc == Loc.Hand, $"one that can't be banished goes back ({egg.Loc})");
            var x = T3(new[] { n, Comp, "Swords of Revealing Light" }, new[] { Skull, Mst }); SetTrap(x, 0, n, up: true); Put(x, 1, Skull); SetTrap(x, 0, Comp); foreach (var f in x.D.P(0).Spells.Where(z => z?.Name == n).ToList()) f!.FaceUp = false; Use(x, Comp, Skull); c(InHand(x, 1, Skull), "a Set Circuit does nothing");
        });

        // ---- the Battle Phases
        T("R19 An Unfortunate Report and Flashbang", c =>
        {
            const string n = "An Unfortunate Report"; var s = T3(new[] { n, "Flashbang" }, new[] { Skull }); SetTrap(s, 0, n); SetTrap(s, 0, "Flashbang"); Use(s, n); Turn(s); Put(s, 1, Skull); int starts = 0; s.D.OnEvent += e => { if (e.Kind == EvKind.BattleStart) starts++; }; Atk19(s, Skull, null); bool used = With(s, "Flashbang"); c(used && s.D.TurnPlayer == 0, "BOARD: the turn ended"); c(starts == 1, $"it is the End Phase: no second Battle Phase starts ({starts})");
        });
        T("R19 An Unfortunate Report after a skipped Battle Phase", c =>
        {
            const string n = "An Unfortunate Report"; var s = T3(new[] { n, "Thunder of Ruler" }, new[] { Axe }); SetTrap(s, 0, n); SetTrap(s, 0, "Thunder of Ruler"); Use(s, n); s.Do(Act.EndTurn); c(With(s, "Thunder of Ruler"), "BOARD"); Turn(s, 2); Put(s, 1, Axe); Direct(s, Axe); if (s.Has(Ask.Battle)) Main2(s); s.D.RefreshPrompt(); if (s.Has(Ask.Battle)) Direct(s, Axe); c(Lp(s, 0) == 4600, $"their next one is a turn later ({Lp(s, 0)})");
        });
        T("R19 Two Frozen Souls, one Battle Phase", c =>
        {
            const string n = "Frozen Soul"; var s = T3(new[] { n, n }, new[] { Axe }); SetTrap(s, 0, n); SetTrap(s, 0, n); s.D.P(0).Lp = 5000; Use(s, n); Use(s, n); Turn(s); Put(s, 1, Axe); s.D.RefreshPrompt(); c(!s.D.Pending!.Options.Any(o => o.Act == Act.ToBattle), "skipped"); Turn(s, 2); s.D.RefreshPrompt(); c(s.D.Pending!.Options.Any(o => o.Act == Act.ToBattle), "the next one is there");
        });

        // ---- Terra Firma Gravity: P19's own test lost its other monster (Kuriboh) to the first attack, so it never asked
        foreach (var when in new[] { "at the start", "after an attack" })
            T($"R19 Terra Firma Gravity {when}: a Level 4 can't attack your other monster", c =>
            {
                const string n = "Terra Firma Gravity", Terra = "Elemental HERO Terra Firma"; var s = new Sc(new[] { n, Elf, Kuri }, new[] { Axe, Skull }, classic: false, extra0: new[] { Terra }); Go(s); s.EndTurn(); Go(s); s.EndTurn(); Go(s); foreach (var p in s.D.Players) Hand(s, p.Index);
                SetTrap(s, 0, n); Def(Put(s, 0, Elf)); Put(s, 0, Kuri); var t = s.D.P(0).Extra.First(); s.D.P(0).Extra.Remove(t); s.D.Place(t, 0, Loc.Monster); t.FaceUp = true; Turn(s); Put(s, 1, Axe); Put(s, 1, Skull); s.D.RefreshPrompt();
                bool used; if (when == "at the start") { s.Do(Act.ToBattle); used = With(s, n); } else { Atk19(s, Skull, Kuri); used = With(s, n); }
                c(used && s.Mon(0, Elf) != null && s.Mon(0, Terra) != null, "BOARD"); c(CanStrike(s, Axe, Terra), "it must be able to attack Terra Firma"); c(!CanStrike(s, Axe, Elf), "it is offered Mystical Elf"); if (when == "at the start") c(CanStrike(s, Skull, Elf), "a Level 6 is free");
            });
        T("R19 Absolute End, Astral Barrier: the attack on a Set monster", c =>
        {
            foreach (var n in new[] { "Absolute End", "Astral Barrier" })
            {
                var s = T3(new[] { n, "Man-Eater Bug", "Flashbang" }, new[] { Skull }); SetTrap(s, 0, n, up: n == "Astral Barrier"); SetTrap(s, 0, "Flashbang"); var b = Put(s, 0, "Man-Eater Bug", set: true); Turn(s); Put(s, 1, Skull); Atk19(s, Skull, "Man-Eater Bug"); bool f = false;
                for (int g = 0; g < 60 && s.D.Pending is { Kind: not (Ask.Main or Ask.Battle) } p; g++) if (p.Kind == Ask.Respond && Offers(s, n)) s.Respond(n); else if (p.Kind == Ask.Respond && Offers(s, "Flashbang")) { f = true; s.Respond("Flashbang"); } else Go1(s);
                c(!b.FaceUp && Lp(s, 0) == 5500, $"{n}: direct, the Set monster stays Set ({Lp(s, 0)})"); c(f && s.D.TurnPlayer == 0, $"{n}: Flashbang sees a direct attack");
            }
        });
        T("R19 An Unfortunate Report: Weather-Report rules (each monster once per Battle Phase, attack-twice monsters)", c =>
        {
            const string n = "An Unfortunate Report", Tw = "Hayabusa Knight"; var s = T3(new[] { n }, new[] { Tw }); SetTrap(s, 0, n); Use(s, n); Turn(s); Put(s, 1, Tw); int hits = 0; for (int i = 0; i < 8; i++) { ToBattle(s); s.D.RefreshPrompt(); if (!s.D.Pending!.Options.Any(o => o.Act == Act.Attack)) { if (s.Has(Ask.Battle) && s.D.Pending!.Options.Any(o => o.Act == Act.ToMain2)) { s.Do(Act.ToMain2); Go(s); continue; } break; } Atk19(s, Tw, null); Go(s); hits++; }
            c(hits == 4, $"2 attacks in each of the 2 ({hits})"); Turn(s, 2); int more = 0; for (int i = 0; i < 6 && s.D.TurnPlayer == 1; i++) { ToBattle(s); s.D.RefreshPrompt(); if (!s.D.Pending!.Options.Any(o => o.Act == Act.Attack)) break; Atk19(s, Tw, null); Go(s); more++; } c(more == 2, $"only that turn ({more})");
        });
        T("R19 Thunder of Ruler: a second copy in the same Standby Phase does nothing", c =>
        {
            const string n = "Thunder of Ruler"; var s = T3(new[] { n, n }, new[] { Axe }); SetTrap(s, 0, n); SetTrap(s, 0, n); Turn(s, 2); s.Do(Act.EndTurn); var ai = new Ai(0, 1, Brain.Plus); for (int g = 0; g < 40 && s.D.Pending is { Kind: not Ask.Main } p; g++) if (p.Player == 0) s.D.Submit(ai.Decide(s.D)); else Go1(s);
            int left = s.D.P(0).Spells.Count(k => k?.Name == n); c(left < 2, "BOARD: the CPU used one"); c(left == 1, $"the CPU spent both ({left} left)");
        });
        T("R19 Fiend's Hand Mirror: not onto a card the Spell could not target", c =>
        {
            const string n = "Fiend's Hand Mirror", Nob = "Nobleman of Extermination"; var s = T3(new[] { n, Jar, Pot }, new[] { Nob, Macro }); SetTrap(s, 0, n); SetTrap(s, 0, Jar); SetTrap(s, 1, Macro, up: true); Turn(s); Hand(s, 1, Nob); s.D.RefreshPrompt(); s.Do(Act.Activate, Nob); bool asked = false;
            for (int g = 0; g < 40 && s.D.Pending is { Kind: not Ask.Main } p; g++) { if (p.Kind == Ask.Pick && p.Options.FindIndex(o => o.Card?.Name == Jar) is >= 0 and var i) { asked = true; s.D.Submit(new Command(p.Player, new[] { i })); } else { if (p.Kind == Ask.Respond) c(!Offers(s, n), "only itself and face-up cards left: nothing to move it to"); Go1(s); } } c(asked, "BOARD");
        });
        T("R19 Pharaoh's Treasure: used twice, and Macro Cosmos", c =>
        {
            const string n = "Pharaoh's Treasure"; var s = T3(new[] { n, Skull, Axe }, none); SetTrap(s, 0, n); Gy(s, 0, Skull); Gy(s, 0, Axe); Use(s, n); void Top() { var d = s.D.P(0).Deck; var k = d.First(z => z.Name == n); d.Remove(k); d.Insert(0, k); }
            s.EndTurn(); Go(s, Skull); Top(); s.EndTurn(); Go(s, Skull); c(InHand(s, 0, Skull), "first time"); var tr = s.D.P(0).Grave.First(k => k.Name == n); s.D.P(0).Grave.Remove(tr); tr.Loc = Loc.Deck; s.D.P(0).Deck.Add(tr); SetTrap(s, 0, n); tr.SetTurn = -1; Use(s, n); s.EndTurn(); Go(s); Top(); int before = s.D.P(0).Grave.Count(k => k.Name == Axe); s.EndTurn(); Go(s, Axe); c(before == 1 && InHand(s, 0, Axe), "second time, once"); c(s.D.P(0).Grave.Count(k => k.Name == n) == 1, "in the GY");
        });
        T("R19 Super Double Summon: the monster turned face-down or gone, twice in a turn", c =>
        {
            const string n = "Super Double Summon", Gem = "Future Samurai"; var s = T3(new[] { n, Gem }, new[] { Moon }); var g = Put(s, 0, Gem); SetTrap(s, 1, Moon); Hand(s, 0, n); s.D.RefreshPrompt(); s.Do(Act.Activate, n); c(With(s, Moon, Gem), "BOARD"); c(!g.FaceUp && g.Var("gemini") == 0, "face-down: no Summon"); s.EndTurn(); Go(s); c(g.Loc == Loc.Monster, $"and not returned ({g.Loc})");
        });

        // ---- Thunder Ball
        T("R19 Thunder Ball: full field, used this turn, no battle", c =>
        {
            var f = T3(new[] { Axe }, new[] { Ball, Kuri, Kuri, Kuri, Kuri, Kuri }); Put(f, 0, Axe); for (int i = 0; i < 5; i++) Put(f, 1, Kuri).Defense = i > 0; Hand(f, 1, Ball); foreach (var m in f.D.P(1).MonstersOnField.ToList()) m.Defense = false; f.D.Linger(int.MaxValue, (q, k, p) => q == Q.DestroyByBattle); Atk19(f, Axe, Kuri); c(!With(f, Ball), "no zone");
            var t = T3(new[] { Axe, Skull }, new[] { Ball, Ball }); Put(t, 0, Axe); Put(t, 0, Skull); Hand(t, 1, Ball, Ball); Atk19(t, Axe, null); c(With(t, Ball), "the first"); Atk19(t, Skull, Ball); c(!With(t, Ball), "once per turn");
        });

        // ---- Hand Destruction
        T("R19 Hand Destruction: they can't draw 2", c =>
        {
            const string n = "Hand Destruction"; var s = T3(new[] { n, Kuri, Axe }, new[] { Skull, Pot }); Hand(s, 0, n, Kuri, Axe); Hand(s, 1, Skull, Pot); c(Can(s, n), "BOARD"); foreach (var k in s.D.P(1).Deck.Skip(1).ToList()) { s.D.P(1).Deck.Remove(k); k.Loc = Loc.Grave; s.D.P(1).Grave.Add(k); } c(!Can(s, n), "each player must be able to draw 2");
        });

        // ---- the CPU
        T("R19 CPU level: Astral Barrier doesn't take a lethal attack", c =>
        {
            const string n = "Astral Barrier", G = "Gemini Elf";
            foreach (int lv in new[] { 1, 5, 7 }) foreach (ulong seed in new ulong[] { 1, 20 })
            {
                var s = new Sc(new[] { G }, new[] { n, Elf }, classic: false); Go(s); s.D.RefreshPrompt(); s.Do(Act.Summon, G); Go(s); s.EndTurn(); Go(s); s.D.RefreshPrompt(); s.Do(Act.Set, Elf); Go(s); s.Do(Act.SetSpell, n); Go(s); s.Do(Act.EndTurn);
                bool up = With(s, n); s.Lp(8000, 1500); c(up && s.D.TurnPlayer == 0 && s.SeerBlind() == null, $"BOARD {up} {s.SeerBlind()}"); s.Do(Act.ToBattle); Go(s); Atk19(s, G, Elf); var ai = Ai.ForLevel(1, seed, lv); bool asked = false;
                for (int g = 0; g < 40 && s.D.Pending is { Kind: not (Ask.Main or Ask.Battle) } p; g++) { asked |= p.Kind == Ask.YesNo && p.Player == 1; if (p.Player == 1) s.D.Submit(ai.Decide(s.D)); else Go1(s); }
                c(asked, "BOARD: asked"); c(s.D.P(1).Lp > 0, $"level {lv} seed {seed}: made a 1900 attack on its 2000 DEF direct at 1500 LP");
            }
        });
        T("R19 CPU level: Back to Square One goes to their monster", c =>
        {
            const string n = "Back to Square One", G = "Gemini Elf";
            foreach (int lv in new[] { 1, 5, 7 }) foreach (ulong seed in new ulong[] { 1, 20 })
            {
                var s = new Sc(new[] { G }, new[] { n, "Vorse Raider", Kuri }, classic: false); Go(s); s.D.RefreshPrompt(); s.Do(Act.Summon, G); Go(s); s.EndTurn(); Go(s); s.D.RefreshPrompt(); s.Do(Act.Summon, "Vorse Raider"); Go(s); c(s.SeerBlind() == null, "BOARD"); s.Do(Act.Activate, n); var ai = Ai.ForLevel(1, seed, lv);
                for (int g = 0; g < 30 && s.D.Pending is { Kind: not Ask.Main } p; g++) if (p.Player == 1) s.D.Submit(ai.Decide(s.D)); else Go1(s);
                c(s.Mon(1, "Vorse Raider") != null && s.Mon(0, G) == null, $"level {lv} seed {seed}: own Vorse Raider kept {s.Mon(1, "Vorse Raider") != null}, their Gemini Elf still there {s.Mon(0, G) != null}");
            }
        });
        T("R19 CPU level: Fine and An Unfortunate Report in answer to Mystical Space Typhoon", c =>
        {
            foreach (var n in new[] { "Fine", "An Unfortunate Report" }) foreach (int lv in new[] { 1, 7 }) foreach (ulong seed in new ulong[] { 1, 20 })
            {
                var s = new Sc(new[] { "Gemini Elf", Mst }, new[] { n, Kuri, Kuri }, classic: false); Go(s); s.D.RefreshPrompt(); s.Do(Act.Summon, "Gemini Elf"); Go(s); s.EndTurn(); Go(s); s.D.RefreshPrompt(); s.Do(Act.SetSpell, n); Go(s); s.EndTurn(); Go(s); c(s.D.TurnPlayer == 0 && s.SeerBlind() == null, $"BOARD {s.SeerBlind()}");
                var card = s.D.P(1).Spells.First(k => k != null)!; bool fired = false; s.D.OnEvent += e => fired |= e.Kind == EvKind.Activated && e.Card == card; s.Do(Act.Activate, Mst); var ai = Ai.ForLevel(1, seed, lv);
                for (int g = 0; g < 40 && s.D.Pending is { Kind: not Ask.Main } p; g++) if (p.Player == 1) s.D.Submit(ai.Decide(s.D)); else Go1(s);
                c(!fired, $"level {lv} seed {seed}: fired {n}");
            }
        });
    }
}
