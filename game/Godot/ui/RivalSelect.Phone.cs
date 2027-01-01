using Godot;
using PoC.Engine;

namespace PoC.Game.UI;

/// Rival select, phone and PC (user's picks 2026-12-26). One screen for every mode that picks a rival (REGULAR, LEGEND,
/// CHAOS DUEL, LIMITED DUEL): only the mode's name, its line and its reward change. By day: every rival's poster on a brick
/// wall, in one grid you scroll, Duel Monsters then GX. The first tap picks a rival (gold frame), the next one, or NEXT, goes
/// to setup. Beyond the rift: the picked rival at home at night (RiftMenu.Places.cs), standing behind a ledge (most portraits
/// end at the waist), with the run, the climb to the next level and the reward under it. RANDOM (2.6) leads the grid: its
/// night is the wall itself with a "?" poster; NEXT rolls the poster through the rivals and lands on the one chosen, played at
/// your average level. Dev: `--pick=N` (roster index) or `--pick=random`, `--roll=S` (press NEXT on RANDOM after S seconds).
public partial class RivalSelect
{
	Control page = null!;
	PlaceLand land = null!;
	readonly List<Action> redraw = new();
	const int Rnd = -1;      // the RANDOM card's index in the grid (2.6)
	bool rnd;                // RANDOM is the picked card
	List<int> pool = new();  // the rivals RANDOM can land on (this mode's list)
	static bool Ph => TouchInput.Phone;
	float U => Ph ? 1 : H / 1200;   // the PC's sizes are given for a 1920 x 1200 screen

	OpponentPick PickOf(int i) => Session.Mode == GameMode.Legend ? Modes.Legend(Session.Roster[i].File) : Session.Picks[i];
	static Modes.Info Info => Modes.All.FirstOrDefault(m => m.Mode == Session.Mode) ?? Modes.All[0];

	void PhoneBuild()
	{
		if (Enum.TryParse<GameMode>(Demo.Arg("mode"), true, out var gm0)) Session.Mode = gm0;
		var all = Enumerable.Range(0, Session.Roster.Length).Where(i => Session.Mode != GameMode.Legend || Modes.HasLegend(Session.Roster[i].File)).ToList();
		if (int.TryParse(Demo.Arg("pick"), out var pk)) Session.Selected = pk;
		if (!all.Contains(Session.Selected)) Session.Selected = all.FirstOrDefault();
		pool = all;
		if (Demo.Arg("pick") == "random") rnd = true;   // dev: RANDOM picked
		Rift(Ph ? 0.6f : 0.672f, Ph ? 0.55f : 0.609f);
		land = Land("wall", rnd ? "wall" : PlaceOf(Session.Roster[Session.Selected].File));
		Grid(all);
		var halo = Ph ? new Vector2(0.24f, 0.2f) : new Vector2(0.17f, 0.15f);
		LandCap(land, Ph ? 104 : 142 * U, halo);
		TopBack(this, Info.Name);
		page = new Control { Size = new Vector2(W, H), MouseFilter = MouseFilterEnum.Ignore };
		page.SetMeta("dark", true);
		AddChild(page);
		Show(rnd ? Rnd : Session.Selected);
		if (Demo.Arg("roll") != "") GetTree().CreateTimer(double.Parse(Demo.Arg("roll"), System.Globalization.CultureInfo.InvariantCulture)).Timeout += Roll;   // dev: press NEXT on RANDOM after N s
	}

	void Show(int i)
	{
		rnd = i == Rnd;
		if (!rnd) Session.Selected = i;
		foreach (var c in page.GetChildren()) c.QueueFree();
		foreach (var f in redraw) f();
		land.Night(rnd ? "wall" : PlaceOf(Session.Roster[i].File));
		if (rnd) RandomDetail(page); else Detail(page, i);
	}

