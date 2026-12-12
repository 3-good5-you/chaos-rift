using Godot;
using PoC.Engine;

namespace PoC.Game.UI;

/// Achievements on a phone (PLAN_ANDROID_SCREENS §3.11, LOCKED 2026-12-06): ACHIEVEMENTS | REPLAYS beside the back
/// button, the list in the light (swipe, no pages; ready ones first with a gold edge), the tapped one large in the dark
/// with CLAIM. Dev: `--phonesel=N` (the row shown).
public partial class AchievementsScreen
{
	List<Achievements.Def> Ordered() => Achievements.All.OrderBy(a => Achievements.Ready(a, P, Decks) ? 0 : Achievements.Claimed(a, P) ? 2 : 1).ToList();
	float Frac(Achievements.Def a) => Math.Min(1, Achievements.Progress(a, P, Decks) / (float)a.Goal);
	int sel = -1, keep = -1;   // sel -1 = not chosen yet; keep = children from before the phone layout

	void PhoneBuild()
	{
		if (sel == -1) sel = int.TryParse(Demo.Arg("phonesel"), out var s) ? s : 0;
		if (keep < 0) keep = GetChildCount();
		for (int i = GetChildCount() - 1; i >= keep; i--) GetChild(i).QueueFree();
		CloseSheet = null;
		PhoneA();
	}

	void PhoneClaim(Achievements.Def a)
	{
		if (!Achievements.Claim(a, P, Decks)) return;
		Session.Save();
		Flash(a.Kind == Achievements.Prize.Dp ? Lang.F("+{0} DP", a.Dp) : PrizeName(a));
		CloseSheet?.Invoke();
		PhoneBuild();
	}

	/// Under a prize: its name, +DP, what it takes, then CLAIM, YOURS or the progress bar. Returns the y under it.
	float PrizeText(Control host, Achievements.Def a, Rect2 r)
	{
		bool done = Achievements.Done(a, P, Decks);
		string pn = PrizeName(a).Replace("  ", " ");
		float nh = Title.GetMultilineStringSize(Lang.Tr(pn), HorizontalAlignment.Center, r.Size.X, Z(24)).Y;   // wraps: measure before placing the lines under it
		Put(host, pn, Title, 24, done ? GoldLight : Silver, r.Position, new Vector2(r.Size.X, nh), HorizontalAlignment.Center).AutowrapMode = TextServer.AutowrapMode.WordSmart;
		float y = r.Position.Y + nh + 6;
		if (a.Kind != Achievements.Prize.Dp) { Mid(host, Lang.F("+ {0:N0} DP", a.Dp), Title, 18, Mist, new Rect2(r.Position.X, y, r.Size.X, 28)); y += 32; }
		Mid(host, a.Desc, Body, 20, Mist, new Rect2(r.Position.X, y, r.Size.X, 30)); y += 44;
		float bw = Math.Min(360, r.Size.X), bx = r.Position.X + (r.Size.X - bw) / 2;
		if (Achievements.Ready(a, P, Decks)) PButton(host, new Rect2(bx, y, bw, CH), "CLAIM", false, () => PhoneClaim(a), main: true);
		else if (Achievements.Claimed(a, P)) Mid(host, "✓  " + Lang.Tr("YOURS"), Title, 22, GoldLight, new Rect2(r.Position.X, y + 20, r.Size.X, 34));
		else
		{
			Plate(host, new Rect2(bx, y + 10, bw, 10), Box(new Color(1, 1, 1, 0.12f), default, 0, 99));
			if (Frac(a) > 0) Plate(host, new Rect2(bx, y + 10, Math.Max(10, bw * Frac(a)), 10), Box(GoldLight, default, 0, 99));
			Mid(host, Progress(a), Title, 18, Mist, new Rect2(r.Position.X, y + 30, r.Size.X, 30));
		}
		return y + CH;
	}

