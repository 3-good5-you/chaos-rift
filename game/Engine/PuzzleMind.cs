using System.Diagnostics;
using System.Numerics;

namespace PoC.Engine;

/// Perfect play on a Challenge board: can you still force the win from here, whatever the rival answers? Designs the
/// puzzles (tools) and plays the rival's side in them (Defend). It knows both hands and draws; the player sees only the field and their own hand.
public sealed class PuzzleMind
{
    readonly Dictionary<UInt128, bool> memo = new();
    readonly Dictionary<long, int> history = new();   // moves that settled a board before are tried first
    Stopwatch sw = Stopwatch.StartNew(); double seconds; long limit;
    public bool Exact;   // no shortcuts for the rival or for hopeless boards: the final proof of a puzzle
    public long Nodes; public bool Cut;   // Cut: ran out of time, or a pick too wide to list; the answer isn't proven
    public PuzzleMind(double seconds = 60, long nodes = long.MaxValue) { this.seconds = seconds; limit = nodes; }
    /// A fresh budget; everything already worked out is kept.
    public void Restart(double secs, long nodes = long.MaxValue) { seconds = secs; limit = nodes == long.MaxValue ? nodes : Nodes + nodes; sw = Stopwatch.StartNew(); Cut = false; }

    public bool Win(Duel d) => Go(d.Copy());
    public bool WinAfter(Duel d, int[] move) { var c = d.Copy(); c.Submit(new Command(d.Pending!.Player, move)); return Go(c); }

    /// The rival's answer in a Challenge: one that stops the win for good if there is any (the rule brain's own pick when
    /// it does too); if you are still winning whatever it plays, the one that loose play survives least often.
    public Command Defend(Duel d, double secs = 3)
    {
        var p = d.Pending!; int me = p.Player;
        var plain = new Ai(me, (ulong)d.Log.Count + 1, Brain.Plus).Decide(d);
        var ms = Moves(d, p);
        if (ms.Count < 2) return ms.Count == 1 ? new Command(me, ms[0]) : plain;
        ms = ms.OrderByDescending(m => m.SequenceEqual(plain.Picks)).ToList();
        var clock = Stopwatch.StartNew();
        for (int i = 0; i < ms.Count; i++)
        {
            Restart(Math.Max(0.05, (secs - clock.Elapsed.TotalSeconds) / (ms.Count - i)));
            if (!WinAfter(d, ms[i]) && !Cut) return new Command(me, ms[i]);
        }
        var rng = new Rng((ulong)d.Log.Count * 31 + 5); var won = new int[ms.Count];
        for (int k = 0; k < 40 && clock.Elapsed.TotalSeconds < secs + 1; k++)
            for (int i = 0; i < ms.Count; i++) { var c = d.Copy(); c.Submit(new Command(me, ms[i])); if (Loose(c, rng)) won[i]++; }
        return new Command(me, ms[Array.IndexOf(won, won.Min())]);
    }

    /// Play on at random, but busily: a turn is rarely ended with something left to do. Did you win?
    public static bool Loose(Duel d, Rng rng)
    {
        while (!d.Over) d.Submit(new Command(d.Pending!.Player, LooseMove(d, rng)));
        return d.Winner == 0;
    }

    public static int[] LooseMove(Duel d, Rng rng)
    {
        var p = d.Pending!; var ms = Moves(d, p);
        if (p.Kind is Ask.Main or Ask.Battle && ms.Count > 1 && rng.Int(4) != 0)
        {
            var busy = ms.Where(m => p.Options[m[0]].Act is not (Act.EndTurn or Act.ToMain2)).ToList();
            if (busy.Count > 0) ms = busy;
        }
        return ms[rng.Int(ms.Count)];
    }

    /// Uses `d` up.
    bool Go(Duel d)
    {
        while (true)
        {
            if (d.Over) return d.Winner == 0;
            if (Cut || Nodes >= limit || (Nodes & 63) == 0 && sw.Elapsed.TotalSeconds > seconds) { Cut = true; return false; }
            var p = d.Pending!;
            var ms = Moves(d, p, Exact);
            if (ms.Count == 1) { Nodes++; d.Submit(new Command(p.Player, ms[0])); continue; }
            // only settled boards are remembered: mid-effect, two different resolutions can show the same prompt
            bool settled = p.Kind is Ask.Main or Ask.Battle, mine = p.Player == 0;
            var key = settled ? Key(d) : default;
            if (settled && memo.TryGetValue(key, out bool known)) return known;
            if (settled && mine && !Exact && d.Setup.Board!.Aim == Puzzles.Aim.Win && d.Turn == d.Setup.TurnLimit && Reach(d) < d.P(1).Lp) return memo[key] = false;
            if (settled) ms = ms.OrderByDescending(m => history.GetValueOrDefault(Tag(d, p, m))).ToList();
            bool res = !mine; int turn = d.Turn;
            for (int i = 0; i < ms.Count; i++)
            {
                Nodes++;
                long tag = settled ? Tag(d, p, ms[i]) : 0;
                var c = i == ms.Count - 1 && !settled ? d : d.Copy();   // mid-effect the last answer plays on in place
                c.Submit(new Command(p.Player, ms[i]));
                bool w = Go(c);
                if (Cut) return false;
                if (w != mine) continue;
                if (settled) history[tag] = history.GetValueOrDefault(tag) + 1;
                res = mine; break;
            }
            if (settled) memo[key] = res;
            return res;
        }
    }

