using Godot;
using PoC.Engine;

namespace PoC.Game.UI;

/// Field Spell worlds B/C: city, ruins & castles, mystic & space (see DuelField.FxLab.WorldAlts.cs).
public partial class DuelField
{
    // ---------------------------------------------------------------- city

    ShaderMaterial WBuild(string wall, string win, float lit, float glass) => Shade(W3BuildingShader, ("wall", Hx(wall)), ("win", Hx(win)), ("lit", lit), ("glass", glass));

    void WDarkCityB(Random r)   // rooftops up close
    {
        var g = new GroundSpec(GroundKind.Flat, W3Floor + 0.05f, 0.1f, 0.6f, 181, Hx("#0c0d12"), Hx("#101118"), Hx("#14151c"), Hx("#0a0b10"));
        W3Ground(g);
        var grp = W3Group(new Vector3(0, W3Floor, 0));
        var mat = WBuild("#2e3038", "#ffc870", 0.45f, 0);
        var roof = W3M(Hx("#24262c"), 0.9f); var metal = W3M(Hx("#5a5c64"), 0.5f, 0.6f); var wood = W3M(Hx("#4a3a2a"), 0.9f);
        string[] neon = { "#ff3a9a", "#3ae8ff", "#ff6a2a", "#b04aff" };
        var boxes = new List<Transform3D>();
        float top = W3Top - W3Floor;
        for (float x = -OpenHX + 0.45f; x < OpenHX - 0.3f; x += 0.78f)
            for (float z = -OpenHZ + 0.45f; z < OpenHZ - 0.3f; z += 0.78f)
            {
                float w = Rf(r, 0.48f, 0.62f), d = Rf(r, 0.48f, 0.62f), h = top - Rf(r, 0.08f, 0.38f);
                var at = new Vector3(x + Rf(r, -0.05f, 0.05f), h / 2, z + Rf(r, -0.05f, 0.05f));
                boxes.Add(new Transform3D(Basis.Identity.Scaled(new Vector3(w, h, d)), at));
                W3Prop(grp, new BoxMesh { Size = new Vector3(w + 0.03f, 0.03f, d + 0.03f) }, roof, new Vector3(at.X, h + 0.015f, at.Z));
                var rt = new Vector3(at.X, h + 0.03f, at.Z);
                if (r.NextDouble() < 0.6 && h < top - 0.17f)
                {
                    var tk = rt + new Vector3(Rf(r, -0.12f, 0.12f), 0, Rf(r, -0.12f, 0.12f));
                    foreach (var (lx, lz) in new[] { (-0.04f, -0.04f), (0.04f, -0.04f), (-0.04f, 0.04f), (0.04f, 0.04f) })
                        WRod(grp, tk + new Vector3(lx, 0, lz), tk + new Vector3(lx, 0.05f, lz), 0.004f, metal, true, 4);
                    W3Prop(grp, new CylinderMesh { TopRadius = 0.065f, BottomRadius = 0.065f, Height = 0.09f, RadialSegments = 12 }, wood, tk + new Vector3(0, 0.095f, 0));
                    W3Prop(grp, new CylinderMesh { TopRadius = 0, BottomRadius = 0.07f, Height = 0.03f, RadialSegments = 12 }, wood, tk + new Vector3(0, 0.155f, 0));
                }
                for (int k = 0; k < 2; k++) W3Prop(grp, new BoxMesh { Size = new Vector3(0.08f, 0.04f, 0.06f) }, metal, rt + new Vector3(Rf(r, -0.2f, 0.2f), 0.02f, Rf(r, -0.2f, 0.2f)));
                if (r.NextDouble() < 0.5 && h < top - 0.2f) WRod(grp, rt, rt + new Vector3(0, MathF.Min(0.2f, top - h - 0.05f), 0), 0.003f, metal, false, 3);
                if (r.NextDouble() < 0.55)
                {
                    var hex = neon[r.Next(neon.Length)];
                    W3Prop(grp, new BoxMesh { Size = new Vector3(w * 0.6f, 0.04f, 0.01f) }, W3M(Hx(hex), 0.3f, 0, Hx(hex), 4f), new Vector3(at.X, h - 0.08f, at.Z + d / 2 + 0.01f), null, null, false);
                    W3Light(Hx(hex), 0.7f, new Vector3(at.X, W3Floor + h - 0.1f, at.Z + d / 2 + 0.15f), 0.7f);
                }
            }
        W3Many(grp, new BoxMesh { Size = Vector3.One }, mat, boxes);
        W3Particles(1, new Color(0.7f, 0.8f, 1f, 0.5f), 420, 0.6f, 3.0f, 0.01f, -0.6f, -0.08f, 10f);
        W3Light(Hx("#6a7aa8"), 0.9f, new Vector3(0, -0.15f, 0.6f), 7);
    }

