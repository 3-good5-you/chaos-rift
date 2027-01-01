using PoC.Engine;
using Sc = PoC.Check.Scenarios.Sc;

namespace PoC.Check;

/// 2026-12-23: card effects that were noted as missing or only partly built: Clear World's LIGHT, Field Spells activated from the
/// Deck (Demise of the Land, Last Resort), Second Coin Toss, Tyrant Dragon, Wandering Mummy, Yowie, Cloudian Tokens.
static partial class LabTests
{
    static void Missing(Action<string, Action<Action<bool, string>>> T)
    {
        const string Skull = "Summoned Skull", Reborn = "Monster Reborn", Cw = "Clear World", Moon = "Book of Moon", BE = "Blue-Eyes White Dragon", Demise = "Demise of the Land", Barrier = "Field Barrier", Seal = "The Seal of Orichalcos",
            Tk = "Toon Kingdom", Sct = "Second Coin Toss", Ace = "Cup of Ace", Tyr = "Tyrant Dragon", Mummy = "Wandering Mummy", Yow = "Yowie", Sheep = "Cloudian - Sheep Cloud", Off = "Offerings to the Doomed", Kuri = "Kuriboh", Wall = "Giant Soldier of Stone";
        string[] none = Array.Empty<string>();

        // Go, but it tells which questions came up.
        static List<string> Talk(Sc s, params string[] want)
        {
            var log = new List<string>(); var w = want.ToList();
            for (int g = 0; g < 300 && s.D.Pending is { } p && p.Kind is not (Ask.Main or Ask.Battle); g++)
            {
                if (p.Kind != Ask.Respond) log.Add($"P{p.Player} {p.Text}");
                int i = p.Kind == Ask.Respond ? p.Options.Count - 1 : p.Options.FindIndex(o => w.Contains(o.Card?.Name ?? o.Text ?? ""));
                if (i >= 0 && p.Kind != Ask.Respond) w.Remove(p.Options[i].Card?.Name ?? p.Options[i].Text!);
                s.D.Submit(new Command(p.Player, p.Kind == Ask.Pick && p.Min > 1 ? Enumerable.Range(0, p.Min).ToArray() : new[] { Math.Max(0, i) }));
            }
            return log;
        }
        static List<string> UseTalk(Sc s, string card, params string[] want) { s.D.RefreshPrompt(); s.Do(Act.Activate, card); return Talk(s, want); }
        static Card Banish(Sc s, int p, string name) { var c = Gy(s, p, name); s.D.P(p).Grave.Remove(c); c.Loc = Loc.Banished; c.FaceUp = true; s.D.P(p).Banished.Add(c); return c; }
        static bool Revives(Sc s, Card c, int by = 0) { s.D.RefreshPrompt(); return s.D.CanSpecialSummon(c, by); }

        // ------------------------------------------------------------------ Clear World, LIGHT

        T("Missing Clear World: LIGHT keeps the hand revealed", c =>
        {
            foreach (int owner in new[] { 0, 1 })
            {
                var s = T3(new[] { Cw, Neo, "Clear Cube" }, new[] { Cw, Skull }); SetTrap(s, owner, Cw, up: true); Put(s, 1, Skull);
                c(!s.D.HandOpen(0) && !s.D.HandOpen(1), "no LIGHT monster");
                var neo = Put(s, 0, Neo); c(s.D.HandOpen(0) && !s.D.HandOpen(1), $"player {owner}'s Clear World: the LIGHT monster's controller only");
                neo.FaceUp = false; c(!s.D.HandOpen(0), "a face-down LIGHT monster doesn't count"); neo.FaceUp = true;
                Put(s, 0, "Clear Cube"); c(!s.D.HandOpen(0), "Clear Cube: unaffected by Clear World");
            }
            var n = T3(new[] { Cw, Neo }, new[] { "Imperial Order" }); SetTrap(n, 0, Cw, up: true); Put(n, 0, Neo); SetTrap(n, 1, "Imperial Order", up: true); c(!n.D.HandOpen(0), "Clear World negated");
            var u = T3(new[] { Cw, Neo }, none); SetTrap(u, 0, Cw); Put(u, 0, Neo); c(!u.D.HandOpen(0), "Clear World Set");
        });
        T("Missing Clear World: Clear Wall makes the opponent receive LIGHT too", c =>
        {
            var s = T3(new[] { Skull }, new[] { Cw, "Clear Wall", "Clear Vicious Knight", "Clear Rage Golem" }); SetTrap(s, 1, Cw, up: true); SetTrap(s, 1, "Clear Wall", up: true); Put(s, 0, Skull);
            Put(s, 1, "Clear Rage Golem"); c(!s.D.HandOpen(0), "Clear Wall with a Level 4 one: nothing");
            Put(s, 1, "Clear Vicious Knight"); c(s.D.HandOpen(0) && !s.D.HandOpen(1), "with a Level 7 one: their hand is revealed without a LIGHT monster");
        });
        T("Missing Mind on Air, Thousand-Eyes Jellyfish: hand revealed", c =>
        {
            foreach (var n in new[] { "Mind on Air", "Thousand-Eyes Jellyfish" })
            {
                var s = T3(new[] { n }, new[] { "Skill Drain" }); var m = Put(s, 0, n); c(s.D.HandOpen(1) && !s.D.HandOpen(0), $"{n}: the opponent's hand");
                SetTrap(s, 1, "Skill Drain", up: true); c(!s.D.HandOpen(1), $"{n} negated");
                var t = T3(new[] { n }, none); Put(t, 0, n, set: true); c(!t.D.HandOpen(1), $"{n} Set");
            }
        });

        // ------------------------------------------------------------------ a Field Spell activated from the Deck

        // Their turn: they revive Skull, you may answer with Demise of the Land. Null when it was not offered.
        Sc? Land(string[] mine, string[] theirs, Action<Sc>? board = null, params string[] want)
        {
            var s = T3(mine.Append(Demise).ToArray(), theirs.Concat(new[] { Reborn, Skull }).ToArray()); board?.Invoke(s);
            Until(s, 1); SetTrap(s, 0, Demise); Gy(s, 1, Skull); Hand(s, 0); Hand(s, 1, Reborn); s.D.RefreshPrompt(); s.Do(Act.Activate, Reborn);
            return With(s, Demise, want) ? s : null;
        }
        T("Missing Demise of the Land: activates a Field Spell", c =>
        {
            var s = Land(new[] { "Yami" }, new[] { "Forest" }, k => SetTrap(k, 1, "Forest", up: true));
            c(s?.D.P(0).FieldZone is { Name: "Yami", FaceUp: true } && s.D.P(1).FieldZone == null && InGy(s, 0, Demise), "Yami active, their Forest gone");
            c(Land(none, none) == null, "no Field Spell in the Deck: not offered");
        });
        T("Missing Demise of the Land: a Set Big Shield Gardna doesn't break it", c =>
        {
            foreach (int p in new[] { 0, 1 })
            {
                var s = Land(new[] { "Yami", "Big Shield Gardna" }, new[] { "Big Shield Gardna" }, k => Put(k, p, "Big Shield Gardna", set: true));
                c(s?.D.P(0).FieldZone?.Name == "Yami" && !s.Mon(p, "Big Shield Gardna")!.FaceUp, $"player {p}'s Gardna stays Set");
            }
        });
        T("Missing Demise of the Land: not under Field Barrier", c =>
        {
            foreach (int p in new[] { 0, 1 }) c(Land(new[] { "Yami", Barrier }, new[] { Barrier }, k => SetTrap(k, p, Barrier, up: true)) == null, $"player {p}'s Field Barrier");
        });
        T("Missing Demise of the Land: \"when this card is activated\" is not applied (ruling)", c =>
        {
            var s = Land(new[] { Tk }, none); int deck = s!.D.P(0).Deck.Count;
            c(s.D.P(0).FieldZone?.Name == Tk && s.D.P(0).Banished.Count == 0, $"Toon Kingdom: nothing banished ({s.D.P(0).Banished.Count})");
        });
        T("Missing Demise of the Land: The Seal of Orichalcos only once per Duel", c =>
        {
            c(Land(new[] { Seal }, none, k => { Hand(k, 0, Seal); Use(k, Seal); k.D.Destroy(k.D.P(0).FieldZone!, null).GetAwaiter().GetResult(); }) is null, "activated before (and no other Field Spell): not offered");
            var d = Land(new[] { Seal, Seal }, none, k => { Hand(k, 0, Seal); Use(k, Seal); k.D.ToGrave(k.D.P(0).FieldZone!).GetAwaiter().GetResult(); }); c(d == null, "nor a second copy");
            var s = Land(new[] { Seal, Seal }, none)!; c(s.D.P(0).FieldZone?.Name == Seal, "brought by Demise of the Land");
            s.D.ToGrave(s.D.P(0).FieldZone!).GetAwaiter().GetResult(); Until(s, 0); Hand(s, 0, Seal); c(!Can(s, Seal), "that was this Duel's one");
            var o = Land(new[] { Seal }, new[] { Seal }, k => { Until(k, 1); Hand(k, 1, Seal); Use(k, Seal); Until(k, 0); }); c(o?.D.P(0).FieldZone?.Name == Seal, "the opponent's one doesn't count for you");
        });
        T("Missing Last Resort", c =>
        {
            const string Ruins = "Ancient City - Rainbow Ruins", Lr = "Last Resort";
            foreach (bool barrier in new[] { false, true })
            {
                var s = T3(new[] { Lr, Ruins, Neo, Barrier }, new[] { "Forest", Skull }); SetTrap(s, 0, Lr); SetTrap(s, 1, "Forest", up: true); Put(s, 1, Skull); if (barrier) SetTrap(s, 0, Barrier, up: true);
                Until(s, 1); Hand(s, 1); ToBattle(s); s.D.Submit(new Command(1, new[] { s.D.Pending!.Options.FindIndex(o => o.Act == Act.Attack) }));
                c(With(s, Lr, Ruins), "offered on the attack"); int hand = HandN(s, 1);
                if (barrier) c(s.D.P(0).FieldZone == null && s.D.P(1).FieldZone?.Name == "Forest", "Field Barrier: no new Field Spell");
                else c(s.D.P(0).FieldZone?.Name == Ruins && s.D.P(1).FieldZone == null, $"one Field Spell on the board (theirs: {s.D.P(1).FieldZone?.Name})");
                c(hand == 1, $"they draw: {hand}");
            }
        });

        T("Missing Field Spell from the Deck: against the opponent's Seal of Orichalcos, as from the hand", c =>
        {
            var s = Land(new[] { "Yami" }, new[] { Seal }, k => SetTrap(k, 1, Seal, up: true)); c(s?.D.P(0).FieldZone?.Name == "Yami" && s.D.P(1).FieldZone == null, $"Demise of the Land: mine {s?.D.P(0).FieldZone?.Name}, theirs {s?.D.P(1).FieldZone?.Name}");
            var h = T3(new[] { "Yami" }, new[] { Seal }); SetTrap(h, 1, Seal, up: true); Hand(h, 0, "Yami"); Use(h, "Yami"); c(h.D.P(0).FieldZone?.Name == "Yami" && h.D.P(1).FieldZone == null, "from the hand");
        });
        T("Missing: every Field Spell can be activated from the hand", c =>
        {
            foreach (var d in CardDb.Shared.ByIdx.Values.Where(k => k.IsSpell && k.Is("Field")).GroupBy(k => k.Name).Select(g => g.First()).OrderBy(k => k.Name))
            { var s = T3(new[] { d.Name, Kuri }, new[] { Skull }); Hand(s, 0, d.Name); Put(s, 0, Kuri); Put(s, 1, Skull); c(Can(s, d.Name), d.Name); }
        });
        T("Missing Skyscraper 2 - Hero City", c =>
        {
            const string Sky = "Skyscraper 2 - Hero City", Avian = "Elemental HERO Avian";
            var s = T3(new[] { Sky, Avian, "Elemental HERO Burstinatrix" }, new[] { Skull }); var a = Put(s, 0, Avian); Until(s, 1); Hand(s, 1); Put(s, 1, Skull); Hit(s, Skull, Avian); Until(s, 0); var other = Gy(s, 0, "Elemental HERO Burstinatrix"); Hand(s, 0, Sky);
            c(a.Loc == Loc.Grave && Can(s, Sky), "activated from the hand"); Use(s, Sky); c(s.D.P(0).FieldZone is { Name: Sky, FaceUp: true } && a.Loc == Loc.Grave, "activating the card revives nothing by itself");
            c(Can(s, Sky), "its effect the same turn"); Use(s, Sky, Avian); c(a.Loc == Loc.Monster && other.Loc == Loc.Grave, $"Avian {a.Loc}, the one not destroyed by battle {other.Loc}"); c(!Can(s, Sky), "once per turn");
            var n = T3(new[] { Sky, Avian }, none); Gy(n, 0, Avian); SetTrap(n, 0, Sky, up: true); c(!Can(n, Sky), "no HERO destroyed by battle");
        });

        // ------------------------------------------------------------------ Second Coin Toss

        T("Missing Second Coin Toss: Cup of Ace", c =>
        {
            bool changed = false;
            for (ulong seed = 1; seed <= 12; seed++)
            {
                var s = T3(new[] { Sct, Ace, Ace, Ace }, none, seed); SetTrap(s, 0, Sct, up: true); Hand(s, 0, Ace, Ace, Ace);
                var q = UseTalk(s, Ace, "Toss again"); var l = s.D.CoinLog;
                c(q.Count == 1 && l.Count == 2, $"asked once ({string.Join(" / ", q)}), 2 tosses ({l.Count})"); if (l.Count != 2) return;
                c(HandN(s, 0) == 2 + (l[1].heads ? 2 : 0) && HandN(s, 1) == (l[1].heads ? 0 : 2), "the second result counts"); changed |= l[0].heads != l[1].heads;
                c(UseTalk(s, Ace).Count == 0 && l.Count == 3, "once per turn"); 
                Until(s, 0); Hand(s, 0, Ace); c(UseTalk(s, Ace, "Toss again").Count == 1, "again next turn");
            }
            c(changed, "some seed changed the result");
            var k = T3(new[] { Sct, Ace, Ace }, none); SetTrap(k, 0, Sct, up: true); Hand(k, 0, Ace, Ace); UseTalk(k, Ace, "Keep the result"); c(k.D.CoinLog.Count == 1, "kept"); c(UseTalk(k, Ace, "Toss again").Count == 1 && k.D.CoinLog.Count == 3, "keeping doesn't use it up");
        });
        T("Missing Second Coin Toss: who may use it", c =>
        {
            var s = T3(new[] { Ace }, new[] { Sct }); SetTrap(s, 1, Sct, up: true); Hand(s, 0, Ace); c(UseTalk(s, Ace).Count == 0, "not for a toss only the opponent performed (ruling)");
            var d = T3(new[] { Sct, Ace }, none); SetTrap(d, 0, Sct); Hand(d, 0, Ace); c(UseTalk(d, Ace).Count == 0, "not while Set");
            var two = T3(new[] { Sct, Sct, Ace, Ace }, none); SetTrap(two, 0, Sct, up: true); SetTrap(two, 0, Sct, up: true); Hand(two, 0, Ace, Ace); c(UseTalk(two, Ace, "Toss again").Count == 1 && UseTalk(two, Ace, "Toss again").Count == 0, "two copies: still once per turn (ruling)");
            var r = T3(new[] { Sct }, none); Hand(r, 0, Sct); Use(r, Sct); c(r.D.P(0).SpellsOnField.Any(k => k.Name == Sct && k.FaceUp), "stays on the field");
        });
        T("Missing Second Coin Toss: every coin of the toss, and a called one", c =>
        {
            var s = T3(new[] { Sct, "Barrel Dragon" }, new[] { Skull }); SetTrap(s, 0, Sct, up: true); Put(s, 0, "Barrel Dragon"); var t = Put(s, 1, Skull);
            UseTalk(s, "Barrel Dragon", Skull, "Toss again"); var l = s.D.CoinLog; c(l.Count == 6, $"3 coins, all 3 again: {l.Count}"); c((t.Loc == Loc.Grave) == (l.Skip(3).Count(k => k.heads) >= 2), "the second 3 count");
            for (ulong seed = 1; seed <= 6; seed++)
            {
                var w = T3(new[] { Sct, "Time Wizard" }, new[] { Skull }, seed); SetTrap(w, 0, Sct, up: true); Put(w, 0, "Time Wizard"); var m = Put(w, 1, Skull); var q = UseTalk(w, "Time Wizard", "Heads", "Toss again");
                c(q.Count(k => k.Contains("call it")) == 1 && w.D.CoinLog.Count == 2, "called once, tossed twice"); c((m.Loc == Loc.Grave) == w.D.CoinLog[^1].heads, "the call is held against the second coin");
            }
        });
        T("Missing Second Coin Toss: every card that tosses", c =>
        {
            int Asked(Sc s) => Talk(s).Count(q => q.Contains("Second Coin Toss"));
            foreach (var (n, foe) in new[] { ("Sand Gambler", Skull), ("Gambler of Legend", Skull), ("Gatling Dragon", Skull), ("Blowback Dragon", Skull) })
            { var s = T3(new[] { Sct, n }, new[] { Skull }); SetTrap(s, 0, Sct, up: true); Put(s, 0, n); Put(s, 1, foe); s.D.RefreshPrompt(); s.Do(Act.Activate, n); c(Asked(s) == 1, n); }
            { var s = T3(new[] { Sct, "The Paths of Destiny" }, new[] { Sct }); SetTrap(s, 0, Sct, up: true); SetTrap(s, 0, "The Paths of Destiny"); s.D.RefreshPrompt(); s.Do(Act.Activate, "The Paths of Destiny"); c(Asked(s) == 1, "The Paths of Destiny: your coin"); }
            { var s = T3(new[] { Sct, "Light Barrier" }, none); SetTrap(s, 0, Sct, up: true); SetTrap(s, 0, "Light Barrier", up: true); s.EndTurn(); Go(s); s.EndTurn(); c(Asked(s) == 1, "Light Barrier in the Standby Phase"); }
            { var s = T3(new[] { Sct, "Tour of Doom" }, none); SetTrap(s, 0, Sct, up: true); SetTrap(s, 0, "Tour of Doom", up: true); s.EndTurn(); c(Asked(s) == 1, "Tour of Doom in their Standby Phase"); }
            { var s = T3(new[] { Sct, "Dark Sanctuary" }, new[] { Skull }); SetTrap(s, 0, Sct, up: true); SetTrap(s, 0, "Dark Sanctuary", up: true); Until(s, 1); Hand(s, 1); Put(s, 1, Skull); ToBattle(s); s.D.Submit(new Command(1, new[] { s.D.Pending!.Options.FindIndex(o => o.Act == Act.Attack) })); c(Asked(s) == 1, "Dark Sanctuary on their attack"); }
            { var s = T3(new[] { Sct, "Arcana Force 0 - The Fool" }, none); SetTrap(s, 0, Sct, up: true); Hand(s, 0, "Arcana Force 0 - The Fool"); s.D.RefreshPrompt(); s.Do(Act.Summon, "Arcana Force 0 - The Fool"); c(Asked(s) == 1, "Arcana Force"); }
        });

        // ------------------------------------------------------------------ Tyrant Dragon

        T("Missing Tyrant Dragon: from the GY by Tributing a Dragon", c =>
        {
            var s = T3(new[] { Tyr, BE, Skull, Reborn }, none); var t = Gy(s, 0, Tyr); Hand(s, 0, Reborn); c(!Revives(s, t) && !Can(s, Reborn), "nothing to Tribute");
            Put(s, 0, Skull); c(!Revives(s, t) && !Can(s, Reborn), "a Fiend is no Dragon");
            var be = Put(s, 0, BE); c(Can(s, Reborn), "with a Dragon it can be revived"); Use(s, Reborn, Tyr, BE); c(t.Loc == Loc.Monster && t.Controller == 0 && be.Loc == Loc.Grave && s.Mon(0, Skull) != null, $"Tyrant Dragon {t.Loc}, Blue-Eyes {be.Loc}");
            c(!Can(NoTribute(T3(new[] { Tyr, BE, Reborn }, none)), Reborn), "control");
            var n = T3(new[] { Tyr, BE, Reborn }, none); t = Gy(n, 0, Tyr); Put(n, 0, BE); Hand(n, 0, Reborn); NoTribute(n); c(!Can(n, Reborn), "nothing can be Tributed");
        });
        T("Missing Tyrant Dragon: whose Dragon, and other places", c =>
        {
            var s = T3(new[] { Tyr, BE }, new[] { Reborn, "Luster Dragon" }); var t = Gy(s, 0, Tyr); var be = Put(s, 0, BE); Until(s, 1); Hand(s, 1, Reborn); c(!Can(s, Reborn), "their Monster Reborn can't use your Dragon");
            var lu = Put(s, 1, "Luster Dragon"); Use(s, Reborn, Tyr); c(t.Loc == Loc.Monster && t.Controller == 1 && lu.Loc == Loc.Grave && be.Loc == Loc.Monster, "they Tribute their own");
            var h = T3(new[] { Tyr, Tyr }, none); Hand(h, 0, Tyr); c(h.D.CanSpecialSummon(h.D.P(0).Hand[0], 0), "from the hand: no Tribute"); c(h.D.CanSpecialSummon(Banish(h, 0, Tyr), 0), "banished: no Tribute");
        });
        T("Missing Tyrant Dragon: the Dragon left before the revival resolves", c =>
        {
            // both pick their monster as they resolve here: Blue-Eyes itself may come back, Tyrant Dragon has no Tribute left
            foreach (var by in new[] { Reborn, "Premature Burial" })
            {
                var s = T3(new[] { Tyr, BE, by }, new[] { "Raigeki Break", Kuri }); var t = Gy(s, 0, Tyr); var be = Put(s, 0, BE); Hand(s, 0, by); Hand(s, 1, Kuri); SetTrap(s, 1, "Raigeki Break");
                s.D.RefreshPrompt(); s.Do(Act.Activate, by); bool used = false, offered = false;
                for (int g = 0; g < 60 && s.D.Pending is { Kind: not Ask.Main } p; g++)
                {
                    if (!used && CanRespond(s, "Raigeki Break")) { used = true; s.Respond("Raigeki Break"); continue; }
                    offered |= used && p.Options.Any(o => o.Card == t);
                    int i = p.Kind == Ask.Pick ? p.Options.FindIndex(o => o.Card == t || o.Card == be && p.Player == 1) : -1;
                    if (i >= 0) s.D.Submit(new Command(p.Player, new[] { i })); else Go1(s);
                }
                c(used && !offered && t.Loc == Loc.Grave, $"{by}, answered {used}: Tyrant Dragon {t.Loc}, offered {offered}");
            }
            // an effect that chose Tyrant Dragon while a Dragon was there: the Summon itself finds none
            var late = T3(new[] { Tyr, BE }, none); var gone = Gy(late, 0, Tyr); c(!late.D.SpecialSummon(gone, 0, false).GetAwaiter().GetResult() && gone.Loc == Loc.Grave, "chosen before: not Summoned");
        });

        // ------------------------------------------------------------------ Wandering Mummy

        T("Missing Wandering Mummy: rearranges the face-down monsters", c =>
        {
            var orders = new HashSet<string>();
            for (ulong seed = 1; seed <= 24; seed++)
            {
                var s = T3(new[] { Mummy, Wall, Kuri, Skull }, new[] { Wall, Kuri }, seed); var up = Put(s, 0, Skull); var m = Put(s, 0, Mummy); var a = Put(s, 0, Wall, set: true); var b = Put(s, 0, Kuri, set: true); var x = Put(s, 1, Wall, set: true); var y = Put(s, 1, Kuri, set: true);
                Use(s, Mummy); var z = s.D.P(0).Monsters;
                c(!m.FaceUp && m.Defense && z.Take(4).All(k => k != null) && z[4] == null, "in the zones they were in"); c(z.Select((k, i) => k == null || k.Zone == i && k.Loc == Loc.Monster).All(k => k), "each card knows its zone");
                c(up.Zone == 0 && x.Zone == 0 && y.Zone == 1, "face-up and the opponent's monsters stay"); orders.Add($"{m.Zone}{a.Zone}{b.Zone}"); c(!Can(s, Mummy), "face-down now");
            }
            c(orders.Count > 1, $"orders seen: {string.Join(" ", orders)}");
            var one = T3(new[] { Mummy }, none); var o = Put(one, 0, Mummy); Use(one, Mummy); c(!o.FaceUp && o.Zone == 0, "alone: just turned face-down (ruling)");
            for (ulong seed = 1; seed <= 8; seed++)   // Book of Moon chained: its effect turned nothing face-down, so nothing is rearranged
            {
                var s = T3(new[] { Mummy, Wall, Kuri }, new[] { Moon }, seed); var m = Put(s, 0, Mummy); var a = Put(s, 0, Wall, set: true); var b = Put(s, 0, Kuri, set: true); SetTrap(s, 1, Moon); s.D.RefreshPrompt(); s.Do(Act.Activate, Mummy);
                c(With(s, Moon, Mummy) && !m.FaceUp && m.Zone == 0 && a.Zone == 1 && b.Zone == 2, $"Book of Moon first: {m.Zone}{a.Zone}{b.Zone}");
            }
        });

        // ------------------------------------------------------------------ Yowie

        const string Ask1 = "Yowie: make";
        bool Asks(List<string> q) => q.Any(k => k.Contains(Ask1));
        T("Missing Yowie: Summoned alone", c =>
        {
            var s = T3(new[] { Yow }, none); Hand(s, 0, Yow); s.D.RefreshPrompt(); s.Do(Act.Summon, Yow); c(Asks(Talk(s, "Yes")), "Normal Summon"); int h = HandN(s, 1); s.EndTurn(); Go(s); c(HandN(s, 1) == h, $"their Draw Phase is skipped ({h} -> {HandN(s, 1)})");
            var r = T3(new[] { Yow, Reborn }, none); Gy(r, 0, Yow); Hand(r, 0, Reborn); c(Asks(UseTalk(r, Reborn, Yow)), "Monster Reborn");
            var d = T3(new[] { Yow, "Dimension Fusion" }, none); Banish(d, 0, Yow); Hand(d, 0, "Dimension Fusion"); c(Asks(UseTalk(d, "Dimension Fusion")), "Dimension Fusion with nothing else to bring");
        });
        T("Missing Yowie: not when Summoned with other cards", c =>
        {
            foreach (int p in new[] { 0, 1 }) foreach (bool first in new[] { true, false })
            {
                var s = T3(new[] { Yow, "Dimension Fusion", Skull }, new[] { Skull }); if (first) Banish(s, 0, Yow); Banish(s, p, Skull); if (!first) Banish(s, 0, Yow); Hand(s, 0, "Dimension Fusion");
                var q = UseTalk(s, "Dimension Fusion"); c(s.Mon(0, Yow) != null && s.Mon(p, Skull) != null && !Asks(q), $"with player {p}'s Summoned Skull, Yowie {(first ? "first" : "last")}: {string.Join(" / ", q)}");
            }
            foreach (int n in new[] { 1, 2 })
            {
                string[] spells = { "Jar of Greed", "Pot of Greed", "Raigeki", "Dark Hole", "Hinotama" };   // Cyber Jar adds these to the hand
                var s = T3(spells.Concat(new[] { "Cyber Jar", Yow, Kuri }).ToArray(), spells);
                OnTop(s, 0, new[] { Yow, n == 2 ? Kuri : spells[4] }.Concat(spells.Take(3)).ToArray()); OnTop(s, 1, spells);
                Put(s, 0, "Cyber Jar", set: true); s.D.RefreshPrompt(); s.Do(Act.FlipSummon, "Cyber Jar"); var q = Talk(s, "Attack"); var y = s.Mon(0, Yow); if (y == null) { c(false, "Yowie not brought by Cyber Jar"); continue; }
                if (y.FaceUp) c(Asks(q) == (n == 1), $"Cyber Jar brings {n}: {string.Join(" / ", q)}");
            }
        });
        T("Missing Yowie: one Special Summon that turn, its own included", c =>
        {
            bool Ok(Sc s) => s.D.CanSpecialSummon(s.D.P(0).Grave.First(k => k.Name == Skull), 0);
            var s = T3(new[] { Yow, Reborn, Skull }, none); Gy(s, 0, Yow); Gy(s, 0, Skull); Hand(s, 0, Reborn); UseTalk(s, Reborn, Yow, "Yes"); c(!Ok(s), "Special Summoned itself: that was the one"); Until(s, 0); c(Ok(s), "over next turn");
            var n = T3(new[] { Yow, Reborn, Skull, Skull }, none); Gy(n, 0, Skull); Gy(n, 0, Skull); Hand(n, 0, Yow, Reborn); n.D.RefreshPrompt(); n.Do(Act.Summon, Yow); Talk(n, "Yes"); c(Ok(n), "Normal Summoned: one left"); Use(n, Reborn, Skull); c(!Ok(n), "and used");
            var t = T3(new[] { Yow, Reborn, "Premature Burial", Skull, Skull }, none); Gy(t, 0, Skull); Gy(t, 0, Skull); Hand(t, 0, Yow, Reborn, "Premature Burial"); Use(t, Reborn, Skull); Use(t, "Premature Burial", Skull); t.D.RefreshPrompt(); t.Do(Act.Summon, Yow); c(!Asks(Talk(t)), "two Special Summons already: not offered");
            var no = T3(new[] { Yow, Reborn, Skull }, none); Gy(no, 0, Yow); Gy(no, 0, Skull); Hand(no, 0, Reborn); UseTalk(no, Reborn, Yow, "No"); c(Ok(no), "not used: no limit");
        });

        T("Missing Yowie: an earlier Summon with others doesn't count for a later Flip Summon", c =>
        {
            var s = T3(new[] { Yow, "The Shallow Grave" }, new[] { Kuri }); Gy(s, 0, Yow); Gy(s, 1, Kuri); Hand(s, 0, "The Shallow Grave"); c(!Asks(UseTalk(s, "The Shallow Grave")), "Set: nothing yet"); Until(s, 1); Until(s, 0);
            s.D.RefreshPrompt(); s.Do(Act.FlipSummon, Yow); c(s.Mon(1, Kuri) != null && Asks(Talk(s)), "Flip Summoned alone two turns later");
        });
        T("Missing Yowie: what one effect Summons outside a chain is one Special Summon", c =>
        {
            string[] spells = { "Jar of Greed", "Pot of Greed", "Raigeki", "Dark Hole", "Hinotama" };
            var s = T3(spells.Concat(new[] { "Cyber Jar", Yow, Kuri, Wall }).ToArray(), spells); OnTop(s, 0, new[] { Kuri, Wall }.Concat(spells.Take(3)).ToArray()); OnTop(s, 1, spells); Hand(s, 0, Yow); Put(s, 0, "Cyber Jar", set: true);
            s.D.RefreshPrompt(); s.Do(Act.FlipSummon, "Cyber Jar"); Talk(s, "Attack", "Attack"); c(s.D.P(0).MonstersOnField.Count() == 2 && s.D.SpecialsThisTurn(0) == 1, $"Cyber Jar brings 2: {s.D.SpecialsThisTurn(0)} Special Summon"); s.D.RefreshPrompt(); s.Do(Act.Summon, Yow); c(Asks(Talk(s)), "Yowie afterwards");
            var b = T3(new[] { Yow, "Dandylion", Reborn, Skull }, new[] { Skull }); Gy(b, 0, Skull); Hand(b, 0, Yow, Reborn); b.D.RefreshPrompt(); b.Do(Act.Summon, Yow); Talk(b, "Yes"); Put(b, 0, "Dandylion"); Put(b, 1, Skull); Hit(b, "Dandylion", Skull);
            c(b.D.P(0).MonstersOnField.Count(m => m.IsToken) == 2, $"Yowie used, then Dandylion dies in battle: {b.D.P(0).MonstersOnField.Count(m => m.IsToken)} Fluff Tokens"); c(!b.D.CanSpecialSummon(b.D.P(0).Grave.First(k => k.Name == Skull), 0), "that was the one Special Summon");
        });
        T("Missing Yowie: its effect is announced once", c =>
        {
            foreach (bool reborn in new[] { false, true })
            {
                var s = T3(new[] { Yow, Reborn }, none); int n = 0; s.D.OnTriggered += (k, _, _) => { if (k.Name == Yow) n++; }; if (reborn) { Gy(s, 0, Yow); Hand(s, 0, Reborn); UseTalk(s, Reborn, Yow, "Yes"); } else { Hand(s, 0, Yow); s.D.RefreshPrompt(); s.Do(Act.Summon, Yow); Talk(s, "Yes"); }
                c(n == 1, $"{(reborn ? "Monster Reborn" : "Normal Summon")}: {n} times");
            }
        });

        // ------------------------------------------------------------------ Cloudian Tokens

        T("Missing Cloudian Tokens: Tributed for a Cloudian only", c =>
        {
            Sc Fallen(params string[] mine) { var s = T3(mine.Append(Sheep).ToArray(), new[] { Skull }); var w = Put(s, 0, Sheep); Until(s, 1); Put(s, 1, Skull); Hand(s, 1); Hit(s, Skull, Sheep); Until(s, 0); return s; }
            bool Sum(Sc s, string n, Act a = Act.Summon) { Hand(s, 0, n); s.D.RefreshPrompt(); return s.D.Pending!.Options.Any(o => o.Act == a && o.Card?.Name == n); }
            var s = Fallen("Cloudian - Nimbusman", "Cloudian - Eye of the Typhoon", Skull, "Curse of Dragon"); c(s.D.P(0).MonstersOnField.Count(m => m.IsToken) == 2, "2 Tokens");
            c(!Sum(s, Skull) && !Sum(s, Skull, Act.Set) && !Sum(s, "Curse of Dragon"), "not for other monsters"); c(Sum(s, "Cloudian - Eye of the Typhoon"), "both for Eye of the Typhoon"); c(Sum(s, "Cloudian - Nimbusman"), "for Nimbusman");
            s.Do(Act.Summon, "Cloudian - Nimbusman"); Go(s, "Cloudian Token", "Cloudian Token"); var n = s.Mon(0, "Cloudian - Nimbusman"); c(n != null && n.Counters("fog") >= 1 && s.D.P(0).MonstersOnField.Count(m => m.IsToken) < 2, $"Nimbusman with {n?.Counters("fog")} Fog Counters");
        });

        // ------------------------------------------------------------------ the CPU with them. Real actions only: the look-ahead rebuilds the duel from its commands

        T("Missing CPU: Second Coin Toss redoes a bad toss and keeps a good one", c =>
        {
            foreach (int level in new[] { -1, 3, 8 })
            {
                int bad = 0, badAgain = 0, good = 0, goodAgain = 0;
                for (ulong seed = 1; seed <= 10; seed++)
                {
                    var s = new Sc(new[] { Kuri, Kuri, Kuri, Kuri, Kuri }, new[] { Sct, Ace, Skull, Skull, Skull, Skull }, classic: false, seed: seed);
                    Go(s); s.EndTurn(); Go(s); s.Do(Act.Activate, Sct); Go(s); s.Do(Act.Activate, Ace);
                    var ai = level < 0 ? new Ai(1, seed, Brain.Plus) : Ai.ForLevel(1, seed, level);
                    for (int g = 0; g < 40 && s.D.Pending is { Kind: not Ask.Main } p; g++)
                    {
                        if (p.Player != 1) { Go1(s); continue; }
                        if (!p.Options.Any(o => o.Text == "Toss again")) { s.D.Submit(ai.Decide(s.D)); continue; }
                        if (level >= 0) c(s.SeerBlind() == null, $"the look-ahead sees this board: {s.SeerBlind()}");
                        bool heads = s.D.CoinLog[^1].heads, again = p.Options[ai.Decide(s.D).Picks[0]].Text == "Toss again"; s.D.Submit(new Command(1, new[] { again ? 1 : 0 }));
                        if (heads) { good++; if (again) goodAgain++; } else { bad++; if (again) badAgain++; }
                    }
                }
                c(good > 0 && bad > 0, $"level {level}: both results seen ({good} good, {bad} bad)"); c(goodAgain == 0, $"level {level}: throws away {goodAgain} of {good} good tosses");
                if (level >= 0) c(badAgain == bad, $"level {level}: redoes {badAgain} of {bad} bad tosses");
            }
        });
        T("Missing CPU: Tributes its weakest Dragon for Tyrant Dragon", c =>
        {
            foreach (var ai in new[] { new Ai(0, 1, Brain.Classic), new Ai(0, 1, Brain.Plus) })
            {
                var s = T3(new[] { Tyr, BE, "Baby Dragon", Reborn }, none); var t = Gy(s, 0, Tyr); var be = Put(s, 0, BE); var baby = Put(s, 0, "Baby Dragon"); Hand(s, 0, Reborn); s.D.RefreshPrompt(); s.Do(Act.Activate, Reborn);
                for (int g = 0; g < 40 && s.D.Pending is { Kind: not Ask.Main } p; g++) if (p.Player == 0) s.D.Submit(ai.Decide(s.D)); else Go1(s);
                c(t.Loc == Loc.Monster && baby.Loc == Loc.Grave && be.Loc == Loc.Monster, $"Tyrant Dragon {t.Loc}, Baby Dragon {baby.Loc}, Blue-Eyes {be.Loc}");
            }
        });
        T("Missing CPU: plays Skyscraper 2 - Hero City and revives a wall with it", c =>
        {
            const string Sky = "Skyscraper 2 - Hero City", Clay = "Elemental HERO Clayman", Elf = "Mystical Elf", Raider = "Vorse Raider";
            foreach (int level in new[] { 3, 8 }) foreach (ulong seed in new ulong[] { 1, 20 })
            {
                // Clayman (800/2000) attacked and destroyed in Attack Position: back in Defense it stops Vorse Raider
                var s = new Sc(new[] { Raider, Kuri, Kuri, Kuri, Kuri }, new[] { Clay, Sky, Elf, Elf, Elf }, classic: false, seed: seed);
                s.Do(Act.Summon, Raider); Go(s); s.EndTurn(); Go(s); s.Do(Act.Summon, Clay); Go(s); s.EndTurn(); Go(s); ToBattle(s); s.D.RefreshPrompt(); s.Do(Act.Attack, Raider, Clay); Go(s);
                for (int g = 0; g < 20 && s.D.TurnPlayer == 0; g++) if (s.Has(Ask.Main) || s.Has(Ask.Battle)) s.EndTurn(); else Go1(s);
                Go(s); var clay = s.D.Cards.First(k => k.Name == Clay); c(clay.Loc == Loc.Grave && s.SeerBlind() == null, $"destroyed by battle; the look-ahead sees this board: {s.SeerBlind()}");
                var ai = Ai.ForLevel(1, seed, level); int turn = s.D.Turn;
                for (int g = 0; g < 80 && s.D.Turn == turn && !s.D.Over && s.D.Pending is { } p; g++) if (p.Player == 1) s.D.Submit(ai.Decide(s.D)); else Go1(s);
                c(s.D.P(1).FieldZone?.Name == Sky && clay is { Loc: Loc.Monster, Defense: true }, $"level {level}/{seed}: Field Spell {s.D.P(1).FieldZone?.Name}, Clayman {clay.Loc}");
            }
        });
        T("Missing CPU: weighs Tyrant Dragon's Tribute against the other revivals", c =>
        {
            const string Fool = "Foolish Burial", Elf = "Mystical Elf", Ld = "Luster Dragon";
            foreach (bool big in new[] { true, false }) foreach (bool skull in new[] { true, false }) foreach (int level in new[] { -2, -1, 3, 8 }) foreach (ulong seed in new ulong[] { 1, 20 })
            {
                if (!skull && level < 0) continue;   // whether the card is worth playing at all is the look-ahead's call
                string second = skull ? Skull : Elf;
                var s = new Sc(new[] { Kuri, Kuri, Kuri, Kuri, Kuri }, big ? new[] { "Kaibaman", BE, Fool, Fool, Reborn, Elf, Tyr, second, Elf } : new[] { Ld, Fool, Fool, Reborn, Elf, Elf, Tyr, second, Elf }, classic: false, seed: seed);
                Go(s); s.EndTurn(); Go(s); s.Do(Act.Activate, Fool); Go(s, Tyr); s.Do(Act.Activate, Fool); Go(s, second);
                if (big) { s.Do(Act.Summon, "Kaibaman"); Go(s); s.Do(Act.Activate, "Kaibaman"); Go(s, BE); } else { s.Do(Act.Summon, Ld); Go(s); }
                if (level >= 0) c(s.SeerBlind() == null, $"the look-ahead sees this board: {s.SeerBlind()}");
                var ai = level == -2 ? new Ai(1, seed, Brain.Classic) : level == -1 ? new Ai(1, seed, Brain.Plus) : Ai.ForLevel(1, seed, level);
                int turn = s.D.Turn; for (int g = 0; g < 150 && !s.D.Over && s.D.Turn == turn && s.D.Pending is { } p; g++) if (p.Player == 1) s.D.Submit(ai.Decide(s.D)); else Go1(s);
                string at = $"{(big ? BE : Ld)} on the field{(skull ? ", Summoned Skull in the GY" : "")}, level {level}/{seed}: {string.Join(" + ", s.D.P(1).MonstersOnField.Select(m => m.Name))}, your LP {Lp(s, 0)}";
                if (big) c(s.Mon(1, BE) != null && s.Mon(1, Tyr) == null, at + " (Blue-Eyes isn't worth Tyrant Dragon)");
                if (skull) c(s.Mon(1, Skull) != null && s.Mon(1, big ? BE : Ld) != null, at + " (Summoned Skull costs nothing)");
            }
        });
    }
}
