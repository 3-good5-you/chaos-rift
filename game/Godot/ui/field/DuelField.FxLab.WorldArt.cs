using Godot;
using PoC.Engine;

namespace PoC.Game.UI;

/// Painted Field Spell plates (2026-11-23): the user's own art, filling the field inside its outer edge, after the
/// primitive 3D worlds were rejected. Lab-only test for now: PNGs in assets/fieldart (git-ignored by Godot via
/// .gdignore, loaded from disk at runtime).
public partial class DuelField
{
    /// The painting spans this much more than the field: art made with the "central third is the play area" prompts
    /// shows only its middle on the field and the rest round the table.
    const float ArtScale = 2.2f;
    /// The outside's blur in the painting's own pixels (1.9 = the user's 25%, 2026-11-23); the lab slider changes it.
    static float wBlurPx = 1.9f;
    /// Per-plate blur where the user picked one (px; 0.75 = 10%).
    static readonly Dictionary<string, float> ArtBlurFor = new() { ["jurassic_world_2.png"] = 0.75f, ["rising_air_current_1.png"] = 0.75f, ["mountain_1.png"] = 2.625f, ["umiiruka_1.png"] = 0.75f, ["mausoleum_of_the_emperor_1.png"] = 2.625f, ["molten_destruction_1.png"] = 0.75f, ["wasteland_1.png"] = 0.75f, ["necrovalley_1.png"] = 0.75f, ["mound_of_the_bound_creator_1.png"] = 1.5f, ["advanced_dark_2.png"] = 0.75f, ["dark_sanctuary_1.png"] = 0.75f, ["fallen_paradise_1.png"] = 0.375f, ["pandemonium_2.png"] = 0.525f, ["spider_web_1.png"] = 0.375f, ["venom_swamp_2.png"] = 0.525f, ["yami_1.png"] = 0.75f, ["chorus_of_sanctuary_1.png"] = 0.75f, ["clear_world_2.png"] = 0.75f, ["light_barrier_2.png"] = 0.375f, ["the_sanctuary_in_the_sky_1.png"] = 0.75f };   // 2026-11-23
    /// Plates made to the older "central 60 percent" framing.
    static readonly Dictionary<string, float> ArtScaleFor = new() { ["forest_3.png"] = 1.35f };

    /// Locked plates (the user's picks): card → file in assets/fieldart.
    static readonly Dictionary<string, string> ArtLocked = new() { ["Forest"] = "forest_3.png", ["Umi"] = "umi_2.png", ["Jurassic World"] = "jurassic_world_2.png", ["Gaia Power"] = "gaia_power_1.png", ["Sogen"] = "sogen_1.png", ["Rising Air Current"] = "rising_air_current_1.png", ["Mountain"] = "mountain_1.png", ["A Legendary Ocean"] = "a_legendary_ocean_1.png", ["Umiiruka"] = "umiiruka_1.png", ["Mausoleum of the Emperor"] = "mausoleum_of_the_emperor_1.png", ["Molten Destruction"] = "molten_destruction_1.png", ["Wasteland"] = "wasteland_1.png", ["Necrovalley"] = "necrovalley_1.png", ["Mound of the Bound Creator"] = "mound_of_the_bound_creator_1.png", ["Advanced Dark"] = "advanced_dark_2.png", ["Dark Sanctuary"] = "dark_sanctuary_1.png", ["Fallen Paradise"] = "fallen_paradise_1.png", ["Pandemonium"] = "pandemonium_2.png", ["Spider Web"] = "spider_web_1.png", ["Venom Swamp"] = "venom_swamp_2.png", ["Yami"] = "yami_1.png", ["Chorus of Sanctuary"] = "chorus_of_sanctuary_1.png", ["Clear World"] = "clear_world_2.png", ["Light Barrier"] = "light_barrier_2.png", ["The Sanctuary in the Sky"] = "the_sanctuary_in_the_sky_1.png" };   // 2026-11-23

    /// The batch under test: when not empty, the Round 3 lab lists only these cards' plates (2026-11-25: city, ruins & castles, space).
    static readonly string[] ArtBatch = { "clock_tower_prison", "dark_city", "skyscraper", "skyscraper_2_hero_city", "ancient_city_rainbow_ruins", "dice_dungeon", "golden_castle_of_stromberg", "toon_kingdom", "fusion_gate" };
    /// Set when another sample is clicked while a plate shows: the plate gives way at once.
    bool artCancel;
    /// `--artall`: list every plate, locked ones too (checks across all of them).
    static bool ArtAll => OS.GetCmdlineUserArgs().Contains("--artall");

