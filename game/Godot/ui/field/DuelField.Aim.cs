using Godot;
using PoC.Engine;

namespace PoC.Game.UI;

/// Which card a chain link targets (player feedback 2026-11-22, #3: with two copies out you could not tell which one the
/// rival picked). While you answer a prompt with links on the chain, every field card those links target glows red,
/// a red thread runs to it from the card that targets it, and a TARGET tag floats over it. Gone once you answer.
public partial class DuelField
{
    static readonly Color AimRed = new(1f, 0.16f, 0.12f);
    readonly List<Node> targetFx = new();
    readonly HashSet<int> aimed = new();

    void ShowAims()
    {
        ClearAims();
        foreach (var l in D.Chain)
            foreach (var t in l.X.T)
            {
                if (!t.OnField || !views.TryGetValue(t.Uid, out var tv) || !aimed.Add(t.Uid)) continue;
                var to = Target(tv, tv.S).Origin;
                if (views.TryGetValue(l.Card.Uid, out var sv) && sv.S.Loc is Loc.Monster or Loc.Spell or Loc.Field && l.Card != t)
                    targetFx.Add(LightLine(Target(sv, sv.S).Origin, to, AimRed, 0.3));
                var tag = new Label3D
                {
                    Text = Lang.Tr("TARGET"), Font = Impact, FontSize = 44, PixelSize = 0.004f, Billboard = BaseMaterial3D.BillboardModeEnum.Enabled,
                    NoDepthTest = true, OutlineSize = 10, Modulate = new Color(1f, 0.93f, 0.9f), OutlineModulate = new Color(0.55f, 0.03f, 0.02f),
                    RenderPriority = 3, OutlineRenderPriority = 2, Position = to + new Vector3(0, 0.3f, 0),
                };
                world.AddChild(tag);
                targetFx.Add(tag);
                var tw = tag.CreateTween().SetLoops();
                tw.TweenProperty(tag, "modulate:a", 0.55f, 0.5).SetTrans(Tween.TransitionType.Sine);
                tw.TweenProperty(tag, "modulate:a", 1f, 0.5).SetTrans(Tween.TransitionType.Sine);
                FrameBurst(tv, AimRed, 0.9f, 1.15f, 0.45);
            }
    }

    void ClearAims()
    {
        foreach (var n in targetFx) if (IsInstanceValid(n)) n.QueueFree();
        targetFx.Clear();
        aimed.Clear();
    }

    /// Prompt windows move like Power of Chaos's: drag one by any spot that isn't a button (to see a card under it).
    /// Each new window opens in its usual place.
    void Draggable(Control sh)
    {
        bool drag = false;
        sh.GuiInput += e =>
        {
            if (e is InputEventMouseButton { ButtonIndex: MouseButton.Left } b) drag = b.Pressed;
            else if (drag && e is InputEventMouseMotion m)
                sh.Position = (sh.Position + m.Relative).Clamp(new Vector2(-sh.Size.X + 80, 0), new Vector2(W - 80, H - 60));
            else return;
            sh.AcceptEvent();
        };
    }
}
