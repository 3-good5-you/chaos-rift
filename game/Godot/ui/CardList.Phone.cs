using Godot;
using PoC.Engine;
using Cosmetic = PoC.Engine.Shop.Cosmetic;

namespace PoC.Game.UI;

/// Collection on a phone (PLAN_ANDROID_SCREENS §3.10, round 1): the Records pattern. Light side: back button +
/// CARDS | BACKS | MATS | FRAMES, then a search capsule and FILTERS (a bottom sheet: kind, attribute, card type, monster
/// type, sort), then one swipe grid (no pages; only the rows on screen are built). Dark side: the chosen card large,
/// its text, what you own, and BUY (asks first, price in the question). Cosmetics: a grid, the chosen one large with
/// EQUIP / BUY. Dev: `--tab=cards|backs|mats|frames`, `--state=filters` (sheet open), `--state=buy` (the question).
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
		}
		for (int i = GetChildCount() - 1; i >= keepN; i--) GetChild(i).QueueFree();
		CloseSheet = null;
		Rift(0.6f, 0.55f);
		float lw = LW;
		BackChip(this, new Vector2(M, 24), "", true);
		int on = Math.Max(0, Array.FindIndex(Tabs, x => x.Key == tab));
		Seg(this, new Rect2(M + CH + 20, 24, Math.Min(640, lw - CH - 20), CH), new PRow("", PTabs, () => on, i => { if (i != on) { tab = Tabs[i].Key; pdark = null; PhoneBuild(); } }), true);
		Put(this, Lang.F("{0:N0} DP", P.Dp), Title, 26, GoldLight, new Vector2(W - M - 320, 46), new Vector2(320, 40), HorizontalAlignment.Right);
		if (tab == "cards") PCards(); else PCos(tab switch { "backs" => Cosmetic.Back, "mats" => Cosmetic.Mat, _ => Cosmetic.Frame });
	}

	float LW => 0.55f * W - M - 30;

	/// The dark side's box (under the DP line), rebuilt on every pick.
	Control Dark()
	{
		pdark?.QueueFree();
		pdark = new Control { Size = new Vector2(W, H), MouseFilter = MouseFilterEnum.Ignore };
		pdark.SetMeta("dark", true);
		AddChild(pdark);
		return pdark;
	}

	float X0 => CrackX(H * 0.5f) + 60;

	// ---------------------------------------------------------------- cards

	void PCards()
	{
		float lw = LW;
		// row 2: search capsule + FILTERS (gold with a count when any is on)
		float fw = 210, sw = lw - fw - 16;
		Label count = null!;
		SearchCap(new Rect2(M, 128, sw, CH), pq.Text, t => { pq.Text = t; PGrid(); count.Text = Lang.F("{0:N0} CARDS", grid.List.Count); });
		int n = FilterCount(pq, psort);
		PButton(this, new Rect2(M + sw + 16, 128, fw, CH), n > 0 ? $"{Lang.Tr("FILTERS")}  {n}" : "FILTERS", true, PFilters, main: n > 0);
		count = Put(this, "", Thin, 18, Graphite, new Vector2(M + 4, 222));
		Put(this, Lang.F("OWNED {0} / {1}", cards.Count(c => P.Count(c.Idx) > 0), cards.Count), Thin, 18, Graphite, new Vector2(M, 222), new Vector2(lw, 30), HorizontalAlignment.Right);
		grid = new TouchCards(this, this, new Rect2(M, 256, lw, H - 256))
		{
			Faded = d => P.Count(d.Idx) == 0,
			Decorate = (hit, d, size) =>
			{
				if (P.Fresh.Contains(d.Idx)) NewMark.Tag(hit, size, seen: () => { if (P.Fresh.Remove(d.Idx)) Session.Save(); });
				for (int k = 0; k < Math.Min(3, P.Count(d.Idx)); k++) Pip(hit, new Vector2(size.X - 12 - k * 16, -8), 8);
			},
			Tap = d => { if (grid.Selected == d) return; UiSound(false); var old = grid.Selected; grid.Selected = psel = d; grid.Redraw(old); grid.Redraw(d); PDetail(d); },
		};
		PGrid();
		count.Text = Lang.F("{0:N0} CARDS", grid.List.Count);
		if (Demo.Arg("state") == "filters") PFilters();
	}

	TouchCards grid = null!;
	CardData? psel;   // the chosen card: kept across rebuilds (buying rebuilds the screen)

	/// Fills the grid from the query and shows the chosen card (the first you own if the old one is filtered out).
	void PGrid()
	{
		var l = SortBy(cards.Where(pq.Match), PSorts[psort]).ToList();
		grid.Selected = psel = psel != null && l.Contains(psel) ? psel : l.FirstOrDefault(c => P.Count(c.Idx) > 0) ?? l.FirstOrDefault();
		grid.Set(l);
		if (grid.Selected != null) PDetail(grid.Selected);
	}

	/// The chosen card on the dark side: art + name / type / ATK DEF beside it, its text under, BUY at the bottom.
	void PDetail(CardData d)
	{
		var host = Dark();
		if (P.Fresh.Remove(d.Idx)) Session.Save();
		float x0 = X0, w = W - M - x0, y = 100;
		float ch = w < 520 ? 230 : 280, cw = ch * 0.686f;
		Card(host, d, new Vector2(x0 + cw / 2, y + ch / 2), ch, 0, 1f, large: true);
		float tx = x0 + cw + 26, tw = W - M - tx;
		var name = Put(host, d.Name.ToUpperInvariant(), Title, 24, Silver, new Vector2(tx, y), new Vector2(tw, 100));
		name.AutowrapMode = TextServer.AutowrapMode.WordSmart;
		float nh = Title.GetMultilineStringSize(Lang.Tr(d.Name.ToUpperInvariant()), HorizontalAlignment.Left, tw, Z(24)).Y;
		float ty = y + nh + 10;
		string type = d.IsMonster ? $"{Lang.Tr(d.Attribute)}  ·  {Lang.Tr(d.Race)}" : $"{Lang.Tr(d.Frame)} {Lang.Tr(d.Kind.ToString())}";
		Fit(host, type.ToUpperInvariant(), Thin, 18, 15, Mist, new Rect2(tx, ty, tw, 28)).HorizontalAlignment = HorizontalAlignment.Left;
		ty += 34;
		if (d.IsMonster)
		{
			Fit(host, $"{Lang.Tr("LEVEL")} {d.Level}", Thin, 18, 15, Mist, new Rect2(tx, ty, tw, 28)).HorizontalAlignment = HorizontalAlignment.Left; ty += 34;
			Fit(host, $"{Lang.Tr("ATK")} {d.AtkText}   {Lang.Tr("DEF")} {d.DefText}", Title, 22, 15, GoldLight, new Rect2(tx, ty, tw, 32)).HorizontalAlignment = HorizontalAlignment.Left; ty += 42;
		}
		int own = P.Count(d.Idx), price = Shop.Price(d);
		Fit(host, own > 0 ? Lang.F("OWNED ×{0}", own) : Lang.Tr("NOT OWNED YET"), Title, 18, 15, own > 0 ? Silver : Mist, new Rect2(tx, ty, tw, 28)).HorizontalAlignment = HorizontalAlignment.Left;
		float by = H - M - CH, textY = y + ch + 20;
		CardText(host, d, new Vector2(x0, textY), new Vector2(w, by - textY - 16), 20, light: false, min: 15);
		bool sold = d.PackMask != 0 || P.Seen.Contains(d.Idx);
		var foot = new Rect2(x0, by, w, CH);
		if (!sold) Mid(host, "NOT SOLD", Title, 20, Mist, foot);
		else if (own >= 3) Mid(host, "YOU HAVE ALL THREE", Title, 20, Mist, foot);
		else if (price > P.Dp) Mid(host, Lang.F("{0:N0} DP", price) + "  ·  " + Lang.Tr("NOT ENOUGH DP"), Title, 20, Mist, foot);
		else PButton(host, foot, $"{Lang.Tr("BUY")}  ·  {Lang.F("{0:N0} DP", price)}", false, () => PBuyCard(d), main: true);
		if (Demo.Arg("state") == "buy" && sold && own < 3 && price <= P.Dp) PBuyCard(d);
	}

	/// BUY asks first on a phone (a stray tap must not spend DP): the card and the price in the question.
	void PBuyCard(CardData d) => Ask(Lang.F("Buy {0} for {1:N0} DP?", Lang.Tr(d.Name), Shop.Price(d)), ("BUY", () =>
	{
		CloseToast();
		if (!Shop.Buy(P, d)) { Ask("Not enough DP."); return; }
		Settings.Buzz(40);
		Bought();
		var keep = grid.Scroll.ScrollVertical;
		PhoneBuild();
		grid.Scroll.SetDeferred("scroll_vertical", keep);
	}), ("CANCEL", CloseToast));

	void PFilters() => FilterSheet(pq, PSorts, () => psort, i => psort = i, () => cards.Count(pq.Match), PhoneBuild);

	// ---------------------------------------------------------------- card backs / playmats / frames

	void PCos(Cosmetic kind)
	{
		float lw = LW;
		var all = Shop.All(kind).OrderByDescending(it => Shop.Owns(P, it)).ThenBy(it => !Shop.Owns(P, it) && !Shop.Sold(it)).ThenBy(it => it.Price).ToList();
		bool mat = kind == Cosmetic.Mat, frame = kind == Cosmetic.Frame;
		Put(this, Lang.F("OWNED {0} / {1}", all.Count(it => Shop.Owns(P, it)), all.Count), Thin, 18, Graphite, new Vector2(M + 4, 132));
		const float gx = 24;
		int n = mat ? 2 : Math.Max(3, (int)((lw + gx) / 190));   // a cell wide enough for its name (16:9 = 3)
		float tw = (lw - (n - 1) * gx) / n, th = mat ? tw / UI.Cosmetics.MatAspect : frame ? tw : tw * 1.458f, stepY = th + 66;
		var content = TouchScroll(this, new Rect2(M - 8, 172, lw + 16, H - 172), out _);   // 8 u spare each side for the chosen one's outline
		content.CustomMinimumSize = new Vector2(lw + 16, (all.Count + n - 1) / n * stepY + 30);
		var eq = Shop.Equipped(P, kind);
		var pick = all.FirstOrDefault(it => it.Key == (pickKey ?? eq)) ?? all[0];
		for (int i = 0; i < all.Count; i++)
		{
			var it = all[i];
			var at = new Vector2(8 + i % n * (tw + gx), i / n * stepY + 16);
			bool have = Shop.Owns(P, it), on = it.Key == eq;
			Control pic;
			if (frame) { pic = UI.Cosmetics.Framed(Avatar, it.Key, tw); pic.Position = at; content.AddChild(pic); }
			else
			{
				var tex = Pic(content, mat ? UI.Cosmetics.MatPreview(it.Key) : UI.Cosmetics.Back(it.Key, 256), at, new Vector2(tw, th));
				if (mat) tex.Material = Kit.RoundedMat(tw / th, 0.04f);
				pic = tex;
			}
			if (!have) pic.Modulate = new Color(1, 1, 1, 0.4f);
			string label = have || !Shop.Sold(it) ? Lang.Cosmetic(it.Name).ToUpperInvariant() : Lang.F("{0:N0} DP", it.Price);
			Fit(content, label, BodyBold, 18, 15, it == pick || on ? GoldDeep : Graphite, new Rect2(at.X, at.Y + th + 10, tw, 28));   // inside its tile: the list clips at its edges
			if (on) Pip(content, at + new Vector2(tw / 2, -10), 10);
			if (it == pick) content.Draw += () => content.DrawStyleBox(Box(default, GoldDeep, 3, 12), new Rect2(at - new Vector2(4, 4), new Vector2(tw + 8, th + 8)));
			var hit = new Control { Position = at, Size = new Vector2(tw, th + 40), MouseFilter = MouseFilterEnum.Pass };
			content.AddChild(hit);
			Click(hit, () => { UiSound(false); pickKey = it.Key; PhoneBuild(); });
		}
		PPreview(pick, kind);
	}

	string? pickKey;

	void PPreview(Shop.Item it, Cosmetic kind)
	{
		var host = Dark();
		bool mat = kind == Cosmetic.Mat, frame = kind == Cosmetic.Frame, have = Shop.Owns(P, it), on = Shop.Equipped(P, kind) == it.Key;
		float x0 = X0, w = W - M - x0, cx = x0 + w / 2;
		float pw = mat ? w : frame ? 260 : 220, ph = mat ? pw / UI.Cosmetics.MatAspect : frame ? pw : pw * 1.458f;
		var at = new Vector2(cx - pw / 2, 110);
		if (frame) { var f = UI.Cosmetics.Framed(Avatar, it.Key, pw); f.Position = at; host.AddChild(f); }
		else
		{
			Shadow(host, at, new Vector2(pw, ph), 0.5f, new Color(0.35f, 0.36f, 0.45f));
			var pic = Pic(host, mat ? UI.Cosmetics.MatPreview(it.Key) : UI.Cosmetics.Back(it.Key), at, new Vector2(pw, ph));
			if (mat) pic.Material = Kit.RoundedMat(pw / ph, 0.03f);
		}
		float y = at.Y + ph + 24;
		Fit(host, Lang.Cosmetic(it.Name).ToUpperInvariant(), Title, 30, 16, Silver, new Rect2(x0, y, w, 44));
		var foot = new Rect2(x0, H - M - CH, w, CH);
		if (on) Mid(host, "✓  " + Lang.Tr("EQUIPPED"), Title, 22, GoldLight, foot);
		else if (have) PButton(host, foot, "EQUIP", false, () => { if (Shop.Equip(P, it)) { Session.Save(); UiSound(true); PhoneBuild(); } }, main: true);
		else if (Shop.EarnedBy(it) is { } a) Fit(host, Lang.F("ACHIEVEMENT: {0}", Lang.Tr(a.Name)), Title, 20, 15, Mist, foot);
		else if (it.Price < 0) Fit(host, "WIN A TOURNAMENT TO EARN IT", Title, 20, 15, Mist, foot);
		else if (it.Price > P.Dp) Fit(host, Lang.F("{0:N0} DP", it.Price) + "  ·  " + Lang.Tr("NOT ENOUGH DP"), Title, 20, 15, Mist, foot);
		else PButton(host, foot, $"{Lang.Tr("BUY")}  ·  {Lang.F("{0:N0} DP", it.Price)}", false, () => Ask(Lang.F("Buy {0} for {1:N0} DP?", Lang.Cosmetic(it.Name), it.Price), ("BUY", () =>
		{
			CloseToast();
			if (!Shop.Buy(P, it)) return;
			Settings.Buzz(40);
			Bought(); PhoneBuild();
		}), ("CANCEL", CloseToast)), main: true);
	}
}
