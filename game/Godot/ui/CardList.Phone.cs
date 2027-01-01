using Godot;
using PoC.Engine;
using Cosmetic = PoC.Engine.Shop.Cosmetic;

namespace PoC.Game.UI;

/// Collection on a phone (PLAN_ANDROID_SCREENS §3.10; the stage 2026-12-26). Light side: back pennant + CARDS | BACKS | MATS | FRAMES, then a ticket
/// with the search and FILTERS (a bottom sheet: kind, attribute, card type, monster type, sort), then one swipe grid (no pages; only the rows on
/// screen are built) down to the boards, how many on them. Night side: the picked card in its frame, its text, what you own, and BUY (asks
/// first, price in the question). Cosmetics: a grid, the picked one large with EQUIP / BUY.
/// Dev: `--tab=cards|backs|mats|frames`, `--state=filters` (sheet open), `--state=buy` (the question).
public partial class CardList
{
	static readonly string[] PTabs = { "CARDS", "BACKS", "MATS", "FRAMES" };
	readonly CardQuery pq = new();
	int psort, keepN = -1;
	Control? pdark;

	string[] PSorts => new[] { "NAME", "PRICE", "ATK", "DEF", "LEVEL" };

	void PhoneBuild()
	{
		if (keepN < 0)
		{
			keepN = GetChildCount();
			tab = Demo.Arg("tab", "cards");
			Rift(0.6f, 0.555f);
			Curtain();
			keepN = GetChildCount();   // the stage stays, what stands on it is built again
		}
		for (int i = GetChildCount() - 1; i >= keepN; i--) { var gone = GetChild(i); gone.Name = "Gone"; gone.QueueFree(); }   // its name is free for the new one ("Back")
		CloseSheet = null; pdark = null;
		TopBack(this);
		int on = Math.Max(0, Array.FindIndex(Tabs, x => x.Key == tab));
		float x = HeadX, gap = 14, w = (M + LW - x - 3 * gap) / 4;
		Pennants(this, PTabs, on, x, w, gap, 102, 24, i => { tab = Tabs[i].Key; PhoneBuild(); });
		dp = NightText(this, Lang.F("{0:N0} DP", P.Dp), Title, 30, NightGold, new Rect2(W - M - 320, Floor(66) - 6, 320, 40), HorizontalAlignment.Right);
		if (tab == "cards") PCards(); else Late.While(() => PCos(tab switch { "backs" => Cosmetic.Back, "mats" => Cosmetic.Mat, _ => Cosmetic.Frame }));   // 40 pictures cut to size one by one froze the tab for 2 s
	}

	float LW => 0.55f * W - M - 30;
	/// A height of the painting (of 720) on this screen.
	float Floor(float y = 650) => y * H / 720;

	/// The night side's box (under the DP line), rebuilt on every pick.
	Control Dark()
	{
		pdark?.QueueFree();
		pdark = new Control { Size = new Vector2(W, H), MouseFilter = MouseFilterEnum.Ignore };
		pdark.SetMeta("dark", true);
		AddChild(pdark);
		return pdark;
	}

	float X0 => CrackX(H * 0.5f) + 60;
	Rect2 Foot => new(X0, H - 14 - CH, W - M - X0, CH);
	/// How many there are and how many are yours, on the boards.
	Label OnBoards(string s) => Exact(this, s, Title, 21, StageInk, new Rect2(M + 4, Floor(), LW - 8, H - Floor()), HorizontalAlignment.Left);

	// ---------------------------------------------------------------- cards

	void PCards()
	{
		// row 2: search + FILTERS on one ticket (red with a count when any is on)
		float lw = LW, y = 122, fw = Math.Min(230, lw * 0.36f), cut = lw - fw;
		Ticket(this, new Rect2(M, y, lw, CH), cut);
		Label count = null!;
		string Told(IReadOnlyList<CardData> l) => Lang.F("{0:N0} CARDS", l.Count) + "  ·  " + Lang.F("{0:N0} OWNED", l.Count(c => P.Count(c.Idx) > 0));
		SearchCap(new Rect2(M + 8, y, cut - 18, CH), pq.Text, t => { pq.Text = t; PGrid(); count.Text = Told(grid.List); }, stone: true);
		int n = FilterCount(pq, psort);
		var tap = new Control { Position = new Vector2(M + cut, y), Size = new Vector2(fw, CH) };
		AddChild(tap);
		StoneChoice(tap, new Rect2(16, 14, fw - 40, CH - 28), n > 0 ? $"{Lang.Tr("FILTERS")}  {n}" : "FILTERS", n > 0, null, 23);
		Click(tap, () => { UiSound(true); PFilters(); });
		count = OnBoards(Told(cards));
		const float pad = 12;
		grid = new TouchCards(this, this, new Rect2(M - pad, 212, lw + 2 * pad, Floor() - 212), 160, pad)
		{
			Faded = d => P.Count(d.Idx) == 0,
			Decorate = (hit, d, size) => { if (P.Fresh.Contains(d.Idx)) NewMark.Tag(hit, size, seen: () => { if (P.Fresh.Remove(d.Idx)) Session.Save(); }); },
			Tap = d => { if (grid.Selected == d) return; UiSound(false); grid.Selected = psel = d; PDetail(d); grid.Marks(); },
		};
		grid.Behind = (d, card, _) => RingCard(card, d == grid.Selected);
		PGrid();
		count.Text = Told(grid.List);
		if (Demo.Arg("state") == "filters") PFilters();
	}

