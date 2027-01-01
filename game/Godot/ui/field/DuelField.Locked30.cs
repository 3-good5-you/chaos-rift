using Godot;
using PoC.Engine;

namespace PoC.Game.UI;

/// What the 3.0 cards show on the field, locked in UI Lab round 12 (2026-12-23): Gemini Summons, "unaffected", the Final Countdown clock,
/// zones a card holds, Wave-Motion Cannon.
/// Their marks: DuelField.Marks.cs.
public sealed partial class DuelField
{
    static readonly Color CannonBlue = new(0.45f, 0.85f, 1f);

    // ---------------------------------------------------------------- Gemini, unaffected

    /// The second Summon of a Gemini monster: its two halves step out, come back together, and its mark lights up.
    async Task GeminiAwake(View v, Sprite3D mark)
    {
        Cue("rays");
        var at = v.Root.GlobalPosition;
        var tex = CardArt.Small(v.Card.Data);
        foreach (int sx in new[] { -1, 1 })
        {
            var c = sx < 0 ? FxGold : CannonBlue;
            var m = Additive(tex, new Color(c, 0.75f));
            var g = Tmp(new MeshInstance3D { Mesh = new PlaneMesh { Size = new Vector2(CW, CH) }, Position = at + Vector3.Up * 0.05f, MaterialOverride = m, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off }, world);
            var tw = g.CreateTween();
            tw.TweenProperty(g, "position", at + new Vector3(sx * CW * 0.85f, 0.35f, 0), 0.45).SetTrans(Tween.TransitionType.Cubic).SetEase(Tween.EaseType.Out);
            tw.TweenInterval(0.12);
            tw.TweenProperty(g, "position", at + Vector3.Up * 0.05f, 0.25).SetTrans(Tween.TransitionType.Cubic).SetEase(Tween.EaseType.In);
            tw.TweenCallback(Callable.From(g.QueueFree));
        }
        await Wait(0.82);
        SoftLand(v, FxGold); FrameBurst(v, CannonBlue, 0.95f, 1.25f);
        mark.Modulate = Colors.White; mark.Scale = Vector3.One * 2.4f;
        mark.CreateTween().TweenProperty(mark, "scale", Vector3.One, 0.35).SetTrans(Tween.TransitionType.Back).SetEase(Tween.EaseType.Out);
    }

    /// A card's effect that does nothing to this monster: a shield ripple and the word, instead of silence.
    void UnaffectedFx(View v)
    {
        Cue("shield");
        var at = v.Root.GlobalPosition;
        FrameBurst(v, FxIce, 0.95f, 1.2f);
        Glint("shield", FxIce, at + Vector3.Up * 0.2f, 190, 0.6f, 1.05f, 0.9, alpha: 0.9f);
        var l = Tmp(new Label3D { Text = "UNAFFECTED", Font = Cond, FontSize = 60, PixelSize = 0.004f, Billboard = BaseMaterial3D.BillboardModeEnum.Enabled, NoDepthTest = true, OutlineSize = 14, Modulate = FxIce.Lightened(0.4f), OutlineModulate = new Color(0, 0, 0, 0.9f), RenderPriority = 6, OutlineRenderPriority = 5, Position = at + new Vector3(0, 0.35f, 0) }, world);
        var tw = l.CreateTween().SetParallel();
        tw.TweenProperty(l, "position:y", at.Y + 0.75f, 1.2).SetTrans(Tween.TransitionType.Cubic).SetEase(Tween.EaseType.Out);
        tw.TweenProperty(l, "modulate:a", 0f, 0.4).SetDelay(0.8); tw.TweenProperty(l, "outline_modulate:a", 0f, 0.4).SetDelay(0.8);
    }

    // ---------------------------------------------------------------- Final Countdown

