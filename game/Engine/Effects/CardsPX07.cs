namespace PoC.Engine;

// 3.0 expansion, test groups 15-19: Six Samurai, LV monsters, Spell Counters, other counters, Gemini.
public static partial class Scripts
{
    static bool SixSam(Card c) => c.In("Six Samurai");
    static bool OtherSamurai(Ctx x) => x.MyMonsters().Any(m => m != x.Self && m.FaceUp && SixSam(m) && NameOf(m) != NameOf(x.Self));

    /// "You can only control 1 [this card]" (`field`: "there can only be 1 on the field"): 1 face-up one. A second may be Set, but not Summoned,
    /// Flip Summoned or taken. One that turns up all the same (flipped by an attack or effect, exchanged, control going back) is destroyed, and when
    /// both were there negated (Skill Drain) its controller (`field`: the turn player) picks one (Upper Deck rulings for Amazoness Tiger and Gravekeeper's Chief, 2026-12-24).
    /// Call it last: it keeps the script's own Forbid and On.
    static void OnlyOne(Script s, string name, bool field = false)
    {
        var (forbid, on) = (s.Forbid, s.On);
        s.Forbid = (x, q, c) => forbid?.Invoke(x, q, c) == true || c != null && c != x.Self && c.Name == name
            && (q is Q.NormalSummon or Q.SpecialSummon or Q.FlipSummon && (field || (x.D.QueryField >= 0 ? x.D.QueryField : c.Controller) == x.Me)
                || q == Q.ChangeControl && !field && c.FaceUp && c.Controller == x.Opp && !x.D.Returning) && Up(x) && x.D.AsIfGone != x.Self;
        s.On = async (x, e) =>
        {
            if (on != null) await on(x, e);
            if (!Up(x) || x.D.InDamageStep) return;   // flipped by an attack: after damage calculation
            var l = (field ? x.D.FaceUpMonsters : x.MyMonsters().FaceUp()).Where(m => m.Name == name && !x.D.Negated(m)).ToList();
            if (l.Count < 2) return;
            var came = e.Kind is EvKind.Flipped or EvKind.PositionChanged or EvKind.ControlChanged or EvKind.Summoned && l.Contains(e.Card!) ? e.Card : null;
            if ((came ?? l[0]) != x.Self) return;
            var extra = came ?? (field ? await x.D.PickOne(x.D.TurnPlayer, l, $"There can only be 1 {name} on the field: destroy which?", x.Self)
                : await x.Pick(l, $"You can only control 1 {name}: destroy which of your copies?"));   // "destroy which of your": the CPU gives its weakest
            if (extra != null) await x.D.Destroy(extra, x.Self);
        };
    }

    /// "If this card would be destroyed, you can destroy another face-up Six Samurai monster you control instead."
    static void SamuraiShield(Script s, bool anySamurai = false)
    {
        s.DestroyInstead = async (x, battle) =>
        {
            // not one that would be destroyed with it, that can't be destroyed, or (it replaces) that passes it on again
            if (x.D.TurnFlags.Contains("samuraisub")) return false;
            var l = x.MyMonsters().Where(m => m != x.Self && m.FaceUp && SixSam(m) && !x.D.Together.Contains(m) && !x.D.Forbidden(Q.DestroyByEffect, m)).ToList();
            if (l.Count == 0 || !await x.Ask($"Destroy another Six Samurai instead of {x.Self.Name}?")) return false;
            if (await x.Pick(l, "Destroy which Six Samurai instead?") is not { } t) return false;
            x.D.TurnFlags.Add("samuraisub");
            await x.D.Destroy(t, x.Self);
            x.D.TurnFlags.Remove("samuraisub");
            return true;
        };
    }

    /// LV monsters: during your Standby Phase, send this face-up card to the GY to Special Summon `next` from hand or Deck
    /// (not the turn it was Summoned / flipped, when `notFresh`).
    static void LvStandby(Script s, string next, Func<Ctx, bool>? when = null, bool notFresh = false, bool ignore = false)
    {
        var on = s.On;
        s.On = async (x, e) =>
        {
            if (on != null) await on(x, e);
            if (e.Kind != EvKind.Standby || e.Player != x.Me || !Up(x) || (when != null && !when(x)) || (notFresh && x.Self.SummonTurn == x.D.Turn)) return;
            var l = x.Summonable(x.My.Hand.Concat(x.My.Deck).Where(c => c.Name == next), ignore).ToList();
            if (l.Count == 0 || !x.MaySend(x.Self) || !await x.Ask($"Send {x.Self.Name} to the GY to Special Summon {next}?")) return;
            await x.D.ToGrave(x.Self, x.Self);
            await SummonPick(x, l, $"Special Summon {next}", ignore: ignore);
            x.D.Shuffle(x.Me);
        };
    }

    /// It is "your next turn" after the turn kept in this Var.
    static bool NextTurn(Ctx x, string key) => x.Self.Var(key) > 0 && x.Self.Var(key) < x.D.Turn && x.Self.Var(key) >= x.D.Turn - 2;

    /// The face-up cards you can place a Spell Counter on: their own text places them on themselves, it isn't negated, and there is room (max. N).
    static List<Card> SpellHolders(Ctx x) => x.D.FieldCards.Where(c => c.FaceUp && c.Counters("spell") < SpellMax(c.Data) && !x.D.Negated(c)).ToList();
    static int SpellMax(CardData d) => !System.Text.RegularExpressions.Regex.IsMatch(d.Desc, @"(plac(e|ing)|put) \d Spell Counters? on (it|this card)", System.Text.RegularExpressions.RegexOptions.IgnoreCase) ? 0
        : System.Text.RegularExpressions.Regex.Match(d.Desc, @"\(max\. (\d+)\)") is { Success: true } m ? int.Parse(m.Groups[1].Value) : 99;
    static int MySpellCounters(Ctx x) => x.My.FieldCards.Sum(c => c.Counters("spell"));
    /// Remove n Spell Counters from your side of the field (from the cards you pick).
    static async Flow RemoveSpellCounters(Ctx x, int n)
    {
        while (n > 0)
        {
            var l = x.My.FieldCards.Where(c => c.Counters("spell") > 0).ToList();
            if (l.Count == 0) return;
            var c = l.Count == 1 ? l[0] : await x.Pick(l, $"Remove a Spell Counter from which card? ({n} left)");
            if (c == null) return;
            AddCounter(x, c, -1, "spell"); n--;
        }
    }
    static void SpellCountersMax(Script s, int per, int max)
    {
        var on = s.On;
        s.On = async (x, e) =>
        {
            if (on != null) await on(x, e);
            if (CardResolved(x, e) is { } l && l.Card.Data.IsSpell) AddCounter(x, x.Self, Math.Min(per, max - x.Self.Counters("spell")), "spell");
        };
    }

