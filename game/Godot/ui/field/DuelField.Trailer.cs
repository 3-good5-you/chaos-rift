using Godot;
using PoC.Engine;

namespace PoC.Game.UI;

/// The 3.0 trailer's scripted duels (`--scenario=reel:NAME`, dev only; storyboard in publish/trailer-3.0): a laid board on
/// your turn 3, then a list of moves that plays by itself. The older cards' scenes are `sig:Card Name` (DuelField.Signature.cs).
/// `--reelcheck`: prints each move and the board once the moves are done, then quits. publish/trailer-3.0/record.py uses it
/// both to test the scenes headless and to end each recording.
public partial class DuelField
{
    readonly Queue<Func<Opt, bool>> reel = new();
    bool reelOn;

    /// Hand / Field / Grave / Extra are yours, Rival* theirs ("*Name" = Set). Counters go on the Field Spell.
    sealed record Reel(string[] Hand, string[] Field, string[] Rival, Func<Opt, bool>[] Moves,
        string? World = null, string[]? Grave = null, string[]? Extra = null, int Shine = 0, int RivalLp = 8000);

    static readonly Func<Opt, bool> Battle = Is(Act.ToBattle);

    static readonly Dictionary<string, Reel> Reels = new()
    {
        // shot 14: the castle rises, Shien joins two samurai and cuts down the rival's monster
        ["samurai"] = new(new[] { "Shien's Castle of Mist", "Great Shogun Shien", "Six Samurai United" }, new[] { "The Six Samurai - Zanji", "The Six Samurai - Yaichi" },
            new[] { "Gaia The Fierce Knight", "*Dark Hole" },
            new[] { Is(Act.Activate, "Shien's Castle of Mist"), Is(Act.Special, "Great Shogun Shien"), Battle, Is(Act.Attack, "Great Shogun Shien") }),
        // shot 15: Realm of Light pays 2 Shine Counters and outlives the blast
        ["lightsworn"] = new(new[] { "Judgment Dragon", "Solar Recharge" }, new[] { "Ehren, Lightsworn Monk" },
            new[] { "Gaia The Fierce Knight", "Summoned Skull", "Battle Ox", "*Mirror Force", "*Dark Hole" },
            new[] { Is(Act.Special, "Judgment Dragon"), Is(Act.Activate, "Judgment Dragon"), Battle, Is(Act.Attack, "Judgment Dragon") },
            World: "Realm of Light", Shine: 3,
            Grave: new[] { "Lumina, Lightsworn Summoner", "Lyla, Lightsworn Sorceress", "Jain, Lightsworn Paladin", "Garoth, Lightsworn Warrior" }),
        // shot 16: contact Fusion, two cards destroyed, a clear way through
        ["gladiator"] = new(new[] { "Gladiator Proving Ground", "Gladiator Beast Darius" }, new[] { "Gladiator Beast Bestiari", "Gladiator Beast Laquari" },
            new[] { "Gaia The Fierce Knight", "Summoned Skull" },
            new[] { Is(Act.Special, "Gladiator Beast Gyzarus"), Battle, Is(Act.Attack, "Gladiator Beast Gyzarus") },
            World: "Colosseum - Cage of the Gladiator Beasts", Extra: new[] { "Gladiator Beast Gyzarus" }),
        // shot 19: the new bosses
        ["darkarmed"] = new(new[] { "Dark Armed Dragon" }, Array.Empty<string>(), new[] { "Gaia The Fierce Knight", "Battle Ox", "*Mirror Force" },
            new[] { Is(Act.Special, "Dark Armed Dragon"), Is(Act.Activate, "Dark Armed Dragon"), Is(Act.Activate, "Dark Armed Dragon"), Is(Act.Activate, "Dark Armed Dragon"), Battle, Is(Act.Attack, "Dark Armed Dragon") },
            Grave: new[] { "Summoned Skull", "Feral Imp", "Dark Magician" }),
        ["shining"] = new(new[] { "Blue-Eyes Shining Dragon" }, new[] { "Blue-Eyes Ultimate Dragon" }, new[] { "Summoned Skull" },
            new[] { Is(Act.Special, "Blue-Eyes Shining Dragon"), Battle, Is(Act.Attack, "Blue-Eyes Shining Dragon") },
            Grave: new[] { "Blue-Eyes White Dragon", "Blue-Eyes White Dragon", "Blue-Eyes White Dragon" }),
        ["heraklinos"] = new(new[] { "Gladiator Proving Ground" }, new[] { "Gladiator Beast Laquari", "Gladiator Beast Bestiari", "Gladiator Beast Darius" }, new[] { "Summoned Skull" },
            new[] { Is(Act.Special, "Gladiator Beast Heraklinos"), Battle, Is(Act.Attack, "Gladiator Beast Heraklinos") },
            Extra: new[] { "Gladiator Beast Heraklinos" }),
        // shot 19's last cut: a direct attack takes the last Life Points
        ["finish"] = new(new[] { "Pot of Greed" }, new[] { "Blue-Eyes White Dragon" }, Array.Empty<string>(),
            new[] { Battle, Is(Act.Attack, "Blue-Eyes White Dragon") }, RivalLp: 3000),
    };

