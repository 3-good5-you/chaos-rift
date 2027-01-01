using Godot;
using PoC.Engine;

namespace PoC.Game.UI;

/// Results after a duel (Chaos Rift, 2026-11-09, Victory Lab picks): you in the light (headline, numbers, the reward
/// cards dealt and flipped; click one to see it), the rival in the dark (sad when you win, happy when you lose).
/// Any duel against a rival = their own place (Results.Place.cs), a tournament round = the stadium (Results.Tour.cs), a
/// gauntlet floor = the tower (Results.Tower.cs), a challenge = its place on the map (Results.Map.cs). The road's cards are behind SEE YOUR PRIZE. Records the duel (streak, Joey's ladder),
/// keeps the match score and grants the rewards into Session.Profile.
/// Screenshot args fake the incoming duel: `--case=win|loss|draw|match1|matchwin|matchloss --rival=N`.
public partial class Results : RiftMenu
{
    sealed record Reward(CardData Card, bool New);

    RivalPanels.Rival rival = null!;
    int outcome, scoreYou, scoreThem, prize = 1;   // prize = cards a win gives at this difficulty (Rewards.For)
    bool match, matchOver;
    readonly List<Reward> cards = new();
    readonly List<CardData> offer = new();   // Pack Duel: the cards to choose your prize from (empty once chosen)
    readonly List<Control> buttons = new();
    readonly List<string> targets = new();
    AudioStreamPlayer? sfx;
    double done;   // when the champion's prizes are all open (its buttons, SAVE REPLAY and achievement pop-ups wait for it)
    protected override double PopupAt => Math.Max(0.6, done);
    const float RevealStart = 1.6f, RevealStep = 0.75f;

    bool Won => outcome == 1;
    bool MatchOn => match && !matchOver;
    float RevealEnd => RevealStart + Math.Max(1, cards.Count) * RevealStep + 0.4f;
    protected override string? MusicPath => null;
    protected override int ItemCount => buttons.Count;

    /// The headline's size: Arabic letters stand and hang so far that at full size they lie on the line below.
    static int Big(int size) => Lang.Code == "ar" ? size * 7 / 10 : size;
    string Headline => Session.Puzzle != null ? (Won ? "SOLVED" : "NOT SOLVED") : match && matchOver ? (Won ? "MATCH WON" : "MATCH LOST") : outcome switch { 1 => "VICTORY", 0 => "DEFEAT", _ => "DRAW" };