    void WDarkCityC(Random r)   // river city with bridge
    {
        w3NoRamp = true;
        var g = new GroundSpec(GroundKind.Flat, CityFloor, 0.1f, 0.6f, 191, Hx("#16181e"), Hx("#1c1e26"), Hx("#22242c"), Hx("#14161a"));
        W3Ground(g);
        static float River(float x) => 0.25f * MathF.Sin(x * 0.8f + 0.3f) - 0.1f;
        W3Layer(CityFloor + 0.012f, @"  float d = abs(p.y - (0.25 * sin(p.x * 0.8 + 0.3) - 0.1));
  float w = smoothstep(0.36, 0.33, d);
  float ripple = w3fbm(vec2(p.x * 4.0 - TIME * 0.3, p.y * 10.0));
  float lamp = pow(w3n(vec2(p.x * 6.0, p.y * 40.0 + TIME)), 6.0);
  vec3 c = mix(vec3(0.02, 0.03, 0.05), vec3(0.08, 0.1, 0.16), ripple) + vec3(1.0, 0.7, 0.3) * lamp * 0.6;
  c = mix(vec3(0.3, 0.28, 0.26), c, smoothstep(0.33, 0.3, d));
  ALBEDO = c;
  ALPHA = w;");
        var grp = W3Group(new Vector3(0, CityFloor, 0));
        var mat = WBuild("#3a3640", "#ffcf80", 0.55f, 0);
        var roofs = new List<Transform3D>(); var boxes = new List<Transform3D>();
        float maxH = W3Top - CityFloor - 0.02f;
        for (float x = -OpenHX + 0.35f; x < OpenHX - 0.25f; x += 0.36f)
            for (float z = -OpenHZ + 0.35f; z < OpenHZ - 0.25f; z += 0.36f)
            {
                if (MathF.Abs(z - River(x)) < 0.55f) continue;
                float w = Rf(r, 0.2f, 0.3f), h = MathF.Min(Rf(r, 0.15f, 0.4f), maxH - 0.08f);
                var at = new Vector3(x, h / 2, z);
                boxes.Add(new Transform3D(Basis.Identity.Scaled(new Vector3(w, h, w)), at));
                roofs.Add(new Transform3D(Basis.Identity.Scaled(new Vector3(w, 0.07f, w)), at + new Vector3(0, h / 2 + 0.035f, 0)));
            }
        W3Many(grp, new BoxMesh { Size = Vector3.One }, mat, boxes);
        W3Many(grp, new PrismMesh { Size = Vector3.One }, W3M(Hx("#2a2430"), 0.8f), roofs);
        var stone = W3M(Hx("#5a5658"), 0.85f);
        foreach (var bx in new[] { -1.4f, 1.1f })
        {
            float bz = River(bx);
            var bp = WPivot(grp, new Vector3(bx, 0, bz));
            W3Prop(bp, new BoxMesh { Size = new Vector3(0.22f, 0.03f, 0.85f) }, stone, new Vector3(0, 0.1f, 0));
            foreach (var s in new[] { -1, 1 }) W3Prop(bp, new BoxMesh { Size = new Vector3(0.015f, 0.04f, 0.85f) }, stone, new Vector3(s * 0.1f, 0.135f, 0));
            WArch(bp, new Vector3(0, 0, 0), 0.09f, 0.02f, stone, 90, 8);
        }
        var lampM = W3M(Hx("#ffd890"), 0.3f, 0, Hx("#ffb850"), 4f); var pole = W3M(Hx("#1a1a1e"), 0.6f, 0.4f);
        for (float x = -3.0f; x <= 3.0f; x += 0.6f)
            foreach (var s in new[] { -1, 1 })
            {
                var at = new Vector3(x, 0, River(x) + s * 0.4f);
                WRod(grp, at, at + new Vector3(0, 0.12f, 0), 0.004f, pole, false, 4);
                W3Prop(grp, new SphereMesh { Radius = 0.012f, Height = 0.024f }, lampM, at + new Vector3(0, 0.125f, 0), null, null, false);
            }
        W3Mist(-0.66f, Hx("#8a8aa0"), Hx("#1a1a24"), 0.45f, 0.5f, 0.6f, 0.4f);
        W3Light(Hx("#ffb860"), 1.2f, new Vector3(0, -0.5f, 0), 6);
        W3Light(Hx("#6a7aa8"), 0.7f, new Vector3(0, -0.2f, -1.5f), 6);
    }

    void WSkyscraperB(Random r)   // glass towers at sunset
    {
        var g = new GroundSpec(GroundKind.Flat, W3Floor + 0.05f, 0.1f, 0.6f, 193, Hx("#2a2228"), Hx("#32282e"), Hx("#3a2e34"), Hx("#201a1e"));
        W3Ground(g);
        var grp = W3Group(new Vector3(0, W3Floor, 0));
        var mat = WBuild("#2a3448", "#ffa050", 0.35f, 1f);
        var metal = W3M(Hx("#8a8a92"), 0.3f, 0.8f);
        float top = W3Top - W3Floor - 0.02f;
        foreach (var p in W3Points(r, 14, 0.45f))
        {
            float w = Rf(r, 0.3f, 0.48f), d = Rf(r, 0.3f, 0.48f), h = top * Rf(r, 0.6f, 0.92f);
            var at = new Vector3(p.X, 0, p.Y);
            W3Prop(grp, new BoxMesh { Size = new Vector3(w, h, d) }, mat, at + new Vector3(0, h / 2, 0));
            float h2 = MathF.Min(Rf(r, 0.05f, 0.12f), top - h);
            if (h2 > 0.02f) W3Prop(grp, new BoxMesh { Size = new Vector3(w * 0.7f, h2, d * 0.7f) }, mat, at + new Vector3(0, h + h2 / 2, 0));
            if (h + h2 < top - 0.08f) WRod(grp, at + new Vector3(0, h + h2, 0), at + new Vector3(0, top - 0.02f, 0), 0.006f, metal, false, 4, 0.002f);
        }
        W3Light(Hx("#ff8a3a"), 3f, new Vector3(-2.6f, -0.3f, -2.0f), 7);
        W3Light(Hx("#8a6aff"), 0.8f, new Vector3(2.4f, -0.4f, 1.2f), 6);
        W3Mist(-0.9f, Hx("#ffb080"), Hx("#4a2a3a"), 0.55f, 0.35f, 0.5f, 0.4f);
    }

    void WSkyscraperC(Random r)   // avenue, light trails
    {
        w3NoRamp = true;
        var g = new GroundSpec(GroundKind.Flat, W3Floor + 0.03f, 0.05f, 0.6f, 197, Hx("#0c0c10"), Hx("#101016"), Hx("#14141a"), Hx("#0a0a0e"));
        W3Ground(g);
        W3Layer(W3Floor + 0.07f, @"  float lane = step(abs(p.x), 0.42);
  float side = step(0.0, p.x);
  float ln = fract(abs(p.x) / 0.14);
  float inl = smoothstep(0.3, 0.5, ln) * smoothstep(0.7, 0.5, ln);
  float d = fract(p.y * 1.6 + (side * 2.0 - 1.0) * TIME * 0.9 + floor(p.x / 0.14) * 0.37);
  float car = smoothstep(0.55, 0.95, d) * inl;
  vec3 c = mix(vec3(1.0, 0.95, 0.85), vec3(1.0, 0.15, 0.1), side);
  float mark = step(0.97, fract(p.y * 3.0)) * step(abs(p.x), 0.01);
  ALBEDO = vec3(0.04) + c * car * 2.5 + vec3(0.8, 0.7, 0.2) * mark;
  ALPHA = lane;");
        var grp = W3Group(new Vector3(0, W3Floor, 0));
        var mat = WBuild("#22283a", "#ffe0a0", 0.6f, 0.3f);
        float top = W3Top - W3Floor - 0.02f;
        foreach (var s in new[] { -1, 1 })
            for (float z = -OpenHZ + 0.3f; z < OpenHZ - 0.2f; z += 0.5f)
                for (int k = 0; k < 4; k++)
                {
                    float x = s * (0.65f + k * 0.7f);
                    if (MathF.Abs(x) > OpenHX - 0.3f) continue;
                    float w = Rf(r, 0.4f, 0.55f), h = top * Rf(r, k == 0 ? 0.75f : 0.4f, 0.98f);
                    W3Prop(grp, new BoxMesh { Size = new Vector3(w, h, 0.4f) }, mat, new Vector3(x, h / 2, z));
                }
        var lampM = W3M(Hx("#ffe0a0"), 0.3f, 0, Hx("#ffd080"), 4f);
        for (float z = -2.0f; z <= 2.0f; z += 0.4f) foreach (var s in new[] { -1, 1 })
                W3Prop(grp, new SphereMesh { Radius = 0.012f, Height = 0.024f }, lampM, new Vector3(s * 0.46f, 0.12f, z), null, null, false);
        W3Light(Hx("#ffd8a0"), 1.6f, new Vector3(0, -0.8f, 0), 5);
        W3Light(Hx("#ff3a2a"), 0.8f, new Vector3(0.2f, -0.9f, -1.5f), 3);
        W3Light(Hx("#7a8ad8"), 0.8f, new Vector3(0, -0.2f, 0.8f), 6);
    }

    void WHeroB(Random r)   // hero city at night, H tower, ring highway
    {
        var g = new GroundSpec(GroundKind.Flat, CityFloor, 0.1f, 0.6f, 199, Hx("#0e1420"), Hx("#121a28"), Hx("#161e2e"), Hx("#0a1018"));
        W3Ground(g);
        var grp = W3Group(new Vector3(0, CityFloor, 0));
        var mat = WBuild("#1a2438", "#5ae8ff", 0.7f, 1f);
        float maxH = W3Top - CityFloor - 0.02f;
        var hc = new Vector3(-0.9f, 0, -0.5f);
        var boxes = new List<Transform3D>(); var cyls = new List<Transform3D>();
        foreach (var p in W3Points(r, 70, 0.3f, (x, z) => new Vector2(x - hc.X, z - hc.Z).Length() > 0.75f))
        {
            float w = Rf(r, 0.12f, 0.22f), h = Rf(r, 0.12f, 0.42f);
            (r.NextDouble() < 0.4 ? cyls : boxes).Add(new Transform3D(Basis.Identity.Scaled(new Vector3(w, h, w)), new Vector3(p.X, h / 2, p.Y)));
        }
        W3Many(grp, new BoxMesh { Size = Vector3.One }, mat, boxes);
        W3Many(grp, new CylinderMesh { TopRadius = 0.5f, BottomRadius = 0.5f, Height = 1, RadialSegments = 14 }, mat, cyls);
        var white = W3M(Hx("#c8d0e0"), 0.3f, 0.4f); var glow = W3M(Hx("#5ae8ff"), 0.3f, 0, Hx("#3ad8ff"), 4f); var gold = W3M(Hx("#ffd23a"), 0.3f, 0.4f, Hx("#ffb020"), 3f);
        W3Prop(grp, new CylinderMesh { TopRadius = 0.13f, BottomRadius = 0.2f, Height = maxH * 0.82f, RadialSegments = 20 }, white, hc + new Vector3(0, maxH * 0.41f, 0));
        var hp = hc + new Vector3(0, maxH * 0.66f, 0.15f);
        W3Prop(grp, new BoxMesh { Size = new Vector3(0.025f, 0.12f, 0.01f) }, gold, hp + new Vector3(-0.035f, 0, 0), null, null, false);
        W3Prop(grp, new BoxMesh { Size = new Vector3(0.025f, 0.12f, 0.01f) }, gold, hp + new Vector3(0.035f, 0, 0), null, null, false);
        W3Prop(grp, new BoxMesh { Size = new Vector3(0.07f, 0.022f, 0.01f) }, gold, hp, null, null, false);
        W3Prop(grp, new SphereMesh { Radius = 0.14f, Height = 0.14f, IsHemisphere = true }, glow, hc + new Vector3(0, maxH * 0.82f, 0));
        var ring = WPivot(grp, hc + new Vector3(0, 0.22f, 0));
        W3Prop(ring, new TorusMesh { InnerRadius = 0.6f, OuterRadius = 0.66f, Rings = 64, RingSegments = 6 }, W3M(Hx("#2a3448"), 0.5f, 0.3f), Vector3.Zero, null, new Vector3(1, 0.3f, 1));
        var cars = new List<Transform3D>();
        for (int i = 0; i < 24; i++) { float a = i / 24f * Mathf.Tau; cars.Add(new Transform3D(Basis.Identity, new Vector3(MathF.Cos(a) * 0.63f, 0.015f, MathF.Sin(a) * 0.63f))); }
        W3Many(ring, new SphereMesh { Radius = 0.01f, Height = 0.02f }, glow, cars, false);
        WSpin(ring, "y", 10f);
        foreach (var p in W3Points(r, 8, 0.6f, (x, z) => new Vector2(x - hc.X, z - hc.Z).Length() > 1.0f))
            W3Prop(grp, new SphereMesh { Radius = 0.2f, Height = 0.2f, IsHemisphere = true, RadialSegments = 20, Rings = 6 }, W3M(Hx("#2a5a7a"), 0.2f, 0.4f, Hx("#1a6a9a"), 0.6f), new Vector3(p.X, 0, p.Y));
        var beam = WGlowMat(Hx("#8ae8ff"), 0.3f, true);
        foreach (var x in new[] { -1.4f, -0.4f })
            W3Prop(grp, new QuadMesh { Size = new Vector2(0.12f, 0.7f) }, beam, new Vector3(x, 0.4f, -0.2f), new Vector3(0, 0, x * 15), null, false);
        W3Light(Hx("#3ad8ff"), 1.6f, hc + new Vector3(0, CityFloor + 0.4f, 0.4f), 4);
        W3Light(Hx("#6a7aff"), 0.8f, new Vector3(1.5f, -0.3f, 0.8f), 5);
    }

    void WHeroC(Random r)   // round towers, skybridges, flying cars
    {
        var g = new GroundSpec(GroundKind.Flat, W3Floor + 0.05f, 0.1f, 0.6f, 211, Hx("#8a96a8"), Hx("#9aa6b8"), Hx("#aab6c8"), Hx("#7a8698"));
        W3Ground(g);
        var grp = W3Group(new Vector3(0, W3Floor, 0));
        var mat = WBuild("#e8ecf0", "#7ad8ff", 0.9f, 1f);
        var tube = W3M(new Color(0.75f, 0.9f, 1f, 0.55f), 0.1f, 0.3f, Hx("#8ad8ff"), 0.5f, true);
        float top = W3Top - W3Floor - 0.02f;
        var towers = new List<(Vector3 at, float h)>();
        foreach (var p in W3Points(r, 10, 0.6f))
        {
            float h = top * Rf(r, 0.6f, 0.95f), rad = Rf(r, 0.12f, 0.2f);
            var at = new Vector3(p.X, 0, p.Y);
            W3Prop(grp, new CylinderMesh { TopRadius = rad * 0.85f, BottomRadius = rad, Height = h, RadialSegments = 20 }, mat, at + new Vector3(0, h / 2, 0));
            W3Prop(grp, new SphereMesh { Radius = rad * 0.85f, Height = rad * 0.85f, IsHemisphere = true }, W3M(Hx("#3ac8d8"), 0.2f, 0.4f, Hx("#2aa8c8"), 0.5f), at + new Vector3(0, h, 0));
            towers.Add((at, h));
        }
        for (int i = 0; i < towers.Count; i++)
        {
            var near = towers.Select((t, j) => (t, j)).Where(x => x.j != i).OrderBy(x => x.t.at.DistanceTo(towers[i].at)).First();
            if (near.j < i) continue;
            float y = MathF.Min(towers[i].h, near.t.h) * Rf(r, 0.4f, 0.8f);
            WRod(grp, towers[i].at + new Vector3(0, y, 0), near.t.at + new Vector3(0, y, 0), 0.025f, tube, false, 10);
        }
        var car = W3M(Hx("#ffd23a"), 0.3f, 0.4f, Hx("#ffb020"), 2f); var car2 = W3M(Hx("#ff4a4a"), 0.3f, 0.4f, Hx("#ff2a2a"), 2f);
        for (int i = 0; i < 5; i++)
        {
            var piv = WPivot(grp, new Vector3(Rf(r, -1.5f, 1.5f), Rf(r, 0.4f, 0.9f), Rf(r, -0.8f, 0.8f)));
            for (int k = 0; k < 3; k++)
            {
                float a = k * 2.1f;
                W3Prop(piv, new CapsuleMesh { Radius = 0.015f, Height = 0.06f }, k == 0 ? car2 : car, new Vector3(MathF.Cos(a) * (0.5f + i * 0.15f), 0, MathF.Sin(a) * (0.5f + i * 0.15f)), new Vector3(90, -a * 57.3f, 0), null, false);
            }
            WSpin(piv, "y", (i % 2 == 0 ? 1 : -1) * (6f + i * 1.5f));
        }
        W3Light(Hx("#ffffff"), 1.4f, new Vector3(0, -0.1f, 0.5f), 7);
    }

    void WClockB(Random r)   // prison yard
    {
        var g = new GroundSpec(GroundKind.Flat, CityFloor, 0.1f, 0.8f, 223, Hx("#2a2a30"), Hx("#32323a"), Hx("#3a3a42"), Hx("#24242a"));
        W3Ground(g);
        var grp = W3Group(new Vector3(0, CityFloor, 0));
        var wall = W3M(Hx("#4a4650"), 0.9f); var roof = W3M(Hx("#2a2430"), 0.8f);
        float wh = 0.38f;
        foreach (var (x, z, w, d) in new[] { (0f, -OpenHZ + 0.25f, OpenHX * 2 - 0.5f, 0.1f), (-OpenHX + 0.25f, 0f, 0.1f, OpenHZ * 2 - 0.5f), (OpenHX - 0.25f, 0f, 0.1f, OpenHZ * 2 - 0.5f), (0f, OpenHZ - 0.25f, OpenHX * 2 - 0.5f, 0.1f) })
            W3Prop(grp, new BoxMesh { Size = new Vector3(w, wh, d) }, wall, new Vector3(x, wh / 2, z));
        var cell = WBuild("#3e3a44", "#ffd890", 0.25f, 0);
        foreach (var z in new[] { -0.9f, 0.9f })
            W3Prop(grp, new BoxMesh { Size = new Vector3(3.6f, 0.24f, 0.4f) }, cell, new Vector3(0.4f, 0.12f, z));
        var beamMat = WGlowMat(Hx("#e0e8ff"), 0.35f, false);
        foreach (var (x, z) in new[] { (-OpenHX + 0.3f, -OpenHZ + 0.3f), (OpenHX - 0.3f, -OpenHZ + 0.3f), (-OpenHX + 0.3f, OpenHZ - 0.3f), (OpenHX - 0.3f, OpenHZ - 0.3f) })
        {
            var at = new Vector3(x, 0, z);
            W3Prop(grp, new CylinderMesh { TopRadius = 0.12f, BottomRadius = 0.14f, Height = 0.52f, RadialSegments = 10 }, wall, at + new Vector3(0, 0.26f, 0));
            W3Prop(grp, new CylinderMesh { TopRadius = 0, BottomRadius = 0.17f, Height = 0.1f, RadialSegments = 10 }, roof, at + new Vector3(0, 0.57f, 0));
            var piv = WPivot(grp, at + new Vector3(0, 0.48f, 0));
            var tilt = WPivot(piv, Vector3.Zero); tilt.RotationDegrees = new Vector3(0, 0, 0);
            W3Prop(tilt, new QuadMesh { Size = new Vector2(0.14f, 0.6f) }, beamMat, new Vector3(0, -0.12f, -0.3f), new Vector3(-70, 0, 0), null, false);
            piv.RotationDegrees = new Vector3(0, Rf(r, 0, 360), 0);
            WSpin(piv, "y", Rf(r, 7f, 11f) * (r.NextDouble() < 0.5 ? 1 : -1));
        }
        // the clock tower as the gatehouse in the far wall
        float maxH = W3Top - CityFloor - 0.02f;
        var stone = W3M(Hx("#3a3446"), 0.8f); var dial = W3M(Hx("#f0e0b0"), 0.5f, 0, Hx("#ffd880"), 1.6f); var hand = W3M(Hx("#1a1418"), 0.6f);
        var c = new Vector3(0, 0, -OpenHZ + 0.3f);
        W3Prop(grp, new BoxMesh { Size = new Vector3(0.4f, maxH * 0.8f, 0.36f) }, stone, c + new Vector3(0, maxH * 0.4f, 0));
        W3Prop(grp, new CylinderMesh { TopRadius = 0, BottomRadius = 0.3f, Height = maxH * 0.18f, RadialSegments = 4 }, roof, c + new Vector3(0, maxH * 0.89f, 0), new Vector3(0, 45, 0));
        var face = c + new Vector3(0, maxH * 0.6f, 0.19f);
        W3Prop(grp, new CylinderMesh { TopRadius = 0.15f, BottomRadius = 0.15f, Height = 0.01f, RadialSegments = 32 }, dial, face, new Vector3(90, 0, 0), null, false);
        foreach (var (len, secs) in new[] { (0.11f, 12f), (0.08f, 60f) })
        {
            var hp = WPivot(grp, face + new Vector3(0, 0, 0.012f));
            W3Prop(hp, new BoxMesh { Size = new Vector3(0.012f, len, 0.006f) }, hand, new Vector3(0, len / 2, 0), null, null, false);
            hp.CreateTween().SetLoops().TweenProperty(hp, "rotation:z", -Mathf.Tau, secs).AsRelative();
        }
        W3Light(Hx("#ffd890"), 1.4f, face + new Vector3(0, CityFloor, 0.3f), 2.5f);
        W3Light(Hx("#8a9ac8"), 0.9f, new Vector3(0, -0.3f, 0.4f), 6);
        W3Mist(-0.66f, Hx("#8a8aa0"), Hx("#1a1a24"), 0.5f, 0.35f, 0.6f, 0.5f);
    }

    void WClockC(Random r)   // inside the clockwork
    {
        var g = new GroundSpec(GroundKind.Flat, W3Floor + 0.08f, 0.1f, 0.8f, 227, Hx("#2a1e14"), Hx("#32241a"), Hx("#3a2a1e"), Hx("#20160e"));
        W3Ground(g);
        var grp = W3Group(new Vector3(0, W3Floor, 0));
        float gy = GroundH(g, 0, 0) - W3Floor;
        var brass = W3M(Hx("#c8963a"), 0.35f, 0.85f); var copper = W3M(Hx("#b0663a"), 0.4f, 0.8f); var iron = W3M(Hx("#4a4646"), 0.5f, 0.7f);
        foreach (var (x, z, rad, t, secs) in new[] { (-1.6f, 0.5f, 0.6f, 16, 14f), (-0.55f, 0.95f, 0.36f, 10, -8.4f), (0.6f, 0.2f, 0.7f, 18, 16f), (1.9f, 0.9f, 0.4f, 11, -9f), (2.3f, -0.4f, 0.3f, 9, 7f), (-2.5f, -0.6f, 0.4f, 11, -10f) })
            WGear(grp, new Vector3(x, gy + 0.04f + (secs < 0 ? 0.05f : 0), z), rad, t, 0.04f, (t % 2 == 0) ? brass : copper, Vector3.Zero, secs);
        foreach (var (x, rad, t, secs, y) in new[] { (-1.4f, 0.42f, 12, 10f, 0.55f), (-0.5f, 0.28f, 9, -6.8f, 0.72f), (0.9f, 0.48f, 14, 12f, 0.5f), (2.0f, 0.3f, 9, -7f, 0.7f) })
            WGear(grp, new Vector3(x, gy + y, -1.8f), rad, t, 0.05f, t % 2 == 0 ? brass : copper, new Vector3(90, 0, 0), secs);
        var pend = WPivot(grp, new Vector3(0.1f, W3Top - W3Floor - 0.04f, -1.2f));
        WRod(pend, Vector3.Zero, new Vector3(0, -0.75f, 0), 0.01f, iron, true, 6);
        W3Prop(pend, new CylinderMesh { TopRadius = 0.12f, BottomRadius = 0.12f, Height = 0.03f, RadialSegments = 24 }, brass, new Vector3(0, -0.8f, 0), new Vector3(90, 0, 0));
        WSwing(pend, "rotation:z", -0.35f, 0.35f, 3.2f);
        W3Particles(2, new Color(1f, 0.8f, 0.5f, 0.5f), 50, 5f, 0.04f, 0.02f, -0.95f, -0.3f);
        W3Light(Hx("#ffb060"), 1.8f, new Vector3(0, -0.5f, 0), 6);
    }

    // ---------------------------------------------------------------- ruins & castles

    void WRuinsB(Random r)   // ruins in a lagoon, rainbow
    {
        var g = new GroundSpec(GroundKind.Hills, W3Floor, 0.3f, 0.6f, 229, Hx("#c8b890"), Hx("#b8a880"), Hx("#8a9a6a"), Hx("#9a8a6a"));
        W3Ground(g);
        W3Water(W3Floor + 0.3f, 0.04f, Hx("#0a4a5a"), Hx("#3ac8c0"), Hx("#6ab0e0"), Hx("#e0f4f8"));
        var grp = W3Group(new Vector3(0, W3Floor, 0));
        var stone = W3M(Hx("#e0d0b0"), 0.8f); var stone2 = W3M(Hx("#c0aa88"), 0.85f);
        for (int i = 0; i < 14; i++)
        {
            float x = -2.6f + (i % 7) * 0.85f, z = i < 7 ? -1.1f : 0.4f;
            float h = Rf(r, 0.4f, 0.8f); if (r.NextDouble() < 0.3) h *= 0.55f;
            W3Prop(grp, new CylinderMesh { TopRadius = 0.06f, BottomRadius = 0.07f, Height = h, RadialSegments = 12 }, stone, new Vector3(x, 0.15f + h / 2, z));
            if (h > 0.55f) W3Prop(grp, new BoxMesh { Size = new Vector3(0.18f, 0.04f, 0.18f) }, stone2, new Vector3(x, 0.15f + h + 0.02f, z));
        }
        WArch(grp, new Vector3(0.4f, 0.3f, -1.6f), 0.4f, 0.05f, stone, 0, 12);
        foreach (var s in new[] { -1, 1 }) W3Prop(grp, new BoxMesh { Size = new Vector3(0.12f, 0.3f, 0.12f) }, stone2, new Vector3(0.4f + s * 0.4f, 0.15f, -1.6f));
        for (int s = 0; s < 4; s++) W3Prop(grp, new BoxMesh { Size = new Vector3(1.2f - s * 0.2f, 0.05f, 0.5f - s * 0.08f) }, s % 2 == 0 ? stone : stone2, new Vector3(-0.4f, 0.32f + s * 0.05f, -0.3f));
        var rainbow = Shade(@"shader_type spatial;
render_mode unshaded, blend_add, fog_disabled, cull_disabled, depth_draw_never;
void fragment() { vec3 h = clamp(abs(fract(UV.y + vec3(0.0, 0.667, 0.333)) * 6.0 - 3.0) - 1.0, 0.0, 1.0); ALBEDO = h * 0.4; }");
        W3Prop(grp, new TorusMesh { InnerRadius = 2.0f, OuterRadius = 2.2f, Rings = 64, RingSegments = 12 }, rainbow, new Vector3(0.6f, -0.9f, -1.5f), new Vector3(75, 0, 0), null, false);
        W3Particles(2, new Color(1f, 1f, 0.9f, 0.6f), 40, 6f, 0.06f, 0.025f, -0.8f, -0.3f);
        W3Light(Hx("#fff4dc"), 1.4f, new Vector3(0, -0.2f, 0.3f), 7);
    }

    void WRuinsC(Random r)   // night ruins, seven gems, beams meeting
    {
        var g = new GroundSpec(GroundKind.Hills, W3Floor, 0.25f, 0.6f, 233, Hx("#1a2028"), Hx("#222a32"), Hx("#2e363e"), Hx("#20242a"), Grass: 0.3f);
        W3Ground(g);
        var grp = W3Group(new Vector3(0, W3Floor, 0));
        var stone = W3M(Hx("#6a6a72"), 0.85f);
        foreach (var p in W3Points(r, 12, 0.5f))
        {
            float y = GroundH(g, p.X, p.Y) - W3Floor, h = Rf(r, 0.1f, 0.45f);
            W3Prop(grp, new BoxMesh { Size = new Vector3(Rf(r, 0.15f, 0.5f), h, 0.08f) }, stone, new Vector3(p.X, y + h / 2, p.Y), new Vector3(0, Rf(r, 0, 180), 0));
        }
        string[] cols = { "#ff3a3a", "#ff9a2a", "#ffe83a", "#3aff6a", "#3ac8ff", "#4a5aff", "#c04aff" };
        var meet = new Vector3(0, 0.95f, -0.4f);
        for (int i = 0; i < 7; i++)
        {
            float a = Mathf.Pi * (0.08f + 0.84f * i / 6f);
            var at = new Vector3(-MathF.Cos(a) * 2.2f, 0, -MathF.Sin(a) * 1.4f + 0.5f);
            at.Y = GroundH(g, at.X, at.Z) - W3Floor;
            W3Prop(grp, new CylinderMesh { TopRadius = 0.06f, BottomRadius = 0.08f, Height = 0.2f, RadialSegments = 8 }, stone, at + new Vector3(0, 0.1f, 0));
            var gm = W3M(Hx(cols[i]) * 0.7f, 0.1f, 0.2f, Hx(cols[i]), 3f);
            W3Prop(grp, new SphereMesh { Radius = 0.05f, Height = 0.1f, RadialSegments = 6, Rings = 3 }, gm, at + new Vector3(0, 0.25f, 0), null, null, false);
            WRod(grp, at + new Vector3(0, 0.25f, 0), meet, 0.008f, W3M(Hx(cols[i]), 0.3f, 0, Hx(cols[i]), 2.5f), false, 5);
            W3Light(Hx(cols[i]), 0.7f, at + new Vector3(0, W3Floor + 0.3f, 0), 1.2f);
        }
        W3Prop(grp, new SphereMesh { Radius = 0.06f, Height = 0.12f }, W3M(Hx("#ffffff"), 0.3f, 0, Hx("#ffffff"), 6f), meet, null, null, false);
        W3Particles(2, new Color(1, 1, 1, 0.7f), 60, 5f, 0.05f, 0.02f, -0.9f, -0.3f);
        W3Mist(-0.98f, Hx("#5a6a8a"), Hx("#0a0e14"), 0.55f, 0.4f, 0.6f, 0.5f);
        W3Light(Hx("#c8d8ff"), 0.8f, new Vector3(0, -0.3f, 0.6f), 6);
    }

    void WCastle(Node3D grp, Vector3 c, float maxH, Material gold, Material roof, Material? win)
    {
        W3Prop(grp, new BoxMesh { Size = new Vector3(1.1f, 0.24f, 0.7f) }, gold, c + new Vector3(0, 0.12f, 0));
        for (int i = 0; i < 9; i++) foreach (var z in new[] { -0.35f, 0.35f })
                W3Prop(grp, new BoxMesh { Size = new Vector3(0.05f, 0.05f, 0.05f) }, gold, c + new Vector3(-0.5f + i * 0.125f, 0.265f, z));
        float kh = MathF.Min(0.6f, maxH - 0.22f);
        W3Prop(grp, new BoxMesh { Size = new Vector3(0.34f, kh, 0.3f) }, gold, c + new Vector3(0, kh / 2, -0.05f));
        W3Prop(grp, new CylinderMesh { TopRadius = 0, BottomRadius = 0.2f, Height = MathF.Min(0.22f, maxH - kh), RadialSegments = 4 }, roof, c + new Vector3(0, kh + MathF.Min(0.22f, maxH - kh) / 2, -0.05f), new Vector3(0, 45, 0));
        foreach (var (x, z) in new[] { (-0.55f, -0.35f), (0.55f, -0.35f), (-0.55f, 0.35f), (0.55f, 0.35f) })
        {
            W3Prop(grp, new CylinderMesh { TopRadius = 0.08f, BottomRadius = 0.09f, Height = 0.38f, RadialSegments = 12 }, gold, c + new Vector3(x, 0.19f, z));
            W3Prop(grp, new CylinderMesh { TopRadius = 0, BottomRadius = 0.11f, Height = 0.18f, RadialSegments = 12 }, roof, c + new Vector3(x, 0.47f, z));
        }
        W3Prop(grp, new BoxMesh { Size = new Vector3(0.16f, 0.16f, 0.02f) }, W3M(Hx("#2a1a0a"), 0.9f), c + new Vector3(0, 0.08f, 0.36f));
        if (win != null)
            for (int i = 0; i < 10; i++)
                W3Prop(grp, new BoxMesh { Size = new Vector3(0.025f, 0.04f, 0.01f) }, win, c + new Vector3(i < 5 ? -0.07f : 0.07f, 0.22f + (i % 5) * 0.075f, 0.105f), null, null, false);
    }

    void WCastleB(Random r)   // on a mesa at sunset, moat, drawbridge
    {
        var g = new GroundSpec(GroundKind.Island, W3Floor, 0.55f, 0.5f, 239, Hx("#3a5a2a"), Hx("#4a6a32"), Hx("#7a7a4a"), Hx("#8a6a4a"), Center: new Vector2(0, -0.4f), Radius: 1.0f, Grass: 0.4f);
        W3Ground(g);
        W3Water(W3Floor + 0.18f, 0.03f, Hx("#1a2a3a"), Hx("#4a6a7a"), Hx("#8a6aa0"), Hx("#ffb070"), 0, 1.4f, Hx("#ffc080"));
        var grp = W3Group(new Vector3(0, W3Floor, 0));
        var gold = W3M(Hx("#e0b040"), 0.3f, 0.85f, Hx("#a07010"), 0.35f); var roof = W3M(Hx("#f0c850"), 0.25f, 0.9f, Hx("#c08a10"), 0.4f);
        var c = new Vector3(0, GroundH(g, 0, -0.4f) - W3Floor, -0.4f);
        WCastle(grp, c, W3Top - W3Floor - c.Y - 0.03f, gold, roof, null);
        var wood = W3M(Hx("#6a4a2a"), 0.9f);
        var db = W3Prop(grp, new BoxMesh { Size = new Vector3(0.18f, 0.02f, 0.55f) }, wood, c + new Vector3(0, -0.12f, 0.6f));
        db.RotationDegrees = new Vector3(-22, 0, 0);
        W3Trees(g, r, 40, 1, Hx("#3a5a22"), Hx("#4a3424"), 1.2f, (x, z) => GroundH(g, x, z) < W3Floor + 0.3f && GroundH(g, x, z) > W3Floor + 0.2f);
        W3Light(Hx("#ff9a4a"), 2.8f, new Vector3(-2.4f, -0.2f, -1.8f), 7);
        W3Light(Hx("#ffd060"), 1.2f, c + new Vector3(0, W3Floor + 0.4f, 0.7f), 2.5f);
    }

    void WCastleC(Random r)   // snowy mountain bowl at night
    {
        var g = new GroundSpec(GroundKind.Crater, W3Floor, 0.95f, 0.5f, 241, Hx("#3a4258"), Hx("#4a5268"), Hx("#6a7288"), Hx("#3a3e4a"), Snow: 0, Radius: 1.6f);
        W3Ground(g);
        var grp = W3Group(new Vector3(0, W3Floor, 0));
        var gold = W3M(Hx("#d8a840"), 0.3f, 0.85f, Hx("#6a4a10"), 0.3f); var roof = W3M(Hx("#e8c050"), 0.25f, 0.9f, Hx("#8a6010"), 0.3f);
        var win = W3M(Hx("#ffd890"), 0.3f, 0, Hx("#ffc060"), 4f);
        var c = new Vector3(0, GroundH(g, 0, -0.2f) - W3Floor, -0.2f);
        WCastle(grp, c, W3Top - W3Floor - c.Y - 0.03f, gold, roof, win);
        W3Trees(g, r, 120, 0, Hx("#1a2a26"), Hx("#2a2018"), 1.1f, (x, z) => new Vector2(x, z + 0.2f).Length() > 0.9f);
        W3Particles(1, new Color(1, 1, 1, 0.9f), 300, 6f, 0.12f, 0.02f, -0.9f, -0.1f);
        W3Light(Hx("#ffc060"), 2.0f, c + new Vector3(0, W3Floor + 0.35f, 0.5f), 3);
        W3Light(Hx("#8aa0ff"), 1.0f, new Vector3(0, -0.2f, 0), 7);
    }

    void WToonB(Random r)   // pop-up paper town
    {
        W3Layer(WStage + 0.01f, @"  float line = step(0.96, fract(p.y * 3.0)) * 0.25;
  float fold = smoothstep(0.03, 0.0, abs(p.x)) * 0.3;
  ALBEDO = vec3(0.78, 0.7, 0.55) - line * vec3(0.3, 0.25, 0.1) - fold;
  ALPHA = 1.0;");
        var grp = W3Group(new Vector3(0, WStage, 0));
        string[] cols = { "#ff5a5a", "#5ab0ff", "#ffd23a", "#5ad87a", "#ff9ad0", "#b07aff" };
        int n = 0;
        foreach (var p in W3Points(r, 16, 0.4f))
        {
            var pop = WPivot(grp, new Vector3(p.X, 0, p.Y)); pop.Scale = Vector3.One * 1.8f;
            float w = Rf(r, 0.25f, 0.45f), h = Rf(r, 0.18f, 0.32f);
            var col = W3M(Hx(cols[n++ % cols.Length]), 0.8f);
            W3Prop(pop, new BoxMesh { Size = new Vector3(w, h, 0.01f) }, col, new Vector3(0, h / 2, 0));
            W3Prop(pop, new PrismMesh { Size = new Vector3(w * 1.1f, h * 0.5f, 0.01f) }, W3M(Hx("#c03a2a"), 0.8f), new Vector3(0, h + h * 0.25f, 0));
            W3Prop(pop, new BoxMesh { Size = new Vector3(w * 0.2f, h * 0.35f, 0.012f) }, W3M(Hx("#5a3a20"), 0.8f), new Vector3(0, h * 0.18f, 0.001f));
            pop.RotationDegrees = new Vector3(-90, Rf(r, -20, 20), 0);
            pop.CreateTween().TweenProperty(pop, "rotation_degrees:x", 0f, 0.9).SetDelay(1.0 + n * 0.12).SetTrans(Tween.TransitionType.Back).SetEase(Tween.EaseType.Out);
        }
        foreach (var p in W3Points(r, 10, 0.4f))
        {
            var pop = WPivot(grp, new Vector3(p.X, 0, p.Y));
            W3Prop(pop, new PrismMesh { Size = new Vector3(0.16f, 0.26f, 0.01f) }, W3M(Hx("#3aa84a"), 0.8f), new Vector3(0, 0.17f, 0));
            W3Prop(pop, new BoxMesh { Size = new Vector3(0.03f, 0.05f, 0.01f) }, W3M(Hx("#7a5030"), 0.8f), new Vector3(0, 0.025f, 0));
            pop.RotationDegrees = new Vector3(-90, Rf(r, -30, 30), 0);
            pop.CreateTween().TweenProperty(pop, "rotation_degrees:x", 0f, 0.8).SetDelay(1.6 + n++ * 0.08).SetTrans(Tween.TransitionType.Back).SetEase(Tween.EaseType.Out);
        }
        var cloud = W3M(Hx("#ffffff"), 0.9f);
        for (int i = 0; i < 4; i++)
        {
            var cl = WPivot(grp, new Vector3(-2.2f + i * 1.4f, 0.42f, -1.3f + (i % 2) * 0.6f));
            for (int k = 0; k < 3; k++) W3Prop(cl, new CylinderMesh { TopRadius = 0.08f + k % 2 * 0.03f, BottomRadius = 0.08f + k % 2 * 0.03f, Height = 0.01f, RadialSegments = 16 }, cloud, new Vector3(-0.1f + k * 0.1f, 0, 0), new Vector3(90, 0, 0));
            WRod(grp, new Vector3(cl.Position.X, 0, cl.Position.Z), cl.Position, 0.003f, W3M(Hx("#c8c0b0"), 0.8f), false, 3);
            WBob(cl, 0.02f, 3f + i * 0.4f);
        }
        W3Light(Hx("#fff8e0"), 1.0f, new Vector3(0, -0.2f, 0.4f), 6);
    }

    void WToonC(Random r)   // candy toon land
    {
        var g = new GroundSpec(GroundKind.Hills, W3Floor + 0.1f, 0.35f, 0.55f, 251, Hx("#7ae8a0"), Hx("#9af0b0"), Hx("#ffb0d8"), Hx("#e890c0"));
        W3Ground(g);
        var grp = W3Group(new Vector3(0, W3Floor, 0));
        var stem = W3M(Hx("#fff4e0"), 0.7f); var cap = W3M(Hx("#ff3a4a"), 0.5f); var dot = W3M(Hx("#ffffff"), 0.6f); var door = W3M(Hx("#8a5a3a"), 0.8f);
        foreach (var p in W3Points(r, 8, 0.6f))
        {
            var at = new Vector3(p.X, GroundH(g, p.X, p.Y) - W3Floor, p.Y);
            float s = Rf(r, 0.8f, 1.3f);
            W3Prop(grp, new CylinderMesh { TopRadius = 0.08f * s, BottomRadius = 0.1f * s, Height = 0.18f * s, RadialSegments = 14 }, stem, at + new Vector3(0, 0.09f * s, 0));
            W3Prop(grp, new SphereMesh { Radius = 0.2f * s, Height = 0.2f * s, IsHemisphere = true, RadialSegments = 20, Rings = 6 }, cap, at + new Vector3(0, 0.17f * s, 0));
            for (int k = 0; k < 6; k++)
            {
                float a = k / 6f * Mathf.Tau;
                W3Prop(grp, new SphereMesh { Radius = 0.025f * s, Height = 0.03f * s }, dot, at + new Vector3(MathF.Cos(a) * 0.13f * s, 0.29f * s, MathF.Sin(a) * 0.13f * s));
            }
            W3Prop(grp, new BoxMesh { Size = new Vector3(0.05f * s, 0.08f * s, 0.01f) }, door, at + new Vector3(0, 0.04f * s, 0.1f * s));
        }
        string[] cols = { "#ff5ab0", "#5ad8ff", "#ffe04a", "#b07aff", "#ff8a3a" };
        int n = 0;
        foreach (var p in W3Points(r, 22, 0.4f))
        {
            var at = new Vector3(p.X, GroundH(g, p.X, p.Y) - W3Floor, p.Y);
            WRod(grp, at, at + new Vector3(0, 0.2f, 0), 0.008f, stem, true, 5);
            var lp = WPivot(grp, at + new Vector3(0, 0.25f, 0));
            W3Prop(lp, new CylinderMesh { TopRadius = 0.06f, BottomRadius = 0.06f, Height = 0.02f, RadialSegments = 20 }, W3M(Hx(cols[n++ % cols.Length]), 0.4f), Vector3.Zero, new Vector3(90, 0, 0));
            W3Prop(lp, new TorusMesh { InnerRadius = 0.025f, OuterRadius = 0.035f, Rings = 16, RingSegments = 6 }, dot, new Vector3(0, 0, 0.011f), new Vector3(90, 0, 0));
            WSpin(lp, "y", Rf(r, 4f, 8f));
        }
        var sun = WPivot(grp, new Vector3(1.9f, 0.85f, -1.5f));
        W3Prop(sun, new SphereMesh { Radius = 0.18f, Height = 0.36f }, W3M(Hx("#ffe04a"), 0.5f, 0, Hx("#ffd020"), 1.5f), Vector3.Zero, null, null, false);
        WEyes(sun, new[] { new Vector3(-0.05f, 0.04f, 0.17f) }, W3M(Hx("#2a1a0a"), 0.6f), 0.02f, 0.1f);
        W3Prop(sun, new TorusMesh { InnerRadius = 0.06f, OuterRadius = 0.075f, Rings = 20, RingSegments = 6 }, W3M(Hx("#2a1a0a"), 0.6f), new Vector3(0, -0.04f, 0.15f), new Vector3(90, 0, 0), new Vector3(1, 1, 0.5f));
        WBob(sun, 0.04f, 2.6f);
        W3Particles(2, new Color(1f, 0.8f, 0.95f, 0.9f), 60, 5f, 0.08f, 0.035f, -0.8f, -0.3f);
        W3Light(Hx("#fff0f8"), 1.4f, new Vector3(0, -0.2f, 0.3f), 7);
    }

    void WDiceB(Random r)   // the dice board
    {
        W3Layer(WStage + 0.01f, @"  vec2 c = floor(p / 0.3); vec2 f = fract(p / 0.3);
  float edge = 1.0 - step(0.06, f.x) * step(f.x, 0.94) * step(0.06, f.y) * step(f.y, 0.94);
  float path = step(abs(c.y + 1.0), 0.5) + step(abs(c.x - 2.0), 0.5) * step(-4.0, c.y) * step(c.y, 2.0) + step(abs(c.x + 5.0), 0.5) * step(-3.0, c.y) * step(c.y, 3.0) + step(abs(c.y - 2.0), 0.5) * step(-5.0, c.x) * step(c.x, 2.0);
  path = clamp(path, 0.0, 1.0);
  vec3 base = mix(vec3(0.05, 0.08, 0.18), vec3(0.1, 0.12, 0.25), w3h(c));
  vec3 lit = mix(vec3(0.2, 0.7, 1.0), vec3(1.0, 0.3, 0.3), step(0.0, p.x)) * (0.7 + 0.3 * sin(TIME * 2.0 + c.x + c.y));
  ALBEDO = mix(base, lit, path * 0.85) + edge * vec3(0.15, 0.2, 0.35);
  ALPHA = 1.0;");
        var grp = W3Group(new Vector3(0, WStage, 0));
        var dieM = W3M(Hx("#f4f0e8"), 0.5f); var pip = W3M(Hx("#1a1a1a"), 0.6f);
        var net = W3M(new Color(0.6f, 0.85f, 1f, 0.6f), 0.3f, 0, Hx("#5ac8ff"), 1.5f, true);
        foreach (var (cx, cz) in new[] { (-1.2f, 0.8f), (1.6f, -1.0f) })
            foreach (var (dx, dz) in new[] { (0, 0), (1, 0), (-1, 0), (0, 1), (0, -1), (0, 2) })
                W3Prop(grp, new BoxMesh { Size = new Vector3(0.28f, 0.01f, 0.28f) }, net, new Vector3(cx + dx * 0.3f, 0.01f, cz + dz * 0.3f), null, null, false);
        var die = WPivot(grp, new Vector3(0.2f, 0.3f, 0.2f));
        W3Prop(die, new BoxMesh { Size = Vector3.One * 0.22f }, dieM, Vector3.Zero);
        foreach (var (o, nrm) in new[] { (new Vector3(0, 0.111f, 0), 1), (new Vector3(0, -0.111f, 0), 6), (new Vector3(0.111f, 0, 0), 3), (new Vector3(-0.111f, 0, 0), 4), (new Vector3(0, 0, 0.111f), 2), (new Vector3(0, 0, -0.111f), 5) })
            W3Prop(die, new SphereMesh { Radius = 0.02f, Height = 0.02f }, pip, o, null, null, false);
        WSpin(die, "y", 3.2f); WSpin(die, "x", 4.6f);
        WBob(die, 0.06f, 1.8f);
        string[] pc = { "#ff4a4a", "#4ab0ff", "#ffd23a", "#5ad87a" };
        for (int i = 0; i < 6; i++)
        {
            var at = new Vector3(Rf(r, -2.8f, 2.8f), 0, Rf(r, -1.8f, 1.8f));
            var m = W3M(Hx(pc[i % 4]), 0.4f, 0.2f);
            W3Prop(grp, new CylinderMesh { TopRadius = 0.03f, BottomRadius = 0.06f, Height = 0.12f, RadialSegments = 14 }, m, at + new Vector3(0, 0.06f, 0));
            W3Prop(grp, new SphereMesh { Radius = 0.035f, Height = 0.07f }, m, at + new Vector3(0, 0.14f, 0));
        }
        W3Light(Hx("#8ac8ff"), 1.2f, new Vector3(0, -0.3f, 0), 6);
        W3Light(Hx("#ff6a6a"), 0.8f, new Vector3(2.0f, -0.4f, 0.5f), 4);
    }

    void WDiceC(Random r)   // stone labyrinth, the altar die
    {
        W3Layer(WStage + 0.01f, @"  vec2 c = floor(p / 0.2); vec2 f = fract(p / 0.2);
  float edge = 1.0 - step(0.05, f.x) * step(f.x, 0.95) * step(0.05, f.y) * step(f.y, 0.95);
  ALBEDO = mix(vec3(0.22, 0.2, 0.18), vec3(0.3, 0.27, 0.24), w3h(c)) * (1.0 - edge * 0.5);
  ALPHA = 1.0;");
        var grp = W3Group(new Vector3(0, WStage, 0));
        var walls = new List<Transform3D>();
        const float cell = 0.5f;
        for (int ix = -6; ix <= 6; ix++)
            for (int iz = -4; iz <= 4; iz++)
            {
                float x = ix * cell, z = iz * cell;
                if (MathF.Abs(x) > OpenHX - 0.2f || MathF.Abs(z) > OpenHZ - 0.2f) continue;
                if (new Vector2(x, z * 1.3f).Length() < 0.7f || r.NextDouble() < 0.3) continue;
                bool horiz = r.NextDouble() < 0.5;
                walls.Add(new Transform3D(Basis.Identity.Scaled(horiz ? new Vector3(cell + 0.08f, 0.24f, 0.08f) : new Vector3(0.08f, 0.24f, cell + 0.08f)), new Vector3(x + (horiz ? cell / 2 : 0), 0.12f, z + (horiz ? 0 : cell / 2))));
            }
        W3Many(grp, new BoxMesh { Size = Vector3.One }, W3M(Hx("#5a5650"), 0.9f), walls);
        var fire = W3M(Hx("#ffb040"), 0.3f, 0, Hx("#ff9020"), 5f);
        foreach (var t in walls.Where((_, i) => i % 6 == 0).Take(10))
        {
            W3Prop(grp, new SphereMesh { Radius = 0.02f, Height = 0.04f }, fire, t.Origin + new Vector3(0, 0.16f, 0), null, null, false);
            W3Light(Hx("#ff9030"), 0.8f, t.Origin + new Vector3(0, WStage + 0.2f, 0), 0.9f);
        }
        var stone = W3M(Hx("#6a6660"), 0.85f);
        W3Prop(grp, new BoxMesh { Size = new Vector3(0.32f, 0.1f, 0.32f) }, stone, new Vector3(0, 0.05f, 0));
        W3Prop(grp, new BoxMesh { Size = new Vector3(0.24f, 0.06f, 0.24f) }, stone, new Vector3(0, 0.13f, 0));
        var die = WPivot(grp, new Vector3(0, 0.32f, 0));
        W3Prop(die, new BoxMesh { Size = Vector3.One * 0.14f }, W3M(Hx("#f4e8c8"), 0.3f, 0, Hx("#ffd890"), 1.2f), Vector3.Zero, null, null, false);
        foreach (var o in new[] { new Vector3(0, 0.071f, 0), new Vector3(0.071f, 0.035f, 0.035f), new Vector3(0.071f, -0.035f, -0.035f), new Vector3(0, 0, 0.071f) })
            W3Prop(die, new SphereMesh { Radius = 0.013f, Height = 0.013f }, W3M(Hx("#c01a1a"), 0.4f, 0, Hx("#ff2020"), 2f), o, null, null, false);
        WSpin(die, "y", 4f); WBob(die, 0.03f, 2.4f);
        W3Light(Hx("#ffd890"), 1.6f, new Vector3(0, WStage + 0.35f, 0), 2.5f);
        W3Mist(-0.58f, Hx("#6a5a4a"), Hx("#1a140e"), 0.6f, 0.3f, 0.7f, 0.4f);
    }

    // ---------------------------------------------------------------- mystic & space

    void WNeoB(Random r)   // ringed gas giant, asteroid belt
    {
        W3Layer(W3Floor + 0.02f, W3SpaceFloor, false, ("neb_a", Hx("#1a0a14")), ("neb_b", Hx("#3a1a0a")), ("neb_c", Hx("#ffaa5a")));
        var grp = W3Group(new Vector3(0, W3Floor, 0));
        var giant = Shade("shader_type spatial;\n" + W3Noise + @"
varying vec3 lp;
void vertex() { lp = VERTEX; }
void fragment() {
  float b = lp.y * 9.0 + w3fbm(vec2(atan(lp.z, lp.x) * 2.0 + TIME * 0.04, lp.y * 6.0)) * 1.6;
  vec3 c = mix(vec3(0.75, 0.45, 0.25), vec3(0.98, 0.88, 0.7), 0.5 + 0.5 * sin(b * 2.6));
  c = mix(c, vec3(0.6, 0.25, 0.15), smoothstep(0.75, 0.9, w3n(vec2(atan(lp.z, lp.x) * 3.0, lp.y * 12.0))) * 0.5);
  ALBEDO = c; ROUGHNESS = 0.7;
  EMISSION = vec3(1.0, 0.6, 0.3) * pow(1.0 - abs(dot(NORMAL, VIEW)), 3.0) * 0.8;
}");
        var c = new Vector3(-0.6f, 0.55f, -0.6f);
        W3Prop(grp, new SphereMesh { Radius = 0.45f, Height = 0.9f, RadialSegments = 48, Rings = 24 }, giant, c);
        W3Prop(grp, new TorusMesh { InnerRadius = 0.6f, OuterRadius = 0.95f, Rings = 64, RingSegments = 4 }, W3M(new Color(0.85f, 0.75f, 0.6f, 0.55f), 0.6f, 0, Hx("#8a6a4a"), 0.3f, true), c, new Vector3(-18, 0, 12), new Vector3(1, 0.02f, 1), false);
        var belt = WPivot(grp, new Vector3(0.4f, 0.4f, 0));
        var rocks = new List<Transform3D>();
        for (int i = 0; i < 220; i++)
        {
            float a = Rf(r, 0, Mathf.Tau), rr = Rf(r, 1.8f, 2.4f), s = Rf(r, 0.01f, 0.045f);
            rocks.Add(new Transform3D(new Basis(new Vector3(Rf(r, -1, 1), 1, Rf(r, -1, 1)).Normalized(), Rf(r, 0, 6)).Scaled(new Vector3(s * 1.4f, s, s)), new Vector3(MathF.Cos(a) * rr, Rf(r, -0.06f, 0.06f), MathF.Sin(a) * rr * 0.75f)));
        }
        W3Many(belt, new SphereMesh { Radius = 1, Height = 2, RadialSegments = 6, Rings = 4 }, W3M(Hx("#6a5a50"), 0.95f), rocks);
        WSpin(belt, "y", 40f);
        W3Particles(2, new Color(1f, 0.9f, 0.8f, 0.8f), 80, 5f, 0.04f, 0.02f, -1.0f, -0.2f);
        W3Light(Hx("#ffd0a0"), 1.8f, new Vector3(1.5f, -0.2f, 0.6f), 6);
    }

    void WNeoC(Random r)   // alien crater world, Earth above
    {
        var g = new GroundSpec(GroundKind.Hills, W3Floor, 0.25f, 0.8f, 257, Hx("#4a4658"), Hx("#5a5668"), Hx("#7a7488"), Hx("#3a3848"));
        W3Ground(g);
        var grp = W3Group(new Vector3(0, W3Floor, 0));
        var rimM = W3M(Hx("#6a6478"), 0.9f);
        foreach (var p in W3Points(r, 10, 0.6f))
        {
            float s = Rf(r, 0.15f, 0.45f);
            W3Prop(grp, new TorusMesh { InnerRadius = s, OuterRadius = s * 1.25f, Rings = 32, RingSegments = 8 }, rimM, new Vector3(p.X, GroundH(g, p.X, p.Y) - W3Floor + 0.005f, p.Y), null, new Vector3(1, 0.3f, 1));
        }
        foreach (var p in W3Points(r, 14, 0.5f))
            W3Crystal(grp, new Vector3(p.X, GroundH(g, p.X, p.Y) - W3Floor - 0.02f, p.Y), Hx("#4ad8ff"), Rf(r, 0.12f, 0.3f), 0.04f, new Vector3(Rf(r, -25, 25), 0, Rf(r, -25, 25)), 1.6f);
        var earth = Shade("shader_type spatial;\n" + W3Noise + WPlanetCode);
        W3Prop(grp, new SphereMesh { Radius = 0.55f, Height = 1.1f, RadialSegments = 48, Rings = 24 }, earth, new Vector3(1.2f, 0.75f, -1.7f));
        W3Particles(2, new Color(0.8f, 0.9f, 1f, 0.8f), 60, 6f, 0.03f, 0.02f, -0.6f, -0.15f);
        W3Light(Hx("#c8d8ff"), 1.6f, new Vector3(1.0f, -0.2f, -1.2f), 6);
        W3Light(Hx("#4ad8ff"), 0.8f, new Vector3(-1.5f, -0.8f, 0.5f), 4);
    }

    void WPlasmaB(Random r)   // ball lightning over a cracked crystal floor
    {
        var g = new GroundSpec(GroundKind.Flat, W3Floor + 0.1f, 0.3f, 0.7f, 263, Hx("#140a20"), Hx("#1c1028"), Hx("#261634"), Hx("#100818"), Glow: Hx("#b060ff"), GlowAmt: 0.6f, Cracks: 0.5f);
        W3Ground(g);
        var grp = W3Group(new Vector3(0, W3Floor, 0));
        float gy = GroundH(g, 0, 0) - W3Floor;
        foreach (var p in W3Points(r, 16, 0.4f))
            W3Crystal(grp, new Vector3(p.X, gy - 0.02f, p.Y), Hx("#8a4aff"), Rf(r, 0.1f, 0.3f), 0.05f, new Vector3(Rf(r, -30, 30), 0, Rf(r, -30, 30)), 1.2f);
        var orb = W3M(Hx("#f0d8ff"), 0.3f, 0, Hx("#c080ff"), 5f);
        var bolt = W3M(Hx("#e0c0ff"), 0.3f, 0, Hx("#b080ff"), 5f);
        foreach (var p in W3Points(r, 6, 0.9f))
        {
            var o = WPivot(grp, new Vector3(p.X, Rf(r, 0.45f, 0.75f), p.Y));
            W3Prop(o, new SphereMesh { Radius = 0.07f, Height = 0.14f }, orb, Vector3.Zero, null, null, false);
            WBreathe(o, 1.25f, Rf(r, 0.8f, 1.4f));
            WBob(o, 0.05f, Rf(r, 3f, 5f));
            WFlicker(WBolt(o, Vector3.Zero, new Vector3(Rf(r, -0.2f, 0.2f), gy - o.Position.Y, Rf(r, -0.2f, 0.2f)), 7, 0.06f, bolt, r, 0.005f), 0.1f, Rf(r, 0.6f, 1.5f));
            var l = new OmniLight3D { LightColor = Hx("#b070ff"), LightEnergy = 1.2f, OmniRange = 1.2f, ShadowEnabled = false };
            o.AddChild(l);
        }
        W3Mist(-0.95f, Hx("#b060ff"), Hx("#1a0a2a"), 0.52f, 0.5f, 0.5f, 1.5f, 0.3f);
        W3Particles(2, new Color(0.8f, 0.5f, 1f, 0.9f), 100, 3f, 0.2f, 0.025f, -1.0f, -0.3f);
    }

    void WPlasmaC(Random r)   // tesla reactor
    {
        W3Layer(WStage + 0.01f, @"  vec2 f = fract(p / 0.25);
  float line = 1.0 - step(0.05, f.x) * step(f.x, 0.95) * step(0.05, f.y) * step(f.y, 0.95);
  float rr = length(p * vec2(0.8, 1.2));
  ALBEDO = vec3(0.06, 0.05, 0.08) + line * vec3(0.25, 0.12, 0.4) * (0.6 + 0.4 * sin(rr * 6.0 - TIME * 3.0));
  ALPHA = 1.0;");
        var grp = W3Group(new Vector3(0, WStage, 0));
        var metal = W3M(Hx("#6a6a72"), 0.3f, 0.85f); var copper = W3M(Hx("#b0663a"), 0.4f, 0.8f); var top = W3M(Hx("#c0c0c8"), 0.2f, 0.9f);
        var tops = new List<Vector3>();
        for (int i = 0; i < 6; i++)
        {
            float a = i / 6f * Mathf.Tau;
            var at = new Vector3(MathF.Cos(a) * 1.9f, 0, MathF.Sin(a) * 1.25f);
            W3Prop(grp, new CylinderMesh { TopRadius = 0.06f, BottomRadius = 0.1f, Height = 0.06f, RadialSegments = 12 }, metal, at + new Vector3(0, 0.03f, 0));
            W3Prop(grp, new CylinderMesh { TopRadius = 0.04f, BottomRadius = 0.04f, Height = 0.28f, RadialSegments = 12 }, copper, at + new Vector3(0, 0.2f, 0));
            W3Prop(grp, new TorusMesh { InnerRadius = 0.03f, OuterRadius = 0.08f, Rings = 24, RingSegments = 10 }, top, at + new Vector3(0, 0.36f, 0));
            tops.Add(at + new Vector3(0, 0.38f, 0));
        }
        var core = WPivot(grp, new Vector3(0, 0.28f, 0));
        W3Prop(core, new SphereMesh { Radius = 0.12f, Height = 0.24f }, W3M(Hx("#f0d8ff"), 0.3f, 0, Hx("#c080ff"), 6f), Vector3.Zero, null, null, false);
        W3Prop(core, new TorusMesh { InnerRadius = 0.17f, OuterRadius = 0.19f, Rings = 32, RingSegments = 6 }, top, Vector3.Zero, new Vector3(70, 0, 0));
        WBreathe(core, 1.12f, 1.2f);
        WSpin(core, "y", 3f);
        var bolt = W3M(Hx("#e8d0ff"), 0.3f, 0, Hx("#c090ff"), 6f);
        for (int i = 0; i < 6; i++)
        {
            WFlicker(WBolt(grp, tops[i], tops[(i + 1) % 6], 8, 0.08f, bolt, r, 0.006f), 0.12f, 0.5f + i * 0.21f);
            WFlicker(WBolt(grp, tops[i], core.Position, 7, 0.06f, bolt, r, 0.006f), 0.1f, 0.8f + i * 0.33f);
        }
        W3Particles(2, new Color(0.8f, 0.5f, 1f, 0.9f), 80, 3f, 0.15f, 0.025f, -0.55f, -0.2f);
        W3Light(Hx("#a060ff"), 2.4f, new Vector3(0, WStage + 0.3f, 0), 5);
    }

    void WFusionB(Random r)   // two vortices spiralling into one
    {
        W3Layer(W3Floor + 0.02f, W3SpaceFloor, false, ("neb_a", Hx("#0a0410")), ("neb_b", Hx("#14081a")), ("neb_c", Hx("#4a2a6a")));
        W3Layer(-0.45f, @"  vec2 q = p - vec2(0.0, -0.3);
  float rr = length(q * vec2(0.85, 1.2)), a = atan(q.y, q.x);
  float s1 = fract(a / 6.2832 * 2.0 + log(rr + 0.05) * 1.1 - TIME * 0.22);
  float s2 = fract(a / 6.2832 * 2.0 + log(rr + 0.05) * 1.1 - TIME * 0.22 + 0.5);
  float arm1 = smoothstep(0.22, 0.0, abs(s1 - 0.5)), arm2 = smoothstep(0.22, 0.0, abs(s2 - 0.5));
  float fade = smoothstep(3.0, 0.3, rr);
  vec3 c = vec3(1.0, 0.25, 0.15) * arm1 + vec3(0.2, 0.45, 1.0) * arm2 + vec3(1.0, 0.85, 1.0) * smoothstep(0.45, 0.0, rr) * 1.4;
  ALBEDO = c;
  ALPHA = (max(arm1, arm2) * 0.8 * fade + smoothstep(0.45, 0.0, rr));", true);
        W3Particles(2, new Color(1f, 0.4f, 0.3f, 0.9f), 80, 4f, 0.15f, 0.03f, -0.7f, -0.3f);
        W3Particles(2, new Color(0.4f, 0.6f, 1f, 0.9f), 80, 4f, 0.15f, 0.03f, -0.7f, -0.3f);
        W3Light(Hx("#ff4a3a"), 1.4f, new Vector3(-1.2f, -0.5f, -0.3f), 4);
        W3Light(Hx("#3a6aff"), 1.4f, new Vector3(1.2f, -0.5f, -0.3f), 4);
        W3Light(Hx("#ffd8ff"), 1.4f, new Vector3(0, -0.4f, -0.3f), 3);
    }

    void WFusionC(Random r)   // the standing ring portal
    {
        w3NoRamp = true;   // a deeper floor so the ring can stand tall
        const float F = -0.95f;
        W3Layer(F + 0.01f, @"  vec2 cell = fract(p / 0.3);
  float line = 1.0 - step(0.04, cell.x) * step(cell.x, 0.96) * step(0.04, cell.y) * step(cell.y, 0.96);
  float toward = smoothstep(2.5, 0.0, length(p - vec2(0.0, -0.9)));
  ALBEDO = mix(vec3(0.03, 0.02, 0.05), vec3(0.6, 0.3, 1.0) * (0.6 + 0.6 * toward), line);
  ALPHA = 1.0;");
        var grp = W3Group(new Vector3(0, F, 0));
        var c = new Vector3(0, 0.46f, -0.9f);
        var gold = W3M(Hx("#c8a0ff"), 0.2f, 0.9f, Hx("#8a4aff"), 1.2f);
        W3Prop(grp, new TorusMesh { InnerRadius = 0.36f, OuterRadius = 0.43f, Rings = 64, RingSegments = 12 }, gold, c, new Vector3(90, 0, 0));
        var disk = WPivot(grp, c);
        W3Prop(disk, new QuadMesh { Size = new Vector2(0.74f, 0.74f) }, WSwirlMat(Hx("#5a2aff"), Hx("#ff6ad8"), 0.5f), Vector3.Zero, null, null, false);
        var dark = W3M(Hx("#1a1424"), 0.6f, 0.3f);
        foreach (var s in new[] { -1, 1 })
        {
            W3Prop(grp, new BoxMesh { Size = new Vector3(0.1f, 0.08f, 0.16f) }, dark, c + new Vector3(s * 0.38f, -0.42f, 0));
            for (int i = 0; i < 3; i++)
            {
                var at = new Vector3(s * (0.8f + i * 0.7f), 0, -0.6f + i * 0.5f);
                W3Prop(grp, new CylinderMesh { TopRadius = 0.04f, BottomRadius = 0.05f, Height = 0.3f, RadialSegments = 8 }, dark, at + new Vector3(0, 0.15f, 0));
                W3Prop(grp, new SphereMesh { Radius = 0.035f, Height = 0.07f }, W3M(Hx("#c08aff"), 0.3f, 0, Hx("#a060ff"), 3f), at + new Vector3(0, 0.33f, 0), null, null, false);
            }
        }
        W3Particles(2, new Color(0.8f, 0.5f, 1f, 0.9f), 140, 2.5f, 0.3f, 0.025f, -0.9f, -0.3f, 2f, new Vector3(0, 0, -1));
        W3Light(Hx("#a060ff"), 2.2f, c + new Vector3(0, F, 0.3f), 3.5f);
        W3Light(Hx("#ff6ad8"), 0.8f, new Vector3(0, -0.3f, 0.8f), 5);
    }

    const string WSealBody = @"  vec2 q = p * vec2(1.0, 1.35) / seal_r;
  float rr = length(q), a = atan(q.y, q.x);
  float glow = smoothstep(0.03, 0.0, abs(rr - 1.95)) + smoothstep(0.02, 0.0, abs(rr - 1.75));
  for (int k = 0; k < 6; k++) {
    float ang = float(k) * 1.0472 + (k < 3 ? 0.0 : 0.5236) + TIME * 0.03;
    glow += smoothstep(0.025, 0.0, abs(dot(q, vec2(cos(ang), sin(ang))) - 0.875)) * step(rr, 1.76);
  }
  glow += smoothstep(0.02, 0.0, abs(rr - 1.85)) * step(0.5, fract(a * 9.0 + TIME * 0.1)) * 0.7;
  ALBEDO = vec3(0.2, 1.0, 0.45) * (1.5 + 0.4 * sin(TIME * 2.0));
  ALPHA = clamp(glow, 0.0, 1.0) + exp(-abs(rr - 1.9) * 5.0) * 0.15;";

    void WSealB(Random r)   // seal in a ring of standing stones
    {
        w3NoRamp = true;   // the seal lies flat on the ground
        var g = new GroundSpec(GroundKind.Hills, W3Floor + 0.05f, 0.15f, 0.6f, 269, Hx("#141a14"), Hx("#1c241c"), Hx("#263026"), Hx("#121612"), Grass: 0.3f);
        W3Ground(g);
        W3Layer(-0.98f, WSealBody, true, ("seal_r", 0.75f));
        var grp = W3Group(new Vector3(0, W3Floor, 0));
        var stone = W3M(Hx("#4a4e4a"), 0.9f);
        for (int i = 0; i < 12; i++)
        {
            float a = i / 12f * Mathf.Tau;
            var at = new Vector3(MathF.Cos(a) * 2.0f, 0, MathF.Sin(a) * 1.45f);
            at.Y = GroundH(g, at.X, at.Z) - W3Floor;
            float h = Rf(r, 0.4f, 0.6f);
            W3Prop(grp, new BoxMesh { Size = new Vector3(0.16f, h, 0.1f) }, stone, at + new Vector3(0, h / 2, 0), new Vector3(Rf(r, -5, 5), -a * 57.3f + 90, Rf(r, -5, 5)));
            W3Particles(0, new Color(0.3f, 1f, 0.5f, 1f), 22, 0.9f, 0.22f, 0.03f, at.Y + W3Floor + h, at.Y + W3Floor + h + 0.04f, 0, null, new Vector2(at.X, at.Z), new Vector2(0.04f, 0.03f));
            W3Prop(grp, new SphereMesh { Radius = 0.035f, Height = 0.07f }, W3M(Hx("#5aff7a"), 0.3f, 0, Hx("#3aff6a"), 4f), at + new Vector3(0, h + 0.03f, 0), null, null, false);
        }
        var alt = new Vector3(0, GroundH(g, 0, 0) - W3Floor, 0);
        W3Prop(grp, new BoxMesh { Size = new Vector3(0.4f, 0.12f, 0.26f) }, stone, alt + new Vector3(0, 0.06f, 0));
        W3Mist(-0.95f, Hx("#3aff7a"), Hx("#0a2a14"), 0.55f, 0.3f, 0.5f, 1.0f, 0.3f);
        W3Light(Hx("#3aff6a"), 2.0f, new Vector3(0, -0.7f, 0), 5);
    }

    void WSealC(Random r)   // the seal cracked into the earth, rocks lifting
    {
        w3NoRamp = true;   // the seal lies flat on the ground
        var g = new GroundSpec(GroundKind.Dunes, W3Floor + 0.05f, 0.2f, 0.7f, 271, Hx("#2a241c"), Hx("#3a3024"), Hx("#4a3e2e"), Hx("#221c16"), Glow: Hx("#3aff6a"), GlowAmt: 0.22f, Cracks: 1);
        W3Ground(g);
        W3Layer(-0.95f, WSealBody.Replace("(1.5 + 0.4 * sin(TIME * 2.0))", "(1.2 + 0.8 * step(0.7, fract(sin(floor(TIME * 8.0)) * 43758.5)))"), true, ("seal_r", 1.0f));
        var grp = W3Group(new Vector3(0, W3Floor, 0));
        var rock = W3M(Hx("#3a3228"), 0.9f, 0, Hx("#1a4a22"), 0.3f);
        foreach (var p in W3Points(r, 22, 0.5f))
        {
            var rp = WPivot(grp, new Vector3(p.X, Rf(r, 0.25f, 0.85f), p.Y));
            float s = Rf(r, 0.04f, 0.12f);
            W3Prop(rp, new BoxMesh { Size = new Vector3(s * 1.4f, s, s * 1.1f) }, rock, Vector3.Zero, new Vector3(Rf(r, 0, 90), Rf(r, 0, 90), Rf(r, 0, 90)));
            WBob(rp, Rf(r, 0.04f, 0.1f), Rf(r, 3f, 6f));
            WSpin(rp, "y", Rf(r, 6f, 14f) * (r.NextDouble() < 0.5 ? 1 : -1));
        }
        W3Particles(0, new Color(0.3f, 1f, 0.5f, 0.9f), 180, 3f, 0.3f, 0.03f, -1.0f, -0.6f);
        W3Light(Hx("#3aff6a"), 2.6f, new Vector3(0, -0.75f, 0), 6);
    }
}
