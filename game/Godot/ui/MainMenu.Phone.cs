using Godot;
using PoC.Engine;

namespace PoC.Game.UI;

/// Main menu on a phone (PLAN_ANDROID_SCREENS §3.2, LOCKED 2026-12-06 as round-1 variant A): the PC's words on the rift,
/// each row a full thumb-high tap band (600 x 100), no QUIT (the Back gesture asks), the profile as one big chip bottom
/// left, the logo top right (shrinks on 16:9), two cards at the edges. Laid out on the 720-tall canvas whose width
/// follows the phone (Galaxy S23 = 1560, 16:9 = 1280, tablet 4:3 = 1280x960).
public partial class MainMenu
{
	static readonly string[] PhoneMenu = { "Duel", "Decks", "Collection", "Records", "Options" };

	void AskQuit() => Ask(Lang.Tr("Leave Chaos Rift?"), ("QUIT", () => GetTree().Quit()), ("STAY", CloseToast));

	/// Your picture, name and DP as one capsule you can tap (opens Options, where name / picture / frame live).
	void ProfileChip(Vector2 at, bool light, float w = 380)
	{
		const float h = 88;
		var root = new Control { Position = at, Size = new Vector2(w, h) };
		AddChild(root);
		bool hov = false;
		var face = new Control { Size = root.Size, MouseFilter = MouseFilterEnum.Ignore };
		root.AddChild(face);
		face.Draw += () => face.DrawStyleBox(Box(hov ? GoldC with { A = 0.22f } : light ? new Color(1, 1, 1, 0.7f) : new Color(0, 0, 0, 0.45f),
			(light ? Ink : Silver) with { A = 0.3f }, 1.5f, (int)(h / 2), 6, new Color(0, 0, 0, light ? 0.12f : 0.4f), new Vector2(0, 3)), new Rect2(0, 0, w, h));
		var pic = Cosmetics.Framed(Avatar, P.Frame, 68);
		pic.Position = new Vector2(10, 10);
		root.AddChild(pic);
		var ink = light ? Ink : Silver;
		Put(root, Settings.PlayerName.ToUpperInvariant(), Title, 24, ink, new Vector2(94, 14), new Vector2(w - 110, 32)).ClipText = true;
		Put(root, Lang.F("{0:N0} DP", P.Dp), BodyBold, 20, ink * new Color(1, 1, 1, 0.6f), new Vector2(95, 48));
		Click(root, () => { UiSound(true); Transition.Go(this, "res://ui/Options.tscn"); }, on => { hov = on; face.QueueRedraw(); });
	}

	void PhoneBuild()
	{
		Rift(0.6f, 0.46f);
		bgRect = (ColorRect)GetChild(GetChildCount() - 1);
		float lw = Math.Min(380, W * 0.24f);   // narrower on 16:9 phones, or it runs into DUEL
		Logo(W - M - lw / 2, 22, lw);
		const float step = 100;   // one row = one thumb (84 u minimum) + a gap
		float y0 = H / 2 - step * (PhoneMenu.Length - 1) / 2 - 20;
		for (int i = 0; i < PhoneMenu.Length; i++)
		{
			float yPx = y0 + i * step, y = yPx / H;
			float cx = Mathf.Lerp(Top, Bottom, y) * W;
			var l = T(this, PhoneMenu[i].ToUpperInvariant(), Title, MenuSize, new Vector2(cx - 400, yPx - MenuSize * 0.75f), new Vector2(800, MenuSize * 1.5f), HorizontalAlignment.Center, 0.9f);
			var band = new Control { Position = new Vector2(cx - 300, yPx - step / 2), Size = new Vector2(600, step) };   // the tap area: the whole row, not the word
			AddChild(band);
			Hook(band, i);
			rows.Add((l, y));
		}
		ProfileChip(new Vector2(M, H - M - 88), true);
		cardSpots = new[] { (new Vector2(W * 0.16f, H * 0.42f), H * 0.5f, -0.055f), (new Vector2(W - 200, H * 0.66f), H * 0.46f, 0.055f) };
	}

	/// First launch on a phone: the four starters in a row sized to the screen. Tap one: it lifts, its name turns gold,
	/// and TAKE THIS DECK appears (a tap no longer commits at once: on glass a stray touch would). Dev: `--starter [--pick=N]`.
	void PStarter(Control host)
	{
		Mid(host, "CHOOSE YOUR STARTER DECK", Title, 34, Silver, new Rect2(M, 40, W - 2 * M, 50));
		Hair(host, new Vector2(W / 2 - 100, 96), 200, GoldC);
		int n = DeckRules.Starters.Length, sel = -1;
		float ch = Math.Min(H * 0.47f, 0.9f * (W - 2 * M - (n - 1) * 90) / n / 0.686f), cw = ch * 0.686f;   // 16:9: room for the names at the edges
		float gap = Math.Min(90, (W - 2 * M - n * cw) / (n - 1)), cy = 130 + ch / 2;
		var cards = new List<(Control card, Label name, Vector2 at)>();
		Control? take = null;
		var pip = Pip(host, new Vector2(-50, 0), 8);
		void Pick(int k)
		{
			sel = k;
			for (int i = 0; i < n; i++)
			{
				var (c, l, at) = cards[i];
				Ink_.Only(this, c).TweenProperty(c, "position:y", at.Y - (i == k ? 16 : 0), 0.18);
				l.AddThemeColorOverride("font_color", i == k ? GoldLight : Silver);
				c.Modulate = i == k ? Colors.White : new Color(0.5f, 0.5f, 0.55f);   // darker, not see-through (the menu is behind)
			}
			pip.Position = new Vector2(cards[k].at.X + cw / 2 - 8, cy + ch / 2 + 62);
			take ??= PButton(host, new Rect2(W / 2 - 220, H - M - CH, 440, CH), "TAKE THIS DECK", false, () => { if (sel >= 0) TakeStarter(sel); }, main: true);
		}
		for (int i = 0; i < n; i++)
		{
			int k = i;
			var (name, key) = DeckRules.Starters[i];
			var (main, extra) = Db.Deck(key);
			var cover = Db.Get(new Deck(name, main, extra).CoverCard());
			float cx = W / 2 - (n - 1) * (cw + gap) / 2 + i * (cw + gap);
			var card = Card(host, cover, new Vector2(cx, cy), ch, (i - 1.5f) * 0.02f, 1f, large: true);
			var l = Fit(host, name.ToUpperInvariant(), Title, 18, 15, Silver, new Rect2(cx - cw / 2 - gap / 2 + 4, cy + ch / 2 + 18, cw + gap - 8, 28));
			cards.Add((card, l, card.Position));
			var hit = new Control { Position = new Vector2(cx - cw / 2 - gap / 2, cy - ch / 2 - 20), Size = new Vector2(cw + gap, ch + 90) };
			host.AddChild(hit);
			Click(hit, () => { UiSound(false); if (sel == k) TakeStarter(k); else Pick(k); });
		}
		if (int.TryParse(Demo.Arg("pick"), out var pk)) Pick(Math.Clamp(pk, 0, n - 1));
	}
}