    /// Screenshot/demo: stand in for the duel that just ended.
    static void Demo()
    {
        if (Session.Picks.Length == 0) Session.RollPicks();   // started on its own (screenshots)
        foreach (var a in OS.GetCmdlineUserArgs())
        {
            if (a.StartsWith("--rival=")) Session.Selected = int.Parse(a[8..]);
            if (a == "--tour") Session.Tour ??= new Tournament(new Rng(7));   // screenshots: a tournament round's results
            if (!a.StartsWith("--case=")) continue;
            var c = a[7..];
            if (Session.Selected < 0) Session.Selected = 1;
            // the special screens: a tournament down to its final, a gauntlet at its last rival, an unsolved challenge
            if (c == "champion") { var t = Session.Tour = new Tournament(new Rng(7)); for (int r = 0; r < 2; r++) { t.PlayOthers(); t.Record(true); } }
            if (c == "gauntlet") { Session.Mode = GameMode.Gauntlet; Session.Run = Gauntlet.Climb(Tournament.Roster, new Rng(3)); for (int i = 0; i < 15; i++) Session.Run.Record(true, 8000 - 400 * i); Session.LastLp = 1250; }
            if (c is "floorwon" or "floorlost") { Session.Mode = GameMode.Gauntlet; Session.Run = Gauntlet.Climb(Tournament.Roster, new Rng(3)); int f = int.TryParse(global::PoC.Game.UI.Demo.Arg("floor", "6"), out var fl) ? fl : 6; for (int i = 0; i < f; i++) Session.Run.Record(true, 8000 - 400 * i); Session.LastLp = 4100; Session.Selected = Array.FindIndex(Session.Roster, r => r.File == Session.Run.Current!.Rival); }
            if (c is "pack" or "packmatch") { Session.Mode = GameMode.Pack; var (pm, px) = Db.Deck(DeckRules.Starters[1].Key); Session.ModeDeck = new Deck("Pack Deck", pm, px); }   // a won Pack Duel: CHOOSE YOUR PRIZE
            if (c.StartsWith("puzzle"))
            {
                int stop = int.TryParse(global::PoC.Game.UI.Demo.Arg("stop", "6"), out var st) ? Math.Clamp(st, 0, Puzzles.All.Length - 1) : 6;
                Session.Mode = GameMode.Challenges; Session.Puzzle = Puzzles.All[stop];
                Session.Selected = Array.FindIndex(Session.Roster, r => r.File == ChallengeSelect.RivalOf(Session.Puzzle).File);
                Session.Profile.Solved.Remove(Session.Puzzle.Id);
                if (OS.GetCmdlineUserArgs().Contains("--unlockall")) Session.Profile.Solved.Clear();   // the test save only
                foreach (var z in Puzzles.All.Take(stop + (c == "puzzleagain" ? 1 : 0))) Session.Profile.Solved.Add(z.Id);
            }
            Session.Match = c.StartsWith("match") || c == "packmatch";
            (Session.MatchWins, Session.MatchLosses) = c switch { "matchwin" or "packmatch" => (1, 1), "matchloss" => (0, 1), _ => (0, 0) };

            if (Session.Selected < 0) Session.Selected = 0;
            Session.FinishDuel(c is "loss" or "matchloss" or "floorlost" or "puzzlelost" ? 1 : c == "draw" ? -1 : 0, "LP reached 0");
        }
        if (Session.Selected < 0) Session.Selected = 0;
        if (Session.LastDuel == null) Session.FinishDuel(0, "LP reached 0");
    }

    /// The duel was recorded when it ended (Session.FinishDuel); here: the outcome and the rewards.
    void Apply()
    {
        Demo();
        rival = Session.Rival;
        var d = Session.LastDuel!;
        Session.LastDuel = null;
        outcome = d.Winner switch { 0 => 1, 1 => 0, _ => 2 };
        var p = Session.Profile;
        match = Session.Match;
        if (match)
        {
            matchOver = Session.MatchOver;
            (scoreYou, scoreThem) = (Session.MatchWins, Session.MatchLosses);
        }
        if (Session.Tour is { } tour)
        {
            // The other matches of this round are played, the bracket moves on; when your tournament is over the
            // prize for your finishing place is paid once (Tournament.Ladder).
            var foe = tour.Foe;
            tour.PlayOthers(); tour.Record(Won);   // a draw knocks you out
            p.Tour = tour.Foe != null ? tour : null;   // over: the next TOURNAMENT is a new one
            if (tour.NoPrize) { p.Tour = tour.Same(); Session.Notice = Session.GaveUpFirst; }
            else if (tour.Place is int place && foe != null)
            {
                var (dp, n, fresh) = Tournament.Ladder[place];
                prize = n;
                p.Dp += dp; Session.LastDp = dp;
                if (n > 0) foreach (var (card, isNew) in Rewards.Roll(p, "tournament", Tournament.PrizePool(foe), n, false, Session.Rng, fresh)) cards.Add(new Reward(card, isNew));
                if (place == 0)
                {
                    Achievements.Bump(p, "champion");
                    // the finalist's ace card
                    var ace = CardDb.Shared.Named(foe.Card);
                    bool isNew = p.Count(ace.Idx) == 0;
                    p.Owned[ace.Idx] = Math.Min(255, p.Count(ace.Idx) + 1);
                    if (isNew) p.Fresh.Add(ace.Idx);
                    cards.Add(new Reward(ace, isNew));
                }
            }
        }
        else if (Session.Run is { } run)
        {
            if (!Session.RunRecorded) run.Record(Won, Session.LastLp);   // recorded already when the duel ended (GauntletResult)
            Session.RunRecorded = false;
            if (run.Cleared) Achievements.Bump(p, "gauntlet");
            if (run.Over)
            {
                if (p.Gauntlet == run) p.Gauntlet = null;   // done: the next GAUNTLET starts a new run
                // the run pays once, when it ends: the prize of the highest floor beaten (Gauntlet.Floors)
                var (dp, n) = run.Prize;
                prize = n; p.Dp += dp; Session.LastDp += dp;
                foreach (var (card, isNew) in Rewards.Roll(p, "tournament", Rewards.Pool("expansion"), n, false, Session.Rng, (n + 1) / 2)) cards.Add(new Reward(card, isNew));
            }
        }
        else if (Session.Puzzle != null) { prize = 0; }   // DP only (Session.FinishDuel), first solve
        else if (Session.Mode == GameMode.Legend)
        {
            if (Won)
            {
                var (dp, n, fresh) = Modes.LegendPrize;
                prize = n; p.Dp += dp; Session.LastDp += dp;
                foreach (var (card, isNew) in Rewards.Roll(p, rival.File, n, false, Session.Rng, fresh)) cards.Add(new Reward(card, isNew));
            }
        }
        else if (Session.Mode == GameMode.Pack && Session.ModeDeck is { } pd)
        {
            // PLAN_PACK_DUEL.md: a won duel shows 3 cards of your drafted deck, keep 1; a won best of 3 shows 6, keep 2.
            // Cards you don't own come first.
            prize = match ? 2 : 1;
            if (Won && !MatchOn)
            {
                var pool = (Session.Draft?.Cards(0) ?? pd.Main.Concat(pd.Extra)).DistinctBy(i => CardDb.Shared.Get(i).Name).ToList();
                Session.Rng.Shuffle(pool);
                offer.AddRange(pool.OrderBy(i => p.Count(i) > 0).Take(match ? 6 : 3).Select(CardDb.Shared.Get));
            }
        }
        else
        {
            (prize, int mustBeNew) = Rewards.For(Session.Pick.Level, match);
            int count = match ? (matchOver && Won ? prize : 0) : (Won ? prize : 0);
            if (count > 0)
                foreach (var (card, isNew) in Rewards.Roll(p, rival.File, count, match, Session.Rng, mustBeNew)) cards.Add(new Reward(card, isNew));
        }
        Session.Save();
        // A finished duel or match: the next opponent pick and difficulty follow the new streak / level.
        if (!MatchOn) Session.RollPicks();
    }