    void ReelPlay(string name)
    {
        var r = Reels[name];
        Do(Is(Act.EndTurn)); Do(Is(Act.EndTurn));   // to your turn 3
        foreach (var pl in D.Players)
            foreach (var c in pl.Hand.ToList()) { pl.Hand.Remove(c); c.Loc = Loc.Deck; pl.Deck.Add(c); }
        void Put(string card, int side, string where) { if (!SandboxPut(CardDb.Shared.Named(card), side, where)) throw new InvalidOperationException($"reel {name}: no room for {card}"); }
        foreach (var n in r.Hand) Put(n, 0, "HAND");
        foreach (var n in new[] { "Mystical Elf", "Pot of Greed", "Silver Fang" }) Put(n, 1, "HAND");
        foreach (var n in r.Field) Put(n, 0, "ATTACK");
        foreach (var n in r.Rival) Put(n.TrimStart('*'), 1, n[0] == '*' ? "SPELL/TRAP SET" : "ATTACK");
        foreach (var n in r.Grave ?? Array.Empty<string>()) Put(n, 0, "GRAVEYARD");
        foreach (var n in r.Extra ?? Array.Empty<string>()) Put(n, 0, "FUSION DECK");
        if (r.World != null) { Put(r.World, 0, "FIELD ZONE"); if (r.Shine > 0) D.P(Me).FieldZone!.Vars["ctr:shine"] = r.Shine; }
        D.P(1 - Me).Lp = r.RivalLp;
        foreach (var m in r.Moves) reel.Enqueue(m);
        liveMove = reel.Dequeue();
        reelOn = liveAuto = true;
        D.RefreshPrompt();
    }

    /// A reel's own answers: the rival's cards first when it picks what to hit, as many as it may.
    int[] ReelPick(Prompt p)
    {
        var order = Enumerable.Range(0, p.Options.Count).OrderBy(i => p.Options[i].Card is { } c && c.OnField && c.Controller != Me ? 0 : 1).ToArray();
        int theirs = p.Options.Count(o => o.Card is { } c && c.OnField && c.Controller != Me);
        return order.Take(Math.Clamp(theirs, Math.Max(1, p.Min), Math.Max(1, p.Max))).ToArray();
    }

    static readonly bool ReelChecking = OS.GetCmdlineUserArgs().Contains("--reelcheck");

    /// Microseconds for scenes timed by the clock; a recording renders slower than real time, so there it counts frames.
    static ulong SceneUsec() => Settings.Filming ? Godot.Engine.GetProcessFrames() * 1000000 / 60 : Time.GetTicksUsec();

    /// `--reelcheck` (reel: and sig: scenes): prints each scripted move, then the board when none is left or the duel ended.
    void ReelCheck(Prompt? p, Command? cmd)
    {
        if (!ReelChecking) return;
        if (cmd is { } c) { GD.Print($"reel {scenario}: {string.Join(", ", c.Picks.Select(i => p!.Options[i]))}"); return; }
        string Of(int s) => $"LP {D.P(s).Lp} [{string.Join(", ", D.P(s).FieldCards.Select(x => x.FaceUp ? x.Name : "(set)"))}] GY [{string.Join(", ", D.P(s).Grave.Select(x => x.Name))}]";
        GD.Print($"reel {scenario} END moves left {reel.Count + (liveMove != null ? 1 : 0)} | turn {D.Turn}{(D.Over ? $" won by {(D.Winner == Me ? "you" : "rival")}" : "")} | you {Of(Me)} | rival {Of(1 - Me)}");
        GD.Print($"reel worlds {FieldWorlds().Count}: {string.Join(" | ", FieldWorlds().Keys)}");
        var tree = GetTree(); tree.CreateTimer(D.EndReason == "Exodia" ? 20 : D.Over ? 5 : 2.5).Timeout += () => tree.Quit();   // a tail for the cut
    }
}
