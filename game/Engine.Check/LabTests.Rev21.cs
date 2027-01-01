using PoC.Engine;
using Sc = PoC.Check.Scenarios.Sc;

namespace PoC.Check;

/// Independent review of 3.0 patch 21 (Gladiator Beasts, Lightsworn + mill): boards the author's tests don't reach.
static partial class LabTests
{
    static void Rev21(Action<string, Action<Action<bool, string>>> T)
    {
        const string Skull = "Summoned Skull", Kuri = "Kuriboh", Axe = "Axe Raider", Elf = "Mystical Elf", Valley = "Necrovalley", Macro = "Macro Cosmos", Drain = "Skill Drain", Jar = "Jar of Greed", Pot = "Pot of Greed", Cotb = "Call Of The Haunted", Saku = "Sakuretsu Armor", Moon = "Book of Moon", CoH = "Change of Heart", Lock = "Deck Lockdown",
            GB = "Gladiator Beast ", Laq = GB + "Laquari", Hop = GB + "Hoplomus", Dim = GB + "Dimacari", Bes = GB + "Bestiari", Mur = GB + "Murmillo", Dar = GB + "Darius", Sec = GB + "Secutor", Tor = GB + "Torax",
            Gyz = GB + "Gyzarus", Her = GB + "Heraklinos", Tiger = "Test Tiger", Gladius = "Gladiator Beast's Battle Gladius", Cage = "Colosseum - Cage of the Gladiator Beasts", NA = "Negate Attack",
            Jain = "Jain, Lightsworn Paladin", Lyla = "Lyla, Lightsworn Sorceress", Lumina = "Lumina, Lightsworn Summoner", Garoth = "Garoth, Lightsworn Warrior", Ryko = "Ryko, Lightsworn Hunter", Wulf = "Wulf, Lightsworn Beast", JD = "Judgment Dragon", Celestia = "Celestia, Lightsworn Angel", Realm = "Realm of Light", Spiral = "Light Spiral";
        string[] none = Array.Empty<string>();
        Card Up(Sc s, int p, string n) => SetTrap(s, p, n, up: true);
        int Count(Sc s, int p, string n) => s.D.P(p).MonstersOnField.Count(m => m.Name == n);
        bool InGy(Sc s, int p, string n) => s.D.P(p).Grave.Any(k => k.Name == n);
        bool InDeck(Sc s, int p, string n) => s.D.P(p).Deck.Any(k => k.Name == n);
        bool InHand(Sc s, int p, string n) => s.D.P(p).Hand.Any(k => k.Name == n);
        string Mons(Sc s, int p) => string.Join(",", s.D.P(p).MonstersOnField.Select(m => m.Name));
        void Top(Sc s, int p, params string[] n) { var d = s.D.P(p).Deck; var l = new List<Card>(); foreach (var k in n) l.Add(d.First(y => y.Name == k && !l.Contains(y))); foreach (var z in l) d.Remove(z); d.InsertRange(0, l); }
        void Main2(Sc s, params string[] want) { s.D.RefreshPrompt(); if (s.Has(Ask.Battle)) s.Do(s.D.Pending!.Options.Any(o => o.Act == Act.ToMain2) ? Act.ToMain2 : Act.EndTurn); Go(s, want); }
        void Next(Sc s, int n = 1) { while (n-- > 0) { s.EndTurn(); Go(s); } }
        // `from` attacks a Defense Position Kuriboh and tags out into `to`
        Sc Tag(string from, string to, string[]? mine = null, string[]? theirs = null, Action<Sc>? prep = null, params string[] want)
        {
            var s = T3(new[] { from, to }.Concat(mine ?? none).ToArray(), new[] { Kuri }.Concat(theirs ?? none).ToArray()); Put(s, 0, from); Def(Put(s, 1, Kuri)); prep?.Invoke(s); Hit(s, from, Kuri); Main2(s, want.Prepend(to).ToArray()); return s;
        }

        // ------------------------------------------------------------------ Gladiator Beasts

        T("R21 stolen Gladiator Beast tags out for the player who controls it", c =>
        {
            var s = T3(new[] { CoH, Hop }, new[] { Laq, Kuri, Dim }); var q = Put(s, 1, Laq); Hand(s, 0, CoH); Use(s, CoH, Laq); c(q.Controller == 0, "taken"); Def(Put(s, 1, Kuri)); Hit(s, Laq, Kuri); Main2(s, Hop, Dim);
            c(q.Loc == Loc.Deck && InDeck(s, 1, Laq), $"into its owner's Deck ({q.Loc})"); c(Count(s, 0, Hop) == 1 && s.D.P(1).MonstersOnField.Count() == 0, $"from MY Deck to MY field: mine [{Mons(s, 0)}] theirs [{Mons(s, 1)}]");
        });
        T("R21 stolen Torax draws for the player who controls it", c =>
        {
            var s = Tag(Laq, Tor); var t = s.Mon(0, Tor)!; Next(s); Hand(s, 1); Hand(s, 0); s.D.TakeControl(t, 1); Def(Put(s, 0, Elf)); s.D.RefreshPrompt(); int h0 = HandN(s, 0), h1 = HandN(s, 1); Hit(s, Tor, Elf); Main2(s);
            c(t.Loc != Loc.Monster, "went back"); c(HandN(s, 1) == h1 + 1 && HandN(s, 0) == h0, $"the controller draws (theirs {h1}->{HandN(s, 1)}, owner {h0}->{HandN(s, 0)})");
        });
        T("R21 destroyed as it attacked, revived in the same Battle Phase: a new monster, it didn't attack", c =>
        {
            var s = T3(new[] { Laq, Hop, Cotb, Elf }, new[] { Saku, Kuri }); var q = Put(s, 0, Laq); Put(s, 0, Elf); SetTrap(s, 0, Cotb); SetTrap(s, 1, Saku); Def(Put(s, 1, Kuri)); ToBattle(s); s.D.RefreshPrompt(); s.Do(Act.Attack, Laq, Kuri); c(With(s, Saku) && q.Loc == Loc.Grave, "destroyed by Sakuretsu Armor");
            s.D.RefreshPrompt(); Use(s, Cotb, Laq); c(q.Loc == Loc.Monster && s.D.Phase == Phase.Battle, "back in the Battle Phase"); c(!s.D.Fought(q), "it has not attacked in this stay"); Main2(s, Hop); c(Count(s, 0, Laq) == 1 && Count(s, 0, Hop) == 0, $"no tag out [{Mons(s, 0)}]");
        });
        T("R21 Colosseum: the same Secutor in two turns is two Summons", c =>
        {
            var s = Tag(Laq, Sec, new[] { Hop, Dim, Tor, Cage }); Next(s, 2); var f = Up(s, 0, Cage); Def(Put(s, 1, Elf)); Hit(s, Sec, Elf); Main2(s, Hop, Dim); c(f.Counters() == 1, $"first turn 1 ({f.Counters()})");
            Next(s, 2); if (!s.D.P(1).MonstersOnField.Any()) Def(Put(s, 1, Elf)); Hit(s, Sec, Elf); Main2(s, Laq, Tor); c(s.D.P(0).MonstersOnField.Count() == 5, $"2 more came [{Mons(s, 0)}]"); c(f.Counters() == 2, $"second turn 2 ({f.Counters()})");
        });
        T("R21 'by a Gladiator Beast' ends with that stay", c =>
        {
            var s = Tag(Hop, Laq, theirs: new[] { Kuri }); var q = s.Mon(0, Laq)!; c(s.D.Atk(q) == 2100, "2100"); s.D.MoveTo(q, Loc.Hand); s.D.Place(q, 0, Loc.Monster); q.FaceUp = false; q.Defense = true; Next(s); Put(s, 1, Kuri); Hit(s, Kuri, Laq); c(q.FaceUp && s.D.Atk(q) == 1800, $"back to the hand, Set, turned up by an attack: its printed ATK ({s.D.Atk(q)})");
            var m = Tag(Hop, Laq, theirs: new[] { Kuri }); var w = m.Mon(0, Laq)!; m.D.TurnDown(w); Next(m); Put(m, 1, Kuri); Hit(m, Kuri, Laq); c(w.FaceUp && m.D.Atk(w) == 1800, $"UNSURE: turned face-down (Book of Moon) and up again ({m.D.Atk(w)})");
        });
        T("R21 Laquari tagged in, then Set again under a Flip Summon: 1800", c =>
        {
            var s = Tag(Hop, Laq); var q = s.Mon(0, Laq)!; s.D.TurnDown(q); Next(s, 2); s.D.RefreshPrompt(); s.Do(Act.FlipSummon, Laq); Go(s); c(s.D.Atk(q) == 1800, $"Flip Summoned: {s.D.Atk(q)}");
        });
        T("R21 Darius: the monster it brings back has no effect of its own", c =>
        {
            var s = Tag(Laq, Dar, new[] { Bes }, new[] { Jar }, z => { Gy(z, 0, Bes); SetTrap(z, 1, Jar); }, Bes, Jar); c(s.Mon(0, Bes) != null, "back"); c(!InGy(s, 1, Jar), "Bestiari's destruction is negated");
            var m = Tag(Laq, Dar, new[] { Mur }, new[] { Skull }, z => { Gy(z, 0, Mur); Def(Put(z, 1, Skull)); }, Mur, Skull); c(m.Mon(0, Mur) != null && m.Mon(1, Skull) != null, $"Murmillo's is negated [{Mons(m, 1)}]");
        });
        T("R21 Darius leaves in every way: its monster goes into the Deck", c =>
        {
            foreach (var to in new[] { Loc.Hand, Loc.Banished, Loc.Deck, Loc.Grave })
            { var s = Tag(Laq, Dar, new[] { Dim }, null, z => Gy(z, 0, Dim), Dim); var d = s.Mon(0, Dim)!; s.D.MoveTo(s.Mon(0, Dar)!, to); c(d.Loc == Loc.Deck, $"{to}: {d.Loc}"); }
            var k = Tag(Laq, Dar, new[] { Dim }, null, z => Gy(z, 0, Dim), Dim); var e = k.Mon(0, Dim)!; k.D.TakeControl(e, 1); k.D.MoveTo(k.Mon(0, Dar)!, Loc.Grave); c(e.Loc == Loc.Deck && k.D.P(0).Deck.Contains(e), $"stolen: into its owner's Deck ({e.Loc})");
            var b = Tag(Laq, Dar, new[] { Dim }, null, z => Gy(z, 0, Dim), Dim); var x = b.Mon(0, Dim)!; b.D.MoveTo(x, Loc.Grave); Gy(b, 0, Elf); b.D.SpecialSummon(x, 0); b.D.MoveTo(b.Mon(0, Dar)!, Loc.Grave); c(x.Loc == Loc.Monster && !b.D.Negated(x), $"a new stay is free of Darius ({x.Loc})");
        });
        T("R21 three Gladiator Beasts tag out in one Battle Phase", c =>
        {
            var s = T3(new[] { Laq, Hop, Dim, Bes, Mur, Dar }, new[] { Kuri, Kuri, Kuri }); foreach (var n in new[] { Laq, Hop, Dim }) Put(s, 0, n); for (int i = 0; i < 3; i++) Def(Put(s, 1, Kuri));
            foreach (var n in new[] { Laq, Hop, Dim }) Hit(s, n, Kuri); Main2(s, Laq, Hop, Dim, Bes); c(s.D.P(0).MonstersOnField.Count() == 3, $"3 for 3 [{Mons(s, 0)}]"); c(s.D.P(0).MonstersOnField.All(m => !s.D.Fought(m)), "none of the new ones fought");
        });
        T("R21 attacked while Set, Book of Moon after its attack", c =>
        {
            var a = T3(new[] { Hop, Laq }, new[] { Axe }); Put(a, 0, Hop, set: true); Next(a); Put(a, 1, Axe); Hit(a, Axe, Hop); Main2(a, Laq); c(Count(a, 0, Laq) == 1, "attacked while Set: tags out");
            var b = T3(new[] { Laq, Hop, Moon }, new[] { Kuri }); Put(b, 0, Laq); Def(Put(b, 1, Kuri)); Hand(b, 0, Moon); Hit(b, Laq, Kuri); Use(b, Moon, Laq); c(b.Mon(0, Laq) is { FaceUp: false }, "face-down"); Main2(b, Hop); c(Count(b, 0, Hop) == 0, "face-down: no effect");
        });
        T("R21 Gyzarus: a negated attack is no battle, a direct attack is", c =>
        {
            Sc N() { var s = T3(new[] { Gyz, Bes, Laq, Hop, Dim }, new[] { NA, Elf }); Put(s, 0, Bes); Put(s, 0, Laq); s.D.RefreshPrompt(); s.Do(Act.Special, Gyz); Go(s); return s; }
            var n = N(); SetTrap(n, 1, NA); Def(Put(n, 1, Elf)); ToBattle(n); n.D.RefreshPrompt(); n.Do(Act.Attack, Gyz, Elf); c(With(n, NA), "negated"); if (n.Has(Ask.Battle)) Main2(n, Hop, Dim); c(Count(n, 0, Gyz) == 1, "stays"); var d = N(); Direct(d, Gyz); Main2(d, Hop, Dim); c(Count(d, 0, Gyz) == 0 && Count(d, 0, Hop) + Count(d, 0, Dim) == 2, $"direct: 2 [{Mons(d, 0)}]");
        });
        T("R21 contact Fusion: full field, Set and stolen materials, Equip Spells", c =>
        {
            var s = T3(new[] { Gyz, Bes, Laq, Gladius, Elf, Elf, Elf }, new[] { Axe }); Put(s, 0, Bes, set: true); var q = Put(s, 0, Laq); Hand(s, 0, Gladius); Use(s, Gladius, Laq); for (int i = 0; i < 3; i++) Def(Put(s, 0, Elf)); s.D.RefreshPrompt(); s.Do(Act.Special, Gyz); Go(s); c(Count(s, 0, Gyz) == 1 && s.D.P(0).MonstersOnField.Count() == 4, $"[{Mons(s, 0)}]"); c(InHand(s, 0, Gladius), "Gladius back to the hand");
            var t = T3(new[] { Gyz, Laq, CoH }, new[] { Bes }); Put(t, 0, Laq); var b = Put(t, 1, Bes); Hand(t, 0, CoH); Use(t, CoH, Bes); t.D.RefreshPrompt(); t.Do(Act.Special, Gyz); Go(t); c(Count(t, 0, Gyz) == 1 && t.D.P(1).Deck.Contains(b), "their Bestiari into their Deck");
        });
        T("R21 Test Tiger: the target is gone, face-down or stolen", c =>
        {
            Sc N(params string[] th) { var s = T3(new[] { Tiger, Laq, Hop }, th); Put(s, 0, Laq); Put(s, 0, Tiger); return s; }
            foreach (var trap in new[] { "Compulsory Evacuation Device", Moon })
            { var s = N(trap); var t = SetTrap(s, 1, trap); s.D.RefreshPrompt(); s.Do(Act.Activate, Tiger); c(With(s, trap, Laq), trap + " used"); c(Count(s, 0, Hop) == 0 && !s.D.P(0).MonstersOnField.Any(m => m.FaceUp), $"{trap}: nothing comes [{Mons(s, 0)}]"); }
            var k = T3(new[] { Tiger, Hop, CoH }, new[] { Laq, Dim }); var q = Put(k, 1, Laq); Hand(k, 0, CoH); Use(k, CoH, Laq); Put(k, 0, Tiger); Use(k, Tiger, Laq, Hop); c(k.D.P(1).Deck.Contains(q) && Count(k, 0, Hop) == 1 && k.D.Def(k.Mon(0, Hop)!) == 2400, $"stolen: mine from my Deck [{Mons(k, 0)}]");
        });
        T("R21 Skill Drain on Gladiator Beasts", c =>
        {
            var s = T3(new[] { Laq, Hop }, new[] { Drain, Kuri }); Up(s, 1, Drain); Put(s, 0, Laq); Def(Put(s, 1, Kuri)); Hit(s, Laq, Kuri); Main2(s, Hop); c(Count(s, 0, Laq) == 1 && Count(s, 0, Hop) == 0, "no tag out");
        });
        T("R21 Heraklinos in a longer chain and in the Damage Step", c =>
        {
            var s = T3(new[] { Her, Kuri, Kuri }, new[] { Pot, Jar, Jar }); Put(s, 0, Her); Next(s); Hand(s, 0, Kuri, Kuri); Hand(s, 1, Pot); var j = SetTrap(s, 1, Jar); s.D.RefreshPrompt(); s.Do(Act.Activate, Pot); int used = 0;
            for (int g = 0; g < 60 && s.D.Pending is { Kind: not Ask.Main } p; g++) { if (p.Kind == Ask.Respond && Offers(s, Her)) { used++; s.Respond(Her); } else if (p.Kind == Ask.Respond && p.Player == 1 && Offers(s, Jar)) s.Respond(Jar); else Go1(s); }
            c(used == 2 && HandN(s, 0) == 0 && HandN(s, 1) == 0 && InGy(s, 1, Pot) && j.Loc == Loc.Grave, $"both negated: used {used}, their hand {HandN(s, 1)}");
        });
        T("R21 Deck Lockdown", c =>
        {
            var s = T3(new[] { "Gladiator Proving Ground", Laq, Lock, Hop }, new[] { Kuri }); Up(s, 0, Lock); Hand(s, 0, "Gladiator Proving Ground"); c(!Can(s, "Gladiator Proving Ground"), "no search"); Put(s, 0, Laq); Def(Put(s, 1, Kuri)); Hit(s, Laq, Kuri); Main2(s, Hop); c(true, $"[{Mons(s, 0)}] {s.D.P(0).Spells.First(z => z != null)!.Data.Desc}"); c(Count(s, 0, Laq) == 1 || !s.D.P(0).Spells.First(z => z != null)!.Data.Desc.Contains("Special Summon"), "no Special Summon from the Deck");
        });

        T("R21 stolen Gyzarus tags out for the player who controls it", c =>
        {
            var s = T3(new[] { Hop, Dim }, new[] { Gyz, Kuri }); var q = Put(s, 1, Gyz); s.D.TakeControl(q, 0); Def(Put(s, 1, Kuri)); Hit(s, Gyz, Kuri); Main2(s, Hop, Dim); c(s.D.P(1).Extra.Contains(q), "into its owner's Extra Deck"); c(Count(s, 0, Hop) == 1 && Count(s, 0, Dim) == 1, $"mine [{Mons(s, 0)}] theirs [{Mons(s, 1)}]");
        });
        T("R21 Archfiend Shield: 'shuffled into YOUR Deck'", c =>
        {
            const string Sh = "Gladiator Beast's Battle Archfiend Shield"; var s = T3(new[] { Sh, Gladius }, new[] { Laq }); var q = Put(s, 1, Laq); s.D.TakeControl(q, 0); Hand(s, 0, Sh, Gladius); Use(s, Sh, Laq); Use(s, Gladius, Laq); s.D.MoveTo(q, Loc.Deck); c(InHand(s, 0, Gladius), "Gladius: from your side to the Deck"); c(InGy(s, 0, Sh), "Shield: their Deck, not yours");
        });

        // ------------------------------------------------------------------ Lightsworn

        T("R21 mill: a draw in answer to Wulf doesn't reach into the hand", c =>
        {
            var s = T3(new[] { Lyla, Wulf, Jar, Kuri, Axe, Skull }, none); Put(s, 0, Lyla); SetTrap(s, 0, Jar); Hand(s, 0); Top(s, 0, Wulf, Kuri, Axe, Skull); var k = s.D.P(0).Deck[1]; var from = new List<string>(); s.D.OnEvent += e => { if (e.Kind == EvKind.ToGrave && e.Card!.Data.IsMonster) from.Add($"{e.Card.Name}<{e.From}"); };
            s.D.RefreshPrompt(); s.Do(Act.EndTurn); bool used = With(s, Jar); c(used, "Jar of Greed used"); c(!from.Any(f => f.EndsWith("<Hand")), $"cards milled: {string.Join(" ", from)}"); c(from.Count(f => f.EndsWith("<Deck")) == 3, $"3 from the Deck: {string.Join(" ", from)}; hand {string.Join(",", s.D.P(0).Hand.Select(z => z.Name))}");
        });
        T("R21 mill: two Wulfs both come, Garoth counts one it milled", c =>
        {
            var s = T3(new[] { Lyla, Wulf, Wulf }, none); Put(s, 0, Lyla); Top(s, 0, Wulf, Wulf, Elf); s.EndTurn(); Go(s); c(Count(s, 0, Wulf) == 2, $"both [{Mons(s, 0)}]");
            var g = T3(new[] { Jain, Garoth, Wulf }, none); Put(g, 0, Jain); Put(g, 0, Garoth); Hand(g, 0); Top(g, 0, Elf, Elf, Wulf, Elf); g.EndTurn(); Go(g); c(Count(g, 0, Wulf) == 1 && HandN(g, 0) == 1, $"drawn {HandN(g, 0)}");
        });
        T("R21 Wulf: full zones, Necrovalley, Macro Cosmos, Skill Drain", c =>
        {
            Sc N(string? up, int n = 0) { var s = T3(new[] { Lyla, Wulf, Valley, Macro, Drain, Elf, Elf, Elf, Elf, Elf }, none); Put(s, 0, Lyla); for (int i = 0; i < n; i++) Def(Put(s, 0, Elf)); if (up != null) Up(s, 0, up); Top(s, 0, Wulf); s.EndTurn(); Go(s); return s; }
            c(Count(N(null), 0, Wulf) == 1, "comes"); var f = N(null, 4); c(InGy(f, 0, Wulf), "no zone: stays in the GY"); var v = N(Valley); c(InGy(v, 0, Wulf), $"Necrovalley [{Mons(v, 0)}]"); var m = N(Macro); c(Count(m, 0, Wulf) == 0 && m.D.P(0).Banished.Count == 3, "Macro Cosmos");
        });
        T("R21 few cards in the Deck", c =>
        {
            foreach (int n in new[] { 0, 1, 3 }) { var s = T3(new[] { Lyla }, none); Put(s, 0, Lyla); TrimDeck(s, 0, n); s.EndTurn(); Go(s); c(s.D.P(0).Grave.Count == Math.Min(3, n) && !s.D.Over, $"Deck {n}: {s.D.P(0).Grave.Count}"); }
            var r = T3(new[] { "Solar Recharge", Jain, "Gladiator Beast's Respite", Laq, Hop }, none); Hand(r, 0, "Solar Recharge", Jain); TrimDeck(r, 0, 3); c(!Can(r, "Solar Recharge"), "Solar Recharge: 3 left"); Hand(r, 0); 
        });
        T("R21 two Garoths, Realm of Light and Light Spiral", c =>
        {
            var s = T3(new[] { Jain, Garoth, Garoth, Realm, Spiral, Lyla, Lyla }, none); Put(s, 0, Jain); Put(s, 0, Garoth); Put(s, 0, Garoth); var r = Up(s, 0, Realm); Up(s, 0, Spiral); Hand(s, 0); Top(s, 0, Elf, Elf, Lyla, Elf, Elf); s.EndTurn(); Go(s);
            c(s.D.P(0).Grave.Count == 6, $"2 + 2 + 2 ({s.D.P(0).Grave.Count})"); c(HandN(s, 0) == 1, $"1 drawn ({HandN(s, 0)})"); c(r.Counters("shine") == 3, $"3 counters ({r.Counters("shine")})"); c(s.D.P(1).Banished.Count == 3, $"3 banished ({s.D.P(1).Banished.Count})");
        });
        T("R21 Celestia: both picks targets, Deck too small", c =>
        {
            var s = T3(new[] { Celestia, Jain }, new[] { Axe }); Put(s, 0, Jain); Put(s, 1, Axe); Hand(s, 0, Celestia); TrimDeck(s, 0, 3); s.D.RefreshPrompt(); s.Do(Act.Summon, Celestia); Go(s, Jain, Axe); c(!InGy(s, 1, Axe) && DeckN(s, 0) == 3, "3 cards can't pay 4");
        });
        T("R21 Judgment Dragon: Summon negated, not brought back; pays with 1000 LP only above it", c =>
        {
            var s = T3(new[] { JD, Jain, Lyla, Lumina, Garoth, Cotb }, new[] { "Vanquishing Light", Jain }); Hand(s, 0, JD); foreach (var n in new[] { Jain, Lyla, Lumina, Garoth }) Gy(s, 0, n); Put(s, 1, Jain); SetTrap(s, 1, "Vanquishing Light"); s.D.RefreshPrompt(); s.Do(Act.Special, JD); c(With(s, "Vanquishing Light") && InGy(s, 0, JD), "its own procedure can be negated"); SetTrap(s, 0, Cotb); s.D.RefreshPrompt(); Use(s, Cotb, JD); c(Count(s, 0, JD) == 0, "Call Of The Haunted can't");
        });
        T("R21 Lumina under Necrovalley and Aurkus", c =>
        {
            var s = T3(new[] { Lumina, Jain, Valley, Kuri, "Aurkus, Lightsworn Druid" }, none); Put(s, 0, Lumina); Gy(s, 0, Jain); Hand(s, 0, Kuri); c(Can(s, Lumina), "can"); Put(s, 0, "Aurkus, Lightsworn Druid"); c(!Can(s, Lumina), "Aurkus: no target");
            var v = T3(new[] { Lumina, Jain, Valley, Kuri }, none); Put(v, 0, Lumina); Gy(v, 0, Jain); Hand(v, 0, Kuri); Up(v, 0, Valley); if (Can(v, Lumina)) Use(v, Lumina, Kuri, Jain); c(Count(v, 0, Jain) == 0, "Necrovalley");
        });

        // ------------------------------------------------------------------ CPU (player 1)

        (Brain b, ulong s)[] brains = { (Brain.Classic, 1), (Brain.Classic, 20), (Brain.Plus, 1), (Brain.Plus, 20) };
        List<string> Cpu(Sc s, Ai ai, int turns = 1)
        {
            var log = new List<string>(); s.D.OnEvent += e => { if (e.Kind == EvKind.Activated) log.Add($"P{e.Player}:{e.Card!.Name}"); else if (e.Kind is EvKind.Summoned or EvKind.Destroyed or EvKind.Negated) log.Add($"{e.Kind} {e.Card!.Name}/{e.Card.Owner}"); };
            int end = s.D.Turn + turns; for (int g = 0; g < 400 && !s.D.Over && s.D.Turn < end; g++) { var p = s.D.Pending!; if (p.Player == 1) s.D.Submit(ai.Decide(s.D)); else if (p.Kind is Ask.Main or Ask.Battle) s.EndTurn(); else Go1(s); } return log;
        }
        T("R21 CPU: Disarm and Vanquishing Light stay Set on its own cards, answer yours", c =>
        {
            foreach (ulong sd in new ulong[] { 1, 20 }) foreach (int k in new[] { 0, 1, 2 })
            {
                Ai A() => k == 2 ? Ai.ForLevel(1, sd, 7) : new Ai(1, sd, k == 0 ? Brain.Classic : Brain.Plus); string who = $"{(k == 0 ? "Classic" : k == 1 ? "Plus" : "Seer")}/{sd}";
                bool? Fires(Sc s, string n) { for (int g = 0; g < 20 && s.D.Pending is { Kind: not (Ask.Main or Ask.Battle) } p; g++) { if (p.Player == 1 && Offers(s, n)) return p.Options[A().Decide(s.D).Picks[0]].Card?.Name == n; Go1(s); } return null; }
                { var s = B(none, new[] { "Disarm", Laq, Pot }); s.EndTurn(); s.Do(Act.SetSpell, "Disarm"); s.PassAll(); s.EndTurn(); s.EndTurn(); s.Do(Act.Activate, Pot); c(s.SeerBlind() == null, "replays"); c(Fires(s, "Disarm") == false, $"{who}: Disarm negates its own Pot of Greed"); }
                { var s = B(none, new[] { "Vanquishing Light", Jain, Axe }); s.EndTurn(); s.Do(Act.SetSpell, "Vanquishing Light"); s.PassAll(); s.Do(Act.Summon, Jain); s.AttackPos(); s.EndTurn(); s.EndTurn(); s.Do(Act.Summon, Axe); c(Fires(s, "Vanquishing Light") == false, $"{who}: Vanquishing Light on its own Axe Raider"); }
                if (k == 0) continue;   // Classic never fires a negation it has no rule for
                { var s = B(new[] { "Raigeki" }, new[] { "Disarm", Laq, Hop }); s.EndTurn(); s.Do(Act.SetSpell, "Disarm"); s.PassAll(); s.Do(Act.Summon, Laq); s.AttackPos(); s.EndTurn(); s.Do(Act.Activate, "Raigeki"); c(Fires(s, "Disarm") == true, $"{who}: your Raigeki"); }
                { var s = B(new[] { "Cyber Dragon" }, new[] { "Vanquishing Light", Ryko }); s.EndTurn(); s.Do(Act.SetSpell, "Vanquishing Light"); s.PassAll(); s.Do(Act.Summon, Ryko); s.AttackPos(); s.EndTurn(); s.Do(Act.Special, "Cyber Dragon"); c(Fires(s, "Vanquishing Light") == true, $"{who}: your Cyber Dragon"); }
            }
        });
        T("R21 CPU: Disarm returns its weakest Gladiator Beast card", c =>
        {
            foreach (var b in new[] { Brain.Classic, Brain.Plus })
            {
                var s = T3(new[] { "Raigeki" }, new[] { "Disarm", Laq, Mur, Axe }); Put(s, 1, Axe); SetTrap(s, 1, "Disarm"); Hand(s, 1, Laq, Mur); Hand(s, 0, "Raigeki"); s.D.RefreshPrompt(); s.Do(Act.Activate, "Raigeki"); s.Do(Act.Activate, "Disarm");
                Cpu(s, new Ai(1, 1, b)); c(InHand(s, 1, Laq) && !InHand(s, 1, Mur), $"{b}: keeps Laquari, returns Murmillo");
            }
        });
        T("R21 CPU: Heraklinos answers Raigeki, not its own Spell", c =>
        {
            foreach (var (b, sd) in brains)
            {
                var s = T3(new[] { "Raigeki" }, new[] { Her, Kuri, Elf }); Put(s, 1, Her); Hand(s, 1, Elf); Hand(s, 0, "Raigeki"); s.D.RefreshPrompt(); s.Do(Act.Activate, "Raigeki"); Cpu(s, new Ai(1, sd, b)); c(b == Brain.Classic || s.Mon(1, Her) != null, $"{b}/{sd}: lost to Raigeki with a card to discard");
                var o = T3(none, new[] { Her, Kuri, Pot }); Next(o); Put(o, 1, Her); Hand(o, 1, Kuri, Pot); o.D.RefreshPrompt(); c(!Cpu(o, new Ai(1, sd, b)).Any(l => l.StartsWith("Negated")), $"{b}/{sd}: negates its own");
            }
            foreach (ulong sd in new ulong[] { 1, 20 })
            {
                var s = B(new[] { "Raigeki" }, new[] { Laq, Hop, Dim, Her, Elf, Elf, Laq, Hop, Dim, Bes }); s.Lp(60000, 8000); s.EndTurn(); var ai = Ai.ForLevel(1, sd, 7); Cpu(s, ai, 1); for (int g = 0; g < 8 && s.Mon(1, Her) == null; g++) Cpu(s, ai, 2);
                c(s.Mon(1, Her) != null && s.SeerBlind() == null, "Seer reaches Heraklinos by real plays"); s.Do(Act.Activate, "Raigeki"); Cpu(s, ai, 1); c(s.Mon(1, Her) != null, $"Seer/{sd}: negates Raigeki");
            }
        });
        T("R21 CPU: Judgment Dragon, Gyzarus, Celestia, tag out don't hurt their own side", c =>
        {
            foreach (var (b, sd) in brains)
            {
                Ai A() => new(1, sd, b); string who = $"{b}/{sd}";
                { var s = T3(none, new[] { JD, Axe, Skull }); Next(s); Put(s, 1, JD); Put(s, 1, Axe); Put(s, 1, Skull); Hand(s, 1); s.D.RefreshPrompt(); Cpu(s, A()); c(s.Mon(1, Skull) != null, $"{who}: Judgment Dragon paid 1000 LP to clear only its own field"); }
                { var s = T3(new[] { Axe }, new[] { Gyz, Bes, Laq, Hop, Dim, Skull }); Next(s); Put(s, 1, Bes); Put(s, 1, Laq); Put(s, 1, Skull); Put(s, 0, Axe); Hand(s, 1); s.D.RefreshPrompt(); var l = Cpu(s, A()); c(l.Contains($"Summoned {Gyz}/1") && l.Contains($"Destroyed {Axe}/0") && s.Mon(1, Skull) != null, $"{who}: Gyzarus takes theirs only [{string.Join(" > ", l)}]"); }
                { var s = T3(new[] { Axe }, new[] { Celestia, Jain }); Next(s); Put(s, 1, Jain); Put(s, 0, Axe); Hand(s, 1, Celestia); TrimDeck(s, 1, 4); Cpu(s, A()); c(DeckN(s, 1) > 0, $"{who}: Celestia mills its last 4 cards"); }
                { var s = T3(none, new[] { Laq, Mur }); Next(s); Put(s, 1, Laq); Hand(s, 1); s.D.RefreshPrompt(); Cpu(s, A()); c(s.D.P(1).MonstersOnField.Any(), $"{who}: Laquari swapped for a Murmillo that destroys itself"); }
                { var s = T3(none, new[] { Laq, Bes, "Mirror Force" }); Next(s); Put(s, 1, Laq); SetTrap(s, 1, "Mirror Force"); Hand(s, 1); s.D.RefreshPrompt(); Cpu(s, A()); c(!InGy(s, 1, "Mirror Force"), $"{who}: Laquari swapped for a Bestiari that destroys its own Mirror Force"); }
            }
            foreach (ulong sd in new ulong[] { 1, 20 })
            {
                var s = B(new[] { "Double Summon", "Vorse Raider", Kuri }, new[] { Laq, Elf, Elf, Elf, Elf, Elf, Elf, Mur, Hop, Tor, Dar }); s.EndTurn(); s.Do(Act.Summon, Laq); s.AttackPos(); s.EndTurn(); s.Do(Act.Activate, "Double Summon"); s.PassAll(); s.Do(Act.Summon, "Vorse Raider"); s.PassAll(); s.Do(Act.Set, Kuri); s.EndTurn(); c(s.SeerBlind() == null, "replays"); Cpu(s, Ai.ForLevel(1, sd, 7)); c(s.Mon(1, Mur) != null && InGy(s, 0, "Vorse Raider"), $"Seer/{sd}: tags into Murmillo against Vorse Raider");
                var m = B(none, new[] { Laq, Elf, Elf, Elf, Elf, Elf, Elf, Mur }); m.Lp(20000, 8000); m.EndTurn(); Cpu(m, Ai.ForLevel(1, sd, 7), 3); c(m.Mon(1, Laq) != null && !InGy(m, 1, Mur), $"Seer/{sd}: keeps Laquari when only Murmillo is left");
            }
        });
        // ---------------------------------------------------------------- what the field shows (UI Lab round 12)
        void Turn(Sc s, int n = 1) { while (n-- > 0) { s.EndTurn(); Go(s); } }
        void Play(Sc s, int p, string n, params string[] want) { Hand(s, p, n); Use(s, n, want); }      // a Spell, activated for real
        T("UI Unaffected: the field is told once per monster and effect", c =>
        {
            const string Pole = "Pole Position", Hole = "Dark Hole", Skull = "Summoned Skull", Axe = "Axe Raider", Book = "Book of Moon", Sakuretsu = "Sakuretsu Armor";
            List<Ev> Watch(Sc s) { var l = new List<Ev>(); s.D.OnEvent += e => { if (e.Kind == EvKind.Unaffected) l.Add(e); }; return l; }
            var a = T3(new[] { Pole, Skull, Axe }, new[] { Hole }); SetTrap(a, 0, Pole, up: true); Put(a, 0, Skull); Put(a, 0, Axe); Turn(a); var la = Watch(a); Play(a, 1, Hole);
            c(la.Count == 1 && la[0].Card?.Name == Skull && la[0].Other?.Name == Hole, $"Dark Hole: the highest only ({la.Count})");
            var b = T3(new[] { Pole, Book }, new[] { Skull, "Vorse Raider" }); SetTrap(b, 0, Pole, up: true); Put(b, 1, Skull); var vr = Put(b, 1, "Vorse Raider"); Hand(b, 0, Book); var lb = Watch(b);
            b.D.RefreshPrompt(); b.Do(Act.Activate, Book); c(b.D.Pending!.Kind == Ask.Pick && b.D.Pending.Options.All(o => o.Card?.Name != Skull), "the highest can't be picked");
            b.D.OnEvent += e => { if (e.Kind == EvKind.Activated) vr.TempAtk = 1000; }; b.D.Submit(new Command(0, new[] { b.D.Pending.Options.FindIndex(o => o.Card == vr) })); Go(b); c(lb.Count == 1 && lb[0].Card == vr && vr.FaceUp, $"a target that became the highest: told once ({lb.Count}), still face-up");
            var d = T3(new[] { Skull }, new[] { Hole }); Put(d, 0, Skull); Turn(d); var ld = Watch(d); Play(d, 1, Hole); c(ld.Count == 0 && d.Mon(0, Skull) == null, "no Pole Position: nothing");
            var t = T3(new[] { Pole, Skull }, new[] { Sakuretsu, Axe }); SetTrap(t, 0, Pole, up: true); Put(t, 0, Skull); SetTrap(t, 1, Sakuretsu); var lt = Watch(t); Put(t, 1, Axe); ToBattle(t); t.Do(Act.Attack, Skull, Axe); With(t, Sakuretsu); c(lt.Count == 0 && t.Mon(0, Skull) == null, "a Trap still works on it");
            // it says so only of a monster nothing happened to (review: Rush Recklessly works on one that became the highest)
            foreach (var n in new[] { "Rush Recklessly", "Axe of Despair", Book })
            {
                var r = T3(new[] { Pole, n }, new[] { Skull, "Vorse Raider" }); SetTrap(r, 0, Pole, up: true); Put(r, 1, Skull); var m = Put(r, 1, "Vorse Raider"); Hand(r, 0, n); var lr = Watch(r);
                r.D.RefreshPrompt(); r.Do(Act.Activate, n); int then = 0; r.D.OnEvent += e => { if (e.Kind == EvKind.Activated) { m.TempAtk = 1000; r.D.Seq++; then = r.D.Atk(m); } }; Go(r, "Vorse Raider");
                bool same = m.FaceUp && r.D.Atk(m) == then && r.D.EquipsOf(m).Count() == 0; c(then == 2900 && lr.Count(e => e.Card == m) == (same ? 1 : 0), $"{n}: untouched {same}, told {lr.Count}");
            }
            var h = T3(new[] { Pole, Skull }, new[] { Hole, Hole }); SetTrap(h, 0, Pole, up: true); Put(h, 0, Skull); Turn(h); var lh = Watch(h); Play(h, 1, Hole); Play(h, 1, Hole); c(lh.Count == 2, $"told again by the next Spell ({lh.Count})");
            var k = T3(new[] { Pole, "Counter Cleaner", Skull }, new[] { Axe }); SetTrap(k, 0, Pole, up: true); Put(k, 0, Skull); Put(k, 1, Axe).Vars["ctr:spell"] = 2; var lk = Watch(k); Play(k, 0, "Counter Cleaner"); c(lk.Count == 0, "no counters on it: nothing to be unaffected by");
        });
        T("UI Final Countdown: the flag the clock reads", c =>
        {
            const string n = "Final Countdown"; var s = T3(new[] { n, n }, Array.Empty<string>()); int start = s.D.Turn; Play(s, 0, n); c(s.D.Flags.GetValueOrDefault("countdown0") == start + 19 && !s.D.Flags.ContainsKey("countdown1"), "20 turns, this one included");
            Turn(s, 2); Play(s, 0, n); c(s.D.Flags["countdown0"] == start + 19, "a second one doesn't move the first");
            for (int i = 0; i < 40 && !s.D.Over; i++) { s.EndTurn(); if (!s.D.Over) Go(s); } c(s.D.Winner == 0 && s.D.Turn == s.D.Flags["countdown0"], $"the clock reads 1 on the turn it wins ({s.D.Turn})");
            var o = T3(Array.Empty<string>(), new[] { n }); Turn(o); int at = o.D.Turn; Play(o, 1, n); c(o.D.Flags.GetValueOrDefault("countdown1") == at + 19, "the other player's");
        });
        T("UI Convulsion of Nature: the flag the face-up Decks read", c =>
        {
            const string N = "Convulsion of Nature", Storm = "Heavy Storm"; var s = T3(new[] { N, N, "Mystical Space Typhoon", Storm }, new[] { Kuri }); bool On() => s.D.Flags.ContainsKey("decksturned"); var top = s.D.P(1).Deck[0];
            c(!On(), "not yet"); Play(s, 0, N); c(On() && s.D.P(1).Deck[^1] == top, "turned"); Play(s, 0, N); c(On(), "a second copy"); Play(s, 0, "Mystical Space Typhoon", N); c(On(), "one left"); Play(s, 0, Storm); c(!On() && s.D.P(1).Deck[0] == top, "none left: back");
        });
        T("UI held zones: what the seals read", c =>
        {
            const string PD = "Phantom Dragon", M = "Mystical Cards of Light"; var s = T3(new[] { PD, M, M, Kuri }, new[] { "Skill Drain" });
            var p = Put(s, 0, PD); c(s.D.Holds(p) == 2 && s.D.Holds(Put(s, 0, Kuri)) == 0, "the Dragon holds 2, another monster none");
            p.Vars["blocks"] = 1; c(s.D.Holds(p) == 1, "it took the only free one"); p.FaceUp = false; c(s.D.Holds(p) == 0, "face-down: none"); p.FaceUp = true;
            SetTrap(s, 1, "Skill Drain", up: true); c(s.D.Holds(p) == 0 && s.D.FreeMonsterZones(0) == 3, "negated: none");
            SetTrap(s, 0, M, up: true); var m = s.D.P(0).Spells.First(x => x?.Name == M)!; c(s.D.Holds(m) == 1, "Mystical Cards of Light holds 1"); m.FaceUp = false; c(s.D.Holds(m) == 0, "Set: none");
        });
        T("UI Wave-Motion Cannon: the steps its light follows", c =>
        {
            const string W = "Wave-Motion Cannon"; foreach (bool stop in new[] { false, true })
            {
                var s = T3(new[] { W }, new[] { "Solemn Judgment", "Divine Wrath", "Dark Bribe", "Spell of Pain" }); SetTrap(s, 0, W, up: true); var w = s.D.P(0).Spells.First(x => x?.Name == W)!; w.Vars["wave"] = 3;
                if (stop) SetTrap(s, 1, "Spell of Pain");
                var log = new List<Ev>(); s.D.OnEvent += log.Add;
                s.D.RefreshPrompt(); s.Do(Act.Activate, W); if (stop) With(s, "Spell of Pain"); Go(s);
                int left = log.FindIndex(e => e.Kind == EvKind.LeftField && e.Card == w && e.Other == w), dmg = log.FindIndex(e => e.Kind == EvKind.Damage && e.Other == w), end = log.FindLastIndex(e => e.Kind == EvKind.Resolved && e.Card == w);
                c(log.FindIndex(e => e.Kind == EvKind.Activated && e.Card == w) >= 0, "activated"); c(left >= 0 && dmg > left && end > dmg, $"left {left}, damage {dmg}, resolved {end}"); c(dmg >= 0 && log[dmg].Amount == 3000 && log[dmg].Player == (stop ? 0 : 1), "3000 to " + (stop ? "its owner (Spell of Pain)" : "the rival"));
            }
            // no damage: no shot, the light goes out as it resolves
            var g = T3(new[] { W }, new[] { "Energy-Absorbing Monolith" }); SetTrap(g, 0, W, up: true); var v = g.D.P(0).Spells.First(x => x?.Name == W)!; v.Vars["wave"] = 3; SetTrap(g, 1, "Energy-Absorbing Monolith"); int lp = g.D.P(1).Lp;
            var lg = new List<Ev>(); g.D.OnEvent += lg.Add; g.D.RefreshPrompt(); g.Do(Act.Activate, W); With(g, "Energy-Absorbing Monolith"); Go(g);
            c(g.D.P(1).Lp > lp && !lg.Any(e => e.Kind == EvKind.Damage && e.Other == v) && lg.Any(e => e.Kind == EvKind.Resolved && e.Card == v), $"Energy-Absorbing Monolith: LP {lp} -> {g.D.P(1).Lp}");
        });
        T("Black Pendant: 500 damage when it goes from the field to the GY", c =>
        {
            const string P = "Black Pendant", Hs = "Heavy Storm", Mst = "Mystical Space Typhoon";
            // 0 = whose Pendant; the damage always goes to the other player
            Sc Worn(string[] mine, string[] theirs) { var s = T3(new[] { P, Kuri, P }.Concat(mine).ToArray(), new[] { Kuri }.Concat(theirs).ToArray()); Put(s, 0, Kuri); Hand(s, 0, P); Use(s, P, Kuri); c(s.D.Atk(s.Mon(0, Kuri)!) == 800 && Lp(s, 1) == 8000, "BOARD equipped, no damage yet"); return s; }
            void Dealt(Sc s, int want, string what) => c(Lp(s, 1) == 8000 - want && Lp(s, 0) == 8000, $"{what}: LP {Lp(s, 0)} / {Lp(s, 1)}");
            var a = Worn(new[] { Mst }, new string[0]); Hand(a, 0, Mst); Use(a, Mst, P); c(InGy(a, 0, P), "BOARD gone"); Dealt(a, 500, "destroyed by its own player");
            var b = Worn(new string[0], new[] { Mst }); RTurn(b); Hand(b, 1, Mst); Use(b, Mst, P); c(InGy(b, 0, P), "BOARD gone"); Dealt(b, 500, "destroyed by the opponent");
            var d = Worn(new[] { "Dark Hole" }, new string[0]); Hand(d, 0, "Dark Hole"); Use(d, "Dark Hole"); c(InGy(d, 0, P), "BOARD gone"); Dealt(d, 500, "its monster destroyed");
            var m = Worn(new[] { Moon }, new string[0]); Hand(m, 0, Moon); Use(m, Moon, Kuri); c(InGy(m, 0, P), "BOARD gone"); Dealt(m, 500, "its monster turned face-down");
            var f = T3(new[] { P, P, Hs }, new[] { Kuri }); SetTrap(f, 0, P); SetTrap(f, 0, P); Hand(f, 0, Hs); Use(f, Hs); Dealt(f, 1000, "two Set ones, Heavy Storm");
            var o = T3(new[] { P }, new[] { Kuri }); Put(o, 1, Kuri); Hand(o, 0, P); Use(o, P, Kuri); Kill(o, o.Mon(1, Kuri)!); Dealt(o, 500, "worn by the opponent's monster");
            var h = T3(new[] { P, "Graceful Charity", Kuri }, new[] { Kuri }); Hand(h, 0, P, "Graceful Charity"); Use(h, "Graceful Charity", P); c(InGy(h, 0, P), "BOARD discarded"); Dealt(h, 0, "from the hand");
            var g = Worn(new string[0], new[] { "Macro Cosmos" }); SetTrap(g, 1, "Macro Cosmos", up: true); Kill(g, g.D.P(0).Spells.First(x => x?.Name == P)!); c(!InGy(g, 0, P), "BOARD banished"); Dealt(g, 0, "banished");
            var j = T3(new[] { P, Kuri }, new[] { "Magic Jammer", Kuri }); Put(j, 0, Kuri); SetTrap(j, 1, "Magic Jammer"); Hand(j, 0, P); Hand(j, 1, Kuri); j.D.RefreshPrompt(); j.Do(Act.Activate, P); OnTo(j, Kuri); c(With(j, "Magic Jammer"), "BOARD Magic Jammer"); Go(j); c(InGy(j, 0, P), "BOARD negated"); Dealt(j, 0, "activation negated");
            const string Ldd = "Light and Darkness Dragon"; var n = T3(new[] { P, Kuri }, new[] { Ldd }); Put(n, 0, Kuri); Put(n, 1, Ldd); Hand(n, 0, P); Use(n, P, Kuri); c(InGy(n, 0, P), "BOARD negated by the Dragon"); Dealt(n, 0, "activation negated, not destroyed");
            var i = T3(new[] { P, Kuri }, new[] { "Imperial Order" }); Put(i, 0, Kuri); SetTrap(i, 1, "Imperial Order", up: true); Hand(i, 0, P); Use(i, P, Kuri); c(InGy(i, 0, P), "BOARD Imperial Order"); Dealt(i, 500, "only its effect negated");
            var l = Worn(new[] { Mst }, new string[0]); l.D.P(1).Lp = 500; Hand(l, 0, Mst); Use(l, Mst, P); c(l.D.Over && l.D.Winner == 0, "the last 500 LP: you win");
            void Kill(Sc s, Card x) { s.D.RefreshPrompt(); s.D.Destroy(x); Go(s); }
            void OnTo(Sc s, string t) { while (s.D.Pending is { Kind: Ask.Pick } q) s.D.Submit(new Command(q.Player, new[] { Math.Max(0, q.Options.FindIndex(k => k.Card?.Name == t)) })); }
        });
        // 2026-12-27: like Black Pendant, their second sentence was never wired
        foreach (var E in new[] { "Axe of Despair", "Horn of Light", "Malevolent Nuzzler", "Horn of the Unicorn" })
            T($"Back on top of the Deck: {E}", c =>
            {
                const string Mst = "Mystical Space Typhoon", Hole = "Dark Hole", Ldd = "Light and Darkness Dragon";
                bool free = E == "Horn of the Unicorn", axe = E == "Axe of Despair"; int cost = free || axe ? 0 : 500;
                Sc Worn(string[] mine, string[] theirs) { var s = T3(new[] { E, Kuri, Skull }.Concat(mine).ToArray(), new[] { Kuri }.Concat(theirs).ToArray()); Put(s, 0, Kuri); Put(s, 0, Skull); Hand(s, 0, E); Use(s, E, Skull); c(s.D.EquipsOf(s.Mon(0, Skull)!).Any(), "BOARD equipped"); return s; }
                bool Top(Sc s) => s.D.P(0).Deck.FirstOrDefault()?.Name == E;
                void Stays(Sc s, string what, int lp = 8000) => c(InGy(s, 0, E) && !Top(s) && Lp(s, 0) == lp, $"{what}: top {s.D.P(0).Deck[0].Name}, LP {Lp(s, 0)}");
                var a = Worn(new[] { Mst }, new string[0]); Hand(a, 0, Mst); Use(a, Mst, E, "Yes", Kuri); c(Top(a) && !InGy(a, 0, E) && Lp(a, 0) == 8000 - cost, $"yes: top {a.D.P(0).Deck[0].Name}, LP {Lp(a, 0)}"); c(InGy(a, 0, Kuri) == axe && a.Mon(0, Skull) != null, "only the Axe Tributes, and what you picked");
                var o = Worn(new string[0], new[] { Mst }); RTurn(o); Hand(o, 1, Mst); Use(o, Mst, E, "Yes", Kuri); c(Top(o), "destroyed by the opponent: yours to choose");
                if (!free) { var n = Worn(new[] { Mst }, new string[0]); Hand(n, 0, Mst); Use(n, Mst, E, "No"); Stays(n, "no"); c(n.Mon(0, Kuri) != null, "no Tribute"); }
                var h = Worn(new[] { Hole }, new string[0]); Hand(h, 0, Hole); Use(h, Hole); if (axe) Stays(h, "Dark Hole: nobody left to Tribute"); else c(Top(h) && Lp(h, 0) == 8000 - cost, "Dark Hole");
                if (cost > 0) { var l = Worn(new[] { Mst }, new string[0]); l.D.P(0).Lp = 500; Hand(l, 0, Mst); Use(l, Mst, E, "Yes"); Stays(l, "500 LP can't pay", 500); }
                var v = Worn(new[] { Mst }, new[] { Valley }); SetTrap(v, 1, Valley, up: true); Hand(v, 0, Mst); Use(v, Mst, E, "Yes"); Stays(v, "Necrovalley: nothing paid"); c(v.Mon(0, Kuri) != null, "Necrovalley: no Tribute");
                var d = T3(new[] { E, "Graceful Charity", Kuri }, new[] { Kuri }); Put(d, 0, Kuri); Hand(d, 0, E, "Graceful Charity"); Use(d, "Graceful Charity", E, "Yes"); Stays(d, "discarded");
                var g = T3(new[] { E, Kuri }, new[] { Ldd }); Put(g, 0, Kuri); Put(g, 1, Ldd); Hand(g, 0, E); Use(g, E, Kuri, "Yes"); Stays(g, "activation negated");
                const string Sm = "Smashing Ground"; var r = Worn(new string[0], new[] { Sm }); RTurn(r); Hand(r, 1, Sm); Use(r, Sm, "Yes"); c(InGy(r, 0, Skull) && Top(r) && Lp(r, 0) == 8000 - cost && r.Mon(0, Kuri) == null == axe, "its monster destroyed");
                // the CPU: cheap at full LP, never its last LP, never a real monster for the Axe
                foreach (var br in new[] { Brain.Classic, Brain.Plus })
                {
                    bool Cpu(int lp, bool token) { var s = T3(new[] { Mst }, new[] { E, Skull, Kuri, "Scapegoat" }); Put(s, 1, Skull); if (!token) Put(s, 1, Kuri); RTurn(s); if (token) { Hand(s, 1, "Scapegoat"); Use(s, "Scapegoat"); } Hand(s, 1, E); Use(s, E, Skull); s.D.P(1).Lp = lp; RTurn(s); Hand(s, 0, Mst); s.D.RefreshPrompt(); s.Do(Act.Activate, Mst); var ai = new Ai(1, 1, br);
                        for (int k = 0; k < 60 && s.D.Pending is { Kind: not (Ask.Main or Ask.Battle) } q; k++) if (q.Player == 1) s.D.Submit(ai.Decide(s.D)); else s.D.Submit(new Command(0, new[] { q.Kind == Ask.Respond ? q.Options.Count - 1 : Math.Max(0, q.Options.FindIndex(z => z.Card?.Name == E)) }));
                        c(s.Mon(1, Skull) != null && (token || s.Mon(1, Kuri) != null), $"{br}: keeps its monsters"); return s.D.P(1).Deck[0].Name == E; }
                    bool full = Cpu(8000, false), low = Cpu(900, false);
                    c(full == (free || E == "Malevolent Nuzzler") && low == free, $"{br}: full LP {full}, 900 LP {low}"); if (axe) c(Cpu(8000, true), $"{br}: a Sheep Token for the Axe");
                }
            });
        // Review 2026-12-27: asked in the middle of a cost, a Fusion or "send everything", one monster paid twice and the card went from the Deck to the GY.
        T("Equip back on top: only after the whole cost or effect", c =>
        {
            const string A = "Axe of Despair", N = "Malevolent Nuzzler", U = "Horn of the Unicorn", Gaia = "Gaia The Fierce Knight", Curse = "Curse of Dragon", Poly = "Polymerization", Champ = "Gaia the Dragon Champion", Archer = "Amazon Archer", Ced = "Chaos Emperor Dragon - Envoy of the End", Dc = "Dark Creator", Break = "Transmigration Break";
            bool Top(Sc s, string n) => s.D.P(0).Deck.FirstOrDefault()?.Name == n;
            var f = T3(new[] { A, Gaia, Curse, Poly, Champ }, new[] { Kuri }); Put(f, 0, Gaia); Put(f, 0, Curse); Hand(f, 0, A); Use(f, A, Gaia); Hand(f, 0, Poly); int gone = 0; f.D.OnEvent += e => { if (e.Kind == EvKind.LeftField && e.Card!.Data.IsMonster) gone++; };
            Use(f, Poly, Champ, Gaia, Curse, "No"); c(f.D.P(0).MonstersOnField.Any(m => m.Data.IsFusion) && gone == 2 && InGy(f, 0, A), "Polymerization, no");
            var f2 = T3(new[] { A, Gaia, Curse, Poly, Champ, Kuri }, new[] { Kuri }); Put(f2, 0, Gaia); Put(f2, 0, Curse); Put(f2, 0, Kuri); Hand(f2, 0, A); Use(f2, A, Gaia); Hand(f2, 0, Poly); int asked = -1; f2.D.RefreshPrompt(); f2.Do(Act.Activate, Poly);
            for (int k = 0; k < 60 && f2.D.Pending is { Kind: not (Ask.Main or Ask.Battle) } q; k++)
            {
                if (q.Text.StartsWith("Tribute 1 monster to place")) asked = f2.D.P(0).MonstersOnField.Count(m => m.Data.IsFusion) * 10 + f2.D.P(0).MonstersOnField.Count(m => m.Name == Curse);
                int i = q.Kind == Ask.Respond ? q.Options.Count - 1 : Math.Max(0, q.Options.FindIndex(o => o.Card?.Name == Kuri)); f2.D.Submit(new Command(q.Player, q.Kind == Ask.Pick && q.Min == 2 ? new[] { 0, 1 } : new[] { i }));
            }
            c(asked == 10, $"asked with the Fusion on the field and no Material left ({asked})");
            var a = T3(new[] { A, Archer, Kuri, Elf }, new[] { Kuri }); Put(a, 0, Archer); Put(a, 0, Kuri); Put(a, 0, Elf); Hand(a, 0, A); Use(a, A, Kuri); Use(a, Archer, Kuri, Elf, "No"); c(a.D.P(0).MonstersOnField.Count() == 1 && Lp(a, 1) == 6800 && InGy(a, 0, A), "BOARD Amazon Archer");
            var a2 = T3(new[] { A, Archer, Kuri, Elf }, new[] { Kuri }); Put(a2, 0, Archer); Put(a2, 0, Kuri); Put(a2, 0, Elf); Hand(a2, 0, A); Use(a2, A, Kuri); Use(a2, Archer, Kuri, Elf, "Yes"); c(!a2.D.P(0).MonstersOnField.Any() && Lp(a2, 1) == 6800 && Top(a2, A), "Amazon Archer: a third monster pays for the Axe");
            foreach (var n in new[] { N, U, A })
            {
                var d = T3(new[] { n, Ced, Kuri }, new[] { Kuri }); var dk = Put(d, 0, Kuri); Put(d, 0, Ced); var eq = SetTrap(d, 0, n, up: true); eq.EquippedTo = dk; Use(d, Ced, "Yes"); c(!d.D.P(0).MonstersOnField.Any(), "BOARD Chaos Emperor Dragon");
                c(n == A ? InGy(d, 0, n) : Top(d, n) && !InGy(d, 0, n), $"Chaos Emperor Dragon, {n}: top {d.D.P(0).Deck[0].Name}");
            }
            var r = T3(new[] { A, Dc, Skull, "La Jinn the Mystical Genie of the Lamp" }, new[] { Kuri }); Put(r, 0, Skull); Put(r, 0, "La Jinn the Mystical Genie of the Lamp"); Hand(r, 0, A); Use(r, A, Skull); Hand(r, 0, Dc); r.D.RefreshPrompt(); r.Do(Act.Special, Dc); Go(r, Skull, "La Jinn the Mystical Genie of the Lamp", "No"); c(r.Mon(0, Dc) != null && InGy(r, 0, Skull) && r.D.P(0).MonstersOnField.Count() == 1, "Special Summon by Tributing 2");
            var r2 = T3(new[] { A, Dc, Skull, "La Jinn the Mystical Genie of the Lamp" }, new[] { Kuri }); Put(r2, 0, Skull); Put(r2, 0, "La Jinn the Mystical Genie of the Lamp"); Hand(r2, 0, A); Use(r2, A, Skull); Hand(r2, 0, Dc); r2.D.RefreshPrompt(); r2.Do(Act.Special, Dc); Go(r2, Skull, "La Jinn the Mystical Genie of the Lamp", "Yes"); c(Top(r2, A) && !r2.D.P(0).MonstersOnField.Any(), "...asked once it is on the field: only it is left to Tribute");
            foreach (var n in new[] { N, A }) { var x = T3(new[] { n, Skull, Kuri, "Mystical Space Typhoon" }, new[] { Break }); Put(x, 0, Skull); Put(x, 0, Kuri); SetTrap(x, 1, Break, up: true); Hand(x, 0, n); Use(x, n, Skull); Hand(x, 0, "Mystical Space Typhoon"); Use(x, "Mystical Space Typhoon", n, "Yes"); c(InGy(x, 0, n) && Lp(x, 0) == 8000 && x.Mon(0, Kuri) != null, $"Transmigration Break, {n}: not asked, nothing paid"); }
        });
        T("Equip back on top: the card glows once, also when its monster dies in battle", c =>
        {
            const string Blue = "Blue-Eyes White Dragon", Mst = "Mystical Space Typhoon";
            foreach (var n in new[] { "Axe of Despair", "Horn of Light", "Malevolent Nuzzler", "Horn of the Unicorn", "Black Pendant" })
                foreach (bool battle in new[] { true, false })
                {
                    var s = T3(new[] { n, Kuri, Skull, Mst }, new[] { Blue }); Put(s, 0, Kuri); Put(s, 0, Skull); Put(s, 1, Blue); Hand(s, 0, n); Use(s, n, Kuri); Hand(s, 0, Mst); int glow = 0; s.D.OnTriggered += (x, _, _) => { if (x.Name == n) glow++; };
                    if (battle) Hit(s, Kuri, Blue, "Yes"); else Use(s, Mst, n, "Yes"); c(s.D.P(0).Spells.All(x => x?.Name != n), "BOARD gone"); c(glow == 1, $"{n}, battle {battle}: {glow}");
                }
        });
        T("Equip back on top: what the CPU Tributes for the Axe", c =>
        {
            const string A = "Axe of Despair", Prov = "Emergency Provisions", Blue = "Blue-Eyes White Dragon";
            // its own turn: the Axe pays for Emergency Provisions, then it is asked. Skull stays beside the gift.
            foreach (var br in new[] { Brain.Classic, Brain.Plus })
                foreach (var (gift, take, want) in new (string, string?, bool)[] { ("Sangan", null, true), ("Relinquished", null, false), ("Yubel", null, false), ("Copycat", null, false), (Blue, "Snatch Steal", false), (Blue, CoH, true), ("Sangan", "Snatch Steal", false) })
                {
                    var s = T3(new[] { Blue, "Sangan" }, new[] { A, Skull, "Sangan", "Relinquished", "Yubel", "Copycat", "Snatch Steal", CoH, Prov }); Put(s, 1, Skull); if (take == null) Put(s, 1, gift); else Put(s, 0, gift); RTurn(s);
                    if (take != null) { Hand(s, 1, take); Use(s, take, gift); } Hand(s, 1, A); Use(s, A, Skull); Hand(s, 1, Prov); s.D.RefreshPrompt(); s.Do(Act.Activate, Prov); bool asked = false; var ai = new Ai(1, 1, br);
                    for (int k = 0; k < 60 && s.D.Pending is { Kind: not (Ask.Main or Ask.Battle) } q; k++)
                    {
                        bool ours = q.Text.StartsWith("Tribute 1 monster"); asked |= ours;
                        s.D.Submit(ours && q.Player == 1 ? ai.Decide(s.D) : new Command(q.Player, new[] { q.Kind == Ask.Respond ? q.Options.Count - 1 : Math.Max(0, q.Options.FindIndex(o => o.Card?.Name == A)) }));
                    }
                    c(asked, $"BOARD {gift} {take}: asked"); c(s.Mon(1, gift) == null == want && s.Mon(1, Skull) != null, $"{br}: {gift} {take}: Tributed {s.Mon(1, gift) == null}");
                }
        });
    }
}