	TouchCards grid = null!;
	CardData? psel;   // the chosen card: kept across rebuilds (buying rebuilds the screen)

	/// Fills the grid from the query and shows the chosen card (the first you own if the old one is filtered out).
	void PGrid()
	{
		var l = SortBy(cards.Where(pq.Match), PSorts[psort]).ToList();
		grid.Selected = psel = psel != null && l.Contains(psel) ? psel : l.FirstOrDefault(c => P.Count(c.Idx) > 0) ?? l.FirstOrDefault();
		if (psel != null && P.Fresh.Remove(psel.Idx)) Session.Save();   // you are looking at it: no NEW (one just bought)
		grid.Set(l);
		if (grid.Selected != null) PDetail(grid.Selected);
	}

	/// The chosen card on the night side: in its frame, name / type / ATK DEF beside it, its text under, BUY on the boards.
	void PDetail(CardData d)
	{
		var host = Dark();
		if (P.Fresh.Remove(d.Idx)) Session.Save();
		const float rim = 16;
		float x0 = X0, w = W - M - x0, y = Floor(66) + 44, ch = w < 520 ? 230 : 286, cw = ch * 0.686f;
		var at = new Rect2(x0 + rim, y, cw, ch);
		Gilded(host, at, rim / 26);
		Card(host, d, at.GetCenter(), ch, 0, 0, large: true);
		float tx = at.End.X + rim + 24, tw = W - M - tx, ty = y - 6, end = at.End.Y + rim;
		string name = Lang.Tr(d.Name.ToUpperInvariant()); int own = P.Count(d.Idx), price = Shop.Price(d);
		int lines = (d.IsMonster ? 4 : 1) + 1; const float lh = 31;
		int ns = 27; Font f = Title; float nh; float Room() => end - ty - lines * lh - 6;
		while ((nh = f.GetMultilineStringSize(name, HorizontalAlignment.Left, tw, ns).Y) > Room() && ns > 18) ns--;
		if (nh > Room()) { f = BodyBold; ns = 25; while ((nh = f.GetMultilineStringSize(name, HorizontalAlignment.Left, tw, ns).Y) > Room() && ns > 15) ns--; }   // Title's letters are spaced wide
		var nl = Edged(Lines(Kit.Put(host, name, f, ns, NightGold, new Vector2(tx, ty), new Vector2(tw, nh)), tw, nh), NightEdge, 8); nl.MouseFilter = MouseFilterEnum.Ignore;
		ty += nh + 4;
		void Say(string s, Color c, Font? set = null) { NightText(host, s, set ?? Body, 23, c, new Rect2(tx, ty, tw, lh), HorizontalAlignment.Left); ty += lh; }
		if (d.IsMonster)
		{
			Say(Lang.Tr(d.Attribute), Night2); Say(Lang.Tr(d.Race), Night2); Say(Lang.Duel($"Level {d.Level}"), Night2);
			Say($"{Lang.Tr("ATK")} {d.AtkText}   {Lang.Tr("DEF")} {d.DefText}", Colors.White, BodyBold);
		}
		else Say($"{Lang.Tr(d.Frame)} {Lang.Tr(d.Kind.ToString())}", Night2);
		ty = Math.Max(ty, end - lh);
		Say(Lang.F("You own {0} of 3", own), Night1);
		float textY = end + 18;
		reader = Reader(host, d, new Rect2(x0, textY, w, Foot.Position.Y - textY - 20), 23, false);
		bool sold = d.PackMask != 0 || P.Seen.Contains(d.Idx);
		if (!sold) PClosed(host, "NOT SOLD", Night2);
		else if (own >= 3) PClosed(host, "YOU HAVE ALL THREE", NightGold);
		else PPay(host, price, () => PBuyCard(d));
		if (Demo.Arg("state") == "buy" && sold && own < 3 && price <= P.Dp) PBuyCard(d);
	}

