using Godot;
using PoC.Engine;

namespace PoC.Game.UI;

/// FX Lab "OG icons" round 2 (2026-11-21). Round 1 (Batch7) was rejected wholesale: too small, generic, wrong ideas,
/// weak timing. Round 2 builds each idea from Master Duel pieces that fit the card (assets/vfx/md3: Summoned Skull's
/// own MD finish, an MD earthquake card's crack-light and rock chunks, gold feathers, a claw hand, god rays, light
/// curtains, a hex barrier, smoke flipbooks), at a larger scale, with monsters that rise and slam, a camera zoom on
/// the big moment and a clear wind-up / hit / settle. Lit table only (dark is for the Gods). Rows 101-112.
public partial class DuelField
{
    void Batch8Rows(Action<int, string, Func<int, Task>, string[]> row)
    {
        void Ico(int n, string name, params (string Idea, Func<Task> Run)[] ideas) =>
            row(n, name, style => ideas[style - 1].Run(), ideas.Select((x, i) => $"{(char)('A' + i)} · {x.Idea}").ToArray());
        Ico(101, "Summoned Skull", ("rise and discharge", Skull2Rise), ("lightning rain", Skull2Rain), ("dark circle", Skull2Circle));
        Ico(102, "Dark Magician Girl", ("petal storm", Dmg2Petals), ("rise and twirl", Dmg2Twirl), ("dark burning attack", Dmg2Burning));
        Ico(103, "Gaia The Fierce Knight", ("cavalry charge", Gaia2Charge), ("twin lances", Gaia2Lances), ("spiral drill", Gaia2Drill));
        Ico(104, "Buster Blader", ("great slash", Blader2Slash), ("planted sword", Blader2Sword), ("dragon slayer", Blader2Slayer));
        Ico(105, "Blue-Eyes Ultimate Dragon", ("three-head braid", Ultimate2Braid), ("vortex", Ultimate2Vortex), ("three rise as one", Ultimate2Rise));
        Ico(106, "Kuriboh", ("puffball shield", Kuri2Puff), ("multiply", Kuri2Multiply), ("bounce away", Kuri2Bounce));
        Ico(107, "Fissure", ("split under it", Fissure2Split), ("quake line", Fissure2Quake), ("magma", Fissure2Magma));
        Ico(108, "Graceful Charity", ("angel wings", Charity2Wings), ("god ray", Charity2Ray), ("halo", Charity2Halo));
        Ico(109, "Snatch Steal", ("the claw", Snatch2Claw), ("gold chain", Snatch2Chain), ("lasso", Snatch2Lasso));
        Ico(110, "Thousand Knives", ("fan volley", Knives2Fan), ("closing ring", Knives2Ring), ("knife rain", Knives2Rain));
        Ico(111, "Solemn Judgment", ("ray of judgment", Solemn2Ray), ("seal stamp", Solemn2Seal), ("the price", Solemn2Price));
        Ico(112, "Waboku", ("three curtains", Waboku2Curtains), ("hex barrier", Waboku2Barrier), ("still water", Waboku2Water));
    }

    // ---------------------------------------------------------------- the kit for this round

    /// One cell (or a flipbook run when `flip`) of a Master Duel sheet: `grid` cells across/down. `keep` = its own
    /// colours (the bursts are painted), otherwise the texture is tinted `col`. `boost` > 1 blooms.
    const string CellFx = @"uniform vec2 grid = vec2(1.0); uniform float cell = 0.0; uniform float flip = 0.0; uniform float keep = 0.0; uniform float boost = 1.0;
uniform float fin = 0.06; uniform float fout = 0.35; uniform float soft = 0.0;
void fragment() {
  float n = grid.x * grid.y; float c = flip > 0.5 ? floor(min(t, 0.999) * n) : cell;
  vec2 g = vec2(mod(c, grid.x), floor(c / grid.x));
  vec4 tx = texture(tex, (g + clamp(UV, 0.004, 0.996)) / grid);
  ALBEDO = mix(tx.rgb * col.rgb, tx.rgb, keep) * boost;
  float e = soft > 0.0 ? smoothstep(0.0, soft, min(min(UV.x, 1.0 - UV.x), min(UV.y, 1.0 - UV.y))) : 1.0;
  ALPHA = clamp(tx.a * col.a * amt * env(fin, fout) * e, 0.0, 1.0);
}";

    MeshInstance3D Md(string tex, Vector3 at, Vector2 size, double life, Color col, Basis? basis = null, bool mix = false, Vector2? grid = null, int cell = -1,
        bool flip = false, bool keep = false, float boost = 1.4f, float fin = 0.06f, float fout = 0.35f, float soft = 0f)
    {
        var g = grid ?? Vector2.One; int n = (int)(g.X * g.Y);
        return FxQuad(CellFx, at, size, life, col, basis ?? Bill, mix, "md3/" + tex, ("grid", g), ("cell", (float)(cell < 0 ? GD.RandRange(0, n - 1) : cell)), ("flip", flip ? 1f : 0f),
            ("keep", keep ? 1f : 0f), ("boost", boost), ("amt", 1f), ("fin", fin), ("fout", fout), ("soft", soft));
    }

    /// Smoke from the MD smoke flipbook (4x4), billowing up from `at`.
    void Smoke(Vector3 at, Color c, float size, double life = 0.9, float rise = 0.5f)
    {
        var q = Md("smoke44", at, new Vector2(size, size), life, c, Bill, true, new Vector2(4, 4), flip: true, boost: 1f, fin: 0.1f, fout: 0.5f);
        q.Rotate(Bill.Z, R(0, 6.28));
        q.CreateTween().TweenProperty(q, "position", at + Vector3.Up * rise, life).SetTrans(Tween.TransitionType.Quad).SetEase(Tween.EaseType.Out);
    }

    /// A ring of smoke round `at` (a landing, a quake).
    void DustRing(Vector3 at, Color c, float r, int n = 12, float size = 1.0f)
    {
        for (int i = 0; i < n; i++) { float a = i * Mathf.Tau / n + R(-0.1, 0.1); Smoke(at + new Vector3(Mathf.Cos(a) * r, 0.1f, Mathf.Sin(a) * r * 0.8f), c, size * R(0.8, 1.2), R(0.8, 1.1), 0.35f); }
    }

    /// A chunk of rock (MD dust sheet) thrown from `at` along `vel`, falling, tumbling.
    void Rock(Vector3 at, Vector3 vel, float size, double life, Color c)
    {
        var q = Md("rocks", at, new Vector2(size, size), life, c, Bill, true, new Vector2(2, 2), boost: 1f, fin: 0.02f, fout: 0.2f);
        float spin = R(-9, 9);
        q.CreateTween().TweenMethod(Callable.From<float>(k => { float s = k * (float)life; q.Transform = new Transform3D(Bill * new Basis(Vector3.Back, spin * s), at + vel * s + Vector3.Down * 4.5f * s * s); }), 0f, 1f, life);
    }

    /// The camera leans in toward the action (field of view narrows) and eases back. Real time.
    void Zoom(float by, double inT, double hold, double outT)
    {
        float f0 = cam.Fov;
        var tw = CreateTween().SetIgnoreTimeScale(true);
        tw.TweenProperty(cam, "fov", f0 - by, inT).SetTrans(Tween.TransitionType.Cubic).SetEase(Tween.EaseType.Out);
        tw.TweenInterval(hold);
        tw.TweenProperty(cam, "fov", f0, outT).SetTrans(Tween.TransitionType.Cubic).SetEase(Tween.EaseType.InOut);
    }

    /// The card (placed on `at`) stands up off its zone toward the camera, `up` high and `big` times its size, over `dur`.
    Transform3D RiseTo(View v, St at, float up, float big, double dur, float spin = 0)
    {
        Place(v, at); var home = Target(v, at);
        var top = new Transform3D(new Basis(Vector3.Up, spin) * new Basis(Vector3.Right, 1.15f) * Basis.FromScale(Vector3.One * big), home.Origin + Vector3.Up * up + Vector3.Back * 0.25f);
        Path(v, 0, dur, k => home.InterpolateWith(top, 1 - (1 - k) * (1 - k)));
        return top;
    }

    /// From standing (`from`) the card slams back down onto its zone in `dur`.
    void SlamDown(View v, St at, Transform3D from, double dur)
    {
        var home = Target(v, at);
        Path(v, 0, dur, k => from.InterpolateWith(home, k * k));
    }

    /// Bolts crackling round a point: `n` MD lightning strands (Summoned Skull's own) flicker for `dur`.
    void Crackle(Vector3 at, float r, double dur, Color c, int n = 10, string sheet = "sktnd")
    {
        for (int i = 0; i < n; i++)
        {
            double d = R(0, dur * 0.85);
            After(d, () =>
            {
                float a = R(0, 6.28);
                var q = Md(sheet, at + new Vector3(Mathf.Cos(a) * r * R(0.4, 1), R(-0.3, 0.5), Mathf.Sin(a) * r * R(0.3, 0.8)), new Vector2(R(0.9, 1.5), R(0.35, 0.55)), R(0.1, 0.18), c,
                    Bill * new Basis(Vector3.Back, R(-1.2, 1.2)), false, new Vector2(2, 4), boost: 2.2f, fin: 0.01f, fout: 0.4f);
            });
        }
    }

    /// One tall MD bolt striking `at` (its foot), with its ground burst.
    void MdBolt(Vector3 at, Color c, float h = 5f, float w = 1.2f, bool burst = true)
    {
        int cell = (int)GD.RandRange(0, 3);
        Md("vbolt", at + Bill.Y * h / 2, new Vector2(w, h), 0.22, c, Bill, false, new Vector2(4, 1), cell, boost: 2.6f, fin: 0.01f, fout: 0.6f);
        Md("vbolt", at + Bill.Y * h / 2, new Vector2(w * 2.2f, h), 0.16, c * new Color(0.6f, 0.6f, 0.8f), Bill, false, new Vector2(4, 1), cell, boost: 1.5f, fin: 0.01f, fout: 0.6f);
        if (burst) Md("skhit2", at + Vector3.Up * 0.2f, new Vector2(1.5f, 1.5f), 0.3, Colors.White, Bill * new Basis(Vector3.Back, R(0, 6.28)), keep: true, boost: 1.3f, fin: 0.02f, fout: 0.6f);
        Flash(at + Vector3.Up * 0.5f, c, 9f);
    }

    /// A 3D sword/knife of light (FxKit LightSword) pointing along `dir` from `tip`, `scale` its size.
    Node3D Blade(Vector3 tip, Vector3 dir, float scale, Color blade, Color trim, bool broad)
    {
        var s = LightSword(blade, trim, broad); world.AddChild(s);
        s.GlobalTransform = new Transform3D(KnifeBasis(tip, dir).Scaled(Vector3.One * scale), tip);
        return s;
    }

    void FadeFree(Node3D n, double delay, double dur = 0.25)
    {
        var tw = n.CreateTween(); tw.TweenInterval(delay);
        tw.TweenProperty(n, "scale", n.Scale * new Vector3(0.05f, 1.2f, 0.05f), dur).SetTrans(Tween.TransitionType.Back).SetEase(Tween.EaseType.In);
        tw.TweenCallback(Callable.From(n.QueueFree));
    }

    // ================================================================ 101 Summoned Skull (his own Master Duel finish pieces)

    static readonly Color Sk2 = new(0.7f, 0.45f, 1f), Sk2Pale = new(0.9f, 0.82f, 1f), Sk2Smoke = new(0.22f, 0.12f, 0.32f, 0.85f);