    static readonly HashSet<string> Idle = new[] { "Drew", "ToGrave", "Destroyed", "Damage", "BattleEnd", "Equipped", "Set", "MainStart", "Discarded", "ToHand" }.Select(e => $"Respond to {e}?").ToHashSet();

    /// More damage than your last turn could ever deal: every monster you have or could get hits, every card adds its most.
    /// Generous on purpose. If it is ever too low, a win is missed, never invented.
    static int Reach(Duel d)
    {
        var me = d.P(0); int sum = 0, bodies = 0, top = 0;
        bool battle = d.Phase is Phase.Main1 or Phase.Battle;
        foreach (var pl in d.Players)
        {
            foreach (var c in pl.Monsters) if (c != null) top = Math.Max(top, Math.Max(d.Atk(c), Math.Max(c.Data.Atk, c.Data.Def)));
            foreach (var c in pl.Grave) if (c.Data.IsMonster) top = Math.Max(top, c.Data.Atk);
        }
        foreach (var c in me.Hand) if (c.Data.IsMonster) top = Math.Max(top, c.Data.Atk);
        foreach (var c in me.Monsters) if (c != null) { bodies++; if (battle) sum += Math.Max(d.Atk(c), Math.Max(c.Data.Atk, c.Data.Def)); }
        int burner = 0; bool launch = false;
        foreach (var c in me.Monsters.Concat(me.Hand).Concat(me.Grave)) launch |= c != null && c.Name is "Cannon Soldier" or "Catapult Turtle" or "Amazon Archer" or "Amazoness Archer";
        foreach (var c in me.Hand.Concat(me.Spells.Where(c => c != null))!)
        {
            if (c!.Data.IsMonster) { bodies++; sum += battle ? c.Data.Atk : 0; if (c.Name == "Injection Fairy Lily") sum += 3000; if (c.Name == "Marauding Captain") bodies++; continue; }
            switch (c.Name)
            {
                case "Ookazi": burner += 800; break;
                case "Hinotama": case "Black Pendant": burner += 500; if (c.Name[0] == 'B') sum += 500; break;
                case "Tremendous Fire": burner += 1000; break;
                case "Just Desserts": case "Ceasefire": burner += 2500; break;
                case "Wave-Motion Cannon": burner += 3000; break;
                case "Axe of Despair": sum += 1000; break;
                case "Rush Recklessly": sum += 700; break;
                case "Reinforcements": sum += 500; break;
                case "United We Stand": sum += 4000; break;
                case "Megamorph": case "Shield & Sword": case "Limiter Removal": sum += top; break;
                case "Ring of Destruction": burner += top; break;
                case "Magic Cylinder": burner += top; break;
                case "Scapegoat": bodies += 4; break;
                case "Shrink": sum += top / 2; break;
                // a body: their best monster or one from a Graveyard
                case "Monster Reborn": case "Premature Burial": case "Call of the Haunted": case "Call Of The Haunted": case "Change of Heart": case "Snatch Steal":
                case "Brain Control": case "Creature Swap": case "Autonomous Action Unit": case "Limit Reverse": case "Enemy Controller": bodies++; sum += top; break;
            }
        }
        foreach (var c in me.Monsters) if (c?.Name is "Injection Fairy Lily") sum += 3000;
        foreach (var c in me.Monsters.Concat(me.Hand)) if (c?.Name is "Magician of Faith" or "Mask of Darkness") sum += top;
        int shot = launch ? Math.Max(bodies * 1200, top / 2 + bodies * 1000) : 0;
        return (battle ? sum : 0) + burner + shot + (d.P(0).Grave.Any(c => c.Name == "Dark Necrofear") ? top : 0);
    }

    static long Tag(Duel d, Prompt p, int[] m)
    {
        var o = p.Options[m[0]];
        return ((((long)d.Turn * 16 + (int)d.Phase) * 64 + (int)o.Act) * 4096 + (o.Card?.Data.Idx ?? 0)) * 4096 + (o.Target?.Data.Idx ?? 0);
    }

