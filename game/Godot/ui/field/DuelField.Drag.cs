using Godot;
using PoC.Engine;

namespace PoC.Game.UI;

/// Touch fast path (Android D2, 2026-12-10): drag a card from your hand onto your side of the board to do its first
/// action (NORMAL SUMMON / ACTIVATE...). While it is held the free zones it can go to glow gold; let go off your side
/// and it flies back to the hand. A card with two or more actions waits where it was dropped with its action column
/// beside it (DuelField.TouchBar.cs): tap one, or tap anywhere else / Back and it goes home. The tap path stays the
/// main one. The duel picks the zone itself.
public partial class DuelField
{
    int dragUid = -1, dropUid = -1;   // dropUid: dropped, waiting for its action to be picked
    readonly List<MeshInstance3D> dragGlows = new();
    Tween? dragPulse;

    /// A drag began (TouchInput: the finger moved past 18 px) on one of your hand cards you can play now.
    bool TryBeginCardDrag()
    {
        if (hovered < 0 || ask?.Kind != Ask.Main || attacker >= 0 || sheet != null) return false;
        var v = views[hovered];
        if (v.S is not { Loc: Loc.Hand, Side: 0 } || !acts.TryGetValue(hovered, out var l) || l[0].Index < 0) return false;
        dragUid = hovered;
        Drawer(false);   // the zones on the left must show
        v.Tw?.Kill();
        Sfx("SE_DUEL_SELECT");
        var d = v.Card.Data;
        var loc = d.IsMonster ? Loc.Monster : d.Is("Field") ? Loc.Field : Loc.Spell;
        var mat = new StandardMaterial3D { ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded, Transparency = BaseMaterial3D.TransparencyEnum.Alpha, BlendMode = BaseMaterial3D.BlendModeEnum.Add, DisableFog = true, AlbedoColor = new Color(RivalPanels.Gold, 0.35f) };
        dragPulse = CreateTween().SetLoops();
        dragPulse.TweenMethod(Callable.From<float>(a => mat.AlbedoColor = new Color(RivalPanels.Gold, a)), 0.35f, 0.75f, 0.5).SetTrans(Tween.TransitionType.Sine);
        for (int i = 0; i < (loc == Loc.Field ? 1 : 5); i++)
        {
            if (views.Values.Any(o => o.S.Side == 0 && o.S.Loc == loc && o.S.Index == i) && loc != Loc.Field) continue;
            var g = new MeshInstance3D { Mesh = new PlaneMesh { Size = new Vector2(CW + 0.1f, CH + 0.1f) }, MaterialOverride = mat, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
                Position = Grid3(new St(loc, i, 0, false, false, 0, 0, 0)) + new Vector3(0, 0.02f, 0) };
            world.AddChild(g);
            dragGlows.Add(g);
        }
        return true;
    }

    /// Where the finger points on a plane just above the table.
    Vector3 DragPoint()
    {
        var m = GetViewport().GetMousePosition();
        var o = cam.ProjectRayOrigin(m); var dir = cam.ProjectRayNormal(m);
        float t = (0.35f - o.Y) / dir.Y;
        return o + dir * t;
    }

    void FollowDrag()
    {
        if (dragUid < 0) return;
        views[dragUid].Root.Transform = new Transform3D(Basis.FromScale(Vector3.One * 1.1f), DragPoint());
    }

    void EndCardDrag()
    {
        int uid = dragUid;
        dragUid = -1;
        dragPulse?.Kill();
        foreach (var g in dragGlows) g.QueueFree();
        dragGlows.Clear();
        var v = views[uid];
        if (DragPoint().Z > 0.1f && ask?.Kind == Ask.Main && acts.TryGetValue(uid, out var l) && l[0].Index >= 0)
        {
            if (l.Count > 1) { dropUid = uid; Sfx("SE_DECK_WINDOW_OPEN"); return; }   // which one? its column opens beside it
            UiSound("decide");
            Answer(l[0].Index);
            HomeIfUnplayed(v);
            return;
        }
        Sfx("SE_DUEL_CANCEL");
        Move(v, v.S, 0, 0.2f, 0);   // back to the hand
    }

    /// Still in the hand a moment after its action (a Tribute Summon asks for its tributes first, then may be cancelled): back it goes.
    void HomeIfUnplayed(View v) => After(0.1, () => { if (dragUid != v.Card.Uid && dropUid != v.Card.Uid && StateOf(v.Card).Loc == Loc.Hand && v.Tw?.IsRunning() != true) Move(v, v.S, 0, 0.2f, 0); });

    /// A dropped card's choice was taken (it plays) or refused (it goes home).
    void EndDrop(bool played)
    {
        if (dropUid < 0) return;
        var v = views[dropUid];
        dropUid = -1;
        if (!played) Sfx("SE_DUEL_CANCEL");
        HomeIfUnplayed(v);
    }
}
