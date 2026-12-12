using Godot;
using PoC.Engine;

namespace PoC.Game.UI;

/// Deck Builder on a phone (PLAN_ANDROID_SCREENS §3.8, round 2): split screen like the PC, no drag and drop.
/// Light side: your cards, 4 across, with search + FILTERS (the Collection's sheet). TAP a card = one copy into the
/// Main Deck (Fusion monsters into the Fusion Deck); HOLD = the card sheet (large card, its text, + / − for Main and
/// Side). Diamonds under a card count the copies in the deck.
/// Dark side, as on the PC: cover + name (tap = rename), what keeps the deck from being played, then MAIN DECK,
/// SIDE DECK and FUSION DECK as labelled zones of small cards with empty slots (40 main, 15 side); swipe if they run
/// long. Tap a small card = the card sheet. REVERT + SAVE (START DUEL in Pack / Limited).
/// Round 1 (deck as a list with a MAIN | SIDE | FUSION switch) was rejected 2026-12-06. Dev: `--state=card|filters|cover`.
public partial class DeckBuilder
{
	int keepN = -1;
	TouchCards grid = null!;
	List<CardData> owned = new();
	readonly CardQuery pq = new();
	int psort;
	Control pane = null!;
	Action? sheetRefresh;
	static readonly string[] PSorts = { "NAME", "ATK", "DEF", "LEVEL" };

	float LW => 0.43f * W - M - 30;   // your cards: 4 across; the deck gets the rest

	void PhoneBuild()
	{
		if (keepN < 0)
		{
			keepN = GetChildCount();
			owned = Db.ByIdx.Values.Where(d => P.Count(d.Idx) > 0 && d.Name.Length > 0).OrderBy(c => c.Kind).ThenBy(c => c.IsFusion).ThenBy(c => c.Name).ToList();
		}
		for (int i = GetChildCount() - 1; i >= keepN; i--) GetChild(i).QueueFree();
		CloseSheet = null;
		Rift(0.48f, 0.43f);
		float lw = LW;
		BackChip(this, new Vector2(M, 24), "", true);
		float fw = Math.Min(200, lw * 0.3f), sx = M + CH + 20, sw = lw - (CH + 20) - 16 - fw;
		Label count = null!;
		SearchCap(new Rect2(sx, 24, sw, CH), pq.Text, t => { pq.Text = t; PGrid(); count.Text = Lang.F("{0:N0} CARDS", grid.List.Count); });
		int n = FilterCount(pq, psort);
		PButton(this, new Rect2(sx + sw + 16, 24, fw, CH), n > 0 ? $"{Lang.Tr("FILTERS")}  {n}" : "FILTERS", true,
			() => FilterSheet(pq, PSorts, () => psort, i => psort = i, () => owned.Count(pq.Match), PhoneBuild), main: n > 0);
		count = Put(this, "", Thin, 18, Graphite, new Vector2(M + 4, 122));
		if (lw >= 560) Fit(this, "TAP OR DRAG: ADD  ·  HOLD: SEE CARD", Thin, 18, 15, Graphite, new Rect2(M + lw * 0.35f, 122, lw * 0.65f, 28)).HorizontalAlignment = HorizontalAlignment.Right;   // no room beside the count on 16:9
		grid = new TouchCards(this, this, new Rect2(M, 156, lw, H - 156), (lw + 20) / 4 - 0.5f)
		{
			Faded = d => !DeckRules.CanAdd(deck, d, P) && !DeckRules.CanAdd(deck, d, P, side: true),
			Decorate = (hit, d, size) =>
			{
				int k = deck.Copies(d.Idx);
				if (P.Fresh.Contains(d.Idx)) NewMark.Tag(hit, size, seen: () => { if (P.Fresh.Remove(d.Idx)) Session.Save(); });
				for (int i = 0; i < k; i++) Pip(hit, new Vector2(size.X / 2 - (k - 1) * 10 + i * 20, size.Y + 14), 8);
			},
			Tap = d => Add(d, false),
			Hold = CardSheet,
			// drag a card onto the deck side: one copy in (phone test 2026-12-10); the Side Deck if dropped on its zone
			Dropped = (d, at) => { if (at.X > LW + M) Add(d, OnSideZone(at)); },
		};
		PGrid();
		count.Text = Lang.F("{0:N0} CARDS", grid.List.Count);
		pane = new Control { Size = new Vector2(W, H), MouseFilter = MouseFilterEnum.Ignore };
		pane.SetMeta("dark", true);
		AddChild(pane);
		Pane();
		switch (Demo.Arg("state"))
		{
			case "card": if (deck.CoverCard() is >= 0 and var cv) CardSheet(Db.Get(cv)); break;
			case "filters": FilterSheet(pq, PSorts, () => psort, i => psort = i, () => owned.Count(pq.Match), PhoneBuild); break;
			case "cover": PCover(); break;
		}
	}

