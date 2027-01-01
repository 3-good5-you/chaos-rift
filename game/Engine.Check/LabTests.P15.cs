using PoC.Engine;
using Sc = PoC.Check.Scenarios.Sc;

namespace PoC.Check;

/// 3.0 expansion, patch 15: the other 55 cards of the group "Battle-result effects" against their text.
static partial class LabTests
{
    static void Patch15(Action<string, Action<Action<bool, string>>> T)
    {
        const string Skull = "Summoned Skull", Kuri = "Kuriboh", Pot = "Pot of Greed", Off = "Offerings to the Doomed", Moon = "Book of Moon", Reborn = "Monster Reborn", Axe = "Axe Raider", Wall = "Giant Soldier of Stone", Hole = "Dark Hole",
            Jar = "Jar of Greed", Macro = "Macro Cosmos", Drain = "Skill Drain", Valley = "Necrovalley", CoH = "Change of Heart", Bug = "Man-Eater Bug", BE = "Blue-Eyes White Dragon", Sanct = "The Sanctuary in the Sky", Elf = "Mystical Elf";
        string[] none = Array.Empty<string>();
        Card Up(Sc s, int p, string n) => SetTrap(s, p, n, up: true);
        void Turn(Sc s, int n = 1) { while (n-- > 0) { s.EndTurn(); Go(s); } }
        bool May(Sc s, Act a, string card) { s.D.RefreshPrompt(); return s.D.Pending!.Options.Any(o => o.Act == a && o.Card?.Name == card); }
        int Mons(Sc s, int p, string n) => s.D.P(p).MonstersOnField.Count(m => m.Name == n);
        int Dmg(Sc s, int p, Action a) { int lp = Lp(s, p); a(); return lp - Lp(s, p); }
        // your `n` is attacked by a 4000 ATK Skull and dies
        Card Dies(Sc s, string n, bool set = false, params string[] want) { var m = s.Mon(0, n) ?? Put(s, 0, n, set: set); var k = s.Mon(1, Skull) ?? Put(s, 1, Skull); if (s.D.TurnPlayer == 0) Turn(s); k.TempAtk = 1500; Hit(s, Skull, n, want); return m; }
        // your `n` (made 4000 ATK) destroys their `t`
        Sc Kills(string n, string t, Action<Sc>? board = null, params string[] want)
        { var s = T3(new[] { n, Kuri, Elf, Pot }, new[] { t, Macro, Drain, Valley, Axe, Pot, Kuri }); Put(s, 0, n); Put(s, 1, t); board?.Invoke(s); s.Mon(0, n)!.TempAtk = 4000 - s.D.Atk(s.Mon(0, n)!); return Hit(s, n, t, want); }
        // both die: `n` attacks, or is attacked
        Sc Tie(string n, string t, bool mine, Action<Sc>? board = null, params string[] want)
        { var s = T3(new[] { n, Kuri, Elf, Reborn, Jar }, new[] { t, Kuri, Pot, Jar }); var a = Put(s, 0, n); var b = Put(s, 1, t); board?.Invoke(s); if (!mine) Turn(s); b.TempAtk += s.D.Atk(a) - s.D.Atk(b); return mine ? Hit(s, n, t, want) : Hit(s, t, n, want); }

        // ------------------------------------------------------------------ destroyed by battle

        T("P15 Hyena", c =>
        {
            const string n = "Hyena"; var s = T3(new[] { n, n, n, n }, new[] { Skull }); Dies(s, n, false, n, n, n); c(Mons(s, 0, n) == 3, $"any number ({Mons(s, 0, n)})");
            var o = T3(new[] { n, n, n }, new[] { Skull }); Dies(o, n); c(Mons(o, 0, n) == 0, "may choose none");
            var m = T3(new[] { n, n }, new[] { Skull, Macro }); Put(m, 0, n); Up(m, 1, Macro); Dies(m, n, false, n); c(Mons(m, 0, n) == 0, "not sent to the GY");
            var e = T3(new[] { n, n, Hole }, none); Put(e, 0, n); Hand(e, 0, Hole); Use(e, Hole, n); c(Mons(e, 0, n) == 0, "by an effect: no");
            var l = NoSpecial(T3(new[] { n, n }, new[] { Skull })); Dies(l, n, false, n); c(Mons(l, 0, n) == 0, "no Special Summon");
        });
        T("P15 Mecha-Dog Marron", c =>
        {
            const string n = "Mecha-Dog Marron"; var s = T3(new[] { n, Hole }, new[] { Skull }); Def(Put(s, 0, n)); Dies(s, n); c(Lp(s, 0) == 7000 && Lp(s, 1) == 7000, "battle: 1000 to both");
            var e = T3(new[] { n, Hole }, none); Put(e, 0, n); Hand(e, 0, Hole); Use(e, Hole); c(Lp(e, 0) == 8000 && Lp(e, 1) == 7000, "by an effect: only the opponent");
            var d = T3(new[] { n }, new[] { Skull }); Def(Put(d, 0, n)); d.D.P(0).Lp = d.D.P(1).Lp = 900; Dies(d, n); c(d.D.P(0).Lp <= 0 && d.D.P(1).Lp <= 0, "both at once: a draw");
            var h = T3(new[] { n, n, "Graceful Charity" }, none); Hand(h, 0, "Graceful Charity", n, n); Use(h, "Graceful Charity", n, n); c(Lp(h, 1) == 8000, "from the hand: no");
            var k = T3(new[] { n, CoH }, new[] { n, Hole }); Put(k, 1, n); Hand(k, 0, CoH); Use(k, CoH, n); Def(k.Mon(0, n)!); Hand(k, 0); k.D.P(0).Deck.RemoveAll(z => false); Turn(k); c(k.Mon(1, n) != null, "BOARD back");
        });
        T("P15 Nimble Musasabi", c =>
        {
            const string n = "Nimble Musasabi"; var s = T3(new[] { n, n, n, n }, new[] { Skull }); Def(Put(s, 0, n)); Dies(s, n, false, n, n, n); c(Lp(s, 1) == 7500 && Mons(s, 1, n) == 2 && s.D.P(1).MonstersOnField.Where(m => m.Name == n).All(m => m.FaceUp && !m.Defense), $"500 and 2 on their side ({Mons(s, 1, n)})");
            var z = T3(new[] { n, n }, new[] { Skull }); Def(Put(z, 0, n)); z.D.Linger(99, (q, c1, p) => q == Q.SpecialSummon); Dies(z, n, false, n); c(Lp(z, 1) == 7500 && Mons(z, 1, n) == 0, "no Special Summon: only the damage");
            var t = T3(new[] { n, Skull }, none); Put(t, 0, n); Hand(t, 0, Skull); c(!May(t, Act.Summon, Skull), "no Tribute for a Tribute Summon");
            var f = T3(new[] { n, n, n }, new[] { Skull, Axe, Axe, Axe, Axe }); Def(Put(f, 0, n)); Put(f, 1, Skull); for (int i = 0; i < 3; i++) Put(f, 1, Axe); Dies(f, n, false, n, n); c(Mons(f, 1, n) == 1, "one free zone: one");
        });
        T("P15 Nova Summoner", c =>
        {
            const string n = "Nova Summoner", Pk = "Airknight Parshath", An = "Shining Angel"; var s = T3(new[] { n, An, Pk, Sanct }, new[] { Skull }); Dies(s, n, false, Pk); c(s.Mon(0, Pk) == null, "Airknight needs the Sanctuary");
            var a = T3(new[] { n, An, Pk }, new[] { Skull }); Dies(a, n, false, An); c(a.Mon(0, An) != null, "LIGHT Fairy with 1500 or less");
            foreach (int who in new[] { 0, 1 }) { var b = T3(new[] { n, An, Pk, Sanct }, new[] { Skull, Sanct }); Up(b, who, Sanct); Dies(b, n, false, Pk); c(b.Mon(0, Pk) != null, $"Sanctuary of player {who}"); }
        });
        T("P15 Ocean's Keeper", c =>
        {
            const string n = "Ocean's Keeper", J = "Thousand-Eyes Jellyfish", F = "Cranium Fish"; foreach (var g in new[] { J, F }) { var s = T3(new[] { n, J, F }, new[] { Skull }); Hand(s, 0); Dies(s, n, false, g); c(s.D.P(0).Hand.Count(h => h.Name == g) == 1, g); }
            var m = T3(new[] { n, J }, new[] { Skull, Macro }); Put(m, 0, n); Up(m, 1, Macro); Hand(m, 0); Dies(m, n, false, J); c(m.D.P(0).Hand.Any(h => h.Name == J), "banished instead: still destroyed by battle");
            var p = T3(new[] { n }, new[] { Kuri }); Put(p, 0, n); Def(Put(p, 1, Kuri)); c(Dmg(p, 1, () => Hit(p, n, Kuri)) == 1300, "piercing");
        });
        T("P15 Pixie Knight", c =>
        {
            const string n = "Pixie Knight"; Sc B(string f) { var s = T3(new[] { n, Pot, Reborn, Jar }, new[] { Skull, Valley }); Gy(s, 0, Pot); Gy(s, 0, Reborn); Gy(s, 0, Jar); Put(s, 0, n); if (f != "") Up(s, 1, f); Turn(s); return s; }
            var a = B(""); int asked = -1; a.Mon(0, n)!.TempAtk = 0; Put(a, 1, Skull); a.D.RefreshPrompt(); a.Do(Act.ToBattle); Go(a); a.Do(Act.Attack, Skull, n); bool trap = false; for (int g = 0; g < 40 && a.D.Pending is { Kind: not (Ask.Battle or Ask.Main) } p; g++) { if (p.Kind == Ask.Pick) { asked = p.Player; trap = p.Options.Any(o => o.Card?.Name == Jar); a.D.Submit(new Command(p.Player, new[] { p.Options.FindIndex(o => o.Card?.Name == Reborn) })); } else a.D.Submit(new Command(p.Player, new[] { p.Options.Count - 1 })); }
            c(asked == 1 && !trap && a.D.P(0).Deck[0].Name == Reborn && !InGy(a, 0, Reborn), $"the opponent picks a Spell; it goes on top (asked {asked}, top {a.D.P(0).Deck[0].Name})");
            var v = B(Valley); Dies(v, n); c(InGy(v, 0, Pot) && InGy(v, 0, Reborn), "Necrovalley: stays in the GY");
        });
        T("P15 Firestorm's sisters: Raging Earth, Umbral Soul, Radiant Spirit, Silent Abyss", c =>
        {
            foreach (var (n, own) in new[] { ("Raging Earth", Axe), ("Umbral Soul", Skull), ("Radiant Spirit", "Shining Angel"), ("Silent Abyss", "Aqua Madoor") })
            {
                var s = T3(new[] { n, own, "Harpie Lady", Kuri }, new[] { BE, Wall }); Put(s, 0, n); Put(s, 0, own); Put(s, 0, "Harpie Lady"); Put(s, 0, own == Skull ? Kuri : Kuri, set: true); Put(s, 1, BE); Turn(s); s.Mon(1, BE)!.TempAtk = 1000; Hit(s, BE, n);
                c(s.Mon(0, own) != null && s.Mon(0, "Harpie Lady") == null && s.Mon(0, Kuri) == null && (s.Mon(1, BE) != null) == (n == "Radiant Spirit"), $"{n}: face-down and other Attributes");
                var e = T3(new[] { n, "Harpie Lady", Off }, none); Put(e, 0, n); Put(e, 0, "Harpie Lady"); Hand(e, 0, Off); Use(e, Off, n); c(e.Mon(0, "Harpie Lady") != null, $"{n}: not by an effect");
            }
        });
        T("P15 Silpheed", c =>
        {
            const string n = "Silpheed"; var s = T3(new[] { n, "Harpie Lady", Reborn }, new[] { Skull, Pot, Pot }); Hand(s, 0, n); c(!May(s, Act.Special, n) && !May(s, Act.Summon, n) && !May(s, Act.Set, n), "needs a WIND monster in the GY"); Gy(s, 0, "Harpie Lady"); s.D.RefreshPrompt(); s.Do(Act.Special, n); Go(s); c(s.Mon(0, n) != null && s.D.P(0).Banished.Count == 1, "comes");
            Turn(s); Hand(s, 1, Pot, Pot); Dies(s, n); c(HandN(s, 1) == 1, "1 random discard"); Turn(s); Hand(s, 0, Reborn); c(!Can(s, Reborn), "can only be Special Summoned that way");
            var h = T3(new[] { n }, new[] { Skull }); Put(h, 0, n); Turn(h); Hand(h, 1); Dies(h, n); c(InGy(h, 0, n), "empty hand");
        });
        T("P15 Skreech", c =>
        {
            const string n = "Skreech"; var w = new[] { "Aqua Madoor", "Aqua Madoor" }; var s = T3(w.Append(n).ToArray(), new[] { Skull }); Dies(s, n); c(s.D.P(0).Grave.Count(g => g.Name == "Aqua Madoor") == 2, "2 WATER monsters");
            var m = T3(w.Append(n).ToArray(), new[] { Skull, Macro }); Put(m, 0, n); Up(m, 1, Macro); Dies(m, n); c(m.D.P(0).Banished.Count == 3, "Macro Cosmos: works, banished");
            var z = T3(new[] { n }, new[] { Skull }); Dies(z, n); c(InGy(z, 0, n), "no WATER monster");
        });
        T("P15 Stray Asmodian, Radiant Jeral", c =>
        {
            var s = T3(new[] { "Stray Asmodian" }, new[] { Skull }); Def(Put(s, 0, "Stray Asmodian")); Dies(s, "Stray Asmodian"); c(Lp(s, 0) == 8800 && Lp(s, 1) == 8800, "800 each");
            const string n = "Radiant Jeral"; var j = T3(new[] { n, n, Off, Sanct, "Graceful Charity", Kuri }, none); Put(j, 0, n); Hand(j, 0, Off); Use(j, Off, n); c(Lp(j, 0) == 8000, "no Sanctuary");
            Up(j, 0, Sanct); Hand(j, 0, "Graceful Charity", n, Kuri); Use(j, "Graceful Charity", n, Kuri); c(Lp(j, 0) == 9000, "also from the hand");
            var b = T3(new[] { n, Sanct }, new[] { Skull }); Up(b, 0, Sanct); Def(Put(b, 0, n)); Dies(b, n); c(Lp(b, 0) == 8000 && InGy(b, 0, n), "destroyed by battle: no");
            var t = T3(new[] { n, Skull, Sanct }, none); Up(t, 0, Sanct); Put(t, 0, n); Hand(t, 0, Skull); t.D.RefreshPrompt(); t.Do(Act.Summon, Skull); Go(t); c(Lp(t, 0) == 9000, "Tributed");
        });
        T("P15 Yomi Ship", c =>
        {
            const string n = "Yomi Ship"; var s = T3(new[] { n }, new[] { Skull }); Dies(s, n); c(s.Mon(1, Skull) == null, "destroys the attacker");
            var a = T3(new[] { n }, new[] { Skull }); Put(a, 0, n); Put(a, 1, Skull); Hit(a, n, Skull); c(a.Mon(1, Skull) == null, "also when it attacked"); var m = T3(new[] { n }, new[] { Skull, Macro }); Put(m, 0, n); Up(m, 1, Macro); Dies(m, n); c(m.Mon(1, Skull) != null, "not sent to the GY");
        });
        T("P15 Poison Draw Frog", c =>
        {
            const string n = "Poison Draw Frog"; int Drew(Action<Sc> go, string[]? mine = null) { var s = T3((mine ?? none).Concat(new[] { n, Off, Skull, Moon }).ToArray(), new[] { Skull, Off, Hole, Drain, Axe }); Hand(s, 0); go(s); return HandN(s, 0); }
            c(Drew(s => { Put(s, 0, n); Turn(s); Hand(s, 0); Dies(s, n); }) == 1, "destroyed by battle face-up"); c(Drew(s => { Put(s, 0, n, set: true); Turn(s); Hand(s, 0); Dies(s, n); }) == 0, "attacked face-down");
            c(Drew(s => { Put(s, 0, n, set: true); Turn(s); Hand(s, 1, Hole); Use(s, Hole); }) == 0, "face-down, by an effect");
            c(Drew(s => { var f = Put(s, 0, n, set: true); Turn(s); Hand(s, 0); f.TempDef = 0; var a = Put(s, 1, Axe); a.TempAtk = -1650; f.Vars["moddef"] = 500; Hit(s, Axe, n); Main2(s); Hand(s, 1, Off); f.FaceUp = true; if (Can(s, Off)) Use(s, Off, n); }) == 1, "attacked face-down and survived, then an effect: draws");
            c(Drew(s => { Put(s, 0, n); Up(s, 1, Drain); Turn(s); Hand(s, 0); Hand(s, 1, Off); Use(s, Off, n); }) == 1, "Skill Drain: its effect is in the GY"); c(Drew(s => { Put(s, 0, n); Hand(s, 0, Skull); s.D.RefreshPrompt(); s.Do(Act.Summon, Skull); Go(s); }) == 1, "Tributed");
        });
        T("P15 Sand Moth", c =>
        {
            const string n = "Sand Moth"; Sc B(bool set, params string[] also) { var s = T3(new[] { n, Moon, "Shield & Sword" }.Concat(also).ToArray(), new[] { Off, Hole, Skull, Drain, Valley }); Put(s, 0, n, set: set); Turn(s); return s; }
            var s = B(true); Hand(s, 1, Hole); Use(s, Hole); var m = s.Mon(0, n); c(m != null && Stat(s, m, 2000, 1000), $"back with 2000 / 1000 ({(m == null ? "-" : $"{s.D.Atk(m)}/{s.D.Def(m)}")})"); Turn(s, 2); c(m != null && s.D.Atk(m) == 2000, "stays so");
            Turn(s); Hand(s, 0, "Shield & Sword"); Use(s, "Shield & Sword"); c(m != null && Stat(s, m, 1000, 2000), "Shield & Sword turns it round"); Turn(s); c(m != null && s.D.Atk(m) == 2000, "for one turn"); Up(s, 1, Drain); c(s.D.Atk(m!) == 2000, "Skill Drain: it was done in the GY");
            var u = B(false); Hand(u, 1, Off); Use(u, Off, n); c(u.Mon(0, n) == null, "face-up: no"); var b = B(true); Dies(b, n); c(b.Mon(0, n) == null, "battle: no"); var v = B(true); Up(v, 1, Valley); Hand(v, 1, Hole); Use(v, Hole); c(v.Mon(0, n) == null, "Necrovalley: no");
        });

        // ------------------------------------------------------------------ it destroys a monster by battle

        T("P15 Inferno, Masked Chopper, Royal Knight, Phantom Beast Rock-Lizard: damage / LP", c =>
        {
            foreach (var (n, who, amt, gy) in new[] { ("Inferno", 1, 1500, true), ("Masked Chopper", 1, 2000, false), ("Phantom Beast Rock-Lizard", 1, 500, false), ("Royal Knight", 0, -2000, true) })
            {
                Sc K(Action<Sc>? b = null) => Kills(n, Elf, s => { Def(s.Mon(1, Elf)!); b?.Invoke(s); }); var s = K(); c(8000 - Lp(s, who) == amt, $"{n}: {8000 - Lp(s, who)}"); var m = K(x => Up(x, 1, Macro)); c(8000 - Lp(m, who) == (gy ? 0 : amt), $"{n}: Macro Cosmos"); var d = K(x => Up(x, 1, Drain)); c(Lp(d, who) == 8000, $"{n}: Skill Drain");
            }
            const string I = "Inferno"; var i = T3(new[] { I, "Darkfire Soldier #1", Reborn }, none); Hand(i, 0, I); c(!May(i, Act.Special, I) && !May(i, Act.Summon, I), "Inferno: needs FIRE"); Gy(i, 0, "Darkfire Soldier #1"); i.D.RefreshPrompt(); i.Do(Act.Special, I); Go(i); c(i.Mon(0, I) != null && i.D.P(0).Banished.Count == 1, "Inferno comes");
        });
        T("P15 Phantom Beast Rock-Lizard: Tribute, destroyed by an effect", c =>
        {
            const string n = "Phantom Beast Rock-Lizard", W = "Phantom Beast Wild-Horn", G = "Gazelle the King of Mythical Beasts"; foreach (var t in new[] { W, G, Kuri }) { var s = T3(new[] { n, W, G, Kuri }, none); Put(s, 0, t); Hand(s, 0, n); c(May(s, Act.Summon, n) == (t != Kuri), $"1 Tribute: {t}"); }
            var two = T3(new[] { n, Kuri, Elf }, none); Put(two, 0, Kuri); Put(two, 0, Elf); Hand(two, 0, n); c(May(two, Act.Summon, n), "any 2");
            foreach (bool mine in new[] { true, false }) { var s = T3(new[] { n, Off }, new[] { Off }); Put(s, 0, n); if (!mine) Turn(s); Hand(s, mine ? 0 : 1, Off); Use(s, Off, n); c(8000 - Lp(s, 1) == (mine ? 0 : 2000), $"own effect {mine}"); }
        });
        T("P15 Lesser Fiend", c =>
        {
            const string n = "Lesser Fiend"; var s = Kills(n, "Sangan"); c(s.D.P(1).Banished.Any(b => b.Name == "Sangan") && !InGy(s, 1, "Sangan"), "banished"); foreach (bool mine in new[] { true, false }) { var t = Tie(n, "Sangan", mine); c(t.D.P(1).Banished.Any(b => b.Name == "Sangan") && InGy(t, 0, n), $"tie, attacks {mine}"); }
            var d = Kills(n, Kuri, x => Up(x, 1, Drain)); c(InGy(d, 1, Kuri), "Skill Drain"); c(s.D.P(0).MonstersOnField.Any(m => m.In("Archfiend")), "an Archfiend");
        });
        T("P15 Lucky Pied Piper", c =>
        {
            const string n = "Lucky Pied Piper"; int H(Sc s) => HandN(s, 0); var s = T3(new[] { n }, new[] { Kuri, Kuri }); Put(s, 0, n); Put(s, 1, Kuri); int h = H(s); Hit(s, n, Kuri); c(H(s) == h, "a Normal Monster"); Main2(s); Turn(s, 2); Gemini(s, n); Put(s, 1, Kuri); h = H(s); Hit(s, n, Kuri); c(H(s) == h + 1, "Gemini Summoned: draws");
        });
        T("P15 Millennium Scorpion", c =>
        {
            const string n = "Millennium Scorpion"; var s = Kills(n, Kuri, x => Put(x, 1, Axe)); c(s.D.Atk(s.Mon(0, n)!) == 4500, "+500"); var m = Kills(n, Kuri, x => Up(x, 1, Macro)); c(m.D.Atk(m.Mon(0, n)!) == 4000, "not sent to the GY");
            foreach (bool mine in new[] { true, false }) { var t = Tie(n, Axe, mine); if (!mine) Turn(t); else { Main2(t); Turn(t, 2); } Hand(t, 0, Reborn); Use(t, Reborn, n); c(t.Mon(0, n) is { } b && t.D.Atk(b) == 2000, $"tie (attacks {mine}), revived: 2000 ({(t.Mon(0, n) is { } q ? t.D.Atk(q) : -1)})"); }
        });
        T("P15 Mystical Knight of Jackal, Winged Sage Falcos", c =>
        {
            foreach (var n in new[] { "Mystical Knight of Jackal", "Winged Sage Falcos" })
            {
                bool fal = n[0] == 'W'; var s = Kills(n, Axe); c(s.D.P(1).Deck[0].Name == Axe && !InGy(s, 1, Axe), $"{n}: on top of the Deck"); var d = Kills(n, Axe, x => Def(x.Mon(1, Axe)!)); c(InGy(d, 1, Axe) == fal, $"{n}: a Defense Position monster");
                var v = Kills(n, Axe, x => Up(x, 1, Valley)); c(InGy(v, 1, Axe), $"{n}: Necrovalley"); var a = T3(new[] { n }, new[] { Axe }); Put(a, 0, n); Put(a, 1, Axe); Turn(a); a.Mon(1, Axe)!.TempAtk = -600; Hit(a, Axe, n); c(!InGy(a, 1, Axe) && a.D.P(1).Deck[0].Name == Axe, $"{n}: one that attacked it");
                var k = T3(new[] { n, Axe }, new[] { CoH }); Put(k, 0, n); var st = Put(k, 0, Axe); k.D.P(0).Monsters[st.Zone] = null; k.D.P(1).Monsters[0] = st; st.Zone = 0; st.Controller = 1; k.Mon(0, n)!.TempAtk = 2000; Hit(k, n, Axe); c(InGy(k, 0, Axe), $"{n}: your own card, your own GY");
            }
        });
        T("P15 Twin-Headed Wolf", c =>
        {
            const string n = "Twin-Headed Wolf"; foreach (bool fiend in new[] { true, false }) { var s = T3(new[] { n, Skull }, new[] { Bug }); Put(s, 0, n); Put(s, 0, fiend ? Skull : Elf); Put(s, 1, Bug, set: true); Hit(s, n, Bug); c(s.D.P(0).MonstersOnField.Count() == (fiend ? 2 : 1) && InGy(s, 1, Bug), $"another Fiend {fiend}"); }
            var y = T3(new[] { n, Skull }, new[] { "Yomi Ship" }); Put(y, 0, n); Put(y, 0, Skull); Put(y, 1, "Yomi Ship"); Hit(y, n, "Yomi Ship"); c(y.Mon(0, n) == null, "only Flip monsters");
        });
        T("P15 Victory Viper XX03", c =>
        {
            const string n = "Victory Viper XX03", Tk = "Option Token", Ban = "Banner of Courage", T1 = "Special Summon an Option Token", D1 = "Destroy a face-up Spell/Trap"; var g = Kills(n, Kuri); c(g.D.Atk(g.Mon(0, n)!) == 4400, "+400");
            var d = Kills(n, Kuri, x => Up(x, 1, Macro), D1, Macro); c(!d.D.P(1).SpellsOnField.Any(), "destroys a face-up Spell/Trap");
            Sc V(params string[] also) { var s = T3(new[] { n, Moon, Ban, "Axe of Despair", CoH }.Concat(also).ToArray(), new[] { Kuri, Off, Drain }); Put(s, 0, n); Put(s, 1, Kuri); Hit(s, n, Kuri, T1); Main2(s); if (s.Mon(0, Tk) == null) throw new Exception("BOARD no token"); return s; }
            var t = V(); var tok = t.Mon(0, Tk)!; var v = t.Mon(0, n)!; c(Stat(t, tok, 1200, 1000) && t.D.Level(tok) == 4 && t.D.Race(tok) == "Machine" && t.D.Attr(tok) == "LIGHT", "the same as the Viper"); Hand(t, 0, "Axe of Despair"); Use(t, "Axe of Despair", n); c(t.D.Atk(v) == 2200 && t.D.Atk(tok) == 2200, $"follows it: {t.D.Atk(tok)}");
            Up(t, 1, Drain); c(t.D.Atk(tok) == 2200, "Skill Drain"); Hand(t, 0, Moon); Use(t, Moon, n); c(t.Mon(0, Tk) == null, "the Viper face-down: it goes"); var o = V(); Turn(o); Hand(o, 1, Off); Use(o, Off, n); c(o.Mon(0, Tk) == null, "the Viper gone");
            foreach (bool mine in new[] { true, false }) { var e = Tie(n, Kuri, mine, null, T1); c(e.Mon(0, Tk) == null && InGy(e, 0, n), $"destroyed too (attacks {mine}): no Token"); } var l = Kills(n, Kuri, x => NoSpecial(x), T1); c(l.Mon(0, Tk) == null && l.D.Atk(l.Mon(0, n)!) == 4400, "no Special Summon: not offered");
            var p = T3(new[] { n, "Power Capsule", "Axe of Despair" }, none); Put(p, 0, n); Hand(p, 0, "Power Capsule", "Axe of Despair"); Use(p, "Power Capsule", n, T1); Use(p, "Axe of Despair", n); c(p.Mon(0, Tk) is { } pt && p.D.Atk(pt) == 2200, "Power Capsule's Token follows it too");
        });

        // ------------------------------------------------------------------ battle damage

        T("P15 Magical Reflect Slime", c =>
        {
            const string n = "Magical Reflect Slime"; foreach (bool gem in new[] { false, true }) { var s = T3(new[] { n }, new[] { Axe }); var m = Put(s, 0, n); if (gem) Gemini(s, n); Put(s, 1, Axe); Turn(s); Hit(s, Axe, n); c(Lp(s, gem ? 1 : 0) == 7000 && Lp(s, gem ? 0 : 1) == 8000, $"Gemini {gem}: {Lp(s, 0)} / {Lp(s, 1)}"); }
        });
        T("P15 Majestic Mech - Senku", c =>
        {
            const string n = "Majestic Mech - Senku"; var s = T3(new[] { n, Moon }, none); Hand(s, 0, n); s.D.RefreshPrompt(); s.Do(Act.Summon, n); Go(s); foreach (var e in s.D.P(1).MonstersOnField.ToList()) s.D.P(1).Monsters[e.Zone] = null; int h = HandN(s, 0); Direct(s, n); c(HandN(s, 0) == h + 1 && Lp(s, 1) == 7000, "draws on a direct attack"); Main2(s); s.EndTurn(); Go(s); c(InGy(s, 0, n), "to the GY in the End Phase");
            var k = Kills(n, Kuri); c(HandN(k, 0) == HandN(Kills("Axe Raider", Kuri), 0), "not over a monster"); var p = T3(new[] { n }, none); Put(p, 0, n); p.EndTurn(); Go(p); c(p.Mon(0, n) != null, "Summoned earlier: stays");
        });
        T("P15 Piranha Army, Sasuke Samurai 3, Voltic Kong", c =>
        {
            var p = T3(new[] { "Piranha Army" }, new[] { Kuri }); Put(p, 0, "Piranha Army"); c(Dmg(p, 1, () => Direct(p, "Piranha Army")) == 1600, "direct: doubled"); var q = Kills("Piranha Army", Kuri); c(Lp(q, 1) == 8000 - 3700, "a monster: not");
            const string S3 = "Sasuke Samurai 3"; var s = T3(new[] { S3 }, new[] { Pot, Kuri }); Put(s, 0, S3); Hand(s, 1, Pot, Kuri); Direct(s, S3); c(HandN(s, 1) == 7, "draws up to 7"); var f = T3(new[] { S3 }, new[] { Pot }); Put(f, 0, S3); while (HandN(f, 1) < 8) { var x = f.D.P(1).Deck[0]; f.D.P(1).Deck.RemoveAt(0); x.Loc = Loc.Hand; f.D.P(1).Hand.Add(x); } Direct(f, S3); c(HandN(f, 1) == 8, "8 cards: nothing");
            const string K = "Voltic Kong"; var v = T3(new[] { K, "Shining Angel", "Shining Angel", Kuri }, none); Put(v, 0, K); Put(v, 0, "Shining Angel"); Put(v, 0, "Shining Angel", set: true); Put(v, 0, Kuri); Direct(v, K); c(v.D.P(1).Grave.Count == 2, $"1 per face-up LIGHT ({v.D.P(1).Grave.Count})");
        });
        T("P15 Monk Fighter; Saber Beetle, Phantom Beast Wild-Horn", c =>
        {
            const string n = "Monk Fighter"; var s = T3(new[] { n }, new[] { Skull }); Put(s, 0, n); Put(s, 1, Skull); Hit(s, n, Skull); c(Lp(s, 0) == 8000 && InGy(s, 0, n), "no damage attacking"); var a = T3(new[] { n }, new[] { Skull }); Dies(a, n); c(Lp(a, 0) == 8000, "nor attacked");
            foreach (var b in new[] { "Saber Beetle", "Phantom Beast Wild-Horn" }) { var k = Kills(b, Kuri, x => Def(x.Mon(1, Kuri)!)); c(Lp(k, 1) == 8000 - 3800, $"{b}: piercing"); var d = Kills(b, Kuri, x => { Def(x.Mon(1, Kuri)!); Up(x, 1, Drain); }); c(Lp(d, 1) == 8000, $"{b}: Skill Drain"); }
        });

        // ------------------------------------------------------------------ during the battle

        T("P15 Luminous Soldier, Penumbral Soldier Lady, The Hunter with 7 Weapons", c =>
        {
            foreach (var (n, yes, no, add) in new[] { ("Luminous Soldier", Kuri, Axe, 500), ("Penumbral Soldier Lady", Elf, Axe, 1000) })
            { foreach (var t in new[] { yes, no }) { var s = T3(new[] { n }, new[] { t }); var m = Put(s, 0, n); Put(s, 1, t); int a = s.D.Atk(m) - s.D.Atk(s.Mon(1, t)!); c(Dmg(s, 1, () => Hit(s, n, t)) == a + (t == yes ? add : 0) && s.D.Atk(m) == 2100, $"{n} against {t}"); } }
            const string H = "The Hunter with 7 Weapons"; var h = T3(new[] { H, Moon }, new[] { Axe, Kuri }); Hand(h, 0, H, Moon); h.D.RefreshPrompt(); h.Do(Act.Summon, H); Go(h, "Fiend"); Put(h, 1, Kuri); c(Dmg(h, 1, () => Hit(h, H, Kuri)) == 1700, "+1000 against the declared Type");
            Main2(h); Use(h, Moon, H); var f = h.Mon(0, H)!; f.FaceUp = true; f.Defense = false; f.Attacks = 0; Turn(h, 2); Put(h, 1, h.D.P(1).Deck.First(z => z.Name == Elf).Name); c(f.Var("hunt") == 0, "face-down in between: forgotten");
        });
        T("P15 Infinity Dark, Ryu-Kishin Clown", c =>
        {
            const string n = "Infinity Dark"; var s = T3(new[] { n }, new[] { Skull, Axe }); Put(s, 0, n); var a = Put(s, 1, Skull); Put(s, 1, Axe); Gemini(s, n); Hit(s, n, Axe, Skull); c(a.Defense, "changes one on its attack"); var o = T3(new[] { n }, new[] { Skull }); Put(o, 0, n); var b = Put(o, 1, Skull); Hit(o, n, Skull, Skull); c(!b.Defense, "a Normal Monster");
            const string R = "Ryu-Kishin Clown"; foreach (var how in new[] { Act.Summon, Act.FlipSummon }) { var r = T3(new[] { R }, new[] { Axe, "Majestic Mech - Goryu", Kuri }); var x = Put(r, 1, Axe); if (how == Act.Summon) Hand(r, 0, R); else Put(r, 0, R, set: true); r.D.RefreshPrompt(); r.Do(how, R); Go(r, Axe); c(x.Defense, $"{how}"); }
            var sp = T3(new[] { R, Reborn }, new[] { Axe }); Gy(sp, 0, R); var y = Def(Put(sp, 1, Axe)); Hand(sp, 0, Reborn); Use(sp, Reborn, R, Axe); c(!y.Defense, "Special Summon, to Attack");
        });
        T("P15 Nanobreaker, Razor Lizard", c =>
        {
            const string n = "Nanobreaker"; foreach (var (t, set) in new[] { (Wall, false), (Axe, false), (Wall, true) }) { var s = T3(new[] { n }, new[] { t }); Put(s, 0, n); var m = Put(s, 1, t, set: set); if (!set) Def(m); s.D.Boost(m, 0, 3000); int d = Dmg(s, 0, () => Hit(s, n, t)); c((m.Loc == Loc.Grave) == (t == Wall && !set) && (d == 0) == (t == Wall && !set), $"{t}, Set {set}"); }
            const string L = "Razor Lizard"; foreach (bool other in new[] { true, false }) { var s = T3(new[] { L, "Bitelon", Elf }, new[] { Bug }); Put(s, 0, L); Put(s, 0, other ? "Bitelon" : Elf); var b = Put(s, 1, Bug, set: true); b.Vars["moddef"] = 0; Hit(s, L, Bug); c(InGy(s, 1, Bug) && s.D.P(0).MonstersOnField.Count() == (other ? 2 : 1), $"another Reptile {other}: {(other ? "not flipped" : "flipped")}"); }
        });
        T("P15 Kangaroo Champ, Legendary Jujitsu Master, Thousand Needles", c =>
        {
            var k = T3(new[] { "Kangaroo Champ" }, new[] { Skull }); Def(Put(k, 0, "Kangaroo Champ")); Put(k, 1, Skull); Turn(k); Hit(k, Skull, "Kangaroo Champ"); c(k.Mon(1, Skull)!.Defense, "Kangaroo: to Defense");
            const string J = "Legendary Jujitsu Master"; var j = T3(new[] { J }, new[] { Axe }); Put(j, 0, J, set: true); Put(j, 1, Axe); Turn(j); Hit(j, Axe, J); c(j.D.P(1).Deck[0].Name == Axe && Lp(j, 1) == 7900, "Jujitsu Master: on top of the Deck"); var a = T3(new[] { J }, new[] { Axe }); Put(a, 0, J); Put(a, 1, Axe); Turn(a); Hit(a, Axe, J); c(a.Mon(1, Axe) != null, "in Attack Position: no");
            foreach (var n in new[] { "Thousand Needles", "Two Thousand Needles" }) foreach (int d in new[] { 0, 100 }) { var s = T3(new[] { n }, new[] { Axe }); Def(Put(s, 0, n)); Put(s, 1, Axe).TempAtk = d; Turn(s); s.Mon(1, Axe)!.TempAtk = d; Hit(s, Axe, n); c(InGy(s, 1, Axe) == (d == 0), $"{n}: attacked with {1700 + d}"); }
        });
        T("P15 Interplanetary Invader \"A\"", c =>
        {
            const string n = "Interplanetary Invader \"A\""; Sc B(bool def = false, params string[] up) { var s = T3(new[] { n, Kuri }, new[] { Skull, Axe, Drain }); var m = Put(s, 0, n); if (def) Def(m); foreach (var u in up) Up(s, 1, u); s.D.Linger(99, (q, x, p) => q == Q.DestroyByBattle && x == m); Put(s, 1, Skull); Put(s, 1, Axe); Turn(s); return s; }
            var a = B(); Hit(a, Skull, n); c(a.Mon(0, Skull) == null, "not before the end of the Battle Phase"); Hit(a, Axe, n); Main2(a); c(a.Mon(0, Skull) != null && a.Mon(0, Axe) != null, $"every attacker ({a.D.P(0).MonstersOnField.Count()})"); Turn(a, 2); c(a.Mon(0, Skull) != null, "for good");
            var d = B(true); Hit(d, Skull, n); Main2(d); c(d.Mon(1, Skull) != null, "Defense Position: no"); var z = B(false, Drain); Hit(z, Skull, n); Main2(z); c(z.Mon(1, Skull) != null, "Skill Drain: no");
        });
        T("P15 Rampaging Rhynos (and Alien Infiltrator, Storm Shooter)", c =>
        {
            const string n = "Rampaging Rhynos"; foreach (bool across in new[] { true, false }) { var s = T3(new[] { n }, new[] { Axe }); var r = Put(s, 0, n); Put(s, 1, Axe); var a = s.Mon(1, Axe)!; s.D.P(1).Monsters[a.Zone] = null; a.Zone = across ? 4 - r.Zone : (4 - r.Zone + 1) % 5; s.D.P(1).Monsters[a.Zone] = a; Hit(s, n, Axe); c((s.Mon(0, n) != null) == across, $"same column {across}"); }
            foreach (var m in new[] { n, "Alien Infiltrator", "Storm Shooter" }) { var s = T3(new[] { m }, none); var r = Put(s, 0, m); int z = r.Zone; c(Can(s, m), $"{m}: may move"); if (m != "Storm Shooter") { Use(s, m); c(Math.Abs(r.Zone - z) == 1 && s.D.P(0).Monsters[r.Zone] == r && s.D.P(0).Monsters[z] == null && !Can(s, m), $"{m}: moved, once per turn"); } var b = T3(new[] { m }, none); Put(b, 0, m); b.D.Flags["blocked0"] = 31; c(!Can(b, m), $"{m}: blocked zones"); }
        });
        T("P15 Royal Keeper", c =>
        {
            const string n = "Royal Keeper"; var s = T3(new[] { n }, new[] { Axe }); FlipIt(s, n); var m = s.Mon(0, n)!; c(Stat(s, m, 1900, 2000), "+300 / +300"); Turn(s); c(Stat(s, m, 1600, 1700), "until the end of the turn"); Turn(s); Use(s, n); c(!m.FaceUp && m.Defense, "turns itself down"); Turn(s); var a = Put(s, 1, Axe); Hit(s, Axe, n); c(s.Mon(0, n) == null || Lp(s, 1) == 8000 && Stat(s, m, 1900, 2000), "attacked: after damage calculation");
        });
        T("P15 Speed Warrior", c =>
        {
            const string n = "Speed Warrior"; var s = T3(new[] { n, "Axe of Despair", Moon }, new[] { Kuri, Kuri }); Hand(s, 0, n); s.D.RefreshPrompt(); s.Do(Act.Summon, n); Go(s); c(!Can(s, n), "not in the Main Phase"); ToBattle(s); c(Can(s, n), "BOARD offered"); Use(s, n); var m = s.Mon(0, n)!; c(s.D.Atk(m) == 1800 && !Can(s, n), "doubled, once"); c(Dmg(s, 1, () => Direct(s, n)) == 1800, "hits for 1800"); Main2(s); c(s.D.Atk(m) == 900, $"only until the end of the Battle Phase ({s.D.Atk(m)})");
            var o = T3(new[] { n }, none); Put(o, 0, n); ToBattle(o); c(!Can(o, n), "Summoned earlier: no");
        });

        // ------------------------------------------------------------------ answers

        T("P15 Phantom Dragon", c =>
        {
            const string n = "Phantom Dragon"; var s = T3(new[] { n, Kuri, Kuri, Kuri, "Scapegoat" }, new[] { Reborn, Kuri, Moon }); Turn(s); Gy(s, 1, Kuri); Hand(s, 0, n); Hand(s, 1, Reborn); s.D.RefreshPrompt(); s.Do(Act.Activate, Reborn); bool w = With(s, n, Kuri); c(w && s.Mon(0, n) != null, "comes when they Special Summon");
            c(s.D.FreeMonsterZones(0) == 2, $"2 of the 4 other zones can't be used ({s.D.FreeMonsterZones(0)})"); Turn(s); Put(s, 0, Kuri); Put(s, 0, Kuri); Hand(s, 0, Kuri); c(!May(s, Act.Summon, Kuri) && s.D.FreeMonsterZones(0) == 0, "3 monsters: full"); Up(s, 1, Moon); s.Mon(0, n)!.FaceUp = false; c(s.D.FreeMonsterZones(0) == 2, "face-down: free again");
            var g = T3(new[] { n, "Scapegoat" }, new[] { Drain }); Put(g, 0, n); SetTrap(g, 0, "Scapegoat"); c(!Can(g, "Scapegoat"), "no room for 4 Tokens"); Up(g, 1, Drain); c(g.D.FreeMonsterZones(0) == 4, "Skill Drain");
        });
        T("P15 Phantom Dragonray Bronto", c =>
        {
            const string n = "Phantom Dragonray Bronto"; var s = T3(new[] { n }, new[] { Kuri }); var m = Put(s, 0, n); c(s.D.Atk(m) == 1500, "a Normal Monster: 1500"); Gemini(s, n); c(s.D.Atk(m) == 2300, "2300"); Put(s, 1, Kuri); Hit(s, n, Kuri); c(!m.Defense, "still in Attack"); Main2(s); c(m.Defense, "Defense at the end of the Battle Phase"); Turn(s, 2); c(!May(s, Act.ChangePos, n), "can't be changed on your next turn"); Turn(s, 2); c(May(s, Act.ChangePos, n), "then it can");
        });
        T("P15 Winged Rhynos", c =>
        {
            const string n = "Winged Rhynos"; foreach (int who in new[] { 0, 1 }) { var s = T3(new[] { n, Jar, Pot }, new[] { Jar }); Put(s, 0, n); SetTrap(s, who, Jar); Hand(s, 0, Pot); if (who == 1) { Turn(s); } s.D.RefreshPrompt(); if (Acts(s, Jar)) { s.Do(Act.Activate, Jar); c(With(s, n) && s.D.P(0).Hand.Any(h => h.Name == n), $"a Trap of player {who}"); } else c(false, "BOARD Jar"); }
            var p = T3(new[] { n, Pot }, none); Put(p, 0, n); Hand(p, 0, Pot); p.D.RefreshPrompt(); p.Do(Act.Activate, Pot); c(!With(p, n), "not for a Spell");
        });
        T("P15 the CPU declares what the opponent has", c =>
        {
            const string n = "The Hunter with 7 Weapons"; foreach (var b in new[] { Brain.Classic, Brain.Plus })
            { var s = T3(new[] { Kuri, Kuri, Axe }, new[] { n }); Put(s, 0, Kuri); Put(s, 0, Kuri); Put(s, 0, Axe); Turn(s); Hand(s, 1, n); s.D.RefreshPrompt(); s.Do(Act.Summon, n); var ai = new Ai(1, 1, b); for (int g = 0; g < 20 && s.D.Pending is { Kind: not Ask.Main } p; g++) if (p.Player == 1) s.D.Submit(ai.Decide(s.D)); else Go1(s); c(s.D.P(1).MonstersOnField.FirstOrDefault(m => m.Name == n) is { } h && h.Var("hunt") == 8, $"{b}: Fiend"); }
        });
    }
}
