namespace PoC.Engine;

// 3.0 expansion, test groups 34-36: negation (Counter Traps etc.), Special Summon Spells/Traps, Graveyard / banish.
public static partial class Scripts
{
    static bool IsSpecial(Ev e) => e.Kind == EvKind.Summoned && e.Arg is not ((int)SummonKind.Normal or (int)SummonKind.Tribute or (int)SummonKind.Flip);
    const System.Text.RegularExpressions.RegexOptions Ic = System.Text.RegularExpressions.RegexOptions.IgnoreCase;
    static bool Says(string desc, string pattern) => System.Text.RegularExpressions.Regex.IsMatch(desc, pattern, Ic);
    /// Its activation only puts it on the field: what its text does comes later.
    static bool JustPlaced(Link l) => l.IsCardActivation && (l.Card.Data.Is("Continuous") || l.Card.Data.Is("Field") || l.Card.Data.Is("Equip"));
    /// This link's effect inflicts damage to `x.Me`: the opponent's burns, or either player's that hurts its user too.
    static bool BurnsMe(Ctx x, Link l)
    {
        if (JustPlaced(l) || l.Card == x.Self) return false;
        string desc = System.Text.RegularExpressions.Regex.Replace(l.Card.Data.Desc, @"[^.,:;]*battle damage[^.,:;]*", "", Ic);
        if (Says(desc, @"takes the (effect )?damage[^.]*\binstead")) return false;   // it only turns another card's damage round (Barrel, Spell of Pain)
        return Says(desc, @"(both|each) players?[^.]*damage|damage[^.]*(both|each) player|\bthey take[^.]*damage|player who[^.]*\btakes[^.]*damage") || (l.Player == x.Me ? Says(desc, @"\b(you|and) take[^.]*damage") && !Says(desc, @"when(ever)? you (would )?take")
            : Says(desc, @"inflicts?\b[^.]*damage|damage (is )?(inflicted )?to your opponent|(opponent|controller)[^.]*\btakes?\b[^.]*damage"));
    }
    static bool Destroys1ST(string desc) => Says(desc, @"destroys? (1|one|that) (face-(up|down) )?(spell|trap)|(target|select) 1 (face-(up|down) |set )?(spell|trap)[^.]*[;.,:] ?(and )?destroy|destroy 1 card in your opponent's spell");
    /// This link's effect destroys a monster on the field: one it targets, or (with no target) as its text says.
    static bool Destroys(Link l) => !JustPlaced(l) && Says(DestroyText(l), @"\bdestroys?\b");
    static string DestroyText(Link l) => System.Text.RegularExpressions.Regex.Replace(l.Card.Data.Desc, @"[^.]*\bby battle[^.]*|[^.,;]*(End|Standby) Phase[^.,;]*|effects? that (would )?destroys?|destroy this (card|token)", "", Ic);
    /// This card, or an effect of it, is activated by discarding (Goblin of Greed): the discard stands before the ";", or
    /// starts an old text; not one the effect makes (Dark Corridor), nor from the opponent's hand (Delinquent Duo).
    static readonly Dictionary<CardData, bool> discards = new();
    internal static bool DiscardsToActivate(CardData d)
    {
        lock (discards)
        {
            if (discards.TryGetValue(d, out var v)) return v;
            if (Get(d) is not { } s || s.Cost == null && s.IgnRun == null && !s.Fx.Any(f => f.Cost != null)) return discards[d] = false;
            return discards[d] = d.Desc.Replace("min. ", "min ").Split('.', '●', '\n').Any(p =>
            {
                bool modern = p.Contains(';'); string c = modern ? p[..p.IndexOf(';')] : p;
                if (modern) c = c[(c.LastIndexOf(':') + 1)..];   // after "When your opponent...:"
                return Says(c, @"\bdiscard(ing)?\b(?! it\b)") && !Says(c, @"(opponent('s)?|they|them|their|otherwise you|make you|could|would)\b[^,]* discard|discard[^.]*from (your opponent's|their) hand|discard[^;]*and if you do")
                    && !(!modern && Says(c, @"\bthen discard|special summon this card"));
            });
        }
    }
    static bool DestroysMonster(Link l)
    {
        if (JustPlaced(l)) return false;
        string desc = DestroyText(l);
        if (l.X.T.Any(t => t.OnField)) return l.X.T.Any(t => t.Loc == Loc.Monster) && Says(desc, @"\bdestroys?\b|\b(is|are) destroyed");
        return Says(desc, @"monsters?\b[^.;]*\b(is|are) destroyed|\bdestroys?\b[^.;]*(monster|(all|as many|the|1|2)( other)?( the)? cards?\b(?! in your opponent's spell))|monster[^.]*[;,] (and )?destroy (it|that|them|those)");
    }
    /// Continuous and Equip cards whose activation already Special Summons.
    static readonly HashSet<string> SummonsAtOnce = new()
    {
        "Autonomous Action Unit", "Birthright", "Call Of The Haunted", "Common Soul", "Cyber Shadow Gardna", "D.D.R. - Different Dimension Reincarnation", "Embodiment of Apophis",
        "Escape from the Dark Dimension", "Fossil Excavation", "Fulfillment of the Contract", "Glorious Illusion", "Golden Rule", "Hysteric Party", "Limit Reverse", "Living Fossil",
        "Metal Reflect Slime", "Miraculous Descent", "Ninjitsu Art of Transformation", "Portable Battery Pack", "Premature Burial", "Re-Fusion", "Release from Stone", "Soul Resurrection",
        "Stronghold the Moving Fortress", "Symbol of Heritage", "Symbols of Duty", "Zoma the Spirit",
    };
    /// This link's effect Special Summons (a Fusion or Ritual Summon too); a monster's own Summon from the hand is no effect.
    static bool SummonsBy(Ctx x, Link l)
    {
        if (JustPlaced(l)) return SummonsAtOnce.Contains(l.Card.Name);
        if (l.Card.Name is "Cybernetic Fusion Support" or "Chain Material" or "Demise of the Land" or "Evil Blast" || l.Card.Name == "Destiny End Dragoon" && l.X.T.Any(t => t.Loc == Loc.Monster)) return false;   // they only speak of a Summon
        if (x.D.Ritual(l.Card) != null || l.Card.Name is "Polymerization" or "Scapegoat") return true;
        string desc = System.Text.RegularExpressions.Regex.Replace(l.Card.Data.Desc, @"[^.]*\britual summon this card[^.]*|\bcannot((?!, also)[^.;])*", "", Ic);
        if (l.Card.Data.IsMonster && Get(l.Card.Data)?.Proc != null) desc = System.Text.RegularExpressions.Regex.Replace(desc, @"[^.]*special summon(ed)? (this card|\(from)[^.]*", "", Ic);
        return Says(desc, @"\b(special|fusion|ritual) summons? (?!monster|this turn|or |other)(?!of)|special summon(:|, (to|from) )|(as|considered) a special summon|is (immediately )?special summoned (in|to)") && !Says(desc, @"^[^.]*negate the (special )?summon");
    }
    /// What `e` (a Normal Summon) sets off on this monster, if it would do something now (Pulling the Rug, By Order of the Emperor).
    internal static bool OnNormalSummon(Ctx x, Ev e)
    {
        var c = x.Self;
        if (!c.IsEffectMonster() || !c.OnField || !Says(c.Data.Desc, e.Card == c ? @"\b(when|if) (this (card|monster)|it) is (normal( |-)?(or (special|flip) )?|tribute )?summoned|\bwhen you normal summon this card|\b(when|if) a monster[^.:]*normal summoned" : @"\b(when|if) a monster[^.:]*normal summoned")) return false;
        if (e.Card == c && e.Arg != (int)SummonKind.Tribute && Says(c.Data.Desc, @"\b(when|if) this card is tribute summoned") && !Says(c.Data.Desc, @"\bis (normal|summoned)")) return false;
        bool Deck(Func<Card, bool> f) => CanAdd(x, f);
        bool Dragons() => x.My.Grave.Any(g => g.Data.IsMonster && g.Data.Race == "Dragon" && g.Data.Level <= 3);
        return NameOf(c) switch
        {
            "Cyberdark Edge" or "Cyberdark Horn" or "Cyberdark Keel" => Dragons(),
            "Green Gadget" => Deck(d => d.Name == "Red Gadget"),
            "Red Gadget" => Deck(d => d.Name == "Yellow Gadget"),
            "Yellow Gadget" => Deck(d => d.Name == "Green Gadget"),
            "King's Knight" => x.MyMonsters().Any(m => m.FaceUp && NameOf(m) == "Queen's Knight") && x.My.Deck.Any(d => d.Name == "Jack's Knight"),
            "Manju of the Ten Thousand Hands" => Deck(d => d.Data.IsRitual || d.Data.IsSpell && x.D.Ritual(d) != null),
            "Marauding Captain" => x.Summonable(x.My.Hand.Where(h => h.Data.IsMonster && h.Data.Level <= 4)).Any(),
            "Mathematician" => x.My.Deck.Any(d => d.Data.IsMonster && d.Data.Level <= 4),
            "Hannibal Necromancer" or "Breaker the Magical Warrior" => true,
            "Gilford the Legend" => x.My.Grave.Any(g => g.Data.Is("Equip")),
            "Guardian Elma" => x.My.Grave.Any(g => g.Data.Is("Equip")),
            "Otohime" => x.OppMonsters().FaceUp().Any(),
            "Batteryman Charger" => x.Summonable(x.My.Hand.Concat(x.My.Deck).Where(d => d.Data.IsMonster && d.Name.Contains("Batteryman") && d.Name != "Batteryman Charger")).Any(),
            "Elemental HERO Stratos" => Deck(d => d.Data.IsMonster && d.Name.Contains("HERO")) || x.Spells(x.Opp).Any() || x.Spells(x.Me).Any(),
            "King Tiger Wanghu" => e.Card is { } m && x.Atk(m) <= 1400 && m != c,
            "A Man with Wdjat" => x.Spells(x.Opp).Concat(x.OppMonsters()).Any(k => !k.FaceUp),
            _ => true,
        };
    }
    public static bool CanNormalSummonData(CardData d) => d.IsMonster && !d.IsFusion && !d.IsRitual && !(Get(d)?.NoNormalSummon ?? false)
        // not "(but can be Normal Set)", "while you control a monster", "unless...", "except by Tributing 3 monsters": those can (2026-12-24)
        && !System.Text.RegularExpressions.Regex.IsMatch(d.Desc, "cannot be Normal Summoned(/| or )Set(?! except)", System.Text.RegularExpressions.RegexOptions.IgnoreCase);

