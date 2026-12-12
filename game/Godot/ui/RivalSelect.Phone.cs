using Godot;
using PoC.Engine;

namespace PoC.Game.UI;

/// Rival select, phone and PC (PLAN_ANDROID_SCREENS §3.4, round 1, one layout; the PC uses it too since 2.6). One screen for every mode that picks a
/// rival (REGULAR, LEGEND, CHAOS DUEL, PACK DUEL, LIMITED DUEL): only the mode name, its line and its reward change.
/// Light side: back button + the mode's name; the rivals as the PC's head-and-shoulders cards (name + difficulty) in one
/// swipe grid, DUEL MONSTERS then GX. A tap picks a rival (gold ring) and shows them on the dark side; tapping the
/// picked one again, or NEXT, goes to setup. Dark side: bust, mode, name, difficulty, run; the mode's line, the climb
/// to the next level, the reward; NEXT. RANDOM (2.6) leads the grid: NEXT rolls the portrait through the rivals and
/// lands on the one chosen, played at your average level. Dev: `--pick=N` (roster index) or `--pick=random`,
/// `--roll=S` (press NEXT on RANDOM after S seconds).
public partial class RivalSelect
{
	Control page = null!;
	readonly List<Action> redraw = new();
	const int Rnd = -1;      // the RANDOM card's index in the grid (2.6)
	bool rnd;                // RANDOM is the picked card
	List<int> pool = new();  // the rivals RANDOM can land on (this mode's list)

	OpponentPick PickOf(int i) => Session.Mode == GameMode.Legend ? Modes.Legend(Session.Roster[i].File) : Session.Picks[i];

	void PhoneBuild()
	{
		if (Enum.TryParse<GameMode>(Demo.Arg("mode"), true, out var gm0)) Session.Mode = gm0;
		var all = Enumerable.Range(0, Session.Roster.Length).Where(i => Session.Mode != GameMode.Legend || Modes.HasLegend(Session.Roster[i].File)).ToList();
		if (int.TryParse(Demo.Arg("pick"), out var pk)) Session.Selected = pk;
		if (!all.Contains(Session.Selected)) Session.Selected = all.FirstOrDefault();
		pool = all;
		if (Demo.Arg("pick") == "random") rnd = true;   // dev: RANDOM picked
		Rift(0.6f, 0.55f);
		var mode = Modes.All.FirstOrDefault(m => m.Mode == Session.Mode) ?? Modes.All[0];
		BackChip(this, new Vector2(M, 24), mode.Name, true);
		float lw = 0.55f * W - M - 30;
		page = new Control { Size = new Vector2(W, H), MouseFilter = MouseFilterEnum.Ignore };
		page.SetMeta("dark", true);
		AddChild(page);
		Grid(all, lw);
		Show(rnd ? Rnd : Session.Selected);
		if (Demo.Arg("roll") != "") GetTree().CreateTimer(double.Parse(Demo.Arg("roll"), System.Globalization.CultureInfo.InvariantCulture)).Timeout += Roll;   // dev: press NEXT on RANDOM after N s
	}

	void Show(int i)
	{
		rnd = i == Rnd;
		if (!rnd) Session.Selected = i;
		foreach (var c in page.GetChildren()) c.QueueFree();
		foreach (var f in redraw) f();
		if (rnd) RandomDetail(page); else Detail(page, i);
	}

