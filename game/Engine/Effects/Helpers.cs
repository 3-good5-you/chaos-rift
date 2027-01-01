namespace PoC.Engine;

/// Small vocabulary the card scripts are written in.
public static class X
{
    public static IEnumerable<Card> MyMonsters(this Ctx x) => x.My.MonstersOnField;
    public static IEnumerable<Card> OppMonsters(this Ctx x) => x.Their.MonstersOnField;
    public static IEnumerable<Card> AllMonsters(this Ctx x) => x.D.AllMonsters;
    public static IEnumerable<Card> FaceUp(this IEnumerable<Card> l) => l.Where(c => c.FaceUp);
    public static IEnumerable<Card> FaceDown(this IEnumerable<Card> l) => l.Where(c => !c.FaceUp);
    public static IEnumerable<Card> Spells(this Ctx x, int p) => x.D.P(p).SpellsOnField;
    public static IEnumerable<Card> AllSpells(this Ctx x) => x.D.Players.SelectMany(p => p.SpellsOnField);

    /// Cards that effects may target (Lord of D. etc.).
    public static IEnumerable<Card> Targetable(this Ctx x, IEnumerable<Card> l) { x.D.Targeter = x.D.Affecting = x.Self; return l.Where(c => !x.D.Forbidden(Q.Target, c, x.Me) && !(c.Loc == Loc.Monster && x.D.Dying.Contains(c)) && !(c.Data.IsMonster && c.Loc == Loc.Monster && x.Self.Data.IsSpell && x.D.Forbidden(Q.AffectedBySpell, c))
        && !(c.Loc == Loc.Monster && x.Self.Data.IsTrap && x.D.Forbidden(Q.AffectedByTrap, c)) && !(c.Loc == Loc.Monster && x.Self.Data.IsMonster && x.D.Unaffected(c, x.Self))).ToList(); }

    public static Flow<Card?> Pick(this Ctx x, IEnumerable<Card> l, string text, bool optional = false) => x.D.PickOne(x.Me, l, text, x.Self, optional);
    /// "Your choice, if tied": only a real tie asks (2026-12-05 playtest: Hammer Shot asked with one candidate).
    public static async Flow<Card?> PickTied(this Ctx x, IEnumerable<Card> l, string text) { var c = l.ToList(); return c.Count == 1 ? c[0] : await x.Pick(c, text); }
    public static Flow<List<Card>> PickN(this Ctx x, IEnumerable<Card> l, int min, int max, string text) => x.D.Pick(x.Me, l, min, max, text, x.Self);
    public static Flow<bool> Ask(this Ctx x, string text) => x.D.YesNo(x.Me, text, x.Self);

    /// Pick a target now (at activation) and store it in x.T.
    public static async Flow Target(this Ctx x, IEnumerable<Card> l, string text, int n = 1)
    {
        x.Choices = x.Targetable(l).ToList();
        var t = await x.D.Pick(x.Me, x.Choices, n, n, text, x.Self);
        x.T.AddRange(t);
    }