    void WorldArtRows(Action<string, string, (string, Func<Task>)[]> add)
    {
        var dir = ProjectSettings.GlobalizePath("res://assets/fieldart");
        if (!DirAccess.DirExistsAbsolute(dir)) return;
        var files = DirAccess.GetFilesAt(dir).Where(f => f.EndsWith(".png") && (ArtBatch.Length == 0 || ArtAll || ArtBatch.Contains(f[..f.LastIndexOf('_')]))).OrderBy(f => f).ToArray();
        int n = 590;
        const string G = "FIELD SPELL ART · painted plates";
        foreach (var grp in files.GroupBy(f => f[..f.LastIndexOf('_')]))   // one row per card; the locked pick is listed first
            add(G, $"{n++}  {grp.Key} glow-through surroundings",
                grp.OrderBy(f => ArtLocked.ContainsValue(f) ? 0 : 1).ThenBy(f => f)
                   .Select((f, i) => ($"{(char)('A' + i)} · {f}{(ArtLocked.ContainsValue(f) ? " (LOCKED)" : "")}", (Func<Task>)(() => WArtShow(grp.Key, dir + "/" + f)))).ToArray());
        // reveal styles, each on a dark and a bright locked plate
        var rows = new List<(string, Func<Task>)>();
        for (int i = 0; i < Reveals.Length; i++)
            foreach (var (card, f) in new[] { ("yami", "yami_1.png"), ("the_sanctuary_in_the_sky", "the_sanctuary_in_the_sky_1.png") })
            { int k = i; rows.Add(($"R{k + 1} · {Reveals[k].Name} · {card}", () => WArtShow(card, dir + "/" + f, k))); }
        add(G, "589  reveal style (how a plate appears)", rows.ToArray());
        // the tile reveal's sound (user 2026-11-25: tiles picked; they read as a pixel reveal, so the sounds are digital)
        var snd = new List<(string, Func<Task>)>();
        for (int i = 0; i < TileSounds.Length; i++)
            foreach (var (card, f) in new[] { ("yami", "yami_1.png"), ("the_sanctuary_in_the_sky", "the_sanctuary_in_the_sky_1.png") })
            { int k = i; snd.Add(($"M{k + 1} · {TileSounds[k].Name} · {card}", () => WArtShow(card, dir + "/" + f, 3, k))); }
        add(G, "588  tile reveal sound", snd.ToArray());
        // the Field Spell destroyed, or replaced by another (Yami, then The Sanctuary in the Sky)
        string ya = dir + "/yami_1.png", sk = dir + "/the_sanctuary_in_the_sky_1.png";
        add(G, "587  field destroyed / replaced", new (string, Func<Task>)[]
        {
            ("D1 · destroyed: tiles flip back into the Field Zone (PICKED)", () => WArtChange(ya, null)),
            ("X1 · replaced: new tiles flip in over the old (PICKED)", () => WArtChange(ya, sk)),
        });
    }

    /// Mirror-repeat, so a picture carries on past its edges without a seam.
    const string WMirror = "vec2 mir(vec2 t) { t = mod(t, 2.0); return mix(t, 2.0 - t, step(1.0, t)); }\n";

