namespace PoC.Engine;

/// The duel: state + a coroutine (Run) that advances until it needs a player decision.
/// Inputs are Commands only, so (Setup, Log) fully reproduces a duel: replays, LAN lockstep
/// and AI look-ahead all rebuild from it.
public sealed partial class Duel
{
    public readonly CardDb Db;
    public readonly DuelSetup Setup;
    public readonly Player[] Players = { new(0), new(1) };
    public readonly Rng Rng;
    public readonly List<Command> Log = new();
    public bool Classic => Setup.Classic;

    public int Turn;               // 1-based, counts both players' turns
    public int TurnPlayer;
    public Phase Phase;
    public Prompt? Pending { get; private set; }
    public int Winner { get; private set; } = -2; // -1 draw
    public string EndReason { get; private set; } = "";
    public bool Over => Winner != -2;

    public readonly List<Link> Chain = new();
    public Ev? Window;             // event the current response window is about
    public Ev? ChainBase;          // event the open chain started on
    public Card? Attacker, AttackTarget;
    public Card? Querying;         // attacker whose targets are being listed (Toon rules)
    public bool AttackNegated;
    public readonly HashSet<string> TurnFlags = new();   // cleared at end of turn
    public readonly Dictionary<string, int> Flags = new(); // duel-long flags/counters
    public readonly int[] TurnsTaken = new int[2];

    /// Observer for presentation (animations). Never affects the duel.
    public event Action<Ev>? OnEvent;
    public event Action<string>? OnTrace;
    /// Presentation: a card's triggered effect just did something (raised events); Seq is what it was before it ran,
    /// so the field can show the activation ahead of its results. Never affects the duel.
    public event Action<Card, int, Ev>? OnTriggered;   // card, Seq before it ran, the event it answered

    readonly List<Card> cards = new();
    public IReadOnlyList<Card> Cards => cards;
    Flow<int[]>? waiting;
    readonly Flow root;
    int resolving;
    readonly List<Ev> queued = new();
    internal readonly List<Action> endOfTurn = new();
    readonly List<(int until, Func<Q, Card?, int, bool> rule)> lingering = new();
    readonly List<(int turn, Phase phase, Func<Flow> run)> timers = new();
    public readonly HashSet<string> BattleFlags = new();   // cleared after each attack

    /// A rule that outlives its card (e.g. Mesmeric Control): forbids while Turn <= until.
    public int LingerCount => lingering.Count + watchers.Count + endOfTurn.Count + timers.Count;   // lingering effects (Engine.Check audit)
    public void Linger(int until, Func<Q, Card?, int, bool> forbid) => lingering.Add((until, forbid));
    readonly List<(int until, Func<Q, Card?, int, bool> rule)> lingeringAllow = new();
    /// An Allow that lasts until the end of turn `until` ("that monster can attack directly this turn").
    public void LingerAllow(int until, Func<Q, Card?, int, bool> allow) => lingeringAllow.Add((until, allow));

    /// Run `f` at the start of `phase` (Standby or End) of turn `turn`.
    public void Later(int turn, Phase phase, Func<Flow> f) => timers.Add((turn, phase, f));

    async Flow RunTimers(Phase ph)
    {
        foreach (var t in timers.Where(t => t.turn == Turn && t.phase == ph).ToList())
        {
            timers.Remove(t);
            await t.run();
        }
    }

    /// Number of face-up, non-negated copies of a card on the field.
    public int CountActive(string name, int player = -1)
    {
        int n = 0;
        foreach (var s in new SourceWalk(this, true)) if ((Scripts.NameOf(s.c) == name || (name == "Umi" && MaidenUmi(s.c))) && (player < 0 || s.c.Controller == player)) n++;
        return n;
    }

    /// Maiden of the Aqua: the field is treated as "Umi" while no Field Spell is active.
    bool MaidenUmi(Card c) => c.Name == "Maiden of the Aqua" && c.Loc == Loc.Monster && !Players.Any(p => p.FieldZone is { FaceUp: true } f && !Negated(f));

    /// Effects that outlive their card for a while ("this turn, each time..."): called on every event while Turn <= until.
    public void Watch(int until, Func<Ev, Flow> f) => watchers.Add((until, f));
    readonly List<(int until, Func<Ev, Flow> f)> watchers = new();

    /// Cards that left the field (controller, Level there, destination, turn): "if a monster you controlled was sent to the GY this turn".
    public readonly List<(Card c, int controller, int level, Loc to, int turn, bool faceUp, Dictionary<string, int> vars)> LeftFieldLog = new();
    public readonly List<(string name, int player, int turn)> SummonLog = new();   // every Summon (Lucky Cloud: "Summoned this turn")

    public Duel(DuelSetup setup, IEnumerable<Command>? replay = null, CardDb? db = null) : this(setup, replay, db, null, 0) { }

