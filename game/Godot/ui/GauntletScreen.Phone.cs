using Godot;
using PoC.Engine;

namespace PoC.Game.UI;

/// Gauntlet on a phone (PLAN_ANDROID_SCREENS §3.13, round 1, one layout). Light side: back button + GAUNTLET, the eight
/// floors as a tower (floor 8 on top, floor 1 at the bottom): number, rival face, name, difficulty, the floor's prize.
/// Beaten floors are dimmed with a tick; the next floor is the ink row with gold text. Dark side: the next rival (bust,
/// FLOOR n OF 8, name, difficulty, your LP), what the run pays if it ends now, and DUEL; when the run is over, what it
/// paid and MODES. Dev: `--floor=N` (beaten), `--lost`.
public partial class GauntletScreen
{
	void PhoneBuild(Gauntlet run)
	{
		Rift(0.6f, 0.55f);
		BackChip(this, new Vector2(M, 24), "GAUNTLET", true);
		float lw = 0.55f * W - M - 30;
		Floors(run, new Rect2(M, 124, lw, H - 124 - 20));
		var page = new Control { Size = new Vector2(W, H), MouseFilter = MouseFilterEnum.Ignore };
		page.SetMeta("dark", true);
		AddChild(page);
		Next(page, run);
	}

	/// The tower: one row per floor, the top floor first.
	void Floors(Gauntlet run, Rect2 r)
	{
		int n = run.Order.Length;
		float rh = Math.Min(84, r.Size.Y / n), w = r.Size.X;
		for (int k = 0; k < n; k++)
		{
			int i = n - 1 - k;   // floor i+1
			var o = run.Order[i];
			bool done = i < run.Index, now = i == run.Index && !run.Over;
			var row = new Control { Position = r.Position + new Vector2(0, k * rh), Size = new Vector2(w, rh - 6), MouseFilter = MouseFilterEnum.Ignore };
			AddChild(row);
			float h = row.Size.Y, cy = h / 2;
			row.Draw += () =>
			{
				if (now) row.DrawStyleBox(Box(Ink, default, 0, (int)(h / 2), 8, new Color(0, 0, 0, 0.25f), new Vector2(0, 3)), new Rect2(Vector2.Zero, row.Size));
				else row.DrawLine(new Vector2(h / 2, h + 2), new Vector2(w - h / 2, h + 2), Ink with { A = 0.08f }, 1);
			};
			var fade = new Color(1, 1, 1, done ? 0.45f : 1);
			Color ink = now ? Silver : Ink * fade, gold = now ? GoldLight : GoldDeep * fade;
			if (done) Tag(row, "✓", new Vector2(28, cy), GoldC, Ink, 18);   // a beaten floor: the tick takes the number's place
			else Mid(row, $"{i + 1}", Title, 26, now ? GoldLight : Ink * new Color(1, 1, 1, done ? 0.35f : 0.55f), new Rect2(6, cy - 18, 44, 36));
			Face(row, new Vector2(84, cy), h - 16, o.Rival, now || done, done ? 0.6f : 1);
			var d = Tournament.Get(o.Rival);
			float tx = 84 + h / 2, pw = Math.Min(220, w * 0.32f), tw = w - tx - pw - 20;
			Fit(row, d.Name.ToUpperInvariant(), Title, 20, 15, ink, new Rect2(tx, cy - 30, tw, 30)).HorizontalAlignment = HorizontalAlignment.Left;
			Fit(row, Lang.Tr(o.Tier), Title, 15, 15, Session.TierColor(o.Level) * fade, new Rect2(tx, cy + 2, tw, 24)).HorizontalAlignment = HorizontalAlignment.Left;
			var (dp, cards) = Gauntlet.Floors[Math.Min(i, Gauntlet.Floors.Length - 1)];
			float px = w - pw - 20;
			Fit(row, Lang.F("{0:N0} DP", dp), Title, 20, 15, gold, new Rect2(px, cy - (cards > 0 ? 30 : 15), pw, 30)).HorizontalAlignment = HorizontalAlignment.Right;
			if (cards > 0) Fit(row, cards == 1 ? Lang.Tr("+ 1 CARD") : Lang.F("+ {0} CARDS", cards), Title, 15, 15, gold, new Rect2(px, cy + 2, pw, 24)).HorizontalAlignment = HorizontalAlignment.Right;
		}
	}