    /// Option 1's shared GLSL: the painting's mapping over the whole mat, and the soft dissolve front (an uneven
    /// oval from the centre of the field, in world units) that brings the plate and then the outside in.
    const string WArtCommon = @"
uniform vec2 half_ = vec2(3.46, 2.26);
uniform float img_aspect = 1.5;
uniform float img_scale = 1.35;
uniform float spread = 100.0;
vec2 amap(vec2 p) {
  vec2 uv = p / (half_ * 2.0 * img_scale) + 0.5;
  float oa = half_.x / half_.y;
  if (img_aspect > oa) uv.x = (uv.x - 0.5) * oa / img_aspect + 0.5; else uv.y = (uv.y - 0.5) * img_aspect / oa + 0.5;
  return uv;
}
uniform int rmode = 0;   // reveal style: 0 oval dissolve, 1 burn from the Field Zone, 2 sweep from your side, 3 tiles, 4 ripple
uniform vec2 rorigin = vec2(-2.7, 0.62);   // your Field Zone
uniform vec3 rglow = vec3(0.0);   // the moving edge's light (added on top)
float wfront(vec2 p) {
  if (rmode == 1) return length((p - rorigin) * vec2(0.9, 1.1)) + (w3fbm(p * 0.9 + 3.0) - 0.5) * 3.0;
  if (rmode == 2) return (7.0 - p.y) * 1.3 + (w3fbm(vec2(p.x * 0.6, 1.0)) - 0.5) * 1.6;
  if (rmode == 3) { vec2 cell = floor(p / 0.5); return length((cell + 0.5) * 0.5 - rorigin) + w3h(cell) * 2.2; }
  if (rmode == 4) return length(p * vec2(0.8, 1.15));
  return length(p * vec2(0.85, 1.25)) + (w3fbm(p * 0.55 + 7.0) - 0.5) * 2.4;
}
float wsoft() { return rmode == 3 ? 0.08 : rmode == 4 ? 0.35 : 1.1; }
float wreveal(vec2 p) { return smoothstep(spread + wsoft(), spread - wsoft(), wfront(p)); }
vec3 wedge(vec2 p) {   // a thin lit rim just inside the moving front
  float w = rmode == 1 ? 0.18 : rmode == 2 ? 0.25 : rmode == 3 ? 0.2 : 0.15;
  float d = wfront(p) - spread + w;
  float g = exp(-d * d / (w * w));
  if (rmode == 1) g *= 0.4 + 1.2 * w3fbm(p * 3.0 + spread);   // embers: the burning edge flickers along its length
  return rglow * g;
}
";

    /// The painting replacing the whole mat (its rounded outline), above it, dissolving in from the centre.
    const string WPlateFull = @"
uniform sampler2D art : source_color, filter_linear_mipmap;
uniform float corner = 0.28;
varying vec3 wpos;
void vertex() { wpos = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz; }
void fragment() {
  vec2 p = wpos.xz;
  float od = w3box(p, half_ - corner) - corner;   // > 0 outside the painting's rounded outline
  if (od > fwidth(od)) discard;
  ALBEDO = texture(art, amap(p)).rgb * 0.92 + wedge(p);
  ALPHA = wreveal(p) * clamp(0.5 - od / fwidth(od), 0.0, 1.0);   // a one-pixel soft edge (a hard cut-out stair-steps)
}";

    /// The painting carried on round the table: the same picture, mirrored past its own edges so detail goes all the
    /// way out, with one even light blur (no fade with distance).
    const string WGroundArt = @"
uniform sampler2D art : source_color, filter_linear_mipmap, repeat_disable;
uniform vec2 outer_half = vec2(3.93, 2.73);
uniform float outer_r = 0.75;
uniform float blur_px = 1.9;   // the outside's light blur: radius in the painting's own pixels (works however big it is shown)
varying vec3 wpos;
vec3 soft(vec2 u) {   // a 5x5 Gaussian (sigma = 0.6 x blur_px painting pixels): a real blur, no doubled edges
  vec2 r = 0.6 * blur_px / vec2(textureSize(art, 0));
  vec3 c = vec3(0.0); float ws = 0.0;
  for (int j = -2; j <= 2; j++) for (int i = -2; i <= 2; i++) {
    float w = exp(-0.5 * float(i * i + j * j));
    c += texture(art, mir(u + vec2(float(i), float(j)) * r)).rgb * w; ws += w;
  }
  return c / ws;
}
void vertex() { wpos = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz; }
void fragment() {
  vec2 p = wpos.xz;
  float hd = w3box(p, outer_half - outer_r) - outer_r;   // < 0 inside the table's footprint
  if (hd < -fwidth(hd)) discard;
  vec2 uv = amap(p);
  // past the edge the picture is mirrored; near a fold it shows a copy shifted half a picture along that axis (whose
  // folds lie elsewhere), handed over softly along wobbly lines, so no fold reads as a mirror image
  float n = (w3fbm(p * 0.7 + 11.0) - 0.5) * 0.12;
  vec2 dd = abs(uv - round(uv));                                   // distance to the nearest fold, per axis
  vec2 po = max(-uv, uv - 1.0);                                    // > 0 past the painting's edge, per axis
  float s = -0.1 * w3fbm(p * 0.7 + 23.0);                          // hand-over line: wobbles just inside the edge, never past it
  vec2 wf = smoothstep(0.22, 0.08, dd + n) * smoothstep(s - 0.04, s, po);
  // only the copies that show here are blurred (each blur is 25 taps)
  vec3 lo = wf.y < 1.0 ? mix(wf.x < 1.0 ? soft(uv) : vec3(0.0), wf.x > 0.0 ? soft(uv + vec2(0.5, 0.0)) : vec3(0.0), wf.x) : vec3(0.0);
  vec3 hi = wf.y > 0.0 ? mix(wf.x < 1.0 ? soft(uv + vec2(0.0, 0.5)) : vec3(0.0), wf.x > 0.0 ? soft(uv + 0.5) : vec3(0.0), wf.x) : vec3(0.0);
  vec3 c = mix(lo, hi, wf.y);
  ALBEDO = c * 0.92 + wedge(p);   // same colour as the plate on the field: no grey-out, no grain
  ALPHA = wreveal(p) * clamp(0.5 + hd / fwidth(hd), 0.0, 1.0);   // soft one-pixel edge where it meets the table's side
}";