    Duel(DuelSetup setup, IEnumerable<Command>? replay, CardDb? db, HashSet<int>? asked, int knownWindows)
    {
        replayAsked = asked; replayKnown = knownWindows;
        Db = db ?? CardDb.Shared;
        Setup = setup;
        Rng = new Rng(setup.Seed);
        for (int i = 0; i < 2; i++) Players[i].Lp = setup.Lp?[i] ?? setup.StartingLp;
        root = Run();
        Rethrow();
        if (replay != null) foreach (var c in replay) Submit(c);
    }

    public Player P(int i) => Players[i & 1];
    public Card CardByUid(int uid) => cards[uid];

    // ---------------------------------------------------------------- input

    public void Submit(Command cmd)
    {
        var p = Pending ?? throw new InvalidOperationException("No pending prompt");
        if (cmd.Player != p.Player) throw new ArgumentException($"Player {cmd.Player} answered a prompt for {p.Player}");
        var picks = cmd.Picks;
        if ((picks.Length < p.Min && !(p.CancelOk && picks.Length == 0)) || picks.Length > p.Max) throw new ArgumentException($"Need {p.Min}-{p.Max} picks, got {picks.Length}: {p}");
        if (picks.Any(i => i < 0 || i >= p.Options.Count) || picks.Distinct().Count() != picks.Length)
            throw new ArgumentException($"Bad picks {cmd} for {p}");
        var f = waiting!;
        waiting = null;
        Pending = null;
        Log.Add(cmd);
        f.Result = picks;
        f.Complete();
        Rethrow();
    }

    void Rethrow()
    {
        if (root.Error != null) throw new InvalidOperationException("Duel engine error: " + root.Error.Message, root.Error);
        if (!Over && Pending == null) throw new InvalidOperationException("Duel stalled without a prompt");
    }

    internal Flow<int[]> AskRaw(Prompt p)
    {
        var f = new Flow<int[]>();
        Seq++;
        Pending = p;
        waiting = f;
        return f;
    }

    public async Flow<Opt> Choose(int player, Ask kind, List<Opt> opts, string text, Card? src = null)
    {
        if (opts.Count == 1 && kind is Ask.Pick or Ask.Choose or Ask.Position) return opts[0];
        var r = await AskRaw(new Prompt { Player = player, Kind = kind, Options = opts, Text = text, Source = src });
        return opts[r[0]];
    }

    public async Flow<List<Card>> Pick(int player, IEnumerable<Card> cands, int min, int max, string text, Card? src = null, bool cancelOk = false)
    {
        var l = cands.Distinct().ToList();
        max = Math.Min(max, l.Count);
        min = Math.Min(min, max);
        if (max == 0) return new();
        // Even a forced pick (one target, exactly enough tributes) is asked: the player sees and confirms it.
        var r = await AskRaw(new Prompt { Player = player, Kind = Ask.Pick, Options = l.Select(c => new Opt(Act.Card, c)).ToList(), Min = min, Max = max, Text = text, Source = src, CancelOk = cancelOk });
        return r.Select(i => l[i]).ToList();
    }

    public async Flow<Card?> PickOne(int player, IEnumerable<Card> cands, string text, Card? src = null, bool optional = false)
    {
        var r = await Pick(player, cands, optional ? 0 : 1, 1, text, src);
        return r.Count > 0 ? r[0] : null;
    }

    /// True when a card's activation hangs on the event at hand (Kuriboh in the damage step, Trap Hole on a summon):
    /// this window is its moment, not just one more chance for a free-chain card. Also a card for one phase only
    /// (Non Aggression Area in your Standby Phase, Return Soul in the End Phase): it couldn't go in the Main Phase.
    public bool WantsThisWindow(Card c)
    {
        var s = S(c);
        if (s?.Can == null) return false;
        try
        {
            if (!s.Can(X(c, null))) return true;
            if (Phase is Phase.Main1 or Phase.Main2) return false;
            var now = Phase;
            Phase = Phase.Main1;
            try { return !s.Can(X(c, null)); } finally { Phase = now; }
        }
        catch (Exception) { return true; }
    }

    public async Flow<bool> YesNo(int player, string text, Card? src = null)
    {
        var r = await AskRaw(new Prompt { Player = player, Kind = Ask.YesNo, Text = text, Source = src, Options = { new(Act.Option, Arg: 1, Text: "Yes"), new(Act.Option, Arg: 0, Text: "No") } });
        return r[0] == 0;
    }

    public async Flow<int> ChooseText(int player, string text, IReadOnlyList<string> options, Card? src = null)
    {
        if (options.Count == 1) return 0;
        var r = await AskRaw(new Prompt { Player = player, Kind = Ask.Choose, Text = text, Source = src, Options = options.Select((o, i) => new Opt(Act.Option, Arg: i, Text: o)).ToList() });
        return r[0];
    }

    // ---------------------------------------------------------------- scripts & queries

