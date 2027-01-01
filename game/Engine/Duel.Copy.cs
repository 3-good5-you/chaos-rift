namespace PoC.Engine;

public sealed partial class Duel
{
    // The nearest settled board before this one (never played on itself) and the commands since: a copy starts there.
    Duel? origin; int since;
    int battles = 1;   // Battle Phases this turn (Weather Report): a copy can't enter the second one

    /// A look-ahead copy, much cheaper than Replay: between effects (an open Main or Battle Phase, nothing lingering)
    /// a duel is plain data and is copied field by field; mid-effect the last such board is copied and the moves since
    /// are played again. The board copied from must not be played on while its copies are in use. Checked against
    /// Replay by Engine.Check (copies).
    public Duel Copy()
    {
        if (Plain) return new Duel(this);
        if (origin == null) return Replay();
        var c = new Duel(origin);
        for (int i = since; i < Log.Count; i++) c.Submit(Log[i]);
        return c;
    }

    bool Plain => Pending is { Kind: Ask.Main or Ask.Battle } && LingerCount == 0 && lingeringAllow.Count == 0 && queued.Count == 0 && after.Count == 0 && held == null
        && ForcedBattles.Count == 0 && afterBattle.Count == 0 && Chain.Count == 0 && resolving == 0 && battles == 1 && groupGone.Count == 0;

    Duel(Duel o)
    {
        Db = o.Db; Setup = o.Setup; Rng = new Rng(o.Rng.State);
        Log.AddRange(o.Log); origin = o; since = o.Log.Count;
        foreach (var c in o.cards) cards.Add(c.Twin());
        Card? T(Card? c) => c == null ? null : cards[c.Uid];
        void L(List<Card> to, List<Card> from) { foreach (var c in from) to.Add(cards[c.Uid]); }
        foreach (var c in cards) c.EquippedTo = T(c.EquippedTo);
        for (int i = 0; i < 2; i++)
        {
            var a = Players[i]; var b = o.Players[i]; int p = i;
            a.Lp = b.Lp; a.NormalSummoned = b.NormalSummoned; a.ExtraSummons = b.ExtraSummons; a.LockedSpells = () => LockedSpellZones(p);
            L(a.Deck, b.Deck); L(a.Hand, b.Hand); L(a.Grave, b.Grave); L(a.Banished, b.Banished); L(a.Extra, b.Extra);
            for (int k = 0; k < 5; k++) { a.Monsters[k] = T(b.Monsters[k]); a.Spells[k] = T(b.Spells[k]); }
            a.FieldZone = T(b.FieldZone);
            TurnsTaken[i] = o.TurnsTaken[i]; LuckyUsed[i] = o.LuckyUsed[i]; luckyWon[i] = o.luckyWon[i];
        }
        Turn = o.Turn; TurnPlayer = o.TurnPlayer; Phase = o.Phase; Seq = o.Seq; BattleNo = o.BattleNo; ChaosRule = o.ChaosRule;
        TurnFlags.UnionWith(o.TurnFlags); BattleFlags.UnionWith(o.BattleFlags);
        foreach (var f in o.Flags) Flags[f.Key] = f.Value;
        foreach (var x in o.LeftFieldLog) LeftFieldLog.Add((T(x.c)!, x.controller, x.level, x.to, x.turn, x.faceUp, x.vars));
        SummonLog.AddRange(o.SummonLog);
        foreach (var x in o.announcedFx) announcedFx[x.Key] = x.Value;
        foreach (var x in o.CoinLog) CoinLog.Add((T(x.Item1)!, x.Item2));
        Attacker = T(o.Attacker); AttackTarget = T(o.AttackTarget); AttackNegated = o.AttackNegated; attackStint = o.attackStint; tookOver = T(o.tookOver); replayMons = o.replayMons; attackCounted = o.attackCounted;
        SetAtDamage = o.SetAtDamage; TargetWasSet = o.TargetWasSet; BothFall = o.BothFall; RebirthRace = o.RebirthRace;
        equipOnly = o.equipOnly; graveStats = o.graveStats; answers = o.answers;
        groups = o.groups; DestroyGroup = o.DestroyGroup; payGroup = o.payGroup; borrows = o.borrows;
        SummonBatch = o.SummonBatch; batchTurn = o.batchTurn; batchBy = T(o.batchBy);
        L(LastTributes, o.LastTributes); LastFusion = T(o.LastFusion); TributeSummoned = T(o.TributeSummoned); ForTributeSummon = o.ForTributeSummon; ForProcedure = o.ForProcedure;
        battleNo = o.battleNo; ReversedBy = T(o.ReversedBy);
        for (int i = 0; i < 2; i++) { specials[i] = o.specials[i]; specialsTurn[i] = o.specialsTurn[i]; specialBatch[i] = o.specialBatch[i]; }   // specialLink: only asked while its chain resolves
        windows = o.windows; askedWindows.UnionWith(o.askedWindows);   // for a Replay of this copy
        Affecting = T(o.Affecting); Targeter = T(o.Targeter); ChainLength = o.ChainLength;
        root = Run(true);
        Rethrow();
    }
}
