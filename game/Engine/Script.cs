namespace PoC.Engine;

public enum EvKind
{
    Summoned,        // Card, Summon kind in Arg (SummonKind)
    Set,             // monster Set face-down: Card
    Flipped,         // Card turned face-up (flip effects): Card
    Destroyed,       // Card, Other = destroyer (battle opponent or effect card), Battle flag
    ToGrave,         // Card arrived in a Graveyard; From = previous location
    LeftField,       // Card left the field (any destination); From
    ToHand,          // Card returned/added to hand; From
    AttackDeclared,  // Card = attacker, Other = target (null = direct)
    DamageCalc,      // Card = attacker, Other = defender (window before damage calculation)
    BattleDamage,    // Card = monster that dealt it, Player = damaged player, Amount
    Damage,          // any LP damage: Player, Amount, Battle flag, Other = source card
    Gain,            // LP gained: Player, Amount
    Activated,       // Link = the chain link just added
    Standby, EndPhase, DrawPhase, BattleStart, BattleEnd, MainStart, // Player = turn player
    Drew,            // Player, Amount, Arg = 1 when during the Draw Phase
    Discarded,       // Player, Cards, Other = effect source
    Equipped,        // Card = equip, Other = monster
    ControlChanged,  // Card, Player = new controller
    PositionChanged, // Card
    BattleDestroyedMonster, // Card = the monster that won, Other = the destroyed monster
    AfterDamage,     // end of a battle's damage step: Card = attacker, Other = defender
    Revealed,        // cards shown to a player (Cards, Player = who sees them); presentation only
    Coin,            // coin toss: Player = tosser, Other = source card, Amount = coins, Arg = heads bitmask, Call = 1 heads / 0 tails / -1 none; presentation only
    Die,             // die roll: Player = roller, Other = source card, Amount = result 1-6, Arg = 1 when Dice Re-Roll rolled it again; presentation only
    Negated,         // a chain link's activation was negated: Card, Player = who activated it; presentation only
    Triggered,       // never raised by the engine: the field's own step for Duel.OnTriggered
    Banished,        // Card was banished; From = where it was
    AfterCalc,       // after damage calculation, before anything is destroyed: Card = attacker, Other = defender
    Placed,          // a monster card was placed face-up in a Spell & Trap Zone as a Continuous Spell: Card, Player
    Unaffected,      // an effect did nothing to Card, which is unaffected by it: Other = the effect's card; presentation only
    Milled,          // cards sent from the Deck to the GY by an effect that reports it (Lightsworn): Player, Cards, Other = the effect's card
    DamageStart,     // start of the Damage Step, before a face-down defender is flipped: Card = attacker, Other = defender
    Resolved,        // a chain link finished resolving: Link, Card, Player (Chain Burst: "immediately after it resolves")
    Shuffled,        // Player's Deck was shuffled mid-duel; presentation only
    Searched,        // Card was added from the Deck to the hand by an effect: raised only while something answers it (Drastic Drop Off)
}

public sealed class Ev
{
    public EvKind Kind;
    public Card? Card, Other;
    public int Player = -1, Amount, Arg, Call = -1;
    public bool Battle;
    public bool Cost;            // Discarded: discarded as a cost (not "by a card effect")
    public int Summoner = -1;    // Summoned: who Special Summoned it (Player is whose field it is on)
    public Loc From;
    public bool Own, ByLink;    // Summoned: by its own Summoning procedure (that Summon can be negated); by a chain link that resolves (its activation could be)
    public Link? Link;
    public List<Card>? Cards;
    public int Group;            // ToGrave: cards sent there at the same time share it ("each time a monster(s) is sent": once)
    public HashSet<Card>? Ran;   // held (Duel.held): the cards that already reacted when it happened
    public override string ToString() => $"{Kind} {Card} {Other} p{Player} {Amount}";
}