    /// The card's script; Arcana Call lends a monster another card's effect until the End Phase (Vars copyidx / copyturn).
    public Script? S(Card c) => c.Var("copyturn") == Turn && c.Var("copyidx") > 0 && c.Loc == Loc.Monster ? Scripts.Get(Db.Get(c.Var("copyidx") - 1)) : Scripts.Get(c.Data);
    public Ctx X(Card c, Ev? ev = null) => new() { D = this, Self = c, Ev = ev };
    internal void Trace(string s) => OnTrace?.Invoke(s);

    public IEnumerable<Card> AllMonsters => Players.SelectMany(p => p.MonstersOnField);
    public IEnumerable<Card> FieldCards => Players.SelectMany(p => p.FieldCards);
    public IEnumerable<Card> FaceUpMonsters => AllMonsters.Where(c => c.FaceUp);

    /// Cards whose continuous effects currently apply (face-up on field, not negated).
    /// The zones are walked directly instead of through Player.FieldCards (its LINQ chain cost ~500 bytes per call, and
    /// this runs ~170 million times in a look-ahead workload: PLAN_AI_SEER_PERF.md T-Sources). Same order and timing as
    /// FieldCards: Monster Zones then Spell & Trap Zones, read as the walk reaches them; the Field Zone card is read when
    /// the player's walk starts (FieldCards built its Field Zone part then).
    IEnumerable<(Card c, Script s)> Sources(bool checkNegation = true)
    {
        var w = new SourceWalk(this, checkNegation);
        while (w.MoveNext()) yield return w.Current;
    }

    /// Sources() as a struct enumerator, so the hottest callers (Forbidden, Allowed, Level, CountActive: ~25 million walks in
    /// a look-ahead workload) don't allocate an iterator per call (PLAN_AI_SEER_PERF.md T-SourceWalk). The walk rule lives here (and in NegatedCore's hand copy):
    /// players 0 then 1, Monster Zones, Spell & Trap Zones, then the Field Zone card read when the player's walk starts;
    /// each card read as the walk reaches it; face-up, with a script, and (checkNegation) not negated, tested in that order.
    /// KEEP IN STEP WITH NegatedCore (and Player.FieldCards).
    struct SourceWalk
    {
        readonly Duel d;
        readonly bool checkNegation;
        int pi, i;
        Card? field;
        (Card c, Script s) current;

        public SourceWalk(Duel d, bool checkNegation) { this.d = d; this.checkNegation = checkNegation; pi = 0; i = -1; field = null; current = default; }
        public readonly (Card c, Script s) Current => current;
        public readonly SourceWalk GetEnumerator() => this;

        public bool MoveNext()
        {
            var players = d.Players;
            for (; pi < players.Length; pi++, i = -1)
            {
                var pl = players[pi];
                if (i < 0) { field = pl.FieldZone; i = 0; }
                while (i < pl.Monsters.Length + pl.Spells.Length + 1)
                {
                    int k = i++;
                    var c = k < pl.Monsters.Length ? pl.Monsters[k] : k < pl.Monsters.Length + pl.Spells.Length ? pl.Spells[k - pl.Monsters.Length] : field;
                    if (c == null) continue;
                    if (!c.FaceUp) continue;
                    var s = d.S(c);
                    if (s == null) continue;
                    if (checkNegation && d.Negated(c)) continue;
                    current = (c, s);
                    return true;
                }
            }
            return false;
        }
    }

    int depth;
    public bool Negated(Card c)
    {
        if (Flags.ContainsKey(c.NegKey)) return true;
        if (c.Loc == Loc.Monster && c.Var("gemini") == 0 && S(c)?.Gemini == true) return true;   // a Gemini not yet Gemini Summoned: a Normal Monster   // negated where it lies (Ancient Gear Beast's victims, in the GY too)
        if (++depth > 400) { depth = 0; throw new InvalidOperationException($"Negation recursion at {c}"); }
        try { return NegatedCore(c); } finally { depth--; }
    }

    readonly HashSet<Card> negChecking = new();
    bool NegatedCore(Card c)
    {
        // 2026-12-05: "negate ... this turn" rules (Metal Detector, Mystic Probe, World Suppression, Armored Glass, Gorgon's Eye)
        foreach (var (until, rule) in lingering)
            if (Turn <= until && rule(Q.Negate, c, -1)) return true;
        if (!negChecking.Add(c)) return false;   // a negation cycle (two Royal Decrees): the source asking counts as live
        try
        {
            // The same walk as Sources(false), written out so no iterator is created per call (~146 million calls in a
            // look-ahead workload: PLAN_AI_SEER_PERF.md T-NegatedWalk). KEEP IN STEP WITH SourceWalk: players 0 then 1, Monster
            // Zones, Spell & Trap Zones, then the Field Zone card read when the player's walk starts.
            foreach (var pl in Players)
            {
                var field = pl.FieldZone;
                foreach (var src in pl.Monsters) if (NegatesIt(src, c)) return true;
                foreach (var src in pl.Spells) if (NegatesIt(src, c)) return true;
                if (NegatesIt(field, c)) return true;
            }
            return false;
        }
        finally { negChecking.Remove(c); }
    }