    public static int Atk(this Ctx x, Card c) => x.D.Atk(c);
    /// This card's effect changes nothing on `c`, which is unaffected by it. Ask before writing its ATK / DEF.
    public static bool Spares(this Ctx x, Card c) => x.D.paying == 0 && x.D.Shrugs(c, x.Self);
    public static void Boost(this Ctx x, Card c, int atk, int def = 0) { if (!x.Spares(c)) x.D.Boost(c, atk, def); }
    public static int Def(this Ctx x, Card c) => x.D.Def(c);
    public static bool Valid(this Card c) => c.Loc == Loc.Monster;
    /// True while the card is still on the field in the same stay as now. For delayed undos of a "modatk"/"moddef"
    /// boost: once the card has left the field its Vars are gone, so taking the boost back would leave it with a
    /// minus in the GY / hand that it keeps when it returns (2026-12-04: Orgoth came back with red ATK).
    /// Switch its original ATK and DEF until the end of this turn; a second switch turns them back.
    public static void SwapStats(this Ctx x, Card m) { if (x.Spares(m)) return; if (m.Var("swapturn") == x.D.Turn) m.Vars.Remove("swapturn"); else m.Vars["swapturn"] = x.D.Turn; x.D.Seq++; }
    public static Func<bool> SameStay(this Card c) { int s = c.Stint; return () => c.Stint == s && c.Loc == Loc.Monster; }
    /// The same, and never turned face-down since: what was done to its ATK / DEF is still there to undo.
    public static Func<bool> SameUp(this Card c) { int n = c.Var("downs"); var stay = c.SameStay(); return () => stay() && c.Var("downs") == n; }
    public static bool IsUnion(this Card c) => c.Data.IsMonster && Scripts.Get(c.Data)?.IsUnion == true;
    /// Being destroyed right now by an effect that targeted it.
    public static bool DestroyerTargets(this Duel d, Card c) => d.Resolving is { } l && l.Card == d.Destroyer && l.X.T.Contains(c);
    /// It declared an attack this turn, also asked after the Battle Phase (Card.Attacks starts again at 0 there).
    public static bool AttackedThisTurn(this Ctx x, Card m) => m.Var("atkturn") == x.D.Turn;
    /// Face-up Continuous Spell on the field: also a Crystal Beast placed as one.
    public static bool IsContinuousSpell(this Card c) => c.FaceUp && (c.Data.IsSpell && c.Data.Is("Continuous") || c.IsSpellLike && c.Var("asspell") == 1 && c.EquippedTo == null);
    /// What this card was the last time it left the field: leaving clears its Vars, face and controller before
    /// LeftField / Destroyed reach it, so "after it was flipped", "while equipped", "this Set card" are read here.
    public static (Card c, int controller, int level, Loc to, int turn, bool faceUp, Dictionary<string, int> vars) Was(this Ctx x) => x.D.LeftFieldLog.FindLast(l => l.c == x.Self);
    public static int WasVar(this Ctx x, string key) => x.Was().vars?.GetValueOrDefault(key) ?? 0;
    /// "Cannot Summon / Set" rules: the player doing it, not the controller of the card (Monster Reborn on the other GY).
    public static bool By(int who, Card? c, int p) => p >= 0 ? p == who : c?.Controller == who;
    /// May you Special Summon at all (Token makers can't be activated under Guard Dog, Fossil Dyna...)?
    /// Asked with the token itself, so "cannot Summon other / non-Fairy / non-WATER monsters" count too.
    public static bool MaySummon(this Ctx x, string attr = "EARTH", string race = "Beast", int level = 1, int to = -1) =>
        !x.D.Forbidden(Q.SpecialSummon, new Card(-1, new CardData { Name = "Token", Kind = Kind.Monster, Frame = "Normal", Attribute = attr, Race = race, Level = level, Desc = "" }, to < 0 ? x.Me : to)
        { IsToken = true, Loc = x.Self.Data.Desc.Contains("(This card is also still a Trap") && x.Self.Loc == Loc.Spell ? Loc.Spell : Loc.None }, x.Me, to);   // a Trap Monster is on the field already
    /// "Reduce its Level by n until the end of this turn" (Cost Down, Level Tuning): they add up.
    public static void LowerLevel(this Ctx x, Card c, int n)
    {
        c.Vars["lvdown"] = n + (c.Var("lvdownturn") == x.D.Turn ? c.Var("lvdown") : 0);
        c.Vars["lvdownturn"] = x.D.Turn;
    }
    /// A Gemini monster is a Normal Monster in the GY, and face-up on the field until its Gemini Summon.
    static bool GeminiAsleep(Card c) => (c.Loc == Loc.Grave || c.Loc == Loc.Monster && c.FaceUp && c.Var("gemini") == 0) && Scripts.Get(c.Data)?.Gemini == true;
    public static bool IsNormal(this Card c) => c.Data.IsNormalMonster || GeminiAsleep(c) || NormalInHand(c);
    static bool NormalInHand(Card c) => c.Loc == Loc.Hand && c.Name == "Simorgh, Bird of Ancestry";
    public static bool IsEffectMonster(this Card c) => c.Data.IsEffect && !GeminiAsleep(c) && !NormalInHand(c);
    /// It left the field as a Gemini Summoned (Effect) monster.
    public static bool FellAwake(this Ctx x, Card c) => x.D.LeftFieldLog.FindLast(l => l.c == c).vars?.GetValueOrDefault("gemini") == 1;
    /// BattleDestroyedMonster: the loser was the opponent's monster (who controlled it, not who owns it).
    public static bool BeatTheirs(this Ctx x, Ev e) => x.D.LoserOf(e) == x.Opp;
    /// A Crystal Beast placed as a Spell instead of going to the GY is not in the log: it stays with its controller.
    public static int LoserOf(this Duel d, Ev e) => d.LastSide(e.Other);
    public static int LastSide(this Duel d, Card? c) => c is { Loc: Loc.Spell } sp && sp.Var("asspell") == 1 ? sp.Controller : d.LeftFieldLog.FindLast(l => l.c == c) is { c: not null } l && l.turn == d.Turn ? l.controller : -1;