    /// A: he stands up out of his zone crackling with his own lightning, the camera leans in; at the top he
    /// discharges in an orange-violet burst with a ring and three bolts, then slams down: the table jolts, dust rolls.
    async Task Skull2Rise()
    {
        var v = Of(0, "Summoned Skull"); var at = Mon(v, 2, 0); var p = Grid3(at);
        Snd("SE_SOLO_GATE078_ELECTRIC");
        var top = RiseTo(v, at, 1.0f, 1.45f, 0.45);
        Zoom(7f, 0.45, 0.8, 0.5);
        Crackle(p + Vector3.Up * 1.0f, 1.1f, 0.75, Sk2Pale, 16);
        await Wait(0.6);
        Snd("SE_SOLO_KAMINARI_01");
        var c = top.Origin + Vector3.Back * -0.05f;
        Md("skhit", c, new Vector2(3.6f, 3.6f), 0.45, Colors.White, Bill * new Basis(Vector3.Back, R(0, 6.28)), keep: true, boost: 1.4f, fin: 0.02f, fout: 0.5f);
        var ring = Md("skring", c, new Vector2(1.2f, 1.2f), 0.5, Sk2Pale, Bill, boost: 2f, fin: 0.02f, fout: 0.6f);
        ring.CreateTween().TweenProperty(ring, "scale", Vector3.One * 3.2f, 0.5).SetTrans(Tween.TransitionType.Cubic).SetEase(Tween.EaseType.Out);
        for (int i = 0; i < 3; i++) { float a = i * Mathf.Tau / 3 + 0.4f; var q = p + new Vector3(Mathf.Cos(a) * 1.4f, 0, Mathf.Sin(a) * 1.0f); double d = i * 0.06; After(d, () => MdBolt(q, Sk2, 4.5f)); }
        ScreenFlash(Sk2, 0.25f, 0.25); Shake(0.12f);
        await Wait(0.3);
        SlamDown(v, at, top, 0.14);
        await Wait(0.14);
        Snd("SE_LAND_ADVANCE_HIGH");
        Shake(0.3f); HitStop(0.06); ScreenShock(p, 0.45, 0.7f); TableJolt(p, 12f);
        DustRing(p, Sk2Smoke, 0.9f, 12, 1.1f);
        Md("skhit2", p + Vector3.Up * 0.05f, new Vector2(2.6f, 2.6f), 0.35, Colors.White, Flat * new Basis(Vector3.Back, R(0, 6.28)), keep: true, fin: 0.02f, fout: 0.6f);
        Cue("land");
        await Wait(0.8);
    }

    /// B: lightning rain: his bolts hammer the table round the zone faster and faster, each with its burst; the last
    /// and biggest strikes the zone itself and he burns in from it with lightning crawling over him.
    async Task Skull2Rain()
    {
        var v = Of(0, "Summoned Skull"); var at = Mon(v, 2, 0); var p = Grid3(at);
        double t = 0;
        for (int i = 0; i < 7; i++)
        {
            float a = R(0, 6.28); var q = p + new Vector3(Mathf.Cos(a) * R(1.0, 2.0), 0, Mathf.Sin(a) * R(0.8, 1.4));
            double d = t; After(d, () => { MdBolt(q, i % 2 == 0 ? Sk2 : Sk2Pale, 4.5f); Snd("SE_DUEL_LIVE_THUNDER"); Shake(0.05f); });
            t += 0.26 - i * 0.025;
        }
        After(t - 0.3, () => Zoom(6f, 0.3, 0.6, 0.5));
        await Wait(t + 0.1);
        Snd("SE_ATTACK_A_DARK_DEFAULT_02");
        MdBolt(p, Sk2Pale, 6f, 2.4f); MdBolt(p + Vector3.Right * 0.2f, Sk2, 6f, 1.6f, false);
        Md("skhit", p + Vector3.Up * 0.4f, new Vector2(3.4f, 3.4f), 0.4, Colors.White, Bill * new Basis(Vector3.Back, R(0, 6.28)), keep: true, fin: 0.02f, fout: 0.5f);
        ScreenFlash(Colors.White, 0.35f, 0.2); Shake(0.25f); HitStop(0.05); TableJolt(p, 12f);
        await BuildIn(v, at, Sk2Pale, 0.5, new Vector2(0.5f, 0.5f), 8f, (s, k) => { if (GD.Randf() < 0.8f) Crawl(s, Sk2Pale); s.Set("glow_col", Sk2); s.Set("glow", (1 - k) * 0.8f); });
        DustRing(p, Sk2Smoke, 0.8f, 10, 0.9f);
        Cue("land");
        await Wait(0.8);
    }

    /// C: his ring burns into the table round the zone, lightning skittering over the ground inside it, dark smoke
    /// curling up; the smoke parts and he stands up out of the ring, then lies down as the ring flashes out.
    async Task Skull2Circle()
    {
        var v = Of(0, "Summoned Skull"); var at = Mon(v, 2, 0); var p = Grid3(at);
        Snd("C_mat_rumble");
        var ring = Md("skring", p with { Y = 0.02f }, new Vector2(0.4f, 0.4f), 2.0, Sk2, Flat, boost: 2.2f, fin: 0.1f, fout: 0.25f);
        ring.CreateTween().TweenProperty(ring, "scale", Vector3.One * 6.5f, 0.5).SetTrans(Tween.TransitionType.Back).SetEase(Tween.EaseType.Out);
        for (int i = 0; i < 14; i++)
        {
            double d = 0.2 + i * 0.07;
            After(d, () => Md("sktnd2", p + new Vector3(R(-0.9, 0.9), 0.03f, R(-0.8, 0.8)), new Vector2(R(1.0, 1.6), R(0.4, 0.6)), 0.16, Sk2Pale, Flat * new Basis(Vector3.Back, R(0, 6.28)), false, new Vector2(2, 4), boost: 2.4f, fin: 0.01f, fout: 0.5f));
        }
        for (int i = 0; i < 10; i++) { double d = 0.15 + i * 0.08; After(d, () => { float a = R(0, 6.28); Smoke(p + new Vector3(Mathf.Cos(a) * R(0.2, 1.0), 0.1f, Mathf.Sin(a) * R(0.2, 0.8)), Sk2Smoke, R(1.0, 1.5), 1.2, 0.8f); }); }
        await Wait(1.0);
        Snd("SE_ATTACK_A_DARK_SPECIAL_01");
        var top = RiseTo(v, at, 0.8f, 1.3f, 0.35);
        Zoom(5f, 0.35, 0.5, 0.5);
        Crackle(p + Vector3.Up * 0.8f, 0.9f, 0.5, Sk2Pale, 10, "sktnd2");
        await Wait(0.65);
        SlamDown(v, at, top, 0.12);
        await Wait(0.12);
        Snd("SE_LAND_ADVANCE_MIDDLE");
        ScreenFlash(Sk2, 0.25f, 0.2); Shake(0.22f); TableJolt(p, 10f);
        var flash = Md("skring", p with { Y = 0.03f }, new Vector2(2.6f, 2.6f), 0.4, Sk2Pale, Flat, boost: 3f, fin: 0.01f, fout: 0.8f);
        flash.CreateTween().TweenProperty(flash, "scale", Vector3.One * 2f, 0.4);
        Cue("land");
        await Wait(0.8);
    }

    // ================================================================ 102 Dark Magician Girl

    static readonly Color Dg2 = new(1f, 0.5f, 0.8f), Dg2Pale = new(1f, 0.88f, 0.96f), Dg2Blue = new(0.55f, 0.55f, 1f);

    /// A: a storm of pink petals spirals up round the zone, closes in and bursts outward as she builds in; a star
    /// flash on her.
    async Task Dmg2Petals()
    {
        var v = Of(0, "Dark Magician Girl"); var at = Mon(v, 2, 0); var p = Grid3(at);
        Snd("SE_SYS_VERIFY_KIRAKIRA_01");
        for (int i = 0; i < 70; i++)
        {
            float a0 = R(0, 6.28), r0 = R(0.9, 1.9), h0 = R(0, 0.4), sp = R(5, 8), sz = R(0.16, 0.28); double life = 1.5;
            var q = Md("petals", p, new Vector2(sz, sz), life, Colors.White, Bill, true, new Vector2(2, 2), keep: true, boost: 1.1f, fin: 0.1f, fout: 0.15f);
            float spin = R(-8, 8);
            q.CreateTween().TweenMethod(Callable.From<float>(k =>
            {
                float tt = k * (float)life, a = a0 + sp * tt;
                float rr = k < 0.7f ? r0 * (1 - 0.75f * k / 0.7f) : r0 * 0.25f + (k - 0.7f) / 0.3f * 3.5f;   // closing in, then blown out
                q.Transform = new Transform3D(Bill * new Basis(Vector3.Back, spin * tt), p + new Vector3(Mathf.Cos(a) * rr, h0 + 1.3f * Mathf.Min(k, 0.7f) / 0.7f * (k < 0.7f ? 1 : 1 - (k - 0.7f) * 2f), Mathf.Sin(a) * rr * 0.8f));
            }), 0f, 1f, life);
        }
        Zoom(5f, 0.8, 0.5, 0.5);
        await Wait(1.05);
        Snd("SE_LAND_NORMAL_HIGH");
        Md("starburst", p + new Vector3(0, 0.6f, 0), new Vector2(2.6f, 2.6f), 0.4, Dg2Pale, Bill, boost: 2f, fin: 0.02f, fout: 0.6f);
        await BuildIn(v, at, Dg2, 0.45, new Vector2(0.5f, 0.5f), 7f);
        Md("starburst", p + new Vector3(0.22f, 0.15f, -0.32f), new Vector2(0.9f, 0.9f), 0.45, Colors.White, Bill, boost: 2f);
        Cue("land");
        await Wait(0.7);
    }

    /// B: she rises out of her zone standing, twirls once round with a trail of star glints and a pink swirl under
    /// her, then floats back down.
    async Task Dmg2Twirl()
    {
        var v = Of(0, "Dark Magician Girl"); var at = Mon(v, 2, 0); var p = Grid3(at);
        Snd("SE_SMN_CMN_CARD_SUPER");
        var sw = Md("swirl", p with { Y = 0.03f }, new Vector2(2.6f, 2.6f), 2.0, Dg2, Flat, boost: 1.8f, fin: 0.15f, fout: 0.3f);
        sw.CreateTween().TweenProperty(sw, "rotation:y", 6f, 2.0);
        Place(v, at); var home = Target(v, at);
        Zoom(6f, 0.5, 0.8, 0.5);
        const double up = 0.4, twirl = 0.7, down = 0.35;
        Path(v, 0, up + twirl + down, k =>
        {
            float tt = k * (float)(up + twirl + down);
            float lift = tt < up ? Ease((float)(tt / up)) : tt < up + twirl ? 1 : 1 - Ease((float)((tt - up - twirl) / down));
            float spin = tt < up ? 0 : tt < up + twirl ? Ease((float)((tt - up) / twirl)) * Mathf.Tau : Mathf.Tau;
            var b = new Basis(Vector3.Up, spin) * new Basis(Vector3.Right, 1.15f * lift) * Basis.FromScale(Vector3.One * (1 + 0.35f * lift));
            return new Transform3D(b * home.Basis, home.Origin + Vector3.Up * 0.9f * lift);
        });
        await Wait(up);
        Snd("SE_STRUCTURE_CARD_GET");
        for (int i = 0; i < 16; i++)
        {
            double d = i * twirl / 16;
            After(d, () =>
            {
                float a = (float)(d / twirl) * Mathf.Tau; var c = p + Vector3.Up * 0.9f + new Vector3(Mathf.Sin(a) * 0.55f, R(-0.4, 0.4), Mathf.Cos(a) * 0.3f);
                Md("starburst", c, new Vector2(0.5f, 0.5f), 0.5, i % 3 == 0 ? Dg2Blue : Dg2Pale, Bill, boost: 2f);
            });
        }
        await Wait(twirl + down);
        FxQuad(RingFx, p with { Y = 0.04f }, new Vector2(2.2f, 2.2f), 0.5, Dg2);
        Cue("land");
        await Wait(0.6);
    }