    /// One step of NegatedCore's walk: Sources(false)'s filters (a card, face-up, with a script), then the lock test.
    bool NegatesIt(Card? src, Card c)
    {
        if (src == null || !src.FaceUp) return false;
        var s = S(src);
        if (s == null) return false;
        return src != c && s.Forbid != null && s.Forbid(X(src), Q.Negate, c)
            // 2026-12-05: a lock counts once its own activation has resolved (Dust Tornado chained to Royal Decree
            // destroys it), and not while it is negated itself (Imperial Order under Metal Detector)
            && !ActivatedOnChain(src) && !Negated(src);
    }

    /// `src`'s own card activation is on the open chain. Its own method: as a lambda in NegatedCore's loop it captured the
    /// loop variable, so its closure was allocated for every source looked at, ~800 million times in a look-ahead workload,
    /// though it is reached only when a lock applies (PLAN_AI_SEER_PERF.md T-NegatedClosure).
    bool ActivatedOnChain(Card src) => Chain.Any(l => l.Card == src && l.IsCardActivation);

    public int QueryPlayer = -1; // player argument for player-level queries (TakeDamage)

    public bool Forbidden(Q q, Card? c, int player = -1)
    {
        QueryPlayer = player;
        foreach (var (until, rule) in lingering)
            if (Turn <= until && rule(q, c, player)) return true;
        foreach (var (src, s) in new SourceWalk(this, true))
            if (s.Forbid != null && s.Forbid(X(src), q, c)) return true;
        return false;
    }

    public bool Allowed(Q q, Card? c, int player = -1)
    {
        QueryPlayer = player;
        foreach (var (until, rule) in lingeringAllow)
            if (Turn <= until && rule(q, c, player)) return true;
        foreach (var (src, s) in new SourceWalk(this, true))
            if (s.Allow != null && s.Allow(X(src), q, c)) return true;
        return false;
    }

    readonly HashSet<Card> computing = new();

    public string? RebirthRace;
    public Stat StatOf(Card c)
    {
        var st = new Stat(c);
        if (c.Loc == Loc.Grave && RebirthRace != null && Flags.GetValueOrDefault("rebirthturn") == Turn && !Necrovalley()) st.Race = RebirthRace;   // Rebirth Judgment
        if (c.Loc != Loc.Monster || !c.FaceUp) { st.Atk = 0; return st; }
        // A modifier that asks about the card being computed (Insect Queen counting Insects) sees its printed stats.
        if (!computing.Add(c)) return st;
        try { return StatCore(c, st); } finally { computing.Remove(c); }
    }

    Stat StatCore(Card c, Stat st)
    {
        if (c.Var("swapturn") == Turn) (st.BaseAtk, st.BaseDef) = (st.BaseDef, st.BaseAtk);
        // "its original ATK becomes X" until the end of the turn; int.MaxValue = while it stays (Sphere Mode's 4000 ATK Ra)
        if (c.Var("baseatkturn") is var bt && (bt == Turn || bt == int.MaxValue)) st.BaseAtk = c.Var("baseatk") - 1;
        if (c.Var("basedefturn") is var dt && (dt == Turn || dt == int.MaxValue)) st.BaseDef = c.Var("basedef") - 1;
        if (c.Var("hat") == 1) { st.BaseAtk = 0; st.BaseDef = 0; }
        st.Add(c.Var("modatk"), c.Var("moddef"));
        var src = Sources().ToList();
        foreach (var (sc, s) in src) s.Base?.Invoke(X(sc), c, st);
        foreach (var (sc, s) in src) s.Stats?.Invoke(X(sc), c, st);
        st.Add(c.TempAtk, c.TempDef);
        if (c.Var("setatkturn") == Turn) st.Atk = c.Var("setatk") - 1 - st.BaseAtk;   // "its ATK becomes X until the end of this turn" (stored +1)
        if (TurnFlags.Contains("reverse")) { st.Atk = -st.Atk; st.Def = -st.Def; }
        return st;
    }

    /// Monsters whose ATK/DEF a face-up card's continuous effect is changing right now (Field Spells, Bladefly,
    /// equips...): for the field's link lines.
    public List<Card> AffectedBy(Card src)
    {
        var s = S(src);
        if (!src.OnField || !src.FaceUp || s == null || (s.Stats == null && s.Base == null) || Negated(src)) return new();
        return FaceUpMonsters.Where(m => m != src && Changes(m)).ToList();
        bool Changes(Card m)
        {
            var st = new Stat(m);
            s.Base?.Invoke(X(src), m, st);
            s.Stats?.Invoke(X(src), m, st);
            return st.Atk != 0 || st.Def != 0 || st.BaseAtk != m.Data.Atk || st.BaseDef != m.Data.Def;
        }
    }