    /// What a Summoning procedure (Script.ProcFrees) may use: with no free zone it has to be one of your own monsters
    /// (not the opponent's through Soul Exchange, not a copy in the hand), or the cost is paid and the Summon fails.
    public static IEnumerable<Card> Freeing(this Ctx x, IEnumerable<Card> pool) => x.D.FreeMonsterZones(x.Me) > 0 ? pool : pool.Where(m => m.Loc == Loc.Monster && m.Controller == x.Me);
    public static IEnumerable<Card> FreeTributes(this Ctx x) => x.Freeing(x.D.Tributable(x.Me));
    /// Pick n of them, at least one of them freeing a zone.
    public static async Flow<List<Card>> PickFreeing(this Ctx x, IEnumerable<Card> pool, int n, string text)
    {
        var all = pool.ToList(); var own = x.Freeing(all).ToList();
        if (own.Count == all.Count) return await x.PickN(all, n, n, text);
        var l = await x.PickN(own, 1, 1, text);
        if (l.Count == 1 && n > 1) l = l.Concat(await x.PickN(all.Except(l), n - 1, n - 1, text)).ToList();
        return l;
    }
    /// One of each name, each used up at once: the last chance to free a zone has to take the copy on the field.
    public static async Flow UseEach(this Ctx x, string[] names, Func<string, IEnumerable<Card>> of, string verb, Func<Card, Flow> use)
    {
        for (int i = 0; i < names.Length; i++)
        {
            bool later = names.Skip(i + 1).Any(n => of(n).Any(m => m.Loc == Loc.Monster && m.Controller == x.Me));
            if (await x.Pick(later ? of(names[i]) : x.Freeing(of(names[i])), $"{verb.Replace("{0}", names[i])}") is { } c) await use(c);
        }
    }
    /// "Send / discard it to the GY" can be paid: nothing banishes it instead (Macro Cosmos, Banisher of the Radiance), and it is no Token.
    public static bool MaySend(this Ctx x, Card c) => !c.IsToken && !x.D.Allowed(Q.BanishAny, c) && !(c.OnField && x.D.Allowed(Q.Banish, c));
    /// A cost or effect may Tribute it (Mask of Restrict, "cannot be Tributed").
    public static bool MayTribute(this Ctx x, Card? c = null) { c ??= x.Self; return !x.D.Forbidden(Q.Tribute, c) && !(x.D.IsResolving && x.D.paying == 0 && x.D.Unaffected(c, x.Self)); }   // Tributed by the effect, not as a cost: it would stay
    public static IEnumerable<Card> MyTributes(this Ctx x) => x.MyMonsters().Where(m => x.MayTribute(m));
    /// Monsters this effect may target and whose control can change: not Blindly Loyal Goblin, nor a second one of "you can only control 1" (2026-12-24:
    /// Change of Heart was offered and did nothing).
    public static IEnumerable<Card> Takeable(this Ctx x, IEnumerable<Card> l) => x.Targetable(l).Where(m => x.D.MayChangeControl(m));
    /// "Tribute 1 monster; take control of 1 of `theirs`": the Tributes that leave one you can take (your own "you can only control 1" frees theirs).
    public static List<Card> TributesToTake(this Ctx x, IEnumerable<Card> theirs) => x.D.Tributable(x.Me).Where(t => { x.D.AsIfGone = t; try { return x.Takeable(theirs).Any(); } finally { x.D.AsIfGone = null; } }).ToList();
    /// Those you may Special Summon now, free zones aside (Fossil Dyna Pachycephalo, "cannot be Special Summoned"...).
    public static IEnumerable<Card> Summonable(this Ctx x, IEnumerable<Card> l, bool ignore = false) => l.Where(c => x.D.CanSpecialSummon(c, x.Me, by: x.Self, ignoreZones: true, ignore: ignore));
    /// Only the rules on you: may this card be Special Summoned at all (what a random or unknown pick could hit)?
    public static bool MaySummon(this Ctx x, Card c) => c.Data.IsMonster && !x.D.Forbidden(Q.SpecialSummon, c, x.Me, x.Me);
    public static bool Is(this Ev e, EvKind k, Card c) => e.Kind == k && e.Card == c;
    public static bool IsRace(this Ctx x, Card c, string race) => x.D.Race(c) == race;
    public static bool IsAttr(this Ctx x, Card c, string a) => x.D.IsAttr(c, a);
    public static bool Named(this Card c, string name) => c.Name == name;
    public static bool Turn(this Ctx x) => x.D.TurnPlayer == x.Me;
    public static bool Summoned(this Ev e, params SummonKind[] k) => e.Kind == EvKind.Summoned && k.Contains((SummonKind)e.Arg);
    public static bool IsNormalOrFlip(this Ev e) => e.Summoned(SummonKind.Normal, SummonKind.Tribute, SummonKind.Flip);