	/// The PC's rival cards: bust, a dark plate with the name and the difficulty in its colour. Swipe for more.
	void Grid(List<int> all, float lw)
	{
		const float gx = 16, gy = 16;
		int cols = Math.Max(3, (int)((lw + gx) / 160));
		float iw = lw - 12, cw = (iw - (cols - 1) * gx) / cols, ch = cw * 1.35f;   // 6 u inside the scroll: the gold ring isn't clipped
		var content = TouchScroll(this, new Rect2(M, 120, lw, H - 120), out var scroll);
		float y = 6, selY = 0;
		var dm = all.Where(i => DmEra.Contains(Session.Roster[i].File)).ToList();
		var gx_ = all.Where(i => !DmEra.Contains(Session.Roster[i].File)).ToList();
		// PC (user 2026-12-11): one grid, Duel Monsters then GX, no era headings: a row shorter, no lone card on a row
		// RANDOM leads the grid (2.6, user 2026-12-11; phone too)
		var groups = TouchInput.Phone ? new[] { ("DUEL MONSTERS", dm.Prepend(Rnd).ToList()), ("GX", gx_) } : new[] { ("", dm.Concat(gx_).Prepend(Rnd).ToList()) };
		foreach (var (era, idx) in groups)
		{
			if (idx.Count == 0) continue;
			if (era != "") { Put(content, era, Title, 16, Graphite, new Vector2(6, y)); y += 34; }
			for (int k = 0; k < idx.Count; k++)
			{
				int i = idx[k];
				var root = new Control { Position = new Vector2(6 + k % cols * (cw + gx), y + k / cols * (ch + gy)), Size = new Vector2(cw, ch) };
				content.AddChild(root);
				if (i == Rnd) { RandomCard(root, cw, ch); continue; }
				var r = Session.Roster[i];
				var pick = PickOf(i);
				if (i == Session.Selected) selY = root.Position.Y;
				Pic(root, RivalPanels.Bust(r), Vector2.Zero, root.Size).Material = Kit.RoundedMat(cw / ch, 0.05f);
				Plate(root, new Rect2(0, ch - 62, cw, 62), new StyleBoxFlat { BgColor = new Color(0.04f, 0.04f, 0.05f, 0.82f), CornerRadiusBottomLeft = (int)(cw * 0.05f), CornerRadiusBottomRight = (int)(cw * 0.05f), AntiAliasing = true });
				Fit(root, r.Name.ToUpperInvariant(), Title, 18, 15, Silver, new Rect2(6, ch - 60, cw - 12, 30));
				Mid(root, pick.Tier, Title, 15, Session.TierColor(pick.Level), new Rect2(0, ch - 30, cw, 24));
				var ring = Plate(root, new Rect2(-4, -4, cw + 8, ch + 8), Box(new Color(0, 0, 0, 0), GoldC, 4, (int)(cw * 0.06f)));
				redraw.Add(() => ring.Visible = i == Session.Selected && !rnd);
				Click(root, () => { if (leaving) return; if (i == Session.Selected && !rnd) OnChoose(i); else { UiSound(false); Show(i); } });
			}
			y += (idx.Count + cols - 1) / cols * (ch + gy) + 18;
		}
		content.CustomMinimumSize = new Vector2(lw, y + 20);
		// the picked rival in view (a GX rival picked last time is further down)
		Callable.From(() => { if (IsInstanceValid(scroll)) scroll.ScrollVertical = (int)Math.Max(0, selY - 40); }).CallDeferred();
	}

