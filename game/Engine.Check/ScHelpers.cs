using PoC.Engine;
using Sc = PoC.Check.Scenarios.Sc;

namespace PoC.Check;

/// Sc helpers that keep a test board visible to Seer / Judge, which rebuild the duel from Setup + command log
/// (Duel.Replay) and so never see `Put`, a direct `p.Lp = ...` or cards moved by hand.
static class ScHelpers
{
    /// Set both players' LP now, in the live duel and in its replay (DuelSetup.Lp is shifted so that setup + the
    /// LP changes already in the command log land on the same LP).
    public static Sc Lp(this Sc s, int lp0, int lp1)
    {
        var d = s.D;
        var start = d.Setup.Lp ?? new[] { d.Setup.StartingLp, d.Setup.StartingLp };
        var replay = d.Replay();   // what the log alone does to LP (a direct p.Lp change is not in it)
        d.Setup.Lp = new[] { lp0 - (replay.P(0).Lp - start[0]), lp1 - (replay.P(1).Lp - start[1]) };
        d.P(0).Lp = lp0; d.P(1).Lp = lp1;
        return s;
    }

    /// Let `ai` (player 1) answer every prompt, passing your response windows, until it is your move again. One
    /// `Decide` covers only the first window; the CPU often answers at a later one of the same attack or chain.
    public static Sc CpuPlays(this Sc s, Ai ai, int max = 200)
    {
        for (int i = 0; i < max && (s.D.Pending is { Player: 1 } || s.Has(Ask.Respond)); i++)
            if (s.D.Pending!.Player == 1) s.D.Submit(ai.Decide(s.D)); else s.Pass();
        return s;
    }

    /// null when the replay the Seer / Judge brains look ahead from matches the live board; else what differs. Call it
    /// before any Ai.ForLevel / Seer probe: a board built with shortcuts makes their picks artefacts.
    public static string? SeerBlind(this Sc s)
    {
        var a = Board(s.D);
        string b;
        try { b = Board(s.D.Replay()); }
        catch (Exception e) { return $"replay fails: {e.GetBaseException().Message}"; }   // the log does not even fit the setup
        if (a == b) return null;
        var la = a.Split('|'); var lb = b.Split('|');
        return string.Join("; ", la.Zip(lb).Where(z => z.First != z.Second).Select(z => $"live {z.First} / replay {z.Second}"));
    }

    /// The helpers' own check (run by `scenarios`): SeerBlind sees a `Put` and a direct LP change, Lp() survives a replay.
    public static void SelfCheck(Action<bool, string> check)
    {
        var s = new Sc(new[] { "Neo the Magic Swordsman" }, new[] { "Mystical Elf" }, classic: false);
        s.Do(Act.Summon, "Neo the Magic Swordsman").AttackPos().EndTurn();
        check(s.SeerBlind() == null, $"harness: real summon replays the same ({s.SeerBlind()})");
        s.D.P(1).Lp = 1800;
        check(s.SeerBlind() is { } lp && lp.Contains("LP"), "harness: SeerBlind sees a direct LP change");
        s.Lp(8000, 1800);
        check(s.SeerBlind() == null && s.D.Replay().P(1).Lp == 1800, $"harness: Lp() reaches the replay ({s.SeerBlind()})");
        var elf = s.D.P(1).Deck.First(c => c.Name == "Mystical Elf");
        s.D.Place(elf, 1, Loc.Monster); elf.FaceUp = true;
        check(s.SeerBlind() is { } put && put.Contains("monsters"), "harness: SeerBlind sees a Put monster");
    }

    static string Board(Duel d)
    {
        var parts = new List<string>();
        for (int p = 0; p < 2; p++)
        {
            var pl = d.P(p);
            static string N(IEnumerable<Card?> l) => string.Join(",", l.Select(c => c == null ? "-" : $"{c.Name}{(c.FaceUp ? "" : "(fd)")}{(c.Defense ? "(def)" : "")}"));
            parts.Add($"P{p} LP {pl.Lp}");
            parts.Add($"P{p} hand {string.Join(",", pl.Hand.Select(c => c.Name).OrderBy(n => n))}");
            parts.Add($"P{p} monsters {N(pl.Monsters)}");
            parts.Add($"P{p} spells {N(pl.Spells)} field {N(new[] { pl.FieldZone })}");
            parts.Add($"P{p} GY {string.Join(",", pl.Grave.Select(c => c.Name).OrderBy(n => n))}");
            parts.Add($"P{p} banished {string.Join(",", pl.Banished.Select(c => c.Name).OrderBy(n => n))}");
            parts.Add($"P{p} deck {pl.Deck.Count}");
        }
        parts.Add($"turn {d.Turn} {d.Phase}");
        return string.Join("|", parts);
    }
}