    /// C: her Dark Burning Attack: a pink-violet sphere wound with a swirl gathers over the zone, light streaking into
    /// it; it fires down into the zone in a burst and she is there.
    async Task Dmg2Burning()
    {
        var v = Of(0, "Dark Magician Girl"); var at = Mon(v, 2, 0); var p = Grid3(at); var c = p + Vector3.Up * 1.4f;
        Snd("SE_SOLO_S_LIGHT");
        var orb = FxQuad(OrbFx, c, new Vector2(0.4f, 0.4f), 1.3, Dg2, Bill, false, null, ("amt", 1.5f));
        orb.CreateTween().TweenProperty(orb, "scale", Vector3.One * 3.4f, 1.0).SetTrans(Tween.TransitionType.Sine).SetEase(Tween.EaseType.In);
        var sw = Md("swirl", c, new Vector2(0.4f, 0.4f), 1.2, Dg2Blue, Bill, boost: 2f, fin: 0.2f, fout: 0.1f);
        var tw = sw.CreateTween(); tw.TweenProperty(sw, "scale", Vector3.One * 4.5f, 1.0); tw.Parallel().TweenMethod(Callable.From<float>(a => sw.Transform = new Transform3D(Bill * new Basis(Vector3.Back, a), c).ScaledLocal(sw.Scale)), 0f, -9f, 1.0);
        Md("flareling", c, new Vector2(2.8f, 2.8f), 1.0, Dg2Pale, Bill, boost: 1.5f, fin: 0.3f, fout: 0.2f);
        Zoom(6f, 0.9, 0.3, 0.5);
        await Wait(1.05);
        orb.CreateTween().TweenProperty(orb, "position", p + Vector3.Up * 0.1f, 0.1).SetTrans(Tween.TransitionType.Quad).SetEase(Tween.EaseType.In);
        await Wait(0.1);
        Snd("SE_ATTACK_A_LIGHT_SPECIAL_01");
        ScreenFlash(Dg2, 0.35f, 0.3); ScreenShock(p, 0.4, 0.6f); Shake(0.22f); HitStop(0.05);
        Md("starburst", p + Vector3.Up * 0.3f, new Vector2(3.2f, 3.2f), 0.35, Dg2Pale, Bill, boost: 2.2f, fin: 0.01f, fout: 0.6f);
        FxQuad(RingFx, p with { Y = 0.05f }, new Vector2(3.4f, 3.4f), 0.55, Dg2);
        await BuildIn(v, at, Dg2Pale, 0.4, new Vector2(0.5f, 0.5f), 8f);
        Cue("land");
        await Wait(0.7);
    }

    // ================================================================ 103 Gaia The Fierce Knight

    static readonly Color Ga2Dust = new(0.62f, 0.54f, 0.44f, 0.8f), Ga2Gold = new(1f, 0.82f, 0.45f);

    /// A: he gallops in from the far left of your field, the card rocking on every stride, a cloud of dust kicked up
    /// at each hoofbeat; he pulls up on his zone and a wave of dust rolls out.
    async Task Gaia2Charge()
    {
        var v = Of(0, "Gaia The Fierce Knight"); var at = Mon(v, 2, 0);
        Place(v, at); var home = Target(v, at); var start = home.Translated(new Vector3(-4.6f, 0, 0.3f));
        Snd("C_GALE");
        const int strides = 7; const double dur = 1.0;
        Path(v, 0, dur, k =>
        {
            float e = 1 - (1 - k) * (1 - k);
            float ph = e * strides; float hop = Mathf.Abs(Mathf.Sin(ph * Mathf.Pi)) * 0.25f * (1 - e * 0.6f);
            var t = start.InterpolateWith(home, e);
            return new Transform3D(t.Basis * new Basis(Vector3.Right, Mathf.Sin(ph * Mathf.Tau) * 0.25f) * Basis.FromScale(Vector3.One * 1.2f), t.Origin + Vector3.Up * hop);
        });
        Zoom(4f, 0.8, 0.3, 0.5);
        for (int i = 1; i <= strides; i++)
        {
            double tk = dur * (1 - Mathf.Sqrt(1 - i / (float)strides));
            After(tk, () => { Snd("C_mat_hit_light"); Shake(0.03f); var q = v.Root.GlobalPosition with { Y = 0.05f }; Smoke(q + Vector3.Left * 0.3f, Ga2Dust, 1.1f, 0.9, 0.4f); Smoke(q + Vector3.Left * 0.6f, Ga2Dust, 0.8f, 0.8, 0.3f); });
        }
        await Wait(dur);
        Snd("SE_LAND_NORMAL_MIDDLE");
        var p = Grid3(at);
        Path(v, 0, 0.12, k => new Transform3D(home.Basis.Scaled(Vector3.One * (1.2f - 0.2f * k)), home.Origin));
        Shake(0.15f); TableJolt(p, 9f);
        DustRing(p, Ga2Dust, 0.8f, 14, 1.3f);
        Cue("land");
        await Wait(0.9);
    }

    /// B: two great gold lances (solid light) fly in from either side and stab down crossing over the zone; the
    /// table cracks with light under them, he builds out of the crossing and the lances fade.
    async Task Gaia2Lances()
    {
        var v = Of(0, "Gaia The Fierce Knight"); var at = Mon(v, 2, 0); var p = Grid3(at);
        var lances = new List<Node3D>();
        foreach (var sx in new[] { -1f, 1f })
        {
            var tip = p + new Vector3(sx * 0.3f, 0.02f, 0.1f);
            var dir = new Vector3(sx * 0.55f, -1f, -0.25f).Normalized();
            var from = tip - dir * 6f;
            double delay = sx < 0 ? 0 : 0.2;
            After(delay, () =>
            {
                var l = Blade(from, dir, 1.7f, new Color(1f, 0.92f, 0.65f), new Color(0.45f, 0.5f, 0.95f), true); lances.Add(l);
                var tw = l.CreateTween(); tw.TweenProperty(l, "global_position", tip, 0.2).SetTrans(Tween.TransitionType.Quad).SetEase(Tween.EaseType.In);
                tw.TweenCallback(Callable.From(() =>
                {
                    Snd("C_SPEAR"); Shake(0.1f); HitStop(0.03);
                    Streaks(tip + Vector3.Up * 0.05f, Ga2Gold, 14, 3f);
                    Md("crackglow", tip with { Y = 0.02f }, new Vector2(1.5f, 1.5f), 1.4, Ga2Gold, Flat * new Basis(Vector3.Back, R(0, 6.28)), boost: 1.8f, fin: 0.05f, fout: 0.4f);
                    Smoke(tip, Ga2Dust, 1.0f, 0.8, 0.4f);
                }));
            });
        }
        Zoom(5f, 0.4, 0.8, 0.5);
        await Wait(0.65);
        Snd("SE_LAND_ADVANCE_MIDDLE");
        Warp(p + Vector3.Up * 0.05f, 4f, 0.5, 1.6f);
        await BuildIn(v, at, Ga2Gold, 0.55, new Vector2(0.5f, 0.45f), 6f);
        foreach (var l in lances) FadeFree(l, 0.1);
        Cue("land");
        await Wait(0.8);
    }

    /// C: a spiral of wind drills down onto the zone, wisps of air whipping round it; he spins down out of the sky
    /// inside it, lands, and the spiral blows out in dust.
    async Task Gaia2Drill()
    {
        var v = Of(0, "Gaia The Fierce Knight"); var at = Mon(v, 2, 0); var p = Grid3(at);
        Snd("SE_ATTACK_A_WIND_DEFAULT_01");
        var sw = Md("swirl", p with { Y = 0.03f }, new Vector2(3.4f, 3.4f), 1.4, new Color(0.95f, 0.88f, 0.7f), Flat, boost: 1.6f, fin: 0.15f, fout: 0.3f);
        var tw = sw.CreateTween(); tw.TweenProperty(sw, "rotation:y", 14f, 1.4); tw.Parallel().TweenProperty(sw, "scale", Vector3.One * 0.4f, 1.0).SetTrans(Tween.TransitionType.Quad).SetEase(Tween.EaseType.In);
        for (int i = 0; i < 8; i++)
        {
            float a0 = i * Mathf.Tau / 8;
            var q = Md("fiewisp", p, new Vector2(1.4f, 0.7f), 1.1, new Color(0.95f, 0.9f, 0.8f, 0.8f), Bill, boost: 1.3f, fin: 0.2f, fout: 0.3f);
            q.CreateTween().TweenMethod(Callable.From<float>(k => { float a = a0 + k * 9f, r = 1.5f * (1 - k * 0.7f); q.Position = p + new Vector3(Mathf.Cos(a) * r, 0.3f + k * 1.2f, Mathf.Sin(a) * r * 0.8f); }), 0f, 1f, 1.1);
        }
        await Wait(0.4);
        Place(v, at); var home = Target(v, at);
        Path(v, 0, 0.6, k => new Transform3D(new Basis(Vector3.Up, (1 - k * k) * 5f * Mathf.Pi) * home.Basis * Basis.FromScale(Vector3.One * (1 + 0.4f * (1 - k))), home.Origin + Vector3.Up * 3.2f * (1 - k * k)));
        Zoom(4f, 0.5, 0.3, 0.5);
        await Wait(0.6);
        Snd("C_whoosh_gate");
        Shake(0.15f); TableJolt(p, 9f);
        DustRing(p, Ga2Dust, 1.0f, 14, 1.2f);
        Streaks(p + Vector3.Up * 0.1f, new Color(0.9f, 0.82f, 0.65f), 26, 4.5f, 0.6f);
        Cue("land");
        await Wait(0.8);
    }

    // ================================================================ 104 Buster Blader

    static readonly Color Bb2 = new(0.8f, 0.9f, 1f), Bb2Blue = new(0.4f, 0.62f, 1f);

    /// A: the camera leans in, a huge slash of light cuts the whole lane on the diagonal with a hit-stop and a burst
    /// of light lines; he burns in along the cut.
    async Task Blader2Slash()
    {
        var v = Of(0, "Buster Blader"); var at = Mon(v, 2, 0); var p = Grid3(at);
        Zoom(6f, 0.3, 0.7, 0.5);
        Snd("SE_ATTACK_A_LIGHT_DEFAULT_01");
        await Wait(0.25);
        FxQuad(CrescentFx, p + Vector3.Up * 0.8f, new Vector2(5f, 5f), 0.45, Bb2, Bill * new Basis(Vector3.Back, -0.7f), false, null, ("amt", 1f));
        await Wait(0.12);
        Snd("SE_ATTACK_A_EARTH_DEFAULT_01");
        var a = p + new Vector3(-1.4f, 0.05f, -1.3f); var b = p + new Vector3(1.4f, 0.05f, 1.3f);
        Arc(a, b, Colors.White, 0.9f, 0.45); Arc(a, b, Bb2Blue, 2.2f, 0.6);
        Md("flareling", p + Vector3.Up * 0.3f, new Vector2(4f, 4f), 0.35, Bb2, Bill, boost: 2f, fin: 0.01f, fout: 0.7f);
        for (int i = 0; i < 10; i++) Streaks(a.Lerp(b, i / 9f), Bb2, 3, 2.6f);
        ScreenFlash(Bb2, 0.3f, 0.2); Shake(0.2f); HitStop(0.08);
        await BuildIn(v, at, Bb2, 0.45, new Vector2(0f, 0f), 9f);
        Cue("land");
        await Wait(0.7);
    }

    /// B: his giant sword (solid light) falls point down into the middle of the zone and stands there; the table
    /// cracks with light round it and rock chunks fly; he builds in round the blade and it fades.
    async Task Blader2Sword()
    {
        var v = Of(0, "Buster Blader"); var at = Mon(v, 2, 0); var p = Grid3(at);
        var tip = p + Vector3.Up * 0.02f;
        var s = Blade(tip + Vector3.Up * 6f, Vector3.Down, 2.4f, Bb2, Bb2Blue, true);
        Snd("C_whoosh_gate");
        s.CreateTween().TweenProperty(s, "global_position", tip, 0.22).SetTrans(Tween.TransitionType.Quad).SetEase(Tween.EaseType.In);
        Zoom(5f, 0.3, 0.9, 0.5);
        await Wait(0.22);
        Snd("G_rift_strike");
        Shake(0.25f); HitStop(0.06); TableJolt(p, 10f);
        Md("crackglow", tip with { Y = 0.02f }, new Vector2(2.6f, 2.6f), 1.5, Bb2Blue, Flat * new Basis(Vector3.Back, R(0, 6.28)), boost: 2f, fin: 0.03f, fout: 0.4f);
        for (int i = 0; i < 12; i++) { float a = R(0, 6.28); Rock(tip + Vector3.Up * 0.1f, new Vector3(Mathf.Cos(a) * R(0.8, 1.8), R(1.8, 3.2), Mathf.Sin(a) * R(0.6, 1.4)), R(0.12, 0.24), R(0.7, 1.0), new Color(0.5f, 0.48f, 0.5f)); }
        DustRing(tip, new Color(0.6f, 0.6f, 0.66f, 0.7f), 0.7f, 10, 1.0f);
        await Wait(0.3);
        Snd("SE_LAND_ADVANCE_MIDDLE");
        await BuildIn(v, at, Bb2Blue, 0.6, new Vector2(0.5f, 0.5f), 7f);
        FadeFree(s, 0.05, 0.3);
        Cue("land");
        await Wait(0.8);
    }

