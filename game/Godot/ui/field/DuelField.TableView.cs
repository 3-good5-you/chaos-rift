using Godot;

namespace PoC.Game.UI;

/// Slow phones: the cards are never drawn smaller or rougher (user, 2026-12-31), the table behind them is. The playmat's top, its
/// slab, the depths below and the haze (every pixel lit or full of noise) go into a smaller picture of their own; in the real one the same
/// shapes only show it, with their true depth, so cards, effects and shadows meet the table as before. Off while a Field Spell's world is up:
/// that is a ready-made picture already (DuelField.Baked.cs).
public partial class DuelField
{
    const uint TableOnly = 1u << 6;   // with NoRims (the mat): what only the small picture's camera sees. Lights that are to shine on the table need it too
    const string TableFace = @"shader_type spatial;
render_mode unshaded, shadows_disabled, fog_disabled;
uniform sampler2D table : source_color, filter_linear, repeat_disable;
void fragment() { ALBEDO = texture(table, SCREEN_UV).rgb * 2.0; }
//phone";

    static bool Splits => TouchInput.Phone && Rung >= 2 && RenderingServer.GetRenderingDevice() != null && !Settings.Filming;
    SubViewport? tableView; Camera3D? tableCam; bool tableOdd;
    readonly List<(MeshInstance3D Of, uint Was, MeshInstance3D? Face)> tableParts = new();

    /// The table's parts, last in WorldSteps: `haze` is see-through, so it has no shape of its own in the real picture.
    void TableSplit(MeshInstance3D[] solid, MeshInstance3D haze)
    {
        tableView = null; tableParts.Clear();
        if (!Splits) return;
        var env = (Godot.Environment)world.GetChildren().OfType<WorldEnvironment>().First().Environment.Duplicate();
        env.GlowEnabled = false; env.TonemapMode = Godot.Environment.ToneMapper.Linear; env.TonemapExposure = 0.5f;   // the real picture does that, once; half as bright, so light up to 2 fits (TableFace doubles it)
        // Edges and colour format are the real picture's: with others Godot had prepared nothing for it, and the first frame compiled the lit
        // shaders on the spot, 6.4 s in rock-paper-scissors on a Galaxy S9 (perf21, 2026-12-31)
        tableView = new SubViewport { World3D = GetViewport().FindWorld3D(), Msaa3D = TableAA, UseDebanding = true, RenderTargetUpdateMode = SubViewport.UpdateMode.Disabled, Size = TableSize };
        tableCam = new Camera3D { Environment = env, CullMask = NoRims | TableOnly, Near = cam.Near, Far = cam.Far, Current = true };
        tableView.AddChild(tableCam); world.AddChild(tableView);
        RenderingServer.ViewportSetMeasureRenderTime(tableView.GetViewportRid(), true);
        var show = MenuBase.Mat(TableFace, ("table", tableView.GetTexture()));
        foreach (var m in solid.Append(haze))
        {
            MeshInstance3D? face = null;
            if (m != haze) m.AddChild(face = new MeshInstance3D { Mesh = m.Mesh, MaterialOverride = show, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off });
            tableParts.Add((m, m.Layers, face));
        }
        TableShow(true);
        void Before() { if (IsInstanceValid(this)) TableFollow(); }
        RenderingServer.FramePreDraw += Before; tableView.TreeExiting += () => RenderingServer.FramePreDraw -= Before;
    }

    bool tableSplit;
    void TableShow(bool split)
    {
        if (tableView == null) return;
        tableSplit = split;
        foreach (var (m, was, face) in tableParts) { m.Layers = !split || was == NoRims ? was : TableOnly; if (face != null) face.Visible = split; }
        cam.CullMask = split ? 0xFFFFF & ~(NoRims | TableOnly) : 0xFFFFF;
    }

    /// 540 lines of a 1080 screen, every other frame (tableHalf): the S9, A54 and A15 all needed that, and at 830 lines every frame the two
    /// pictures cost more than one at full size (perf21, 2026-12-31). Fields only so that the phone test can measure other sizes.
    static float tableLines = 540; static bool tableHalf = true;
    Vector2I TableSize { get { var w = (Vector2)GetWindow().Size; return (Vector2I)(w * Math.Min(1, tableLines / Math.Max(1, w.Y))).Round().Max(Vector2.One * 64); } }

    /// Just before a frame is drawn, after everything that moves the camera: the same view for both pictures.
    void TableFollow()
    {
        if (tableView == null || !IsInstanceValid(tableView) || !IsInstanceValid(cam)) return;
        bool on = tableSplit && world.Visible && !GetViewport().Disable3D;
        var (at, was) = (cam.GetCameraTransform(), tableAt);
        bool moved = at != was.At || cam.Fov != was.Fov; tableAt = (at, cam.Fov);
        tableOdd = !tableOdd;
        var mode = !on || tableHalf && tableOdd && !moved ? SubViewport.UpdateMode.Disabled : SubViewport.UpdateMode.Always;   // every other frame at the weakest; what it shows drifts slowly
        if (tableView.RenderTargetUpdateMode != mode) tableView.RenderTargetUpdateMode = mode;
        if (!on) return;
        if (tableView.Size != TableSize) tableView.Size = TableSize;
        var rid = tableCam!.GetCameraRid();
        RenderingServer.CameraSetTransform(rid, at); RenderingServer.CameraSetPerspective(rid, cam.Fov, cam.Near, cam.Far);
    }
    /// What the small picture costs the chip, on average per frame: the screen's own time doesn't hold it.
    internal double TableMs => tableView != null && tableSplit && IsInstanceValid(tableView) && !GetViewport().Disable3D ? RenderingServer.ViewportGetMeasuredRenderTimeGpu(tableView.GetViewportRid()) * (tableHalf ? 0.5 : 1) : 0;
    (Transform3D At, float Fov) tableAt;
}