    /// The clock of a Final Countdown: 20 ticks that go out one a turn, the turns left in the middle; red for the last three.
    sealed partial class CountClock : Control
    {
        public int Left = 20; public Color Tint = RivalPanels.Gold; public float Pop;
        public override void _Draw()
        {
            var c = Size / 2; float r = Size.X / 2 - 4; var hot = Left <= 3 ? new Color(1f, 0.3f, 0.22f) : Tint;
            DrawCircle(c, r + 3, new Color(0.02f, 0.025f, 0.05f, 0.88f));
            DrawArc(c, r + 2, 0, Mathf.Tau, 64, new Color(hot, 0.45f), 1.5f, true);
            for (int i = 0; i < 20; i++)
            {
                var d = Vector2.FromAngle(-Mathf.Pi / 2 - (i + 0.5f) * Mathf.Tau / 20);   // the last ticks left are the ones before twelve o'clock
                DrawLine(c + d * (r - 13), c + d * (r - 3), i < Left ? hot : new Color(1, 1, 1, 0.13f), 5, true);
            }
            int size = 40 + (int)(Pop * 18); var t = Left.ToString(); var w = Kit.Impact.GetStringSize(t, HorizontalAlignment.Left, -1, size);
            var p = c + new Vector2(-w.X / 2, size * 0.36f);
            DrawStringOutline(Kit.Impact, p, t, HorizontalAlignment.Left, -1, size, 8, Colors.Black); DrawString(Kit.Impact, p, t, HorizontalAlignment.Left, -1, size, Colors.White);
        }
        public void Tick(int left)
        {
            Left = left; Pop = 1;
            CreateTween().TweenMethod(Callable.From<float>(k => { Pop = k; QueueRedraw(); }), 1f, 0f, 0.35);
        }
    }

    readonly CountClock?[] clocks = new CountClock?[2];

    /// A side's clock by the phase circle: under it yours, over it the rival's. It flies in from the card that started it.
    void ClockShow(int side, int left, View? from = null)
    {
        const float d = 104;
        var c = clocks[side] = new CountClock { Left = left, Tint = side == 0 ? RivalPanels.Gold : Pm.Them, Size = new Vector2(d, d), PivotOffset = new Vector2(d, d) / 2, MouseFilter = MouseFilterEnum.Ignore };
        hud.AddChild(c); hud.MoveChild(c, phaseCircle.GetIndex());
        var home = new Vector2(phaseCircle.Position.X + (phaseCircle.Size.X - d) / 2, side == 0 ? phaseCircle.Position.Y + phaseCircle.Size.Y + 14 : phaseCircle.Position.Y - d - 14);
        c.Position = home;
        if (from == null) return;
        Sfx("SE_CARD_COUNTER");
        c.Position = cam.UnprojectPosition(from.Root.GlobalPosition) - c.Size / 2; c.Scale = Vector2.One * 0.3f;
        var tw = c.CreateTween().SetParallel();
        tw.TweenProperty(c, "position", home, 0.7).SetTrans(Tween.TransitionType.Cubic).SetEase(Tween.EaseType.InOut);
        tw.TweenProperty(c, "scale", Vector2.One, 0.7).SetTrans(Tween.TransitionType.Back).SetEase(Tween.EaseType.Out);
    }
    void ClockGone(int side) { if (clocks[side] is { } c && IsInstanceValid(c)) c.QueueFree(); clocks[side] = null; }

    void ClockSync(Step s)
    {
        for (int side = 0; side < 2; side++)
        {
            int left = s.Clock[side];
            if (left == 0) { if (clocks[side] != null) ClockGone(side); }
            else if (clocks[side] is not { } c) ClockShow(side, left, D.Cards.Where(x => x.Name == "Final Countdown" && Side(x.Controller) == side && x == s.Ev?.Card).Select(x => views.GetValueOrDefault(x.Uid)).FirstOrDefault());
            else if (c.Left != left) { c.Tick(left); Sfx("SE_CARD_COUNTER"); }
        }
    }

    /// The last tick goes out: its win follows (AltWinFinish).
    async Task ClockOut(int side)
    {
        if (side is not (0 or 1) || clocks[side] is not { } c) return;
        c.Tick(0); Sfx("SE_CARD_COUNTER"); await Wait(0.9);
        GlintAt("md/star4", FxGold, c.Position + c.Size / 2, 420, 0.3f, 1.2f, 0.6);
        ClockGone(side);
    }

