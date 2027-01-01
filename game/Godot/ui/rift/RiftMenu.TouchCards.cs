using Godot;
using PoC.Engine;

namespace PoC.Game.UI;

/// Touch Kit, card parts shared by the phone Collection and Deck Builder: a search capsule, a swipe grid of cards
/// that builds only the rows on screen (2,000+ cards; the art cache stays small), tap / hold on a tile, and the
/// FILTERS bottom sheet.
public abstract partial class RiftMenu
{
	/// The sorts the phone grids offer; NAME keeps the source's own order.
	protected static IEnumerable<CardData> SortBy(IEnumerable<CardData> l, string s) => s switch
	{
		"ATK" => l.OrderByDescending(c => c.IsMonster ? c.Atk : -1).ThenBy(c => c.Name),
		"DEF" => l.OrderByDescending(c => c.IsMonster ? c.Def : -1).ThenBy(c => c.Name),
		"LEVEL" => l.OrderByDescending(c => c.IsMonster ? c.Level : -1).ThenBy(c => c.Name),
		"PRICE" => l.OrderByDescending(Shop.Price).ThenBy(c => c.Name),
		_ => l,
	};

	/// An 84 u search capsule (light side): ⌕, the text field (phone keyboard), `changed` on every key.
	/// `stone`: it lies on a stone plate already (Deck Builder).
	protected void SearchCap(Rect2 r, string text, Action<string> changed, bool stone = false)
	{
		var cap = new Control { Position = r.Position, Size = r.Size };
		AddChild(cap);
		if (!stone) cap.Draw += () => cap.DrawStyleBox(Box(new Color(1, 1, 1, 0.7f), Ink with { A = 0.25f }, 1.5f, (int)(CH / 2)), new Rect2(Vector2.Zero, cap.Size));
		if (stone) Lens(cap, new Vector2(42, CH / 2 - 3), 1.35f);
		else Put(cap, "⌕", Body, 30, Ink * new Color(1, 1, 1, 0.5f), new Vector2(26, 16));
		var search = new LineEdit { Text = text, Position = new Vector2(66, 8), Size = new Vector2(r.Size.X - 66 - 30, CH - 16), Flat = true, PlaceholderText = "SEARCH", ClearButtonEnabled = true, VirtualKeyboardEnabled = true };
		search.AddThemeFontOverride("font", Body); search.AddThemeFontSizeOverride("font_size", 24);
		search.AddThemeColorOverride("font_color", Ink); search.AddThemeColorOverride("font_placeholder_color", Ink * new Color(1, 1, 1, 0.5f)); search.AddThemeColorOverride("caret_color", Ink);
		if (stone) Bare(search, false);
		search.TextSubmitted += _ => search.ReleaseFocus();
		search.TextChanged += t => changed(t.Trim());
		cap.AddChild(search);
	}

	/// How many filters are on (FILTERS shows it).
	protected static int FilterCount(CardQuery q, int sort) => q.Extra + (q.Kind != null ? 1 : 0) + (sort != 0 ? 1 : 0);