    /// C: what he is known for: he builds in; above each dragon on their side a blade of light appears and cuts down
    /// through it in a white burst; the dragons go dark for a moment and his frame flares as his ATK climbs.
    async Task Blader2Slayer()
    {
        var v = Of(0, "Buster Blader"); var at = Mon(v, 2, 0); var p = Grid3(at);
        var dragons = new List<View>();
        foreach (var (name, zone) in new[] { ("Blue-Eyes White Dragon", 1), ("Curse of Dragon", 3) }) { var d = Of(1, name); Place(d, Mon(d, zone, 1)); dragons.Add(d); }
        var ox = Of(1, "Battle Ox"); Place(ox, Mon(ox, 2, 1));
        await Wait(0.3);
        Snd("SE_MONSTER_CUTIN_LIGHT");
        await BuildIn(v, at, Bb2, 0.45, null, 6f);
        Zoom(4f, 0.3, 1.0, 0.5);
        for (int i = 0; i < dragons.Count; i++)
        {
            var d = dragons[i]; var dp = d.Root.GlobalPosition; double dl = 0.15 + i * 0.3;
            After(dl, () =>
            {
                var s = Blade(dp + new Vector3(0.8f, 1.6f, 0), new Vector3(-0.6f, -1, 0).Normalized(), 1.1f, Bb2, Bb2Blue, false);
                var tw = s.CreateTween(); tw.TweenProperty(s, "global_position", dp + new Vector3(-0.5f, 0.1f, 0), 0.12).SetTrans(Tween.TransitionType.Quad).SetEase(Tween.EaseType.In);
                FadeFree(s, 0.2, 0.2);
                After(0.1, () =>
                {
                    Snd("SE_ATTACK_A_EARTH_DEFAULT_01"); Shake(0.1f); HitStop(0.04);
                    Md("starburst", dp + Vector3.Up * 0.2f, new Vector2(2f, 2f), 0.3, Colors.White, Bill, boost: 2.2f, fin: 0.01f, fout: 0.6f);
                    Arc(dp + new Vector3(0.5f, 0.06f, -0.5f), dp + new Vector3(-0.5f, 0.06f, 0.5f), Bb2, 0.8f, 0.3);
                    var o = Overlay(d, 0.8); o.Set("glitch_col", Bb2Blue); Anim(o.M, "glitch", 0.9f, 0f, 0.7); Anim(o.M, "darken", 0.6f, 0f, 0.8);
                });
            });
        }
        await Wait(0.15 + dragons.Count * 0.3 + 0.2);
        Snd("G_stat_up_soft");
        FrameBurst(v, Bb2Blue, 0.9f, 1.5f);
        Md("flareling", p + Vector3.Up * 0.2f, new Vector2(2.4f, 2.4f), 0.5, Bb2, Bill, boost: 1.6f);
        await Wait(1.0);
    }

    // ================================================================ 105 Blue-Eyes Ultimate Dragon

    static readonly Color Ud2 = new(0.65f, 0.85f, 1f);

    /// A: the three Blue-Eyes burn away into three white lights that braid round each other as they climb, lightning
    /// leaping between them; they dive into the zone: three bolts, a ring and a shock wave, and the Ultimate Dragon.
    async Task Ultimate2Braid()
    {
        var mats = ThreeBlueEyes(); await Wait(0.4);
        var v = Of(0, "Blue-Eyes Ultimate Dragon"); var at = Mon(v, 2, 0); var p = Grid3(at); var top = p + Vector3.Up * 2.2f;
        Snd("SE_SMN_FUSION_01_01");
        for (int i = 0; i < 3; i++)
        {
            var m = mats[i]; var from = m.Root.GlobalPosition + Vector3.Up * 0.2f; float ph = i * Mathf.Tau / 3;
            BurnAway(CardSheet(m), Ud2, 0.5, null, 0, 0.8f, 6f);
            Orb(k =>
            {
                var c = from.Lerp(top, Mathf.SmoothStep(0, 1, k)); float rad = 0.6f * Mathf.Sin(k * Mathf.Pi), a = ph + k * 4 * Mathf.Pi;
                return c + new Vector3(Mathf.Cos(a) * rad, 0, Mathf.Sin(a) * rad * 0.7f);
            }, i == 1 ? Colors.White : Ud2, 1.2, 0.9f, null, Tween.EaseType.InOut);
        }
        Crackle(top + Vector3.Down * 0.7f, 0.9f, 1.1, Ud2, 14);
        Zoom(6f, 1.0, 0.6, 0.5);
        await Wait(1.2);
        Orb(Line(top, p + Vector3.Up * 0.1f), Colors.White, 0.15, 1.6f);
        await Wait(0.15);
        Snd("SE_LAND_FUSION_HIGH");
        for (int i = 0; i < 3; i++) { float a = i * Mathf.Tau / 3 + 0.5f; MdBolt(p + new Vector3(Mathf.Cos(a) * 0.9f, 0, Mathf.Sin(a) * 0.7f), Ud2, 5.5f); }
        var ring = Md("skring", p with { Y = 0.04f }, new Vector2(1, 1), 0.6, Ud2, Flat, boost: 2.4f, fin: 0.01f, fout: 0.6f);
        ring.CreateTween().TweenProperty(ring, "scale", Vector3.One * 6f, 0.6).SetTrans(Tween.TransitionType.Cubic).SetEase(Tween.EaseType.Out);
        ScreenFlash(Colors.White, 0.4f, 0.3); ScreenShock(p, 0.5, 0.9f); Shake(0.3f); HitStop(0.06); TableJolt(p, 10f);
        await BuildIn(v, at, Ud2, 0.5, new Vector2(0.5f, 0.5f), 7f, (s, k) => { if (GD.Randf() < 0.7f) Crawl(s, Ud2); });
        Cue("land");
        await Wait(0.8);
    }

    /// B: a great blue spiral opens over the zone and drags the three Blue-Eyes in, twisting them; it collapses to a
    /// point, flashes white, and the Ultimate Dragon is there.
    async Task Ultimate2Vortex()
    {
        var mats = ThreeBlueEyes(); await Wait(0.4);
        var v = Of(0, "Blue-Eyes Ultimate Dragon"); var at = Mon(v, 2, 0); var p = Grid3(at);
        Snd("SE_SMN_FUSION_02");
        var sw = Md("swirl", p with { Y = 0.04f }, new Vector2(3.6f, 3.6f), 1.6, Ud2, Flat, boost: 2f, fin: 0.15f, fout: 0.2f);
        var tw = sw.CreateTween(); tw.TweenProperty(sw, "rotation:y", -12f, 1.4).SetTrans(Tween.TransitionType.Quad).SetEase(Tween.EaseType.In);
        FxQuad(VortexFx, p with { Y = 0.03f }, new Vector2(3f, 3f), 1.4, Ud2 * new Color(0.5f, 0.5f, 0.6f), Flat, false, null, ("col2", Colors.White), ("amt", 5f));
        Zoom(5f, 0.9, 0.5, 0.5);
        await Wait(0.3);
        Snd("SE_SUMMON_FUS_MATERIAL");
        foreach (var m in mats)
        {
            var s = CardSheet(m);
            s.Set("pull_to", s.Local(p + Vector3.Up * 0.05f)); s.Set("twist", 7f); s.Set("lag", 0.8f);
            Anim(s.M, "pull", 0f, 1f, 0.9, 0, Tween.TransitionType.Quad, Tween.EaseType.In);
            s.Set("glow_col", Ud2); Anim(s.M, "glow", 0f, 1f, 0.9);
            After(0.95, () => { if (IsInstanceValid(s.Mi)) s.Mi.QueueFree(); });
        }
        await Wait(0.95);
        sw.CreateTween().TweenProperty(sw, "scale", Vector3.One * 0.03f, 0.15).SetTrans(Tween.TransitionType.Quad).SetEase(Tween.EaseType.In);
        await Wait(0.15);
        Snd("SE_LAND_FUSION_MIDDLE");
        Md("starburst", p + Vector3.Up * 0.4f, new Vector2(4f, 4f), 0.4, Colors.White, Bill, boost: 2.4f, fin: 0.01f, fout: 0.6f);
        ScreenFlash(Colors.White, 0.5f, 0.3); ScreenShock(p, 0.4, 0.7f); Shake(0.22f);
        await Materialise(v, at, Ud2, 0.35, new Vector2(0.5f, 0.5f), 7f);
        Cue("land");
        await Wait(0.8);
    }

    /// C: the three Blue-Eyes stand up glowing and fold together over the middle zone into one; the Ultimate Dragon
    /// stands there huge, a white burst behind it, and slams down: shock wave, jolt, dust.
    async Task Ultimate2Rise()
    {
        var mats = ThreeBlueEyes(); await Wait(0.4);
        var v = Of(0, "Blue-Eyes Ultimate Dragon"); var at = Mon(v, 2, 0); var p = Grid3(at); var meet = p + new Vector3(0, 1.0f, 0.25f);
        Snd("SE_SMN_FUSION_01_03");
        var sheets = new List<Sheet>();
        foreach (var m in mats)
        {
            var s = CardSheet(m); sheets.Add(s); var x0 = s.Mi.GlobalTransform;
            s.Set("glow_col", Ud2); Anim(s.M, "glow", 0f, 1f, 0.6);
            var up = new Transform3D(new Basis(Vector3.Right, 1.15f), x0.Origin + Vector3.Up * 0.8f + Vector3.Back * 0.2f);
            var tw = s.Mi.CreateTween();
            tw.TweenMethod(Callable.From<float>(k => s.Mi.GlobalTransform = x0.InterpolateWith(up, k)), 0f, 1f, 0.4).SetTrans(Tween.TransitionType.Back).SetEase(Tween.EaseType.Out);
            tw.TweenInterval(0.2);
            tw.TweenMethod(Callable.From<float>(k => s.Mi.GlobalTransform = up.InterpolateWith(new Transform3D(up.Basis, meet), k)), 0f, 1f, 0.35).SetTrans(Tween.TransitionType.Quad).SetEase(Tween.EaseType.In);
        }
        Crackle(meet, 1.2f, 0.9, Ud2, 12);
        Zoom(6f, 0.9, 0.7, 0.5);
        await Wait(0.95);
        foreach (var s in sheets) if (IsInstanceValid(s.Mi)) s.Mi.QueueFree();
        Snd("SE_ATTACK_A_DIVINE_SPECIAL_01");
        Md("starburst", meet + Vector3.Forward * 0.1f, new Vector2(4.5f, 4.5f), 0.5, Colors.White, Bill, boost: 2.2f, fin: 0.01f, fout: 0.5f);
        Md("flareling", meet, new Vector2(5f, 5f), 0.5, Ud2, Bill, boost: 1.8f, fin: 0.01f, fout: 0.6f);
        ScreenFlash(Colors.White, 0.45f, 0.3);
        Place(v, at); var home = Target(v, at);
        var top = new Transform3D(new Basis(Vector3.Right, 1.15f) * Basis.FromScale(Vector3.One * 1.6f), meet);
        v.Root.GlobalTransform = top; v.Root.Visible = true;
        Path(v, 0, 0.5, k => top);
        await Wait(0.5);
        SlamDown(v, at, top, 0.14);
        await Wait(0.14);
        Snd("SE_LAND_ADVANCE_HIGH");
        Shake(0.35f); HitStop(0.06); ScreenShock(p, 0.5, 1f); TableJolt(p, 11f);
        DustRing(p, new Color(0.7f, 0.78f, 0.9f, 0.7f), 1.0f, 14, 1.2f);
        Cue("land");
        await Wait(0.8);
    }

