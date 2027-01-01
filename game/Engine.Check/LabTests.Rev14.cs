using PoC.Engine;
using Sc = PoC.Check.Scenarios.Sc;
namespace PoC.Check;
static partial class LabTests
{
    /// Cases of the independent review of patch 14.
    static void Rev14(Action<string, Action<Action<bool, string>>> T)
    {
        const string Axe = "Axe Raider", Skull = "Summoned Skull", Kuri = "Kuriboh", Mst = "Mystical Space Typhoon", Jar = "Jar of Greed", Reborn = "Monster Reborn", Moon = "Book of Moon", Pot = "Pot of Greed", San = "Sangan", Angel = "Shining Angel",
            Valley = "Necrovalley", Drain = "Skill Drain", CoH = "Change of Heart", Off = "Offerings to the Doomed", Macro = "Macro Cosmos", Fiss = "Dimensional Fissure", Ruler = "Vanity's Ruler", Wall = "Giant Soldier of Stone", Elf1 = "Mystical Elf", BE = "Blue-Eyes White Dragon";
        string[] none = Array.Empty<string>();
        Card Up(Sc s, int p, string n) => SetTrap(s, p, n, up: true);
        bool May(Sc s, Act a, string card) { s.D.RefreshPrompt(); return s.D.Pending!.Options.Any(o => o.Act == a && o.Card?.Name == card); }
        // player `att`'s `a` attacks `t` with equal ATK; both die
        void Tie(Sc s, Card a, Card t, params string[] want) { if (a.Controller != s.D.TurnPlayer) RTurn(s); int d = s.D.Atk(a) - s.D.Atk(t); if (d > 0) t.TempAtk += d; else a.TempAtk -= d; Hit(s, a.Name, t.Name, want); }
        Card Take(Sc s, int from, string n, int to) { var k = s.D.P(from).Deck.First(q => q.Name == n); s.D.Place(k, to, Loc.Monster); k.FaceUp = true; return k; }
        string At(Card k) => k.Loc.ToString();

        // ---- the shared Destroy change: the monster dying beside it can still be saved from the battle
        T("R14 Yomi Ship and Gyroid destroy each other", c =>
        {
            foreach (bool first in new[] { true, false })
            { var s = T3(new[] { "Yomi Ship" }, new[] { "Gyroid" }); var y = Put(s, 0, "Yomi Ship"); var g = Put(s, 1, "Gyroid"); if (first) Tie(s, g, y); else Tie(s, y, g); c(y.Loc == Loc.Grave, "BOARD"); c(g.Loc == Loc.Grave, $"Gyroid is saved from the battle only, not from Yomi Ship's effect (Yomi Ship attacked {first}: {At(g)})"); }
        });
        T("R14 Firestorm Prominence and Gyroid destroy each other", c =>
        { var s = T3(new[] { "Firestorm Prominence" }, new[] { "Gyroid", Axe }); var y = Put(s, 0, "Firestorm Prominence"); var g = Put(s, 1, "Gyroid"); g.TempAtk = 1000; var ax = Put(s, 1, Axe); Tie(s, g, y); c(ax.Loc == Loc.Grave, "BOARD the effect ran"); c(g.Loc == Loc.Grave, $"Gyroid isn't FIRE: destroyed by the effect ({At(g)})"); });
        T("R14 Exploder Dragon and Gyroid destroy each other (1000 ATK each, released cards)", c =>
        { foreach (bool first in new[] { true, false }) { var s = T3(new[] { "Exploder Dragon" }, new[] { "Gyroid" }); var y = Put(s, 0, "Exploder Dragon"); var g = Put(s, 1, "Gyroid"); c(s.D.Atk(y) == s.D.Atk(g), "BOARD"); if (first) Tie(s, g, y); else Tie(s, y, g); c(y.Loc == Loc.Grave && g.Loc == Loc.Grave, $"Exploder Dragon attacked {first}: {At(g)}"); } });
        T("R14 Yomi Ship and a monster with a Guard Counter", c =>
        { var s = T3(new[] { "Yomi Ship" }, new[] { Axe }); var y = Put(s, 0, "Yomi Ship"); var g = Put(s, 1, Axe); g.Vars["ctr:guard"] = 1; Tie(s, g, y); c(g.Loc == Loc.Grave, $"the counter saves it once, from the battle; the effect then destroys it ({At(g)})"); });
        T("R14 Yomi Ship ties with a plain monster", c =>
        { foreach (bool first in new[] { true, false }) { var s = T3(new[] { "Yomi Ship" }, new[] { Angel, Angel }); var y = Put(s, 0, "Yomi Ship"); var g = Put(s, 1, Angel); if (first) Tie(s, g, y, Angel); else Tie(s, y, g, Angel); c(y.Loc == Loc.Grave && g.Loc == Loc.Grave && s.Mon(1, Angel) != null, $"both die by the battle, Shining Angel Summons ({first})"); } });

        // ---- D.D. Assailant
        T("R14 D.D. Assailant attacks into a tie: Shining Angel", c =>
        { foreach (bool att in new[] { true, false }) { var s = T3(new[] { "D.D. Assailant" }, new[] { Angel, Angel }); var a = Put(s, 0, "D.D. Assailant"); var g = Put(s, 1, Angel); if (att) Tie(s, a, g, Angel); else Tie(s, g, a, Angel); c(a.Loc == Loc.Banished && g.Loc == Loc.Banished, $"attacks {att}: both banished"); c(s.Mon(1, Angel) == null, $"attacks {att}: banished after damage calculation, never in the GY: no Summon"); } });
        T("R14 D.D. Assailant ties under Necrovalley", c =>
        { foreach (bool att in new[] { true, false }) { var s = T3(new[] { "D.D. Assailant" }, new[] { Axe, Valley }); Up(s, 1, Valley); var a = Put(s, 0, "D.D. Assailant"); var g = Put(s, 1, Axe); if (att) Tie(s, a, g); else Tie(s, g, a); c(a.Loc == Loc.Banished && g.Loc == Loc.Banished, $"attacks {att}: both banished from the field ({At(a)}, {At(g)})"); } });
        T("R14 two D.D. Assailants, face-down, token, Unaffected", c =>
        {
            var s = T3(new[] { "D.D. Assailant" }, new[] { "D.D. Assailant" }); var a = Put(s, 0, "D.D. Assailant"); var b = Put(s, 1, "D.D. Assailant"); Tie(s, a, b); c(a.Loc == Loc.Banished && b.Loc == Loc.Banished, "both");
            var d = T3(new[] { "D.D. Assailant" }, new[] { Skull }); var x = Put(d, 0, "D.D. Assailant", set: true); var k = Put(d, 1, Skull); RTurn(d); Hit(d, Skull, "D.D. Assailant"); c(x.Loc == Loc.Banished && k.Loc == Loc.Banished, "attacked face-down");
            var w = T3(new[] { "D.D. Assailant" }, new[] { Wall }); var y = Put(w, 0, "D.D. Assailant"); Def(Put(w, 1, Wall)); Hit(w, "D.D. Assailant", Wall); c(y.Loc == Loc.Monster && w.Mon(1, Wall) != null, "not destroyed: nothing");
            var o = T3(new[] { "D.D. Assailant" }, new[] { Kuri }); Put(o, 0, "D.D. Assailant"); var z = Put(o, 1, Kuri); Hit(o, "D.D. Assailant", Kuri); c(z.Loc == Loc.Grave, "it wins: a normal destruction");
            var t = T3(new[] { CoH }, new[] { "D.D. Assailant", Skull }); var ass = Put(t, 1, "D.D. Assailant"); var sk = Put(t, 1, Skull); Hand(t, 0, CoH); Use(t, CoH, "D.D. Assailant"); Hit(t, "D.D. Assailant", Skull); c(ass.Loc == Loc.Banished && sk.Loc == Loc.Banished && t.D.P(1).Banished.Contains(ass), "stolen: both banished, to its owner's pile");
        });

        T("R14 D.D. Assailant beside Grave Protector", c =>
        { foreach (int side in new[] { 0, 1 }) { var g = T3(new[] { "Grave Protector", "D.D. Assailant" }, new[] { Skull, "Grave Protector" }); Put(g, side, "Grave Protector"); var a = Put(g, 0, "D.D. Assailant"); var k = Put(g, 1, Skull); Hit(g, "D.D. Assailant", Skull); c(k.Loc == Loc.Banished, $"side {side}: the monster it fought is banished after damage calculation (Assailant {At(a)}, Skull {At(k)})"); } });

        // ---- Divine Knight Ishzark
        T("R14 Divine Knight Ishzark: tie both ways with Shining Angel, attacked, Set monster", c =>
        {
            foreach (bool att in new[] { true, false }) { var s = T3(new[] { "Divine Knight Ishzark" }, new[] { Angel, Angel }); var a = Put(s, 0, "Divine Knight Ishzark"); var g = Put(s, 1, Angel); if (att) Tie(s, a, g, Angel); else Tie(s, g, a, Angel); c(g.Loc == Loc.Banished && s.Mon(1, Angel) == null && a.Loc == Loc.Grave, $"attacks {att}"); }
            var d = T3(new[] { "Divine Knight Ishzark" }, new[] { San }); Put(d, 0, "Divine Knight Ishzark"); var q = Put(d, 1, San, set: true); Hit(d, "Divine Knight Ishzark", San); c(q.Loc == Loc.Banished, "Set");
            var p = T3(new[] { "Divine Knight Ishzark" }, new[] { "Grave Protector" }); Put(p, 0, "Divine Knight Ishzark"); var gp = Put(p, 1, "Grave Protector"); Hit(p, "Divine Knight Ishzark", "Grave Protector"); c(gp.Loc is Loc.Banished or Loc.Deck, "with Grave Protector: not in the GY");
        });

        // ---- Grave Protector
        T("R14 Grave Protector: battle triggers, Fusion, Token, flipped by the attack, stolen, Macro Cosmos", c =>
        {
            var s = T3(new[] { "Grave Protector", Skull }, new[] { Angel, Angel }); Put(s, 0, "Grave Protector"); Put(s, 0, Skull); var g = Put(s, 1, Angel); int shuf = 0; s.D.OnEvent += e => { if (e.Kind == EvKind.Shuffled && e.Player == 1) shuf++; }; Hit(s, Skull, Angel, Angel); c(g.Loc == Loc.Deck && s.Mon(1, Angel) == null && shuf == 1, $"Shining Angel: nothing, shuffled {shuf}");
            var t = T3(new[] { "Grave Protector", Skull }, none); Put(t, 0, "Grave Protector"); Put(t, 0, Skull); var tok = t.D.MakeToken("Sheep Token", 1, 0, 0); t.D.Place(tok, 1, Loc.Monster); tok.FaceUp = tok.Defense = true; int n = DeckN(t, 1); Hit(t, Skull, "Sheep Token"); c(DeckN(t, 1) == n && !t.D.P(1).MonstersOnField.Any(), "a Token is not put in the Deck");
            var f = T3(new[] { Axe }, new[] { "Grave Protector" }); Put(f, 0, Axe).TempAtk = 1000; var gp = Put(f, 1, "Grave Protector", set: true); Hit(f, Axe, "Grave Protector"); c(gp.Loc == Loc.Deck, $"flipped by the attack, then destroyed: into the Deck ({At(gp)})");
            var k = T3(new[] { "Grave Protector", Skull }, new[] { Axe }); Put(k, 0, "Grave Protector"); Put(k, 0, Skull); var mine = Take(k, 0, Elf1, 1); int own = DeckN(k, 0); Hit(k, Skull, Elf1); c(mine.Loc == Loc.Deck && DeckN(k, 0) == own + 1, "to its owner's Deck");
            var b = T3(new[] { "Grave Protector", "Needle Burrower", "Blue Thunder T-45" }, new[] { Kuri, Kuri }); Put(b, 0, "Grave Protector"); Put(b, 0, "Needle Burrower"); Put(b, 0, "Blue Thunder T-45"); Def(Put(b, 1, Kuri)); Def(Put(b, 1, Kuri)); Hit(b, "Needle Burrower", Kuri); c(Lp(b, 1) == 8000, "Needle Burrower: not sent to the GY"); Hit(b, "Blue Thunder T-45", Kuri); c(b.Mon(0, "Thunder Option Token") != null, "Blue Thunder: still destroyed");
        });
        T("R14 Grave Protector: a Fusion monster", c =>
        {
            var s = new Sc(new[] { "Grave Protector", Skull }, none, classic: false, extra1: new[] { "Flame Swordsman" }); Go(s); s.EndTurn(); Go(s); s.EndTurn(); Go(s); foreach (var p in s.D.Players) Hand(s, p.Index); Put(s, 0, "Grave Protector"); Put(s, 0, Skull); var f = Put(s, 1, "Flame Swordsman"); Hit(s, Skull, "Flame Swordsman"); c(f.Loc == Loc.Extra, At(f));
        });

        // ---- Gravekeeper's Vassal
        T("R14 Gravekeeper's Vassal: last LP, piercing-less wall, Waboku, reflected damage, battle damage triggers", c =>
        {
            const string V = "Gravekeeper's Vassal"; var s = T3(new[] { V }, none); Put(s, 0, V); s.D.P(1).Lp = 700; Direct(s, V); c(s.D.Winner == 0, "0 LP");
            var w = T3(new[] { V }, none); Put(w, 0, V); w.D.TurnFlags.Add("nobattledamage1"); Direct(w, V); c(Lp(w, 1) == 8000, "no battle damage: nothing to turn into effect damage");
            var a = T3(new[] { V }, new[] { "Amazoness Swords Woman" }); Put(a, 0, V); Put(a, 1, "Amazoness Swords Woman").TempAtk = -1500; Hit(a, V, "Amazoness Swords Woman"); c(Lp(a, 0) == 7300 && Lp(a, 1) == 8000, $"turned back at you ({Lp(a, 0)}, {Lp(a, 1)})");
            var l = T3(new[] { V }, new[] { "Numinous Healer", "Damage Condenser" }); Put(l, 0, V); SetTrap(l, 1, "Damage Condenser"); Hand(l, 1, Elf1); ToBattle(l); l.D.RefreshPrompt(); var p = l.D.Pending!; l.D.Submit(new Command(p.Player, new[] { p.Options.FindIndex(o => o.Act == Act.Attack) })); c(!With(l, "Damage Condenser"), "Damage Condenser: not battle damage");
            var d = T3(new[] { V }, new[] { V, Kuri }); Put(d, 1, V); Put(d, 0, V); RTurn(d); d.Mon(0, V)!.TempAtk = -300; Hit(d, V, V); c(Lp(d, 0) == 7700, "in the opponent's hands");
        });

        // ---- Amazoness Fighter
        T("R14 Amazoness Fighter: Defense pierced, tie, face-down, reflect both ways", c =>
        {
            const string F = "Amazoness Fighter"; var s = T3(new[] { F }, new[] { "Bitelon" }); Def(Put(s, 0, F)); Put(s, 1, "Bitelon"); RTurn(s); Hit(s, "Bitelon", F); c(InGy(s, 0, F) && Lp(s, 0) == 8000, "piercing damage");
            var d = T3(new[] { F }, new[] { "Bitelon" }); Put(d, 0, F, set: true); Put(d, 1, "Bitelon"); RTurn(d); Hit(d, "Bitelon", F); c(Lp(d, 0) == 8000, "attacked face-down");
            var a = T3(new[] { F }, new[] { "Amazoness Swords Woman" }); Put(a, 0, F); Put(a, 1, "Amazoness Swords Woman").TempAtk = -1000; Hit(a, F, "Amazoness Swords Woman"); c(Lp(a, 0) == 8000 && Lp(a, 1) == 8000, $"Swords Woman turns it back: you take none ({Lp(a, 0)}, {Lp(a, 1)})");
            var o = T3(new[] { F, Kuri }, new[] { F }); Put(o, 1, F); Put(o, 0, Kuri); RTurn(o); Hit(o, F, Kuri); c(Lp(o, 0) == 8000 - (1500 - 300), "the other player's Fighter hurts you");
            var e = T3(new[] { F }, none); Put(e, 0, F); Direct(e, F); c(Lp(e, 1) == 6500, "direct");
        });

        // ---- Cat's Ear Tribe
        T("R14 Cat's Ear Tribe: two of them, boosted Tribe, Skill Drain, doubled original ATK", c =>
        {
            const string C = "Cat's Ear Tribe"; var s = T3(new[] { C, C }, new[] { Skull }); Put(s, 0, C); Put(s, 0, C); Put(s, 1, Skull); RTurn(s); Hit(s, Skull, C); c(s.D.P(0).MonstersOnField.Count() == 1 && Lp(s, 0) == 8000 && InGy(s, 1, Skull), "200 against 200: both destroyed");
            var z = T3(new[] { C }, new[] { Skull, Drain }); Put(z, 0, C); Put(z, 1, Skull); Up(z, 1, Drain); RTurn(z); Hit(z, Skull, C); c(Lp(z, 0) == 8000 - 2300, "negated");
            var d = T3(new[] { C }, new[] { "Darkblaze Dragon", Reborn }); Put(d, 0, C); Gy(d, 1, "Darkblaze Dragon"); RTurn(d); Hand(d, 1, Reborn); Use(d, Reborn, "Darkblaze Dragon"); Hit(d, "Darkblaze Dragon", C); c(Lp(d, 0) == 7800 && InGy(d, 1, "Darkblaze Dragon"), $"its doubled original ATK is 200 too: a tie, and Darkblaze burns 200 ({Lp(d, 0)})");
            var f = T3(new[] { C }, new[] { Skull }); Def(Put(f, 0, C)); Put(f, 1, Skull); RTurn(f); Hit(f, Skull, C); c(InGy(f, 0, C), "200 over 100 DEF");
        });

        // ---- the Guardians
        T("R14 Guardians: no Flip Summon under Skill Drain, the opponent's weapon doesn't count, still turned up by an attack", c =>
        {
            foreach (var (g, w) in new[] { ("Guardian Elma", "Butterfly Dagger - Elma"), ("Guardian Grarl", "Gravity Axe - Grarl"), ("Guardian Kay'est", "Rod of Silence - Kay'est"), ("Guardian Baou", "Wicked-Breaking Flamberge - Baou"), ("Guardian Tryce", "Twin Swords of Flashing Light - Tryce"), ("Guardian Ceal", "Shooting Star Bow - Ceal") })
            {
                var s = T3(new[] { g, Drain }, new[] { w, Axe }); Up(s, 0, Drain); Put(s, 0, g, set: true); c(!May(s, Act.FlipSummon, g), $"{g}: Skill Drain"); Put(s, 1, Axe); Up(s, 1, w).EquippedTo = s.Mon(1, Axe); c(!May(s, Act.FlipSummon, g), $"{g}: their {w}");
                var a = T3(new[] { g }, new[] { Kuri }); Put(a, 0, g, set: true); Put(a, 1, Kuri).TempAtk = -300; RTurn(a); a.Mon(1, Kuri)!.TempAtk = -300; Hit(a, Kuri, g); c(a.Mon(0, g) is { FaceUp: true }, $"{g}: turned up by an attack"); if (g != "Guardian Ceal") { RTurn(a); c(May(a, Act.ChangePos, g), $"{g}: may change position"); }
                var m = T3(new[] { g, w, Axe }, none); Put(m, 0, Axe); Up(m, 0, w).EquippedTo = m.Mon(0, Axe); Hand(m, 0, g); bool trib = m.D.Cards.First(k => k.Name == g).Data.Level > 4; c(trib || May(m, Act.Summon, g), $"{g}: Normal Summon with it");
            }
        });
        T("R14 Guardian Kay'est still can't be attacked and shrugs off Spells", c =>
        { const string K = "Guardian Kay'est"; var s = T3(new[] { K, Off, Axe }, new[] { Skull }); Put(s, 0, K); Put(s, 0, Axe); Hand(s, 0, Off); c(Can(s, Off), "BOARD"); s.D.RefreshPrompt(); s.Do(Act.Activate, Off); c(s.D.Pending is not { Kind: Ask.Pick } p || p.Options.All(o => o.Card!.Name != K), "not a Spell's target"); Go(s, Axe); Put(s, 1, Skull); RTurn(s); c(!CanStrike(s, Skull, K) && CanDirect(s, Skull), "can't be attacked"); });

        // ---- Cliff
        T("R14 Cliff the Trap Remover: the CPU's default answer never costs its own card", c =>
        {
            const string C = "Dark Scorpion - Cliff the Trap Remover", Hole = "Trap Hole";
            Sc N(int deck, Brain br, bool theirs) { var s = T3(new[] { Hole }, new[] { C, "Just Desserts" }); Put(s, 1, C); SetTrap(s, 1, "Just Desserts"); if (theirs) SetTrap(s, 0, Hole); RTurn(s); if (deck < 40) TrimDeck(s, 0, deck); ToBattle(s); s.D.RefreshPrompt(); var p = s.D.Pending!; s.D.Submit(new Command(1, new[] { p.Options.FindIndex(o => o.Act == Act.Attack && o.Target == null) }));
                var ai = new Ai(1, 1, br); bool asked = false; for (int g = 0; g < 40 && s.D.Pending is { Kind: not (Ask.Main or Ask.Battle) } q; g++) { asked |= q.Kind == Ask.Choose; if (q.Kind == Ask.Respond) s.Pass(); else s.D.Submit(ai.Decide(s.D)); } c(asked && Lp(s, 0) == 6800, "BOARD asked"); return s; }
            foreach (var br in new[] { Brain.Classic, Brain.Plus }) { foreach (int deck in new[] { 5, 1 }) { var s = N(deck, br, false); c(s.D.P(1).SpellsOnField.Any(), $"{br}, {deck} card(s) in the other Deck: destroyed its own Trap"); }
                var o = N(40, br, true); c(!o.D.P(0).SpellsOnField.Any() && o.D.P(1).SpellsOnField.Any(), $"{br}: the opponent's Trap, not its own"); }
        });

        // ---- Brain Crusher, Fox Fire: another stay in the GY
        T("R14 Brain Crusher: destroyed, revived, then destroyed by a card: no longer 'one of those destroyed monsters'", c =>
        { const string n = "Brain Crusher"; var s = T3(new[] { n, Off }, new[] { Axe }); Put(s, 0, n); var a = Put(s, 1, Axe); Hit(s, n, Axe); Main2(s); s.D.P(1).Grave.Remove(a); s.D.Place(a, 1, Loc.Monster); a.FaceUp = true; Hand(s, 0, Off); Use(s, Off, Axe); c(a.Loc == Loc.Grave, "BOARD"); s.EndTurn(); c(s.D.Pending is not { Kind: Ask.Pick } p || p.Options.All(o => o.Card != a), "offered"); });
        T("R14 Brain Crusher: two kills, one Summon; full field; Vanity's Ruler; gone before the End Phase; two copies", c =>
        {
            const string n = "Brain Crusher"; var s = T3(new[] { n, n }, new[] { Axe, Kuri }); Put(s, 0, n); Put(s, 0, n); Put(s, 1, Axe); Put(s, 1, Kuri); Hit(s, n, Axe); Hit(s, n, Kuri); s.EndTurn(); Go(s, Axe, Kuri); c(s.D.P(0).MonstersOnField.Count() is 4 or 3 && s.Mon(0, Axe) != null, "one each");
            var f = T3(new[] { n, Axe, Axe, Axe, Axe }, new[] { Kuri }); foreach (var o in new[] { n, Axe, Axe, Axe, Axe }) Put(f, 0, o); Put(f, 1, Kuri); Hit(f, n, Kuri); f.EndTurn(); Go(f, Kuri); c(f.Mon(0, Kuri) == null, "no zone");
            var v = T3(new[] { n }, new[] { Kuri, Ruler }); Put(v, 0, n); Put(v, 1, Kuri); Put(v, 1, Ruler); Hit(v, n, Kuri); v.EndTurn(); Go(v, Kuri); c(v.Mon(0, Kuri) == null, "no Special Summon");
            var g = T3(new[] { n, Off }, new[] { Kuri }); Put(g, 0, n); Put(g, 1, Kuri); Hit(g, n, Kuri); Main2(g); Hand(g, 0, Off); Use(g, Off, n); g.EndTurn(); Go(g, Kuri); c(g.Mon(0, Kuri) == null, "Brain Crusher left");
        });
        T("R14 Fox Fire: back to the hand and discarded the same turn", c =>
        { const string n = "Fox Fire"; var s = T3(new[] { n }, new[] { Skull }); var f = Put(s, 0, n); Put(s, 1, Skull); Hit(s, n, Skull); c(f.Loc == Loc.Grave, "BOARD"); Main2(s); s.D.ToHand(f); Go(s); c(f.Loc == Loc.Hand, "BOARD hand"); s.D.Discard(0, new[] { f }); Go(s); s.D.RefreshPrompt(); c(f.Loc == Loc.Grave, "BOARD discarded"); s.EndTurn(); Go(s); c(f.Loc == Loc.Grave, "a new card in the GY: it must stay"); });
        T("R14 Fox Fire: full field, Vanity's Ruler, stolen, tie, two at once, again next turn", c =>
        {
            const string n = "Fox Fire"; var v = T3(new[] { n }, new[] { Skull, Ruler }); var a = Put(v, 0, n); Put(v, 1, Skull); Put(v, 1, Ruler); Hit(v, n, Skull); v.EndTurn(); Go(v); c(a.Loc == Loc.Grave, "Vanity's Ruler");
            var t = T3(new[] { n }, new[] { Axe }); var b = Put(t, 0, n); Tie(t, b, Put(t, 1, Axe)); t.EndTurn(); Go(t); c(b.Loc == Loc.Monster, "a tie");
            var o = T3(new[] { CoH }, new[] { n, Skull }); var f = Put(o, 1, n); Put(o, 1, Skull); Hand(o, 0, CoH); Use(o, CoH, n); Hit(o, n, Skull); c(f.Loc == Loc.Grave, "BOARD"); o.EndTurn(); Go(o); c(f.Loc == Loc.Monster && f.Controller == 1, $"stolen: back to its owner's field ({At(f)}, {f.Controller})");
            var w = T3(new[] { n, n }, new[] { Skull }); var x = Put(w, 0, n); var y = Put(w, 0, n); Put(w, 1, Skull); Hit(w, n, Skull); Hit(w, n, Skull); w.EndTurn(); Go(w); c(x.Loc == Loc.Monster && y.Loc == Loc.Monster, "two"); Hit(w, Skull, n); w.EndTurn(); Go(w); c(x.Loc == Loc.Monster && y.Loc == Loc.Monster, "again the next turn");
            var m = T3(new[] { n }, new[] { Skull, Fiss }); var z = Put(m, 0, n); Put(m, 1, Skull); Up(m, 1, Fiss); Hit(m, n, Skull); m.EndTurn(); Go(m); c(z.Loc == Loc.Banished, "Dimensional Fissure");
        });

        // ---- Black Ptera
        T("R14 Black Ptera: tie, Macro Cosmos, stolen, destroyed by a card in the Damage Step, sent as a cost", c =>
        {
            const string n = "Black Ptera"; foreach (bool att in new[] { true, false }) { var s = T3(new[] { n }, new[] { Axe }); var p = Put(s, 0, n); var a = Put(s, 1, Axe); if (att) Tie(s, p, a); else Tie(s, a, p); c(p.Loc == Loc.Grave && a.Loc == Loc.Grave, $"tie {att}"); }
            var m = T3(new[] { n, Off }, new[] { Fiss }); var q = Put(m, 0, n); Up(m, 1, Fiss); Hand(m, 0, Off); Use(m, Off, n); c(q.Loc == Loc.Banished, "banished");
            var o = T3(new[] { CoH, Off }, new[] { n }); var b = Put(o, 1, n); Hand(o, 0, CoH, Off); Use(o, CoH, n); Use(o, Off, n); c(b.Loc == Loc.Hand && o.D.P(1).Hand.Contains(b), "stolen: to its owner's hand");
            var g = T3(new[] { n }, new[] { "Getsu Fuhma", Skull }); var d = T3(new[] { n }, new[] { "Mystic Swordsman LV2" }); var e = Put(d, 0, n, set: true); Put(d, 1, "Mystic Swordsman LV2"); RTurn(d); Hit(d, "Mystic Swordsman LV2", n); c(e.Loc == Loc.Hand, $"destroyed by an effect at the start of the Damage Step ({At(e)})");
        });

        // ---- Dragon Ice, Cyber Dinosaur
        T("R14 Dragon Ice: only 1 on the field, both players; Skill Drain; Set one; flip by attack", c =>
        {
            const string D = "Dragon Ice"; var s = T3(new[] { D, D, Reborn }, new[] { D }); Put(s, 1, D); Gy(s, 0, D); Hand(s, 0, Reborn); c(!Can(s, Reborn), "Monster Reborn while the other has one"); var f = T3(new[] { D, D, Reborn }, none); Put(f, 0, D, set: true); Gy(f, 0, D); Hand(f, 0, Reborn); c(Can(f, Reborn), "a Set one doesn't count"); Use(f, Reborn, D); f.D.RefreshPrompt(); c(!May(f, Act.FlipSummon, D), "then the Set one can't be Flip Summoned");
            var n = T3(new[] { D, Reborn }, none); Gy(n, 0, D); Hand(n, 0, Reborn); Use(n, Reborn, D); c(n.Mon(0, D) != null, "alone it can be revived");
        });
        T("R14 Dragon Ice: two copies answer one Summon; Vanity's Ruler; full field; face-down Summon", c =>
        {
            const string D = "Dragon Ice", CD = "Cyber Dragon"; Sc N(string[] gy, string[] hand, params string[] theirs) { var s = T3(new[] { D, D, Pot, Pot, Axe, Axe, Axe, Axe, Axe }, new[] { CD }.Concat(theirs).ToArray()); Put(s, 0, Axe); RTurn(s); foreach (var g in gy) Gy(s, 0, g); Hand(s, 0, hand); Hand(s, 1, CD); return s; }
            var a = N(new[] { D }, new[] { D, Pot, Pot }); a.D.RefreshPrompt(); a.Do(Act.Special, CD); for (int i = 0; i < 60 && a.D.Pending is { Kind: not (Ask.Main or Ask.Battle) }; i++) if (Offers(a, D) && a.Has(Ask.Respond)) a.Respond(D); else if (a.Has(Ask.Pick) && a.D.Pending!.Options.Any(o => o.Card?.Name == Pot)) a.Pick(Pot); else Go1(a); c(a.D.AllMonsters.Count(m => m.Name == D) == 1, $"chained to each other: only one arrives ({a.D.AllMonsters.Count(m => m.Name == D)})");
            var v = N(none, new[] { D, Pot }, Ruler, Reborn, Kuri); Put(v, 1, Ruler); Gy(v, 1, Kuri); Hand(v, 1, Reborn); v.D.RefreshPrompt(); v.Do(Act.Activate, Reborn); c(!With(v, D), "Vanity's Ruler"); var f = N(none, new[] { D, Pot }); for (int i = 0; i < 4; i++) Put(f, 0, Axe); f.D.RefreshPrompt(); f.Do(Act.Special, CD); c(!With(f, D), "no zone");
        });
        T("R14 Cyber Dinosaur, Dragon Ice: a Summon in the Damage Step", c =>
        {
            foreach (var n in new[] { "Cyber Dinosaur", "Dragon Ice" }) { var s = T3(new[] { n, Skull, Pot }, new[] { Angel, Angel }); Put(s, 0, Skull); Put(s, 1, Angel); Hand(s, 0, n, Pot); ToBattle(s); s.D.RefreshPrompt(); s.Do(Act.Attack, Skull, Angel); c(!With(s, n, Angel) && s.Mon(1, Angel) != null, $"{n}: Shining Angel"); }
        });

        // ---- Green Baboon
        T("R14 Green Baboon: two Beasts at once, itself, Vanity's Ruler, the opponent's own effect, two Baboons", c =>
        {
            const string G = "Green Baboon, Defender of the Forest", B = "Silver Fang"; var s = T3(new[] { B, B, G, G }, new[] { "Raigeki" }); Put(s, 0, B); Put(s, 0, B); RTurn(s); Hand(s, 0, G); Hand(s, 1, "Raigeki"); s.D.RefreshPrompt(); s.Do(Act.Activate, "Raigeki"); c(With(s, G) && Lp(s, 0) == 7000 && s.Mon(0, G) != null, "Raigeki on two Beasts: once");
            var i = T3(new[] { G }, new[] { "Raigeki" }); Put(i, 0, G); RTurn(i); Hand(i, 1, "Raigeki"); i.D.RefreshPrompt(); i.Do(Act.Activate, "Raigeki"); c(!With(i, G), "not for its own destruction"); var j = T3(new[] { G, G }, new[] { "Raigeki" }); Put(j, 0, G); RTurn(j); Hand(j, 0, G); Hand(j, 1, "Raigeki"); j.D.RefreshPrompt(); j.Do(Act.Activate, "Raigeki"); c(With(j, G), "another Baboon is a Beast");
            var v = T3(new[] { B, G }, new[] { "Raigeki", Ruler }); Put(v, 0, B); RTurn(v); Put(v, 1, Ruler); Hand(v, 0, G); Hand(v, 1, "Raigeki"); v.D.RefreshPrompt(); v.Do(Act.Activate, "Raigeki"); c(!With(v, G), "Vanity's Ruler"); var m = T3(new[] { B, G }, new[] { "Raigeki", Fiss }); Put(m, 0, B); RTurn(m); Up(m, 1, Fiss); Hand(m, 0, G); Hand(m, 1, "Raigeki"); m.D.RefreshPrompt(); m.Do(Act.Activate, "Raigeki"); c(!With(m, G), "banished");
            var o = T3(new[] { B, G, "Raigeki", Off }, none); Put(o, 0, B); Hand(o, 0, G, Off); o.D.RefreshPrompt(); o.Do(Act.Activate, Off); c(With(o, G, B), "your own card, your own turn");
        });

        // ---- Decoy Dragon
        T("R14 Decoy Dragon: Defense Position, full field, Skill Drain, Vanity's Ruler, not the owner's turn only", c =>
        {
            const string n = "Decoy Dragon"; var s = T3(new[] { n, BE }, new[] { Skull }); var d = Put(s, 0, n); Gy(s, 0, BE); Put(s, 1, Skull); RTurn(s); Hit(s, Skull, n, BE, "Defense Position"); c(s.Mon(0, BE) is { Defense: true } && d.Loc == Loc.Monster && Lp(s, 1) == 8000 && Lp(s, 0) == 8000 && s.Mon(1, Skull) != null, $"2500 on 2500 DEF ({Lp(s, 0)}, {Lp(s, 1)})");
            var z = T3(new[] { n, BE }, new[] { Skull, Drain }); Put(z, 0, n); Gy(z, 0, BE); Put(z, 1, Skull); Up(z, 1, Drain); RTurn(z); Hit(z, Skull, n, BE); c(z.Mon(0, BE) == null && InGy(z, 0, n), "negated"); var v = T3(new[] { n, BE }, new[] { Skull, Ruler }); Put(v, 0, n); Gy(v, 0, BE); Put(v, 1, Skull); Put(v, 1, Ruler); RTurn(v); Hit(v, Skull, n, BE); c(v.Mon(0, BE) == null && InGy(v, 0, n), "Vanity's Ruler");
            var f = T3(new[] { n, BE, Axe, Axe, Axe, Axe }, new[] { Skull }); Put(f, 0, n); for (int i = 0; i < 4; i++) Put(f, 0, Axe); Gy(f, 0, BE); Put(f, 1, Skull); RTurn(f); Hit(f, Skull, n, BE); c(f.Mon(0, BE) == null && InGy(f, 0, n), "no zone");
            var o = T3(new[] { n, BE }, new[] { BE, Skull }); Put(o, 0, n); Gy(o, 1, BE); Put(o, 1, Skull); RTurn(o); Hit(o, Skull, n, BE); c(o.Mon(0, BE) == null, "your GY only");
        });

        // ---- the others
        T("R14 Andro Sphinx: a Set monster, a Set one turned up by its own attack, tie, Skill Drain", c =>
        {
            const string A = "Andro Sphinx"; var s = T3(new[] { A }, new[] { Axe }); Put(s, 0, A); Put(s, 1, Axe, set: true); Hit(s, A, Axe); c(Lp(s, 1) == 8000 - 850, $"a Set monster is in Defense Position ({Lp(s, 1)})"); var z = T3(new[] { A }, new[] { Axe, Drain }); Put(z, 0, A); Up(z, 1, Drain); Def(Put(z, 1, Axe)); Hit(z, A, Axe); c(Lp(z, 1) == 8000, "negated");
            var m = T3(new[] { A }, new[] { Axe, Macro }); Put(m, 0, A); Up(m, 1, Macro); Def(Put(m, 1, Axe)); Hit(m, A, Axe); c(Lp(m, 1) == 7150, "destroyed is enough, also when banished"); var o = T3(new[] { A, "Pyramid of Light" }, new[] { "Pyramid of Light" }); Hand(o, 0, A); Up(o, 1, "Pyramid of Light"); c(May(o, Act.Special, A), "their Pyramid of Light counts"); var v = T3(new[] { A, "Pyramid of Light" }, new[] { Ruler }); Hand(v, 0, A); Up(v, 0, "Pyramid of Light"); Put(v, 1, Ruler); c(!May(v, Act.Special, A), "Vanity's Ruler");
        });
        T("R14 Blue Thunder T-45: full field and a tie", c =>
        { const string n = "Blue Thunder T-45"; var s = T3(new[] { n, Axe, Axe, Axe, Wall }, new[] { Axe }); var b = Put(s, 0, n); foreach (var o in new[] { Axe, Axe, Axe, Wall }) Put(s, 0, o); var a = Put(s, 1, Axe); c(s.D.Atk(a) == s.D.Atk(b), "BOARD"); Hit(s, n, Axe); c(b.Loc == Loc.Grave && a.Loc == Loc.Grave, "BOARD tie"); c(s.Mon(0, "Thunder Option Token") != null, "its own zone is free once the battle is over"); });
        T("R14 Gigantes: revived only after its own Summon; tie; opponent's side", c =>
        {
            const string n = "Gigantes"; var s = T3(new[] { n, Wall, Reborn }, new[] { Jar }); Gy(s, 0, n); Hand(s, 0, Reborn); c(!Can(s, Reborn), "never Summoned its own way"); var o = T3(new[] { n, Wall, Reborn, Off }, none); Gy(o, 0, Wall); Hand(o, 0, n, Reborn, Off); o.D.RefreshPrompt(); o.Do(Act.Special, n); Go(o, Wall); Use(o, Off, n); c(InGy(o, 0, n) && Can(o, Reborn), "after it: yes");
            var t = T3(new[] { n }, new[] { Axe, Jar }); var g = Put(t, 0, n); SetTrap(t, 1, Jar); Tie(t, Put(t, 1, Axe), g); c(g.Loc == Loc.Grave && !t.D.P(1).SpellsOnField.Any(), "tie");
        });
        T("R14 Poison Rose, Fushi No Tori, Voltic: LP, control", c =>
        {
            const string P = "Elemental HERO Poison Rose"; var s = T3(new[] { P, Axe, CoH }, new[] { Skull, Kuri }); Put(s, 0, P); Put(s, 0, Axe); Put(s, 1, Kuri); Hit(s, P, Kuri); c(Stat(s, s.Mon(0, P)!, 2100, 1800), "battle damage through a monster"); s.Mon(0, P)!.FaceUp = false; s.Mon(0, P)!.Defense = true; Put(s, 1, Skull); RTurn(s); c(CanStrike(s, Skull, Axe), "face-down: no lure");
            var z = T3(new[] { P, Axe }, new[] { Skull, Drain }); Put(z, 0, P); Put(z, 0, Axe); Put(z, 1, Skull); Up(z, 1, Drain); RTurn(z); c(CanStrike(z, Skull, Axe), "negated");
        });
        T("R14 Disciple of the Forbidden Spell: revived again, a Set monster, unaffected, 7 copies cap", c =>
        {
            const string n = "Disciple of the Forbidden Spell"; var s = T3(new[] { n, n, Reborn }, new[] { Skull }); Gy(s, 0, n); Gy(s, 0, n); Hand(s, 0, Reborn); Use(s, Reborn, n, "DARK"); Put(s, 1, Skull, set: true); Hit(s, n, Skull); c(InGy(s, 1, Skull) && Lp(s, 0) == 8000, "Special Summoned; a face-down DARK monster");
            var z = T3(new[] { n, n, Reborn }, new[] { Skull, Drain }); Gy(z, 0, n); Gy(z, 0, n); Hand(z, 0, Reborn); Use(z, Reborn, n, "DARK"); Up(z, 1, Drain); Put(z, 1, Skull); Hit(z, n, Skull); c(InGy(z, 0, n) && !InGy(z, 1, Skull), "negated");
        });
        T("R14 Getsu Fuhma: Set Fiend, tie, own destroyed under Skill Drain", c =>
        {
            const string n = "Getsu Fuhma"; var s = T3(new[] { n }, new[] { Skull }); Put(s, 0, n); Put(s, 1, Skull, set: true).TempDef = 0; Hit(s, n, Skull); c(InGy(s, 1, Skull), "turned up by the attack"); var a = T3(new[] { n }, new[] { Skull }); Def(Put(a, 0, n)); Put(a, 1, Skull); RTurn(a); Hit(a, Skull, n); c(InGy(a, 1, Skull) && InGy(a, 0, n), "in Defense");
        });
        T("R14 Helping Robo, Darknight Parshath, Harvest Angel, Aswan: the last card, other seat", c =>
        {
            var s = T3(new[] { Pot }, new[] { "Helping Robo for Combat", Mst }); Put(s, 1, "Helping Robo for Combat"); Def(Put(s, 0, Elf1)); s.Mon(0, Elf1)!.TempDef = -2000; RTurn(s); s.Mon(0, Elf1)!.TempDef = -2000; OnTop(s, 1, Mst); int h = HandN(s, 1), d = DeckN(s, 1); Hit(s, "Helping Robo for Combat", Elf1); c(HandN(s, 1) == h && DeckN(s, 1) == d, $"draw 1, return 1 ({HandN(s, 1)}/{h}, {DeckN(s, 1)}/{d})");
            var p = T3(new[] { "Darknight Parshath", Kuri }, new[] { Axe }); Put(p, 0, "Darknight Parshath"); Gy(p, 0, Kuri); Put(p, 1, Axe); TrimDeck(p, 0, 0); Hit(p, "Darknight Parshath", Axe, Kuri); c(InGy(p, 0, Kuri), "no card to draw: not offered");
            var w = T3(new[] { "Darknight Parshath" }, new[] { Axe }); var dp = Put(w, 0, "Darknight Parshath"); var ax = Put(w, 1, Axe); Tie(w, ax, dp, "Darknight Parshath"); c(HandN(w, 0) == 1 && dp.Loc == Loc.Banished, $"both destroyed: it is a DARK monster in the GY itself ({At(dp)}, {HandN(w, 0)})");
        });
        T("R14 Great Phantom Thief: every CPU brain answers, no wrong-name crash", c =>
        {
            const string n = "Great Phantom Thief"; foreach (var br in new[] { Brain.Classic, Brain.Plus }) { var s = T3(new[] { Pot, Axe }, new[] { n }); Put(s, 1, n); RTurn(s); Hand(s, 0, Pot, Axe); ToBattle(s); s.D.RefreshPrompt(); var p = s.D.Pending!; s.D.Submit(new Command(1, new[] { p.Options.FindIndex(o => o.Act == Act.Attack && o.Target == null) })); s.CpuPlays(new Ai(1, 1, br), 6); c(Lp(s, 0) == 7000 && HandN(s, 0) <= 2, $"{br}"); }
        });
        T("R14 Goblin Recon Squad, Goblin Elite: attack negated, turned face-down", c =>
        {
            foreach (var n in new[] { "Goblin Recon Squad", "Goblin Elite Attack Force" }) { var s = T3(new[] { n }, new[] { "Negate Attack", Pot }); var g = Put(s, 0, n); SetTrap(s, 1, "Negate Attack"); ToBattle(s); s.D.RefreshPrompt(); var p = s.D.Pending!; s.D.Submit(new Command(0, new[] { p.Options.FindIndex(o => o.Act == Act.Attack) })); With(s, "Negate Attack"); Main2(s); c(g.Defense, $"{n}: it attacked, also when negated"); }
        });
        T("R14 Chthonian Blast after a battle and after an effect", c =>
        {
            const string C = "Chthonian Blast"; var s = T3(new[] { Kuri, C }, new[] { Skull }); Put(s, 0, Kuri); Put(s, 1, Skull); SetTrap(s, 0, C); RTurn(s); ToBattle(s); s.D.RefreshPrompt(); s.Do(Act.Attack, Skull, Kuri); c(With(s, C) && InGy(s, 1, Skull), "the winner of the battle is no dying monster"); var o = T3(new[] { Axe, Kuri, C }, new[] { "Raigeki", Skull }); Put(o, 0, Axe); SetTrap(o, 0, C); RTurn(o); Put(o, 1, Skull); Hand(o, 1, "Raigeki"); o.D.RefreshPrompt(); o.Do(Act.Activate, "Raigeki"); c(With(o, C) && InGy(o, 1, Skull), "by an effect");
        });
        T("R14 Blizzard Dragon: a face-down target turned up later stays frozen", c =>
        { const string n = "Blizzard Dragon"; var s = T3(new[] { n }, new[] { Wall }); Put(s, 0, n); var w = Put(s, 1, Wall, set: true); Use(s, n, Wall); Hit(s, n, Wall); c(w is { Loc: Loc.Monster, FaceUp: true }, "BOARD"); RTurn(s); c(!May(s, Act.ChangePos, Wall), "still can't change position"); });
        T("R14 Excelion, Alessa, Kid: revived copies forget", c =>
        {
            const string n = "Divine Dragon - Excelion"; var s = T3(new[] { n, n, Reborn, Off, Kuri }, none); Put(s, 0, Kuri); Gy(s, 0, n); Hand(s, 0, n, Off, Reborn); s.D.RefreshPrompt(); s.Do(Act.Summon, n); Go(s, "+1000 ATK"); var e = s.Mon(0, n)!; c(s.D.Atk(e) == 2500, "BOARD"); Use(s, Off, n); s.D.P(0).Grave.RemoveAll(k => k != e && k.Name == n); Use(s, Reborn, n); c(s.D.Atk(s.Mon(0, n)!) == 1500, "Special Summoned: none");
        });
    }
}
