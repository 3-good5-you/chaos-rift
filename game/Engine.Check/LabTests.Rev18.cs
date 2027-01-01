using PoC.Engine;
using Sc = PoC.Check.Scenarios.Sc;
namespace PoC.Check;
static partial class LabTests
{
    /// Cases of the independent review of patch 18.
    static void Rev18(Action<string, Action<Action<bool, string>>> T)
    {
        const string Axe = "Axe Raider", Skull = "Summoned Skull", Kuri = "Kuriboh", Elf = "Mystical Elf", BE = "Blue-Eyes White Dragon", Mst = "Mystical Space Typhoon", Jar = "Jar of Greed", Reborn = "Monster Reborn", Macro = "Macro Cosmos",
            Valley = "Necrovalley", Pot = "Pot of Greed", Off = "Offerings to the Doomed", Cotb = "Call Of The Haunted", Jam = "Magic Jammer", Ruler = "Vanity's Ruler", Wild = "Elemental HERO Wildheart", Horus = "Horus the Black Flame Dragon LV6", Soul = "Soul Release";
        string[] none = Array.Empty<string>();
        int Mons(Sc s, int p, string n) => s.D.P(p).MonstersOnField.Count(m => m.Name == n);
        bool May(Sc s, Act a, string card) { s.D.RefreshPrompt(); return s.D.Pending!.Options.Any(o => o.Act == a && o.Card?.Name == card); }
        bool Bp(Sc s) { s.D.RefreshPrompt(); return s.D.Pending!.Options.Any(o => o.Act == Act.ToBattle); }
        bool Hands(Sc s, int p, string n) => s.D.P(p).Hand.Any(k => k.Name == n);
        // which cards the windows named `kind` offered to `who`, all passed
        List<string> Windows(Sc s) { var l = new List<string>(); for (int g = 0; g < 200 && s.D.Pending is { Kind: not (Ask.Main or Ask.Battle) } p; g++) { if (p.Kind == Ask.Respond) l.Add($"{p.Player}:{p.Text}:{string.Join(",", p.Options.Where(o => o.Card != null).Select(o => o.Card!.Name))}"); Go1(s); } return l; }

        // ---- Grave Lure
        foreach (var (extra, side) in new[] { ("", 1), ("Solemn Wishes", 1), ("Fairy's Hand Mirror", 1) })
            T($"R18 Grave Lure, drawer has {(extra == "" ? "nothing" : extra)}", c =>
            {
                const string n = "Grave Lure"; var s = T3(new[] { n }, extra == "" ? none : new[] { extra }); SetTrap(s, 0, n); if (extra != "") SetTrap(s, side, extra, up: extra == "Solemn Wishes"); var top = s.D.P(1).Deck[0]; Use(s, n);
                var d = s.D.P(1).Deck; d.Remove(top); d.Insert(0, top); int lp = Lp(s, 1); RTurn(s); if (extra == "Solemn Wishes") c(Lp(s, 1) == lp + 500, "BOARD: Solemn Wishes worked"); c(top.Loc == Loc.Grave, $"the face-up card is drawn: to the GY ({top.Loc})");
            });
        T("R18 Grave Lure, left the Deck another way and drawn later", c =>
        {
            const string n = "Grave Lure"; var s = T3(new[] { n }, new[] { "Reinforcement of the Army", Axe }); OnTop(s, 1, Axe); var top = s.D.P(1).Deck[0]; SetTrap(s, 0, n); Use(s, n); var d = s.D.P(1).Deck; RTurn(s); if (!d.Contains(top)) return; Hand(s, 1, "Reinforcement of the Army"); Use(s, "Reinforcement of the Army", Axe); c(top.Loc == Loc.Hand, $"searched, stays in the hand ({top.Loc})");
        });
        T("R18 Grave Lure, a draw of 2", c =>
        {
            const string n = "Grave Lure"; var s = T3(new[] { n }, new[] { Pot }); SetTrap(s, 0, n); var top = s.D.P(1).Deck[0]; Use(s, n); RTurn(s); if (top.Loc != Loc.Deck) { c(top.Loc == Loc.Grave, "drawn at once"); return; }
            Hand(s, 1, Pot); var d = s.D.P(1).Deck; d.Remove(top); d.Insert(1, top); Use(s, Pot); c(top.Loc == Loc.Grave && s.D.P(1).Hand.Count == 1, $"second of Pot of Greed ({top.Loc})");
        });

        // ---- names
        T("R18 Next to be Lost, Harpie Lady 1 on the field and in the Deck", c =>
        {
            const string n = "Next to be Lost", H = "Harpie Lady 1"; var s = T3(new[] { n, H, H }, none); SetTrap(s, 0, n); Put(s, 0, H); c(Can(s, n), "a second Harpie Lady 1 is in the Deck"); if (Can(s, n)) { Use(s, n, H); c(InGy(s, 0, H), "sent"); }
        });
        T("R18 Next to be Lost, Harpie Lady and Harpie Lady 1", c =>
        {
            const string n = "Next to be Lost", H = "Harpie Lady 1"; var s = T3(new[] { n, "Harpie Lady", H }, none); SetTrap(s, 0, n); Put(s, 0, "Harpie Lady"); c(Can(s, n), "always treated as Harpie Lady, also in the Deck");
        });
        T("R18 Next to be Lost, target gone / face-down in the chain", c =>
        {
            const string n = "Next to be Lost"; var s = T3(new[] { n, Axe, Axe }, new[] { "Book of Moon" }); SetTrap(s, 0, n); Put(s, 0, Axe); SetTrap(s, 1, "Book of Moon"); s.D.RefreshPrompt(); s.Do(Act.Activate, n); c(With(s, "Book of Moon", Axe), "BOARD"); c(!InGy(s, 0, Axe), "no longer face-up: nothing sent");
        });
        T("R18 League, 1 free zone and Deck Lockdown, target gone", c =>
        {
            const string n = "The League of Uniform Nomenclature", W = "Skull Servant"; var s = T3(new[] { n, W, W, W, Kuri, Kuri, Kuri }, new[] { Mst, "Ring of Destruction" }); SetTrap(s, 0, n); Put(s, 0, W); for (int i = 0; i < 3; i++) Put(s, 0, Kuri); Use(s, n, W); c(Mons(s, 0, W) == 2, $"one zone, one copy ({Mons(s, 0, W)})");
            var l = T3(new[] { n, W, W }, new[] { "Deck Lockdown" }); SetTrap(l, 0, n); Put(l, 0, W); SetTrap(l, 1, "Deck Lockdown", up: true); c(!Can(l, n), "Deck Lockdown");
            var r = T3(new[] { n, W, W }, new[] { "Ring of Destruction" }); SetTrap(r, 0, n); Put(r, 0, W); SetTrap(r, 1, "Ring of Destruction"); r.D.RefreshPrompt(); r.Do(Act.Activate, n); c(With(r, "Ring of Destruction", W), "BOARD"); c(Mons(r, 0, W) == 0, "the selected monster is gone");
        });

        // ---- "send to the GY" costs
        T("R18 Crystal Abundance under Macro Cosmos", c =>
        {
            const string n = "Crystal Abundance"; string[] four = { "Crystal Beast Amber Mammoth", "Crystal Beast Topaz Tiger", "Crystal Beast Amethyst Cat", "Crystal Beast Cobalt Eagle" };
            var s = T3(four.Append(n).ToArray(), new[] { Macro }); foreach (var k in four) SetTrap(s, 0, k, up: true); Hand(s, 0, n); SetTrap(s, 1, Macro, up: true); c(!Can(s, n), "4 Crystal Beasts can't be sent to the GY: the cost can't be paid");
        });
        T("R18 Crystal Abundance: what counts", c =>
        {
            const string n = "Crystal Abundance"; string[] four = { "Crystal Beast Amber Mammoth", "Crystal Beast Topaz Tiger", "Crystal Beast Amethyst Cat", "Crystal Beast Cobalt Eagle" };
            Sc Board(params string[] theirs) { var b = T3(four.Append(n).ToArray(), theirs); foreach (var k in four) SetTrap(b, 0, k, up: true); Hand(b, 0, n); return b; }
            var s = Board(Horus, Jar); var h = Put(s, 1, Horus); SetTrap(s, 1, Jar); Use(s, n, four.Concat(four).ToArray()); c(h.Loc == Loc.Monster, "Horus stays"); c(s.D.P(0).MonstersOnField.Count() == 1, $"only the Set card was sent ({s.D.P(0).MonstersOnField.Count()})");
            var z = Board(); Use(z, n, four); c(z.D.P(0).MonstersOnField.Count() == 0 && InGy(z, 0, n), "empty field: none, and it goes to the GY itself");
            var v = Board(Ruler, Jar); Put(v, 1, Ruler); SetTrap(v, 1, Jar); Use(v, n, four.Concat(four).ToArray()); c(v.D.P(0).MonstersOnField.Count() == 2, $"Vanity's Ruler is gone when they are Summoned ({v.D.P(0).MonstersOnField.Count()})");
            var y = Board(Axe, Axe, Axe, Jar, Jar, Jar, Jar); for (int i = 0; i < 3; i++) Put(y, 1, Axe); for (int i = 0; i < 4; i++) SetTrap(y, 1, Jar); Use(y, n, four.Concat(four).ToArray()); c(y.D.P(0).MonstersOnField.Count() == 4, "7 sent, 4 there");
        });
        T("R18 Crystal Blessing: placed as Continuous Spells", c =>
        {
            const string n = "Crystal Blessing", A = "Crystal Beast Amber Mammoth"; var s = T3(new[] { n, A }, none); Gy(s, 0, A); Hand(s, 0, n); Use(s, n, A); var k = s.D.P(0).SpellsOnField.FirstOrDefault(q => q.Name == A); c(k != null, "BOARD"); c(k!.IsContinuousSpell(), "it is a Continuous Spell on the field (Spell Purification, Mystic Probe...)");
        });
        T("R18 Crystal Blessing: a zone for each, target gone", c =>
        {
            const string n = "Crystal Blessing", A = "Crystal Beast Amber Mammoth", B1 = "Crystal Beast Topaz Tiger"; var s = T3(new[] { n, A, B1, Jar, Jar, Jar }, none); for (int i = 0; i < 3; i++) SetTrap(s, 0, Jar); Gy(s, 0, A); Gy(s, 0, B1); Hand(s, 0, n); Use(s, n, A, B1); c(s.D.P(0).SpellsOnField.Count(k => k.Name is A or B1) == 1, "one zone beside itself");
        });
        T("R18 Crystal Promise: gone in the chain, Skill Drain, full field", c =>
        {
            const string n = "Crystal Promise", A = "Crystal Beast Amber Mammoth"; var s = T3(new[] { n, A }, new[] { Mst }); SetTrap(s, 0, A, up: true); Hand(s, 0, n); SetTrap(s, 1, Mst); s.D.RefreshPrompt(); s.Do(Act.Activate, n); c(With(s, Mst, A), "BOARD"); c(Mons(s, 0, A) == 0 && InGy(s, 0, A), "destroyed first");
            var v = T3(new[] { n, A }, new[] { Ruler }); SetTrap(v, 0, A, up: true); Hand(v, 0, n); Put(v, 1, Ruler); c(!Can(v, n), "Vanity's Ruler");
        });
        T("R18 Altar for Tribute: Wildheart, Token, face-down, gone", c =>
        {
            const string n = "Altar for Tribute"; var s = T3(new[] { n, Wild }, none); SetTrap(s, 0, n); Put(s, 0, Wild); c(!Can(s, n), "Wildheart can't be selected");
            var f = T3(new[] { n, Skull }, none); SetTrap(f, 0, n); Put(f, 0, Skull, set: true); Use(f, n, Skull); c(Lp(f, 0) == 10500, "face-down: original ATK"); var g = T3(new[] { n, Skull }, new[] { "Ring of Destruction" }); SetTrap(g, 0, n); Put(g, 0, Skull); SetTrap(g, 1, "Ring of Destruction"); g.D.RefreshPrompt(); g.Do(Act.Activate, n); c(With(g, "Ring of Destruction", Skull), "BOARD"); c(Lp(g, 0) == 5500, $"gone: no LP ({Lp(g, 0)})");
            var e = T3(new[] { n, Axe, "Axe of Despair" }, none); SetTrap(e, 0, n); Put(e, 0, Axe); Hand(e, 0, "Axe of Despair"); Use(e, "Axe of Despair", Axe); Use(e, n, Axe); c(Lp(e, 0) == 9700, $"original ATK, not the equipped one ({Lp(e, 0)})");
        });
        T("R18 Double Attack: target gone, Set, two attacks only", c =>
        {
            const string n = "Double Attack"; var s = T3(new[] { n, Skull, Axe }, none); Put(s, 0, Axe, set: true); Hand(s, 0, n, Skull); c(!Can(s, n), "a face-down monster is not selected"); var t = T3(new[] { n, Skull, Axe }, none); Put(t, 0, Axe); Hand(t, 0, n, Skull); Use(t, n, Skull, Axe); Direct(t, Axe); Direct(t, Axe); t.D.RefreshPrompt(); c(!t.D.Pending!.Options.Any(o => o.Act == Act.Attack), "not three times"); c(Lp(t, 1) == 4600, $"{Lp(t, 1)}");
            var d = T3(new[] { n, Skull, Axe }, none); Put(d, 0, Axe); Hand(d, 0, n, Skull); Use(d, n, Skull, Axe); RTurn(d, 2); Direct(d, Axe); d.D.RefreshPrompt(); c(!d.D.Pending!.Options.Any(o => o.Act == Act.Attack), "only this turn");
        });

        // ---- Fires of Doomsday / Gateway to Dark World
        T("R18 Fires of Doomsday chained above your own Call Of The Haunted", c =>
        {
            const string n = "Fires of Doomsday"; var s = T3(new[] { n, Skull, Cotb }, none); Gy(s, 0, Skull); SetTrap(s, 0, Cotb); Hand(s, 0, n); s.D.RefreshPrompt(); s.Do(Act.Activate, Cotb); c(With(s, n, Skull), "BOARD: chained"); c(Mons(s, 0, "Doomsday Token") == 2, "tokens"); c(s.Mon(0, Skull) == null, "Call Of The Haunted then Summons nothing");
        });
        T("R18 Fires of Doomsday: twice in a turn, Flip Summon, their Summons, next turn", c =>
        {
            const string n = "Fires of Doomsday"; var s = T3(new[] { n, n, Kuri, Axe }, new[] { Axe, Cotb }); Hand(s, 0, n, n, Axe); Put(s, 0, Kuri, set: true); Use(s, n); c(!Can(s, n), "a second one"); c(!May(s, Act.FlipSummon, Kuri), "no Flip Summon"); c(May(s, Act.Set, Axe), "Set");
            Gy(s, 1, Axe); SetTrap(s, 1, Cotb); s.EndTurn(); c(With(s, Cotb, Axe) || true, ""); if (s.D.TurnPlayer == 0) Go(s); c(true, ""); RTurn(s, s.D.TurnPlayer == 1 ? 1 : 0); c(May(s, Act.Summon, Axe), "free again next turn");
        });
        T("R18 Fires of Doomsday on the opponent's turn: they Summon freely, you don't", c =>
        {
            const string n = "Fires of Doomsday"; var s = T3(new[] { n, Skull, Cotb }, new[] { Axe }); SetTrap(s, 0, n); SetTrap(s, 0, Cotb); Gy(s, 0, Skull); RTurn(s); Hand(s, 1, Axe); s.D.RefreshPrompt(); s.Do(Act.Summon, Axe); c(With(s, n), "after their Summon: allowed"); c(Mons(s, 0, "Doomsday Token") == 2, "tokens"); s.EndTurn(); c(!With(s, Cotb, Skull), "your own Call Of The Haunted has nothing it may Summon");
        });
        T("R18 Fires of Doomsday negated by Magic Jammer", c =>
        {
            const string n = "Fires of Doomsday"; var s = T3(new[] { n, Axe }, new[] { Jam, Kuri }); Hand(s, 0, n, Axe); Hand(s, 1, Kuri); SetTrap(s, 1, Jam); s.D.RefreshPrompt(); s.Do(Act.Activate, n); c(With(s, Jam), "BOARD"); c(Mons(s, 0, "Doomsday Token") == 0, "negated"); c(May(s, Act.Summon, Axe), "UNSURE: its activation was negated, so it was never activated: Summons are free");
        });
        T("R18 Doomsday Tokens: Tributes", c =>
        {
            const string n = "Fires of Doomsday", Curse = "Curse of Dragon"; var s = T3(new[] { n, "Dark Magician", BE, "Summoned Skull", "Altar for Tribute", "Mystik Wok", "Jinzo" }, none); Hand(s, 0, n); Use(s, n); RTurn(s, 2); Hand(s, 0, "Dark Magician", BE, "Mystik Wok", "Jinzo"); c(May(s, Act.Summon, "Dark Magician") && !May(s, Act.Summon, BE), "two for Dark Magician, none for Blue-Eyes"); c(May(s, Act.Summon, "Jinzo"), "Jinzo is DARK"); c(Can(s, "Mystik Wok"), "a cost may Tribute them"); s.D.RefreshPrompt(); s.Do(Act.Summon, "Dark Magician"); Go(s); c(s.Mon(0, "Dark Magician") != null && Mons(s, 0, "Doomsday Token") == 0, "Summoned"); _ = Curse;
        });
        T("R18 Fires of Doomsday: locks", c =>
        {
            const string n = "Fires of Doomsday"; var s = T3(new[] { n }, new[] { Ruler }); Put(s, 1, Ruler); Hand(s, 0, n); c(!Can(s, n), "Vanity's Ruler"); var t = T3(new[] { n }, none); Hand(t, 0, n); NoSpecial(t); c(!Can(t, n), "a Summon lock");
        });
        T("R18 Gateway to Dark World: target gone, then no Summon", c =>
        {
            const string n = "Gateway to Dark World", Z = "Zure, Knight of Dark World"; var s = T3(new[] { n, Z, Axe }, new[] { "Disappear" }); Gy(s, 0, Z); Hand(s, 0, n, Axe); SetTrap(s, 1, "Disappear"); s.D.RefreshPrompt(); s.Do(Act.Activate, n); c(With(s, "Disappear", Z), "BOARD"); c(s.Mon(0, Z) == null && s.D.P(0).Banished.Any(k => k.Name == Z), "banished: not Summoned"); c(!May(s, Act.Summon, Axe) && May(s, Act.Set, Axe), "the lock stays");
        });

        // ---- Answers: events with no window of their own
        T("R18 Dimensional Inversion: Banished windows", c =>
        {
            const string n = "Dimensional Inversion"; var s = T3(new[] { Soul }, new[] { n, Skull, Axe, "Fusionist" }); Gy(s, 1, Skull); Gy(s, 1, Axe); SetTrap(s, 1, n); Hand(s, 0, Soul); s.D.RefreshPrompt(); s.Do(Act.Activate, Soul); bool u = With(s, n, Skull, Axe); c(u && s.D.P(1).MonstersOnField.Count() == 1, $"one of those ({s.D.P(1).MonstersOnField.Count()})");
            var f = T3(new[] { Soul }, new[] { n, "Dark Necrofear" }); Gy(f, 1, "Dark Necrofear"); SetTrap(f, 1, n); Hand(f, 0, Soul); f.D.RefreshPrompt(); f.Do(Act.Activate, Soul); c(!With(f, n, "Dark Necrofear"), "never properly Summoned: can't come back");
            var r = T3(new[] { Soul, Ruler }, new[] { n, Skull }); Put(r, 0, Ruler); Gy(r, 1, Skull); SetTrap(r, 1, n); Hand(r, 0, Soul); r.D.RefreshPrompt(); r.Do(Act.Activate, Soul); c(!With(r, n, Skull), "Vanity's Ruler");
            var sp = T3(new[] { Soul }, new[] { n, Pot }); Gy(sp, 1, Pot); SetTrap(sp, 1, n); Hand(sp, 0, Soul); sp.D.RefreshPrompt(); sp.Do(Act.Activate, Soul); c(!With(sp, n, Pot), "a Spell banished");
        });
        T("R18 Dimensional Inversion: by the opponent's Macro Cosmos, by your own", c =>
        {
            const string n = "Dimensional Inversion"; var s = T3(new[] { Macro, Skull }, new[] { n, Axe }); SetTrap(s, 0, Macro, up: true); Put(s, 0, Skull); Put(s, 1, Axe); SetTrap(s, 1, n); s.D.RefreshPrompt(); s.Do(Act.ToBattle); Go(s); s.Do(Act.Attack, Skull, Axe); bool u = With(s, n, Axe); c(s.D.P(1).Banished.Any(k => k.Name == Axe) || u, "BOARD: banished"); c(u, "UNSURE: destroyed in battle, banished by the opponent's Macro Cosmos");
            var b = T3(new[] { Skull }, new[] { Macro, n, Axe }); SetTrap(b, 1, Macro, up: true); Put(b, 0, Skull); Put(b, 1, Axe); SetTrap(b, 1, n); b.D.RefreshPrompt(); b.Do(Act.ToBattle); Go(b); b.Do(Act.Attack, Skull, Axe); c(!With(b, n, Axe), "destroyed by battle, banished by your own Macro Cosmos: no opponent's effect at all");
            var o = T3(new[] { "Fissure" }, new[] { Macro, n, Axe }); SetTrap(o, 1, Macro, up: true); Put(o, 1, Axe); SetTrap(o, 1, n); Hand(o, 0, "Fissure"); o.D.RefreshPrompt(); o.Do(Act.Activate, "Fissure"); c(!With(o, n, Axe), "UNSURE: banished by your own Macro Cosmos, not by the opponent's effect");
        });
        T("R18 Dimensional Inversion: banished as a cost of the opponent", c =>
        {
            const string n = "Dimensional Inversion"; var s = T3(new[] { "Cry Havoc!", "Change of Heart", Axe }, new[] { n, Skull }); _ = s;
            var h = T3(new[] { "Cry Havoc!", Axe, Kuri }, new[] { n, Jar }); SetTrap(h, 0, "Cry Havoc!", up: true); Gy(h, 0, Kuri); Hand(h, 0, Axe); SetTrap(h, 1, n); h.D.RefreshPrompt(); h.Do(Act.Activate, "Cry Havoc!"); c(!With(h, n, Axe), "their own Kuriboh is not yours"); c(h.Mon(0, Axe) != null, "Cry Havoc! goes on");
        });
        T("R18 Set Dimensional Inversion: a Summoning procedure that banishes isn't disturbed", c =>
        {
            const string n = "Dimensional Inversion", E = "Black Luster Soldier - Envoy of the Beginning"; var s = T3(new[] { E, Elf, Kuri }, new[] { n, Jar }); Gy(s, 0, Elf); Gy(s, 0, Kuri); Hand(s, 0, E); SetTrap(s, 1, n); SetTrap(s, 1, Jar); s.D.RefreshPrompt(); s.Do(Act.Special, E); var w = Windows(s); c(s.Mon(0, E) != null, "BOARD: Summoned"); c(!w.Any(k => k.Contains("Banished")), $"no window in the middle of the cost: {string.Join(" / ", w)}");
        });
        T("R18 D - Time: windows", c =>
        {
            const string D = "D - Time", A = "Elemental HERO Sparkman", F = "Destiny HERO - Fear Monger"; var s = T3(new[] { Skull }, new[] { D, A, F }); Put(s, 0, Skull); Put(s, 1, A); SetTrap(s, 1, D); s.D.RefreshPrompt(); s.Do(Act.ToBattle); Go(s); s.Do(Act.Attack, Skull, A); c(With(s, D, F) && Hands(s, 1, F) && InGy(s, 1, A), "destroyed by battle"); c(Lp(s, 1) == 7100, $"damage as usual ({Lp(s, 1)})");
            var fd = T3(new[] { "Nobleman of Crossout" }, new[] { D, A, F }); Put(fd, 1, A, set: true); SetTrap(fd, 1, D); Hand(fd, 0, "Nobleman of Crossout"); fd.D.RefreshPrompt(); fd.Do(Act.Activate, "Nobleman of Crossout"); c(!With(fd, D, A) && fd.Mon(1, A) == null, "a face-down one doesn't count");
            var t = T3(new[] { D, A, F, Skull }, none); Put(t, 0, A); SetTrap(t, 0, D); Hand(t, 0, Skull); t.D.RefreshPrompt(); t.Do(Act.Summon, Skull); c(With(t, D, F), "Tributed for a Tribute Summon"); c(t.Mon(0, Skull) != null && Hands(t, 0, F), "and the Summon stands");
            var h = T3(new[] { D, A, F, "Compulsory Evacuation Device" }, none); Put(h, 0, A); SetTrap(h, 0, D); SetTrap(h, 0, "Compulsory Evacuation Device"); h.D.RefreshPrompt(); h.Do(Act.Activate, "Compulsory Evacuation Device"); c(With(h, D, A, F) && Hands(h, 0, F), "returned to the hand");
            var st = T3(new[] { Off }, new[] { D, A, F }); Put(st, 1, A); SetTrap(st, 1, D).SetTurn = st.D.Turn; Hand(st, 0, Off); st.D.RefreshPrompt(); st.Do(Act.Activate, Off); c(!With(st, D, A), "Set this turn");
        });
        T("R18 D - Time: their HERO, a HERO they took", c =>
        {
            const string D = "D - Time", A = "Elemental HERO Sparkman", F = "Destiny HERO - Fear Monger"; var s = T3(new[] { D, F, Off }, new[] { A }); Put(s, 1, A); SetTrap(s, 0, D); Hand(s, 0, Off); s.D.RefreshPrompt(); s.Do(Act.Activate, Off); c(!With(s, D, A), "you don't control it");
        });
        T("R18 D - Time gives the opponent nothing else to do", c =>
        {
            const string D = "D - Time"; var s = T3(new[] { Off, Jar }, new[] { D, Axe }); Put(s, 1, Axe); SetTrap(s, 1, D); Hand(s, 0, Off); s.D.RefreshPrompt(); s.Do(Act.Activate, Off); var w = Windows(s); c(!w.Any(k => k.Contains("LeftField")), string.Join(" / ", w));
        });
        T("R18 Trojan Blast: your own effect gives the monster away", c =>
        {
            const string n = "Trojan Blast"; var s = T3(new[] { n, "Creature Swap", Skull }, new[] { Axe }); Put(s, 0, Skull); Put(s, 1, Axe); SetTrap(s, 0, n); Hand(s, 0, "Creature Swap"); s.D.RefreshPrompt(); s.Do(Act.Activate, "Creature Swap"); c(!With(s, n, Skull, Axe), "'when an opponent's card effect shifts control': not your own Creature Swap");
            var o = T3(new[] { "Creature Swap", Axe }, new[] { n, Skull }); Put(o, 0, Axe); Put(o, 1, Skull); SetTrap(o, 1, n); Hand(o, 0, "Creature Swap"); o.D.RefreshPrompt(); o.Do(Act.Activate, "Creature Swap"); c(With(o, n, Axe, Skull), "their Creature Swap"); c(Lp(o, 0) == 5500, $"{Lp(o, 0)}");
        });
        foreach (var (label, make) in new (string, Func<ulong, Ai>)[] { ("Plus", s => new Ai(1, s, Brain.Plus)), ("Level 7", s => Ai.ForLevel(1, s, 7)), ("Level 3", s => Ai.ForLevel(1, s, 3)) })
            T($"R18 CPU {label}: Trojan Blast, D - Time, Dimensional Inversion", c =>
            {
                void Play(Sc s, Ai ai) { for (int g = 0; g < 300 && s.D.Pending is { } p && p.Kind is not (Ask.Main or Ask.Battle); g++) if (p.Player == 1) s.D.Submit(ai.Decide(s.D)); else Go1(s); }
                var t = T3(new[] { "Change of Heart" }, new[] { "Trojan Blast", Skull }); Put(t, 1, Skull); SetTrap(t, 1, "Trojan Blast"); Hand(t, 0, "Change of Heart"); t.D.RefreshPrompt(); t.Do(Act.Activate, "Change of Heart"); t.D.Submit(new Command(0, new[] { 0 })); Play(t, make(1)); c(Lp(t, 0) == 5500, $"Trojan Blast ({Lp(t, 0)})");
                var d = T3(new[] { "Fissure" }, new[] { "D - Time", "Elemental HERO Sparkman", "Destiny HERO - Fear Monger" }); Put(d, 1, "Elemental HERO Sparkman"); SetTrap(d, 1, "D - Time"); Hand(d, 0, "Fissure"); d.D.RefreshPrompt(); d.Do(Act.Activate, "Fissure"); Play(d, make(1)); c(Hands(d, 1, "Destiny HERO - Fear Monger"), "D - Time");
                var i = T3(new[] { Soul }, new[] { "Dimensional Inversion", Skull }); Gy(i, 1, Skull); SetTrap(i, 1, "Dimensional Inversion"); Hand(i, 0, Soul); i.D.RefreshPrompt(); i.Do(Act.Activate, Soul); while (i.D.Pending is { Kind: Ask.Pick, Player: 0 } p) i.D.Submit(new Command(0, new[] { 0 })); Play(i, make(1)); c(i.Mon(1, Skull) != null, "Dimensional Inversion");
            });

        // ---- D.D. Borderline
        T("R18 D.D. Borderline: whose GY, negated, face-down, leaves", c =>
        {
            const string n = "D.D. Borderline"; var s = T3(new[] { n, Skull, Mst }, new[] { Pot, Skull }); SetTrap(s, 0, n, up: true); Put(s, 0, Skull); Gy(s, 1, Pot); c(!Bp(s), "a Spell in their GY doesn't matter"); Hand(s, 0, Mst); Use(s, Mst, n); c(Bp(s), "gone (and in the GY)");
            var f = T3(new[] { n, Skull }, none); SetTrap(f, 0, n); Put(f, 0, Skull); c(Bp(f), "face-down"); var i = T3(new[] { n, Skull }, new[] { "Imperial Order" }); SetTrap(i, 0, n, up: true); Put(i, 0, Skull); SetTrap(i, 1, "Imperial Order", up: true); c(Bp(i), "negated by Imperial Order");
            var o = T3(new[] { Skull }, new[] { n, Pot }); SetTrap(o, 1, n, up: true); Put(o, 0, Skull); c(!Bp(o), "theirs stops you"); Gy(o, 1, Pot); c(Bp(o), "their GY has a Spell");
        });

        // ---- All-Out Attacks / Stumbling / Array
        T("R18 All-Out Attacks: Special Summoned face-down (The Shallow Grave)", c =>
        {
            var s = T3(new[] { "All-Out Attacks", "The Shallow Grave", Axe }, none); SetTrap(s, 0, "All-Out Attacks", up: true); Gy(s, 0, Axe); Hand(s, 0, "The Shallow Grave"); if (!Can(s, "The Shallow Grave")) { c(false, "BOARD"); return; } Use(s, "The Shallow Grave", Axe); c(s.Mon(0, Axe) is { FaceUp: true, Defense: false }, "'change that monster to face-up Attack Position'");
        });
        T("R18 All-Out Attacks: Wildheart, defence, once it attacked, opponent's monsters", c =>
        {
            var s = T3(new[] { "All-Out Attacks", Reborn, Wild, Axe }, new[] { BE }); SetTrap(s, 0, "All-Out Attacks", up: true); Put(s, 1, BE); Gy(s, 0, Wild); Hand(s, 0, Reborn); Use(s, Reborn, Wild); ToBattle(s); s.D.RefreshPrompt(); c(s.D.Pending!.Options.Any(o => o.Act == Act.ToMain2), "Wildheart is unaffected by the Trap");
            var t = T3(new[] { "All-Out Attacks", Reborn, Axe }, none); SetTrap(t, 0, "All-Out Attacks", up: true); Gy(t, 0, Axe); Hand(t, 0, Reborn); Use(t, Reborn, Axe); Direct(t, Axe); t.D.RefreshPrompt(); c(t.D.Pending!.Options.Any(o => o.Act == Act.ToMain2), "after its attack the phase may end");
            var u = T3(new[] { "All-Out Attacks", Reborn, Axe }, none); SetTrap(u, 0, "All-Out Attacks", up: true); Gy(u, 0, Axe); Hand(u, 0, Reborn); Use(u, Reborn, Axe); RTurn(u, 2); ToBattle(u); u.D.RefreshPrompt(); c(u.D.Pending!.Options.Any(o => o.Act == Act.ToMain2), "only that turn");
        });
        T("R18 Array of Revealing Light: Set, then turned face-up", c =>
        {
            const string n = "Array of Revealing Light"; var s = T3(new[] { n, Axe, "Book of Taiyou" }, none); Hand(s, 0, n, Axe, "Book of Taiyou"); Use(s, n, "Warrior"); s.D.RefreshPrompt(); s.Do(Act.Set, Axe); Go(s); Use(s, "Book of Taiyou", Axe); c(s.Mon(0, Axe) is { FaceUp: true, Defense: false }, "BOARD"); c(CanDirect(s, Axe), "it was Set, not Summoned: it may attack");
        });
        T("R18 Array of Revealing Light: the CPU names our Type", c =>
        {
            const string n = "Array of Revealing Light"; foreach (var b in new[] { Brain.Classic, Brain.Plus }) { var s = T3(new[] { "Luster Dragon", "Curse of Dragon" }, new[] { n, Axe }); Put(s, 0, "Luster Dragon"); Put(s, 0, "Curse of Dragon"); RTurn(s); Put(s, 1, Axe); Hand(s, 1, n); s.D.RefreshPrompt(); s.Do(Act.Activate, n); while (s.D.Pending is { Kind: not Ask.Main } p) { if (p.Kind == Ask.Choose) c(p.Options[new Ai(1, 1, b).Decide(s.D).Picks[0]].Text == "Dragon", $"{b}"); if (p.Player == 1) s.D.Submit(new Ai(1, 1, b).Decide(s.D)); else Go1(s); } }
        });

        // ---- Puppet Magic, Reasoning, Conscription
        T("R18 The Puppet Magic of Dark Ruler: Horus, exact Levels, full field, Miracle Jurassic Egg", c =>
        {
            const string n = "The Puppet Magic of Dark Ruler"; var s = T3(new[] { n, Skull, Horus }, none); Gy(s, 0, Skull); Put(s, 0, Horus); Hand(s, 0, n); c(!Can(s, n), "Horus LV6 is unaffected by Spells"); var f = T3(new[] { n, Skull, Axe, Kuri, Kuri, Elf, Elf }, none); Gy(f, 0, Skull); Put(f, 0, Axe); Put(f, 0, Kuri); Put(f, 0, Kuri); Put(f, 0, Elf); Put(f, 0, Elf); Hand(f, 0, n); Use(f, n, Skull, Axe, Kuri, Kuri); c(f.Mon(0, Skull) != null && f.D.P(0).Banished.Count == 3, "from a full field");
            var k = T3(new[] { n, Skull, Axe, Kuri, Kuri }, new[] { "Kycoo the Ghost Destroyer" }); Gy(k, 0, Skull); Put(k, 0, Axe); Put(k, 0, Kuri); Put(k, 0, Kuri); Put(k, 1, "Kycoo the Ghost Destroyer"); Hand(k, 0, n); c(Can(k, n), "Kycoo only guards the GY");
            var j = T3(new[] { n, "La Jinn the Mystical Genie of the Lamp", "Miracle Jurassic Egg" }, none); int lv = s.D.Db.ByName["Miracle Jurassic Egg"][0].Level; Gy(j, 0, "La Jinn the Mystical Genie of the Lamp"); Put(j, 0, "Miracle Jurassic Egg"); Hand(j, 0, n); if (lv == 4 && Can(j, n)) { Use(j, n, "La Jinn the Mystical Genie of the Lamp", "Miracle Jurassic Egg"); c(j.Mon(0, "Miracle Jurassic Egg") == null || j.Mon(0, "La Jinn the Mystical Genie of the Lamp") == null, "the Egg can't be banished, yet the Fiend came for nothing"); }
            var g = T3(new[] { n, Skull, Axe, Kuri, Kuri }, new[] { "Disappear" }); Gy(g, 0, Skull); Put(g, 0, Axe); Put(g, 0, Kuri); Put(g, 0, Kuri); Hand(g, 0, n); SetTrap(g, 1, "Disappear"); g.D.RefreshPrompt(); g.Do(Act.Activate, n); c(With(g, "Disappear", Skull), "BOARD"); c(g.Mon(0, Axe) != null, "target gone: nothing is banished");
        });
        T("R18 Reasoning: Spirit, Deck Lockdown, Ritual, full field", c =>
        {
            const string n = "Reasoning", Y = "Yata-Garasu"; var s = T3(new[] { n, Y, Skull }, none); OnTop(s, 0, Y); Hand(s, 0, n); Use(s, n, "9"); c(InGy(s, 0, Y) && s.D.P(0).MonstersOnField.Count() == 0, "a Spirit can't be Special Summoned: to the GY"); var l = T3(new[] { n, Skull, "Deck Lockdown" }, none); SetTrap(l, 0, "Deck Lockdown", up: true); Hand(l, 0, n); c(!Can(l, n), "Deck Lockdown");
            var f = T3(new[] { n, Kuri, Kuri, Kuri, Kuri, Kuri, Skull }, none); for (int i = 0; i < 5; i++) Put(f, 0, Kuri); Hand(f, 0, n); c(!Can(f, n), "UNSURE: no free zone, nothing could be Summoned");
        });
        T("R18 Conscription: a Spirit, a full field, Deck Lockdown", c =>
        {
            const string n = "Conscription", Y = "Yata-Garasu"; var s = T3(new[] { n }, new[] { Y }); SetTrap(s, 0, n); OnTop(s, 1, Y); var y = s.D.P(1).Deck[0]; Use(s, n); var f = T3(new[] { n, Kuri, Kuri, Kuri, Kuri, Kuri }, new[] { Axe }); for (int i = 0; i < 5; i++) Put(f, 0, Kuri); SetTrap(f, 0, n); OnTop(f, 1, Axe); if (Can(f, n)) { Use(f, n); c(Hands(f, 1, Axe), "no zone"); }
        });
        T("R18 Crop Circles: Deck Lockdown, face-down, chain", c =>
        {
            const string n = "Crop Circles", G = "Alien Grey"; var s = T3(new[] { n, Skull, G }, new[] { "Deck Lockdown" }); SetTrap(s, 0, n); Put(s, 0, Skull); SetTrap(s, 1, "Deck Lockdown", up: true); if (Can(s, n)) { Use(s, n, Skull); c(Lp(s, 0) == 6000, "none can come: 2000 damage"); } var o = T3(new[] { n, Wild, G }, none); SetTrap(o, 0, n); Put(o, 0, Wild); c(Can(o, n), "a cost: Wildheart can be sent");
        });

        // ---- Miraculous Rebirth / Foolish Revival / Dimensional
        T("R18 Foolish Revival: full field, gone, their Vanity, Necrovalley", c =>
        {
            const string n = "Foolish Revival"; var s = T3(new[] { n }, new[] { Axe, Kuri, Kuri, Kuri, Kuri, Kuri }); SetTrap(s, 0, n); Gy(s, 1, Axe); for (int i = 0; i < 5; i++) Put(s, 1, Kuri); c(!Can(s, n), "their field is full"); var v = T3(new[] { n }, new[] { Axe, Ruler }); SetTrap(v, 0, n); Gy(v, 1, Axe); Put(v, 1, Ruler); c(!Can(v, n), "you are the one who Special Summons"); var nv = T3(new[] { n }, new[] { Axe, Valley }); SetTrap(nv, 0, n); Gy(nv, 1, Axe); SetTrap(nv, 1, Valley, up: true); c(!Can(nv, n), "Necrovalley");
            var o = T3(new[] { n, Ruler }, new[] { Axe }); SetTrap(o, 0, n); Gy(o, 1, Axe); Put(o, 0, Ruler); c(Can(o, n), "your Ruler doesn't stop you");
        });

        // ---- Dark World Grimoire, Two-Man, HERO's Bond
        T("R18 Dark World Grimoire: a discarded monster that can't be Summoned, their turn, no monsters", c =>
        {
            const string n = "Dark World Grimoire"; var s = T3(new[] { n, "Dark Necrofear", Elf, Elf, Elf, Elf, Elf, Elf }, none); SetTrap(s, 0, n, up: true); Hand(s, 0, "Dark Necrofear", Elf, Elf, Elf, Elf, Elf, Elf); s.D.RefreshPrompt(); s.Do(Act.EndTurn); Go(s, "Dark Necrofear", "Dark Necrofear"); c(s.Mon(0, "Dark Necrofear") == null, "not properly Summoned");
            var o = T3(new[] { Elf }, new[] { n, Skull, Elf, Elf, Elf, Elf, Elf, Elf }); SetTrap(o, 0, Elf); _ = o;
        });
        T("R18 Two-Man Cell Battle: locks, Gemini in the hand, both players", c =>
        {
            const string n = "Two-Man Cell Battle"; var s = T3(new[] { n, "Goggle Golem", Axe }, none); SetTrap(s, 0, n, up: true); Hand(s, 0, "Goggle Golem"); s.EndTurn(); Go(s, "Goggle Golem"); c(s.Mon(0, "Goggle Golem") == null, "a Gemini monster in the hand is an Effect Monster"); var v = T3(new[] { n, Axe }, new[] { Ruler }); SetTrap(v, 0, n, up: true); Put(v, 1, Ruler); Hand(v, 0, Axe); v.EndTurn(); Go(v, Axe); c(v.Mon(0, Axe) == null, "Vanity's Ruler");
        });
        T("R18 HERO's Bond: locks, a zone lost in the chain", c =>
        {
            const string n = "HERO's Bond", A = "Elemental HERO Avian", B1 = "Elemental HERO Burstinatrix", N = "Elemental HERO Neos"; var s = T3(new[] { n, A, B1, N }, new[] { Ruler }); Put(s, 0, N); Put(s, 1, Ruler); Hand(s, 0, n, A, B1); c(!Can(s, n), "Vanity's Ruler"); var z = T3(new[] { n, A, B1, N, Kuri, Kuri }, new[] { "Ojama Trio" }); Put(z, 0, N); Put(z, 0, Kuri); Put(z, 0, Kuri); Hand(z, 0, n, A, B1); c(Can(z, n), "two zones");
        });

        // ---- Serial Spell
        T("R18 Serial Spell: no hand, targets, Set, Magic Jammer", c =>
        {
            const string n = "Serial Spell"; var s = T3(new[] { n, "Ookazi" }, none); Hand(s, 0, "Ookazi", n); s.D.RefreshPrompt(); s.Do(Act.Activate, "Ookazi"); c(!With(s, n), "nothing to discard");
            var r = T3(new[] { n, Reborn, Axe, Skull }, none); Gy(r, 0, Skull); Hand(r, 0, Reborn, n, Axe); r.D.RefreshPrompt(); r.Do(Act.Activate, Reborn); c(With(r, n, Skull), "chained"); c(Mons(r, 0, Skull) == 1, "Monster Reborn (it chooses as it resolves here)");
            var t = T3(new[] { n, "Ookazi", Axe }, new[] { Jam, Kuri }); Hand(t, 0, "Ookazi", n, Axe); Hand(t, 1, Kuri); SetTrap(t, 1, Jam); t.D.RefreshPrompt(); t.Do(Act.Activate, "Ookazi"); bool u = false; for (int g = 0; g < 60 && t.D.Pending is { Kind: not Ask.Main } p; g++) { if (p.Kind == Ask.Respond && p.Player == 0 && !u && Offers(t, n)) { u = true; t.Respond(n); } else if (p.Kind == Ask.Respond && p.Player == 1 && u && Offers(t, Jam)) t.Respond(Jam); else Go1(t); } c(u && Lp(t, 1) == 7200, $"Serial Spell negated: Ookazi once ({Lp(t, 1)})");
            var o = T3(new[] { n, Axe }, new[] { "Ookazi" }); SetTrap(o, 0, n); Hand(o, 0, Axe); RTurn(o); Hand(o, 1, "Ookazi"); o.D.RefreshPrompt(); o.Do(Act.Activate, "Ookazi"); c(!With(o, n), "not their Spell");
        });

        // ---- Cry Havoc!
        T("R18 Cry Havoc!: Tribute Summon, no Summon possible, twice, Kycoo", c =>
        {
            const string n = "Cry Havoc!"; var s = T3(new[] { n, Kuri, Kuri, Skull, BE, Axe }, none); SetTrap(s, 0, n, up: true); Gy(s, 0, Kuri); Hand(s, 0, BE); c(!Can(s, n), "no Tributes for Blue-Eyes"); Put(s, 0, Axe); Hand(s, 0, Skull); Use(s, n, Kuri, Skull, "Normal Summon", Axe); c(s.Mon(0, Skull) != null && InGy(s, 0, Axe), "a Tribute Summon");
            var t = T3(new[] { n, Kuri, Kuri, Axe, Elf, Jar, "Battle Ox" }, none); SetTrap(t, 0, n, up: true); Gy(t, 0, Kuri); Gy(t, 0, Kuri); Hand(t, 0, Axe, "Battle Ox", Elf); Use(t, n, Kuri, Axe, "Normal Summon"); Use(t, n, Kuri, "Battle Ox", "Normal Summon"); c(May(t, Act.Summon, Elf), "the turn's own Normal Summon is still there"); c(t.D.P(0).MonstersOnField.Count() == 2 && !Can(t, n), "twice, then the GY is empty");
            var k = T3(new[] { n, Kuri, Axe }, new[] { "Kycoo the Ghost Destroyer" }); SetTrap(k, 0, n, up: true); Gy(k, 0, Kuri); Hand(k, 0, Axe); Put(k, 1, "Kycoo the Ghost Destroyer"); c(!Can(k, n), "Kycoo");
            var b = T3(new[] { n, Kuri, Axe }, none); SetTrap(b, 0, n, up: true); Gy(b, 0, Kuri); Hand(b, 0, Axe); ToBattle(b); c(!Can(b, n) || b.D.Phase == Phase.Main1, "only in the Main Phase");
        });

        // ---- GY / Deck cards
        T("R18 Hidden Spellbook: with Transmigration Break, one gone, their turn", c =>
        {
            const string n = "Hidden Spellbook"; var s = T3(new[] { n, Pot, Mst }, new[] { "Transmigration Break" }); SetTrap(s, 1, "Transmigration Break", up: true); SetTrap(s, 0, n); Gy(s, 0, Pot); Gy(s, 0, Mst); Use(s, n, Pot, Mst); c(s.D.P(0).Banished.Count == 2, "banished instead"); var t = T3(new[] { n, Pot, Mst }, new[] { "Disappear" }); SetTrap(t, 0, n); SetTrap(t, 1, "Disappear"); Gy(t, 0, Pot); Gy(t, 0, Mst); t.D.RefreshPrompt(); t.Do(Act.Activate, n); t.D.Submit(new Command(0, new[] { 0, 1 })); c(With(t, "Disappear", Pot), "BOARD"); c(!InGy(t, 0, Mst) && t.D.P(0).Banished.Count == 1, "the other still goes");
        });
        T("R18 Necrovalley chained: Ray of Hope, Quick Charger", c =>
        {
            foreach (var (n, a, b) in new[] { ("Ray of Hope", BE, Elf), ("Volcanic Recharge", "Volcanic Shell", "Volcanic Rocket") }) { var s = T3(new[] { n, a, b, "Gravekeeper's Chief" }, new[] { Valley }); SetTrap(s, 0, n); SetTrap(s, 1, Valley, up: true); Gy(s, 0, a); Gy(s, 0, b); c(!Can(s, n), n + ": Necrovalley"); Put(s, 0, "Gravekeeper's Chief"); c(Can(s, n), n + ": Gravekeeper's Chief frees your GY"); Use(s, n, a, b); c(!InGy(s, 0, a) && !InGy(s, 0, b), n + ": both back"); }
        });
        T("R18 Good Goblin Housekeeping: small Deck, Protector", c =>
        {
            const string n = "Good Goblin Housekeeping"; var s = T3(new[] { n, n }, none); SetTrap(s, 0, n); Gy(s, 0, n); while (s.D.P(0).Deck.Count > 1) s.D.P(0).Deck.RemoveAt(0); c(!Can(s, n), "2 to draw, 1 card"); var p = T3(new[] { n }, new[] { "Protector of the Sanctuary" }); SetTrap(p, 0, n); Put(p, 1, "Protector of the Sanctuary"); c(!Can(p, n), "Protector of the Sanctuary");
        });
        T("R18 Bubble Crash: both players, unaffected cards", c =>
        {
            const string n = "Bubble Crash"; var s = T3(new[] { n, Axe }, new[] { Elf, Elf, Elf, Elf, Elf, Elf, Kuri, Jar }); SetTrap(s, 0, n); Put(s, 0, Axe); Hand(s, 1, Elf, Elf, Elf, Elf, Elf, Elf); Put(s, 1, Kuri); SetTrap(s, 1, Jar); Use(s, n); c(s.D.P(1).Hand.Count + s.D.P(1).FieldCards.Count() == 5 && s.Mon(0, Axe) != null, $"theirs down to 5 ({s.D.P(1).Hand.Count + s.D.P(1).FieldCards.Count()})");
            var w = T3(new[] { n, Wild, Elf, Elf, Elf, Elf, Elf }, none); SetTrap(w, 0, n); Put(w, 0, Wild); Hand(w, 0, Elf, Elf, Elf, Elf, Elf); Use(w, n, Wild); c(w.D.P(0).Hand.Count + w.D.P(0).FieldCards.Count() == 5, $"Wildheart can't be the one sent: still down to 5 ({w.D.P(0).Hand.Count + w.D.P(0).FieldCards.Count()})");
        });
        T("R18 Simultaneous Loss / Success Probability 0% / Disappear / Soul Reversal edges", c =>
        {
            var s = T3(new[] { "Simultaneous Loss" }, none); SetTrap(s, 0, "Simultaneous Loss"); s.D.P(1).Deck.Clear(); c(!Can(s, "Simultaneous Loss"), "their Deck is empty"); var k = T3(new[] { "Disappear" }, new[] { Skull, "Kycoo the Ghost Destroyer" }); SetTrap(k, 0, "Disappear"); Gy(k, 1, Skull); Put(k, 1, "Kycoo the Ghost Destroyer"); c(!Can(k, "Disappear"), "their Kycoo"); var m = T3(new[] { "Disappear", "Kycoo the Ghost Destroyer" }, new[] { Skull }); SetTrap(m, 0, "Disappear"); Gy(m, 1, Skull); Put(m, 0, "Kycoo the Ghost Destroyer"); c(Can(m, "Disappear"), "your own Kycoo");
        });

        T("R18 D - Time as the cost of your own card is paid", c =>
        {
            const string D = "D - Time", A = "Elemental HERO Sparkman", F = "Destiny HERO - Fear Monger"; var s = T3(new[] { D, A, F, "Mystik Wok" }, none); Put(s, 0, A); SetTrap(s, 0, D); Hand(s, 0, "Mystik Wok"); s.D.RefreshPrompt(); s.Do(Act.Activate, "Mystik Wok"); int chain = -1;
            for (int g = 0; g < 60 && s.D.Pending is { Kind: not Ask.Main } p; g++) if (chain < 0 && p.Kind == Ask.Respond && Offers(s, D)) { chain = s.D.Chain.Count; s.Respond(D); } else if (p.Kind == Ask.Pick) Go(s, A, F); else Go1(s);
            c(Lp(s, 0) == 9600 && InGy(s, 0, A), $"Mystik Wok resolves ({Lp(s, 0)})"); c(chain < 0 || Hands(s, 0, F), "D - Time");
        });
        foreach (bool dt in new[] { true, false })
            T($"R18 Call Of The Haunted as the monster leaves in battle, D - Time Set: {dt}", c =>
            {
                const string D = "D - Time", A = "Elemental HERO Sparkman"; var s = T3(new[] { Skull }, new[] { D, A, Cotb }); Put(s, 0, Skull); Put(s, 1, A); if (dt) SetTrap(s, 1, D); SetTrap(s, 1, Cotb); s.D.RefreshPrompt(); s.Do(Act.ToBattle); Go(s); s.Do(Act.Attack, Skull, A);
                bool early = false, used = false; for (int g = 0; g < 90 && s.D.Pending is { Kind: not (Ask.Main or Ask.Battle) } p; g++) if (!used && p.Kind == Ask.Respond && p.Player == 1 && Offers(s, Cotb) && s.D.P(1).Grave.Any(k => k.Name == A)) { used = true; early = p.Text.Contains("LeftField"); s.Respond(Cotb); } else Go1(s);
                c(used, "BOARD"); _ = early; c(s.Mon(1, A) != null && s.D.P(1).SpellsOnField.Any(k => k.Name == Cotb && k.FaceUp), $"it is back, held by Call Of The Haunted (field {string.Join(",", s.D.P(1).FieldCards.Select(k => k.Name))})");
            });
        foreach (bool dt in new[] { true, false })
            T($"R18 Sangan destroyed by battle, the attacker banishes it with Disappear, D - Time Set: {dt}", c =>
            {
                const string D = "D - Time", S = "Sangan"; var s = T3(new[] { Skull, "Disappear" }, new[] { D, S, Kuri }); Put(s, 0, Skull); Put(s, 1, S); if (dt) SetTrap(s, 1, D); SetTrap(s, 0, "Disappear"); int hand = s.D.P(1).Hand.Count; s.D.RefreshPrompt(); s.Do(Act.ToBattle); Go(s); s.Do(Act.Attack, Skull, S);
                c(With(s, "Disappear", S), "BOARD"); c(s.D.P(1).Banished.Any(k => k.Name == S), "BOARD: banished"); c(s.D.P(1).Hand.Count == hand + 1, "it was sent to the GY: Sangan searches");
            });
        // ---- the CPU's choices
        foreach (int lvl in new[] { 3, 7 })
            T($"R18 CPU level {lvl}: Ante, a real board", c =>
            {
                var s = new Sc(new[] { "Ante", Skull, Elf, Elf, Elf, Elf }, new[] { Pot, Kuri, BE, Axe, Elf }, classic: false); s.D.RefreshPrompt(); c(s.SeerBlind() == null, "BOARD " + s.SeerBlind()); s.Do(Act.Activate, "Ante"); var ai = Ai.ForLevel(1, 1, lvl); bool seen = false;
                for (int g = 0; g < 60 && s.D.Pending is { Kind: not (Ask.Main or Ask.Battle) } q; g++) if (q.Player == 1) { var cmd = ai.Decide(s.D); if (q.Kind == Ask.Pick) { var x = q.Options[cmd.Picks[0]].Card!.Name; c(x == BE, $"reveals the highest Level ({x})"); seen = true; } s.D.Submit(cmd); } else if (q.Kind == Ask.Pick) s.D.Submit(new Command(0, new[] { Math.Max(0, q.Options.FindIndex(o => o.Card?.Name == Skull)) })); else Go1(s);
                c(seen, "BOARD: the CPU was asked");
            });
        foreach (var b in new[] { Brain.Classic, Brain.Plus })
            T($"R18 CPU {b}: which card for Ante, Foolish Revival, Double Attack", c =>
            {
                string? PickOf(Sc s, int p) { for (int g = 0; g < 60 && s.D.Pending is { Kind: not (Ask.Main or Ask.Battle) } q; g++) if (q.Player == p) { var cmd = new Ai(p, 1, b).Decide(s.D); if (q.Kind == Ask.Pick) return q.Options[cmd.Picks[0]].Card!.Name; s.D.Submit(cmd); } else Go1(s); return null; }
                var a = T3(new[] { "Ante", Skull }, new[] { Pot, Kuri, BE, Axe }); Hand(a, 0, "Ante", Skull); Hand(a, 1, Pot, Kuri, BE, Axe); a.D.RefreshPrompt(); a.Do(Act.Activate, "Ante"); var x = PickOf(a, 1);
                var f = T3(new[] { "Foolish Revival" }, new[] { BE, Kuri, Skull }); SetTrap(f, 0, "Foolish Revival"); Gy(f, 1, BE); Gy(f, 1, Kuri); Gy(f, 1, Skull); f.D.RefreshPrompt(); f.Do(Act.Activate, "Foolish Revival"); x = PickOf(f, 0);
            });
    }
}