	void PGrid() => grid.Set(SortBy(owned.Where(pq.Match), PSorts[psort]).OrderBy(c => c.Kind).ThenBy(c => c.IsFusion).ToList());

	float zoneScroll;   // the deck pane keeps its place across edits
	Control? zoneContent; (float Top, float Bottom) sideSpan;   // the Side Deck zone in the deck pane's list
	bool OnSideZone(Vector2 at)
	{
		if (zoneContent == null || !IsInstanceValid(zoneContent)) return false;
		var l = zoneContent.GetGlobalTransform().AffineInverse() * at;
		return l.Y >= sideSpan.Top && l.Y < sideSpan.Bottom;
	}

	/// After any edit: the grid's diamonds, the deck pane, an open card sheet.
	void PChanged()
	{
		grid.Refresh();
		Pane();
		sheetRefresh?.Invoke();
		justAdded = -1;
	}

	/// The dark side: cover, name, problem, then the three zones like the PC, then the foot.
	void Pane()
	{
		foreach (var c in pane.GetChildren()) c.QueueFree();
		float x0 = CrackX(H * 0.5f) + 50, w = W - M - x0;
		if (Temp == null)
		{
			var cv = new Control { Position = new Vector2(x0, 24), Size = new Vector2(CH, CH) };
			pane.AddChild(cv);
			int c0 = deck.CoverCard();
			if (c0 >= 0) Pic(cv, CardArt.Picture(Db.Get(c0)), Vector2.Zero, cv.Size).Material = Kit.RoundedMat(1, 0.5f);
			else cv.Draw += () => cv.DrawCircle(new Vector2(CH, CH) / 2, CH / 2 - 2, new Color(1, 1, 1, 0.08f));
			Click(cv, PCover);
			var name = new LineEdit { Text = deck.Name, Position = new Vector2(x0 + CH + 16, 22), Size = new Vector2(w - CH - 16, 60), Flat = true, MaxLength = 24, SelectAllOnFocus = true, VirtualKeyboardEnabled = true };
			name.AddThemeFontOverride("font", Title); name.AddThemeFontSizeOverride("font_size", w < 560 ? 26 : 30);
			name.AddThemeColorOverride("font_color", Silver); name.AddThemeColorOverride("caret_color", Silver);
			name.TextChanged += t => { if (t.Trim().Length > 0) deck.Name = t.Trim(); };
			name.TextSubmitted += _ => name.ReleaseFocus();
			name.FocusExited += () => Callable.From(() => { if (IsInstanceValid(this) && IsInsideTree()) Pane(); }).CallDeferred();
			pane.AddChild(name);
			if (DeckRules.Problem(deck, P) is { } why) Fit(pane, Lang.Duel(why), Body, 18, 15, new Color(1f, 0.6f, 0.55f), new Rect2(x0 + CH + 22, 80, w - CH - 22, 28)).HorizontalAlignment = HorizontalAlignment.Left;
		}
		else
		{
			Fit(pane, Temp.Rule, Title, 20, 15, GoldLight, new Rect2(x0, 24, w, 40)).HorizontalAlignment = HorizontalAlignment.Left;
			if (DeckRules.Problem(deck, P) is { } why) Fit(pane, Lang.Duel(why), Body, 18, 15, new Color(1f, 0.6f, 0.55f), new Rect2(x0, 70, w, 28)).HorizontalAlignment = HorizontalAlignment.Left;
		}
		float by = H - M - CH, zy = 116;
		Zones(new Rect2(x0, zy, w, by - zy - 14));
		if (Temp != null) PButton(pane, new Rect2(x0, by, w, CH), "START DUEL", false, UseTemp, main: true);
		else
		{
			float rw = Math.Min(240, w * 0.36f);
			PButton(pane, new Rect2(x0, by, rw, CH), "REVERT", false, () => { deck = source.Copy(); PChanged(); });
			PButton(pane, new Rect2(x0 + rw + 16, by, w - rw - 16, CH), Dirty ? "SAVE" : "SAVED", false, () => { if (Save()) Pane(); }, main: Dirty);
		}
	}

