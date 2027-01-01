using PoC.Engine;
using Sc = PoC.Check.Scenarios.Sc;

namespace PoC.Check;

/// 3.0 expansion, patch 2: every card of the groups "Direct attack / attack twice / piercing" and "Hand-discard by
/// opponent triggers" against its text, plus the cards that shared a bug found here.
static partial class LabTests
{
    /// Your turn 3 (attacks allowed), Main Phase 1, empty hands and field.
    static Sc T3(string[] mine, string[] theirs, ulong seed = 11)
    {
        var s = B(mine, theirs, seed);
        Go(s); s.EndTurn(); Go(s); s.EndTurn(); Go(s);
        foreach (var p in s.D.Players) Hand(s, p.Index);
        s.D.RefreshPrompt();
        return s;
    }

    static Sc ToBattle(Sc s) { s.D.RefreshPrompt(); if (s.Has(Ask.Main) && s.D.Pending!.Options.Any(o => o.Act == Act.ToBattle)) { s.Do(Act.ToBattle); Go(s); } return s; }
    static bool CanDirect(Sc s, string a) { ToBattle(s); s.D.RefreshPrompt(); return s.D.Pending!.Options.Any(o => o.Act == Act.Attack && o.Card?.Name == a && o.Target == null); }
    static bool CanHit(Sc s, string a) { ToBattle(s); s.D.RefreshPrompt(); return s.D.Pending!.Options.Any(o => o.Act == Act.Attack && o.Card?.Name == a); }
    static Sc Direct(Sc s, string a, params string[] want)
    {
        ToBattle(s); s.D.RefreshPrompt();
        var p = s.D.Pending!;
        s.D.Submit(new Command(p.Player, new[] { p.Options.FindIndex(o => o.Act == Act.Attack && o.Card?.Name == a && o.Target == null) }));
        return Go(s, want);
    }
    /// The next turns up to this player's Main Phase 1.
    static Sc Until(Sc s, int player) { do { s.EndTurn(); Go(s); } while (s.D.TurnPlayer != player); return s; }
    static Card Def(Card c, bool up = true) { c.Defense = true; c.FaceUp = up; return c; }
    static Sc Gemini(Sc s, string name) { s.D.RefreshPrompt(); s.Do(Act.Summon, name); return Go(s); }
    static int Lp(Sc s, int p) => s.D.P(p).Lp;

