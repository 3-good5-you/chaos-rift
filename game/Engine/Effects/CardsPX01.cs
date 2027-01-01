namespace PoC.Engine;

// 3.0 expansion, test group "Coin / dice" (game/CARD_TEST_PLAN.md day 1, lab game/labs/01-coin-dice.bat).
// Dice Re-Roll and Lucky Chance live in CardsPX15 (they hook another card's die roll / coin toss).
public static partial class Scripts
{
    static void CardsPX01(CardDb db)
    {
        static bool Active(Ctx x) => x.Self.Loc == Loc.Spell && x.Self.FaceUp;   // a face-up Continuous Trap
        static IEnumerable<Card> OppField(Ctx x) => x.OppMonsters().Concat(x.Spells(x.Opp));
        static IEnumerable<Card> AllField(Ctx x) => x.AllMonsters().Concat(x.AllSpells());

        // Toss a coin and call it: right = banish the opponent's whole GY; wrong = mill that many from your own Deck.
        Spell("Fiend Comedian", async x =>
        {
            int n = x.Their.Grave.Count;
            if (await x.D.CallCoin(x.Me, x.Self)) foreach (var c in x.Their.Grave.ToList()) await x.D.Banish(c, x.Self);
            else foreach (var c in x.My.Deck.Take(n).ToList()) await x.D.ToGrave(c, x.Self);
        }, x => x.Their.Grave.Count > 0 && x.My.Deck.Count >= x.Their.Grave.Count);   // ruling: not with fewer cards in the Deck than you may have to send

        // Sent to the GY by battle: call a coin; right = destroy 1 opponent's monster (not a target).
        S("Kryuel").On = async (x, e) =>
        {
            if (!e.Is(EvKind.Destroyed, x.Self) || !e.Battle || x.Self.Loc != Loc.Grave || !x.OppMonsters().Except(x.D.Dying).Any()) return;
            if (!await x.D.CallCoin(x.Me, x.Self)) return;
            if (await x.Pick(x.OppMonsters().Except(x.D.Dying), "Kryuel: destroy which monster?") is { } t) await x.D.Destroy(t, x.Self);
        };

        // Your Standby Phase: roll (again on a 6); destroy the opponent's monster in Main Monster Zone 1-5.
        {
            var s = S("Needle Wall");
            s.On = async (x, e) =>
            {
                if (e.Kind != EvKind.Standby || e.Player != x.Me || !Active(x)) return;
                int r;
                do r = x.D.Die(x.Me, x.Self); while (r == 6);
                if (x.Their.Monsters[r - 1] is { } t) await x.D.Destroy(t, x.Self);
            };
            s.Note = "The opponent's Monster Zones count 1-5 as the engine numbers them (zone 1 = the first zone).";
        }

        // Once per turn: roll twice, choose a result, destroy 1 monster on the field of that Level.
        {
            var s = S("Roulette Barrel");
            s.OncePerTurn = true;
            s.Can = x => x.AllMonsters().Any(m => m.FaceUp);
            s.Run = async x =>
            {
                int a = x.D.Die(x.Me, x.Self), b = x.D.Die(x.Me, x.Self);
                int lv = a == b ? a : await x.D.ChooseText(x.Me, $"Roulette Barrel: destroy a Level {a} or Level {b} monster?", new[] { $"Level {a}", $"Level {b}" }, x.Self) == 0 ? a : b;
                var hit = x.AllMonsters().Where(m => m.FaceUp && x.D.Level(m) == lv).ToList();
                if (await x.Pick(hit, $"Roulette Barrel: destroy which Level {lv} monster?") is { } t) await x.D.Destroy(t, x.Self);
            };
        }

        // Archfiends: pay LP each of your Standby Phases (none under Pandemonium; can't pay = destroyed); targeted by
        // the opponent: roll, a 3 negates and destroys that card.
        Script DieArchfiend(string name, int lp)
        {
            var s = S(name);
            s.On = async (x, e) =>
            {
                if (e.Kind == EvKind.Standby && e.Player == x.Me && Up(x) && x.D.CountActive("Pandemonium") == 0) { if (x.My.Lp < lp) await x.D.Destroy(x.Self); else x.D.Pay(x.Me, lp, x.Self); }
            };
            RollWhenTargeted(s, 3);
            return s;
        }
        DieArchfiend("Shadowknight Archfiend", 900).BattleDamage = (x, src, to, dmg) => src == x.Self && to == x.Opp ? dmg / 2 : dmg;
        DieArchfiend("Vilepawn Archfiend", 500).Forbid = (x, q, c) => q == Q.BeAttacked && Up(x) && c != null && c != x.Self && c.Controller == x.Me
            && c.Loc == Loc.Monster && c.FaceUp && c.In("Archfiend") && c.Name != "Vilepawn Archfiend";

        // Once per turn: target 1 opponent's card; 3 coins, 2+ heads destroys it (Barrel Dragon, any card).
        {
            var s = S("Blowback Dragon");
            s.OncePerTurn = true;
            s.Can = x => x.Targetable(OppField(x)).Any();
            s.Cost = async x => await x.Target(OppField(x), "Target which card?");
            s.Run = async x =>
            {
                int heads = await x.D.TossCoins(x.Me, 3, x.Self);
                if (heads >= 2 && x.T0 is { } t && t.Loc is Loc.Monster or Loc.Spell or Loc.Field) await x.D.Destroy(t, x.Self);
            };
        }

        // Battles a monster: at the start of the Damage Step (ruling: a face-down monster isn't flipped yet, and a face-down
        // Sasuke that is attacked missed it), call a coin; right = destroy that monster.
        S("Sasuke Samurai 4").On = async (x, e) =>
        {
            if (e.Kind != EvKind.DamageStart || !Up(x)) return;
            var foe = e.Card == x.Self ? e.Other : e.Other == x.Self ? e.Card : null;
            if (foe == null || !foe.Valid()) return;
            if (await x.D.CallCoin(x.Me, x.Self) && foe.Valid()) await x.D.Destroy(foe, x.Self);
        };

        // Once per turn: call a coin; right = 1000 to the opponent, wrong = 1000 to you.
        {
            var s = S("Abare Ushioni");
            s.OncePerTurn = true;
            s.Run = async x => await x.D.Damage(await x.D.CallCoin(x.Me, x.Self) ? x.Opp : x.Me, 1000, x.Self);
        }

        // Show a monster in your hand, roll: 1 = it goes to the GY; 2-6 = its Level becomes the result this turn.
        Spell("Level Conversion Lab", async x =>
        {
            if (await x.Pick(x.My.Hand.Where(c => c.Data.IsMonster && c.Data.Level > 0), "Show which monster from your hand?") is not { } m) return;
            x.D.Reveal(x.Opp, m);
            int r = x.D.Die(x.Me, x.Self);
            if (r == 1) await x.D.ToGrave(m, x.Self);
            else { m.Vars["lvset"] = r; m.Vars["lvsetturn"] = x.D.Turn; m.Vars.Remove("lvdownturn"); }   // an earlier Cost Down is overwritten, a later one counts
        }, x => x.My.Hand.Any(c => c.Data.IsMonster && c.Data.Level > 0));

        // Each opponent's attack on a face-up Defense monster: call a coin; right = it turns to Attack Position,
        // wrong = you take the difference (attacker's ATK over its DEF).
        S("Prepare to Strike Back").On = async (x, e) =>
        {
            if (e.Kind != EvKind.AttackDeclared || e.Player != x.Opp || !Active(x) || !x.D.AttackStands || e.Other is not { } t || !t.Valid() || !t.FaceUp || !t.Defense) return;
            if (await x.D.CallCoin(x.Me, x.Self)) { if (t.Valid()) await x.D.ChangePosition(t, false, by: x.Self); }
            else if (e.Card is { } a && x.Atk(a) > x.Def(t)) await x.D.Damage(x.Me, x.Atk(a) - x.Def(t), x.Self);
        };
        S("Prepare to Strike Back").Note = "Wrong call: you take the attacker's ATK minus the target's DEF at once (1900 into DEF 1000 = 900), then the battle goes on with no battle damage (the target is in Defense). Right call: the target turns to Attack Position and battles ATK against ATK, so its controller can still take battle damage (1900 into a 1700 = 200).";

        // Only with an empty hand: 3 dice, damage = their sum x 100.
        Spell("Fire Darts", async x =>
        {
            int sum = x.D.Die(x.Me, x.Self) + x.D.Die(x.Me, x.Self) + x.D.Die(x.Me, x.Self);
            await x.D.Damage(x.Opp, sum * 100, x.Self);
        }, x => x.My.Hand.Count == 0);

        // Both players toss: Heads gains 2000, Tails takes 2000.
        Spell("The Paths of Destiny", async x =>
        {
            // both toss first; two Tails hit both players at the same time (a draw if both had 2000 or less)
            bool mine = await x.D.TossCoins(x.Me, 1, x.Self) == 1, theirs = await x.D.TossCoins(x.Opp, 1, x.Self) == 1;
            if (!mine && !theirs) { await x.D.DamageBoth(x.Me, 2000, x.Self); return; }
            if (mine) await x.D.Gain(x.Me, 2000, x.Self);
            if (theirs) await x.D.Gain(x.Opp, 2000, x.Self);
            if (!mine || !theirs) await x.D.Damage(mine ? x.Opp : x.Me, 2000, x.Self);
        });

        // Discard 1, target 1 card on the field; roll, destroy it unless 1 or 6. (No once-per-turn.)
        {
            var s = S("Snipe Hunter");
            s.Can = x => x.My.Hand.Count > 0 && x.Targetable(AllField(x)).Any();
            s.Cost = async x =>
            {
                await x.D.Discard(x.Me, await x.PickN(x.My.Hand, 1, 1, "Discard 1 card (cost)"), x.Self);
                await x.Target(AllField(x), "Target which card?");
            };
            s.Run = async x =>
            {
                int r = x.D.Die(x.Me, x.Self);
                if (r is not (1 or 6) && x.T0 is { } t && t.Loc is Loc.Monster or Loc.Spell or Loc.Field) await x.D.Destroy(t, x.Self);
            };
        }

        // Once per turn: 3 coins. 3 heads: destroy all opponent's monsters; 2: discard 1 random card from their hand;
        // 1: destroy 1 card you control; 0 (3 tails): discard your whole hand.
        {
            var s = S("Gambler of Legend");
            s.OncePerTurn = true;
            s.Run = async x =>
            {
                switch (await x.D.TossCoins(x.Me, 3, x.Self))
                {
                    case 3: await x.D.Destroy(x.OppMonsters().ToList(), x.Self); break;
                    case 2: if (x.Their.Hand.Count > 0) await x.D.Discard(x.Opp, new[] { x.Their.Hand[x.D.Rng.Int(x.Their.Hand.Count)] }, x.Self, random: true); break;
                    case 1: if (await x.Pick(x.MyMonsters().Concat(x.Spells(x.Me)), "Gambler of Legend: destroy 1 card you control") is { } c) await x.D.Destroy(c, x.Self); break;
                    default: await x.D.Discard(x.Me, x.My.Hand.ToList(), x.Self); break;
                }
            };
        }

        // Counter Trap: the opponent activates a card / monster effect that rolls a die: negate and destroy it.
        Spell("Dice Try!", async x => await x.D.Negate(x.Ev!.Link!),
            x => x.Ev is { Kind: EvKind.Activated } e && e.Player == x.Opp && RollsDie(e.Link!));
    }

