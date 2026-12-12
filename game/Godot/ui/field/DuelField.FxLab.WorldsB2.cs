using Godot;
using PoC.Engine;

namespace PoC.Game.UI;

/// Field Spell worlds B/C: dark, light & sky (see DuelField.FxLab.WorldAlts.cs).
public partial class DuelField
{
    // ---------------------------------------------------------------- dark

    void WYamiB(Random r)   // black forest, red eyes, crimson moon
    {
        var g = new GroundSpec(GroundKind.Hills, W3Floor, 0.35f, 0.6f, 97, Hx("#06040a"), Hx("#0c0810"), Hx("#16101a"), Hx("#0a060c"));
        W3Ground(g);
        W3Trees(g, r, 70, 2, Hx("#08060a"), Hx("#08060a"), 2.6f);
        W3Trees(g, r, 60, 2, Hx("#100a12"), Hx("#100a12"), 1.8f);
        var grp = W3Group(new Vector3(0, W3Floor, 0));
        var eyes = W3Points(r, 22, 0.5f).Select(p => new Vector3(p.X, GroundH(g, p.X, p.Y) - W3Floor + Rf(r, 0.1f, 0.35f), p.Y));
        WEyes(grp, eyes, W3M(Hx("#ff2030"), 0.3f, 0, Hx("#ff1020"), 5f), 0.012f, 0.03f);
        W3Prop(grp, new SphereMesh { Radius = 0.3f, Height = 0.6f, RadialSegments = 32, Rings = 16 }, W3M(Hx("#c01020"), 0.4f, 0, Hx("#ff2030"), 2.5f), new Vector3(1.9f, 0.8f, -1.75f), null, null, false);
        W3Mist(-0.95f, Hx("#a01a3a"), Hx("#14020a"), 0.5f, 0.6f, 0.6f, 0.8f, 0.2f);
        W3Particles(2, new Color(1f, 0.2f, 0.3f, 0.6f), 50, 5f, 0.06f, 0.02f, -0.9f, -0.4f);
        W3Light(Hx("#ff2030"), 2.4f, new Vector3(1.9f, -0.3f, -1.6f), 5.5f);
    }

