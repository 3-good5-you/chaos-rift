using Godot;
using PoC.Engine;

namespace PoC.Game.UI;

/// Challenges on a phone (PLAN_ANDROID_SCREENS §3.12, round 1, one layout): the locked DUEL look (words on the rift).
/// Light side: back button + CHALLENGES, SOLVED n / m; the puzzles as numbered words in one swipe list, a full-width tap
/// band each; solved ones carry a gold ✓, the picked one is gold with a diamond. A tap picks one and shows it; tapping it
/// again, or START, plays it. Dark side: name, goal, the limit, THEIR LP, YOUR HAND as cards, reward / SOLVED; START or
/// PLAY AGAIN. Dev: `--pick=N`.
public partial class ChallengeSelect
{
	Control page = null!;
	readonly List<Action> redraw = new();

	void PhoneBuild()
	{
		int first = Array.FindIndex(Puzzles.All, z => !P.Solved.Contains(z.Id));
		sel = int.TryParse(Demo.Arg("pick"), out var pk) ? Math.Clamp(pk, 0, Puzzles.All.Length - 1) : first < 0 ? 0 : first;
		Rift(0.5f, 0.44f);
		BackChip(this, new Vector2(M, 24), "CHALLENGES", true);
		float lw = 0.44f * W - M - 30;
		Put(this, Lang.F("SOLVED {0} / {1}", Puzzles.All.Count(z => P.Solved.Contains(z.Id)), Puzzles.All.Length), Title, 16, GoldDeep, new Vector2(M + 4, 122));
		page = new Control { Size = new Vector2(W, H), MouseFilter = MouseFilterEnum.Ignore };
		page.SetMeta("dark", true);
		AddChild(page);
		List(lw);
		PShow(sel);
	}

	void PShow(int i)
	{
		sel = i;
		foreach (var c in page.GetChildren()) c.QueueFree();
		foreach (var f in redraw) f();
		Detail(page, Puzzles.All[i]);
	}

	/// The puzzles as words on the rift, 64 u bands in a swipe list (11 don't fit 720 u at a size you can tap).
	void List(float lw)
	{
		const float step = 64, y0 = 156;
		var content = TouchScroll(this, new Rect2(0, y0, lw + M + 20, H - y0), out var scroll);
		var pip = Pip(content, Vector2.Zero, 12);
		for (int i = 0; i < Puzzles.All.Length; i++)
		{
			int k = i;
			var z = Puzzles.All[i];
			var band = new Control { Position = new Vector2(0, i * step), Size = new Vector2(lw + M + 20, step) };
			content.AddChild(band);
			// long names shrink to fit beside the tick, never run under it
			var l = Fit(band, $"{i + 1:00}   {Lang.Tr(z.Name)}", Title, 28, 15, Ink, new Rect2(M + 48, 6, lw - 48 - 44, step - 12));
			l.HorizontalAlignment = HorizontalAlignment.Left;
			if (P.Solved.Contains(z.Id)) Tag(band, "✓", new Vector2(M + lw - 16, step / 2), GoldC, Ink, 15);
			redraw.Add(() =>
			{
				bool on = sel == k;
				l.AddThemeColorOverride("font_color", on ? GoldDeep : Ink * new Color(1, 1, 1, 0.6f));
				if (on) pip.Position = band.Position + new Vector2(M + 12, step / 2 - 14);
			});
			Click(band, () => { if (sel == k) { UiSound(true); OnChoose(k); return; } UiSound(false); PShow(k); });
		}
		content.CustomMinimumSize = new Vector2(lw, Puzzles.All.Length * step + 20);
		int at = sel;
		Callable.From(() => { if (IsInstanceValid(scroll)) scroll.ScrollVertical = (int)Math.Max(0, at * step - 2 * step); }).CallDeferred();
	}

	/// The picked puzzle: name, goal, limit, their LP, your hand as cards, the reward; START / PLAY AGAIN.
	void Detail(Control host, Puzzles.Puzzle z)
	{
		float x0 = CrackX(H * 0.5f) + 60, w = W - M - x0, y = 40;
		Fit(host, z.Name, Title, 40, 22, Silver, new Rect2(x0, y, w, 56)).HorizontalAlignment = HorizontalAlignment.Left;
		Hair(host, new Vector2(x0 + 2, y + 64), 140, GoldC);
		var col = new VBoxContainer { Position = new Vector2(x0, y + 84), Size = new Vector2(w, 0), MouseFilter = MouseFilterEnum.Ignore };
		col.AddThemeConstantOverride("separation", 6);
		host.AddChild(col);
		Label Add(string t, Font f, int size, Color c)
		{
			var l = Put(col, t, f, size, c, Vector2.Zero);
			l.CustomMinimumSize = new Vector2(w, 0);
			l.AutowrapMode = TextServer.AutowrapMode.WordSmart;
			return l;
		}
		Add(z.Goal, Body, 22, Silver);
		Add(z.Limit, Title, 17, GoldLight);
		Add($"{Lang.Tr("THEIR LP")}  {Ltr($"{z.TheirLp:N0}")}", Title, 20, Silver);
		// your hand: the cards as big as the room between the text and the foot allows
		// your hand sits on the reward line; the text above wraps freely
		float by = H - M - CH, ch = Math.Min(200, by - 44 - (y + 84 + 160)), cw = ch * 0.686f, top = by - 44 - ch - 28;
		Put(host, "YOUR HAND", Title, 15, Mist, new Vector2(x0, top - 6));
		float gap = Math.Min(16, (w - z.Hand.Length * cw) / Math.Max(1, z.Hand.Length - 1));
		for (int j = 0; j < z.Hand.Length; j++)
		{
			var d = Db.Get(Db.Canon(Db.Named(z.Hand[j]).Idx));
			Card(host, d, new Vector2(x0 + j * (cw + gap) + cw / 2, top + 28 + ch / 2), ch, 0, 0.8f);
		}
		bool solved = P.Solved.Contains(z.Id);
		Fit(host, solved ? Lang.Tr("SOLVED") : Lang.F("REWARD  {0} DP", z.Dp), Title, 18, 15, GoldLight, new Rect2(x0, by - 34, w, 28)).HorizontalAlignment = HorizontalAlignment.Left;
		int k = sel;
		PButton(host, new Rect2(x0, by, w, CH), solved ? "PLAY AGAIN" : "START", false, () => OnChoose(k), main: true);
	}
}