    /// Does this chain link itself roll a die? Not Dice Re-Roll / Dimension Dice (others roll), not the activation of a
    /// Continuous or Field card that rolls later (Needle Wall), not an Archfiend's effect (its roll is never a link),
    /// not Knight of Twin Swords' Summon from the hand.
    static bool RollsDie(Link l) => l.Card.Name is not ("Dice Re-Roll" or "Dimension Dice")
        && !(l.IsCardActivation && (l.Card.Data.Is("Continuous") || l.Card.Data.Is("Field"))) && !(l.Card.Data.IsMonster && (l.S.FromHand || l.Card.In("Archfiend"))) && RollsDie(l.Card.Data.Desc);

    /// "When this card is specified as a target of the effect of a card controlled by your opponent, when resolving the
    /// effect, roll a six-sided die. If the result is ..., negate the effect and destroy the opponent's card."
    internal static void RollWhenTargeted(Script s, params int[] hits) => RollWhenTargeted(s, (x, l) => l.X.T.Contains(x.Self), hits);
    internal static void RollWhenTargeted(Script s, Func<Ctx, Link, bool> aimed, params int[] hits) =>
        s.BeforeResolve = async (x, l) => { if (l.Player == x.Opp && aimed(x, l) && hits.Contains(x.D.Die(x.Me, x.Self))) await x.D.Negate(l, activation: false); };   // "negate the effect"

    static bool RollsDie(string desc) => System.Text.RegularExpressions.Regex.IsMatch(desc, @"\broll(s|ed)?\b[^.]*\b(die|dice)\b", System.Text.RegularExpressions.RegexOptions.IgnoreCase);
}