    // ---------------------------------------------------------------- zones held by their owner's own card

    static St EmptyZone(Loc loc, int zone, int side) => new(loc, zone, 0, true, false, side, 0, 0);

    readonly Dictionary<int, List<(int Player, int Zone)>> heldBy = new();   // a holding card's zones, kept while they stay free

    /// Which zones Duel.Holds keeps shut: the engine only counts them, so each holder keeps the zones it has while they are
    /// free, and takes the last free ones (the engine fills zones from the first).
    void HoldZones(Step s)
    {
        foreach (int uid in heldBy.Keys.Where(u => D.Holds(D.Cards[u]) == 0).ToList()) heldBy.Remove(uid);
        for (int p = 0; p < 2; p++)
            foreach (var loc in new[] { Loc.Monster, Loc.Spell })
            {
                var arr = loc == Loc.Monster ? D.P(p).Monsters : D.P(p).Spells;
                var by = arr.OfType<Card>().Select(c => (Card: c, N: D.Holds(c))).Where(h => h.N > 0).ToList();
                if (by.Count == 0) continue;
                int shut = s.Blocked[Side(p)] >> (loc == Loc.Monster ? 0 : 8);
                var free = Enumerable.Range(0, 5).Where(z => arr[z] == null && (shut >> z & 1) == 0).ToList();
                foreach (var (c, n) in by)
                {
                    var keep = heldBy.GetValueOrDefault(c.Uid)?.Where(h => h.Player == p && free.Contains(h.Zone)).Take(n).ToList() ?? new();
                    foreach (var h in keep) free.Remove(h.Zone);
                    heldBy[c.Uid] = keep;
                }
                foreach (var (c, n) in by)
                {
                    var l = heldBy[c.Uid];
                    while (l.Count < n && free.Count > 0) { l.Add((p, free[^1])); free.RemoveAt(free.Count - 1); }
                    foreach (var h in l) s.Held[EmptyZone(loc, h.Zone, Side(p))] = c.Uid;
                }
            }
    }

    readonly Dictionary<St, (Node3D Node, int By)> seals = new();

    void SealSync(Step s)
    {
        foreach (var z in seals.Keys.Where(z => s.Held.GetValueOrDefault(z, -1) != seals[z].By).ToList()) SealGone(z);
        foreach (var (z, by) in s.Held) if (!seals.ContainsKey(z)) Seal(z, ViewOf(by), landIn);
    }

    /// The zone goes dark under a slowly turning seal, thrown there by the card that holds it.
    void Seal(St z, View by, double delay = 0)
    {
        var c = z.Loc == Loc.Monster ? new Color(0.62f, 0.36f, 1f) : new Color(1f, 0.84f, 0.45f);
        var at = Grid3(z);
        var root = new Node3D { Position = at + new Vector3(0, 0.006f, 0), Visible = false };
        world.AddChild(root); seals[z] = (root, by.Card.Uid);
        var dark = new StandardMaterial3D { ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded, Transparency = BaseMaterial3D.TransparencyEnum.Alpha, AlbedoColor = new Color(0.02f, 0.015f, 0.04f, 0.8f), DisableReceiveShadows = true };
        MeshInstance3D Flat(float size, float y, Material m) => new() { Mesh = new PlaneMesh { Size = Vector2.One * size }, Position = new Vector3(0, y, 0), MaterialOverride = m, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off };
        var ground = Flat(1, 0, dark); ((PlaneMesh)ground.Mesh).Size = new Vector2(CW + 0.12f, CH + 0.12f);
        var seal = Flat(CW * 1.35f, 0.004f, Additive(VfxTex("md/magic"), c * 2.6f)); seal.Scale = Vector3.One * 1.7f;
        root.AddChild(ground); root.AddChild(Flat(CW * 1.1f, 0.003f, Additive(SoftDot, new Color(c, 0.5f)))); root.AddChild(seal);
        After(delay, () =>
        {
            if (!IsInstanceValid(root)) return;
            Arc(by.Root.GlobalPosition + Vector3.Up * 0.1f, at + Vector3.Up * 0.1f, c, 1.1f, 0.6, soft: true);
            After(0.25, () =>
            {
                if (!IsInstanceValid(root)) return;
                root.Visible = true;
                Sfx("SE_LAND_MT_SET");
                seal.CreateTween().TweenProperty(seal, "scale", Vector3.One, 0.35).SetTrans(Tween.TransitionType.Cubic).SetEase(Tween.EaseType.In);
                seal.CreateTween().SetLoops().TweenProperty(seal, "rotation:y", Mathf.Tau, 24).AsRelative();
                After(0.35, () => { if (IsInstanceValid(root)) ZoneLight(at, c); });
            });
        });
    }