    /// Monsters in a deck search that the PoC recruiters may fetch (no Ritual/Fusion).
    public static IEnumerable<Card> DeckMonsters(this Ctx x, Func<Card, bool> f) => x.My.Deck.Where(c => c.Data.IsMonster && f(c));

    public static async Flow Search(this Ctx x, Func<Card, bool> f, string text, bool optional = false)
    {
        var c = await x.Pick(x.My.Deck.Where(c => f(c) && !x.D.Forbidden(Q.Search, c)), text, optional);   // Deck Lockdown: nothing to ask for
        if (c != null) await x.D.ToHand(c, x.Self);
        x.D.Shuffle(x.Me);
    }

    public static async Flow Recruit(this Ctx x, Func<Card, bool> f, string text, bool? defense = null, bool faceDownAllowed = false)
    {
        if (x.D.FreeMonsterZones(x.Me) == 0) return;
        var c = await x.Pick(x.My.Deck.Where(c => c.Data.IsMonster && !c.Data.IsRitual && !c.Data.IsFusion && f(c) && x.D.CanSpecialSummon(c, x.Me, by: x.Self)), text, optional: true);
        if (c != null)
        {
            bool def = defense ?? await x.D.ChoosePosition(x.Me, c);
            await x.D.SpecialSummon(c, x.Me, def, faceUp: !(def && faceDownAllowed), by: x.Self);
        }
        x.D.Shuffle(x.Me);
    }

    public static bool InGrave(this Ctx x) => x.Self.Loc == Loc.Grave;
    public static bool OnFieldUp(this Ctx x) => x.Self.Loc == Loc.Monster && x.Self.FaceUp;
}