	/// The picked rival: bust; the mode, name, difficulty and run beside it; then the mode's line, the climb to the
	/// next level (not in LEGEND: that is always full strength) and the reward; NEXT at the bottom.
	void Detail(Control host, int i)
	{
		var r = Session.Roster[i];
		var pick = PickOf(i);
		var mode = Modes.All.FirstOrDefault(m => m.Mode == Session.Mode) ?? Modes.All[0];
		bool pc = !TouchInput.Phone;   // PC (user 2026-12-11): the same panel with more room, so it isn't packed at the top
		float x0 = CrackX(H * 0.5f) + 60, w = W - M - x0, y = pc ? 80 : 40, k = pc ? 1.3f : 1f;
		float bh = pc ? 430 : w < 520 ? 220 : 290, bw = bh / 1.35f;
		Pic(host, RivalPanels.Bust(r), new Vector2(x0, y), new Vector2(bw, bh)).Material = Kit.RoundedMat(bw / bh, 0.06f);
		float tx = x0 + bw + (pc ? 40 : 26), tw = W - M - tx;
		void Line(string t, Font f, int size, Color c, float dy, float h) => Fit(host, t, f, size, 15, c, new Rect2(tx, y + dy * k, tw, h)).HorizontalAlignment = HorizontalAlignment.Left;
		Line(mode.Name, Title, 18, GoldLight, 0, 30);
		Line(r.Name.ToUpperInvariant(), Title, pc ? 46 : 38, Silver, 34, pc ? 64 : 54);
		Line($"{Lang.Tr(pick.Tier)}  ·  {Lang.Tr("LEVEL")} {pick.Level}", Title, 20, Session.TierColor(pick.Level), 98, 32);
		var rec = P.Of(r.File);
		string run = rec.Streak == 0 ? Lang.Tr("NO DUELS YET") : Lang.F(rec.LastWon ? "{0} WINS IN A ROW" : "{0} LOSSES IN A ROW", rec.Streak);
		Line(run, Title, 16, Mist, 140, 28);
		// under the bust: the mode's line, the climb, the reward (a VBox: wrapped lines push the next one down)
		var col = new VBoxContainer { Position = new Vector2(x0, y + bh + (pc ? 56 : 22)), Size = new Vector2(w, 0), MouseFilter = MouseFilterEnum.Ignore };
		col.AddThemeConstantOverride("separation", pc ? 26 : 8);
		host.AddChild(col);
		Label Add(string t, Font f, int size, Color c)
		{
			var l = Put(col, t, f, size, c, Vector2.Zero);
			l.CustomMinimumSize = new Vector2(w, 0);
			l.AutowrapMode = TextServer.AutowrapMode.WordSmart;
			return l;
		}
		Add(mode.Line, Body, 20, Silver);
		if (Session.Mode != GameMode.Legend && Progression.HasLadder(r.File))
		{
			int lv = Math.Clamp(rec.Level, 1, 7);
			bool top = lv >= 7;
			float f = top ? 1 : Math.Clamp(rec.Points / (float)Progression.UpPoints[lv], 0, 1);
			var bar = new Control { CustomMinimumSize = new Vector2(w, 40), MouseFilter = MouseFilterEnum.Ignore };
			col.AddChild(bar);
			Put(bar, top ? "TOP LEVEL" : "NEXT LEVEL", Title, 15, Mist, new Vector2(0, 2));
			bar.Draw += () =>
			{
				var track = new Rect2(0, 30, w, 8);
				bar.DrawStyleBox(Box(Silver with { A = 0.15f }, default, 0, 4), track);
				if (f > 0) bar.DrawStyleBox(Box(GoldC, default, 0, 4), new Rect2(track.Position, new Vector2(Math.Max(8, w * f), 8)));
			};
		}
		string reward = Session.Mode == GameMode.Regular ? Lang.F("WIN: {0:N0} DP + CARDS", Shop.Earn(pick.Level, true)) : Lang.Tr(mode.Reward).ToUpperInvariant();
		Add(reward, Title, 18, GoldLight);
		PButton(host, new Rect2(x0, H - M - CH, w, CH), "NEXT", false, () => OnChoose(i), main: true);
	}

	// ---------------------------------------------------------------- RANDOM RIVAL (2.6, PC and phone)

	/// The level a random duel plays at: your average rival level, rounded up (LEGEND: always 7).
	int RandomLv => Session.Mode == GameMode.Legend ? 7 : Session.RandomLevel;

	/// RANDOM's picture (user pick 2026-12-11, over a die, a silhouette, rival strips and the card back): a gold "?" on
	/// ink inside a thin gold frame.
	Control Die(Control host, Vector2 at, Vector2 size)
	{
		var c = new Control { Position = at, Size = size, MouseFilter = MouseFilterEnum.Ignore };
		host.AddChild(c);
		int rad = (int)(size.X * 0.05f);
		Plate(c, new Rect2(Vector2.Zero, size), Box(new Color(0.06f, 0.06f, 0.075f), GoldC with { A = 0.35f }, 1.5f, rad));
		Plate(c, new Rect2(size * 0.08f, size * 0.84f), Box(new Color(0, 0, 0, 0), GoldC with { A = 0.5f }, 1.5f, rad));
		Mid(c, "?", Title, (int)(size.X * 0.55f), GoldC, new Rect2(0, -size.Y * 0.08f, size.X, size.Y * 0.8f)).AutoTranslate = false;
		return c;
	}