    /// Face-up cards locked onto one card (Spellbinding Circle, Call of the Haunted, Holding Arms, Nightmare Wheel...): both ends,
    /// for the field's link lines.
    public List<Card> TiedTo(Card c)
    {
        // 2026-12-03 playtest (Holding Arms showed no thread): also the Tie() helper's link and Re-Fusion's
        int Tie(Card s) => new[] { s.Var("target"), Flags.GetValueOrDefault($"burial{s.Uid}"), Flags.GetValueOrDefault($"tie{s.Uid}"), Flags.GetValueOrDefault($"refusion{s.Uid}") }.Max() - 1;
        var l = FieldCards.Where(s => s != c && s.FaceUp && Tie(s) == c.Uid).ToList();
        if (c.OnField && Tie(c) is >= 0 and var u && u < cards.Count && cards[u].OnField) l.Add(cards[u]);
        return l;
    }

    public int Atk(Card c) { var s = StatOf(c); return Math.Max(0, s.BaseAtk + s.Atk); }
    public int Def(Card c) { var s = StatOf(c); return Math.Max(0, s.BaseDef + s.Def); }
    public string Race(Card c) => StatOf(c).Race;
    public string Attr(Card c) => StatOf(c).Attr;
    /// Level with continuous changes (A Legendary Ocean in the hand and on the field) and its own changes on the field.
    public int Level(Card c)
    {
        if (!c.Data.IsMonster && c.AsMonster == null) return 0;
        int lv = (c.AsMonster ?? c.Data).Level + (c.Loc == Loc.Monster ? c.Var("modlevel") : 0) - (c.Var("lvdownturn") == Turn && c.Loc is Loc.Hand or Loc.Monster ? c.Var("lvdown") : 0);
        if (c.Loc is Loc.Hand or Loc.Monster && c.Data.Level > 0) foreach (var (sc, s) in new SourceWalk(this, true)) if (s.LevelMod != null) lv += s.LevelMod(X(sc), c);
        if (c.Var("lvsetturn") == Turn && c.Var("lvset") > 0 && c.Loc is Loc.Hand or Loc.Monster) lv = c.Var("lvset");   // "its Level becomes N until the end of this turn" (Level Conversion Lab)
        return c.Data.Level > 0 ? Math.Max(1, lv) : lv;
    }

    // ---------------------------------------------------------------- run

    async Flow Run()
    {
        try
        {
            await Start();
            while (true)
            {
                Turn++;
                TurnsTaken[TurnPlayer]++;
                if (Flags.GetValueOrDefault($"skipturn{TurnPlayer}") > 0) Flags[$"skipturn{TurnPlayer}"] = 0; // Gamble
                else await PlayTurn();
                if (Setup.TurnLimit > 0 && Turn >= Setup.TurnLimit) throw new DuelOver(1, "Puzzle not solved");
                TurnPlayer ^= 1;
            }
        }
        catch (DuelOver e)
        {
            Winner = e.Winner;
            EndReason = e.Reason;
            Pending = null;
            Trace($"Duel over: {(Winner < 0 ? "draw" : "P" + Winner + " wins")} ({e.Reason})");
        }
    }

    async Flow Start()
    {
        for (int i = 0; i < 2; i++)
        {
            var pl = Players[i];
            foreach (var idx in Setup.Main[i]) { var c = NewCard(Db.Get(idx), i); c.Loc = Loc.Deck; pl.Deck.Add(c); }
            foreach (var idx in Setup.Extra[i]) { var c = NewCard(Db.Get(idx), i); c.Loc = Loc.Extra; pl.Extra.Add(c); }
            // Fusion monsters listed in a main deck go to the Fusion Deck.
            foreach (var c in pl.Deck.Where(c => c.Data.IsFusion).ToList()) { pl.Deck.Remove(c); c.Loc = Loc.Extra; pl.Extra.Add(c); }
            if (Setup.Shuffle) Rng.Shuffle(pl.Deck);
        }
        TurnPlayer = Setup.FirstPlayer;
        await Draw(TurnPlayer, 5);
        await Draw(1 - TurnPlayer, 5);
    }

    public Card NewCard(CardData d, int owner)
    {
        var c = new Card(cards.Count, d, owner);
        cards.Add(c);
        return c;
    }

    // ---------------------------------------------------------------- events

    static readonly HashSet<EvKind> Respondable = new()
    {
        EvKind.Summoned, EvKind.Set, EvKind.AttackDeclared, EvKind.DamageCalc, EvKind.Damage, EvKind.Destroyed,
        EvKind.ToGrave, EvKind.Equipped, EvKind.Drew, EvKind.Discarded, EvKind.ToHand, EvKind.Standby,
        EvKind.BattleStart, EvKind.EndPhase, EvKind.MainStart, EvKind.BattleEnd,
    };

