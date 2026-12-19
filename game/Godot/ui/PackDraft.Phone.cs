using Godot;
using PoC.Engine;

namespace PoC.Game.UI;

/// Pack draft on a phone (PLAN_ANDROID_SCREENS §3.15, round 1, one layout). The Collection pattern: cards in the light,
/// the card you touched in the dark (no hover on a phone). Packs: SELECT n TO KEEP + ROUND, the pack 4 × 2 (5 across for bigger packs); a tap keeps
/// / un-keeps a card and shows it. Bonus pack: one row per kit, a tap picks the kit. The decks: your deck in a swipe grid
/// (received cards face down), NEW DRAFT top right. Dark side: the card big with its text; AUTO + LOCK IN n/4 (or ONE
/// DUEL + BEST OF 3, or USE THIS DECK in LAN). Dev: `--auto=N` (5 = bonus, 6 = decks), `--state=picked`.
public partial class PackDraft
{
	CardData? pcard;
	int pround = -1;
	Control dark = null!;
	static bool pickedOnce;

	void PhoneRedraw(bool reveal)
	{
		if (layer != null) layer.QueueFree();
		layer = new Control { Size = new Vector2(W, H), MouseFilter = MouseFilterEnum.Ignore };
		AddChild(layer);
		dark = new Control { Size = new Vector2(W, H), MouseFilter = MouseFilterEnum.Ignore };
		dark.SetMeta("dark", true);
		layer.AddChild(dark);
		prev = new Control { MouseFilter = MouseFilterEnum.Ignore };   // the PC preview's host, unused here
		if (pround != d.Round) { pcard = null; pround = d.Round; }
		BackChip(layer, new Vector2(M, 24), "PACK DRAFT", true);
		float lw = 0.55f * W - M - 30;
		if (d.Done) PFinal(lw);
		else if (d.Bonus) PBonus(lw);
		else PPack(lw, reveal);
	}

	float X0 => CrackX(H * 0.5f) + 60;

	/// A card's face turns up a moment after the last (the pack being opened).
	void Flip(Control card, int i, Texture2D back)
	{
		var face = card.GetChildren().OfType<TextureRect>().Last();
		var real = face.Texture;
		face.Texture = back;
		card.Modulate = new Color(1, 1, 1, 0);
		var tw = card.CreateTween();   // the card's own: a rebuild mid-flip frees it, and the tween goes with it (a freed face was set, S23 2.6.5 test)
		tw.TweenProperty(card, "modulate:a", 1f, 0.12).SetDelay(0.15 + i * 0.1);
		tw.TweenProperty(card, "scale:x", 0f, 0.08);
		tw.TweenCallback(Callable.From(() => face.Texture = real));
		tw.TweenProperty(card, "scale:x", 1f, 0.08);
	}

	void PPack(float lw, bool reveal)
	{
		var pack = d.Pack(S);
		int need = Math.Min(Draft.Keep, pack.Count);
		if (!pickedOnce && Demo.Arg("state") == "picked") { pickedOnce = true; sel.UnionWith(d.Auto(S).Take(2)); }
		Put(layer, Lang.F("SELECT {0} TO KEEP", need), Title, 20, Graphite, new Vector2(M + 4, 128));
		Put(layer, Lang.F("ROUND {0} / {1}", d.Round + 1, Draft.Rounds), Title, 20, Graphite, new Vector2(M, 128), new Vector2(lw, 30), HorizontalAlignment.Right);
		int cols = pack.Count <= 8 ? 4 : 5;   // 8 cards: 4 × 2 like the PC
		const float gx = 14, gy = 18, y0 = 176;
		int rows = (pack.Count + cols - 1) / cols;
		float w = Math.Min((lw - (cols - 1) * gx) / cols, ((H - y0 - 24 - (rows - 1) * gy) / rows) * 0.686f), h = w / 0.686f;
		float x0 = M + (lw - (cols * w + (cols - 1) * gx)) / 2;
		var back = UI.Cosmetics.Back(P.Back, 256);
		pcard ??= Db.Get(pack[0].Card);
		for (int i = 0; i < pack.Count; i++)
		{
			int at = i;
			var c = Db.Get(pack[i].Card);
			bool on = sel.Contains(i);
			var centre = new Vector2(x0 + i % cols * (w + gx) + w / 2, y0 + i / cols * (h + gy) + h / 2 - (on ? 6 : 0));
			var card = Card(layer, c, centre, h, 0, on ? 1.3f : 0.7f);
			if (!on && sel.Count == need) card.Modulate = new Color(1, 1, 1, 0.45f);
			if (on) Picked(centre, w, h);
			if (reveal) Flip(card, i, back);
			var hit = new Control { Position = centre - new Vector2(w, h) / 2, Size = new Vector2(w, h) };
			layer.AddChild(hit);
			// a tap keeps / un-keeps it and shows it; with the pack full, a tap on another card only shows it
			Click(hit, () => { pcard = c; if (sel.Contains(at) || sel.Count < need) Toggle(at, need); else { UiSound(false); Redraw(false); } });
		}
		PShow(pcard);
		float bx = X0, bw = W - M - bx, hw = (bw - 16) / 2, by = H - M - CH;
		PButton(dark, new Rect2(bx, by, hw, CH), "AUTO", false, () => { sel.Clear(); sel.UnionWith(d.Auto(S)); Redraw(false); });
		PButton(dark, new Rect2(bx + hw + 16, by, hw, CH), $"{Lang.Tr("LOCK IN")}  {Ltr($"{sel.Count}/{need}")}", false, () =>
		{
			if (sel.Count != need) { Flash(Lang.F("Keep {0} cards", need)); return; }
			if (S == 0) d.Pick(sel.ToArray(), d.Auto(1)); else d.Pick(d.Auto(0), sel.ToArray());
			sel.Clear();
			Redraw(true);
		}, main: sel.Count == need);
	}