/// Questions the engine asks the field: "is X forbidden?" / "is X allowed?"
public enum Q
{
    Attack, DirectAttack, ChangePos, NormalSummon, SetMonster, SpecialSummon, FlipSummon,
    Activate,          // activating this card (or its effect)
    SetSpell,          // setting this spell/trap from hand
    Negate,            // this card's effects are negated
    Target,            // this card cannot be targeted by card effects
    Tribute,           // this card cannot be tributed
    BeAttacked,        // this card cannot be chosen as an attack target
    AffectedBySpell,   // unaffected by spells
    TakeDamage,        // Card = null, use Player via Ctx: damage to that player becomes 0
    MustBeAttacked,    // Allow: attacks must target this card
    AttackFromDefense, // Allow: may attack in Defense Position (still using ATK)
    Piercing,          // Allow: piercing battle damage
    DoubleAttack,      // Allow: can attack twice
    NoBattleDamageToController, // Allow: controller takes no battle damage from this card's battles
    NoHandLimit,       // Allow: no hand-size limit for that player
    SetFaceDown,       // Forbid: monsters cannot be Set face-down (they go face-up Defense)
    Banish,            // cards sent to the Graveyard are banished instead (Allow, global)
    TakeEffectDamage,  // Forbid (Card = null, player via QueryPlayer): that player takes no effect damage
    BattlePhase,       // Forbid: that player (D.QueryPlayer) can't conduct the Battle Phase (D.D. Borderline)
    DamageIsGain,      // Allow: effect damage to that player (D.QueryPlayer) becomes LP gain (Prime Material Dragon)
    GainIsDamage,
    AffectedByTrap,
    BanishAny,         // Allow: this card going to the GY from anywhere is banished instead (Chaos Distill)    // Forbid: this card is unaffected by Trap effects (targeting, destruction, moving, stat changes)      // Allow (player via QueryPlayer): that player's LP gains become damage instead (Bad Reaction to Simochi)
    AffectedByMonster, // Forbid: unaffected by this monster effect (Duel.Affecting = the monster)
    ChangeControl,     // Forbid: control of this card cannot switch
    DestroyByBattle,   // Forbid: this card cannot be destroyed by battle
    DestroyByEffect,   // Forbid: this card cannot be destroyed by card effects (Duel.Destroyer = the effect's card)
    GraveToDeck,       // Forbid: this card cannot return from the GY to the Deck (it is banished instead: Transmigration Break)
    Draw,              // Forbid (Card = null, player): that player cannot draw outside the Draw Phase
    FieldToHand,       // Forbid: this Monster Card cannot return from the field to the hand (it is banished instead: Degenerate Circuit)
    Search,            // Forbid: this card cannot be added from the Deck to the hand (Deck Lockdown)
}

/// One Fusion Material: a label for prompts, the test, and the listed name (named materials can be substituted).
public sealed record Mat(string Label, Func<Card, bool> Ok, string? Name = null, bool More = false);   // More: "1+" (one or more)

public sealed class Stat
{
    public int BaseAtk, BaseDef, Atk, Def, Level;
    public string Race, Attr;
    public string[]? AlsoAttrs;   // Elemental Mistress Doriado
    public bool IsAttr(string a) => Attr == a || AlsoAttrs?.Contains(a) == true;
    public Stat(Card c)
    {
        var d = c.AsMonster ?? c.Data;   // a Trap Monster uses its monster stats
        BaseAtk = d.Atk; BaseDef = d.Def; Level = d.Level;
        Race = d.Race; Attr = d.Attribute;
    }
    public void Add(int atk, int def) { Atk += atk; Def += def; }
    public Stat Copy() => (Stat)MemberwiseClone();
    public bool Same(Stat o) => BaseAtk == o.BaseAtk && BaseDef == o.BaseDef && Atk == o.Atk && Def == o.Def && Level == o.Level && Race == o.Race && Attr == o.Attr && AlsoAttrs == o.AlsoAttrs;
}