    /// Talisman of Trap / Spell Sealing: needs a face-up Sealmaster Meisei; seals Traps (Spells); leaves with Meisei.
    static void Talisman(string name, bool traps)
    {
        var s = Spell(name, async x => { x.Self.Vars["stay"] = 1; }, x => x.MyMonsters().Any(m => m.FaceUp && NameOf(m) == "Sealmaster Meisei"));
        bool Kind(Card c) => traps ? c.Data.IsTrap : c.Data.IsSpell;
        s.Forbid = (x, q, c) => x.Self.OnField && x.Self.FaceUp && c != null && c != x.Self && !c.Data.IsMonster && Kind(c) && (q == Q.Activate || q == Q.Negate && c.OnField && c.FaceUp);
        s.On = async (x, e) => { if (x.Self.OnField && x.Self.FaceUp && !x.AllMonsters().Any(m => NameOf(m) == "Sealmaster Meisei")) await x.D.Destroy(x.Self, x.Self); };   // turned face-down it is still on the field
    }

    /// Reclamation: chain to your own Spell (Trap); whenever that card goes to the GY, it returns to the hand.
    /// "You cannot Summon other monsters the turn you activate this card": none before it, and from its activation on none but its own.
    static bool OnlySummon(Ctx x) => x.D.SummonsThisTurn(x.Me) == 0;
    static void NoOtherSummons(Ctx x)
    {
        int me = x.Me; var d = x.D; var self = x.Self;
        d.Linger(d.Turn, (q, c, p) => q is Q.NormalSummon or Q.SpecialSummon or Q.FlipSummon && X.By(me, c, p) && x.Link?.ActivationNegated != true && !(d.IsResolving && d.Resolving?.Card == self));
    }

    static void Reclamation(string name, bool spells)
    {
        Spell(name, async x =>
        {
            var c = x.Ev!.Link!.Card; var d = x.D;
            d.Watch(int.MaxValue, async e => { if (e.Kind == EvKind.ToGrave && e.Card == c && c.Loc == Loc.Grave) await d.ToHand(c, x.Self); });
        }, x => x.My.Hand.Any(c => c != x.Self) && x.Ev is { Kind: EvKind.Activated, Link: { IsCardActivation: true } l } && l.Player == x.Me && (spells ? l.Card.Data.IsSpell : l.Card.Data.IsTrap) && l.Card != x.Self,
        async x => await x.D.Discard(x.Me, await x.PickN(x.My.Hand.Where(c => c != x.Self), 1, 1, "Discard 1 card"), x.Self));
    }