	/// The grid's RANDOM card: the die, RANDOM, and the tier it plays at.
	void RandomCard(Control root, float cw, float ch)
	{
		Die(root, Vector2.Zero, root.Size);
		Plate(root, new Rect2(0, ch - 62, cw, 62), new StyleBoxFlat { BgColor = new Color(0.04f, 0.04f, 0.05f, 0.82f), CornerRadiusBottomLeft = (int)(cw * 0.05f), CornerRadiusBottomRight = (int)(cw * 0.05f), AntiAliasing = true });
		Fit(root, "RANDOM", Title, 18, 15, Silver, new Rect2(6, ch - 60, cw - 12, 30));
		Mid(root, new OpponentPick("", "", RandomLv).Tier, Title, 15, Session.TierColor(RandomLv), new Rect2(0, ch - 30, cw, 24));
		var ring = Plate(root, new Rect2(-4, -4, cw + 8, ch + 8), Box(new Color(0, 0, 0, 0), GoldC, 4, (int)(cw * 0.06f)));
		redraw.Add(() => ring.Visible = rnd);
		Click(root, () => { if (leaving) return; if (rnd) Roll(); else { UiSound(false); Show(Rnd); } });
	}

	// the RANDOM panel's parts the roll changes
	TextureRect rollPic = null!;
	Control rollSlot = null!, rollDie = null!;
	Label rollName = null!, rollTier = null!, rollSub = null!;

	/// RANDOM picked: the die where the bust goes, RANDOM RIVAL, the level it plays at and why; NEXT rolls.
	void RandomDetail(Control host)
	{
		var mode = Modes.All.FirstOrDefault(m => m.Mode == Session.Mode) ?? Modes.All[0];
		bool pc = !TouchInput.Phone;   // the same sizes as Detail
		float x0 = CrackX(H * 0.5f) + 60, w = W - M - x0, y = pc ? 80 : 40, k = pc ? 1.3f : 1f;
		float bh = pc ? 430 : w < 520 ? 220 : 290, bw = bh / 1.35f;
		rollSlot = new Control { Position = new Vector2(x0, y), Size = new Vector2(bw, bh), PivotOffset = new Vector2(bw, bh) / 2, MouseFilter = MouseFilterEnum.Ignore };
		host.AddChild(rollSlot);
		rollDie = Die(rollSlot, Vector2.Zero, rollSlot.Size);
		rollPic = Pic(rollSlot, null, Vector2.Zero, rollSlot.Size);
		rollPic.Material = Kit.RoundedMat(bw / bh, 0.06f);
		rollPic.Visible = false;
		float tx = x0 + bw + (pc ? 40 : 26), tw = W - M - tx;
		Label Line(string t, Font f, int size, Color c, float dy, float h) { var l = Fit(host, t, f, size, 15, c, new Rect2(tx, y + dy * k, tw, h)); l.HorizontalAlignment = HorizontalAlignment.Left; return l; }
		Line(mode.Name, Title, 18, GoldLight, 0, 30);
		rollName = Line("RANDOM RIVAL", Title, pc ? 46 : 38, Silver, 34, pc ? 64 : 54);
		rollTier = Line($"{Lang.Tr(new OpponentPick("", "", RandomLv).Tier)}  ·  {Lang.Tr("LEVEL")} {RandomLv}", Title, 20, Session.TierColor(RandomLv), 98, 32);
		rollSub = Line(Session.Mode == GameMode.Legend ? "FULL STRENGTH" : "YOUR AVERAGE LEVEL", Title, 16, Mist, 140, 28);
		var col = new VBoxContainer { Position = new Vector2(x0, y + bh + (pc ? 56 : 22)), Size = new Vector2(w, 0), MouseFilter = MouseFilterEnum.Ignore };
		col.AddThemeConstantOverride("separation", pc ? 26 : 8);
		host.AddChild(col);
		Label Add(string t, Font f, int size, Color c)
		{
			var l = Put(col, t, f, size, c, Vector2.Zero);
			l.CustomMinimumSize = new Vector2(w, 0);
			l.AutowrapMode = TextServer.AutowrapMode.WordSmart;
			return l;
		}
		Add(mode.Line, Body, 20, Silver);
		Add("Any rival, picked when you press NEXT.", Body, 20, Mist);
		string reward = Session.Mode == GameMode.Regular ? Lang.F("WIN: {0:N0} DP + CARDS", Shop.Earn(RandomLv, true)) : Lang.Tr(mode.Reward).ToUpperInvariant();
		Add(reward, Title, 18, GoldLight);
		PButton(host, new Rect2(x0, H - M - CH, w, CH), "NEXT", false, Roll, main: true);
	}