public sealed class Link
{
    public Card Card = null!;
    public Script S = null!;
    public int Player;
    public Ctx X = null!;
    public int Number;
    public int SentGroup;           // Ev.Group of what this link sends to the GY
    public bool Negated;
    public bool ActivationNegated;   // ...the activation itself, so it was never activated ("each time a Spell Card is activated"); false: only its effect
    public readonly List<(Card Card, int Stint)> Stays = new();   // its targets on the field and their stay (Card.Stint) as it was activated
    public readonly List<Card> Saw = new();   // the cards already face-up on the field when it was activated
    public Link? NegatedBy;      // the chain link whose resolution negated this one (Van'Dalgyon: by a Counter Trap?)
    public int Speed;
    public Loc At;               // where the card was when it was activated, before its cost
    public bool FromHand;        // was activated from hand (spell) - for "activated" checks
    public bool IsCardActivation; // spell/trap card activation (vs monster effect)
    public override string ToString() => $"#{Number} {Card} p{Player}";
}

/// Context handed to every script delegate.
public sealed class Ctx
{
    public Duel D = null!;
    public Card Self = null!;
    public Link? Link;
    public Ev? Ev;                     // event being responded to / triggering this
    /// Targets chosen at activation. Made on first use: most contexts are built for one continuous-effect query and never
    /// touch it (~89 million per look-ahead workload, 32 bytes each: PLAN_AI_SEER_PERF.md T-CtxTargets). Still one list per
    /// Ctx, the same one every time it is read.
    public List<Card> T => t ??= new();
    public List<Card>? Choices;   // what its targets were picked from (Fiend's Hand Mirror)
    List<Card>? t;
    public int N;                      // a value chosen at activation (attribute, type, die...)
    public int By = -1;                // asked for this player, not the card's controller (Script.Either)
    public int Me => Link?.Player ?? (By >= 0 ? By : Self.Controller);   // an activated effect belongs to who activated it, also once its card was Tributed for it (back to its owner)
    public int Opp => 1 - Me;
    public Player My => D.P(Me);
    public Player Their => D.P(Opp);
    public Card? T0 => T.Count > 0 ? T[0] : null;
    public bool Classic => D.Classic;
}

/// Behaviour of one card (by Konami id). Every delegate is optional.
public sealed class Script
{
    public int KonamiId;
    public string Name = "";

    // Activation: Spell/Trap card activation, or a monster's activated effect.
    public Func<Ctx, Link, Flow>? BeforeResolve;   // a face-up monster, just before each chain link resolves (the Archfiends' die: it may Negate the link)
    public Func<Ctx, bool>? Can;       // extra activation condition (event timing, board needs)
    public Func<Ctx, Flow>? Cost;      // costs and target selection, at activation time
    public Func<Ctx, Flow>? Run;       // resolution
    public int Speed;                  // 0 = from card type
    public bool FromHand;              // monster effect activated from the hand (Thunder Dragon, Kuriboh)
    public bool FromGrave;             // monster effect activated from the Graveyard
    public bool OncePerTurn;
    public bool Either;                // an extra effect (Fx) of a face-up card that either player can use (Royal Oppression)
    public bool AnyTurn;               // monster quick effect usable on the opponent's turn

    // A face-up Spell/Trap's extra ignition action (Magical Labyrinth, Metalmorph target...).
    public Func<Ctx, bool>? IgnCan;
    public Func<Ctx, Flow>? IgnRun;

    // Equip Spells (and cards that become equips): legal target.
    public Func<Ctx, Card, bool>? EquipOk;

    // Continuous effects while this card is face-up on the field and not negated.
    public Action<Ctx, Card, Stat>? Base;   // changes base stats / race / attribute
    public Action<Ctx, Card, Stat>? Stats;  // ATK/DEF modifiers
    public Action<Ctx, Card, Stat>? GraveStats;  // the same, while this card is in the GY (Phantom Beast Cross-Wing)
    public Func<Ctx, Q, Card?, bool>? Forbid;
    public Func<Ctx, Card, int>? AttackPrice;   // LP the attacker's controller pays when that monster attacks (Dark Elf, Toons, Toll); the CPU weighs it
    public Func<Ctx, Q, Card?, bool>? Allow;
    public bool AlwaysActive;               // Base/Stats/Forbid apply also from hand/grave (rare)
    public bool Afar;                       // On runs also while banished or in the Deck (D.D. Scout Plane, Theinen)