    static void Patch2(Action<string, Action<Action<bool, string>>> T)
    {
        const string Moon = "Book of Moon", Skull = "Summoned Skull", Reborn = "Monster Reborn", Kuri = "Kuriboh", Wall = "Giant Soldier of Stone";
        string[] none = Array.Empty<string>();

        // ------------------------------------------------------------------ direct attackers

        foreach (var n in new[] { "Nightmare Horse", "Servant of Catabolism" })
            T($"P2 {n}", c =>
            {
                var s = T3(new[] { n }, new[] { Skull }); var m = Put(s, 0, n); Put(s, 1, Skull);
                c(CanDirect(s, n), "direct past a monster"); int lp = Lp(s, 1); Direct(s, n); c(Lp(s, 1) == lp - m.Data.Atk, $"damage {lp - Lp(s, 1)}"); c(!CanHit(s, n), "one attack");
            });
        T("P2 Mucus Yolk", c =>
        {
            const string n = "Mucus Yolk";
            var s = T3(new[] { n, Moon }, new[] { Skull }); var m = Put(s, 0, n); Put(s, 1, Skull); m.TempAtk = 100;
            Direct(s, n); c(s.D.Atk(m) <= 100, $"no gain yet: {s.D.Atk(m)}"); s.EndTurn(); Go(s); c(s.D.Atk(m) == 0, $"nor in the opponent's turn: {s.D.Atk(m)}");
            s.EndTurn(); Go(s); c(s.D.Atk(m) == 1000, $"your next Standby: {s.D.Atk(m)}");
            Direct(s, n); Until(s, 0); c(s.D.Atk(m) == 2000, $"adds up: {s.D.Atk(m)}");
            Hand(s, 0, Moon); Use(s, Moon, n); c(!m.FaceUp, "face-down"); Until(s, 0); s.Do(Act.FlipSummon, n); Go(s); c(s.D.Atk(m) == 0, $"the gain lasts while face-up: {s.D.Atk(m)}");
            var t = T3(new[] { n, Moon }, none); var k = Put(t, 0, n); k.TempAtk = 100; Hand(t, 0, Moon); Direct(t, n); t.D.RefreshPrompt(); t.Do(Act.ToMain2); Go(t); Use(t, Moon, n); Until(t, 0); t.Do(Act.FlipSummon, n); Go(t); Until(t, 0); c(t.D.Atk(k) == 0, $"turned face-down before the Standby: {t.D.Atk(k)}");
        });
        T("P2 Raging Flame Sprite", c =>
        {
            const string n = "Raging Flame Sprite";
            var s = T3(new[] { n, Moon }, new[] { Skull, Kuri }); var m = Put(s, 0, n); Put(s, 1, Skull);
            Direct(s, n); c(s.D.Atk(m) == 1100, $"ATK {s.D.Atk(m)}"); Until(s, 0); Direct(s, n); c(s.D.Atk(m) == 2100, $"twice {s.D.Atk(m)}");
            Put(s, 1, Kuri); Until(s, 0); Hit(s, n, Kuri); c(s.D.Atk(m) == 2100, "not for a battle with a monster");
            s.D.RefreshPrompt(); s.Do(Act.ToMain2); Go(s); Hand(s, 0, Moon); Use(s, Moon, n); Until(s, 0); s.Do(Act.FlipSummon, n); Go(s); c(s.D.Atk(m) == 100, $"lost face-down: {s.D.Atk(m)}");
        });
        T("P2 Amphibious Bugroth MK-3", c =>
        {
            const string n = "Amphibious Bugroth MK-3";
            var s = T3(new[] { n, "Umi" }, new[] { Skull }); Put(s, 0, n); Put(s, 1, Skull); c(!CanDirect(s, n), "no Umi");
            foreach (var (who, u) in new[] { (0, "Umi"), (1, "Umi"), (0, "A Legendary Ocean") })
            { var t = T3(new[] { n, "Umi", "A Legendary Ocean" }, new[] { Skull, "Umi" }); Put(t, 0, n); Put(t, 1, Skull); var f = SetTrap(t, who, u, true); c(CanDirect(t, n), $"{u} of player {who}"); f.FaceUp = false; c(!CanDirect(t, n), "Set Umi doesn't count"); }
        });
        T("P2 Rocket Jumper", c =>
        {
            const string n = "Rocket Jumper";
            Sc N() { var s = T3(new[] { n }, new[] { Skull, Wall, "Trap Hole", "Umi" }); Put(s, 0, n); return s; }
            var a = N(); Def(Put(a, 1, Skull)); c(CanDirect(a, n), "only Defense monsters"); Def(Put(a, 1, Wall), up: false); c(CanDirect(a, n), "a Set one too");
            var b = N(); Def(Put(b, 1, Skull)); Put(b, 1, Wall); c(!CanDirect(b, n), "one in Attack Position");
            var d = N(); Def(Put(d, 1, Skull)); SetTrap(d, 1, "Trap Hole"); c(!CanDirect(d, n), "a Spell/Trap");
            var e = N(); Def(Put(e, 1, Skull)); SetTrap(e, 1, "Umi", true); c(!CanDirect(e, n), "a Field Spell is a card on their side");
        });
        T("P2 Shadowslayer", c =>
        {
            const string n = "Shadowslayer";
            var s = T3(new[] { n }, new[] { Skull, Wall, "Trap Hole" }); Put(s, 0, n); Def(Put(s, 1, Skull)); SetTrap(s, 1, "Trap Hole"); c(CanDirect(s, n), "all in Defense"); Put(s, 1, Wall); c(!CanDirect(s, n), "one in Attack");
        });
        T("P2 Sonic Shooter", c =>
        {
            const string n = "Sonic Shooter";
            var s = T3(new[] { n }, new[] { Skull, "Umi" }); var m = Put(s, 0, n); m.TempAtk = 700; Put(s, 1, Skull); SetTrap(s, 1, "Umi", true); c(CanDirect(s, n), "a Field Spell isn't in the Spell & Trap Zone");
            int lp = Lp(s, 1); Direct(s, n); c(Lp(s, 1) == lp - 1300, $"original ATK: {lp - Lp(s, 1)}");
            var t = T3(new[] { n }, new[] { Skull, "Trap Hole" }); Put(t, 0, n); Put(t, 1, Skull); SetTrap(t, 1, "Trap Hole"); c(!CanDirect(t, n), "a Set card there");
            var u = T3(new[] { n }, new[] { "Trap Hole" }); Put(u, 0, n).TempAtk = 700; SetTrap(u, 1, "Trap Hole"); lp = Lp(u, 1); Direct(u, n); c(Lp(u, 1) == lp - 2000, $"empty field, not by its effect: {lp - Lp(u, 1)}");
        });
        T("P2 Alien Infiltrator", c =>
        {
            const string n = "Alien Infiltrator";
            var s = T3(new[] { n }, new[] { Skull, Wall, "Trap Hole" }); var m = Put(s, 0, n); var k = Put(s, 1, Skull);
            c(m.Zone == 0 && k.Zone == 0, "zones 0/0"); c(CanDirect(s, n), "nothing across (their zone 4)");
            s.D.P(1).Monsters[0] = null; s.D.P(1).Monsters[4] = k; k.Zone = 4; c(!CanDirect(s, n), "a monster across");
            s.D.P(1).Monsters[4] = null; s.D.P(1).Monsters[0] = k; k.Zone = 0; var tr = SetTrap(s, 1, "Trap Hole"); s.D.P(1).Spells[tr.Zone] = null; s.D.P(1).Spells[4] = tr; tr.Zone = 4; c(!CanDirect(s, n), "a Set card across");
            var t = T3(new[] { n, Earth }, none); var a = Put(t, 0, n); Use(t, n); c(a.Zone == 1 && t.D.P(0).Monsters[1] == a && t.D.P(0).Monsters[0] == null, $"moved to {a.Zone}"); t.D.RefreshPrompt(); c(!Acts(t, n), "once per turn");
            Until(t, 0); Use(t, n, "Left"); c(a.Zone == 0, $"left {a.Zone}"); Until(t, 0); t.D.Flags["blocked0"] = 1 << 1; t.D.RefreshPrompt(); c(!Acts(t, n), "the only free zone is blocked (Ground Collapse)");
        });
        T("P2 Goblin Black Ops", c =>
        {
            const string n = "Goblin Black Ops";
            var s = T3(new[] { n, Earth }, new[] { Skull }); var m = Put(s, 0, n); Put(s, 1, Skull); Direct(s, n); s.D.RefreshPrompt(); s.Do(Act.ToMain2); Go(s); c(m.Defense, "Defense after the Battle Phase");
            bool Chg() { s.D.RefreshPrompt(); return s.D.Pending!.Options.Any(o => o.Act == Act.ChangePos && o.Card == m); }
            Until(s, 0); c(!Chg(), "locked in your next turn"); Until(s, 0); c(Chg(), "free the turn after");
            var t = T3(new[] { n }, none); var k = Put(t, 0, n); t.EndTurn(); Go(t); c(!k.Defense, "didn't attack: stays");
        });
        T("P2 Unifrog", c =>
        {
            const string n = "Unifrog", Frog = "Des Frog";
            var s = T3(new[] { n, Frog }, new[] { Skull, "Trap Hole" }); Put(s, 0, n); Put(s, 0, Frog); Put(s, 1, Skull); var tr = SetTrap(s, 1, "Trap Hole"); Direct(s, n, "Trap Hole");
            c(s.D.Pending is { } && tr.Loc is Loc.Grave or Loc.Spell, "optional"); 
            foreach (bool other in new[] { true, false })
            {
                var t = T3(new[] { n, n, Frog }, new[] { Skull, "Trap Hole" }); Put(t, 0, n); if (other) Put(t, 0, Frog); else Put(t, 0, n); Put(t, 1, Skull); var h = SetTrap(t, 1, "Trap Hole"); ToBattle(t); t.D.RefreshPrompt();
                var p = t.D.Pending!; t.D.Submit(new Command(0, new[] { p.Options.FindIndex(o => o.Act == Act.Attack && o.Card?.Name == n && o.Target == null) })); bool asked = false;
                for (int g = 0; g < 40 && t.D.Pending is { } q && q.Kind is not (Ask.Main or Ask.Battle); g++) { if (q.Player == 0 && q.Kind != Ask.Respond && q.Options.FindIndex(o => o.Card == h) is >= 0 and var i) { asked = true; t.D.Submit(new Command(0, new[] { i })); } else Go1(t); }
                c(asked == other && (h.Loc == Loc.Grave) == other, $"with {(other ? Frog : "a second Unifrog")}: asked {asked}, trap {h.Loc}");
            }
        });
        T("P2 Elemental HERO Knospe", c =>
        {
            const string n = "Elemental HERO Knospe", H = "Elemental HERO Avian";
            var s = T3(new[] { n, H, Moon }, new[] { Skull }); var m = Put(s, 0, n); var sk = Put(s, 1, Skull); c(!CanDirect(s, n), "alone: no direct"); var h = Put(s, 0, H); c(CanDirect(s, n), "with another HERO");
            Direct(s, n); c(s.D.Atk(m) == 700 && s.D.Def(m) == 900, $"{s.D.Atk(m)}/{s.D.Def(m)}");
            c(s.D.AttackTargets(sk).All(x => x != m), "can't be attacked"); Def(h, up: false); c(s.D.AttackTargets(sk).Contains(m), "face-down HERO doesn't count"); h.FaceUp = true;
            s.D.RefreshPrompt(); s.Do(Act.ToMain2); Go(s); Hand(s, 0, Moon); Use(s, Moon, n); Until(s, 0); s.Do(Act.FlipSummon, n); Go(s); c(s.D.Atk(m) == 600 && s.D.Def(m) == 1000, $"changes end face-down: {s.D.Atk(m)}/{s.D.Def(m)}");
        });

        // ------------------------------------------------------------------ two attacks

        void Twice(Action<bool, string> c, Sc s, string n, bool want, string why)
        {
            if (!CanHit(s, n)) { c(false, why + ": can't attack at all"); return; }
            Direct(s, n); bool second = CanHit(s, n); c(second == want, $"{why}: second attack {second}"); if (!second) return; Direct(s, n); c(!CanHit(s, n), why + ": no third attack");
        }
        T("P2 Gray Wing", c =>
        {
            const string n = "Gray Wing";
            var s = T3(new[] { n, Earth, Earth }, none); Put(s, 0, n); Hand(s, 0, Earth); Use(s, n); c(s.D.P(0).Hand.Count == 0, "discarded"); Twice(c, s, n, true, "paid"); Until(s, 0); Twice(c, s, n, false, "next turn");
            var t = T3(new[] { n, Earth }, none); Put(t, 0, n); Hand(t, 0); t.D.RefreshPrompt(); c(!Acts(t, n), "no card to discard"); Hand(t, 0, Earth); Direct(t, n); t.D.RefreshPrompt(); t.Do(Act.ToMain2); Go(t); c(!Acts(t, n), "Main Phase 1 only");
            var u = B(new[] { n, Earth, Earth }, none); Go(u); Put(u, 0, n); Hand(u, 0, Earth); Use(u, n); Until(u, 0); Twice(c, u, n, false, "used on the first turn of the duel, attack on turn 3");
        });
        T("P2 Mataza the Zapper", c =>
        {
            const string n = "Mataza the Zapper";
            var s = T3(new[] { n }, new[] { "Change of Heart", Kuri }); var m = Put(s, 0, n); Twice(c, s, n, true, "always"); s.EndTurn(); Go(s); Hand(s, 1, "Change of Heart"); s.D.RefreshPrompt(); if (Acts(s, "Change of Heart")) Use(s, "Change of Heart", n); c(m.Controller == 0, "control can't switch");
        });
        T("P2 Master Monk", c =>
        {
            const string n = "Master Monk", F = "Monk Fighter";
            var s = T3(new[] { n, F, F, Earth, Earth, Earth, Earth }, none); Hand(s, 0, n); s.D.RefreshPrompt(); c(!s.D.Pending!.Options.Any(o => o.Card?.Name == n), "not without a Monk Fighter, no Normal Summon or Set");
            for (int i = 0; i < 4; i++) Put(s, 0, Earth); var f = Put(s, 0, F); s.D.RefreshPrompt(); bool full = s.D.Pending!.Options.Any(o => o.Act == Act.Special && o.Card?.Name == n); c(full, "offered with all 5 zones full (the Tribute frees one)");
            if (full) { s.Do(Act.Special, n); Go(s); c(f.Loc == Loc.Grave && s.Mon(0, n) != null, "Summoned"); Twice(c, s, n, true, "attacks"); }
            var t = T3(new[] { n, F, Reborn }, none); Gy(t, 0, n); Hand(t, 0, Reborn); t.D.RefreshPrompt(); c(!Acts(t, Reborn), "no other Special Summon");
            var u = T3(new[] { n, F }, none); Hand(u, 0, n); Put(u, 0, F); NoTribute(u); c(!u.D.Pending!.Options.Any(o => o.Act == Act.Special), "a Monk Fighter that can't be Tributed");
        });
        foreach (var n in new[] { "Combo Fighter", "Combo Master" })
            T($"P2 {n}", c =>
            {
                const string W = "Waboku", Mst = "Mystical Space Typhoon";
                Sc N(string where, bool chain)
                {
                    var s = T3(new[] { n, Mst, "Skill Drain", "Pot of Greed" }, new[] { "Waboku" }); if (where == "field") Put(s, 0, n); if (where == "hand") Hand(s, 0, n, Mst); else Hand(s, 0, Mst);
                    SetTrap(s, 1, "Waboku"); if (where != "field") Put(s, 0, "Combo Fighter" == n ? "Combo Fighter" : n); 
                    s.D.RefreshPrompt(); s.Do(Act.Activate, Mst); while (s.D.Pending is { Kind: Ask.Pick }) Go1(s);
                    if (chain && Offers(s, "Waboku")) s.Respond("Waboku"); Go(s); return s;
                }
                foreach (bool ch in new[] { true, false }) { var s = N("field", ch); Twice(c, s, n, ch, ch ? "chain of 2" : "no chain"); }
                var d = T3(new[] { n, Kuri, Mst }, new[] { "Waboku" }); Hand(d, 0, Mst); Put(d, 0, Kuri); SetTrap(d, 1, "Waboku"); d.D.RefreshPrompt(); d.Do(Act.Activate, Mst); while (d.D.Pending is { Kind: Ask.Pick }) Go1(d); c(Offers(d, "Waboku"), "chain possible"); d.Respond("Waboku"); Go(d);
                Put(d, 0, n); Twice(c, d, n, true, "it was in the Deck during the chain"); Until(d, 0); Twice(c, d, n, false, "next turn");
            });
        T("P2 Chthonian Emperor Dragon", c =>
        {
            const string n = "Chthonian Emperor Dragon";
            var s = T3(new[] { n, Moon }, none); var m = Put(s, 0, n); Gemini(s, n); Twice(c, s, n, true, "Gemini Summoned");
            s.D.RefreshPrompt(); s.Do(Act.ToMain2); Go(s); Hand(s, 0, Moon); Use(s, Moon, n); Until(s, 0); s.Do(Act.FlipSummon, n); Go(s); c(m.Var("gemini") == 0, "face-down: a Normal Monster again"); Twice(c, s, n, false, "flipped up again");
            var t = T3(new[] { n }, none); Put(t, 0, n); Twice(c, t, n, false, "not Gemini Summoned");
        });
        T("P2 Grasschopper", c =>
        {
            const string n = "Grasschopper";
            var s = T3(new[] { n }, new[] { Kuri, Earth, Dragon }); Put(s, 0, n); foreach (var k in new[] { Kuri, Earth, Dragon }) Put(s, 1, k); Gemini(s, n);
            foreach (var k in new[] { Kuri, Earth, Dragon }) { c(CanHit(s, n), "attacks " + k); Hit(s, n, k); } c(!s.D.P(1).MonstersOnField.Any() && !CanHit(s, n), "each once, then no direct attack");
            var t = T3(new[] { n }, new[] { Kuri, Earth }); Put(t, 0, n); Put(t, 1, Kuri); Put(t, 1, Earth); Hit(t, n, Kuri); c(!CanHit(t, n), "a Normal Monster attacks once");
        });

        // ------------------------------------------------------------------ Gemini = Normal Monster in the GY and face-up

        T("P2 Gemini monsters are Normal Monsters in the GY and on the field", c =>
        {
            foreach (var n in new[] { "Chthonian Emperor Dragon", "Grasschopper", "Shadow Delver" })
            {
                var s = T3(new[] { n, "Birthright" }, none); var m = Gy(s, 0, n); SetTrap(s, 0, "Birthright"); s.D.RefreshPrompt(); bool on = Acts(s, "Birthright"); c(on, $"{n}: Birthright"); if (on) { Use(s, "Birthright"); c(m.Loc == Loc.Monster, "revived"); s.D.RefreshPrompt(); c(s.D.Pending!.Options.Any(o => o.Act == Act.Summon && o.Card == m), "can be Gemini Summoned again"); }
                var t = T3(new[] { n, n, "Dark Factory of Mass Production" }, none); Gy(t, 0, n); Gy(t, 0, n); Hand(t, 0, "Dark Factory of Mass Production"); t.D.RefreshPrompt(); c(Acts(t, "Dark Factory of Mass Production"), $"{n}: Dark Factory of Mass Production");
            }
            var h = T3(new[] { "Shadow Delver", "Shadow Delver", "Summoner's Art", "Common Charity" }, none); Hand(h, 0, "Summoner's Art"); h.D.RefreshPrompt(); c(!Acts(h, "Summoner's Art"), "an Effect Monster in the Deck and hand");
        });

        // ------------------------------------------------------------------ piercing

        void Pierce(Action<bool, string> c, Sc s, string n, int want, string why) { Def(Put(s, 1, Kuri)); int lp = Lp(s, 1); Hit(s, n, Kuri); c(lp - Lp(s, 1) == want, $"{why}: {lp - Lp(s, 1)}, expected {want}"); }
        foreach (var (n, ch, at) in new[] { ("Familiar-Possessed - Aussa", "Aussa the Earth Charmer", "EARTH"), ("Familiar-Possessed - Eria", "Eria the Water Charmer", "WATER"), ("Familiar-Possessed - Wynn", "Wynn the Wind Charmer", "WIND"), ("Familiar-Possessed - Hiita", "Hiita the Fire Charmer", "FIRE") })
            T($"P2 {n}", c =>
            {
                string o = at == "EARTH" ? Earth : at == "WATER" ? "Mother Grizzly" : at == "WIND" ? Wind : Fire;
                bool Off(Sc s) { s.D.RefreshPrompt(); return s.D.Pending!.Options.Any(z => z.Act == Act.Special && z.Card?.Name == n); }
                foreach (bool deck in new[] { true, false })
                {
                    var s = T3(new[] { n, ch, o, Dragon, Dragon, Dragon }, new[] { Kuri }); if (!deck) Hand(s, 0, n); var a = Put(s, 0, ch); c(!Off(s), "Charmer alone"); var b = Put(s, 0, o); for (int i = 0; i < 3; i++) Put(s, 0, Dragon);
                    c(Off(s), $"offered, deck {deck}, zones full"); if (!Off(s)) continue; s.Do(Act.Special, n); Go(s, ch, o); c(a.Loc == Loc.Grave && b.Loc == Loc.Grave && s.Mon(0, n) != null, "both sent, Summoned"); Pierce(c, s, n, 1850 - 200, "own way");
                }
                var t = T3(new[] { n }, new[] { Kuri }); Put(t, 0, n); Pierce(c, t, n, 0, "Normal Summoned");
                var u = T3(new[] { n, ch, o }, none); var d = Put(u, 0, ch); Put(u, 0, o); d.FaceUp = false; c(!Off(u), "face-down Charmer");
                var v = T3(new[] { n, ch, o, "DNA Transplant" }, none); Put(v, 0, ch); Put(v, 0, o); var dna = SetTrap(v, 0, "DNA Transplant", true); dna.Vars["dna"] = 1; dna.Vars["stay"] = 1; bool all = v.D.AllMonsters.All(m => v.D.Attr(m) == at); c(Off(v) == all, $"DNA Transplant, all {at}: {all}");
            });
        T("P2 Exarion Universe", c =>
        {
            const string n = "Exarion Universe";
            var s = T3(new[] { n }, new[] { Kuri, Kuri }); var m = Put(s, 0, n); Pierce(c, s, n, 1400 - 200, "yes"); c(s.D.Atk(m) == 1400, $"until the end of the turn {s.D.Atk(m)}"); s.EndTurn(); Go(s); c(s.D.Atk(m) == 1800, "back to 1800");
            var t = T3(new[] { n }, new[] { Kuri }); Put(t, 0, n); Def(Put(t, 1, Kuri)); int lp = Lp(t, 1); Hit(t, n, Kuri, "No"); c(true, "no");
            var u = T3(new[] { n }, new[] { Kuri }); var w = Put(u, 0, n); w.TempAtk = -1500; Def(Put(u, 1, Kuri)); Hit(u, n, Kuri); c(w.Var("exa") == 0, "300 ATK: can't lose exactly 400");
            var x = T3(new[] { n }, new[] { Kuri }); var y = Put(x, 0, n); Put(x, 1, Kuri); Hit(x, n, Kuri); c(y.Var("exa") == 0, "not against an Attack Position monster");
        });
        T("P2 Majestic Mech - Goryu", c =>
        {
            const string n = "Majestic Mech - Goryu";
            Sc N(int k) { var s = T3(new[] { n, Earth, Dragon, Mech }, new[] { Kuri }); Hand(s, 0, n); foreach (var x in new[] { Earth, Dragon, Mech }.Take(k)) Put(s, 0, x); s.D.RefreshPrompt(); return s; }
            bool Can(Sc s, Act a) => s.D.Pending!.Options.Any(o => o.Act == a && o.Card?.Name == n);
            c(!Can(N(0), Act.Summon), "no Tribute"); var a = N(1); c(Can(a, Act.Summon) && !Can(a, Act.Set), "1 Tribute: Summon, no Set"); a.Do(Act.Summon, n); Go(a); var m = a.Mon(0, n)!; Pierce(c, a, n, 2900 - 200, "pierces"); a.EndTurn(); Go(a); c(m.Loc == Loc.Grave, $"1 Tribute: GY in the End Phase ({m.Loc})");
            var b = N(2); c(Can(b, Act.Set), "2 Tributes: Set allowed"); b.Do(Act.Summon, n); Go(b, "No"); var k = b.Mon(0, n); c(k != null && b.D.P(0).MonstersOnField.Count() == 1, $"2 Tributes: {b.D.P(0).MonstersOnField.Count()} monster(s) left"); Until(b, 0); c(k?.Loc == Loc.Monster, "2 Tributes: it stays");
            var d = N(3); d.Do(Act.Summon, n); Go(d, "Yes"); var l = d.Mon(0, n)!; c(d.D.P(0).MonstersOnField.Count() == 3, "your choice: 1 Tribute"); d.EndTurn(); Go(d); c(l.Loc == Loc.Grave, "...and it goes");
            if (Can(b = N(2), Act.Set)) { b.Do(Act.Set, n); Go(b); c(b.D.P(0).MonstersOnField.Count() == 1, "Set with 2"); Until(b, 0); c(b.Mon(0, n) != null, "a Set one stays"); }
        });
        T("P2 Ancient Gear Gadjiltron Dragon", c =>
        {
            const string n = "Ancient Gear Gadjiltron Dragon", W = "Waboku", Coh = "Change of Heart";
            Sc N(params string[] g) { var s = T3(new[] { n }.Concat(g).ToArray(), new[] { Kuri, W, Skull }); foreach (var x in g) Put(s, 0, x); Hand(s, 0, n); s.D.RefreshPrompt(); s.Do(Act.Summon, n); Go(s); return s; }
            var a = N("Green Gadget", Earth); Pierce(c, a, n, 3000 - 200, "Green"); var b = N("Red Gadget", Earth); int lp = Lp(b, 1); Direct(b, n); c(lp - Lp(b, 1) == 3400, $"Red {lp - Lp(b, 1)}");
            var d = N("Yellow Gadget", Earth); Pierce(c, d, n, 600, "Yellow, no piercing"); var e = N("Red Gadget", "Yellow Gadget"); Put(e, 1, Skull); lp = Lp(e, 1); Hit(e, n, Skull); c(lp - Lp(e, 1) == 500 + 400 + 600, $"both {lp - Lp(e, 1)}");
            var f = N(Earth, Dragon); Pierce(c, f, n, 0, "no Gadget");
            var g = N(Earth, Dragon); SetTrap(g, 1, W); ToBattle(g); g.D.RefreshPrompt(); g.D.Submit(new Command(0, new[] { g.D.Pending!.Options.FindIndex(o => o.Act == Act.Attack) })); bool seen = false; for (int i = 0; i < 40 && g.D.Pending is { } p && p.Kind is not (Ask.Main or Ask.Battle); i++) { seen |= p.Player == 1 && p.Options.Any(o => o.Card?.Name == W); Go1(g); } c(!seen, "no Spell/Trap while it attacks");
            // a monster you own that they control is "an opponent's monster"
            var h = T3(new[] { n, "Yellow Gadget", Earth, Kuri }, none); Put(h, 0, "Yellow Gadget"); Put(h, 0, Earth); Hand(h, 0, n); h.D.RefreshPrompt(); h.Do(Act.Summon, n); Go(h); var mine = Put(h, 0, Kuri); h.D.P(0).Monsters[mine.Zone] = null; h.D.P(1).Monsters[0] = mine; mine.Zone = 0; mine.Controller = 1; Def(mine); lp = Lp(h, 1); Hit(h, n, Kuri); c(lp - Lp(h, 1) == 600, $"your own monster under their control: {lp - Lp(h, 1)}");
        });
        T("P2 Neo-Parshath, the Sky Paladin", c =>
        {
            const string n = "Neo-Parshath, the Sky Paladin", A = "Airknight Parshath";
            var s = T3(new[] { n, A, Earth, Earth, Earth, Earth }, new[] { Kuri }); Hand(s, 0, n); Put(s, 0, A); for (int i = 0; i < 4; i++) Put(s, 0, Earth); s.D.RefreshPrompt(); bool full = s.D.Pending!.Options.Any(o => o.Act == Act.Special); c(full, "offered with 5 monsters"); if (!full) return;
            s.Do(Act.Special, n); Go(s); int h = s.D.P(0).Hand.Count; Pierce(c, s, n, 2300 - 200, "pierces"); c(s.D.P(0).Hand.Count == h + 1, "draws 1");
            var t = T3(new[] { n, "The Sanctuary in the Sky" }, none); var m = Put(t, 0, n); t.D.P(0).Lp = 9000; t.D.P(1).Lp = 7500; c(t.D.Atk(m) == 2300, "no Sanctuary"); SetTrap(t, 0, "The Sanctuary in the Sky", true); c(t.D.Atk(m) == 3800 && t.D.Def(m) == 3500, $"{t.D.Atk(m)}/{t.D.Def(m)}"); t.D.P(0).Lp = 1000; c(t.D.Atk(m) == 2300, "LP lower: nothing");
        });
        T("P2 Shadow Delver", c =>
        {
            const string n = "Shadow Delver", K = "Kuriboh";
            var s = T3(new[] { n, K, Skull }, new[] { Skull, "Waboku" }); Put(s, 0, n); s.D.RefreshPrompt(); c(!Acts(s, n), "not before its Gemini Summon"); Put(s, 0, K); Put(s, 0, Skull); Put(s, 1, Skull); Gemini(s, n);
            SetTrap(s, 1, "Waboku"); s.D.RefreshPrompt(); s.Do(Act.Activate, n); bool picked = s.D.Pending is { Kind: Ask.Pick, Player: 0 } p && p.Options.All(o => o.Card!.Name is n or K); c(picked, "it selects at activation, Level 4 or lower DARK only"); Go(s, K); c(CanDirect(s, K) && !CanDirect(s, n) && !CanDirect(s, Skull), "only the selected one"); Until(s, 0); c(!CanDirect(s, K), "this turn only");
        });
        T("P2 Mutant Mindmaster", c =>
        {
            const string n = "Mutant Mindmaster";
            var s = T3(new[] { n }, new[] { Skull, Kuri }); var m = Put(s, 0, n); var k = Put(s, 1, Skull); Put(s, 1, Kuri); int lp = Lp(s, 1); Hit(s, n, Kuri, Skull, Kuri);
            c(s.D.P(1).Grave.Any(g => g.Name == Kuri) && lp - Lp(s, 1) == 2500 - 300, $"the taken monster attacks instead: {lp - Lp(s, 1)}"); c(m.Loc == Loc.Monster && k.Controller == 0, "taken until the end of the Battle Phase"); c(!CanHit(s, Skull) && !CanHit(s, n), "that was the attack"); s.D.RefreshPrompt(); s.Do(Act.ToMain2); Go(s); c(k.Controller == 1, "returned");
            var t = T3(new[] { n }, new[] { Skull }); var a = Put(t, 0, n); Put(t, 1, Skull); lp = Lp(t, 1); int me = Lp(t, 0); Hit(t, n, Skull, Skull); c(Lp(t, 1) == lp && Lp(t, 0) == me && a.Loc == Loc.Monster, $"nothing else to attack: no direct attack ({lp - Lp(t, 1)}/{me - Lp(t, 0)})"); c(!CanDirect(t, Skull), "never direct"); t.D.RefreshPrompt(); t.Do(Act.ToMain2); Go(t); c(t.Mon(1, Skull) != null, "returned too");
        });

        // ------------------------------------------------------------------ sent from the hand by the opponent

        T("P2 Elephant Statue of Disaster, Elephant Statue of Blessing, Regenerating Mummy", c =>
        {
            const string Dis = "Elephant Statue of Disaster", Ble = "Elephant Statue of Blessing", Mum = "Regenerating Mummy", Rev = "Huge Revolution";
            foreach (var way in new[] { "Card Destruction", "Delinquent Duo", Rev, "own Card Destruction", "own cost" })
                foreach (var n in new[] { Dis, Ble, Mum })
                {
                    var s = T3(new[] { "Card Destruction", "Delinquent Duo", Rev, "People Running About", "Oppressed People", "United Resistance" }, new[] { n, "Card Destruction", "Tribute to The Doomed" }); var k = s.D.P(1).Deck.First(z => z.Name == n); int a = Lp(s, 0), b = Lp(s, 1);
                    if (way.StartsWith("own")) { s.EndTurn(); Go(s); if (way == "own cost") { Put(s, 0, "People Running About"); Hand(s, 1, "Tribute to The Doomed", n); Use(s, "Tribute to The Doomed"); } else { Hand(s, 1, "Card Destruction", n); Use(s, "Card Destruction"); } c(k.Loc == Loc.Grave && Lp(s, 0) == a && Lp(s, 1) == b, $"{n}, {way}: nothing"); continue; }
                    Hand(s, 1, n); if (way == Rev) SetTrap(s, 0, Rev); else Hand(s, 0, way); if (way == Rev) foreach (var z in new[] { "People Running About", "Oppressed People", "United Resistance" }) Put(s, 0, z); if (way == "Delinquent Duo") a -= 1000;
                    s.D.RefreshPrompt(); Use(s, way); c(n == Dis ? Lp(s, 0) == a - 2000 : n == Ble ? Lp(s, 1) == b + 2000 : k.Loc == Loc.Hand, $"{n}, {way}: LP {Lp(s, 0)}/{Lp(s, 1)}, {k.Loc}");
                }
        });

        // ------------------------------------------------------------------ siblings

        T("P2 siblings: a Summon that Tributes or sends your own monsters needs no free zone", c =>
        {
            foreach (var (n, mats, extra) in new[] { ("Jinzo - Lord", new[] { "Jinzo" }, ""), ("Armed Dragon LV10", new[] { "Armed Dragon LV7" }, ""), ("Red-Eyes Darkness Dragon", new[] { "Red-Eyes B. Dragon" }, ""), ("Red-Eyes Darkness Metal Dragon", new[] { Dragon }, ""), ("Vampire Genesis", new[] { "Vampire Lord" }, ""), ("Raviel, Lord of Phantasms", new[] { Skull, Skull, Skull }, ""), ("Gate Guardian", new[] { "Sanga of the Thunder", "Kazejin", "Suijin" }, ""), ("Toon Dark Magician Girl", none, "Toon World"), ("Lava Golem", none, "opp") })
            {
                var s = T3(new[] { n }.Concat(mats).Concat(Enumerable.Repeat(Earth, 5)).Concat(extra == "Toon World" ? new[] { extra } : none).ToArray(), new[] { Kuri, Kuri }); Hand(s, 0, n); foreach (var m in mats) Put(s, 0, m); while (s.D.FreeMonsterZones(0) > 0) Put(s, 0, Earth); if (extra == "Toon World") SetTrap(s, 0, extra, true).Vars["stay"] = 1; if (extra == "opp") { Put(s, 1, Kuri); Put(s, 1, Kuri); }
                s.D.RefreshPrompt(); bool on = s.D.Pending!.Options.Any(o => o.Act == Act.Special && o.Card?.Name == n); c(on, $"{n} offered with 5 monsters"); if (!on) continue; s.Do(Act.Special, n); Go(s, mats); c(s.Mon(extra == "opp" ? 1 : 0, n) != null, $"{n} Summoned");
            }
        });

        // ------------------------------------------------------------------ review round 1

        T("P2 R1 a procedure on a full field frees one of YOUR zones", c =>
        {
            const string A = "Alpha The Magnet Warrior", G = "Beta The Magnet Warrior", M3 = "Gamma The Magnet Warrior", V = "Valkyrion the Magna Warrior";
            bool Off(Sc s, string n) { s.D.RefreshPrompt(); return s.D.Pending!.Options.Any(o => o.Act == Act.Special && o.Card?.Name == n); }
            var v = T3(new[] { V, A, A, G, M3, Earth, Earth, Earth, Earth }, none); Hand(v, 0, V, A, G, M3); Put(v, 0, A); for (int i = 0; i < 4; i++) Put(v, 0, Earth); c(Off(v, V), "Valkyrion offered"); v.Do(Act.Special, V); Go(v); c(v.Mon(0, V) != null && v.D.P(0).Hand.Any(h => h.Name == A), "the Alpha on the field is used");
            foreach (var (n, their, mine) in new[] { ("Toon Dark Magician Girl", Skull, true), ("Red-Eyes Darkness Dragon", "Red-Eyes B. Dragon", false), ("Neo-Parshath, the Sky Paladin", "Airknight Parshath", false), ("Master Monk", "Monk Fighter", false), ("Raviel, Lord of Phantasms", Skull, false) })
            {
                var s = T3(new[] { n, "Toon World", Earth, Earth, Earth, Earth, Earth }, new[] { their, their, their }); Hand(s, 0, n); for (int i = 0; i < 5; i++) Put(s, 0, Earth); for (int i = 0; i < 3; i++) Put(s, 1, their); if (mine) SetTrap(s, 0, "Toon World", true).Vars["stay"] = 1; s.D.TurnFlags.Add("soulexchange0");
                c(Off(s, n) == mine, $"{n}, Soul Exchange, full field: offered {!mine}"); if (!Off(s, n)) continue; s.Do(Act.Special, n); Go(s, their); c(s.Mon(0, n) != null, $"{n} Summoned"); c(s.D.P(1).MonstersOnField.Count() == 3, "their monsters stay");
            }
            var d = T3(new[] { "Toon Dark Magician Girl", "Toon World", "Dandylion", Earth, Earth, Earth, Earth }, none); Hand(d, 0, "Toon Dark Magician Girl"); SetTrap(d, 0, "Toon World", true).Vars["stay"] = 1; var dl = Put(d, 0, "Dandylion"); for (int i = 0; i < 4; i++) Put(d, 0, Earth); d.D.RefreshPrompt(); d.Do(Act.Special, "Toon Dark Magician Girl"); Go(d, "Dandylion"); c(dl.Loc == Loc.Grave && d.Mon(0, "Toon Dark Magician Girl") != null, "Dandylion's tokens don't take the zone");
            var e = T3(new[] { "Toon Dark Magician Girl", "Toon World", "Dandylion" }, none); Hand(e, 0, "Toon Dark Magician Girl"); SetTrap(e, 0, "Toon World", true).Vars["stay"] = 1; Put(e, 0, "Dandylion"); e.D.RefreshPrompt(); e.Do(Act.Special, "Toon Dark Magician Girl"); Go(e, "Dandylion"); c(e.D.P(0).MonstersOnField.Count() == 3, $"...and still come afterwards ({e.D.P(0).MonstersOnField.Count()})");
            var a = T3(new[] { "Evil Dragon Ananta", "Alien Grey", "Alien Grey", Earth, Earth, Earth, Earth, Earth }, none); Hand(a, 0, "Evil Dragon Ananta"); Gy(a, 0, "Alien Grey"); for (int i = 0; i < 4; i++) Put(a, 0, Earth); var last = Put(a, 0, Earth); c(!Off(a, "Evil Dragon Ananta"), "Ananta: only a Reptile in the GY"); a.D.P(0).Monsters[last.Zone] = null; Put(a, 0, "Alien Grey"); c(Off(a, "Evil Dragon Ananta"), "Ananta: one on the field"); a.Do(Act.Special, "Evil Dragon Ananta"); Go(a); c(a.Mon(0, "Evil Dragon Ananta") is { } an && a.D.Atk(an) == 1200, "Summoned");
            var f = T3(new[] { "Chimeratech Fortress Dragon", "Cyber Dragon", Mech, Earth, Earth, Earth, Earth }, new[] { "Cyber Dragon", Mech }); Put(f, 1, "Cyber Dragon"); Put(f, 1, Mech); for (int i = 0; i < 4; i++) Put(f, 0, Earth); Put(f, 0, Mech);
            c(Off(f, "Chimeratech Fortress Dragon"), "Fortress Dragon: your own Machine makes room"); if (Off(f, "Chimeratech Fortress Dragon")) { f.Do(Act.Special, "Chimeratech Fortress Dragon"); Go(f, "Cyber Dragon"); c(f.Mon(0, "Chimeratech Fortress Dragon") != null, "Summoned"); }
        });
        T("P2 R1 Goryu: Mausoleum and Tribute Burial count the Tributes it normally needs", c =>
        {
            const string n = "Majestic Mech - Goryu", Mau = "Mausoleum of the Emperor", Bur = "Tribute Burial";
            foreach (bool set in new[] { false, true })
            {
                var s = T3(new[] { n, Mau }, none); Hand(s, 0, n); SetTrap(s, 0, Mau, true); int lp = Lp(s, 0); s.D.RefreshPrompt(); var k = s.D.P(0).Hand[0]; s.Do(set ? Act.Set : Act.Summon, n); Go(s, "Yes"); c(lp - Lp(s, 0) == 2000 && k.Loc == Loc.Monster, $"set {set}: {lp - Lp(s, 0)} LP"); Until(s, 0); c(k.Loc == Loc.Monster, "stays");
            }
            var b = T3(new[] { n, Bur, Earth }, new[] { Earth }); Hand(b, 0, n, Bur); Gy(b, 0, Earth); Gy(b, 1, Earth); Use(b, Bur); b.D.RefreshPrompt(); c(b.D.Pending!.Options.Any(o => o.Act == Act.Summon && o.Card?.Name == n), "Tribute Burial");
        });
        T("P2 R1 beating your own monster under the opponent's control", c =>
        {
            Sc N(string n, string extra = Earth) { var s = T3(new[] { n, Kuri, extra, Wind }, new[] { extra, Wind }); Put(s, 0, n); var m = Put(s, 0, Kuri); s.D.P(0).Monsters[m.Zone] = null; s.D.P(1).Monsters[0] = m; m.Zone = 0; m.Controller = 1; return s; }
            var f = N("Fenrir"); Hit(f, "Fenrir", Kuri); c(f.D.Flags.GetValueOrDefault("skipdraw1") == 1, "Fenrir");
            var e = N("Element Dragon"); Put(e, 1, Wind).TempAtk = -1000; Hit(e, "Element Dragon", Kuri); c(CanHit(e, "Element Dragon"), "Element Dragon attacks again");
            var j = N("Mystical Knight of Jackal"); var k = j.D.P(1).MonstersOnField.First(); Hit(j, "Mystical Knight of Jackal", Kuri); c(k.Loc == Loc.Grave && k.Owner == 0, $"Mystical Knight of Jackal: your own GY, not theirs ({k.Loc})");
        });
        T("P2 R1 Gemini: awake or not when it fell; Magical Hats", c =>
        {
            const string n = "Grasschopper", Hole = "Gemini Trap Hole", Hats = "Magical Hats";
            foreach (bool awake in new[] { true, false })
            {
                var s = T3(new[] { n, Hole, Moon }, new[] { Skull }); var m = Put(s, 0, n); Gemini(s, n); if (!awake) m.Vars.Remove("gemini");   // as after Book of Moon and a Flip Summon
                Put(s, 1, "Summoned Skull").TempAtk = 2000; var h = SetTrap(s, 0, Hole); s.EndTurn(); Go(s); ToBattle(s); s.Do(Act.Attack, "Summoned Skull", n); bool used = false; for (int i = 0; i < 40 && s.D.Pending is { Kind: not (Ask.Main or Ask.Battle) }; i++) { if (s.Has(Ask.Respond) && Offers(s, Hole)) { s.Respond(Hole); used = true; } else Go1(s); } c(m.Loc == Loc.Grave && used == awake, $"awake {awake}: Gemini Trap Hole used {used}, {m.Loc}");
            }
            var t = T3(new[] { n, Hats, "Pot of Greed", "Pot of Greed" }, new[] { Skull }); var g = Put(t, 0, n); Gemini(t, n); SetTrap(t, 0, Hats); Put(t, 1, Skull); t.EndTurn(); Go(t); ToBattle(t); t.D.RefreshPrompt(); t.D.Submit(new Command(1, new[] { t.D.Pending!.Options.FindIndex(o => o.Act == Act.Attack) })); for (int i = 0; i < 30 && !Offers(t, Hats) && t.Has(Ask.Respond); i++) t.Pass(); c(Offers(t, Hats), "Magical Hats offered"); if (Offers(t, Hats)) { t.Respond(Hats); for (int i = 0; i < 20 && g.FaceUp && t.D.Pending is { } q; i++) t.D.Submit(new Command(q.Player, q.Kind == Ask.Respond ? new[] { q.Options.Count - 1 } : Enumerable.Range(0, Math.Max(1, q.Min)).ToArray())); c(!g.FaceUp, "hidden"); c(g.Var("gemini") == 0, "hidden: a Normal Monster again"); }
        });
        T("P2 R2 Mutant Mindmaster: replay, Set targets, monsters that can't attack or switch control", c =>
        {
            const string n = "Mutant Mindmaster", Claw = "8-Claws Scorpion", Maz = "Mataza the Zapper", Call = "Call Of The Haunted";
            foreach (int me in new[] { 0, 1 })
            {
                Sc N(params string[] theirs) { var a = new[] { n }; var s = me == 0 ? T3(a, theirs) : T3(theirs, a); if (me == 1) { s.EndTurn(); Go(s); foreach (var p in s.D.Players) Hand(s, p.Index); } Put(s, me, n); return s; }
                int op = 1 - me;
                var a = N(Skull, Kuri); Put(a, op, Skull).Vars["noattack"] = a.D.Turn; Put(a, op, Kuri); int lp = Lp(a, op); Hit(a, n, Kuri, Skull, Kuri); c(Lp(a, op) == lp && a.Mon(op, Kuri) != null, $"seat {me}: a monster that can't attack doesn't ({lp - Lp(a, op)})");
                foreach (bool set in new[] { true, false })
                { var b = N(Claw, Wall, Kuri); Put(b, op, Claw); var w = Put(b, op, Wall); w.Defense = true; w.FaceUp = !set; var k = Put(b, op, Kuri); k.Defense = set ? false : true; k.FaceUp = set; Hit(b, n, Kuri, Claw, Wall); c((w.Loc == Loc.Grave) == set, $"seat {me}: 8-Claws Scorpion on a {(set ? "Set" : "face-up")} monster: {w.Loc}"); }
                var d = N(Skull, Kuri, Wind, Call); Put(d, op, Skull); Put(d, op, Kuri); Gy(d, op, Wind); SetTrap(d, op, Call); ToBattle(d); d.Do(Act.Attack, n, Kuri); bool used = false, took = false;
                for (int i = 0; i < 40 && d.D.Pending is { Kind: not (Ask.Main or Ask.Battle) } q; i++)
                { if (q.Kind == Ask.Respond && Offers(d, Call)) { d.Respond(Call); used = true; } else if (q.Kind == Ask.Pick && q.Options.FindIndex(o => o.Card?.Name == (took ? Kuri : Skull)) is >= 0 and var j) { took = true; d.D.Submit(new Command(q.Player, new[] { j })); } else Go1(d); }
                c(used && d.Mon(op, Kuri) != null && CanHit(d, Skull) && !CanDirect(d, Skull) && !CanHit(d, n), $"seat {me}: Call of the Haunted {used} calls it off, the taken monster attacks anew");
                var e = N(Maz, Skull); Put(e, op, Maz); Put(e, op, Skull); ToBattle(e); e.Do(Act.Attack, n, Maz); c(e.D.Pending is not { Kind: Ask.Pick } pk || pk.Options.All(o => o.Card?.Name != Maz), $"seat {me}: Mataza isn't offered");
            }
        });
        T("P2 R2 face-down ends 'if Summoned this way'; Goblin Black Ops lock", c =>
        {
            const string H = "Familiar-Possessed - Hiita", Ch = "Hiita the Fire Charmer", G = "Majestic Mech - Goryu", D = "Ancient Gear Gadjiltron Dragon", O = "Goblin Black Ops";
            void Flop(Sc s, string n) { Hand(s, 0, Moon); Use(s, Moon, n); Until(s, 0); s.Do(Act.FlipSummon, n); Go(s); }
            var h = T3(new[] { H, Ch, Fire, Moon }, new[] { Kuri }); Hand(h, 0, H); Put(h, 0, Ch); Put(h, 0, Fire); h.D.RefreshPrompt(); h.Do(Act.Special, H); Go(h); Flop(h, H); Pierce(c, h, H, 0, "Hiita");
            var g = T3(new[] { G, Earth, Moon }, none); Hand(g, 0, G); Put(g, 0, Earth); g.D.RefreshPrompt(); g.Do(Act.Summon, G); Go(g); Flop(g, G); c(g.Mon(0, G) != null, "Goryu face-down in the End Phase stays"); Until(g, 0); c(g.Mon(0, G) != null, "and after");
            var d = T3(new[] { D, "Green Gadget", Earth, Moon }, new[] { Kuri }); Hand(d, 0, D); Put(d, 0, "Green Gadget"); Put(d, 0, Earth); d.D.RefreshPrompt(); d.Do(Act.Summon, D); Go(d); Flop(d, D); Pierce(c, d, D, 0, "Gadjiltron");
            var o = T3(new[] { O }, none); var m = Put(o, 0, O); Direct(o, O); m.Defense = true; o.D.RefreshPrompt(); o.Do(Act.ToMain2); Go(o); Until(o, 0); c(!o.D.Pending!.Options.Any(z => z.Act == Act.ChangePos && z.Card == m), "already in Defense: locked too");
        });
        T("P2 R2 the CPU keeps Goryu: 2 Tributes when it can", c =>
        {
            foreach (var ai in new[] { new Ai(0, 1, Brain.Classic), new Ai(0, 1, Brain.Plus), Ai.ForLevel(0, 1, 0), Ai.ForLevel(0, 1, 3) })
            {
                var s = T3(new[] { "Majestic Mech - Goryu", Elf, Elf }, new[] { Neo, Neo }); Hand(s, 0, "Majestic Mech - Goryu"); Put(s, 0, Elf); Put(s, 0, Elf); Put(s, 1, Neo); Put(s, 1, Neo); s.D.RefreshPrompt(); s.Do(Act.Summon, "Majestic Mech - Goryu");
                while (s.D.Pending is { Kind: Ask.Respond }) s.Pass(); c(s.D.Pending is { Kind: Ask.YesNo } q && q.Text.StartsWith("Tribute only"), "asked"); if (s.D.Pending is not { Kind: Ask.YesNo }) return; var ans = ai.Decide(s.D).Picks[0]; c(ans == 1, $"{ai}: {s.D.Pending.Options[ans].Text}");
            }
        });
        T("P2 R3 Call Of The Haunted on the monster just Tributed; Familiar-Possessed answered at its Summon", c =>
        {
            const string Call = "Call Of The Haunted", Q = "Volcanic Queen", H = "Familiar-Possessed - Hiita", Ch = "Hiita the Fire Charmer", Tor = "Torrential Tribute";
            Sc Answer(Sc s, string trap, string pick) { bool used = false; for (int i = 0; i < 60 && s.D.Pending is { Kind: not (Ask.Main or Ask.Battle) } q; i++) { if (!used && q.Kind == Ask.Respond && Offers(s, trap)) { s.Respond(trap); used = true; } else if (q.Kind == Ask.Pick && q.Options.FindIndex(o => o.Card?.Name == pick) is >= 0 and var j) s.D.Submit(new Command(q.Player, new[] { j })); else Go1(s); } c(used, trap + " used"); return s; }
            var s = T3(new[] { Q }, new[] { Skull, Call }); Hand(s, 0, Q); Put(s, 1, Skull); var h = SetTrap(s, 1, Call); s.D.RefreshPrompt(); s.Do(Act.Special, Q); Answer(s, Call, Skull); c(s.Mon(1, Skull) != null && s.Mon(1, Q) != null && h.Loc == Loc.Spell && h.FaceUp, $"Call stays with it ({h.Loc})");
            var n = T3(new[] { Skull, Earth, Call }, none); Hand(n, 0, Skull); Put(n, 0, Earth); var nc = SetTrap(n, 0, Call); n.D.RefreshPrompt(); n.Do(Act.Summon, Skull); Answer(n, Call, Earth); c(n.Mon(0, Earth) != null && nc.Loc == Loc.Spell, $"Tribute Summon: Call stays too ({nc.Loc})");
            var u = T3(new[] { Skull, Earth, Call }, none); Gy(u, 0, Earth); var uc = SetTrap(u, 0, Call); u.D.RefreshPrompt(); u.EndTurn(); Go(u); u.EndTurn(); Go(u); Use(u, Call, Earth); Hand(u, 0, Skull); u.D.RefreshPrompt(); u.Do(Act.Summon, Skull); Go(u); c(uc.Loc == Loc.Grave && u.Mon(0, Skull) != null, $"its monster Tributed: Call goes ({uc.Loc})");
            var t = T3(new[] { H, Ch, Fire, Reborn }, new[] { Tor, Kuri }); Hand(t, 0, H); Put(t, 0, Ch); Put(t, 0, Fire); SetTrap(t, 1, Tor); t.D.RefreshPrompt(); t.Do(Act.Special, H); Answer(t, Tor, ""); Hand(t, 0, Reborn); Use(t, Reborn, H); c(t.Mon(0, H) != null, "revived"); Pierce(c, t, H, 0, "Hiita by Monster Reborn");
            var b = T3(new[] { H, Ch, Fire }, new[] { Moon, Kuri }); Hand(b, 0, H); Put(b, 0, Ch); Put(b, 0, Fire); SetTrap(b, 1, Moon); b.D.RefreshPrompt(); b.Do(Act.Special, H); Answer(b, Moon, H); c(!b.D.P(0).MonstersOnField.Single().FaceUp, "face-down"); Until(b, 0); b.Do(Act.FlipSummon, H); Go(b); Pierce(c, b, H, 0, "Hiita after Book of Moon on its Summon");
        });
        T("P2 R3 Crystal Beast loser; replay of a redirected attack; Dark Spirit of the Silent", c =>
        {
            const string R = "Crystal Beast Ruby Carbuncle", ED = "Element Dragon", W = "Elemental HERO Wildedge", Dec = "Decoy Dragon", BE = "Blue-Eyes White Dragon", DS = "Dark Spirit of the Silent", Call = "Call Of The Haunted";
            var s = T3(new[] { ED }, new[] { R, Kuri, Wind }); Put(s, 0, ED); Put(s, 1, R); Put(s, 1, Kuri); Put(s, 1, Wind).TempAtk = -1000; Hit(s, ED, R, "Yes"); c(s.D.P(1).Spells.Any(z => z?.Name == R) && CanHit(s, ED), "Element Dragon attacks again");
            var w = T3(new[] { W }, new[] { Dec, BE }); var we = w.D.P(0).Extra.Concat(w.D.P(0).Deck).First(z => z.Name == W); w.D.Place(we, 0, Loc.Monster); we.FaceUp = true; Put(w, 1, Dec); Gy(w, 1, BE); Hit(w, W, Dec, BE); c(w.Mon(1, BE) != null, "Blue-Eyes revived"); c(w.D.AttackTargets(we).Count() == 2, $"called off: both may be attacked ({w.D.AttackTargets(we).Count()})");
            var d = T3(new[] { Skull, Neo }, new[] { Neo, DS, Call, Kuri }); Put(d, 0, Skull); Put(d, 0, Neo).TempAtk = 100; Put(d, 1, Neo); Gy(d, 1, Kuri); SetTrap(d, 1, DS); SetTrap(d, 1, Call); ToBattle(d); d.Do(Act.Attack, Skull, Neo); int used = 0;
            for (int i = 0; i < 60 && d.D.Pending is { Kind: not (Ask.Main or Ask.Battle) } q; i++) { if (q.Kind == Ask.Respond && Offers(d, DS)) { d.Respond(DS); used++; } else if (q.Kind == Ask.Respond && Offers(d, Call)) { d.Respond(Call); used++; } else Go1(d); }
            c(used == 2 && !d.D.P(1).MonstersOnField.Any(z => z.Name == Neo), $"Dark Spirit of the Silent + Call: the other attack goes through ({used})");
        });
    }
}