    void WYamiC(Random r)   // void of floating shards, violet lightning
    {
        w3NoRamp = true;   // things stand or float low over the floor layer
        W3Layer(W3Floor + 0.02f, @"  float rr = length(p * vec2(0.75, 1.15));
  float sw = w3fbm(vec2(atan(p.y, p.x) * 2.0, rr * 1.5 - TIME * 0.15));
  ALBEDO = vec3(0.008, 0.002, 0.016) * smoothstep(0.3, 2.6, rr) * (0.6 + 0.8 * sw) + vec3(0.6, 0.2, 1.0) * pow(sw, 5.0) * 0.12;
  ALPHA = 1.0;");
        var grp = W3Group(new Vector3(0, W3Floor, 0));
        var rock = W3M(Hx("#2a2234"), 0.9f); var top = W3M(Hx("#3a2e4a"), 0.85f);
        var tops = new List<Vector3>();
        foreach (var p in W3Points(r, 12, 0.6f))
        {
            float y = Rf(r, 0.35f, 0.85f), s = Rf(r, 0.14f, 0.32f);
            var sh = WPivot(grp, new Vector3(p.X, y, p.Y));
            W3Prop(sh, new CylinderMesh { TopRadius = s, BottomRadius = 0.01f, Height = s * 1.8f, RadialSegments = 6, Rings = 2 }, rock, new Vector3(0, -s * 0.9f, 0), new Vector3(0, Rf(r, 0, 60), 0));
            W3Prop(sh, new CylinderMesh { TopRadius = s * 0.95f, BottomRadius = s, Height = 0.02f, RadialSegments = 6 }, top, Vector3.Zero, new Vector3(0, Rf(r, 0, 60), 0));
            WBob(sh, Rf(r, 0.03f, 0.06f), Rf(r, 3f, 6f));
            tops.Add(sh.Position);
        }
        var bolt = W3M(Hx("#d0a0ff"), 0.3f, 0, Hx("#a060ff"), 5f);
        for (int i = 0; i + 1 < tops.Count && i < 8; i += 2)
            WFlicker(WBolt(grp, tops[i], tops[i + 1], 7, 0.08f, bolt, r, 0.006f), 0.12f, 1.0f + i * 0.3f);
        W3Particles(2, new Color(0.7f, 0.4f, 1f, 0.7f), 90, 5f, 0.08f, 0.025f, -1.0f, -0.3f);
        W3Light(Hx("#8a3aff"), 1.8f, new Vector3(0, -0.5f, 0), 6);
    }

    void WPandB(Random r)   // demon city over a lava gorge
    {
        var g = new GroundSpec(GroundKind.Canyon, W3Floor, 0.9f, 0.5f, 101, Hx("#1a0c0a"), Hx("#2a1410"), Hx("#3a1c14"), Hx("#22100c"));
        W3Ground(g);
        W3LavaPool(W3Floor + 0.07f, Hx("#ff4a0a"), Hx("#1a0402"));
        var grp = W3Group(new Vector3(0, W3Floor, 0));
        var stone = W3M(Hx("#2a1a22"), 0.8f); var spire = W3M(Hx("#1a1018"), 0.7f, 0.2f);
        var fire = W3M(Hx("#6aff3a"), 0.3f, 0, Hx("#4aff2a"), 5f);
        foreach (var s in new[] { -1, 1 }) for (int i = 0; i < 6; i++)
            {
                float x = s * Rf(r, 1.55f, 2.9f), z = -1.9f + i * 0.72f;
                float y = GroundH(g, x, z) - W3Floor, h = MathF.Min(Rf(r, 0.15f, 0.3f), W3Top - W3Floor - y - 0.15f);
                if (h < 0.05f) continue;
                float w = Rf(r, 0.07f, 0.12f);
                W3Prop(grp, new BoxMesh { Size = new Vector3(w * 2, h, w * 2) }, stone, new Vector3(x, y + h / 2, z));
                W3Prop(grp, new CylinderMesh { TopRadius = 0, BottomRadius = w * 1.1f, Height = MathF.Min(0.16f, W3Top - W3Floor - y - h - 0.02f), RadialSegments = 8 }, spire, new Vector3(x, y + h + 0.07f, z));
            }
        foreach (var z in new[] { -1.2f, 0.5f })
        {
            float y = GroundH(g, 1.4f, z) - W3Floor;
            var deck = W3Prop(grp, new BoxMesh { Size = new Vector3(2.6f, 0.03f, 0.16f) }, stone, new Vector3(0, y + 0.01f, z));
            WArch(grp, new Vector3(0, y - 0.5f, z), 0.5f, 0.03f, stone, 0, 10);
            foreach (var x in new[] { -0.6f, 0.6f })
            {
                W3Prop(grp, new SphereMesh { Radius = 0.025f, Height = 0.05f }, fire, new Vector3(x, y + 0.06f, z), null, null, false);
                W3Particles(0, new Color(0.4f, 1f, 0.3f, 1f), 20, 0.7f, 0.18f, 0.025f, y + W3Floor + 0.06f, y + W3Floor + 0.09f, 0, null, new Vector2(x, z), new Vector2(0.02f, 0.02f));
            }
        }
        W3Particles(0, new Color(1f, 0.45f, 0.1f, 1f), 120, 2.2f, 0.35f, 0.03f, W3Floor + 0.1f, -0.5f, 0, null, Vector2.Zero, new Vector2(1.0f, 2.1f));
        W3Mist(-0.6f, Hx("#ff5a2a"), Hx("#3a0604"), 0.6f, 0.35f, 0.6f, 1.2f, 0.2f);
        W3Light(Hx("#ff3a10"), 2.2f, new Vector3(0, -0.8f, 0), 4);
        W3Light(Hx("#5aff3a"), 1.2f, new Vector3(0, -0.4f, -0.4f), 4);
    }

    void WPandC(Random r)   // the bone throne
    {
        var g = new GroundSpec(GroundKind.Flat, W3Floor + 0.08f, 0.3f, 0.8f, 103, Hx("#120a0a"), Hx("#1a0e0c"), Hx("#22120e"), Hx("#0e0808"), Glow: Hx("#4aff2a"), GlowAmt: 0.1f);
        W3Ground(g);
        var grp = W3Group(new Vector3(0, W3Floor, 0));
        float gy = GroundH(g, 0, 0) - W3Floor;
        var bone = W3M(Hx("#d8ccb0"), 0.7f); var dark = W3M(Hx("#2a1a1a"), 0.8f); var socket = W3M(Hx("#0a0606"), 1f);
        var fire = W3M(Hx("#6aff3a"), 0.3f, 0, Hx("#4aff2a"), 5f);
        var t = new Vector3(0, gy, -1.3f);
        for (int s = 0; s < 4; s++) W3Prop(grp, new BoxMesh { Size = new Vector3(1.3f - s * 0.2f, 0.06f, 0.8f - s * 0.12f) }, dark, t + new Vector3(0, 0.03f + s * 0.06f, 0.2f - s * 0.05f));
        W3Prop(grp, new BoxMesh { Size = new Vector3(0.5f, 0.12f, 0.36f) }, bone, t + new Vector3(0, 0.3f, 0));
        W3Prop(grp, new BoxMesh { Size = new Vector3(0.5f, 0.6f, 0.08f) }, bone, t + new Vector3(0, 0.6f, -0.16f));
        for (int i = 0; i < 7; i++)
            W3Claw(grp, t + new Vector3(-0.27f + i * 0.09f, 0.88f, -0.16f), new Vector2((i - 3) * 0.12f, -0.1f), 0.18f + (3 - Math.Abs(i - 3)) * 0.03f, 0.022f, bone, 4);
        foreach (var s in new[] { -1, 1 }) W3Prop(grp, new BoxMesh { Size = new Vector3(0.08f, 0.16f, 0.36f) }, bone, t + new Vector3(s * 0.28f, 0.42f, 0));
        // skull piles round the dais
        var skulls = new List<Transform3D>(); var holes = new List<Transform3D>();
        for (int i = 0; i < 70; i++)
        {
            float a = Rf(r, -0.2f, Mathf.Pi + 0.2f), rr = Rf(r, 0.6f, 1.0f);
            var at = t + new Vector3(MathF.Cos(a) * rr, 0.04f + Rf(r, 0, 0.18f) * (1 - (rr - 0.6f) * 2), 0.2f - MathF.Sin(a) * rr * 0.6f + 0.3f);
            skulls.Add(new Transform3D(new Basis(Vector3.Up, Rf(r, -0.5f, 0.5f)).Scaled(Vector3.One * 0.045f), at));
            holes.Add(new Transform3D(Basis.Identity.Scaled(Vector3.One * 0.012f), at + new Vector3(-0.015f, 0.008f, 0.035f)));
            holes.Add(new Transform3D(Basis.Identity.Scaled(Vector3.One * 0.012f), at + new Vector3(0.015f, 0.008f, 0.035f)));
        }
        W3Many(grp, new SphereMesh { Radius = 1, Height = 2, RadialSegments = 10, Rings = 6 }, bone, skulls);
        W3Many(grp, new SphereMesh { Radius = 1, Height = 2, RadialSegments = 6, Rings = 4 }, socket, holes, false);
        foreach (var s in new[] { -1, 1 }) for (int i = 0; i < 4; i++)
            {
                var at = new Vector3(s * 1.4f, gy, -1.4f + i * 0.85f);
                W3Prop(grp, new CylinderMesh { TopRadius = 0.06f, BottomRadius = 0.08f, Height = 0.42f, RadialSegments = 8 }, dark, at + new Vector3(0, 0.21f, 0));
                W3Prop(grp, new CylinderMesh { TopRadius = 0.1f, BottomRadius = 0.06f, Height = 0.05f, RadialSegments = 8 }, dark, at + new Vector3(0, 0.44f, 0));
                W3Prop(grp, new SphereMesh { Radius = 0.04f, Height = 0.08f }, fire, at + new Vector3(0, 0.49f, 0), null, null, false);
                W3Particles(0, new Color(0.4f, 1f, 0.3f, 1f), 30, 0.9f, 0.25f, 0.03f, gy + W3Floor + 0.48f, gy + W3Floor + 0.52f, 0, null, new Vector2(at.X, at.Z), new Vector2(0.03f, 0.03f));
                W3Light(Hx("#5aff3a"), 1.0f, at + new Vector3(0, W3Floor + 0.55f, 0), 1.6f);
            }
        W3Mist(-0.98f, Hx("#3a8a2a"), Hx("#060a04"), 0.55f, 0.4f, 0.6f, 0.6f, 0.1f);
    }

    void WFallenB(Random r)   // ruined garden
    {
        var g = new GroundSpec(GroundKind.Hills, W3Floor, 0.25f, 0.6f, 107, Hx("#1e1a24"), Hx("#2a2430"), Hx("#3a3242"), Hx("#221c26"), Grass: 0.4f);
        W3Ground(g);
        var grp = W3Group(new Vector3(0, W3Floor, 0));
        var marble = W3M(Hx("#d8d4dc"), 0.6f); var marble2 = W3M(Hx("#a8a2b0"), 0.7f); var vine = W3M(Hx("#2a1a32"), 0.8f);
        var c = new Vector3(0, GroundH(g, 0, -0.3f) - W3Floor, -0.3f);
        W3Prop(grp, new CylinderMesh { TopRadius = 0.55f, BottomRadius = 0.6f, Height = 0.1f, RadialSegments = 24 }, marble2, c + new Vector3(0, 0.05f, 0));
        W3Prop(grp, new CylinderMesh { TopRadius = 0.5f, BottomRadius = 0.5f, Height = 0.02f, RadialSegments = 24 }, W3M(Hx("#2a2430"), 0.9f), c + new Vector3(0, 0.1f, 0));
        W3Prop(grp, new CylinderMesh { TopRadius = 0.05f, BottomRadius = 0.07f, Height = 0.3f, RadialSegments = 10 }, marble, c + new Vector3(0, 0.25f, 0));
        W3Prop(grp, new CylinderMesh { TopRadius = 0.22f, BottomRadius = 0.12f, Height = 0.05f, RadialSegments = 16 }, marble2, c + new Vector3(0, 0.42f, 0));
        foreach (var (x, z, fallen) in new[] { (-1.6f, -0.9f, false), (1.5f, -1.1f, false), (-2.1f, 0.6f, true), (2.2f, 0.4f, false), (0.9f, 0.9f, true) })
        {
            var at = new Vector3(x, GroundH(g, x, z) - W3Floor, z);
            W3Prop(grp, new BoxMesh { Size = new Vector3(0.18f, 0.12f, 0.18f) }, marble2, at + new Vector3(0, 0.06f, 0));
            var fig = WPivot(grp, at + new Vector3(0, fallen ? 0.04f : 0.12f, 0));
            if (fallen) { fig.RotationDegrees = new Vector3(0, Rf(r, 0, 180), 88); fig.Position += new Vector3(0.25f, 0, 0); }
            W3Prop(fig, new CapsuleMesh { Radius = 0.05f, Height = 0.3f }, marble, new Vector3(0, 0.15f, 0));
            W3Prop(fig, new SphereMesh { Radius = 0.04f, Height = 0.08f }, marble, new Vector3(0, 0.34f, 0));
            foreach (var s in new[] { -1, 1 }) W3Prop(fig, new BoxMesh { Size = new Vector3(0.14f, 0.12f, 0.01f) }, marble, new Vector3(s * 0.06f, 0.25f, -0.04f), new Vector3(0, s * 30, s * 20));   // wings
        }
        foreach (var p in W3Points(r, 26, 0.4f))
            W3Claw(grp, new Vector3(p.X, GroundH(g, p.X, p.Y) - W3Floor, p.Y), new Vector2(Rf(r, -1, 1), Rf(r, -1, 1)), Rf(r, 0.2f, 0.45f), 0.012f, vine, 6);
        W3Trees(g, r, 16, 2, Hx("#3a3040"), Hx("#3a3040"), 1.6f, (x, z) => z < -1.3f);
        W3Particles(1, new Color(0.8f, 0.5f, 1f, 0.8f), 70, 7f, 0.07f, 0.025f, -0.6f, -0.15f);
        W3Mist(-0.95f, Hx("#8a6ac0"), Hx("#1a1028"), 0.55f, 0.45f, 0.6f, 0.6f, 0.1f);
        W3Light(Hx("#a07aff"), 1.6f, new Vector3(0, -0.4f, 0), 6);
    }

    void WFallenC(Random r)   // the apple tree on an islet in a lake of stars
    {
        w3NoRamp = true;   // things stand or float low over the floor layer
        W3Layer(W3Floor + 0.02f, W3SpaceFloor + @"
  float rip = 0.5 + 0.5 * sin(length(p - vec2(0.0, -0.3)) * 18.0 - TIME * 1.5);
  ALBEDO *= 0.7 + 0.3 * rip;", false, ("neb_a", Hx("#06040e")), ("neb_b", Hx("#14082a")), ("neb_c", Hx("#6a3aa0")));
        var grp = W3Group(new Vector3(0, W3Floor, 0));
        var c = new Vector3(0, 0, -0.3f);
        W3Prop(grp, new CylinderMesh { TopRadius = 0.45f, BottomRadius = 0.6f, Height = 0.12f, RadialSegments = 24 }, W3M(Hx("#1a1620"), 0.9f), c + new Vector3(0, 0.06f, 0));
        var bark = W3M(Hx("#2a2028"), 0.85f, 0, Hx("#6a3a8a"), 0.15f);
        W3Claw(grp, c + new Vector3(0, 0.1f, 0), new Vector2(0.1f, 0), 0.35f, 0.07f, bark, 5);
        var apples = new List<Vector3>();
        for (int i = 0; i < 9; i++)
        {
            float a = i / 9f * Mathf.Tau + Rf(r, 0, 0.3f);
            var b = c + new Vector3(MathF.Cos(a) * 0.04f, 0.38f, MathF.Sin(a) * 0.04f);
            W3Claw(grp, b, new Vector2(MathF.Cos(a) * 1.6f, MathF.Sin(a) * 1.6f), Rf(r, 0.35f, 0.5f), 0.025f, bark, 5);
            for (int k = 0; k < 3; k++) apples.Add(b + new Vector3(MathF.Cos(a) * Rf(r, 0.15f, 0.4f), Rf(r, 0.05f, 0.25f), MathF.Sin(a) * Rf(r, 0.1f, 0.3f)));
        }
        W3Many(grp, new SphereMesh { Radius = 0.03f, Height = 0.06f, RadialSegments = 10, Rings = 6 }, W3M(Hx("#ff1a2a"), 0.3f, 0, Hx("#ff1020"), 3f),
            apples.Select(p => new Transform3D(Basis.Identity, p)).ToList(), false);
        W3Particles(2, new Color(0.7f, 0.5f, 1f, 0.8f), 70, 5f, 0.06f, 0.025f, -0.9f, -0.3f);
        W3Light(Hx("#ff2a4a"), 2.0f, c + new Vector3(0, W3Floor + 0.55f, 0), 2.5f);
        W3Light(Hx("#6a3aff"), 1.0f, new Vector3(0, -0.6f, 0.6f), 6);
    }

    void WSanctB(Random r)   // graveyard
    {
        var g = new GroundSpec(GroundKind.Hills, W3Floor, 0.3f, 0.6f, 109, Hx("#14121a"), Hx("#1e1a24"), Hx("#2a2430"), Hx("#18141c"), Grass: 0.3f);
        W3Ground(g);
        var grp = W3Group(new Vector3(0, W3Floor, 0));
        var stone = W3M(Hx("#5a5864"), 0.9f); var stone2 = W3M(Hx("#44424c"), 0.9f);
        foreach (var p in W3Points(r, 46, 0.4f, (x, z) => z > -1.2f))
        {
            float y = GroundH(g, p.X, p.Y) - W3Floor;
            var at = new Vector3(p.X, y, p.Y);
            var tilt = new Vector3(Rf(r, -12, 12), Rf(r, -15, 15), Rf(r, -12, 12));
            if (r.NextDouble() < 0.3)
            {
                var cr = WPivot(grp, at); cr.RotationDegrees = tilt; cr.Scale = Vector3.One * 1.7f;
                W3Prop(cr, new BoxMesh { Size = new Vector3(0.02f, 0.18f, 0.02f) }, stone, new Vector3(0, 0.09f, 0));
                W3Prop(cr, new BoxMesh { Size = new Vector3(0.1f, 0.02f, 0.02f) }, stone, new Vector3(0, 0.13f, 0));
            }
            else
            {
                var ts = WPivot(grp, at); ts.RotationDegrees = tilt;
                ts.Scale = Vector3.One * 1.7f;
                W3Prop(ts, new BoxMesh { Size = new Vector3(0.1f, 0.11f, 0.025f) }, stone2, new Vector3(0, 0.055f, 0));
                W3Prop(ts, new CylinderMesh { TopRadius = 0.05f, BottomRadius = 0.05f, Height = 0.025f, RadialSegments = 12 }, stone2, new Vector3(0, 0.11f, 0), new Vector3(90, 0, 0));
            }
        }
        var cc = new Vector3(0.3f, GroundH(g, 0.3f, -1.6f) - W3Floor, -1.6f);
        W3Prop(grp, new BoxMesh { Size = new Vector3(0.7f, 0.4f, 0.45f) }, stone, cc + new Vector3(0, 0.2f, 0));
        W3Prop(grp, new PrismMesh { Size = new Vector3(0.8f, 0.22f, 0.5f) }, stone2, cc + new Vector3(0, 0.51f, 0));
        W3Prop(grp, new BoxMesh { Size = new Vector3(0.16f, 0.26f, 0.02f) }, W3M(Hx("#060408"), 1f), cc + new Vector3(0, 0.13f, 0.23f));
        W3Prop(grp, new BoxMesh { Size = new Vector3(0.02f, 0.14f, 0.02f) }, stone, cc + new Vector3(0, 0.69f, 0));
        W3Prop(grp, new BoxMesh { Size = new Vector3(0.08f, 0.02f, 0.02f) }, stone, cc + new Vector3(0, 0.72f, 0));
        W3Trees(g, r, 14, 2, Hx("#1a1620"), Hx("#1a1620"), 2.0f, (x, z) => MathF.Abs(x) > 2.0f);
        W3Particles(2, new Color(0.6f, 1f, 0.95f, 0.8f), 30, 6f, 0.1f, 0.05f, -0.95f, -0.5f);
        W3Mist(-1.0f, Hx("#7a8aa0"), Hx("#14161e"), 0.48f, 0.55f, 0.6f, 0.5f);
        W3Light(Hx("#8a6aff"), 1.2f, new Vector3(-1.5f, -0.3f, -1.0f), 5);
        W3Light(Hx("#ff3a6a"), 0.8f, new Vector3(1.5f, -0.4f, 0.8f), 4);
    }

    void WSanctC(Random r)   // dark cathedral, crimson glass light
    {
        w3NoRamp = true;   // things stand or float low over the floor layer
        var g = new GroundSpec(GroundKind.Flat, W3Floor + 0.08f, 0.2f, 1.2f, 113, Hx("#16121a"), Hx("#1c161e"), Hx("#221a24"), Hx("#100c12"));
        W3Ground(g);
        float gy = GroundH(g, 0, 0) - W3Floor;
        W3Layer(gy + W3Floor + 0.012f, @"  vec2 q = vec2(p.x, p.y + 0.4);
  float win = 0.0;
  for (int k = -2; k <= 2; k++) {
    vec2 c = vec2(float(k) * 0.65, 0.0);
    vec2 d = (q - c) * vec2(2.6, 0.6);
    float rr = length(d);
    float pane = step(rr, 0.55) * (0.6 + 0.4 * step(0.5, fract(atan(d.y, d.x) * 1.9 + rr * 3.0)));
    win += pane;
  }
  vec3 h = mix(vec3(0.8, 0.05, 0.12), vec3(0.5, 0.1, 0.6), step(0.5, fract(q.x * 1.5)));
  ALBEDO = h * 1.2;
  ALPHA = clamp(win, 0.0, 1.0) * 0.3 * (0.8 + 0.2 * sin(TIME * 0.7));", true);
        var grp = W3Group(new Vector3(0, W3Floor, 0));
        var stone = W3M(Hx("#2e2834"), 0.85f);
        float ph = W3Top - W3Floor - gy - 0.02f;
        foreach (var s in new[] { -1, 1 })
        {
            for (int i = 0; i < 6; i++)
            {
                float z = -2.0f + i * 0.78f;
                W3Prop(grp, new CylinderMesh { TopRadius = 0.07f, BottomRadius = 0.09f, Height = ph, RadialSegments = 12 }, stone, new Vector3(s * 1.0f, gy + ph / 2, z));
                if (i < 5) WArch(grp, new Vector3(s * 1.0f, gy + ph - 0.4f, z + 0.39f), 0.39f, 0.03f, stone, 90, 8);
                W3Prop(grp, new CylinderMesh { TopRadius = 0.06f, BottomRadius = 0.08f, Height = ph * 0.8f, RadialSegments = 10 }, stone, new Vector3(s * 2.2f, gy + ph * 0.4f, z));
            }
        }
        var alt = new Vector3(0, gy, -1.9f);
        W3Prop(grp, new BoxMesh { Size = new Vector3(0.6f, 0.2f, 0.3f) }, stone, alt + new Vector3(0, 0.1f, 0));
        var candle = W3M(Hx("#ffd890"), 0.3f, 0, Hx("#ffb040"), 4f);
        for (int i = 0; i < 7; i++)
            W3Prop(grp, new SphereMesh { Radius = 0.012f, Height = 0.03f }, candle, alt + new Vector3(-0.24f + i * 0.08f, 0.24f, 0), null, null, false);
        W3Light(Hx("#ffb040"), 1.2f, alt + new Vector3(0, W3Floor + 0.35f, 0.2f), 1.8f);
        W3Light(Hx("#ff1a3a"), 1.6f, new Vector3(0, -0.4f, -0.4f), 5);
        W3Particles(2, new Color(1f, 0.6f, 0.6f, 0.5f), 60, 6f, 0.04f, 0.02f, -0.95f, -0.3f);
    }

    void WWebB(Random r)   // webs between dead trees, a giant spider
    {
        var g = new GroundSpec(GroundKind.Hills, W3Floor, 0.3f, 0.6f, 127, Hx("#141218"), Hx("#1e1a22"), Hx("#28222c"), Hx("#18141a"));
        W3Ground(g);
        W3Trees(g, r, 28, 2, Hx("#2a2428"), Hx("#2a2428"), 2.2f);
        var grp = W3Group(new Vector3(0, W3Floor, 0));
        var web = WWebMat(Hx("#dcdce8"), 0.75f);
        foreach (var p in W3Points(r, 8, 0.8f))
        {
            float y = GroundH(g, p.X, p.Y) - W3Floor;
            float s = Rf(r, 0.5f, 0.8f);
            W3Prop(grp, new QuadMesh { Size = new Vector2(s, s) }, web, new Vector3(p.X, y + s * 0.6f, p.Y), new Vector3(Rf(r, -15, 15), Rf(r, -60, 60), 0), null, false);
        }
        var big = new Vector3(0, 0.5f, -0.4f);
        W3Prop(grp, new QuadMesh { Size = new Vector2(1.3f, 1.3f) }, web, big + new Vector3(0, 0, -0.02f), new Vector3(-55, 0, 0), null, false);
        var body = W3M(Hx("#1a1014"), 0.5f, 0.2f); var mark = W3M(Hx("#ff2a3a"), 0.4f, 0, Hx("#ff1020"), 2f);
        var sp = WPivot(grp, big); sp.RotationDegrees = new Vector3(-55, 0, 0);
        W3Prop(sp, new SphereMesh { Radius = 0.12f, Height = 0.24f }, body, new Vector3(0, -0.06f, 0.04f), null, new Vector3(1, 1.2f, 0.8f));
        W3Prop(sp, new SphereMesh { Radius = 0.07f, Height = 0.14f }, body, new Vector3(0, 0.12f, 0.04f));
        W3Prop(sp, new SphereMesh { Radius = 0.03f, Height = 0.02f }, mark, new Vector3(0, -0.06f, 0.13f), null, null, false);
        WEyes(sp, new[] { new Vector3(-0.02f, 0.15f, 0.1f), new Vector3(-0.03f, 0.12f, 0.1f) }, W3M(Hx("#ff3040"), 0.3f, 0, Hx("#ff2030"), 4f), 0.008f, 0.04f);
        for (int i = 0; i < 4; i++) foreach (var s in new[] { -1, 1 })
            {
                float a = 0.6f - i * 0.45f;
                var k1 = new Vector3(s * 0.2f, 0.05f + MathF.Sin(a) * 0.16f, 0.12f);
                var k2 = new Vector3(s * 0.36f, 0.05f + MathF.Sin(a) * 0.32f, 0.02f);
                WRod(sp, new Vector3(s * 0.04f, 0.08f, 0.04f), k1, 0.012f, body, true, 5);
                WRod(sp, k1, k2, 0.008f, body, true, 5);
            }
        var sacs = new List<Transform3D>();
        foreach (var p in W3Points(r, 30, 0.6f))
            sacs.Add(new Transform3D(Basis.Identity.Scaled(new Vector3(1, 1.3f, 1) * Rf(r, 0.025f, 0.05f)), new Vector3(p.X, GroundH(g, p.X, p.Y) - W3Floor + 0.03f, p.Y)));
        W3Many(grp, new SphereMesh { Radius = 1, Height = 2, RadialSegments = 8, Rings = 5 }, W3M(Hx("#e8e4d8"), 0.6f, 0, Hx("#c8c0a0"), 0.2f), sacs);
        W3Mist(-0.95f, Hx("#6a6080"), Hx("#14101a"), 0.5f, 0.5f, 0.6f, 0.5f);
        W3Light(Hx("#c0b0ff"), 1.4f, new Vector3(0, -0.3f, 0.3f), 6);
    }

    void WWebC(Random r)   // spider cave, cocoons, green glow
    {
        var g = new GroundSpec(GroundKind.Crater, W3Floor, 0.85f, 0.7f, 131, Hx("#0e1210"), Hx("#161c18"), Hx("#20281e"), Hx("#121612"), Radius: 2.0f);
        W3Ground(g);
        var grp = W3Group(new Vector3(0, W3Floor, 0));
        var rock = W3M(Hx("#2a2e2a"), 0.9f);
        var mites = new List<Transform3D>();
        foreach (var p in W3Points(r, 60, 0.4f))
        {
            float y = GroundH(g, p.X, p.Y) - W3Floor, h = Rf(r, 0.1f, 0.4f);
            if (y + h > W3Top - W3Floor - 0.02f) continue;
            mites.Add(new Transform3D(Basis.Identity.Scaled(new Vector3(1, h, 1) * 1), new Vector3(p.X, y + h / 2, p.Y)));
        }
        W3Many(grp, new CylinderMesh { TopRadius = 0, BottomRadius = 0.06f, Height = 1, RadialSegments = 7, Rings = 1 }, rock, mites);
        var silk = W3M(Hx("#e0e0d0"), 0.6f); var thread = W3M(Hx("#d8d8e0"), 0.5f);
        foreach (var p in W3Points(r, 14, 0.8f, (x, z) => MathF.Abs(x) < 2.0f && MathF.Abs(z) < 1.2f))
        {
            float top = 1.06f, y = Rf(r, 0.35f, 0.7f);
            var cp = WPivot(grp, new Vector3(p.X, top, p.Y));
            WRod(cp, Vector3.Zero, new Vector3(0, y - top + 0.08f, 0), 0.002f, thread, false, 3);
            W3Prop(cp, new CapsuleMesh { Radius = 0.04f, Height = 0.16f }, silk, new Vector3(0, y - top, 0));
            WSwing(cp, "rotation:z", -0.06f, 0.06f, Rf(r, 3f, 5f));
        }
        var glow = W3M(Hx("#5aff8a"), 0.3f, 0, Hx("#3aff6a"), 3f);
        foreach (var p in W3Points(r, 7, 1.0f, (x, z) => MathF.Abs(x) < 2.0f && MathF.Abs(z) < 1.1f))
        {
            W3Prop(grp, new CylinderMesh { TopRadius = 0.16f, BottomRadius = 0.16f, Height = 0.01f, RadialSegments = 16 }, glow, new Vector3(p.X, GroundH(g, p.X, p.Y) - W3Floor + 0.005f, p.Y), null, null, false);
            W3Light(Hx("#3aff6a"), 1.0f, new Vector3(p.X, GroundH(g, p.X, p.Y) + 0.15f, p.Y), 1.4f);
        }
        W3Layer(-0.15f, @"  vec2 q = p - vec2(-0.3, 0.2);
  float rr = length(q), a = atan(q.y, q.x);
  float sp = smoothstep(0.012, 0.0, abs(sin(a * 7.0)) * rr);
  float rg = smoothstep(0.012, 0.0, abs(fract(rr * 2.0 + sin(a * 7.0) * 0.05) - 0.5) * 0.5);
  ALBEDO = vec3(0.8, 0.85, 0.8);
  ALPHA = clamp(sp + rg, 0.0, 1.0) * smoothstep(3.2, 1.2, rr) * 0.35;");
        W3Mist(-0.95f, Hx("#4a8a5a"), Hx("#060c08"), 0.52f, 0.5f, 0.6f, 0.5f, 0.15f);
        W3Particles(2, new Color(0.5f, 1f, 0.6f, 0.7f), 50, 5f, 0.05f, 0.02f, -0.9f, -0.3f);
    }

    void WVenomB(Random r)   // night mangrove, glowing mushrooms
    {
        var g = new GroundSpec(GroundKind.Hills, W3Floor, 0.32f, 0.65f, 137, Hx("#14121a"), Hx("#1c1a22"), Hx("#26242a"), Hx("#18161c"));
        W3Ground(g);
        W3Water(W3Floor + 0.18f, 0.03f, Hx("#08060e"), Hx("#2a1a3a"), Hx("#3a2a5a"), Hx("#6a5a8a"), 0, 1.2f, Hx("#c080ff"));
        var grp = W3Group(new Vector3(0, W3Floor, 0));
        var bark = W3M(Hx("#2a2228"), 0.9f); var crown = W3M(Hx("#1a2a1e"), 0.85f);
        foreach (var p in W3Points(r, 16, 0.6f))
        {
            float wy = 0.18f;
            var top = new Vector3(p.X, wy + Rf(r, 0.25f, 0.4f), p.Y);
            for (int k = 0; k < 6; k++)
            {
                float a = k / 6f * Mathf.Tau + Rf(r, 0, 0.5f);
                var foot = new Vector3(p.X + MathF.Cos(a) * 0.22f, GroundH(g, p.X + MathF.Cos(a) * 0.22f, p.Y + MathF.Sin(a) * 0.22f) - W3Floor, p.Y + MathF.Sin(a) * 0.22f);
                var knee = new Vector3(p.X + MathF.Cos(a) * 0.14f, wy + 0.12f, p.Y + MathF.Sin(a) * 0.14f);
                WRod(grp, top - new Vector3(0, 0.1f, 0), knee, 0.012f, bark, true, 5);
                WRod(grp, knee, foot, 0.01f, bark, true, 5);
            }
            WRod(grp, top - new Vector3(0, 0.1f, 0), top + new Vector3(0, 0.12f, 0), 0.022f, bark);
            for (int k = 0; k < 4; k++)
                W3Prop(grp, new SphereMesh { Radius = 0.12f, Height = 0.14f, RadialSegments = 10, Rings = 5 }, crown, top + new Vector3(Rf(r, -0.12f, 0.12f), 0.14f + Rf(r, 0, 0.06f), Rf(r, -0.12f, 0.12f)));
        }
        foreach (var hex in new[] { "#c04aff", "#5aff4a" })
        {
            var caps = new List<Transform3D>();
            foreach (var p in W3Points(r, 60, 0.3f, (x, z) => GroundH(g, x, z) > W3Floor + 0.18f))
                caps.Add(new Transform3D(Basis.Identity.Scaled(Vector3.One * Rf(r, 0.6f, 1.6f)), new Vector3(p.X, GroundH(g, p.X, p.Y) - W3Floor + 0.02f, p.Y)));
            W3Many(grp, new SphereMesh { Radius = 0.025f, Height = 0.025f, IsHemisphere = true, RadialSegments = 10, Rings = 3 }, W3M(Hx(hex), 0.3f, 0, Hx(hex), 3f), caps, false);
        }
        W3Particles(2, new Color(0.8f, 0.4f, 1f, 0.8f), 70, 5f, 0.07f, 0.025f, -0.95f, -0.5f);
        W3Mist(-0.9f, Hx("#8a5aba"), Hx("#14081e"), 0.5f, 0.55f, 0.6f, 0.6f, 0.15f);
        W3Light(Hx("#a050ff"), 1.6f, new Vector3(0, -0.7f, 0), 6);
    }

    void WVenomC(Random r)   // serpent coils in the swamp
    {
        var g = new GroundSpec(GroundKind.Hills, W3Floor, 0.3f, 0.7f, 139, Hx("#1a1c10"), Hx("#2a2c18"), Hx("#3a3a20"), Hx("#22200e"));
        W3Ground(g);
        float wy = W3Floor + 0.2f;
        W3Water(wy, 0.05f, Hx("#0a1406"), Hx("#3a5a1a"), Hx("#3a4a2a"), Hx("#7a8a5a"), 0, 1.2f, Hx("#c8ff80"));
        var grp = W3Group(new Vector3(0, W3Floor, 0));
        var scale = Shade("shader_type spatial;\n" + W3Noise + @"
varying vec3 lp;
void vertex() { lp = VERTEX; }
void fragment() {
  vec2 q = vec2(atan(lp.z, lp.x) * 6.0, lp.y * 30.0);
  float s = smoothstep(0.1, 0.0, abs(fract(q.x + 0.5 * floor(q.y)) - 0.5) - 0.38);
  ALBEDO = mix(vec3(0.05, 0.14, 0.04), vec3(0.2, 0.3, 0.08), w3n(q * 0.5)) * (0.75 + 0.35 * s);
  ROUGHNESS = 0.4; METALLIC = 0.2;
}");
        float y = 0.2f;
        for (int i = 0; i < 4; i++)
        {
            float x = -2.3f + i * 1.0f, rad = 0.32f - i * 0.03f;
            var coil = W3Prop(grp, new TorusMesh { InnerRadius = rad - 0.08f, OuterRadius = rad + 0.08f, Rings = 32, RingSegments = 12 }, scale, new Vector3(x, y, -0.6f + i * 0.2f), new Vector3(90, 20 - i * 8, 0));
        }
        var head = WPivot(grp, new Vector3(1.75f, 0.2f, 0.25f));
        WRod(head, Vector3.Zero, new Vector3(0.05f, 0.5f, 0.08f), 0.08f, scale, true, 12, 0.065f);
        var hh = WPivot(head, new Vector3(0.05f, 0.55f, 0.08f));
        hh.RotationDegrees = new Vector3(0, -30, 0);
        W3Prop(hh, new SphereMesh { Radius = 0.09f, Height = 0.12f, RadialSegments = 16, Rings = 8 }, scale, new Vector3(0, 0, 0.06f), null, new Vector3(1, 0.8f, 1.6f));
        W3Prop(hh, new BoxMesh { Size = new Vector3(0.1f, 0.025f, 0.16f) }, W3M(Hx("#3a0a0a"), 0.6f), new Vector3(0, -0.045f, 0.1f), new Vector3(18, 0, 0));
        WEyes(hh, new[] { new Vector3(-0.045f, 0.03f, 0.11f) }, W3M(Hx("#ffe040"), 0.3f, 0, Hx("#ffd020"), 4f), 0.014f, 0.09f);
        WSwing(head, "rotation:z", -0.08f, 0.08f, 4f);
        W3Trees(g, r, 22, 2, Hx("#3a3428"), Hx("#3a3428"), 1.4f, (x, z) => z < -1.0f || MathF.Abs(x) > 2.7f);
        W3Particles(3, new Color(0.6f, 1f, 0.3f, 0.8f), 80, 2.5f, 0.12f, 0.04f, wy + 0.01f, wy + 0.12f);
        W3Mist(-0.88f, Hx("#8aa060"), Hx("#2a3418"), 0.5f, 0.6f, 0.6f, 0.7f, 0.15f);
        W3Light(Hx("#8aff3a"), 1.3f, new Vector3(0, -0.5f, 0), 6);
    }

    void WAdvB(Random r)   // great dark crystal, rainbow aurora
    {
        var g = new GroundSpec(GroundKind.Flat, W3Floor + 0.1f, 0.3f, 0.6f, 149, Hx("#08060e"), Hx("#0e0a16"), Hx("#16101e"), Hx("#0a0810"));
        W3Ground(g);
        var grp = W3Group(new Vector3(0, W3Floor, 0));
        float gy = GroundH(g, 0, -0.5f) - W3Floor;
        W3Crystal(grp, new Vector3(0, gy, -0.5f), Hx("#3a1a5a"), W3Top - W3Floor - gy - 0.04f, 0.22f, null, 0.8f);
        for (int i = 0; i < 10; i++)
        {
            float a = i / 10f * Mathf.Tau;
            W3Crystal(grp, new Vector3(MathF.Cos(a) * 0.35f, gy - 0.02f, -0.5f + MathF.Sin(a) * 0.25f), Hx("#2a1240"), Rf(r, 0.2f, 0.5f), Rf(r, 0.05f, 0.1f), new Vector3(MathF.Sin(a) * 30, 0, -MathF.Cos(a) * 30), 0.8f);
        }
        var aur = Shade(@"shader_type spatial;
render_mode unshaded, blend_add, fog_disabled, cull_disabled, depth_draw_never;
uniform float ph = 0.0;
void fragment() {
  float x = UV.x * 3.0 + ph;
  vec3 h = clamp(abs(fract(x * 0.3 + TIME * 0.05 + vec3(0.0, 0.667, 0.333)) * 6.0 - 3.0) - 1.0, 0.0, 1.0);
  float fold = 0.5 + 0.5 * sin(UV.x * 18.0 + TIME * 1.2 + ph * 3.0);
  float v = smoothstep(1.0, 0.4, UV.y) * smoothstep(0.0, 0.3, UV.y);
  ALBEDO = h * v * (0.35 + 0.5 * fold) * 0.6 * smoothstep(0.0, 0.1, UV.x) * smoothstep(1.0, 0.9, UV.x);
}");
        for (int i = 0; i < 5; i++)
        {
            var m = (ShaderMaterial)aur.Duplicate(); m.SetShaderParameter("ph", i * 1.3f);
            W3Prop(grp, new QuadMesh { Size = new Vector2(2.6f, 0.6f) }, m, new Vector3(-2.2f + i * 1.1f, 0.72f, -1.6f + MathF.Sin(i) * 0.3f), new Vector3(0, -20 + i * 10, 0), null, false);
        }
        W3Mist(-0.95f, Hx("#4a2a6a"), Hx("#0a0614"), 0.55f, 0.5f, 0.6f, 0.8f);
        W3Particles(2, new Color(1, 1, 1, 0.8f), 60, 4f, 0.08f, 0.025f, -0.9f, -0.3f);
        W3Light(Hx("#8a4aff"), 1.6f, new Vector3(0, -0.4f, -0.4f), 5);
    }

    void WAdvC(Random r)   // seven pillars, floating gems, black mirror
    {
        W3Layer(WStage + 0.01f, @"  vec2 q = p * vec2(1.0, 1.4);
  float rr = length(q), a = atan(q.y, q.x);
  vec3 h = clamp(abs(fract(a / 6.2832 + TIME * 0.02 + vec3(0.0, 0.667, 0.333)) * 6.0 - 3.0) - 1.0, 0.0, 1.0);
  float ring = smoothstep(0.03, 0.0, abs(rr - 1.55)) + smoothstep(0.02, 0.0, abs(rr - 1.4)) * 0.5;
  float refl = pow(w3fbm(p * 1.2 + TIME * 0.02), 3.0) * 0.03;
  ALBEDO = vec3(0.02, 0.015, 0.03) + vec3(refl) + h * ring * 1.3;
  ALPHA = 1.0;");
        var grp = W3Group(new Vector3(0, WStage, 0));
        var stone = W3M(Hx("#1a1620"), 0.3f, 0.3f);
        string[] cols = { "#ff3a3a", "#ff9a2a", "#ffe83a", "#3aff6a", "#3ac8ff", "#4a5aff", "#c04aff" };
        for (int i = 0; i < 7; i++)
        {
            float a = Mathf.Pi * (1.1f + 0.8f * i / 6f);
            var at = new Vector3(MathF.Cos(a) * 1.55f, 0, -MathF.Sin(a) * 1.55f / 1.4f - 0.1f);
            W3Prop(grp, new CylinderMesh { TopRadius = 0.07f, BottomRadius = 0.09f, Height = 0.22f, RadialSegments = 8 }, stone, at + new Vector3(0, 0.11f, 0));
            var gem = WPivot(grp, at + new Vector3(0, 0.34f, 0));
            var m = W3M(Hx(cols[i]) * 0.7f, 0.1f, 0.2f, Hx(cols[i]), 2.5f);
            W3Prop(gem, new CylinderMesh { TopRadius = 0, BottomRadius = 0.06f, Height = 0.09f, RadialSegments = 4 }, m, new Vector3(0, 0.045f, 0), null, null, false);
            W3Prop(gem, new CylinderMesh { TopRadius = 0.06f, BottomRadius = 0, Height = 0.09f, RadialSegments = 4 }, m, new Vector3(0, -0.045f, 0), null, null, false);
            WSpin(gem, "y", 4f + i * 0.3f);
            WBob(gem, 0.04f, 3f + i * 0.2f);
            W3Light(Hx(cols[i]), 0.8f, at + new Vector3(0, WStage + 0.35f, 0), 1.2f);
        }
        W3Particles(2, new Color(1, 1, 1, 0.7f), 60, 4f, 0.06f, 0.02f, -0.55f, -0.2f);
    }

    // ---------------------------------------------------------------- light & sky

    void WSkyB(Random r)   // the golden gates
    {
        WCloudFloor(Hx("#8ab0e8"), Hx("#fff2d8"), Hx("#ffffff"), Hx("#d8c8a8"));
        var grp = W3Group(new Vector3(0, W3Floor, 0));
        var white = W3M(Hx("#f4f0e4"), 0.6f); var gold = W3M(Hx("#e8c070"), 0.3f, 0.8f, Hx("#ffcc60"), 0.5f);
        for (int s = 0; s < 9; s++)
            W3Prop(grp, new BoxMesh { Size = new Vector3(1.1f - s * 0.04f, 0.04f, 0.18f) }, white, new Vector3(0, 0.36f + s * 0.045f, 1.4f - s * 0.17f));
        var gate = new Vector3(0, 0.75f, -0.25f);
        foreach (var s in new[] { -1, 1 })
        {
            W3Prop(grp, new CylinderMesh { TopRadius = 0.06f, BottomRadius = 0.07f, Height = 0.5f, RadialSegments = 12 }, white, gate + new Vector3(s * 0.45f, 0.0f, 0));
            W3Prop(grp, new BoxMesh { Size = new Vector3(0.18f, 0.04f, 0.18f) }, gold, gate + new Vector3(s * 0.45f, 0.26f, 0));
            W3Prop(grp, new BoxMesh { Size = new Vector3(0.18f, 0.04f, 0.18f) }, gold, gate + new Vector3(s * 0.45f, -0.25f, 0));
        }
        WArch(grp, gate + new Vector3(0, 0.26f, 0), 0.45f, 0.03f, gold, 0, 12);
        for (int i = 0; i < 9; i++)
        {
            float x = -0.36f + i * 0.09f;
            float h = 0.48f + 0.12f * MathF.Cos(x * 3f);
            WRod(grp, gate + new Vector3(x, -0.23f, 0), gate + new Vector3(x, -0.23f + h, 0), 0.006f, gold, false, 5);
        }
        W3Prop(grp, new BoxMesh { Size = new Vector3(1.1f, 0.06f, 0.4f) }, white, gate + new Vector3(0, -0.28f, 0.05f));
        var ray = WGlowMat(Hx("#fff0c0"), 0.5f, true);
        for (int i = 0; i < 9; i++)
            W3Prop(grp, new QuadMesh { Size = new Vector2(0.18f, 1.1f) }, ray, gate + new Vector3(0, 0.1f, -0.3f), new Vector3(0, 0, -60 + i * 15), null, false);
        W3Particles(2, new Color(1f, 0.9f, 0.6f, 0.9f), 80, 5f, 0.06f, 0.03f, -0.6f, -0.15f);
        W3Light(Hx("#ffe0a0"), 2.0f, new Vector3(0, -0.2f, -0.5f), 5);
    }

    void WSkyC(Random r)   // sky archipelago
    {
        WCloudFloor(Hx("#6a9ad8"), Hx("#e8f0ff"), Hx("#ffffff"), Hx("#b0bcd0"));
        var grp = W3Group(new Vector3(0, W3Floor, 0));
        var rock = W3M(Hx("#7a6a5a"), 0.9f); var grass = W3M(Hx("#6aa84a"), 0.85f); var stone = W3M(Hx("#f0e8d8"), 0.7f); var roof = W3M(Hx("#3a7ab8"), 0.6f);
        var isl = new[] { (new Vector3(-1.9f, 0.62f, -0.9f), 0.55f), (new Vector3(0.2f, 0.75f, -1.2f), 0.7f), (new Vector3(2.1f, 0.55f, -0.5f), 0.45f), (new Vector3(-0.9f, 0.5f, 0.6f), 0.4f), (new Vector3(1.3f, 0.45f, 0.9f), 0.35f) };
        var fall = WFallMat(Hx("#b8e0f0"));
        for (int i = 0; i < isl.Length; i++)
        {
            var (c, s) = isl[i];
            W3Prop(grp, new CylinderMesh { TopRadius = s, BottomRadius = 0.04f, Height = s * 0.9f, RadialSegments = 10, Rings = 3 }, rock, c - new Vector3(0, s * 0.45f, 0));
            W3Prop(grp, new CylinderMesh { TopRadius = s * 1.02f, BottomRadius = s, Height = 0.04f, RadialSegments = 12 }, grass, c + new Vector3(0, 0.02f, 0));
            float th = MathF.Min(0.12f + s * 0.25f, W3Top - W3Floor - c.Y - 0.12f);
            W3Prop(grp, new CylinderMesh { TopRadius = 0.06f, BottomRadius = 0.07f, Height = th, RadialSegments = 10 }, stone, c + new Vector3(0, 0.04f + th / 2, 0));
            W3Prop(grp, new CylinderMesh { TopRadius = 0, BottomRadius = 0.09f, Height = 0.08f, RadialSegments = 10 }, roof, c + new Vector3(0, 0.08f + th, 0));
            if (i < 3) W3Prop(grp, new QuadMesh { Size = new Vector2(0.14f, 0.5f) }, fall, c + new Vector3(s * 0.4f, -0.25f, s * 0.75f), new Vector3(0, 0, 0), null, false);
            for (int k = 0; k < 4; k++)
            {
                var tp = c + new Vector3(Rf(r, -s, s) * 0.6f, 0.04f, Rf(r, -s, s) * 0.6f);
                W3Prop(grp, new SphereMesh { Radius = 0.05f, Height = 0.08f }, W3M(Hx("#3a8a2a"), 0.8f), tp + new Vector3(0, 0.05f, 0));
            }
        }
        var plank = W3M(Hx("#8a6a4a"), 0.85f);
        foreach (var (a, b) in new[] { (0, 1), (1, 2), (0, 3), (3, 4), (2, 4) })
            WRod(grp, isl[a].Item1 + new Vector3(0, 0.03f, 0), isl[b].Item1 + new Vector3(0, 0.03f, 0), 0.012f, plank, true, 4);
        W3Particles(2, new Color(1, 1, 1, 0.7f), 60, 6f, 0.08f, 0.03f, -0.8f, -0.2f);
        W3Light(Hx("#fff0d0"), 1.6f, new Vector3(0, -0.1f, 0), 7);
    }

    void WChorusB(Random r)   // cathedral of light, rose window
    {
        var g = new GroundSpec(GroundKind.Flat, W3Floor + 0.1f, 0.2f, 1.0f, 151, Hx("#8a8680"), Hx("#a09c94"), Hx("#b0aca4"), Hx("#706c66"));
        W3Ground(g);
        var grp = W3Group(new Vector3(0, W3Floor, 0));
        float gy = GroundH(g, 0, 0) - W3Floor;
        var white = W3M(Hx("#f4f2ec"), 0.5f); var gold = W3M(Hx("#e8c070"), 0.3f, 0.8f);
        float ph = W3Top - W3Floor - gy - 0.18f;
        foreach (var s in new[] { -1, 1 })
            for (int i = 0; i < 6; i++)
            {
                float z = -1.9f + i * 0.72f;
                W3Prop(grp, new CylinderMesh { TopRadius = 0.06f, BottomRadius = 0.07f, Height = ph, RadialSegments = 14 }, white, new Vector3(s * 1.2f, gy + ph / 2, z));
                W3Prop(grp, new BoxMesh { Size = new Vector3(0.16f, 0.04f, 0.16f) }, gold, new Vector3(s * 1.2f, gy + ph, z));
                if (i < 5) WArch(grp, new Vector3(s * 1.2f, gy + ph, z + 0.36f), 0.36f, 0.025f, white, 90, 8);
            }
        var rose = Shade(@"shader_type spatial;
render_mode unshaded, cull_disabled;
float h(vec2 p) { return fract(sin(dot(p, vec2(12.9898, 78.233))) * 43758.5453); }
void fragment() {
  vec2 q = (UV - 0.5) * 2.0; float rr = length(q);
  if (rr > 1.0) discard;
  float a = atan(q.y, q.x) / 6.2832 + 0.5;
  float ring = floor(rr * 4.0), seg = floor(a * (6.0 + ring * 6.0));
  vec3 c = 0.5 + 0.5 * cos(6.2832 * (h(vec2(ring, seg)) + vec3(0.0, 0.33, 0.67)));
  float lead = max(smoothstep(0.08, 0.0, abs(fract(rr * 4.0) - 0.5) - 0.42), smoothstep(0.1, 0.0, abs(fract(a * (6.0 + ring * 6.0)) - 0.5) - 0.42));
  ALBEDO = mix(c * (1.4 + 0.2 * sin(TIME + ring)), vec3(0.05), lead);
}");
        W3Prop(grp, new QuadMesh { Size = new Vector2(0.8f, 0.8f) }, rose, new Vector3(0, gy + ph * 0.62f, -2.05f), null, null, false);
        W3Prop(grp, new TorusMesh { InnerRadius = 0.4f, OuterRadius = 0.45f, Rings = 40 }, gold, new Vector3(0, gy + ph * 0.62f, -2.05f), new Vector3(90, 0, 0));
        var ray = WGlowMat(Hx("#ffe8c8"), 0.25f, false);
        for (int i = 0; i < 5; i++)
            W3Prop(grp, new QuadMesh { Size = new Vector2(0.3f, 1.6f) }, ray, new Vector3(-0.5f + i * 0.25f, gy + 0.5f, -1.4f), new Vector3(-50, 0, -10 + i * 5), null, false);
        W3Particles(1, new Color(1, 1, 1, 0.9f), 50, 8f, 0.06f, 0.03f, -0.5f, -0.1f);
        W3Light(Hx("#fff0e0"), 1.0f, new Vector3(0, -0.3f, -1.6f), 5);
        W3Light(Hx("#ffd8f0"), 0.9f, new Vector3(0, -0.4f, 1.0f), 5);
    }

    void WChorusC(Random r)   // rose hedge labyrinth with fountain
    {
        var g = new GroundSpec(GroundKind.Flat, W3Floor + 0.12f, 0.2f, 1.0f, 157, Hx("#d8cca8"), Hx("#e0d4b0"), Hx("#e8dcb8"), Hx("#c0b490"));
        W3Ground(g);
        var grp = W3Group(new Vector3(0, W3Floor, 0));
        float gy = GroundH(g, 0, 0) - W3Floor;
        var hedge = new List<Transform3D>(); var roses = new List<Transform3D>();
        const float cell = 0.4f;
        for (int ix = -8; ix <= 8; ix++)
            for (int iz = -5; iz <= 5; iz++)
            {
                float x = ix * cell, z = iz * cell;
                if (MathF.Abs(x) > OpenHX - 0.25f || MathF.Abs(z) > OpenHZ - 0.25f) continue;
                if (new Vector2(x, z * 1.3f).Length() < 0.75f) continue;
                bool horiz = r.NextDouble() < 0.5;
                if (r.NextDouble() < 0.25) continue;
                var at = new Vector3(x + (horiz ? cell / 2 : 0), gy + 0.07f, z + (horiz ? 0 : cell / 2));
                hedge.Add(new Transform3D(Basis.Identity.Scaled(horiz ? new Vector3(cell + 0.06f, 0.14f, 0.08f) : new Vector3(0.08f, 0.14f, cell + 0.06f)), at));
                for (int k = 0; k < 3; k++) roses.Add(new Transform3D(Basis.Identity.Scaled(Vector3.One * 0.022f), at + new Vector3(horiz ? Rf(r, -0.18f, 0.18f) : Rf(r, -0.04f, 0.04f), Rf(r, 0.02f, 0.075f), horiz ? Rf(r, -0.04f, 0.04f) : Rf(r, -0.18f, 0.18f))));
            }
        W3Many(grp, new BoxMesh { Size = Vector3.One }, W3M(Hx("#2a5a26"), 0.9f), hedge);
        W3Many(grp, new SphereMesh { Radius = 1, Height = 2, RadialSegments = 8, Rings = 5 }, W3M(Hx("#e01a3a"), 0.6f, 0, Hx("#6a0010"), 0.4f), roses, false);
        var white = W3M(Hx("#f4f0e8"), 0.6f);
        W3Prop(grp, new CylinderMesh { TopRadius = 0.4f, BottomRadius = 0.42f, Height = 0.08f, RadialSegments = 24 }, white, new Vector3(0, gy + 0.04f, 0));
        W3Prop(grp, new CylinderMesh { TopRadius = 0.37f, BottomRadius = 0.37f, Height = 0.01f, RadialSegments = 24 }, W3M(Hx("#6ab8e0"), 0.1f, 0.2f, Hx("#4a9ac8"), 0.4f), new Vector3(0, gy + 0.08f, 0));
        W3Prop(grp, new CylinderMesh { TopRadius = 0.03f, BottomRadius = 0.05f, Height = 0.26f, RadialSegments = 10 }, white, new Vector3(0, gy + 0.2f, 0));
        W3Prop(grp, new CylinderMesh { TopRadius = 0.14f, BottomRadius = 0.06f, Height = 0.04f, RadialSegments = 14 }, white, new Vector3(0, gy + 0.34f, 0));
        W3Particles(3, new Color(0.8f, 0.95f, 1f, 0.7f), 50, 1.2f, 0.25f, 0.025f, gy + W3Floor + 0.36f, gy + W3Floor + 0.4f, 0, null, Vector2.Zero, new Vector2(0.04f, 0.04f));
        var halo = WPivot(grp, new Vector3(0, gy + 0.7f, 0));
        W3Prop(halo, new TorusMesh { InnerRadius = 0.18f, OuterRadius = 0.21f, Rings = 32, RingSegments = 8 }, W3M(Hx("#ffe080"), 0.3f, 0.6f, Hx("#ffd060"), 3f), Vector3.Zero, new Vector3(12, 0, 0), null, false);
        WBob(halo, 0.04f, 4f);
        W3Particles(2, new Color(1f, 0.85f, 0.5f, 0.9f), 80, 5f, 0.06f, 0.03f, -0.85f, -0.2f);
        W3Light(Hx("#ffe0a0"), 1.6f, new Vector3(0, gy + W3Floor + 0.6f, 0), 4.5f);
        W3Light(Hx("#fff8f0"), 0.9f, new Vector3(0, -0.2f, 1.2f), 6);
    }

    void WSparkB(Random r)   // storm plain, lightning strikes
    {
        var g = new GroundSpec(GroundKind.Flat, W3Floor + 0.1f, 0.35f, 0.7f, 163, Hx("#14141c"), Hx("#1c1c26"), Hx("#262630"), Hx("#101018"), Glow: Hx("#a0c8ff"), GlowAmt: 0.5f, Cracks: 0.6f);
        W3Ground(g);
        var grp = W3Group(new Vector3(0, W3Floor, 0));
        float gy = GroundH(g, 0, 0) - W3Floor;
        var bolt = W3M(Hx("#ffffff"), 0.3f, 0, Hx("#e0ecff"), 8f);
        var scorch = W3M(Hx("#c8e0ff"), 0.3f, 0, Hx("#a0c8ff"), 3f);
        for (int i = 0; i < 6; i++)
        {
            var at = new Vector3(Rf(r, -2.8f, 2.8f), gy, Rf(r, -1.7f, 1.5f));
            var b = WBolt(grp, at + new Vector3(Rf(r, -0.3f, 0.3f), 1.0f, Rf(r, -0.3f, 0.3f)), at, 9, 0.1f, bolt, r, 0.01f);
            W3Prop(b, new CylinderMesh { TopRadius = 0.12f, BottomRadius = 0.12f, Height = 0.005f, RadialSegments = 16 }, scorch, at + new Vector3(0, 0.005f, 0), null, null, false);
            var l = new OmniLight3D { LightColor = Hx("#c8dcff"), LightEnergy = 3f, OmniRange = 2.5f, Position = at + new Vector3(0, 0.3f, 0), ShadowEnabled = false };
            b.AddChild(l);
            WFlicker(b, 0.1f + i * 0.02f, 0.9f + i * 0.45f);
        }
        W3Mist(-0.2f, Hx("#5a5e70"), Hx("#14161e"), 0.38f, 0.8f, 0.45f, 2.5f);
        W3Particles(1, new Color(0.7f, 0.8f, 1f, 0.4f), 300, 0.6f, 3.0f, 0.01f, -0.9f, -0.15f, 10f);
        W3Light(Hx("#8aa0ff"), 0.8f, new Vector3(0, -0.5f, 0.4f), 7);
    }

    void WSparkC(Random r)   // a star of light, prism shards
    {
        W3Layer(WStage + 0.01f, @"  vec2 q = p - vec2(0.0, -0.3);
  float rr = length(q), a = atan(q.y, q.x);
  float burst = pow(abs(cos(a * 8.0 + TIME * 0.2)), 30.0) * exp(-rr * 0.4) + exp(-rr * 0.9);
  ALBEDO = mix(vec3(0.22, 0.16, 0.08), vec3(1.0, 0.95, 0.8), clamp(burst, 0.0, 1.0));
  ALPHA = 1.0;");
        var grp = W3Group(new Vector3(0, WStage, 0));
        var c = new Vector3(0, 0.28f, -0.3f);
        W3Prop(grp, new SphereMesh { Radius = 0.13f, Height = 0.26f }, W3M(Hx("#ffffff"), 0.3f, 0, Hx("#fff8e0"), 6f), c, null, null, false);
        var star = WPivot(grp, c);
        var ray = WGlowMat(Hx("#fff4d0"), 0.6f, true);
        for (int i = 0; i < 12; i++)
        {
            var arm = WPivot(star, Vector3.Zero); arm.RotationDegrees = new Vector3(0, i * 30, 0);
            W3Prop(arm, new QuadMesh { Size = new Vector2(0.14f, i % 2 == 0 ? 1.4f : 0.8f) }, ray, new Vector3(0, 0, -(i % 2 == 0 ? 0.7f : 0.4f)), new Vector3(-90, 0, 0), null, false);
        }
        WSpin(star, "y", 30f);
        string[] cols = { "#ff8a8a", "#ffd08a", "#fff08a", "#8affa0", "#8ad8ff", "#a08aff", "#ff8ae0" };
        for (int i = 0; i < 14; i++)
        {
            float a = i / 14f * Mathf.Tau;
            var sh = WPivot(grp, c + new Vector3(MathF.Cos(a) * Rf(r, 0.7f, 2.3f), Rf(r, -0.1f, 0.18f), MathF.Sin(a) * Rf(r, 0.5f, 1.4f)));
            var m = W3M(new Color(Hx(cols[i % 7]), 0.7f), 0.05f, 0.2f, Hx(cols[i % 7]), 1.4f, true);
            W3Prop(sh, new CylinderMesh { TopRadius = 0, BottomRadius = 0.04f, Height = 0.14f, RadialSegments = 3 }, m, Vector3.Zero, new Vector3(Rf(r, -40, 40), 0, Rf(r, -40, 40)), null, false);
            WSpin(sh, "y", Rf(r, 3f, 7f));
            WBob(sh, 0.03f, Rf(r, 2.5f, 4.5f));
        }
        W3Particles(0, new Color(1f, 0.95f, 0.8f, 1f), 140, 1.4f, 1.0f, 0.02f, -0.55f, -0.25f, 3f, new Vector3(1, 0.2f, 0.4f));
        W3Light(Hx("#fff0d0"), 2.2f, c + new Vector3(0, WStage, 0), 5);
    }

    void WBarrierB(Random r)   // wheel of fortune and a spinning coin
    {
        W3Layer(WStage + 0.01f, @"  vec2 q = p * vec2(1.0, 1.4); float rr = length(q), a = atan(q.y, q.x);
  float spin = a + TIME * 0.15;
  float rings = smoothstep(0.03, 0.0, abs(rr - 1.9)) + smoothstep(0.03, 0.0, abs(rr - 1.5)) + smoothstep(0.02, 0.0, abs(rr - 0.6));
  float spokes = smoothstep(0.03, 0.0, abs(sin(spin * 6.0)) * rr) * step(0.6, rr) * step(rr, 1.5);
  float seg = step(0.5, fract(spin * 12.0 / 6.2832)) * step(1.5, rr) * step(rr, 1.9);
  vec3 c = mix(vec3(0.08, 0.05, 0.12), vec3(0.2, 0.1, 0.26), seg) * step(rr, 1.92) + vec3(0.02, 0.015, 0.03) * step(1.92, rr);
  ALBEDO = mix(c, vec3(1.0, 0.78, 0.3), clamp(rings + spokes, 0.0, 1.0));
  ALPHA = 1.0;");
        var grp = W3Group(new Vector3(0, WStage, 0));
        var gold = W3M(Hx("#e8b84a"), 0.2f, 0.95f, Hx("#a07010"), 0.5f); var dark = W3M(Hx("#2a1a30"), 0.6f);
        W3Prop(grp, new CylinderMesh { TopRadius = 0.18f, BottomRadius = 0.24f, Height = 0.08f, RadialSegments = 20 }, dark, new Vector3(0, 0.04f, 0));
        var coin = WPivot(grp, new Vector3(0, 0.3f, 0));
        W3Prop(coin, new CylinderMesh { TopRadius = 0.2f, BottomRadius = 0.2f, Height = 0.025f, RadialSegments = 40 }, gold, Vector3.Zero, new Vector3(90, 0, 0));
        W3Prop(coin, new TorusMesh { InnerRadius = 0.15f, OuterRadius = 0.17f, Rings = 40, RingSegments = 6 }, W3M(Hx("#ffe08a"), 0.2f, 0.9f), new Vector3(0, 0, 0.014f), new Vector3(90, 0, 0));
        W3Prop(coin, new TorusMesh { InnerRadius = 0.15f, OuterRadius = 0.17f, Rings = 40, RingSegments = 6 }, W3M(Hx("#ffe08a"), 0.2f, 0.9f), new Vector3(0, 0, -0.014f), new Vector3(90, 0, 0));
        WSpin(coin, "y", 2.4f);
        WBob(coin, 0.04f, 3f);
        for (int i = 0; i < 8; i++)
        {
            float a = i / 8f * Mathf.Tau;
            var at = new Vector3(MathF.Cos(a) * 1.7f, 0, MathF.Sin(a) * 1.7f / 1.4f);
            W3Prop(grp, new CylinderMesh { TopRadius = 0.04f, BottomRadius = 0.05f, Height = 0.3f, RadialSegments = 10 }, gold, at + new Vector3(0, 0.15f, 0));
            W3Prop(grp, new SphereMesh { Radius = 0.04f, Height = 0.08f }, W3M(Hx("#fff0b0"), 0.3f, 0, Hx("#ffd860"), 3f), at + new Vector3(0, 0.33f, 0), null, null, false);
        }
        W3Particles(2, new Color(1f, 0.85f, 0.4f, 1f), 80, 4f, 0.08f, 0.025f, -0.55f, -0.2f);
        W3Light(Hx("#ffc860"), 2f, new Vector3(0, -0.2f, 0.2f), 5);
    }

    void WBarrierC(Random r)   // dome of light hexes over a shrine
    {
        var g = new GroundSpec(GroundKind.Plains, W3Floor + 0.25f, 0.4f, 0.5f, 167, Hx("#4a7a3a"), Hx("#5a8a42"), Hx("#7a9a52"), Hx("#4a5a3a"), Grass: 0.8f);
        W3Ground(g);
        var grp = W3Group(new Vector3(0, W3Floor, 0));
        var c = new Vector3(0, GroundH(g, 0, -0.2f) - W3Floor, -0.2f);
        var white = W3M(Hx("#f4f0e8"), 0.6f); var gold = W3M(Hx("#e8c070"), 0.3f, 0.8f, Hx("#ffcc60"), 0.4f);
        W3Prop(grp, new CylinderMesh { TopRadius = 0.32f, BottomRadius = 0.36f, Height = 0.06f, RadialSegments = 24 }, white, c + new Vector3(0, 0.03f, 0));
        for (int i = 0; i < 6; i++)
        {
            float a = i / 6f * Mathf.Tau;
            W3Prop(grp, new CylinderMesh { TopRadius = 0.022f, BottomRadius = 0.026f, Height = 0.22f, RadialSegments = 8 }, white, c + new Vector3(MathF.Cos(a) * 0.25f, 0.17f, MathF.Sin(a) * 0.25f));
        }
        W3Prop(grp, new SphereMesh { Radius = 0.3f, Height = 0.3f, IsHemisphere = true, RadialSegments = 24, Rings = 6 }, gold, c + new Vector3(0, 0.28f, 0));
        var dome = Shade("shader_type spatial;\nrender_mode unshaded, blend_add, fog_disabled, cull_back, depth_draw_never;\n" + @"
varying vec3 lp;
void vertex() { lp = VERTEX; }
void fragment() {
  vec2 q = vec2(UV.x * 48.0, UV.y * 14.0);
  q.x += 0.5 * mod(floor(q.y), 2.0);
  vec2 g = abs(fract(q) - 0.5);
  float line = smoothstep(0.38, 0.5, max(g.x, g.y));
  float wave = smoothstep(0.85, 1.0, sin(lp.y * 7.0 - TIME * 2.0));
  ALBEDO = vec3(1.0, 0.82, 0.4) * (line * 0.18 + wave * line * 0.35) * smoothstep(0.02, 0.25, lp.y);
}");
        W3Prop(grp, new SphereMesh { Radius = 1, Height = 1, IsHemisphere = true, RadialSegments = 48, Rings = 16 }, dome, c, null, new Vector3(2.0f, 0.95f, 1.5f), false);
        W3Particles(2, new Color(1f, 0.85f, 0.4f, 0.9f), 70, 5f, 0.07f, 0.025f, -0.9f, -0.3f);
        W3Light(Hx("#ffd890"), 1.6f, new Vector3(0, -0.4f, -0.2f), 5);
        W3Light(Hx("#fff8e8"), 0.8f, new Vector3(0, -0.2f, 1.2f), 6);
    }

    void WClearB(Random r)   // frozen lake, glass trees, snow
    {
        var g = new GroundSpec(GroundKind.Flat, W3Floor + 0.12f, 0.3f, 0.7f, 173, Hx("#a8c8e8"), Hx("#b8d4f0"), Hx("#d0e4f8"), Hx("#90b0d0"), Cracks: 0.25f);
        W3Ground(g);
        var grp = W3Group(new Vector3(0, W3Floor, 0));
        float gy = GroundH(g, 0, 0) - W3Floor;
        var glass = W3M(new Color(0.8f, 0.9f, 1f, 0.6f), 0.05f, 0.2f, Hx("#a8d0ff"), 0.8f, true);
        var snow = W3M(Hx("#f4f8ff"), 0.8f);
        foreach (var p in W3Points(r, 12, 0.5f, (x, z) => new Vector2(x, z * 1.4f).Length() > 1.0f))
        {
            var at = new Vector3(p.X, gy, p.Y);
            float h = Rf(r, 0.35f, 0.6f);
            WRod(grp, at, at + new Vector3(0, h, 0), 0.02f, glass, false, 6, 0.01f);
            for (int k = 0; k < 6; k++)
            {
                float a = k / 6f * Mathf.Tau + Rf(r, 0, 0.5f), y = h * Rf(r, 0.4f, 0.9f);
                WRod(grp, at + new Vector3(0, y, 0), at + new Vector3(MathF.Cos(a) * 0.15f, y + 0.12f, MathF.Sin(a) * 0.15f), 0.008f, glass, false, 4, 0.002f);
            }
        }
        var drift = new List<Transform3D>();
        foreach (var p in W3Points(r, 50, 0.3f, (x, z) => MathF.Abs(x) > 2.6f || MathF.Abs(z) > 1.6f))
            drift.Add(new Transform3D(Basis.Identity.Scaled(new Vector3(Rf(r, 0.3f, 0.5f), 0.025f, Rf(r, 0.2f, 0.35f))), new Vector3(p.X, gy, p.Y)));
        W3Many(grp, new SphereMesh { Radius = 1, Height = 2, RadialSegments = 10, Rings = 5 }, snow, drift);
        W3Particles(1, new Color(1, 1, 1, 0.9f), 260, 6f, 0.12f, 0.02f, -0.9f, -0.1f);
        W3Light(Hx("#c8e0ff"), 1.6f, new Vector3(0, -0.3f, 0), 7);
    }

    void WClearC(Random r)   // hall of prisms, rainbow beams
    {
        W3Layer(WStage + 0.01f, @"  float g = w3fbm(p * 2.0) * 0.05;
  ALBEDO = vec3(0.32, 0.36, 0.44) - g;
  ALPHA = 1.0;");
        var grp = W3Group(new Vector3(0, WStage, 0));
        var glass = W3M(new Color(0.85f, 0.92f, 1f, 0.45f), 0.02f, 0.3f, Hx("#d0e8ff"), 0.4f, true);
        var pts = W3Points(r, 9, 0.7f).Select(p => new Vector3(p.X, 0, p.Y)).ToList();
        foreach (var at in pts)
            W3Prop(grp, new CylinderMesh { TopRadius = 0.1f, BottomRadius = 0.1f, Height = 0.45f, RadialSegments = 3 }, glass, at + new Vector3(0, 0.225f, 0), new Vector3(0, Rf(r, 0, 120), 0));
        var src = new Vector3(-2.8f, 0.25f, 1.5f);
        W3Prop(grp, new SphereMesh { Radius = 0.08f, Height = 0.16f }, W3M(Hx("#ffffff"), 0.3f, 0, Hx("#ffffff"), 6f), src, null, null, false);
        string[] cols = { "#ff4a4a", "#ff9a3a", "#ffe83a", "#4aff6a", "#3ac8ff", "#6a5aff", "#d04aff" };
        var prev = src;
        foreach (var at in pts.OrderBy(v => v.DistanceTo(src)).Take(5))
        {
            var hit = at + new Vector3(0, 0.25f, 0);
            WRod(grp, prev, hit, 0.012f, W3M(Hx("#ffffff"), 0.3f, 0, Hx("#ffffff"), 4f), false, 6);
            for (int k = 0; k < 7; k++)
            {
                var dir = (hit - prev).Normalized();
                var side = dir.Cross(Vector3.Up).Normalized();
                var end = hit + dir * 0.9f + side * (k - 3) * 0.06f + new Vector3(0, -0.12f, 0);
                WRod(grp, hit, end, 0.006f, W3M(Hx(cols[k]), 0.3f, 0, Hx(cols[k]), 3f), false, 4);
            }
            prev = hit;
        }
        W3Particles(2, new Color(1, 1, 1, 0.7f), 50, 5f, 0.05f, 0.02f, -0.55f, -0.2f);
        W3Light(Hx("#ffffff"), 1.4f, src + new Vector3(0, WStage, 0), 5);
        W3Light(Hx("#c8d8ff"), 0.8f, new Vector3(0, -0.3f, -0.5f), 6);
    }
}