    protected override void Build()
    {
        Apply();
        if (!Shooting)
        {
            AddChild(new AudioStreamPlayer { Stream = GD.Load<AudioStream>(Won ? "res://assets/audio/m_win.wav" : "res://assets/audio/m_lose.wav"), VolumeDb = -10, Autoplay = true, Bus = "Music" });
            sfx = new AudioStreamPlayer { VolumeDb = -4, Bus = "Sound" };
            AddChild(sfx);
        }
        // The special moments (Victory Lab picks, 2026-11-09); everything else is the split results.
        if (Session.Tour is { } t) { TourResult(t); return; }   // Results.Tour.cs
        if (Session.Run is { } run) { TowerResult(run); return; }   // Results.Tower.cs
        if (Session.Puzzle is { } z)
        {
            MapResult(z);   // Results.Map.cs
            if (Milestone(z)) { Burst(0.9); Confetti(1.0); }
            return;
        }
        PlaceResult();   // Results.Place.cs
    }

    /// One prize card: rises face down at `rise`, turns over at `cue` (a new one with the NEW reveal, NewMark);
    /// click it to see it large. Returns when the next card may turn.
    double Reveal(Control host, Reward rw, Vector2 at, float h, double rise, double cue)
    {
        // 2.5.1 report (laptop): each flip / preview decoded the HD scan on the main thread; start it now, off the main
        // thread, so it is cached by the time the card turns over.
        CardArt.LargeAsync(rw.Card, _ => { });
        var card = Card(host, rw.Card, at + new Vector2(0, H), h, 0.3f, 0.9f, large: TouchInput.Phone);
        var face = card.GetChildren().OfType<TextureRect>().Last();
        face.Texture = Cosmetics.Back(P.Back, 512);
        var tw = CreateTween().SetParallel();
        tw.TweenProperty(card, "position:y", at.Y - h / 2, 0.55).SetDelay(rise).SetTrans(Tween.TransitionType.Expo).SetEase(Tween.EaseType.Out);
        tw.TweenProperty(card, "rotation", 0f, 0.55).SetDelay(rise).SetTrans(Tween.TransitionType.Back).SetEase(Tween.EaseType.Out);
        Click(card, () => Preview(rw.Card));
        var flip = CreateTween();
        turning?.Add(tw); turning?.Add(flip);
        flip.TweenInterval(cue);
        if (rw.New) { flip.TweenCallback(Callable.From(() => NewMark.Reveal(card, face, CardArt.Large(rw.Card)))); return cue + 0.9; }
        flip.TweenProperty(card, "scale:x", 0f, 0.1);
        flip.TweenCallback(Callable.From(() => { face.Texture = CardArt.Large(rw.Card); Sfx("card_open"); }));
        flip.TweenProperty(card, "scale:x", 1f, 0.12);
        return cue + 0.3;
    }