    /// Shows a Field Spell plate: the painting over the field inside the player rim and carried on round the table,
    /// dissolving in from the centre, with a live blur slider for the outside.
    /// Reveal styles for the lab: name, edge light, how far the front travels, seconds.
    static readonly (string Name, Color Glow, float End, double Dur)[] Reveals =
    {
        ("oval dissolve (now)", new Color(0, 0, 0), 24f, 4.6), ("burn from the Field Zone", new Color(0.75f, 0.35f, 0.1f), 32f, 4.6),
        ("sweep from your side", new Color(0.9f, 0.75f, 0.4f), 44f, 4.2), ("tiles from the Field Zone", new Color(0.25f, 0.4f, 0.5f), 32f, 4.0),
        ("ripple from the centre", new Color(0.8f, 0.9f, 1.0f), 36f, 3.2),
    };

    /// The tile reveal's sound: one of the game's own card sounds per tile cluster, fired by the live front itself (so it can never drift from the picture), pitch rising with the wave.
    static readonly (string Name, string[] Taps, float Lo, float Hi)[] TileSounds =
    {
        ("card-set taps", new[] { "SE_LAND_MT_SET" }, 0.9f, 1.35f),
        ("card slides", new[] { "SE_CARD_MOVE_01", "SE_CARD_MOVE_02", "SE_CARD_MOVE_03", "SE_CARD_MOVE_04" }, 0.95f, 1.3f),
        ("card-view ticks", new[] { "SE_CARDVIEW_01", "SE_CARDVIEW_02" }, 0.9f, 1.5f),
        ("draw flicks", new[] { "SE_CARD_DRAW_01", "SE_CARD_DRAW_02", "SE_CARD_DRAW_03", "SE_CARD_DRAW_04" }, 0.95f, 1.4f),
    };

    /// Fronts at which the tiles on screen land (same formula as wfront mode 3), sorted.
    /// Only tiles the camera actually shows count (a tap for a tile off screen sounds out of step).
    float[] TileFronts()
    {
        var view = GetViewport().GetVisibleRect();
        return (from cx in Enumerable.Range(-60, 120) from cz in Enumerable.Range(-60, 80)
                let c = new Vector2((cx + 0.5f) * 0.5f, (cz + 0.5f) * 0.5f)
                let w = new Vector3(c.X, 0, c.Y)
                where !cam.IsPositionBehind(w) && view.HasPoint(cam.UnprojectPosition(w))
                select (c - new Vector2(-2.7f, 0.62f)).Length() + W3H(cx, cz) * 2.2f).OrderBy(f => f).ToArray();
    }

    /// One painted plate on the table: its two materials and the front that drives its reveal (and the tile taps).
    sealed class ArtPlate { public ShaderMaterial Plate = null!, Ground = null!; public Action<float> Front = null!; public float End; }

