using PoC.Engine;
using Sc = PoC.Check.Scenarios.Sc;

namespace PoC.Check;

/// `labtest COPY`: cards that borrow another monster's effect, and two once-per-turn / Summon texts found with them (2026-12-31).
static partial class LabTests
{
    static void Copies(Action<string, Action<Action<bool, string>>> T)
    {
        const string Phantom = "Phantom of Chaos", Panther = "Neo-Spacian Dark Panther", Bird = "Neo-Spacian Air Hummingbird", Neos = "Elemental HERO Divine Neos",
            Hermos = "Legendary Knight Hermos", Knight = "Command Knight", Slash = "Slash Draw", Dest = "Timaeus the Knight of Destiny", Skull = "Summoned Skull";
        string[] none = Array.Empty<string>(), knights = { "Legendary Knight Timaeus", "Legendary Knight Critias", Hermos };
        static bool Can(Sc s, string card) { s.D.RefreshPrompt(); return s.D.Pending!.Options.Any(o => o.Act == Act.Activate && o.Card?.Name == card); }

        // The borrowed "once per turn" effect is a new one: having copied it doesn't use it up. It works once.
        void Once(string who, Sc s, Card copier, params string[] pick)
        {
            T($"COPY {who}: the borrowed effect can be used, once", c =>
            {
                Use(s, who, pick);
                int lp = Lp(s, 0);
                c(Can(s, who), "borrowed effect not offered");
                Use(s, who); c(Lp(s, 0) == lp + 1000, $"gained {Lp(s, 0) - lp}, not 1000");
                c(!Can(s, who), "offered a second time in the turn");
                Until(s, 0); c(s.D.S(copier) == Scripts.Get(copier.Data), "still borrowed next turn");
            });
        }
        { var s = T3(new[] { Phantom, Bird }, new[] { Skull, Knight }); Hand(s, 1, Skull, Knight); Gy(s, 0, Bird); Once(Phantom, s, Put(s, 0, Phantom), Bird); }
        { var s = T3(new[] { Panther }, new[] { Skull, Knight, Bird }); Hand(s, 1, Skull, Knight); Put(s, 1, Bird); Once(Panther, s, Put(s, 0, Panther), Bird); }
        { var s = new Sc(new[] { Bird }, new[] { Skull, Knight }, classic: false, extra0: new[] { Neos }); Go(s); s.EndTurn(); Go(s); s.EndTurn(); Go(s); Hand(s, 0); Hand(s, 1, Skull, Knight); Gy(s, 0, Bird); Once(Neos, s, Put(s, 0, Neos), Bird); }

        // 2026-12-31 playtest: Mirror Force destroyed the attacker, the defender's monster count changed, Call of the Haunted brought the
        // attacker back in the same attack: the replay "gave back" an attack the new monster never made, and it attacked twice.
        T("Attacker destroyed by Mirror Force and revived in the same attack: one attack", c =>
        {
            const string MF = "Mirror Force", Call = "Call Of The Haunted", Goat = "Scapegoat";
            foreach (bool grows in new[] { true, false })
            {
                var s = T3(new[] { Neo, Call }, new[] { MF, Goat }); var a = Put(s, 0, Neo); SetTrap(s, 0, Call); SetTrap(s, 1, MF); if (grows) SetTrap(s, 1, Goat);
                ToBattle(s); s.D.RefreshPrompt(); s.D.Submit(new Command(0, new[] { s.D.Pending!.Options.FindIndex(o => o.Act == Act.Attack) }));
                for (int i = 0; i < 40 && s.D.Pending is { Kind: not Ask.Battle } p; i++)
                {
                    var n = p.Kind != Ask.Respond ? null : new[] { MF, Goat, Call }.FirstOrDefault(k => (k != Call || a.Loc == Loc.Grave) && Offers(s, k));
                    if (n != null) s.Respond(n); else s.D.Submit(new Command(p.Player, new[] { p.Kind == Ask.Respond ? p.Options.Count - 1 : 0 }));
                }
                c(a.Loc == Loc.Monster && s.D.P(1).MonstersOnField.Any() == grows, $"grows {grows}: revived in the attack ({a.Loc})");
                int hits = 0; while (hits < 5 && CanHit(s, Neo)) { var p = s.D.Pending!; s.D.Submit(new Command(0, new[] { p.Options.FindIndex(o => o.Act == Act.Attack) })); Go(s); hits++; }
                c(hits == 1, $"grows {grows}: {hits} attacks after it came back");
            }
        });

        // Plays the open attack out: each card in `use` is activated once, in order, as soon as it is offered; picks take `pick`, if there.
        static int Play(Sc s, string[] use, Card? pick = null)
        {
            int n = 0;
            for (int i = 0; i < 80 && s.D.Pending is { Kind: not (Ask.Battle or Ask.Main) } p; i++)
            {
                if (p.Kind == Ask.Respond && n < use.Length && Offers(s, use[n])) { s.Respond(use[n++]); continue; }
                int k = p.Kind == Ask.Respond ? p.Options.Count - 1 : Math.Max(0, p.Options.FindIndex(o => pick != null && o.Card == pick));
                s.D.Submit(new Command(p.Player, new[] { k }));
            }
            return n;
        }
        static void Strike1(Sc s, Card a) { ToBattle(s); s.D.RefreshPrompt(); s.D.Submit(new Command(s.D.TurnPlayer, new[] { s.D.Pending!.Options.FindIndex(o => o.Act == Act.Attack && o.Card == a) })); }

        // 2026-12-31: The Dark Door only looked at the monsters still on the field, so a second one attacked once the first had left.
        T("The Dark Door: the first attacker left the field, no other monster attacks", c =>
        {
            const string Door = "The Dark Door", Prison = "Dimensional Prison", MF = "Mirror Force", Call = "Call Of The Haunted", Goat = "Scapegoat";
            Sc N() { var s = T3(new[] { Neo, Skull, Door, Call }, new[] { Prison, MF, Goat, Knight }); Put(s, 0, Neo); SetTrap(s, 0, Door, up: true); s.D.RefreshPrompt(); return s; }
            var a = N(); Put(a, 0, Skull); SetTrap(a, 1, Prison); Strike1(a, a.Mon(0, Neo)!); c(Play(a, new[] { Prison }) == 1 && a.Mon(0, Neo) == null, "first attacker banished"); c(!CanHit(a, Skull), "a second monster could attack");
            Until(a, 0); c(CanHit(a, Skull), "next turn it may attack");
            var b = N(); var neo = b.Mon(0, Neo)!; SetTrap(b, 0, Call); SetTrap(b, 1, MF); Strike1(b, neo); c(Play(b, new[] { MF, Call }, neo) == 2 && neo.Loc == Loc.Monster, "revived"); c(!CanHit(b, Neo), "the revived attacker is another monster");
            var d = N(); Put(d, 0, Skull); SetTrap(d, 1, Goat); Strike1(d, d.Mon(0, Neo)!); c(Play(d, new[] { Goat }) == 1, "Scapegoat"); c(CanHit(d, Neo) && CanHit(d, Skull), "a called-off attack doesn't count");
        });

        // 2027-01-01 (user): "only attack with 1 monster" leaves that monster all its attacks.
        T("The Dark Door: a monster that attacks twice keeps both attacks, no other one attacks", c =>
        {
            const string Door = "The Dark Door", Maz = "Mataza the Zapper", Goat = "Scapegoat";
            foreach (bool replay in new[] { false, true })
            {
                var s = T3(new[] { Maz, Skull, Door }, new[] { Goat, Knight }); var m = Put(s, 0, Maz); Put(s, 0, Skull); SetTrap(s, 0, Door, up: true); s.D.RefreshPrompt();
                Strike1(s, m); Go(s); c(CanHit(s, Maz) && !CanHit(s, Skull), $"replay {replay}: after the first attack only Mataza may attack");
                if (replay) { SetTrap(s, 1, Goat); Strike1(s, m); c(Play(s, new[] { Goat }) == 1 && CanHit(s, Maz) && !CanHit(s, Skull), "second attack called off: still only Mataza"); }
                Strike1(s, m); Go(s); c(!CanHit(s, Maz) && !CanHit(s, Skull), $"replay {replay}: two attacks, no more");
            }
            var k = T3(new[] { Maz, Skull, Door }, none); Put(k, 0, Maz); var sk = Put(k, 0, Skull); SetTrap(k, 0, Door, up: true); k.D.RefreshPrompt(); Strike1(k, sk); Go(k); c(!CanHit(k, Maz) && !CanHit(k, Skull), "another monster attacked: Mataza may not");
        });

        // 2026-12-31: the monster that took the attack over died and was revived: it went on with an attack it never declared.
        T("Dark Spirit of the Silent: its attacker destroyed and revived stops attacking", c =>
        {
            const string DS = "Dark Spirit of the Silent", MF = "Mirror Force", Call = "Call Of The Haunted";
            foreach (bool revive in new[] { true, false })
            {
                var s = T3(new[] { Neo, Skull, Call }, new[] { MF, DS, Knight }); var neo = Put(s, 0, Neo); var sk = Put(s, 0, Skull); var wall = Put(s, 1, Knight); SetTrap(s, 0, Call); SetTrap(s, 1, MF); SetTrap(s, 1, DS);
                int lp = Lp(s, 1); Strike1(s, neo); int used = Play(s, revive ? new[] { MF, DS, Call } : new[] { MF, DS }, sk);
                c(used == (revive ? 3 : 2) && neo.Loc == Loc.Grave, $"revive {revive}: {used} cards used"); c(wall.Loc == Loc.Monster && Lp(s, 1) == lp, $"revive {revive}: the attack went on ({lp - Lp(s, 1)} damage)");
                c(sk.Attacks == 0, $"revive {revive}: {sk.Attacks} attacks counted on it");
                if (!revive) { s.D.RefreshPrompt(); Use(s, Call, Skull); }
                int hits = 0; while (hits < 5 && CanHit(s, Skull)) { Strike1(s, sk); Go(s); hits++; }
                c(hits == 1, $"revive {revive}: {hits} attacks of its own");
            }
            var n = T3(new[] { Neo, Skull }, new[] { DS, Knight }); var x = Put(n, 0, Neo); var y = Put(n, 0, Skull); var w = Put(n, 1, Knight); SetTrap(n, 1, DS); Strike1(n, x);
            c(Play(n, new[] { DS }, y) == 1 && w.Loc == Loc.Grave && y.Attacks == 1 && !CanHit(n, Skull) && !CanHit(n, Neo), "without Mirror Force the forced attack goes through and both are spent");
        });

        T("COPY Dark Panther copying a Dark Panther doesn't go on for ever", c =>
        {
            var s = T3(new[] { Panther }, new[] { Panther }); Put(s, 0, Panther); Put(s, 1, Panther);
            Use(s, Panther, Panther); c(!Can(s, Panther), "can copy the same monster again and again");
        });

        T("COPY Dark Panther's effect never goes on for ever: borrowed by Phantom, or used on a Token", c =>
        {
            var s = T3(new[] { Phantom, Panther }, new[] { Panther }); Put(s, 0, Phantom); Gy(s, 0, Panther); Put(s, 1, Panther);
            Use(s, Phantom, Panther); c(Can(s, Phantom), "borrowed effect not offered"); Use(s, Phantom, Panther); c(!Can(s, Phantom), "borrowed Panther effect used again and again");
            var t = T3(new[] { Panther }, none); Put(t, 0, Panther); var tok = t.D.MakeToken("Some Token", 1, 0, 0, "DARK", "Fiend", 1); t.D.Place(tok, 1, Loc.Monster); tok.FaceUp = true;
            c(tok.Data.Idx < 0, "not the kind of Token meant"); Use(t, Panther, "Some Token"); c(!Can(t, Panther), "used on a Token again and again");
        });
        T("COPY turned face-down: the borrowed name and effect are gone", c =>
        {
            var s = T3(new[] { Phantom, Bird }, new[] { Skull }); var ph = Put(s, 0, Phantom); Gy(s, 0, Bird); Use(s, Phantom, Bird);
            s.D.TurnDown(ph); ph.FaceUp = true; c(Scripts.NameOf(ph) == Phantom && s.D.S(ph) == Scripts.Get(ph.Data), "still borrowed");
        });
        T("COPY Hermos: the borrowed effect also works in his next Standby Phase", c =>
        {
            var s = T3(new[] { Hermos, "Legendary Fiend" }, new[] { Skull }); var h = Put(s, 0, Hermos); Put(s, 1, Skull); Gy(s, 0, "Legendary Fiend"); h.Vars["modatk"] = 3000; s.D.Seq++;
            s.EndTurn(); Go(s); ToBattle(s); s.Do(Act.Attack, Skull, Hermos); Go(s, "Yes", "Legendary Fiend"); Until(s, 0); c(h.Var("modatk") == 3700, $"modatk {h.Var("modatk")}");
        });

        T("COPY Phantom of Chaos: never battle damage to the opponent, attacking or attacked", c =>
        {
            foreach (bool copy in new[] { false, true })
            foreach (bool mine in new[] { false, true })
            {
                var s = T3(new[] { Phantom, Skull }, new[] { Knight }); var ph = Put(s, 0, Phantom); Gy(s, 0, Skull);
                if (copy) { var k = Gy(s, 1, Knight); s.D.P(1).Grave.Remove(k); s.D.P(0).Grave.Add(k); s.D.RefreshPrompt(); Use(s, Phantom, Knight); c(Scripts.NameOf(ph) == Knight, "name not copied"); }
                ph.Vars["modatk"] = 2000; s.D.Seq++;
                int lp = Lp(s, 1);
                if (mine) { var e = Put(s, 1, "Mystical Elf"); e.Vars["modatk"] = 100; s.D.Seq++; ToBattle(s); s.Do(Act.Attack, null, "Mystical Elf"); Go(s); c(e.Loc == Loc.Grave, "attack didn't happen"); }
                else Direct(s, Phantom);
                c(Lp(s, 1) == lp, $"copied {copy}, target {mine}: {lp - Lp(s, 1)} damage");
            }
        });
        T("COPY Phantom of Chaos: you still take battle damage", c =>
        {
            var s = T3(new[] { Phantom }, new[] { Knight, Skull }); Put(s, 0, Phantom); var k = Gy(s, 1, Knight); s.D.P(1).Grave.Remove(k); s.D.P(0).Grave.Add(k); Put(s, 1, Skull);
            Use(s, Phantom, Knight); int lp = Lp(s, 0); ToBattle(s); s.Do(Act.Attack, null, Skull); Go(s); c(Lp(s, 0) < lp, "no damage to its controller");
        });

        T("COPY Hermos: takes the name, and copying doesn't use up the borrowed effect", c =>
        {
            var s = T3(new[] { Hermos, "Embodiment of Apophis", Bird }, new[] { Skull }); var h = Put(s, 0, Hermos); Put(s, 1, Skull); Gy(s, 0, Bird);
            h.Vars["modatk"] = 3000; s.D.Seq++;
            s.EndTurn(); Go(s); ToBattle(s); s.Do(Act.Attack, Skull, Hermos); Go(s, "Yes", Bird);
            c(Scripts.NameOf(h) == Bird, $"name {Scripts.NameOf(h)}"); c(h.Loc == Loc.Monster, "Hermos died");
            Until(s, 0); c(Can(s, Hermos), "effect not there in my next turn"); c(Scripts.NameOf(h) == Bird, "name gone too early");
            Until(s, 1); c(Scripts.NameOf(h) == Hermos && s.D.S(h) == Scripts.Get(h.Data), "not ended after my End Phase");
        });

        T("COPY Slash Draw: 1 per turn, by name, also when negated", c =>
        {
            foreach (bool negated in new[] { false, true })
            {
                var s = T3(new[] { Slash, Slash }, new[] { "Magic Jammer", Skull }); Hand(s, 0, Slash, Slash, "Mystical Elf", "Mystical Elf"); 
                if (negated) { SetTrap(s, 1, "Magic Jammer"); Hand(s, 1, Skull); }
                s.D.RefreshPrompt(); s.Do(Act.Activate, Slash);
                if (s.D.Pending is { Kind: Ask.Pick }) s.Pick("Mystical Elf");
                if (negated) { while (s.Has(Ask.Respond) && !Offers(s, "Magic Jammer")) s.Pass(); s.Respond("Magic Jammer"); }
                Go(s); c(s.D.P(0).Hand.Any(k => k.Name == Slash), "no second copy to test"); c(!Can(s, Slash), $"second one offered (negated {negated})");
                Until(s, 0); c(Can(s, Slash), "not back next turn");
            }
        });

        T("COPY Goddess Bow: negates their first effect of the Battle Phase, then a second attack", c =>
        {
            const string Sak = "Sakuretsu Armor", Ox = "Battle Ox";
            var s = new Sc(new[] { Ox }, new[] { Sak, Sak }, classic: false, extra0: new[] { "Goddess Bow" }); Go(s); s.EndTurn(); Go(s); s.EndTurn(); Go(s); Hand(s, 0); Hand(s, 1);
            var ox = Put(s, 0, Ox); var bow = s.D.P(0).Extra.First(); s.D.Place(bow, 0, Loc.Spell); bow.FaceUp = true; bow.EquippedTo = ox; bow.Vars["bow"] = 1;
            SetTrap(s, 1, Sak); SetTrap(s, 1, Sak); int lp = Lp(s, 1);
            ToBattle(s); s.Do(Act.Attack, Ox, "direct"); while (s.Has(Ask.Respond) && !Offers(s, Sak)) s.Pass(); s.Respond(Sak); Go(s);
            c(ox.OnField && lp - Lp(s, 1) == 1700, "the first one wasn't negated"); c(CanHit(s, Ox), "no second attack");
            s.Do(Act.Attack, Ox, "direct"); while (s.Has(Ask.Respond) && !Offers(s, Sak)) s.Pass(); s.Respond(Sak); Go(s); c(!ox.OnField, "the second one was negated too");
        });

        T("COPY Timaeus the Knight of Destiny: Knights from the hand, Deck and GY", c =>
        {
            foreach (var where in new[] { "deck", "hand", "gy", "mixed", "two", "no" })
            {
                var s = new Sc(where == "two" ? knights.Take(2).ToArray() : knights, new[] { Skull }, classic: false, extra0: new[] { Dest }); Go(s); s.EndTurn(); Go(s); s.EndTurn(); Go(s); Hand(s, 0); Hand(s, 1);
                if (where == "hand") Hand(s, 0, knights);
                void Dead(string k) { s.D.Flags[$"proper{Gy(s, 0, k).Uid}"] = 1; }   // they were there once: Timaeus is made of them
                if (where == "gy") foreach (var k in knights) Dead(k);
                if (where == "mixed") { Hand(s, 0, knights[0]); Dead(knights[1]); }
                var t = Put(s, 0, Dest); t.Vars["modatk"] = -9000; s.D.Seq++; Put(s, 1, Skull);
                ToBattle(s); s.Do(Act.Attack, Dest, Skull);
                for (int g = 0; g < 100 && s.D.Pending is { Kind: not (Ask.Main or Ask.Battle) } p; g++)
                    if (p.Kind == Ask.YesNo && p.Text.Contains("Legendary Knight")) { if (where == "no") s.No(); else s.Yes(); }
                    else if (p.Kind == Ask.Respond) s.Pass();
                    else s.D.Submit(new Command(p.Player, Enumerable.Range(0, Math.Max(1, p.Min)).ToArray()));
                int n = s.D.P(0).MonstersOnField.Count(m => knights.Contains(m.Name));
                c(!t.OnField, "Timaeus survived"); c(n == (where is "two" or "no" ? 0 : 3), $"{where}: {n} Knights");
            }
        });

        // ---- the lab's WRONG picks (2026-12-31)
        const string Jet = "Jetroid", Mak = "Makyura the Destructor", Mirror = "Mirror Force", Sakur = "Sakuretsu Armor", Venno = "Vennominaga the Deity of Poisonous Snakes", Mole = "Eucalyptus Mole", Final = "Final Attack Orders";
        // passes until `p` is asked for an answer with `card` in it; false when the windows are over
        static bool Asked(Sc s, string card) { for (int g = 0; g < 30 && s.Has(Ask.Respond); g++) { if (Offers(s, card)) return true; s.Pass(); } return false; }

        T("COPY Jetroid attacked: Traps from the hand, more than one, only in that window", c =>
        {
            var s = T3(new[] { Jet, Mirror, Sakur, "Battle Ox" }, new[] { Skull, Skull }); var jet = Put(s, 0, Jet); var ox = Put(s, 0, "Battle Ox"); Hand(s, 0, Mirror, Sakur); Put(s, 1, Skull); Put(s, 1, Skull);
            s.EndTurn(); Go(s); ToBattle(s);
            s.Do(Act.Attack, Skull, "Battle Ox"); c(!Asked(s, Mirror), "offered when another monster is attacked"); Go(s);
            s.Do(Act.Attack, Skull, Jet); c(Asked(s, Mirror), "no Trap offered from the hand"); if (!Offers(s, Mirror)) return;
            s.Respond(Mirror); c(Asked(s, Sakur), "no second Trap in the same window"); Go(s);
            c(!s.D.P(1).MonstersOnField.Any() && jet.OnField, "Mirror Force did nothing"); c(s.D.P(0).Grave.Any(k => k.Name == Mirror), "Mirror Force not in the GY");
        });
        T("COPY Jetroid and Makyura in a duel by the classic rules, as the game plays them", c =>
        {
            foreach (var who in new[] { Jet, Mak })
            {
                var s = new Sc(new[] { who, Mirror }, new[] { Skull, Skull }, classic: true); Go(s); s.EndTurn(); Go(s); s.EndTurn(); Go(s); Put(s, 0, who); Hand(s, 0, Mirror); Hand(s, 1); Put(s, 1, Skull); Put(s, 1, Skull);
                s.EndTurn(); Go(s); ToBattle(s); s.Do(Act.Attack, Skull, who);
                if (who == Mak) { Go(s); s.Do(Act.Attack, Skull, "direct"); }
                c(s.D.Classic && Asked(s, Mirror), $"{who}: no Trap offered from the hand");
            }
        });
        T("COPY Jetroid negated or face-down: no Trap from the hand", c =>
        {
            foreach (bool down in new[] { false, true })
            {
                var s = T3(new[] { Jet, Mirror }, new[] { Skull, "Skill Drain" }); var jet = Put(s, 0, Jet); Hand(s, 0, Mirror); Put(s, 1, Skull);
                if (down) s.D.TurnDown(jet); else { var sd = SetTrap(s, 1, "Skill Drain"); sd.FaceUp = true; s.D.Seq++; }
                s.EndTurn(); Go(s); ToBattle(s); s.Do(Act.Attack, Skull, down ? null : Jet); c(!Asked(s, Mirror), $"offered (face-down {down})");
            }
        });
        T("COPY Makyura destroyed in their turn: 1 Trap from the hand, then no more", c =>
        {
            var s = T3(new[] { Mak, Mirror, Sakur }, new[] { Skull, Skull, Skull }); Put(s, 0, Mak); Hand(s, 0, Mirror, Sakur); for (int i = 0; i < 3; i++) Put(s, 1, Skull);
            s.EndTurn(); Go(s); ToBattle(s); s.Do(Act.Attack, Skull, Mak); c(!Asked(s, Mirror), "offered before it was destroyed"); Go(s);
            s.Do(Act.Attack, Skull, "direct"); c(Asked(s, Sakur), "no Trap offered from the hand"); if (!Offers(s, Sakur)) return;
            s.Respond(Sakur); c(!Asked(s, Mirror), "a second Trap in the same chain"); Go(s);
            if (CanHit(s, Skull)) { s.Do(Act.Attack, Skull, "direct"); c(!Asked(s, Mirror), "a second Trap in the turn"); }
        });
        T("COPY a Trap used through Jetroid doesn't use up Makyura's", c =>
        {
            var s = T3(new[] { Jet, Mirror, Sakur, Mak }, new[] { Skull, Skull }); Put(s, 0, Jet); Hand(s, 0, Mirror, Sakur); Put(s, 1, Skull); Put(s, 1, Skull);
            s.EndTurn(); Go(s); ToBattle(s); s.D.TurnFlags.Add("traphand0"); s.Do(Act.Attack, Skull, Jet); if (!Asked(s, Sakur)) { c(false, "not offered"); return; }
            s.Respond(Sakur); Go(s); c(s.D.TurnFlags.Contains("traphand0"), "used up");
        });
        T("COPY Final Attack Orders turns each monster once", c =>
        {
            var s = T3(new[] { Final, "Battle Ox", "Mystical Elf" }, new[] { Skull, "Mystical Elf" }); foreach (var m in new[] { Put(s, 0, "Battle Ox"), Put(s, 0, "Mystical Elf"), Put(s, 1, Skull), Put(s, 1, "Mystical Elf") }) m.Defense = true;
            SetTrap(s, 0, Final); var turned = new List<Card>(); s.D.OnEvent += e => { if (e.Kind == EvKind.PositionChanged) turned.Add(e.Card!); };
            Use(s, Final); c(s.D.FaceUpMonsters.Count() == 4 && s.D.FaceUpMonsters.All(m => m.Attack), "not all turned"); c(turned.Count == 4 && turned.Distinct().Count() == 4, $"turned {string.Join(", ", turned.Select(m => m.Name))}");
        });
        T("COPY Eucalyptus Mole destroyed: non-Effect Beasts gain their DEF until the end of the next turn, wherever the Mole is", c =>
        {
            var s = T3(new[] { Mole, "Silver Fang", "Big Koala", "Battle Ox" }, new[] { Skull, "Silver Fang" }); var mole = Put(s, 0, Mole); var fang = Put(s, 0, "Silver Fang"); var ox = Put(s, 0, "Battle Ox"); var theirs = Put(s, 1, "Silver Fang"); Put(s, 1, Skull);
            int was = s.D.Atk(fang), oxWas = s.D.Atk(ox), def = fang.Data.Def;
            ToBattle(s); s.Do(Act.Attack, Mole, Skull); Go(s, "Yes", "Big Koala"); var koala = s.D.P(0).MonstersOnField.FirstOrDefault(m => m.Name == "Big Koala");
            c(!mole.OnField && koala != null, "no Big Koala"); if (koala == null) return;
            void All(bool on, string when) { c(s.D.Atk(fang) == was + (on ? def : 0), $"{when}: Silver Fang {s.D.Atk(fang)}"); c(s.D.Atk(koala) == koala.Data.Atk + (on ? koala.Data.Def : 0), $"{when}: Big Koala {s.D.Atk(koala)}"); c(s.D.Atk(theirs) == was && s.D.Atk(ox) == oxWas, $"{when}: another monster gained"); }
            All(true, "at once"); s.D.P(0).Grave.Remove(mole); s.D.P(0).Banished.Add(mole); mole.Loc = Loc.Banished; s.D.Seq++; All(true, "Mole banished");
            s.EndTurn(); Go(s); All(true, "their turn"); s.EndTurn(); Go(s); All(false, "my next turn");
        });
        T("COPY Prohibition: every name offered is a real one, and the declared card can't be used", c =>
        {
            var s = T3(new[] { "Prohibition", "Pot of Greed" }, none); Hand(s, 0, "Prohibition", "Pot of Greed"); s.D.RefreshPrompt(); s.Do(Act.Activate, "Prohibition");
            var p = s.D.Pending!; c(p.Kind == Ask.Choose && p.Options.All(o => !string.IsNullOrWhiteSpace(o.Text)), "a blank name is offered");
            s.D.Submit(new Command(0, new[] { p.Options.FindIndex(o => o.Text == "Pot of Greed") })); Go(s); c(!Can(s, "Pot of Greed"), "Pot of Greed can still be activated");
        });
        T("COPY Eucalyptus Mole: the gift is the original DEF as it is now (Shield & Sword)", c =>
        {
            var s = T3(new[] { "Silver Fang", "Shield & Sword" }, none); var f = Put(s, 0, "Silver Fang"); s.D.Flags["eucalyptus0"] = s.D.Turn + 1; Hand(s, 0, "Shield & Sword"); c(s.D.Atk(f) == 2000, $"before {s.D.Atk(f)}");
            Use(s, "Shield & Sword"); c(s.D.Atk(f) == 800 + 1200, $"after {s.D.Atk(f)}");
        });
        T("COPY Vennominaga: a counter each time she deals battle damage, the third wins, coming back gives none", c =>
        {
            var s = T3(new[] { Venno, "Mystical Elf" }, new[] { Skull }); var v = Put(s, 0, Venno); v.Vars["modatk"] = 100; s.D.Seq++;
            s.D.Flags[$"hiss{v.Uid}"] = 3;
            for (int n = 1; n <= 3; n++)
            {
                Direct(s, Venno); c(v.Counters("hyper") == n, $"{v.Counters("hyper")} counters after hit {n}"); c(s.D.Over == (n == 3), $"duel over after {n}: {s.D.Over}");
                if (n == 3 || s.D.Over) break; Until(s, 0);
            }
        });
    }
}