	void PBonus(float lw)
	{
		Put(layer, "BONUS PACK   ·   PICK ONE", Title, 20, Graphite, new Vector2(M + 4, 128));
		const float y0 = 172;
		int n = Math.Max(1, d.Kits.Count);
		float rh = (H - y0 - 16) / n, h = rh - 22, w = h * 0.686f;
		pcard ??= Db.Get(d.Kits[0][0]);
		for (int k = 0; k < d.Kits.Count; k++)
		{
			int at = k;
			bool on = kit == k;
			var row = new Control { Position = new Vector2(M, y0 + k * rh), Size = new Vector2(lw, rh - 8), MouseFilter = MouseFilterEnum.Ignore };
			layer.AddChild(row);
			row.Draw += () => { if (on) row.DrawStyleBox(Box(GoldC with { A = 0.12f }, GoldC, 2.5f, 14), new Rect2(Vector2.Zero, row.Size)); };
			var adds = d.KitAdds(S, k, known: true);
			float gap = Math.Min(12, (lw - 24 - d.Kits[k].Count * w) / Math.Max(1, d.Kits[k].Count - 1));
			for (int j = 0; j < d.Kits[k].Count; j++)
			{
				var c = Db.Get(d.Kits[k][j]);
				var centre = new Vector2(12 + j * (w + gap) + w / 2, (rh - 8) / 2);
				var card = Card(row, c, centre, h, 0, on ? 1.2f : 0.6f);
				if (kit >= 0 && !on) card.Modulate = new Color(1, 1, 1, 0.45f);
				if (!adds[j])
				{
					card.Modulate = new Color(1, 1, 1, 0.25f);
					Fit(row, "HAVE 2", Title, 16, 15, GoldDeep, new Rect2(centre.X - w / 2, centre.Y - 14, w, 28));
				}
				var hit = new Control { Position = centre - new Vector2(w, h) / 2, Size = new Vector2(w, h) };
				row.AddChild(hit);
				Click(hit, () => { kit = at; pcard = c; UiSound(false); Redraw(false); });
			}
		}
		PShow(pcard);
		float bx = X0, bw = W - M - bx, hw = (bw - 16) / 2, by = H - M - CH;
		PButton(dark, new Rect2(bx, by, hw, CH), "AUTO", false, () => { kit = d.AutoKit(S); Redraw(false); });
		PButton(dark, new Rect2(bx + hw + 16, by, hw, CH), "LOCK IN", false, () =>
		{
			if (kit < 0) { Flash("Pick a kit"); return; }
			if (S == 0) d.PickKit(kit, d.AutoKit(1)); else d.PickKit(d.AutoKit(0), kit);
			Redraw(false);
		}, main: kit >= 0);
	}