    int raiseDepth;
    public int Seq;                // bumps on every observable change (coverage/debug only)
    public int BattleNo;           // bumps per attack; "once per damage calculation" guards key on it
    public async Flow Raise(Ev e)
    {
        if (++raiseDepth > 200) { raiseDepth = 0; throw new InvalidOperationException($"Event recursion at {e}"); }
        if (e.Kind == EvKind.Summoned && e.Card != null) SummonLog.Add((e.Card.Name, e.Card.Controller, Turn));
        try { await RaiseCore(e); } finally { raiseDepth--; }
    }

    /// Tribute Summon: the tributes' own events (left the field, sent to the GY) are shown at once but held here, and
    /// their reactions ("when this card is sent to the GY") run after the summon (playtest 2026-11-13: a tributed Sangan
    /// searched before the summon landed, so the card hopped about before reaching the GY).
    List<Ev>? held;

    async Flow RaiseCore(Ev e, bool replay = false)
    {
        if (!replay)
        {
            Seq++;
            OnEvent?.Invoke(e);
            if (OnTrace != null) Trace(e.ToString());   // the text only for a listener (PLAN_AI_SEER_PERF.md T-RaiseStrings)
            if (held != null) { held.Add(e); return; }
        }
        // Automatic (triggered/continuous) reactions. Turn player's cards first.
        // A card just banished also sees its own Banished event ("If this card is banished": Kaitoptera), and its own
        // Flipped event: a flip effect still resolves after the battle that banished it (Banisher of the Light, Macro Cosmos).
        var reactors = Reactors();
        if (e.Kind is EvKind.Banished or EvKind.Flipped && e.Card is { Loc: Loc.Banished } bc && !reactors.Contains(bc)) reactors.Add(bc);
        foreach (var c in reactors)
        {
            var s = S(c);
            if (s?.On == null) continue;
            if (c.Loc == Loc.Hand && !c.Data.IsMonster) continue;   // a Spell/Trap in the hand never reacts (Dragon Capture Jar)
            if (c.OnField && ((!c.FaceUp && !s.AlwaysActive) || Negated(c))) continue;
            if (!c.OnField && Flags.ContainsKey(c.NegKey)) continue;
            int before = Seq;
            await s.On(X(c, e), e);
            // announced by this very run (Announce at or after `before`); a reaction to an event raised inside it is not
            bool announced = announcedFx.TryGetValue(c.Uid, out int at) && at >= before && announcedFx.Remove(c.Uid);
            if (Seq != before && !announced) OnTriggered?.Invoke(c, before, e);
        }
        foreach (var (until, f) in watchers.ToList()) if (Turn <= until) await f(e);
        watchers.RemoveAll(w => w.until < Turn);
        CheckWin();
        if (!Respondable.Contains(e.Kind)) return;
        if (Chain.Count > 0 || resolving > 0 || flipping > 0) queued.Add(e);
        else await OpenWindow(e);
    }

    /// A Flip effect runs outside a chain, but no one may respond in the middle of it: its events wait until it is done
    /// (playtest 2026-12-04: Morphing Jar's discards opened a window per card, so the hands burned one by one).
    int flipping;
    public async Flow RunFlip(Func<Flow> run)
    {
        flipping++;
        try { await run(); }
        finally { flipping--; }
        await OpenQueued();
    }

    async Flow OpenQueued()
    {
        while (queued.Count > 0 && Chain.Count == 0 && resolving == 0 && flipping == 0)
        {
            var e = queued[0];
            queued.RemoveAt(0);
            await OpenWindow(e);
        }
    }

    readonly Dictionary<int, int> announcedFx = new();   // card uid -> Seq when its effect announced itself
    /// An automatic effect says it starts, before its own moves (a Flip effect: the card glows as it turns up, not
    /// after everything it did, playtest 2026-11-21 Cyber Jar); the usual call after it ran is then skipped.
    public void Announce(Card c, Ev e) { announcedFx[c.Uid] = Seq; OnTriggered?.Invoke(c, Seq, e); }

    /// Every card that may react to an event: the turn player's field (Player.FieldCards order), hand and GY, then the
    /// other player's. Built without FieldCards' LINQ chain and sized once: RaiseCore asks for it on every event (~4.2
    /// million times in a look-ahead workload, ~1 KB each: PLAN_AI_SEER_PERF.md T-Reactors).
    List<Card> Reactors()
    {
        Player a = Players[TurnPlayer], b = Players[1 - TurnPlayer];
        var l = new List<Card>(ReactorCount(a) + ReactorCount(b));
        AddReactors(l, a);
        AddReactors(l, b);
        return l;
    }

