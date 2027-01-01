using Godot;
using PoC.Engine;

namespace PoC.Game.UI;

/// DUEL: the ten modes (the list itself: ModeList.cs). Dev: `--mode=N`.
public partial class DuelModes : ModeList
{
    /// The engine's modes plus the two that left the main menu on 2026-11-17 (TOURNAMENT, LAN DUEL), switched by name.
    static new readonly Modes.Info[] Items = Modes.All.Concat(new Modes.Info[]
    {
        new(GameMode.Regular, "TOURNAMENT", "Eight duelists, best of three. Lose once and you are out.", "Champion: 1,500 DP + 5 cards", true),
        new(GameMode.Regular, "LAN DUEL", "Duel a friend on the same network, or over Hamachi.", "Just you and a friend", true),
    }).ToArray();
    static readonly (string, string)[] rows = Items.Select(m => (m.Name, m.Name switch
    {
        "REGULAR" or "LEGEND" or "CHAOS DUEL" => "wall", "RIVAL DECKS" => "shop", "GAUNTLET" => "tower", "PACK DUEL" => "observatory", "LIMITED DUEL" => "hall", "CHALLENGES" => "map", "TOURNAMENT" => "desert",
        _ => "wall",   // LAN DUEL: its own list opens on DUEL, the poster wall
    })).ToArray();
    protected override (string Name, string Place)[] Rows => rows;
    static int picked;
    protected override int Picked { get => picked; set => picked = value; }
    protected override string Head => "DUEL";
    protected override string Rival => PlaceOf(Session.Roster[Math.Clamp(Session.Selected, 0, Session.Roster.Length - 1)].File);
    protected override void OnBack() { if (!leaving) Transition.Go(this, "res://ui/MainMenu.tscn"); }

    protected override void Build()
    {
        Demo.Ensure();
        Session.ClearMode();   // a tournament in progress is kept: TOURNAMENT reopens its bracket
        DeckBuilder.Temp = null;
        if (Session.Picks.Length != Session.Roster.Length) Session.RollPicks();
        if (int.TryParse(Demo.Arg("mode"), out var dm)) picked = Math.Clamp(dm, 0, Items.Length - 1);
        Lay();
    }

    static Gauntlet? Run => Session.Profile.Gauntlet is { Over: false } g ? g : null;

    /// LIMITED tells today's rule; a saved Gauntlet its floor, a saved tournament its round.
    protected override (string? Today, string Line, string? Reward, string? Foot, string Button) Tell(int i)
    {
        var m = Items[i];
        var g = m.Mode == GameMode.Gauntlet ? Run : null;
        var t = m.Name == "TOURNAMENT" ? Session.Profile.Tour : null;
        var draft = m.Mode == GameMode.Pack ? Session.Profile.Draft : null;
        string? foot = draft is { Round: < Draft.Rounds } ? Lang.F("ROUND {0} / {1}", draft.Round + 1, Draft.Rounds) : g != null ? Lang.F("Floor {0} of {1}   ·   your LP {2:N0}", g.Index + 1, g.Order.Length, g.Lp)
            : t?.Foe is { } foe ? $"{Lang.Tr(Tournament.RoundNames[t.Round])}   ·   {foe.Name}" + (t.Now is { } s ? "   ·   " + Ltr($"{s.Wins} – {s.Losses}") : "") : null;
        string line = m.Mode == GameMode.Limited ? Lang.Duel(TodaysRule.Text) : m.Name == "LAN DUEL" && ph ? "Duel a friend on the same Wi-Fi." : m.Line;   // no Hamachi on a phone
        return (m.Mode == GameMode.Limited ? TodaysRule.Name : null, line, m.Reward,
            foot, foot == null && draft == null ? "PLAY" : "CONTINUE");
    }

    protected override void OnChoose(int i)
    {
        var m = Items[i];
        if (!m.Ready || leaving) return;
        if (m.Name == "TOURNAMENT")
        {
            if (Session.Tour?.Foe == null && Session.Profile.Tour != null) Session.Tour = Session.Profile.Tour;
            Session.Unfinished();   // closed in the middle of a duel: lost
            // closed between a match's last duel and its results: those first, they move the bracket on and pay
            Enter(Session.Tour?.Now is { Over: true } ? Session.ResumeMatch()! : "res://ui/Tournament.tscn"); return;
        }
        Session.Tour = null;
        if (m.Name == "LAN DUEL") { Enter("res://ui/LanModes.tscn"); return; }
        Session.Mode = m.Mode;
        switch (m.Mode)
        {
            case GameMode.Challenges:
                Enter("res://ui/ChallengeSelect.tscn"); break;
            case GameMode.Regular:
            case GameMode.Legend:
            case GameMode.Chaos:
                Enter("res://ui/RivalSelect.tscn"); break;
            case GameMode.RivalDecks:
                Enter("res://ui/RivalDecks.tscn"); break;
            case GameMode.Gauntlet:
                GauntletScreen.Start();
                Enter(Session.Unfinished() ?? "res://ui/Gauntlet.tscn"); break;
            case GameMode.Limited:
                Enter("res://ui/LimitedHall.tscn"); break;
            case GameMode.Pack:
                Enter("res://ui/PackDraft.tscn"); break;
        }
    }
}