    // ---------------------------------------------------------------- a challenge's words

    /// Under the headline: which challenge it was.
    string ChallengeSub(Puzzles.Puzzle z) => $"{Array.IndexOf(Puzzles.All, z) + 1:00}  ·  {Lang.Tr(z.Name)}";

    /// Where a card prize would be: how far its rival's stretch is, or what this solve finished.
    string ChallengeLine(Puzzles.Puzzle z)
    {
        int c = Puzzles.Stretch(Array.IndexOf(Puzzles.All, z));
        var all = Puzzles.InStretch(c);
        string who = ChallengeSelect.RivalOf(z).Name.ToUpperInvariant();
        int done = all.Count(i => P.Solved.Contains(Puzzles.All[i].Id));
        if (Milestone(z)) return Puzzles.Next(z, P.Solved) == null ? "EVERY CHALLENGE SOLVED" : Lang.F("{0} DEFEATED", who);
        return Lang.F("{0}  ·  {1} OF {2} SOLVED", who, done, all.Length);
    }

    /// This first solve finished its stretch.
    bool Milestone(Puzzles.Puzzle z) => Won && Session.LastDp > 0
        && Puzzles.InStretch(Puzzles.Stretch(Array.IndexOf(Puzzles.All, z))).All(i => P.Solved.Contains(Puzzles.All[i].Id));

    // ---------------------------------------------------------------- shared pieces

    (string Label, string Target)[] Items => MatchOn
        ? new[] { ("NEXT DUEL", "res://ui/field/DuelField.tscn") }
        : Session.Tour != null ? new[] { ("MAIN MENU", "res://ui/MainMenu.tscn"), ("BRACKET", "res://ui/Tournament.tscn") }
        : Session.Puzzle is { } z ? (!Won ? new[] { ("CHALLENGES", "res://ui/ChallengeSelect.tscn"), ("TRY AGAIN", "res://ui/field/DuelField.tscn") }
            : Puzzles.Next(z, P.Solved) != null ? new[] { ("CHALLENGES", "res://ui/ChallengeSelect.tscn"), ("NEXT CHALLENGE", "res://ui/field/DuelField.tscn") }
            : new[] { ("CHALLENGES", "res://ui/ChallengeSelect.tscn") })
        : Session.Run is { } run ? new[] { ("MAIN MENU", "res://ui/MainMenu.tscn"), (run.Over ? "NEW CLIMB" : "NEXT FLOOR", "res://ui/Gauntlet.tscn") }
        : Session.Draft != null ? new[] { ("MAIN MENU", "res://ui/MainMenu.tscn"), ("MODES", "res://ui/DuelModes.tscn"), ("REMATCH", "res://ui/PackDraft.tscn") }
        : Session.Mode == GameMode.RivalDecks ? new[] { ("MAIN MENU", "res://ui/MainMenu.tscn"), ("MODES", "res://ui/DuelModes.tscn"), ("CONTINUE", "res://ui/RivalDecks.tscn") }
        : Session.Mode != GameMode.Regular ? new[] { ("MAIN MENU", "res://ui/MainMenu.tscn"), ("MODES", "res://ui/DuelModes.tscn") }
        : new[] { ("MAIN MENU", "res://ui/MainMenu.tscn"), ("CONTINUE", "res://ui/RivalSelect.tscn") };