	/// NEXT on RANDOM: the rival is chosen now (Session.ChooseRandom: that rival at the random level, this duel only),
	/// then the portrait flicks through every rival's bust, slowing down, and lands on them; a beat later, setup.
	async void Roll()
	{
		if (leaving || !rnd || pool.Count == 0) return;
		leaving = true;
		UiSound(true);
		int target = Session.ChooseRandom(pool);
		rollDie.Visible = false;
		rollPic.Visible = true;
		rollSub.Text = Lang.Tr("ROLLING...");
		var rng = new Random();
		const int steps = 24;
		int last = -1;
		for (int s = 0; s < steps; s++)
		{
			int j = s == steps - 1 ? target : pool[rng.Next(pool.Count)];
			if (s < steps - 1 && j == last && pool.Count > 1) j = pool[(pool.IndexOf(j) + 1) % pool.Count];
			last = j;
			rollPic.Texture = RivalPanels.Bust(Session.Roster[j]);
			rollName.Text = Session.Roster[j].Name.ToUpperInvariant();
			UiSound(false);
			float t = s / (float)(steps - 1);
			await ToSignal(GetTree().CreateTimer(0.05 + 0.42 * t * t * t), SceneTreeTimer.SignalName.Timeout);
			if (!IsInstanceValid(rollPic)) return;
		}
		// landed: the tier it plays at, a pop and a gold ring
		var pick = PickOf(target);
		rollTier.Text = $"{Lang.Tr(pick.Tier)}  ·  {Lang.Tr("LEVEL")} {pick.Level}";
		rollTier.AddThemeColorOverride("font_color", Session.TierColor(pick.Level));
		rollSub.Text = Lang.Tr("YOUR RIVAL");
		UiSound(true);
		var ring = Plate(rollSlot, new Rect2(-5, -5, rollSlot.Size.X + 10, rollSlot.Size.Y + 10), Box(new Color(0, 0, 0, 0), GoldC, 5, (int)(rollSlot.Size.X * 0.07f)));
		ring.Modulate = new Color(1, 1, 1, 0);
		var tw = CreateTween().SetParallel();
		tw.TweenProperty(rollSlot, "scale", new Vector2(1.07f, 1.07f), 0.12).SetTrans(Tween.TransitionType.Cubic).SetEase(Tween.EaseType.Out);
		tw.TweenProperty(ring, "modulate:a", 1f, 0.12);
		tw.Chain().TweenProperty(rollSlot, "scale", Vector2.One, 0.3).SetTrans(Tween.TransitionType.Back).SetEase(Tween.EaseType.Out);
		await ToSignal(GetTree().CreateTimer(1.2), SceneTreeTimer.SignalName.Timeout);
		if (!IsInstanceValid(rollSlot)) return;
		Session.Selected = target;
		Session.Tour = null;
		Transition.Go(this, "res://ui/DuelSetup.tscn");
	}
}
