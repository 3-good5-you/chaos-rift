using PoC.Engine;

namespace PoC.Check;

/// Scripted duels on stacked decks, checking specific rules and PoC quirks.
static class Scenarios
{
    const string Filler = "Mystical Elf"; // 800/2000 vanilla, never played by the scripts below

    internal sealed class Sc
    {
        public readonly Duel D;
        public Sc(string[] deck0, string[] deck1, bool classic = true, string[]? extra0 = null, string[]? extra1 = null, ulong seed = 11)
        {
            var db = CardDb.Shared;
            var s = new DuelSetup { Seed = seed, Classic = classic, Shuffle = false };
            s.Main[0].AddRange(deck0.Concat(Enumerable.Repeat(Filler, 40 - deck0.Length)).Select(n => db.Named(n).Idx));
            s.Main[1].AddRange(deck1.Concat(Enumerable.Repeat(Filler, 40 - deck1.Length)).Select(n => db.Named(n).Idx));
            if (extra0 != null) s.Extra[0].AddRange(extra0.Select(n => db.Named(n).Idx));
            if (extra1 != null) s.Extra[1].AddRange(extra1.Select(n => db.Named(n).Idx));
            D = new Duel(s);
        }

        Prompt P => D.Pending ?? throw new Exception("duel is over");

        void Answer(int i) => D.Submit(new Command(P.Player, new[] { i }));

        /// Choose the option matching act (+ card name, + target name / "direct").
        public Sc Do(Act act, string? card = null, string? target = null)
        {
            var o = P.Options;
            int i = o.FindIndex(x => x.Act == act && (card == null || x.Card?.Name == card)
                && (target == null || (target == "direct" ? x.Target == null : x.Target?.Name == target)));
            if (i < 0) throw new Exception($"No {act} {card} {target} in {P}");
            Answer(i);
            return this;
        }

        public Sc Pass() { if (P.Kind != Ask.Respond) throw new Exception($"Expected a response window, got {P}"); Answer(P.Options.Count - 1); return this; }
        public Sc PassAll() { while (D.Pending is { Kind: Ask.Respond }) Pass(); return this; }
        public Sc Respond(string card) { if (P.Kind != Ask.Respond) throw new Exception($"Expected a response window, got {P}"); return Do(Act.Activate, card); }
        public Sc Pick(params string[] names)
        {
            var used = new HashSet<int>();
            var idx = names.Select(n => { int i = P.Options.FindIndex(o => o.Card?.Name == n && !used.Contains(o.Card.Uid)); if (i < 0) throw new Exception($"No pick {n} in {P}"); used.Add(P.Options[i].Card!.Uid); return i; }).ToArray();
            D.Submit(new Command(P.Player, idx));
            return this;
        }
        public Sc PickUid(int uid) { D.Submit(new Command(P.Player, new[] { P.Options.FindIndex(o => o.Card?.Uid == uid) })); return this; }
        public Sc Opt(string text) { Answer(P.Options.FindIndex(o => o.Text == text)); return this; }
        public Sc Yes() => Opt("Yes");
        public Sc No() => Opt("No");
        public Sc AttackPos() { if (P.Kind == Ask.Position) Opt("Attack Position"); return this; }
        public Sc EndTurn()
        {
            PassAll(); if (P.Kind == Ask.Battle) Do(Act.ToMain2); PassAll(); Do(Act.EndTurn); PassAll();
            if (D.Pending is { Kind: Ask.Pick } p && p.Text.StartsWith("Discard"))
                D.Submit(new Command(p.Player, Enumerable.Range(0, p.Options.Count).Where(i => p.Options[i].Card!.Name == Filler).Take(p.Min).ToArray()));
            PassAll();
            return this;
        }
        public bool Has(Ask k) => D.Pending?.Kind == k;
        public Card? Mon(int p, string name) => D.P(p).MonstersOnField.FirstOrDefault(m => m.Name == name);
    }

