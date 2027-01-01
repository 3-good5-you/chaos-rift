using Godot;
using PoC.Engine;

namespace PoC.Game.UI;

/// LAN DUEL, step 1: the LAN duel types in the DUEL list's look (user 2026-12-26), each over the place of the mode it shares.
/// Choosing one opens the lobby (LanLobby) for it, in the same place; a guest who joins a host takes the host's type. Dev: `--pick=N`.
public partial class LanModes : ModeList
{
    static readonly (string, string)[] rows = Lan.Kinds.Select(k => (k.Name, LanLobby.PlaceFor(k.Kind))).ToArray();
    protected override (string Name, string Place)[] Rows => rows;
    static int picked = -1;
    protected override int Picked { get => Math.Max(picked, 0); set => picked = value; }
    protected override string Head => "LAN DUEL";
    protected override string Rival => "city";
    protected override void OnBack() { if (!leaving) Transition.Go(this, "res://ui/DuelModes.tscn"); }
    protected override (float Top, float Bottom) LineOf(string place) => LanLobby.Line;

    protected override void Build()
    {
        Demo.Ensure();
        picked = int.TryParse(Demo.Arg("pick"), out var pk) ? Math.Clamp(pk, 0, Lan.Kinds.Length - 1) : Math.Max(0, Array.FindIndex(Lan.Kinds, k => k.Kind == Lan.Mode));
        Lay();
    }

    protected override (string? Today, string Line, string? Reward, string? Foot, string Button) Tell(int i)
    {
        var k = Lan.Kinds[i];
        return k.Kind == Lan.Kind.Limited ? (TodaysRule.Name, Lang.Duel(TodaysRule.Text), null, null, "NEXT") : (null, k.Line, null, null, "NEXT");
    }

    protected override void OnChoose(int i)
    {
        if (leaving) return;
        var k = Lan.Kinds[i].Kind;
        Lan.SetMode(k, Array.IndexOf(Modes.LimitedRules, Modes.Today(DateTime.Today)), k == Lan.Kind.Pack ? Session.Rng.Next() : 0, Lan.Bo3);
        Enter("res://ui/LanLobby.tscn");
    }
}