    // ================================================================ 106 Kuriboh

    /// A: their attack comes; Kuriboh leaps out of your hand and swells into a big fuzzy ball right in front of you;
    /// the attack sinks into the fluff and bounces off; the ball pops in a burst of brown smoke and fluff.
    async Task Kuri2Puff()
    {
        var (k, a) = KuribohStage(); await Wait(0.5);
        Charge(a, YouPos, 0.5, 0.25f);
        await Wait(0.2);
        var at = YouPos + new Vector3(0, 0.9f, -0.3f);
        Fly(k, Stand(at, 1.0f), 0.3f, Tween.TransitionType.Back);
        Snd("SE_CARD_MOVE_02");
        await Wait(0.3);
        var ball = FxQuad(FuzzFx, at, new Vector2(2.6f, 2.6f), 1.8, KuBrown, Bill, true, null, ("col2", KuFluff), ("amt", 1f));
        ball.Scale = Vector3.One * 0.25f;
        ball.CreateTween().TweenProperty(ball, "scale", Vector3.One, 0.3).SetTrans(Tween.TransitionType.Elastic).SetEase(Tween.EaseType.Out);
        Place(k, GyOf(0)); HideFor(k, 2.2);
        Zoom(5f, 0.3, 0.9, 0.5);
        await Wait(0.25);
        Charge(a, at, 0.3, 0.8f);
        await Wait(0.3);
        Snd("SE_ATTACK_GUARD"); Shake(0.1f); HitStop(0.05);
        var sq = ball.CreateTween();
        sq.TweenProperty(ball, "scale", new Vector3(1.35f, 0.7f, 1), 0.08);
        sq.TweenProperty(ball, "scale", Vector3.One, 0.45).SetTrans(Tween.TransitionType.Elastic).SetEase(Tween.EaseType.Out);
        GoHome(a, 0.5f);
        await Wait(0.7);
        Snd("C_smoke_blast");
        ball.CreateTween().TweenProperty(ball, "scale", Vector3.One * 1.25f, 0.08);
        await Wait(0.08);
        ball.Visible = false;
        for (int i = 0; i < 7; i++) Smoke(at + new Vector3(R(-0.6, 0.6), R(-0.4, 0.4), R(-0.2, 0.2)), new Color(0.6f, 0.45f, 0.3f, 0.9f), R(1.0, 1.6), 0.9, 0.3f);
        for (int i = 0; i < 24; i++) Ember(at, KuFluff, new Vector3(R(-1, 1), R(-0.3, 1), R(-0.6, 0.6)) * 2f, R(0.6, 1.1), 0.08f, -0.4f);
        await Wait(0.9);
    }

    /// B: Multiply: Kuriboh jumps out and splits into a wall of copies across your field; the attack crashes into the
    /// wall and the copies pop one after another, each in a puff of smoke.
    async Task Kuri2Multiply()
    {
        var (k, a) = KuribohStage(); await Wait(0.5);
        Charge(a, YouPos, 0.5, 0.25f);
        var mid = YouPos + new Vector3(0, 0.45f, -0.3f);
        Fly(k, Stand(mid, 1.0f), 0.3f, Tween.TransitionType.Back);
        await Wait(0.35);
        Snd("SE_SOLO_COMICAL_CRASH_1");
        Smoke(mid, new Color(0.8f, 0.72f, 0.6f, 0.8f), 1.4f, 0.6, 0.2f);
        var copies = new List<Sheet>();
        for (int i = 0; i < 9; i++)
        {
            float x = (i - 4) * 0.66f, z = (i % 2) * 0.3f;
            var s = Copy(k, Stand(mid, 1.0f)); copies.Add(s);
            var to = Stand(mid + new Vector3(x, (i % 3) * 0.12f, z), 1.0f, spin: R(-0.2, 0.2)).ScaledLocal(Vector3.One * 1.2f);
            var from = s.Mi.GlobalTransform;
            s.Mi.CreateTween().TweenMethod(Callable.From<float>(e => s.Mi.GlobalTransform = from.InterpolateWith(to, e)), 0f, 1f, 0.3 + Math.Abs(i - 4) * 0.03).SetTrans(Tween.TransitionType.Back).SetEase(Tween.EaseType.Out);
        }
        Place(k, GyOf(0)); HideFor(k, 3.0);
        Zoom(4f, 0.4, 1.2, 0.5);
        await Wait(0.45);
        Charge(a, mid, 0.3, 0.75f);
        await Wait(0.3);
        Snd("SE_ATTACK_GUARD"); Shake(0.1f); HitStop(0.05);
        GoHome(a, 0.5f);
        var order = copies.Select((s, i) => (s, i)).OrderBy(x => Math.Abs(x.i - 4)).ToList();
        for (int j = 0; j < order.Count; j++)
        {
            var s = order[j].s; double d = j * 0.09;
            After(d, () =>
            {
                if (!IsInstanceValid(s.Mi)) return;
                var at = s.Mi.GlobalPosition;
                Snd("SE_SOLO_COMICAL_CRASH_2");
                Smoke(at, new Color(0.8f, 0.72f, 0.6f, 0.85f), 0.9f, 0.6, 0.3f);
                for (int e = 0; e < 6; e++) Ember(at, KuFluff, new Vector3(R(-0.8, 0.8), R(0, 1.0), R(-0.3, 0.3)), 0.6, 0.06f, -0.3f);
                s.Mi.QueueFree();
            });
        }
        await Wait(order.Count * 0.09 + 0.7);
    }

    /// C: Kuriboh hops in front of you and takes the hit with a squash and a star burst; it tumbles away end over end
    /// into the Graveyard trailing fluff.
    async Task Kuri2Bounce()
    {
        var (k, a) = KuribohStage(); await Wait(0.5);
        Charge(a, YouPos, 0.5, 0.25f);
        await Wait(0.15);
        var at = YouPos + new Vector3(0, 0.6f, -0.3f);
        Fly(k, Stand(at, 1.0f), 0.3f, Tween.TransitionType.Back);
        Snd("SE_CARD_MOVE_01");
        Zoom(4f, 0.3, 0.8, 0.5);
        await Wait(0.3);
        Charge(a, at, 0.25, 0.75f);
        await Wait(0.25);
        Snd("G_whoosh_repel"); Shake(0.12f); HitStop(0.06);
        Md("starburst", at, new Vector2(1.8f, 1.8f), 0.3, KuFluff, Bill, boost: 2f, fin: 0.01f, fout: 0.6f);
        Smoke(at, new Color(0.7f, 0.55f, 0.4f, 0.8f), 1.2f, 0.6, 0.2f);
        GoHome(a, 0.5f);
        var from = k.Root.GlobalTransform; var gy = GyPos(0) + Vector3.Up * 0.05f;
        var mid = from.Origin.Lerp(gy, 0.5f) + Vector3.Up * 1.6f;
        k.Tw?.Kill();
        var tw = CreateTween(); k.Tw = tw;
        tw.TweenMethod(Callable.From<float>(e =>
        {
            var pos = from.Origin.Lerp(mid, e).Lerp(mid.Lerp(gy, e), e);
            k.Root.GlobalTransform = new Transform3D(new Basis(Vector3.Forward, e * 3 * Mathf.Tau) * new Basis(Vector3.Right, 1.0f * (1 - e)), pos);
            if (GD.Randf() < 0.6f) Ember(pos, KuFluff, new Vector3(R(-0.2, 0.2), R(0, 0.3), R(-0.2, 0.2)), 0.6, 0.07f, -0.2f);
        }), 0f, 1f, 0.75).SetTrans(Tween.TransitionType.Sine).SetEase(Tween.EaseType.Out);
        await Wait(0.75);
        Place(k, GyOf(0));
        Snd("SE_CEMETERY_CARD");
        Smoke(gy, new Color(0.7f, 0.6f, 0.5f, 0.7f), 0.9f, 0.6, 0.3f);
        await Wait(0.6);
    }

    // ================================================================ 107 Fissure (an MD earthquake card's crack-light and rock)

    static readonly Color Fi2 = new(1f, 0.5f, 0.15f), Fi2Rock = new(0.45f, 0.4f, 0.36f), Fi2Dust = new(0.55f, 0.48f, 0.4f, 0.85f);

    /// The quake under one card: crack-light spreads on the table round it, rock chunks burst up, dust.
    void QuakeAt(Vector3 at, float size, Color glow, int rocks = 12)
    {
        var c = Md("crackglow", at with { Y = 0.02f }, new Vector2(0.4f, 0.4f) * size, 1.8, glow, Flat * new Basis(Vector3.Back, R(0, 6.28)), boost: 2f, fin: 0.03f, fout: 0.35f);
        c.CreateTween().TweenProperty(c, "scale", Vector3.One * 4f, 0.3).SetTrans(Tween.TransitionType.Cubic).SetEase(Tween.EaseType.Out);
        for (int i = 0; i < rocks; i++) { float a = R(0, 6.28); Rock(at + Vector3.Up * 0.05f, new Vector3(Mathf.Cos(a) * R(0.4, 1.4), R(1.6, 3.0), Mathf.Sin(a) * R(0.3, 1.0)), R(0.1, 0.22) * size, R(0.6, 0.95), Fi2Rock); }
        for (int i = 0; i < 6; i++) { double d = i * 0.05; After(d, () => { float a = R(0, 6.28); Smoke(at + new Vector3(Mathf.Cos(a) * 0.5f, 0.05f, Mathf.Sin(a) * 0.5f), Fi2Dust, R(0.9, 1.3) * size, 1.0, 0.6f); }); }
    }

    /// A: the table cracks open under the weakest monster, glowing from below, rocks bursting up; the card shakes,
    /// drops into the crack and is gone; the dust settles.
    async Task Fissure2Split()
    {
        var t = FissureTarget();
        await PlayCard("Fissure", FxGreen, sound: "SE_EV_CONVULSION_OF_NATURE_a");
        var tp = t.Root.GlobalPosition;
        Zoom(5f, 0.3, 1.0, 0.5);
        Shake(0.08f);
        await Wait(0.25);
        Snd("C_mat_rumble");
        QuakeAt(tp, 1.2f, Fi2, 14);
        Shake(0.2f); HitStop(0.04); TableJolt(tp, 8f); Flash(tp, Fi2, 8f);
        var s = CardSheet(t);
        DropInto(s, 0.6);
        await Wait(1.4);
    }

    /// B: an earthquake runs along their monster row: crack-light bursts open under each zone in turn with rocks and
    /// dust while the whole table jolts; at the weakest monster the crack swallows the card.
    async Task Fissure2Quake()
    {
        var t = FissureTarget();
        await PlayCard("Fissure", FxGreen, sound: "SE_EV_CONVULSION_OF_NATURE_b");
        Zoom(3f, 0.4, 1.3, 0.5);
        for (int z = 0; z < 5; z++)
        {
            var q = ZonePos(Loc.Monster, z, 1); double d = z * 0.17; int zz = z;
            After(d, () => { QuakeAt(q, 0.8f, Fi2, 6); TableJolt(q, 9f); Shake(0.06f + zz * 0.015f); Snd("C_mat_hit_light"); });
        }
        await Wait(0.95);
        Snd("SE_CARD_BREAK");
        var tp = t.Root.GlobalPosition;
        QuakeAt(tp, 1.3f, Fi2, 12);
        Shake(0.2f); HitStop(0.04);
        var s = CardSheet(t);
        Anim(s.M, "crumple", 0f, 0.3f, 0.5);
        DropInto(s, 0.55);
        await Wait(1.3);
    }