    /// Builds a plate, hidden (front at -3). `layer` lifts it over an older plate (a Field Spell replacing another).
    ArtPlate WArtPlate(string path, int mode = 3, int sound = 0, int layer = 0)
    {
        var file = System.IO.Path.GetFileName(path);
        var img = Image.LoadFromFile(path);
        img.GenerateMipmaps();
        var tex = ImageTexture.CreateFromImage(img);
        float imgAspect = img.GetWidth() / (float)img.GetHeight();
        float artScale = ArtScaleFor.GetValueOrDefault(file, ArtScale);
        var fieldHalf = new Vector2(OpenHX, OpenHZ);
        // inside the mat's player rim (rim and table edges stay), covering the mat surface completely
        var m = Shade("shader_type spatial;\nrender_mode unshaded, cull_disabled, depth_draw_never;\n" + W3Noise + WArtCommon + WPlateFull,
            ("art", tex), ("img_aspect", imgAspect), ("half_", fieldHalf), ("corner", OpenR), ("img_scale", artScale), ("spread", -3f));
        m.RenderPriority = -20 + layer;   // drawn before the zone outlines and cards, so they stay on top of it
        W3Plane(new Vector2(MatW + 0.1f, MatD + 0.1f), 2, new Vector3(0, 0.004f + 0.001f * layer, 0), m);
        // hole = the table's real footprint (the mat slab and the dark slab under it), so no ring of the depths shows round it
        var bm = Shade("shader_type spatial;\nrender_mode unshaded, fog_disabled, cull_disabled, depth_draw_never;\n" + W3Noise + WMirror + WArtCommon + WGroundArt,
            ("art", tex), ("img_aspect", imgAspect), ("half_", fieldHalf), ("img_scale", artScale), ("outer_half", new Vector2(MatW / 2, MatD / 2)), ("outer_r", MatCorner), ("spread", -3f),
            ("blur_px", ArtBlurFor.GetValueOrDefault(file, 1.9f)));
        bm.RenderPriority = -22 + layer;
        Tmp(new MeshInstance3D { Mesh = new PlaneMesh { Size = new Vector2(90, 90) }, MaterialOverride = bm, Position = new Vector3(0, -0.04f + 0.001f * layer, 0), CastShadow = GeometryInstance3D.ShadowCastingSetting.Off }, world);
        var rv = Reveals[mode];
        foreach (var mm in new[] { m, bm }) { mm.SetShaderParameter("rmode", mode); mm.SetShaderParameter("rglow", rv.Glow); }
        var ts = TileSounds[Math.Clamp(sound, 0, TileSounds.Length - 1)];
        var fronts = mode == 3 ? TileFronts() : Array.Empty<float>();
        int crossed = 0; ulong lastTap = 0, lastUs = Time.GetTicksUsec(); var rnd = new Random(7); float lastRr = -3f;
        const float TapLead = 0.12f;   // the tap sound peaks ~0.1 s in, plus the audio buffer: fire that much early
        void Front(float rr)
        {
            m.SetShaderParameter("spread", rr); bm.SetShaderParameter("spread", rr);
            ulong us = Time.GetTicksUsec();
            float v = (rr - lastRr) / Math.Max((us - lastUs) / 1e6f, 1e-3f), ahead = rr + v * TapLead;   // where the front will be when the tap is heard
            lastRr = rr; lastUs = us;
            if (Math.Abs(v) > 150) { crossed = fronts.Count(f => f < rr); return; }   // a jump (the front reset), not a wave: no tap
            int n = 0;   // tiles crossed this frame, either way (flipping in, or flipping back out)
            while (crossed < fronts.Length && fronts[crossed] < ahead) { crossed++; n++; }
            while (crossed > 0 && fronts[crossed - 1] > ahead) { crossed--; n++; }
            if (n == 0 || Time.GetTicksMsec() - lastTap < 55) return;   // at most ~18 taps a second; a bigger cluster plays louder
            lastTap = Time.GetTicksMsec();
            float k = Math.Clamp(rr / rv.End, 0, 1);
            PlayAudio(SfxPath(ts.Taps[rnd.Next(ts.Taps.Length)]), Mathf.Lerp(ts.Lo, ts.Hi, k) * (0.96f + 0.08f * (float)rnd.NextDouble()), Math.Clamp(0.45f + 0.08f * n, 0.45f, 1f));
        }
        return new ArtPlate { Plate = m, Ground = bm, Front = Front, End = rv.End };
    }

    /// Runs a plate's front from one place to another (the tiles flip in going up, back out going down).
    async Task WArtWave(ArtPlate p, float from, float to, double dur)
    {
        CreateTween().TweenMethod(Callable.From<float>(p.Front), from, to, dur).SetTrans(Tween.TransitionType.Sine).SetEase(Tween.EaseType.InOut);
        await Wait(dur);
    }

