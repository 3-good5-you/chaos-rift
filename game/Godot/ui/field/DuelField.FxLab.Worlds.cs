using Godot;
using PoC.Engine;

namespace PoC.Game.UI;

/// Every Field Spell's 3D world (2026-11-23 overnight run), built with the diorama kit (DuelField.FxLab.WorldKit.cs)
/// after Umi and Mountain were locked: inside the field's outer edge, the mat breaking away (shatter), each world
/// composed after its card's illustration. Lab rows 601+ by category; the user tests them all the next day.
public partial class DuelField
{
    sealed record WorldDef(string Category, string Look, Action<Random> Build);

    Dictionary<string, WorldDef>? worlds;

    Dictionary<string, WorldDef> Worlds() => worlds ??= new()
    {
        // ---------------------------------------------------------------- water
        ["Umiiruka"] = new("WATER", "a bright sea under a high sun, big rolling waves, a dolphin leaping", r => WUmiiruka(r)),
        ["A Legendary Ocean"] = new("WATER", "down on the seabed: a drowned city of columns and arches, light shafts and bubbles from above", r => WLegendaryOcean(r)),
        // ---------------------------------------------------------------- nature
        ["Sogen"] = new("NATURE", "open grassland moving in the wind, flowers, a copse and hills at the far end", r => WSogen(r)),
        ["Forest"] = new("NATURE", "a dense forest of pines and broadleaf trees, light shafts, fireflies", r => WForest(r)),
        ["Gaia Power"] = new("NATURE", "a giant ancient tree with spreading roots over lush hills, rising green sparks", r => WGaia(r)),
        ["Jurassic World"] = new("NATURE", "jungle hills round a smoking volcano and a lake, palms", r => WJurassic(r)),
        ["Rising Air Current"] = new("NATURE", "open sky: layers of cloud far below, floating rock islets, wind racing through", r => WAirCurrent(r)),
        // ---------------------------------------------------------------- desert & fire
        ["Wasteland"] = new("DESERT & FIRE", "cracked brown badlands, flat-topped mesas, dust on the wind", r => WWasteland(r)),
        ["Necrovalley"] = new("DESERT & FIRE", "a deep canyon from you to the far end, sheer walls, a low sun and far pyramids", r => WNecrovalley(r)),
        ["Mausoleum of the Emperor"] = new("DESERT & FIRE", "a sand temple: stairs up to a burning altar between two obelisks", r => WMausoleum(r)),
        ["Molten Destruction"] = new("DESERT & FIRE", "an erupting volcano, lava rivers glowing through black rock, ash and embers", r => WMolten(r)),
        ["Mound of the Bound Creator"] = new("DESERT & FIRE", "stone pillars binding a burning sun with giant chains, storm light", r => WMound(r)),
        // ---------------------------------------------------------------- dark
        ["Yami"] = new("DARK", "a black abyss, crimson claws reaching from the far side, rose mist below", r => WYami(r)),
        ["Pandemonium"] = new("DARK", "a hellscape of green twisted spires over lava, red smoke, embers", r => WPandemonium(r)),
        ["Fallen Paradise"] = new("DARK", "a giant dead tree with glowing eyes in its branches, violet fog, a red apple", r => WFallenParadise(r)),
        ["Dark Sanctuary"] = new("DARK", "a crimson castle of spires on a dark hill, watching eyes, red mist", r => WDarkSanctuary(r)),
        ["Spider Web"] = new("DARK", "a giant web strung over a dark cave floor, violet crystals jutting up", r => WSpiderWeb(r)),
        ["Venom Swamp"] = new("DARK", "a poison swamp: green murky water, dead trees, bubbling, low mist", r => WVenomSwamp(r)),
        ["Advanced Dark"] = new("DARK", "a dark void swirling with rainbow light, seven crystals in an arc", r => WAdvancedDark(r)),
        // ---------------------------------------------------------------- light & sky
        ["The Sanctuary in the Sky"] = new("LIGHT & SKY", "a temple on a floating island above a sea of cloud, golden light", r => WSanctuary(r)),
        ["Chorus of Sanctuary"] = new("LIGHT & SKY", "a heaven of cloud, rose bushes along your edge, golden halos singing above", r => WChorus(r)),
        ["Luminous Spark"] = new("LIGHT & SKY", "a white-hot field split by racing red and black light streaks, sparks", r => WLuminous(r)),
        ["Light Barrier"] = new("LIGHT & SKY", "a golden orb floating in a ring of light curtains over a shining floor", r => WLightBarrier(r)),
        ["Clear World"] = new("LIGHT & SKY", "a great crystal hanging over a pale mirror floor, rays of light, bubbles", r => WClearWorld(r)),
        // ---------------------------------------------------------------- city
        ["Dark City"] = new("CITY", "a dark city at night under rain, lit windows, wet streets", r => WCity(r, 0)),
        ["Skyscraper"] = new("CITY", "towering skyscrapers by moonlight, searchlights sweeping the sky", r => WCity(r, 1)),
        ["Skyscraper 2 - Hero City"] = new("CITY", "a bright future city of white towers, domes and a hero tower in the middle", r => WCity(r, 2)),
        ["Clock Tower Prison"] = new("CITY", "a gothic old town at night round a great clock tower whose hands turn", r => WCity(r, 3)),
        // ---------------------------------------------------------------- ruins & castles
        ["Ancient City - Rainbow Ruins"] = new("RUINS & CASTLES", "a ruined colosseum, two broken columns, a rainbow arching over", r => WRainbowRuins(r)),
        ["Golden Castle of Stromberg"] = new("RUINS & CASTLES", "a shining golden castle with spires on green hills", r => WGoldenCastle(r)),
        ["Toon Kingdom"] = new("RUINS & CASTLES", "a cartoon castle standing on an open storybook, a burst of colour", r => WToonKingdom(r)),
        ["Dice Dungeon"] = new("RUINS & CASTLES", "a dungeon floor of glowing tiles, giant dice and torch-lit walls", r => WDiceDungeon(r)),
        // ---------------------------------------------------------------- mystic & space
        ["Neo Space"] = new("MYSTIC & SPACE", "deep space full of stars and colour, a planet hanging in it", r => WNeoSpace(r)),
        ["Mystic Plasma Zone"] = new("MYSTIC & SPACE", "a violet void of swirling plasma storms and lightning", r => WPlasma(r)),
        ["Fusion Gate"] = new("MYSTIC & SPACE", "a neon grid floor under a turning violet vortex", r => WFusionGate(r)),
        ["The Seal of Orichalcos"] = new("MYSTIC & SPACE", "the green seal burning on a dark floor, its light rising", r => WOrichalcos(r)),
    };

    void WorldRows(Action<string, string, (string, Func<Task>)[]> add)
    {
        WorldArtRows(add);
        int n = 601;
        foreach (var cat in new[] { "WATER", "NATURE", "DESERT & FIRE", "DARK", "LIGHT & SKY", "CITY", "RUINS & CASTLES", "MYSTIC & SPACE" })
            foreach (var (name, def) in Worlds().Where(kv => kv.Value.Category == cat).OrderBy(kv => kv.Key, StringComparer.OrdinalIgnoreCase))
            {
                string card = name;
                if (ArtLocked.ContainsKey(card)) { n++; continue; }   // has its locked painting (590+ rows); numbers stay put
                var opts = new List<(string, Func<Task>)> { ($"A · {def.Look}", () => WShow(card, 0)) };
                if (WorldAlts().TryGetValue(card, out var alts))
                    for (int i = 0; i < alts.Length; i++) { int v = i + 1; opts.Add(($"{(char)('A' + v)} · {alts[i].Look}", () => WShow(card, v))); }
                add($"FIELD SPELL WORLDS · {cat}", $"{n++}  {card}", opts.ToArray());
            }
    }

    /// The Field Spell to your Field Zone, the mat shatters (sound picked in 503 later), the world rises in the opening.
    async Task WShow(string card, int variant = 0)
    {
        var hidden = new List<Node3D>();
        var restore = new List<Action>();
        void Hide(Node3D? n) { if (n != null && n.Visible) { n.Visible = false; hidden.Add(n); } }
        w3Rise.Clear(); w3Grow.Clear(); w3Fx.Clear(); w3NoRamp = variant == 0 && card is "Dice Dungeon" or "Toon Kingdom";   // B/C builders set it themselves
        try
        {
            var def = Worlds()[card];
            var (look, build) = variant == 0 ? (def.Look, def.Build) : WorldAlts()[card][variant - 1];
            R3Note($"{card} · {(char)('A' + variant)} · {look}");
            var v = Of(0, card);
            Place(v, HandOf(0, 0, 1, true));
            await Wait(0.35);
            Move(v, FieldSt(0), 0, 0.45f, 0.6f);
            Cue("flip_st");
            await Wait(0.6);
            var mask = W3Frame(W3Floor, 1, ZonePos(Loc.Field, 0, 0), Hide, restore);
            build(new Random(card.GetHashCode() & 0x7fff));
            R3Tween(mask, "reveal", 0, 1, 1.4, Tween.TransitionType.Sine);
            Sfx("SE_FIELD_MAT032_PHASE4_P");
            foreach (var m in w3Rise) R3Tween(m, "rise", 0, 1, 2.6, Tween.TransitionType.Cubic);
            foreach (var g in w3Grow) g.CreateTween().TweenProperty(g, "scale", Vector3.One, 2.2).SetDelay(0.5).SetTrans(Tween.TransitionType.Cubic).SetEase(Tween.EaseType.Out);
            After(1.6, () => { foreach (var p in w3Fx) if (IsInstanceValid(p)) p.Emitting = true; });
            await Wait(11.0);
        }
        finally
        {
            foreach (var r in restore) r();
            foreach (var n in hidden) if (IsInstanceValid(n)) n.Visible = true;
        }
    }

    static Color Hx(string hex) => new(hex);
    const float CityFloor = -0.7f;   // cities stand on a shallower floor: deep, they read as dots

    // ---------------------------------------------------------------- water

    void WUmiiruka(Random r)
    {
        W3Water(-0.45f, 0.5f, Hx("#05214a"), Hx("#1a86a8"), Hx("#3f82d0"), Hx("#dcecf6"), 0.35f, 1.8f, Hx("#fff6dc"));
        // the dolphin: leaps in an arc across the field again and again
        var body = W3M(Hx("#4f6f8c"), 0.35f, 0.1f);
        var belly = W3M(Hx("#d8e4ec"), 0.4f);
        var d = Tmp(new Node3D(), world);
        var torso = W3Prop(d, new CapsuleMesh { Radius = 0.055f, Height = 0.34f, RadialSegments = 12, Rings = 4 }, body, Vector3.Zero, new Vector3(0, 0, 90));
        W3Prop(d, new CapsuleMesh { Radius = 0.04f, Height = 0.22f }, belly, new Vector3(0.02f, -0.02f, 0), new Vector3(0, 0, 90));
        W3Prop(d, new PrismMesh { Size = new Vector3(0.08f, 0.07f, 0.012f) }, body, new Vector3(-0.01f, 0.07f, 0), new Vector3(0, 0, -20));
        W3Prop(d, new BoxMesh { Size = new Vector3(0.04f, 0.012f, 0.13f) }, body, new Vector3(-0.19f, 0, 0));
        W3Prop(d, new CapsuleMesh { Radius = 0.02f, Height = 0.08f }, body, new Vector3(0.19f, -0.005f, 0), new Vector3(0, 0, 90));
        d.Visible = false;
        _ = WDolphin(d);
    }