    /// C: the crack opens under the weakest monster and fills with magma; flames climb out of it and burn the card
    /// from the bottom up; scorched ground.
    async Task Fissure2Magma()
    {
        var t = FissureTarget();
        await PlayCard("Fissure", FxGreen);
        var tp = t.Root.GlobalPosition;
        Snd("C_mat_rumble");
        QuakeAt(tp, 1.1f, new Color(1f, 0.3f, 0.05f), 6);
        Zoom(5f, 0.3, 1.0, 0.5);
        await Wait(0.45);
        Snd("SE_ATTACK_A_FIRE_SPECIAL_02");
        for (int i = 0; i < 5; i++) { var q = tp + new Vector3((i - 2) * 0.22f, 0, R(-0.2, 0.2)); double d = i * 0.04; After(d, () => FxStand(SoftFireFx, q, new Vector2(0.8f, 1.8f), 1.1, Fi2, false, null, ("col2", new Color(1f, 0.9f, 0.5f)), ("amt", 1.3f))); }
        for (int i = 0; i < 6; i++) { double d = 0.1 + i * 0.08; After(d, () => Md("flame", tp + new Vector3(R(-0.4, 0.4), R(0.3, 1.2), R(-0.2, 0.2)), new Vector2(0.6f, 0.6f), 0.6, Fi2, Bill, boost: 2f)); }
        Flash(tp, Fi2, 10f); Shake(0.14f);
        var s = CardSheet(t);
        BurnAway(s, new Color(1f, 0.85f, 0.45f), 0.8, new Vector2(0.5f, 1f), 0.1, 1.5f, 6f);
        SootMark(tp, 1.4f, 2.2);
        Snd("G_ember_tail", 0.5);
        await Wait(1.5);
    }

    // ================================================================ 108 Graceful Charity (gold feathers)

    static readonly Color Gc2 = new(1f, 0.88f, 0.6f);

    /// A gold feather (MD) drifting down from `top`, swaying.
    void GoldFeather(Vector3 top, double life, float size)
    {
        var q = Md("gfeather", top, new Vector2(size, size), life, Colors.White, Bill, true, new Vector2(2, 2), keep: true, boost: 1.2f, fin: 0.1f, fout: 0.3f);
        float sway = R(0.2, 0.5), ph = R(0, 6.28), fall = R(0.5, 0.8);
        q.CreateTween().TweenMethod(Callable.From<float>(k => { float s = k * (float)life; q.Transform = new Transform3D(Bill * new Basis(Vector3.Back, Mathf.Sin(ph + s * 3f) * 0.6f), top + new Vector3(Mathf.Sin(ph + s * 2.5f) * sway, -s * fall, 0)); }), 0f, 1f, life);
    }

    /// Two cards leave your hand as light toward `to` and then go to the Graveyard.
    void RiseAway(View v, Vector3 to, Color c)
    {
        var s = CardSheet(v); var x0 = s.Mi.GlobalTransform;
        s.Set("glow_col", c); Anim(s.M, "glow", 0f, 1f, 0.5);
        s.Mi.CreateTween().TweenMethod(Callable.From<float>(k => s.Mi.GlobalTransform = x0.InterpolateWith(new Transform3D(x0.Basis.Scaled(Vector3.One * 0.6f), to), k)), 0f, 1f, 0.9).SetTrans(Tween.TransitionType.Sine).SetEase(Tween.EaseType.InOut);
        BurnAway(s, Colors.White, 0.5, null, 0.6, 0.8f, 4f, -0.2f);
        Place(v, GyOf(0)); HideFor(v, 1.3);
    }

    /// A: big white wings open over your Deck and beat; gold feathers drift down as three cards are drawn; two cards
    /// from your hand rise into the light between the wings and fade.
    async Task Charity2Wings()
    {
        var hand = DealHand(0, 3);
        var card = await PlayCard("Graceful Charity", FxGreen);
        var deck = DeckPos(0); var root = card.Root.GlobalPosition + new Vector3(0, 1.2f, -0.4f);
        Snd("C_WINGBEAT");
        SolidWing(root - Bill.X * 0.05f, -1, 2.2f, new Color(1f, 0.97f, 0.9f), Colors.White, 0.45, 2.4, 3f);
        SolidWing(root + Bill.X * 0.05f, 1, 2.2f, new Color(1f, 0.97f, 0.9f), Colors.White, 0.45, 2.4, 3f);
        FxQuad(CoreGlowFx, root, new Vector2(2f, 2f), 2.8, Gc2, Bill);
        for (int i = 0; i < 14; i++) { double d = 0.3 + i * 0.13; After(d, () => GoldFeather(root + new Vector3(R(-1.6, 1.6), R(0, 0.7), R(-0.2, 0.2)), 2.0, R(0.35, 0.5))); }
        Zoom(3f, 0.5, 2.0, 0.5);
        await Wait(0.6);
        await Draws(0, hand, 3, 0.2);
        Snd("C_WINGBEAT");
        RiseAway(hand[1], root, Gc2); RiseAway(hand[3], root, Gc2);
        Gone(card);
        await Wait(1.4);
    }

    /// B: a god ray of gold light falls on your Deck, gold feathers drifting in it; three cards are drawn out of the
    /// light, then two from your hand are lifted up the ray and fade.
    async Task Charity2Ray()
    {
        var hand = DealHand(0, 3);
        var card = await PlayCard("Graceful Charity", FxGreen);
        var deck = card.Root.GlobalPosition;
        Snd("SE_LP_RECOVERY_PLAYER");
        var ray = Md("godray", deck + Bill.Y * 3f, new Vector2(1.6f, 6f), 3.4, Gc2, Bill, boost: 1.3f, fin: 0.1f, fout: 0.2f);
        Md("godray", deck + Bill.Y * 3f, new Vector2(0.6f, 6f), 3.4, Colors.White, Bill, boost: 1.4f, fin: 0.1f, fout: 0.2f);
        for (int i = 0; i < 12; i++) { double d = i * 0.2; After(d, () => GoldFeather(deck + new Vector3(R(-0.5, 0.5), R(1.4, 2.4), R(-0.2, 0.2)), 1.8, R(0.3, 0.45))); }
        Zoom(3f, 0.5, 2.0, 0.5);
        await Wait(0.5);
        Snd("SE_DUEL_SP_DRAW");
        await Draws(0, hand, 3, 0.2);
        RiseAway(hand[1], deck + Vector3.Up * 2.2f, Gc2); RiseAway(hand[3], deck + Vector3.Up * 2.4f, Gc2);
        Gone(card);
        await Wait(1.5);
    }

    /// C: a gold halo forms over your Deck with feathers circling under it; a thread of light drops from it for each
    /// draw; two discards are lifted into the halo and fade.
    async Task Charity2Halo()
    {
        var hand = DealHand(0, 3);
        var card = await PlayCard("Graceful Charity", FxGreen);
        var deck = card.Root.GlobalPosition; var halo = deck + Vector3.Up * 1.5f;
        Snd("SE_CARDVIEW_APPLY_01");
        var h = FxQuad(HaloFx, halo, new Vector2(1.8f, 1.8f), 3.4, Gc2, new Basis(Vector3.Right, -1.25f), false, null, ("amt", 1.3f));
        h.Scale = Vector3.One * 0.2f; h.CreateTween().TweenProperty(h, "scale", Vector3.One, 0.4).SetTrans(Tween.TransitionType.Back).SetEase(Tween.EaseType.Out);
        for (int i = 0; i < 8; i++)
        {
            float a0 = i * Mathf.Tau / 8;
            var q = Md("gfeather", halo, new Vector2(0.4f, 0.4f), 3.0, Colors.White, Bill, true, new Vector2(2, 2), keep: true, boost: 1.2f, fin: 0.1f, fout: 0.2f);
            q.CreateTween().TweenMethod(Callable.From<float>(k => { float a = a0 + k * 6f; q.Position = halo + new Vector3(Mathf.Cos(a) * 0.85f, -0.3f + Mathf.Sin(k * 9 + a0) * 0.08f, Mathf.Sin(a) * 0.3f); }), 0f, 1f, 3.0);
        }
        Zoom(3f, 0.5, 2.0, 0.5);
        await Wait(0.5);
        for (int i = 0; i < 3; i++) { double d = i * 0.2; After(d, () => Md("godray", deck + Bill.Y * 0.75f, new Vector2(0.35f, 1.5f), 0.5, Gc2, Bill, boost: 1.8f)); }
        await Draws(0, hand, 3, 0.2);
        Snd("SE_CARDVIEW_APPLY_02");
        RiseAway(hand[1], halo, Gc2); RiseAway(hand[3], halo, Gc2);
        Gone(card);
        await Wait(1.5);
    }

    // ================================================================ 109 Snatch Steal

    /// A: a great red claw (MD) swoops down from your side onto their monster, clenches round it and drags it over
    /// to your zone; their LP goes up by 1000.
    async Task Snatch2Claw()
    {
        var t = SnatchTarget();
        var card = await PlayCard("Snatch Steal", FxGreen);
        var tp = t.Root.GlobalPosition;
        Snd("C_whoosh_gate");
        var start = card.Root.GlobalPosition + new Vector3(0, 2.2f, 0.6f);
        var claw = Md("claw", start, new Vector2(2.4f, 1.2f), 2.2, Colors.White, Bill, true, keep: true, boost: 1.1f, fin: 0.05f, fout: 0.15f);
        claw.CreateTween().TweenProperty(claw, "position", tp + new Vector3(0, 0.55f, 0.1f), 0.35).SetTrans(Tween.TransitionType.Back).SetEase(Tween.EaseType.In);
        Zoom(4f, 0.4, 1.4, 0.5);
        await Wait(0.35);
        Snd("G_equip_clasp"); Shake(0.08f); HitStop(0.04);
        var sq = claw.CreateTween(); sq.TweenProperty(claw, "scale", new Vector3(0.85f, 0.8f, 1), 0.08); sq.TweenProperty(claw, "scale", new Vector3(0.9f, 0.85f, 1), 0.1);
        Smoke(tp, new Color(0.5f, 0.2f, 0.15f, 0.6f), 1.0f, 0.6, 0.3f);
        await Wait(0.25);
        Snd("SE_CARD_MOVE_03");
        Move(t, Mon(t, 2, 0), 0, 0.7f, 0.6f);
        claw.CreateTween().TweenMethod(Callable.From<float>(k => claw.Position = t.Root.GlobalPosition + new Vector3(0, 0.55f, 0.1f)), 0f, 1f, 0.72);
        await Wait(0.75);
        Cue("land");
        var tw = claw.CreateTween(); tw.TweenProperty(claw, "position", claw.Position + new Vector3(0, 2.5f, 0.6f), 0.3).SetTrans(Tween.TransitionType.Quad).SetEase(Tween.EaseType.In);
        LpHit(1, 8000, 9000); Snd("SE_LP_RECOVERY_RIVAL");
        await Wait(1.0);
    }

