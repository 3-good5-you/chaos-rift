using Godot;
using PoC.Engine;

namespace PoC.Game.UI;

/// Decks on a phone (PLAN_ANDROID_SCREENS §3.7, round 1): the Records pattern. Light side: back button + YOUR DECKS,
/// IMPORT beside it, your decks as cases in one swipe grid with NEW DECK first. A tap picks a deck (no hover on a
/// phone); tapping the picked one again, or EDIT DECK, opens the Deck Builder. Dark side: cover, name (tap = rename),
/// IN USE, counts, what keeps it from being played; EDIT DECK + a ⋯ button whose sheet holds COPY / EXPORT / DELETE
/// (delete asks), so nothing destructive sits beside the main button. Dev: `--fakedecks` (6 made-up decks, not saved),
/// `--state=more` (the ⋯ sheet open).
public partial class DeckSelect
{
	int keep = -1;

	void PhoneBuild()
	{
		if (keep < 0)
		{
			keep = GetChildCount();
			if (OS.GetCmdlineUserArgs().Contains("--fakedecks")) Fake();
		}
		for (int i = GetChildCount() - 1; i >= keep; i--) GetChild(i).QueueFree();
		CloseSheet = null;
		Rift(0.6f, 0.55f);
		float lw = 0.55f * W - M - 30;
		BackChip(this, new Vector2(M, 24), "DECKS", true);
		PButton(this, new Rect2(M + lw - 220, 24, 220, CH), "IMPORT", true, Import);
		PGrid(lw);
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
		var content = TouchScroll(this, new Rect2(M, 128, lw, H - 128), out _);
		content.CustomMinimumSize = new Vector2(lw, (decks.Count + cols) / cols * stepY + 40);
		for (int i = 0; i <= decks.Count; i++)
		{
			var cell = new Vector2(i % cols * (cellW + gx), i / cols * stepY + 56);
			var at = cell + new Vector2((cellW - cw) / 2 - 8, 0);
			var hit = new Control { Position = cell, Size = new Vector2(cellW, ch + 90), MouseFilter = MouseFilterEnum.Pass };
			if (i == 0)
			{
				// NEW DECK first: always in reach without swiping
				content.AddChild(new ColorRect { Position = at, Size = new Vector2(cw, ch), Color = Ink * new Color(1, 1, 1, 0.06f), Material = Kit.RoundedMat(cw / ch, 0.06f), MouseFilter = MouseFilterEnum.Ignore });
				Put(content, "+", Title, 60, Graphite, at + new Vector2(0, ch / 2 - 46), new Vector2(cw, 70), HorizontalAlignment.Center);
				Fit(content, "NEW DECK", Title, 18, 15, Graphite, new Rect2(cell.X, at.Y + ch + 16, cellW, 28));
				content.AddChild(hit);
				Click(hit, () => { UiSound(true); NewDeck(); });
				continue;
			}
			var d = decks[i - 1];
			bool on = d == sel;
			if (d == Session.Playing) Fit(content, "IN USE", Title, 15, 15, GoldDeep, new Rect2(cell.X, at.Y - 48, cellW, 26));
			Case(content, d, at, cw, on);
			string nm = d.Name.ToUpperInvariant();
			int fs = 19;   // shrink until the longest word fits: names wrap between words, never inside one
			while (fs > 15 && nm.Split(' ').Max(wd => BodyBold.GetStringSize(wd, HorizontalAlignment.Left, -1, Z(fs)).X) > cellW - 4) fs--;
			var l = Put(content, nm, BodyBold, fs, on ? GoldDeep : Ink, new Vector2(cell.X, at.Y + ch + 16), new Vector2(cellW, 56), HorizontalAlignment.Center);
			l.AutowrapMode = TextServer.AutowrapMode.WordSmart;
			content.AddChild(hit);
			Click(hit, () => { if (sel == d) { Edit(); return; } UiSound(false); sel = d; remembered = d; PhoneBuild(); });
		}
	}

