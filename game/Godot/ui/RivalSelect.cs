using Godot;
using PoC.Engine;

namespace PoC.Game.UI;

/// Duel, step 1: choose the rival. PC and phone share one layout (2.6, user 2026-12-11: "do android exact copy"), built in
/// RivalSelect.Phone.cs: the rival cards on the light side, the picked rival on the dark side, NEXT.
/// All tournament duelists are here (Session.Roster); LEGEND lists everyone with a level-7 deck (Modes.HasLegend).
public partial class RivalSelect : RiftMenu
{
    static readonly string[] DmEra = { "yugi", "kaiba", "joey", "mai", "pegasus", "marik", "bakura", "ishizu", "odion", "weevil", "rex", "mako", "keith", "rafael", "arkana", "paradox", "noah", "espa" };
    bool leaving;

    protected override string? MusicPath => Md("solo_gate");
    protected override int ItemCount => Session.Roster.Length;

    protected override void Build()
    {
        Demo.Ensure();
        // back from a RANDOM duel setup (or after the duel): that rival's real pick comes back, not the random level
        if (Session.Picks.Length != Session.Roster.Length || Session.RandomOn) { Session.RandomOn = false; Session.RollPicks(); }
        PhoneBuild();   // RivalSelect.Phone.cs, PC included
    }

    protected override void OnFocus(int old, int now) { }

    protected override void OnChoose(int i)
    {
        if (leaving || i < 0 || i >= Session.Roster.Length) return;
        if (Session.Mode == GameMode.Legend && !Modes.HasLegend(Session.Roster[i].File)) return;
        leaving = true;
        UiSound(true);
        Session.Selected = i;
        Session.Tour = null;
        Transition.Go(this, "res://ui/DuelSetup.tscn");
    }

    protected override void OnBack() => Transition.Go(this, Session.Mode == GameMode.Limited ? "res://ui/LimitedHall.tscn" : "res://ui/DuelModes.tscn");
}