    /// B: a heavy gold chain lashes out from Snatch Steal and wraps the monster; the chain hauls it over to your side,
    /// reeling in behind it; their LP goes up by 1000.
    async Task Snatch2Chain()
    {
        var t = SnatchTarget();
        var card = await PlayCard("Snatch Steal", FxGreen);
        var a = card.Root.GlobalPosition + Vector3.Up * 0.1f; var b = t.Root.GlobalPosition + Vector3.Up * 0.1f;
        var d = b - a;
        var q = FxQuad(ChainFx, (a + b) / 2, new Vector2(d.Length(), 0.32f), 2.4, SnGold, new Basis(Vector3.Up, Mathf.Atan2(-d.Z, d.X)) * Flat, true, null, ("links", d.Length() * 5f), ("reach", 0f));
        var cm = (ShaderMaterial)q.MaterialOverride;
        Snd("G_thread_glide");
        Anim(cm, "reach", 0f, 1.02f, 0.3, 0, Tween.TransitionType.Quad, Tween.EaseType.Out);
        Zoom(4f, 0.3, 1.4, 0.5);
        await Wait(0.3);
        Snd("G_equip_clasp"); Shake(0.08f);
        var h = FxQuad(HaloFx, b, new Vector2(1.6f, 1.6f), 1.4, SnGold, Flat, false, null, ("amt", 1.4f));
        h.CreateTween().TweenProperty(h, "scale", Vector3.One * 0.7f, 0.15).SetTrans(Tween.TransitionType.Back).SetEase(Tween.EaseType.In);
        Md("starburst", b, new Vector2(1.4f, 1.4f), 0.3, SnGold, Bill, boost: 2f);
        await Wait(0.3);
        Snd("SE_CARD_MOVE_03");
        Move(t, Mon(t, 2, 0), 0, 0.8f, 0.3f);
        h.CreateTween().TweenMethod(Callable.From<float>(k => h.Position = t.Root.GlobalPosition + Vector3.Up * 0.1f), 0f, 1f, 0.8);
        q.CreateTween().TweenMethod(Callable.From<float>(k =>
        {
            var e = t.Root.GlobalPosition + Vector3.Up * 0.1f; var dd = e - a;
            if (dd.Length() < 0.05f) { q.Visible = false; return; }
            q.Transform = new Transform3D(new Basis(Vector3.Up, Mathf.Atan2(-dd.Z, dd.X)) * Flat * Basis.FromScale(new Vector3(dd.Length() / d.Length(), 1, 1)), (a + e) / 2);
        }), 0f, 1f, 0.8);
        await Wait(0.85);
        Cue("land");
        LpHit(1, 8000, 9000); Snd("SE_LP_RECOVERY_RIVAL");
        await Wait(1.0);
    }

    /// C: a gold ring drops over the monster and pulls tight; the monster is lifted high and carried over to your
    /// zone in an arc, trailing gold, the ring on it; their LP goes up by 1000.
    async Task Snatch2Lasso()
    {
        var t = SnatchTarget();
        var card = await PlayCard("Snatch Steal", FxGreen);
        var b = t.Root.GlobalPosition;
        Snd("C_FEATHER_SWISH");
        var ring = FxQuad(HaloFx, b + Vector3.Up * 2f, new Vector2(2.2f, 2.2f), 2.8, SnGold, Flat, false, null, ("amt", 1.4f));
        var tw = ring.CreateTween();
        tw.TweenProperty(ring, "position", b + Vector3.Up * 0.1f, 0.35).SetTrans(Tween.TransitionType.Quad).SetEase(Tween.EaseType.In);
        tw.TweenProperty(ring, "scale", Vector3.One * 0.65f, 0.15).SetTrans(Tween.TransitionType.Back).SetEase(Tween.EaseType.In);
        Zoom(4f, 0.4, 1.4, 0.5);
        await Wait(0.5);
        Snd("G_equip_clasp"); Flash(b, SnGold, 6f);
        Md("starburst", b + Vector3.Up * 0.1f, new Vector2(1.4f, 1.4f), 0.3, SnGold, Bill, boost: 2f);
        Move(t, Mon(t, 2, 0), 0, 0.9f, 1.6f);
        ring.CreateTween().TweenMethod(Callable.From<float>(k => { ring.GlobalPosition = t.Root.GlobalPosition + Vector3.Up * 0.1f; if (GD.Randf() < 0.6f) Ember(t.Root.GlobalPosition, SnGold, Vector3.Zero, 0.6, 0.06f, 0); }), 0f, 1f, 0.95);
        await Wait(0.95);
        Cue("land");
        FxQuad(RingFx, t.Root.GlobalPosition with { Y = 0.04f }, new Vector2(2f, 2f), 0.5, SnGold);
        LpHit(1, 8000, 9000); Snd("SE_LP_RECOVERY_RIVAL");
        await Wait(1.0);
    }

    // ================================================================ 110 Thousand Knives (solid knives of light)

    static readonly Color Tk2 = new(0.85f, 0.9f, 1f), Tk2Trim = new(0.6f, 0.4f, 0.95f);

    Node3D Dagger(Vector3 tip, Vector3 dir) => Blade(tip, dir, 0.42f, Tk2, Tk2Trim, false);

    /// A dagger flies from a to b point first, sticks, then fades.
    void FlyDagger(Vector3 a, Vector3 b, double delay, double dur, double stay, Action? hit = null)
    {
        After(delay, () =>
        {
            var k = Dagger(a, b - a);
            var tw = k.CreateTween(); tw.TweenProperty(k, "global_position", b, dur).SetTrans(Tween.TransitionType.Quad).SetEase(Tween.EaseType.In);
            if (hit != null) tw.TweenCallback(Callable.From(hit));
            FadeFree(k, dur + stay, 0.2);
        });
    }

    void Knives2Finish(View t, Vector3 push)
    {
        var tp = t.Root.GlobalPosition;
        Md("starburst", tp + Vector3.Up * 0.2f, new Vector2(2.4f, 2.4f), 0.35, Colors.White, Bill, boost: 2.2f, fin: 0.01f, fout: 0.6f);
        var s = CardSheet(t);
        Flakes(s, 30, uv => push * R(0.6, 1.4) + new Vector3(R(-0.6, 0.6), R(0.4, 1.2), R(-0.4, 0.4)), 0.9, 0.15, Tk2, 0.16f, 3f);
        BurnAway(s, Tk2, 0.35, null, 0.05, 0.6f, 4f);
    }

    /// A: a fan of daggers appears in the air behind Dark Magician, then flies at the target in quick volleys, each
    /// one sticking where it lands; the card is torn apart.
    async Task Knives2Fan()
    {
        var (dm, t) = KnivesStage();
        var card = await PlayCard("Thousand Knives", FxGreen, sound: "SE_EV_THOUSANDKNIVES");
        var c = dm.Root.GlobalPosition + new Vector3(0, 1.3f, 0.3f); var tp = t.Root.GlobalPosition;
        var spots = new List<Vector3>();
        for (int i = 0; i < 16; i++) { float a = Mathf.Pi * (0.08f + 0.84f * i / 15f); spots.Add(c + new Vector3(Mathf.Cos(a) * 1.7f, Mathf.Sin(a) * 0.9f, 0)); }
        var held = new List<Node3D>();
        for (int i = 0; i < spots.Count; i++) { int k = i; After(k * 0.03, () => { var d = Dagger(spots[k], tp - spots[k]); held.Add(d); Md("starburst", spots[k], new Vector2(0.5f, 0.5f), 0.3, Tk2, Bill, boost: 2f); }); }
        Zoom(4f, 0.5, 1.2, 0.5);
        await Wait(0.75);
        foreach (var h in held) if (IsInstanceValid(h)) h.QueueFree();
        for (int i = 0; i < spots.Count; i++)
        {
            var hit = tp + new Vector3(R(-0.25, 0.25), 0.05f, R(-0.35, 0.35));
            FlyDagger(spots[i], hit, (i / 4) * 0.1 + (i % 4) * 0.02, 0.16, 0.4, () => { Streaks(hit, Tk2, 3, 1.6f); Shake(0.03f); });
        }
        await Wait(0.6);
        Snd("SE_CARD_BREAK"); Shake(0.15f); HitStop(0.05);
        Knives2Finish(t, (tp - dm.Root.GlobalPosition).Normalized() * 0.8f);
        Gone(card);
        await Wait(1.1);
    }

    /// B: daggers appear one by one in a ring round the target, points in, and turn; the ring snaps shut and all of
    /// them strike at once.
    async Task Knives2Ring()
    {
        var (dm, t) = KnivesStage();
        var card = await PlayCard("Thousand Knives", FxGreen);
        var tp = t.Root.GlobalPosition + Vector3.Up * 0.35f;
        const int n = 12;
        var ks = new Node3D?[n];
        for (int i = 0; i < n; i++)
        {
            int k = i;
            After(k * 0.05, () => { float a = k * Mathf.Tau / n; var at = tp + new Vector3(Mathf.Cos(a) * 1.4f, Mathf.Sin(a) * 0.2f, Mathf.Sin(a) * 1.0f); ks[k] = Dagger(at, tp - at); Snd("G_pillar_zing"); });
        }
        Zoom(5f, 0.5, 1.2, 0.5);
        await Wait(n * 0.05 + 0.1);
        CreateTween().TweenMethod(Callable.From<float>(e =>
        {
            float rad = 1.4f * (1 - e * e * 0.75f), spin = e * 1.6f;
            for (int k = 0; k < n; k++)
            {
                if (ks[k] is not { } q || !IsInstanceValid(q)) continue;
                float a = k * Mathf.Tau / n + spin; var at = tp + new Vector3(Mathf.Cos(a) * rad, Mathf.Sin(a) * 0.2f, Mathf.Sin(a) * rad * 0.72f);
                q.GlobalTransform = new Transform3D(KnifeBasis(at, tp - at).Scaled(Vector3.One * 0.42f), at);
            }
        }), 0f, 1f, 0.6).SetTrans(Tween.TransitionType.Sine).SetEase(Tween.EaseType.InOut);
        await Wait(0.6);
        foreach (var q in ks) if (q != null && IsInstanceValid(q)) q.CreateTween().TweenProperty(q, "global_position", tp + (q.GlobalPosition - tp) * 0.2f, 0.08).SetTrans(Tween.TransitionType.Quad).SetEase(Tween.EaseType.In);
        await Wait(0.08);
        Snd("SE_CARD_BREAK");
        ScreenFlash(Colors.White, 0.25f, 0.2); Shake(0.18f); HitStop(0.06);
        Knives2Finish(t, Vector3.Zero);
        foreach (var q in ks) if (q != null && IsInstanceValid(q)) FadeFree(q, 0.25, 0.2);
        Gone(card);
        await Wait(1.1);
    }

    /// C: rows of daggers appear high over the target pointing down, then drop row after row and pin the card to the
    /// table; it breaks under them.
    async Task Knives2Rain()
    {
        var (dm, t) = KnivesStage();
        var card = await PlayCard("Thousand Knives", FxGreen);
        var tp = t.Root.GlobalPosition;
        var grid = new List<(Vector3 top, Vector3 hit, int row)>();
        for (int r = 0; r < 4; r++) for (int c = 0; c < 5; c++)
            {
                var hit = tp + new Vector3((c - 2) * 0.13f + R(-0.03, 0.03), 0.03f, (r - 1.5f) * 0.2f);
                grid.Add((hit + Vector3.Up * (2.6f + r * 0.15f), hit, r));
            }
        var hang = new List<Node3D>();
        foreach (var g in grid) { var gg = g; After(gg.row * 0.06 + R(0, 0.08), () => hang.Add(Dagger(gg.top, Vector3.Down))); }
        Snd("SE_CARDCHEAT_APPEAR");
        Zoom(5f, 0.5, 1.0, 0.5);
        await Wait(0.6);
        foreach (var h in hang) if (IsInstanceValid(h)) h.QueueFree();
        for (int r = 0; r < 4; r++)
        {
            After(r * 0.09, () => { Snd("C_SPEAR"); Shake(0.05f); });
            foreach (var g in grid.Where(x => x.row == r)) FlyDagger(g.top, g.hit, r * 0.09, 0.14, 0.9 - r * 0.09, () => Streaks(g.hit, Tk2, 2, 1.2f));
        }
        await Wait(0.55);
        Snd("SE_CARD_ST_BREAK"); HitStop(0.04);
        Knives2Finish(t, Vector3.Up * 0.3f);
        Gone(card);
        await Wait(1.2);
    }

    // ================================================================ 111 Solemn Judgment

    static readonly Color Sj2 = new(1f, 0.82f, 0.45f);

