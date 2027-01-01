using PoC.Engine;
using Sc = PoC.Check.Scenarios.Sc;

namespace PoC.Check;

/// 3.0 expansion, patch 18: the 52 cards of the groups "Special Summon Spells/Traps" and "Graveyard / banish manipulation" against their text.
static partial class LabTests
{
    static void Patch18(Action<string, Action<Action<bool, string>>> T)
    {
        const string Skull = "Summoned Skull", Kuri = "Kuriboh", Axe = "Axe Raider", Hole = "Dark Hole", Reborn = "Monster Reborn", Macro = "Macro Cosmos", Valley = "Necrovalley", BE = "Blue-Eyes White Dragon", Elf = "Mystical Elf",
            Mst = "Mystical Space Typhoon", DM = "Dark Magician", Jar = "Jar of Greed", Ops = "Royal Oppression", Pot = "Pot of Greed", Hane = "Hane-Hane", Lock = "Deck Lockdown", CoH = "Change of Heart", Off = "Offerings to the Doomed";
        string[] none = Array.Empty<string>();
        Card Up(Sc s, int p, string n) => SetTrap(s, p, n, up: true);
        void Turn(Sc s, int n = 1) { while (n-- > 0) { s.EndTurn(); Go(s); } }
        bool InHand(Sc s, int p, string n) => s.D.P(p).Hand.Any(k => k.Name == n);
        bool InGy(Sc s, int p, string n) => s.D.P(p).Grave.Any(k => k.Name == n);
        int Count(Sc s, int p, string n) => s.D.P(p).MonstersOnField.Count(m => m.Name == n);
        bool May(Sc s, Act a, string card) { s.D.RefreshPrompt(); return s.D.Pending!.Options.Any(o => o.Act == a && o.Card?.Name == card); }
        void Full(Sc s, int n = 5) { for (int i = 0; i < n; i++) Put(s, 0, Kuri); }

        // ------------------------------------------------------------------ Special Summon Spells / Traps

        T("P18 All-Out Attacks", c =>
        {
            var s = T3(new[] { "All-Out Attacks", Reborn, Skull }, new[] { BE }); Up(s, 0, "All-Out Attacks"); Gy(s, 0, Skull); Put(s, 1, BE); Hand(s, 0, Reborn); Use(s, Reborn, Skull);
            c(s.Mon(0, Skull) is { Defense: false, FaceUp: true }, "Attack Position"); ToBattle(s); s.D.RefreshPrompt(); c(!s.D.Pending!.Options.Any(o => o.Act is Act.ToMain2 or Act.EndTurn), "it must attack, even into Blue-Eyes");
            var n = T3(new[] { "All-Out Attacks", Axe }, new[] { BE }); Up(n, 0, "All-Out Attacks"); Put(n, 1, BE); Hand(n, 0, Axe); n.D.RefreshPrompt(); n.Do(Act.Summon, Axe); Go(n); ToBattle(n); n.D.RefreshPrompt(); c(n.D.Pending!.Options.Any(o => o.Act is Act.ToMain2 or Act.EndTurn), "not for a Normal Summon");
        });
        T("P18 Ancient Rules", c =>
        {
            const string n = "Ancient Rules"; var s = T3(new[] { n, BE, Skull, Axe, "Jinzo" }, none); Hand(s, 0, n, BE, "Jinzo"); Use(s, n, BE); c(s.Mon(0, BE) != null, "Blue-Eyes from the hand");
            var l = T3(new[] { n, Axe, "Jinzo" }, none); Hand(l, 0, n, Axe, "Jinzo"); c(!Can(l, n), "not a Level 4, not an Effect Monster");
            var f = T3(new[] { n, BE, Kuri, Kuri, Kuri, Kuri, Kuri }, none); Full(f); Hand(f, 0, n, BE); c(!Can(f, n), "no free zone");
        });
        T("P18 Array of Revealing Light", c =>
        {
            const string n = "Array of Revealing Light"; var s = T3(new[] { n, Axe, Skull }, none); Hand(s, 0, n, Axe); Put(s, 0, Skull); Use(s, n, "Warrior"); s.D.RefreshPrompt(); s.Do(Act.Summon, Axe); Go(s);
            c(!CanDirect(s, Axe) && CanDirect(s, Skull), "the Warrior Summoned this turn can't attack, the Fiend may"); Turn(s, 2); c(CanDirect(s, Axe), "next turn it may");
        });
        T("P18 Battery Charger", c =>
        {
            const string n = "Battery Charger", AA = "Batteryman AA"; var s = T3(new[] { n, AA }, none); Gy(s, 0, AA); Hand(s, 0, n); Use(s, n, AA); c(s.Mon(0, AA) != null && Lp(s, 0) == 7500, "back for 500");
            var v = T3(new[] { n, AA, Valley }, none); Up(v, 0, Valley); Gy(v, 0, AA); Hand(v, 0, n); c(!Can(v, n), "Necrovalley"); var e = T3(new[] { n, AA }, new[] { AA }); Gy(e, 1, AA); Hand(e, 0, n); c(!Can(e, n), "only your GY");
        });
        foreach (var (n, mon) in new[] { ("Call of the Mummy", "Dragon Zombie"), ("Valhalla, Hall of the Fallen", "Dancing Fairy") })
            T("P18 " + n, c =>
            {
                var s = T3(new[] { n, mon, mon, Kuri }, none); Up(s, 0, n); Hand(s, 0, mon, mon); Use(s, n, mon); c(Count(s, 0, mon) == 1, "Special Summoned"); c(!Can(s, n), "only with no monsters, once per turn");
                var k = T3(new[] { n, mon, Kuri }, none); Up(k, 0, n); Put(k, 0, Kuri); Hand(k, 0, mon); c(!Can(k, n), "you control a monster"); var o = T3(new[] { n, Axe }, none); Up(o, 0, n); Hand(o, 0, Axe); c(!Can(o, n), "wrong Type");
            });
        T("P18 Cocoon Rebirth", c =>
        {
            const string n = "Cocoon Rebirth", Ch = "Chrysalis Dolphin", Big = "Elemental HERO Aqua Dolphin", Real = "Neo-Spacian Aqua Dolphin"; _ = Big;
            foreach (int who in new[] { 0, 1 })
            {
                var s = T3(new[] { n, Ch, Real, Kuri, Kuri, Kuri, Kuri }, new[] { Real }); Up(s, 0, n); Put(s, 0, Ch); Full(s, 4); Gy(s, who, Real); Use(s, n, Ch, Real); c(s.Mon(0, Real) != null && InGy(s, 0, Ch), $"from player {who}'s GY, with a full field");
            }
            var e = T3(new[] { n, Ch }, none); Up(e, 0, n); Put(e, 0, Ch); c(!Can(e, n), "none in a GY"); var v = T3(new[] { n, Ch, Real, Valley }, none); Up(v, 0, n); Up(v, 0, Valley); Put(v, 0, Ch); Gy(v, 0, Real); c(!Can(v, n), "Necrovalley");
        });
        T("P18 Rose Bud", c =>
        {
            const string n = "Rose Bud", K = "Elemental HERO Knospe", P = "Elemental HERO Poison Rose"; foreach (bool hand in new[] { true, false })
            {
                var s = T3(new[] { n, K, P, Kuri, Kuri, Kuri, Kuri }, none); Put(s, 0, K); Full(s, 4); if (hand) Hand(s, 0, n, P); else Hand(s, 0, n); Use(s, n, K, P); c(s.Mon(0, P) != null && InGy(s, 0, K), $"from the {(hand ? "hand" : "Deck")}, with a full field");
            }
            var e = T3(new[] { n, K }, none); Put(e, 0, K); Hand(e, 0, n); c(!Can(e, n), "no Poison Rose left");
        });
        T("P18 Conscription", c =>
        {
            foreach (var (top, comes) in new[] { (Axe, true), (Pot, false), ("Dark Necrofear", false) })
            {
                var s = T3(new[] { "Conscription" }, new[] { top }); SetTrap(s, 0, "Conscription"); var d = s.D.P(1).Deck; var k = d.First(x => x.Name == top); d.Remove(k); d.Insert(0, k); Use(s, "Conscription");
                c(comes ? s.Mon(0, top) != null : InHand(s, 1, top) && s.Mon(0, top) == null, $"{top}: {(comes ? "to your field" : "to their hand")}");
            }
        });
        T("P18 Crop Circles", c =>
        {
            const string n = "Crop Circles", G = "Alien Grey"; var s = T3(new[] { n, Kuri, Kuri, G, "Alien Warrior" }, none); SetTrap(s, 0, n); Put(s, 0, Kuri); Put(s, 0, Kuri); int lv = s.D.P(0).Deck.First(k => k.Name == G).Data.Level; s.D.RefreshPrompt(); s.Do(Act.Activate, n);
            c(s.D.Pending is { Kind: Ask.Pick }, "asks which"); s.D.Submit(new Command(0, new[] { 0, 1 })); Go(s, G); c(lv == 2 ? s.Mon(0, G) != null && Lp(s, 0) == 8000 : Lp(s, 0) == 6000, $"two Kuribohs: a Level 2 Alien (Grey is Level {lv})");
            var f = T3(new[] { n, Skull }, none); SetTrap(f, 0, n); Put(f, 0, Skull); Use(f, n, Skull); c(Lp(f, 0) == 6000 && InGy(f, 0, Skull), "none of that Level: 2000 damage");
            var m = T3(new[] { n, Skull, Macro }, none); Up(m, 0, Macro); SetTrap(m, 0, n); Put(m, 0, Skull); c(!Can(m, n), "it can't be sent to the GY under Macro Cosmos");
            var t = T3(new[] { n, "Scapegoat" }, none); SetTrap(t, 0, n); Hand(t, 0, "Scapegoat"); Use(t, "Scapegoat"); c(!Can(t, n), "Tokens don't go to the GY");
        });
        T("P18 Crystal Promise", c =>
        {
            const string n = "Crystal Promise", R = "Crystal Beast Ruby Carbuncle", A = "Crystal Beast Amber Mammoth"; var s = T3(new[] { n, R, A }, none); Up(s, 0, A); Hand(s, 0, n); Use(s, n, A); c(s.Mon(0, A) != null && !s.D.P(0).SpellsOnField.Any(k => k.Name == A), "to the field");
            var e = T3(new[] { n, R }, none); Hand(e, 0, n); Gy(e, 0, R); c(!Can(e, n), "none in the Spell & Trap Zone");
        });
        T("P18 Crystal Abundance", c =>
        {
            const string n = "Crystal Abundance", R = "Crystal Beast Ruby Carbuncle"; string[] four = { "Crystal Beast Amber Mammoth", "Crystal Beast Topaz Tiger", "Crystal Beast Amethyst Cat", "Crystal Beast Cobalt Eagle" };
            Sc Board(string[] mine, string[] theirs) { var b = T3(four.Append(n).Concat(mine).ToArray(), theirs); foreach (var k in four) Up(b, 0, k); return b; }
            var s = Board(new[] { Skull }, new[] { Axe, BE }); Put(s, 0, Skull); Put(s, 1, Axe); Put(s, 1, BE); Hand(s, 0, n); Use(s, n, four.Concat(four).ToArray()); c(InGy(s, 0, Skull) && InGy(s, 1, Axe) && InGy(s, 1, BE), "the field goes"); c(s.D.P(0).MonstersOnField.Count() == 2, $"two of theirs, two Crystal Beasts ({s.D.P(0).MonstersOnField.Count()})");
            var t = Board(none, new[] { "Scapegoat", Axe }); Put(t, 1, Axe); SetTrap(t, 1, "Scapegoat"); Hand(t, 0, n); t.D.RefreshPrompt(); t.Do(Act.Activate, n); t.D.Submit(new Command(0, new[] { 0, 1, 2, 3 })); c(With(t, "Scapegoat"), "BOARD"); c(t.D.P(0).MonstersOnField.Count() <= 2, $"Tokens never reach the GY ({t.D.P(0).MonstersOnField.Count()})");
            var few = T3(four.Append(n).ToArray(), none); foreach (var k in four.Take(3)) Up(few, 0, k); Hand(few, 0, n); c(!Can(few, n), "three are not enough"); _ = R;
        });
        T("P18 Dark World Grimoire", c =>
        {
            const string n = "Dark World Grimoire"; var s = T3(new[] { n, Skull, Elf, Elf, Elf, Elf, Elf, Elf }, none); Up(s, 0, n); Hand(s, 0, Skull, Elf, Elf, Elf, Elf, Elf, Elf); s.D.RefreshPrompt(); s.Do(Act.EndTurn); Go(s, Skull, Skull); c(s.Mon(0, Skull) != null, "discarded for the hand limit, Special Summoned");
        });
        T("P18 Dimensional Inversion", c =>
        {
            const string n = "Dimensional Inversion", Soul = "Soul Release"; var s = T3(new[] { Soul }, new[] { n, Skull, Axe }); Gy(s, 1, Skull); Gy(s, 1, Axe); SetTrap(s, 1, n); Hand(s, 0, Soul); s.D.RefreshPrompt(); s.Do(Act.Activate, Soul); bool u = With(s, n, Skull); c(u && s.Mon(1, Skull) != null, "banished by the opponent's effect");
            var o = T3(new[] { Soul, n, Skull }, none); Gy(o, 0, Skull); SetTrap(o, 0, n); Hand(o, 0, Soul); o.D.RefreshPrompt(); o.Do(Act.Activate, Soul); c(!With(o, n, Skull), "not by your own");
        });
        T("P18 released: D - Time, Trojan Blast could never be activated", c =>
        {
            const string D = "D - Time", A = "Elemental HERO Sparkman", F = "Destiny HERO - Fear Monger"; var s = T3(new[] { Off }, new[] { D, A, F }); Put(s, 1, A); SetTrap(s, 1, D); Hand(s, 0, Off); s.D.RefreshPrompt(); s.Do(Act.Activate, Off); bool u = With(s, D, A, F); c(u, "offered as your Elemental HERO leaves the field");
            var o = T3(new[] { Off }, new[] { D, Axe, F }); Put(o, 1, Axe); SetTrap(o, 1, D); Hand(o, 0, Off); o.D.RefreshPrompt(); o.Do(Act.Activate, Off); c(!With(o, D, Axe), "not for another monster");
            var t = T3(new[] { CoH }, new[] { "Trojan Blast", Skull }); Put(t, 1, Skull); SetTrap(t, 1, "Trojan Blast"); Hand(t, 0, CoH); t.D.RefreshPrompt(); t.Do(Act.Activate, CoH); c(With(t, "Trojan Blast", Skull), "offered"); c(Lp(t, 0) == 5500 && t.Mon(0, Skull) == null, $"destroyed, 2500 damage ({Lp(t, 0)})");
        });
        T("P18 Fires of Doomsday", c =>
        {
            const string n = "Fires of Doomsday"; var s = T3(new[] { n, Skull, BE, "Curse of Dragon", Axe, Reborn }, none); Hand(s, 0, n, Skull, Axe, Reborn); Gy(s, 0, BE); Use(s, n); c(Count(s, 0, "Doomsday Token") == 2 && s.D.P(0).MonstersOnField.All(m => m.Defense), "two in Defense Position");
            c(!May(s, Act.Summon, Axe) && !Can(s, Reborn) && !May(s, Act.Summon, Skull), "no other Summon this turn"); c(May(s, Act.Set, Axe), "a Set is allowed"); Turn(s, 2); Hand(s, 0, Skull, "Curse of Dragon"); c(May(s, Act.Summon, Skull), "a Tribute for a DARK monster"); s.D.RefreshPrompt(); s.Do(Act.Summon, Skull); Go(s); c(s.Mon(0, Skull) != null && Count(s, 0, "Doomsday Token") == 1, "Tributed");
            var w = T3(new[] { n, BE }, none); Hand(w, 0, n); Use(w, n); Turn(w, 2); Hand(w, 0, BE); c(!May(w, Act.Summon, BE), "not for a LIGHT monster");
            var b = T3(new[] { n, Axe }, none); Hand(b, 0, n, Axe); b.D.RefreshPrompt(); b.Do(Act.Summon, Axe); Go(b); c(!Can(b, n), "not after a Summon"); var z = T3(new[] { n, Kuri, Kuri, Kuri, Kuri }, none); Full(z, 4); Hand(z, 0, n); c(!Can(z, n), "needs two zones");
        });
        T("P18 Gateway to Dark World", c =>
        {
            const string n = "Gateway to Dark World", Z = "Zure, Knight of Dark World"; var s = T3(new[] { n, Z, Axe }, none); Gy(s, 0, Z); Hand(s, 0, n, Axe); Use(s, n, Z); c(s.Mon(0, Z) != null, "Special Summoned"); c(!May(s, Act.Summon, Axe) && May(s, Act.Set, Axe), "then only Sets");
            var b = T3(new[] { n, Z, Axe }, none); Gy(b, 0, Z); Hand(b, 0, n, Axe); b.D.RefreshPrompt(); b.Do(Act.Summon, Axe); Go(b); c(!Can(b, n), "not after a Summon"); var v = T3(new[] { n, Z, Valley }, none); Up(v, 0, Valley); Gy(v, 0, Z); Hand(v, 0, n); c(!Can(v, n), "Necrovalley");
        });
        T("P18 Foolish Revival", c =>
        {
            const string n = "Foolish Revival"; var s = T3(new[] { n, Skull }, new[] { Kuri, Skull }); SetTrap(s, 0, n); Gy(s, 1, Kuri); Gy(s, 1, Skull); Use(s, n, Kuri); c(s.Mon(1, Kuri) is { Defense: true, FaceUp: true }, "to their field, in Defense");
            var o = T3(new[] { n, Skull }, none); SetTrap(o, 0, n); Gy(o, 0, Skull); c(!Can(o, n), "only their GY");
        });
        T("P18 HERO's Bond", c =>
        {
            const string n = "HERO's Bond", A = "Elemental HERO Avian", B1 = "Elemental HERO Burstinatrix", N = "Elemental HERO Neos"; var s = T3(new[] { n, A, B1, N }, none); Put(s, 0, N); Hand(s, 0, n, A, B1); s.D.RefreshPrompt(); s.Do(Act.Activate, n); Go(s, A, B1); c(s.Mon(0, A) != null && s.Mon(0, B1) != null, "both");
            var o = T3(new[] { n, A, N }, none); Put(o, 0, N); Hand(o, 0, n, A); c(!Can(o, n), "needs two"); var h = T3(new[] { n, A, B1 }, none); Hand(h, 0, n, A, B1); c(!Can(h, n), "needs a HERO on the field"); var t = T3(new[] { n, A, B1 }, new[] { N }); Put(t, 1, N); Hand(t, 0, n, A, B1); c(Can(t, n), "theirs counts");
        });
        T("P18 Miraculous Rebirth", c =>
        {
            const string n = "Miraculous Rebirth"; var s = T3(new[] { n, n, Pot, Skull, Jar }, new[] { "Ojama Trio" }); SetTrap(s, 0, n); Hand(s, 0, Pot); Gy(s, 0, Skull); c(!Can(s, n), "not as Chain Link 1");
            SetTrap(s, 0, Jar); SetTrap(s, 1, "Ojama Trio"); s.D.RefreshPrompt(); s.Do(Act.Activate, Pot); int at = -1; var order = new Queue<string>(new[] { "1Ojama Trio", "0" + Jar });
            for (int g = 0; g < 60 && s.D.Pending is { Kind: not (Ask.Main or Ask.Battle) } p; g++)
            {
                if (p.Kind == Ask.Respond && p.Options.Any(o => o.Card?.Name == n) && at < 0) { at = s.D.Chain.Count; s.Respond(n); }
                else if (p.Kind == Ask.Respond && order.TryPeek(out var k) && k[0] - '0' == p.Player && p.Options.Any(o => o.Card?.Name == k[1..])) { order.Dequeue(); s.Respond(k[1..]); }
                else if (p.Kind == Ask.Pick && p.Options.FindIndex(o => o.Card?.Name == Skull) is >= 0 and var i) s.D.Submit(new Command(p.Player, new[] { i })); else Go1(s);
            }
            c(at == 3 && s.Mon(0, Skull) != null, $"as Chain Link 4 (offered with {at} links)");
        });
        T("P18 Reasoning", c =>
        {
            const string n = "Reasoning"; Sc Board(params string[] top) { var b = T3(top.Append(n).ToArray(), none); var d = b.D.P(0).Deck; foreach (var k in top.Reverse()) { var x = d.First(y => y.Name == k); d.Remove(x); d.Insert(0, x); } Hand(b, 0, n); return b; }
            var s = Board(Pot, "Dark Necrofear", Skull); Use(s, n, "4", "Level 4"); c(s.Mon(0, Skull) != null && InGy(s, 0, Pot) && InGy(s, 0, "Dark Necrofear"), $"Level 6 comes, the others go to the GY");
            
            var h = Board(Pot, Skull); h.D.RefreshPrompt(); h.Do(Act.Activate, n); for (int g = 0; g < 40 && h.D.Pending is { Kind: not (Ask.Main or Ask.Battle) } p; g++) if (p.Kind == Ask.Choose) { c(p.Player == 1, "the opponent declares"); h.D.Submit(new Command(p.Player, new[] { 5 })); } else Go1(h);
            c(h.Mon(0, Skull) == null && InGy(h, 0, Skull) && InGy(h, 0, Pot), "declared 6: all to the GY");
        });
        T("P18 Stumbling", c =>
        {
            var s = T3(new[] { "Stumbling", Axe, Reborn, Skull }, none); Up(s, 0, "Stumbling"); Hand(s, 0, Axe, Reborn); Gy(s, 0, Skull); s.D.RefreshPrompt(); s.Do(Act.Summon, Axe); Go(s); c(s.Mon(0, Axe)!.Defense, "Normal Summon"); Use(s, Reborn, Skull); c(s.Mon(0, Skull)!.Defense, "Special Summon");
            var f = T3(new[] { "Stumbling", Axe }, none); Up(f, 0, "Stumbling"); FlipIt(f, Axe); c(f.Mon(0, Axe) is { Defense: true, FaceUp: true }, "Flip Summon");
        });
        T("P18 The League of Uniform Nomenclature", c =>
        {
            const string n = "The League of Uniform Nomenclature", W = "Skull Servant"; var s = T3(new[] { n, W, W, W }, none); SetTrap(s, 0, n); Put(s, 0, W); Use(s, n, W); c(Count(s, 0, W) == 3, $"all copies ({Count(s, 0, W)})");
            var e = T3(new[] { n, Kuri, Kuri }, none); SetTrap(e, 0, n); Put(e, 0, Kuri); c(!Can(e, n), "Effect Monster"); var h = T3(new[] { n, Axe, Axe }, none); SetTrap(h, 0, n); Put(h, 0, Axe); c(!Can(h, n), "Level 4"); var o = T3(new[] { n, W }, none); SetTrap(o, 0, n); Put(o, 0, W); c(!Can(o, n), "no copy left");
        });
        T("P18 The Puppet Magic of Dark Ruler", c =>
        {
            const string n = "The Puppet Magic of Dark Ruler"; var s = T3(new[] { n, Skull, Axe, "Skull Servant", "Skull Servant" }, none); Gy(s, 0, Skull); Put(s, 0, Axe); Put(s, 0, "Skull Servant"); Put(s, 0, "Skull Servant"); Hand(s, 0, n); Use(s, n, Skull, Axe, "Skull Servant", "Skull Servant");
            c(s.Mon(0, Skull) != null && s.Mon(0, Axe) == null && s.D.P(0).Banished.Count == 3, $"Levels 4+1+1 banished ({s.D.P(0).Banished.Count})"); var e = T3(new[] { n, Skull, Axe }, none); Gy(e, 0, Skull); Put(e, 0, Axe); Hand(e, 0, n); c(!Can(e, n), "4 is not 6");
        });
        T("P18 Two-Man Cell Battle", c =>
        {
            const string n = "Two-Man Cell Battle"; var s = T3(new[] { n, Axe, Kuri }, new[] { Axe }); Up(s, 0, n); Hand(s, 0, Axe, Kuri); s.EndTurn(); Go(s, Axe); c(s.Mon(0, Axe) != null, "your End Phase"); Hand(s, 1, Axe); s.EndTurn(); Go(s, Axe); c(s.Mon(1, Axe) != null, "theirs: their hand");
        });

        // ------------------------------------------------------------------ Graveyard / banish

        T("P18 Altar for Tribute", c =>
        {
            const string n = "Altar for Tribute"; var s = T3(new[] { n, Skull }, none); SetTrap(s, 0, n); Put(s, 0, Skull); Use(s, n, Skull); c(InGy(s, 0, Skull) && Lp(s, 0) == 10500, $"{Lp(s, 0)}"); var o = T3(new[] { n }, new[] { Skull }); SetTrap(o, 0, n); Put(o, 1, Skull); c(!Can(o, n), "only yours");
        });
        T("P18 Ante", c =>
        {
            foreach (var (a, b, l0, l1) in new[] { (Skull, Axe, 8000, 7000), (Axe, Skull, 7000, 8000), (Axe, Axe, 8000, 8000), (Pot, Axe, 7000, 8000) })
            {
                var s = T3(new[] { "Ante", a }, new[] { b }); Hand(s, 0, "Ante", a); Hand(s, 1, b); Use(s, "Ante"); c(Lp(s, 0) == l0 && Lp(s, 1) == l1 && InGy(s, 0, a) == (l0 < 8000) && InGy(s, 1, b) == (l1 < 8000), $"{a} / {b}: {Lp(s, 0)} / {Lp(s, 1)}");
            }
            var e = T3(new[] { "Ante", Axe }, none); Hand(e, 0, "Ante", Axe); c(!Can(e, "Ante"), "their hand is empty");
        });
        T("P18 Arsenal Robber", c => { var s = T3(new[] { "Arsenal Robber" }, new[] { "Axe of Despair" }); SetTrap(s, 0, "Arsenal Robber"); Use(s, "Arsenal Robber"); c(InGy(s, 1, "Axe of Despair"), "sent"); var e = T3(new[] { "Arsenal Robber" }, new[] { Mst }); SetTrap(e, 0, "Arsenal Robber"); c(!Can(e, "Arsenal Robber"), "no Equip Spell"); });
        T("P18 Blasting the Ruins", c =>
        {
            const string n = "Blasting the Ruins"; foreach (int k in new[] { 29, 30 })
            {
                var s = T3(new[] { n }, none); SetTrap(s, 0, n); while (s.D.P(0).Grave.Count < k) { var x = s.D.P(0).Deck.Count > 0 ? s.D.P(0).Deck[^1] : s.D.MakeToken("Kuriboh", 0, 0, 0, "DARK", "Fiend", 1); s.D.P(0).Deck.Remove(x); x.Loc = Loc.Grave; s.D.P(0).Grave.Add(x); }
                bool can = Can(s, n); c(can == (k == 30), $"{k} cards: {can}"); if (can) { Use(s, n); c(Lp(s, 1) == 5000, "3000 damage"); }
            }
        });
        T("P18 Blessings of the Nile", c =>
        {
            const string n = "Blessings of the Nile"; var s = T3(new[] { "Delinquent Duo" }, new[] { n, Axe, Skull }); Up(s, 1, n); Hand(s, 0, "Delinquent Duo"); Hand(s, 1, Axe, Skull); Use(s, "Delinquent Duo"); c(Lp(s, 1) is 9000 or 10000, $"their discard effect: {Lp(s, 1)}");
            var o = T3(new[] { n, "Graceful Charity" }, none); Up(o, 0, n); Hand(o, 0, "Graceful Charity"); Use(o, "Graceful Charity"); c(Lp(o, 0) == 8000, "not for your own");
        });
        T("P18 Bubble Crash", c =>
        {
            const string n = "Bubble Crash"; var s = T3(new[] { n, Elf, Elf, Elf, Elf, Elf, Elf, Axe }, new[] { Kuri }); SetTrap(s, 0, n); Put(s, 0, Axe); Hand(s, 0, Elf, Elf, Elf, Elf, Elf, Elf); Put(s, 1, Kuri); Use(s, n); c(s.D.P(0).Hand.Count + s.D.P(0).FieldCards.Count() == 5 && s.Mon(1, Kuri) != null, $"down to 5 ({s.D.P(0).Hand.Count + s.D.P(0).FieldCards.Count()})");
            var e = T3(new[] { n, Elf, Elf }, none); SetTrap(e, 0, n); Hand(e, 0, Elf, Elf); c(!Can(e, n), "nobody has 6");
        });
        T("P18 Cry Havoc!", c =>
        {
            const string n = "Cry Havoc!"; var s = T3(new[] { n, Kuri, Axe, Axe, "Jinzo" }, none); Up(s, 0, n); Gy(s, 0, Kuri); Hand(s, 0, Axe, Axe); s.D.RefreshPrompt(); s.Do(Act.Summon, Axe); Go(s); Use(s, n, Kuri, Axe, "Normal Summon"); c(Count(s, 0, Axe) == 2 && s.D.P(0).Banished.Count == 1, $"a second Normal Summon ({Count(s, 0, Axe)})");
            var e = T3(new[] { n, Kuri, "Skilled Dark Magician" }, none); Up(e, 0, n); Gy(e, 0, Kuri); Hand(e, 0, "Skilled Dark Magician"); c(!Can(e, n), "only a Normal Monster"); var v = T3(new[] { n, Kuri, Axe, Valley }, none); Up(v, 0, n); Up(v, 0, Valley); Gy(v, 0, Kuri); Hand(v, 0, Axe); c(!Can(v, n), "Necrovalley");
            var t = T3(new[] { n, Kuri, Axe }, none); Up(t, 0, n); Gy(t, 0, Kuri); Hand(t, 0, Axe); Use(t, n, Kuri, Axe, "Set"); c(t.Mon(0, Axe) is { FaceUp: false }, "or a Set");
        });
        T("P18 Crystal Blessing", c =>
        {
            const string n = "Crystal Blessing", A = "Crystal Beast Amber Mammoth", B1 = "Crystal Beast Topaz Tiger"; var s = T3(new[] { n, A, B1 }, none); Gy(s, 0, A); Gy(s, 0, B1); Hand(s, 0, n); Use(s, n, A, B1); c(s.D.P(0).SpellsOnField.Count(k => k.Name is A or B1 && k.FaceUp) == 2, "both as Continuous Spells");
            var v = T3(new[] { n, A, Valley }, none); Up(v, 0, Valley); Gy(v, 0, A); Hand(v, 0, n); c(!Can(v, n), "Necrovalley"); var e = T3(new[] { n, Axe }, none); Gy(e, 0, Axe); Hand(e, 0, n); c(!Can(e, n), "no Crystal Beast");
            var z = T3(new[] { n, A, Jar, Jar, Jar, Jar }, none); for (int i = 0; i < 4; i++) SetTrap(z, 0, Jar); Gy(z, 0, A); Hand(z, 0, n); c(!Can(z, n), "it takes the last zone itself");
        });
        T("P18 D.D. Borderline", c =>
        {
            const string n = "D.D. Borderline"; var s = T3(new[] { n, Skull, Mst }, new[] { Skull }); Hand(s, 0, n, Mst); Put(s, 0, Skull); Put(s, 1, Skull); Use(s, n); c(!May(s, Act.ToBattle, "") && !s.D.Pending!.Options.Any(o => o.Act == Act.ToBattle), "no Battle Phase, at once"); Turn(s); s.D.RefreshPrompt(); c(!s.D.Pending!.Options.Any(o => o.Act == Act.ToBattle), "nor theirs");
            var g = T3(new[] { n, Skull, Pot }, none); Up(g, 0, n); Put(g, 0, Skull); g.D.RefreshPrompt(); c(!g.D.Pending!.Options.Any(o => o.Act == Act.ToBattle), "locked"); Gy(g, 0, Pot); g.D.RefreshPrompt(); c(g.D.Pending!.Options.Any(o => o.Act == Act.ToBattle), "free as soon as a Spell is in your GY");
        });
        T("P18 Disappear", c =>
        {
            const string n = "Disappear"; var s = T3(new[] { n }, new[] { Skull }); SetTrap(s, 0, n); Gy(s, 1, Skull); Use(s, n, Skull); c(s.D.P(1).Banished.Any(k => k.Name == Skull), "banished"); var v = T3(new[] { n }, new[] { Skull, Valley }); Up(v, 1, Valley); SetTrap(v, 0, n); Gy(v, 1, Skull); c(!Can(v, n), "Necrovalley");
        });
        T("P18 Double Attack", c =>
        {
            const string n = "Double Attack"; var s = T3(new[] { n, Skull, Axe, BE }, none); Put(s, 0, Axe); Put(s, 0, BE); Hand(s, 0, n, Skull); Use(s, n, Skull, Axe); c(InGy(s, 0, Skull), "discarded"); Direct(s, Axe); c(Lp(s, 1) == 6300, "first attack"); s.D.RefreshPrompt(); c(s.D.Pending!.Options.Any(o => o.Act == Act.Attack && o.Card?.Name == Axe), "attacks again");
            var e = T3(new[] { n, Axe, BE }, none); Put(e, 0, BE); Hand(e, 0, n, Axe); c(!Can(e, n), "no lower Level"); var m = T3(new[] { n, Skull, Axe, Macro }, none); Up(m, 0, Macro); Put(m, 0, Axe); Hand(m, 0, n, Skull); c(!Can(m, n), "Macro Cosmos: it can't be discarded to the GY");
        });
        T("P18 Fengsheng Mirror", c => { const string n = "Fengsheng Mirror", Sp = "Yata-Garasu"; var s = T3(new[] { n }, new[] { Sp, Axe }); Hand(s, 0, n); Hand(s, 1, Axe, Sp); Use(s, n, Sp); c(InGy(s, 1, Sp) && InHand(s, 1, Axe), "the Spirit"); var e = T3(new[] { n }, new[] { Axe }); Hand(e, 0, n); Hand(e, 1, Axe); Use(e, n); c(InHand(e, 1, Axe), "nothing else"); });
        T("P18 Good Goblin Housekeeping", c =>
        {
            const string n = "Good Goblin Housekeeping"; var s = T3(new[] { n, n, n }, none); Gy(s, 0, n); Gy(s, 0, n); SetTrap(s, 0, n); int d = s.D.P(0).Deck.Count; Use(s, n); c(s.D.P(0).Hand.Count == 2 && s.D.P(0).Deck.Count == d - 2, $"two in the GY: draw 3, return 1 (hand {s.D.P(0).Hand.Count})");
        });
        T("P18 Grave Lure", c =>
        {
            const string n = "Grave Lure"; var s = T3(new[] { n }, none); SetTrap(s, 0, n); var top = s.D.P(1).Deck[0]; Use(s, n); var d = s.D.P(1).Deck; c(d.Contains(top), "still in the Deck"); d.Remove(top); d.Insert(0, top); Turn(s); c(top.Loc == Loc.Grave, $"drawn: to the GY ({top.Loc})");
        });
        T("P18 Hard-sellin' Zombie", c =>
        {
            const string n = "Hard-sellin' Zombie"; var s = T3(new[] { n, Skull }, new[] { Axe }); Up(s, 0, n); Put(s, 0, Skull); Gy(s, 1, Axe); Direct(s, Skull, Axe); c(s.D.P(1).Deck[^1].Name == Axe, "to the bottom of their Deck"); var v = T3(new[] { n, Skull, Valley }, new[] { Axe }); Up(v, 0, n); Up(v, 0, Valley); Put(v, 0, Skull); Gy(v, 1, Axe); Direct(v, Skull, Axe); c(InGy(v, 1, Axe), "Necrovalley");
        });
        T("P18 Hidden Spellbook", c =>
        {
            const string n = "Hidden Spellbook"; var s = T3(new[] { n, Pot, Mst }, none); SetTrap(s, 0, n); Gy(s, 0, Pot); Gy(s, 0, Mst); Use(s, n, Pot, Mst); c(!InGy(s, 0, Pot) && !InGy(s, 0, Mst), "both back"); var o = T3(new[] { n, Pot }, none); SetTrap(o, 0, n); Gy(o, 0, Pot); c(!Can(o, n), "needs two");
            var v = T3(new[] { n, Pot, Mst, Valley }, none); Up(v, 0, Valley); SetTrap(v, 0, n); Gy(v, 0, Pot); Gy(v, 0, Mst); c(!Can(v, n), "Necrovalley");
        });
        T("P18 Next to be Lost", c => { const string n = "Next to be Lost"; var s = T3(new[] { n, Axe, Axe }, none); SetTrap(s, 0, n); Put(s, 0, Axe); Use(s, n, Axe); c(InGy(s, 0, Axe) && s.Mon(0, Axe) != null, "the copy from the Deck"); var e = T3(new[] { n, Axe }, none); SetTrap(e, 0, n); Put(e, 0, Axe); c(!Can(e, n), "no copy"); });
        T("P18 Quick Charger", c => { const string n = "Quick Charger", A = "Batteryman AA", D1 = "Batteryman D"; var s = T3(new[] { n, A, D1, Valley }, none); Gy(s, 0, A); Gy(s, 0, D1); Hand(s, 0, n); Use(s, n, A, D1); c(InHand(s, 0, A) && InHand(s, 0, D1), "both"); var v = T3(new[] { n, A, D1, Valley }, none); Up(v, 0, Valley); Gy(v, 0, A); Gy(v, 0, D1); Hand(v, 0, n); c(!Can(v, n), "Necrovalley"); });
        T("P18 Ray of Hope", c => { const string n = "Ray of Hope"; var s = T3(new[] { n, BE, Elf, Axe }, none); SetTrap(s, 0, n); Gy(s, 0, BE); Gy(s, 0, Elf); Use(s, n, BE, Elf); c(!InGy(s, 0, BE) && !InGy(s, 0, Elf), "both back"); var o = T3(new[] { n, BE, Axe }, none); SetTrap(o, 0, n); Gy(o, 0, BE); Gy(o, 0, Axe); c(!Can(o, n), "two LIGHT ones"); });
        T("P18 Serial Spell", c =>
        {
            const string n = "Serial Spell"; var s = T3(new[] { n, "Ookazi", Axe }, none); Hand(s, 0, "Ookazi", n, Axe); s.D.RefreshPrompt(); s.Do(Act.Activate, "Ookazi"); c(With(s, n), "chained"); c(Lp(s, 1) == 6400 && InGy(s, 0, Axe), $"Ookazi twice, the hand is discarded ({Lp(s, 1)})");
            var m = T3(new[] { n, "Ookazi", Axe, Macro }, none); Up(m, 0, Macro); Hand(m, 0, "Ookazi", n, Axe); m.D.RefreshPrompt(); m.Do(Act.Activate, "Ookazi"); c(!With(m, n), "Macro Cosmos: nothing can be discarded to the GY"); var q = T3(new[] { n, Mst, Axe }, new[] { Jar }); SetTrap(q, 1, Jar); Hand(q, 0, Mst, n, Axe); q.D.RefreshPrompt(); q.Do(Act.Activate, Mst); c(!With(q, n), "not for a Quick-Play Spell");
        });
        T("P18 Simultaneous Loss", c => { const string n = "Simultaneous Loss"; var s = T3(new[] { n }, none); SetTrap(s, 0, n); var (a, b) = (s.D.P(0).Deck[0], s.D.P(1).Deck[0]); Use(s, n); c(a.Loc == Loc.Grave && b.Loc == Loc.Grave, "both top cards"); });
        T("P18 Soul Reversal", c => { const string n = "Soul Reversal"; var s = T3(new[] { n, Hane, Axe }, none); Gy(s, 0, Hane); Gy(s, 0, Axe); Hand(s, 0, n); Use(s, n, Hane); c(s.D.P(0).Deck[0].Name == Hane, "on top"); var e = T3(new[] { n, Axe }, none); Gy(e, 0, Axe); Hand(e, 0, n); c(!Can(e, n), "no Flip monster"); });
        T("P18 Spell Reclamation, Trap Reclamation", c =>
        {
            var s = T3(new[] { "Spell Reclamation", "Ookazi", Axe }, none); SetTrap(s, 0, "Spell Reclamation"); Hand(s, 0, "Ookazi", Axe); s.D.RefreshPrompt(); s.Do(Act.Activate, "Ookazi"); c(With(s, "Spell Reclamation", Axe), "chained to your Spell"); c(InHand(s, 0, "Ookazi") && InGy(s, 0, Axe), "the Spell comes back");
            var t = T3(new[] { "Trap Reclamation", Jar, Axe }, none); SetTrap(t, 0, "Trap Reclamation"); SetTrap(t, 0, Jar); Hand(t, 0, Axe); t.D.RefreshPrompt(); t.Do(Act.Activate, Jar); c(With(t, "Trap Reclamation", Axe), "chained to your Trap"); c(InHand(t, 0, Jar), "the Trap comes back");
        });
        T("P18 Success Probability 0%", c =>
        {
            const string n = "Success Probability 0%", F1 = "Elemental HERO Flame Wingman", F2 = "Gaia the Dragon Champion"; var s = T3(new[] { n }, new[] { F1, F2 }); SetTrap(s, 0, n); Use(s, n); c(InGy(s, 1, F1) && InGy(s, 1, F2), "both"); var e = T3(new[] { n }, new[] { F1 }); SetTrap(e, 0, n); c(!Can(e, n), "needs two");
        });
        T("P18 Transmigration Break", c => { const string n = "Transmigration Break", R = "Ray of Hope"; var s = T3(new[] { n, R, BE, Elf }, none); Up(s, 0, n); SetTrap(s, 0, R); Gy(s, 0, BE); Gy(s, 0, Elf); Use(s, R, BE, Elf); c(s.D.P(0).Banished.Count(k => k.Name is BE or Elf) == 2, "banished instead"); });
        T("P18 Volcanic Recharge", c => { const string n = "Volcanic Recharge", A = "Volcanic Shell", B1 = "Volcanic Rocket"; var s = T3(new[] { n, A, B1 }, none); SetTrap(s, 0, n); Gy(s, 0, A); Gy(s, 0, B1); Use(s, n, A, B1); c(!InGy(s, 0, A) && !InGy(s, 0, B1), "both back"); var v = T3(new[] { n, A, Valley }, none); Up(v, 0, Valley); SetTrap(v, 0, n); Gy(v, 0, A); c(!Can(v, n), "Necrovalley"); });
    }
}