    /// While plates show: no bloom, a neutral tonemap, the depths' haze and motes hidden (they washed the painting out).
    void WArtScene(List<Action> restore)
    {
        w3Rise.Clear(); w3Grow.Clear(); w3Fx.Clear();
        if (world.GetChildren().OfType<WorldEnvironment>().FirstOrDefault()?.Environment is { } wenv)
        {
            float bloom = wenv.GlowBloom, expo = wenv.TonemapExposure; var tm = wenv.TonemapMode;
            wenv.GlowBloom = 0f; wenv.TonemapMode = Godot.Environment.ToneMapper.Linear; wenv.TonemapExposure = 1f;   // the painting's own colours
            restore.Add(() => { wenv.GlowBloom = bloom; wenv.TonemapMode = tm; wenv.TonemapExposure = expo; });
        }
        foreach (var n in world.GetChildren().OfType<Node3D>().Where(n => n.Visible && (n is GpuParticles3D || n is MeshInstance3D { Mesh: PlaneMesh, MaterialOverride: ShaderMaterial hm } && hm.Shader is { } hs && SourceOf(hs) == HazeShader.Replace("\r\n", "\n"))))
        { n.Visible = false; restore.Add(() => { if (IsInstanceValid(n)) n.Visible = true; }); }
    }

    /// Holds a sample until another one is clicked (the batch check at 4x speed moves on after 11 s).
    async Task WArtHold()
    {
        artCancel = false;
        for (double t = 0; !artCancel && (Godot.Engine.TimeScale <= 1 || t < 11); t += 0.1) await Wait(0.1);
    }

    async Task WArtShow(string name, string path, int mode = 3, int sound = 0)
    {
        var restore = new List<Action>();
        try
        {
            R3Note($"{name} · {System.IO.Path.GetFileName(path)}");
            WArtScene(restore);
            var p = WArtPlate(path, mode, sound);
            _ = WArtWave(p, -3f, p.End, Reveals[mode].Dur);
            // lab: a slider to tune the outside blur live
            wBlurPx = ArtBlurFor.GetValueOrDefault(System.IO.Path.GetFileName(path), 1.9f);
            var lbl = new Label { Position = new Vector2(W / 2 - 220, 64), Size = new Vector2(440, 24), HorizontalAlignment = HorizontalAlignment.Center };
            var sl = new HSlider { MinValue = 0, MaxValue = 4, Step = 0.05, Value = wBlurPx, Position = new Vector2(W / 2 - 220, 90), Size = new Vector2(440, 24) };
            void Show() => lbl.Text = $"OUTSIDE BLUR  {wBlurPx / 7.5f * 100:0}%   ({wBlurPx:0.00} px)";
            Show();
            sl.ValueChanged += v => { wBlurPx = (float)v; p.Ground.SetShaderParameter("blur_px", wBlurPx); Show(); };
            Tmp(lbl); Tmp(sl);
            if (mode != 3) Sfx("SE_FIELD_MAT032_PHASE4_P");   // tiles: only the taps (user 2026-11-25: no opening sound)
            await WArtHold();
            if (!artCancel) await WArtWave(p, p.End, -3f, 2.4);   // on the way out the wave draws back in to the table
        }
        finally
        {
            foreach (var r in restore) r();
        }
    }

    /// The Field Spell leaving play (destroyed) or being replaced by another (2026-11-25, lab row 587; user picked
    /// D1 + X1 over flipping out from the Field Zone and over clearing the old field first).
    async Task WArtChange(string from, string? to)
    {
        var restore = new List<Action>();
        try
        {
            R3Note(to == null ? $"destroyed · {System.IO.Path.GetFileName(from)}" : $"replaced · {System.IO.Path.GetFileName(from)} → {System.IO.Path.GetFileName(to)}");
            WArtScene(restore);
            artCancel = false;
            var a = WArtPlate(from);
            await WArtWave(a, -3f, a.End, 4.0);   // the first Field Spell as it stands
            for (double t = 0; t < 1.6 && !artCancel; t += 0.1) await Wait(0.1);
            if (artCancel) return;
            if (to == null)   // destroyed: the card-break, then the tiles flip back out, the far ones first, the last into the Field Zone
            {
                Sfx("SE_CARD_ST_BREAK");
                await WArtWave(a, a.End, -3f, 2.6);
            }
            else   // replaced: the new Field Spell's tiles flip in over the old one, from the Field Zone
            {
                var b = WArtPlate(to, layer: 1);
                await WArtWave(b, -3f, b.End, 4.0);
            }
            await WArtHold();
        }
        finally
        {
            foreach (var r in restore) r();
        }
    }
}