    /// Pack Duel prize: pick `prize` of the offered cards from your drafted deck; KEEP adds them and deals them here. It stands in
    /// the draft's observatory, over this screen, which is hidden meanwhile: the cards by day, the touched one by night.
    void ChooseOffer(Control button)
    {
        bool ph = TouchInput.Phone;
        var under = GetChildren().OfType<CanvasItem>().Where(c => c.Visible && c.ZIndex < 20).ToList();   // an achievement's pop-up stays
        foreach (var c in under) c.Visible = false;
        var (top, bottom) = (Top, Bottom);
        (Top, Bottom) = ObservatoryRift;   // this screen's own rift comes back with it
        var layer = new Control { Size = new Vector2(W, H), MouseFilter = MouseFilterEnum.Stop, ZIndex = 14 };
        AddChild(layer);
        Observatory(layer);
        var night = new Control { Size = new Vector2(W, H), MouseFilter = MouseFilterEnum.Ignore };
        var page = new Control { Size = new Vector2(W, H), MouseFilter = MouseFilterEnum.Ignore };
        layer.AddChild(night); layer.AddChild(page);
        night.SetMeta("dark", true);
        int need = Math.Min(prize, offer.Count);
        var picked = new List<CardData>();
        CardData shown = offer[0];
        void Draw()
        {
            foreach (var c in page.GetChildren()) { page.RemoveChild(c); c.QueueFree(); }
            float x0 = ph ? M + 4 : 84 * Sx, x1 = ph ? CrackX(H) - 36 : CrackX(LedgeY) - 70 * Sx;
            if (ph) Edged(Exact(page, "CHOOSE YOUR PRIZE", Title, 36, Ink, new Rect2(x0, 34, (x1 - x0) * 0.56f, 56), HorizontalAlignment.Left), Sheet);
            else { Edged(Put(page, "CHOOSE YOUR PRIZE", Title, 40, Ink, new Vector2(80, 58)), Sheet); Hair(page, new Vector2(82, 108), 140, GoldC); }
            string keep = Lang.F("KEEP {0} OF {1}", need, offer.Count);
            float y0;
            if (ph)
            {
                var side = new Rect2(x0 + (x1 - x0) * 0.58f, 26, (x1 - x0) * 0.42f, 36);
                Edged(Exact(page, keep, Title, 21, Bark, side, HorizontalAlignment.Right), Sheet);
                Edged(Exact(page, "FROM YOUR DRAFTED DECK", Title, 21, GoldDeep, side with { Position = side.Position + new Vector2(0, 36) }, HorizontalAlignment.Right), Sheet);
                y0 = 114;
            }
            else y0 = Prompts(page, keep, "FROM YOUR DRAFTED DECK", x0, x1, "");
            float tag = ph ? 30 : 28, foot = (ph ? H - 14 : LedgeY - 10) - tag;
            var at = Places(new Rect2(x0, y0, x1 - x0, foot - y0), offer.Count, 3, ph ? 26 : 34 * Sx, tag + 14);
            for (int i = 0; i < offer.Count; i++)
            {
                var c = offer[i];
                bool on = picked.Contains(c);
                var r = on ? new Rect2(at[i].Position - new Vector2(0, 5), at[i].Size) : at[i];
                var card = Card(page, c, r.GetCenter(), r.Size.Y, 0, 0.5f, large: ph);
                if (!on && picked.Count == need) card.Modulate = Passed;
                if (on) Chosen(page, r, card);
                if (Session.Profile.Count(c.Idx) == 0)
                {
                    float tw = Math.Min(r.Size.X, ph ? 150 : 160);
                    var t = new Rect2(r.GetCenter().X - tw / 2, r.End.Y + (on ? 3 : -2), tw, tag);
                    Plate(page, t, Box(new Color(0.08f, 0.063f, 0.12f), new Color(0.88f, 0.71f, 0.32f), 1.5f, 99));
                    Exact(page, "NOT OWNED", Title, 15, GoldLight, t.GrowIndividual(-8, 0, -8, 0));
                }
                var hit = new Control { Position = at[i].Position, Size = at[i].Size };
                page.AddChild(hit);
                Click(hit, () =>
                {
                    if (!picked.Remove(c)) { if (picked.Count >= need) picked.RemoveAt(0); picked.Add(c); }
                    UiSound(false);
                    ShowCard(night, shown = c);
                    Draw();
                }, ph ? null : hv => { if (hv && shown != c) ShowCard(night, shown = c); });
            }
            NightButtons(page, null, $"{Lang.Tr("KEEP")}  {Ltr($"{picked.Count}/{need}")}", Keep);
        }
        if (OS.GetCmdlineUserArgs().Contains("--chooseprize")) picked.Add(offer[0]);   // dev: one already picked
        ShowCard(night, shown);
        Draw();

        void Keep()
        {
            if (picked.Count != need) { Flash(Lang.F("Keep {0} cards", need)); return; }
            Grant(picked);
            layer.QueueFree();
            (Top, Bottom) = (top, bottom);
            foreach (var c in under) if (IsInstanceValid(c)) c.Visible = true;
            button.Visible = false;
            PDeal(0);
        }
    }

