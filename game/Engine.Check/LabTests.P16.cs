using PoC.Engine;
using Sc = PoC.Check.Scenarios.Sc;

namespace PoC.Check;

/// 3.0 expansion, patch 16: every card of the groups "Negate (Counter Traps etc.)" and "Phase triggers" against its text.
static partial class LabTests
{
    static void Patch16(Action<string, Action<Action<bool, string>>> T)
    {
        const string Skull = "Summoned Skull", Kuri = "Kuriboh", Mst = "Mystical Space Typhoon", Reborn = "Monster Reborn", Jar = "Jar of Greed", Hole = "Dark Hole", Pot = "Pot of Greed", Moon = "Book of Moon", Elf = "Mystical Elf", Axe = "Axe Raider",
            Cyber = "Cyber Dragon", Hin = "Hinotama", Sangan = "Sangan", Neo = "Neo the Magic Swordsman", Captain = "Marauding Captain", Emp = "By Order of the Emperor", Rug = "Pulling the Rug", Ops = "Royal Oppression", Meisei = "Sealmaster Meisei";
        string[] none = Array.Empty<string>();
        Card Up(Sc s, int p, string n) => SetTrap(s, p, n, up: true);
        void Turn(Sc s, int n = 1) { while (n-- > 0) { s.EndTurn(); Go(s); } }
        bool May(Sc s, Act a, string card) { s.D.RefreshPrompt(); return s.D.Pending!.Options.Any(o => o.Act == a && o.Card?.Name == card); }
        // it is `p`'s turn 3+, with these cards in hand
        void Start(Sc s, Act a, string card) { s.D.RefreshPrompt(); s.Do(a, card); }
        // `card` activated on my turn; the opponent answers with `trap` (Set): was it offered?
        bool Answer(Sc s, Act a, string card, string trap, params string[] want)
        {
            Start(s, a, card); bool used = false; var w = want.ToList();
            for (int g = 0; g < 200 && s.D.Pending is { Kind: not (Ask.Main or Ask.Battle) } p; g++)
            {
                if (!used && p.Kind == Ask.Respond && Offers(s, trap)) { used = true; s.Respond(trap); continue; }
                int i = p.Kind == Ask.Pick ? p.Options.FindIndex(o => o.Card != null && w.Contains(o.Card.Name)) : -1;
                if (i >= 0 && p.Min <= 1) { w.Remove(p.Options[i].Card!.Name); s.D.Submit(new Command(p.Player, new[] { i })); } else Step(s);
            }
            return used;
        }
        Sc Vs(string[] mine, string trap, params string[] also) { var s = T3(mine, new[] { trap }.Concat(also).ToArray()); SetTrap(s, 1, trap); return s; }
        bool Played(string card, string trap, Action<Sc>? board = null, params string[] also)
        {
            var s = Vs(new[] { card, Skull, Kuri, Jar }.Concat(also).ToArray(), trap, Skull, Kuri, Jar, "Banner of Courage"); Hand(s, 0, card, Kuri, Jar); board?.Invoke(s);
            if (!Can(s, card)) throw new Exception($"BOARD {card} can't be activated"); return Answer(s, Act.Activate, card, trap);
        }

        T("P16 Armor Break", c =>
        {
            const string Eq = "Axe of Despair"; var s = Vs(new[] { Eq, Skull, Pot }, "Armor Break"); Put(s, 0, Skull); Hand(s, 0, Eq); c(Answer(s, Act.Activate, Eq, "Armor Break") && InGy(s, 0, Eq) && s.D.Atk(s.Mon(0, Skull)!) == 2500, "negates an Equip"); c(!Played(Pot, "Armor Break"), "not Pot");
        });
        T("P16 Black Horn of Heaven", c =>
        {
            const string n = "Black Horn of Heaven"; var s = Vs(new[] { Cyber }, n, Skull); Put(s, 1, Skull); Hand(s, 0, Cyber); c(May(s, Act.Special, Cyber), "BOARD"); c(Answer(s, Act.Special, Cyber, n) && InGy(s, 0, Cyber), "Cyber Dragon's Summon");
            var r = Vs(new[] { Reborn, Skull }, n); Gy(r, 0, Skull); Hand(r, 0, Reborn); c(!Answer(r, Act.Activate, Reborn, n) && r.Mon(0, Skull) != null, "not what an effect Summons"); var k = Vs(new[] { Neo }, n); Hand(k, 0, Neo); c(!Answer(k, Act.Summon, Neo, n), "not a Normal Summon");
        });
        T("P16 By Order of the Emperor", c =>
        {
            const string Gad = "Green Gadget", Red = "Red Gadget"; var s = T3(new[] { Gad, Red, Kuri, Kuri }, new[] { Emp, Kuri }); Up(s, 1, Emp); Hand(s, 0, Gad); int h = s.D.P(1).Hand.Count; Start(s, Act.Summon, Gad); Go(s);
            c(!Holds(s, 0, Red) && s.D.P(0).Hand.Count == 1 && s.Mon(0, Gad) != null, $"negated, its player draws 1 ({string.Join(",", s.D.P(0).Hand.Select(k => k.Name))})"); c(s.D.P(1).Hand.Count == h, "not the Emperor's player");
            var no = T3(new[] { Gad, Red, Kuri }, new[] { Emp }); SetTrap(no, 1, Emp); Hand(no, 0, Gad); Start(no, Act.Summon, Gad); Go(no); c(Holds(no, 0, Red), "face-down: nothing");
            var b = T3(new[] { "Breaker the Magical Warrior", Jar }, new[] { Emp, Jar }); SetTrap(b, 1, Jar); Put(b, 0, "Breaker the Magical Warrior").Vars["ctr:spell"] = 1; Up(b, 1, Emp); c(Can(b, "Breaker the Magical Warrior"), "BOARD"); Use(b, "Breaker the Magical Warrior", Jar); c(InGy(b, 1, Jar), "not Breaker's ignition effect");
        });
        T("P16 Pulling the Rug", c =>
        {
            const string Gad = "Green Gadget", Red = "Red Gadget"; var s = Vs(new[] { Gad, Red, Kuri }, Rug); Hand(s, 0, Gad); c(Answer(s, Act.Summon, Gad, Rug) && InGy(s, 0, Gad) && !Holds(s, 0, Red), "Green Gadget negated and destroyed");
            var p = Vs(new[] { Gad, Red, Kuri }, Rug); Hand(p, 0, Gad); Start(p, Act.Summon, Gad); Go(p); c(Holds(p, 0, Red) && p.Mon(0, Gad) != null && InGy(p, 1, Rug) == false, "passed: the effect resolves"); c(p.D.Pending!.Kind == Ask.Main && p.D.Chain.Count == 0, "chain closed");
            var e = Vs(new[] { Gad, Kuri }, Rug); Hand(e, 0, Gad); c(!Answer(e, Act.Summon, Gad, Rug), "no Red Gadget left: no effect to negate"); var v = Vs(new[] { Neo }, Rug); Hand(v, 0, Neo); c(!Answer(v, Act.Summon, Neo, Rug), "not a Normal Monster");
            var b = Vs(new[] { "Breaker the Magical Warrior", Kuri }, Rug, Jar); SetTrap(b, 1, Jar); Put(b, 0, "Breaker the Magical Warrior").Vars["ctr:spell"] = 1; c(Can(b, "Breaker the Magical Warrior") && !Answer(b, Act.Activate, "Breaker the Magical Warrior", Rug), "not Breaker's ignition effect");
            var w = Vs(new[] { Kuri, "King Tiger Wanghu" }, Rug); Put(w, 0, "King Tiger Wanghu"); Hand(w, 0, Kuri); c(Answer(w, Act.Summon, Kuri, Rug) && InGy(w, 0, "King Tiger Wanghu") && w.Mon(0, Kuri) != null, "another monster's effect: that one is destroyed");
            var k = Vs(new[] { Captain, Neo, Kuri }, Rug); Hand(k, 0, Captain, Kuri); Start(k, Act.Summon, Captain); Go(k, Kuri); c(k.Mon(0, Kuri) != null, "Marauding Captain on the chain still Summons");
        });
        T("P16 Counter Counter", c =>
        {
            const string n = "Counter Counter", Tools = "Seven Tools of the Bandit"; var s = T3(new[] { Jar, n }, new[] { Tools }); SetTrap(s, 0, Jar); SetTrap(s, 0, n); SetTrap(s, 1, Tools); int h = s.D.P(0).Hand.Count; Start(s, Act.Activate, Jar); for (int g = 0; g < 9 && !CanRespond(s, Tools); g++) Go1(s); s.Respond(Tools);
            c(With(s, n) && InGy(s, 1, Tools) && s.D.P(0).Hand.Count == h + 1, "Seven Tools negated"); c(!Played(Jar, n, b => SetTrap(b, 0, Jar)), "not a Normal Trap");
        });
        T("P16 Curse of Royal", c =>
        {
            const string n = "Curse of Royal"; void Foe(Sc s) { SetTrap(s, 1, Jar); }
            foreach (var (card, yes) in new[] { (Mst, true), ("Twister", true), ("Nobleman of Extermination", true), ("Heavy Storm", false), (Pot, false), ("Hinotama", false) })
                c(Played(card, n, s => { if (card == "Twister") Up(s, 1, "Banner of Courage"); else Foe(s); }) == yes, $"{card}: {(yes ? "" : "not ")}negated");
        });
        T("P16 Dark Bribe", c =>
        {
            var s = Vs(new[] { Pot, Kuri, Kuri, Kuri }, "Dark Bribe"); Hand(s, 0, Pot); c(Answer(s, Act.Activate, Pot, "Dark Bribe") && s.D.P(0).Hand.Count == 1 && InGy(s, 0, Pot), "negated, 1 card"); var m = Vs(new[] { "Exiled Force", Kuri }, "Dark Bribe", Skull); Put(m, 0, "Exiled Force"); Put(m, 1, Skull); c(!Answer(m, Act.Activate, "Exiled Force", "Dark Bribe"), "not a monster effect");
        });
        T("P16 Destruction Jammer", c =>
        {
            const string n = "Destruction Jammer"; void Foe(Sc s) { Put(s, 1, Skull); SetTrap(s, 1, Jar); Hand(s, 1, Kuri); }
            foreach (var (card, yes) in new[] { (Hole, true), ("Fissure", true), (Pot, false), ("Heavy Storm", false), (Mst, false) }) c(Played(card, n, Foe) == yes, $"{card}: {(yes ? "" : "not ")}negated");
            bool Break(string at) { var s = Vs(new[] { "Raigeki Break", Kuri }, n, Skull, Jar, Kuri); SetTrap(s, 0, "Raigeki Break"); Foe(s); Hand(s, 0, Kuri); return Answer(s, Act.Activate, "Raigeki Break", n, Kuri, at); }
            c(Break(Skull), "Raigeki Break on a monster"); c(!Break(Jar), "Raigeki Break on a Trap");
            var e = Vs(new[] { "Exiled Force" }, n, Skull, Kuri); Put(e, 0, "Exiled Force"); Put(e, 1, Skull); Hand(e, 1, Kuri); c(Answer(e, Act.Activate, "Exiled Force", n) && e.Mon(1, Skull) != null && InGy(e, 1, Kuri), "Exiled Force"); var h = Vs(new[] { Hole }, n, Skull); Put(h, 1, Skull); Hand(h, 0, Hole); Hand(h, 1); c(!Answer(h, Act.Activate, Hole, n), "no card to discard");
        });
        T("P16 Scrap-Iron Scarecrow", c =>
        {
            const string n = "Scrap-Iron Scarecrow"; var s = Vs(new[] { Axe, Skull }, n); Put(s, 0, Axe); Put(s, 0, Skull); int lp = Lp(s, 1); ToBattle(s); s.D.RefreshPrompt(); var o = s.D.Pending!.Options.FindIndex(k => k.Act == Act.Attack && k.Card?.Name == Axe); s.D.Submit(new Command(0, new[] { o })); c(With(s, n), "BOARD offered"); c(Lp(s, 1) == lp, "attack negated");
            var t = s.D.P(1).SpellsOnField.First(); c(t.Name == n && !t.FaceUp, "Set again"); o = s.D.Pending!.Options.FindIndex(k => k.Act == Act.Attack && k.Card?.Name == Skull); s.D.Submit(new Command(0, new[] { o })); c(!With(s, n) && Lp(s, 1) == lp - 2500, "not twice this turn");
        });
        T("P16 Energy-Absorbing Monolith", c =>
        {
            const string n = "Energy-Absorbing Monolith"; var s = Vs(new[] { Hin, "Ookazi", Kuri }, n); Hand(s, 0, Hin); int lp = Lp(s, 1); c(Answer(s, Act.Activate, Hin, n) && Lp(s, 1) == lp + 500, $"+500 ({Lp(s, 1) - lp})"); Hand(s, 0, "Ookazi"); Use(s, "Ookazi"); c(Lp(s, 1) == lp + 500 - 800, "only that effect"); c(!Played(Pot, n), "no damage");
            const string Ring = "Ring of Destruction"; var r = Vs(new[] { Ring }, n, Axe); SetTrap(r, 0, Ring); Put(r, 1, Axe); lp = Lp(r, 1); c(Answer(r, Act.Activate, Ring, n) && Lp(r, 1) == lp + 1700, $"Ring of Destruction ({Lp(r, 1) - lp})"); c(Lp(r, 0) == 8000 - 1700, "its user still takes it");
        });
        T("P16 Trap of Board Eraser", c =>
        {
            const string n = "Trap of Board Eraser"; var s = Vs(new[] { Hin, "Ookazi", Kuri, Jar }, n); Hand(s, 0, Hin, Kuri); int lp = Lp(s, 1); c(Answer(s, Act.Activate, Hin, n) && Lp(s, 1) == lp && InGy(s, 0, Kuri), "no damage, 1 discarded"); Hand(s, 0, "Ookazi"); Use(s, "Ookazi"); c(Lp(s, 1) == lp - 800, "only that effect");
            var b = Vs(new[] { "Banner of Courage", Kuri }, n); Hand(b, 0, "Banner of Courage"); c(!Answer(b, Act.Activate, "Banner of Courage", n), "nothing");
        });
        T("P16 Forced Back", c =>
        {
            const string n = "Forced Back"; var s = Vs(new[] { Neo, Cyber }, n, Skull); Hand(s, 0, Neo); c(Answer(s, Act.Summon, Neo, n) && Holds(s, 0, Neo), "back to the hand"); c(!May(s, Act.Summon, Neo), "the Normal Summon is spent"); var y = Vs(new[] { Cyber }, n, Skull); Put(y, 1, Skull); Hand(y, 0, Cyber); c(!Answer(y, Act.Special, Cyber, n), "not a Special Summon");
            var f = Vs(new[] { Elf }, n); Put(f, 0, Elf, set: true); c(Answer(f, Act.FlipSummon, Elf, n) && Holds(f, 0, Elf), "a Flip Summon");
        });
        T("P16 Goblin Out of the Frying Pan", c =>
        {
            const string n = "Goblin Out of the Frying Pan"; var s = Vs(new[] { Pot, Kuri }, n); Hand(s, 0, Pot); c(Answer(s, Act.Activate, Pot, n) && Holds(s, 0, Pot) && s.D.P(0).Hand.Count == 1 && Lp(s, 1) == 7500, "back in the hand, 500 LP"); c(!Played(Jar, n, b => SetTrap(b, 0, Jar)), "not a Trap");
        });
        T("P16 Judgment of the Pharaoh", c =>
        {
            const string n = "Judgment of the Pharaoh", Yu = "Yu-Jo Friendship", Un = "Unity"; var s = T3(new[] { n, Yu, Un }, new[] { Neo, Jar, Pot, Sangan, Hole }); SetTrap(s, 0, n); c(!Can(s, n), "neither in the GY"); Gy(s, 0, Yu); Turn(s); Hand(s, 1, Neo, Pot, Hole); Put(s, 1, Sangan); int lp = Lp(s, 0); s.D.RefreshPrompt();
            c(May(s, Act.Summon, Neo), "BOARD may Summon"); s.Do(Act.Activate, Pot); c(With(s, n) && Lp(s, 0) == lp / 2, "BOARD used, half LP"); c(!May(s, Act.Summon, Neo) && !May(s, Act.Set, Neo), "no Summon or Set"); int h = s.D.P(1).Hand.Count; Use(s, Hole); c(s.D.P(1).Hand.Count == h - 1, "Sangan's effect can't be activated"); Turn(s, 2); Hand(s, 1, Neo); c(May(s, Act.Summon, Neo), "this turn only");
            var u = T3(new[] { n, Un, Yu }, new[] { "Banner of Courage", Pot, Jar, Axe }); Gy(u, 0, Un); SetTrap(u, 0, n); SetTrap(u, 1, "Messenger of Peace" is var _ ? Jar : Jar); var ban = Up(u, 1, "Banner of Courage"); Turn(u); Hand(u, 1, Pot); c(!u.D.Negated(ban), "BOARD"); Turn(u); Use(u, n); c(u.D.Negated(ban), "their Spells are negated"); c(!u.D.CanActivate(u.D.P(1).SpellsOnField.First(k => k.Name == Jar), 1), "nor activated"); Turn(u); c(!u.D.Negated(ban), "until the end of the turn");
        });
        T("P16 Triangle Ecstasy Spark", c =>
        {
            const string n = "Triangle Ecstasy Spark", Sis = "Harpie Lady Sisters", Decree = "Royal Decree"; var s = T3(new[] { n, Sis }, new[] { "Gravity Bind", Jar }); var h = Put(s, 0, Sis); var g = Up(s, 1, "Gravity Bind"); SetTrap(s, 1, Jar); Hand(s, 0, n); Use(s, n); c(s.D.Atk(h) == 2700 && s.D.Negated(g), "2700, Traps negated"); c(!s.D.CanActivate(s.D.P(1).SpellsOnField.First(k => k.Name == Jar), 1), "no Traps"); Turn(s); c(s.D.Atk(h) == 1950 && !s.D.Negated(g), "until the end of the turn");
        });
        foreach (var (mirror, mine, other) in new[] { ("Light-Imprisoning Mirror", "Shining Angel", Sangan), ("Shadow-Imprisoning Mirror", Sangan, "Shining Angel") })
            T("P16 " + mirror, c =>
            {
                bool Works(string m, bool up) { var s = T3(new[] { m, "Shining Angel", Kuri }, new[] { mirror, Hole, "Blue-Eyes White Dragon" }); Hand(s, 0); Put(s, 0, m); if (up) Up(s, 1, mirror); Put(s, 1, "Blue-Eyes White Dragon"); Turn(s); int h = s.D.P(0).Hand.Count, f = s.D.P(0).MonstersOnField.Count(); s.D.RefreshPrompt(); Hit(s, "Blue-Eyes White Dragon", m, "Shining Angel", Kuri); return s.D.P(0).Hand.Count > h || s.D.P(0).MonstersOnField.Count() == f; }
                c(Works(mine, false), $"BOARD {mine} works"); c(!Works(mine, true), $"{mine}'s trigger is negated"); c(Works(other, true), $"{other}'s isn't");
                string ign = mirror[0] == 'L' ? "Chaos Sorcerer" : "Exiled Force"; string hurt = mirror[0] == 'L' ? "Jinzo #7" : "Dark Magician";
                var hand = T3(new[] { mirror[0] == 'L' ? "Electric Virus" : "Marionette Mite" }, new[] { mirror, mirror[0] == 'L' ? "Cyber Dragon" : Skull }); string thief = mirror[0] == 'L' ? "Electric Virus" : "Marionette Mite", prey = mirror[0] == 'L' ? "Cyber Dragon" : Skull; Put(hand, 1, prey); Up(hand, 1, mirror); Hand(hand, 0, thief); Use(hand, thief, prey); c(hand.Mon(0, prey) != null, "not an effect activated in the hand");
            });
        T("P16 Royal Oppression", c =>
        {
            var s = T3(new[] { Cyber, Reborn, Skull, Neo }, new[] { Ops, Skull }); Put(s, 1, Skull); Up(s, 1, Ops); Hand(s, 0, Cyber); c(Answer(s, Act.Special, Cyber, Ops) && InGy(s, 0, Cyber) && Lp(s, 1) == 7200, "its player: Cyber Dragon"); Gy(s, 0, Skull); Hand(s, 0, Reborn, Neo); c(Answer(s, Act.Activate, Reborn, Ops) && InGy(s, 0, Reborn) && s.Mon(0, Skull) == null && Lp(s, 1) == 6400, "Monster Reborn negated"); c(!Answer(s, Act.Summon, Neo, Ops), "not a Normal Summon");
            var o = T3(new[] { Kuri }, new[] { Ops, Cyber, Pot }); Up(o, 1, Ops); Put(o, 0, Kuri); Turn(o); Hand(o, 1, Cyber, Pot); c(!Answer(o, Act.Activate, Pot, Ops), "not Pot of Greed"); Hand(o, 1, Cyber); c(May(o, Act.Special, Cyber), "BOARD"); o.Do(Act.Special, Cyber);
            bool other = false; for (int g = 0; g < 9 && o.D.Pending is { Kind: not Ask.Main } p; g++) { if (p.Player == 0 && Offers(o, Ops)) { o.Respond(Ops); other = true; break; } Go1(o); } Go(o); c(other && InGy(o, 1, Cyber) && Lp(o, 0) == 7200 && Lp(o, 1) == 8000, $"the other player too, paying their own LP ({Lp(o, 0)}/{Lp(o, 1)})");
        });
        T("P16 Royal Surrender", c => { const string n = "Royal Surrender"; bool P(string t) { var s = Vs(new[] { t, Skull }, n); if (t == "Call Of The Haunted") Gy(s, 0, Skull); SetTrap(s, 0, t); return Answer(s, Act.Activate, t, n); } c(P("Gravity Bind") && P("Call Of The Haunted"), "Continuous Traps"); c(!P(Jar), "not a Normal Trap"); });
        T("P16 Spell-Stopping Statute", c => { const string n = "Spell-Stopping Statute"; c(Played("Banner of Courage", n) && !Played(Pot, n), "only a Continuous Spell"); });
        T("P16 Spell Vanishing", c =>
        {
            const string n = "Spell Vanishing"; var s = Vs(new[] { Pot, Pot, Pot, Kuri }, n, Kuri, Jar, Skull); Hand(s, 0, Pot, Pot); Hand(s, 1, Kuri); c(!Answer(s, Act.Activate, Pot, n), "needs 2 cards"); s = Vs(new[] { Pot, Pot, Pot, Kuri }, n, Kuri, Jar, Skull); Hand(s, 0, Pot, Pot); Hand(s, 1, Kuri, Jar);
            c(Answer(s, Act.Activate, Pot, n) && s.D.P(0).Grave.Count(k => k.Name == Pot) == 3 && s.D.P(1).Hand.Count == 0, "all 3 Pots");
        });
        T("P16 Summon Limit", c =>
        {
            const string n = "Summon Limit", Goat = "Scapegoat"; var s = T3(new[] { Reborn, Neo, Skull, Kuri, n, Cyber }, new[] { n, Kuri }); var kb = Put(s, 1, Kuri); SetTrap(s, 1, n); Gy(s, 0, Skull); Hand(s, 0, Reborn, Neo); Use(s, Reborn, Skull); Start(s, Act.Summon, Neo); Go(s); c(s.Mon(0, Skull) != null && s.Mon(0, Neo) != null, "BOARD 2 Summons"); foreach (var m in s.D.P(0).MonstersOnField.ToList()) { s.D.P(0).Monsters[Array.IndexOf(s.D.P(0).Monsters, m)] = null; m.Loc = Loc.Banished; } Hand(s, 0, Cyber); c(May(s, Act.Special, Cyber), "BOARD a third may"); s.D.P(1).SpellsOnField.First(k => k.Name == n).FaceUp = true; c(!May(s, Act.Special, Cyber), "Summons before it was activated count too");
            var g = T3(new[] { Goat, Goat, Neo }, new[] { n }); Up(g, 1, n); Hand(g, 0, Goat, Goat, Neo); Use(g, Goat); c(g.D.P(0).MonstersOnField.Count() == 4, "4 tokens are one Summon");
        });
        foreach (var (n, traps) in new[] { ("Talisman of Trap Sealing", true), ("Talisman of Spell Sealing", false) })
            T("P16 " + n, c =>
            {
                string cont = traps ? "Gravity Bind" : "Banner of Courage", act = traps ? Jar : Pot; var s = T3(new[] { n, Meisei, act }, new[] { cont, act, Moon, Hole }); if (traps) Hand(s, 0, n); else SetTrap(s, 0, n); c(!Can(s, n), "needs Meisei"); var m = Put(s, 0, Meisei); var f = Up(s, 1, cont); if (traps) Hand(s, 0, n); Use(s, n); c(s.D.Negated(f), "negated on the field");
                if (traps) SetTrap(s, 0, act); else Hand(s, 0, act); c(!Can(s, act), "can't be activated"); m.FaceUp = false; m.Defense = true; Turn(s); c(s.D.P(0).SpellsOnField.Any(k => k.Name == n), "Meisei face-down is still on the field"); m.FaceUp = true;
                if (!traps) return; Hand(s, 1, Hole); Use(s, Hole); c(InGy(s, 0, n), "Meisei gone: destroyed");
            });
        T("P16 Tutan Mask", c =>
        {
            const string n = "Tutan Mask", Zom = "Dragon Zombie"; bool At(string prey, string card = "Tribute to The Doomed") { var s = Vs(new[] { card, Kuri, Kuri }, n, Zom, Skull); Put(s, 1, Zom); Put(s, 1, Skull); Hand(s, 0, card, Kuri); return Answer(s, Act.Activate, card, n, prey) ; }
            var z = Vs(new[] { "Axe of Despair" }, n, Zom); Put(z, 1, Zom); Hand(z, 0, "Axe of Despair"); c(Answer(z, Act.Activate, "Axe of Despair", n), "an Equip on a Zombie"); c(!At("x", Hole), "no target");
            var k = Vs(new[] { "Axe of Despair", Skull }, n); Put(k, 0, Skull); Hand(k, 0, "Axe of Despair"); c(!Answer(k, Act.Activate, "Axe of Despair", n), "not a Fiend");
        });
        T("P16 Vanity's Call", c =>
        {
            const string n = "Vanity's Call"; var s = T3(new[] { Jar, Jar, Mst }, new[] { Jar, n }); for (int i = 0; i < 2; i++) SetTrap(s, 0, Jar); SetTrap(s, 1, Jar); SetTrap(s, 1, n); int h0 = s.D.P(0).Hand.Count, h1 = s.D.P(1).Hand.Count; Start(s, Act.Activate, Jar); c(CanRespond(s, Jar) && !Offers(s, n), "not as Chain Link 2"); s.Respond(Jar); c(s.D.Pending!.Player == 0 && Offers(s, Jar), "BOARD"); s.Respond(Jar);
            c(s.D.Pending!.Player == 1 && Offers(s, n), "Chain Link 4"); s.Respond(n); Go(s); c(s.D.P(0).Hand.Count == h0 && s.D.P(1).Hand.Count == h1 && Lp(s, 1) == 4000, "all negated, half LP");
        });

        T("P16 A Man with Wdjat", c =>
        {
            const string n = "A Man with Wdjat"; var s = T3(new[] { n }, new[] { Jar }); SetTrap(s, 1, Jar); Hand(s, 0, n); Start(s, Act.Summon, n); bool asked = false; for (int g = 0; g < 9 && !s.Has(Ask.Main); g++) { asked |= s.D.Pending!.Kind == Ask.Pick; Go1(s); } c(asked || s.D.P(1).SpellsOnField.First() is { FaceUp: false }, "looked, still Set"); s.EndTurn(); Go(s); s.EndTurn(); Go(s); c(s.D.P(1).SpellsOnField.First(k => k.Name == Jar) is { FaceUp: false }, "stays Set");
        });
        T("P16 Coach Goblin", c => { const string n = "Coach Goblin"; var s = T3(new[] { n, Neo, Kuri }, none); Put(s, 0, n); Hand(s, 0, Neo); s.EndTurn(); Go(s, Neo); c(s.D.P(0).Deck[^1].Name == Neo && s.D.P(0).Hand.Count == 1, "bottom of the Deck, draw 1"); var e = T3(new[] { n, Kuri }, none); Put(e, 0, n); Hand(e, 0, Kuri); s = e; s.EndTurn(); Go(s, Kuri); c(Holds(s, 0, Kuri) && s.D.P(0).Hand.Count == 1, "not an Effect Monster"); });
        T("P16 Cyber Archfiend", c => { const string n = "Cyber Archfiend"; var s = T3(new[] { n, Kuri, Kuri, Kuri }, none); Put(s, 0, n); Hand(s, 0); Turn(s, 2); c(s.D.P(0).Hand.Count == 2 && s.Mon(0, n) != null, $"empty hand: 2 cards ({s.D.P(0).Hand.Count})"); Turn(s); c(InGy(s, 0, n), "cards in hand: destroyed"); });
        foreach (var (n, ok, bad) in new[] { ("Electric Virus", Cyber, Skull), ("Marionette Mite", Skull, Cyber), ("Puppet Plant", Axe, Skull) })
            T("P16 " + n, c => { var s = T3(new[] { n }, new[] { ok, bad, ok }); Put(s, 1, bad); Hand(s, 0, n); c(!Can(s, n), "no such monster"); Put(s, 1, ok); Use(s, n, ok); c(s.Mon(0, ok) != null && InGy(s, 0, n), "taken"); Turn(s); c(s.Mon(1, ok) != null, "until the End Phase"); });
        T("P16 Elemental HERO Lady Heat", c => { const string n = "Elemental HERO Lady Heat"; var s = T3(new[] { n, "Elemental HERO Avian", Skull }, none); Put(s, 0, n); Put(s, 0, "Elemental HERO Avian"); Put(s, 0, Skull); Turn(s); c(Lp(s, 1) == 7600, "400"); Turn(s); c(Lp(s, 1) == 7600, "only my End Phase"); });
        T("P16 Elemental HERO Ocean", c =>
        {
            const string n = "Elemental HERO Ocean", A = "Elemental HERO Avian"; Sc Mk(bool valley) { var s = T3(new[] { n, A }, new[] { "Necrovalley" }); Put(s, 0, n); Gy(s, 0, A); if (valley) Up(s, 1, "Necrovalley"); s.EndTurn(); Go(s); s.EndTurn(); Go(s, A); return s; }
            c(Holds(Mk(false), 0, A), "from the GY"); c(!Holds(Mk(true), 0, A), "Necrovalley");
        });
        T("P16 Elemental HERO Woodsman", c =>
        {
            const string n = "Elemental HERO Woodsman", P = "Polymerization"; Sc Mk(string? lockd, bool gy) { var s = T3(new[] { n, P }, new[] { "Necrovalley", "Deck Lockdown" }); Put(s, 0, n); if (gy) Gy(s, 0, P); if (lockd != null) Up(s, 1, lockd); s.EndTurn(); Go(s); s.EndTurn(); Go(s, P); return s; }
            c(Holds(Mk(null, false), 0, P) && Holds(Mk(null, true), 0, P), "Deck or GY"); c(!Holds(Mk("Necrovalley", true), 0, P), "Necrovalley"); c(!Holds(Mk("Deck Lockdown", false), 0, P), "Deck Lockdown");
        });
        T("P16 Flying Saucer Muusik'i", c => { const string n = "Flying Saucer Muusik'i"; var s = T3(new[] { n, "Alien Warrior", Kuri, Kuri }, none); Put(s, 0, n); Hand(s, 0); OnTop(s, 0, Kuri); Turn(s, 2); c(s.D.P(0).Hand.Count == 1 && Holds(s, 0, "Alien Warrior"), "an Alien instead of the draw"); });
        T("P16 Golden Ladybug", c => { const string n = "Golden Ladybug"; var s = T3(new[] { n, Kuri }, none); Hand(s, 0, n); int lp = Lp(s, 0); Turn(s, 2); c(Lp(s, 0) == lp + 500 && Holds(s, 0, n), "+500"); var f = T3(new[] { n, Kuri }, none); Put(f, 0, n); lp = Lp(f, 0); Turn(f, 2); c(Lp(f, 0) == lp, "only from the hand"); });
        foreach (var (n, lp) in new[] { ("Majestic Mech - Ohka", 8000), ("Mist Archfiend", 7000) })
            T("P16 " + n, c =>
            {
                var s = T3(new[] { n, Kuri }, none); Hand(s, 0, n); c(May(s, Act.Summon, n) && !May(s, Act.Set, n), "Summoned without a Tribute, not Set"); Start(s, Act.Summon, n); Go(s); c(s.Mon(0, n) != null, "BOARD"); Turn(s); c(InGy(s, 0, n) && Lp(s, 0) == lp, "gone in the End Phase");
                var t = T3(new[] { n, Kuri }, none); Put(t, 0, Kuri); Hand(t, 0, n); Start(t, Act.Summon, n); for (int g = 0; g < 9 && !t.Has(Ask.Main); g++) { var p = t.D.Pending!; t.D.Submit(new Command(p.Player, new[] { p.Kind == Ask.YesNo ? 1 : 0 })); } c(InGy(t, 0, Kuri) && t.Mon(0, n) != null, "or with its Tribute"); Turn(t); c(t.Mon(0, n) != null && Lp(t, 0) == 8000, "then it stays");
            });
        T("P16 Malice Ascendant", c => { const string n = "Malice Ascendant"; var s = T3(new[] { n, n }, new[] { Kuri, Kuri, Kuri, Kuri }); Gy(s, 0, n); Gy(s, 0, n); Turn(s); c(s.D.P(1).Grave.Count == 2, $"2 cards ({s.D.P(1).Grave.Count})"); Turn(s); c(s.D.P(0).Grave.Count == 2, "not in my Standby Phase"); });
        T("P16 Sasuke Samurai 2", c => { const string n = "Sasuke Samurai 2"; var s = T3(new[] { n, Pot, Kuri, Kuri, Kuri }, new[] { Jar }); Put(s, 0, n); SetTrap(s, 1, Jar); Hand(s, 0, Pot); Use(s, n); c(Lp(s, 0) == 7200 && !Can(s, Pot) && !Can(s, n), "no Spells, once"); c(!s.D.CanActivate(s.D.P(1).SpellsOnField.First(), 1), "no Traps"); Turn(s, 2); Hand(s, 0, Pot); c(Can(s, Pot), "this turn only"); });
    }
}