    // Triggered / automatic behaviour. Called for every event while the card is in hand,
    // on the field or in the Graveyard; the script checks Self.Loc itself.
    public Func<Ctx, Ev, Flow>? On;

    // Summoning rules.
    public string[]? AlsoAttrs;              // "The Attribute of this card is also treated as ..." while it is face-up on the field
    public bool NoNormalSummon;              // cannot be Normal Summoned/Set
    public Func<Ctx, bool>? ProcCan;         // special summon procedure (from hand by default)
    public Func<Ctx, Flow>? Proc;
    public bool ProcFrees;                   // it Tributes / sends / banishes a monster on the field first: no free zone needed
    public bool ProcFromDeck;
    public bool ProcFromGrave;               // its own Special Summon procedure also works from the GY (Plasma Warrior Eitom)
    public int AltTributes;                  // may also be Tribute Summoned (not Set) with this many (Var "alttribute": it was)
    public Func<Ctx, int>? TributesNeeded;   // override tribute count (Fiend Megacyber)

    // ---- official-text cards (anime pool)
    public List<Mat>? Materials;             // Fusion Materials, by name or by condition (null: the PoC fusion table)
    public bool MustFusion;                  // "Must be Fusion Summoned": revived only after a proper Fusion Summon, by an effect ignoring Summoning conditions
    public Func<Ctx, Card?, SummonKind, bool>? SummonOk; // Special Summon condition (the source card, the kind): "Must be Special Summoned with X"
    public bool Substitute;                  // may stand in for 1 Fusion Material listed by name
    public Func<Ctx, Card, Card?, int, int>? CalcAtk;    // during damage calculation only: (battling card, its opponent, ATK) -> ATK
    public Func<Ctx, Card, Card?, int, int>? CalcDef;    // ...the same for a defender's DEF (Gaia Plate the Earth Giant)
    public Func<Ctx, Card, bool>? BattleShield;          // equip: if the equipped monster would be destroyed by battle, destroy this instead
    public bool ShieldNoDamage;              // ...and its controller takes no battle damage from that battle
    public bool OnPlayer;                    // its attack limit is on the player ("you cannot declare an attack"): unaffected monsters obey it too
    public bool AttackEach;                  // can attack each of the opponent's monsters once per Battle Phase
    public Func<Ctx, Card, bool, bool>? FreeTribute;     // in the GY / on the field: this Normal Summon (or Set: bool) needs no Tributes
    public Func<Ctx, Flow>? OnFreeTribute;               // ...and what using it costs (Ancient Gear Castle: Tribute itself)
    public bool TreatedInGrave;   // ...and in the GY (Harpie Queen)
    public bool TreatedOnlyInGrave;   // ...and nowhere else (The Lady in Wight)
    public bool TreatedAlways;               // TreatedAs applies everywhere ("always treated as"), not only face-up on the field
    public Func<Ctx, Card, int>? LevelMod;   // continuous Level change for monsters in the hand and on the field (A Legendary Ocean)
    public Func<Ctx, Card, int, int, int>? BattleDamage;  // battle damage that `card` would inflict to player: (card, player, amount) -> amount
    public string[]? AlsoIn;                 // "always treated as an X card": archetypes besides its name's
    public bool NoResponse;                  // cards and effects cannot be activated in response to this activation
    public Func<Ctx, int>? ExtraAttacks;     // more attacks per Battle Phase (Armed Samurai - Ben Kei)
    public Func<Ctx, Card, bool>? EffectShield;          // equip: if the equipped monster would be destroyed by a card effect, destroy this instead
    public Func<Ctx, Card, Card, int>? TributeWeight;    // (tribute, monster being summoned) -> how many Tributes it counts as (The Lovers)
    public Action<Ctx, int, int, Card?>? Paid;           // a player paid LP (player, amount, the card it was paid for)
    public Func<Ctx, bool>? NormalSummonOk;  // its own Normal Summon condition, checked from the hand (Cave Dragon)
    public Func<Ctx, Card?>? StatsOf;   // a Token whose Type, Attribute, Level, ATK and DEF are always another monster's (Option Token)
    public int BlocksOwnZones;  // that many of its controller's free Monster Zones can't be used while it is face-up (Phantom Dragon)
    public bool DeclaresTheirs; // what it declares works against the opponent's monsters: the CPU names what they have most of
    public bool StatsLast;      // The Wicked Avatar: its ATK/DEF follow the highest ATK as it is, nothing halves them
    public bool HalvesOthers;   // The Wicked Dreadroot: the ATK/DEF of every other monster are halved, after everything else that changes them
    public bool WeightSummonOnly;   // TributeWeightFor counts for a Tribute Summon, not for a Set
    public Func<Ctx, Card, int>? TributeWeightFor;       // on the monster being summoned: how many Tributes `t` counts as (Clear Vicious Knight)
    public Func<Ctx, Card, bool>? TributeAny;            // on the monster being summoned: more Tributes of this kind may be added (Cloudian - Nimbusman)
    public Func<Ctx, Card, Card, bool>? BattleNegate;   // (winner, loser): "negate the effects of monsters destroyed by battle with ..." - asked before the loser leaves the field, so its GY effects (Sangan) are off too
    public bool SetOnly;   // "Cannot be Normal Summoned, but can be Normal Set"
    public Func<Ctx, Card, bool>? BattleBanish;   // a monster this card destroys by battle is banished instead of going to the GY (Dark Magician of Chaos)
    public bool BattleToDeck;                // on the field: any monster destroyed by battle is shuffled into the Deck, not sent to the GY (Grave Protector)
    public bool EffectDamage;                // battle damage it inflicts to the opponent is effect damage instead (Gravekeeper's Vassal)
    public bool LeaveToBanish;               // "If this face-up card would leave the field, banish it instead"
    public Func<Ctx, Loc, bool, bool, bool>? GraveToBanish;   // (from, by battle, by a card effect) -> banished instead of going to the GY (Destiny HERO - Departed)
    public Func<Ctx, int, int>? HandLimit;   // (player) -> that player's hand size limit, or -1 for no change (Enervating Mist)
    public int TributeMax;                   // with TributeAny: at most this many Tributes in all (Fog King: 0 or 1)
    public bool NoSet;                       // cannot be Normal Set
    public bool TributeEitherSide;           // Tributes all from one side, Summoned to that side; control returns to the owner the next End Phase (Ra - Sphere Mode)
    public Func<Ctx, Card, bool>? UnionHost; // which monsters this Union may be equipped to
    public bool IsUnion;                     // a Union Monster (Scripts.Union): most of their texts never say the word
    public bool EquipOnly;                   // "Equip only to ...": EquipOk has to stay true, or the Equip goes to the GY
    public Func<Ctx, Card, bool>? ReviveTribute; // "cannot be Special Summoned from the GY, unless you Tribute 1 ..." (Tyrant Dragon): which monsters its Summoner may Tribute
    public bool NoTributeSummon;             // "This card cannot be Tributed for a Tribute Summon" (Fox Fire): every other Tribute is fine
    public bool NoTrapsOnSummon;             // "When Normal Summoned successfully, no Trap Cards can be activated"
    public bool Gemini;                      // Gemini: a Normal Monster until Normal Summoned again face-up on the field (Scripts.GeminiOn)
    public bool SummonLock;                  // "This card's Normal Summon cannot be negated. When Normal Summoned, cards and effects cannot be activated" (Egyptian Gods)
    public bool OpensHand;                   // attacked by an opponent's monster: its controller may activate Traps from the hand in that window (Jetroid)
    public Func<Ctx, bool>? HandTrap;        // this Trap may be activated from the hand when this holds (Harpie's Feather Storm)
    public Func<Ctx, Card, bool>? TributeOk;  // on the monster being Normal Summoned: which monsters may be Tributed for it
    public bool NotMaterial;                 // "Cannot be used as Fusion Material"
    public Func<Ctx, Card, bool, Flow<bool>>? GraveSave;     // in the GY: (monster about to be destroyed, battle?) -> true = this card was banished instead (Machine Angel Ritual)
    public Func<Duel, Card, IEnumerable<List<Mat>>>? MatRecipes;   // Fusion recipes built per duel (Pair Cycroid: 2 Machines with the same name)
    public Func<Ctx, bool, Flow<bool>>? DestroyInstead;  // would be destroyed (battle?): true = something else happened instead (Phantasm Counter)
    public Func<Ctx, Card, bool>? ExtraSummon;           // on the field: one more Normal Summon this turn for such a monster (Clear Cube)
    public bool ReflectBattleDamage;         // battle damage its controller would take from its battles goes to the opponent
    public Func<Ctx, bool>? ToSpellZone;     // destroyed face-up in a Monster Zone: may be placed face-up as a Continuous Spell instead
    public string? TreatedAs;                // its name while face-up on the field
    public EvKind? Answers;                  // it can only be activated on this event, which opens no response window by itself (D - Time, Trojan Blast, Dimensional Inversion)
    public bool MovesAttack;                 // it chooses what is attacked: before anything that triggers on the attack (Patrician of Darkness)
    public bool NoDiscard;                   // this effect of a card whose text also discards costs no discard (Goblin of Greed)
    public bool AnswersSummons;              // it can negate what triggers on a Normal Summon: those effects then go on a chain (Duel.TriggerChain)
    public string? Mirror;                   // negates the effects of monsters with this Attribute activated on the field or in the GY
    public Action<Ctx, Ev>? Track;           // what the card remembers about its own Summon: not an effect that activates, so Angel O7 doesn't stop it
    public Func<Ctx, Card, Card?, bool>? StopsOwn;   // for the CPU: this face-up monster negates its own side's Spell/Trap, on that target (null: whatever it targets)
    public bool HitsOwnField;                // for the CPU: its Tribute Summon must hit one of your own cards when the opponent has none
    public bool Sure;                        // auto-approved: so simple it needs no card lab test (plain Fusion, stat Equip, draw/search/burn)
    public string? Note;                     // how the engine plays it, for the card lab page
    public Script? GraveFx;                  // a Spell/Trap's effect activated from the GY (its own Can/Cost/Run/Speed/OncePerTurn)
    // More activated effects of the same card, each its own Can/Cost/Run/Speed/OncePerTurn/AnyTurn and place: a monster's on
    // the field face-up (FromHand / FromGrave / InSpellZone move it), a Spell/Trap's face-up on the field (FromGrave: the GY).
    public readonly List<Script> Fx = new();
    public bool InSpellZone;                 // an Fx of a monster card placed in the Spell & Trap Zone (Crystal Beasts)
    public string? Label;                    // what the field's action chip calls this Fx ("USE EFFECT" when null)

    /// Add one more activated effect to this card.
    public Script AddFx(Action<Script> setup) { var f = new Script { KonamiId = KonamiId, Name = Name }; setup(f); Fx.Add(f); return f; }

    public bool Implemented => Materials != null || GraveFx != null || Fx.Count > 0 || MustFusion || SummonOk != null || CalcAtk != null || BattleShield != null || AttackEach || FreeTribute != null ||Can != null || Cost != null || Run != null || IgnRun != null || EquipOk != null || Base != null
        || Stats != null || Forbid != null || Allow != null || On != null || Proc != null || NoNormalSummon || TributesNeeded != null || BattleToDeck || EffectDamage || BattleBanish != null || Marker;
    public bool Marker;                      // behaviour lives in engine code (keyed by name)
}