    static void CardsPX13(CardDb db)
    {
        // ---------------------------------------------------------------- 34 negation
        static bool OnNormal(Link l) => !l.IsCardActivation && l.Card.Data.IsMonster && l.X.Ev is { Kind: EvKind.Summoned } e && (SummonKind)e.Arg is SummonKind.Normal or SummonKind.Tribute;
        {
            var s = Spell("Royal Oppression", async x => { x.Self.Vars["stay"] = 1; });
            s.AddFx(f =>
            {
                f.Label = "Pay 800: negate the Special Summon"; f.Speed = 2; f.AnyTurn = f.Either = true;
                // The Summon itself (its own procedure), or the effect that Summons; what a trigger brought has no link to negate: the monster is destroyed.
                f.Can = x => x.Self.OnField && x.Self.FaceUp && x.My.Lp > 800 && x.Ev is { } e
                    && (IsSpecial(e) && e.Card!.Valid() && !(e.ByLink && x.D.Resolving is { } r && SummonsBy(x, r)) && !x.D.Chain.Any(k => !k.Negated && k.Card.Name == "Royal Oppression" && k.X.Ev?.Card == e.Card) || e is { Kind: EvKind.Activated, Link: { Negated: false } l } && SummonsBy(x, l));
                f.Cost = async x => x.D.Pay(x.Me, 800, x.Self);
                f.Run = async x =>
                {
                    if (x.Ev!.Link is { } l) await x.D.Negate(l);
                    else if (x.Ev.Card!.Valid()) await x.D.Destroy(x.Ev.Card, x.Self);
                };
            });
            s.Note = "A negated Summon is played as destroying the monster.";
        }
        Spell("Tutan Mask", async x => await x.D.Negate(x.Ev!.Link!),
            x => AnyActivated(x, l => !l.Card.Data.IsMonster && l.IsCardActivation && l.X.T.Count == 1 && l.X.T[0] is { Loc: Loc.Monster, FaceUp: true } t && x.IsRace(t, "Zombie")));
        Spell("Curse of Royal", async x => await x.D.Negate(x.Ev!.Link!), x => AnyActivated(x, l => !l.Card.Data.IsMonster && l.IsCardActivation && Destroys1ST(l.Card.Data.Desc)));
        Spell("Trap of Board Eraser", async x =>
        {
            int me = x.Me; var d = x.D; var l = x.Ev!.Link!;
            d.Linger(d.Turn, (q, c, p) => q == Q.TakeEffectDamage && p == me && d.IsResolving && d.Resolving == l);
            if (x.Their.Hand.Count > 0 && await x.D.PickOne(x.Opp, x.Their.Hand, "Trap of Board Eraser: discard 1 card", x.Self) is { } c) await x.D.Discard(x.Opp, new[] { c }, x.Self);
        }, x => AnyActivated(x, l => BurnsMe(x, l)));
        Spell("Spell Vanishing", async x =>
        {
            var l = x.Ev!.Link!; string name = l.Card.Name;
            await x.D.Negate(l);
            x.D.Reveal(x.Me, x.Their.Hand);
            foreach (var c in x.Their.Hand.Concat(x.Their.Deck).Where(c => c.Name == name).ToList()) await x.D.ToGrave(c, x.Self);
            x.D.Shuffle(x.Opp);
        }, x => OppActivated(x, l => l.Card.Data.IsSpell && l.IsCardActivation) && x.My.Hand.Count(c => c != x.Self) >= 2,
        async x => await x.D.Discard(x.Me, await x.PickN(x.My.Hand.Where(c => c != x.Self), 2, 2, "Discard 2 cards"), x.Self));
        Talisman("Talisman of Trap Sealing", true);
        Talisman("Talisman of Spell Sealing", false);
        Spell("Armor Break", async x => await x.D.Negate(x.Ev!.Link!), x => AnyActivated(x, l => l.IsCardActivation && l.Card.Data.IsSpell && l.Card.Data.Is("Equip")));
        Spell("Triangle Ecstasy Spark", async x =>
        {
            foreach (var m in x.D.FaceUpMonsters.Where(m => NameOf(m) == "Harpie Lady Sisters")) SetAtkThisTurn(x, m, 2700);
            int opp = x.Opp, turn = x.D.Turn;
            x.D.Linger(turn, (q, c, p) => q == Q.Activate && c != null && c.Data.IsTrap && c.Controller == opp);
            x.D.Linger(turn, (q, c, p) => q == Q.Negate && c != null && c.OnField && c.Controller == opp && c.Data.IsTrap);
        });
        Spell("Spell-Stopping Statute", async x => await x.D.Negate(x.Ev!.Link!), x => OppActivated(x, l => l.IsCardActivation && l.Card.Data.IsSpell && l.Card.Data.Is("Continuous")));
        Spell("Royal Surrender", async x => await x.D.Negate(x.Ev!.Link!), x => OppActivated(x, l => l.IsCardActivation && l.Card.Data.IsTrap && l.Card.Data.Is("Continuous")));
        Spell("Goblin Out of the Frying Pan", async x =>
        {
            var l = x.Ev!.Link!;
            await x.D.Negate(l, destroy: false, activation: true);
            if (l.Card.OnField) await x.D.ToHand(l.Card, x.Self);
        }, x => AnyActivated(x, l => l.IsCardActivation && l.Card.Data.IsSpell) && x.My.Lp > 500, async x => x.D.Pay(x.Me, 500, x.Self));
        Spell("Forced Back", async x => { if (x.Ev!.Card!.Valid()) await x.D.ToHand(x.Ev.Card, x.Self); }, x => OppSummoned(x, special: false));
        Spell("Judgment of the Pharaoh", async x =>
        {
            var opts = new List<string>();
            if (x.My.Grave.Any(c => c.Name == "Yu-Jo Friendship")) opts.Add("Yu-Jo Friendship: no Summons or monster effects for your opponent");
            if (x.My.Grave.Any(c => c.Name == "Unity")) opts.Add("Unity: no Spells/Traps for your opponent");
            if (opts.Count == 0) return;
            int opp = x.Opp, turn = x.D.Turn;
            if (opts[await x.D.ChooseText(x.Me, "Judgment of the Pharaoh", opts, x.Self)].StartsWith("Yu-Jo"))
            {
                x.D.TurnFlags.Add($"nomonster{opp}");
                x.D.Linger(turn, (q, c, p) => X.By(opp, c, p) && (q is Q.NormalSummon or Q.SetMonster or Q.FlipSummon or Q.SpecialSummon || q == Q.Activate && c != null && c.Data.IsMonster));
            }
            else
            {
                x.D.Linger(turn, (q, c, p) => X.By(opp, c, p) && c != null && !c.Data.IsMonster && q is Q.Activate or Q.SetSpell);
                x.D.Linger(turn, (q, c, p) => q == Q.Negate && c != null && c.OnField && c.Controller == opp && !c.Data.IsMonster);
            }
        }, x => x.My.Grave.Any(c => c.Name is "Yu-Jo Friendship" or "Unity"), PayHalf);
        Spell("Vanity's Call", async x => { foreach (var l in x.D.Chain.Where(l => l.Card != x.Self).ToList()) await x.D.Negate(l); }, x => x.D.Chain.Count >= 3, PayHalf);
        Spell("Black Horn of Heaven", async x => { if (x.Ev!.Card!.Valid()) await x.D.Destroy(x.Ev.Card, x.Self); }, x => x.Ev is { Own: true } e && IsSpecial(e) && e.Card!.Valid() && (e.Summoner >= 0 ? e.Summoner : e.Player) == x.Opp);   // Lava Golem comes to your side
        Spell("Pulling the Rug", async x => { var l = x.Ev!.Link!; await x.D.Negate(l, destroy: false); if (l.Card.Loc == Loc.Monster) await x.D.Destroy(l.Card, x.Self); },
            x => AnyActivated(x, OnNormal)).AnswersSummons = true;
        Spell("Counter Counter", async x => await x.D.Negate(x.Ev!.Link!), x => AnyActivated(x, l => l.IsCardActivation && l.Card.Data.IsTrap && l.Card.Data.Is("Counter") && l.Card != x.Self));
        Spell("Dark Bribe", async x => { await x.D.Draw(x.Opp, 1); await x.D.Negate(x.Ev!.Link!); }, x => OppActivated(x, l => l.IsCardActivation && !l.Card.Data.IsMonster));
        foreach (var (name, attr) in new[] { ("Light-Imprisoning Mirror", "LIGHT"), ("Shadow-Imprisoning Mirror", "DARK") })
        {
            var s = Spell(name, async x => { x.Self.Vars["stay"] = 1; });
            s.Mirror = attr;   // what triggers by itself: Duel.Mirrored
            s.On = async (x, e) =>
            {
                if (e.Kind == EvKind.Activated && e.Link is { IsCardActivation: false } l && l.Card.Data.IsMonster && l.At is Loc.Monster or Loc.Grave && (l.Card.Loc == Loc.Monster ? x.IsAttr(l.Card, attr) : l.Card.Data.Attribute == attr)
                    && x.Self.OnField && x.Self.FaceUp) await x.D.Negate(l, destroy: false);
            };
        }
        Spell("Energy-Absorbing Monolith", async x =>
        {
            x.D.AbsorbLink = x.Ev!.Link; x.D.AbsorbPlayer = x.Me;
        }, x => OppActivated(x, l => BurnsMe(x, l)));
        {
            var s = Spell("By Order of the Emperor", async x => { x.Self.Vars["stay"] = 1; });
            s.AnswersSummons = true;
            s.On = async (x, e) =>
            {
                if (e.Kind == EvKind.Activated && e.Link is { IsCardActivation: false, Negated: false } l && OnNormal(l)
                    && x.Self.OnField && x.Self.FaceUp && await x.Ask($"By Order of the Emperor: negate {l.Card.Name}'s effect?"))
                { await x.D.Negate(l, destroy: false); await x.D.Draw(l.Player, 1); }
            };
        }
        {
            var s = Spell("Summon Limit", async x => { x.Self.Vars["stay"] = 1; });
            s.Forbid = (x, q, c) => q is Q.NormalSummon or Q.SpecialSummon or Q.FlipSummon && x.Self.OnField && x.Self.FaceUp && !x.D.SummonGoesOn(x.D.QueryPlayer >= 0 ? x.D.QueryPlayer : c?.Controller ?? x.Me) && x.D.SummonsThisTurn(x.D.QueryPlayer >= 0 ? x.D.QueryPlayer : c?.Controller ?? x.Me) >= 2;
        }
        Spell("Destruction Jammer", async x => await x.D.Negate(x.Ev!.Link!), x => AnyActivated(x, l => l.Card != x.Self && DestroysMonster(l)) && x.My.Hand.Any(c => c != x.Self),
            async x => await x.D.Discard(x.Me, await x.PickN(x.My.Hand.Where(c => c != x.Self), 1, 1, "Discard 1 card"), x.Self));
        Spell("Scrap-Iron Scarecrow", async x =>
        {
            x.D.AttackNegated = true;
            x.Self.Vars["stay"] = 1;
            x.D.Later(x.D.Turn, Phase.End, async () => { });
            if (!x.Self.OnField || x.D.TurnFlags.Contains($"noset{x.Me}")) return;   // destroyed in its chain; Searchlightman: it can't be Set again
            x.Self.FaceUp = false; x.Self.SetTurn = x.D.Turn; x.D.Seq++;
        }, x => AttackToNegate(x) && EvTargetable(x), async x => x.T.Add(x.Ev!.Card!));

        // ---------------------------------------------------------------- 35 Special Summon Spells/Traps
        Spell("The Puppet Magic of Dark Ruler", async x =>
        {
            if (x.T0 is not { Loc: Loc.Grave } f || !Fiends(x).Contains(f)) return;
            foreach (var m in await PickLevels(x, Payers(x).ToList(), f.Data.Level, $"Banish monsters with total Level {f.Data.Level}")) await x.D.Banish(m, x.Self);
            await x.D.SpecialSummon(f, x.Me, await x.D.ChoosePosition(x.Me, f), by: x.Self);
        }, x => x.Targetable(Fiends(x)).Any(), async x => await x.Target(Fiends(x), "Special Summon which Fiend?"));
        static IEnumerable<Card> Payers(Ctx x) => x.MyMonsters().Where(m => !x.D.Unaffected(m, x.Self) && !x.D.Unbanishable(m));
        static IEnumerable<Card> Fiends(Ctx x) => x.Summonable(x.My.Grave.Where(c => c.Data.IsMonster && c.Data.Race == "Fiend" && SubsetSum(Payers(x).Select(m => x.D.Level(m)), c.Data.Level)));
        {
            var s = Spell("Array of Revealing Light", async x => x.Self.Vars["array"] = x.N + 1);
            s.Cost = async x => x.N = await x.D.ChooseText(x.Me, "Declare a Type", HunterRaces, x.Self);
            s.Forbid = (x, q, c) => q == Q.Attack && x.Self.Var("array") > 0 && x.Self.FaceUp && c != null && c.SummonTurn == x.D.Turn && c.Summoned != SummonKind.Set && x.D.Race(c) == HunterRaces[x.Self.Var("array") - 1];
            s.DeclaresTheirs = true;
        }
        Spell("Reasoning", async x =>
        {
            int lv = 1 + await x.D.ChooseText(x.Opp, "Reasoning: declare a Level", Enumerable.Range(1, 12).Select(i => i.ToString()).ToList(), x.Self);
            var dug = new List<Card>(); Card? hit = null;
            foreach (var c in x.My.Deck.ToList()) { dug.Add(c); if (CanNormalSummonData(c.Data)) { hit = c; break; } }
            x.D.Reveal(x.Opp, dug); x.D.Reveal(x.Me, dug);
            if (hit != null && hit.Data.Level != lv && x.D.CanSpecialSummon(hit, x.Me, by: x.Self)) { dug.Remove(hit); await x.D.SpecialSummon(hit, x.Me, await x.D.ChoosePosition(x.Me, hit), by: x.Self); }
            foreach (var c in dug) await x.D.ToGrave(c, x.Self);
        }, x => x.D.FreeMonsterZones(x.Me) > 0 && x.My.Deck.Any(x.MaySummon));
        foreach (var (name, race) in new[] { ("Call of the Mummy", "Zombie"), ("Valhalla, Hall of the Fallen", "Fairy") })
        {
            var s = Spell(name, async x => { x.Self.Vars["stay"] = 1; });
            s.IgnCan = x => Opt(x) && !x.MyMonsters().Any() && x.Summonable(x.My.Hand.Where(c => c.Data.IsMonster && c.Data.Race == race)).Any();
            s.IgnRun = async x => { UseOpt(x); if (!x.MyMonsters().Any()) await SummonPick(x, x.My.Hand.Where(c => c.Data.IsMonster && c.Data.Race == race), $"Special Summon which {race}?"); };
        }
        static List<Card> Worn(Ctx x) => x.My.Spells.Where(c => c != null && c.Data.IsMonster && c.Var("union") == 1).Cast<Card>().ToList();
        static List<Card> Loose(Ctx x) => x.MyMonsters().Where(u => u.FaceUp && u.IsUnion() && x.MyMonsters().Any(m => UnionHostOk(x, u, m))).ToList();
        Spell("Formation Union", async x =>
        {
            var unions = Worn(x); var free = Loose(x);
            var opts = new List<string>(); if (free.Count > 0 && x.My.FreeSpellZones > 0) opts.Add("Equip a Union Monster"); if (unions.Count > 0 && x.D.FreeMonsterZones(x.Me) > 0) opts.Add("Unequip a Union Monster");
            if (opts.Count == 0) return;
            if (opts[await x.D.ChooseText(x.Me, "Formation Union", opts, x.Self)].StartsWith("Equip"))
            {
                if (await x.Pick(free, "Equip which Union Monster?") is not { } u || await x.Pick(x.MyMonsters().Where(m => UnionHostOk(x, u, m)), $"Equip {u.Name} to which monster?") is not { } host) return;
                u.ResetFieldState(); if (!x.D.Place(u, x.Me, Loc.Spell)) return;
                await x.D.Equip(u, host); u.Vars["union"] = 1;
            }
            else if (await x.Pick(unions, "Unequip which Union Monster?") is { } u2) await x.D.SpecialSummon(u2, x.Me, false, by: x.Self);
        }, x => Loose(x).Count > 0 && x.My.FreeSpellZones > (x.Self.Loc == Loc.Hand ? 1 : 0) || Worn(x).Count > 0 && x.D.FreeMonsterZones(x.Me) > 0);
        Spell("Stumbling", async x => { x.Self.Vars["stay"] = 1; }).On = async (x, e) =>
        {
            if (e.Kind == EvKind.Summoned && x.Self.OnField && x.Self.FaceUp && e.Card is { Loc: Loc.Monster, FaceUp: true, Defense: false } m) await x.D.ChangePosition(m, true, by: x.Self);
        };
        Spell("Two-Man Cell Battle", async x => { x.Self.Vars["stay"] = 1; }).On = async (x, e) =>
        {
            if (e.Kind == EvKind.EndPhase && x.Self.OnField && x.Self.FaceUp && x.D.FreeMonsterZones(e.Player) > 0 && x.D.P(e.Player).Hand.Where(c => c.IsNormal() && c.Data.Level == 4 && x.D.CanSpecialSummon(c, e.Player, by: x.Self)).ToList() is { Count: > 0 } four
                && await x.D.PickOne(e.Player, four, "Two-Man Cell Battle: Special Summon a Level 4 Normal Monster? (optional)", x.Self, optional: true) is { } c)
                await x.D.SpecialSummon(c, e.Player, await x.D.ChoosePosition(e.Player, c), by: x.Self);
        };
        Spell("Battery Charger", async x => await SummonPick(x, x.My.Grave.Where(c => c.Data.IsMonster && c.Name.Contains("Batteryman")), "Special Summon which Batteryman?"),
            x => x.My.Lp > 500 && x.D.FreeMonsterZones(x.Me) > 0 && x.Summonable(x.My.Grave.Where(c => c.Data.IsMonster && c.Name.Contains("Batteryman"))).Any(), async x => x.D.Pay(x.Me, 500, x.Self));
        Spell("Conscription", async x =>
        {
            if (x.Their.Deck.FirstOrDefault() is not { } c) return;
            x.D.Reveal(x.Me, c); x.D.Reveal(x.Opp, c);
            if (CanNormalSummonData(c.Data) && x.D.CanSpecialSummon(c, x.Me, by: x.Self)) await x.D.SpecialSummon(c, x.Me, await x.D.ChoosePosition(x.Me, c), by: x.Self);
            else await x.D.ToHand(c, x.Self);
        }, x => x.Their.Deck.Count > 0 && new[] { "EARTH", "LIGHT", "DARK", "WATER", "FIRE", "WIND" }.Any(a => x.MaySummon(a, "Fairy")));   // their Deck is hidden: only a full Summon lock stops it
        Spell("The League of Uniform Nomenclature", async x =>
        {
            if (x.T0 is not { Loc: Loc.Monster, FaceUp: true } m) return;
            foreach (var c in x.My.Deck.Where(c => NameOf(c) == NameOf(m)).ToList()) if (x.D.FreeMonsterZones(x.Me) > 0) await x.D.SpecialSummon(c, x.Me, await x.D.ChoosePosition(x.Me, c), by: x.Self);
            x.D.Shuffle(x.Me);
        }, x => x.D.FreeMonsterZones(x.Me) > 0 && x.Targetable(League(x)).Any(), async x => await x.Target(League(x), "Select which Normal Monster?"));
        static IEnumerable<Card> League(Ctx x) => x.MyMonsters().Where(m => m.FaceUp && m.IsNormal() && x.D.Level(m) <= 2 && x.Summonable(x.My.Deck.Where(c => c.Name == NameOf(m))).Any());
        Spell("Gateway to Dark World", async x =>
        {
            if (x.T0 is { Loc: Loc.Grave } t) await x.D.SpecialSummon(t, x.Me, await x.D.ChoosePosition(x.Me, t), by: x.Self);
        }, x => OnlySummon(x) && x.D.FreeMonsterZones(x.Me) > 0 && x.Targetable(x.Summonable(x.My.Grave.Where(c => c.Data.IsMonster && c.In("Dark World")))).Any(),
        async x => { await x.Target(x.Summonable(x.My.Grave.Where(c => c.Data.IsMonster && c.In("Dark World"))), "Special Summon which Dark World monster?"); NoOtherSummons(x); });
        Spell("Crop Circles", async x =>
        {
            var hit = x.My.Deck.Where(c => c.Data.IsMonster && c.Name.Contains("Alien") && c.Data.Level == x.N).ToList();
            if (hit.Count == 0 || !await SummonPick(x, hit, $"Special Summon a Level {x.N} Alien")) await x.D.Damage(x.Me, 2000, x.Self);
            x.D.Shuffle(x.Me);
        }, x => x.MyMonsters().Any(m => !m.IsToken && x.MaySend(m)),
        async x => { var l = await x.PickN(x.MyMonsters().Where(m => !m.IsToken && x.MaySend(m)), 1, 5, "Send which monsters to the GY?"); x.N = l.Sum(m => x.D.Level(m)); foreach (var m in l) await x.D.ToGrave(m, x.Self); });
        Spell("Miraculous Rebirth", async x => { if (x.T0 is { Loc: Loc.Grave } t) await x.D.SpecialSummon(t, x.Me, await x.D.ChoosePosition(x.Me, t), by: x.Self); },
            x => x.D.Chain.Count >= 3 && !HasSameNameInChain(x) && x.D.FreeMonsterZones(x.Me) > 0 && x.Targetable(x.Summonable(x.D.Players.SelectMany(p => p.Grave).Where(c => c.Data.IsMonster))).Any(),
            async x => await x.Target(x.Summonable(x.D.Players.SelectMany(p => p.Grave).Where(c => c.Data.IsMonster)), "Special Summon which monster?"));
        Spell("Dimensional Inversion", async x => { if (x.Ev?.Card is { Loc: Loc.Banished } c) await x.D.SpecialSummon(c, x.Me, await x.D.ChoosePosition(x.Me, c), by: x.Self); },
            x => x.Ev is { Kind: EvKind.Banished, Card: { } c } e && c.Owner == x.Me && c.Data.IsMonster && !e.Cost && e.Other?.Controller == x.Opp && x.D.FreeMonsterZones(x.Me) > 0 && x.Summonable(new[] { c }).Any()).Answers = EvKind.Banished;
        Spell("Ancient Rules", async x => await SummonPick(x, x.My.Hand.Where(c => c.IsNormal() && c.Data.Level >= 5), "Special Summon which Normal Monster?"),
            x => x.D.FreeMonsterZones(x.Me) > 0 && x.Summonable(x.My.Hand.Where(c => c.IsNormal() && c.Data.Level >= 5)).Any());
        Spell("Crystal Promise", async x => { if (x.T0 is { Loc: Loc.Spell } t) await x.D.SpecialSummon(t, x.Me, await x.D.ChoosePosition(x.Me, t), by: x.Self); },
            x => x.D.FreeMonsterZones(x.Me) > 0 && x.Targetable(x.Summonable(x.My.Spells.Where(c => c != null && c.In("Crystal Beast")).Cast<Card>())).Any(),
            async x => await x.Target(x.Summonable(x.My.Spells.Where(c => c != null && c.In("Crystal Beast")).Cast<Card>()), "Special Summon which Crystal Beast?"));
        Spell("Crystal Abundance", async x =>
        {
            var opp = x.Their.FieldCards.ToList();
            foreach (var c in x.D.FieldCards.Where(c => c != x.Self).ToList()) await x.D.ToGrave(c, x.Self);
            int theirs = opp.Count(c => c.Loc == Loc.Grave);   // "that were sent to the GY": not a Token, not one banished instead
            for (int i = 0; i < theirs && x.D.FreeMonsterZones(x.Me) > 0; i++)
                if (!await SummonPick(x, x.My.Grave.Where(c => c.Data.IsMonster && c.In("Crystal Beast")), "Special Summon which Crystal Beast?")) break;
        }, x => x.My.Spells.Count(c => c != null && c.In("Crystal Beast") && x.MaySend(c)) >= 4,
        async x => { foreach (var c in await x.PickN(x.My.Spells.Where(c => c != null && c.In("Crystal Beast")).Cast<Card>(), 4, 4, "Send 4 Crystal Beasts to the GY")) await x.D.ToGrave(c, x.Self); });
        {
            var s = Spell("Cocoon Rebirth", async x => { x.Self.Vars["stay"] = 1; });
            static IEnumerable<Card> Cocoons(Ctx x) => x.MyTributes().Where(m => m.FaceUp && m.In("Chrysalis") && ChrysalisInto(m) is { } n && x.Summonable(x.D.Players.SelectMany(p => p.Grave).Where(c => c.Name == n)).Any());
            s.IgnCan = x => Cocoons(x).Any();
            s.IgnRun = async x =>
            {
                if (await x.Pick(Cocoons(x), "Tribute which Chrysalis?") is not { } m || ChrysalisInto(m) is not { } n) return;
                await x.D.Tribute(m);   // a cost: also one unaffected by Spells
                await SummonPick(x, x.D.Players.SelectMany(p => p.Grave).Where(c => c.Name == n), $"Special Summon {n}");
            };
        }
        Spell("Foolish Revival", async x => { if (x.T0 is { Loc: Loc.Grave } c) await x.D.SpecialSummon(c, x.Opp, true, by: x.Self, summoner: x.Me); },
            x => x.Targetable(Fools(x)).Any(), async x => await x.Target(Fools(x), "Special Summon which monster to your opponent's field?"));
        static IEnumerable<Card> Fools(Ctx x) => x.Their.Grave.Where(c => c.Data.IsMonster && x.D.CanSpecialSummon(c, x.Opp, by: x.Self, summoner: x.Me));
        Spell("Fires of Doomsday", async x =>
        {
            for (int i = 0; i < 2 && x.D.FreeMonsterZones(x.Me) > 0; i++)
            {
                var t = x.D.MakeToken("Doomsday Token", x.Me, 0, 0, "DARK", "Fiend", 1);
                if (await x.D.SpecialSummon(t, x.Me, true, by: x.Self)) t.Vars["notribute"] = 2;   // 2: except for a DARK monster
            }
        }, x => OnlySummon(x) && x.D.FreeMonsterZones(x.Me) >= 2 && x.MaySummon("DARK", "Fiend"), async x => NoOtherSummons(x));
        Spell("Dark World Grimoire", async x => { x.Self.Vars["stay"] = 1; }).On = async (x, e) =>
        {
            if (e.Kind == EvKind.Discarded && e.Player == x.Me && e.Other == null && x.D.Phase == Phase.End && x.Self.OnField && x.Self.FaceUp && x.D.FreeMonsterZones(x.Me) > 0
                && e.Cards!.Any(c => c.Data.IsMonster && c.Loc == Loc.Grave))
                await SummonPick(x, e.Cards!.Where(c => c.Data.IsMonster && c.Loc == Loc.Grave), "Dark World Grimoire: Special Summon a discarded monster? (optional)", optional: true);
        };
        Spell("All-Out Attacks", async x => { x.Self.Vars["stay"] = 1; }).On = async (x, e) =>
        {
            if ((IsSpecial(e) || e.Kind == EvKind.Set && e.Summoner >= 0 && e.Card?.Data.IsMonster == true) && x.Self.OnField && x.Self.FaceUp && e.Card is { Loc: Loc.Monster } m)
            {
                if (m.Defense || !m.FaceUp) await x.D.ChangePosition(m, false, true, by: x.Self);
                if (m is { Loc: Loc.Monster, FaceUp: true } && !x.D.Unaffected(m, x.Self)) m.Vars["mustattack"] = x.D.Turn;
            }
        };
        Spell("HERO's Bond", async x =>
        {
            for (int i = 0; i < 2 && x.D.FreeMonsterZones(x.Me) > 0; i++) await SummonPick(x, x.My.Hand.Where(c => c.Data.IsMonster && c.Name.Contains("Elemental HERO") && c.Data.Level <= 4), "Special Summon which Elemental HERO?");
        }, x => x.D.FaceUpMonsters.Any(m => NameOf(m).Contains("HERO")) && x.D.FreeMonsterZones(x.Me) >= 2 && x.Summonable(x.My.Hand.Where(c => c.Data.IsMonster && c.Name.Contains("Elemental HERO") && c.Data.Level <= 4)).Count() >= 2);
        Spell("Rose Bud", async x => { await SummonPick(x, x.My.Hand.Concat(x.My.Deck).Where(c => c.Name == "Elemental HERO Poison Rose"), "Special Summon Elemental HERO Poison Rose"); x.D.Shuffle(x.Me); },
            x => x.MyTributes().Any(m => NameOf(m) == "Elemental HERO Knospe") && x.Summonable(x.My.Hand.Concat(x.My.Deck).Where(c => c.Name == "Elemental HERO Poison Rose")).Any(),
            async x => { if (await x.Pick(x.MyTributes().Where(m => NameOf(m) == "Elemental HERO Knospe"), "Tribute Elemental HERO Knospe") is { } k) await x.D.Tribute(k, x.Self); });

        // ---------------------------------------------------------------- 36 Graveyard / banish
        Spell("Fengsheng Mirror", async x =>
        {
            x.D.Reveal(x.Me, x.Their.Hand);
            if (await x.Pick(x.Their.Hand.Where(c => IsSpirit(c.Data)), "Discard which Spirit monster?") is { } c) await x.D.Discard(x.Opp, new[] { c }, x.Self);
        }, x => x.Their.Hand.Count > 0);
        Spell("Disappear", async x => { if (x.T0 is { Loc: Loc.Grave } t) await x.D.Banish(t, x.Self); }, x => CanBanishGrave(x, x.Opp) && x.Targetable(x.Their.Grave).Any(), async x => await x.Target(x.Their.Grave, "Banish which card?"));
        Spell("Bubble Crash", async x =>
        {
            foreach (var p in new[] { x.Me, x.Opp })
            {
                var pl = x.D.P(p); int extra = pl.Hand.Count + pl.FieldCards.Count(c => c != x.Self) - 5;
                var pool = pl.Hand.Concat(pl.FieldCards.Where(c => c != x.Self && !x.D.Unaffected(c, x.Self))).ToList(); extra = Math.Min(extra, pool.Count);
                if (extra > 0) foreach (var c in await x.D.Pick(p, pool, extra, extra, $"Bubble Crash: send {extra} cards to the GY", x.Self)) await x.D.ToGrave(c, x.Self);
            }
        }, x => x.D.Players.Any(p => p.Hand.Count + p.FieldCards.Count(c => c != x.Self) >= 6));
        Spell("Hidden Spellbook", async x => { foreach (var c in x.T.Where(c => c.Loc == Loc.Grave && !x.D.NecroLocked(x.Me))) await x.D.ToDeck(c, top: true); x.D.Shuffle(x.Me); },
            x => x.D.TurnPlayer == x.Me && !x.D.NecroLocked(x.Me) && x.Targetable(x.My.Grave.Where(c => c.Data.IsSpell)).Count() >= 2, async x => await x.Target(x.My.Grave.Where(c => c.Data.IsSpell), "Shuffle which 2 Spells into your Deck?", 2));
        Spell("Ante", async x =>
        {
            var a = x.My.Hand.Count > 0 ? await x.Pick(x.My.Hand.Where(c => c != x.Self), "Ante: reveal which card?") : null;
            var b = x.Their.Hand.Count > 0 ? await x.D.PickOne(x.Opp, x.Their.Hand, "Ante: reveal which card?", x.Self) : null;
            if (a == null || b == null) return;
            x.D.Reveal(x.Opp, a); x.D.Reveal(x.Me, b);
            int la = a.Data.IsMonster ? a.Data.Level : 0, lb = b.Data.IsMonster ? b.Data.Level : 0;
            if (la == lb) return;
            var (lose, p) = la < lb ? (a, x.Me) : (b, x.Opp);
            await x.D.ToGrave(lose, x.Self); await x.D.Damage(p, 1000, x.Self);
        }, x => x.My.Hand.Any(c => c != x.Self) && x.Their.Hand.Count > 0);
        Spell("Arsenal Robber", async x =>
        {
            if (await x.D.PickOne(x.Opp, x.Their.Deck.Where(c => c.Data.IsSpell && c.Data.Is("Equip")), "Arsenal Robber: send 1 Equip Spell from your Deck to the GY", x.Self) is { } c) { await x.D.ToGrave(c, x.Self); x.D.Shuffle(x.Opp); }
        }, x => x.Their.Deck.Any(c => c.Data.IsSpell && c.Data.Is("Equip")));
        Spell("Ray of Hope", async x => { if (x.D.NecroLocked(x.Me)) return; foreach (var c in await x.PickN(x.My.Grave.Where(c => c.Data.IsMonster && c.Data.Attribute == "LIGHT"), 2, 2, "Return 2 LIGHT monsters to your Deck")) await x.D.ToDeck(c, top: true); x.D.Shuffle(x.Me); },
            x => !x.D.NecroLocked(x.Me) && x.My.Grave.Count(c => c.Data.IsMonster && c.Data.Attribute == "LIGHT") >= 2);
        Spell("Altar for Tribute", async x =>
        {
            if (x.T0 is not { Loc: Loc.Monster } m) return;
            int atk = Math.Max(0, (m.AsMonster ?? m.Data).Atk);
            await x.D.ToGrave(m, x.Self);
            if (!m.OnField) await x.D.Gain(x.Me, atk, x.Self);
        }, x => x.Targetable(x.MyMonsters()).Any(), async x => await x.Target(x.MyMonsters(), "Send which monster to the GY?"));
        Spell("Blasting the Ruins", async x => await x.D.Damage(x.Opp, 3000, x.Self), x => x.My.Grave.Count >= 30);
        Spell("D.D. Borderline", async x => { x.Self.Vars["stay"] = 1; }).Forbid = (x, q, c) => q == Q.BattlePhase && x.Self.OnField && x.Self.FaceUp && !x.My.Grave.Any(c => c.Data.IsSpell);
        Spell("Soul Reversal", async x => { if (!x.D.NecroLocked(x.Me) && await x.Pick(x.My.Grave.Where(IsFlipMonster), "Return which Flip monster to the top of your Deck?") is { } c) await x.D.ToDeck(c, top: true); }, x => !x.D.NecroLocked(x.Me) && x.My.Grave.Any(IsFlipMonster));
        Spell("Blessings of the Nile", async x => { x.Self.Vars["stay"] = 1; }).On = async (x, e) =>
        {
            if (e.Kind == EvKind.Discarded && e.Player == x.Me && !e.Cost && e.Other?.Controller == x.Opp && x.Self.OnField && x.Self.FaceUp) await x.D.Gain(x.Me, 1000, x.Self);
        };
        Spell("Serial Spell", async x =>
        {
            var l = x.Ev!.Link!;
            if (l.S.Run != null) await l.S.Run(l.X);
        }, x => x.Ev is { Kind: EvKind.Activated, Link: { IsCardActivation: true } l } && l.Player == x.Me && l.Card.Data.IsSpell && l.Card.Data.Is("Normal") && x.My.Hand.Any(c => c != x.Self) && x.My.Hand.All(c => c == x.Self || x.MaySend(c)),
        async x => await x.D.Discard(x.Me, x.My.Hand.Where(c => c != x.Self).ToList(), x.Self)).Note = "It resolves the chained Normal Spell's effect once more (with that Spell's own choices).";
        Spell("Good Goblin Housekeeping", async x =>
        {
            await x.D.Draw(x.Me, 1 + x.My.Grave.Count(c => c.Name == "Good Goblin Housekeeping"));
            if (await x.Pick(x.My.Hand, "Return which card to the bottom of your Deck?") is { } c) await x.D.ToDeck(c, top: false);
        }, x => CanDraw(x, 1 + x.My.Grave.Count(c => c.Name == "Good Goblin Housekeeping")));
        {
            var s = Spell("Grave Lure", async x =>
            {
                if (x.Their.Deck.FirstOrDefault() is not { } c) return;
                x.D.Reveal(x.Me, c); x.D.Reveal(x.Opp, c);
                x.D.Flags[$"lure{c.Uid}"] = 1;
                x.D.Shuffle(x.Opp);
                var d = x.D;
                d.Watch(int.MaxValue, async e => { if (c.Loc is not (Loc.Deck or Loc.Hand) || e.Kind == EvKind.ToHand && e.Card == c) d.Flags.Remove($"lure{c.Uid}");   // it left the Deck another way: no longer face-up in it
                    if (e.Kind == EvKind.Drew && e.Cards?.Contains(c) == true && d.Flags.GetValueOrDefault($"lure{c.Uid}") == 1 && c.Loc == Loc.Hand) { d.Flags.Remove($"lure{c.Uid}"); await d.ToGrave(c, x.Self); } });
            }, x => x.Their.Deck.Count > 0);
        }
        Spell("Double Attack", async x =>
        {
            if (x.T0 is { Loc: Loc.Monster, FaceUp: true } m) { int turn = x.D.Turn; x.D.LingerAllow(turn, (q, c, p) => q == Q.DoubleAttack && c == m); }
        }, x => x.My.Hand.Any(c => c.Data.IsMonster && x.MaySend(c) && Twice(x, c.Data.Level).Any()),
        async x => { if (await x.Pick(x.My.Hand.Where(c => c.Data.IsMonster && x.MaySend(c) && Twice(x, c.Data.Level).Any()), "Discard which monster?") is { } c) { int lv = c.Data.Level; await x.D.Discard(x.Me, new[] { c }, x.Self); await x.Target(Twice(x, lv), "Which monster attacks twice this turn?"); } });
        static IEnumerable<Card> Twice(Ctx x, int lv) => x.Targetable(x.MyMonsters().Where(m => m.FaceUp && x.D.Level(m) < lv));
        Spell("Simultaneous Loss", async x => { foreach (var p in x.D.Players) foreach (var c in p.Deck.Take(1).ToList()) await x.D.ToGrave(c, x.Self); }, x => x.D.Players.All(p => p.Deck.Count > 0));
        Spell("Next to be Lost", async x =>
        {
            if (x.T0 is not { Loc: Loc.Monster, FaceUp: true } m) return;
            if (x.My.Deck.FirstOrDefault(c => NameOf(c) == NameOf(m)) is { } c) { await x.D.ToGrave(c, x.Self); x.D.Shuffle(x.Me); }
        }, x => x.Targetable(Twins(x)).Any(), async x => await x.Target(Twins(x), "Select which monster?"));
        static IEnumerable<Card> Twins(Ctx x) => x.MyMonsters().Where(m => m.FaceUp && x.My.Deck.Any(c => NameOf(c) == NameOf(m)));
        Spell("Success Probability 0%", async x =>
        {
            for (int i = 0; i < 2 && x.Their.Extra.Count > 0; i++) await x.D.ToGrave(x.Their.Extra[x.D.Rng.Int(x.Their.Extra.Count)], x.Self);
        }, x => x.Their.Extra.Count(c => c.Data.IsFusion) >= 2);
        Spell("Crystal Blessing", async x =>
        {
            foreach (var c in x.T.Where(c => c.Loc == Loc.Grave && !x.D.NecroLocked(x.Me)))
                await PlaceAsSpell(x, c);
        }, x => x.My.FreeSpellZones > (x.Self.Loc == Loc.Hand ? 1 : 0) && !x.D.NecroLocked(x.Me) && x.Targetable(x.My.Grave.Where(c => c.Data.IsMonster && c.In("Crystal Beast"))).Any(),
        async x => { var l = x.Targetable(x.My.Grave.Where(c => c.Data.IsMonster && c.In("Crystal Beast"))).ToList(); x.T.AddRange(await x.PickN(l, 1, Math.Min(2, l.Count), "Place which Crystal Beasts?")); });
        Spell("Hard-sellin' Zombie", async x => { x.Self.Vars["stay"] = 1; }).On = async (x, e) =>
        {
            if (e.Kind == EvKind.BattleDamage && e.Player == x.Opp && e.Card?.Controller == x.Me && x.Self.OnField && x.Self.FaceUp && !x.D.NecroLocked(x.Opp) && x.Their.Grave.Any()
                && await x.Pick(x.Their.Grave, "Return which card from your opponent's GY to the bottom of their Deck?") is { } c) await x.D.ToDeck(c, top: false);
        };
        Spell("Volcanic Recharge", async x => { if (x.D.NecroLocked(x.Me)) return; foreach (var c in await x.PickN(x.My.Grave.Where(c => c.Data.IsMonster && c.Name.Contains("Volcanic")), 1, 3, "Return up to 3 Volcanic monsters to your Deck")) await x.D.ToDeck(c, top: true); x.D.Shuffle(x.Me); },
            x => !x.D.NecroLocked(x.Me) && x.My.Grave.Any(c => c.Data.IsMonster && c.Name.Contains("Volcanic")));
        Reclamation("Trap Reclamation", false);
        Reclamation("Spell Reclamation", true);
        {
            var s = Spell("Cry Havoc!", async x => { x.Self.Vars["stay"] = 1; });
            s.IgnCan = x => x.D.Phase is Phase.Main1 or Phase.Main2 && CanBanishGrave(x) && x.My.Grave.Any(c => c.Data.IsMonster) && Havoc(x).Any();
            static IEnumerable<Card> Havoc(Ctx x) => x.My.Hand.Where(c => c.IsNormal() && (x.D.CanSummonNow(c) || x.D.CanSummonNow(c, set: true)));
            s.IgnRun = async x => { if (await x.Pick(x.My.Grave.Where(c => c.Data.IsMonster), "Banish which monster from your GY?") is not { } c) return; await x.D.Banish(c, x.Self);
                if (await x.Pick(Havoc(x), "Normal Summon or Set which Normal Monster?") is not { } n) return;
                bool set = x.D.CanSummonNow(n, set: true) && (!x.D.CanSummonNow(n) || await x.D.ChooseText(x.Me, n.Name, new[] { "Normal Summon", "Set" }, x.Self) == 1);
                await x.D.SummonNow(n, set);
            };
        }
        Spell("Transmigration Break", async x => { x.Self.Vars["stay"] = 1; }).Forbid = (x, q, c) => q == Q.GraveToDeck && x.Self.OnField && x.Self.FaceUp;
        Spell("Quick Charger", async x => { foreach (var c in await x.PickN(x.My.Grave.Where(c => c.Data.IsMonster && c.Name.Contains("Batteryman") && c.Data.Level <= 4), 2, 2, "Add 2 Batterymen to your hand")) await x.D.ToHand(c, x.Self); },
            x => !x.D.NecroLocked(x.Me) && x.My.Grave.Count(c => c.Data.IsMonster && c.Name.Contains("Batteryman") && c.Data.Level <= 4) >= 2);
    }
}