	void PDetail()
	{
		var host = new Control { Size = new Vector2(W, H), MouseFilter = MouseFilterEnum.Ignore };
		host.SetMeta("dark", true);
		AddChild(host);
		float x0 = CrackX(H * 0.5f) + 60, w = W - M - x0, y = 40;
		if (sel == null) { Put(host, "NO DECKS YET", Title, 30, Silver, new Vector2(x0, H * 0.4f)); return; }
		var d = sel;
		float ch = w < 520 ? 250 : 300, cw = ch * 0.686f;
		int cover = d.CoverCard();
		if (cover >= 0) Card(host, Db.Get(cover), new Vector2(x0 + cw / 2, y + ch / 2), ch, 0, 1f, large: true);
		float tx = x0 + cw + 26, tw = W - M - tx;
		// the name is the rename field: tap = keyboard
		var name = new LineEdit { Text = d.Name, Position = new Vector2(tx - 6, y - 4), Size = new Vector2(tw + 6, 60), Flat = true, MaxLength = 24, SelectAllOnFocus = true, VirtualKeyboardEnabled = true };
		// the whole name shows: on a narrower column (16:10 tablet, 2026-12-17: "YUGI START") it takes a smaller size
		int ns = tw < 300 ? 26 : 32;
		while (ns > 18 && Title.GetStringSize(d.Name, HorizontalAlignment.Left, -1, ns).X > tw - 12) ns--;
		name.AddThemeFontOverride("font", Title); name.AddThemeFontSizeOverride("font_size", ns);
		name.AddThemeColorOverride("font_color", Silver); name.AddThemeColorOverride("caret_color", Silver);
		name.TextChanged += t => { if (t.Trim().Length > 0) { d.Name = t.Trim(); Session.Save(); } };
		name.TextSubmitted += _ => name.ReleaseFocus();
		name.FocusExited += () => Callable.From(() => { if (IsInstanceValid(this) && IsInsideTree()) PhoneBuild(); }).CallDeferred();
		host.AddChild(name);
		float ty = y + 62;
		if (d == Session.Playing) { Put(host, "IN USE", Title, 18, GoldLight, new Vector2(tx, ty)); }
		ty += 40;
		var main = d.Main.Select(Db.Get).ToList();
		// one row per count: the name left, the number right (names and numbers never stack into each other)
		void Stat(string k, string v, float at, float x, float ww)
		{
			Fit(host, k, Thin, 18, 15, Mist, new Rect2(x, at, ww - 90, 34)).HorizontalAlignment = HorizontalAlignment.Left;
			Put(host, Ltr(v), Title, 24, Silver, new Vector2(x, at + 3), new Vector2(ww, 36), HorizontalAlignment.Right);
		}
		Stat("MAIN", $"{d.Main.Count}", ty, tx, tw); ty += 44;
		Stat("SIDE", $"{d.Side.Count}", ty, tx, tw); ty += 44;
		Stat("FUSION", $"{d.Extra.Count}", ty, tx, tw);
		float sy = Math.Max(ty + 56, y + ch + 22);
		Fit(host, "MONSTER · SPELL · TRAP", Thin, 18, 15, Mist, new Rect2(x0, sy, w, 30)).HorizontalAlignment = HorizontalAlignment.Left;
		Put(host, ($"{main.Count(c => c.IsMonster)}  ·  {main.Count(c => c.IsSpell)}  ·  {main.Count(c => c.IsTrap)}"), Title, 24, Silver, new Vector2(x0, sy + 34));
		if (DeckRules.Problem(d, P) is { } why)
			Fit(host, Lang.Duel(why), Body, 18, 15, new Color(1f, 0.6f, 0.55f), new Rect2(x0, sy + 80, w, 28)).HorizontalAlignment = HorizontalAlignment.Left;
		// EDIT DECK, and ⋯ for the rest (COPY / EXPORT / DELETE live in its sheet)
		float by = H - M - CH;
		PButton(host, new Rect2(x0, by, w - CH - 16, CH), "EDIT DECK", false, Edit, main: true);
		var more = new Control { Position = new Vector2(W - M - CH, by), Size = new Vector2(CH, CH) };
		host.AddChild(more);
		bool hov = false;
		more.Draw += () =>
		{
			var c = new Vector2(CH / 2, CH / 2);
			more.DrawCircle(c, CH / 2 - 2, hov ? GoldC with { A = 0.25f } : new Color(0, 0, 0, 0.45f));
			more.DrawArc(c, CH / 2 - 2, 0, Mathf.Tau, 48, Silver with { A = 0.28f }, 1.5f, true);
			for (int k = -1; k <= 1; k++) more.DrawCircle(c + new Vector2(k * 13, 0), 4, Silver);
		};
		Click(more, () => { UiSound(true); More(); }, h => { hov = h; more.QueueRedraw(); });
	}

	/// The deck's other actions in a sheet: COPY and EXPORT; DELETE apart on the right, and it asks first.
	void More()
	{
		var d = sel!;
		var panel = BottomSheet(d.Name.ToUpperInvariant(), 110 + CH + 60);
		float w = panel.Size.X - 80, bw = (w - 2 * 16) / 3;
		PButton(panel, new Rect2(40, 110, bw, CH), "COPY", false, () => { CloseSheet?.Invoke(); CopyDeck(); });
		PButton(panel, new Rect2(40 + bw + 16, 110, bw, CH), "EXPORT", false, () => { CloseSheet?.Invoke(); Export(); });
		PButton(panel, new Rect2(40 + 2 * (bw + 16), 110, bw, CH), "DELETE", false, () => { CloseSheet?.Invoke(); Delete(); });
	}
}