	/// One list row (104 u): medal, name, what it takes; on the right the progress, READY, or ✓.
	void Row(Control host, Achievements.Def a, Rect2 r, bool light, bool on, Action tap)
	{
		bool done = Achievements.Done(a, P, Decks), ready = Achievements.Ready(a, P, Decks);
		var ink = light ? Ink : Silver;
		var root = new Control { Position = r.Position, Size = r.Size };
		host.AddChild(root);
		root.Draw += () =>
		{
			if (on) root.DrawStyleBox(Box(light ? new Color(0, 0, 0, 0.06f) : new Color(1, 1, 1, 0.07f), default, 0, 18), new Rect2(Vector2.Zero, r.Size - new Vector2(0, 8)));
			if (ready) root.DrawStyleBox(Box(GoldC, default, 0, 99), new Rect2(0, 16, 5, r.Size.Y - 40));
			root.DrawLine(new Vector2(0, r.Size.Y - 4), new Vector2(r.Size.X, r.Size.Y - 4), ink with { A = 0.08f }, 1);
		};
		float cy = (r.Size.Y - 8) / 2, right = 180;
		Medal(root, new Vector2(52, cy), 72, a, done);
		Put(root, a.Name, Title, 20, done ? (light ? GoldDeep : GoldLight) : ink, new Vector2(104, cy - 36), new Vector2(r.Size.X - 104 - right, 34)).ClipText = true;
		Fit(root, a.Desc, Body, 18, 15, ink * new Color(1, 1, 1, 0.65f), new Rect2(104, cy + 4, r.Size.X - 104 - right, 30)).HorizontalAlignment = HorizontalAlignment.Left;   // shrinks on 16:9, never cut
		var rr = new Rect2(r.Size.X - right, cy - 18, right - 16, 36);
		if (ready) { Plate(root, rr, Box(GoldC, default, 0, 99)); Mid(root, "CLAIM", Title, 16, Ink, rr); }
		else if (Achievements.Claimed(a, P)) Mid(root, "✓", Title, 26, light ? GoldDeep : GoldLight, rr);
		else Fit(root, Progress(a), Title, 18, 15, ink * new Color(1, 1, 1, 0.7f), rr);
		Click(root, tap);
	}

	/// The ACHIEVEMENTS | REPLAYS switch beside the back button.
	void Head(float w)
	{
		BackChip(this, new Vector2(M, 24), "", true);
		Seg(this, new Rect2(M + CH + 20, 24, w, CH), new PRow("", new[] { "ACHIEVEMENTS", "REPLAYS" }, () => 0, i => { if (i == 1) Transition.Go(this, "res://ui/Replays.tscn"); }), true);
	}

	void PhoneA()
	{
		Rift(0.6f, 0.55f);
		float lw = 0.55f * W - M - 30;
		Head(Math.Min(560, lw - CH - 20));
		var all = Achievements.All;
		int done = all.Count(a => Achievements.Done(a, P, Decks));
		Put(this, Lang.F("{0} OF {1} DONE", done, all.Length), Title, 18, Graphite, new Vector2(M + 4, 128));
		Plate(this, new Rect2(M + 4, 162, lw - 8, 8), Box(new Color(0, 0, 0, 0.1f), default, 0, 99));
		Plate(this, new Rect2(M + 4, 162, Math.Max(8, (lw - 8) * done / all.Length), 8), Box(GoldDeep, default, 0, 99));
		var list = Ordered();
		sel = Math.Clamp(sel, 0, list.Count - 1);
		var content = TouchScroll(this, new Rect2(M, 186, lw, H - 186), out _);
		for (int i = 0; i < list.Count; i++) { int k = i; Row(content, list[i], new Rect2(0, i * 104, lw, 104), true, i == sel, () => { sel = k; UiSound(false); PhoneBuild(); }); }
		content.CustomMinimumSize = new Vector2(lw, list.Count * 104 + 20);
		// the chosen one, large in the dark
		var a = list[sel];
		float x0 = CrackX(H * 0.5f) + 60, x1 = W - M, cx = (x0 + x1) / 2;
		var spotC = new Control { Size = new Vector2(W, H), MouseFilter = MouseFilterEnum.Ignore };
		AddChild(spotC);
		float ph = a.Kind == Achievements.Prize.Mat ? 170 : a.Kind == Achievements.Prize.Frame ? 200 : 260;
		PrizeArt(spotC, new Vector2(cx, 40 + 130), ph, a, Achievements.Done(a, P, Decks));
		PrizeText(spotC, a, new Rect2(x0, 330, x1 - x0, 300));
	}
}