    static int ReactorCount(Player p)
    {
        int n = p.Hand.Count + p.Grave.Count + (p.FieldZone != null ? 1 : 0);
        foreach (var c in p.Monsters) if (c != null) n++;
        foreach (var c in p.Spells) if (c != null) n++;
        return n;
    }

    /// KEEP IN STEP WITH Player.FieldCards: Monster Zones, Spell & Trap Zones, Field Zone; then hand, then GY.
    static void AddReactors(List<Card> l, Player p)
    {
        foreach (var c in p.Monsters) if (c != null) l.Add(c);
        foreach (var c in p.Spells) if (c != null) l.Add(c);
        if (p.FieldZone != null) l.Add(p.FieldZone);
        l.AddRange(p.Hand);
        l.AddRange(p.Grave);
    }

    async Flow OpenWindow(Ev e)
    {
        // An Egyptian God's Normal Summon opens no response window: nothing can negate it or answer it.
        if (e is { Kind: EvKind.Summoned, Card: { } god } && (SummonKind)e.Arg is SummonKind.Normal or SummonKind.Tribute && S(god)?.SummonLock == true) return;
        var prev = Window;
        Window = e;
        try
        {
            foreach (var p in new[] { 1 - TurnPlayer, TurnPlayer })
            {
                var opts = WindowOptions(p);
                if (e is { Kind: EvKind.Summoned, Card: { } ns } && (SummonKind)e.Arg is SummonKind.Normal or SummonKind.Tribute && S(ns)?.NoTrapsOnSummon == true)
                    opts = opts.Where(o => o.Card?.Data.IsTrap != true).ToList();   // "When this card is Normal Summoned, no Traps can be activated" (Eagle Eye)
                if (opts.Count == 0) continue;
                Asked();
                opts.Add(new Opt(Act.Pass));
                var o = await Choose(p, Ask.Respond, opts, $"Respond to {e.Kind}?");
                if (o.Act == Act.Pass) continue;
                await ActivateChain(o.Card!, p, FxOf(o));
                break;
            }
        }
        finally { Window = prev; }
    }

    int holdWin;   // Ring of Destruction: both players' damage lands before anyone loses (both at 0 = draw)
    void CheckWin()
    {
        if (holdWin > 0) return;
        bool a = Players[0].Lp <= 0, b = Players[1].Lp <= 0;
        if (a && b) throw new DuelOver(-1, "both players reached 0 LP");
        if (a) throw new DuelOver(1, "LP reached 0");
        if (b) throw new DuelOver(0, "LP reached 0");
        foreach (var pl in Players)
            if (HoldsExodia(pl.Hand)) throw new DuelOver(pl.Index, "Exodia");
    }

    /// Every Exodia piece's name is among the hand's card names (the same test as a name set of the hand containing all
    /// five, without building one: CheckWin runs after every event, ~4.7 million times in a look-ahead workload, and the
    /// set cost ~740 bytes per call: PLAN_AI_SEER_PERF.md T-CheckWin).
    static bool HoldsExodia(List<Card> hand)
    {
        foreach (var piece in Exodia)
        {
            bool found = false;
            foreach (var c in hand) if (c.Name == piece) { found = true; break; }
            if (!found) return false;
        }
        return true;
    }

    public static readonly string[] Exodia =
    {
        "Exodia the Forbidden One", "Left Arm of the Forbidden One", "Right Arm of the Forbidden One",
        "Left Leg of the Forbidden One", "Right Leg of the Forbidden One",
    };

    public void Win(int player, string reason) => throw new DuelOver(player, reason);

    /// Sandbox only (cards put on the field by hand): recompute the open Main / Battle prompt's options in place, so the
    /// waiting phase loop sees them. Breaks the command log's replay; never used in a real duel.
    public void RefreshPrompt()
    {
        if (Pending is not { Kind: Ask.Main or Ask.Battle } p) return;
        var fresh = p.Kind == Ask.Main ? MainOptions(p.Player, Phase == Phase.Main1) : BattleOptions(p.Player);
        p.Options.Clear(); p.Options.AddRange(fresh);
    }

    /// Simple text hash of the visible state, for determinism checks.
    public string StateHash()
    {
        var sb = new System.Text.StringBuilder();
        sb.Append($"T{Turn} P{TurnPlayer} {Phase} R{Rng.State};");
        foreach (var p in Players)
        {
            sb.Append($"|{p.Lp} D{string.Join(",", p.Deck.Select(c => c.Uid))} H{string.Join(",", p.Hand.Select(c => c.Uid))}");
            sb.Append($" M{string.Join(",", p.Monsters.Select(c => c == null ? "-" : $"{c.Uid}{(c.FaceUp ? "u" : "d")}{(c.Defense ? "D" : "A")}"))}");
            sb.Append($" S{string.Join(",", p.Spells.Select(c => c == null ? "-" : $"{c.Uid}{(c.FaceUp ? "u" : "d")}"))} F{p.FieldZone?.Uid}");
            sb.Append($" G{string.Join(",", p.Grave.Select(c => c.Uid))} B{string.Join(",", p.Banished.Select(c => c.Uid))}");
        }
        return sb.ToString();
    }

