namespace PoC.Engine;

// 3.0 expansion, test group 12: destroy / remove monsters (lab game/labs/12-destroy-remove-monsters.bat).
public static partial class Scripts
{
    // Cards a Continuous Trap/Spell is bound to (kept in Duel.Flags: a card's Vars are wiped when it leaves the field).
    internal static void Bind(Ctx x, IEnumerable<Card> ms) { int i = 0; foreach (var m in ms) x.D.Flags[$"bind{x.Self.Uid}:{i++}"] = m.Uid + 1; x.Self.Vars["stay"] = 1; }
    internal static List<Card> Bound(Ctx x) => Enumerable.Range(0, 6).Select(i => x.D.Flags.GetValueOrDefault($"bind{x.Self.Uid}:{i}")).Where(u => u > 0).Select(u => x.D.CardByUid(u - 1)).ToList();
    internal static void Unbind(Ctx x) { for (int i = 0; i < 6; i++) x.D.Flags.Remove($"bind{x.Self.Uid}:{i}"); }

    /// A Continuous Trap/Spell that Special Summons monster(s) and is tied to them: when it leaves the field they are
    /// destroyed (and banished: Escape from the Dark Dimension); when they are gone it is destroyed (all of them / any).
    internal static Script ReviveBind(string name, Func<Ctx, IEnumerable<Card>> from, int n, string text, bool attack = false, bool banish = false, bool selfWhenAll = false,
        Func<Ctx, bool>? can = null, Func<Ctx, Flow>? cost = null)
    {
        var s = Spell(name, async x =>
        {
            var l = from(x).ToList();
            var pick = n >= l.Count ? l : await x.PickN(l, Math.Min(n, l.Count), Math.Min(n, l.Count), text);
            var up = new List<Card>();
            foreach (var m in pick.Take(x.D.FreeMonsterZones(x.Me)))
                if (await x.D.SpecialSummon(m, x.Me, attack ? false : await x.D.ChoosePosition(x.Me, m), by: x.Self)) up.Add(m);
            if (up.Count == 0) { await Unbound(x); return; }
            Bind(x, up);
        }, x => x.D.FreeMonsterZones(x.Me) > 0 && from(x).Count() >= Math.Min(n, 1) && (can?.Invoke(x) ?? true), cost);
        s.On = async (x, e) =>
        {
            var b = Bound(x);
            if (b.Count == 0) return;
            if (e.Is(EvKind.LeftField, x.Self))
            {
                Unbind(x);
                var on = b.Where(m => m.Loc == Loc.Monster).ToList();
                if (on.Count > 0) await x.D.Destroy(on, x.Self, banish: banish);
                return;
            }
            if (!x.Self.OnField) return;
            bool gone = selfWhenAll ? b.All(m => m.Loc != Loc.Monster) : e.Kind is EvKind.Destroyed or EvKind.LeftField && b.Contains(e.Card!) && e.Card!.Loc != Loc.Monster;
            if (gone) { Unbind(x); await x.D.Destroy(x.Self, x.Self); }
        };
        return s;
    }

    /// Crush Card Virus's way: destroy what matches on the field and in the hand, then the cards they draw for 3 of their turns.
    static async Flow Virus(Ctx x, Func<Card, bool> hits)
    {
        x.D.Reveal(x.Me, x.Their.Hand);
        await x.D.Destroy(x.Their.FieldCards.Where(hits).ToList(), x.Self);
        foreach (var c in x.Their.Hand.Where(hits).ToList()) await x.D.MoveTo(c, Loc.Grave, by: x.Self);
        x.D.Flags[$"virus{x.Self.Uid}"] = x.D.Turn + 6;
        x.D.Flags[$"virusp{x.Self.Uid}"] = x.Opp;
    }
    static Flow VirusDraws(Ctx x, Ev e, Func<Card, bool> hits)
    {
        if (e.Kind != EvKind.Drew || !x.D.Flags.TryGetValue($"virus{x.Self.Uid}", out var until) || until < x.D.Turn || e.Player != x.D.Flags.GetValueOrDefault($"virusp{x.Self.Uid}")) return Flow.Done;
        return VirusHit(x, e, hits);
    }
    static async Flow VirusHit(Ctx x, Ev e, Func<Card, bool> hits) { foreach (var c in e.Cards!.Where(c => c.Loc == Loc.Hand && hits(c)).ToList()) await x.D.MoveTo(c, Loc.Grave, by: x.Self); }

    static bool Destroyed2(Ctx x, Ev e) => e.Is(EvKind.Destroyed, x.Self) && e.From == Loc.Spell && x.Self.Var("wasset") == 1;
    static void TrackSet(Ctx x) { if (x.Self.Loc == Loc.Spell) x.Self.Vars["wasset"] = x.Self.FaceUp ? 0 : 1; }

    static readonly string[] MonkNames = { "Chu-Ske the Mouse Fighter", "Monk Fighter", "Master Monk" };