	/// Your decks as a sideways swipe strip of deck cases (two backs + the HD cover, the name, a diamond under the one
	/// in use): tap = `pick`. `locked` (READY) fades all but the one in use, as one picture each. The cases start at
	/// `x`; the scroll reaches the screen's left edge and above the cards so the cover's glow isn't cut into a box.
	/// Shared by Duel setup and the LAN lobby.
	protected void DeckStrip(Control host, float x, float w, float y, float bottom, float ch, List<Deck> list, Deck? current, bool locked, Action<Deck> pick)
	{
		const float pad = 30;
		float cw = ch * 0.686f, cell = cw + 34;
		var scroll = new ScrollContainer { Position = new Vector2(0, y - pad), Size = new Vector2(x + w + 20, bottom - y + pad), HorizontalScrollMode = ScrollContainer.ScrollMode.ShowNever, VerticalScrollMode = ScrollContainer.ScrollMode.Disabled };
		scroll.AddThemeStyleboxOverride("panel", new StyleBoxEmpty());
		host.AddChild(scroll);
		var strip = new Control { MouseFilter = MouseFilterEnum.Pass, CustomMinimumSize = new Vector2(x + list.Count * cell + 20, bottom - y + pad) };
		scroll.AddChild(strip);
		for (int i = 0; i < list.Count; i++)
		{
			var d = list[i];
			bool on = d == current;
			var box = new Control { Position = new Vector2(x + i * cell, pad - 14), Size = new Vector2(cell, ch + 80) };
			if (locked && !on) { var grp = new CanvasGroup { SelfModulate = new Color(1, 1, 1, 0.4f) }; strip.AddChild(grp); grp.AddChild(box); }
			else strip.AddChild(box);
			var at = new Vector2(12, on ? 8 : 18);
			for (int b = 2; b >= 1; b--)
			{
				var back = Pic(box, UI.Cosmetics.Back(P.Back, 256), at + new Vector2(b * cw * 0.05f, -b * cw * 0.04f), new Vector2(cw, ch));
				back.PivotOffset = new Vector2(cw, ch) / 2; back.Rotation = b * 0.04f;
			}
			if (d.CoverCard() >= 0) Card(box, Db.Get(d.CoverCard()), at + new Vector2(cw, ch) / 2, ch, -0.02f, on ? 1.3f : 0.6f, large: true).GetChildren().OfType<TextureRect>().Last().Material = UI.Cosmetics.RoundCard();   // HD: a phone shows it at about twice the pixels
			string nm = d.Name.ToUpperInvariant();
			if (BodyBold.GetStringSize(nm, HorizontalAlignment.Left, -1, 14).X <= cell - 8) Edged(Fit(box, nm, BodyBold, 16, 15, on ? GoldDeep : Ink, new Rect2(4, ch + 30, cell - 8, 26)), Sheet, 7);
			else Edged(Kit.Put(box, nm, BodyBold, 14, on ? GoldDeep : Ink, new Vector2(4, ch + 24), new Vector2(cell - 8, 36), HorizontalAlignment.Center, wrap: true), Sheet, 7).MouseFilter = MouseFilterEnum.Ignore;   // a long name in two lines
			if (on) Pip(box, new Vector2(12 + cw / 2, ch + 66), 8);
			if (!locked) Click(box, () => { UiSound(false); pick(d); });
		}
		int at0 = current == null ? 0 : Math.Max(0, list.IndexOf(current));
		Callable.From(() => { if (IsInstanceValid(scroll)) scroll.ScrollHorizontal = (int)Math.Max(0, at0 * cell - cell); }).CallDeferred();
	}

	/// A swipe grid of cards. Only the rows on screen (and one either side) exist. Tap = `Tap`; hold ~0.45 s = `Hold`
	/// (a finger that moves is scrolling, not tapping).
	protected sealed class TouchCards
	{
		readonly RiftMenu m;
		readonly Control content;
		public readonly ScrollContainer Scroll;
		readonly float w, pad;
		readonly Dictionary<int, Control> rows = new();
		List<CardData> list = new();
		int cols;
		float tileW, step;
		const float Gx = 20;
		public CardData? Selected;
		public Action<CardData>? Tap, Hold;
		/// Drag a card sideways out of the grid and let go: (card, where).
		public Action<CardData, Vector2>? Dropped;
		public Func<CardData, bool>? Faded;
		/// Marks on a tile (owned diamonds, copies in the deck, NEW): (tile, card, size).
		public Action<Control, CardData, Vector2>? Decorate;
		public IReadOnlyList<CardData> List => list;

		/// `pad`: air inside the list's edges, for what reaches past a card (the picked one's ring).
		public TouchCards(RiftMenu menu, Control host, Rect2 r, float minCell = 170, float pad = 0)
		{
			m = menu; this.pad = pad; w = r.Size.X - 2 * pad;
			content = m.TouchScroll(host, r, out Scroll);
			Scroll.GetVScrollBar().ValueChanged += _ => Rows();
			cols = Math.Max(3, (int)((w + Gx) / minCell));
			tileW = (w - (cols - 1) * Gx) / cols;
			step = tileW * 1.458f + 30;
		}