	void PClosed(Control host, string s, Color c) => NightText(host, s, Title, 27, c, Foot);
	void PPay(Control host, int price, Action buy)
	{
		if (price > P.Dp) PClosed(host, Lang.F("{0:N0} DP", price) + "  ·  " + Lang.Tr("NOT ENOUGH DP"), NightRed);
		else Solid(host, Foot, $"{Lang.Tr("BUY")}  ·  {Lang.F("{0:N0} DP", price)}", buy, true, 0.33f);
	}

	/// BUY asks first on a phone (a stray tap must not spend DP): a ticket with what it is, its price, BUY and CANCEL. Back closes it too.
	void PAskBuy(string name, int price, Action<Control, Rect2> picture, float aspect, Action buy)
	{
		CloseToast();
		var root = toast = new Control { Name = "Sheet", Size = new Vector2(W, H), ZIndex = 15 };
		root.SetMeta("dark", true);
		AddChild(root);
		void Close() { if (toast == root) CloseToast(); CloseSheet = null; }
		CloseSheet = Close;
		var dim = new ColorRect { Size = root.Size, Color = new Color(0.07f, 0.04f, 0.11f, 0.62f), MouseFilter = MouseFilterEnum.Stop };
		root.AddChild(dim); Click(dim, Close);
		float pw = Math.Min(W - 2 * M, 800), ph = 360; var box = new Control { Position = new Vector2((W - pw) / 2, (H - ph) / 2), Size = new Vector2(pw, ph), MouseFilter = MouseFilterEnum.Stop };
		root.AddChild(box);
		Ticket(box, new Rect2(Vector2.Zero, box.Size));
		float h = Math.Min(268, 230 / aspect), w = h * aspect, x = 50 + 230 + 26, tw = pw - x - 46;
		picture(box, new Rect2(50 + (230 - w) / 2, (ph - h) / 2, w, h));
		string ask = Lang.F("Buy {0} for {1:N0} DP?", name, price); int n = 29; while (n > 18 && Body.GetMultilineStringSize(ask, HorizontalAlignment.Left, tw, n).Y > 160) n--;
		var l = Lines(Kit.Put(box, ask, Body, n, StageInk, new Vector2(x, 46), new Vector2(tw, 160)), tw, 160); l.VerticalAlignment = VerticalAlignment.Center; l.MouseFilter = MouseFilterEnum.Ignore;
		float bw = (tw - 14) / 2;
		Solid(box, new Rect2(x, ph - 46 - CH, bw, CH), "BUY", () => { Close(); buy(); }, true, 0.3f);
		Solid(box, new Rect2(x + bw + 14, ph - 46 - CH, bw, CH), "CANCEL", Close, false, 0.3f);
	}

	void PBuyCard(CardData d) => PAskBuy(Lang.Tr(d.Name), Shop.Price(d), (host, r) => Card(host, d, r.GetCenter(), r.Size.Y, 0, 0.6f, large: true), 0.686f, () =>
	{
		if (!Shop.Buy(P, d)) { Ask("Not enough DP."); return; }
		Settings.Buzz(40);
		var keep = grid.Scroll.ScrollVertical;
		PhoneBuild();
		grid.Scroll.SetDeferred("scroll_vertical", keep);
		Bought();
	});

	void PFilters() => FilterSheet(pq, PSorts, () => psort, i => psort = i, () => cards.Count(pq.Match), PhoneBuild, stone: true);

	// ---------------------------------------------------------------- card backs / playmats / frames