    public static void Run(Action<bool, string> check)
    {
        int ok = 0, total = 0;
        var only = Environment.GetEnvironmentVariable("SC_ONLY");   // run just the scenarios whose name contains this
        void T(string name, Action a)
        {
            if (only != null && !name.Contains(only, StringComparison.OrdinalIgnoreCase)) return;
            total++;
            try { a(); ok++; }
            catch (Exception e) { check(false, $"scenario '{name}': {e.InnerException?.Message ?? e.Message}"); }
        }

        T("Shadow Spell: -700 on their attacker, and the CPU fires it when that wins the fight (2026-11-16)", () =>
        {
            var s = new Sc(new[] { "Celtic Guardian", "Shadow Spell" }, new[] { "Neo the Magic Swordsman" });
            s.Do(Act.Summon, "Celtic Guardian").AttackPos().PassAll().Do(Act.SetSpell, "Shadow Spell").EndTurn();
            s.Do(Act.Summon, "Neo the Magic Swordsman").AttackPos().PassAll().Do(Act.ToBattle).PassAll().Do(Act.Attack, "Neo the Magic Swordsman", "Celtic Guardian");
            var p = s.D.Pending!;
            check(p.Kind == Ask.Respond && p.Options.Any(o => o.Card?.Name == "Shadow Spell"), $"Shadow Spell offered on the attack ({p})");
            var pick = new Ai(0, 1, Brain.Plus).Decide(s.D).Picks[0];
            check(p.Options[pick].Card?.Name == "Shadow Spell", $"the CPU fires it ({p.Options[pick]})");
            s.Respond("Shadow Spell");
            if (s.D.Pending is { Kind: Ask.Pick }) s.Pick("Neo the Magic Swordsman");
            s.PassAll();
            var neo = s.D.P(1).MonstersOnField.Concat(s.D.P(1).Grave).First(c => c.Name == "Neo the Magic Swordsman");
            check(neo.Loc == Loc.Grave || s.D.Atk(neo) == 1000, $"Neo at 1000 ATK loses to Celtic Guardian ({neo.Loc}, {s.D.Atk(neo)})");
        });

        T("Relinquished absorbs their monster: its ATK/DEF, and the CPU uses it (2026-11-16)", () =>
        {
            var s = new Sc(new[] { "Relinquished" }, new[] { "Neo the Magic Swordsman" });
            var rel = Put(s, 0, "Relinquished"); var neo = Put(s, 1, "Neo the Magic Swordsman");
            s.EndTurn().EndTurn();   // options are built at the start of a Main Phase
            var p = s.D.Pending!;
            int act = p.Options.FindIndex(o => o.Act == Act.Activate && o.Card == rel);
            check(act >= 0, $"Relinquished's effect offered ({p})");
            // The CPU plays its turn (a summon first, then the absorb).
            var cpu = new Ai(0, 1, Brain.Plus);
            for (int k = 0; k < 30 && neo.Loc == Loc.Monster && s.D.Pending is { Player: 0 } q && !(q.Kind == Ask.Main && q.Options.All(o => o.Act != Act.Activate)) && s.D.Phase == Phase.Main1; k++)
                s.D.Submit(cpu.Decide(s.D));
            check(neo.Loc == Loc.Spell, $"the CPU absorbs ({neo.Loc})");
            check(neo.Loc == Loc.Spell && neo.EquippedTo == rel && neo.Controller == 0, $"Neo is its Equip Card ({neo.Loc}, {neo.Controller})");
            check(s.D.Atk(rel) == 1700 && s.D.Def(rel) == 1000, $"Relinquished takes Neo's 1700/1000 ({s.D.Atk(rel)}/{s.D.Def(rel)})");
        });

        T("Thousand-Eyes Restrict: other monsters cannot attack; Cyber Harpie is a Harpie Lady (2026-11-16)", () =>
        {
            var s = new Sc(new[] { "Thousand-Eyes Restrict", "Cyber Harpie" }, new[] { "Neo the Magic Swordsman" }, extra0: new[] { "Thousand-Eyes Restrict" });
            var ter = s.D.P(0).Extra.First(); s.D.Place(ter, 0, Loc.Monster); ter.FaceUp = true;
            var harpie = Put(s, 0, "Cyber Harpie");
            check(Scripts.NameOf(harpie) == "Harpie Lady", $"Cyber Harpie's name ({Scripts.NameOf(harpie)})");
            var neo = Put(s, 1, "Neo the Magic Swordsman");
            s.EndTurn();
            check(!s.D.CanAttack(neo) && !s.D.Pending!.Options.Any(o => o.Act == Act.Attack && o.Card == neo), $"Neo cannot attack ({s.D.Pending})");
        });

        T("chain resolves last-in first-out (double Trap Hole)", () =>
        {
            var s = new Sc(new[] { "Trap Hole", "Trap Hole" }, new[] { "Neo the Magic Swordsman" });
            s.Do(Act.SetSpell, "Trap Hole").Do(Act.SetSpell, "Trap Hole").EndTurn();
            var traps = s.D.P(0).Spells.Where(c => c != null).ToList();
            var destroyedBy = new List<int>();
            s.D.OnEvent += e => { if (e.Kind == EvKind.Destroyed && e.Card!.Name == "Neo the Magic Swordsman") destroyedBy.Add(e.Other!.Uid); };
            s.Do(Act.Summon, "Neo the Magic Swordsman");
            s.Respond("Trap Hole");               // P0 link 1
            var first = s.D.Chain[0].Card;
            s.Respond("Trap Hole");               // P1 has nothing; P0 chains link 2 onto its own link
            s.PassAll();
            var second = traps.Single(t => t != first);
            check(destroyedBy.SequenceEqual(new[] { second.Uid }), "link 2 destroys the monster, link 1 finds nothing");
            check(s.D.P(0).Grave.Count(c => c.Name == "Trap Hole") == 2, "both Trap Holes go to the Graveyard");
        });

        T("Yami adds 200 to a direct attack (Neo 1700 -> 1900)", () =>
        {
            var s = new Sc(new[] { "Yami", "Neo the Magic Swordsman" }, new string[0]);
            s.Do(Act.Activate, "Yami").PassAll().Do(Act.Summon, "Neo the Magic Swordsman").PassAll().EndTurn().EndTurn();   // no attacks on turn 1
            s.Do(Act.ToBattle).PassAll().Do(Act.Attack, "Neo the Magic Swordsman", "direct").PassAll();
            check(s.D.P(1).Lp == 8000 - 1900, $"direct attack dealt 1900 (LP {s.D.P(1).Lp})");
        });

        T("One Field Spell on the field (PoC rule): the rival's Umi destroys your Yami, a set one stays", () =>
        {
            var s = new Sc(new[] { "Yami" }, new[] { "Umi", "Sogen" });
            s.Do(Act.Activate, "Yami").PassAll().EndTurn();
            s.Do(Act.SetSpell, "Sogen").PassAll().Do(Act.Activate, "Umi").PassAll();
            check(s.D.P(0).FieldZone == null && s.D.P(0).Grave.Any(c => c.Name == "Yami"), "Yami destroyed by the rival's Umi");
            check(s.D.P(1).FieldZone?.Name == "Umi" && s.D.P(1).Grave.Any(c => c.Name == "Sogen"), "Umi replaced the rival's own set Sogen");
        });

        T("A monster that attacked can't change position in Main Phase 2", () =>
        {
            var s = new Sc(new[] { "Neo the Magic Swordsman" }, new string[0]);
            s.Do(Act.Summon, "Neo the Magic Swordsman").PassAll().EndTurn().EndTurn();
            s.Do(Act.ToBattle).PassAll().Do(Act.Attack, "Neo the Magic Swordsman", "direct").PassAll();
            if (s.Has(Ask.Battle)) s.Do(Act.ToMain2);
            s.PassAll();
            check(!s.D.Pending!.Options.Any(o => o.Act == Act.ChangePos), "no ChangePos offered for the attacker");
        });

        T("Kuriboh discarded in the damage step zeroes the battle damage", () =>
        {
            var s = new Sc(new[] { "Neo the Magic Swordsman" }, new[] { "Kuriboh" });
            s.Do(Act.Summon, "Neo the Magic Swordsman").PassAll().EndTurn().EndTurn().Do(Act.ToBattle).PassAll().Do(Act.Attack, "Neo the Magic Swordsman", "direct");
            while (s.Has(Ask.Respond) && !s.D.Pending!.Options.Any(o => o.Card?.Name == "Kuriboh")) s.Pass();
            s.Respond("Kuriboh").PassAll();
            check(s.D.P(1).Lp == 8000 && s.D.P(1).Grave.Any(c => c.Name == "Kuriboh"), $"no damage taken (LP {s.D.P(1).Lp})");
        });

        T("Fissure (classic) breaks ties on the leftmost zone; modern asks", () =>
        {
            foreach (var classic in new[] { true, false })
            {
                var s = new Sc(new[] { "Fissure" }, new[] { "Neo the Magic Swordsman", "Neo the Magic Swordsman" }, classic);
                s.EndTurn();
                s.Do(Act.Summon).PassAll().EndTurn();
                s.EndTurn();
                s.Do(Act.Summon).PassAll().EndTurn();
                var left = s.D.P(1).Monsters[0]!; var right = s.D.P(1).Monsters[1]!;
                s.Do(Act.Activate, "Fissure");
                s.PassAll();
                // 2026-12-05 playtest: a tie is your choice in Classic too (it used to take the leftmost)
                check(s.Has(Ask.Pick), $"Fissure classic={classic} lets you choose among ties"); if (s.Has(Ask.Pick)) { s.PickUid(right.Uid); s.PassAll(); }
                check(right.Loc == Loc.Grave && left.Valid(), $"Fissure classic={classic} destroyed the expected monster");
            }
        });

        T("Exodia in the opening hand wins", () =>
        {
            var s = new Sc(new[] { "Exodia the Forbidden One", "Left Arm of the Forbidden One", "Right Arm of the Forbidden One", "Left Leg of the Forbidden One", "Right Leg of the Forbidden One" }, new string[0]);
            check(s.D.Over && s.D.Winner == 0 && s.D.EndReason == "Exodia", "Exodia win");
        });

        T("Drawing from an empty Deck loses", () =>
        {
            var db = CardDb.Shared;
            var setup = new DuelSetup { Shuffle = false };
            setup.Main[0].AddRange(Enumerable.Repeat(db.Named(Filler).Idx, 5));
            setup.Main[1].AddRange(Enumerable.Repeat(db.Named(Filler).Idx, 40));
            var d = new Duel(setup);
            check(d.Over && d.Winner == 1 && d.EndReason == "deck out", "deck out on the first player's turn-1 draw");
        });

        T("Polymerization: Flame Swordsman from hand materials", () =>
        {
            var s = new Sc(new[] { "Polymerization", "Flame Manipulator", "Masaki the Legendary Swordsman" }, new string[0], extra0: new[] { "Flame Swordsman" });
            s.Do(Act.Activate, "Polymerization").PassAll();
            while (s.Has(Ask.Pick)) s.Pick(s.D.Pending!.Options[0].Card!.Name);
            s.AttackPos().PassAll();
            check(s.Mon(0, "Flame Swordsman") != null && s.D.P(0).Grave.Count == 3, $"Flame Swordsman fused, materials + Polymerization in the Graveyard ({string.Join(",", s.D.P(0).Grave)} / {string.Join(",", s.D.P(0).MonstersOnField)}) {s.D.Pending}");
        });

        T("Ritual Summon: Black Luster Soldier tributing 8 levels", () =>
        {
            var s = new Sc(new[] { "Black Luster Ritual", "Black Luster Soldier", "Neo the Magic Swordsman", "Neo the Magic Swordsman" }, new string[0]);
            s.Do(Act.Activate, "Black Luster Ritual").PassAll();
            while (s.Has(Ask.Pick)) s.Pick(s.D.Pending!.Options[0].Card!.Name);
            s.AttackPos().PassAll();
            check(s.Mon(0, "Black Luster Soldier") != null && s.D.P(0).Grave.Count(c => c.Name == "Neo the Magic Swordsman") == 2, "ritual monster summoned with 2 level-4 tributes");
        });

        T("Mirror Force destroys the opponent's attack-position monsters", () =>
        {
            var s = new Sc(new[] { "Neo the Magic Swordsman" }, new[] { "Mirror Force" });
            s.Do(Act.Summon).PassAll().EndTurn();
            s.Do(Act.SetSpell, "Mirror Force").EndTurn();
            s.Do(Act.ToBattle).PassAll().Do(Act.Attack, "Neo the Magic Swordsman", "direct").Respond("Mirror Force").PassAll();
            check(s.D.P(0).Grave.Any(c => c.Name == "Neo the Magic Swordsman") && s.D.P(1).Lp == 8000, "attacker destroyed, no damage");
        });

        T("Change of Heart returns control at the End Phase", () =>
        {
            var s = new Sc(new[] { "Change of Heart" }, new[] { "Neo the Magic Swordsman" });
            s.EndTurn();
            s.Do(Act.Summon).PassAll().EndTurn();
            s.Do(Act.Activate, "Change of Heart").Pick("Neo the Magic Swordsman").PassAll();
            check(s.Mon(0, "Neo the Magic Swordsman") != null, "control taken");
            s.EndTurn();
            check(s.Mon(1, "Neo the Magic Swordsman") != null, "control returned");
        });

        // 2026-12-17 player question: the Gods are not on the limit list, so 3 copies each (normal rule).
        T("Egyptian Gods: 3 copies each in a deck", () =>
        {
            foreach (var n in new[] { "Slifer the Sky Dragon", "Obelisk the Tormentor", "The Winged Dragon of Ra" })
            {
                check(CardDb.Shared.ByIdx.Values.Any(c => c.Name == n), $"{n} in the card list");
                foreach (var d in CardDb.Shared.ByIdx.Values.Where(c => c.Name == n))
                    check(DeckRules.Limit(d) == 3, $"{n} #{d.Idx} (konami {d.KonamiId}) limit {DeckRules.Limit(d)}");
            }
        });

        // 2026-12-17 player report: offered with only a face-down monster (ATK gain / 2500+ check need face-up ones).
        foreach (bool up in new[] { false, true })
            T($"Gingerbread House offered in their Standby only with a face-up monster (face-up: {up})", () =>
            {
                var s = new Sc(new[] { "Gingerbread House" }, new[] { "Neo the Magic Swordsman" });
                var gh = s.D.P(0).Hand.First(c => c.Name == "Gingerbread House");
                s.D.Place(gh, 0, Loc.Spell); gh.FaceUp = true;
                var neo = Put(s, 1, "Neo the Magic Swordsman"); neo.FaceUp = up; neo.Defense = !up;
                s.D.RefreshPrompt();
                s.EndTurn();
                bool asked = s.D.Pending is { Kind: Ask.YesNo } p && p.Text.Contains("Gingerbread");
                check(asked == up, $"asked {asked}");
            });

        // 2026-12-17 player report "Sakuretsu Armor destroyed Ra": legal under the Ra text in play (no Trap immunity, no
        // untargetable clause; Obelisk has "Neither player can target this card"). Pins both so a blanket God immunity isn't added by mistake.
        foreach (var god in new[] { "The Winged Dragon of Ra", "Obelisk the Tormentor" })
            T($"Sakuretsu Armor vs an attacking {god}", () =>
            {
                var s = new Sc(new[] { god }, new[] { "Sakuretsu Armor" });
                s.EndTurn();
                s.Do(Act.SetSpell, "Sakuretsu Armor").EndTurn();
                var g = Put(s, 0, god); g.Defense = false; s.D.RefreshPrompt();
                s.Do(Act.ToBattle).PassAll().Do(Act.Attack, god, "direct");
                bool offered = false;
                while (s.Has(Ask.Respond)) { if (s.D.Pending!.Player == 1 && s.D.Pending.Options.Any(o => o.Act == Act.Activate && o.Card?.Name == "Sakuretsu Armor")) { offered = true; s.Respond("Sakuretsu Armor"); } else s.Pass(); }
                bool ra = god.Contains("Ra");
                check(offered == ra, $"offered {offered}");
                if (ra) check(g.Loc == Loc.Grave, $"Ra destroyed ({g.Loc})");
            });

        // 2026-12-17 player report: White Veil hit by MST went to the GY, came back to the field and was destroyed again.
        T("White Veil destroyed by Mystical Space Typhoon: once to the GY, 3000 LP once", () =>
        {
            var s = new Sc(new[] { "Neo the Magic Swordsman", "White Veil" }, new[] { "Mystical Space Typhoon" });
            s.Do(Act.Summon, "Neo the Magic Swordsman").PassAll(); if (s.Has(Ask.Position)) s.AttackPos();
            s.Do(Act.Activate, "White Veil"); if (s.Has(Ask.Pick)) s.Pick("Neo the Magic Swordsman"); s.PassAll();
            var veil = s.D.P(0).FieldCards.First(c => c.Name == "White Veil");
            check(veil.EquippedTo?.Name == "Neo the Magic Swordsman", "equipped");
            s.EndTurn();
            var log = new List<string>();
            s.D.OnEvent += e => { if (e.Card == veil || e.Cards?.Contains(veil) == true) log.Add($"{e.Kind}:{veil.Loc}"); };
            s.Do(Act.Activate, "Mystical Space Typhoon"); if (s.Has(Ask.Pick)) s.Pick("White Veil"); s.PassAll();
            check(veil.Loc == Loc.Grave && s.D.P(0).Lp == 5000, $"veil {veil.Loc}, LP {s.D.P(0).Lp}");
            check(log.Count(l => l.StartsWith("Destroyed")) == 1 && log.Count(l => l.StartsWith("LeftField")) == 1, string.Join(" ", log));
        });

        // 2026-12-17 player report: the rival "always guessed right". The random card was drawn before the call and the CPU's
        // look-ahead worlds kept it while re-dealing the hand. Hand: 3 monsters, 1 Spell, 1 Trap: a fair caller is right ~60%.
        T("Ordeal of a Traveler: the CPU's call can't see the random card", () =>
        {
            int asked = 0, right = 0, broken = 0;
            var was = Ai.Overruled; Ai.Overruled = m => { if (m.StartsWith("simulation failed")) broken++; };   // its worlds must run, or it never looked
            for (ulong seed = 1; seed <= 40; seed++)
            {
                var s = new Sc(new[] { "Ordeal of a Traveler", "Mystical Elf", "Dark Hole", "Trap Hole" }, new[] { "Battle Ox" }, seed: seed);
                // real moves only: the CPU's look-ahead replays the command log
                s.Do(Act.SetSpell, "Ordeal of a Traveler").EndTurn();
                s.Do(Act.Summon, "Battle Ox").PassAll(); if (s.Has(Ask.Position)) s.AttackPos();
                var ox = s.Mon(1, "Battle Ox")!;
                s.Do(Act.ToBattle).PassAll().Do(Act.Attack, "Battle Ox", "direct");
                if (s.Has(Ask.Respond) && s.D.Pending!.Player == 0) s.Respond("Ordeal of a Traveler");
                while (s.Has(Ask.Respond)) s.Pass();
                if (s.D.Pending is not { Kind: Ask.Choose, Player: 1 } p || !p.Text.StartsWith("Ordeal")) continue;
                asked++;
                s.D.Submit(Ai.ForLevel(1, seed, 7).Decide(s.D));
                if (ox.Loc == Loc.Monster) right++;
            }
            Ai.Overruled = was;
            check(asked >= 35 && broken == 0, $"the call was asked {asked}/40 times, {broken} broken look-aheads");
            check(right <= asked * 0.8, $"CPU called right {right}/{asked}");
        });

        // 2026-12-17 player report: control went back to the owner, not to the player it was taken from.
        T("Change of Heart on a monster you revived from their GY gives it back to you", () =>
        {
            var s = new Sc(new[] { "Monster Reborn", "Mystical Space Typhoon" }, new[] { "Neo the Magic Swordsman", "Change of Heart", "Snatch Steal" });
            var neo = s.D.P(1).Hand.First(c => c.Name == "Neo the Magic Swordsman");
            ToGy(s, 1, neo); s.D.RefreshPrompt();
            s.Do(Act.Activate, "Monster Reborn");
            if (s.Has(Ask.Pick)) s.Pick("Neo the Magic Swordsman");
            s.PassAll(); if (s.Has(Ask.Position)) s.AttackPos();
            check(neo.Loc == Loc.Monster && neo.Controller == 0 && neo.Owner == 1, $"revived on my side ({neo.Loc}, ctl {neo.Controller})");
            s.EndTurn();
            s.Do(Act.Activate, "Change of Heart").Pick("Neo the Magic Swordsman").PassAll();
            check(neo.Controller == 1, "they took it");
            s.EndTurn();
            check(neo.Loc == Loc.Monster && neo.Controller == 0, $"back to me, not to its owner (ctl {neo.Controller})");
            // a lasting take (Snatch Steal) ending: same rule
            s.EndTurn();
            s.Do(Act.Activate, "Snatch Steal").Pick("Neo the Magic Swordsman").PassAll();
            check(neo.Controller == 1, "Snatch Steal took it");
            s.EndTurn();
            s.Do(Act.Activate, "Mystical Space Typhoon").Pick("Snatch Steal").PassAll();
            check(neo.Loc == Loc.Monster && neo.Controller == 0, $"Snatch Steal gone: back to me (ctl {neo.Controller})");
        });

        // 2026-12-17 review: overlapping takes. Ending one returns control to the latest take still in force, else to
        // whoever had it before the first take.
        T("Snatch Steal + Change of Heart: Snatch Steal destroyed, Change of Heart ends: back to its owner", () =>
        {
            var s = new Sc(new[] { "Neo the Magic Swordsman", "Change of Heart", "Mystical Space Typhoon" }, new[] { "Snatch Steal" });
            s.Do(Act.Summon, "Neo the Magic Swordsman").PassAll(); if (s.Has(Ask.Position)) s.AttackPos();
            var neo = s.Mon(0, "Neo the Magic Swordsman")!;
            s.EndTurn();
            s.Do(Act.Activate, "Snatch Steal").Pick("Neo the Magic Swordsman").PassAll();
            check(neo.Controller == 1, "Snatch Steal took it");
            s.EndTurn();
            s.Do(Act.Activate, "Change of Heart").Pick("Neo the Magic Swordsman").PassAll();
            check(neo.Controller == 0, "Change of Heart took it back");
            s.Do(Act.Activate, "Mystical Space Typhoon").Pick("Snatch Steal").PassAll();
            check(neo.Controller == 0, $"Snatch Steal gone, still mine (ctl {neo.Controller})");
            s.EndTurn();
            check(neo.Loc == Loc.Monster && neo.Controller == 0, $"End Phase: stays with its owner (ctl {neo.Controller})");
        });

        T("Snatch Steal + Change of Heart: Change of Heart ends while Snatch Steal stays: back to the Snatch Steal player", () =>
        {
            var s = new Sc(new[] { "Neo the Magic Swordsman", "Change of Heart" }, new[] { "Snatch Steal" });
            s.Do(Act.Summon, "Neo the Magic Swordsman").PassAll(); if (s.Has(Ask.Position)) s.AttackPos();
            var neo = s.Mon(0, "Neo the Magic Swordsman")!;
            s.EndTurn();
            s.Do(Act.Activate, "Snatch Steal").Pick("Neo the Magic Swordsman").PassAll();
            s.EndTurn();
            s.Do(Act.Activate, "Change of Heart").Pick("Neo the Magic Swordsman").PassAll();
            s.EndTurn();
            check(neo.Controller == 1, $"End Phase: Snatch Steal still holds it (ctl {neo.Controller})");
        });

        T("Change of Heart, Tributed, Monster Reborn: the revived monster stays", () =>
        {
            var s = new Sc(new[] { "Change of Heart", "Monster Reborn" }, new[] { "Neo the Magic Swordsman" });
            s.EndTurn();
            s.Do(Act.Summon, "Neo the Magic Swordsman").PassAll(); if (s.Has(Ask.Position)) s.AttackPos();
            var neo = s.Mon(1, "Neo the Magic Swordsman")!;
            s.EndTurn();
            s.Do(Act.Activate, "Change of Heart").Pick("Neo the Magic Swordsman").PassAll();
            s.D.MoveTo(neo, Loc.Grave);   // left the field (a Tribute): Change of Heart's take is over
            s.D.RefreshPrompt();
            check(neo.Loc == Loc.Grave, $"in the GY ({neo.Loc})");
            s.Do(Act.Activate, "Monster Reborn"); if (s.Has(Ask.Pick)) s.Pick("Neo the Magic Swordsman");
            s.PassAll(); if (s.Has(Ask.Position)) s.AttackPos();
            check(neo.Loc == Loc.Monster && neo.Controller == 0, $"revived on my side ({neo.Loc}, ctl {neo.Controller})");
            s.EndTurn();
            check(neo.Loc == Loc.Monster && neo.Controller == 0, $"End Phase: Monster Reborn's control stays (ctl {neo.Controller})");
        });

        T("Ominous Fortunetelling: the CPU's call can't see the random card", () =>
        {
            int asked = 0, right = 0, broken = 0;
            var was = Ai.Overruled; Ai.Overruled = m => { if (m.StartsWith("simulation failed")) broken++; };
            for (ulong seed = 1; seed <= 40; seed++)
            {
                // CPU (player 1) holds it; your hand: 4 monsters, 1 Spell, 1 Trap (a fair caller is right ~67%)
                var s = new Sc(new[] { "Dark Hole", "Trap Hole" }, new[] { "Ominous Fortunetelling" }, seed: seed);
                s.EndTurn();
                s.Do(Act.SetSpell, "Ominous Fortunetelling").EndTurn();   // a Trap: Set, then flipped on a later turn
                s.EndTurn();
                s.Do(Act.Activate, "Ominous Fortunetelling").PassAll();
                s.EndTurn(); s.EndTurn();
                if (s.D.Pending is { Kind: Ask.YesNo, Player: 1 } y && y.Text.StartsWith("Ominous")) s.Yes();
                if (s.D.Pending is not { Kind: Ask.Choose, Player: 1 } p || !p.Text.StartsWith("Call its type")) continue;
                asked++;
                int lp = s.D.P(0).Lp;
                s.D.Submit(Ai.ForLevel(1, seed, 7).Decide(s.D));
                if (s.D.P(0).Lp < lp) right++;
            }
            Ai.Overruled = was;
            check(asked >= 35 && broken == 0, $"the call was asked {asked}/40 times, {broken} broken look-aheads");
            check(right <= asked * 0.85, $"CPU called right {right}/{asked}");
        });

        T("LAN: Tailscale addresses are told apart (100.64.0.0/10)", () =>
        {
            foreach (var (ip, ts) in new[] { ("100.64.0.1", true), ("100.101.42.7", true), ("100.127.255.254", true), ("100.63.0.1", false), ("100.128.0.1", false), ("192.168.1.5", false), ("10.0.0.2", false) })
                check(Beacon.IsTailscale(System.Net.IPAddress.Parse(ip)) == ts, $"{ip} tailscale {ts}");
            var local = Beacon.Local();
            check(local.Count == 0 || !Beacon.IsTailscale(local[^1]) || local.All(Beacon.IsTailscale), "Tailscale addresses listed first");
        });

        // 2026-12-17: replays skip response windows the original answered without asking: they must still rebuild the
        // exact duel (the CPU's look-ahead and LAN rely on it).
        T("A replay rebuilds the exact duel (state, pending prompt)", () =>
        {
            var db = CardDb.Shared; int compared = 0;
            string[] decks = Tournament.Roster.Select(x => x.Deck).Distinct().Take(8).ToArray();
            for (int j = 0; j < 8; j++)
            {
                var rng = new Rng((ulong)(j + 3) * 104729);
                var su = new DuelSetup { Seed = rng.Next(), FirstPlayer = rng.Int(2), Classic = j % 2 == 0 };
                var (am, ae) = db.Deck(decks[j]); var (bm, be) = db.Deck(decks[(j + 3) % decks.Length]);
                su.Main[0].AddRange(DeckRules.ForCpu(am)); su.Extra[0].AddRange(ae); su.Main[1].AddRange(DeckRules.ForCpu(bm)); su.Extra[1].AddRange(be);
                var d = new Duel(su); var ai = new[] { new Ai(0, rng.Next(), Brain.Plus), new Ai(1, rng.Next(), Brain.Plus) };
                for (int i = 0; i < 3000 && !d.Over; i++)
                {
                    if (i % 7 == 0)
                    {
                        var r = d.Replay(); compared++;
                        if (r.Hash() != d.Hash() || r.Pending?.Kind != d.Pending?.Kind || r.Pending?.Options.Count != d.Pending?.Options.Count)
                        { check(false, $"duel {j} command {i}: replay differs ({r.Pending} vs {d.Pending})"); return; }
                    }
                    d.Submit(ai[d.Pending!.Player].Decide(d));
                }
            }
            check(compared > 100, $"compared {compared} replays");
        });

        T("Magic Cylinder reflects the attacker's ATK", () =>
        {
            var s = new Sc(new[] { "Neo the Magic Swordsman" }, new[] { "Magic Cylinder" });
            s.Do(Act.Summon).PassAll().EndTurn();
            s.Do(Act.SetSpell, "Magic Cylinder").EndTurn();
            s.Do(Act.ToBattle).PassAll().Do(Act.Attack, "Neo the Magic Swordsman", "direct").Respond("Magic Cylinder").PassAll();
            check(s.D.P(0).Lp == 8000 - 1700 && s.D.P(1).Lp == 8000, $"1700 reflected (LP {s.D.P(0).Lp}/{s.D.P(1).Lp})");
        });

        T("Mooyan Curry (classic) can heal the opponent", () =>
        {
            var s = new Sc(new[] { "Mooyan Curry" }, new string[0]);
            s.Do(Act.Activate, "Mooyan Curry").PassAll().Opt("Opponent").PassAll();
            check(s.D.P(1).Lp == 8200 && s.D.P(0).Lp == 8000, "opponent gained 200");
        });

        T("Tribute summon needs tributes; tributed monster leaves", () =>
        {
            var s = new Sc(new[] { "Summoned Skull", "Neo the Magic Swordsman" }, new string[0]);
            check(!s.D.Pending!.Options.Any(o => o.Act == Act.Summon && o.Card!.Name == "Summoned Skull"), "no Summoned Skull without a tribute");
            s.Do(Act.Summon, "Neo the Magic Swordsman").PassAll().EndTurn().EndTurn();
            s.Do(Act.Summon, "Summoned Skull").Pick();   // changed my mind: nothing spent, still free to Normal Summon
            check(s.Mon(0, "Neo the Magic Swordsman") != null && s.D.Pending!.Options.Any(o => o.Act == Act.Summon && o.Card!.Name == "Summoned Skull"), "tribute summon can be cancelled");
            s.Do(Act.Summon, "Summoned Skull").Pick("Neo the Magic Swordsman").PassAll();
            check(s.Mon(0, "Summoned Skull") != null && s.D.P(0).Grave.Any(c => c.Name == "Neo the Magic Swordsman"), "tribute summon");
        });

        T("Sangan searches when sent from the field to the Graveyard", () =>
        {
            var s = new Sc(new[] { "Sangan", "Dark Hole" }, new string[0]);
            s.Do(Act.Summon, "Sangan").PassAll().Do(Act.Activate, "Dark Hole").PassAll();
            check(s.Has(Ask.Pick) && s.D.Pending!.Text.Contains("1500"), "Sangan search prompt");
        });

        T("Tributed Sangan searches after the Tribute Summon has landed (playtest 2026-11-13)", () =>
        {
            var s = new Sc(new[] { "Sangan", "Summoned Skull" }, new string[0]);
            s.Do(Act.Summon, "Sangan").PassAll().EndTurn().EndTurn();
            s.Do(Act.Summon, "Summoned Skull").Pick("Sangan").PassAll();
            check(s.Has(Ask.Pick) && s.D.Pending!.Text.Contains("1500") && s.Mon(0, "Summoned Skull") != null, "Skull on the field when Sangan's search asks");
        });

        T("Replay of a scripted duel reproduces the state", () =>
        {
            var s = new Sc(new[] { "Neo the Magic Swordsman", "Yami" }, new[] { "Kuriboh" });
            s.Do(Act.Activate, "Yami").PassAll().Do(Act.Summon).PassAll().EndTurn().EndTurn().Do(Act.ToBattle).PassAll().Do(Act.Attack, "Neo the Magic Swordsman", "direct");
            check(s.D.Replay().StateHash() == s.D.StateHash(), "replay hash matches");
        });

        // Put deck cards straight onto the field (face-up Attack) to build a board quickly.
        // A card straight into its owner's GY (Duel.Place only knows zones on the field).
        static void ToGy(Sc s, int p, Card c)
        {
            s.D.P(p).Hand.Remove(c); s.D.P(p).Deck.Remove(c);
            s.D.P(p).Grave.Add(c); c.Loc = Loc.Grave;
        }

        static Card Put(Sc s, int p, string name)
        {
            var c = s.D.P(p).Deck.Concat(s.D.P(p).Hand).First(x => x.Name == name);
            s.D.Place(c, p, Loc.Monster);
            c.FaceUp = true;
            return c;
        }

        T("Polymerization needs a zone: all 5 full and hand-only materials = no activation", () =>
        {
            var s = new Sc(new[] { "Polymerization", "Flame Manipulator", "Masaki the Legendary Swordsman" }, new string[0], extra0: new[] { "Flame Swordsman" });
            for (int i = 0; i < 5; i++) Put(s, 0, Filler); s.D.RefreshPrompt();
            check(!s.D.MainOptions(0, true).Any(o => o.Act == Act.Activate && o.Card!.Name == "Polymerization"), "Polymerization not offered with 5 monsters and hand materials");
            s.D.P(0).Monsters[4]!.Loc = Loc.Grave; s.D.P(0).Monsters[4] = null;   // free a zone: offered again
            check(s.D.MainOptions(0, true).Any(o => o.Act == Act.Activate && o.Card!.Name == "Polymerization"), "Polymerization offered with a free zone");
        });

        T("Polymerization with full zones must use a field material", () =>
        {
            var s = new Sc(new[] { "Polymerization", "Masaki the Legendary Swordsman", Filler, Filler, Filler, Filler, "Flame Manipulator" }, new string[0], extra0: new[] { "Flame Swordsman" });
            for (int i = 0; i < 4; i++) Put(s, 0, Filler);
            Put(s, 0, "Flame Manipulator");
            check(s.D.MainOptions(0, true).Any(o => o.Act == Act.Activate && o.Card!.Name == "Polymerization"), "offered: Flame Manipulator is on the field");
        });

        T("Nightmare's Steelcage destroyed: attacks are back", () =>
        {
            var s = new Sc(new[] { "Nightmare's Steelcage" }, new[] { "Neo the Magic Swordsman", "Mystical Space Typhoon" });
            s.Do(Act.Activate, "Nightmare's Steelcage").PassAll().EndTurn();
            s.Do(Act.Summon, "Neo the Magic Swordsman").PassAll();
            check(!s.D.Pending!.Options.Any(o => o.Act == Act.ToBattle), "caged: no Battle Phase");
            s.Do(Act.Activate, "Mystical Space Typhoon");
            if (s.Has(Ask.Pick)) s.Pick("Nightmare's Steelcage");
            s.PassAll();
            check(s.D.P(0).Grave.Any(c => c.Name == "Nightmare's Steelcage") && s.D.Pending!.Options.Any(o => o.Act == Act.ToBattle), $"cage gone, Battle Phase offered ({s.D.Pending})");
        });

        T("CPU: Penguin Soldier returns both opponent monsters, none of its own", () =>
        {
            var s = new Sc(new[] { "Penguin Soldier" }, new string[0]);
            s.Do(Act.Set, "Penguin Soldier").PassAll().EndTurn();
            Put(s, 1, Filler); Put(s, 1, Filler); s.D.RefreshPrompt();
            s.EndTurn();
            s.Do(Act.FlipSummon, "Penguin Soldier");
            while (s.Has(Ask.Respond)) s.Pass();
            var cmd = new Ai(0, 1).Decide(s.D);
            var picks = cmd.Picks.Select(i => s.D.Pending!.Options[i].Card!).ToList();
            check(picks.Count == 2 && picks.All(c => c.Controller == 1), $"picked {string.Join(",", picks)}");
        });

        T("Penguin Soldier may return itself", () =>
        {
            var s = new Sc(new[] { "Penguin Soldier" }, new string[0]);
            s.Do(Act.Set, "Penguin Soldier").PassAll().EndTurn();
            s.EndTurn();
            s.Do(Act.FlipSummon, "Penguin Soldier");
            while (s.Has(Ask.Respond)) s.Pass();
            check(s.Has(Ask.Pick) && s.D.Pending!.Options.Any(o => o.Card?.Name == "Penguin Soldier"), $"itself offered ({s.D.Pending})");
        });

        T("Penguin Soldier flipped by an attack it survives may return itself (playtest 2026-11-20)", () =>
        {
            var s = new Sc(new[] { "Penguin Soldier" }, new[] { "Kuriboh" });
            s.Do(Act.Set, "Penguin Soldier").PassAll().EndTurn();
            s.Do(Act.Summon, "Kuriboh").AttackPos().PassAll().Do(Act.ToBattle).PassAll().Do(Act.Attack, "Kuriboh", "Penguin Soldier");
            for (int k = 0; k < 10 && s.Has(Ask.Respond); k++) s.Pass();
            check(s.Has(Ask.Pick) && s.D.Pending!.Options.Any(o => o.Card?.Name == "Penguin Soldier"), $"itself offered ({s.D.Pending})");
        });

        T("Cyber Jar glows once, as it flips, not again after its effect (playtest 2026-11-21)", () =>
        {
            var s = new Sc(new[] { "Cyber Jar", "Battle Ox", "Celtic Guardian", "Mystical Elf", "Pot of Greed", "Celtic Guardian", "Mystical Elf", "Pot of Greed", "Battle Ox", "Battle Ox" }, new[] { "Gemini Elf", "Battle Ox", "Celtic Guardian", "Mystical Elf", "Pot of Greed", "Silver Fang", "Mystical Elf", "Silver Fang", "Pot of Greed", "Silver Fang", "Battle Ox" });
            s.Do(Act.Set, "Cyber Jar").PassAll().EndTurn();
            s.Do(Act.Summon, "Gemini Elf").AttackPos().PassAll().EndTurn();
            var trig = new List<(int Seq, int Now)>();
            s.D.OnTriggered += (c, b, _) => { if (c.Name == "Cyber Jar") trig.Add((b, s.D.Seq)); };
            s.Do(Act.FlipSummon, "Cyber Jar");
            for (int k = 0; k < 30 && s.D.Pending is { } p && p.Kind != Ask.Main; k++) { if (p.Kind == Ask.Position) s.AttackPos(); else s.Pass(); }
            check(trig.Count == 1 && trig[0].Seq == trig[0].Now, $"Cyber Jar triggered {trig.Count}x ({string.Join(", ", trig)})");
        });

        T("Cyber Jar asks every position first, then the monsters land together (playtest 2026-12-04)", () =>
        {
            var s = new Sc(new[] { "Cyber Jar", "Battle Ox", "Celtic Guardian", "Mystical Elf", "Pot of Greed", "Celtic Guardian", "Mystical Elf", "Pot of Greed", "Battle Ox", "Battle Ox" }, new[] { "Gemini Elf", "Battle Ox", "Celtic Guardian", "Mystical Elf", "Pot of Greed", "Silver Fang", "Mystical Elf", "Silver Fang", "Pot of Greed", "Silver Fang", "Battle Ox" });
            s.Do(Act.Set, "Cyber Jar").PassAll().EndTurn();
            s.Do(Act.Summon, "Gemini Elf").AttackPos().PassAll().EndTurn();
            int asked = 0; bool askedAfterLanding = false;
            s.Do(Act.FlipSummon, "Cyber Jar");
            for (int k = 0; k < 40 && s.D.Pending is { } p && p.Kind != Ask.Main; k++)
            {
                if (p.Kind == Ask.Position) { asked++; askedAfterLanding |= s.D.Cards.Any(c => c.Loc == Loc.Monster && c.Name != "Cyber Jar" && c.Name != "Gemini Elf"); s.AttackPos(); }
                else s.Pass();
            }
            int landed = s.D.Cards.Count(c => c.Loc == Loc.Monster);
            check(asked > 1 && !askedAfterLanding && landed == asked, $"asked {asked}, landed {landed}, asked after a landing: {askedAfterLanding}");
        });

        T("Morphing Jar: no response window in the middle of its effect (playtest 2026-12-04)", () =>
        {
            var s = new Sc(new[] { "Morphing Jar", "Battle Ox", "Celtic Guardian", "Mystical Elf", "Pot of Greed", "Celtic Guardian", "Mystical Elf", "Battle Ox", "Battle Ox", "Battle Ox", "Battle Ox", "Battle Ox", "Battle Ox" },
                           new[] { "Jar of Greed", "Battle Ox", "Celtic Guardian", "Mystical Elf", "Silver Fang", "Silver Fang", "Mystical Elf", "Silver Fang", "Battle Ox", "Silver Fang", "Battle Ox", "Battle Ox", "Battle Ox" });
            s.Do(Act.Set, "Morphing Jar").PassAll().EndTurn();
            s.Do(Act.SetSpell, "Jar of Greed").PassAll().EndTurn();
            int windows = 0, mid = 0;
            s.Do(Act.FlipSummon, "Morphing Jar");
            for (int k = 0; k < 40 && s.D.Pending is { } p && p.Kind != Ask.Main; k++)
            {
                windows++;
                if (s.D.P(0).Hand.Count == 0 || s.D.P(1).Hand.Count == 0) mid++;   // a hand thrown away, not yet drawn back
                s.Pass();
            }
            check(windows > 0 && mid == 0 && s.D.P(0).Hand.Count == 5 && s.D.P(1).Hand.Count == 5, $"windows {windows}, mid-effect {mid}, hands {s.D.P(0).Hand.Count}/{s.D.P(1).Hand.Count}");
        });

        T("Injection Fairy Lily activates once per damage calculation (playtest 2026-11-21)", () =>
        {
            var s = new Sc(new[] { "Injection Fairy Lily" }, new[] { "Battle Ox" });
            s.Do(Act.Summon, "Injection Fairy Lily").AttackPos().PassAll().EndTurn();
            s.Do(Act.Summon, "Battle Ox").AttackPos().PassAll().EndTurn();
            s.Do(Act.ToBattle).PassAll().Do(Act.Attack, "Injection Fairy Lily", "Battle Ox");
            int used = 0;
            for (int k = 0; k < 20 && s.Has(Ask.Respond); k++)
                if (s.D.Pending!.Options.Any(o => o.Card?.Name == "Injection Fairy Lily")) { used++; s.Respond("Injection Fairy Lily"); } else s.Pass();
            check(used == 1 && s.D.P(0).Lp == 6000 && s.D.P(1).Lp == 8000 - (3400 - 1700), $"used {used}x, LP {s.D.P(0).Lp}/{s.D.P(1).Lp}");
        });

        T("Morphing Jar #2: every excavated monster counts, Tokens don't (playtest 2026-11-20)", () =>
        {
            var s = new Sc(new[] { "Morphing Jar #2", "Blue-Eyes White Dragon", "Blue-Eyes White Dragon", "Blue-Eyes White Dragon" }, new[] { "Blue-Eyes White Dragon", "Blue-Eyes White Dragon" });
            s.Do(Act.Set, "Morphing Jar #2").PassAll().EndTurn();
            Put(s, 1, Filler); Put(s, 1, Filler); s.D.RefreshPrompt();
            s.EndTurn();
            int Mons(int p) => s.D.P(p).Deck.Count(c => c.Data.IsMonster);
            int m0 = Mons(0), m1 = Mons(1);
            s.Do(Act.FlipSummon, "Morphing Jar #2");
            for (int k = 0; k < 10 && s.Has(Ask.Respond); k++) s.Pass();
            // Jar + 2 Elves went back in; 1 and 2 monsters came out again (whatever their Level).
            check(Mons(0) == m0 && Mons(1) == m1, $"monsters left in Deck {Mons(0)}/{m0}, {Mons(1)}/{m1}");
        });

        T("Van'Dalgyon: Special Summoned from the hand after a Counter Trap negates a Spell (bug test 2026-11-28)", () =>
        {
            var s = new Sc(new[] { "Magic Jammer", "Van'Dalgyon the Dark Dragon Lord" }, new[] { "Pot of Greed" });
            s.Do(Act.SetSpell, "Magic Jammer").EndTurn();
            int lp = s.D.P(1).Lp;
            s.Do(Act.Activate, "Pot of Greed").Respond("Magic Jammer");
            if (s.Has(Ask.Pick)) s.Pick(Filler);   // Magic Jammer's discard
            for (int k = 0; k < 10 && s.D.Pending is { } p && !(p.Kind == Ask.YesNo && p.Text.Contains("Van'Dalgyon")); k++) { if (s.Has(Ask.Respond)) s.Pass(); else break; }
            check(s.Has(Ask.YesNo), $"no Van'Dalgyon offer ({s.D.Pending})");
            s.Yes(); s.AttackPos(); s.PassAll();
            check(s.Mon(0, "Van'Dalgyon the Dark Dragon Lord") != null && s.D.P(1).Lp == lp - 1500, $"Van'Dalgyon on field: {s.Mon(0, "Van'Dalgyon the Dark Dragon Lord") != null}, opp LP {s.D.P(1).Lp}/{lp}");
        });

        T("Bottomless Trap Hole banishes without touching the GY (playtest 2026-11-20)", () =>
        {
            var s = new Sc(new[] { "Bottomless Trap Hole" }, new[] { "Neo the Magic Swordsman" });
            bool toGrave = false;
            s.D.OnEvent += e => { if (e.Kind == EvKind.ToGrave && e.Card?.Name == "Neo the Magic Swordsman") toGrave = true; };
            s.Do(Act.SetSpell, "Bottomless Trap Hole").EndTurn();
            s.Do(Act.Summon, "Neo the Magic Swordsman").AttackPos().Respond("Bottomless Trap Hole").PassAll();
            var neo = s.D.Cards.First(c => c.Name == "Neo the Magic Swordsman" && c.Owner == 1);
            check(neo.Loc == Loc.Banished && !toGrave, $"Neo {neo.Loc}, went to GY: {toGrave}");
        });

        T("Banisher of the Light banishes cards sent from the hand too (playtest 2026-11-20)", () =>
        {
            var s = new Sc(new[] { "Card Destruction", "Banisher of the Light" }, new string[0]);
            Put(s, 0, "Banisher of the Light"); s.D.RefreshPrompt();
            s.Do(Act.Activate, "Card Destruction").PassAll();
            while (s.Has(Ask.Pick)) s.D.Submit(new Command(s.D.Pending!.Player, Enumerable.Range(0, s.D.Pending.Min).ToArray()));
            s.PassAll();
            check(s.D.P(0).Grave.Count == 0 && s.D.P(1).Grave.Count == 0 && s.D.P(1).Banished.Count >= 5, $"GY {s.D.P(0).Grave.Count}/{s.D.P(1).Grave.Count}, banished {s.D.P(0).Banished.Count}/{s.D.P(1).Banished.Count}");
        });

        T("Sword of Deep-Seated discarded from the hand goes back to the Deck (playtest 2026-11-22)", () =>
        {
            var s = new Sc(new[] { "Card Destruction", "Sword of Deep-Seated" }, new string[0]);
            var sword = s.D.Cards.First(c => c.Name == "Sword of Deep-Seated" && c.Owner == 0);
            s.Do(Act.Activate, "Card Destruction").PassAll();
            while (s.Has(Ask.Pick)) s.D.Submit(new Command(s.D.Pending!.Player, Enumerable.Range(0, s.D.Pending.Min).ToArray()));
            s.PassAll();
            check(sword.Loc != Loc.Grave && !s.D.P(0).Grave.Contains(sword), $"Sword {sword.Loc}");
        });

        T("Revival Jam banished by battle (Banisher of the Light) doesn't offer its revival", () =>
        {
            var s = new Sc(new[] { "Revival Jam", "Banisher of the Light" }, new[] { "Blue-Eyes White Dragon" });
            var jam = Put(s, 0, "Revival Jam"); Put(s, 0, "Banisher of the Light"); s.EndTurn();
            Put(s, 1, "Blue-Eyes White Dragon"); s.EndTurn(); s.EndTurn();
            s.Do(Act.ToBattle).PassAll().Do(Act.Attack, "Blue-Eyes White Dragon", "Revival Jam");
            for (int k = 0; k < 10 && s.Has(Ask.Respond); k++) s.Pass();
            check(jam.Loc == Loc.Banished && !(s.D.Pending is { Kind: Ask.YesNo } q && q.Source == jam), $"Jam {jam.Loc}, prompt {s.D.Pending}");
        });

        T("Dark Magician of Chaos: a monster it destroys by battle never reaches the GY", () =>
        {
            var s = new Sc(new[] { "Dark Magician of Chaos" }, new[] { "Sangan" });
            var dmoc = Put(s, 0, "Dark Magician of Chaos"); s.EndTurn();
            var sangan = Put(s, 1, "Sangan"); s.EndTurn();
            s.Do(Act.ToBattle).PassAll().Do(Act.Attack, "Dark Magician of Chaos", "Sangan");
            for (int k = 0; k < 10 && s.Has(Ask.Respond); k++) s.Pass();
            check(sangan.Loc == Loc.Banished && !s.Has(Ask.Pick), $"Sangan {sangan.Loc}, prompt {s.D.Pending}");
        });

        T("A card searched from the Deck is shown to the opponent", () =>
        {
            var s = new Sc(new[] { "Sangan", "Kuriboh" }, new string[0]);
            var shown = new List<(int, string)>();
            s.D.OnEvent += e => { if (e.Kind == EvKind.Revealed) shown.AddRange(e.Cards!.Select(c => (e.Player, c.Name))); };
            var top = s.D.P(0).Deck[0];
            s.D.ToHand(top, s.D.P(0).Hand.FirstOrDefault()).GetAwaiter().GetResult();
            check(top.Loc == Loc.Hand && shown.Contains((1, top.Name)), $"revealed {string.Join(",", shown)}");
        });

        foreach (int level in new[] { 1, 5, 6, 7 })
        foreach (ulong seed in new ulong[] { 1, 20, 37, 54 })
        T($"CPU level {level} seed {seed}: two Spellbinding Circles, two attackers -> one circle each, no damage", () =>
        {
            var s = new Sc(new[] { Filler, Filler, Filler, Filler, Filler, Filler, "Blue-Eyes White Dragon", "Gaia The Fierce Knight" }, new[] { "Spellbinding Circle", "Spellbinding Circle" });
            Put(s, 0, "Blue-Eyes White Dragon"); Put(s, 0, "Gaia The Fierce Knight");
            s.EndTurn();
            s.Do(Act.SetSpell, "Spellbinding Circle").Do(Act.SetSpell, "Spellbinding Circle").EndTurn();
            var ai = Ai.ForLevel(1, seed, level);
            int lp = s.D.P(1).Lp;
            s.Do(Act.ToBattle);
            while (s.D.Pending is { Player: 1 } || s.Has(Ask.Respond)) { if (s.D.Pending!.Player == 1) s.D.Submit(ai.Decide(s.D)); else s.Pass(); }
            s.Do(Act.Attack, "Blue-Eyes White Dragon", "direct");
            while (s.D.Pending is { Player: 1 } || s.Has(Ask.Respond)) { if (s.D.Pending!.Player == 1) s.D.Submit(ai.Decide(s.D)); else s.Pass(); }
            int up = s.D.P(1).Spells.Count(c => c != null && c.FaceUp);
            check(up == 1, $"{up} circles used");
            check(s.D.P(1).Lp == lp, $"the bound attack still hit ({s.D.P(1).Lp} LP)");
            s.Do(Act.Attack, "Gaia The Fierce Knight", "direct");
            while (s.D.Pending is { Player: 1 } || s.Has(Ask.Respond)) { if (s.D.Pending!.Player == 1) s.D.Submit(ai.Decide(s.D)); else s.Pass(); }
            up = s.D.P(1).Spells.Count(c => c != null && c.FaceUp);
            check(up == 2 && s.D.P(1).Lp == lp, $"second attacker: {up} circles, {s.D.P(1).Lp} LP");
        });

        foreach (var brain in new[] { Brain.Classic, Brain.Plus, Brain.Seer })
        T($"CPU {brain}: Nobleman of Crossout on a lone set monster, then attacks directly", () =>
        {
            // user 2026-12-06: the CPU never cast Crossout on a single face-down monster (it set a monster first,
            // then 1 vs 1 read as "no need to remove")
            var s = new Sc(new[] { "Gemini Elf", Filler, Filler, Filler, Filler, Filler }, new[] { "Nobleman of Crossout", "Neo the Magic Swordsman", Filler, Filler, Filler, Filler }, classic: false);
            s.Do(Act.Set, "Gemini Elf").EndTurn();
            var elf = s.D.P(0).Monsters.First(m => m != null)!;
            var ai = brain == Brain.Seer ? Ai.ForLevel(1, 1, 7) : new Ai(1, 1, brain);
            check(s.SeerBlind() == null, $"replay differs: {s.SeerBlind()}");
            int lp = s.D.P(0).Lp;
            for (int i = 0; i < 200 && s.D.Turn == 2 && (s.D.Pending is { Player: 1 } || s.Has(Ask.Respond)); i++)
                if (s.D.Pending!.Player == 1) s.D.Submit(ai.Decide(s.D)); else s.Pass();
            check(elf.Loc == Loc.Banished, $"{brain}: Gemini Elf {elf.Loc}");
            check(s.D.P(0).Lp < lp, $"{brain}: no direct attack ({s.D.P(0).Lp} LP)");
        });

        // 2.5.1 playtest: the CPU Normal Summoned, then fused that monster with one from hand. Fusing the two hand monsters
        // first leaves the Normal Summon for another body.
        foreach (var brain in new[] { Brain.Plus, Brain.Seer })
        foreach (ulong seed in new ulong[] { 1, 20 })
        T($"CPU {brain} seed {seed}: Polymerization from hand before the Normal Summon", () =>
        {
            var s = new Sc(new[] { Filler, Filler, Filler, Filler, Filler, Filler },
                new[] { "Polymerization", "Flame Manipulator", "Masaki the Legendary Swordsman", Filler, Filler, Filler }, classic: false, extra1: new[] { "Flame Swordsman" });
            s.EndTurn();
            var ai = brain == Brain.Seer ? Ai.ForLevel(1, seed, 7) : new Ai(1, seed, brain);
            check(s.SeerBlind() == null, $"replay differs: {s.SeerBlind()}");
            var log = new List<string>();
            s.D.OnEvent += e => { if (e.Kind is EvKind.Activated or EvKind.Summoned && e.Player == 1) log.Add($"{e.Kind}:{e.Card?.Name}"); };
            CpuTurnAll(s, ai);
            var mons = s.D.P(1).MonstersOnField.Select(m => m.Name).ToList();
            check(mons.Contains("Flame Swordsman"), $"{brain}/{seed}: no Fusion ({string.Join(",", mons)})");
            check(mons.Count >= 2, $"{brain}/{seed}: Fusion ate the Normal Summon ({string.Join(",", mons)})");
        });

        // 2.5.1 playtest: Card Trooper's "+500 ATK until the end of this turn" fired after the Battle Phase. The judge scored
        // the board right after the boost, before it wore off.
        foreach (bool foe in new[] { false, true })
        foreach (ulong seed in new ulong[] { 1, 20, 33 })
        T($"CPU Seer seed {seed}{(foe ? " vs Neo" : "")}: Card Trooper is not activated in Main Phase 2", () =>
        {
            var s = new Sc(Enumerable.Repeat("Card Trooper", 1).Concat(Enumerable.Repeat("Mirror Force", 5)).ToArray(), new[] { "Neo the Magic Swordsman", Filler, Filler, Filler, Filler, Filler }, classic: false);
            s.Do(Act.Summon, "Card Trooper").AttackPos().EndTurn();
            if (foe) s.Do(Act.Summon, "Neo the Magic Swordsman").AttackPos();
            s.EndTurn();
            s.PassAll(); s.Do(Act.ToBattle).PassAll();
            if (s.Has(Ask.Battle)) s.Do(Act.ToMain2);
            s.PassAll();
            check(s.D.Phase == Phase.Main2 && s.Has(Ask.Main), $"not at Main Phase 2 ({s.D.Phase} {s.D.Pending})");
            check(s.D.Pending!.Options.Any(o => o.Act == Act.Activate && o.Card?.Name == "Card Trooper"), "Card Trooper not offered: the test missed its case");
            check(s.SeerBlind() == null, $"replay differs: {s.SeerBlind()}");
            var ai = Ai.ForLevel(0, seed, 7);
            var used = new List<string>();
            s.D.OnEvent += e => { if (e.Kind == EvKind.Activated && e.Card?.Name == "Card Trooper") used.Add($"{s.D.Phase}"); };
            int turn = s.D.Turn;
            for (int i = 0; i < 100 && !s.D.Over && s.D.Turn == turn && s.D.Pending is { } pp; i++)
                if (pp.Player == 0) s.D.Submit(ai.Decide(s.D)); else s.Pass();
            check(used.Count == 0, $"seed {seed}: Card Trooper activated in {string.Join(",", used)}");
        });
        // 2.5.2 review: Classic+ Normal Summoned an Ojama and fused Ojama King while holding Ojama Delta Hurricane!!.
        foreach (ulong seed in new ulong[] { 1, 20 })
        T($"CPU Plus seed {seed}: holds the Ojamas for Ojama Delta Hurricane!!", () =>
        {
            var s = new Sc(new[] { "Gemini Elf", Filler, Filler, Filler, Filler, Filler },
                new[] { "Polymerization", "Ojama Yellow", "Ojama Green", "Ojama Black", "Ojama Delta Hurricane!!", Filler }, classic: false, extra1: new[] { "Ojama King" });
            s.Do(Act.Summon, "Gemini Elf").AttackPos().EndTurn();
            CpuTurnAll(s, new Ai(1, seed, Brain.Plus));
            check(s.Mon(1, "Ojama King") == null, $"seed {seed}: fused Ojama King ({string.Join(",", s.D.P(1).MonstersOnField)})");
        });

        // 2.5.2 review: Classic+ paid half its LP for Cybernetic Fusion Support with no Fusion to make.
        foreach (ulong seed in new ulong[] { 1, 20 })
        T($"CPU Plus seed {seed}: no Cybernetic Fusion Support without a Fusion spell", () =>
        {
            var s = new Sc(new[] { Filler, Filler, Filler, Filler, Filler, Filler },
                new[] { "Cybernetic Fusion Support", "Flame Manipulator", "Masaki the Legendary Swordsman", Filler, Filler, Filler }, classic: false, extra1: new[] { "Flame Swordsman" });
            s.EndTurn();
            CpuTurnAll(s, new Ai(1, seed, Brain.Plus));
            check(s.D.P(1).Lp == 8000, $"seed {seed}: paid {8000 - s.D.P(1).Lp} LP");
        });

        // 2.5.2 review: the CPU set up Cyber Shadow Gardna in Defense Position, where it takes the attacker's DEF and loses;
        // in Attack Position it takes the attacker's ATK and trades.
        foreach (var brain in new[] { Brain.Plus, Brain.Seer })
        foreach (ulong seed in new ulong[] { 1, 20 })
        T($"CPU {brain} seed {seed}: Cyber Shadow Gardna in Attack Position", () =>
        {
            var s = new Sc(new[] { "Neo the Magic Swordsman", Filler, Filler, Filler, Filler, Filler },
                new[] { "Cyber Shadow Gardna", Filler, Filler, Filler, Filler, Filler }, classic: false);
            s.EndTurn();
            s.D.Submit(new Command(1, new[] { s.D.Pending!.Options.FindIndex(o => o.Act == Act.SetSpell && o.Card?.Name == "Cyber Shadow Gardna") }));
            s.EndTurn();
            var ai = brain == Brain.Seer ? Ai.ForLevel(1, seed, 7) : new Ai(1, seed, brain);
            var g = s.D.P(1).FieldCards.First(c => c.Name == "Cyber Shadow Gardna");
            s.Do(Act.Summon, "Neo the Magic Swordsman");
            for (int i = 0; i < 50 && s.D.Pending is { } pp && g.Loc != Loc.Monster && (pp.Player == 1 || pp.Kind == Ask.Respond); i++)
                if (pp.Player == 1) s.D.Submit(ai.Decide(s.D)); else s.Pass();
            if (g.Loc != Loc.Monster) { s.AttackPos(); for (int i = 0; i < 50 && s.D.Pending is { } pp && g.Loc != Loc.Monster && (pp.Player == 1 || pp.Kind == Ask.Respond); i++) if (pp.Player == 1) s.D.Submit(ai.Decide(s.D)); else s.Pass(); }
            check(g.Loc == Loc.Monster, $"{brain}/{seed}: Gardna not activated (at {g.Loc}): the test missed its case");
            check(g.Loc != Loc.Monster || !g.Defense, $"{brain}/{seed}: Gardna in Defense Position");
        });

        // 2.5.2 review: the ATK-boost guard also blocked Knight of Twin Swords' roll in Main Phase 2, where its "Special Summon
        // 1 monster from your hand" still pays.
        T("CPU Plus: Knight of Twin Swords rolls in Main Phase 2", () =>
        {
            var s = new Sc(new[] { "Knight of Twin Swords", Filler, Filler, Filler, Filler, Filler }, new[] { Filler, Filler, Filler, Filler, Filler, Filler }, classic: false);
            s.Do(Act.Summon, "Knight of Twin Swords").AttackPos().PassAll();
            s.EndTurn().EndTurn();
            s.PassAll(); if (s.D.Pending!.Options.Any(o => o.Act == Act.ToBattle)) s.Do(Act.ToBattle).PassAll();
            if (s.Has(Ask.Battle)) s.Do(Act.ToMain2);
            s.PassAll();
            check(s.D.Phase == Phase.Main2 && s.D.Pending!.Options.Any(o => o.Act == Act.Activate && o.Card?.Name == "Knight of Twin Swords"), $"roll not offered in Main 2 ({s.D.Phase}): the test missed its case");
            var ai = new Ai(0, 1, Brain.Plus);
            bool rolled = false;
            s.D.OnEvent += e => { if (e.Kind == EvKind.Activated && e.Card?.Name == "Knight of Twin Swords" && s.D.Phase == Phase.Main2) rolled = true; };
            int turn = s.D.Turn;
            for (int i = 0; i < 100 && !s.D.Over && s.D.Turn == turn && s.D.Pending is { } pp; i++)
                if (pp.Player == 0) s.D.Submit(ai.Decide(s.D)); else s.Pass();
            check(rolled, "Knight of Twin Swords never rolled in Main Phase 2");
        });

        void CpuTurnAll(Sc s, Ai ai) { int t = s.D.Turn; for (int i = 0; i < 300 && !s.D.Over && s.D.Turn == t && (s.D.Pending is { Player: 1 } || s.Has(Ask.Respond)); i++) if (s.D.Pending!.Player == 1) s.D.Submit(ai.Decide(s.D)); else s.Pass(); }

        // 2026-12-06 review of the Crossout fix: boards where the "clear their last monster" rule must stay quiet.
        void CpuTurn(Sc s, Ai ai) { int t = s.D.Turn; for (int i = 0; i < 200 && s.D.Turn == t && (s.D.Pending is { Player: 1 } || s.Has(Ask.Respond)); i++) if (s.D.Pending!.Player == 1) s.D.Submit(ai.Decide(s.D)); else s.Pass(); }
        foreach (var brain in new[] { Brain.Classic, Brain.Plus, Brain.Seer })
        foreach (ulong seed in new ulong[] { 1, 20 })
        foreach (var rm in new[] { "Mystical Space Typhoon", "De-Spell", "Nobleman of Extermination" })
        T($"CPU {brain} seed {seed}: {rm} never destroys its own set Mirror Force to clear a lone set monster", () =>
        {
            var s = new Sc(new[] { "Gemini Elf", Filler, Filler, Filler, Filler, Filler }, new[] { "Mirror Force", rm, "Neo the Magic Swordsman", Filler, Filler, Filler }, classic: false);
            s.EndTurn();
            s.Do(Act.SetSpell, "Mirror Force").EndTurn();
            s.Do(Act.Set, "Gemini Elf").EndTurn();
            var ai = brain == Brain.Seer ? Ai.ForLevel(1, seed, 7) : new Ai(1, seed, brain);
            check(s.SeerBlind() == null, $"replay differs: {s.SeerBlind()}");
            check(s.D.Pending!.Options.Any(o => o.Act == Act.Activate && o.Card?.Name == rm), $"{rm} was never offered: the test missed its case");
            CpuTurn(s, ai);
            check(s.D.P(1).SpellsOnField.Any(c => c.Name == "Mirror Force"), $"{brain}: own Mirror Force gone ({string.Join(",", s.D.P(1).Grave.Select(g => g.Name))})");
        });

        foreach (var brain in new[] { Brain.Classic, Brain.Plus })
        foreach (ulong seed in new ulong[] { 1, 20 })
        T($"CPU {brain} seed {seed}: Tribute to The Doomed does not discard its only attacker", () =>
        {
            var s = new Sc(new[] { "Gemini Elf", Filler, Filler, Filler, Filler, Filler }, new[] { "Tribute to The Doomed", "Neo the Magic Swordsman", "Mirror Force", "Mirror Force", "Mirror Force", "Mirror Force" }, classic: false);
            s.Do(Act.Set, "Gemini Elf").EndTurn();
            CpuTurn(s, new Ai(1, seed, brain));
            check(!s.D.P(1).Grave.Any(g => g.Name == "Neo the Magic Swordsman"), $"{brain}: discarded Neo");
        });

        foreach (var brain in new[] { Brain.Classic, Brain.Plus, Brain.Seer })
        T($"CPU {brain}: Nobleman of Crossout is not spent when only walls are in hand (no attack follows)", () =>
        {
            var s = new Sc(new[] { "Gemini Elf", Filler, Filler, Filler, Filler, Filler }, new[] { "Nobleman of Crossout", Filler, Filler, Filler, Filler, Filler }, classic: false);
            s.Do(Act.Set, "Gemini Elf").EndTurn();
            var ai = brain == Brain.Seer ? Ai.ForLevel(1, 1, 7) : new Ai(1, 1, brain);
            check(s.SeerBlind() == null, $"replay differs: {s.SeerBlind()}");
            int lp = s.D.P(0).Lp;
            CpuTurn(s, ai);
            bool used = s.D.P(1).Grave.Any(g => g.Name == "Nobleman of Crossout");
            check(!used || s.D.P(0).Lp < lp, $"{brain}: Crossout spent with no attack after it");
        });

        foreach (var brain in new[] { Brain.Classic, Brain.Plus, Brain.Seer })
        T($"CPU {brain}: Fissure kept when its attacker already beats their lone weak monster", () =>
        {
            var s = new Sc(new[] { "Mystical Elf", Filler, Filler, Filler, Filler, Filler }, new[] { "Fissure", "Neo the Magic Swordsman", "Mirror Force", "Mirror Force", "Mirror Force", "Mirror Force" }, classic: false);
            s.Do(Act.Summon, "Mystical Elf").PassAll().EndTurn();
            var ai = brain == Brain.Seer ? Ai.ForLevel(1, 1, 7) : new Ai(1, 1, brain);
            check(s.SeerBlind() == null, $"replay differs: {s.SeerBlind()}");
            CpuTurn(s, ai);
            check(s.D.P(1).Hand.Any(h => h.Name == "Fissure"), $"{brain}: Fissure spent on an 800 ATK monster Neo beats");
        });

        foreach (var brain in new[] { Brain.Classic, Brain.Plus, Brain.Seer })
        T($"CPU {brain}: no Trap Hole chained onto its own Spellbinding Circle on the summoned monster, and the chain leaves neither card behind", () =>
        {
            // playtest 2026-12-03: Circle on the summon, Trap Hole chained on the same monster
            var s = new Sc(new[] { "Gemini Elf", Filler, Filler, Filler, Filler, Filler }, new[] { "Spellbinding Circle", "Trap Hole" }, classic: false);
            s.EndTurn();
            s.Do(Act.SetSpell, "Spellbinding Circle").Do(Act.SetSpell, "Trap Hole").EndTurn();
            s.Do(Act.Summon, "Gemini Elf").Respond("Spellbinding Circle").Pick("Gemini Elf");
            var ai = brain == Brain.Seer ? Ai.ForLevel(1, 1, 7) : new Ai(1, 1, brain);
            var pick = s.D.Pending!.Options[ai.Decide(s.D).Picks[0]];
            check(pick.Act == Act.Pass, $"chained {pick}");
            s.Respond("Trap Hole").PassAll();   // forced: the chain still cleans up
            check(s.D.P(1).FieldCards.Count() == 0 && s.D.P(1).Grave.Count(g => g.Name is "Spellbinding Circle" or "Trap Hole") == 2, $"left on the field: {string.Join(",", s.D.P(1).FieldCards.Select(f => f.Name))}");
        });

        foreach (var brain in new[] { Brain.Classic, Brain.Plus, Brain.Seer })
        T($"CPU {brain}: no Trap under its own Royal Decree (it would only negate itself)", () =>
        {
            // user 2026-12-05: the CPU's own Royal Decree / Imperial Order negated the Traps / Spells it played next
            var s = new Sc(new[] { "Gemini Elf", "Vorse Raider", Filler, Filler, Filler, Filler }, new[] { "Royal Decree", "Sakuretsu Armor" }, classic: false);
            s.EndTurn();
            s.Do(Act.SetSpell, "Royal Decree").Do(Act.SetSpell, "Sakuretsu Armor").EndTurn();
            s.Do(Act.Summon, "Gemini Elf").Respond("Royal Decree").PassAll();
            s.EndTurn(); s.EndTurn();
            var ai = brain == Brain.Seer ? Ai.ForLevel(1, 1, 7) : new Ai(1, 1, brain);
            check(s.SeerBlind() == null, $"replay differs: {s.SeerBlind()}");
            s.Do(Act.ToBattle).PassAll().Do(Act.Attack, "Gemini Elf", "direct");
            bool offered = false;
            while (s.D.Pending is { Player: 1 } || s.Has(Ask.Respond)) { offered |= s.D.Pending!.Options.Any(o => o.Act == Act.Activate && o.Card?.Name == "Sakuretsu Armor"); if (s.D.Pending!.Player == 1) s.D.Submit(ai.Decide(s.D)); else s.Pass(); }
            check(offered, "Sakuretsu Armor was never offered: the test missed its case");
            check(s.D.P(1).FieldCards.Any(c => c.Name == "Sakuretsu Armor" && !c.FaceUp), "Sakuretsu Armor was activated under Royal Decree");
        });

        foreach (var brain in new[] { Brain.Classic, Brain.Plus, Brain.Seer })
        T($"CPU {brain}: chains Dust Tornado onto an activating Royal Decree", () =>
        {
            // 2026-12-05: Duel.Negated counted the Decree while its own activation was still on the chain, so Ai.SelfNegated
            // read Dust Tornado as negated and every brain passed
            var s = new Sc(new[] { "Royal Decree", Filler, Filler, Filler, Filler, Filler }, new[] { "Dust Tornado", Filler, Filler, Filler, Filler, Filler }, classic: false);
            s.Do(Act.SetSpell, "Royal Decree").EndTurn();
            s.Do(Act.SetSpell, "Dust Tornado").EndTurn();
            var ai = brain == Brain.Seer ? Ai.ForLevel(1, 1, 7) : new Ai(1, 1, brain);
            check(s.SeerBlind() == null, $"replay differs: {s.SeerBlind()}");
            s.Do(Act.Activate, "Royal Decree");
            check(s.Has(Ask.Respond) && s.D.Pending!.Options.Any(o => o.Card?.Name == "Dust Tornado"), "Dust Tornado was never offered: the test missed its case");
            for (int i = 0; i < 50 && (s.D.Pending is { Player: 1 } || s.Has(Ask.Respond)); i++)
                if (s.D.Pending!.Player == 1) s.D.Submit(ai.Decide(s.D)); else s.Pass();
            check(s.D.P(0).Grave.Any(c => c.Name == "Royal Decree"), $"Royal Decree left alone: {string.Join(",", s.D.P(1).FieldCards.Select(f => f.Name + (f.FaceUp ? "" : "(set)")))}");
        });

        foreach (var brain in new[] { Brain.Classic, Brain.Plus, Brain.Seer })
        T($"CPU {brain}: no Spell from hand under its own Imperial Order", () =>
        {
            var s = new Sc(new[] { "Gemini Elf", Filler, Filler, Filler, Filler, Filler }, new[] { "Imperial Order", "Pot of Greed", Filler, Filler, Filler, "Dark Hole" }, classic: false);
            s.EndTurn();
            s.Do(Act.SetSpell, "Imperial Order").EndTurn();
            s.Do(Act.Summon, "Gemini Elf").Respond("Imperial Order").PassAll();
            s.EndTurn();
            var ai = brain == Brain.Seer ? Ai.ForLevel(1, 1, 7) : new Ai(1, 1, brain);
            var log = new List<string>();
            s.D.OnEvent += e => { if (e.Kind == EvKind.Activated && e.Player == 1 && e.Card?.Data.IsSpell == true) log.Add(e.Card.Name); };
            bool offered = false;
            for (int i = 0; i < 200 && (s.D.Pending is { Player: 1 } || s.Has(Ask.Respond)); i++)
            {
                offered |= s.D.Pending!.Options.Any(o => o.Act == Act.Activate && o.Card?.Name == "Pot of Greed");
                if (s.D.Pending!.Player == 1) s.D.Submit(ai.Decide(s.D)); else s.Pass();
            }
            check(offered, "Pot of Greed was never offered: the test missed its case");
            check(log.Count == 0, $"activated under Imperial Order: {string.Join(",", log)}");
        });

        foreach (var brain in new[] { Brain.Classic, Brain.Plus, Brain.Seer })
        foreach (bool second in new[] { false, true })
        T($"CPU {brain}: Mirror Force after its own Spellbinding Circle on the attacker only when it hits another monster ({(second ? "two" : "one")} attacker(s))", () =>
        {
            // 2026-12-03: Seer bound a lone attacker and then Mirror Forced it too
            var s = new Sc(new[] { "Gemini Elf", "Vorse Raider", Filler, Filler, Filler, Filler }, new[] { "Spellbinding Circle", "Mirror Force" }, classic: false);
            s.Do(Act.Summon, "Gemini Elf").PassAll(); if (second) Put(s, 0, "Vorse Raider");
            s.EndTurn();
            s.Do(Act.SetSpell, "Spellbinding Circle").Do(Act.SetSpell, "Mirror Force").EndTurn();
            s.Do(Act.ToBattle).PassAll().Do(Act.Attack, "Gemini Elf", "direct");
            while (s.Has(Ask.Respond) && !s.D.Pending!.Options.Any(o => o.Card?.Name == "Spellbinding Circle")) s.Pass();
            s.Respond("Spellbinding Circle").Pick("Gemini Elf");
            var ai = brain == Brain.Seer ? Ai.ForLevel(1, 1, 7) : new Ai(1, 1, brain);
            var pick = s.D.Pending!.Options[ai.Decide(s.D).Picks[0]];
            if (!second) check(pick.Act == Act.Pass, $"chained {pick}");
            else check(pick.Card?.Name == "Mirror Force", $"Vorse Raider still free, yet {pick}");
        });

        foreach (var brain in new[] { Brain.Classic, Brain.Plus, Brain.Seer })
        foreach (var kill in new[] { "Mirror Force", "Sakuretsu Armor" })
        foreach (bool second in new[] { false, true })
        T($"CPU {brain}: {kill} on the attack, Spellbinding Circle (earlier zone) kept Set ({(second ? "two" : "one")} monster(s))", () =>
        {
            // user 2026-12-03: Mirror Force clears the attackers and the Circle stays for another turn
            var s = new Sc(new[] { "Gemini Elf", "Vorse Raider", Filler, Filler, Filler, Filler }, new[] { "Spellbinding Circle", kill }, classic: false);
            s.Do(Act.Summon, "Gemini Elf").PassAll(); if (second) Put(s, 0, "Vorse Raider");
            s.EndTurn();
            s.Do(Act.SetSpell, "Spellbinding Circle").Do(Act.SetSpell, kill).EndTurn();
            s.Do(Act.ToBattle).PassAll().Do(Act.Attack, "Gemini Elf", "direct");
            var ai = brain == Brain.Seer ? Ai.ForLevel(1, 1, 7) : new Ai(1, 1, brain);
            var pick = s.D.Pending!.Options[ai.Decide(s.D).Picks[0]];
            check(pick.Card?.Name == kill, $"opened with {pick}");
        });

        foreach (var brain in new[] { Brain.Classic, Brain.Plus, Brain.Seer })
        foreach (var kill in new[] { "Mirror Force", "Sakuretsu Armor" })
        T($"CPU {brain}: no {kill} into a monster unaffected by Traps (Elemental HERO Wildheart)", () =>
        {
            // 2026-12-03 matrix: Plus and Seer threw Sakuretsu Armor / Mirror Force into Wildheart for nothing
            var s = new Sc(new[] { "Elemental HERO Wildheart", Filler, Filler, Filler, Filler, Filler }, new[] { "Spellbinding Circle", kill }, classic: false);
            Put(s, 0, "Elemental HERO Wildheart");
            s.EndTurn();
            s.Do(Act.SetSpell, "Spellbinding Circle").Do(Act.SetSpell, kill).EndTurn();
            s.Do(Act.ToBattle).PassAll().Do(Act.Attack, "Elemental HERO Wildheart", "direct");
            // 2026-12-17: a targeting Trap (Sakuretsu Armor) isn't even offered vs a monster it can't target (Targetable): no window.
            if (s.D.Pending is not { Player: 1, Kind: Ask.Respond }) { check(kill == "Sakuretsu Armor", $"no response window for {kill}"); return; }
            foreach (ulong seed in new ulong[] { 1, 20 })
            {
                var ai = brain == Brain.Seer ? Ai.ForLevel(1, seed, 7) : new Ai(1, seed, brain);
                var pick = s.D.Pending!.Options[ai.Decide(s.D).Picks[0]];
                check(pick.Act == Act.Pass, $"seed {seed}: used {pick}");
            }
        });
        foreach (var brain in new[] { Brain.Classic, Brain.Plus, Brain.Seer })
        T($"CPU {brain}: after Sakuretsu Armor takes the attacker, Spellbinding Circle waits for the next attack", () =>
        {
            // 2026-12-03 matrix: the dead attacker still counted as "attacking", and Circle bound the other monster early
            var s = new Sc(new[] { "Gemini Elf", "Vorse Raider", Filler, Filler, Filler, Filler }, new[] { "Spellbinding Circle", "Sakuretsu Armor" }, classic: false);
            Put(s, 0, "Gemini Elf"); Put(s, 0, "Vorse Raider");
            s.EndTurn();
            s.Do(Act.SetSpell, "Spellbinding Circle").Do(Act.SetSpell, "Sakuretsu Armor").EndTurn();
            s.Do(Act.ToBattle).PassAll().Do(Act.Attack, "Gemini Elf", "direct");
            var ai = brain == Brain.Seer ? Ai.ForLevel(1, 1, 7) : new Ai(1, 1, brain);
            while (s.D.Pending is { Player: 1 } || s.Has(Ask.Respond)) { if (s.D.Pending!.Player == 1) s.D.Submit(ai.Decide(s.D)); else s.Pass(); }
            var circle = s.D.P(1).Spells.First(x => x?.Name == "Spellbinding Circle")!;
            check(!circle.FaceUp, "Circle used before Vorse Raider attacked");
            s.Do(Act.Attack, "Vorse Raider", "direct");
            while (s.D.Pending is { Player: 1 } || s.Has(Ask.Respond)) { if (s.D.Pending!.Player == 1) s.D.Submit(ai.Decide(s.D)); else s.Pass(); }
            check(circle.FaceUp && circle.Var("target") == s.Mon(0, "Vorse Raider")!.Uid + 1, "Circle not used on Vorse Raider's attack");
        });

        foreach (var brain in new[] { Brain.Classic, Brain.Plus, Brain.Seer })
        foreach (var (other, lp, ownElf) in new[] { ("Ring of Destruction", 1800, false), ("Destruction Ring", 8000, true), ("Call Of The Haunted", 8000, false) })
        T($"CPU {brain}: Spellbinding Circle, not {other}, against the attack (the swap honours the other card's own rules)", () =>
        {
            // 2026-12-03 review: the "destroy card before lock" swap fired Ring of Destruction at 1800 LP (lost the duel)
            // and Destruction Ring on its own monster
            var s = new Sc(new[] { "Gemini Elf", Filler, Filler, Filler, Filler, Filler }, new[] { "Spellbinding Circle", other, Filler }, classic: false);
            s.Do(Act.Summon, "Gemini Elf").PassAll();
            s.EndTurn();
            // Seer / Judge rebuild the duel from setup + commands (Duel.Replay): LP via the setup, the monster by a real summon
            s.D.Setup.Lp = new[] { 8000, lp }; s.D.P(1).Lp = lp;
            if (ownElf) s.Do(Act.Summon, Filler).AttackPos().PassAll();
            s.Do(Act.SetSpell, "Spellbinding Circle").Do(Act.SetSpell, other).EndTurn();
            s.Do(Act.ToBattle).PassAll().Do(Act.Attack, "Gemini Elf", ownElf ? Filler : "direct");
            var ai = brain == Brain.Seer ? Ai.ForLevel(1, 1, 7) : new Ai(1, 1, brain);
            var pick = s.D.Pending!.Options[ai.Decide(s.D).Picks[0]];
            check(pick.Card?.Name != other, $"{brain} opened with {pick}");
        });

        // 2026-12-03 review: Torrential Tribute fired whenever the player had a monster, wiping the CPU's own stronger
        // board to kill one summoned monster. It fires when the player loses more than the CPU does. Real summons only
        // (Seer / Judge rebuild the duel from setup + commands).
        foreach (var brain in new[] { Brain.Classic, Brain.Plus, Brain.Seer })
        foreach (var (mine, theirs, summon, sets, lp, used) in new[]
        {
            (new[] { "La Jinn the Mystical Genie of the Lamp", "Vorse Raider" }, new string[0], "Gemini Elf", new string[0], 8000, 0),   // 2 of ours for 1 of theirs
            (new string[0], new string[0], "Gemini Elf", new string[0], 8000, 1),                                                          // nothing of ours goes
            (new[] { "Kuriboh" }, new[] { "Vorse Raider" }, "Gemini Elf", new string[0], 8000, 1),                                         // a 300 for their 1900s
            (new string[0], new string[0], "Elemental HERO Wildheart", new string[0], 8000, 0),          // unaffected by Traps: nothing of theirs goes
            (new string[0], new string[0], "Gemini Elf", new[] { "Trap Hole" }, 8000, 1),                // one card for one monster, not Trap Hole + Torrential
            (new[] { "La Jinn the Mystical Genie of the Lamp", "Vorse Raider" }, new string[0], "Gemini Elf", new string[0], 100, 1),   // 1900 into La Jinn kills at 100 LP
        })
        T($"CPU {brain}: {used} card(s) used on the {summon} summon (CPU {lp} LP: {string.Join("+", mine.Concat(sets).Prepend("Torrential Tribute"))}; player: {string.Join("+", theirs)})", () =>
        {
            var s = new Sc(new[] { summon }.Concat(theirs).Concat(Enumerable.Repeat(Filler, 5)).ToArray(),
                           sets.Append("Torrential Tribute").Concat(mine).Concat(Enumerable.Repeat(Filler, 5)).ToArray(), classic: false);
            foreach (var t in theirs) s.Do(Act.Summon, t).AttackPos().PassAll();
            s.EndTurn();
            s.D.Setup.Lp = new[] { 8000, lp }; s.D.P(1).Lp = lp;   // Seer / Judge rebuild LP from the setup
            foreach (var t in sets) s.Do(Act.SetSpell, t);           // zone order: these left of Torrential
            s.Do(Act.SetSpell, "Torrential Tribute");
            for (int i = 0; i < mine.Length; i++)
            {
                if (i > 0) { s.EndTurn(); s.EndTurn(); }
                s.Do(Act.Summon, mine[i]).AttackPos().PassAll();
            }
            s.EndTurn();
            s.Do(Act.Summon, summon);
            var ai = brain == Brain.Seer ? Ai.ForLevel(1, 1, 7) : new Ai(1, 1, brain);
            while (s.D.Pending is { Player: 1 } || s.Has(Ask.Respond)) { if (s.D.Pending!.Player == 1) s.D.Submit(ai.Decide(s.D)); else s.Pass(); }
            var spent = s.D.P(1).Grave.Where(g => g.Data.IsTrap).Select(g => g.Name).ToList();
            check(spent.Count == used, $"{brain} used [{string.Join(",", spent)}]; CPU monsters left: {string.Join(",", s.D.P(1).MonstersOnField.Select(m => m.Name))}");
        });

        // Strategy the learned board value has to get right (user, 2026-10-30): positions and holding a trap.
        void CpuAnswers(Sc s, Ai ai) { while (s.D.Pending is { Player: 1 } || s.Has(Ask.Respond)) { if (s.D.Pending!.Player == 1) s.D.Submit(ai.Decide(s.D)); else s.Pass(); } }
        foreach (int level in new[] { 1, 5, 7 })
        foreach (ulong seed in new ulong[] { 1, 20, 37 })
        T($"CPU level {level} seed {seed}: Reinforcements stays Set when its only face-up target is the attacker", () =>
        {
            // user 2026-11-21: the rival boosted the player's monster
            var s = new Sc(new[] { "Battle Ox" }, new[] { "Reinforcements", "Celtic Guardian" });
            s.Do(Act.Summon, "Battle Ox").PassAll().EndTurn();
            s.Do(Act.Set, "Celtic Guardian").Do(Act.SetSpell, "Reinforcements").EndTurn();
            var ai = Ai.ForLevel(1, seed, level);
            s.Do(Act.ToBattle); CpuAnswers(s, ai);
            s.Do(Act.Attack, "Battle Ox", "Celtic Guardian"); CpuAnswers(s, ai);
            var ox = s.D.P(0).MonstersOnField.First(m => m.Name == "Battle Ox");
            check(s.D.Atk(ox) == 1700, $"Battle Ox at {s.D.Atk(ox)} ATK");
        });
        foreach (ulong seed in new ulong[] { 1, 20, 37 })
        T($"CPU seed {seed}: Reinforcements goes on the monster being attacked, not the CPU's best", () =>
        {
            var s = new Sc(new[] { Filler, Filler, Filler, Filler, Filler, Filler, "Battle Ox" }, new[] { "Reinforcements", "Celtic Guardian", "Gaia The Fierce Knight" });
            Put(s, 0, "Battle Ox"); Put(s, 1, "Celtic Guardian"); Put(s, 1, "Gaia The Fierce Knight");
            s.EndTurn();
            s.Do(Act.SetSpell, "Reinforcements").EndTurn();
            var ai = new Ai(1, seed, Brain.Plus);
            s.Do(Act.ToBattle); CpuAnswers(s, ai);
            s.Do(Act.Attack, "Battle Ox", "Celtic Guardian"); CpuAnswers(s, ai);
            var gaia = s.D.P(1).MonstersOnField.First(m => m.Name == "Gaia The Fierce Knight");
            check(s.D.P(1).Grave.Any(c => c.Name == "Reinforcements") && s.D.Atk(gaia) == 2300, $"Gaia at {s.D.Atk(gaia)} ATK");
        });
        foreach (ulong seed in new ulong[] { 1, 20, 37 })
        T($"CPU seed {seed}: Snake Fang lets its attacker through the wall it attacks", () =>
        {
            var s = new Sc(new[] { "Giant Soldier of Stone", "Gaia The Fierce Knight" }, new[] { "Snake Fang", "Battle Ox" });
            var wall = Put(s, 0, "Giant Soldier of Stone"); wall.Defense = true;
            Put(s, 0, "Gaia The Fierce Knight"); Put(s, 1, "Battle Ox");
            s.EndTurn();
            s.Do(Act.SetSpell, "Snake Fang").EndTurn().EndTurn();
            var ai = new Ai(1, seed, Brain.Plus);
            s.Do(Act.ToBattle);
            while (s.Has(Ask.Respond)) { if (s.D.Pending!.Player == 1) s.D.Submit(ai.Decide(s.D)); else s.Pass(); }
            check(s.D.P(1).Spells.Any(c => c?.Name == "Snake Fang" && !c.FaceUp), "Snake Fang went off before any attack");
            s.Do(Act.Attack, "Battle Ox", "Giant Soldier of Stone"); CpuAnswers(s, ai);
            var gaia = s.D.P(0).MonstersOnField.First(m => m.Name == "Gaia The Fierce Knight");
            check(s.D.P(0).Grave.Any(c => c.Name == "Giant Soldier of Stone") && s.D.Def(gaia) == 2100, $"wall {wall.Loc}, Gaia DEF {s.D.Def(gaia)}");
        });
        foreach (int level in new[] { 1, 3, 5, 7 })
        foreach (ulong seed in new ulong[] { 3, 41 })
        {
            // Real plays only: the CPU's look-ahead rebuilds the duel from its log, which Put bypasses.
            T($"CPU level {level} seed {seed}: an 800/2000 monster facing a 1700 attacker goes in Defense", () =>
            {
                var s = new Sc(new[] { "Battle Ox" }, new string[0]);
                s.Do(Act.Summon, "Battle Ox").PassAll().EndTurn();
                var ai = Ai.ForLevel(1, seed, level);
                while (!s.D.Over && s.D.TurnPlayer == 1 && s.D.Pending!.Player == 1 && !s.D.P(1).MonstersOnField.Any()) s.D.Submit(ai.Decide(s.D));
                var elf = s.D.P(1).MonstersOnField.FirstOrDefault();
                check(elf != null && elf.Defense, $"CPU monster: {(elf == null ? "none" : elf.Defense ? "Defense" : "Attack")}");
            });

            T($"CPU level {level} seed {seed}: Mirror Force waits out a lone 300-ATK attacker, fires on three", () =>
            {
                var s = new Sc(new[] { "Kuriboh", "Battle Ox", "La Jinn the Mystical Genie of the Lamp" }, new[] { "Mirror Force" });
                s.Do(Act.Summon, "Kuriboh").PassAll().EndTurn();
                s.Do(Act.SetSpell, "Mirror Force").EndTurn();
                var ai = Ai.ForLevel(1, seed, level);
                s.Do(Act.ToBattle); CpuAnswers(s, ai);
                s.Do(Act.Attack, "Kuriboh", "direct"); CpuAnswers(s, ai);
                bool held = s.D.P(1).Spells.Any(c => c?.Name == "Mirror Force");
                check(held && s.D.P(1).Lp == 7700, $"lone Kuriboh: Mirror Force {(held ? "held" : "used")}, CPU LP {s.D.P(1).Lp}");
                s.Do(Act.ToMain2); CpuAnswers(s, ai);
                s.Do(Act.Summon, "Battle Ox"); CpuAnswers(s, ai);
                s.EndTurn();
                s.EndTurn();
                s.Do(Act.Summon, "La Jinn the Mystical Genie of the Lamp"); CpuAnswers(s, ai);
                s.Do(Act.ToBattle); CpuAnswers(s, ai);
                s.Do(Act.Attack, "Battle Ox", "direct"); CpuAnswers(s, ai);
                held = s.D.P(1).Spells.Any(c => c?.Name == "Mirror Force");
                check(!held && !s.D.P(0).MonstersOnField.Any(), $"three attackers: Mirror Force {(held ? "still held" : "used")}, {s.D.P(0).MonstersOnField.Count()} left");
            });
        }

        T("Legendary Fisherman alone with Umi: the rival attacks directly", () =>
        {
            var s = new Sc(new[] { Filler, Filler, Filler, Filler, Filler, Filler, "Battle Ox" }, new[] { "Umi", "The Legendary Fisherman" });
            Put(s, 0, "Battle Ox"); s.EndTurn();
            Put(s, 1, "The Legendary Fisherman"); var umi = s.D.P(1).Deck.Concat(s.D.P(1).Hand).First(c => c.Name == "Umi"); s.D.Place(umi, 1, Loc.Field); umi.FaceUp = true; s.EndTurn();
            s.Do(Act.ToBattle).PassAll();
            check(s.D.Pending!.Options.Any(o => o.Act == Act.Attack && o.Target == null), "no direct attack");
            check(!s.D.Pending!.Options.Any(o => o.Act == Act.Attack && o.Target != null), "Fisherman attackable");
        });

        T("Chimeratech Overdragon taken by Change of Heart attacks directly", () =>
        {
            var s = new Sc(new[] { Filler, Filler, Filler, Filler, Filler, Filler, "Change of Heart" }, new[] { Filler, Filler, Filler, Filler, Filler, Filler, "Chimeratech Overdragon" });
            var ch = s.D.P(1).Deck.Concat(s.D.P(1).Hand).Concat(s.D.P(1).Extra).First(c => c.Name == "Chimeratech Overdragon");
            s.D.P(1).Extra.Remove(ch); s.D.Place(ch, 1, Loc.Monster); ch.FaceUp = true; ch.Vars["matcount"] = 3; ch.Summoned = SummonKind.Fusion;
            s.EndTurn();
            s.Do(Act.ToBattle).PassAll().Do(Act.Attack, "Chimeratech Overdragon", "direct").PassAll(); s.EndTurn();
            s.Do(Act.Activate, "Change of Heart").Pick("Chimeratech Overdragon").PassAll();
            s.Do(Act.ToBattle).PassAll();
            check(s.D.Pending!.Options.Any(o => o.Act == Act.Attack && o.Card?.Name == "Chimeratech Overdragon" && o.Target == null), $"no direct attack: {s.D.Pending}");
        });

        T("Chimeratech Overdragon attacks directly after Change of Heart takes the only monster", () =>
        {
            var s = new Sc(new[] { Filler, Filler, Filler, Filler, Filler, Filler, "Change of Heart" }, new[] { Filler, Filler, Filler, Filler, Filler, Filler, "Battle Ox" }, extra0: new[] { "Chimeratech Overdragon" });
            var ch = s.D.P(0).Extra.First(); s.D.P(0).Extra.Remove(ch); s.D.Place(ch, 0, Loc.Monster); ch.FaceUp = true; ch.Vars["matcount"] = 3; ch.Summoned = SummonKind.Fusion;
            Put(s, 1, "Battle Ox");
            s.EndTurn(); s.EndTurn();
            s.Do(Act.Activate, "Change of Heart").Pick("Battle Ox").PassAll();
            s.Do(Act.ToBattle).PassAll();
            check(s.D.Pending!.Options.Any(o => o.Act == Act.Attack && o.Card?.Name == "Chimeratech Overdragon" && o.Target == null), $"no direct attack: {s.D.Pending}");
        });

        T("Overload Fusion Chimeratech taken by Change of Heart attacks directly", () =>
        {
            var s = new Sc(new[] { "Overload Fusion", "Cyber Dragon", "Cyber Dragon", "Cyber Dragon", Filler }, new[] { "Change of Heart" }, extra0: new[] { "Chimeratech Overdragon" });
            Put(s, 0, "Cyber Dragon"); Put(s, 0, "Cyber Dragon"); Put(s, 0, "Cyber Dragon");
            s.EndTurn(); s.EndTurn();
            s.Do(Act.Activate, "Overload Fusion").PassAll();
            while (s.D.Pending is { Kind: Ask.Pick } p && p.Options.Any(o => o.Card?.Name is "Chimeratech Overdragon" or "Cyber Dragon"))
                s.Pick(p.Options.First(o => o.Card != null).Card!.Name);
            s.AttackPos().PassAll();
            var ch = s.Mon(0, "Chimeratech Overdragon");
            check(ch != null && ch.Var("matcount") == 3, $"fused with 3 ({ch?.Var("matcount")}) {s.D.Pending}");
            s.EndTurn();
            s.Do(Act.Activate, "Change of Heart").Pick("Chimeratech Overdragon").PassAll();
            s.Do(Act.ToBattle).PassAll();
            check(s.D.Pending!.Options.Any(o => o.Act == Act.Attack && o.Card?.Name == "Chimeratech Overdragon" && o.Target == null), $"no direct attack: {s.D.Pending}");
        });

        // Review 2026-12-12: Plus/Seer activated Future Fusion with no Fusion its Deck could send the materials for (dead in a
        // zone all duel); Classic never activated it at all. Every brain: held with 0-1 Cyber Dragon, played with 3. With 1
        // Cyber Dragon + Protos only Chimeratech Overdragon could be shown, which sends Future Fusion and the CPU's field
        // away and is destroyed (official ruling): held too (second review).
        foreach (var brain in new[] { "classic", "plus", "seer" })
        foreach (ulong seed in new ulong[] { 1, 20 })
        foreach (int cds in new[] { 0, 1, 3 })
            T($"CPU {brain} s{seed} Future Fusion with {cds} Cyber Dragon in Deck", () =>
            {
                var cpu = new[] { "Future Fusion", Filler, Filler, Filler, Filler }.Concat(Enumerable.Repeat(Filler, 10)).Concat(Enumerable.Repeat("Cyber Dragon", cds)).Concat(new[] { "Proto-Cyber Dragon", "Proto-Cyber Dragon" }).ToArray();
                var s = new Sc(new[] { Filler }, cpu, classic: false, extra1: new[] { "Cyber End Dragon", "Cyber Twin Dragon", "Chimeratech Overdragon" });
                var ai = brain == "classic" ? new Ai(1, seed, Brain.Classic) : brain == "plus" ? new Ai(1, seed, Brain.Plus) : Ai.ForLevel(1, seed, 7);
                var ff = s.D.P(1).Hand.First(c => c.Name == "Future Fusion");
                s.EndTurn(); s.CpuPlays(ai);
                if (brain == "seer") check(s.SeerBlind() == null, $"Seer sees the live board: {s.SeerBlind()}");
                if (cds < 2) { check(ff.Loc == Loc.Hand, $"held with nothing to make (at {ff.Loc})"); return; }
                check(ff.Loc == Loc.Spell, $"activated with 3 Cyber Dragons (at {ff.Loc})");
                for (int t = 0; t < 2 && !s.D.Over; t++) { s.EndTurn(); s.CpuPlays(ai); }
                check(s.D.P(1).MonstersOnField.Any(c => c.Data.IsFusion), $"a Fusion Summoned by its 2nd Standby: {string.Join(",", s.D.P(1).MonstersOnField.Select(c => c.Name))}");
            });

        // Official ruling (2026-12-12, user): Overdragon Summoned by Future Fusion sends Future Fusion to the GY on arrival, and
        // Future Fusion leaving the field destroys it.
        T("Future Fusion Chimeratech: Overdragon sends Future Fusion away and is destroyed", () =>
        {
            var s = new Sc(new[] { "Future Fusion", Filler, Filler, Filler, Filler, "Cyber Dragon", "Cyber Dragon", "Cyber Dragon", "Cyber Dragon" }, new[] { "Change of Heart" }, extra0: new[] { "Chimeratech Overdragon" });
            s.Do(Act.Activate, "Future Fusion").PassAll(); s.EndTurn(); s.EndTurn();
            for (int g = 0; g < 10 && s.D.Pending is { Kind: Ask.Pick } p && p.Options.Any(o => o.Card?.Name is "Chimeratech Overdragon" or "Cyber Dragon"); g++)
                s.Pick(p.Options.First(o => o.Card != null).Card!.Name);
            int sent = s.D.P(0).Grave.Count(c => c.Name == "Cyber Dragon");
            check(sent >= 2, $"2+ Cyber Dragons sent ({sent}) {s.D.Pending}");
            s.EndTurn(); s.EndTurn();
            s.AttackPos().PassAll();
            var ch = s.D.P(0).Extra.Concat(s.D.P(0).Grave).Concat(s.D.P(0).MonstersOnField).First(c => c.Name == "Chimeratech Overdragon");
            var ff = s.D.P(0).Grave.Concat(s.D.P(0).FieldCards).First(c => c.Name == "Future Fusion");
            check(ff.Loc == Loc.Grave, $"Future Fusion sent by Overdragon (at {ff.Loc})");
            check(ch.Loc == Loc.Grave, $"Overdragon destroyed by Future Fusion leaving (at {ch.Loc}) {s.D.Pending}");
        });
        T("Future Fusion Chimeratech: your other cards go too, the opponent's stay", () =>
        {
            var s = new Sc(new[] { "Future Fusion", "Mystical Elf", "Mirror Force", Filler, Filler, Filler, Filler, Filler, Filler, "Cyber Dragon", "Cyber Dragon" }, new[] { "Battle Ox" }, extra0: new[] { "Chimeratech Overdragon" });
            s.Do(Act.Activate, "Future Fusion").PassAll().Do(Act.Summon, "Mystical Elf").PassAll().Do(Act.SetSpell, "Mirror Force").EndTurn();
            s.Do(Act.Summon, "Battle Ox").PassAll().EndTurn();
            for (int g = 0; g < 10 && s.D.Pending is { Kind: Ask.Pick } p && p.Options.Any(o => o.Card?.Name is "Chimeratech Overdragon" or "Cyber Dragon"); g++)
                s.Pick(p.Options.First(o => o.Card != null).Card!.Name);
            s.EndTurn(); s.EndTurn();
            s.AttackPos().PassAll();
            check(s.D.P(0).FieldCards.Count() == 0, $"your field empty: {string.Join(",", s.D.P(0).FieldCards.Select(c => c.Name))}");
            check(s.D.P(0).Grave.Any(c => c.Name == "Mirror Force") && s.D.P(0).Grave.Any(c => c.Name == "Mystical Elf"), "your Elf and Mirror Force in the GY");
            check(s.Mon(1, "Battle Ox") != null, "the opponent's Battle Ox stays");
        });
        // Second review 2026-12-12: MST on Future Fusion in the window right after its Fusion lands. Before, the link was made
        // after that window, so the Fusion stayed.
        T("Future Fusion: destroyed right after its Fusion Summon, the Fusion goes too", () =>
        {
            var s = new Sc(new[] { "Future Fusion", Filler, Filler, Filler, Filler, Filler, Filler, Filler, Filler, "Cyber Dragon", "Cyber Dragon" }, new[] { "Mystical Space Typhoon" }, extra0: new[] { "Cyber Twin Dragon" });
            s.Do(Act.Activate, "Future Fusion").PassAll().EndTurn();
            s.Do(Act.SetSpell, "Mystical Space Typhoon").EndTurn();
            for (int g = 0; g < 10 && s.D.Pending is { Kind: Ask.Pick } p && p.Options.Any(o => o.Card?.Name is "Cyber Twin Dragon" or "Cyber Dragon"); g++)
                s.Pick(p.Options.First(o => o.Card != null).Card!.Name);
            s.EndTurn(); s.EndTurn();
            if (s.Has(Ask.Position)) s.AttackPos();
            for (int g = 0; g < 10 && !(s.D.Pending is { Player: 1, Kind: Ask.Respond } r && r.Options.Any(o => o.Card?.Name == "Mystical Space Typhoon")); g++) s.Pass();
            check(s.D.Pending is { Player: 1, Kind: Ask.Respond }, $"MST offered after the Summon: {s.D.Pending}");
            s.Respond("Mystical Space Typhoon").Pick("Future Fusion").PassAll();
            var twin = s.D.P(0).Grave.Concat(s.D.P(0).MonstersOnField).FirstOrDefault(c => c.Name == "Cyber Twin Dragon");
            check(twin?.Loc == Loc.Grave, $"Cyber Twin Dragon destroyed with Future Fusion (at {twin?.Loc})");
        });

        T("Total Defense Shogun: Flip Summon goes to Defense; attacks from Defense with its ATK", () =>
        {
            var s = new Sc(new[] { "Total Defense Shogun" }, new[] { Filler, Filler, Filler, Filler, Filler, Filler, Filler });
            var sh = Put(s, 0, "Total Defense Shogun"); sh.FaceUp = false; sh.Defense = true; sh.SetTurn = -5;
            var elf = Put(s, 1, Filler); elf.Defense = true;
            s.EndTurn().EndTurn();
            s.Do(Act.FlipSummon, "Total Defense Shogun").PassAll();
            check(sh.Defense, "Shogun stayed in Attack Position after the Flip Summon");
            s.Do(Act.ToBattle).PassAll().Do(Act.Attack, "Total Defense Shogun", Filler).PassAll();
            check(elf.Loc == Loc.Monster, "1550 ATK destroyed a 2000 DEF monster (used its DEF)");
        });

        T("Red-Moon Baby destroyed in the same battle doesn't take the monster", () =>
        {
            var s = new Sc(new[] { "Red-Moon Baby" }, new[] { "Red-Moon Baby" });
            var a = Put(s, 0, "Red-Moon Baby"); Put(s, 1, "Red-Moon Baby");
            s.EndTurn().EndTurn();
            s.Do(Act.ToBattle).PassAll().Do(Act.Attack, "Red-Moon Baby", "Red-Moon Baby").PassAll();
            s.Do(Act.ToMain2); while (s.D.Pending is { Kind: Ask.YesNo or Ask.Respond }) s.D.Submit(new Command(s.D.Pending.Player, new[] { s.D.Pending.Options.Count - 1 }));
            check(!s.D.AllMonsters.Any(), string.Join(",", s.D.AllMonsters.Select(m => $"{m.Name}@{m.Controller}")));
        });

        T("Destruction Punch: a face-down Defense monster counts", () =>
        {
            var s = new Sc(new[] { "Vorse Raider" }, new[] { "Destruction Punch", Filler });
            Put(s, 0, "Vorse Raider"); s.EndTurn();
            var elf = Put(s, 1, Filler); elf.FaceUp = false; elf.Defense = true;
            s.Do(Act.SetSpell, "Destruction Punch").EndTurn();
            s.Do(Act.ToBattle).PassAll().Do(Act.Attack, "Vorse Raider", Filler).Respond("Destruction Punch").PassAll();
            check(s.D.P(0).Grave.Any(c => c.Name == "Vorse Raider"), "Vorse Raider not destroyed");
        });

        T("Slate Warrior flipped by an attack gains 500", () =>
        {
            var s = new Sc(new[] { "Kuriboh" }, new[] { "Slate Warrior" });
            Put(s, 0, "Kuriboh"); s.EndTurn();   // 300 ATK into its 400 DEF: it survives, then the flip makes it 900 (a stronger attacker destroys it first)
            var sw = Put(s, 1, "Slate Warrior"); sw.FaceUp = false; sw.Defense = true; s.EndTurn();
            s.Do(Act.ToBattle).PassAll().Do(Act.Attack, "Kuriboh", "Slate Warrior").PassAll();
            check(sw.Loc == Loc.Monster && s.D.Def(sw) == 900, $"Slate Warrior {sw.Loc} DEF {s.D.Def(sw)}");
        });

        T("Mysterious Puppeteer: no LP for its own summon, 500 for the next", () =>
        {
            var s = new Sc(new[] { "Mysterious Puppeteer", "Celtic Guardian" }, new string[0]);
            s.Do(Act.Summon, "Mysterious Puppeteer").AttackPos().PassAll();
            check(s.D.P(0).Lp == 8000, $"{s.D.P(0).Lp} after its own summon");
            s.EndTurn().EndTurn().Do(Act.Summon, "Celtic Guardian").AttackPos().PassAll();
            check(s.D.P(0).Lp == 8500, $"{s.D.P(0).Lp} after the next summon");
        });

        T("De-Fusion brings back the materials used (from hand and field)", () =>
        {
            var s = new Sc(new[] { "Polymerization", "Flame Manipulator", "Masaki the Legendary Swordsman", "De-Fusion" }, new string[0], extra0: new[] { "Flame Swordsman" });
            void Auto() { while (s.D.Pending is { Kind: not Ask.Main } p) s.D.Submit(new Command(p.Player, p.Kind == Ask.Respond ? new[] { p.Options.Count - 1 } : p.Kind == Ask.Pick ? Enumerable.Range(0, p.Min).ToArray() : p.Kind == Ask.YesNo ? new[] { p.Options.FindIndex(o => o.Text == "Yes") } : new[] { 0 })); }
            s.Do(Act.Activate, "Polymerization"); Auto();
            check(s.D.P(0).MonstersOnField.Any(m => m.Name == "Flame Swordsman"), "no Flame Swordsman");
            s.Do(Act.Activate, "De-Fusion"); Auto();
            var names = s.D.P(0).MonstersOnField.Select(m => m.Name).OrderBy(n => n).ToList();
            check(names.SequenceEqual(new[] { "Flame Manipulator", "Masaki the Legendary Swordsman" }), string.Join(",", names));
        });

        T("The Dark Door: only 1 monster attacks per Battle Phase", () =>
        {
            var s = new Sc(new[] { "The Dark Door", Filler, Filler, Filler, Filler, Filler, Filler, Filler, "Celtic Guardian", "Battle Ox" }, new string[0]);
            Put(s, 0, "Celtic Guardian"); Put(s, 0, "Battle Ox");
            s.EndTurn().EndTurn();
            s.Do(Act.Activate, "The Dark Door").PassAll();
            s.Do(Act.ToBattle).PassAll();
            s.Do(Act.Attack, "Celtic Guardian", "direct").PassAll();
            bool more = s.D.Pending!.Options.Any(o => o.Act == Act.Attack);
            check(!more, "a second monster could attack");
        });

        T("CPU: United We Stand goes on its own monster", () =>
        {
            var s = new Sc(new[] { "United We Stand" }, new string[0]);
            var mine = Put(s, 0, Filler);
            Put(s, 1, Filler);
            s.EndTurn().EndTurn();
            s.Do(Act.Activate, "United We Stand");
            var cmd = new Ai(0, 1).Decide(s.D);
            check(s.D.Pending!.Options[cmd.Picks[0]].Card == mine, $"equipped to {s.D.Pending.Options[cmd.Picks[0]].Card}");
        });

        T("Deck builder: Fusions (old table and newer cards) and Rituals offer what they need", () =>
        {
            var db = CardDb.Shared;
            string Need(string n) => string.Join(",", DeckRules.Needs(db.Named(n)).Select(c => c.Name));
            check(Need("Ambulance Rescueroid") == "Rescueroid,Ambulanceroid", $"Ambulance Rescueroid -> {Need("Ambulance Rescueroid")}");
            check(Need("Flame Swordsman").Contains("Polymerization") && Need("Flame Swordsman").Contains("Flame Manipulator"), $"Flame Swordsman -> {Need("Flame Swordsman")}");
            check(Need("Black Luster Soldier").Contains("Black Luster Ritual"), $"Black Luster Soldier -> {Need("Black Luster Soldier")}");
            check(Need("Thousand Knives").Contains("Dark Magician"), $"Dark Magic Attack -> {Need("Thousand Knives")}");
        });

        // The Egyptian Gods (2026-11-09).
        T("Obelisk: 3 Tributes, Trap Hole can't answer it, untargetable, its effect wipes the field and stops its attack", () =>
        {
            var s = new Sc(new[] { "Obelisk the Tormentor" }, new[] { "Trap Hole" });
            s.EndTurn();
            s.Do(Act.SetSpell, "Trap Hole").EndTurn();
            check(s.D.P(0).Hand.Any(c => c.Name == "Obelisk the Tormentor") && !s.D.Pending!.Options.Any(o => o.Act == Act.Set && o.Card!.Name == "Obelisk the Tormentor"), "Obelisk can't be Set");
            for (int i = 0; i < 5; i++) Put(s, 0, Filler); s.D.RefreshPrompt();
            s.Do(Act.Summon, "Obelisk the Tormentor").Pick(Filler, Filler, Filler);
            var ob = s.Mon(0, "Obelisk the Tormentor");
            check(ob != null && s.D.Atk(ob) == 4000 && !s.Has(Ask.Respond), $"Obelisk is out at 4000 and no response window opened ({s.D.Pending})");
            check(s.D.Forbidden(Q.Target, ob!, 1), "Obelisk can't be targeted");
            Put(s, 1, Filler); Put(s, 1, Filler); s.D.RefreshPrompt();
            s.Do(Act.Activate, "Obelisk the Tormentor").Pick(Filler, Filler).PassAll();
            check(!s.D.P(1).MonstersOnField.Any(), "every opponent monster destroyed");
            check(!s.D.CanAttack(ob!) && !s.D.Pending!.Options.Any(o => o.Act == Act.ToBattle), "Obelisk can't attack the turn it used its effect");
        });

        T("A Special Summoned God goes to the GY in the End Phase (Obelisk via Monster Reborn)", () =>
        {
            var s = new Sc(new[] { "Monster Reborn", "Obelisk the Tormentor" }, new string[0]);
            var ob = s.D.P(0).Hand.First(c => c.Name == "Obelisk the Tormentor");
            ToGy(s, 0, ob); s.D.RefreshPrompt();
            s.Do(Act.Activate, "Monster Reborn");
            if (s.Has(Ask.Pick)) s.Pick("Obelisk the Tormentor");
            s.PassAll();
            if (s.Has(Ask.Position)) s.AttackPos();
            check(ob.Loc == Loc.Monster && ob.Summoned == SummonKind.Special, $"Obelisk revived ({ob.Loc})");
            s.EndTurn();
            check(ob.Loc == Loc.Grave, $"back in the GY at the End Phase ({ob.Loc})");
        });

        T("Slifer: ATK = 1000 x hand; an opponent's Attack Position summon loses 2000 and dies at 0", () =>
        {
            var s = new Sc(new[] { "Slifer the Sky Dragon" }, new[] { "Neo the Magic Swordsman", "Gemini Elf" });
            for (int i = 0; i < 3; i++) Put(s, 0, Filler); s.D.RefreshPrompt();
            s.Do(Act.Summon, "Slifer the Sky Dragon").Pick(Filler, Filler, Filler);
            var sl = s.Mon(0, "Slifer the Sky Dragon")!;
            check(s.D.Atk(sl) == 1000 * s.D.P(0).Hand.Count && !s.Has(Ask.Respond), $"Slifer ATK {s.D.Atk(sl)} with {s.D.P(0).Hand.Count} in hand");
            s.EndTurn();
            s.Do(Act.Summon, "Gemini Elf").AttackPos().PassAll();
            var ge = s.Mon(1, "Gemini Elf");
            check(ge == null, $"Gemini Elf (1900) dropped to 0 and was destroyed ({(ge == null ? "gone" : s.D.Atk(ge).ToString())})");
        });

        T("Ra: can't be Special Summoned; pays down to 100 LP for ATK; 1000 LP destroys a monster", () =>
        {
            var s = new Sc(new[] { "The Winged Dragon of Ra", "Monster Reborn" }, new string[0]);
            var ra = s.D.P(0).Hand.First(c => c.Name == "The Winged Dragon of Ra");
            check(!s.D.CanSpecialSummon(ra, 0), "Ra can't be Special Summoned");
            for (int i = 0; i < 3; i++) Put(s, 0, Filler); s.D.RefreshPrompt();
            s.Do(Act.Summon, "The Winged Dragon of Ra").Pick(Filler, Filler, Filler);
            if (s.Has(Ask.YesNo)) s.Yes();
            check(s.D.P(0).Lp == 100 && s.D.Atk(ra) == 7900 && s.D.Def(ra) == 7900, $"LP {s.D.P(0).Lp}, Ra {s.D.Atk(ra)}/{s.D.Def(ra)}");
            s.D.P(0).Lp = 8000;
            var foe = Put(s, 1, Filler); s.D.RefreshPrompt();
            s.Do(Act.Activate, "The Winged Dragon of Ra");
            if (s.Has(Ask.Pick)) s.PickUid(foe.Uid);
            s.PassAll();
            check(s.D.P(0).Lp == 7000 && !foe.Valid(), $"paid 1000 (LP {s.D.P(0).Lp}), target destroyed");
        });

        // God edge cases (2026-11-10).
        foreach (bool attack in new[] { true, false })
            T($"Slifer: an opponent's Special Summon in {(attack ? "Attack" : "Defense")} Position {(attack ? "loses 2000" : "is left alone")}", () =>
            {
                var s = new Sc(new[] { "Slifer the Sky Dragon" }, new[] { "Monster Reborn", "Gemini Elf" });
                for (int i = 0; i < 3; i++) Put(s, 0, Filler); s.D.RefreshPrompt();
                s.Do(Act.Summon, "Slifer the Sky Dragon").Pick(Filler, Filler, Filler);
                s.EndTurn();
                var ge = s.D.P(1).Hand.First(c => c.Name == "Gemini Elf");
                ToGy(s, 1, ge); s.D.RefreshPrompt();
                s.Do(Act.Activate, "Monster Reborn");
                if (s.Has(Ask.Pick)) s.Pick("Gemini Elf");
                s.PassAll();
                if (s.Has(Ask.Position)) s.Opt(attack ? "Attack Position" : "Defense Position");
                s.PassAll();
                if (attack) check(!ge.Valid() || ge.Loc != Loc.Monster, $"Gemini Elf (1900) Special Summoned in Attack Position dropped to 0 and was destroyed ({ge.Loc})");
                else check(ge.Loc == Loc.Monster && s.D.Atk(ge) == 1900, $"Gemini Elf in Defense Position keeps 1900 ({ge.Loc} {s.D.Atk(ge)})");
            });

        T("A Special Summoned Slifer goes to the GY in the End Phase", () =>
        {
            var s = new Sc(new[] { "Monster Reborn", "Slifer the Sky Dragon" }, new string[0]);
            var sl = s.D.P(0).Hand.First(c => c.Name == "Slifer the Sky Dragon");
            ToGy(s, 0, sl); s.D.RefreshPrompt();
            s.Do(Act.Activate, "Monster Reborn");
            if (s.Has(Ask.Pick)) s.Pick("Slifer the Sky Dragon");
            s.PassAll();
            if (s.Has(Ask.Position)) s.AttackPos();
            check(sl.Loc == Loc.Monster && sl.Summoned == SummonKind.Special, $"Slifer revived ({sl.Loc})");
            s.EndTurn();
            check(sl.Loc == Loc.Grave, $"back in the GY at the End Phase ({sl.Loc})");
        });

        T("Ra in the GY: Monster Reborn can't bring it back", () =>
        {
            var s = new Sc(new[] { "Monster Reborn", "The Winged Dragon of Ra" }, new string[0]);
            var ra = s.D.P(0).Hand.First(c => c.Name == "The Winged Dragon of Ra");
            ToGy(s, 0, ra); s.D.RefreshPrompt();
            bool can = s.D.Pending!.Options.Any(o => o.Act == Act.Activate && o.Card!.Name == "Monster Reborn");
            if (can) { s.Do(Act.Activate, "Monster Reborn"); check(!(s.Has(Ask.Pick) && s.D.Pending!.Options.Any(o => o.Card == ra)), "Ra offered to Monster Reborn"); }
            check(ra.Loc == Loc.Grave, $"Ra stays in the GY ({ra.Loc})");
        });

        foreach (var answer in new[] { "Solemn Judgment", "Trap Hole", "Bottomless Trap Hole", "Torrential Tribute" })
            T($"{answer} can't answer a God's Normal Summon (Ra)", () =>
            {
                var s = new Sc(new[] { "The Winged Dragon of Ra" }, new[] { answer });
                s.EndTurn();
                s.Do(Act.SetSpell, answer).EndTurn();
                for (int i = 0; i < 3; i++) Put(s, 0, Filler); s.D.RefreshPrompt();
                s.Do(Act.Summon, "The Winged Dragon of Ra").Pick(Filler, Filler, Filler);
                check(!(s.D.Pending is { Kind: Ask.Respond, Player: 1 }), $"{answer}: the opponent got a response window ({s.D.Pending})");
                if (s.Has(Ask.YesNo)) s.No();
                s.PassAll();
                check(s.Mon(0, "The Winged Dragon of Ra") != null, "Ra stays on the field");
            });

        T("Sphere Mode: Normal Summoned with 3 Tributes, then Tributes itself for a 4000 ATK Ra from the Deck", () =>
        {
            var s = new Sc(new[] { "The Winged Dragon of Ra - Sphere Mode", "The Winged Dragon of Ra" }, new string[0]);
            for (int i = 0; i < 3; i++) Put(s, 0, Filler); s.D.RefreshPrompt();
            s.Do(Act.Summon, "The Winged Dragon of Ra - Sphere Mode").Pick(Filler, Filler, Filler).PassAll();
            check(s.Mon(0, "The Winged Dragon of Ra - Sphere Mode") != null, "Sphere Mode on the field");
            s.Do(Act.Activate, "The Winged Dragon of Ra - Sphere Mode");
            if (s.Has(Ask.Pick)) s.Pick("The Winged Dragon of Ra");
            s.PassAll();
            var ra = s.Mon(0, "The Winged Dragon of Ra");
            check(ra != null && s.D.Atk(ra) == 4000, $"Ra out at {(ra == null ? "-" : s.D.Atk(ra))} ATK");
            s.EndTurn();
            check(s.Mon(0, "The Winged Dragon of Ra") != null, "that Ra stays past the End Phase");
        });

        // 2026-12-06 report: Sphere Mode could not Tribute 3 of the opponent's monsters ("Requires 3 Tributes from either side ... to that side").
        T("Sphere Mode: Tributes 3 opponent monsters, lands on their field, comes back in the End Phase of the next turn", () =>
        {
            var s = new Sc(new[] { "The Winged Dragon of Ra - Sphere Mode" }, new string[0]);
            for (int i = 0; i < 3; i++) Put(s, 1, Filler); s.D.RefreshPrompt();
            check(s.D.Pending!.Options.Any(o => o.Act == Act.Summon && o.Card?.Name == "The Winged Dragon of Ra - Sphere Mode"), "Summon offered with only opponent monsters");
            s.Do(Act.Summon, "The Winged Dragon of Ra - Sphere Mode").Pick(Filler, Filler, Filler).PassAll();
            check(s.Mon(1, "The Winged Dragon of Ra - Sphere Mode") != null && s.D.P(1).MonstersOnField.Count() == 1, "Sphere Mode alone on the opponent's field");
            check(!s.D.TurnFlags.Contains("nobattle"), "no Soul Exchange battle lock");
            s.EndTurn();
            check(s.Mon(1, "The Winged Dragon of Ra - Sphere Mode") != null, "still theirs through their turn");
            s.EndTurn();
            check(s.Mon(0, "The Winged Dragon of Ra - Sphere Mode") != null, "back to its owner after the next turn's End Phase");
        });

        T("Sphere Mode: with 3 monsters on both sides, asks which side and never mixes them", () =>
        {
            foreach (var opp in new[] { true, false })
            {
                var s = new Sc(new[] { "The Winged Dragon of Ra - Sphere Mode" }, new string[0]);
                for (int i = 0; i < 3; i++) { Put(s, 0, Filler); Put(s, 1, Filler); } s.D.RefreshPrompt();
                s.Do(Act.Summon, "The Winged Dragon of Ra - Sphere Mode");
                check(s.Has(Ask.YesNo), $"{opp}: side question asked");
                if (opp) s.Yes(); else s.No();
                int side = opp ? 1 : 0;
                check(s.D.Pending!.Options.All(o => o.Card == null || o.Card.Controller == side), $"{opp}: Tribute choices only from one side");
                s.Pick(Filler, Filler, Filler).PassAll();
                check(s.Mon(side, "The Winged Dragon of Ra - Sphere Mode") != null && s.D.P(side).MonstersOnField.Count() == 1 && s.D.P(1 - side).MonstersOnField.Count() == 3, $"{opp}: summoned to the chosen side");
            }
        });

        T("Sphere Mode on the opponent's field: they Tribute it for their own Ra, not the owner's", () =>
        {
            var s = new Sc(new[] { "The Winged Dragon of Ra - Sphere Mode", "The Winged Dragon of Ra" }, new[] { "The Winged Dragon of Ra" });
            for (int i = 0; i < 3; i++) Put(s, 1, Filler); s.D.RefreshPrompt();
            s.Do(Act.Summon, "The Winged Dragon of Ra - Sphere Mode").Pick(Filler, Filler, Filler).PassAll().EndTurn();
            s.Do(Act.Activate, "The Winged Dragon of Ra - Sphere Mode");
            if (s.Has(Ask.Pick)) s.Pick("The Winged Dragon of Ra");
            s.PassAll();
            var ra = s.Mon(1, "The Winged Dragon of Ra");
            check(ra != null && s.D.Atk(ra) == 4000, "the opponent's own Ra at 4000");
            check(s.Mon(0, "The Winged Dragon of Ra") == null && s.D.P(0).Grave.Any(c => c.Name == "The Winged Dragon of Ra - Sphere Mode"), "owner's Ra untouched, Sphere in the owner's GY");
        });

        T("Sphere Mode: owner's Monster Zones full when control returns = sent to the GY; Mausoleum can't skip its Tributes", () =>
        {
            var s = new Sc(new[] { "The Winged Dragon of Ra - Sphere Mode" }, new string[0]);
            for (int i = 0; i < 5; i++) Put(s, 0, Filler);
            for (int i = 0; i < 3; i++) Put(s, 1, Filler); s.D.RefreshPrompt();
            s.Do(Act.Summon, "The Winged Dragon of Ra - Sphere Mode").Yes().Pick(Filler, Filler, Filler).PassAll().EndTurn().EndTurn();
            check(s.D.P(0).Grave.Any(c => c.Name == "The Winged Dragon of Ra - Sphere Mode") && s.Mon(1, "The Winged Dragon of Ra - Sphere Mode") == null, "Sphere sent to the GY, not left with the opponent");

            var m = new Sc(new[] { "The Winged Dragon of Ra - Sphere Mode", "Mausoleum of the Emperor" }, new string[0]);
            for (int i = 0; i < 3; i++) Put(m, 1, Filler);
            var mau = m.D.P(0).Deck.Concat(m.D.P(0).Hand).First(c => c.Name == "Mausoleum of the Emperor"); m.D.Place(mau, 0, Loc.Field); mau.FaceUp = true; m.D.RefreshPrompt();
            m.Do(Act.Summon, "The Winged Dragon of Ra - Sphere Mode");
            check(m.Has(Ask.Pick) && !m.Has(Ask.YesNo), "Mausoleum: straight to the Tribute pick");
            m.Pick(Filler, Filler, Filler).PassAll();
            check(m.Mon(1, "The Winged Dragon of Ra - Sphere Mode") != null && m.D.P(0).Lp == 8000, "Mausoleum: Tributed the opponent's 3, no LP paid");
        });

        // The CPU and the Gods (rules brain: hand-placed boards aren't in the command log the look-ahead replays).
        T("CPU: Tribute Summons Obelisk with 3 monsters, then wipes 3 opponent monsters with it", () =>
        {
            var s = new Sc(new[] { "Obelisk the Tormentor" }, new string[0]);
            for (int i = 0; i < 5; i++) Put(s, 0, Filler);
            for (int i = 0; i < 3; i++) Put(s, 1, Filler);
            s.D.RefreshPrompt();
            var ai = new Ai(0, 3, Brain.Plus);
            for (int k = 0; k < 30 && s.D.Phase is Phase.Main1 && s.D.Pending!.Player == 0; k++) s.D.Submit(ai.Decide(s.D));
            check(s.Mon(0, "Obelisk the Tormentor") != null, "Obelisk summoned");
            check(!s.D.P(1).MonstersOnField.Any(), $"Obelisk's effect used ({s.D.P(1).MonstersOnField.Count()} opponent monsters left)");
        });

        // 2026-11-15: expansion spells have no effect summary; the rules read their text (they used to sit in hand).
        T("CPU: Double Summon brings out a second monster", () =>
        {
            var s = new Sc(new[] { "Double Summon", "Gemini Elf", "Vorse Raider" }, new string[0]);
            var ai = new Ai(0, 3, Brain.Plus);
            for (int k = 0; k < 30 && s.D.Phase is Phase.Main1 && s.D.Pending!.Player == 0; k++) s.D.Submit(ai.Decide(s.D));
            check(s.D.P(0).MonstersOnField.Count() == 2, $"{s.D.P(0).MonstersOnField.Count()} monsters summoned");
        });

        // User 2026-11-16: Waboku went off at the start of the player's turn, before any attack.
        T("CPU (game brain): Waboku waits for an attack", () =>
        {
            var s = new Sc(new[] { "Battle Ox", Filler }, new[] { "Waboku", Filler });
            s.Do(Act.Summon, "Battle Ox").AttackPos().PassAll().EndTurn();
            s.Do(Act.SetSpell, "Waboku").EndTurn();
            var ai = Ai.ForLevel(1, 5, 7);
            CpuAnswers(s, ai);
            s.Do(Act.ToBattle); CpuAnswers(s, ai);
            check(s.D.P(1).Spells.Any(c => c?.Name == "Waboku"), "Waboku used before any attack");
            s.Do(Act.ToMain2); CpuAnswers(s, ai);
            check(s.D.P(1).Spells.Any(c => c?.Name == "Waboku"), "Waboku used in a turn with no attack");
        });

        // User 2026-11-16: Mirror Force, then Negate Attack chained on the same attack (the second does nothing).
        T("CPU (game brain): one answer per attack", () =>
        {
            var s = new Sc(new[] { "Battle Ox", "La Jinn the Mystical Genie of the Lamp", Filler }, new[] { "Mirror Force", "Negate Attack", Filler });
            s.Do(Act.Summon, "Battle Ox").AttackPos().PassAll().EndTurn();
            s.Do(Act.SetSpell, "Mirror Force").Do(Act.SetSpell, "Negate Attack").EndTurn();
            var ai = Ai.ForLevel(1, 5, 7);
            CpuAnswers(s, ai);
            s.Do(Act.Summon, "La Jinn the Mystical Genie of the Lamp").AttackPos(); CpuAnswers(s, ai);
            s.Do(Act.ToBattle); CpuAnswers(s, ai);
            s.Do(Act.Attack, "Battle Ox", "direct"); CpuAnswers(s, ai);
            int left = s.D.P(1).Spells.Count(c => c?.Name is "Mirror Force" or "Negate Attack");
            check(left == 1, $"{2 - left} of Mirror Force / Negate Attack used on one attack");
        });

        // User 2.2 feedback 2026-11-29: Dust Tornado, then MST chained on the same lone set card.
        foreach (var brain in new[] { "game", "Plus", "Classic", "Seer" })
        foreach (bool faceUp in new[] { false, true })
        foreach (bool ownTurn in new[] { false, true })
        T($"CPU ({brain}): one Spell/Trap removal per target ({(faceUp ? "face-up" : "set")} target, {(ownTurn ? "CPU" : "player")} turn)", () =>
        {
            var s = new Sc(new[] { faceUp ? "Swords of Revealing Light" : "Trap Hole", Filler }, new[] { "Dust Tornado", Filler, Filler, Filler, Filler, "Mystical Space Typhoon" });
            if (faceUp) s.Do(Act.Activate, "Swords of Revealing Light").PassAll().EndTurn(); else s.Do(Act.SetSpell, "Trap Hole").EndTurn();
            s.Do(Act.SetSpell, "Dust Tornado");
            if (!ownTurn) s.Do(Act.SetSpell, "Mystical Space Typhoon");
            s.EndTurn();
            var ai = brain == "game" ? Ai.ForLevel(1, 5, 7) : new Ai(1, 5, Enum.Parse<Brain>(brain));
            int end = ownTurn ? 5 : 4;
            if (ownTurn) { s.Do(Act.EndTurn); s.PassAll(); }
            for (int k = 0; k < 80 && s.D.Turn < end && s.D.Pending != null; k++)
                if (s.D.Pending.Player == 1) s.D.Submit(ai.Decide(s.D)); else if (s.D.Pending.Kind == Ask.Respond) s.Pass(); else s.Do(Act.EndTurn);
            var gone = new[] { "Dust Tornado", "Mystical Space Typhoon" }.Where(n => !s.D.P(1).Spells.Any(c => c?.Name == n) && !s.D.P(1).Hand.Any(c => c.Name == n)).ToList();
            check(gone.Count <= 1, $"both used: {string.Join(", ", gone)}");
        });

        // User 2026-11-16: a wall that beats everything the player has is summoned to attack, not in Defense.
        T("CPU: a wall that outclasses the field attacks", () =>
        {
            var s = new Sc(new[] { "Kuriboh", Filler }, new[] { "Giant Soldier of Stone", Filler });
            s.Do(Act.Summon, "Kuriboh").AttackPos().PassAll().EndTurn();
            var ai = new Ai(1, 3, Brain.Plus);
            for (int k = 0; k < 10 && s.D.Phase is Phase.Main1 && s.D.Pending!.Player == 1 && !s.D.P(1).MonstersOnField.Any(); k++) s.D.Submit(ai.Decide(s.D));
            var g = s.D.P(1).MonstersOnField.FirstOrDefault();
            check(g != null && !g.Defense, $"Giant Soldier of Stone: {(g == null ? "not summoned" : g.Defense ? "Defense" : "Attack")}");
        });

        // User 2026-12-11 (Yugi's EASY Exodia deck): it lost pieces to its own Morphing Jar ("discard all cards in your
        // hands" matched no hand-wipe words), Card Trooper's mill and discard picks, then drew a dead plan into a deck-out.
        foreach (bool game in new[] { false, true })
            T($"CPU ({(game ? "game brain" : "Classic+")}): a live Exodia plan never Sets Morphing Jar", () =>
            {
                var s = new Sc(new[] { "Morphing Jar", "Left Arm of the Forbidden One", Filler, "Card Trooper", Filler, Filler, "Right Arm of the Forbidden One", "Left Leg of the Forbidden One", "Right Leg of the Forbidden One", "Exodia the Forbidden One" },
                               new[] { "Gemini Elf" });
                s.EndTurn();
                s.Do(Act.Summon, "Gemini Elf").AttackPos().PassAll().EndTurn();
                check(s.D.Pending is { Kind: Ask.Main, Player: 0 } && s.D.P(0).Hand.Any(c => c.Name == "Morphing Jar"), $"CPU's Main with the Jar in hand ({s.D.Pending})");
                check(s.SeerBlind() == null, $"board replays ({s.SeerBlind()})");
                var played = new List<string>();
                for (ulong seed = 1; seed <= 3; seed++)
                {
                    var ai = game ? Ai.ForLevel(0, seed, 2) : new Ai(0, seed, Brain.Plus);
                    var o = s.D.Pending!.Options[ai.Decide(s.D).Picks[0]];
                    played.Add(o.ToString());
                    check(!(o.Card?.Name == "Morphing Jar" && o.Act is Act.Summon or Act.Set) && !(o.Card?.Name == "Card Trooper" && o.Act == Act.Activate), $"seed {seed}: {o}");
                }
                check(played.Count == 3, string.Join(", ", played));
            });

        // User 2026-12-11 (Yugi, EASY): the CPU kept paying for Messenger of Peace turn after turn while its own Dark
        // Magician could not attack through it. The upkeep is weighed through the opponent's next turn (who it blocks).
        foreach (bool mineBig in new[] { true, false })
            T($"CPU: Messenger of Peace upkeep {(mineBig ? "dropped when it blocks the CPU's own attacker" : "paid when it holds back their attacker")}", () =>
            {
                var s = new Sc(mineBig ? new[] { "Messenger of Peace", "Gemini Elf" } : new[] { "Messenger of Peace" }.Concat(Enumerable.Repeat("Mokey Mokey", 8)).ToArray(),   // nothing that walls a 1900
                               mineBig ? new[] { "Celtic Guardian" } : new[] { "Gemini Elf" });
                s.Do(Act.Activate, "Messenger of Peace").PassAll();
                s.Do(Act.Summon, mineBig ? "Gemini Elf" : "Mokey Mokey").AttackPos();
                s.PassAll().EndTurn();
                s.Do(Act.Summon, mineBig ? "Celtic Guardian" : "Gemini Elf").AttackPos().PassAll().EndTurn();
                for (int k = 0; k < 10 && !(s.D.Pending is { Kind: Ask.YesNo, Player: 0 }); k++) s.D.Submit(new Command(s.D.Pending!.Player, new[] { s.D.Pending.Options.Count - 1 }));
                check(s.D.Pending is { Kind: Ask.YesNo } q && q.Text.Contains("Messenger"), $"upkeep asked ({s.D.Pending})");
                check(s.SeerBlind() == null, $"board replays ({s.SeerBlind()})");
                int yes = 0, n = 6;
                for (ulong seed = 1; seed <= (ulong)n; seed++)
                {
                    var cmd = Ai.ForLevel(0, seed, 1).Decide(s.D);
                    if (s.D.Pending!.Options[cmd.Picks[0]].Text == "Yes") yes++;
                }
                check(mineBig ? yes <= 1 : yes >= n - 1, $"pays in {yes}/{n} seeds");
            });

        // User 2026-12-19: the CPU hit Marshmallon with every monster, every turn, for nothing. One look at it (Set) is fair;
        // face-up in Defense Position battle can't destroy it, so nobody attacks it again.
        foreach (var (brain, name) in new[] { (Brain.Classic, "Classic"), (Brain.Plus, "Plus"), (Brain.Seer, "the game's CPU") })
            T($"CPU ({name}): no attack into a face-up Marshmallon in Defense", () =>
            {
                int hits = 0, seen = 0;
                for (ulong seed = 1; seed <= 4; seed++)
                {
                    var s = new Sc(new[] { "Marshmallon" }, new[] { "Neo the Magic Swordsman", "Gemini Elf", "Summoned Skull" }, classic: false, seed: seed);
                    s.Do(Act.Set, "Marshmallon").EndTurn();
                    var ai = brain == Brain.Seer ? Ai.ForLevel(1, seed, 7) : new Ai(1, seed, brain);
                    for (int t = 0; t < 4; t++)
                    {
                        for (int i = 0; i < 200 && !s.D.Over && !(s.D.Pending is { Player: 0, Kind: Ask.Main }); i++)
                        {
                            if (s.D.Pending!.Player == 0) { s.Pass(); continue; }
                            var cmd = ai.Decide(s.D); var o = s.D.Pending.Options[cmd.Picks[0]];
                            if (o is { Act: Act.Attack, Target: { Name: "Marshmallon" } m }) { if (m.FaceUp) hits++; else seen++; }
                            s.D.Submit(cmd);
                        }
                        if (s.D.Over) break;
                        s.EndTurn();
                    }
                    check(s.SeerBlind() == null, $"board replays ({s.SeerBlind()})");
                }
                check(seen > 0, "it was attacked while Set (else this shows nothing)");
                check(hits == 0, $"{hits} attacks into the face-up Marshmallon");
            });

        // The 2026-12-19 review's boards, reached by real plays (the look-ahead replays them): `foe` is yours, "set:" = face-down.
        Sc Field(string[] foe, string[] cpu, int lp0 = 8000, int lp1 = 8000)
        {
            var s = new Sc(foe.Select(n => n.Replace("set:", "")).ToArray(), cpu, classic: false);
            void Play(string n)
            {
                bool set = n.StartsWith("set:"); n = n.Replace("set:", "");
                if (!CardDb.Shared.Named(n).IsMonster) { s.Do(Act.SetSpell, n); return; }
                s.Do(set ? Act.Set : Act.Summon, n); if (s.Has(Ask.Position)) s.AttackPos(); s.PassAll();
            }
            for (int i = 0; i < Math.Max(foe.Length, cpu.Length); i++)
            {
                if (i < foe.Length) Play(foe[i]); s.EndTurn();
                if (i < cpu.Length) Play(cpu[i]); s.EndTurn();
            }
            s.Lp(lp0, lp1); s.EndTurn();   // now the CPU's turn
            return s;
        }
        // The CPU's turn played out: its attacks, in order.
        List<string> Attacks(Sc s, Ai ai)
        {
            var l = new List<string>(); int turn = s.D.Turn;
            for (int i = 0; i < 200 && !s.D.Over && s.D.Turn == turn; i++)
            {
                if (s.D.Pending!.Player == 0) { s.Pass(); continue; }
                var cmd = ai.Decide(s.D); if (s.D.Pending.Options[cmd.Picks[0]] is { Act: Act.Attack } o) l.Add($"{o.Card!.Name}>{o.Target?.Name ?? "direct"}");
                s.D.Submit(cmd);
            }
            return l;
        }
        Ai Brainy(string b, ulong seed) => b == "game" ? Ai.ForLevel(1, seed, 7) : new Ai(1, seed, b == "Plus" ? Brain.Plus : Brain.Classic);
        void Fights(string what, string[] foe, string[] cpu, int lp, string[] brains, Func<Sc, List<string>, bool> ok) =>
            T($"CPU battle: {what}", () =>
            {
                foreach (var b in brains) for (ulong seed = 1; seed <= 2; seed++)
                {
                    var s = Field(foe, cpu, lp1: lp);
                    check(s.SeerBlind() == null, $"board replays ({s.SeerBlind()})");
                    var l = Attacks(s, Brainy(b, seed));
                    check(ok(s, l), $"{b}/{seed}: {string.Join(" ; ", l)} -> LP {s.D.P(1).Lp}/{s.D.P(0).Lp}, theirs {string.Join(",", s.D.P(0).MonstersOnField.Select(m => m.Name))}");
                }
            });
        string[] all3 = { "Classic", "Plus", "game" }, smart = { "Plus", "game" };
        // User 2026-12-31: "you also need training for CPU to know how to play": cards of the rivals' decks it held, could play and
        // never did (measured over 19,000 duels). `cpu` = what it plays first, `hold` = what is in its hand that turn; `want` false = a trap for it.
        void Plan(string what, string[] foe, string[] cpu, string[] hold, string card, bool want, Func<Sc, bool>? after = null, string rest = "Blue-Eyes White Dragon", int lp0 = 8000, int lp1 = 8000) =>
            T($"CPU plan: {what}", () =>
            {
                foreach (var b in smart) for (ulong seed = 1; seed <= 3; seed++)
                {
                    var s = new Sc(foe.Select(n => n.Replace("set:", "")).ToArray(), cpu.Select(n => n.Replace("set:", "")).Concat(hold).Concat(Enumerable.Repeat("Blue-Eyes White Dragon", 4).Concat(Enumerable.Repeat(rest, 20))).ToArray(), classic: false);
                    void Play(string n)
                    {
                        bool set = n.StartsWith("set:"); n = n.Replace("set:", "");
                        if (!CardDb.Shared.Named(n).IsMonster) s.Do(set ? Act.SetSpell : Act.Activate, n); else { s.Do(set ? Act.Set : Act.Summon, n); if (s.Has(Ask.Position)) s.AttackPos(); }
                        s.PassAll();
                    }
                    void End() { s.EndTurn(); while (s.Has(Ask.Pick)) s.D.Submit(new Command(s.D.Pending!.Player, new[] { s.D.Pending.Options.Count - 1 })); }   // a hand over 6: the last drawn goes
                    for (int i = 0; i < Math.Max(foe.Length, cpu.Length); i++) { if (i < foe.Length) Play(foe[i]); End(); if (i < cpu.Length) Play(cpu[i]); End(); }
                    if (lp0 != 8000 || lp1 != 8000) s.Lp(lp0, lp1);
                    End();
                    check(s.SeerBlind() == null && hold.All(h => s.D.P(1).Hand.Any(c => c.Name == h)), $"board ({s.SeerBlind()}; hand {string.Join(",", s.D.P(1).Hand.Select(c => c.Name))})");
                    var used = new List<string>(); s.D.OnEvent += e => { if (e.Kind == EvKind.Activated && e.Link?.Player == 1 || e.Kind is EvKind.Summoned or EvKind.Set && e.Player == 1) used.Add((e.Card ?? e.Link!.Card).Name); };
                    var cpu1 = Brainy(b, seed); int turn = s.D.Turn;
                    for (int g = 0; g < 300 && s.D.Turn == turn && !s.D.Over; g++)   // your side passes, and gives its first pick when a card asks you
                        if (s.D.Pending!.Player == 1) s.D.Submit(cpu1.Decide(s.D)); else if (s.Has(Ask.Respond)) s.Pass(); else s.D.Submit(new Command(0, Enumerable.Range(0, Math.Max(1, s.D.Pending.Min)).ToArray()));
                    check(used.Contains(card) == want && (after == null || after(s)), $"{b}/{seed}: {(want ? "never used" : "used")} {card} (it did: {string.Join(", ", used)}; its field {string.Join(",", s.D.P(1).MonstersOnField.Select(m => m.Name))}, theirs {string.Join(",", s.D.P(0).MonstersOnField.Select(m => m.Name))})");
                }
            });
        Plan("Creature Swap gives a Giant Germ for a Gemini Elf", new[] { "Gemini Elf" }, new[] { "Giant Germ" }, new[] { "Creature Swap" }, "Creature Swap", true, s => s.Mon(1, "Gemini Elf") != null);
        // from the review of these rules (2026-12-31): each of them did harm on a board its first test didn't have
        Plan("Creature Swap gives the weaker of two", new[] { "Goblin Attack Force" }, new[] { "Giant Rat", "Gemini Elf" }, new[] { "Creature Swap" }, "Creature Swap", true, s => s.Mon(1, "Giant Rat") == null && s.Mon(0, "Gemini Elf") == null);
        Plan("Confiscation isn't paid for into a lost duel", new[] { "Gemini Elf", "Vorse Raider" }, new[] { "Kuriboh", "set:Castle Walls" }, new[] { "Confiscation" }, "Confiscation", false, lp1: 4500);
        Plan("Confiscation with LP to spare", new[] { "Gemini Elf" }, new[] { "Giant Rat" }, new[] { "Confiscation" }, "Confiscation", true);
        Plan("Smoke Grenade of the Thief stays in the hand", new[] { "Gemini Elf" }, Array.Empty<string>(), new[] { "Smoke Grenade of the Thief" }, "Smoke Grenade of the Thief", false);
        Plan("a weapon isn't spent when another monster is Summoned", new[] { "Gemini Elf" }, new[] { "Giant Rat" }, new[] { "Rod of Silence - Kay'est", "Guardian Kay'est", "Vorse Raider" }, "Rod of Silence - Kay'est", false);
        Plan("Blaze Accelerator doesn't cost the winning attack", new[] { "Gemini Elf", "Kuriboh" }, new[] { "Vorse Raider" }, new[] { "Blaze Accelerator", "Volcanic Shell" }, "(none)", false, s => s.D.Over && s.D.Winner == 1, lp0: 1000);
        Plan("Creature Swap isn't used to give the better monster away", new[] { "Kuriboh" }, new[] { "Gemini Elf" }, new[] { "Creature Swap" }, "Creature Swap", false);
        Plan("a Guardian's weapon goes on a monster, then the Guardian comes", new[] { "Gemini Elf" }, new[] { "Giant Rat" }, new[] { "Butterfly Dagger - Elma", "Guardian Elma" }, "Guardian Elma", true);
        Plan("...also when the weapon gives no ATK", new[] { "Gemini Elf" }, new[] { "Giant Rat" }, new[] { "Rod of Silence - Kay'est", "Guardian Kay'est" }, "Guardian Kay'est", true);
        Plan("Dark World Dealings throws away a warlord that comes back", new[] { "Gemini Elf" }, new[] { "Giant Rat" }, new[] { "Dark World Dealings", "Goldd, Wu-Lord of Dark World" }, "Goldd, Wu-Lord of Dark World", true);
        Plan("The Forceful Sentry takes a card from a full hand", new[] { "Gemini Elf" }, new[] { "Giant Rat" }, new[] { "The Forceful Sentry" }, "The Forceful Sentry", true);
        Plan("Blaze Accelerator fires a small Pyro at a monster it can't beat", new[] { "Gemini Elf" }, new[] { "Giant Rat" }, new[] { "Blaze Accelerator", "Volcanic Shell" }, "Blaze Accelerator", true, s => !s.D.P(0).MonstersOnField.Any());
        Plan("Swords of Concealing Light hides a stronger field", new[] { "Gemini Elf", "Vorse Raider" }, new[] { "Giant Rat" }, new[] { "Swords of Concealing Light" }, "Swords of Concealing Light", true);
        Plan("Evil Dragon Ananta comes once the GY is full of Reptiles", new[] { "Gemini Elf" }, new[] { "Giant Rat" }, new[] { "Snake Rain", "Evil Dragon Ananta" }, "Evil Dragon Ananta", true, null, "Gagagigo");
        Plan("Swords of Concealing Light waits while it is ahead", new[] { "Kuriboh" }, new[] { "Gemini Elf" }, new[] { "Swords of Concealing Light" }, "Swords of Concealing Light", false);
        Fights("Amazoness Swords Woman's reflected damage isn't taken at 600 LP", new[] { "Amazoness Swords Woman" }, new[] { "Giant Orc" }, 600, all3, (s, l) => s.D.P(1).Lp > 0);
        Fights("a Set monster isn't attacked when a wall's DEF would end the duel", new[] { "set:Giant Soldier of Stone" }, new[] { "Giant Rat" }, 600, smart, (s, l) => s.D.P(1).Lp > 0);
        // User 2026-12-28: the CPU attacked with Dark Elf at any price (1000 LP each time), down to paying its last LP.
        bool Hit(List<string> l, string who) => l.Any(x => x.StartsWith(who + ">"));
        Fights("Dark Elf doesn't pay its last 1000 LP", Array.Empty<string>(), new[] { "Dark Elf" }, 1000, all3, (s, l) => s.D.P(1).Lp > 0 && !Hit(l, "Dark Elf"));
        Fights("Dark Elf stays home when its price is most of the LP left", Array.Empty<string>(), new[] { "Dark Elf" }, 1500, all3, (s, l) => !Hit(l, "Dark Elf"));
        Fights("Dark Elf's price isn't paid into a lost board", new[] { "Gemini Elf", "Goblin Attack Force" }, new[] { "Dark Elf" }, 2500, all3, (s, l) => !Hit(l, "Dark Elf"));
        Fights("Dark Elf still attacks an open field with LP to spare", Array.Empty<string>(), new[] { "Dark Elf" }, 8000, all3, (s, l) => l.Contains("Dark Elf>direct"));
        Fights("Dark Elf still destroys a 1900 with LP to spare", new[] { "Gemini Elf" }, new[] { "Dark Elf" }, 8000, all3, (s, l) => l.Contains("Dark Elf>Gemini Elf"));
        T("CPU battle: Toll's price counts too", () =>
        {
            foreach (var b in all3) for (ulong seed = 1; seed <= 2; seed++)
            {
                var s = new Sc(new[] { "Toll" }, new[] { "Gemini Elf" }, classic: false);
                s.Do(Act.Activate, "Toll").PassAll().EndTurn();
                s.Do(Act.Summon, "Gemini Elf").AttackPos().PassAll().EndTurn();
                s.Lp(8000, 1100).EndTurn();
                check(s.SeerBlind() == null && s.D.AttackPrice(s.Mon(1, "Gemini Elf")!) == 500, $"board ({s.SeerBlind()})");
                var l = Attacks(s, Brainy(b, seed)); check(!Hit(l, "Gemini Elf"), $"{b}/{seed}: {string.Join(" ; ", l)}");
            }
        });
        T("CPU battle: Dark Elf pays when that attack wins the duel", () =>
        {
            foreach (var b in all3) for (ulong seed = 1; seed <= 2; seed++)
            {
                var s = Field(Array.Empty<string>(), new[] { "Dark Elf" }, lp0: 2000, lp1: 1100);
                check(s.SeerBlind() == null, $"board replays ({s.SeerBlind()})");
                var l = Attacks(s, Brainy(b, seed)); check(s.D.Over && s.D.Winner == 1, $"{b}/{seed}: {string.Join(" ; ", l)}");
            }
        });
        T("CPU battle: a face-up Mirror Wall is counted (Giant Orc at 700 LP)", () =>
        {
            foreach (var b in new[] { Brain.Classic, Brain.Plus })
            {
                var s = Field(new[] { "Gemini Elf", "Mirror Wall" }, new[] { "Giant Orc" }, lp1: 700);
                s.D.P(0).FieldCards.First(c => c.Name == "Mirror Wall").FaceUp = true; s.D.RefreshPrompt();
                Attacks(s, new Ai(1, 1, b)); check(s.D.P(1).Lp > 0, $"{b} lost the duel by it");
            }
        });
        foreach (var remover in new[] { "Drillroid", "Neo-Spacian Grand Mole", "D.D. Warrior Lady" })
            T($"CPU battle: {remover} still gets Marshmallon off the field", () =>
            {
                foreach (var b in remover == "D.D. Warrior Lady" ? smart : all3)
                {
                    var s = new Sc(new[] { "Marshmallon" }, new[] { "Gemini Elf", remover }, classic: false);
                    s.Do(Act.Set, "Marshmallon").EndTurn();
                    s.Do(Act.Summon, "Gemini Elf").AttackPos().PassAll().Do(Act.ToBattle).PassAll().Do(Act.Attack, "Gemini Elf", "Marshmallon").PassAll().EndTurn();   // now known
                    s.EndTurn();
                    s.Do(Act.Summon, remover).AttackPos().PassAll();
                    check(s.Mon(0, "Marshmallon") is { FaceUp: true, Defense: true } && s.SeerBlind() == null, $"board ({s.SeerBlind()})");
                    var l = Attacks(s, Brainy(b, 1));
                    check(s.Mon(0, "Marshmallon") == null, $"{b}: {string.Join(" ; ", l)}");
                }
            });
        foreach (var trap in new[] { "Sakuretsu Armor", "Waboku" })
            T($"CPU battle: your Set {trap} doesn't bring the attacks on Marshmallon back", () =>
            {
                for (ulong seed = 1; seed <= 3; seed++)
                {
                    var s = new Sc(new[] { "Marshmallon", trap, "Trap Hole" }, new[] { "Gemini Elf", "Vorse Raider", "Neo the Magic Swordsman" }, classic: false);
                    s.Do(Act.Set, "Marshmallon").EndTurn();
                    s.Do(Act.Summon, "Gemini Elf").AttackPos().PassAll().Do(Act.ToBattle).PassAll().Do(Act.Attack, "Gemini Elf", "Marshmallon").PassAll().EndTurn();
                    s.Do(Act.SetSpell, trap).Do(Act.SetSpell, "Trap Hole").EndTurn();
                    s.Do(Act.Summon, "Vorse Raider").AttackPos().PassAll().EndTurn().EndTurn();
                    s.Do(Act.Summon, "Neo the Magic Swordsman").AttackPos().PassAll();
                    check(s.SeerBlind() == null, $"board replays ({s.SeerBlind()})");
                    var l = Attacks(s, Ai.ForLevel(1, seed, 7));
                    check(!l.Any(x => x.EndsWith(">Marshmallon")), $"{seed}: {string.Join(" ; ", l)}");
                }
            });
        T("CPU battle: Drillroid still breaks a known 2000 DEF wall, whatever its ATK", () =>
        {
            for (ulong seed = 1; seed <= 2; seed++)
            {
                var s = new Sc(new[] { "Giant Soldier of Stone", "Celtic Guardian" }, new[] { "Gemini Elf", "Drillroid" }, classic: false);
                s.Do(Act.Set, "Giant Soldier of Stone").EndTurn();
                s.Do(Act.Summon, "Gemini Elf").AttackPos().PassAll().Do(Act.ToBattle).PassAll().Do(Act.Attack, "Gemini Elf", "Giant Soldier of Stone").PassAll().EndTurn();   // now face-up
                s.Do(Act.Summon, "Celtic Guardian").AttackPos().PassAll().EndTurn();
                s.Do(Act.Summon, "Drillroid").AttackPos().PassAll();
                check(s.Mon(0, "Giant Soldier of Stone") is { FaceUp: true, Defense: true } && s.SeerBlind() == null, $"board ({s.SeerBlind()})");
                var l = Attacks(s, Ai.ForLevel(1, seed, 7));
                check(l.Contains("Drillroid>Giant Soldier of Stone") && s.Mon(0, "Celtic Guardian") == null, $"{seed}: {string.Join(" ; ", l)}");
            }
        });
        // Removers with a condition on what they battle, and one that has its effect only beside another Six Samurai.
        foreach (var (who, wall, hits) in new[] { ("Nanobreaker", "Marshmallon", true), ("Getsu Fuhma", "Spirit Reaper", true), ("Getsu Fuhma", "Marshmallon", false), ("The Six Samurai - Zanji", "Marshmallon", false) })
            T($"CPU battle: {who} {(hits ? "attacks" : "leaves")} a face-up {wall}", () =>
            {
                foreach (var b in smart)
                {
                    var s = new Sc(new[] { wall }, new[] { "Gemini Elf", who }, classic: false);
                    s.Do(Act.Set, wall).EndTurn();
                    s.Do(Act.Summon, "Gemini Elf").AttackPos().PassAll().Do(Act.ToBattle).PassAll().Do(Act.Attack, "Gemini Elf", wall).PassAll().EndTurn().EndTurn();
                    s.Do(Act.Summon, who).AttackPos().PassAll();
                    check(s.Mon(0, wall) is { FaceUp: true, Defense: true } && s.SeerBlind() == null, $"board ({s.SeerBlind()})");
                    var l = Attacks(s, Brainy(b, 1));
                    check(l.Contains($"{who}>{wall}") == hits, $"{b}: {string.Join(" ; ", l)}");
                }
            });
        Fights("a remover whose effect comes after damage doesn't die for it (300 LP)", new[] { "Amazoness Swords Woman" }, new[] { "The Six Samurai - Zanji" }, 300, all3, (s, l) => s.D.P(1).Lp > 0);
        T("CPU rules: only the monster that must attack is thrown into a stronger one", () =>
        {
            var s = Field(new[] { "Giant Orc" }, new[] { "Zombyra the Dark", "Berserk Gorilla" });
            var orc = s.Mon(0, "Giant Orc")!; orc.Vars["modatk"] = 800; s.D.RefreshPrompt();   // 3000: above both
            s.Do(Act.ToBattle).PassAll();
            var l = Attacks(s, new Ai(1, 1, Brain.Plus));
            check(l.Any(x => x.StartsWith("Berserk Gorilla")) && !l.Any(x => x.StartsWith("Zombyra")), string.Join(" ; ", l));
        });
        T("CPU: Messenger of Peace isn't kept when it holds back only the CPU's own attacker", () =>
        {
            for (ulong seed = 1; seed <= 3; seed++)
            {
                var s = new Sc(new[] { "Messenger of Peace", "Giant Orc" }, new[] { "Giant Rat" }, classic: false);
                s.Do(Act.Activate, "Messenger of Peace").PassAll().Do(Act.Summon, "Giant Orc").AttackPos().PassAll().EndTurn();
                s.Do(Act.Summon, "Giant Rat").AttackPos().PassAll().EndTurn();
                check(s.D.Pending is { Kind: Ask.YesNo } && s.SeerBlind() == null, $"asked ({s.D.Pending}, {s.SeerBlind()})");
                check(s.D.Pending!.Options[Ai.ForLevel(0, seed, 7).Decide(s.D).Picks[0]].Text == "No", $"seed {seed} pays");
            }
        });

        // Still worth it: piercing damage through it, and its controller's LP while it is in Attack Position.
        foreach (bool pierce in new[] { true, false })
            T($"CPU: Marshmallon is attacked when the damage counts ({(pierce ? "piercing" : "Attack Position")})", () =>
            {
                var s = new Sc(new[] { "Marshmallon" }, new[] { pierce ? "Mad Sword Beast" : "Gemini Elf" }, classic: false);
                s.EndTurn(); s.Do(Act.Summon, pierce ? "Mad Sword Beast" : "Gemini Elf").AttackPos().PassAll().EndTurn();
                var m = Put(s, 0, "Marshmallon"); m.FaceUp = true; m.Defense = pierce; s.D.RefreshPrompt();
                s.EndTurn();
                var ai = new Ai(1, 3, Brain.Plus); bool hit = false;
                for (int i = 0; i < 60 && s.D.TurnPlayer == 1 && !s.D.Over; i++)
                {
                    if (s.D.Pending!.Player == 0) { s.Pass(); continue; }
                    var cmd = ai.Decide(s.D); if (s.D.Pending.Options[cmd.Picks[0]] is { Act: Act.Attack }) hit = true; s.D.Submit(cmd);
                }
                check(hit && s.D.P(0).Lp < 8000, $"attacked {hit}, LP {s.D.P(0).Lp}");
            });

        // User 2026-12-19: "attack with a low attack monster vs my high attack monster, causing it to lose the duel". A Set
        // monster's DEF is unknown: at 200 LP an 1800 ATK attack into one can end the duel.
        foreach (bool low in new[] { true, false })
            T($"CPU rules: an 1800 ATK attack into a Set monster {(low ? "is not made at 200 LP" : "is made at 8000 LP")}", () =>
            {
                var s = new Sc(new[] { "Giant Soldier of Stone" }, new[] { "Gil Garth", "Rogue Doll" }, classic: false);
                s.Do(Act.Set, "Giant Soldier of Stone").EndTurn();
                var o = s.D.Pending!.Options.First(x => x.Act == Act.Summon && x.Card!.Data.Atk is >= 1500 and < 1900).Card!;
                s.Do(Act.Summon, o.Name).AttackPos().PassAll();
                s.Lp(8000, low ? 200 : 8000);
                s.Do(Act.ToBattle).PassAll();
                var pick = s.D.Pending!.Options[new Ai(1, 1, Brain.Plus).Decide(s.D).Picks[0]];
                check((pick.Act == Act.Attack) == !low, $"{pick}");
            });

        // The rules' upkeep answer: never the last LP, never a card that only holds back the CPU's own side.
        foreach (var (lp, want) in new[] { (8000, true), (2500, false), (800, false) })
            T($"CPU rules: Imperial Order's 700 LP at {lp} LP: {(want ? "paid" : "refused")}", () =>
            {
                var s = new Sc(new[] { "Imperial Order" }, new string[0], classic: false);
                s.Do(Act.SetSpell, "Imperial Order").EndTurn();
                var io = s.D.P(0).FieldCards.First(c => c.Name == "Imperial Order"); io.FaceUp = true; s.Lp(lp, 8000); s.D.RefreshPrompt();
                s.EndTurn();
                check(s.D.Pending is { Kind: Ask.YesNo } q && q.Text.Contains("Imperial Order"), $"asked ({s.D.Pending})");
                var pick = s.D.Pending!.Options[new Ai(0, 1, Brain.Plus).Decide(s.D).Picks[0]].Text;
                check(pick == (want ? "Yes" : "No"), $"{pick}");
            });

        foreach (bool lethal in new[] { true, false })
            T($"CPU: Ra pays down to 100 LP {(lethal ? "for the kill" : "never without one")}", () =>
            {
                var s = new Sc(new[] { "The Winged Dragon of Ra" }, new[] { "Trap Hole" });
                s.EndTurn();
                if (!lethal) { s.Do(Act.SetSpell, "Trap Hole"); Put(s, 1, Filler); s.D.RefreshPrompt(); }
                s.EndTurn();
                if (lethal) s.D.P(1).Lp = 5000;
                for (int i = 0; i < 3; i++) Put(s, 0, Filler); s.D.RefreshPrompt();
                s.Do(Act.Summon, "The Winged Dragon of Ra").Pick(Filler, Filler, Filler);
                check(s.Has(Ask.YesNo), $"Ra asks to pay ({s.D.Pending})");
                var cmd = new Ai(0, 3, Brain.Plus).Decide(s.D);
                bool pays = s.D.Pending!.Options[cmd.Picks[0]].Text == "Yes";
                check(pays == lethal, $"Ra pays: {pays}");
            });

        // Playtest 2026-11-09: the game's CPU sat on a strong monster and never entered the Battle Phase.
        T("CPU (game brain): a lone attacker against an empty field attacks", () =>
        {
            // Every move goes through the command log: the look-ahead brains replay it (a hand-placed board is not in it).
            var s = new Sc(new[] { "Gemini Elf" }, new string[0]);
            s.Do(Act.Summon, "Gemini Elf").AttackPos().EndTurn().EndTurn();
            var ai = Environment.GetEnvironmentVariable("AI_BRAIN") is { } br ? new Ai(0, 5, Enum.Parse<Brain>(br)) : Ai.ForLevel(0, 5, 7);
            if (Environment.GetEnvironmentVariable("BRAIN_FILE") is { } f) ai.Board = Value.FromJson(File.ReadAllText(f));   // try another model
            if (Environment.GetEnvironmentVariable("AI_TRACE") != null) Ai.Overruled = Console.WriteLine;
            int t = s.D.Turn;
            for (int k = 0; k < 60 && !s.D.Over && s.D.Turn == t && s.D.Pending!.Player == 0; k++) { var c = ai.Decide(s.D); if (Environment.GetEnvironmentVariable("AI_TRACE") != null) Console.WriteLine($"  [{s.D.Phase}] mons {string.Join(",", s.D.P(0).MonstersOnField.Select(m => m.Name + (m.Defense ? ":DEF" : ":ATK") + (m.FaceUp ? "" : ":down")))} {s.D.Pending.Kind}: {string.Join(" | ", s.D.Pending.Options)}  ->  {string.Join(",", c.Picks.Select(i => s.D.Pending.Options[i]))}"); s.D.Submit(c); }
            check(s.D.P(1).Lp <= 8000 - 1900, $"opponent LP {s.D.P(1).Lp}");
        });

        T("Toons need Toon World to be Normal Summoned/Set; Toon Kingdom counts as Toon World (2026-11-29)", () =>
        {
            var s = new Sc(new[] { "Toon Mermaid", "Toon Kingdom" }, new string[0]);
            var mermaid = s.D.P(0).Hand.First(c => c.Name == "Toon Mermaid");
            check(!s.D.Pending!.Options.Any(o => o.Card == mermaid && o.Act is Act.Summon or Act.Set), $"no Toon World: Toon Mermaid cannot be Summoned/Set ({s.D.Pending})");
            var tk = s.D.P(0).Hand.First(c => c.Name == "Toon Kingdom");
            s.D.Place(tk, 0, Loc.Field); tk.FaceUp = true;
            check(Scripts.NameOf(tk) == "Toon World", $"Toon Kingdom on the field is Toon World ({Scripts.NameOf(tk)})");
            s.EndTurn().EndTurn();   // options are built at the start of a Main Phase
            check(s.D.Pending!.Options.Any(o => o.Card == mermaid && o.Act == Act.Summon), $"with Toon Kingdom: Toon Mermaid can be Summoned ({s.D.Pending})");
        });

        T("Ritual / Nomi monsters are revived only once properly Summoned; Terrorking Flip needs an Archfiend (2026-11-29)", () =>
        {
            var s = new Sc(new[] { "Black Luster Soldier", "Gate Guardian", "Monster Reborn" }, new string[0]);
            var me = s.D.P(0);
            foreach (var n in new[] { "Black Luster Soldier", "Gate Guardian" })
            {
                var c = me.Hand.First(h => h.Name == n);
                me.Hand.Remove(c); me.Grave.Add(c); c.Loc = Loc.Grave;
                check(!s.D.CanSpecialSummon(c, 0, SummonKind.Special, by: me.Hand.First(h => h.Name == "Monster Reborn")), $"{n} discarded: no revive");
            }
            check(Duel.NeedsProper(CardDb.Shared.Named("Spirit of Flames")) && !Duel.NeedsProper(CardDb.Shared.Named("Summoned Skull")), "Spirit of Flames needs a proper Summon, Summoned Skull doesn't");
        });

        T("CPU: no Tribute of Dark Magician for a weaker monster, no Set of a Spell it could activate (2026-11-29)", () =>
        {
            for (int seed = 1; seed <= 3; seed++)
            {
                var s = new Sc(new[] { "Dark Magician Girl", "Summoned Skull", "Dark Magician", "Pot of Greed", "Dian Keto the Cure Master" }, new string[0], classic: false);
                var me = s.D.P(0);
                var dm = me.Hand.First(h => h.Name == "Dark Magician");
                s.D.Place(dm, 0, Loc.Monster); dm.FaceUp = true;
                var ai = Ai.ForLevel(0, (ulong)seed, 7);
                for (int k = 0; k < 40 && s.D.Turn == 1 && s.D.Pending is { Player: 0 } p; k++)
                {
                    var cmd = ai.Decide(s.D);
                    var o = p.Options.Count > cmd.Picks[0] && cmd.Picks[0] >= 0 ? p.Options[cmd.Picks[0]] : null;
                    check(!(o is { Act: Act.Summon or Act.Set, Card.Name: "Summoned Skull" }), $"seed {seed}: no {o} over Dark Magician");
                    check(!(o is { Act: Act.SetSpell, Card.Name: "Pot of Greed" or "Dian Keto the Cure Master" }), $"seed {seed}: no {o}");
                    s.D.Submit(cmd);
                }
            }
            // why a Tribute that looks wasteful can be fine
            var t = new Sc(new[] { "Summoned Skull", "Dark Magician Girl", "Jinzo", "Dark Magician", "Pot of Greed" }, new[] { "Spellbinding Circle" }, classic: false);
            var p0 = t.D.P(0); var a = new Ai(0, 1);
            var dm2 = p0.Hand.First(h => h.Name == "Dark Magician"); t.D.Place(dm2, 0, Loc.Monster); dm2.FaceUp = true;
            Card H(string n) => p0.Hand.First(h => h.Name == n);
            check(a.WastefulTribute(t.D, H("Summoned Skull")), "Dark Magician for Summoned Skull: wasteful");
            check(!a.WastefulTribute(t.D, H("Dark Magician Girl")), "Dark Magician for Dark Magician Girl: she names him, fine");
            check(!a.WastefulTribute(t.D, H("Jinzo")), "vanilla Dark Magician for an effect monster: fine");
            var sc = t.D.P(1).Hand.First(h => h.Name == "Spellbinding Circle"); t.D.Place(sc, 1, Loc.Spell); sc.FaceUp = true; sc.Vars["target"] = dm2.Uid + 1;
            check(!a.WastefulTribute(t.D, H("Summoned Skull")), "Dark Magician locked by Spellbinding Circle: fine to Tribute");
            var g = new Sc(new[] { "Summoned Skull", "Dark Magician", "Pot of Greed", "Pot of Greed", "Pot of Greed" }, new[] { "Gravity Bind" }, classic: false);
            var dm3 = g.D.P(0).Hand.First(h => h.Name == "Dark Magician"); g.D.Place(dm3, 0, Loc.Monster); dm3.FaceUp = true;
            var gb = g.D.P(1).Hand.First(h => h.Name == "Gravity Bind"); g.D.Place(gb, 1, Loc.Spell); gb.FaceUp = true;
            check(g.D.Forbidden(Q.Attack, dm3), "Gravity Bind locks Dark Magician");
            check(a.WastefulTribute(g.D, g.D.P(0).Hand.First(h => h.Name == "Summoned Skull")), "Gravity Bind locks Summoned Skull too: still wasteful");
            // A borrowed monster is the Tribute, their strongest first (user 2026-12-03: Change of Heart took Blue-Eyes,
            // then the CPU Tributed its own monster instead).
            var ch = new Sc(new[] { "Change of Heart", "Summoned Skull", "Mystical Elf", "Pot of Greed", "Pot of Greed" }, new[] { "Blue-Eyes White Dragon", "Celtic Guardian" }, classic: false);
            var elf = ch.D.P(0).Hand.First(h => h.Name == "Mystical Elf"); ch.D.Place(elf, 0, Loc.Monster); elf.FaceUp = true;
            var bewd = ch.D.P(1).Hand.First(h => h.Name == "Blue-Eyes White Dragon"); ch.D.Place(bewd, 1, Loc.Monster); bewd.FaceUp = true;
            var cg = ch.D.P(1).Hand.First(h => h.Name == "Celtic Guardian"); ch.D.Place(cg, 1, Loc.Monster); cg.FaceUp = true;
            ch.D.RefreshPrompt();
            ch.Do(Act.Activate, "Change of Heart").Pick("Blue-Eyes White Dragon").PassAll();
            check(bewd.Controller == 0, "Change of Heart takes Blue-Eyes");
            var ca = new Ai(0, 1);
            check(!ca.WastefulTribute(ch.D, ch.D.P(0).Hand.First(h => h.Name == "Summoned Skull")), "borrowed Blue-Eyes for Summoned Skull: not wasteful");
            ch.Do(Act.Summon, "Summoned Skull");
            if (ch.D.Pending is { Kind: Ask.Pick } tp && tp.Text.StartsWith("Tribute"))
            {
                var cmd = ca.Decide(ch.D);
                check(tp.Options[cmd.Picks[0]].Card == bewd, $"Tributes the borrowed Blue-Eyes, not {tp.Options[cmd.Picks[0]].Card?.Name}");
            }
            else check(false, $"expected a Tribute pick, got {ch.D.Pending}");
        });

        T("Flip effect still resolves when the battle banishes it (Banisher of the Light, bug report 2026-11-29)", () =>
        {
            var s = new Sc(new[] { "Morphing Jar" }, new[] { "Celtic Guardian", "Banisher of the Light" });
            s.Do(Act.Set, "Morphing Jar").PassAll().EndTurn();
            var ban = s.D.P(1).Hand.First(h => h.Name == "Banisher of the Light"); s.D.Place(ban, 1, Loc.Monster); ban.FaceUp = true;
            s.D.RefreshPrompt();
            int deck0 = s.D.P(0).Deck.Count;
            s.Do(Act.Summon, "Celtic Guardian").AttackPos().PassAll().Do(Act.ToBattle).PassAll().Do(Act.Attack, "Celtic Guardian", "Morphing Jar");
            for (int k = 0; k < 20 && s.Has(Ask.Respond); k++) s.Pass();
            var jar = s.D.Cards.First(c => c.Name == "Morphing Jar");
            check(jar.Loc == Loc.Banished, $"Morphing Jar went to {jar.Loc}");
            check(s.D.P(0).Deck.Count == deck0 - 5, $"Morphing Jar's flip effect didn't run: drew {deck0 - s.D.P(0).Deck.Count}");
        });

        Console.WriteLine($"Scenarios: {ok}/{total} ran");
    }
}