    /// Cloudian: battle-proof, destroyed in face-up Defense; Normal Summoned: 1 Fog Counter per Cloudian on the field.
    static Script NewCloudian(string name, bool battleProof = true)
    {
        var s = S(name);
        s.On = async (x, e) => { if (e.Is(EvKind.Summoned, x.Self) && e.Summoned(SummonKind.Normal, SummonKind.Tribute)) AddCounter(x, x.Self, x.AllMonsters().Count(m => m.FaceUp && NameOf(m).Contains("Cloudian")), "fog"); };
        Cloudian(s, battleProof);
        return s;
    }

    static void CardsPX07(CardDb db)
    {
        // ---------------------------------------------------------------- 15 Six Samurai
        Spell("Shien's Spy", async x => { if (x.T0 is { Loc: Loc.Monster } t && t.Controller == x.Me && await x.D.Borrow(t, x.Opp, x.Self)) x.D.Later(x.D.Turn, Phase.End, async () => { if (t.Valid()) await x.D.GiveBack(t, x.Self); }); },
            x => x.Takeable(x.MyMonsters().FaceUp()).Any() && x.D.FreeMonsterZones(x.Opp) > 0, async x => await x.Target(x.Takeable(x.MyMonsters().FaceUp()), "Give which monster to your opponent?"));
        S("Tenkabito Shien").Forbid = (x, q, c) => q == Q.AffectedByTrap && c == x.Self;
        {
            var s = S("Grandmaster of the Six Samurai");
            s.ProcCan = x => x.Self.Loc == Loc.Hand && x.MyMonsters().Any(m => m.FaceUp && SixSam(m));
            s.Proc = async x => await x.D.SpecialSummon(x.Self, x.Me, await x.D.ChoosePosition(x.Me, x.Self), by: x.Self);
            s.On = async (x, e) =>
            {
                if (e.Is(EvKind.Destroyed, x.Self) && !e.Battle && e.Other?.Controller == x.Opp && e.From == Loc.Monster && x.D.LastSide(x.Self) == x.Me)
                    if (await x.Pick(x.Targetable(x.My.Grave.Where(c => c.Data.IsMonster && SixSam(c))), "Add which Six Samurai from your GY to your hand?") is { } c) await x.D.ToHand(c, x.Self);
            };
            OnlyOne(s, "Grandmaster of the Six Samurai");
        }
        {
            var s = S("The Six Samurai - Irou");
            s.On = async (x, e) => { if (e.Kind == EvKind.DamageStart && e.Card == x.Self && e.Other is { FaceUp: false, Defense: true } t && Up(x) && OtherSamurai(x)) await x.D.Destroy(t, x.Self); };
            SamuraiShield(s);
        }
        {
            var s = EquipStat("Legendary Ebon Steed", 0, (x, m) => SixSam(m));
            s.Stats = (x, c, st) => { if (c == x.Self.EquippedTo) st.Add(200, 200); };
            s.BattleShield = (x, m) => m == x.Self.EquippedTo;
            s.EffectShield = (x, m) => m == x.Self.EquippedTo;
        }
        OnBattleDeath("Shien's Footsoldier", async x =>
        {
            var l = x.My.Deck.Where(c => c.Data.IsMonster && SixSam(c) && c.Data.Level <= 3).ToList();
            if (l.Count > 0 && await x.Ask("Shien's Footsoldier: Special Summon a Level 3 or lower Six Samurai from your Deck?")) { await SummonPick(x, l, "Special Summon which Six Samurai?"); x.D.Shuffle(x.Me); }
        });
        Spell("Return of the Six Samurai", async x =>
        {
            if (x.T0 is not { Loc: Loc.Grave } t || !await x.D.SpecialSummon(t, x.Me, await x.D.ChoosePosition(x.Me, t), by: x.Self)) return;
            var kept = t.SameStay(); x.D.Later(x.D.Turn, Phase.End, async () => { if (kept()) await x.D.Destroy(t, x.Self); });
        }, x => x.D.FreeMonsterZones(x.Me) > 0 && x.Targetable(x.Summonable(x.My.Grave.Where(c => c.Data.IsMonster && SixSam(c)))).Any(),
        async x => await x.Target(x.Summonable(x.My.Grave.Where(c => c.Data.IsMonster && SixSam(c))), "Special Summon which Six Samurai?"));
        foreach (var (name, faceUp) in new[] { ("The Six Samurai - Yaichi", false), ("The Six Samurai - Kamon", true) })
        {
            var s = S(name);
            s.OncePerTurn = true;
            IEnumerable<Card> T(Ctx x) => x.AllSpells().Where(c => c.FaceUp == faceUp && c != x.Self);
            s.Can = x => Up(x) && !x.AttackedThisTurn(x.Self) && OtherSamurai(x) && x.Targetable(T(x)).Any();
            s.Cost = async x => { x.Self.Vars["noatk"] = x.D.Turn; await x.Target(T(x), "Destroy which Spell/Trap?"); };
            s.Run = async x => { if (OtherSamurai(x) && x.T0 is { } t && t.Loc is Loc.Spell or Loc.Field) await x.D.Destroy(t, x.Self); };
            s.Forbid = (x, q, c) => q == Q.Attack && c == x.Self && x.Self.Var("noatk") == x.D.Turn;
            SamuraiShield(s);
        }
        {
            var s = S("Shien's Castle of Mist");
            s.CalcAtk = (x, c, vs, atk) => vs != null && x.D.Attacker == c && x.D.AttackTarget == vs && SixSam(vs) && x.Self.Loc == Loc.Field ? atk - 500 : atk;
        }
        S("Swift Samurai Storm!").On = async (x, e) =>
        {
            if (e.Kind == EvKind.AfterDamage && x.Self.OnField && x.Self.FaceUp && x.Self.Var("storm") != x.D.Turn
                && new[] { e.Card, e.Other }.Any(m => m != null && m.Controller == x.Me && SixSam(m)))
            { x.Self.Vars["storm"] = x.D.Turn; foreach (var m in x.MyMonsters().Where(m => m.FaceUp && SixSam(m))) x.Boost(m, 300); }
        };
        {
            var s = S("Great Shogun Shien");
            s.ProcCan = x => x.Self.Loc == Loc.Hand && x.MyMonsters().Count(m => m.FaceUp && SixSam(m)) >= 2;
            s.Proc = async x => await x.D.SpecialSummon(x.Self, x.Me, await x.D.ChoosePosition(x.Me, x.Self), by: x.Self);
            s.On = async (x, e) => { if (e.Kind == EvKind.Activated && e.Link is { IsCardActivation: true } l && l.Player == x.Opp && !l.Card.Data.IsMonster && Up(x)) x.D.Flags[$"shien{x.Opp}"] = x.D.Turn; };
            s.Forbid = (x, q, c) => q == Q.Activate && Up(x) && c != null && c.Controller == x.Opp && !c.Data.IsMonster && c.Loc is not (Loc.Monster or Loc.Grave) && !(c.OnField && c.FaceUp) && x.D.Flags.GetValueOrDefault($"shien{x.Opp}") == x.D.Turn;
            SamuraiShield(s);
        }
        {
            var s = S("The Six Samurai - Yariza");
            s.Allow = (x, q, c) => q == Q.DirectAttack && c == x.Self && OtherSamurai(x);
            SamuraiShield(s);
        }
        {
            var s = S("The Six Samurai - Nisashi");
            s.Allow = (x, q, c) => q == Q.DoubleAttack && c == x.Self && OtherSamurai(x);
            SamuraiShield(s);
        }
        {
            var s = S("The Six Samurai - Zanji");
            s.On = async (x, e) => { if (e.Kind == EvKind.AfterDamage && e.Card == x.Self && e.Other is { Loc: Loc.Monster } t && Up(x) && OtherSamurai(x)) await x.D.Destroy(t, x.Self); };
            SamuraiShield(s);
        }
        Spell("Breakthrough!", async x =>
        {
            if (x.T0 is not { Loc: Loc.Monster } sel) return;
            var stay = sel.SameStay();
            int me = x.Me, turn = x.D.Turn; var d = x.D;
            d.Watch(turn, async e =>
            {
                if (e.Kind == EvKind.BattleDestroyedMonster && e.Card == sel && stay() && d.LoserOf(e) == 1 - me)
                    d.LingerAllow(turn, (q, c, p) => q == Q.DirectAttack && c != null && c.Controller == me && (SixSam(c) || NameOf(c) == "Great Shogun Shien"));
            });
        }, x => x.Targetable(x.MyMonsters().Where(m => m.FaceUp && SixSam(m))).Any(), async x => await x.Target(x.MyMonsters().Where(m => m.FaceUp && SixSam(m)), "Select which Six Samurai?"));
        Spell("Backs to the Wall", async x =>
        {
            while (x.D.FreeMonsterZones(x.Me) > 0)
            {
                var have = x.MyMonsters().Select(m => NameOf(m)).ToHashSet();
                var l = x.My.Grave.Where(c => c.Data.IsMonster && SixSam(c) && !have.Contains(c.Name) && x.D.CanSpecialSummon(c, x.Me, by: x.Self)).GroupBy(c => c.Name).Select(g => g.First()).ToList();
                if (l.Count == 0 || await x.Pick(l, "Special Summon which Six Samurai?") is not { } c) break;
                await x.D.SpecialSummon(c, x.Me, await x.D.ChoosePosition(x.Me, c), by: x.Self);
            }
        }, x => x.My.Lp > 100 && x.D.FreeMonsterZones(x.Me) > 0 && x.Summonable(x.My.Grave.Where(c => c.Data.IsMonster && SixSam(c))).Any(c => !x.MyMonsters().Any(m => NameOf(m) == c.Name)),
        async x => { x.D.Pay(x.Me, x.My.Lp - 100, x.Self); await Flow.Done; });
        {
            var s = S("Enishi, Shien's Chancellor");
            s.NoNormalSummon = true;   // "must be Special Summoned by ...": the engine's proper-Summon rule (Duel.NeedsProper) handles revives
            s.ProcCan = x => x.Self.Loc == Loc.Hand && x.My.Grave.Count(c => c.Data.IsMonster && SixSam(c)) >= 2 && CanBanishGrave(x);
            s.Proc = async x =>
            {
                foreach (var c in await x.PickN(x.My.Grave.Where(c => c.Data.IsMonster && SixSam(c)), 2, 2, "Banish 2 Six Samurai from your GY")) await x.D.Banish(c, x.Self);
                await x.D.SpecialSummon(x.Self, x.Me, await x.D.ChoosePosition(x.Me, x.Self), by: x.Self);
            };
            s.OncePerTurn = true;
            s.Can = x => Up(x) && !x.AttackedThisTurn(x.Self) && x.Targetable(x.D.FaceUpMonsters).Any();
            s.Cost = async x => { x.Self.Vars["noatk"] = x.D.Turn; await x.Target(x.D.FaceUpMonsters, "Destroy which face-up monster?"); };
            s.Run = async x => { if (x.T0 is { Loc: Loc.Monster } t) await x.D.Destroy(t, x.Self); };
            s.Forbid = (x, q, c) => q == Q.Attack && c == x.Self && x.Self.Var("noatk") == x.D.Turn;
        }
        Spell("Double-Edged Sword Technique", async x =>
        {
            var up = new List<Card>();
            foreach (var t in x.T.Where(t => t.Loc == Loc.Grave).Take(x.D.FreeMonsterZones(x.Me))) if (await x.D.SpecialSummon(t, x.Me, false, by: x.Self)) up.Add(t);
            int me = x.Me; var kept = up.ToDictionary(m => m, m => m.SameStay());
            x.D.Later(x.D.Turn, Phase.End, async () =>
            {
                var on = up.Where(m => kept[m]()).ToList();
                var atk = on.ToDictionary(m => m, m => x.Atk(m));
                await x.D.Destroy(on, x.Self);
                int dmg = on.Where(m => !kept[m]()).Sum(m => atk[m]);   // "destroy them, and if you do"
                if (dmg > 0) await x.D.Damage(me, dmg, x.Self);
            });
        }, x => x.D.FreeMonsterZones(x.Me) >= 2 && x.Targetable(x.Summonable(x.My.Grave.Where(c => c.Data.IsMonster && SixSam(c)))).Count() >= 2,
        async x => await x.Target(x.Summonable(x.My.Grave.Where(c => c.Data.IsMonster && SixSam(c))), "Special Summon which 2 Six Samurai?", 2));
        S("Swiftstrike Armor").On = async (x, e) =>
        {
            if (e.Kind != EvKind.Drew || e.Player != x.Me || e.Arg == 0 || !x.Self.OnField || !x.Self.FaceUp) return;
            foreach (var c in (e.Cards ?? new()).Where(c => c.Loc == Loc.Hand && c.Data.IsMonster && SixSam(c)).ToList())
                if (x.D.FreeMonsterZones(x.Me) > 0 && await x.Ask($"Swiftstrike Armor: reveal {c.Name} and Special Summon it?")) { x.D.Reveal(x.Opp, c); await x.D.SpecialSummon(c, x.Me, await x.D.ChoosePosition(x.Me, c), by: x.Self); }
        };
        {
            var s = Union("Spirit of the Six Samurai", (x, m) => SixSam(m), effectsToo: true);
            s.Stats = (x, c, st) => { if (c == x.Self.EquippedTo && x.Self.Var("union") == 1) st.Add(500, 500); };
            s.On = async (x, e) => { if (e.Kind == EvKind.BattleDestroyedMonster && e.Card == x.Self.EquippedTo && x.Self.Var("union") == 1 && x.BeatTheirs(e)) await x.D.Draw(x.Me, 1); };
        }
        Spell("Cunning of the Six Samurai", async x => { if (x.T0 is { Loc: Loc.Grave } t) await x.D.SpecialSummon(t, x.Me, await x.D.ChoosePosition(x.Me, t), by: x.Self); },
            x => !x.D.Necrovalley() && x.MyMonsters().Any(m => m.FaceUp && SixSam(m) && x.MaySend(m)) && x.Targetable(x.Summonable(x.D.Players.SelectMany(p => p.Grave).Concat(x.MyMonsters().Where(m => m.FaceUp && x.MaySend(m))).Where(c => c.Data.IsMonster && SixSam(c)))).Any(),   // the one sent can be the target
            async x =>
            {
                if (await x.Pick(x.MyMonsters().Where(m => m.FaceUp && SixSam(m) && x.MaySend(m)), "Send which Six Samurai to the GY?") is { } c) await x.D.ToGrave(c, x.Self);
                await x.Target(x.D.Players.SelectMany(p => p.Grave).Where(c => c.Data.IsMonster && SixSam(c) && x.D.CanSpecialSummon(c, x.Me, by: x.Self)), "Special Summon which Six Samurai?");
            });
        {
            var s = S("Six Samurai United");
            s.On = async (x, e) =>
            {
                if (e.Kind == EvKind.Summoned && (SummonKind)e.Arg != SummonKind.Flip && e.Card is { } m && SixSam(m) && x.Self.OnField && x.Self.FaceUp && x.Self.Counters("bushido") < 2)
                {
                    // "monster(s)": those one effect Summons together count once
                    int by = x.D.Resolving is { } r ? r.GetHashCode() : 0;
                    if (by != 0 && x.Self.Var("bushby") == by) return;
                    x.Self.Vars["bushby"] = by; AddCounter(x, x.Self, 1, "bushido");
                }
            };
            s.AddFx(f =>
            {
                f.Label = "Draw";
                f.Can = x => x.MaySend(x.Self) && x.Self.Counters("bushido") > 0 && CanDraw(x, x.Self.Counters("bushido"));
                f.Cost = async x => { x.N = x.Self.Counters("bushido"); await x.D.ToGrave(x.Self, x.Self); };
                f.Run = async x => await x.D.Draw(x.Link!.Player, x.N);
            });
        }

        // ---------------------------------------------------------------- 16 LV monsters
        {
            var s = S("Mystic Swordsman LV4");
            s.NoNormalSummon = false; s.SetOnly = true;
            LevelUp(s, "Mystic Swordsman LV6");
            StartDamageKill(s, faceDown: true);
            s.Note = "It can be Set (its Normal Summon is blocked, its Set is not).";
        }
        {
            var s = Flip("Dark Mimic LV1", x => x.D.Draw(x.Me, 1));
            LvStandby(s, "Dark Mimic LV3");
        }
        S("Dark Mimic LV3").Track = (x, e) => { if (e.Is(EvKind.Summoned, x.Self)) x.D.Flags[$"mimic{x.Self.Uid}"] = x.Self.SummonedBy == "Dark Mimic LV1" ? 1 : 0; };
        S("Dark Mimic LV3").On = async (x, e) =>
        {
            if (e.Is(EvKind.LeftField, x.Self) && !e.Battle) x.D.Flags.Remove($"mimic{x.Self.Uid}");   // that Summon is over
            if (e.Is(EvKind.Destroyed, x.Self) && e.Battle && x.Self.Loc == Loc.Grave) await x.D.Draw(x.Me, x.D.Flags.Remove($"mimic{x.Self.Uid}", out var lv1) && lv1 == 1 ? 2 : 1);
        };
        {
            var s = S("Ultimate Insect LV1");
            s.Forbid = (x, q, c) => q == Q.AffectedBySpell && c == x.Self;
            LvStandby(s, "Ultimate Insect LV3", notFresh: true);
        }
        foreach (var (name, next, by, minus, def) in new[] { ("Ultimate Insect LV3", "Ultimate Insect LV5", "Ultimate Insect LV1", 300, false), ("Ultimate Insect LV5", "Ultimate Insect LV7", "Ultimate Insect LV3", 500, false), ("Ultimate Insect LV7", "", "Ultimate Insect LV5", 700, true) })
        {
            var s = S(name);
            s.Stats = (x, c, st) => { if (Up(x) && x.Self.SummonedBy == by && c.Controller == x.Opp) st.Add(-minus, def ? -minus : 0); };
            if (next.Length > 0) LvStandby(s, next, notFresh: true);
        }
        {
            var s = S("Mystic Swordsman LV6");
            s.NoNormalSummon = false; s.SetOnly = true;
            s.On = async (x, e) =>
            {
                if (e.Kind != EvKind.DamageStart || e.Card != x.Self || e.Other is not { FaceUp: false, Defense: true } t || !Up(x)) return;
                bool top = !x.D.Forbidden(Q.DestroyByEffect, t) && !x.D.Unaffected(t, x.Self) && await x.Ask("Mystic Swordsman LV6: put the destroyed monster on top of your opponent's Deck instead of the GY?");
                await x.D.Destroy(new[] { t }, x.Self, to: top ? Loc.Deck : Loc.Grave);
            };
        }
        {
            var s = S("Silent Magician LV4");
            s.Stats = (x, c, st) => { if (c == x.Self) st.Add(500 * x.Self.Counters("spell"), 0); };
            s.On = async (x, e) =>
            {
                if (e.Kind == EvKind.Drew && e.Player == x.Opp && Up(x) && x.Self.Counters("spell") < 5) AddCounter(x, x.Self, 1, "spell");
                if (x.Self.Counters("spell") < 5) x.Self.Vars.Remove("five"); else if (x.Self.Var("five") == 0) x.Self.Vars["five"] = x.D.Turn;
            };
            LvStandby(s, "Silent Magician LV8", when: x => x.Self.Counters("spell") >= 5 && NextTurn(x, "five"), ignore: false);
        }
        {
            var s = S("Silent Magician LV8");
            s.NoNormalSummon = true;
            s.SummonOk = (x, by, k) => by?.Name == "Silent Magician LV4";
            s.Forbid = (x, q, c) => q == Q.AffectedBySpell && c == x.Self && x.D.Affecting?.Controller == x.Opp;
        }
        // Allure Queen: equip 1 opponent's monster (Level limit) to this card; it takes the battle destruction instead.
        Script Allure(string name, int maxLv, string? needBy, string? next)
        {
            var s = S(name);
            static Card? Held(Ctx x) => x.D.EquipsOf(x.Self).FirstOrDefault(e => e.Var("allure") == x.Self.Uid + 1);
            IEnumerable<Card> Prey(Ctx x) => x.Targetable(x.OppMonsters().Where(m => !m.IsToken && (maxLv == 99 || m.FaceUp && x.D.Level(m) <= maxLv)));
            s.OncePerTurn = true;
            s.Can = x => Up(x) && x.D.Phase is Phase.Main1 or Phase.Main2 && (needBy == null || x.Self.SummonedBy == needBy) && Held(x) == null && x.My.FreeSpellZones > 0 && Prey(x).Any();
            s.Cost = async x => await x.Target(Prey(x), "Equip which monster to this card?");
            s.Run = async x =>
            {
                if (x.T0 is not { Loc: Loc.Monster } t || t.Controller != x.Opp || !Up(x) || x.D.Unaffected(t, x.Self) || !x.D.Place(t, x.Me, Loc.Spell)) return;
                t.FaceUp = true; t.Vars["allure"] = x.Self.Uid + 1;
                await x.D.Equip(t, x.Self);
            };
            s.DestroyInstead = async (x, battle) => { if (!battle || Held(x) is not { } e) return false; await x.D.Destroy(e, x.Self); return true; };
            if (next != null) LvStandby(s, next, when: x => Held(x) != null);
            return s;
        }
        Allure("Allure Queen LV3", 3, null, "Allure Queen LV5");
        Allure("Allure Queen LV5", 5, "Allure Queen LV3", "Allure Queen LV7");
        Allure("Allure Queen LV7", 99, "Allure Queen LV5", null);
        // Dark Lucius: monsters it destroys by battle are negated (LV8: banished too).
        foreach (var (name, need, next) in new[] { ("Dark Lucius LV4", (string?)null, "Dark Lucius LV6"), ("Dark Lucius LV6", "Dark Lucius LV4", "Dark Lucius LV8"), ("Dark Lucius LV8", "Dark Lucius LV6", (string?)null) })
        {
            var s = S(name);
            bool on(Ctx x) => need == null || x.Self.SummonedBy == need;
            s.On = async (x, e) =>
            {
                if (e.Kind == EvKind.BattleDestroyedMonster && e.Card == x.Self && on(x) && e.Other is { } v && x.BeatTheirs(e))
                {
                    if (need == null || v.Data.IsEffect) x.Self.Vars["lucius"] = x.D.Turn;   // LV6: after it negated an effect
                }
            };
            s.BattleNegate = (x, w, d) => w == x.Self && on(x) && d.Controller == x.Opp;
            if (next == null) s.BattleBanish = (x, d) => on(x) && d.Controller == x.Opp;
            if (next != null) LvStandby(s, next, when: x => NextTurn(x, "lucius"));
        }

        // ---------------------------------------------------------------- 17 Spell Counters
        {
            var s = S("Apprentice Magician");
            s.On = async (x, e) =>
            {
                if (e.Is(EvKind.Summoned, x.Self) && x.Targetable(SpellHolders(x)).Any())
                    if (await x.Pick(x.Targetable(SpellHolders(x)), "Place a Spell Counter on which card?") is { } t) AddCounter(x, t, 1, "spell");
                IEnumerable<Card> Casters() => x.Summonable(x.My.Deck.Where(c => c.Data.IsMonster && c.Data.Race == "Spellcaster" && c.Data.Level <= 2));
                if (e.Is(EvKind.Destroyed, x.Self) && e.Battle && x.Self.Loc is Loc.Grave or Loc.Banished && x.D.FreeMonsterZones(x.Me) > 0 && Casters().Any()
                    && await x.Ask("Apprentice Magician: Special Summon a Level 2 or lower Spellcaster face-down?"))
                {
                    var c = await x.Pick(Casters(), "Which Spellcaster?");
                    if (c != null) await x.D.SpecialSummon(c, x.Me, true, faceUp: false, by: x.Self);
                    x.D.Shuffle(x.Me);
                }
            };
        }
        {
            var s = Spell("Pitch-Black Power Stone", x => Flow.Done, null, async x => { x.Self.Vars["stone"] = 1; AddCounter(x, x.Self, 3, "spell"); });
            s.AddFx(f =>
            {
                f.Label = "Move a Spell Counter"; f.Speed = 2; f.OncePerTurn = true;
                f.Can = x => x.D.TurnPlayer == x.Me && x.Self.Counters("spell") > 0 && !x.D.Chain.Any(l => l.Card == x.Self) && x.Targetable(SpellHolders(x).Where(c => c != x.Self)).Any();
                f.Cost = async x => await x.Target(SpellHolders(x).Where(c => c != x.Self), "Move a Spell Counter to which card?");
                f.Run = async x =>
                {
                    if (!x.Self.OnField || !x.Self.FaceUp || x.Self.Counters("spell") == 0 || x.T0 is not { } t || !SpellHolders(x).Contains(t)) return;
                    AddCounter(x, x.Self, -1, "spell"); AddCounter(x, t, 1, "spell");
                };
            });
            // whatever removed the last one (a cost, Exhausting Spell)
            s.On = async (x, e) => { if (x.Self.OnField && x.Self.FaceUp && x.Self.Var("stone") == 1 && x.Self.Counters("spell") == 0) await x.D.Destroy(x.Self, x.Self); };
        }
        Spell("Mega Ton Magical Cannon", async x => await x.D.Destroy(x.Their.FieldCards.ToList(), x.Self), x => MySpellCounters(x) >= 10 && x.Their.FieldCards.Any(), async x => await RemoveSpellCounters(x, 10));
        {
            var s = S("Magical Marionette");
            SpellCountersMax(s, 1, 99);
            s.Stats = (x, c, st) => { if (c == x.Self) st.Add(200 * x.Self.Counters("spell"), 0); };
            s.Can = x => Up(x) && x.Self.Counters("spell") >= 2 && x.Targetable(x.AllMonsters()).Any();
            s.Cost = async x => { AddCounter(x, x.Self, -2, "spell"); await x.Target(x.AllMonsters(), "Destroy which monster?"); };
            s.Run = async x => { if (x.T0 is { Loc: Loc.Monster } t) await x.D.Destroy(t, x.Self); };
        }
        Spell("Exhausting Spell", async x => { foreach (var c in x.D.FieldCards.Where(c => c.Counters("spell") > 0)) AddCounter(x, c, -c.Counters("spell"), "spell"); }, x => x.D.FieldCards.Any(c => c.Counters("spell") > 0));
        {
            var s = S("Skilled White Magician");
            SpellCounters(s);
            s.Can = x => Up(x) && x.Self.Counters("spell") >= 3 && !x.D.Forbidden(Q.Tribute, x.Self) && x.My.Hand.Concat(x.My.Deck).Concat(x.My.Grave).Any(c => c.Name == "Buster Blader" && x.D.CanSpecialSummon(c, x.Me, by: x.Self, ignoreZones: true));
            s.Cost = async x => await x.D.Tribute(x.Self, x.Self);
            s.Run = async x => { await SummonPick(x, x.My.Hand.Concat(x.My.Deck).Concat(x.My.Grave).Where(c => c.Name == "Buster Blader"), "Special Summon Buster Blader"); x.D.Shuffle(x.Me); };
        }
        Flip("Magical Plant Mandragola", async x => { foreach (var c in SpellHolders(x)) AddCounter(x, c, 1, "spell"); });
        {
            var s = S("Armor Exe");
            s.Forbid = (x, q, c) => q == Q.Attack && c == x.Self && x.Self.SummonTurn == x.D.Turn;
            s.On = async (x, e) =>
            {
                if (e.Kind != EvKind.Standby || !Up(x)) return;
                if (MySpellCounters(x) > 0 && await x.Ask("Armor Exe: remove 1 Spell Counter from your side of the field (or it is destroyed)?")) await RemoveSpellCounters(x, 1);
                else await x.D.Destroy(x.Self, x.Self);
            };
        }
        Spell("Miracle Restoring", async x => { if (x.T0 is { Loc: Loc.Grave } t) await x.D.SpecialSummon(t, x.Me, await x.D.ChoosePosition(x.Me, t), by: x.Self); },
            x => MySpellCounters(x) >= 2 && x.D.FreeMonsterZones(x.Me) > 0 && x.Targetable(x.Summonable(x.My.Grave.Where(c => c.Name is "Dark Magician" or "Buster Blader"))).Any(),
            async x => { await RemoveSpellCounters(x, 2); await x.Target(x.Summonable(x.My.Grave.Where(c => c.Name is "Dark Magician" or "Buster Blader")), "Special Summon which monster?"); });
        Spell("Anti-Spell", async x => await x.D.Negate(x.Ev!.Link!),
            x => x.Ev is { Kind: EvKind.Activated, Link: { IsCardActivation: true } l } && l.Card.Data.IsSpell && MySpellCounters(x) >= 2, async x => await RemoveSpellCounters(x, 2));
        {
            var s = S("Legendary Flame Lord");
            SpellCountersMax(s, 1, 99);
            s.Can = x => Up(x) && x.Self.Counters("spell") >= 3;
            s.Cost = async x => AddCounter(x, x.Self, -3, "spell");
            s.Run = async x => await x.D.Destroy(x.AllMonsters().Where(m => m != x.Self).ToList(), x.Self);
        }
        S("Tower of Babel").On = async (x, e) =>
        {
            var l = CardResolved(x, e) is { } k && k.Card.Data.IsSpell ? k : null;
            if (l != null) AddCounter(x, x.Self, 1, "spell");
            if (!x.Self.OnField || x.Self.Counters("spell") < 4) return;   // the 4th by Apprentice Magician...: destroyed, no Spell Card to pay for
            await x.D.Destroy(x.Self, x.Self); if (l != null && x.Self.Loc != Loc.Spell) await x.D.Damage(l.Player, 3000, x.Self);
        };
        {
            var s = S("Blast Magician");
            SpellCountersMax(s, 1, 99);
            s.Can = x => Up(x) && x.Self.Counters("spell") > 0 && x.Targetable(x.D.FaceUpMonsters.Where(m => x.Atk(m) <= 700 * x.Self.Counters("spell"))).Any();
            s.Cost = async x =>
            {
                int max = x.Self.Counters("spell"), min = Enumerable.Range(1, max).First(i => x.Targetable(x.D.FaceUpMonsters.Where(m => x.Atk(m) <= 700 * i)).Any());   // enough for some target
                int n = max - await x.D.ChooseText(x.Me, "Remove how many Spell Counters?", Enumerable.Range(min, max - min + 1).Reverse().Select(i => $"{i} (ATK {700 * i} or less)").ToList(), x.Self);
                AddCounter(x, x.Self, -n, "spell");
                await x.Target(x.D.FaceUpMonsters.Where(m => x.Atk(m) <= 700 * n), "Destroy which monster?");
            };
            s.Run = async x => { if (x.T0 is { Loc: Loc.Monster } t) await x.D.Destroy(t, x.Self); };
        }
        {
            var s = S("Mythical Beast Cerberus");
            SpellCountersMax(s, 1, 99);
            s.Stats = (x, c, st) => { if (c == x.Self) st.Add(500 * x.Self.Counters("spell"), 0); };
            var on = s.On;
            s.On = async (x, e) =>
            {
                if (on != null) await on(x, e);
                if (e.Kind == EvKind.AfterDamage && (e.Card == x.Self || e.Other == x.Self)) x.Self.Vars["fought"] = x.D.Turn;
                if (e.Kind == EvKind.BattleEnd && x.Self.Var("fought") == x.D.Turn && Up(x)) AddCounter(x, x.Self, -x.Self.Counters("spell"), "spell");
            };
        }
        {
            var s = S("Dark Red Enchanter");
            SpellCountersMax(s, 1, 99);
            var on = s.On;
            s.On = async (x, e) => { if (on != null) await on(x, e); if (e.Is(EvKind.Summoned, x.Self) && e.Summoned(SummonKind.Normal, SummonKind.Tribute)) AddCounter(x, x.Self, 2, "spell"); };
            s.Stats = (x, c, st) => { if (c == x.Self) st.Add(300 * x.Self.Counters("spell"), 0); };
            s.OncePerTurn = true;
            s.Can = x => Up(x) && x.Self.Counters("spell") >= 2 && x.Their.Hand.Count > 0;
            s.Cost = async x => AddCounter(x, x.Self, -2, "spell");
            s.Run = async x => { if (x.Their.Hand.Count > 0) await x.D.Discard(x.Opp, new[] { x.Their.Hand[x.D.Rng.Int(x.Their.Hand.Count)] }, x.Self, random: true); };
        }
        {
            var s = S("Magical Exemplar");
            SpellCountersMax(s, 2, 99);
            s.OncePerTurn = true;
            static List<Card> Casters(Ctx x) => x.Summonable(x.My.Hand.Concat(x.My.Grave).Where(c => c.Data.IsMonster && c.Data.Race == "Spellcaster")).ToList();
            s.Can = x => Up(x) && x.Self.Counters("spell") > 0 && x.D.FreeMonsterZones(x.Me) > 0 && Casters(x).Any(c => x.D.Level(c) <= x.Self.Counters("spell"));
            s.Cost = async x =>
            {
                var lvs = Casters(x).Select(c => x.D.Level(c)).Where(l => l <= x.Self.Counters("spell")).Distinct().OrderBy(l => l).ToList();
                x.N = lvs[await x.D.ChooseText(x.Me, "Remove how many Spell Counters?", lvs.Select(l => l.ToString()).ToList(), x.Self)];
                AddCounter(x, x.Self, -x.N, "spell");
            };
            s.Run = async x => await SummonPick(x, Casters(x).Where(c => x.D.Level(c) == x.N), $"Special Summon a Level {x.N} Spellcaster");
        }
        {
            var s = GeminiCard("Dark Valkyria");
            s.Stats = (x, c, st) => { if (c == x.Self) st.Add(300 * x.Self.Counters("spell"), 0); };
            s.AddFx(f =>
            {
                f.Label = "Place a Spell Counter";
                f.Can = x => GeminiOn(x) && x.Self.Var("valk") == 0;
                f.Cost = x => { x.Self.Vars["valk"] = 1; return Flow.Done; };
                f.Run = x => { if (GeminiOn(x)) AddCounter(x, x.Self, 1, "spell"); return Flow.Done; };
            });
            s.AddFx(f =>
            {
                f.Label = "Remove a Spell Counter: destroy";
                f.Can = x => GeminiOn(x) && x.Self.Counters("spell") > 0 && x.Targetable(x.AllMonsters()).Any();
                f.Cost = async x => { AddCounter(x, x.Self, -1, "spell"); await x.Target(x.AllMonsters(), "Destroy which monster?"); };
                f.Run = async x => { if (x.T0 is { Loc: Loc.Monster } t) await x.D.Destroy(t, x.Self); };
            });
        }

        // ---------------------------------------------------------------- 18 other counters
        foreach (var (name, n, coin) in new[] { ("B.E.S. Big Core", 3, false), ("B.E.S. Covered Core", 2, true) })
        {
            var s = S(name);
            s.Forbid = (x, q, c) => q == Q.DestroyByBattle && c == x.Self;
            s.On = async (x, e) =>
            {
                if (e.Is(EvKind.Summoned, x.Self) && e.Summoned(SummonKind.Normal, SummonKind.Tribute)) AddCounter(x, x.Self, n);
                if (e.Kind != EvKind.AfterDamage || (e.Card != x.Self && e.Other != x.Self) || !Up(x)) return;
                if (x.Self.Counters() == 0) { await x.D.Destroy(x.Self, x.Self); return; }
                if (!coin || !await x.D.CallCoin(x.Me, x.Self)) AddCounter(x, x.Self, -1);
            };
        }
        {
            var s = S("Miracle Jurassic Egg");
            s.Forbid = (x, q, c) => q == Q.Banish && c == x.Self && Up(x);
            s.On = async (x, e) => { if (e.Kind == EvKind.ToGrave && e.Card is { } d && d.Owner == x.Me && d.Data.IsMonster && d.Data.Race == "Dinosaur" && Up(x) && x.Self.Var("eggs") != e.Group) { x.Self.Vars["eggs"] = e.Group; AddCounter(x, x.Self, 2); } };
            s.Can = x => Up(x) && x.MayTribute() && x.Summonable(x.My.Deck.Where(c => c.Data.IsMonster && c.Data.Race == "Dinosaur" && c.Data.Level <= x.Self.Counters())).Any();
            s.Cost = async x => { x.N = x.Self.Counters(); await x.D.Tribute(x.Self, x.Self); };
            s.Run = async x => { await SummonPick(x, x.My.Deck.Where(c => c.Data.IsMonster && c.Data.Race == "Dinosaur" && c.Data.Level <= x.N), "Special Summon which Dinosaur?"); x.D.Shuffle(x.Me); };
        }
        Spell("Ambush Fangs", async x =>
        {
            x.D.AttackNegated = true; x.D.TurnFlags.Add("endbattle");
            if (x.D.AttackerStays && x.Ev?.Card is { Loc: Loc.Monster } a) AddCounter(x, a, 1, "venom");
        }, x => x.Ev is { Kind: EvKind.AttackDeclared, Other: { } t } e && e.Player == x.Opp && t.Controller == x.Me && t.FaceUp && t.In("Venom"));
        Spell("Fog Control", async x => { if (await x.Pick(x.D.FaceUpMonsters, "Place 3 Fog Counters on which monster?") is { } t) AddCounter(x, t, 3, "fog"); },
            x => x.MyTributes().Any(m => m.FaceUp && NameOf(m).Contains("Cloudian")) && x.D.FaceUpMonsters.Count() > 1,   // one is left to place them on
            async x => { if (await x.Pick(x.MyTributes().Where(m => m.FaceUp && NameOf(m).Contains("Cloudian")), "Tribute which Cloudian?") is { } c) await x.D.Tribute(c, x.Self); });
        {
            var s = NewCloudian("Cloudian - Altus");
            s.Can = x => Up(x) && x.D.FieldCards.Sum(c => c.Counters("fog")) >= 3 && x.Their.Hand.Count > 0;
            s.Cost = async x => { for (int i = 0; i < 3; i++) if (await x.Pick(x.D.FieldCards.Where(c => c.Counters("fog") > 0), "Remove a Fog Counter from which card?") is { } c) AddCounter(x, c, -1, "fog"); };
            s.Run = async x => { if (x.Their.Hand.Count > 0) await x.D.Discard(x.Opp, new[] { x.Their.Hand[x.D.Rng.Int(x.Their.Hand.Count)] }, x.Self, random: true); };
        }
        {
            var s = NewCloudian("Cloudian - Acid Cloud");
            s.Can = x => Up(x) && x.Self.Counters("fog") >= 2 && x.AllSpells().Any();
            s.Cost = async x => AddCounter(x, x.Self, -2, "fog");
            s.Run = async x => { if (await x.Pick(x.AllSpells(), "Destroy which Spell/Trap?") is { } t) await x.D.Destroy(t, x.Self); };
        }
        {
            var s = NewCloudian("Cloudian - Cirrostratus");
            s.Can = x => Up(x) && x.Self.Counters("fog") >= 2 && x.AllMonsters().Any();
            s.Cost = async x => AddCounter(x, x.Self, -2, "fog");
            s.Run = async x => { if (await x.Pick(x.AllMonsters(), "Destroy which monster?") is { } t) await x.D.Destroy(t, x.Self); };
        }
        {
            var s = NewCloudian("Cloudian - Turbulence");
            IEnumerable<Card> Balls(Ctx x) => x.My.Deck.Concat(x.My.Grave).Concat(x.Their.Grave).Where(c => c.Name == "Cloudian - Smoke Ball" && x.D.CanSpecialSummon(c, x.Me, by: x.Self));
            s.Can = x => Up(x) && x.Self.Counters("fog") >= 1 && x.D.FreeMonsterZones(x.Me) > 0 && Balls(x).Any();
            s.Cost = async x => AddCounter(x, x.Self, -1, "fog");
            s.Run = async x => { await SummonPick(x, Balls(x), "Special Summon which Cloudian - Smoke Ball?"); x.D.Shuffle(x.Me); };
        }
        S("Cloudian Squall").On = async (x, e) => { if (e.Kind == EvKind.Standby && e.Player == x.Me && x.Self.OnField && x.Self.FaceUp) foreach (var m in x.D.FaceUpMonsters) AddCounter(x, m, 1, "fog"); };
        {
            var s = S("Des Mosquito");
            s.On = async (x, e) => { if (e.Is(EvKind.Summoned, x.Self) && (SummonKind)e.Arg != SummonKind.Flip) AddCounter(x, x.Self, 2); };
            s.Stats = (x, c, st) => { if (c == x.Self) st.Add(500 * x.Self.Counters(), 0); };
            s.DestroyInstead = async (x, battle) => { if (!battle || x.Self.Counters() == 0) return false; AddCounter(x, x.Self, -1); return true; };
        }
        {
            var s = S("Metal Shooter");
            s.On = async (x, e) => { if (e.Is(EvKind.Summoned, x.Self) && e.Summoned(SummonKind.Normal, SummonKind.Tribute)) AddCounter(x, x.Self, 2); };
            s.Stats = (x, c, st) => { if (c == x.Self) st.Add(800 * x.Self.Counters(), 0); };
            s.DestroyInstead = async (x, battle) => { if (battle || x.Self.Counters() == 0) return false; AddCounter(x, x.Self, -1); return true; };
        }
        {
            var s = S("Cloudian - Storm Dragon");
            Cloudian(s);
            s.NoNormalSummon = true;
            s.SummonOk = (x, by, k) => by == x.Self;
            s.ProcCan = x => x.Self.Loc == Loc.Hand && x.My.Grave.Any(c => c.Data.IsMonster && NameOf(c).Contains("Cloudian")) && CanBanishGrave(x);
            s.Proc = async x =>
            {
                if (await x.Pick(x.My.Grave.Where(c => c.Data.IsMonster && NameOf(c).Contains("Cloudian")), "Banish which Cloudian from your GY?") is not { } c) return;
                await x.D.Banish(c, x.Self);
                await x.D.SpecialSummon(x.Self, x.Me, false, by: x.Self);
            };
            s.OncePerTurn = true;
            s.Can = Up;
            s.Run = async x => { if (await x.Pick(x.D.FaceUpMonsters, "Place a Fog Counter on which monster?") is { } t) AddCounter(x, t, 1, "fog"); };
        }
        Spell("Raging Cloudian", async x =>
        {
            if (x.Ev?.Card is not { Loc: Loc.Grave } c || !await x.D.SpecialSummon(c, x.Me, false, by: x.Self)) return;
            AddCounter(x, c, 1, "fog");
            c.Vars["stayattack"] = 1;
        }, x => x.Ev is { Kind: EvKind.Destroyed, Card: { } m } e && m.Owner == x.Me && x.D.LastSide(m) == x.Me && x.Summonable(new[] { m }).Any() && NameOf(m).Contains("Cloudian") && e.Other == m && m.Loc == Loc.Grave && x.D.FreeMonsterZones(x.Me) > 0);

        // ---------------------------------------------------------------- 19 Gemini
        {
            var s = S("Toon Gemini Elf");
            s.On = async (x, e) => { if (e.Kind == EvKind.BattleDamage && e.Card == x.Self && e.Player == x.Opp && x.Their.Hand.Count > 0) await x.D.Discard(x.Opp, new[] { x.Their.Hand[x.D.Rng.Int(x.Their.Hand.Count)] }, x.Self, random: true); };
            s.Note = "Its Toon rules (Toon World, attacking the turn it is Summoned) are the engine's Toon rules.";
        }
        {
            var s = S("Gemini Summoner");
            s.On = async (x, e) =>
            {
                if (e.Kind != EvKind.EndPhase || e.Player != x.Opp || !Up(x) || !Opt(x) || x.My.Lp <= 500) return;
                List<Card> Ready() => x.My.Hand.Concat(x.MyMonsters()).Where(c => Get(c.Data)?.Gemini == true && (x.D.CanSummonNow(c) || c.Loc == Loc.Hand && x.D.CanSummonNow(c, set: true))).ToList();
                if (Ready().Count == 0 || !await x.Ask("Gemini Summoner: pay 500 LP to Normal Summon a Gemini monster?")) return;
                UseOpt(x);
                x.D.Pay(x.Me, 500, x.Self);
                if (await x.Pick(Ready(), "Normal Summon which Gemini monster?") is not { } c) return;
                bool set = c.Loc == Loc.Hand && x.D.CanSummonNow(c, set: true) && (!x.D.CanSummonNow(c) || await x.D.ChooseText(x.Me, c.Name, new[] { "Normal Summon", "Set" }, x.Self) == 1);
                await x.D.SummonNow(c, set);
            };
            s.DestroyInstead = async (x, battle) => { if (!battle || x.Self.Var("gsave") == x.D.Turn) return false; x.Self.Vars["gsave"] = x.D.Turn; return true; };
        }
        {
            var s = GeminiCard("Blazewing Butterfly");
            s.Can = x => GeminiOn(x) && x.MayTribute() && x.Targetable(x.Summonable(x.My.Grave.Where(c => Get(c.Data)?.Gemini == true && c.Name != "Blazewing Butterfly"))).Any();
            s.Cost = async x => { await x.D.Tribute(x.Self, x.Self); await x.Target(x.Summonable(x.My.Grave.Where(c => Get(c.Data)?.Gemini == true && c.Name != "Blazewing Butterfly")), "Special Summon which Gemini?"); };
            s.Run = async x => { if (x.T0 is { Loc: Loc.Grave } t && await x.D.SpecialSummon(t, x.Me, await x.D.ChoosePosition(x.Me, t), by: x.Self)) { t.Vars["gemini"] = 1; t.Vars.Remove("raptinus"); x.D.Seq++; } };   // its own gift, not Raptinus's: it stays when Raptinus leaves
        }
        {
            var s = S("Superalloy Beast Raptinus");
            s.Materials = new() { Cond("Gemini Monster", c => Get(c.Data)?.Gemini == true), Cond("Gemini Monster", c => Get(c.Data)?.Gemini == true) };
            // Watched, not read in On: it has to end when Raptinus leaves, is turned face-down or negated (2026-12-22: the effects stayed for good).
            static void Sync(Duel d)
            {
                bool on = d.CountActive("Superalloy Beast Raptinus") > 0;
                foreach (var m in d.AllMonsters.Where(m => m.FaceUp && Get(m.Data)?.Gemini == true))
                    if (on && m.Var("gemini") == 0) { m.Vars["gemini"] = m.Vars["raptinus"] = 1; d.Seq++; }
                    else if (!on && m.Vars.Remove("raptinus")) { m.Vars.Remove("gemini"); d.Seq++; }
            }
            s.On = async (x, e) =>
            {
                if (!Up(x)) return;
                Sync(x.D);
                if (x.D.Flags.TryAdd("raptwatch", 1)) { var d = x.D; d.Watch(int.MaxValue, async ev => Sync(d)); }
            };
        }
        GeminiCard("Gemini Lancer").Allow = (x, q, c) => q == Q.Piercing && c == x.Self;
    }
}