		/// New contents: back to the top unless `keepScroll`.
		public void Set(List<CardData> l, bool keepScroll = false)
		{
			list = l;
			float at = Scroll.ScrollVertical;
			foreach (var r in rows.Values) Drop(r);
			rows.Clear();
			content.CustomMinimumSize = new Vector2(w + 2 * pad, (list.Count + cols - 1) / cols * step + 30);
			if (list.Count == 0) { var none = new Control(); content.AddChild(none); rows[-1] = none; Put(none, "NO CARDS MATCH", Title, 24, Graphite, new Vector2(4, 30)); return; }
			Scroll.ScrollVertical = keepScroll ? (int)at : 0;
			Rows();
			if (keepScroll) Scroll.SetDeferred("scroll_vertical", at);   // the new size lands next frame
		}

		/// Rebuild the rows on screen (marks changed), keeping the place.
		public void Refresh() => Set(list, true);

		/// The marks on the cards on screen again (copies in the deck, pale when no more fit); the cards themselves stay.
		public void Marks()
		{
			foreach (var (d, card, hit) in tiles.Values.SelectMany(x => x))
			{
				foreach (var c in hit.GetChildren()) { hit.RemoveChild(c); c.QueueFree(); }
				Mark(d, card, hit); Behind?.Invoke(d, card, true);
			}
		}
		/// Marks behind a card (copies in the deck): (card, its picture, whether it is on screen already).
		public Action<CardData, Control, bool>? Behind;
		void Mark(CardData d, Control card, Control hit) { if (m.theatre) Dull(card, Faded?.Invoke(d) == true); else Pale(card, Faded?.Invoke(d) == true, Behind != null); Decorate?.Invoke(hit, d, hit.Size); }
		readonly Dictionary<Control, List<(CardData, Control, Control)>> tiles = new();   // by row
		void Drop(Control row) { tiles.Remove(row); row.QueueFree(); }

		/// Rebuild the row a card sits in (the chosen one moved).
		public void Redraw(CardData? d)
		{
			int i = d == null ? -1 : list.IndexOf(d);
			if (i < 0 || !rows.Remove(i / cols, out var row)) return;
			Drop(row);
			rows[i / cols] = Row(i / cols);
		}

		/// The card under the finger while it is dragged.
		public static Control Ghost(CardData d, float w)
		{
			var g = new TextureRect { Texture = CardArt.Small(d), ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize, StretchMode = TextureRect.StretchModeEnum.Scale, Modulate = new Color(1, 1, 1, 0.9f) };
			g.Size = new Vector2(w, w * 1.458f);
			return g;
		}

		void Rows()
		{
			if (list.Count == 0) return;
			int first = Math.Max(0, (int)(Scroll.ScrollVertical / step) - 1), last = Math.Min((list.Count - 1) / cols, (int)((Scroll.ScrollVertical + Scroll.Size.Y) / step) + 1);
			foreach (var k in rows.Keys.Where(k => k < first || k > last).ToList()) { Drop(rows[k]); rows.Remove(k); }
			for (int r = first; r <= last; r++) if (!rows.ContainsKey(r)) rows[r] = Row(r);
		}

		Control Row(int r)
		{
			var row = new Control { Position = new Vector2(pad, r * step + 14), Size = new Vector2(w, step), MouseFilter = MouseFilterEnum.Pass };
			content.AddChild(row);
			var mine = tiles[row] = new();
			float th = tileW * 1.458f;
			if (m.theatre) Hang(row, Enumerable.Range(0, Math.Min(cols, list.Count - r * cols)).Select(c => new Rect2(c * (tileW + Gx), 0, tileW, th)).ToArray());
			for (int c = 0; c < cols && r * cols + c < list.Count; c++)
			{
				var d = list[r * cols + c];
				var at = new Vector2(c * (tileW + Gx), 0);
				var card = m.Card(row, d, at + new Vector2(tileW, th) / 2, th, 0, m.theatre ? 0 : d == Selected ? 0.6f : 0.15f, late: true);   // soft shadows: big ones grey the clipped list
				var hit = new Control { Position = at, Size = new Vector2(tileW, th), MouseFilter = MouseFilterEnum.Pass };
				row.AddChild(hit);
				mine.Add((d, card, hit)); Mark(d, card, hit); Behind?.Invoke(d, card, false);
				if (d == Selected && !m.theatre) Pip(row, at + new Vector2(tileW / 2, th + 14), 10);
				float gw = tileW;
				TapHold(hit, () => Tap?.Invoke(d), Hold == null ? null : () => Hold(d), m,
					Dropped == null ? null : () => Ghost(d, gw), Dropped == null ? null : p => Dropped(d, p));
			}
			return row;
		}
	}

