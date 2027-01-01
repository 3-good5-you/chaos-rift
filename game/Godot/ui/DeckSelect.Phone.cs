using Godot;
using PoC.Engine;

namespace PoC.Game.UI;

/// Decks on a phone (PLAN_ANDROID_SCREENS §3.7; the stone hall since 2026-12-26). Light side: back button + YOUR DECKS,
/// IMPORT beside it, your decks as cases in one swipe grid with NEW DECK first. A tap picks a deck (no hover on a
/// phone); tapping the picked one again, or EDIT DECK, opens the Deck Builder. Dark side: cover, name (tap = rename),
/// IN USE, counts, what keeps it from being played; EDIT DECK + a ⋯ button whose sheet holds COPY / EXPORT / DELETE
/// (delete asks), so nothing destructive sits beside the main button. Dev: `--fakedecks` (6 made-up decks, not saved),
/// `--state=more` (the ⋯ sheet open).
public partial class DeckSelect
{
	Control? page;   // everything but the hall, built again on every tap

	void PhoneBuild()
	{
		float lw = 0.55f * W - M - 30;
		if (page == null)
		{
			if (OS.GetCmdlineUserArgs().Contains("--fakedecks")) Fake();
			Rift(0.6f, 0.55f);
			lw = 0.55f * W - M - 30;
			float sx = CrackX(18) + 14;
			slab = new Rect2(sx, 18, W - 20 - sx, 562);
			Shrine(slab);
			Tablet(this, slab, true, 0.72f);
			AddChild(page = new Control { Size = new Vector2(W, H), MouseFilter = MouseFilterEnum.Ignore });
			TopBack(this, "DECKS");
		}
		foreach (var c in page.GetChildren()) { page.RemoveChild(c); c.QueueFree(); }
		CloseSheet = null;
		page.AddChild(list = new Control { Size = new Vector2(W, H), MouseFilter = MouseFilterEnum.Ignore });
		if (Session.Decks.Count == 0) None(new Rect2(M, 0, lw, H), 236, CH, 76, 25);
		else { Solid(list, new Rect2(M + lw - 220, BackAt.Y, 220, CH), "IMPORT", Import, false, 0.28f); PGrid(lw); }
		page.AddChild(detail = new Control { Size = new Vector2(W, H), MouseFilter = MouseFilterEnum.Ignore });
		PDetail();
		if (Demo.Arg("state") == "more" && sel != null) More();
	}

	/// Sample data only: copies of your first deck with other covers and names.
	void Fake()
	{
		if (Session.Decks.FirstOrDefault() is not { } d0) return;
		var names = new[] { "Blue-Eyes Fury", "Spellcaster Circle", "Zombie Night", "Toon World", "Insect Swarm", "Machine Rush" };
		var covers = d0.Main.Distinct().Where(i => Db.Get(i).IsMonster).Skip(1).ToList();
		for (int i = 0; i < names.Length; i++) Session.Decks.Add(new Deck(names[i], d0.Main.Skip(i * 3), d0.Extra) { Cover = covers.Count > 0 ? covers[i * 3 % covers.Count] : -1 });
	}

	void PGrid(float lw)
	{
		var decks = Session.Decks;
		const float gx = 34;
		int cols = Math.Max(3, (int)((lw + gx) / 190));
		float cw = Math.Min(150, (lw - (cols - 1) * gx) / cols - 24), cellW = (lw - (cols - 1) * gx) / cols, ch = cw * 1.458f, stepY = ch + 110;
		var content = TouchScroll(list, new Rect2(M, 128, lw, H - 128), out _, "decks");
		content.CustomMinimumSize = new Vector2(lw, (decks.Count + cols) / cols * stepY + 40);
		for (int i = 0; i <= decks.Count; i++)
		{
			var cell = new Vector2(i % cols * (cellW + gx), i / cols * stepY + 56);
			var at = cell + new Vector2((cellW - cw) / 2 - 8, 0);
			var hit = new Control { Position = cell, Size = new Vector2(cellW, ch + 90), MouseFilter = MouseFilterEnum.Pass };
			if (i == 0)
			{
				// NEW DECK first: always in reach without swiping
				content.AddChild(new ColorRect { Position = at, Size = new Vector2(cw, ch), Color = new Color(1, 1, 1, 0.5f), Material = Kit.RoundedMat(cw / ch, 0.06f), MouseFilter = MouseFilterEnum.Ignore });
				Put(content, "+", Title, 60, StoneInk, at + new Vector2(0, ch / 2 - 46), new Vector2(cw, 70), HorizontalAlignment.Center);
				Edged(Fit(content, "NEW DECK", Title, 18, 15, StoneInk, new Rect2(cell.X, at.Y + ch + 16, cellW, 28)), Sheet, 6);
				content.AddChild(hit);
				Click(hit, () => { UiSound(true); NewDeck(); });
				continue;
			}
			var d = decks[i - 1];
			bool on = d == sel;
			DeckStack(content, d, at, ch, on, large: true);
			if (d == Session.Playing) Tag(content, "IN USE", at + new Vector2(cw - 26, -4), GoldC, Ink, 12);
			string nm = d.Name.ToUpperInvariant();
			int fs = 19;   // shrink until the longest word fits: names wrap between words, never inside one
			while (fs > 15 && nm.Split(' ').Max(wd => BodyBold.GetStringSize(wd, HorizontalAlignment.Left, -1, Z(fs)).X) > cellW - 4) fs--;
			int px = Z(fs);   // and until it is two lines: a third lay under the next row's deck
			while (px > 14 && BodyBold.GetMultilineStringSize(nm, HorizontalAlignment.Center, cellW - 4, px).Y > 2.2f * BodyBold.GetHeight(px)) px--;
			Edged(Kit.Put(content, nm, BodyBold, px, on ? new Color(0.45f, 0.26f, 0) : StoneInk, new Vector2(cell.X, at.Y + ch + 16), new Vector2(cellW, 56), HorizontalAlignment.Center, wrap: true), Sheet, 6).MouseFilter = MouseFilterEnum.Ignore;
			content.AddChild(hit);
			Click(hit, () => { if (sel == d) { Edit(); return; } UiSound(false); sel = d; remembered = d; PhoneBuild(); });
		}
	}