	/// The posters, each hung a little crooked (always the same way), the picked one straight and in a gold frame.
	void Grid(List<int> all)
	{
		float x0 = Ph ? M : W * 0.031f, right = CrackX(H) - (Ph ? 16 : 14), top = Ph ? 116 : 154 * U;
		int cols = Ph ? Math.Max(3, (int)MathF.Round((right - x0) / 168)) : Math.Clamp((int)MathF.Round((right - x0) / 186), 5, 9);
		float pitch = (right - x0) / cols, pw = pitch * 0.9f, ph = pw * PosterRatio, row = ph * 1.09f, s = pw / 172;
		var content = TouchScroll(this, new Rect2(0, 0, right + 24, H), out var scroll);
		var rng = new Random(21);
		// one grid, Duel Monsters then GX, no era headings (PC 2026-12-11, phone 2026-12-24); RANDOM leads it (2.6)
		var idx = all.OrderBy(i => DmEra.Contains(Session.Roster[i].File) ? 0 : 1).Prepend(Rnd).ToList();
		float selY = 0;
		for (int k = 0; k < idx.Count; k++)
		{
			int i = idx[k];
			float tilt = ((float)rng.NextDouble() - 0.5f) * 5;
			var at = new Vector2(x0 + k % cols * pitch + (pitch - pw) / 2 + ((float)rng.NextDouble() - 0.5f) * 6 * s, top + k / cols * row + ((float)rng.NextDouble() - 0.5f) * 8 * s);
			var root = new Control { Position = at, Size = new Vector2(pw, ph), PivotOffset = new Vector2(pw / 2, ph / 2) };
			content.AddChild(root);
			if (i == Session.Selected) selY = at.Y;
			var ring = Plate(root, new Rect2(-6 * s, -6 * s, pw + 12 * s, ph + 12 * s), Box(Sun, new Color(0.35f, 0.23f, 0.03f), 2, 2, (int)(16 * s), Sun with { A = 0.55f }));
			string key = i == Rnd ? "random" : Session.Roster[i].File; int level = i == Rnd ? RandomLv : PickOf(i).Level;
			Poster(root, key, new Rect2(0, 0, pw, ph));
			Exact(root, i == Rnd ? "RANDOM" : Session.Roster[i].Name.ToUpperInvariant(), Title, 21 * s, new Color(0.165f, 0.11f, 0.086f), new Rect2(5 * s, 176 * s, pw - 10 * s, 28 * s));
			Exact(root, new OpponentPick("", "", level).Tier, Title, 14.5f * s, TierInk(level), new Rect2(5 * s, 202 * s, pw - 10 * s, 21 * s));
			bool On() => i == Rnd ? rnd : i == Session.Selected && !rnd;
			void Hang(bool hot)
			{
				ring.Visible = On();
				root.RotationDegrees = On() ? 0 : tilt;
				root.Scale = Vector2.One * (On() ? 1.05f : hot ? 1.03f : 1);
				if (On()) root.MoveToFront();   // over its neighbours
			}
			redraw.Add(() => Hang(false));
			Click(root, () =>
			{
				if (leaving) return;
				if (On()) { if (rnd) Roll(); else OnChoose(i); }
				else { UiSound(false); Show(i); }
			}, Hang);
		}
		content.CustomMinimumSize = new Vector2(right + 24, top + (idx.Count + cols - 1) / cols * row + 20);
		// the picked rival in view (a GX rival picked last time is further down)
		Callable.From(() => { if (IsInstanceValid(scroll)) scroll.ScrollVertical = selY + ph < H - 20 ? 0 : (int)(selY - top - row * 0.5f); }).CallDeferred();
	}

	// the dark side: its words' left edge and width, the ledge the rival stands behind, the box under it
	float SideX => Ph ? CrackX(H * 0.5f) + 60 : CrackX(H * 0.72f) + 70 * U;
	float SideW => W - (Ph ? M : 70 * U) - SideX;
	float LedgeY => H * (Ph ? 0.583f : 0.69f);

	/// The picked rival in their place: name and how hard, the rival behind the ledge, then what counts, and NEXT.
	void Detail(Control host, int i)
	{
		var r = Session.Roster[i];
		var pick = PickOf(i);
		float x0 = SideX, w = SideW, q = x0 + w / 2;
		AtLedge(host, r, q);
		float lh = (H - LedgeY) * 420 / 360, left = CrackX(H) - 24;
		InTheDark(host, GD.Load<Texture2D>($"res://assets/regular/rail_{PlaceOf(r.File)}.webp"), new Rect2(left, H - lh, W - left, lh), foot: 0.72f);
		NightName(host, x0, w, r.Name.ToUpperInvariant(), pick, true);

		var rec = P.Of(r.File);
		var rows = new List<(string Name, string Text, float Bar)>();
		if (Session.Mode != GameMode.Regular) rows.Add(("", Info.Line, -1));
		else rows.Add(("STREAK", rec.Streak == 0 ? Lang.Tr("NO DUELS YET") : Lang.F(rec.LastWon ? "{0} WINS IN A ROW" : "{0} LOSSES IN A ROW", rec.Streak), -1));
		if (Session.Mode != GameMode.Legend && Progression.HasLadder(r.File))   // LEGEND is always full strength
		{
			int lv = Math.Clamp(rec.Level, 1, 7);
			rows.Add((lv >= 7 ? "TOP LEVEL" : "NEXT LEVEL", "", lv >= 7 ? 1 : Math.Clamp(rec.Points / (float)Progression.UpPoints[lv], 0, 1)));
		}
		rows.Add(("WIN", Reward(pick.Level), -1));
		Rows(host, rows);
		Solid(host, NextRect, "NEXT", () => OnChoose(i), true, Ph ? 0.38f : 0.42f);
	}
	Rect2 NextRect => Ph ? new Rect2(SideX, H - 24 - CH, SideW, CH) : new Rect2(SideX + SideW / 2 - 160 * U, H - 152 * U, 320 * U, 84 * U);