	/// Tap and hold on one control: a press that lifts before ~0.45 s without moving is a tap; one that stays is a
	/// hold (fires while still down); one that moves more than 24 u is a swipe (neither).
	/// Touch (phone test 2026-12-10): the press only comes on the lift, so a hold is timed from the finger going down
	/// (its hover); and with `ghost` + `dropAt` a sideways drag carries the card (a picture under the finger) and lets
	/// go at a point, while an up / down swipe still scrolls.
	protected static void TapHold(Control c, Action tap, Action? hold, Node owner, Func<Control>? ghost = null, Action<Vector2>? dropAt = null)
	{
		Vector2 down = default;
		bool pressed = false, used = false;
		ulong t0 = 0;
		double touchAt = -1;
		Control? carry = null;
		// like Click: an Ignore control (Card()'s root) never gets GuiInput (2.6.3: Pack Duel prize cards untappable on a phone)
		if (c.MouseFilter == Control.MouseFilterEnum.Ignore) c.MouseFilter = Control.MouseFilterEnum.Pass;
		c.GuiInput += e =>
		{
			if (TouchInput.On && hold != null && e is InputEventMouseMotion { ButtonMask: 0 } && TouchInput.Down && touchAt != TouchInput.LastTouch)
			{
				double mine = touchAt = TouchInput.LastTouch;
				owner.GetTree().CreateTimer(0.45).Timeout += () =>
				{
					if (!IsInstanceValid(c) || !TouchInput.Down || TouchInput.Dragging || TouchInput.LastTouch != mine) return;
					if (!c.GetGlobalRect().HasPoint(c.GetGlobalMousePosition())) return;
					TouchInput.SwallowTap = true; Settings.Buzz(25); hold();
				};
			}
			if (carry != null)
			{
				if (e is InputEventMouseMotion cm) carry.GlobalPosition = cm.GlobalPosition - carry.Size / 2;
				else if (e is InputEventMouseButton { ButtonIndex: MouseButton.Left, Pressed: false } up) { carry.QueueFree(); carry = null; pressed = false; dropAt!(up.GlobalPosition); }
				c.AcceptEvent();
				return;
			}
			if (ghost != null && pressed && !used && e is InputEventMouseMotion dm && TouchInput.Dragging)
			{
				var dv = dm.GlobalPosition - down;
				if (Math.Abs(dv.X) >= 24 && Math.Abs(dv.X) > 1.5f * Math.Abs(dv.Y))
				{
					used = true;
					carry = ghost();
					carry.ZIndex = 40; carry.MouseFilter = Control.MouseFilterEnum.Ignore;
					owner.AddChild(carry);
					carry.GlobalPosition = dm.GlobalPosition - carry.Size / 2;
					c.AcceptEvent();
					return;
				}
			}
			if (e is InputEventMouseButton { ButtonIndex: MouseButton.Left } mb)
			{
				if (mb.Pressed)
				{
					pressed = true; used = false; down = mb.GlobalPosition; t0 = Time.GetTicksMsec();
					ulong mine = t0;
					if (hold != null) owner.GetTree().CreateTimer(0.45).Timeout += () => { if (IsInstanceValid(c) && pressed && !used && t0 == mine) { used = true; hold(); } };
				}
				else if (pressed)
				{
					pressed = false;
					if (!used && (mb.GlobalPosition - down).Length() < 24) tap();
					used = true;
				}
			}
			else if (e is InputEventMouseMotion mm && pressed && (mm.GlobalPosition - down).Length() >= 24) used = true;
		};
	}