    void SealGone(St z)
    {
        if (!seals.Remove(z, out var s) || !IsInstanceValid(s.Node)) return;
        var tw = s.Node.CreateTween();
        tw.TweenProperty(s.Node, "scale", Vector3.One * 0.05f, 0.25).SetTrans(Tween.TransitionType.Cubic).SetEase(Tween.EaseType.In);
        tw.TweenCallback(Callable.From(s.Node.QueueFree));
    }

    // ---------------------------------------------------------------- Wave-Motion Cannon

    const string Cannon = "Wave-Motion Cannon";
    static GradientTexture2D? cannonGlow;
    /// Falls off with the fourth power: SoftDot's straight falloff still read as a disc at this size.
    static GradientTexture2D CannonGlow => cannonGlow ??= new GradientTexture2D
    {
        Width = 256, Height = 256, Fill = GradientTexture2D.FillEnum.Radial, FillFrom = new Vector2(0.5f, 0.5f), FillTo = new Vector2(1f, 0.5f),
        Gradient = new Gradient { Offsets = Enumerable.Range(0, 11).Select(i => i / 10f).ToArray(), Colors = Enumerable.Range(0, 11).Select(i => new Color(1, 1, 1, Mathf.Pow(1 - i / 10f, 4))).ToArray() },
    };

    readonly Dictionary<int, MeshInstance3D> cannons = new();   // by Uid: the light gathered on it
    readonly HashSet<int> cannonsPaid = new();   // sent to the Graveyard to fire: their light stays for the shot

