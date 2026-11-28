using Godot;
using PoC.Engine;

namespace PoC.Game.UI;

/// Field Spell worlds B/C: water, nature, desert & fire (see DuelField.FxLab.WorldAlts.cs).
public partial class DuelField
{
    // ---------------------------------------------------------------- water

    void WUmiB(Random r)   // coral lagoon from above
    {
        var g = new GroundSpec(GroundKind.Hills, -0.85f, 0.4f, 0.7f, 13, Hx("#2a8a8a"), Hx("#6ab0a0"), Hx("#d8d0a8"), Hx("#8a7a5a"));
        W3Ground(g);
        var grp = W3Group(new Vector3(0, W3Floor, 0));
        var blob = new SphereMesh { Radius = 1, Height = 1, IsHemisphere = true, RadialSegments = 12, Rings = 4 };
        foreach (var hex in new[] { "#ff6a7a", "#ff9a4a", "#b04aff", "#ffd24a", "#3ad8c0", "#ff4aa0" })
        {
            var xf = new List<Transform3D>();
            foreach (var p in W3Points(r, 14, 0.35f))
            {
                float y = GroundH(g, p.X, p.Y) - W3Floor, s = Rf(r, 0.05f, 0.11f);
                xf.Add(new Transform3D(new Basis(Vector3.Up, Rf(r, 0, 6)).Scaled(new Vector3(s * 1.3f, s * Rf(r, 0.3f, 0.55f), s)), new Vector3(p.X, y, p.Y)));
            }
            W3Many(grp, blob, W3M(Hx(hex) * 0.8f, 0.85f), xf);
        }
        var branch = W3M(Hx("#ff8a9a"), 0.6f);
        foreach (var p in W3Points(r, 45, 0.4f))
        {
            float y = GroundH(g, p.X, p.Y) - W3Floor;
            for (int k = 0; k < 7; k++)
                W3Prop(grp, new CylinderMesh { TopRadius = 0.004f, BottomRadius = 0.012f, Height = 0.15f, RadialSegments = 5, Rings = 1 }, branch, new Vector3(p.X, y + 0.06f, p.Y), new Vector3(Rf(r, -35, 35), 0, Rf(r, -35, 35)));
        }
        // a sand islet with two palms, breaking the surface
        var isl = new Vector3(2.0f, 0, -1.2f);
        W3Prop(grp, new CylinderMesh { TopRadius = 0.3f, BottomRadius = 0.55f, Height = 0.92f, RadialSegments = 18 }, W3M(Hx("#ecdcae"), 0.9f), isl + new Vector3(0, 0.46f, 0));
        var trunk = W3M(Hx("#7a5a3a"), 0.9f); var leaf = W3M(Hx("#3a8a2a"), 0.8f);
        WPalm(grp, isl + new Vector3(-0.08f, 0.92f, 0.05f), 0.32f, new Vector2(-0.6f, 0.3f), trunk, leaf, r);
        WPalm(grp, isl + new Vector3(0.1f, 0.92f, -0.05f), 0.26f, new Vector2(0.5f, -0.2f), trunk, leaf, r);
        // a shoal circling
        var shoal = WPivot(grp, new Vector3(-0.9f, 0.5f, 0.3f));
        var fish = new List<Transform3D>();
        for (int i = 0; i < 36; i++)
        {
            float a = i / 36f * Mathf.Tau, rr = 0.35f + Rf(r, -0.08f, 0.08f);
            fish.Add(new Transform3D((new Basis(Vector3.Up, -a) * new Basis(Vector3.Right, Mathf.Pi / 2)).Scaled(Vector3.One * 0.6f), new Vector3(MathF.Cos(a) * rr, Rf(r, -0.04f, 0.04f), MathF.Sin(a) * rr)));
        }
        W3Many(shoal, new CapsuleMesh { Radius = 0.012f, Height = 0.06f, RadialSegments = 6, Rings = 2 }, W3M(Hx("#ffe060"), 0.4f, 0.3f, Hx("#ffb020"), 0.4f), fish, false);
        WSpin(shoal, "y", 7f);
        // the water: clear turquoise with caustics and sun glints
        W3Layer(-0.3f, @"  float c = pow(1.0 - abs(w3fbm(p * 2.6 + TIME * 0.15) * 2.0 - 1.0), 7.0);
  float sp = pow(w3n(p * 40.0 + TIME * 2.0), 18.0);
  ALBEDO = mix(vec3(0.0, 0.55, 0.62), vec3(0.7, 1.0, 1.0), c * 0.5 + sp);
  ALPHA = 0.34 + c * 0.12 + sp * 0.5;");
        W3Light(Hx("#fff4dc"), 0.6f, new Vector3(0, -0.2f, 0), 7);
    }

    void WUmiC(Random r)   // sea stacks at sunset
    {
        var g = new GroundSpec(GroundKind.Spikes, W3Floor, 1.05f, 0.42f, 21, Hx("#20181a"), Hx("#33262a"), Hx("#5a4038"), Hx("#3e2e2a"));
        W3Ground(g);
        W3Water(-0.9f, 0.3f, Hx("#0e1430"), Hx("#344a7a"), Hx("#5a3a7a"), Hx("#ffa060"), 0, 1.6f, Hx("#ffc080"));
        var grp = W3Group(new Vector3(0, W3Floor, 0));
        var body = W3M(Hx("#f2f2f2"), 0.6f); var wing = W3M(Hx("#d8d8e0"), 0.6f);
        for (int i = 0; i < 4; i++)
        {
            var piv = WPivot(grp, new Vector3(Rf(r, -1.5f, 1.5f), 0.75f + i * 0.06f, Rf(r, -0.8f, 0.6f)));
            var bird = WPivot(piv, new Vector3(0.4f + i * 0.12f, 0, 0));
            W3Prop(bird, new CapsuleMesh { Radius = 0.012f, Height = 0.06f }, body, Vector3.Zero, new Vector3(90, 0, 0), null, false);
            foreach (var s in new[] { -1, 1 })
            {
                var w = WPivot(bird, Vector3.Zero);
                W3Prop(w, new BoxMesh { Size = new Vector3(0.09f, 0.004f, 0.025f) }, wing, new Vector3(s * 0.045f, 0, 0), null, null, false);
                WSwing(w, "rotation:z", -0.3f * s, 0.35f * s, 0.6f + i * 0.05f);
            }
            WSpin(piv, "y", (i % 2 == 0 ? 1 : -1) * (6f + i));
        }
        W3Particles(3, new Color(1f, 0.95f, 0.9f, 0.6f), 120, 1.6f, 0.25f, 0.03f, -0.82f, -0.7f);
        W3Light(Hx("#ff9a50"), 2.4f, new Vector3(0, -0.35f, -2.0f), 5);
        W3Light(Hx("#8a6aff"), 0.8f, new Vector3(0, -0.4f, 1.6f), 5);
    }

    void WOceanB(Random r)   // sunken domed temple in a kelp forest
    {
        var g = new GroundSpec(GroundKind.Hills, W3Floor, 0.28f, 0.5f, 17, Hx("#2a4a4e"), Hx("#3a5a58"), Hx("#5a7a6a"), Hx("#2a3a3e"));
        W3Ground(g);
        var grp = W3Group(new Vector3(0, W3Floor, 0));
        var stone = W3M(Hx("#9ab0a8"), 0.8f); var dark = W3M(Hx("#5a706c"), 0.9f);
        var rune = W3M(Hx("#40e8ff"), 0.3f, 0, Hx("#30d8ff"), 3f);
        var c = new Vector3(0, GroundH(g, 0, -0.4f) - W3Floor, -0.4f);
        for (int s = 0; s < 3; s++) W3Prop(grp, new CylinderMesh { TopRadius = 0.85f - s * 0.12f, BottomRadius = 0.88f - s * 0.12f, Height = 0.06f, RadialSegments = 32 }, s % 2 == 0 ? stone : dark, c + new Vector3(0, 0.03f + s * 0.06f, 0));
        float fy = c.Y + 0.18f;
        for (int i = 0; i < 10; i++)
        {
            float a = i / 10f * Mathf.Tau;
            float h = i == 3 ? 0.22f : 0.42f;   // one broken
            W3Prop(grp, new CylinderMesh { TopRadius = 0.035f, BottomRadius = 0.04f, Height = h, RadialSegments = 10 }, stone, new Vector3(MathF.Cos(a) * 0.55f, fy + h / 2, c.Z + MathF.Sin(a) * 0.55f));
        }
        W3Prop(grp, new CylinderMesh { TopRadius = 0.62f, BottomRadius = 0.62f, Height = 0.04f, RadialSegments = 32 }, dark, new Vector3(0, fy + 0.44f, c.Z));
        W3Prop(grp, new SphereMesh { Radius = 0.55f, Height = 0.55f, IsHemisphere = true, RadialSegments = 32, Rings = 10 }, stone, new Vector3(0, fy + 0.46f, c.Z));
        W3Prop(grp, new TorusMesh { InnerRadius = 0.83f, OuterRadius = 0.87f, Rings = 48, RingSegments = 6 }, rune, c + new Vector3(0, 0.08f, 0), null, null, false);
        W3Prop(grp, new TorusMesh { InnerRadius = 0.6f, OuterRadius = 0.63f, Rings = 48, RingSegments = 6 }, rune, new Vector3(0, fy + 0.47f, c.Z), null, null, false);
        W3Prop(grp, new SphereMesh { Radius = 0.08f, Height = 0.16f }, rune, new Vector3(0, fy + 0.2f, c.Z), null, null, false);
        // the kelp
        var kelp = new List<Transform3D>();
        foreach (var p in W3Points(r, 160, 0.3f, (x, z) => new Vector2(x, (z + 0.4f) * 1.3f).Length() > 1.2f))
        {
            float y = GroundH(g, p.X, p.Y) - W3Floor, h = Rf(r, 0.4f, 0.85f);
            kelp.Add(new Transform3D(new Basis(Vector3.Up, Rf(r, 0, 3)).Scaled(new Vector3(1, h, 1)), new Vector3(p.X, y + h / 2, p.Y)));
        }
        W3Many(grp, new BoxMesh { Size = new Vector3(0.05f, 1, 0.008f), SubdivideHeight = 8 }, WSwayMat(Hx("#2a4a1a"), Hx("#8ab03a"), 0.14f), kelp, false);
        W3Rocks(g, r, 40, Hx("#6a807a"));
        W3Layer(-0.1f, @"  float c = pow(1.0 - abs(w3fbm(p * 2.0 + TIME * 0.1) * 2.0 - 1.0), 8.0);
  ALBEDO = mix(vec3(0.0, 0.08, 0.1), vec3(0.4, 0.9, 0.85), c * 0.6);
  ALPHA = 0.1 + c * 0.16;");
        W3Particles(3, new Color(0.8f, 0.95f, 1f, 0.7f), 90, 4f, 0.16f, 0.03f, -1.0f, -0.2f);
        W3Light(Hx("#30d8ff"), 2.0f, new Vector3(0, fy + W3Floor + 0.25f, c.Z), 2.5f);
        W3Light(Hx("#3a9aa6"), 1.0f, new Vector3(0, -0.3f, 0.6f), 6);
    }

    void WOceanC(Random r)   // the abyss
    {
        var g = new GroundSpec(GroundKind.Hills, W3Floor, 0.3f, 0.6f, 29, Hx("#04070c"), Hx("#080e16"), Hx("#101a24"), Hx("#060a10"));
        W3Ground(g);
        var grp = W3Group(new Vector3(0, W3Floor, 0));
        // anemones and glow worms on the floor
        foreach (var (hex, n) in new[] { ("#ff4ac8", 70), ("#3affd8", 90), ("#ffb03a", 30) })
        {
            var xf = new List<Transform3D>();
            foreach (var p in W3Points(r, n, 0.3f))
            {
                float y = GroundH(g, p.X, p.Y) - W3Floor, s = Rf(r, 0.008f, 0.022f);
                xf.Add(new Transform3D(Basis.Identity.Scaled(new Vector3(s, s * 2, s)), new Vector3(p.X, y + s, p.Y)));
            }
            W3Many(grp, new SphereMesh { Radius = 1, Height = 2, RadialSegments = 6, Rings = 4 }, W3M(Hx(hex), 0.4f, 0, Hx(hex), 3f), xf, false);
        }
        // jellyfish drifting up and down
        foreach (var hex in new[] { "#6ad8ff", "#ff7ae0", "#9a8aff", "#6ad8ff", "#ff7ae0", "#7affc0", "#9a8aff", "#6ad8ff", "#ff7ae0" })
        {
            var at = new Vector3(Rf(r, -2.8f, 2.8f), Rf(r, 0.3f, 0.85f), Rf(r, -1.7f, 1.5f));
            var j = WPivot(grp, at);
            float s = Rf(r, 0.06f, 0.11f);
            var bell = W3M(new Color(Hx(hex), 0.55f), 0.2f, 0, Hx(hex), 1.6f, true);
            W3Prop(j, new SphereMesh { Radius = s, Height = s, IsHemisphere = true, RadialSegments = 16, Rings = 6 }, bell, Vector3.Zero, null, null, false);
            var ten = W3M(Hx(hex), 0.3f, 0, Hx(hex), 1.2f);
            for (int k = 0; k < 6; k++)
            {
                float a = k / 6f * Mathf.Tau;
                WRod(j, new Vector3(MathF.Cos(a) * s * 0.6f, 0, MathF.Sin(a) * s * 0.6f), new Vector3(MathF.Cos(a) * s * 0.4f, -s * Rf(r, 2.2f, 3.4f), MathF.Sin(a) * s * 0.4f), 0.002f, ten, false, 3);
            }
            WBob(j, Rf(r, 0.08f, 0.16f), Rf(r, 3.5f, 6f));
        }
        // the whale, gliding across overhead
        var whale = WPivot(grp, new Vector3(-4.2f, 0.88f, -0.6f));
        var skin = W3M(Hx("#1a2a3a"), 0.6f, 0.1f, Hx("#0a2030"), 0.3f);
        W3Prop(whale, new CapsuleMesh { Radius = 0.12f, Height = 0.8f, RadialSegments = 14, Rings = 6 }, skin, Vector3.Zero, new Vector3(0, 0, 90), new Vector3(1, 1, 0.8f));
        W3Prop(whale, new BoxMesh { Size = new Vector3(0.08f, 0.012f, 0.32f) }, skin, new Vector3(-0.42f, 0.0f, 0));
        foreach (var s in new[] { -1, 1 }) W3Prop(whale, new BoxMesh { Size = new Vector3(0.12f, 0.01f, 0.18f) }, skin, new Vector3(0.12f, -0.07f, s * 0.14f), new Vector3(0, s * 25, s * 15));
        whale.CreateTween().TweenProperty(whale, "position:x", 4.4f, 14.0).SetDelay(1.2);
        W3Particles(1, new Color(0.8f, 0.9f, 1f, 0.5f), 200, 9f, 0.05f, 0.012f, -0.9f, -0.15f);
        W3Mist(-0.95f, Hx("#2a6a8a"), Hx("#020810"), 0.5f, 0.5f, 0.5f, 0.6f, 0.15f);
        W3Light(Hx("#2a6aff"), 0.9f, new Vector3(0, -0.4f, 0), 7);
    }

    // ---------------------------------------------------------------- nature

    void WSogenB(Random r)   // savanna at golden hour
    {
        var g = new GroundSpec(GroundKind.Plains, W3Floor + 0.2f, 0.7f, 0.45f, 5, Hx("#7a5a22"), Hx("#a07a30"), Hx("#c49a48"), Hx("#6a4a28"), Grass: 1);
        W3Ground(g);
        var grp = W3Group(new Vector3(0, W3Floor, 0));
        var grass = new List<Transform3D>();
        foreach (var p in W3Points(r, 1400, 0.25f))
        {
            float y = GroundH(g, p.X, p.Y) - W3Floor, h = Rf(r, 0.06f, 0.13f);
            grass.Add(new Transform3D(new Basis(Vector3.Up, Rf(r, 0, 3)).Scaled(new Vector3(1, h, 1)), new Vector3(p.X, y + h / 2, p.Y)));
        }
        W3Many(grp, new BoxMesh { Size = new Vector3(0.022f, 1, 0.004f), SubdivideHeight = 3 }, WSwayMat(Hx("#7a5a20"), Hx("#f0c860"), 0.05f), grass, false);
        var bark = W3M(Hx("#4a3424"), 0.9f); var crown = W3M(Hx("#5a7a2a"), 0.85f);
        foreach (var p in W3Points(r, 9, 0.7f, (x, z) => z < 0.9f))
        {
            float y = GroundH(g, p.X, p.Y) - W3Floor, s = Rf(r, 0.8f, 1.2f);
            if (y + 0.4f * s > W3Top - W3Floor) continue;
            var top = new Vector3(p.X, y + 0.3f * s, p.Y);
            WRod(grp, new Vector3(p.X, y, p.Y), top, 0.018f * s, bark, true, 6, 0.012f * s);
            for (int k = 0; k < 3; k++)
            {
                float a = k * 2.1f + Rf(r, 0, 1);
                var b2 = top + new Vector3(MathF.Cos(a) * 0.12f * s, 0.06f * s, MathF.Sin(a) * 0.12f * s);
                WRod(grp, top - new Vector3(0, 0.06f * s, 0), b2, 0.008f * s, bark, true, 5);
                W3Prop(grp, new SphereMesh { Radius = 0.14f * s, Height = 0.06f * s, RadialSegments = 12, Rings = 4 }, crown, b2 + new Vector3(0, 0.02f * s, 0), null, new Vector3(1.3f, 1, 1));
            }
        }
        // a kopje: a heap of round boulders
        var rock = W3M(Hx("#8a6a4a"), 0.9f);
        var kop = new Vector3(-2.1f, GroundH(g, -2.1f, -0.9f) - W3Floor, -0.9f);
        for (int i = 0; i < 9; i++)
        {
            float s = Rf(r, 0.1f, 0.22f);
            W3Prop(grp, new SphereMesh { Radius = s, Height = s * 1.6f, RadialSegments = 12, Rings = 6 }, rock, kop + new Vector3(Rf(r, -0.35f, 0.35f), s * 0.5f + (i > 5 ? 0.15f : 0), Rf(r, -0.25f, 0.25f)));
        }
        W3Particles(2, new Color(1f, 0.85f, 0.5f, 0.6f), 70, 6f, 0.08f, 0.02f, -0.8f, -0.3f);
        W3Light(Hx("#ffb050"), 2.4f, new Vector3(1.0f, -0.3f, -2.1f), 6);
    }

    void WSogenC(Random r)   // meadow, stream, bridge, flowers
    {
        var g = new GroundSpec(GroundKind.Flat, W3Floor + 0.32f, 0.6f, 0.4f, 3, Hx("#3a7a2a"), Hx("#4a8a30"), Hx("#5a9a3a"), Hx("#3a5a2a"), Grass: 1);
        W3Ground(g);
        float sy = W3Floor + 0.38f;
        W3Layer(sy, @"  float d = abs(p.y - 0.55 * sin(p.x * 1.05 + 0.4) - 0.15 * sin(p.x * 2.7));
  float bank = smoothstep(0.26, 0.2, d);
  float flow = w3fbm(vec2(p.x * 3.0 - TIME * 0.6, p.y * 6.0));
  vec3 c = mix(vec3(0.1, 0.32, 0.45), vec3(0.5, 0.8, 0.95), smoothstep(0.45, 0.75, flow));
  c = mix(vec3(0.42, 0.36, 0.22), c, smoothstep(0.2, 0.16, d));
  ALBEDO = c;
  ALPHA = bank;");
        var grp = W3Group(new Vector3(0, W3Floor, 0));
        float fy = sy - W3Floor;
        foreach (var hex in new[] { "#ff4a5a", "#b06aff", "#ffe04a", "#ffffff", "#ff9ad0" })
        {
            var xf = new List<Transform3D>();
            for (int pch = 0; pch < 3; pch++)
            {
                var c0 = new Vector2(Rf(r, -3f, 3f), Rf(r, -1.9f, 1.9f));
                for (int i = 0; i < 70; i++)
                {
                    var p = c0 + new Vector2(Rf(r, -0.45f, 0.45f), Rf(r, -0.3f, 0.3f));
                    if (MathF.Abs(p.Y - 0.55f * MathF.Sin(p.X * 1.05f + 0.4f) - 0.15f * MathF.Sin(p.X * 2.7f)) < 0.3f) continue;
                    xf.Add(new Transform3D(Basis.Identity.Scaled(Vector3.One * Rf(r, 0.8f, 1.3f)), new Vector3(p.X, GroundH(g, p.X, p.Y) - W3Floor + 0.012f, p.Y)));
                }
            }
            W3Many(grp, new SphereMesh { Radius = 0.013f, Height = 0.02f, RadialSegments = 6, Rings = 3 }, W3M(Hx(hex), 0.6f), xf, false);
        }
        // a wooden bridge where the stream crosses x = 0.9
        var wood = W3M(Hx("#8a5a32"), 0.85f);
        float bz = 0.55f * MathF.Sin(0.9f * 1.05f + 0.4f) + 0.15f * MathF.Sin(0.9f * 2.7f);
        var bp = WPivot(grp, new Vector3(0.9f, fy, bz));
        bp.RotationDegrees = new Vector3(0, 25, 0);
        for (int i = 0; i < 9; i++)
        {
            float t = (i - 4) / 4f;
            W3Prop(bp, new BoxMesh { Size = new Vector3(0.16f, 0.014f, 0.05f) }, wood, new Vector3(0, 0.05f * (1 - t * t), t * 0.3f));
        }
        foreach (var s in new[] { -1, 1 }) for (int i = 0; i < 5; i++)
            {
                float t = (i - 2) / 2f;
                W3Prop(bp, new BoxMesh { Size = new Vector3(0.01f, 0.06f, 0.01f) }, wood, new Vector3(s * 0.075f, 0.08f * (1 - t * t) + 0.03f, t * 0.28f));
            }
        // stepping stones further down
        var stoneM = W3M(Hx("#9a9a8a"), 0.9f);
        for (int i = 0; i < 4; i++)
        {
            float x = -1.6f + i * 0.02f, z = 0.55f * MathF.Sin(x * 1.05f + 0.4f) + 0.15f * MathF.Sin(x * 2.7f) - 0.18f + i * 0.12f;
            W3Prop(grp, new CylinderMesh { TopRadius = 0.05f, BottomRadius = 0.06f, Height = 0.03f, RadialSegments = 9 }, stoneM, new Vector3(x + i * 0.05f, fy + 0.005f, z));
        }
        W3Trees(g, r, 22, 1, Hx("#2f6a22"), Hx("#4a3424"), 1.3f, (x, z) => x < -2.2f && z < 0);
        W3Particles(2, new Color(1f, 0.7f, 0.9f, 0.9f), 40, 6f, 0.12f, 0.03f, -0.75f, -0.45f);
        W3Particles(2, new Color(1f, 0.95f, 0.4f, 0.9f), 30, 6f, 0.12f, 0.03f, -0.75f, -0.45f);
        W3Light(Hx("#fff2d0"), 1.3f, new Vector3(0, -0.2f, 0.2f), 7);
    }

    void WForestB(Random r)   // autumn
    {
        var g = new GroundSpec(GroundKind.Hills, W3Floor, 0.5f, 0.5f, 23, Hx("#5a2e14"), Hx("#7a4420"), Hx("#8a5a2a"), Hx("#4a3020"));
        W3Ground(g);
        W3Trees(g, r, 130, 1, Hx("#d8521a"), Hx("#3a2a1c"), 1.15f);
        W3Trees(g, r, 110, 1, Hx("#e8a02a"), Hx("#3a2a1c"), 1.05f);
        W3Trees(g, r, 90, 1, Hx("#a8201a"), Hx("#3a2a1c"), 1.1f);
        W3Trees(g, r, 60, 0, Hx("#2a4a22"), Hx("#3a2a1c"), 1.4f);
        W3Particles(1, new Color(1f, 0.55f, 0.15f, 0.9f), 120, 6f, 0.12f, 0.03f, -0.7f, -0.15f);
        W3Particles(1, new Color(0.9f, 0.25f, 0.1f, 0.9f), 70, 6f, 0.1f, 0.03f, -0.7f, -0.15f);
        W3Mist(-0.85f, Hx("#ffd8a0"), Hx("#8a5a3a"), 0.6f, 0.25f, 0.6f, 0.4f);
        W3Light(Hx("#ffb060"), 1.6f, new Vector3(-1.5f, -0.3f, -1.2f), 6);
    }

    void WForestC(Random r)   // ancient forest at night, giant trunks, glowing mushrooms
    {
        var g = new GroundSpec(GroundKind.Hills, W3Floor, 0.35f, 0.6f, 31, Hx("#0c1610"), Hx("#14221a"), Hx("#1e3022"), Hx("#1a1a14"));
        W3Ground(g);
        var grp = W3Group(new Vector3(0, W3Floor, 0));
        var bark = W3M(Hx("#3a2e26"), 0.95f); var moss = W3M(Hx("#2a4a2a"), 0.9f);
        foreach (var p in W3Points(r, 13, 0.55f))
        {
            float y = GroundH(g, p.X, p.Y) - W3Floor, w = Rf(r, 0.1f, 0.19f), h = W3Top - W3Floor - y - 0.02f;
            W3Prop(grp, new CylinderMesh { TopRadius = w * 0.85f, BottomRadius = w, Height = h, RadialSegments = 12, Rings = 2 }, bark, new Vector3(p.X, y + h / 2, p.Y));
            for (int k = 0; k < 5; k++)
            {
                float a = k / 5f * Mathf.Tau + Rf(r, 0, 0.6f);
                WRod(grp, new Vector3(p.X, y + 0.14f, p.Y), new Vector3(p.X + MathF.Cos(a) * w * 2.4f, y - 0.01f, p.Y + MathF.Sin(a) * w * 2.4f), w * 0.4f, bark, true, 6, w * 0.12f);
            }
            W3Prop(grp, new CylinderMesh { TopRadius = w * 1.02f, BottomRadius = w * 1.08f, Height = 0.2f, RadialSegments = 12 }, moss, new Vector3(p.X, y + 0.1f, p.Y));
        }
        var ferns = new List<Transform3D>();
        foreach (var p in W3Points(r, 300, 0.3f))
        {
            float y = GroundH(g, p.X, p.Y) - W3Floor, s = Rf(r, 0.5f, 1.1f);
            ferns.Add(new Transform3D(new Basis(Vector3.Up, Rf(r, 0, 6)).Scaled(new Vector3(s, s * 0.5f, s)), new Vector3(p.X, y + 0.02f, p.Y)));
        }
        W3Many(grp, new CylinderMesh { TopRadius = 0.09f, BottomRadius = 0.0f, Height = 0.08f, RadialSegments = 7, Rings = 1 }, W3M(Hx("#24502a"), 0.85f), ferns);
        // mushrooms: stems and glowing caps
        var stems = new List<Transform3D>(); var caps = new List<Transform3D>();
        foreach (var p in W3Points(r, 120, 0.3f))
        {
            float y = GroundH(g, p.X, p.Y) - W3Floor, s = Rf(r, 0.5f, 1.4f);
            stems.Add(new Transform3D(Basis.Identity.Scaled(Vector3.One * s), new Vector3(p.X, y + 0.015f * s, p.Y)));
            caps.Add(new Transform3D(Basis.Identity.Scaled(Vector3.One * s), new Vector3(p.X, y + 0.03f * s, p.Y)));
        }
        W3Many(grp, new CylinderMesh { TopRadius = 0.004f, BottomRadius = 0.006f, Height = 0.03f, RadialSegments = 5, Rings = 1 }, W3M(Hx("#c8d8e0"), 0.6f), stems, false);
        W3Many(grp, new SphereMesh { Radius = 0.018f, Height = 0.018f, IsHemisphere = true, RadialSegments = 10, Rings = 3 }, W3M(Hx("#4ad8ff"), 0.3f, 0, Hx("#30c8ff"), 3f), caps, false);
        W3Particles(2, new Color(0.4f, 0.8f, 1f, 0.9f), 90, 5f, 0.07f, 0.025f, -1.0f, -0.4f);
        W3Mist(-0.95f, Hx("#6a9ab8"), Hx("#0a1420"), 0.55f, 0.45f, 0.6f, 0.4f, 0.1f);
        W3Light(Hx("#4ab8ff"), 1.4f, new Vector3(0, -0.8f, 0), 6);
        W3Light(Hx("#9ab8ff"), 0.8f, new Vector3(1.5f, -0.2f, -1.5f), 5);
    }

    void WGaiaB(Random r)   // mountains split by an earth crystal
    {
        var g = new GroundSpec(GroundKind.Mountains, W3Floor, 0.8f, 0.42f, 7, Hx("#1e3a1a"), Hx("#2e5222"), Hx("#5a6a3a"), Hx("#4a3a2a"), Glow: Hx("#6aff3a"), GlowAmt: 0.15f);
        W3Ground(g);
        var grp = W3Group(new Vector3(0, W3Floor, 0));
        var c = new Vector3(0, GroundH(g, 0, -0.2f) - W3Floor - 0.05f, -0.2f);
        W3Crystal(grp, c, Hx("#5aff4a"), 0.85f, 0.2f, null, 2.2f);
        for (int i = 0; i < 8; i++)
        {
            float a = i / 8f * Mathf.Tau + Rf(r, 0, 0.5f);
            W3Crystal(grp, c + new Vector3(MathF.Cos(a) * 0.2f, 0, MathF.Sin(a) * 0.15f), Hx(i % 2 == 0 ? "#8aff5a" : "#3ad86a"), Rf(r, 0.3f, 0.6f), Rf(r, 0.06f, 0.1f), new Vector3(MathF.Sin(a) * 30, 0, -MathF.Cos(a) * 30), 1.8f);
        }
        W3Trees(g, r, 160, 0, Hx("#1e4a22"), Hx("#3a2a1c"), 1.3f, (x, z) => new Vector2(x, z + 0.2f).Length() > 0.8f);
        W3Particles(0, new Color(0.6f, 1f, 0.4f, 0.9f), 150, 3f, 0.2f, 0.03f, -1.0f, -0.4f, 0, null, new Vector2(0, -0.2f), new Vector2(0.9f, 0.7f));
        W3Light(Hx("#7aff4a"), 3f, new Vector3(0, c.Y + W3Floor + 0.5f, -0.2f), 3.5f);
    }

    void WGaiaC(Random r)   // jungle plateau with waterfalls
    {
        var g = new GroundSpec(GroundKind.Island, W3Floor, 0.72f, 0.6f, 9, Hx("#1e4a1a"), Hx("#2a5a20"), Hx("#3e7a2a"), Hx("#4a4a32"), Center: new Vector2(0, -1.0f), Radius: 1.5f, Grass: 0.4f);
        W3Ground(g);
        W3Water(W3Floor + 0.14f, 0.05f, Hx("#0a3a3a"), Hx("#2a8a7a"), Hx("#6aa0c0"), Hx("#d0e8e8"));
        var grp = W3Group(new Vector3(0, W3Floor, 0));
        var fall = WFallMat(Hx("#9ad8e8"));
        foreach (var x in new[] { -1.0f, 0.1f, 1.2f })
        {
            float zEdge = -1.0f + 1.2f;
            float top = GroundH(g, x, zEdge - 0.35f) - W3Floor;
            float h = top - 0.12f;
            W3Prop(grp, new QuadMesh { Size = new Vector2(0.26f, h) }, fall, new Vector3(x, 0.12f + h / 2, zEdge + 0.06f), new Vector3(-12, 0, 0), null, false);
            W3Particles(3, new Color(1, 1, 1, 0.5f), 40, 1.2f, 0.25f, 0.05f, W3Floor + 0.15f, W3Floor + 0.25f, 0, null, new Vector2(x, zEdge + 0.15f), new Vector2(0.15f, 0.05f));
        }
        var trunk = W3M(Hx("#6a5030"), 0.9f); var leaf = W3M(Hx("#3a8a2a"), 0.8f);
        W3Trees(g, r, 120, 1, Hx("#2a6a1e"), Hx("#4a3424"), 1.4f, (x, z) => GroundH(g, x, z) > W3Floor + 0.5f);
        W3Trees(g, r, 60, 1, Hx("#3a8a26"), Hx("#4a3424"), 1.0f, (x, z) => GroundH(g, x, z) < W3Floor + 0.4f && GroundH(g, x, z) > W3Floor + 0.18f);
        foreach (var p in W3Points(r, 14, 0.5f, (x, z) => z > 0.6f))
            WPalm(grp, new Vector3(p.X, GroundH(g, p.X, p.Y) - W3Floor, p.Y), Rf(r, 0.25f, 0.35f), new Vector2(Rf(r, -0.5f, 0.5f), 0.3f), trunk, leaf, r);
        W3Mist(-0.9f, Hx("#ffffff"), Hx("#8aa8a0"), 0.6f, 0.35f, 0.8f, 0.6f);
        W3Particles(2, new Color(0.8f, 1f, 0.6f, 0.7f), 50, 6f, 0.1f, 0.025f, -0.9f, -0.4f);
        W3Light(Hx("#fff2d0"), 1.4f, new Vector3(0, -0.2f, 0.4f), 7);
    }

    void WJurassicB(Random r)   // swamp + long neck
    {
        var g = new GroundSpec(GroundKind.Hills, W3Floor, 0.4f, 0.55f, 37, Hx("#2a3a1a"), Hx("#3a4a22"), Hx("#4a6a2a"), Hx("#3a3222"));
        W3Ground(g);
        W3Water(W3Floor + 0.2f, 0.04f, Hx("#14221a"), Hx("#3a5a3a"), Hx("#8aa0a0"), Hx("#d8d8c0"));
        var grp = W3Group(new Vector3(0, W3Floor, 0));
        var trunk = W3M(Hx("#5a4a30"), 0.9f); var leaf = W3M(Hx("#3a6a22"), 0.8f);
        foreach (var p in W3Points(r, 22, 0.4f, (x, z) => GroundH(g, x, z) > W3Floor + 0.2f && MathF.Abs(x) > 0.9f))
            WPalm(grp, new Vector3(p.X, GroundH(g, p.X, p.Y) - W3Floor, p.Y), Rf(r, 0.35f, 0.55f), new Vector2(Rf(r, -0.2f, 0.2f), Rf(r, -0.2f, 0.2f)), trunk, leaf, r);
        var horse = new List<Transform3D>();
        foreach (var p in W3Points(r, 90, 0.3f, (x, z) => GroundH(g, x, z) > W3Floor + 0.2f))
        {
            float y = GroundH(g, p.X, p.Y) - W3Floor, h = Rf(r, 0.12f, 0.3f);
            horse.Add(new Transform3D(Basis.Identity.Scaled(new Vector3(1, h, 1)), new Vector3(p.X, y + h / 2, p.Y)));
        }
        W3Many(grp, new CylinderMesh { TopRadius = 0.004f, BottomRadius = 0.008f, Height = 1, RadialSegments = 5, Rings = 1 }, W3M(Hx("#6a8a3a"), 0.8f), horse);
        // the long neck, wading
        var skin = W3M(Hx("#6a6a52"), 0.85f);
        var d = WPivot(grp, new Vector3(0.2f, 0.18f, -0.3f));
        d.RotationDegrees = new Vector3(0, 20, 0);
        W3Prop(d, new SphereMesh { Radius = 0.25f, Height = 0.36f, RadialSegments = 16, Rings = 8 }, skin, new Vector3(0, 0.22f, 0), null, new Vector3(1.4f, 1, 0.85f));
        foreach (var (lx, lz) in new[] { (-0.2f, -0.1f), (-0.2f, 0.1f), (0.2f, -0.1f), (0.2f, 0.1f) })
            WRod(d, new Vector3(lx, 0.2f, lz), new Vector3(lx, -0.06f, lz), 0.045f, skin, true, 8);
        var neck = WPivot(d, new Vector3(0.28f, 0.3f, 0));
        var prev = Vector3.Zero;
        for (int i = 1; i <= 6; i++)
        {
            var q = new Vector3(i * 0.05f, i * 0.085f, 0);
            WRod(neck, prev, q, 0.05f - i * 0.005f, skin, true, 8);
            prev = q;
        }
        W3Prop(neck, new CapsuleMesh { Radius = 0.03f, Height = 0.11f }, skin, prev + new Vector3(0.035f, 0, 0), new Vector3(0, 0, 90));
        WSwing(neck, "rotation:z", -0.08f, 0.1f, 5f);
        var tp = new Vector3(-0.3f, 0.24f, 0);
        for (int i = 1; i <= 5; i++) { var q = tp + new Vector3(-0.09f, -0.025f, 0.02f * i); WRod(d, tp, q, 0.05f - i * 0.009f, skin, true, 6); tp = q; }
        W3Particles(2, new Color(0.5f, 0.9f, 1f, 0.8f), 30, 5f, 0.2f, 0.015f, -0.85f, -0.6f);
        W3Mist(-0.85f, Hx("#d8e0c0"), Hx("#6a7a5a"), 0.58f, 0.4f, 0.6f, 0.5f);
        W3Light(Hx("#fff0c0"), 1.4f, new Vector3(0, -0.2f, 0), 7);
    }

    void WJurassicC(Random r)   // eruption at night, pterosaurs
    {
        var g = new GroundSpec(GroundKind.Volcano, W3Floor, 1.05f, 0.6f, 41, Hx("#0e1410"), Hx("#16180e"), Hx("#2a1e16"), Hx("#20140e"), Glow: Hx("#ff4a10"), GlowAmt: 0.14f, Center: new Vector2(-0.4f, -0.9f), Radius: 1.8f);
        W3Ground(g);
        W3Trees(g, r, 120, 3, Hx("#0e1a10"), Hx("#1a1410"), 1.0f, (x, z) => new Vector2(x + 0.4f, z + 0.9f).Length() > 1.4f);
        var grp = W3Group(new Vector3(0, W3Floor, 0));
        var dark = W3M(Hx("#1a1010"), 0.8f);
        var top = new Vector3(-0.4f, GroundH(g, -0.4f, -0.9f) - W3Floor + 0.1f, -0.9f);
        for (int i = 0; i < 3; i++)
        {
            var piv = WPivot(grp, top + new Vector3(0, 0.12f + i * 0.05f, 0));
            var pt = WPivot(piv, new Vector3(0.5f + i * 0.2f, 0, 0));
            W3Prop(pt, new CapsuleMesh { Radius = 0.012f, Height = 0.09f }, dark, Vector3.Zero, new Vector3(90, 0, 0), null, false);
            W3Prop(pt, new PrismMesh { Size = new Vector3(0.05f, 0.03f, 0.005f) }, dark, new Vector3(0, 0.01f, -0.055f), new Vector3(0, 0, 0), null, false);
            foreach (var s in new[] { -1, 1 })
            {
                var w = WPivot(pt, Vector3.Zero);
                W3Prop(w, new PrismMesh { Size = new Vector3(0.16f, 0.004f, 0.06f) }, dark, new Vector3(s * 0.08f, 0, 0), null, null, false);
                WSwing(w, "rotation:z", -0.25f * s, 0.25f * s, 1.4f + i * 0.2f);
            }
            WSpin(piv, "y", -(7f + i * 2));
        }
        W3Particles(0, new Color(1f, 0.55f, 0.12f, 1f), 220, 1.6f, 0.9f, 0.03f, top.Y + W3Floor, top.Y + W3Floor + 0.05f, 0, null, new Vector2(-0.4f, -0.9f), new Vector2(0.12f, 0.12f));
        W3Particles(0, new Color(0.3f, 0.22f, 0.2f, 0.6f), 80, 4f, 0.25f, 0.3f, -0.3f, -0.12f, 0, null, new Vector2(-0.4f, -0.9f), new Vector2(0.4f, 0.4f));
        W3Light(Hx("#ff5a1a"), 3f, new Vector3(-0.4f, -0.15f, -0.9f), 4);
        W3Light(Hx("#3a4a8a"), 0.6f, new Vector3(1.5f, -0.3f, 1.2f), 5);
    }

    void WAirB(Random r)   // tornado
    {
        var g = new GroundSpec(GroundKind.Plains, W3Floor + 0.2f, 0.5f, 0.5f, 43, Hx("#3a4a30"), Hx("#4a5a38"), Hx("#6a6a4a"), Hx("#4a4436"), Grass: 0.8f);
        W3Ground(g);
        var grp = W3Group(new Vector3(0, W3Floor, 0));
        var c = new Vector3(0.3f, GroundH(g, 0.3f, -0.3f) - W3Floor, -0.3f);
        var funnel = Shade("shader_type spatial;\nrender_mode unshaded, cull_disabled, depth_draw_never;\n" + W3Noise + @"
void fragment() {
  float n = w3fbm(vec2(UV.x * 8.0 + TIME * 1.8 - UV.y * 3.0, UV.y * 5.0 - TIME * 0.4));
  ALBEDO = vec3(0.55, 0.56, 0.58) * (0.7 + 0.5 * n);
  ALPHA = smoothstep(0.3, 0.65, n) * 0.85;
}");
        float h = W3Top - W3Floor - c.Y - 0.02f;
        var tw = WPivot(grp, c + new Vector3(0, h / 2, 0));
        W3Prop(tw, new CylinderMesh { TopRadius = 0.75f, BottomRadius = 0.07f, Height = h, RadialSegments = 32, Rings = 8, CapTop = false, CapBottom = false }, funnel, Vector3.Zero, null, null, false);
        W3Prop(tw, new CylinderMesh { TopRadius = 0.55f, BottomRadius = 0.04f, Height = h * 0.95f, RadialSegments = 32, Rings = 8, CapTop = false, CapBottom = false }, funnel, Vector3.Zero, null, null, false);
        WSwing(tw, "rotation:z", -0.06f, 0.06f, 4f);
        var junk = W3M(Hx("#5a4a3a"), 0.9f);
        for (int i = 0; i < 6; i++)
        {
            var piv = WPivot(grp, c + new Vector3(0, 0.15f + i * 0.13f, 0));
            for (int k = 0; k < 4; k++)
            {
                float a = k * 1.57f + i;
                W3Prop(piv, new BoxMesh { Size = Vector3.One * Rf(r, 0.02f, 0.05f) }, junk, new Vector3(MathF.Cos(a) * (0.15f + i * 0.08f), 0, MathF.Sin(a) * (0.15f + i * 0.08f)), new Vector3(Rf(r, 0, 90), Rf(r, 0, 90), 0));
            }
            WSpin(piv, "y", 1.2f + i * 0.2f);
        }
        W3Particles(2, new Color(0.7f, 0.65f, 0.55f, 0.4f), 160, 2f, 0.9f, 0.06f, -0.9f, -0.6f, 2f, new Vector3(1, 0.1f, 0.3f));
        W3Mist(-0.25f, Hx("#6a6e78"), Hx("#20222a"), 0.4f, 0.75f, 0.45f, 2.0f);
        W3Light(Hx("#c0c8d8"), 1.0f, new Vector3(0, -0.4f, 0.8f), 7);
    }

    void WAirC(Random r)   // peaks above cloud, eagles
    {
        var g = new GroundSpec(GroundKind.Mountains, W3Floor, 1.05f, 0.4f, 47, Hx("#3a4a5a"), Hx("#5a6070"), Hx("#8a8a90"), Hx("#4a4a52"), Snow: 1);
        W3Ground(g);
        W3Mist(-0.7f, Hx("#ffffff"), Hx("#b8c4d8"), 0.34f, 1.0f, 0.4f, 0.8f);
        W3Mist(-0.55f, Hx("#ffffff"), Hx("#c8d4e4"), 0.52f, 0.8f, 0.55f, 1.4f);
        var grp = W3Group(new Vector3(0, W3Floor, 0));
        var feather = W3M(Hx("#4a3424"), 0.8f); var head = W3M(Hx("#f0f0f0"), 0.7f);
        for (int i = 0; i < 3; i++)
        {
            var piv = WPivot(grp, new Vector3(Rf(r, -1.2f, 1.2f), 0.85f + i * 0.04f, Rf(r, -0.6f, 0.6f)));
            var e = WPivot(piv, new Vector3(0.6f + i * 0.25f, 0, 0));
            W3Prop(e, new CapsuleMesh { Radius = 0.016f, Height = 0.09f }, feather, Vector3.Zero, new Vector3(90, 0, 0), null, false);
            W3Prop(e, new SphereMesh { Radius = 0.014f, Height = 0.028f }, head, new Vector3(0, 0.005f, 0.05f), null, null, false);
            foreach (var s in new[] { -1, 1 })
            {
                var w = WPivot(e, Vector3.Zero);
                W3Prop(w, new BoxMesh { Size = new Vector3(0.16f, 0.004f, 0.035f) }, feather, new Vector3(s * 0.08f, 0, 0), new Vector3(0, 0, s * -6), null, false);
                WSwing(w, "rotation:z", -0.06f * s, 0.12f * s, 2.4f);
            }
            WSpin(piv, "y", (i % 2 == 0 ? 1 : -1) * (12f + i * 3));
        }
        W3Particles(2, new Color(1, 1, 1, 0.45f), 120, 1.4f, 2.0f, 0.02f, -0.7f, -0.2f, 6f, new Vector3(1, 0.05f, -0.2f));
        W3Light(Hx("#fff4e0"), 1.6f, new Vector3(-1.5f, -0.1f, -1.0f), 7);
    }

    // ---------------------------------------------------------------- desert & fire

    void WWasteB(Random r)   // bone desert at dusk
    {
        var g = new GroundSpec(GroundKind.Dunes, W3Floor, 0.32f, 0.55f, 53, Hx("#5a3a3a"), Hx("#8a5a48"), Hx("#b07a5a"), Hx("#4a2e2e"));
        W3Ground(g);
        var grp = W3Group(new Vector3(0, W3Floor, 0));
        var bone = W3M(Hx("#e8dcc0"), 0.7f); var hole = W3M(Hx("#1a1010"), 0.9f);
        // the ribcage: a spine on the ground and ribs curving up
        var sp = new Vector3(-1.4f, 0, 0.1f);
        for (int i = 0; i < 9; i++)
        {
            var at = sp + new Vector3(i * 0.2f, GroundH(g, sp.X + i * 0.2f, sp.Z) - W3Floor + 0.04f, 0);
            W3Prop(grp, new SphereMesh { Radius = 0.08f, Height = 0.12f, RadialSegments = 10, Rings = 5 }, bone, at);
            if (i > 0 && i < 8)
                foreach (var s in new[] { -1, 1 })
                    W3Claw(grp, at, new Vector2(0.1f, s * 0.9f), 0.8f - MathF.Abs(i - 4) * 0.06f, 0.045f, bone, 6);
        }
        // the skull at the end
        var sk = new Vector3(0.55f, GroundH(g, 0.55f, 0.1f) - W3Floor + 0.08f, 0.1f);
        W3Prop(grp, new SphereMesh { Radius = 0.18f, Height = 0.3f, RadialSegments = 16, Rings = 8 }, bone, sk, null, new Vector3(1.3f, 1, 1));
        W3Prop(grp, new BoxMesh { Size = new Vector3(0.28f, 0.08f, 0.2f) }, bone, sk + new Vector3(0.24f, -0.07f, 0), new Vector3(0, 0, -10));
        foreach (var s in new[] { -1, 1 })
        {
            W3Prop(grp, new SphereMesh { Radius = 0.045f, Height = 0.09f }, hole, sk + new Vector3(0.14f, 0.04f, s * 0.08f));
            W3Claw(grp, sk + new Vector3(0, 0.08f, s * 0.12f), new Vector2(-0.6f, s * 0.6f), 0.35f, 0.03f, bone, 5);
        }
        var bits = new List<Transform3D>();
        foreach (var p in W3Points(r, 60, 0.3f))
            bits.Add(new Transform3D(new Basis(Vector3.Up, Rf(r, 0, 6)) * new Basis(Vector3.Forward, Mathf.Pi / 2), new Vector3(p.X, GroundH(g, p.X, p.Y) - W3Floor + 0.01f, p.Y)));
        W3Many(grp, new CapsuleMesh { Radius = 0.008f, Height = 0.07f, RadialSegments = 5, Rings = 1 }, bone, bits);
        W3Trees(g, r, 18, 2, Hx("#2a1e1e"), Hx("#2a1e1e"), 1.4f, (x, z) => z < -0.8f);
        W3Particles(2, new Color(0.9f, 0.6f, 0.5f, 0.3f), 100, 3f, 0.5f, 0.07f, -0.95f, -0.5f, 1.5f, new Vector3(1, 0, 0.2f));
        W3Light(Hx("#ff7a4a"), 2.2f, new Vector3(1.8f, -0.4f, -2.0f), 5.5f);
        W3Light(Hx("#7a4aff"), 1.0f, new Vector3(-2f, -0.3f, 1.2f), 5);
    }

    void WWasteC(Random r)   // salt flat, red arch, dust devils
    {
        var g = new GroundSpec(GroundKind.Flat, W3Floor + 0.12f, 0.4f, 0.8f, 59, Hx("#d8d0c0"), Hx("#e4dccc"), Hx("#f0e8dc"), Hx("#b8ae9c"), Cracks: 0.45f);
        W3Ground(g);
        var grp = W3Group(new Vector3(0, W3Floor, 0));
        var red = W3M(Hx("#b0502a"), 0.9f); var red2 = W3M(Hx("#8a3a20"), 0.95f);
        float gy = GroundH(g, 0.4f, -0.7f) - W3Floor;
        WArch(grp, new Vector3(0.4f, gy, -0.7f), 0.55f, 0.11f, red, 10, 12);
        foreach (var s in new[] { -1, 1 }) W3Prop(grp, new CylinderMesh { TopRadius = 0.12f, BottomRadius = 0.18f, Height = 0.14f, RadialSegments = 9 }, red2, new Vector3(0.4f + s * 0.54f * MathF.Cos(Mathf.DegToRad(10)), gy + 0.07f, -0.7f - s * 0.54f * MathF.Sin(Mathf.DegToRad(10))));
        foreach (var (x, z, w, h) in new[] { (-2.4f, -1.5f, 0.45f, 0.55f), (2.6f, -1.6f, 0.35f, 0.4f), (-2.8f, 1.2f, 0.25f, 0.3f) })
        {
            W3Prop(grp, new CylinderMesh { TopRadius = w * 0.8f, BottomRadius = w, Height = h, RadialSegments = 10, Rings = 3 }, red, new Vector3(x, gy + h / 2, z));
            W3Prop(grp, new CylinderMesh { TopRadius = w * 0.82f, BottomRadius = w * 0.82f, Height = 0.02f, RadialSegments = 10 }, red2, new Vector3(x, gy + h, z));
        }
        foreach (var (x, z) in new[] { (-1.2f, 0.6f), (1.9f, 0.3f) })
        {
            W3Particles(2, new Color(0.9f, 0.8f, 0.65f, 0.4f), 70, 1.6f, 0.5f, 0.05f, gy + W3Floor, gy + W3Floor + 0.5f, 1f, new Vector3(0, 1, 0), new Vector2(x, z), new Vector2(0.06f, 0.06f));
        }
        W3Particles(2, new Color(1f, 0.95f, 0.85f, 0.25f), 80, 3f, 0.4f, 0.08f, -0.95f, -0.75f, 1.5f, new Vector3(1, 0, 0));
        W3Light(Hx("#fff0d0"), 1.5f, new Vector3(0, -0.2f, 0.5f), 7);
    }

    void WNecroB(Random r)   // carved tomb in the canyon's far wall
    {
        var g = new GroundSpec(GroundKind.Canyon, W3Floor, 1.05f, 0.5f, 61, Hx("#8a6a48"), Hx("#a07a50"), Hx("#7a5a3c"), Hx("#6a4a30"));
        W3Ground(g);
        var grp = W3Group(new Vector3(0, W3Floor, 0));
        var rock = W3M(Hx("#b07a50"), 0.9f); var carve = W3M(Hx("#c8926a"), 0.85f); var dark = W3M(Hx("#120a06"), 1f);
        float z0 = -1.75f, gy = GroundH(g, 0, z0 + 0.4f) - W3Floor;
        W3Prop(grp, new BoxMesh { Size = new Vector3(2.6f, 1.0f, 0.3f) }, rock, new Vector3(0, gy + 0.5f, z0 - 0.1f));
        W3Prop(grp, new BoxMesh { Size = new Vector3(1.3f, 0.06f, 0.1f) }, carve, new Vector3(0, gy + 0.08f, z0 + 0.1f));
        for (int i = 0; i < 6; i++)
            W3Prop(grp, new CylinderMesh { TopRadius = 0.035f, BottomRadius = 0.04f, Height = 0.5f, RadialSegments = 10 }, carve, new Vector3(-0.5f + i * 0.2f, gy + 0.36f, z0 + 0.1f));
        W3Prop(grp, new BoxMesh { Size = new Vector3(1.25f, 0.06f, 0.12f) }, carve, new Vector3(0, gy + 0.64f, z0 + 0.1f));
        W3Prop(grp, new PrismMesh { Size = new Vector3(1.3f, 0.16f, 0.12f) }, carve, new Vector3(0, gy + 0.75f, z0 + 0.1f));
        W3Prop(grp, new BoxMesh { Size = new Vector3(0.18f, 0.34f, 0.04f) }, dark, new Vector3(0, gy + 0.28f, z0 + 0.06f));
        foreach (var s in new[] { -1, 1 })   // sphinxes
        {
            var at = new Vector3(s * 0.62f, gy, z0 + 0.55f);
            W3Prop(grp, new BoxMesh { Size = new Vector3(0.12f, 0.1f, 0.32f) }, carve, at + new Vector3(0, 0.05f, 0));
            W3Prop(grp, new BoxMesh { Size = new Vector3(0.1f, 0.16f, 0.1f) }, carve, at + new Vector3(0, 0.14f, 0.12f));
            W3Prop(grp, new PrismMesh { Size = new Vector3(0.14f, 0.08f, 0.08f) }, carve, at + new Vector3(0, 0.25f, 0.12f));
            var fire = W3M(Hx("#ffb040"), 0.3f, 0, Hx("#ff8a20"), 5f);
            var torch = at + new Vector3(s * 0.18f, 0, 0.3f);
            WRod(grp, torch, torch + new Vector3(0, 0.22f, 0), 0.01f, dark);
            W3Prop(grp, new SphereMesh { Radius = 0.025f, Height = 0.05f }, fire, torch + new Vector3(0, 0.24f, 0), null, null, false);
            W3Light(Hx("#ff9030"), 1.2f, torch + new Vector3(0, W3Floor + 0.26f, 0), 1.4f);
            W3Particles(0, new Color(1f, 0.6f, 0.15f, 1f), 24, 0.8f, 0.2f, 0.02f, torch.Y + W3Floor + 0.24f, torch.Y + W3Floor + 0.28f, 0, null, new Vector2(torch.X, torch.Z), new Vector2(0.02f, 0.02f));
        }
        W3Rocks(g, r, 40, Hx("#7a5a3a"), 1.2f, (x, z) => MathF.Abs(x) < 1.2f && z > -1.2f);
        W3Particles(2, new Color(1f, 0.8f, 0.55f, 0.3f), 60, 4f, 0.2f, 0.06f, -1.0f, -0.5f, 0, null, Vector2.Zero, new Vector2(0.9f, 2.0f));
        W3Light(Hx("#ffb070"), 1.2f, new Vector3(0, -0.4f, 0.8f), 6);
    }

    void WNecroC(Random r)   // night desert, pyramids, moon
    {
        var g = new GroundSpec(GroundKind.Dunes, W3Floor, 0.36f, 0.45f, 67, Hx("#3a4462"), Hx("#56628a"), Hx("#7a86aa"), Hx("#2e3650"));
        W3Ground(g);
        var grp = W3Group(new Vector3(0, W3Floor, 0));
        var stone = W3M(Hx("#b8a88a"), 0.85f);
        foreach (var (x, z, s) in new[] { (-0.9f, -1.2f, 1.0f), (0.6f, -1.5f, 0.8f), (1.8f, -0.9f, 0.55f) })
        {
            float y = GroundH(g, x, z) - W3Floor;
            float h = MathF.Min(0.78f * s, W3Top - W3Floor - y - 0.03f);
            W3Prop(grp, new CylinderMesh { TopRadius = 0, BottomRadius = 0.72f * s, Height = h, RadialSegments = 4, Rings = 1 }, stone, new Vector3(x, y + h / 2 - 0.03f, z), new Vector3(0, 45, 0));
        }
        W3Prop(grp, new SphereMesh { Radius = 0.16f, Height = 0.32f }, W3M(Hx("#f0f0ff"), 0.4f, 0, Hx("#e8ecff"), 3f), new Vector3(-2.6f, 0.92f, -1.7f), null, null, false);
        W3Particles(2, new Color(0.8f, 0.85f, 1f, 0.25f), 80, 3f, 0.4f, 0.06f, -0.95f, -0.6f, 1.5f, new Vector3(1, 0, 0.2f));
        W3Particles(2, new Color(0.9f, 0.95f, 1f, 0.9f), 60, 8f, 0.02f, 0.015f, -0.4f, -0.15f);
        W3Light(Hx("#a8b8ff"), 2.2f, new Vector3(-2.4f, -0.2f, -1.5f), 7);
        W3Light(Hx("#ff9a5a"), 1.2f, new Vector3(2.8f, -0.7f, 0.5f), 4);
    }

    void WMausB(Random r)   // the hall of sarcophagi
    {
        var g = new GroundSpec(GroundKind.Flat, W3Floor + 0.08f, 0.2f, 1.0f, 71, Hx("#4a3a26"), Hx("#5a4630"), Hx("#6a5238"), Hx("#3a2c1c"));
        W3Ground(g);
        var grp = W3Group(new Vector3(0, W3Floor, 0));
        float gy = GroundH(g, 0, 0) - W3Floor;
        var stone = W3M(Hx("#a8885a"), 0.85f); var gold = W3M(Hx("#e0b040"), 0.25f, 0.9f, Hx("#a07010"), 0.4f); var lid = W3M(Hx("#c09a60"), 0.7f, 0.3f);
        float ph = W3Top - W3Floor - gy - 0.02f;
        foreach (var s in new[] { -1, 1 }) for (int i = 0; i < 6; i++)
            {
                float x = s * 1.25f, z = -1.8f + i * 0.7f;
                W3Prop(grp, new BoxMesh { Size = new Vector3(0.18f, ph, 0.18f) }, stone, new Vector3(x, gy + ph / 2, z));
                if (i < 5)
                {
                    var bz = z + 0.35f;
                    var bowl = new Vector3(s * 1.0f, gy, bz);
                    WRod(grp, bowl, bowl + new Vector3(0, 0.22f, 0), 0.015f, gold);
                    W3Prop(grp, new CylinderMesh { TopRadius = 0.06f, BottomRadius = 0.03f, Height = 0.04f, RadialSegments = 10 }, gold, bowl + new Vector3(0, 0.24f, 0));
                    W3Particles(0, new Color(1f, 0.6f, 0.15f, 1f), 24, 0.8f, 0.2f, 0.025f, gy + W3Floor + 0.26f, gy + W3Floor + 0.3f, 0, null, new Vector2(bowl.X, bz), new Vector2(0.03f, 0.03f));
                    W3Light(Hx("#ff9030"), 1.0f, new Vector3(bowl.X, gy + W3Floor + 0.32f, bz), 1.3f);
                }
            }
        for (int i = 0; i < 4; i++)
        {
            var at = new Vector3(i % 2 == 0 ? -0.35f : 0.35f, gy, -1.0f + i * 0.55f);
            W3Prop(grp, new BoxMesh { Size = new Vector3(0.24f, 0.12f, 0.5f) }, stone, at + new Vector3(0, 0.06f, 0));
            W3Prop(grp, new BoxMesh { Size = new Vector3(0.22f, 0.04f, 0.48f) }, lid, at + new Vector3(0, 0.14f, 0));
        }
        // the golden emperor on his throne at the far end
        var em = new Vector3(0, gy, -1.85f);
        W3Prop(grp, new BoxMesh { Size = new Vector3(0.7f, 0.1f, 0.4f) }, stone, em + new Vector3(0, 0.05f, 0));
        W3Prop(grp, new BoxMesh { Size = new Vector3(0.3f, 0.3f, 0.24f) }, gold, em + new Vector3(0, 0.25f, 0));
        W3Prop(grp, new CylinderMesh { TopRadius = 0.08f, BottomRadius = 0.11f, Height = 0.3f, RadialSegments = 12 }, gold, em + new Vector3(0, 0.5f, 0.02f));
        W3Prop(grp, new SphereMesh { Radius = 0.06f, Height = 0.13f }, gold, em + new Vector3(0, 0.71f, 0.02f));
        W3Prop(grp, new PrismMesh { Size = new Vector3(0.2f, 0.16f, 0.1f) }, gold, em + new Vector3(0, 0.8f, 0));
        W3Light(Hx("#ffc860"), 1.6f, em + new Vector3(0, W3Floor + 0.6f, 0.5f), 2.5f);
        W3Mist(-0.98f, Hx("#8a6a4a"), Hx("#1a1208"), 0.55f, 0.35f, 0.6f, 0.4f);
    }

    void WMausC(Random r)   // step pyramid in a walled court, from above
    {
        var g = new GroundSpec(GroundKind.Flat, W3Floor + 0.1f, 0.4f, 0.7f, 73, Hx("#b8925a"), Hx("#c8a06a"), Hx("#d8b07a"), Hx("#a07a4a"));
        W3Ground(g);
        var grp = W3Group(new Vector3(0, W3Floor, 0));
        float gy = GroundH(g, 0, 0) - W3Floor;
        var stone = W3M(Hx("#d8b47a"), 0.85f); var stone2 = W3M(Hx("#b89260"), 0.9f); var court = W3M(Hx("#b89a6a"), 0.9f);
        W3Prop(grp, new BoxMesh { Size = new Vector3(3.6f, 0.02f, 2.4f) }, court, new Vector3(0, gy + 0.01f, -0.1f));
        for (int s = 0; s < 6; s++)
            W3Prop(grp, new BoxMesh { Size = new Vector3(1.4f - s * 0.2f, 0.1f, 1.1f - s * 0.16f) }, s % 2 == 0 ? stone : stone2, new Vector3(0, gy + 0.05f + s * 0.1f, -0.25f));
        var stair = W3Prop(grp, new BoxMesh { Size = new Vector3(0.26f, 0.02f, 0.75f) }, stone2, new Vector3(0, gy + 0.3f, 0.26f));
        stair.RotationDegrees = new Vector3(-38, 0, 0);
        W3Prop(grp, new BoxMesh { Size = new Vector3(0.3f, 0.14f, 0.24f) }, stone, new Vector3(0, gy + 0.67f, -0.25f));
        W3Particles(0, new Color(1f, 0.6f, 0.15f, 1f), 40, 1.0f, 0.3f, 0.035f, gy + W3Floor + 0.75f, gy + W3Floor + 0.8f, 0, null, new Vector2(0, -0.25f), new Vector2(0.05f, 0.05f));
        // the walls with a gate toward you
        foreach (var (x, z, w, d) in new[] { (0f, -1.3f, 3.6f, 0.08f), (-1.8f, -0.1f, 0.08f, 2.4f), (1.8f, -0.1f, 0.08f, 2.4f), (-1.05f, 1.1f, 1.5f, 0.08f), (1.05f, 1.1f, 1.5f, 0.08f) })
            W3Prop(grp, new BoxMesh { Size = new Vector3(w, 0.16f, d) }, stone2, new Vector3(x, gy + 0.08f, z));
        foreach (var (x, z) in new[] { (-1.8f, -1.3f), (1.8f, -1.3f), (-1.8f, 1.1f), (1.8f, 1.1f) })
        {
            W3Prop(grp, new BoxMesh { Size = new Vector3(0.1f, 0.5f, 0.1f) }, stone, new Vector3(x, gy + 0.25f, z));
            W3Prop(grp, new CylinderMesh { TopRadius = 0, BottomRadius = 0.075f, Height = 0.08f, RadialSegments = 4 }, W3M(Hx("#e0b040"), 0.3f, 0.8f), new Vector3(x, gy + 0.54f, z), new Vector3(0, 45, 0));
        }
        foreach (var s in new[] { -1, 1 })
        {
            var at = new Vector3(s * 0.42f, gy, 0.95f);
            W3Prop(grp, new BoxMesh { Size = new Vector3(0.1f, 0.08f, 0.24f) }, stone, at + new Vector3(0, 0.04f, 0));
            W3Prop(grp, new BoxMesh { Size = new Vector3(0.08f, 0.12f, 0.08f) }, stone, at + new Vector3(0, 0.1f, 0.1f));
        }
        var trunk = W3M(Hx("#6a5030"), 0.9f); var leaf = W3M(Hx("#4a7a2a"), 0.8f);
        foreach (var p in W3Points(r, 14, 0.4f, (x, z) => MathF.Abs(x) > 2.05f || z > 1.35f || z < -1.55f))
            WPalm(grp, new Vector3(p.X, GroundH(g, p.X, p.Y) - W3Floor, p.Y), Rf(r, 0.22f, 0.32f), new Vector2(Rf(r, -0.4f, 0.4f), Rf(r, -0.4f, 0.4f)), trunk, leaf, r);
        W3Light(Hx("#fff0c8"), 0.8f, new Vector3(0, -0.2f, 0.4f), 7);
    }

    void WMoltenB(Random r)   // lava river, basalt columns
    {
        var g = new GroundSpec(GroundKind.Canyon, W3Floor, 0.95f, 0.5f, 79, Hx("#1a1614"), Hx("#24201c"), Hx("#302a24"), Hx("#1e1a18"));
        W3Ground(g);
        W3LavaPool(W3Floor + 0.07f, Hx("#ff6a12"), Hx("#2a0a04"));
        var grp = W3Group(new Vector3(0, W3Floor, 0));
        var basalt = W3M(Hx("#2a2624"), 0.8f);
        var cols = new List<Transform3D>();
        for (int i = 0; i < 260; i++)
        {
            float x = Rf(r, -OpenHX + 0.3f, OpenHX - 0.3f), z = Rf(r, -OpenHZ + 0.3f, OpenHZ - 0.3f);
            float y = GroundH(g, x, z) - W3Floor;
            if (y < 0.55f) continue;
            float h = Rf(r, 0.05f, 0.22f);
            if (y + h > W3Top - W3Floor - 0.02f) h = W3Top - W3Floor - 0.02f - y;
            if (h < 0.02f) continue;
            cols.Add(new Transform3D(Basis.Identity.Scaled(new Vector3(1, h, 1)), new Vector3(x, y + h / 2, z)));
        }
        W3Many(grp, new CylinderMesh { TopRadius = 0.07f, BottomRadius = 0.07f, Height = 1, RadialSegments = 6, Rings = 1 }, basalt, cols);
        W3Particles(0, new Color(1f, 0.5f, 0.1f, 1f), 120, 2f, 0.35f, 0.03f, W3Floor + 0.1f, -0.6f, 0, null, Vector2.Zero, new Vector2(1.0f, 2.1f));
        W3Particles(0, new Color(0.35f, 0.3f, 0.3f, 0.4f), 40, 4f, 0.15f, 0.25f, -0.7f, -0.3f, 0, null, Vector2.Zero, new Vector2(0.8f, 2.0f));
        W3Light(Hx("#ff5a12"), 2.2f, new Vector3(0, -0.8f, -1.0f), 3);
        W3Light(Hx("#ff5a12"), 2.2f, new Vector3(0, -0.8f, 1.0f), 3);
    }

    void WMoltenC(Random r)   // inside the crater
    {
        var g = new GroundSpec(GroundKind.Crater, W3Floor, 1.0f, 0.55f, 83, Hx("#1a1210"), Hx("#2a1c16"), Hx("#3a2a20"), Hx("#221812"), Glow: Hx("#ff4a10"), GlowAmt: 0.25f, Radius: 2.1f);
        W3Ground(g);
        W3LavaPool(W3Floor + 0.16f, Hx("#ff7a1a"), Hx("#2a0a04"));
        var grp = W3Group(new Vector3(0, W3Floor, 0));
        var crust = W3M(Hx("#2a1a14"), 0.9f);
        foreach (var p in W3Points(r, 9, 1.2f))
        {
            var isl = WPivot(grp, new Vector3(p.X, 0.16f, p.Y));
            W3Prop(isl, new CylinderMesh { TopRadius = Rf(r, 0.08f, 0.2f), BottomRadius = Rf(r, 0.1f, 0.22f), Height = 0.03f, RadialSegments = 7 }, crust, Vector3.Zero);
            WBob(isl, 0.01f, Rf(r, 2f, 4f));
        }
        W3Particles(0, new Color(1f, 0.6f, 0.15f, 1f), 260, 1.4f, 1.0f, 0.035f, W3Floor + 0.18f, W3Floor + 0.22f, 0, null, new Vector2(0, -0.1f), new Vector2(0.1f, 0.1f));
        W3Particles(0, new Color(1f, 0.45f, 0.1f, 1f), 120, 2.5f, 0.3f, 0.025f, W3Floor + 0.2f, -0.5f, 0, null, Vector2.Zero, new Vector2(1.6f, 0.9f));
        W3Light(Hx("#ff5a12"), 3f, new Vector3(0, -0.6f, -0.1f), 4);
    }

    void WMoundB(Random r)   // the chained colossus
    {
        var g = new GroundSpec(GroundKind.Spikes, W3Floor, 0.35f, 0.5f, 89, Hx("#2a2420"), Hx("#3a322a"), Hx("#4a4036"), Hx("#2a221c"));
        W3Ground(g);
        var grp = W3Group(new Vector3(0, W3Floor, 0));
        var stone = W3M(Hx("#6a6058"), 0.9f); var iron = W3M(Hx("#5a5048"), 0.45f, 0.7f); var eye = W3M(Hx("#ffe060"), 0.3f, 0, Hx("#ffd040"), 5f);
        var c = new Vector3(0, GroundH(g, 0, -1.1f) - W3Floor, -1.1f);
        W3Prop(grp, new BoxMesh { Size = new Vector3(0.9f, 0.18f, 0.6f) }, stone, c + new Vector3(0, 0.09f, 0));          // throne base
        W3Prop(grp, new BoxMesh { Size = new Vector3(0.5f, 0.42f, 0.32f) }, stone, c + new Vector3(0, 0.39f, -0.05f));    // torso
        W3Prop(grp, new BoxMesh { Size = new Vector3(0.24f, 0.22f, 0.22f) }, stone, c + new Vector3(0, 0.72f, -0.02f));   // head
        W3Prop(grp, new BoxMesh { Size = new Vector3(0.34f, 0.08f, 0.04f) }, stone, c + new Vector3(0, 0.85f, 0.08f));
        foreach (var s in new[] { -1, 1 })
        {
            W3Prop(grp, new SphereMesh { Radius = 0.025f, Height = 0.03f }, eye, c + new Vector3(s * 0.055f, 0.74f, 0.1f), null, null, false);
            W3Prop(grp, new BoxMesh { Size = new Vector3(0.12f, 0.36f, 0.12f) }, stone, c + new Vector3(s * 0.33f, 0.4f, 0.02f), new Vector3(0, 0, s * 18));   // arms out
            W3Prop(grp, new BoxMesh { Size = new Vector3(0.16f, 0.1f, 0.3f) }, stone, c + new Vector3(s * 0.15f, 0.22f, 0.22f));   // knees
            var wrist = c + new Vector3(s * 0.4f, 0.25f, 0.04f);
            var pillar = new Vector3(s * 1.7f, GroundH(g, s * 1.7f, -0.4f) - W3Floor, -0.4f);
            W3Prop(grp, new CylinderMesh { TopRadius = 0.12f, BottomRadius = 0.16f, Height = 0.8f, RadialSegments = 8 }, stone, pillar + new Vector3(0, 0.4f, 0));
            W3Chain(grp, pillar + new Vector3(0, 0.7f, 0), wrist, 0.06f, iron);
            var back = new Vector3(s * 1.9f, GroundH(g, s * 1.9f, -1.7f) - W3Floor, -1.7f);
            W3Prop(grp, new CylinderMesh { TopRadius = 0.12f, BottomRadius = 0.16f, Height = 0.9f, RadialSegments = 8 }, stone, back + new Vector3(0, 0.45f, 0));
            W3Chain(grp, back + new Vector3(0, 0.8f, 0), c + new Vector3(s * 0.2f, 0.6f, -0.1f), 0.06f, iron);
        }
        var bolt = W3M(Hx("#fff6c0"), 0.3f, 0, Hx("#ffe880"), 5f);
        for (int i = 0; i < 3; i++)
            WFlicker(WBolt(grp, new Vector3(Rf(r, -2.5f, 2.5f), 1.05f, Rf(r, -1.8f, 0.5f)), new Vector3(Rf(r, -2.5f, 2.5f), 0.2f, Rf(r, -1.8f, 0.5f)), 7, 0.12f, bolt, r), 0.12f, 1.6f + i * 0.7f);
        W3Light(Hx("#ffd860"), 2.2f, c + new Vector3(0, W3Floor + 0.75f, 0.4f), 3);
        W3Mist(-0.9f, Hx("#6a6670"), Hx("#2a2830"), 0.5f, 0.6f, 0.5f, 1.4f);
    }

    void WMoundC(Random r)   // floating rocks chained to a red core
    {
        w3NoRamp = true;   // things stand or float low over the floor layer
        W3Layer(W3Floor + 0.02f, @"  float rr = length(p * vec2(0.8, 1.2));
  float crack = pow(1.0 - abs(w3fbm(p * 1.4) * 2.0 - 1.0), 14.0);
  ALBEDO = mix(vec3(0.006, 0.002, 0.002), vec3(0.02, 0.004, 0.004), smoothstep(2.5, 0.0, rr)) + vec3(1.0, 0.2, 0.05) * crack * 0.12;
  ALPHA = 1.0;");
        var grp = W3Group(new Vector3(0, W3Floor, 0));
        var core = WPivot(grp, new Vector3(0, 0.55f, -0.2f));
        W3Prop(core, new SphereMesh { Radius = 0.18f, Height = 0.36f, RadialSegments = 24, Rings = 12 }, W3M(Hx("#ff4020"), 0.3f, 0, Hx("#ff2a10"), 5f), Vector3.Zero, null, null, false);
        WBreathe(core, 1.15f, 1.8f);
        var rock = W3M(Hx("#4a3a34"), 0.95f); var iron = W3M(Hx("#5a5048"), 0.45f, 0.7f);
        for (int i = 0; i < 8; i++)
        {
            float a = i / 8f * Mathf.Tau;
            var at = new Vector3(MathF.Cos(a) * 1.5f, 0.45f + Rf(r, -0.15f, 0.3f), -0.2f + MathF.Sin(a) * 1.0f);
            var rp = WPivot(grp, at);
            float s = Rf(r, 0.12f, 0.22f);
            W3Prop(rp, new CylinderMesh { TopRadius = s, BottomRadius = 0.01f, Height = s * 1.6f, RadialSegments = 7, Rings = 2 }, rock, Vector3.Zero, new Vector3(Rf(r, -10, 10), Rf(r, 0, 90), Rf(r, -10, 10)));
            W3Chain(grp, at + new Vector3(0, s * 0.5f, 0), core.Position, 0.05f, iron);
            WBob(rp, 0.03f, Rf(r, 3f, 5f));
        }
        var bolt = W3M(Hx("#ff8a6a"), 0.3f, 0, Hx("#ff5a3a"), 4f);
        for (int i = 0; i < 4; i++)
        {
            float a = i * 1.57f + 0.6f;
            WFlicker(WBolt(grp, core.Position, core.Position + new Vector3(MathF.Cos(a) * 0.8f, Rf(r, -0.3f, 0.3f), MathF.Sin(a) * 0.6f), 6, 0.08f, bolt, r), 0.1f, 1.2f + i * 0.5f);
        }
        W3Particles(0, new Color(1f, 0.35f, 0.15f, 0.9f), 120, 3f, 0.12f, 0.03f, -1.0f, -0.3f);
        W3Light(Hx("#ff3a1a"), 3f, new Vector3(0, 0.55f + W3Floor, -0.2f), 4.5f);
    }
}