    async Task WDolphin(Node3D d)
    {
        await Wait(2.4);
        var rnd = new Random(5);
        for (int i = 0; i < 6 && IsInstanceValid(d); i++)
        {
            float x0 = (float)(rnd.NextDouble() * 2.4 - 2.2), z = (float)(rnd.NextDouble() * 2.4 - 1.2), len = 1.6f;
            d.Visible = true;
            var tw = d.CreateTween();
            tw.TweenMethod(Callable.From<float>(t =>
            {
                if (!IsInstanceValid(d)) return;
                float x = x0 + t * len, y = -0.5f + MathF.Sin(t * Mathf.Pi) * 0.4f;
                float slope = MathF.Cos(t * Mathf.Pi) * 0.4f * Mathf.Pi / len;
                d.Position = new Vector3(x, y, z);
                d.Rotation = new Vector3(0, 0, MathF.Atan(slope));
            }), 0f, 1f, 1.3f).SetTrans(Tween.TransitionType.Linear);
            await Wait(1.3);
            if (!IsInstanceValid(d)) return;
            d.Visible = false;
            await Wait(1.2 + rnd.NextDouble());
        }
    }

    void WLegendaryOcean(Random r)
    {
        var g = new GroundSpec(GroundKind.Hills, W3Floor, 0.3f, 0.6f, 4, Hx("#3f5a5e"), Hx("#566f6e"), Hx("#7c8f84"), Hx("#34484c"));
        W3Ground(g);
        // the drowned city: rows of columns, broken arches, a stepped plinth in the middle
        var grp = W3Group(new Vector3(0, W3Floor, 0));
        var stone = W3M(Hx("#8a9d98"), 0.85f);
        var stoneDark = W3M(Hx("#5f7270"), 0.9f);
        for (int row = -1; row <= 1; row += 2)
            for (int i = 0; i < 9; i++)
            {
                float x = -2.6f + i * 0.65f, z = row * 1.25f;
                float y = GroundH(g, x, z) - W3Floor;
                float h = 0.35f + (float)r.NextDouble() * 0.45f;
                if (r.NextDouble() < 0.25) h *= 0.5f;   // broken
                W3Prop(grp, new CylinderMesh { TopRadius = 0.05f, BottomRadius = 0.06f, Height = h, RadialSegments = 10 }, stone, new Vector3(x, y + h / 2, z));
                if (h > 0.4f) W3Prop(grp, new BoxMesh { Size = new Vector3(0.16f, 0.04f, 0.16f) }, stoneDark, new Vector3(x, y + h + 0.02f, z));
            }
        for (int s = 0; s < 3; s++) W3Prop(grp, new BoxMesh { Size = new Vector3(1.6f - s * 0.4f, 0.08f, 1.0f - s * 0.25f) }, s % 2 == 0 ? stone : stoneDark, new Vector3(0.2f, GroundH(g, 0.2f, 0) - W3Floor + 0.04f + s * 0.08f, 0));
        foreach (var (x, z) in new[] { (-1.6f, 0.2f), (1.9f, -0.3f) })
        {
            float y = GroundH(g, x, z) - W3Floor;
            W3Prop(grp, new TorusMesh { InnerRadius = 0.22f, OuterRadius = 0.3f, Rings = 16, RingSegments = 6 }, stone, new Vector3(x, y + 0.08f, z), new Vector3(90, 0, 0));
        }
        W3Rocks(g, r, 60, Hx("#7d918c"));
        // the water above: a blue veil with moving caustics, shafts of light, bubbles
        W3Layer(-0.08f, @"  float c = pow(1.0 - abs(w3fbm(p * 2.2 + TIME * 0.12) * 2.0 - 1.0), 8.0) + pow(1.0 - abs(w3fbm(p * 3.4 - TIME * 0.09 + 4.0) * 2.0 - 1.0), 10.0) * 0.6;
  ALBEDO = mix(vec3(0.0, 0.06, 0.1), vec3(0.35, 0.8, 0.9), c * 0.6);
  ALPHA = 0.06 + c * 0.16;");
        W3Particles(3, new Color(0.8f, 0.95f, 1f, 0.7f), 120, 4f, 0.18f, 0.035f, -1.0f, -0.2f);
        W3Light(Hx("#3fb6d6"), 1.2f, new Vector3(0, -0.4f, 0), 6);
    }

    // ---------------------------------------------------------------- nature

    void WSogen(Random r)
    {
        var g = new GroundSpec(GroundKind.Plains, W3Floor + 0.25f, 0.75f, 0.5f, 2, Hx("#2c5a1c"), Hx("#3f7426"), Hx("#5f8f3a"), Hx("#3a4a26"), Grass: 1);
        W3Ground(g);
        var grp = W3Group(new Vector3(0, W3Floor, 0));
        var xf = new List<Transform3D>(); var xf2 = new List<Transform3D>();
        foreach (var p in W3Points(r, 1100, 0.25f))
        {
            float y = GroundH(g, p.X, p.Y) - W3Floor;
            (r.NextDouble() < 0.7 ? xf : xf2).Add(new Transform3D(Basis.Identity.Scaled(Vector3.One * (0.6f + (float)r.NextDouble() * 0.6f)), new Vector3(p.X, y + 0.008f, p.Y)));
        }
        var flower = new SphereMesh { Radius = 0.012f, Height = 0.018f, RadialSegments = 5, Rings = 3 };
        W3Many(grp, flower, W3M(Hx("#f6f2e6"), 0.6f), xf, false);
        W3Many(grp, flower, W3M(Hx("#ffd23a"), 0.6f), xf2, false);
        W3Trees(g, r, 14, 1, Hx("#2f6a22"), Hx("#4a3424"), 1.1f, (x, z) => z < -1.0f && x > 0.6f);
        W3Particles(2, new Color(1f, 0.95f, 0.7f, 0.7f), 40, 6f, 0.1f, 0.03f, -0.7f, -0.3f);
    }

    void WForest(Random r)
    {
        var g = new GroundSpec(GroundKind.Hills, W3Floor, 0.55f, 0.55f, 7, Hx("#16260f"), Hx("#22381a"), Hx("#33502a"), Hx("#2e2618"));
        W3Ground(g);
        W3Trees(g, r, 320, 0, Hx("#163a1c"), Hx("#3a2a1c"), 2.2f);
        W3Trees(g, r, 110, 1, Hx("#2d5a20"), Hx("#4a3424"), 2.0f);
        W3Particles(2, new Color(0.85f, 1f, 0.45f, 0.9f), 90, 5f, 0.08f, 0.03f, -0.9f, -0.3f);
        W3Mist(-0.8f, Hx("#c8d8c0"), Hx("#7a907a"), 0.6f, 0.3f, 0.7f);
    }

    void WGaia(Random r)
    {
        var g = new GroundSpec(GroundKind.Hills, W3Floor, 0.45f, 0.5f, 11, Hx("#1f3a18"), Hx("#2c5020"), Hx("#46702e"), Hx("#3a2e20"), Grass: 0.5f);
        W3Ground(g);
        var grp = W3Group(new Vector3(0, W3Floor, 0));
        var bark = W3M(Hx("#6a4a30"), 0.9f);
        float y0 = GroundH(g, 0, 0) - W3Floor;
        W3Prop(grp, new CylinderMesh { TopRadius = 0.16f, BottomRadius = 0.3f, Height = 0.55f, RadialSegments = 14 }, bark, new Vector3(0, y0 + 0.27f, 0));
        for (int i = 0; i < 9; i++)
        {
            float a = i / 9f * Mathf.Tau;
            W3Prop(grp, new CylinderMesh { TopRadius = 0.03f, BottomRadius = 0.09f, Height = 0.55f, RadialSegments = 8 }, bark, new Vector3(MathF.Cos(a) * 0.32f, y0 + 0.05f, MathF.Sin(a) * 0.32f), new Vector3(0, -a * 57.3f, 72));
            W3Prop(grp, new CylinderMesh { TopRadius = 0.02f, BottomRadius = 0.07f, Height = 0.5f, RadialSegments = 7 }, bark, new Vector3(MathF.Cos(a) * 0.22f, y0 + 0.62f, MathF.Sin(a) * 0.22f), new Vector3(0, -a * 57.3f, -55));
        }
        var leaves = new List<Transform3D>();
        for (int i = 0; i < 46; i++)
        {
            float a = (float)r.NextDouble() * Mathf.Tau, rr = 0.2f + (float)r.NextDouble() * 0.85f;
            float s = 0.5f + (float)r.NextDouble() * 0.6f;
            leaves.Add(new Transform3D(Basis.Identity.Scaled(new Vector3(s * 1.3f, s * 0.7f, s * 1.3f)), new Vector3(MathF.Cos(a) * rr * 1.3f, y0 + 0.78f + (float)r.NextDouble() * 0.15f, MathF.Sin(a) * rr)));
        }
        W3Many(grp, new SphereMesh { Radius = 0.2f, Height = 0.3f, RadialSegments = 10, Rings = 6 }, W3M(Hx("#2f6a22"), 0.85f), leaves);
        W3Trees(g, r, 40, 1, Hx("#3b7a26"), Hx("#4a3424"), 0.9f, (x, z) => new Vector2(x, z).Length() > 1.6f);
        W3Particles(0, new Color(0.6f, 1f, 0.45f, 0.9f), 120, 3.5f, 0.12f, 0.03f, -0.9f, -0.3f);
        W3Light(Hx("#9cff6a"), 1.4f, new Vector3(0, -0.4f, 0), 4);
    }

    void WJurassic(Random r)
    {
        var g = new GroundSpec(GroundKind.Volcano, W3Floor, 1.15f, 0.6f, 3, Hx("#1f3a16"), Hx("#2c4a1e"), Hx("#3a3026"), Hx("#4a3a2c"), Center: new Vector2(2.0f, -0.8f), Radius: 1.35f);
        W3Ground(g);
        W3Water(W3Floor + 0.12f, 0.08f, Hx("#0a2a2a"), Hx("#2a7a6a"), Hx("#6a9ab0"), Hx("#cce0e0"));
        W3Trees(g, r, 70, 3, Hx("#3f7a2a"), Hx("#6a5030"), 1.0f, (x, z) => new Vector2(x - 2.0f, z + 0.8f).Length() > 1.0f && GroundH(g, x, z) > W3Floor + 0.24f);
        W3Trees(g, r, 60, 1, Hx("#2a5a1e"), Hx("#4a3424"), 1.0f, (x, z) => new Vector2(x - 2.0f, z + 0.8f).Length() > 1.1f && GroundH(g, x, z) > W3Floor + 0.24f);
        W3Particles(0, new Color(0.5f, 0.48f, 0.46f, 0.6f), 60, 4f, 0.15f, 0.18f, -0.4f, -0.2f, 0, null, new Vector2(2.0f, -0.8f), new Vector2(0.15f, 0.15f));
        W3Particles(0, new Color(1f, 0.55f, 0.15f, 1f), 40, 1.5f, 0.3f, 0.025f, -0.45f, -0.3f, 0, null, new Vector2(2.0f, -0.8f), new Vector2(0.12f, 0.12f));
        W3Light(Hx("#ff7a2a"), 1.5f, new Vector3(2.0f, -0.3f, -0.8f), 1.5f);
    }

    void WAirCurrent(Random r)
    {
        W3Layer(W3Floor + 0.02f, @"  ALBEDO = mix(vec3(0.16, 0.36, 0.7), vec3(0.55, 0.75, 0.95), smoothstep(-2.5, 2.5, p.y));
  ALPHA = 1.0;");
        W3Mist(-1.0f, Hx("#ffffff"), Hx("#9fb6d0"), 0.42f, 0.95f, 0.45f, 0.6f);
        W3Mist(-0.7f, Hx("#ffffff"), Hx("#b0c4dc"), 0.55f, 0.85f, 0.55f, 1.2f);
        W3Mist(-0.3f, Hx("#ffffff"), Hx("#c4d4e6"), 0.66f, 0.6f, 0.7f, 2.2f);
        var grp = W3Group(new Vector3(0, W3Floor, 0));
        var rock = W3M(Hx("#6a5a4a"), 0.9f); var grass = W3M(Hx("#5a9a3a"), 0.85f);
        foreach (var p in W3Points(r, 6, 0.8f))
        {
            float s = 0.6f + (float)r.NextDouble() * 0.6f, y = 0.55f + (float)r.NextDouble() * 0.25f;
            W3Prop(grp, new CylinderMesh { TopRadius = 0.2f * s, BottomRadius = 0.02f, Height = 0.3f * s, RadialSegments = 8 }, rock, new Vector3(p.X, y, p.Y));
            W3Prop(grp, new CylinderMesh { TopRadius = 0.2f * s, BottomRadius = 0.2f * s, Height = 0.02f, RadialSegments = 8 }, grass, new Vector3(p.X, y + 0.16f * s, p.Y));
        }
        W3Particles(2, new Color(1, 1, 1, 0.55f), 140, 1.4f, 2.2f, 0.02f, -0.8f, -0.2f, 6f, new Vector3(1, 0.05f, -0.2f));
    }

    // ---------------------------------------------------------------- desert & fire

    void WWasteland(Random r)
    {
        var g = new GroundSpec(GroundKind.Dunes, W3Floor, 0.35f, 0.7f, 5, Hx("#5a3a22"), Hx("#7a5232"), Hx("#9a7048"), Hx("#4a3020"), Cracks: 1);
        W3Ground(g);
        var grp = W3Group(new Vector3(0, W3Floor, 0));
        var rock = W3M(Hx("#7a5236"), 0.95f); var rock2 = W3M(Hx("#5a3c28"), 0.95f);
        foreach (var p in W3Points(r, 7, 0.6f))
        {
            float y = GroundH(g, p.X, p.Y) - W3Floor, h = 0.3f + (float)r.NextDouble() * 0.45f, w = 0.18f + (float)r.NextDouble() * 0.25f;
            if (y + h > W3Top - W3Floor) h = W3Top - W3Floor - y - 0.02f;
            W3Prop(grp, new CylinderMesh { TopRadius = w * 0.8f, BottomRadius = w, Height = h, RadialSegments = 9, Rings = 3 }, rock, new Vector3(p.X, y + h / 2, p.Y));
            W3Prop(grp, new CylinderMesh { TopRadius = w * 0.82f, BottomRadius = w * 0.82f, Height = 0.02f, RadialSegments = 9 }, rock2, new Vector3(p.X, y + h, p.Y));
        }
        W3Rocks(g, r, 90, Hx("#6a4a32"));
        W3Trees(g, r, 30, 2, Hx("#4a3a2a"), Hx("#4a3a2a"), 0.7f);
        W3Particles(2, new Color(0.85f, 0.7f, 0.5f, 0.35f), 120, 3f, 0.6f, 0.08f, -0.9f, -0.4f, 1.5f, new Vector3(1, 0, 0.3f));
    }

    void WNecrovalley(Random r)
    {
        var g = new GroundSpec(GroundKind.Canyon, W3Floor, 1.05f, 0.5f, 9, Hx("#8a6a48"), Hx("#a07a50"), Hx("#7a5a3c"), Hx("#6a4a30"));
        W3Ground(g);
        var grp = W3Group(new Vector3(0, W3Floor, 0));
        var sand = W3M(Hx("#c8a070"), 0.9f);
        foreach (var (x, s) in new[] { (-0.25f, 0.5f), (0.35f, 0.35f) })
            W3Prop(grp, new CylinderMesh { TopRadius = 0, BottomRadius = 0.2f * s, Height = 0.22f * s, RadialSegments = 4 }, sand, new Vector3(x, GroundH(g, x, -1.9f) - W3Floor + 0.11f * s, -1.9f), new Vector3(0, 45, 0));
        W3Rocks(g, r, 50, Hx("#7a5a3a"), 1.2f, (x, z) => MathF.Abs(x) < 1.2f);
        W3Light(Hx("#ff9a4a"), 2.2f, new Vector3(0, -0.5f, -2.0f), 4);
        W3Particles(2, new Color(1f, 0.8f, 0.55f, 0.3f), 80, 4f, 0.25f, 0.07f, -1.0f, -0.5f, 0, null, new Vector2(0, 0), new Vector2(0.9f, 2.0f));
    }

    void WMausoleum(Random r)
    {
        var g = new GroundSpec(GroundKind.Flat, W3Floor + 0.1f, 0.5f, 0.6f, 2, Hx("#a8824e"), Hx("#b8925e"), Hx("#c8a26e"), Hx("#8a6a40"));
        W3Ground(g);
        var grp = W3Group(new Vector3(0, W3Floor, 0));
        var stone = W3M(Hx("#c09460"), 0.85f); var dark = W3M(Hx("#8a6a44"), 0.9f);
        float y0 = GroundH(g, 0, -0.6f) - W3Floor;
        for (int s = 0; s < 6; s++)   // the stairs up to the altar
            W3Prop(grp, new BoxMesh { Size = new Vector3(1.4f - s * 0.12f, 0.07f, 1.6f - s * 0.22f) }, s % 2 == 0 ? stone : dark, new Vector3(0, y0 + 0.035f + s * 0.07f, -0.6f - s * 0.06f));
        float top = y0 + 6 * 0.07f;
        W3Prop(grp, new CylinderMesh { TopRadius = 0.2f, BottomRadius = 0.14f, Height = 0.1f, RadialSegments = 12 }, dark, new Vector3(0, top + 0.05f, -0.95f));
        foreach (var x in new[] { -0.95f, 0.95f })
        {
            W3Prop(grp, new BoxMesh { Size = new Vector3(0.18f, 0.72f, 0.18f) }, stone, new Vector3(x, y0 + 0.36f, -0.9f));
            W3Prop(grp, new CylinderMesh { TopRadius = 0, BottomRadius = 0.13f, Height = 0.12f, RadialSegments = 4 }, stone, new Vector3(x, y0 + 0.78f, -0.9f), new Vector3(0, 45, 0));
        }
        W3Rocks(g, r, 40, Hx("#9a7a50"));
        W3Particles(0, new Color(1f, 0.6f, 0.15f, 1f), 70, 1.2f, 0.35f, 0.04f, top + W3Floor + 0.08f, top + W3Floor + 0.25f, 0, null, new Vector2(0, -0.95f), new Vector2(0.1f, 0.1f));
        W3Light(Hx("#ff8a2a"), 2.5f, new Vector3(0, top + W3Floor + 0.2f, -0.95f), 2.5f);
        W3Mist(-0.25f, Hx("#4a5a3a"), Hx("#1a2414"), 0.5f, 0.55f, 0.5f, 0.6f);
    }

    void WMolten(Random r)
    {
        var g = new GroundSpec(GroundKind.Volcano, W3Floor, 1.15f, 0.7f, 6, Hx("#1a1210"), Hx("#2a1a14"), Hx("#3a2418"), Hx("#20140e"), Glow: Hx("#ff5a10"), GlowAmt: 0.7f, Center: new Vector2(0.2f, -0.6f), Radius: 1.7f);
        W3Ground(g);
        W3LavaPool(W3Floor + 0.12f, Hx("#ff7a1a"), Hx("#2a0a04"));
        W3Particles(0, new Color(1f, 0.5f, 0.1f, 1f), 160, 2.2f, 0.45f, 0.03f, -0.6f, -0.2f, 0, null, new Vector2(0.2f, -0.6f), new Vector2(0.3f, 0.3f));
        W3Particles(0, new Color(0.35f, 0.3f, 0.3f, 0.5f), 60, 4f, 0.2f, 0.3f, -0.3f, -0.12f, 0, null, new Vector2(0.2f, -0.6f), new Vector2(0.4f, 0.4f));
        W3Light(Hx("#ff4a10"), 2.6f, new Vector3(0.2f, -0.3f, -0.6f), 3.5f);
    }

    void WMound(Random r)
    {
        var g = new GroundSpec(GroundKind.Spikes, W3Floor, 0.45f, 0.5f, 3, Hx("#2a2420"), Hx("#3a322a"), Hx("#4a4036"), Hx("#2a221c"));
        W3Ground(g);
        var grp = W3Group(new Vector3(0, W3Floor, 0));
        var stone = W3M(Hx("#4a4038"), 0.9f); var iron = W3M(Hx("#5a5048"), 0.45f, 0.7f);
        var sun = new Vector3(0, 0.82f, -0.2f);
        W3Prop(grp, new SphereMesh { Radius = 0.14f, Height = 0.28f }, W3M(Hx("#fff2a0"), 0.3f, 0, Hx("#ffd84a"), 5f), sun, null, null, false);
        foreach (var (x, z) in new[] { (-2.6f, -1.5f), (2.6f, -1.5f), (-2.6f, 1.4f), (2.6f, 1.4f) })
        {
            float y = GroundH(g, x, z) - W3Floor;
            W3Prop(grp, new CylinderMesh { TopRadius = 0.16f, BottomRadius = 0.22f, Height = 0.75f, RadialSegments = 8 }, stone, new Vector3(x, y + 0.37f, z));
            W3Chain(grp, new Vector3(x * 0.95f, y + 0.7f, z * 0.95f), sun, 0.07f, iron);
        }
        for (int i = 0; i < 4; i++)   // jagged bolts round the sun
        {
            var p = sun; float a = i * 1.57f + 0.4f;
            for (int k = 0; k < 5; k++)
            {
                var q = p + new Vector3(MathF.Cos(a) * 0.2f + (float)(r.NextDouble() - 0.5) * 0.12f, -0.1f, MathF.Sin(a) * 0.2f + (float)(r.NextDouble() - 0.5) * 0.12f);
                var d = q - p;
                W3Prop(grp, new CylinderMesh { TopRadius = 0.006f, BottomRadius = 0.006f, Height = d.Length(), RadialSegments = 4 }, W3M(Hx("#fff6a0"), 0.3f, 0, Hx("#ffe860"), 4f), (p + q) / 2, null, null, false).Basis = new Basis(new Quaternion(Vector3.Up, d.Normalized()));
                p = q;
            }
        }
        W3Light(Hx("#ffd860"), 3f, new Vector3(0, W3Floor + 0.82f, -0.2f), 4);
        W3Mist(-0.9f, Hx("#6a6670"), Hx("#2a2830"), 0.5f, 0.6f, 0.5f, 1.4f);
    }

    // ---------------------------------------------------------------- dark

    void WYami(Random r)
    {
        var g = new GroundSpec(GroundKind.Hills, W3Floor, 0.2f, 0.6f, 2, Hx("#060208"), Hx("#0a040c"), Hx("#140814"), Hx("#08040a"), Glow: Hx("#ff2a7a"), GlowAmt: 0.3f);
        W3Ground(g);
        var grp = W3Group(new Vector3(0, W3Floor, 0));
        var claw = W3M(Hx("#5a0a2a"), 0.4f, 0, Hx("#ff2060"), 1.6f);
        for (int i = 0; i < 7; i++)
        {
            float x = -3.0f + i * 1.0f, z = -2.0f + (float)r.NextDouble() * 0.2f;
            W3Claw(grp, new Vector3(x, 0, z), new Vector2(-x * 0.06f, 0.5f), 0.85f + (float)r.NextDouble() * 0.2f, 0.1f, claw);
        }
        foreach (var x in new[] { -3.2f, 3.2f })
            W3Claw(grp, new Vector3(x, 0, 0.2f), new Vector2(-MathF.Sign(x) * 0.6f, -0.1f), 0.9f, 0.12f, claw);
        W3Mist(-0.95f, Hx("#ff5aa0"), Hx("#6a0a3a"), 0.45f, 0.75f, 0.6f, 1.2f, 0.6f);
        W3Mist(-0.55f, Hx("#c03080"), Hx("#2a0418"), 0.6f, 0.45f, 0.8f, 2.0f, 0.3f);
        W3Particles(2, new Color(1f, 0.3f, 0.6f, 0.8f), 100, 4f, 0.1f, 0.035f, -0.9f, -0.3f);
        W3Light(Hx("#ff2a7a"), 1.8f, new Vector3(0, -0.5f, 0), 5);
    }

    void WPandemonium(Random r)
    {
        var g = new GroundSpec(GroundKind.Spikes, W3Floor, 0.55f, 0.6f, 8, Hx("#2a0a06"), Hx("#4a1a0c"), Hx("#3a4a18"), Hx("#2a1a0c"), Glow: Hx("#ff3a0a"), GlowAmt: 0.5f);
        W3Ground(g);
        W3LavaPool(W3Floor + 0.1f, Hx("#ff4a0a"), Hx("#1a0402"));
        var grp = W3Group(new Vector3(0, W3Floor, 0));
        var spire = W3M(Hx("#3a5a1a"), 0.55f, 0.1f, Hx("#2a4a0a"), 0.4f);
        foreach (var p in W3Points(r, 16, 0.5f))
        {
            float y = GroundH(g, p.X, p.Y) - W3Floor;
            float h = MathF.Min(0.4f + (float)r.NextDouble() * 0.45f, W3Top - W3Floor - y - 0.02f);
            W3Claw(grp, new Vector3(p.X, y, p.Y), new Vector2((float)(r.NextDouble() - 0.5), (float)(r.NextDouble() - 0.5)), h, 0.07f, spire);
        }
        W3Mist(-0.45f, Hx("#ff5a2a"), Hx("#5a0a04"), 0.55f, 0.5f, 0.6f, 1.4f, 0.4f);
        W3Particles(0, new Color(1f, 0.45f, 0.1f, 1f), 150, 2.5f, 0.35f, 0.03f, -1.0f, -0.4f);
        W3Light(Hx("#ff3a10"), 2.4f, new Vector3(0, -0.5f, 0), 5);
    }

    void WFallenParadise(Random r)
    {
        var g = new GroundSpec(GroundKind.Hills, W3Floor, 0.3f, 0.6f, 4, Hx("#1a1420"), Hx("#2a2230"), Hx("#3a3040"), Hx("#201a24"));
        W3Ground(g);
        var grp = W3Group(new Vector3(0, W3Floor, 0));
        var bark = W3M(Hx("#3a3a2a"), 0.9f);
        float y0 = GroundH(g, 0, -0.3f) - W3Floor;
        W3Claw(grp, new Vector3(0, y0, -0.3f), new Vector2(0.05f, 0), 0.5f, 0.22f, bark, 4);
        for (int i = 0; i < 10; i++)
        {
            float a = i / 10f * Mathf.Tau + (float)r.NextDouble() * 0.3f;
            W3Claw(grp, new Vector3(MathF.Cos(a) * 0.08f, y0 + 0.4f, -0.3f + MathF.Sin(a) * 0.08f), new Vector2(MathF.Cos(a) * 1.4f, MathF.Sin(a) * 1.4f), 0.55f + (float)r.NextDouble() * 0.2f, 0.06f, bark, 5);
            W3Claw(grp, new Vector3(MathF.Cos(a) * 0.15f, y0 + 0.02f, -0.3f + MathF.Sin(a) * 0.15f), new Vector2(MathF.Cos(a) * 2.2f, MathF.Sin(a) * 2.2f), 0.35f, 0.06f, bark, 4);
        }
        var eye = W3M(Hx("#a0ff60"), 0.3f, 0, Hx("#8aff40"), 4f);
        for (int i = 0; i < 8; i++)
        {
            float a = (float)r.NextDouble() * Mathf.Tau, rr = 0.25f + (float)r.NextDouble() * 0.5f;
            var c = new Vector3(MathF.Cos(a) * rr, y0 + 0.55f + (float)r.NextDouble() * 0.2f, -0.3f + MathF.Sin(a) * rr);
            W3Prop(grp, new SphereMesh { Radius = 0.016f, Height = 0.03f }, eye, c, null, null, false);
            W3Prop(grp, new SphereMesh { Radius = 0.016f, Height = 0.03f }, eye, c + new Vector3(0.045f, 0, 0), null, null, false);
        }
        W3Prop(grp, new SphereMesh { Radius = 0.045f, Height = 0.09f }, W3M(Hx("#c0101a"), 0.3f, 0, Hx("#5a0008"), 1f), new Vector3(0.35f, GroundH(g, 0.35f, 0.4f) - W3Floor + 0.045f, 0.4f));
        W3Mist(-0.9f, Hx("#9a6ad0"), Hx("#2a1a40"), 0.48f, 0.7f, 0.6f, 0.8f, 0.2f);
        W3Mist(-0.4f, Hx("#6a4a9a"), Hx("#1a1028"), 0.62f, 0.35f, 0.7f, 1.5f);
        W3Light(Hx("#8a5aff"), 1.4f, new Vector3(0, -0.5f, 0), 5);
    }

    void WDarkSanctuary(Random r)
    {
        var g = new GroundSpec(GroundKind.Island, W3Floor, 0.4f, 0.6f, 6, Hx("#1a0a14"), Hx("#2a1020"), Hx("#3a1428"), Hx("#20101a"), Center: new Vector2(0, -0.5f), Radius: 1.3f);
        W3Ground(g);
        var grp = W3Group(new Vector3(0, W3Floor, 0));
        var stone = W3M(Hx("#5a1a3a"), 0.6f, 0.1f, Hx("#3a0a20"), 0.6f);
        float y0 = GroundH(g, 0, -0.5f) - W3Floor;
        for (int i = 0; i < 14; i++)
        {
            float a = (float)r.NextDouble() * Mathf.Tau, rr = (float)r.NextDouble() * 0.5f;
            float h = MathF.Min(0.25f + (1 - rr * 1.6f) * 0.45f + (float)r.NextDouble() * 0.1f, W3Top - W3Floor - y0 - 0.02f);
            float w = 0.05f + (float)r.NextDouble() * 0.05f;
            var at = new Vector3(MathF.Cos(a) * rr, y0, -0.5f + MathF.Sin(a) * rr * 0.7f);
            W3Prop(grp, new CylinderMesh { TopRadius = w, BottomRadius = w, Height = h * 0.75f, RadialSegments = 6 }, stone, at + new Vector3(0, h * 0.37f, 0));
            W3Prop(grp, new CylinderMesh { TopRadius = 0, BottomRadius = w * 1.2f, Height = h * 0.3f, RadialSegments = 6 }, stone, at + new Vector3(0, h * 0.75f + h * 0.15f, 0));
        }
        var eye = W3M(Hx("#ff6aa0"), 0.3f, 0, Hx("#ff4a8a"), 3f);
        foreach (var p in W3Points(r, 9, 0.6f, (x, z) => z < 0.6f))
        {
            var c = new Vector3(p.X, 0.85f + (float)r.NextDouble() * 0.15f, p.Y);
            W3Prop(grp, new SphereMesh { Radius = 0.03f, Height = 0.025f }, eye, c, null, new Vector3(1.6f, 1, 1), false);
        }
        W3Mist(-0.8f, Hx("#c0406a"), Hx("#3a0a1a"), 0.5f, 0.65f, 0.6f, 1.0f, 0.3f);
        W3Light(Hx("#ff3a6a"), 1.6f, new Vector3(0, -0.45f, -0.5f), 4);
    }

    void WSpiderWeb(Random r)
    {
        var g = new GroundSpec(GroundKind.Hills, W3Floor, 0.35f, 0.7f, 5, Hx("#16121c"), Hx("#221c28"), Hx("#2e2634"), Hx("#1a1620"));
        W3Ground(g);
        var grp = W3Group(new Vector3(0, W3Floor, 0));
        foreach (var p in W3Points(r, 12, 0.4f))
            W3Crystal(grp, new Vector3(p.X, GroundH(g, p.X, p.Y) - W3Floor - 0.02f, p.Y), Hx("#9a5aff"), 0.35f + (float)r.NextDouble() * 0.45f, 0.07f, new Vector3((float)(r.NextDouble() - 0.5) * 40, 0, (float)(r.NextDouble() - 0.5) * 40));
        W3Layer(-0.3f, @"  vec2 q = p - vec2(0.2, -0.2);
  float rr = length(q), a = atan(q.y, q.x);
  float spokes = smoothstep(0.012, 0.0, abs(sin(a * 9.0)) * rr);
  float rings = smoothstep(0.012, 0.0, abs(fract(rr * 2.4 + sin(a * 9.0) * 0.06) - 0.5) * 0.42);
  float w = clamp(spokes + rings, 0.0, 1.0) * smoothstep(3.5, 0.2, rr);
  ALBEDO = vec3(0.85, 0.85, 0.95) * (0.8 + 0.2 * sin(TIME + rr * 3.0));
  ALPHA = w * 0.75;");
        W3Light(Hx("#9a5aff"), 1.5f, new Vector3(0, -0.6f, 0), 5);
        W3Mist(-1.0f, Hx("#5a4a7a"), Hx("#1a1424"), 0.55f, 0.4f, 0.6f, 0.6f);
    }

    void WVenomSwamp(Random r)
    {
        var g = new GroundSpec(GroundKind.Hills, W3Floor, 0.3f, 0.7f, 9, Hx("#1a1c10"), Hx("#2a2c18"), Hx("#3a3a20"), Hx("#22200e"));
        W3Ground(g);
        W3Water(W3Floor + 0.16f, 0.05f, Hx("#0a1406"), Hx("#3a5a1a"), Hx("#3a4a2a"), Hx("#7a8a5a"), 0, 1.2f, Hx("#c8ff80"));
        W3Trees(g, r, 26, 2, Hx("#3a3428"), Hx("#3a3428"), 1.3f);
        W3Particles(3, new Color(0.6f, 1f, 0.3f, 0.8f), 70, 2.5f, 0.12f, 0.04f, W3Floor + 0.17f, W3Floor + 0.3f);
        W3Mist(-0.9f, Hx("#8aa060"), Hx("#2a3418"), 0.45f, 0.7f, 0.6f, 0.7f, 0.15f);
        W3Light(Hx("#8aff3a"), 1.2f, new Vector3(0, -0.6f, 0), 5);
    }

    void WAdvancedDark(Random r)
    {
        var g = new GroundSpec(GroundKind.Flat, W3Floor + 0.1f, 0.3f, 0.6f, 3, Hx("#08060e"), Hx("#0e0a16"), Hx("#16101e"), Hx("#0a0810"));
        W3Ground(g);
        var grp = W3Group(new Vector3(0, W3Floor, 0));
        string[] cols = { "#ff3a3a", "#ff9a2a", "#ffe83a", "#3aff6a", "#3ac8ff", "#4a5aff", "#c04aff" };
        for (int i = 0; i < 7; i++)
        {
            float a = Mathf.Pi * (0.15f + 0.7f * i / 6f), x = MathF.Cos(a) * -2.3f, z = -MathF.Sin(a) * 1.5f + 0.4f;
            W3Crystal(grp, new Vector3(x, GroundH(g, x, z) - W3Floor, z), Hx(cols[i]), 0.55f, 0.09f, null, 2.2f);
        }
        W3Layer(-0.5f, @"  float a = atan(p.y, p.x) / 6.2832, rr = length(p * vec2(0.8, 1.2));
  float sw = fract(a * 2.0 + log(rr + 0.2) * 0.9 - TIME * 0.05);
  vec3 h = clamp(abs(fract(sw + vec3(0.0, 0.667, 0.333)) * 6.0 - 3.0) - 1.0, 0.0, 1.0);
  float band = smoothstep(0.5, 0.0, abs(w3fbm(p * 0.6 + TIME * 0.03) - 0.5));
  ALBEDO = h * 0.9;
  ALPHA = band * 0.07 * smoothstep(0.3, 1.6, rr);", true);
        W3Mist(-0.85f, Hx("#4a2a6a"), Hx("#0a0614"), 0.5f, 0.7f, 0.6f, 1.0f);
        W3Particles(2, new Color(1f, 1f, 1f, 0.8f), 80, 4f, 0.08f, 0.025f, -0.9f, -0.3f);
    }

    // ---------------------------------------------------------------- light & sky

    void WCloudFloor(Color top, Color low, Color cloud, Color shade)
    {
        W3Layer(W3Floor + 0.02f, @"  ALBEDO = mix(low_c, top_c, smoothstep(-2.5, 2.5, -p.y));
  ALPHA = 1.0;", false, ("low_c", low), ("top_c", top));
        W3Mist(-1.0f, cloud, shade, 0.38f, 1.0f, 0.45f, 0.5f);
        W3Mist(-0.8f, cloud, shade, 0.5f, 0.9f, 0.6f, 0.9f);
    }

    void WSanctuary(Random r)
    {
        WCloudFloor(Hx("#6a9ad8"), Hx("#fff0d0"), Hx("#ffffff"), Hx("#c8b8a0"));
        var grp = W3Group(new Vector3(0, W3Floor, 0));
        var rock = W3M(Hx("#7a6a5a"), 0.9f); var stone = W3M(Hx("#f2ead8"), 0.7f); var gold = W3M(Hx("#e8c070"), 0.35f, 0.7f, Hx("#ffcc60"), 0.4f);
        var c = new Vector3(0, 0.62f, -0.2f);
        W3Prop(grp, new CylinderMesh { TopRadius = 1.0f, BottomRadius = 0.05f, Height = 0.55f, RadialSegments = 12, Rings = 3 }, rock, c - new Vector3(0, 0.3f, 0));
        W3Prop(grp, new CylinderMesh { TopRadius = 1.02f, BottomRadius = 1.0f, Height = 0.06f, RadialSegments = 14 }, W3M(Hx("#8aaa6a"), 0.9f), c);
        for (int s = 0; s < 3; s++) W3Prop(grp, new BoxMesh { Size = new Vector3(1.0f - s * 0.12f, 0.03f, 0.7f - s * 0.08f) }, stone, c + new Vector3(0, 0.045f + s * 0.03f, 0));
        float fy = c.Y + 0.12f;
        for (int i = 0; i < 6; i++) foreach (var z in new[] { -0.25f, 0.25f })
                W3Prop(grp, new CylinderMesh { TopRadius = 0.022f, BottomRadius = 0.026f, Height = 0.22f, RadialSegments = 8 }, stone, new Vector3(-0.38f + i * 0.152f, fy + 0.11f, c.Z + z));
        W3Prop(grp, new BoxMesh { Size = new Vector3(0.9f, 0.04f, 0.62f) }, stone, new Vector3(0, fy + 0.24f, c.Z));
        W3Prop(grp, new PrismMesh { Size = new Vector3(0.9f, 0.1f, 0.62f) }, gold, new Vector3(0, fy + 0.31f, c.Z), new Vector3(0, 90, 0));
        W3Particles(2, new Color(1f, 0.9f, 0.6f, 0.8f), 70, 5f, 0.06f, 0.03f, -0.8f, -0.2f);
        W3Light(Hx("#ffd890"), 1.8f, new Vector3(0, -0.2f, -0.2f), 5);
    }

    void WChorus(Random r)
    {
        WCloudFloor(Hx("#8ab4f0"), Hx("#f8f0ff"), Hx("#ffffff"), Hx("#d0c4e0"));
        var grp = W3Group(new Vector3(0, W3Floor, 0));
        var leaf = W3M(Hx("#3a6a2a"), 0.85f); var rose = W3M(Hx("#d81a3a"), 0.6f, 0, Hx("#5a0010"), 0.4f);
        var bush = new List<Transform3D>(); var roses = new List<Transform3D>();
        foreach (var p in W3Points(r, 40, 0.3f, (x, z) => z > 1.0f || MathF.Abs(x) > 2.6f))
        {
            float s = 0.12f + (float)r.NextDouble() * 0.08f;
            bush.Add(new Transform3D(Basis.Identity.Scaled(new Vector3(s, s * 0.7f, s)), new Vector3(p.X, 0.5f, p.Y)));
            for (int k = 0; k < 5; k++) roses.Add(new Transform3D(Basis.Identity.Scaled(Vector3.One * 0.035f), new Vector3(p.X + (float)(r.NextDouble() - 0.5) * s * 1.6f, 0.5f + s * 0.5f, p.Y + (float)(r.NextDouble() - 0.5) * s * 1.6f)));
        }
        W3Many(grp, new SphereMesh { Radius = 1, Height = 2, RadialSegments = 8, Rings = 5 }, leaf, bush);
        W3Many(grp, new SphereMesh { Radius = 1, Height = 2, RadialSegments = 8, Rings = 5 }, rose, roses);
        var halo = W3M(Hx("#ffe080"), 0.3f, 0.6f, Hx("#ffd060"), 3f);
        foreach (var (x, z, y) in new[] { (-1.2f, -0.6f, 0.95f), (0.4f, -1.1f, 0.9f), (1.6f, -0.2f, 0.98f), (-0.3f, 0.2f, 0.85f) })
            W3Prop(grp, new TorusMesh { InnerRadius = 0.14f, OuterRadius = 0.17f, Rings = 24, RingSegments = 8 }, halo, new Vector3(x, y, z), null, null, false);
        W3Particles(2, new Color(1f, 0.85f, 0.5f, 0.9f), 90, 5f, 0.07f, 0.035f, -0.6f, -0.15f);
        W3Light(Hx("#ffe0a0"), 1.6f, new Vector3(0, -0.2f, -0.3f), 6);
    }

    void WLuminous(Random r)
    {
        W3Layer(W3Floor + 0.02f, @"  vec2 q = p - vec2(-2.8, 1.6);
  float a = atan(q.y, q.x), rr = length(q);
  float s1 = smoothstep(0.55, 0.9, w3n(vec2(a * 40.0, rr * 0.4 - TIME * 1.2)));
  float s2 = smoothstep(0.62, 0.95, w3n(vec2(a * 70.0 + 3.0, rr * 0.3 - TIME * 1.8)));
  vec3 c = mix(vec3(0.8, 0.78, 0.76), vec3(0.75, 0.04, 0.07), s1);
  c = mix(c, vec3(0.04, 0.02, 0.03), s2 * 0.9);
  ALBEDO = c;
  ALPHA = 1.0;");
        W3Particles(0, new Color(1f, 0.9f, 0.85f, 1f), 140, 1.2f, 1.6f, 0.02f, -1.0f, -0.3f, 4f, new Vector3(1, 0.3f, -0.6f));
        W3Particles(0, new Color(1f, 0.2f, 0.25f, 1f), 70, 1.2f, 1.8f, 0.02f, -1.0f, -0.3f, 5f, new Vector3(1, 0.3f, -0.6f));
        W3Light(Hx("#ffffff"), 1.4f, new Vector3(0, -0.4f, 0), 6);
    }

    void WLightBarrier(Random r)
    {
        W3Layer(W3Floor + 0.02f, @"  float rr = length(p * vec2(0.8, 1.2));
  float rings = 0.5 + 0.5 * sin(rr * 9.0 - TIME * 2.0);
  ALBEDO = mix(vec3(0.62, 0.42, 0.14), vec3(0.85, 0.7, 0.4), rings * 0.5) * (1.0 - rr * 0.12);
  ALPHA = 1.0;");
        var grp = W3Group(new Vector3(0, W3Floor, 0));
        var curtain = Shade(@"shader_type spatial;
render_mode unshaded, blend_add, fog_disabled, cull_disabled, depth_draw_never;
void fragment() { float e = smoothstep(0.0, 0.2, UV.x) * smoothstep(1.0, 0.8, UV.x); float w = 0.6 + 0.4 * sin(UV.x * 30.0 + TIME * 3.0); ALBEDO = vec3(1.0, 0.8, 0.35) * e * w * (1.0 - UV.y * 0.2) * 0.45; }");
        for (int i = 0; i < 10; i++)
        {
            float a = i / 10f * Mathf.Tau;
            W3Prop(grp, new QuadMesh { Size = new Vector2(0.9f, 1.0f) }, curtain, new Vector3(MathF.Cos(a) * 2.2f, 0.5f, MathF.Sin(a) * 1.4f), new Vector3(0, -a * 57.3f + 90, 0), null, false);
        }
        var gold = W3M(Hx("#d8a040"), 0.25f, 0.9f, Hx("#ffb040"), 0.6f);
        var c = new Vector3(0, 0.68f, -0.1f);
        W3Prop(grp, new SphereMesh { Radius = 0.16f, Height = 0.32f }, gold, c);
        W3Prop(grp, new TorusMesh { InnerRadius = 0.24f, OuterRadius = 0.28f, Rings = 24 }, gold, c, new Vector3(70, 0, 0));
        W3Prop(grp, new SphereMesh { Radius = 0.05f, Height = 0.1f }, W3M(Hx("#ff4040"), 0.2f, 0, Hx("#ff2020"), 4f), c + new Vector3(0, 0.02f, 0.15f), null, null, false);
        W3Particles(0, new Color(1f, 0.85f, 0.4f, 1f), 120, 3f, 0.25f, 0.03f, -1.0f, -0.3f);
        W3Light(Hx("#ffc860"), 1.2f, new Vector3(0, -0.3f, -0.1f), 5);
    }

    void WClearWorld(Random r)
    {
        var g = new GroundSpec(GroundKind.Flat, W3Floor + 0.1f, 0.2f, 0.6f, 2, Hx("#a8c0e8"), Hx("#c0d4f2"), Hx("#e0ecff"), Hx("#90a8d0"));
        W3Ground(g);
        var grp = W3Group(new Vector3(0, W3Floor, 0));
        var c = new Vector3(0, 0.6f, -0.3f);
        var glass = W3M(new Color(0.75f, 0.85f, 1f, 0.75f), 0.05f, 0.2f, Hx("#9ac8ff"), 1.5f, true);
        W3Prop(grp, new CylinderMesh { TopRadius = 0, BottomRadius = 0.16f, Height = 0.34f, RadialSegments = 6 }, glass, c + new Vector3(0, 0.17f, 0));
        W3Prop(grp, new CylinderMesh { TopRadius = 0.16f, BottomRadius = 0, Height = 0.3f, RadialSegments = 6 }, glass, c - new Vector3(0, 0.15f, 0));
        foreach (var p in W3Points(r, 9, 0.6f))
            W3Crystal(grp, new Vector3(p.X, 0.1f, p.Y), Hx("#b8d8ff"), 0.2f + (float)r.NextDouble() * 0.25f, 0.05f, null, 1.0f);
        W3Layer(-0.3f, @"  vec2 q = p - vec2(0.0, -0.3);
  float a = atan(q.y, q.x);
  float ray = pow(abs(sin(a * 7.0 + TIME * 0.2)), 12.0) * exp(-length(q) * 0.5);
  ALBEDO = vec3(0.8, 0.88, 1.0);
  ALPHA = ray * 0.16;", true);
        W3Particles(3, new Color(0.8f, 0.9f, 1f, 0.6f), 90, 5f, 0.12f, 0.06f, -0.9f, -0.2f);
        W3Light(Hx("#a0c8ff"), 0.9f, c + new Vector3(0, W3Floor, 0), 4);
    }

    // ---------------------------------------------------------------- city

    const string W3BuildingBody = @"
uniform vec3 wall : source_color = vec3(0.2);
uniform vec3 win : source_color = vec3(1.0, 0.8, 0.4);
uniform float lit = 0.4;
uniform float glass = 0.0;
varying vec3 wpos;
varying vec3 wn;
void vertex() { wpos = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz; wn = normalize((MODEL_MATRIX * vec4(NORMAL, 0.0)).xyz); }
void fragment() {
  vec3 n = normalize(wn);
  float side = 1.0 - abs(n.y);
  vec2 uv = abs(n.x) > abs(n.z) ? vec2(wpos.z, wpos.y) : vec2(wpos.x, wpos.y);
  vec2 gq = uv * vec2(30.0, 36.0); vec2 c = floor(gq); vec2 f = fract(gq);
  float w = step(0.22, f.x) * step(f.x, 0.78) * step(0.28, f.y) * step(f.y, 0.82) * step(0.5, side);
  float on = step(1.0 - lit, w3h(c + floor(wpos.xz * 4.0) * 7.0 + 3.0));
  ALBEDO = mix(wall * (0.85 + 0.15 * n.y), mix(wall * 0.45, win * 0.5, glass), w);
  EMISSION = win * w * on * 2.2 * (1.0 - glass * 0.7);
  ROUGHNESS = mix(0.7, 0.15, glass * w);
  METALLIC = glass * 0.4 * w;
}";
    static readonly string W3BuildingShader = "shader_type spatial;\n" + W3Noise + W3BuildingBody;

    /// mode 0 Dark City (rain), 1 Skyscraper (moon, searchlights), 2 Hero City (bright future), 3 Clock Tower Prison.
    void WCity(Random r, int mode)
    {
        var g = new GroundSpec(GroundKind.Flat, CityFloor, 0.1f, 0.6f, 4, Hx(mode == 2 ? "#8a96a8" : "#16181e"), Hx(mode == 2 ? "#9aa6b8" : "#1c1e26"), Hx(mode == 2 ? "#aab6c8" : "#22242c"), Hx("#14161a"));
        W3Ground(g);
        W3Layer(CityFloor + 0.015f, @"  vec2 cell = fract(p / 0.48 + 0.5);
  float street = 1.0 - step(0.12, cell.x) * step(cell.x, 0.88) * step(0.12, cell.y) * step(cell.y, 0.88);
  float lamp = step(0.92, w3h(floor(p * 8.0))) * street;
  ALBEDO = mix(street_c, lamp_c, lamp) ;
  ALPHA = street * 0.8;", false, ("street_c", Hx(mode == 2 ? "#5a6676" : "#0c0d12")), ("lamp_c", Hx(mode == 2 ? "#e8f0ff" : "#ffc860")));
        var grp = W3Group(new Vector3(0, CityFloor, 0));
        var wall = Hx(mode switch { 0 => "#3a3c46", 1 => "#30384e", 2 => "#e8ecf0", _ => "#443a4a" });
        var win = Hx(mode switch { 0 => "#ffcf70", 1 => "#ffe090", 2 => "#7ad8ff", _ => "#ffd890" });
        var mat = Shade(W3BuildingShader, ("wall", wall), ("win", win), ("lit", mode == 2 ? 0.9f : mode == 0 ? 0.5f : 0.65f), ("glass", mode == 2 ? 1f : 0f));
        float maxH = W3Top - CityFloor - 0.02f;
        var boxes = new List<Transform3D>(); var cyls = new List<Transform3D>(); var roofs = new List<Transform3D>();
        for (float x = -OpenHX + 0.42f; x < OpenHX - 0.3f; x += 0.48f)
            for (float z = -OpenHZ + 0.4f; z < OpenHZ - 0.3f; z += 0.48f)
            {
                if (mode == 3 && new Vector2(x - 0.3f, z + 0.5f).Length() < 0.55f) continue;   // the clock tower's square
                if (mode == 2 && new Vector2(x, z + 0.2f).Length() < 0.5f) continue;            // the hero tower's square
                int k = r.Next(1, 3);
                for (int j = 0; j < k; j++)
                {
                    float w = 0.14f + (float)r.NextDouble() * 0.12f, d = 0.14f + (float)r.NextDouble() * 0.12f;
                    float h = mode switch { 1 => 0.25f + (float)r.NextDouble() * 0.4f, 3 => 0.1f + (float)r.NextDouble() * 0.14f, 2 => 0.14f + (float)r.NextDouble() * 0.4f, _ => 0.14f + (float)r.NextDouble() * 0.3f };
                    h = MathF.Min(h, maxH);
                    var at = new Vector3(x + (float)(r.NextDouble() - 0.5) * 0.18f, h / 2, z + (float)(r.NextDouble() - 0.5) * 0.18f);
                    if (mode == 2 && r.NextDouble() < 0.35) cyls.Add(new Transform3D(Basis.Identity.Scaled(new Vector3(w, h, w)), at));
                    else boxes.Add(new Transform3D(Basis.Identity.Scaled(new Vector3(w, h, d)), at));
                    if (mode == 3) roofs.Add(new Transform3D(Basis.Identity.Scaled(new Vector3(w, 0.08f, d)), at + new Vector3(0, h / 2 + 0.04f, 0)));
                }
            }
        W3Many(grp, new BoxMesh { Size = Vector3.One }, mat, boxes);
        if (cyls.Count > 0) W3Many(grp, new CylinderMesh { TopRadius = 0.5f, BottomRadius = 0.5f, Height = 1, RadialSegments = 14 }, mat, cyls);
        if (roofs.Count > 0) W3Many(grp, new PrismMesh { Size = Vector3.One }, W3M(Hx("#3a2a3a"), 0.8f), roofs);
        if (mode == 1)
        {
            var beamMat = Shade(@"shader_type spatial;
render_mode unshaded, blend_add, fog_disabled, cull_disabled, depth_draw_never;
void fragment() { ALBEDO = vec3(0.75, 0.85, 1.0) * 0.22 * (1.0 - UV.y) * smoothstep(0.0, 0.5, sin(UV.x * 3.1416)); }");
            foreach (var (x, z, ph) in new[] { (-1.8f, 0.8f, 0f), (1.2f, -0.6f, 1.5f), (0.2f, 1.2f, 3f) })
            {
                var piv = Tmp(new Node3D { Position = new Vector3(x, CityFloor + 0.05f, z) }, world);
                var beam = new MeshInstance3D { Mesh = new CylinderMesh { TopRadius = 0.22f, BottomRadius = 0.01f, Height = 1.0f, RadialSegments = 12, CapTop = false, CapBottom = false }, MaterialOverride = beamMat, Position = new Vector3(0, 0.5f, 0), CastShadow = GeometryInstance3D.ShadowCastingSetting.Off };
                var tilt = new Node3D(); tilt.RotationDegrees = new Vector3(35, 0, 0); piv.AddChild(tilt); tilt.AddChild(beam);
                piv.Visible = false; After(1.8, () => { if (IsInstanceValid(piv)) piv.Visible = true; });
                piv.RotationDegrees = new Vector3(0, ph * 60, 0);
                piv.CreateTween().SetLoops().TweenProperty(piv, "rotation_degrees:y", 360f, 9.0 + ph).AsRelative();
            }
            W3Light(Hx("#b0c4ff"), 1.4f, new Vector3(1.6f, -0.2f, -1.4f), 5);
        }
        if (mode == 2)
        {
            var white = W3M(Hx("#f2f4f6"), 0.4f, 0.2f); var teal = W3M(Hx("#3ac8d8"), 0.2f, 0.4f, Hx("#2aa8c8"), 0.5f); var yel = W3M(Hx("#ffd23a"), 0.4f, 0.2f);
            var c = new Vector3(0, 0, -0.2f);
            W3Prop(grp, new CylinderMesh { TopRadius = 0.12f, BottomRadius = 0.18f, Height = maxH * 0.9f, RadialSegments = 16 }, white, c + new Vector3(0, maxH * 0.45f, 0));
            for (int i = 0; i < 3; i++) W3Prop(grp, new TorusMesh { InnerRadius = 0.18f, OuterRadius = 0.24f, Rings = 20 }, i == 1 ? yel : teal, c + new Vector3(0, 0.3f + i * 0.22f, 0), null, null, false);
            W3Prop(grp, new SphereMesh { Radius = 0.14f, Height = 0.14f, IsHemisphere = true }, teal, c + new Vector3(0, maxH * 0.9f, 0));
            W3Light(Hx("#ffffff"), 1.2f, new Vector3(0, -0.2f, 0), 6);
        }
        if (mode == 3)
        {
            var stone = W3M(Hx("#3a3446"), 0.8f); var dial = W3M(Hx("#f0e0b0"), 0.5f, 0, Hx("#ffd880"), 1.6f); var hand = W3M(Hx("#1a1418"), 0.6f);
            var c = new Vector3(0.3f, 0, -0.5f);
            W3Prop(grp, new BoxMesh { Size = new Vector3(0.42f, maxH * 0.82f, 0.42f) }, stone, c + new Vector3(0, maxH * 0.41f, 0));
            W3Prop(grp, new CylinderMesh { TopRadius = 0, BottomRadius = 0.32f, Height = maxH * 0.16f, RadialSegments = 4 }, W3M(Hx("#2a2236"), 0.7f), c + new Vector3(0, maxH * 0.9f, 0), new Vector3(0, 45, 0));
            var face = c + new Vector3(0, maxH * 0.62f, 0.215f);
            W3Prop(grp, new CylinderMesh { TopRadius = 0.17f, BottomRadius = 0.17f, Height = 0.01f, RadialSegments = 32 }, dial, face, new Vector3(90, 0, 0), null, false);
            foreach (var (len, secs) in new[] { (0.13f, 12f), (0.09f, 60f) })
            {
                var piv = new Node3D { Position = face + new Vector3(0, 0, 0.012f) };
                grp.AddChild(piv);
                W3Prop(piv, new BoxMesh { Size = new Vector3(0.012f, len, 0.006f) }, hand, new Vector3(0, len / 2, 0), null, null, false);
                piv.CreateTween().SetLoops().TweenProperty(piv, "rotation:z", -Mathf.Tau, secs).AsRelative();
            }
            W3Light(Hx("#ffd890"), 1.6f, face + new Vector3(0, CityFloor, 0.3f), 2.5f);
        }
        if (mode == 0) W3Particles(1, new Color(0.7f, 0.8f, 1f, 0.5f), 400, 0.6f, 3.0f, 0.01f, -0.6f, -0.08f, 10f);
        W3Light(win, mode == 2 ? 0.6f : 1.0f, new Vector3(0, -0.6f, 0), 6);
    }

    // ---------------------------------------------------------------- ruins & castles

    void WRainbowRuins(Random r)
    {
        var g = new GroundSpec(GroundKind.Hills, W3Floor, 0.25f, 0.6f, 2, Hx("#4a6a30"), Hx("#5a7a3a"), Hx("#7a8a4a"), Hx("#6a5a40"), Grass: 0.6f);
        W3Ground(g);
        var grp = W3Group(new Vector3(0, W3Floor, 0));
        var stone = W3M(Hx("#c8a878"), 0.85f); var stone2 = W3M(Hx("#a88a60"), 0.9f);
        var c = new Vector3(0.2f, GroundH(g, 0.2f, 0.1f) - W3Floor, 0.1f);
        W3Prop(grp, new CylinderMesh { TopRadius = 1.05f, BottomRadius = 1.05f, Height = 0.03f, RadialSegments = 32 }, W3M(Hx("#d8b888"), 0.95f), c + new Vector3(0, 0.015f, 0));
        for (int tier = 0; tier < 4; tier++)
        {
            var seats = new List<Transform3D>();
            for (int i = 0; i < 40; i++)
            {
                float a = i / 40f * Mathf.Tau;
                if (MathF.Sin(a) > 0.55f && tier > 0) continue;   // broken open toward you
                float rr = 1.1f + tier * 0.13f;
                seats.Add(new Transform3D(new Basis(Vector3.Up, -a).Scaled(new Vector3(0.13f, 0.08f + tier * 0.06f, 0.18f)), c + new Vector3(MathF.Cos(a) * rr, (0.08f + tier * 0.06f) / 2, MathF.Sin(a) * rr * 0.8f)));
            }
            W3Many(grp, new BoxMesh { Size = Vector3.One }, tier % 2 == 0 ? stone : stone2, seats);
        }
        foreach (var x in new[] { -0.5f, 0.75f })
        {
            float h = x < 0 ? 0.75f : 0.62f;
            W3Prop(grp, new CylinderMesh { TopRadius = 0.07f, BottomRadius = 0.08f, Height = h, RadialSegments = 12 }, stone, c + new Vector3(x, h / 2, -0.8f));
        }
        var rainbow = Shade(@"shader_type spatial;
render_mode unshaded, blend_add, fog_disabled, cull_disabled, depth_draw_never;
void fragment() { vec3 h = clamp(abs(fract(UV.y + vec3(0.0, 0.667, 0.333)) * 6.0 - 3.0) - 1.0, 0.0, 1.0); ALBEDO = h * 0.35; }");
        W3Prop(grp, new TorusMesh { InnerRadius = 1.55f, OuterRadius = 1.75f, Rings = 48, RingSegments = 12 }, rainbow, c + new Vector3(0, -0.6f, -0.9f), new Vector3(80, 0, 0), null, false);
        W3Rocks(g, r, 40, Hx("#a89070"));
    }

    void WGoldenCastle(Random r)
    {
        var g = new GroundSpec(GroundKind.Hills, W3Floor, 0.35f, 0.5f, 6, Hx("#2a4a20"), Hx("#3a5a28"), Hx("#5a7a3a"), Hx("#4a4030"), Grass: 0.5f);
        W3Ground(g);
        var grp = W3Group(new Vector3(0, W3Floor, 0));
        var gold = W3M(Hx("#e0b040"), 0.3f, 0.85f, Hx("#a07010"), 0.35f); var roof = W3M(Hx("#f0c850"), 0.25f, 0.9f, Hx("#c08a10"), 0.4f);
        var c = new Vector3(0, GroundH(g, 0, -0.4f) - W3Floor, -0.4f);
        float maxH = W3Top - W3Floor - c.Y - 0.02f;
        W3Prop(grp, new BoxMesh { Size = new Vector3(1.4f, 0.32f, 0.8f) }, gold, c + new Vector3(0, 0.16f, 0));
        W3Prop(grp, new BoxMesh { Size = new Vector3(0.6f, 0.55f, 0.45f) }, gold, c + new Vector3(0, 0.28f, -0.1f));
        foreach (var (x, z, h) in new[] { (-0.7f, 0.4f, 0.45f), (0.7f, 0.4f, 0.45f), (-0.7f, -0.4f, 0.5f), (0.7f, -0.4f, 0.5f), (0f, -0.1f, maxH * 0.85f), (-0.25f, -0.3f, 0.65f), (0.25f, -0.3f, 0.65f) })
        {
            float hh = MathF.Min(h, maxH * 0.85f);
            W3Prop(grp, new CylinderMesh { TopRadius = 0.07f, BottomRadius = 0.08f, Height = hh, RadialSegments = 12 }, gold, c + new Vector3(x, hh / 2, z));
            W3Prop(grp, new CylinderMesh { TopRadius = 0, BottomRadius = 0.1f, Height = MathF.Min(0.2f, maxH - hh), RadialSegments = 12 }, roof, c + new Vector3(x, hh + MathF.Min(0.2f, maxH - hh) / 2, z));
        }
        W3Trees(g, r, 50, 1, Hx("#2f5a22"), Hx("#4a3424"), 1.3f, (x, z) => new Vector2(x, (z + 0.4f) * 1.4f).Length() > 1.2f);
        W3Light(Hx("#ffd060"), 2f, c + new Vector3(0, W3Floor + 0.5f, 0.6f), 3);
    }

    void WToonKingdom(Random r)
    {
        W3Layer(W3Floor + 0.02f, @"  float a = atan(p.y, p.x);
  float ray = step(0.5, fract(a * 4.0 / 3.1416 + TIME * 0.05));
  ALBEDO = mix(vec3(0.75, 0.95, 0.3), vec3(1.0, 0.98, 0.5), ray);
  ALPHA = 1.0;");
        var grp = W3Group(new Vector3(0, W3Floor, 0));
        var cover = W3M(Hx("#2ab06a"), 0.6f); var page = W3M(Hx("#fff8e8"), 0.9f);
        var c = new Vector3(0, 0.05f, 0.1f);
        foreach (var s in new[] { -1, 1 })
        {
            W3Prop(grp, new BoxMesh { Size = new Vector3(1.5f, 0.06f, 1.4f) }, cover, c + new Vector3(s * 0.76f, 0, 0), new Vector3(0, 0, -s * 6));
            W3Prop(grp, new BoxMesh { Size = new Vector3(1.4f, 0.06f, 1.3f) }, page, c + new Vector3(s * 0.72f, 0.06f, 0), new Vector3(0, 0, -s * 6));
        }
        var wallM = W3M(Hx("#efe6cc"), 0.7f); var roofM = W3M(Hx("#e0302a"), 0.5f); var door = W3M(Hx("#3a2a1a"), 0.8f);
        var b = c + new Vector3(0, 0.12f, -0.1f);
        W3Prop(grp, new BoxMesh { Size = new Vector3(0.8f, 0.3f, 0.45f) }, wallM, b + new Vector3(0, 0.15f, 0));
        W3Prop(grp, new BoxMesh { Size = new Vector3(0.2f, 0.16f, 0.02f) }, door, b + new Vector3(0, 0.08f, 0.235f));
        foreach (var (x, z, h) in new[] { (-0.45f, 0.2f, 0.42f), (0.45f, 0.2f, 0.42f), (-0.3f, -0.22f, 0.55f), (0.3f, -0.22f, 0.55f) })
        {
            W3Prop(grp, new CylinderMesh { TopRadius = 0.1f, BottomRadius = 0.11f, Height = h, RadialSegments = 14 }, wallM, b + new Vector3(x, h / 2, z));
            W3Prop(grp, new CylinderMesh { TopRadius = 0, BottomRadius = 0.14f, Height = 0.18f, RadialSegments = 14 }, roofM, b + new Vector3(x, h + 0.09f, z));
        }
        W3Particles(2, new Color(1f, 1f, 0.6f, 0.9f), 60, 4f, 0.1f, 0.04f, -0.8f, -0.3f);
        W3Light(Hx("#fff0a0"), 0.6f, new Vector3(0, -0.3f, 0.2f), 6);
    }

    void WDiceDungeon(Random r)
    {
        W3Layer(W3Floor + 0.02f, @"  vec2 cell = fract(p / 0.32);
  float line = 1.0 - step(0.06, cell.x) * step(cell.x, 0.94) * step(0.06, cell.y) * step(cell.y, 0.94);
  float tile = w3h(floor(p / 0.32));
  vec3 c = mix(vec3(0.42, 0.08, 0.08), vec3(0.55, 0.12, 0.1), tile);
  ALBEDO = mix(c, vec3(1.0, 0.85, 0.7), line * 0.8);
  ALPHA = 1.0;");
        var grp = W3Group(new Vector3(0, W3Floor, 0));
        var wallM = W3M(Hx("#4a4a52"), 0.85f); var die = W3M(Hx("#f4f0e8"), 0.5f); var pip = W3M(Hx("#1a1a1a"), 0.6f);
        foreach (var (x, z, w, d) in new[] { (0f, -OpenHZ + 0.2f, OpenHX * 2 - 0.4f, 0.14f), (-OpenHX + 0.2f, 0f, 0.14f, OpenHZ * 2 - 0.6f), (OpenHX - 0.2f, 0f, 0.14f, OpenHZ * 2 - 0.6f) })
            W3Prop(grp, new BoxMesh { Size = new Vector3(w, 0.4f, d) }, wallM, new Vector3(x, 0.2f, z));
        foreach (var (x, z, n) in new[] { (-1.2f, -0.4f, 5), (0.9f, 0.5f, 3), (1.8f, -0.9f, 6), (-0.2f, 0.9f, 2) })
        {
            float s = 0.26f;
            var dp = new Vector3(x, s / 2 + 0.02f, z);
            W3Prop(grp, new BoxMesh { Size = Vector3.One * s }, die, dp, new Vector3(0, (float)r.NextDouble() * 90, 0));
            var spots = n switch { 1 => new[] { (0f, 0f) }, 2 => new[] { (-1f, -1f), (1f, 1f) }, 3 => new[] { (-1f, -1f), (0f, 0f), (1f, 1f) }, 5 => new[] { (-1f, -1f), (1f, -1f), (0f, 0f), (-1f, 1f), (1f, 1f) }, _ => new[] { (-1f, -1f), (1f, -1f), (-1f, 0f), (1f, 0f), (-1f, 1f), (1f, 1f) } };
            foreach (var (px, pz) in spots) W3Prop(grp, new SphereMesh { Radius = 0.022f, Height = 0.02f }, pip, dp + new Vector3(px * 0.075f, s / 2, pz * 0.075f), null, null, false);
        }
        var fire = W3M(Hx("#ffb040"), 0.3f, 0, Hx("#ff9020"), 5f);
        for (int i = 0; i < 6; i++)
        {
            float x = -2.6f + i * 1.04f;
            W3Prop(grp, new SphereMesh { Radius = 0.04f, Height = 0.08f }, fire, new Vector3(x, 0.45f, -OpenHZ + 0.32f), null, null, false);
            W3Light(Hx("#ff9030"), 0.9f, new Vector3(x, W3Floor + 0.45f, -OpenHZ + 0.4f), 1.2f);
        }
        W3Light(Hx("#ff6a50"), 0.8f, new Vector3(0, -0.5f, 0.4f), 6);
    }

    // ---------------------------------------------------------------- mystic & space

    const string W3SpaceFloor = @"  vec2 q = p * 0.7;
  float n = w3fbm(q + TIME * 0.01);
  vec3 c = mix(neb_a, neb_b, smoothstep(0.35, 0.75, n)) * smoothstep(0.3, 0.8, w3fbm(q * 1.6 + 3.0)) * 1.1;
  c += neb_c * pow(w3fbm(q * 2.6 - n), 4.0) * 0.8;
  vec2 sc = p * 26.0; float sr = w3h(floor(sc));
  c += vec3(1.0) * step(0.975, sr) * smoothstep(0.35, 0.0, length(fract(sc) - 0.5)) * (0.6 + 0.4 * sin(TIME * 2.0 + sr * 50.0));
  ALBEDO = c;
  ALPHA = 1.0;";

    void WNeoSpace(Random r)
    {
        W3Layer(W3Floor + 0.02f, W3SpaceFloor, false, ("neb_a", Hx("#1a0a3a")), ("neb_b", Hx("#0a3a6a")), ("neb_c", Hx("#ff6ad8")));
        var grp = W3Group(new Vector3(0, W3Floor, 0));
        var planet = Shade("shader_type spatial;\n" + W3Noise + @"
varying vec3 lp;
void vertex() { lp = VERTEX; }
void fragment() {
  vec2 q = vec2(atan(lp.z, lp.x) + TIME * 0.05, lp.y * 3.0);
  float land = smoothstep(0.5, 0.56, w3fbm(q * 2.0));
  float cloud = smoothstep(0.55, 0.75, w3fbm(q * 3.0 + vec2(TIME * 0.08, 0.0)));
  vec3 c = mix(vec3(0.05, 0.22, 0.55), vec3(0.2, 0.5, 0.2), land);
  ALBEDO = mix(c, vec3(1.0), cloud * 0.8);
  ROUGHNESS = 0.6;
  EMISSION = vec3(0.2, 0.5, 1.0) * pow(1.0 - abs(dot(NORMAL, VIEW)), 3.0) * 1.5;
}");
        W3Prop(grp, new SphereMesh { Radius = 0.42f, Height = 0.84f, RadialSegments = 48, Rings = 24 }, planet, new Vector3(1.4f, 0.55f, -0.7f));
        W3Particles(2, new Color(0.8f, 0.85f, 1f, 0.9f), 120, 5f, 0.05f, 0.025f, -1.0f, -0.2f);
        W3Light(Hx("#c8d8ff"), 1.6f, new Vector3(0.4f, -0.2f, 0.2f), 6);
    }

    void WPlasma(Random r)
    {
        W3Layer(W3Floor + 0.02f, W3SpaceFloor, false, ("neb_a", Hx("#120420")), ("neb_b", Hx("#3a0a5a")), ("neb_c", Hx("#c060ff")));
        W3Mist(-0.9f, Hx("#b060ff"), Hx("#2a0a4a"), 0.48f, 0.8f, 0.5f, 2.0f, 0.5f);
        var grp = W3Group(new Vector3(0, W3Floor, 0));
        var bolt = W3M(Hx("#e0c0ff"), 0.3f, 0, Hx("#b080ff"), 5f);
        for (int i = 0; i < 7; i++)
        {
            var p = new Vector3((float)(r.NextDouble() * 2 - 1) * 2.6f, 0.95f, (float)(r.NextDouble() * 2 - 1) * 1.7f);
            for (int k = 0; k < 6; k++)
            {
                var q = p + new Vector3((float)(r.NextDouble() - 0.5) * 0.35f, -0.15f, (float)(r.NextDouble() - 0.5) * 0.35f);
                var d = q - p;
                W3Prop(grp, new CylinderMesh { TopRadius = 0.008f, BottomRadius = 0.008f, Height = d.Length(), RadialSegments = 4 }, bolt, (p + q) / 2, null, null, false).Basis = new Basis(new Quaternion(Vector3.Up, d.Normalized()));
                p = q;
            }
        }
        W3Particles(2, new Color(0.8f, 0.5f, 1f, 0.9f), 140, 3f, 0.25f, 0.03f, -1.0f, -0.2f);
        W3Light(Hx("#a060ff"), 2.2f, new Vector3(0, -0.4f, 0), 6);
    }

    void WFusionGate(Random r)
    {
        W3Layer(W3Floor + 0.02f, @"  vec2 cell = fract(p / 0.3);
  float line = 1.0 - step(0.04, cell.x) * step(cell.x, 0.96) * step(0.04, cell.y) * step(cell.y, 0.96);
  ALBEDO = mix(vec3(0.02, 0.04, 0.03), vec3(0.3, 1.0, 0.6), line);
  ALPHA = 1.0;");
        W3Layer(-0.5f, @"  vec2 q = p - vec2(0.0, -0.3);
  float rr = length(q * vec2(0.9, 1.2)), a = atan(q.y, q.x);
  float sw = fract(a / 6.2832 * 3.0 + log(rr + 0.05) * 1.3 - TIME * 0.25);
  float arm = smoothstep(0.32, 0.0, abs(sw - 0.5)) * smoothstep(2.8, 0.15, rr);
  ALBEDO = mix(vec3(0.5, 0.2, 1.0), vec3(1.0, 0.9, 1.0), smoothstep(0.6, 0.0, rr));
  ALPHA = arm * 0.75 + smoothstep(0.35, 0.0, rr) * 0.8;", true);
        W3Mist(-0.75f, Hx("#8a4aff"), Hx("#1a0a3a"), 0.5f, 0.55f, 0.6f, 2.2f, 0.3f);
        W3Particles(2, new Color(0.7f, 0.5f, 1f, 0.9f), 120, 4f, 0.15f, 0.03f, -0.8f, -0.3f);
        W3Light(Hx("#8a4aff"), 2f, new Vector3(0, -0.4f, -0.3f), 6);
    }

    void WOrichalcos(Random r)
    {
        var g = new GroundSpec(GroundKind.Flat, W3Floor + 0.08f, 0.2f, 0.7f, 3, Hx("#0c100e"), Hx("#121814"), Hx("#1a201a"), Hx("#0a0c0a"));
        W3Ground(g);
        W3Layer(W3Floor + 0.1f, @"  vec2 q = p * vec2(1.0, 1.35);
  float rr = length(q), a = atan(q.y, q.x);
  float glow = smoothstep(0.03, 0.0, abs(rr - 1.95)) + smoothstep(0.02, 0.0, abs(rr - 1.75));
  for (int k = 0; k < 6; k++) {
    float ang = float(k) * 1.0472 + (k < 3 ? 0.0 : 0.5236) + TIME * 0.03;
    glow += smoothstep(0.025, 0.0, abs(dot(q, vec2(cos(ang), sin(ang))) - 0.875)) * step(rr, 1.76);
  }
  glow += smoothstep(0.02, 0.0, abs(rr - 1.85)) * step(0.5, fract(a * 9.0 + TIME * 0.1)) * 0.7;
  ALBEDO = vec3(0.2, 1.0, 0.45) * (1.5 + 0.4 * sin(TIME * 2.0));
  ALPHA = clamp(glow, 0.0, 1.0) + exp(-abs(rr - 1.9) * 5.0) * 0.15;", true);
        W3Particles(0, new Color(0.3f, 1f, 0.5f, 0.9f), 160, 3f, 0.3f, 0.03f, -1.0f, -0.4f);
        W3Mist(-0.95f, Hx("#3aff7a"), Hx("#0a2a14"), 0.55f, 0.35f, 0.5f, 1.0f, 0.3f);
        W3Light(Hx("#3aff6a"), 2.4f, new Vector3(0, -0.6f, 0), 6);
    }
}