    /// One more of your Standby Phases (the n-th): light runs into the card and stays on it, larger each time.
    void CannonCharge(View v, int n)
    {
        var at = v.Root.GlobalPosition + Vector3.Up * 0.15f;
        if (!cannons.TryGetValue(v.Card.Uid, out var core))
        {
            var glow = Additive(CannonGlow, new Color(CannonBlue, 0.8f), billboard: true); glow.BillboardKeepScale = true; glow.NoDepthTest = true;   // standing up, its lower half was cut off by the table
            cannons[v.Card.Uid] = core = new MeshInstance3D { Mesh = new QuadMesh { Size = Vector2.One * 2.4f }, Position = at, MaterialOverride = glow, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off, Visible = false, Scale = Vector3.One * 0.1f };
            world.AddChild(core);
        }
        Cue("cannon_charge", Math.Min(n, 6) - 1);
        for (int i = 0; i < 10; i++)
        {
            float a = Mathf.Tau * i / 10;
            Ember(at + new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)) * 0.9f, CannonBlue, new Vector3(-Mathf.Cos(a), 0.15f, -Mathf.Sin(a)) * 1.6f, 0.55, 0.05f, 0);
        }
        After(0.5, () =>
        {
            if (!IsInstanceValid(core)) return;
            core.Visible = true;
            core.CreateTween().TweenProperty(core, "scale", Vector3.One * (0.25f + 0.2f * Math.Min(n, 5)), 0.3).SetTrans(Tween.TransitionType.Back).SetEase(Tween.EaseType.Out);
            Decal("md/thinring", CannonBlue, at, Vector2.One * 1.5f, 1f, 0.3f, 0.4);
        });
    }

    /// Fired by `side`: the gathered light leaves as one beam over the other side, wider the more turns it waited. Returns as it hits.
    async Task CannonFire(MeshInstance3D core, int side, int n)
    {
        var from = core.GlobalPosition; var to = new Vector3(from.X * 0.4f, 0.3f, side == 0 ? -4.4f : 4.4f);
        Cue("cannon_fire");
        core.Visible = true;
        core.CreateTween().TweenProperty(core, "scale", Vector3.One * 1.5f, 0.45).SetTrans(Tween.TransitionType.Quad).SetEase(Tween.EaseType.In);
        await Wait(0.45);
        var fade = core.CreateTween().SetParallel();   // the light stays at the muzzle and fades with the beam
        fade.TweenProperty(core, "scale", Vector3.One * 0.6f, 1.0).SetTrans(Tween.TransitionType.Quad).SetEase(Tween.EaseType.In);
        fade.TweenProperty(core.MaterialOverride, "albedo_color:a", 0f, 0.4).SetDelay(0.6);
        fade.Chain().TweenCallback(Callable.From(core.QueueFree));
        Beam(from, to, 0.8f + 0.4f * Math.Clamp(n, 1, 5), 1.1, CannonBlue, soft: true);
        Flash(to, CannonBlue, 5);
        var hit = new MeshInstance3D { Mesh = new QuadMesh { Size = Vector2.One * 5f }, Position = to, MaterialOverride = Additive(CannonGlow, CannonBlue, billboard: true), CastShadow = GeometryInstance3D.ShadowCastingSetting.Off };
        world.AddChild(hit);
        var ht = hit.CreateTween();
        ht.TweenProperty(hit.MaterialOverride, "albedo_color:a", 0f, 1.1).SetTrans(Tween.TransitionType.Quad).SetEase(Tween.EaseType.In);
        ht.TweenCallback(Callable.From(hit.QueueFree));
        await Wait(0.2);
        Decal("md/spikering", CannonBlue, DirectPoint(side), new Vector2(4.5f, 4.5f), 0.2f, 1.2f, 0.7);
    }

    /// The light goes out with its card, or when the shot came to nothing (negated, no damage taken).
    void CannonSync(Step s)
    {
        foreach (var uid in cannons.Keys.ToList())
            if (cannonsPaid.Contains(uid) ? s.Ev is { Kind: EvKind.Resolved or EvKind.Negated, Card: { } c } && c.Uid == uid : s.Cards[uid].Counter == 0) CannonGone(uid);
    }

    void CannonGone(int uid)
    {
        cannonsPaid.Remove(uid);
        if (!cannons.Remove(uid, out var core) || !IsInstanceValid(core)) return;
        var tw = core.CreateTween();
        tw.TweenProperty(core, "scale", Vector3.One * 0.05f, 0.35).SetTrans(Tween.TransitionType.Quad).SetEase(Tween.EaseType.In);
        tw.TweenCallback(Callable.From(core.QueueFree));
    }

    // ---------------------------------------------------------------- Convulsion of Nature

    bool deckTurns;   // Sync turned a Deck over in this step

    /// Both Decks turn over card by card as they lift (the user's pick 2026-12-23: the first sample, over a rigid block and a ribbon).
    void TurnInDeck(View v, St s) => Move(v, s, (s.Up ? s.Index : v.S.Index) * Math.Min(0.02f, 0.4f / Math.Max(s.Count, 1)), 0.75f, 1.1f);

    void DecksTurnFx()
    {
        Cue("zone_close");
        After(1.1, () => { Sfx("SE_CARD_MOVE_03"); for (int side = 0; side < 2; side++) ZoneLight(Grid3(new St(Loc.Deck, 0, 1, true, false, side, 0, 0)), FxGreen); if (hovered >= 0 && views[hovered].S.Loc == Loc.Deck) hovered = -1; });   // under the pointer already: read it now
    }
}