	string Reward(int level) => Session.Mode == GameMode.Regular ? PrizeText((Shop.Earn(level, true), Rewards.For(level, false).Count)) : Lang.Tr(Info.Reward);

	void AtLedge(Control host, RivalPanels.Rival r, float q) => BehindLedge(host, r, q, LedgeY, Ph ? 108 : 204 * U, Ph ? 124 : 204 * U, CrackX(LedgeY));

	/// The box under the ledge: a name on the left, its value (or a bar) on the right; the last one, the prize, in gold. A row
	/// without a name is a sentence.
	Label? Rows(Control host, List<(string Name, string Text, float Bar)> rows)
	{
		float rh = Ph ? 40 : 40 * U, pad = 7 * (Ph ? 1 : U), line = rh * 1.5f, w = Ph ? SideW : Math.Min(SideW, 500 * U), x = SideX + (SideW - w) / 2;
		float h = rows.Sum(r => r.Name == "" ? line : rh) + 2 * pad, y = NextRect.Position.Y - h - (Ph ? 14 : 34 * U);
		Plate(host, new Rect2(x, y, w, h), Box(new Color(0.024f, 0.03f, 0.086f, 0.9f), new Color(0.79f, 0.63f, 0.29f, 0.45f), 1.5f, 14));
		Label? said = null;
		float fs = Ph ? 17 : 17 * U, a = 24 * (Ph ? 1 : U); y += pad;
		for (int k = 0; k < rows.Count; k++)
		{
			var (name, text, bar) = rows[k];
			bool gold = k == rows.Count - 1;
			float hh = name == "" ? line : rh;
			if (gold) Plate(host, new Rect2(x + 8, y + 2, w - 16, hh - 4), Box(Sun with { A = 0.18f }, Sun, 1.2f, 8));
			if (name == "")
			{
				said = Put(host, text, BodyBold, Ph ? 15 : 14, Silver, new Vector2(x + a, y), new Vector2(w - 2 * a, hh), HorizontalAlignment.Center);
				said.AutowrapMode = TextServer.AutowrapMode.WordSmart; said.VerticalAlignment = VerticalAlignment.Center;
				said.AddThemeConstantOverride("line_spacing", -2);
				said.Size = new Vector2(w - 2 * a, hh);   // it had grown to one long line
			}
			else
			{
				float nw = Math.Min(w * 0.42f, Title.GetStringSize(Lang.Tr(name), HorizontalAlignment.Left, -1, (int)MathF.Round(fs)).X + 6), vx = x + a + nw + 14, vw = w - 2 * a - nw - 14;
				Exact(host, name, Title, fs, gold ? GoldLight : new Color(0.71f, 0.73f, 0.81f), new Rect2(x + a, y, nw, hh), HorizontalAlignment.Left);
				if (bar >= 0)
				{
					float bw = Math.Min(vw, w * 0.5f), by = y + hh / 2 - 5, bx = x + w - a - bw;
					Plate(host, new Rect2(bx, by, bw, 10), Box(Silver with { A = 0.18f }, default, 0, 5));
					if (bar > 0) Plate(host, new Rect2(bx, by, Math.Max(10, bw * bar), 10), Box(Sun, default, 0, 5));
				}
				else Exact(host, text, BodyBold, Ph ? 20 : 20 * U, gold ? GoldLight : Silver, new Rect2(vx, y, vw, hh), HorizontalAlignment.Right);
			}
			y += hh;
		}
		return said;
	}

	// ---------------------------------------------------------------- RANDOM RIVAL (2.6, PC and phone)

	/// The level a random duel plays at: your average rival level, rounded up (LEGEND: always 7).
	int RandomLv => Session.Mode == GameMode.Legend ? 7 : Session.RandomLevel;

	// the RANDOM poster's parts the roll changes
	TextureRect rollPic = null!;
	ColorRect rollBack = null!;
	Control rollSlot = null!;
	Label rollName = null!, rollTier = null!, rollSub = null!;