	void PDetail()
	{
		detail.SetMeta("dark", true);
		if (sel == null) { NightText(detail, "NO DECKS YET", Title, 36, NightGold, new Rect2(slab.Position.X + 30, slab.GetCenter().Y - 30, slab.Size.X - 60, 60)); return; }
		var d = sel;
		float x0 = slab.Position.X + 38, w = slab.Size.X - 76, ch = w < 460 ? 262 : 382, cw = ch * 0.686f, y = 62;
		DeckStack(detail, d, new Vector2(x0, y), ch, false, large: true);
		float tx = x0 + cw * 1.1f + 24, tw = slab.End.X - 30 - tx;
		// the name is the rename field: tap = keyboard
		Name(new Rect2(tx - 6, y - 4, tw + 6, 65), tw < 200 ? 24 : 32, HorizontalAlignment.Left);
		Hair(detail, new Vector2(tx, y + 60), 90, GoldC);
		float ty = y + 74;
		// one row per count
		foreach (var (k, v) in new[] { ("MAIN", d.Main.Count), ("SIDE", d.Side.Count), ("FUSION", d.Extra.Count) })
		{
			NightText(detail, k, Title, 21, Night2, new Rect2(tx, ty, tw - 44, 40), HorizontalAlignment.Left);
			NightText(detail, Ltr($"{v}"), Title, 26, Night1, new Rect2(tx + tw - 44, ty, 44, 40), HorizontalAlignment.Right);
			ty += 46;
		}
		float sy = y + ch + 14;
		NightText(detail, Kinds(d), Body, 24, Night2, new Rect2(x0, sy, w, 34), HorizontalAlignment.Left);
		if (DeckRules.Problem(d, P) is { } why) NightText(detail, Lang.Duel(why), Body, 24, NightRed, new Rect2(x0, sy + 38, w, 34), HorizontalAlignment.Left);
		// EDIT DECK, and ⋯ for the rest (COPY / EXPORT / DELETE live in its sheet)
		float by = H - M - CH + 6, bx = Math.Max(slab.Position.X + 12, CrackX(by) + 50);
		Solid(detail, new Rect2(bx, by, W - M - CH - 16 - bx, CH), "EDIT DECK", Edit, true, 0.3f);
		var more = new Control { Position = new Vector2(W - M - CH, by), Size = new Vector2(CH, CH) };
		detail.AddChild(more);
		bool hov = false;
		more.Draw += () =>
		{
			var c = new Vector2(CH / 2, CH / 2);
			more.DrawCircle(c, CH / 2 - 1, GoldC); more.DrawCircle(c, CH / 2 - 3, hov ? new Color(0.2f, 0.18f, 0.2f) : new Color(0.09f, 0.082f, 0.11f));
			for (int k = -1; k <= 1; k++) more.DrawCircle(c + new Vector2(k * 14, 0), 4.4f, new Color(0.94f, 0.9f, 0.81f));
		};
		Click(more, () => { UiSound(true); More(); }, h => { hov = h; more.QueueRedraw(); });
	}

	/// The deck's other actions in a sheet: COPY and EXPORT; DELETE apart on the right, and it asks first.
	void More()
	{
		var d = sel!;
		var panel = BottomSheet(d.Name.ToUpperInvariant(), 110 + CH + 60, look: Stuff.Night);
		float w = panel.Size.X - 80, bw = (w - 2 * 16) / 3;
		Solid(panel, new Rect2(40, 110, bw, CH), "COPY", () => { CloseSheet?.Invoke(); CopyDeck(); }, false, 0.3f);
		Solid(panel, new Rect2(40 + bw + 16, 110, bw, CH), "EXPORT", () => { CloseSheet?.Invoke(); Export(); }, false, 0.3f);
		Solid(panel, new Rect2(40 + 2 * (bw + 16), 110, bw, CH), "DELETE", () => { CloseSheet?.Invoke(); Delete(); }, false, 0.3f);
	}
}