    /// Every different answer. Left out: backing out of a pick (CancelOk: leads back to the same board), twin copies in hand, and Setting a Spell that could be played from the hand.
    /// Unless `exact`, also a card that could be played at any moment, offered on a moment that changes nothing (a draw, a
    /// card reaching the Graveyard): it waits for an attack, a Summon, a card played or the end of the phase.
    public static List<int[]> Moves(Duel d, Prompt p, bool exact = false)
    {
        if (!exact && p.Kind == Ask.Respond && Idle.Contains(p.Text))
        {
            var few = Enumerable.Range(0, p.Options.Count).Where(i => p.Options[i].Card is not { } c || d.WantsThisWindow(c)).Select(i => new[] { i }).ToList();
            if (few.Count > 0) return few;
        }
        int n = p.Options.Count; var l = new List<int[]>(); var seen = new HashSet<string>();
        string Id(Opt o) => $"{o.Act}{(o.Card is { Loc: Loc.Hand or Loc.Deck or Loc.Extra } c ? c.Name + c.Owner + c.Loc : o.Card?.Uid)}/{o.Target?.Uid}/{o.Arg}/{o.Text}";
        if (p.Min <= 1 && p.Max <= 1)
        {
            for (int i = 0; i < n; i++)
            {
                var o = p.Options[i];
                if (o.Act == Act.SetSpell && o.Card!.Data.IsSpell && !o.Card.Data.Is("Quick-Play")) continue;
                if (seen.Add(Id(o))) l.Add(new[] { i });
            }
            if (p.Min == 0 && p.Kind == Ask.Pick) l.Add(Array.Empty<int>());
            return l;
        }
        n = Math.Min(n, 10);
        for (int m = 0; m < 1 << n; m++)
        {
            int b = BitOperations.PopCount((uint)m);
            if (b < p.Min || b > p.Max) continue;
            var pick = Enumerable.Range(0, n).Where(i => (m >> i & 1) == 1).ToArray();
            if (seen.Add(string.Join("+", pick.Select(i => Id(p.Options[i])).Order()))) l.Add(pick);
        }
        return l;
    }

    /// Everything that can change what happens next, the same for boards that differ only in order (zones, twin copies).
    static UInt128 Key(Duel d)
    {
        ulong a = 0, b = 0;
        static ulong Mix(ulong h, ulong v) { h = (h ^ v) * 0x9E3779B97F4A7C15UL; return h ^ (h >> 29); }
        void Sum(ulong h) { a += h * 0xD6E8FEB86659FD93UL; h = Mix(h, 77); b += h * 0xA0761D6478BD642FUL; }
        ulong One(Card c, ulong place)
        {
            ulong h = Mix(place, (ulong)c.Data.Idx * 4 + (ulong)c.Owner * 2 + (ulong)c.Controller);
            if (c.OnField)
            {
                h = Mix(h, (c.FaceUp ? 1UL : 0) + (c.Defense ? 2UL : 0) + (c.PositionChangedThisTurn ? 4UL : 0) + (ulong)Math.Clamp(d.Turn - c.SetTurn, 0, 7) * 8 + (ulong)Math.Clamp(d.Turn - c.SummonTurn, 0, 7) * 64 + (ulong)c.Attacks * 512);
                if (c.Loc == Loc.Monster) h = Mix(Mix(h, (ulong)(d.Atk(c) * 20000L + d.Def(c))), (ulong)(c.TempAtk * 30000L + c.TempDef));
                if (c.EquippedTo is { } t) h = Mix(h, (ulong)t.Data.Idx * 131 + (ulong)t.Controller + (ulong)d.Atk(t) * 7919);
            }
            ulong vs = 0; foreach (var v in c.Vars) vs += Mix((ulong)v.Key.GetHashCode(), (ulong)v.Value);
            return Mix(h, vs);
        }
        for (int i = 0; i < 2; i++)
        {
            var p = d.P(i); ulong s = (ulong)i * 100;
            foreach (var c in p.Hand) Sum(One(c, s + 1));
            foreach (var c in p.Monsters) if (c != null) Sum(One(c, s + 2));
            foreach (var c in p.Spells) if (c != null) Sum(One(c, s + 3));
            if (p.FieldZone != null) Sum(One(p.FieldZone, s + 4));
            foreach (var c in p.Grave) Sum(One(c, s + 5));
            foreach (var c in p.Banished) Sum(One(c, s + 6));
            ulong deck = s + 7; foreach (var c in p.Deck) deck = Mix(deck, (ulong)c.Data.Idx); Sum(deck);
            Sum(Mix(Mix(s + 8, (ulong)p.Lp), (p.NormalSummoned ? 1UL : 0) + (ulong)p.ExtraSummons * 2));
        }
        foreach (var f in d.TurnFlags) Sum(Mix(901, (ulong)f.GetHashCode()));
        foreach (var f in d.Flags) Sum(Mix(Mix(902, (ulong)f.Key.GetHashCode()), (ulong)f.Value));
        Sum(Mix(Mix(Mix(903, (ulong)d.Turn * 16 + (ulong)d.Phase), (ulong)d.Pending!.Player * 1000 + (ulong)d.Pending.Options.Count), (ulong)d.LingerCount));
        Sum(Mix(904, d.Rng.State));
        return new UInt128(a, b);
    }
}