	static readonly StyleBoxFlat StoneBed = Box(new Color(0.79f, 0.64f, 0.41f, 0.24f), new Color(0.54f, 0.4f, 0.22f), 1.4f, 11);
	/// Seg() on the stone: one bed, the picked choice a gold plate.
	void StoneRow(Control host, Rect2 r, PRow row)
	{
		var bed = Plate(host, r, StoneBed); bed.MouseFilter = MouseFilterEnum.Pass;
		float w = r.Size.X / row.Ch!.Length;
		for (int i = 0; i < row.Ch.Length; i++) { int k = i; StoneChoice(bed, new Rect2(i * w + 5, 5, w - 10, r.Size.Y - 10), row.Ch[i], row.Get!() == i, () => row.Set!(k), 21); }
	}

	/// FILTERS: one bottom sheet, each group a name over 84 u controls; every tap applies at once (the grid behind
	/// updates on close). Foot: CLEAR + SHOW n CARDS.
	/// `stone`: cut from the Deck Builder's stone, light, the picked choices gold.
	protected void FilterSheet(CardQuery q, string[] sorts, Func<int> getSort, Action<int> setSort, Func<int> count, Action closed, bool stone = false)
	{
		var was = (q.Kind, q.Attribute, q.Frame, q.Race, getSort());
		// nothing changed: no rebuild, the list stays where it was
		var panel = BottomSheet("FILTERS", H - 40, () => { if ((q.Kind, q.Attribute, q.Frame, q.Race, getSort()) != was) closed(); }, stone ? Stuff.Day : Stuff.Plain);
		float pw = panel.Size.X, w = pw - 80;
		var content = TouchScroll(panel, new Rect2(40, 110, w, panel.Size.Y - 110 - 30 - CH - 30), out _);
		Label footer = null!;
		void Fill()
		{
			foreach (var c in content.GetChildren()) c.QueueFree();
			float y = 0;
			void Name(string s) { Put(content, s, Title, 20, stone ? StoneGold : Mist, new Vector2(6, y)); y += 36; }
			void Row(Rect2 r, PRow row) { if (stone) StoneRow(content, r, row); else Seg(content, r, row, false); }
			var kinds = new Kind?[] { null, Kind.Monster, Kind.Spell, Kind.Trap };
			Name("CARD KIND");
			Row(new Rect2(0, y, w, CH), new PRow("", new[] { "ALL", "MONSTER", "SPELL", "TRAP" }, () => Array.IndexOf(kinds, q.Kind), i =>
			{
				q.Kind = kinds[i]; q.Frame = null;
				if (q.Kind is not null and not Kind.Monster) { q.Attribute = null; q.Race = null; }
				Callable.From(Fill).CallDeferred();
			}));
			y += CH + 24;
			if (q.Kind is null or Kind.Monster)
			{
				Name("ATTRIBUTE");
				var attrs = new string?[] { null }.Concat(CardQuery.Attrs).ToArray();
				float bw = (w - 14 * (attrs.Length - 1)) / (attrs.Length + 1);   // ANY gets two shares (CUALQUIERA)
				for (int i = 0; i < attrs.Length; i++)
				{
					var a = attrs[i];
					var b = new Control { Position = new Vector2(i == 0 ? 0 : (i + 1) * bw + i * 14, y), Size = new Vector2(i == 0 ? 2 * bw : bw, CH) };
					content.AddChild(b);
					bool on = q.Attribute == a;
					void Take() { UiSound(true); q.Attribute = a; if (a != null) q.Kind ??= Kind.Monster; Fill(); }
					if (stone)
					{
						b.Draw += () => b.DrawStyleBox(StoneBed, new Rect2(Vector2.Zero, b.Size));
						if (a == null) StoneChoice(b, new Rect2(5, 5, b.Size.X - 10, b.Size.Y - 10), "ANY", on, null, 22); else Sign(b, b.Size / 2, 29, a, on, q.Attribute != null && !on, Take);
						Click(b, Take);
						continue;
					}
					b.Draw += () =>
					{
						b.DrawStyleBox(Box(on ? GoldC with { A = 0.22f } : new Color(0, 0, 0, 0.45f), on ? GoldC : Silver with { A = 0.25f }, on ? 2.5f : 1.5f, (int)(CH / 2)), new Rect2(Vector2.Zero, b.Size));
						if (a != null) Kit.Orb(b, b.Size / 2, 26, a, q.Attribute == null || on ? 1f : 0.4f);
					};
					if (a == null) Fit(b, "ANY", Title, 18, 15, on ? GoldLight : Silver, new Rect2(Vector2.Zero, b.Size));
					Click(b, Take);
				}
				y += CH + 24;
			}
			Name("CARD TYPE");
			var frames = new string?[] { null }.Concat(CardQuery.Frames(q.Kind)).ToArray();
			Chips(frames.Select(f => f == null ? "ANY" : Lang.Tr(f).ToUpperInvariant()).ToArray(), Array.IndexOf(frames, q.Frame), i => { q.Frame = frames[i]; Fill(); }, 4);
			if (q.Kind is null or Kind.Monster)
			{
				Name("MONSTER TYPE");
				var races = new string?[] { null }.Concat(CardQuery.Races).ToArray();
				Chips(races.Select(r => r == null ? "ANY" : Lang.Tr(r).ToUpperInvariant()).ToArray(), Array.IndexOf(races, q.Race), i => { q.Race = races[i]; if (races[i] != null) q.Kind ??= Kind.Monster; Fill(); }, 4);
			}
			Name("SORT");
			// Spells / Traps: no ATK, DEF or LEVEL to sort by (2026-12-11)
			var shown = q.Kind is Kind.Spell or Kind.Trap ? sorts.Where(x => x is not ("ATK" or "DEF" or "LEVEL")).ToArray() : sorts;
			if (Array.IndexOf(shown, sorts[getSort()]) < 0) setSort(0);
			Row(new Rect2(0, y, w, CH), new PRow("", shown, () => Array.IndexOf(shown, sorts[getSort()]), i => { setSort(Array.IndexOf(sorts, shown[i])); if (stone) Callable.From(Fill).CallDeferred(); }));
			y += CH + 24;
			content.CustomMinimumSize = new Vector2(w, y);
			footer.Text = Lang.F("SHOW {0:N0} CARDS", count());

			// equal-width 84 u buttons, `per` to a row; the chosen one gold
			void Chips(string[] labels, int on, Action<int> pick, int per)
			{
				float bw = (w - 14 * (per - 1)) / per;
				for (int i = 0; i < labels.Length; i++)
				{
					int k = i;
					if (stone)
					{
						var r = new Rect2(i % per * (bw + 14), y + i / per * (CH + 12), bw, CH);
						var bed = Plate(content, r, StoneBed); bed.MouseFilter = MouseFilterEnum.Pass;
						StoneChoice(bed, new Rect2(5, 5, bw - 10, CH - 10), labels[i], i == on, () => pick(k), 21);
						continue;
					}
					PButton(content, new Rect2(i % per * (bw + 14), y + i / per * (CH + 12), bw, CH), labels[i], false, () => pick(k), main: i == on);
				}
				y += (labels.Length + per - 1) / per * (CH + 12) + 12;
			}
		}
		float fy = panel.Size.Y - 30 - CH - 24, half = (w - 16) / 2;
		void Clear() { q.Kind = null; q.Attribute = q.Frame = q.Race = null; setSort(0); Fill(); }
		var (left, right) = (new Rect2(40, fy, half * 0.7f, CH), new Rect2(40 + half * 0.7f + 16, fy, w - half * 0.7f - 16, CH));
		if (stone) Solid(panel, left, "CLEAR", Clear, false, 0.3f); else PButton(panel, left, "CLEAR", false, Clear);
		var show = stone ? Solid(panel, right, "SHOW 9,999 CARDS", () => CloseSheet?.Invoke(), true, 0.3f) : PButton(panel, right, "", false, () => CloseSheet?.Invoke(), main: true);
		footer = show.GetChildren().OfType<Label>().First();
		Fill();
	}
}