    void Grant(IEnumerable<CardData> keep)
    {
        var p = Session.Profile;
        foreach (var c in keep)
        {
            bool isNew = p.Count(c.Idx) == 0;
            p.Owned[c.Idx] = Math.Min(255, p.Count(c.Idx) + 1);
            if (isNew) p.Fresh.Add(c.Idx);
            cards.Add(new Reward(c, isNew));
        }
        offer.Clear();
        Session.Save();
    }

    /// The reward cards dealt over the screen; click one to see it large.
    /// `n` cards dealt face down along a row, then flipped one by one (cards beyond the rewards stay dim backs);
    /// the new ones get the NEW reveal (NewMark); click a card to see it large.
    void Deal(Control host, int n, Vector2 centre, float h, float gap, double start)
    {
        float w = h * 0.686f, row = n * (w + gap) - gap;
        double cue = start + 0.8;
        for (int i = 0; i < n; i++)
        {
            var at = new Vector2(centre.X - row / 2 + i * (w + gap) + w / 2, centre.Y);
            if (i < cards.Count) { cue = Reveal(host, cards[i], at, h, start + i * 0.12, cue); continue; }
            var card = Card(host, CardDb.Shared.ByIdx.Values.First(), at + new Vector2(0, H), h, 0.3f, 0.9f);   // any card: only its back shows (idx 0 is gone: a match's first win crashed here)

            card.GetChildren().OfType<TextureRect>().Last().Texture = Cosmetics.Back(P.Back, 512);
            card.Modulate = new Color(0.35f, 0.35f, 0.4f);
            var tw = CreateTween().SetParallel();
            tw.TweenProperty(card, "position:y", at.Y - h / 2, 0.55).SetDelay(start + i * 0.12).SetTrans(Tween.TransitionType.Expo).SetEase(Tween.EaseType.Out);
            tw.TweenProperty(card, "rotation", 0f, 0.55).SetDelay(start + i * 0.12).SetTrans(Tween.TransitionType.Back).SetEase(Tween.EaseType.Out);
        }
    }

    void Preview(CardData d)
    {
        var layer = new Control { Size = new Vector2(W, H), MouseFilter = MouseFilterEnum.Stop, ZIndex = 30 };
        AddChild(layer);
        layer.AddChild(new ColorRect { Size = new Vector2(W, H), Color = new Color(0, 0, 0, 0.75f), MouseFilter = MouseFilterEnum.Ignore });
        Card(layer, d, new Vector2(W / 2, H / 2), H * (TouchInput.Phone ? 0.9f : 0.82f), 0, 1.2f, true);
        layer.GuiInput += e => { if (e is InputEventMouseButton { Pressed: true }) layer.QueueFree(); };

    }

    void Standing(RivalPanels.Rival r, string mood, float h, Vector2 foot, double delay)
    {
        var t = RivalPanels.Portrait(r, mood);
        float w = Math.Min(h * t.GetWidth() / t.GetHeight(), W * 0.4f);
        h = w * t.GetHeight() / t.GetWidth();
        Appear(Pic(this, t, foot - new Vector2(w / 2, h), new Vector2(w, h)), delay, new Vector2(200, 0));
    }