	void PCos(Cosmetic kind)
	{
		float lw = LW;
		var all = Sorted(kind);
		bool mat = kind == Cosmetic.Mat, frame = kind == Cosmetic.Frame;
		OnBoards(Lang.F("OWNED {0} / {1}", all.Count(it => Shop.Owns(P, it)), all.Count));
		const float gx = 36, pad = 14;
		int n = mat ? 2 : Math.Max(3, (int)((lw + gx) / 190));   // a cell wide enough for its name (16:9 = 3)
		float tw = (lw - (n - 1) * gx) / n, th = mat ? tw / UI.Cosmetics.MatAspect : frame ? tw : tw * 1.458f, stepY = th + (mat ? 84 : 80);
		var content = TouchScroll(this, new Rect2(M - pad, 124, lw + 2 * pad, Floor() - 124), out _, kind);   // `pad` spare each side for the picked one's ring
		content.CustomMinimumSize = new Vector2(lw + 2 * pad, (all.Count + n - 1) / n * stepY + 24);
		var pick = all.FirstOrDefault(it => it.Key == (pickKey ?? Shop.Equipped(P, kind))) ?? all.First(it => it.Key == Shop.Equipped(P, kind));
		Vector2 Cell(int i) => new(pad + i % n * (tw + gx), i / n * stepY + 16);
		var ring = Ring(content, new Rect2(Cell(all.IndexOf(pick)), new Vector2(tw, th)), frame); var off = ring.Position - Cell(all.IndexOf(pick));
		void Row(int r)
		{
			for (int i = r * n; i < Math.Min(all.Count, (r + 1) * n); i++) One(i);
		}
		void One(int i)
		{
			var it = all[i]; int k = i;
			Hung(content, it, kind, Cell(i), new Vector2(tw, th), tw + gx - 6, 19);
			var hit = new Control { Position = Cell(i), Size = new Vector2(tw, th + 40), MouseFilter = MouseFilterEnum.Pass };
			content.AddChild(hit);
			Click(hit, () =>
			{
				if (it == pick) return;
				UiSound(false);
				pickKey = it.Key; pick = it; ring.Position = Cell(k) + off;
				Late.While(() => PPreview(it, kind));   // only the preview: building the whole screen again on every tap was a 0.1-0.3 s hitch on a phone
			});
		}
		// the rows on the screen now, the others one a frame: all 42 at once was a hitch on every tab
		int at = (int)(kept.GetValueOrDefault(kind) / stepY), seen = (int)((Floor() - 124) / stepY) + 2;
		var order = Enumerable.Range(0, (all.Count + n - 1) / n).OrderBy(r => r >= at && r < at + seen ? 0 : 1 + Math.Abs(r - at)).ToList();
		foreach (int r in order.Take(seen)) Row(r);
		Later(order.Skip(seen).ToList());
		async void Later(List<int> rows)
		{
			foreach (int r in rows) { await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame); if (!IsInstanceValid(this) || !IsInstanceValid(content) || content.IsQueuedForDeletion()) return; Row(r); }
		}
		PPreview(pick, kind);
	}

	string? pickKey;

	void PPreview(Shop.Item it, Cosmetic kind)
	{
		var host = Dark();
		bool mat = kind == Cosmetic.Mat, frame = kind == Cosmetic.Frame, have = Shop.Owns(P, it), prize = !have && !Shop.Sold(it);
		float x0 = X0, w = W - M - x0, top = Floor(66) + 42, room = Foot.Position.Y - top - 62 - (prize ? 100 : 0), aspect = mat ? UI.Cosmetics.MatAspect : frame ? 1 : 1 / 1.458f;
		if (mat) { top += 14; room -= 30; }
		float ph = Math.Min(room, frame ? 330 : 420), pw = ph * aspect, most = mat ? w - 44 : w; if (pw > most) { pw = most; ph = pw / aspect; }
		Large(host, it, kind, new Rect2(x0 + (w - pw) / 2, top, pw, ph));
		float y = top + ph + (mat ? 28 : 12);
		NightText(host, Lang.Cosmetic(it.Name).ToUpperInvariant(), Title, 31, NightGold, new Rect2(x0, y, w, 44));
		if (Shop.Equipped(P, kind) == it.Key) PClosed(host, "EQUIPPED", NightGold);
		else if (have) Solid(host, Foot, "EQUIP", () => { if (Shop.Equip(P, it)) { Session.Save(); PhoneBuild(); } }, true, 0.33f);
		else if (prize)
		{
			NightText(host, Shop.EarnedBy(it) != null ? "A prize, never for sale. Achievement:" : "A prize, never for sale.", Body, 23, Night1, new Rect2(x0, Foot.Position.Y - 84, w, 32));
			NightText(host, Shop.EarnedBy(it) is { } a ? Lang.Tr(a.Name) : "WIN A TOURNAMENT TO EARN IT", Title, 30, NightGold, new Rect2(x0, Foot.Position.Y - 52, w, 46));
		}
		else PPay(host, it.Price, () => PAskBuy(Lang.Cosmetic(it.Name), it.Price, (h, r) => Large(h, it, kind, mat ? r.Grow(-18) : r), aspect, () =>
		{
			if (!Shop.Buy(P, it)) return;
			Settings.Buzz(40);
			PhoneBuild(); Bought();
		}));
	}
}