	void PFinal(float lw)
	{
		var me = d.Deck(S, "PACK DECK");
		Put(layer, Lang.F("YOUR DECK   ·   {0} CARDS", me.Main.Count + me.Extra.Count), Title, 20, Graphite, new Vector2(M + 4, 128));
		if (!lan) PButton(layer, new Rect2(M + lw - 240, 24, 240, CH), "NEW DRAFT", true, NewDraft);
		var shown = me.Main.Concat(me.Extra).ToList();
		foreach (var s in d.Got[S]) shown.Remove(s.Card);   // received cards stay face down until you draw them
		var cards = shown.Select(Db.Get).OrderBy(c => c.IsFusion ? 3 : c.IsMonster ? 0 : c.IsSpell ? 1 : 2).ThenByDescending(c => c.Level).ThenBy(c => c.Name).ToList();
		const int cols = 7;
		const float g = 10;
		float w = (lw - 12 - (cols - 1) * g) / cols, h = w / 0.686f;
		var content = TouchScroll(layer, new Rect2(M, 170, lw, H - 170), out _);
		var back = UI.Cosmetics.Back(P.Back, 256);
		int total = cards.Count + d.Got[S].Count;
		pcard ??= cards.FirstOrDefault();
		for (int i = 0; i < total; i++)
		{
			var centre = new Vector2(6 + i % cols * (w + g) + w / 2, 6 + i / cols * (h + g) + h / 2);
			if (i >= cards.Count) { Pic(content, back, centre - new Vector2(w, h) / 2, new Vector2(w, h)); continue; }
			var c = cards[i];
			Card(content, c, centre, h, 0, 0.4f);
			var hit = new Control { Position = centre - new Vector2(w, h) / 2, Size = new Vector2(w, h) };
			content.AddChild(hit);
			Click(hit, () => { pcard = c; UiSound(false); Redraw(false); });
		}
		content.CustomMinimumSize = new Vector2(lw, (total + cols - 1) / cols * (h + g) + 30);
		PShow(pcard);
		float bx = X0, bw = W - M - bx, hw = (bw - 16) / 2, by = H - M - CH;
		if (lan) { PButton(dark, new Rect2(bx, by, bw, CH), "USE THIS DECK", false, () => { Lan.PackDeck = me; Transition.Go(this, "res://ui/LanLobby.tscn"); }, main: true); return; }
		PButton(dark, new Rect2(bx, by, hw, CH), "ONE DUEL", false, () => Play(false));
		PButton(dark, new Rect2(bx + hw + 16, by, hw, CH), "BEST OF 3", false, () => Play(true), main: true);
	}

	/// The card you touched: the card beside its name, type and stats; its text under them, down to the buttons.
	void PShow(CardData? c)
	{
		if (c == null) return;
		float x0 = X0, w = W - M - x0, y = 40;
		float ch = w < 520 ? 230 : 280, cw = ch * 0.686f;
		Card(dark, c, new Vector2(x0 + cw / 2, y + ch / 2), ch, 0, 1f, large: true);
		float tx = x0 + cw + 26, tw = W - M - tx;
		// names wrap between words, never inside one: a word too wide for the column (POLYMERIZATION on a 16:10 tablet,
		// 2026-12-17) takes the name down a size until it fits
		string nm = Lang.Tr(c.Name.ToUpperInvariant());
		int ns = 24;
		while (ns > 16 && nm.Split(' ').Max(wd => Title.GetStringSize(wd, HorizontalAlignment.Left, -1, Z(ns)).X) > tw) ns--;
		var name = Put(dark, c.Name.ToUpperInvariant(), Title, ns, Silver, new Vector2(tx, y), new Vector2(tw, 100));
		name.AutowrapMode = TextServer.AutowrapMode.WordSmart;
		float ty = y + Title.GetMultilineStringSize(nm, HorizontalAlignment.Left, tw, Z(ns)).Y + 10;
		string type = c.IsMonster ? $"{Lang.Tr(c.Attribute)}  ·  {Lang.Tr(c.Race)}" : $"{Lang.Tr(c.Frame)} {Lang.Tr(c.Kind.ToString())}";
		Fit(dark, type.ToUpperInvariant(), Thin, 18, 15, Mist, new Rect2(tx, ty, tw, 28)).HorizontalAlignment = HorizontalAlignment.Left;
		ty += 34;
		if (c.IsMonster)
		{
			Fit(dark, $"{Lang.Tr("LEVEL")} {c.Level}", Thin, 18, 15, Mist, new Rect2(tx, ty, tw, 28)).HorizontalAlignment = HorizontalAlignment.Left; ty += 34;
			Fit(dark, $"{Lang.Tr("ATK")} {c.AtkText}   {Lang.Tr("DEF")} {c.DefText}", Title, 22, 15, GoldLight, new Rect2(tx, ty, tw, 32)).HorizontalAlignment = HorizontalAlignment.Left;
		}
		float by = H - M - CH, textY = y + ch + 20;
		CardText(dark, c, new Vector2(x0, textY), new Vector2(w, by - textY - 16), 20, light: false, min: 15);
	}
}
