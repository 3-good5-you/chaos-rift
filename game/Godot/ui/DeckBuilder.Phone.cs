using Godot;
using PoC.Engine;

namespace PoC.Game.UI;

/// Deck Builder on a phone (PLAN_ANDROID_SCREENS §3.8, round 2; the stone hall since 2026-12-26): split screen like the PC.
/// Light side: your cards, 4 across, with search + FILTERS (the Collection's sheet). TAP a card = one copy into the
/// Main Deck (Fusion monsters into the Fusion Deck); HOLD = the card sheet (large card, its text, + / − for Main and
/// Side). A plate on a card counts the copies in the deck.
/// Dark side, as on the PC: cover + name (tap = rename), what keeps the deck from being played, then MAIN, and SIDE and
/// FUSION side by side, always all in view. Tap a small card = the card sheet. REVERT + SAVE (START DUEL in Pack / Limited).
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
		Shrine();
		float lw = LW;
		TopBack(this);
		float fw = Math.Min(200, lw * 0.34f), sx = M + CH + 16, sw = M + lw - sx;
		StonePlate(this, new Rect2(sx, BackAt.Y, sw, CH), 1.2f);
		Label count = null!;
		void Say() => count.Text = Lang.F("{0:N0} CARDS", grid.List.Count);
		SearchCap(new Rect2(sx, BackAt.Y, sw - fw, CH), pq.Text, t => { pq.Text = t; PGrid(); Say(); }, stone: true);
		int n = FilterCount(pq, psort);
		Groove(this, sx + sw - fw - 2, BackAt.Y + 20, CH - 40);
		var tap = new Control { Position = new Vector2(sx + sw - fw, BackAt.Y), Size = new Vector2(fw, CH) };   // the whole end of the plate
		AddChild(tap);
		var filters = StoneChoice(tap, new Rect2(6, 16, fw - 24, CH - 32), n > 0 ? $"{Lang.Tr("FILTERS")}  {n}" : "FILTERS", n > 0, null, 21);
		Click(tap, () => { UiSound(true); FilterSheet(pq, PSorts, () => psort, i => psort = i, () => owned.Count(pq.Match), PhoneBuild, stone: true); }, h => filters.Modulate = h ? new Color(1.1f, 1.05f, 0.95f) : Colors.White);
		count = Edged(Exact(this, Lang.F("{0:N0} CARDS", owned.Count), Title, 19, StoneInk, new Rect2(M + 4, 108, lw * (lw >= 560 ? 0.32f : 1), 34), HorizontalAlignment.Left), Sheet, 6);   // sized for the most it will say
		if (lw >= 560) Edged(Exact(this, "TAP OR DRAG: ADD  ·  HOLD: SEE CARD", Body, 20, StoneInk, new Rect2(M + lw * 0.33f, 108, lw * 0.67f, 34), HorizontalAlignment.Right), Sheet, 6);   // no room beside the count on 16:9
		grid = new TouchCards(this, this, new Rect2(M, 148, lw, H - 148), (lw + 20) / 4 - 0.5f)
		{
			Faded = d => !DeckRules.CanAdd(deck, d, P) && !DeckRules.CanAdd(deck, d, P, side: true),
			Decorate = (hit, d, size) =>
			{
				if (P.Fresh.Contains(d.Idx)) NewMark.Tag(hit, size, seen: () => { if (P.Fresh.Remove(d.Idx)) Session.Save(); });
			},
			Behind = (d, card, live) => InDeck(card, deck.Copies(d.Idx), live),
			Tap = d => Add(d, false),
			Hold = CardSheet,
			// drag a card onto the deck side: one copy in (phone test 2026-12-10); the Side Deck if dropped on its zone
			Dropped = (d, at) => { if (at.X > LW + M) Add(d, OnSideZone(at)); },
		};
		PGrid();
		Say();
		pane = new Control { Size = new Vector2(W, H), MouseFilter = MouseFilterEnum.Ignore };
		pane.SetMeta("dark", true);
		AddChild(pane);
		Pane();
		switch (Demo.Arg("state"))
		{
			case "card": if (deck.CoverCard() is >= 0 and var cv) CardSheet(Db.Get(cv)); break;
			case "filters": FilterSheet(pq, PSorts, () => psort, i => psort = i, () => owned.Count(pq.Match), PhoneBuild, stone: true); break;
			case "cover": PCover(); break;
		}
	}

	void PGrid() => grid.Set(SortBy(owned.Where(pq.Match), PSorts[psort]).OrderBy(c => c.Kind).ThenBy(c => c.IsFusion).ToList());

	Rect2 sideAt;   // where a drop means the Side Deck
	bool OnSideZone(Vector2 at) => sideAt.Grow(12).HasPoint(at);

	/// After any edit: the grid's diamonds, the deck pane, an open card sheet.
	void PChanged()
	{
		grid.Marks();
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
			const float cs = 80;
			var cv = new Control { Position = new Vector2(x0, 16), Size = new Vector2(cs, cs) };
			pane.AddChild(cv);
			Plate(cv, new Rect2(Vector2.Zero, cv.Size), Box(GoldC, default, 0, 7));
			if (deck.CoverCard() is >= 0 and var c0) Pic(cv, CardArt.Picture(Db.Get(c0)), new Vector2(3, 3), new Vector2(cs - 6, cs - 6));
			else Plate(cv, new Rect2(3, 3, cs - 6, cs - 6), Box(new Color(0.1f, 0.1f, 0.24f), default, 0, 5));
			Click(cv, PCover);
			var name = NameField(pane, deck.Name, new Rect2(x0 + cs + 14, 28, w - cs - 14, 56), w < 560 ? 27 : 32, HorizontalAlignment.Left);
			name.TextChanged += t => { if (t.Trim().Length > 0) deck.Name = t.Trim(); };
			name.FocusExited += () => Callable.From(() => { if (IsInstanceValid(this) && IsInsideTree()) Pane(); }).CallDeferred();
		}
		else
		{
			NightText(pane, Temp.Rule, Title, 28, NightGold, new Rect2(x0, 14, w, 40), HorizontalAlignment.Left);
			NightText(pane, Lang.Duel(Modes.LimitedRules.First(x => x.Name == Temp.Rule).Text), Body, 21, Night1, new Rect2(x0, 56, w, 34), HorizontalAlignment.Left);
		}
		float by = H - M - CH + 6; const float zy = 102, head = 34;
		if (Need() is (var say, true)) NightText(pane, say, Body, 21, NightRed, new Rect2(x0 + w * 0.27f, zy, w * 0.62f, head - 4));   // on MAIN's line
		var z = Lay(new Rect2(x0, zy, w, by - zy - 16), true, 14, head, 10);
		sideAt = z.Side.GrowIndividual(0, head, 0, 0);
		DrawZones(pane, z, head, 20, (t, d, zone) =>
		{
			t.MouseFilter = MouseFilterEnum.Pass;
			// tap or hold = the card sheet; drag a deck card back over your cards: one copy out
			TapHold(t, () => CardSheet(d), () => CardSheet(d), this, () => TouchCards.Ghost(d, 80),
				at => { if (at.X <= LW + M && DeckRules.Remove(deck, d, zone == 's')) { UiSound(false); PChanged(); } });
		});
		if (Temp != null) Solid(pane, new Rect2(x0, by, w, CH), Temp.Go, UseTemp, true, 0.3f);
		else
		{
			float rw = Math.Min(240, w * 0.36f);
			Solid(pane, new Rect2(x0, by, rw, CH), "REVERT", () => { deck = source.Copy(); PChanged(); }, false, 0.3f);
			Solid(pane, new Rect2(x0 + rw + 16, by, w - rw - 16, CH), Dirty ? "SAVE" : "SAVED", () => { if (Save()) Pane(); }, Dirty, 0.3f);
		}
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
		var panel = BottomSheet(d.Name.ToUpperInvariant(), H - 40, () => sheetRefresh = null, Stuff.Night);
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
			CardText(body, d, new Vector2(tx, y), new Vector2(tw, panel.Size.Y - 30 - rowsH - y - 20), 20, light: false, min: 20);   // one size for every card, a long text scrolls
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
		var panel = BottomSheet("COVER CARD", H - 40, look: Stuff.Night);
		var g = new TouchCards(this, panel, new Rect2(40, 110, panel.Size.X - 80, panel.Size.Y - 140), 150) 
		{
			Behind = (c, card, _) =>
			{
				if (c.Idx != deck.CoverCard()) return;
				Plate(card, new Rect2(Vector2.Zero, card.Size), new StyleBoxFlat { DrawCenter = false, BorderColor = new Color(1, 0.76f, 0.24f), BorderWidthLeft = 5, BorderWidthTop = 5, BorderWidthRight = 5, BorderWidthBottom = 5, CornerRadiusTopLeft = 4, CornerRadiusTopRight = 4, CornerRadiusBottomLeft = 4, CornerRadiusBottomRight = 4 });   // on the card: the list would cut a glow round it
			},
		};
		g.Tap = c => { deck.Cover = c.Idx; UiSound(true); CloseSheet?.Invoke(); Pane(); };
		g.Set(ids);
	}
}