    static void CardsPX06(CardDb db)
    {
        {
            var s = Spell("Blast with Chain", async x =>
            {
                if (x.T0 is not { } t || !t.Valid() || !t.FaceUp) { await Unbound(x); return; }
                x.Self.Vars["stay"] = 1;
                await x.D.Equip(x.Self, t);
            }, x => x.Targetable(x.MyMonsters().FaceUp()).Any(), async x => await x.Target(x.MyMonsters().FaceUp(), "Equip to which of your monsters?"));
            s.Stats = (x, c, st) => { if (c == x.Self.EquippedTo) st.Add(500, 0); };
            s.On = async (x, e) =>
            {
                if (e.Is(EvKind.Equipped, x.Self)) x.Self.Vars["eq"] = 1;
                if (e.Is(EvKind.Destroyed, x.Self) && !e.Battle && e.From == Loc.Spell && x.D.Flags.GetValueOrDefault($"bwc{x.Self.Uid}") == 0)
                    if (await x.Pick(x.Targetable(x.D.FieldCards), "Blast with Chain: destroy which card?") is { } t) await x.D.Destroy(t, x.Self);
            };
        }
        Spell("After the Struggle", async x =>
        {
            var hit = new HashSet<Card>(); int turn = x.D.Turn; var d = x.D;
            d.Watch(turn, async e =>
            {
                if (e.Kind == EvKind.DamageCalc) { if (e.Card != null) hit.Add(e.Card); if (e.Other != null) hit.Add(e.Other); }
                if (e.Kind == EvKind.BattleEnd) await d.Destroy(hit.Where(m => m.Loc == Loc.Monster).ToList());
            });
        }, x => x.D.Phase == Phase.Main1);
        S("Spirit's Invitation").On = async (x, e) =>
        {
            if (!x.Self.OnField || !x.Self.FaceUp) return;
            if (e.Kind == EvKind.ToHand && e.Card is { } sp && sp.Owner == x.Me && e.From == Loc.Monster && IsSpirit(sp.Data) && x.OppMonsters().Any())
                if (await x.Pick(x.OppMonsters(), "Spirit's Invitation: return which monster to the hand?") is { } t) await x.D.ToHand(t, x.Self);
            if (e.Kind == EvKind.Standby && e.Player == x.Me)
            { if (x.My.Lp > 500 && await x.Ask("Pay 500 LP to keep Spirit's Invitation?")) x.D.Pay(x.Me, 500, x.Self); else await x.D.Destroy(x.Self, x.Self); }
        };
        Spell("Raigeki Break", async x => { if (x.T0 is { } t && t.Loc is Loc.Monster or Loc.Spell or Loc.Field) await x.D.Destroy(t, x.Self); },
            x => x.My.Hand.Count > 0 && x.Targetable(x.D.FieldCards.Where(c => c != x.Self)).Any(),
            async x => { await x.D.Discard(x.Me, await x.PickN(x.My.Hand, 1, 1, "Discard 1 card"), x.Self); await x.Target(x.D.FieldCards.Where(c => c != x.Self), "Destroy which card?"); });
        Spell("Needle Ceiling", async x => await x.D.Destroy(x.D.FaceUpMonsters.ToList(), x.Self), x => x.AllMonsters().Count() >= 4);
        S("Bottomless Shifting Sand").On = async (x, e) =>
        {
            if (!x.Self.OnField || !x.Self.FaceUp) return;
            if (e.Kind == EvKind.EndPhase && e.Player == x.Opp && x.D.FaceUpMonsters.Any())
            {
                int max = x.D.FaceUpMonsters.Max(m => x.Atk(m));
                await x.D.Destroy(x.D.FaceUpMonsters.Where(m => x.Atk(m) == max).ToList(), x.Self);
            }
            if (e.Kind == EvKind.Standby && e.Player == x.Me && x.My.Hand.Count <= 4) await x.D.Destroy(x.Self, x.Self);
        };
        S("Dark Coffin").On = async (x, e) =>
        {
            if (Destroyed2(x, e) && x.Self.Loc == Loc.Grave)
            {
                var opts = new List<string>(); if (x.Their.Hand.Count > 0) opts.Add("Discard 1 random card"); if (x.OppMonsters().Any()) opts.Add("Destroy 1 of your monsters");
                if (opts.Count == 0) return;
                int k = opts.Count == 1 ? 0 : await x.D.ChooseText(x.Opp, "Dark Coffin: choose", opts, x.Self);
                if (opts[k].StartsWith("Discard")) await x.D.Discard(x.Opp, new[] { x.Their.Hand[x.D.Rng.Int(x.Their.Hand.Count)] }, x.Self, random: true);
                else if (await x.D.PickOne(x.Opp, x.OppMonsters(), "Dark Coffin: destroy which of your monsters?", x.Self) is { } m) await x.D.Destroy(m, x.Self);
            }
            TrackSet(x);
        };
        Spell("Physical Double", async x =>
        {
            if (x.T0 is not { } t || !t.Valid() || !t.FaceUp || x.D.FreeMonsterZones(x.Me) == 0) return;
            var tok = x.D.MakeToken("Mirage Token", x.Me, x.Atk(t), x.Def(t), x.D.Attr(t), x.D.Race(t), x.D.Level(t));
            await x.D.SpecialSummon(tok, x.Me, await x.D.ChoosePosition(x.Me, tok), by: x.Self);
            x.D.Later(x.D.Turn, Phase.End, async () => { if (tok.Loc == Loc.Monster) await x.D.Destroy(tok, x.Self); });
        }, x => x.D.TurnPlayer == x.Opp && x.D.FreeMonsterZones(x.Me) > 0 && x.Targetable(x.OppMonsters().FaceUp()).Any(),
        async x => await x.Target(x.OppMonsters().FaceUp(), "Copy which monster?"));
        S("Continuous Destruction Punch").On = async (x, e) =>
        {
            if (e.Kind == EvKind.AfterDamage && x.Self.OnField && x.Self.FaceUp && e.Card is { } a && a.Controller == x.Opp && e.Other is { } d && d.Controller == x.Me
                && d.Loc == Loc.Monster && d.Defense && a.Loc == Loc.Monster && x.Def(d) > x.Atk(a)) await x.D.Destroy(a, x.Self);
        };
        Spell("Pineapple Blast", async x =>
        {
            int excess = x.OppMonsters().Count() - x.MyMonsters().Count();
            if (excess <= 0) return;
            await x.D.Destroy(await x.D.Pick(x.Opp, x.OppMonsters(), excess, excess, $"Pineapple Blast: destroy {excess} of your monsters", x.Self), x.Self);
        }, x => x.Ev is { Kind: EvKind.Summoned, Card: { } m } e && m.Controller == x.Me && (SummonKind)e.Arg is SummonKind.Normal or SummonKind.Tribute && x.OppMonsters().Count() > x.MyMonsters().Count());
        Spell("Dark Core", async x => { if (x.T0 is { Loc: Loc.Monster, FaceUp: true } t) await x.D.Banish(t, x.Self); },
            x => x.My.Hand.Any(c => c != x.Self) && x.Targetable(x.D.FaceUpMonsters).Any(),
            async x => { await x.D.Discard(x.Me, await x.PickN(x.My.Hand.Where(c => c != x.Self), 1, 1, "Discard 1 card"), x.Self); await x.Target(x.D.FaceUpMonsters, "Banish which monster?"); });
        Spell("Disarmament", async x => await x.D.Destroy(x.D.FieldCards.Where(c => c.EquippedTo != null).ToList(), x.Self), x => x.D.FieldCards.Any(c => c.EquippedTo != null));
        {
            var s = Spell("Different Dimension Gate", async x =>
            {
                var l = x.T.Where(t => t.Loc == Loc.Monster).ToList();
                int i = 0;
                foreach (var t in l) { x.D.Flags[$"ddg{x.Self.Uid}:{i}"] = t.Uid + 1; x.D.Flags[$"ddgpos{x.Self.Uid}:{i++}"] = (t.FaceUp ? 1 : 0) + (t.Defense ? 2 : 0); }
                foreach (var t in l) await x.D.Banish(t, x.Self);
                x.Self.Vars["stay"] = 1;
            }, x => x.Targetable(x.MyMonsters()).Any() && x.Targetable(x.OppMonsters()).Any(),
            async x => { await x.Target(x.MyMonsters(), "Banish which of your monsters?"); await x.Target(x.OppMonsters(), "Banish which opponent's monster?"); });
            s.On = async (x, e) =>
            {
                if (!(e.Is(EvKind.Destroyed, x.Self) && x.Self.Loc == Loc.Grave)) return;
                for (int i = 0; i < 2; i++)
                {
                    int u = x.D.Flags.GetValueOrDefault($"ddg{x.Self.Uid}:{i}") - 1, pos = x.D.Flags.GetValueOrDefault($"ddgpos{x.Self.Uid}:{i}");
                    x.D.Flags.Remove($"ddg{x.Self.Uid}:{i}");
                    if (u < 0 || x.D.CardByUid(u) is not { Loc: Loc.Banished } m) continue;
                    await x.D.SpecialSummon(m, m.Owner, (pos & 2) != 0, faceUp: (pos & 1) != 0, by: x.Self, ignore: true);
                }
            };
        }
        Spell("Archfiend's Roar", async x =>
        {
            if (x.T0 is not { Loc: Loc.Grave } t || !await x.D.SpecialSummon(t, x.Me, await x.D.ChoosePosition(x.Me, t), by: x.Self)) return;
            t.Vars["notribute"] = 1;
            x.D.Later(x.D.Turn, Phase.End, async () => { if (t.Loc == Loc.Monster) await x.D.Destroy(t, x.Self); });
        }, x => x.My.Lp > 500 && x.D.FreeMonsterZones(x.Me) > 0 && x.Targetable(x.My.Grave.Where(c => c.Data.IsMonster && c.In("Archfiend"))).Any(),
        async x => { x.D.Pay(x.Me, 500, x.Self); await x.Target(x.My.Grave.Where(c => c.Data.IsMonster && c.In("Archfiend")), "Special Summon which Archfiend?"); });
        Spell("Really Eternal Rest", async x => await x.D.Destroy(x.AllMonsters().Where(m => x.D.FieldCards.Any(c => c.EquippedTo == m)).ToList(), x.Self),
            x => x.AllMonsters().Any(m => x.D.FieldCards.Any(c => c.EquippedTo == m)));
        Spell("Smashing Ground", async x =>
        {
            var l = x.OppMonsters().FaceUp().ToList();
            if (l.Count == 0) return;
            int max = l.Max(m => x.Def(m));
            if (await x.PickTied(l.Where(m => x.Def(m) == max), "Destroy which monster?") is { } t) await x.D.Destroy(t, x.Self);
        }, x => x.OppMonsters().FaceUp().Any());
        S("Begone, Knave!").On = async (x, e) =>
        {
            if (e.Kind == EvKind.BattleDamage && x.Self.OnField && x.Self.FaceUp && e.Card is { Loc: Loc.Monster } m) await x.D.ToHand(m, x.Self);
        };
        Spell("Primal Seed", async x =>
        {
            foreach (var c in x.T.Where(c => c.Loc == Loc.Banished).ToList()) await x.D.ToHand(c, x.Self);
        }, x => x.D.FaceUpMonsters.Any(m => NameOf(m) is "Black Luster Soldier - Envoy of the Beginning" or "Chaos Emperor Dragon - Envoy of the End") && x.Targetable(x.My.Banished).Count() >= 2,
        async x => await x.Target(x.My.Banished, "Add which 2 banished cards to your hand?", 2));
        Spell("Destruction Ring", async x =>
        {
            if (await x.Pick(x.MyMonsters().FaceUp(), "Destroy which of your face-up monsters?") is not { } t) return;
            await x.D.Destroy(t, x.Self);
            if (t.Loc != Loc.Monster) { await x.D.Damage(x.Me, 1000, x.Self); await x.D.Damage(x.Opp, 1000, x.Self); }
        }, x => x.MyMonsters().FaceUp().Any());
        Spell("Order to Charge", async x =>
        {
            if (x.T0 is not { Loc: Loc.Monster } t) return;
            await x.D.Tribute(t, x.Self);
            if (await x.Pick(x.OppMonsters(), "Destroy which opponent's monster?") is { } v) await x.D.Destroy(v, x.Self);
        }, x => x.OppMonsters().Any() && x.Targetable(x.MyMonsters().Where(m => m.FaceUp && m.Data.IsNormalMonster && !m.IsToken)).Any(),
        async x => await x.Target(x.MyMonsters().Where(m => m.FaceUp && m.Data.IsNormalMonster && !m.IsToken), "Tribute which Normal Monster?"));
        ReviveBind("Ninjitsu Art of Transformation",
            x => x.My.Hand.Concat(x.My.Deck).Where(c => c.Data.IsMonster && c.Data.Race is "Beast" or "Winged Beast" or "Insect" && c.Data.Level <= x.N + 3 && x.D.CanSpecialSummon(c, x.Me, by: x.Self)), 1,
            "Special Summon which Beast, Winged Beast or Insect?",
            can: x => x.MyMonsters().Any(m => m.FaceUp && NameOf(m).Contains("Ninja")),
            cost: async x => { if (await x.Pick(x.MyMonsters().Where(m => m.FaceUp && NameOf(m).Contains("Ninja")), "Tribute which Ninja?") is { } t) { x.N = x.D.Level(t); await x.D.Tribute(t, x.Self); } });
        Spell("The Law of the Normal", async x =>
        {
            foreach (var p in new[] { x.Me, x.Opp }) await x.D.Discard(p, x.D.P(p).Hand.ToList(), x.Self);
            await x.D.Destroy(x.D.FieldCards.Where(c => c != x.Self && !(c.Loc == Loc.Monster && c.FaceUp && c.Data.IsNormalMonster && x.D.Level(c) <= 2)).ToList(), x.Self);
        }, x => x.MyMonsters().Count(m => m.FaceUp && m.Data.IsNormalMonster && x.D.Level(m) <= 2) >= 5);
        {
            var s = Spell("Dust Barrier", async x => { x.Self.Vars["stay"] = 1; });
            s.Forbid = (x, q, c) => q == Q.AffectedBySpell && x.Self.OnField && x.Self.FaceUp && c != null && c.FaceUp && c.Data.IsNormalMonster && x.D.Targeter?.Controller == x.Opp;
            s.On = async (x, e) => { if (e.Kind == EvKind.Standby && e.Player == x.Me && x.Self.OnField && x.Self.Inc("dust") >= 2) await x.D.Destroy(x.Self, x.Self); };
        }
        Spell("Triangle Power", async x =>
        {
            var l = x.MyMonsters().Where(m => m.FaceUp && m.Data.IsNormalMonster && !m.IsToken && x.D.Level(m) == 1).ToList();
            foreach (var m in l) x.D.Boost(m, 2000, 2000);
            int me = x.Me;
            x.D.Later(x.D.Turn, Phase.End, async () => await x.D.Destroy(x.D.P(me).MonstersOnField.Where(m => m.Data.IsNormalMonster && x.D.Level(m) == 1).ToList(), x.Self));
        }, x => x.MyMonsters().Any(m => m.FaceUp && m.Data.IsNormalMonster && x.D.Level(m) == 1));
        {
            var s = Spell("Pyramid of Light", async x => { x.Self.Vars["stay"] = 1; x.D.Flags[$"pyr{x.Self.Uid}"] = 1; });
            s.On = async (x, e) =>
            {
                if (e.Is(EvKind.LeftField, x.Self) && x.D.Flags.GetValueOrDefault($"pyr{x.Self.Uid}") == 1)
                { x.D.Flags.Remove($"pyr{x.Self.Uid}"); await x.D.Destroy(x.MyMonsters().Where(m => NameOf(m) is "Andro Sphinx" or "Sphinx Teleia").ToList(), x.Self, banish: true); }
            };
        }
        {
            var s = Spell("Ninjitsu Art of Decoy", async x => { if (x.T0 is { Loc: Loc.Monster } t) { x.Self.Vars["stay"] = 1; Tie(x, t); } else await Unbound(x); },
                x => x.Targetable(x.MyMonsters().Where(m => m.FaceUp && NameOf(m).Contains("Ninja"))).Any(), async x => await x.Target(x.MyMonsters().Where(m => m.FaceUp && NameOf(m).Contains("Ninja")), "Which Ninja?"));
            s.Forbid = (x, q, c) => q == Q.DestroyByBattle && c != null && x.Self.OnField && x.Self.FaceUp && c == TiedMonster(x);
            s.On = async (x, e) => Untie(x, e);
        }
        {
            var s = S("Harpies' Hunting Ground");
            s.Stats = (x, c, st) => { if (st.Race == "Winged Beast") st.Add(200, 200); };
            s.On = async (x, e) =>
            {
                if (e.Kind != EvKind.Summoned || (SummonKind)e.Arg == SummonKind.Flip || e.Card is not { } h || NameOf(h) is not ("Harpie Lady" or "Harpie Lady Sisters") || !x.Self.FaceUp || x.Self.Loc != Loc.Field) return;
                int p = h.Controller;
                var l = x.D.FieldCards.Where(c => !c.Data.IsMonster || c.Loc != Loc.Monster).Where(c => c.Loc is Loc.Spell or Loc.Field).ToList();
                if (l.Count > 0 && await x.D.PickOne(p, l, "Harpies' Hunting Ground: destroy which Spell/Trap?", x.Self) is { } t) await x.D.Destroy(t, x.Self);
            };
        }
        {
            var s = Spell("Deck Devastation Virus", async x => await Virus(x, c => c.Data.IsMonster && (c.Loc == Loc.Monster && c.FaceUp ? x.Atk(c) : c.Data.Atk) <= 1500),
                x => x.MyMonsters().Any(m => m.FaceUp && x.IsAttr(m, "DARK") && x.Atk(m) >= 2000),
                async x => { if (await x.Pick(x.MyMonsters().Where(m => m.FaceUp && x.IsAttr(m, "DARK") && x.Atk(m) >= 2000), "Tribute a DARK monster with 2000 or more ATK") is { } t) await x.D.Tribute(t, x.Self); });
            s.On = (x, e) => VirusDraws(x, e, c => c.Data.IsMonster && c.Data.Atk <= 1500);
        }
        {
            var s = Spell("Swords of Concealing Light", async x =>
            {
                foreach (var m in x.OppMonsters().Where(m => m.FaceUp && !m.IsToken).ToList()) await x.D.SetFaceDown(m);
                x.Self.Vars["stay"] = 1;
            });
            s.Forbid = (x, q, c) => q == Q.ChangePos && x.Self.OnField && x.Self.FaceUp && c != null && c.Controller == x.Opp;
            s.On = async (x, e) => { if (e.Kind == EvKind.Standby && e.Player == x.Me && x.Self.OnField && x.Self.Inc("scl") >= 2) await x.D.Destroy(x.Self, x.Self); };
        }
        S("Centrifugal Field").On = async (x, e) =>
        {
            if (e.Kind != EvKind.Destroyed || e.Battle || e.Card is not { } f || !f.Data.IsFusion || f.Loc != Loc.Grave || x.Self.Loc != Loc.Field || !x.Self.FaceUp) return;
            var names = System.Text.RegularExpressions.Regex.Matches(f.Data.Desc, "\"([^\"]+)\"").Select(m => m.Groups[1].Value).ToHashSet();
            var l = x.D.P(f.Owner).Grave.Where(c => c.Data.IsMonster && names.Contains(c.Name) && x.D.CanSpecialSummon(c, f.Owner, by: x.Self)).ToList();
            if (l.Count > 0 && x.D.FreeMonsterZones(f.Owner) > 0 && await x.D.PickOne(f.Owner, l, "Centrifugal Field: Special Summon which Fusion Material?", x.Self) is { } m)
                await x.D.SpecialSummon(m, f.Owner, await x.D.ChoosePosition(f.Owner, m), by: x.Self);
        };
        Spell("Assault on GHQ", async x =>
        {
            if (x.T0 is { Loc: Loc.Monster } t) await x.D.Destroy(t, x.Self);
            foreach (var c in x.Their.Deck.Take(2).ToList()) await x.D.ToGrave(c, x.Self);
        }, x => x.Targetable(x.MyMonsters()).Any(), async x => await x.Target(x.MyMonsters(), "Destroy which of your monsters?"));
        Spell("Lightning Vortex", async x => await x.D.Destroy(x.OppMonsters().FaceUp().ToList(), x.Self),
            x => x.My.Hand.Any(c => c != x.Self) && x.OppMonsters().FaceUp().Any(), async x => await x.D.Discard(x.Me, await x.PickN(x.My.Hand.Where(c => c != x.Self), 1, 1, "Discard 1 card"), x.Self));
        {
            var s = Spell("Lone Wolf", async x => { if (x.MyMonsters().SingleOrDefault() is { } m) { Tie(x, m); x.Self.Vars["stay"] = 1; } },
                x => x.MyMonsters().Count() == 1 && MonkNames.Contains(NameOf(x.MyMonsters().First())));
            s.Forbid = (x, q, c) => x.Self.OnField && x.Self.FaceUp && c != null && c == TiedMonster(x) && (q == Q.DestroyByBattle || q == Q.AffectedByMonster && x.D.Affecting?.Controller == x.Opp);
            s.On = async (x, e) => Untie(x, e);
        }
        Spell("Kaminote Blow", async x =>
        {
            int me = x.Me, turn = x.D.Turn; var d = x.D;
            d.Watch(turn, async e =>
            {
                if (e.Kind != EvKind.AfterDamage) return;
                foreach (var (mine, foe) in new[] { (e.Card, e.Other), (e.Other, e.Card) })
                    if (mine != null && foe != null && mine.Controller == me && MonkNames.Contains(NameOf(mine)) && foe.Loc == Loc.Monster) await d.Destroy(foe, x.Self);
            });
        }, x => x.MyMonsters().Any(m => m.FaceUp && MonkNames.Contains(NameOf(m))));
        {
            var s = Spell("Impenetrable Formation", async x => { if (await x.Pick(x.MyMonsters(), "Select which of your monsters?") is { } m) { Tie(x, m); x.Self.Vars["stay"] = 1; } }, x => x.MyMonsters().Any());
            s.Stats = (x, c, st) => { if (c == TiedMonster(x) && x.Self.OnField && x.MyMonsters().Count() >= 2 && x.MyMonsters().All(m => m.Defense)) st.Add(0, 700); };
            s.On = async (x, e) => { if (e.Kind == EvKind.LeftField && e.Card == TiedMonster(x) && x.Self.OnField) { x.D.Flags.Remove($"tie{x.Self.Uid}"); await x.D.Destroy(x.Self, x.Self); } };
        }
        Spell("D.D. Trap Hole", async x =>
        {
            var l = x.T.Where(t => t.Loc == Loc.Monster).ToList();
            await x.D.Destroy(l, x.Self, banish: true);
        }, x => x.Ev is { Kind: EvKind.Set, Card: { } m } && m.Controller == x.Opp && x.Targetable(new[] { m }).Any() && x.Targetable(x.MyMonsters()).Any(),
        async x => { x.T.Add(x.Ev!.Card!); await x.Target(x.MyMonsters(), "Destroy and banish which of your monsters?"); });
        S("Branch!").On = async (x, e) =>
        {
            if (e.Kind != EvKind.Destroyed || e.Card is not { } f || !f.Data.IsFusion || f.Loc != Loc.Grave || !x.Self.OnField || !x.Self.FaceUp) return;
            var names = System.Text.RegularExpressions.Regex.Matches(f.Data.Desc, "\"([^\"]+)\"").Select(m => m.Groups[1].Value).ToHashSet();
            var l = x.Targetable(x.My.Grave.Where(c => c.Data.IsMonster && names.Contains(c.Name) && x.D.CanSpecialSummon(c, x.Me, by: x.Self)));
            if (l.Any() && x.D.FreeMonsterZones(x.Me) > 0 && await x.Pick(l, "Branch!: Special Summon which Fusion Material? (optional)", optional: true) is { } m)
                await x.D.SpecialSummon(m, x.Me, await x.D.ChoosePosition(x.Me, m), by: x.Self);
        };
        Spell("Weed Out", async x => await x.D.Destroy(x.AllMonsters().Where(m => m.FaceUp && !m.Defense && x.D.Level(m) == 3).ToList(), x.Self),
            x => x.My.Lp > 500 && x.AllMonsters().Any(m => m.FaceUp && !m.Defense && x.D.Level(m) == 3), async x => x.D.Pay(x.Me, 500, x.Self));
        Spell("Karma Cut", async x =>
        {
            if (x.T0 is not { Loc: Loc.Monster, FaceUp: true } t) return;
            string name = t.Name;
            await x.D.Banish(t, x.Self);
            foreach (var c in x.Their.Grave.Where(c => c.Name == name).ToList()) await x.D.Banish(c, x.Self);
        }, x => x.My.Hand.Any(c => c != x.Self) && x.Targetable(x.OppMonsters().FaceUp()).Any(),
        async x => { await x.D.Discard(x.Me, await x.PickN(x.My.Hand.Where(c => c != x.Self), 1, 1, "Discard 1 card"), x.Self); await x.Target(x.OppMonsters().FaceUp(), "Banish which monster?"); });
        Spell("Option Hunter", async x => { if (x.Ev?.Card is { } m) await x.D.Gain(x.Me, m.Data.Atk, x.Self); },
            x => x.Ev is { Kind: EvKind.Destroyed, Battle: true, Card: { } m } && m.Owner == x.Me && m.Loc == Loc.Grave && m.Data.IsMonster);
        {
            var s = Spell("Shattered Axe", async x => { if (x.T0 is { Loc: Loc.Monster } t) { Tie(x, t); x.Self.Vars["stay"] = 1; } else await Unbound(x); },
                x => x.Targetable(x.D.FaceUpMonsters).Any(), async x => await x.Target(x.D.FaceUpMonsters, "Target which face-up monster?"));
            s.On = async (x, e) =>
            {
                if (!x.Self.OnField || TiedMonster(x) is not { } m) return;
                if (e.Kind == EvKind.Destroyed && e.Card == m) { x.D.Flags.Remove($"tie{x.Self.Uid}"); await x.D.Destroy(x.Self, x.Self); return; }
                if (e.Kind == EvKind.Standby && e.Player == x.Me && m.Loc == Loc.Monster) Gain(x.D, m, -500);
            };
        }
        Spell("Celestial Transformation", async x =>
        {
            if (await x.Pick(x.My.Hand.Where(c => c.Data.IsMonster && c.Data.Race == "Fairy" && x.D.CanSpecialSummon(c, x.Me, by: x.Self)), "Special Summon which Fairy?") is not { } m) return;
            if (!await x.D.SpecialSummon(m, x.Me, await x.D.ChoosePosition(x.Me, m), by: x.Self)) return;
            Gain(x.D, m, -(x.Atk(m) / 2));
            x.D.Later(x.D.Turn, Phase.End, async () => { if (m.Loc == Loc.Monster) await x.D.Destroy(m, x.Self); });
        }, x => x.D.FreeMonsterZones(x.Me) > 0 && x.My.Hand.Any(c => c.Data.IsMonster && c.Data.Race == "Fairy"));
        ReviveBind("Miraculous Descent", x => x.Targetable(x.My.Banished.Where(c => c.Data.IsMonster && c.Data.Race == "Fairy" && x.D.CanSpecialSummon(c, x.Me, by: x.Self))), 1, "Special Summon which banished Fairy?");
        ReviveBind("Hysteric Party", x => x.My.Grave.Where(c => NameOf(c) == "Harpie Lady" && x.D.CanSpecialSummon(c, x.Me, by: x.Self)), 5, "Special Summon the Harpie Ladies", selfWhenAll: true,
            can: x => x.My.Hand.Any(c => c != x.Self), cost: async x => await x.D.Discard(x.Me, await x.PickN(x.My.Hand.Where(c => c != x.Self), 1, 1, "Discard 1 card"), x.Self));
        Spell("Flash of the Forbidden Spell", async x => await x.D.Destroy(x.OppMonsters().ToList(), x.Self), x => x.Their.Monsters.All(m => m != null));
        Spell("Blasting Fuse", async x =>
        {
            int z = x.Self.Zone;
            var l = new[] { x.My.Monsters[z], x.Their.Monsters[4 - z], x.Their.Spells[4 - z], x.Self }.Where(c => c != null).Cast<Card>().ToList();
            await x.D.Destroy(l, x.Self);
        }, x => x.Self.Zone >= 0 && x.Self.Loc == Loc.Spell && x.My.Monsters[x.Self.Zone] != null && x.Their.Monsters[4 - x.Self.Zone] != null && x.Their.Spells[4 - x.Self.Zone] != null);
        Spell("Anti-Fusion Device", async x => { if (await x.Pick(x.D.FaceUpMonsters.Where(m => m.Data.IsFusion), "Destroy which Fusion Monster?") is { } t) await x.D.Destroy(t, x.Self); },
            x => x.D.FaceUpMonsters.Any(m => m.Data.IsFusion));
        ReviveBind("Birthright", x => x.Targetable(x.My.Grave.Where(c => c.Data.IsNormalMonster && x.D.CanSpecialSummon(c, x.Me, by: x.Self))), 1, "Special Summon which Normal Monster?", attack: true);
        {
            var names = db.ByIdx.Values.Where(c => c.IsMonster && c.Name.Length > 0).Select(c => c.Name).Distinct().OrderBy(n => n).ToArray();
            var s = Spell("Cloak and Dagger", async x => { x.Self.Vars["stay"] = 1; x.D.Flags[$"cloak{x.Self.Uid}"] = x.N + 1; });
            s.Cost = async x => x.N = await x.D.ChooseText(x.Me, "Cloak and Dagger: declare a monster name", names, x.Self);
            s.On = async (x, e) =>
            {
                int k = x.D.Flags.GetValueOrDefault($"cloak{x.Self.Uid}");
                if (!x.Self.OnField || !x.Self.FaceUp || k <= 0) return;
                bool hit = e.Card is { } m && m.Controller == x.Opp && m.Name == names[k - 1] && (e.Kind == EvKind.Summoned || e.Kind == EvKind.Flipped);
                if (!hit) return;
                x.D.Flags.Remove($"cloak{x.Self.Uid}");
                await x.D.Banish(e.Card!, x.Self); await x.D.Banish(x.Self, x.Self);
            };
        }
        Spell("Twister", async x => { if (x.T0 is { } t && t.Loc is Loc.Spell or Loc.Field) await x.D.Destroy(t, x.Self); },
            x => x.My.Lp > 500 && x.Targetable(x.AllSpells().Where(c => c.FaceUp && c != x.Self)).Any(),
            async x => { x.D.Pay(x.Me, 500, x.Self); await x.Target(x.AllSpells().Where(c => c.FaceUp && c != x.Self), "Destroy which face-up Spell/Trap?"); });
        Spell("Eliminating the League", async x =>
        {
            if (x.T0 is not { Loc: Loc.Monster } t) return;
            string name = t.Name;
            await x.D.Destroy(t, x.Self);
            x.D.Reveal(x.Me, x.Their.Hand);
            foreach (var c in x.Their.Hand.Where(c => c.Name == name).ToList()) await x.D.ToGrave(c, x.Self);
        }, x => x.My.Hand.Any(c => c != x.Self && c.Data.IsSpell) && x.Targetable(x.OppMonsters().FaceUp()).Any(),
        async x => { await x.D.Discard(x.Me, await x.PickN(x.My.Hand.Where(c => c != x.Self && c.Data.IsSpell), 1, 1, "Discard 1 Spell"), x.Self); await x.Target(x.OppMonsters().FaceUp(), "Destroy which monster?"); });
        {
            var s = Spell("Eradicator Epidemic Virus", async x =>
            {
                bool spell = x.N == 0;
                x.D.Flags[$"eevkind{x.Self.Uid}"] = spell ? 1 : 2;
                await Virus(x, c => !c.Data.IsMonster && (spell ? c.Data.IsSpell : c.Data.IsTrap) && c != x.Self);
            }, x => x.MyMonsters().Any(m => m.FaceUp && x.IsAttr(m, "DARK") && x.Atk(m) >= 2500),
            async x =>
            {
                if (await x.Pick(x.MyMonsters().Where(m => m.FaceUp && x.IsAttr(m, "DARK") && x.Atk(m) >= 2500), "Tribute a DARK monster with 2500 or more ATK") is { } t) await x.D.Tribute(t, x.Self);
                x.N = await x.D.ChooseText(x.Me, "Declare a card type", new[] { "Spell", "Trap" }, x.Self);
            });
            s.On = (x, e) => VirusDraws(x, e, c => x.D.Flags.GetValueOrDefault($"eevkind{x.Self.Uid}") == 1 ? c.Data.IsSpell : c.Data.IsTrap);
        }
        Spell("Crystal Raigeki", async x => { if (x.T0 is { } t && t.Loc is Loc.Monster or Loc.Spell or Loc.Field) await x.D.Destroy(t, x.Self); },
            x => x.My.Spells.Any(c => c != null && c.In("Crystal Beast")) && x.Targetable(x.Their.FieldCards).Any(),
            async x =>
            {
                if (await x.Pick(x.My.Spells.Where(c => c != null && c.In("Crystal Beast")).Cast<Card>(), "Send which Crystal Beast to the GY?") is { } c) await x.D.ToGrave(c, x.Self);
                await x.Target(x.Their.FieldCards, "Destroy which card?");
            });
        Spell("Radiant Mirror Force", async x => await x.D.Destroy(x.OppMonsters().Where(m => m.Attack).ToList(), x.Self), x => AttackOnMe(x) && x.OppMonsters().Count(m => m.Attack) >= 3);
        Spell("Rise of the Snake Deity", async x =>
        {
            if (await x.Pick(x.My.Hand.Concat(x.My.Deck).Where(c => c.Name == "Vennominaga the Deity of Poisonous Snakes"), "Special Summon Vennominaga") is { } c)
            { bool deck = c.Loc == Loc.Deck; await x.D.SpecialSummon(c, x.Me, await x.D.ChoosePosition(x.Me, c), by: x.Self); if (deck) x.D.Shuffle(x.Me); }
        }, x => x.Ev is { Kind: EvKind.Destroyed, Battle: false, Card: { } v } && v.Name == "Vennominon the King of Poisonous Snakes" && v.Owner == x.Me && x.D.FreeMonsterZones(x.Me) > 0
            && x.My.Hand.Concat(x.My.Deck).Any(c => c.Name == "Vennominaga the Deity of Poisonous Snakes"));
        {
            var s = Spell("Security Orb", async x => { if (x.Ev?.Card is { Loc: Loc.Monster } a) await x.D.ChangePosition(a, !a.Defense); }, AttackOnMe);
            s.On = async (x, e) =>
            {
                if (Destroyed2(x, e) && x.Self.Loc == Loc.Grave && e.Other is { } by && by.Controller == x.Opp && !by.Data.IsMonster && x.AllMonsters().Any())
                    if (await x.Pick(x.AllMonsters(), "Security Orb: destroy which monster?") is { } t) await x.D.Destroy(t, x.Self);
                TrackSet(x);
            };
        }
        ReviveBind("Release from Stone", x => x.My.Banished.Where(c => c.Data.IsMonster && c.Data.Race == "Rock" && x.D.CanSpecialSummon(c, x.Me, by: x.Self)), 1, "Special Summon which banished Rock?");
        ReviveBind("Escape from the Dark Dimension", x => x.Targetable(x.My.Banished.Where(c => c.Data.IsMonster && c.Data.Attribute == "DARK" && x.D.CanSpecialSummon(c, x.Me, by: x.Self))), 1, "Special Summon which banished DARK monster?", banish: true);
        Spell("Gemini Trap Hole", async x => await x.D.Destroy(x.OppMonsters().ToList(), x.Self),
            x => x.Ev is { Kind: EvKind.Destroyed, Battle: true, Card: { } g } && Get(g.Data)?.Gemini == true && x.D.Flags.GetValueOrDefault($"geminion{g.Uid}") == 1);
        Spell("Offering to the Snake Deity", async x => await x.D.Destroy(x.T.Where(t => t.Loc is Loc.Monster or Loc.Spell or Loc.Field).ToList(), x.Self),
            x => x.Targetable(x.MyMonsters().Where(m => m.FaceUp && x.IsRace(m, "Reptile"))).Any() && x.Targetable(x.Their.FieldCards).Count() >= 2,
            async x => { await x.Target(x.MyMonsters().Where(m => m.FaceUp && x.IsRace(m, "Reptile")), "Destroy which of your Reptiles?"); await x.Target(x.Their.FieldCards, "Destroy which 2 opponent's cards?", 2); });
        ReviveBind("Portable Battery Pack", x => x.My.Grave.Where(c => c.Data.IsMonster && c.Name.Contains("Batteryman") && x.D.CanSpecialSummon(c, x.Me, by: x.Self)), 2, "Special Summon which 2 Batterymen?",
            attack: true, selfWhenAll: true, can: x => x.D.FreeMonsterZones(x.Me) >= 2 && x.My.Grave.Count(c => c.Data.IsMonster && c.Name.Contains("Batteryman")) >= 2);
        Spell("Froggy Forcefield", async x => await x.D.Destroy(x.OppMonsters().Where(m => m.Attack).ToList(), x.Self),
            x => x.Ev is { Kind: EvKind.AttackDeclared, Other: { } t } e && e.Player == x.Opp && t.Controller == x.Me && t.FaceUp && NameOf(t).Contains("Frog") && NameOf(t) != "Frog the Jam");
        Spell("Light of Redemption", async x => { if (x.T0 is { Loc: Loc.Banished } c) await x.D.ToHand(c, x.Self); },
            x => x.My.Lp > 800 && x.Targetable(x.My.Banished.Where(c => c.Data.IsMonster && c.Data.Attribute == "LIGHT")).Any(),
            async x => { x.D.Pay(x.Me, 800, x.Self); await x.Target(x.My.Banished.Where(c => c.Data.IsMonster && c.Data.Attribute == "LIGHT"), "Add which banished LIGHT monster to your hand?"); });
        {
            var s = Spell("Deck Lockdown", async x => { x.Self.Vars["stay"] = 1; });
            s.Forbid = (x, q, c) => x.Self.OnField && x.Self.FaceUp && c != null && c.Loc == Loc.Deck && q is Q.Search or Q.SpecialSummon;
            s.On = async (x, e) => { if (e.Kind == EvKind.Standby && e.Player == x.Me && x.Self.OnField && x.Self.Inc("lock") >= 2) await x.D.Destroy(x.Self, x.Self); };
        }
        {
            var s = Spell("Miniaturize", async x => { if (x.T0 is { Loc: Loc.Monster, FaceUp: true } t) { Tie(x, t); x.Self.Vars["stay"] = 1; } else await Unbound(x); },
                x => x.Targetable(x.D.FaceUpMonsters.Where(m => (m.AsMonster ?? m.Data).Atk > 1000 && m.Data.Level > 0)).Any(),
                async x => await x.Target(x.D.FaceUpMonsters.Where(m => (m.AsMonster ?? m.Data).Atk > 1000 && m.Data.Level > 0), "Miniaturize which monster?"));
            s.Stats = (x, c, st) => { if (c == TiedMonster(x) && x.Self.OnField && x.Self.FaceUp) st.Add(-1000, 0); };
            s.LevelMod = (x, c) => c == TiedMonster(x) && x.Self.OnField && x.Self.FaceUp ? -1 : 0;
            s.On = async (x, e) => { if (e.Kind == EvKind.LeftField && e.Card == TiedMonster(x) && x.Self.OnField) { x.D.Flags.Remove($"tie{x.Self.Uid}"); await x.D.Destroy(x.Self, x.Self); } };
        }
    }
}