    static Shader? faceShader;
    /// A rival's face in a gold circle (cut from the standing portrait), or your framed picture.
    Control Face(RivalPanels.Rival? r, float d)
    {
        if (r == null) return Cosmetics.Framed(Avatar, P.Frame, d);
        var root = new Control { Size = new Vector2(d, d), MouseFilter = MouseFilterEnum.Ignore };
        Texture2D t = RivalPanels.HasPortrait(r) ? RivalPanels.Portrait(r) : RivalPanels.Art(r);
        var region = RivalPanels.Face(r);   // per-duelist face box
        root.AddChild(new ColorRect { Size = new Vector2(d, d), Color = GoldC, Material = Kit.RoundedMat(1, 0.5f), MouseFilter = MouseFilterEnum.Ignore });
        var pic = Pic(root, t, new Vector2(5, 5), new Vector2(d - 10, d - 10));
        var m = new ShaderMaterial { Shader = faceShader ??= new Shader { Code = @"shader_type canvas_item;
uniform vec4 region;
void fragment() { float m = 1.0 - smoothstep(0.49, 0.5, length(UV - 0.5)); vec4 c = texture(TEXTURE, region.xy + UV * region.zw); COLOR = vec4(c.rgb, c.a * m); }" } };
        m.SetShaderParameter("region", region);
        pic.Material = m;
        return root;
    }

    void Confetti(double start, int n = 70)
    {
        var rng = new RandomNumberGenerator { Seed = 5 };
        for (int i = 0; i < n; i++)
        {
            var p = Pip(this, new Vector2(rng.RandfRange(0, W), -40), rng.RandfRange(8, 20));
            p.Modulate = new Color(1, 1, 1, rng.RandfRange(0.5f, 1f));
            float x = p.Position.X + rng.RandfRange(-120, 120), dur = rng.RandfRange(2.5f, 4.5f);
            var tw = CreateTween().SetParallel();
            double d = start + rng.RandfRange(0, 1.6f);
            tw.TweenProperty(p, "position", new Vector2(x, H + 40), dur).SetDelay(d);
            tw.TweenProperty(p, "rotation", p.Rotation + rng.RandfRange(-6, 6), dur).SetDelay(d);
        }
    }

    void Appear(Control c, double delay, Vector2? from = null)
    {
        c.Modulate = new Color(1, 1, 1, 0);
        var tw = CreateTween().SetParallel();
        tw.TweenProperty(c, "modulate:a", 1f, 0.4).SetDelay(delay);
        turning?.Add(tw);
        if (from is { } f) { var home = c.Position; c.Position += f; tw.TweenProperty(c, "position", home, 0.6).SetDelay(delay).SetTrans(Tween.TransitionType.Expo).SetEase(Tween.EaseType.Out); }
    }

    void Burst(double delay) => GetTree().CreateTimer(delay).Timeout += () =>
        CreateTween().TweenMethod(Callable.From<float>(v => bg.P("burst", v)), 1f, 0f, 1.4).SetTrans(Tween.TransitionType.Cubic).SetEase(Tween.EaseType.Out);

    void Sfx(string name)
    {
        if (sfx == null) return;
        sfx.Stream = GD.Load<AudioStream>($"res://assets/audio/se/{name}.wav");
        sfx.Play();
    }

    protected override void OnFocus(int old, int now) { }

    protected override void OnChoose(int i)
    {
        if (i < 0 || i >= targets.Count) return;
        if (offer.Count > 0) Grant(offer.Take(prize).ToList());   // left without choosing: the first ones (not owned first)
        if (MatchOn && outcome != 2) Session.YouFirst = outcome == 0; // the loser of a match duel goes first
        string to = targets[i];
        if (Won && Session.Puzzle is { } z && to.EndsWith("DuelField.tscn")) ChallengeSelect.Ready(ChallengeSelect.NextOpen(z, P.Solved)!);   // NEXT CHALLENGE
        GetTree().CreateTimer(0.2).Timeout += () => Transition.Go(this, to);
    }
}