    /// AI look-ahead only (on a Replay copy): re-deal everything `viewer` cannot see, so a simulation can't peek.
    /// The other player's hand and face-down cards are re-drawn from their unseen cards (hand + deck + face-downs),
    /// both deck orders are shuffled and the RNG reseeded. The copy no longer matches its log.
    public void Redeal(int viewer, ulong seed)
    {
        var rng = new Rng(seed);
        var opp = P(1 - viewer);
        var downS = opp.Spells.Where(c => c != null && !c.FaceUp && !c.IsSpellLike).Select(c => c!).ToList();
        var downM = opp.Monsters.Where(c => c != null && !c.FaceUp && c.Owner == opp.Index).Select(c => c!).ToList();
        var unseen = opp.Hand.Where(c => c.Owner == opp.Index).Concat(opp.Deck).ToList();
        // Face-down cards: each may be any unseen card of the same kind (a Set monster stays a small monster).
        void Swap(Card old, bool spellZone, Func<Card, bool> fits)
        {
            unseen.Insert(rng.Int(unseen.Count + 1), old);
            var neu = unseen.First(fits);
            unseen.Remove(neu);
            if (neu == old) return;
            var arr = spellZone ? opp.Spells : opp.Monsters;
            int zone = old.Zone;
            (int set, int sumTurn, var kind, bool def) = (old.SetTurn, old.SummonTurn, old.Summoned, old.Defense);
            old.ResetFieldState(); old.Zone = -1;
            neu.ResetFieldState();
            arr[zone] = neu; neu.Loc = spellZone ? Loc.Spell : Loc.Monster; neu.Zone = zone; neu.Controller = opp.Index;
            neu.SetTurn = set; neu.SummonTurn = sumTurn; neu.Summoned = kind; neu.Defense = def;
        }
        rng.Shuffle(unseen);
        foreach (var c in downS) Swap(c, true, x => x == c || !x.Data.IsMonster);
        foreach (var c in downM) Swap(c, false, x => x == c || (x.Data.IsMonster && !x.Data.IsFusion && x.Data.Level <= 4));
        rng.Shuffle(unseen);
        int inHand = opp.Hand.Count(c => c.Owner == opp.Index);
        opp.Hand.RemoveAll(c => c.Owner == opp.Index);
        opp.Deck.Clear();
        for (int i = 0; i < unseen.Count; i++)
        {
            var c = unseen[i];
            c.FaceUp = false; c.Controller = opp.Index;
            if (i < inHand) { c.Loc = Loc.Hand; opp.Hand.Add(c); } else { c.Loc = Loc.Deck; opp.Deck.Add(c); }
        }
        rng.Shuffle(P(viewer).Deck);
        Rng.Reseed(rng.Next());
    }

    /// StateHash as a number that is the same on every PC (string.GetHashCode is not). LAN peers compare it
    /// every turn: a mismatch means the two copies of the duel drifted apart.
    public ulong Hash()
    {
        ulong h = 14695981039346656037UL;
        foreach (char ch in StateHash()) h = (h ^ ch) * 1099511628211UL;
        return h;
    }

    /// Rebuild a duel from its setup + log (AI look-ahead, replays, LAN resync).
    /// A copy of this duel, rebuilt by playing its commands again (effects pause mid-resolution as running code, so a
    /// duel can't be copied field by field). The whole log also passes on which response windows asked: the copy skips
    /// the others without working out who could respond (2026-12-17: that was most of a replay, and the CPU's
    /// look-ahead replays the duel for every world it plays, so late in a duel each move took seconds).
    public Duel Replay(int upTo = -1) => upTo < 0 ? new(Setup, Log, Db, askedWindows, windows) : new(Setup, Log.Take(upTo), Db);

    // Response windows, numbered in the order the duel opens them; the ones that asked a player (had options).
    int windows;
    readonly HashSet<int> askedWindows = new();
    readonly HashSet<int>? replayAsked;   // a replay: the original's asked windows...
    readonly int replayKnown;             // ...for its windows 1..replayKnown; past them (a look-ahead playing on) all are worked out

    /// Who can respond in a response window (OpenWindow, the chain's response loop). In a replay, a window the original
    /// duel answered without asking anyone is known to be empty.
    List<Opt> WindowOptions(int p)
    {
        int n = ++windows;
        if (replayAsked != null && n <= replayKnown && !replayAsked.Contains(n)) return new();
        var o = ResponseOptions(p);
        return o;
    }

    /// A window that is about to ask (it has options): remembered for this duel's replays.
    void Asked() => askedWindows.Add(windows);
}