    /// A: half your LP goes into the trap as a stream of gold; a god ray of judgment slams down on the summoned card,
    /// pressing it into the table where it burns away.
    async Task Solemn2Ray()
    {
        var sk = await SolemnStage();
        Snd("SE_EV_SOLEMNJUDGMENT");
        LpHit(0, 8000, 4000);
        SoulStream(YouPos + Vector3.Up * 0.3f, Grid3(new St(Loc.Spell, 2, 0, true, false, 0, 0, 0)) + Vector3.Up * 0.1f, 16, Sj2, 0.6, 0.5f);
        Zoom(4f, 0.6, 1.2, 0.5);
        await Wait(0.7);
        var p = sk.Root.GlobalPosition;
        var ray = Md("godray", p + Bill.Y * 9f, new Vector2(2.2f, 7f), 1.4, Sj2, Bill, boost: 1.6f, fin: 0.02f, fout: 0.4f);
        Md("godray", p + Bill.Y * 9f, new Vector2(0.8f, 7f), 1.2, Colors.White, Bill, boost: 1.6f, fin: 0.02f, fout: 0.4f);
        foreach (var q in new[] { ray }) q.CreateTween().TweenProperty(q, "position", p + Bill.Y * 3.5f, 0.12).SetTrans(Tween.TransitionType.Quad).SetEase(Tween.EaseType.In);
        await Wait(0.12);
        ScreenFlash(Sj2, 0.35f, 0.3); ScreenShock(p, 0.4, 0.6f); Shake(0.25f); HitStop(0.06); TableJolt(p, 10f);
        FxQuad(RingFx, p with { Y = 0.05f }, new Vector2(3f, 3f), 0.5, Sj2);
        var s = CardSheet(sk);
        Anim(s.M, "sink", 0f, 0.35f, 0.3); s.Set("glow_col", Sj2); Anim(s.M, "glow", 0f, 1f, 0.2);
        BurnAway(s, Sj2, 0.7, new Vector2(0.5f, 0.5f), 0.25, 1.2f, 6f);
        await Wait(1.3);
    }

    /// B: a great gold seal drops from above onto the summoned card and stamps it into the table; light lines burst
    /// out; the card goes dark and flakes away under the seal.
    async Task Solemn2Seal()
    {
        var sk = await SolemnStage();
        LpHit(0, 8000, 4000); Snd("SE_COST_DAMAGE");
        await Wait(0.4);
        var p = sk.Root.GlobalPosition;
        Snd("SE_EFFECT_INVALID");
        var seal = FxQuad(SealFx, p + Vector3.Up * 2.2f, new Vector2(1.7f, 1.7f), 1.6, Sj2, Flat, false, null, ("amt", 1.3f));
        seal.Scale = Vector3.One * 2f;
        var tw = seal.CreateTween();
        tw.TweenProperty(seal, "position", p + Vector3.Up * 0.04f, 0.3).SetTrans(Tween.TransitionType.Quad).SetEase(Tween.EaseType.In);
        tw.Parallel().TweenProperty(seal, "scale", Vector3.One, 0.3).SetTrans(Tween.TransitionType.Quad).SetEase(Tween.EaseType.In);
        Zoom(5f, 0.3, 1.0, 0.5);
        await Wait(0.3);
        Snd("SE_CARD_EXCLUSION");
        ScreenShock(p, 0.35, 0.5f); Shake(0.22f); HitStop(0.06); TableJolt(p, 9f);
        Md("flareling", p + Vector3.Up * 0.1f, new Vector2(2.6f, 2.6f), 0.4, Sj2, Flat, boost: 1.8f, fin: 0.01f, fout: 0.6f);
        var s = CardSheet(sk);
        Anim(s.M, "darken", 0f, 0.8f, 0.3);
        Flakes(s, 30, uv => new Vector3(R(-0.3, 0.3), R(0.4, 1.0), R(-0.3, 0.3)), 1.0, 0.5, Sj2, 0.14f, -0.4f);
        BurnAway(s, Sj2, 0.6, null, 0.2, 0.5f, 3f);
        await Wait(1.3);
    }

    /// C: the price in the open: a thick stream of gold runs from your side into the trap, which charges and fires a
    /// beam across the table into the summoned card; it glitches and burns away.
    async Task Solemn2Price()
    {
        var sk = await SolemnStage();
        var trapAt = Grid3(new St(Loc.Spell, 2, 0, true, false, 0, 0, 0)) + Vector3.Up * 0.1f;
        Snd("SE_COST_DAMAGE");
        LpHit(0, 8000, 4000);
        SoulStream(YouPos + Vector3.Up * 0.3f, trapAt, 30, Sj2, 0.8, 0.9f, 0.02);
        var core = FxQuad(CoreGlowFx, trapAt + Vector3.Up * 0.3f, new Vector2(0.4f, 0.4f), 1.3, Sj2, Bill);
        core.CreateTween().TweenProperty(core, "scale", Vector3.One * 3.5f, 1.0).SetTrans(Tween.TransitionType.Sine).SetEase(Tween.EaseType.In);
        Zoom(3f, 0.8, 1.0, 0.5);
        await Wait(1.0);
        var p = sk.Root.GlobalPosition;
        Snd("SE_DUEL_CANCEL");
        Beam(trapAt + Vector3.Up * 0.3f, p + Vector3.Up * 0.1f, 1.0f, 0.6, Sj2);
        Beam(trapAt + Vector3.Up * 0.3f, p + Vector3.Up * 0.1f, 0.35f, 0.5, Colors.White);
        await Wait(0.12);
        Shake(0.2f); Flash(p, Sj2, 8f); HitStop(0.05);
        Md("starburst", p + Vector3.Up * 0.2f, new Vector2(2.6f, 2.6f), 0.35, Sj2, Bill, boost: 2f);
        var s = CardSheet(sk);
        s.Set("glitch_col", Sj2); Anim(s.M, "glitch", 0f, 1f, 0.15);
        BurnAway(s, Sj2, 0.6, new Vector2(0.5f, 1f), 0.2, 1f, 5f);
        await Wait(1.3);
    }

    // ================================================================ 112 Waboku (light curtains, a hex barrier, still water)

    static readonly Color Wa2 = new(0.6f, 0.85f, 1f);

    /// A: three tall curtains of light (MD) rise in front of your monster row, one per maiden; the attack strikes the
    /// middle one, which flares and ripples, and is turned back; nothing is hurt.
    async Task Waboku2Curtains()
    {
        var (me, a, trap) = WabokuStage(); await Wait(0.4);
        var mp = me.Root.GlobalPosition;
        Charge(a, mp, 0.4, 0.2f);
        await Flip(trap, FxPink, "SE_EV_GHOSTBELLE");
        var mids = new List<MeshInstance3D>();
        for (int i = 0; i < 3; i++)
        {
            var foot = MyZone(1 + i) + new Vector3(0, 0, -0.45f); double d = i * 0.12;
            var q = FxStand(VeilFx, foot, new Vector2(0.95f, 1.15f), 2.2, Wa2, false, null, ("amt", 1f));
            Md("curtain", foot + Bill.Y * 0.5f, new Vector2(0.75f, 1.0f), 2.2, Wa2, Bill, boost: 0.7f, fin: 0.15f, fout: 0.3f, soft: 0.5f);
            q.Scale = new Vector3(1, 0.05f, 1);
            q.CreateTween().TweenProperty(q, "scale", Vector3.One, 0.4).SetDelay(d).SetTrans(Tween.TransitionType.Back).SetEase(Tween.EaseType.Out);
            mids.Add(q);
        }
        Zoom(4f, 0.5, 1.2, 0.5);
        await Wait(0.6);
        Charge(a, mp, 0.25, 0.55f);
        await Wait(0.25);
        Snd("SE_DISP_DEFENS"); Shake(0.08f); HitStop(0.05);
        var hitAt = MyZone(2) + new Vector3(0, 0.6f, -0.45f);
        Warp(hitAt, 2.4f, 0.5, 1.8f, false, Bill);
        Md("starburst", hitAt, new Vector2(1.6f, 1.6f), 0.3, Colors.White, Bill, boost: 2f);
        mids[1].CreateTween().TweenProperty(mids[1], "scale", new Vector3(1.3f, 1.05f, 1), 0.1);
        GoHome(a, 0.5f);
        await Wait(1.3);
    }

    /// B: three lights rise from Waboku and circle your monster, then lock together into a blue hex barrier in front
    /// of it; the attack glances off the barrier in sparks.
    async Task Waboku2Barrier()
    {
        var (me, a, trap) = WabokuStage(); await Wait(0.4);
        var mp = me.Root.GlobalPosition;
        Charge(a, mp, 0.4, 0.2f);
        await Flip(trap, FxPink, "SE_EV_GHOSTRICK_ANGEL");
        var from = trap.Root.GlobalPosition + Vector3.Up * 0.1f; var front = mp + new Vector3(0, 0.7f, -0.7f);
        for (int i = 0; i < 3; i++)
        {
            float a0 = i * Mathf.Tau / 3;
            Orb(k => { var c = from.Lerp(front, Mathf.Min(1, k * 1.5f)); float a1 = a0 + k * 3 * Mathf.Pi, rad = 0.7f * Mathf.Sin(k * Mathf.Pi); return c + new Vector3(Mathf.Cos(a1) * rad, Mathf.Sin(a1) * rad * 0.6f, 0); }, Wa2, 0.8, 0.45f, null, Tween.EaseType.InOut);
        }
        await Wait(0.8);
        Snd("G_pillar_zing");
        var gate = Md("hexgate", front, new Vector2(1.9f, 1.9f), 1.6, Colors.White, Bill, keep: true, boost: 1.4f, fin: 0.1f, fout: 0.3f);
        gate.Scale = Vector3.One * 0.1f; gate.CreateTween().TweenProperty(gate, "scale", Vector3.One, 0.25).SetTrans(Tween.TransitionType.Back).SetEase(Tween.EaseType.Out);
        Zoom(4f, 0.3, 1.0, 0.5);
        Charge(a, mp, 0.3, 0.55f);
        await Wait(0.3);
        Snd("SE_ATTACK_GUARD"); Shake(0.1f); HitStop(0.05);
        Streaks(front, Colors.White, 22, 3.5f, 2.2f, new Vector3(0, 0.5f, -1f));
        Md("starburst", front, new Vector2(1.8f, 1.8f), 0.3, Wa2, Bill, boost: 2.2f);
        Flash(front, Wa2, 7f);
        GoHome(a, 0.5f);
        await Wait(1.2);
    }

    /// C: still water: a shimmering pool spreads under your field (MD caustics) with slow rings; the attacker's lunge
    /// slows as it reaches the water, splashes, and it drifts back; nothing is hurt.
    async Task Waboku2Water()
    {
        var (me, a, trap) = WabokuStage(); await Wait(0.4);
        var mp = me.Root.GlobalPosition; var water = new Color(0.4f, 0.7f, 1f); var foam = new Color(0.85f, 0.95f, 1f);
        await Flip(trap, FxPink, "SE_ATTACK_A_WATER_DEFAULT_01");
        var pool = Md("caustic", mp with { Y = 0.02f } + Vector3.Back * 0.2f, new Vector2(4.2f, 2.4f), 2.6, water, Flat, boost: 1.2f, fin: 0.2f, fout: 0.3f, soft: 0.35f);
        pool.CreateTween().TweenProperty(pool, "rotation:y", 0.3f, 2.6);
        FxQuad(GroundGlowFx, mp with { Y = 0.015f }, new Vector2(4f, 2.2f), 2.6, water);
        for (int i = 0; i < 3; i++) { double d = i * 0.4; After(d, () => ShockRing(mp, foam, 0.3f, 2.4f, 1.4)); }
        await Wait(0.4);
        var from = a.Root.Transform; var to = mp;
        Path(a, 0, 0.9, k => { float e = 1 - Mathf.Pow(1 - k, 3); return new Transform3D(from.Basis, from.Origin.Lerp(to, 0.5f * e) + Vector3.Up * 0.25f * e); });
        Zoom(3f, 0.8, 0.8, 0.5);
        await Wait(0.9);
        Snd("C_absorb_soul_short");
        var sp = a.Root.GlobalPosition with { Y = 0f };
        Md("splash", sp + Bill.Y * 0.7f, new Vector2(1.6f, 1.6f), 0.6, new Color(0.8f, 0.92f, 1f, 0.9f), Bill, true, boost: 1f, fin: 0.05f, fout: 0.5f);
        for (int i = 0; i < 18; i++) Ember(sp + Vector3.Up * 0.1f, foam, new Vector3(R(-0.9, 0.9), R(0.8, 1.6), R(-0.5, 0.5)), 0.7, 0.06f, -1.6f);
        GoHome(a, 0.8f);
        await Wait(1.3);
    }
}