	/// The next rival, the prize if the run ends now, DUEL. When the run is over: how it ended and what it paid.
	void Next(Control host, Gauntlet run)
	{
		float x0 = CrackX(H * 0.5f) + 60, w = W - M - x0, y = 40;
		var (dp, cards) = run.Prize;
		string prize = Lang.F("{0:N0} DP", dp) + (cards > 0 ? (cards == 1 ? Lang.Tr("  +  1 card") : Lang.F("  +  {0} cards", cards)) : "");
		float by = y;
		if (run.Current is { } o)
		{
			var d = Tournament.Get(o.Rival);
			float bh = w < 520 ? 220 : 290, bw = bh / 1.35f;
			Pic(host, RivalPanels.Bust(RivalPanels.Of(d)), new Vector2(x0, y), new Vector2(bw, bh)).Material = Kit.RoundedMat(bw / bh, 0.06f);
			float tx = x0 + bw + 26, tw = W - M - tx;
			void Line(string t, Font f, int size, Color c, float dy, float h) => Fit(host, t, f, size, 15, c, new Rect2(tx, y + dy, tw, h)).HorizontalAlignment = HorizontalAlignment.Left;
			Line(Lang.F("FLOOR {0} OF {1}", run.Index + 1, run.Order.Length), Title, 18, GoldLight, 0, 30);
			Line(d.Name.ToUpperInvariant(), Title, 38, Silver, 34, 54);
			Line($"{Lang.Tr(o.Tier)}  ·  {Lang.Tr("LEVEL")} {o.Level}", Title, 20, Session.TierColor(o.Level), 98, 32);
			Line(Lang.F("YOUR LP  {0:N0}", run.Lp), Title, 20, Silver, 140, 32);
			by = y + bh + 24;
		}
		else
		{
			Fit(host, run.Cleared ? "GAUNTLET CLEARED" : "RUN OVER", Title, 44, 22, Silver, new Rect2(x0, y, w, 60)).HorizontalAlignment = HorizontalAlignment.Left;
			Hair(host, new Vector2(x0 + 2, y + 70), 140, GoldC);
			by = y + 96;
		}
		var col = new VBoxContainer { Position = new Vector2(x0, by), Size = new Vector2(w, 0), MouseFilter = MouseFilterEnum.Ignore };
		col.AddThemeConstantOverride("separation", 8);
		host.AddChild(col);
		void Add(string t, Font f, int size, Color c)
		{
			var l = Put(col, t, f, size, c, Vector2.Zero);
			l.CustomMinimumSize = new Vector2(w, 0);
			l.AutowrapMode = TextServer.AutowrapMode.WordSmart;
		}
		if (run.Over)
		{
			Add(run.Index > 0 ? Lang.F("FLOOR {0} BEATEN", run.Index) : Lang.Tr("NO FLOOR BEATEN"), Title, 16, Mist);
			if (run.Index > 0) Add(prize, Title, 22, GoldLight);
			PButton(host, new Rect2(x0, H - M - CH, w, CH), "MODES", false, () => Transition.Go(this, "res://ui/DuelModes.tscn"), main: true);
			return;
		}
		Add(run.Index == 0 ? Lang.Tr("BEAT FLOOR 1 TO WIN YOUR FIRST PRIZE") : Lang.F("IF THE RUN ENDS NOW  ·  FLOOR {0} BEATEN", run.Index).Replace("  ·  ", "\n"), Title, 16, Mist);   // two lines, not a wrap at the dot
		if (run.Index > 0) Add(prize, Title, 22, GoldLight);
		Add("You take the prize of the highest floor you beat. Climb higher, it grows.", Body, 19, Silver);
		PButton(host, new Rect2(x0, H - M - CH, w, CH), "DUEL", false, () => Transition.Go(this, "res://ui/DuelSetup.tscn"), main: true);
	}
}