	/// RANDOM picked: the wall itself by night, a big "?" poster under the lamp, the level it plays at and why; NEXT rolls.
	void RandomDetail(Control host)
	{
		float q = SideX + SideW / 2, ph = Ph ? 344 : 690 * U, s = ph / 690, pw = 400 * s, top = Ph ? 74 : 112 * U;
		rollSlot = new Control { Position = new Vector2(q - pw / 2, top), Size = new Vector2(pw, ph), PivotOffset = new Vector2(pw, ph) / 2, RotationDegrees = -1.2f, MouseFilter = MouseFilterEnum.Ignore };
		host.AddChild(rollSlot);
		Pic(rollSlot, GD.Load<Texture2D>("res://assets/regular/random.webp"), new Vector2(-12, -12) * s, new Vector2(424, 714) * s);
		var art = new Rect2(21 * s, 21 * s, 358 * s, 550 * s);
		rollBack = new ColorRect { Position = art.Position, Size = art.Size, Visible = false, ClipContents = true, MouseFilter = MouseFilterEnum.Ignore };
		rollSlot.AddChild(rollBack);
		rollPic = Pic(rollBack, null, new Vector2(0, art.Size.Y - art.Size.X * 1.35f), new Vector2(art.Size.X, art.Size.X * 1.35f));
		var ink = new Color(0.165f, 0.11f, 0.086f);
		rollName = Exact(rollSlot, "RANDOM", Title, Ph ? 27 : 50 * s, ink, new Rect2(14 * s, 578 * s, pw - 28 * s, 62 * s));
		Hair(rollSlot, new Vector2(56 * s, 642 * s), 288 * s, new Color(0.72f, 0.525f, 0.17f), 2);
		rollTier = Exact(rollSlot, $"{Lang.Tr(new OpponentPick("", "", RandomLv).Tier)}  ·  {Lang.Tr("LEVEL")} {RandomLv}", Title, Ph ? 15 : 21 * s, TierInk(RandomLv), new Rect2(14 * s, 644 * s, pw - 28 * s, 38 * s));
		rollSub = Rows(host, new() { ("", "Any rival, picked when you press NEXT.", -1), ("LEVEL", Lang.Tr(Session.Mode == GameMode.Legend ? "FULL STRENGTH" : "YOUR AVERAGE LEVEL"), -1), ("WIN", Reward(RandomLv), -1) })!;
		Solid(host, NextRect, "NEXT", Roll, true, Ph ? 0.38f : 0.42f);
	}

	/// NEXT on RANDOM: the rival is chosen now (Session.ChooseRandom: that rival at the random level, this duel only),
	/// then the portrait flicks through every rival's bust, slowing down, and lands on them; a beat later, setup.
	async void Roll()
	{
		if (leaving || !rnd || pool.Count == 0) return;
		leaving = true;
		UiSound(true);
		int target = Session.ChooseRandom(pool);
		int size = rollName.GetThemeFontSize("font_size");
		void NameIt(string n)   // long names smaller, on the same strip
		{
			int z = size;
			while (z > 14 && rollName.GetThemeFont("font").GetStringSize(Lang.Tr(n), HorizontalAlignment.Left, -1, z).X > rollName.Size.X) z--;
			rollName.AddThemeFontSizeOverride("font_size", z);
			rollName.Text = n;
		}
		rollBack.Visible = true;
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
			rollBack.Color = Color.FromHtml(Tournament.Get(Session.Roster[j].File).Color).Lightened(0.25f);
			NameIt(Session.Roster[j].Name.ToUpperInvariant());
			UiSound(false);
			float t = s / (float)(steps - 1);
			await ToSignal(GetTree().CreateTimer(0.05 + 0.42 * t * t * t), SceneTreeTimer.SignalName.Timeout);
			if (!IsInstanceValid(rollPic)) return;
		}
		// landed: the tier it plays at, a pop and a gold ring
		var pick = PickOf(target);
		rollTier.Text = $"{Lang.Tr(pick.Tier)}  ·  {Lang.Tr("LEVEL")} {pick.Level}";
		rollTier.AddThemeColorOverride("font_color", TierInk(pick.Level));
		rollSub.Text = Lang.Tr("YOUR RIVAL");
		UiSound(true);
		var ring = Plate(rollSlot, new Rect2(-5, -5, rollSlot.Size.X + 10, rollSlot.Size.Y + 10), Box(new Color(0, 0, 0, 0), GoldC, 5, 4));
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