	/// MAIN DECK / SIDE DECK / FUSION DECK as on the PC: a pip, the name, the count (red under 40), a tinted rule,
	/// then small cards (10 across, 8 on narrow screens) with empty slots. Swipe if the deck runs long.
	void Zones(Rect2 r)
	{
		var content = TouchScroll(pane, r, out var sc);
		const float g = 6, hdr = 40, after = 12;
		var main = Sorted(deck.Main); var side = Sorted(deck.Side); var ex = Sorted(deck.Extra);
		// as on the PC: small cards shrink until all three zones fit (no smaller than 34 u; past that, swipe)
		int cols = 8;
		float mw, mh;
		int Rows(int n, int slots, int c) => (Math.Max(n, Math.Max(slots, 1)) + c - 1) / c;
		for (; ; cols++)
		{
			mw = (r.Size.X - (cols - 1) * g) / cols; mh = mw * 1.458f;
			int rows = Rows(main.Count, DeckRules.MinMain, cols) + Rows(side.Count, DeckRules.MaxSide, cols) + Rows(ex.Count, 1, cols);
			if (3 * (hdr + after) + rows * (mh + g) <= r.Size.Y || (r.Size.X - cols * g) / (cols + 1) < 34) break;
		}
		float y = 0, focus = -1;
		void Zone(string name, string count, Color tint, bool shortDeck = false)
		{
			Pip(content, new Vector2(6, y + 12), 9);
			Put(content, name, Title, 18, tint, new Vector2(22, y));
			Put(content, Ltr(count), Title, 18, shortDeck ? Short : Silver * new Color(1, 1, 1, 0.85f), new Vector2(22 + Title.GetStringSize(Lang.Tr(name), HorizontalAlignment.Left, -1, Z(18)).X + 24, y));
			Hair(content, new Vector2(0, y + 32), r.Size.X, tint * new Color(1, 1, 1, 0.35f));
			y += hdr;
		}
		void Tiles(List<CardData> cards, int slots, Color tint, bool side)
		{
			int n = Math.Max(cards.Count, Math.Max(slots, 1));
			for (int i = 0; i < n; i++)
			{
				var at = new Vector2(i % cols * (mw + g), y + i / cols * (mh + g));
				if (i >= cards.Count) { content.AddChild(new ColorRect { Position = at, Size = new Vector2(mw, mh), Color = tint * new Color(1, 1, 1, 0.07f), MouseFilter = MouseFilterEnum.Ignore, Material = Kit.RoundedMat(mw / mh, 0.08f) }); continue; }
				var d = cards[i];
				var t = Pic(content, CardArt.Small(d), at, new Vector2(mw, mh));
				t.PivotOffset = new Vector2(mw, mh) / 2;
				t.MouseFilter = MouseFilterEnum.Pass;
				// the copy just added pops, and the pane scrolls to it
				if (d.Idx == justAdded && (i + 1 == cards.Count || cards[i + 1].Idx != d.Idx))
				{
					focus = at.Y;
					t.Scale = new Vector2(1.3f, 1.3f); t.ZIndex = 1;
					CreateTween().TweenProperty(t, "scale", Vector2.One, 0.3).SetTrans(Tween.TransitionType.Back).SetEase(Tween.EaseType.Out);
				}
				// drag a deck card back over your cards: one copy out
				bool sd = side;
				TapHold(t, () => CardSheet(d), () => CardSheet(d), this, () => TouchCards.Ghost(d, 80),
					at => { if (at.X <= LW + M && DeckRules.Remove(deck, d, sd)) { UiSound(false); PChanged(); } });
			}
			y += (n + cols - 1) / cols * (mh + g) + after;
		}
		Zone("MAIN DECK", $"{main.Count}", Silver, main.Count < DeckRules.MinMain);
		Tiles(main, DeckRules.MinMain, Silver, false);
		float sideTop = y;
		Zone("SIDE DECK", $"{side.Count} / {DeckRules.MaxSide}", Teal);
		Tiles(side, DeckRules.MaxSide, Teal, true);
		zoneContent = content; sideSpan = (sideTop, y);   // where a drop means the Side Deck (checked against the scrolled list)
		Zone("FUSION DECK", $"{ex.Count}", Violet);
		Tiles(ex, 1, Violet, false);
		content.CustomMinimumSize = new Vector2(r.Size.X, y);
		float to = focus >= 0 ? Math.Max(0, focus - r.Size.Y / 2) : zoneScroll;
		sc.SetDeferred("scroll_vertical", to);
		sc.GetVScrollBar().ValueChanged += v => zoneScroll = (float)v;
	}

	/// A round 84 u − / + (the whole square is the tap area).
	void Stepper(Control host, Vector2 at, string s, Action act)
	{
		var b = new Control { Position = at, Size = new Vector2(CH, CH) };
		host.AddChild(b);
		bool hov = false;
		b.Draw += () =>
		{
			var c = new Vector2(CH, CH) / 2;
			b.DrawCircle(c, 30, hov ? GoldC with { A = 0.3f } : new Color(0, 0, 0, 0.45f));
			b.DrawArc(c, 30, 0, Mathf.Tau, 40, Silver with { A = 0.3f }, 1.5f, true);
			b.DrawLine(c - new Vector2(10, 0), c + new Vector2(10, 0), Silver, 3, true);
			if (s == "+") b.DrawLine(c - new Vector2(0, 10), c + new Vector2(0, 10), Silver, 3, true);
		};
		Click(b, act, h => { hov = h; b.QueueRedraw(); });
	}

	/// HOLD a card (or tap one in the deck): the card large, its text, how many you have, and + / − per part of the deck.
	void CardSheet(CardData d)
	{
		var panel = BottomSheet(d.Name.ToUpperInvariant(), H - 40, () => sheetRefresh = null);
		var body = new Control { MouseFilter = MouseFilterEnum.Ignore };
		panel.AddChild(body);
		float pw = panel.Size.X, ch = Math.Min(panel.Size.Y - 110 - 70, 470), cw = ch * 0.686f;
		void Fill()
		{
			foreach (var c in body.GetChildren()) c.QueueFree();
			Card(body, d, new Vector2(40 + cw / 2, 110 + ch / 2), ch, 0, 1f, large: true);
			float tx = 40 + cw + 36, tw = pw - 40 - tx, y = 110;
			string type = d.IsMonster ? $"{Lang.Tr(d.Attribute)}  ·  {Lang.Tr(d.Race)}  ·  {Lang.Tr("LEVEL")} {d.Level}" : $"{Lang.Tr(d.Frame)} {Lang.Tr(d.Kind.ToString())}";
			Fit(body, type.ToUpperInvariant(), Thin, 18, 15, Mist, new Rect2(tx, y, tw, 28)).HorizontalAlignment = HorizontalAlignment.Left; y += 36;
			if (d.IsMonster) { Fit(body, $"{Lang.Tr("ATK")} {d.AtkText}   {Lang.Tr("DEF")} {d.DefText}", Title, 22, 15, GoldLight, new Rect2(tx, y, tw, 32)).HorizontalAlignment = HorizontalAlignment.Left; y += 44; }
			float rowsH = (d.IsFusion ? 1 : 2) * (CH + 12) + 40;
			CardText(body, d, new Vector2(tx, y), new Vector2(tw, panel.Size.Y - 30 - rowsH - y - 20), 20, light: false, min: 15);
			float ry = panel.Size.Y - 30 - rowsH;
			Fit(body, Lang.F("IN YOUR CARDS ×{0}", P.Count(d.Idx)), Title, 18, 15, Mist, new Rect2(tx, ry, tw, 30)).HorizontalAlignment = HorizontalAlignment.Left;
			ry += 40;
			void Part(string label, bool side, int have)
			{
				Fit(body, label, Title, 20, 15, Silver, new Rect2(tx, ry, tw - 3 * CH, CH)).HorizontalAlignment = HorizontalAlignment.Left;
				Stepper(body, new Vector2(pw - 40 - 3 * CH, ry), "−", () => { if (DeckRules.Remove(deck, d, side)) { UiSound(false); PChanged(); } });
				Mid(body, Ltr($"{have}"), Title, 28, have > 0 ? GoldLight : Mist, new Rect2(pw - 40 - 2 * CH, ry, CH, CH));
				Stepper(body, new Vector2(pw - 40 - CH, ry), "+", () => Add(d, side));
				ry += CH + 12;
			}
			if (d.IsFusion) Part("FUSION DECK", false, deck.Extra.Count(x => x == d.Idx));
			else { Part("MAIN DECK", false, deck.Main.Count(x => x == d.Idx)); Part("SIDE DECK", true, deck.Side.Count(x => x == d.Idx)); }
		}
		sheetRefresh = Fill;
		Fill();
	}

	/// The cover: the deck's own cards in a sheet; tap one.
	void PCover()
	{
		var ids = deck.Main.Concat(deck.Extra).Distinct().Select(Db.Get).OrderBy(c => c.Kind).ThenByDescending(c => c.Level).ToList();
		if (ids.Count == 0) return;
		var panel = BottomSheet("COVER CARD", H - 40);
		var g = new TouchCards(this, panel, new Rect2(40, 110, panel.Size.X - 80, panel.Size.Y - 140), 150) { Selected = ids.FirstOrDefault(c => c.Idx == deck.CoverCard()) };
		g.Tap = c => { deck.Cover = c.Idx; UiSound(true); CloseSheet?.Invoke(); Pane(); };
		g.Set(ids);
	}
}
