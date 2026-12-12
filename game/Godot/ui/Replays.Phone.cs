using Godot;
using PoC.Engine;

namespace PoC.Game.UI;

/// Replays on a phone (PLAN_ANDROID_SCREENS §3.11, LOCKED 2026-12-06): the list in the light (swipe, no pages), the
/// chosen one in the dark: the rival, how it ended, WATCH; RENAME and DELETE below. DELETE asks first. Dev: `--fakereplays` copies your first replay to 8 made-up ones.
public partial class Replays
{
	int keep = -1;

	void PhoneBuild()
	{
		if (keep < 0)
		{
			keep = GetChildCount();
			if (OS.GetCmdlineUserArgs().Contains("--fakereplays") && all.Count > 0) Fake();
		}
		for (int i = GetChildCount() - 1; i >= keep; i--) GetChild(i).QueueFree();
		CloseSheet = null;
		PhoneA();
	}

	/// Sample data only: copies of the first replay against other rivals, so a full list can be judged.
	void Fake()
	{
		var (path, _) = all[0];
		var who = new[] { ("kaiba", "Kaiba", 1, "Match 2"), ("joey", "Joey", 0, "Regular"), ("pegasus", "Pegasus", 0, "Tournament"), ("mai", "Mai", 1, "Chaos"), ("jaden", "Jaden", 0, "Gauntlet"), ("bakura", "Bakura", -1, "Regular"), ("marik", "Marik", 0, "Match 3") };
		for (int i = 0; i < who.Length; i++)
		{
			if (Replay.Load(path) is not { } r) return;
			(r.Rival, r.Them, r.Winner, r.Mode) = who[i];
			r.Reason = r.Winner == 1 ? "LP reached 0" : r.Winner == -1 ? "both players reached 0 LP" : i == 2 ? "Exodia" : "deck out";
			r.Turns = 9 + i * 3; r.When = $"2026-12-0{5 - i / 2} {20 - i}:{i * 7:00}"; r.Name = i == 2 ? "Final vs Pegasus" : "";
			all.Add((path, r));
		}
	}

	RivalPanels.Rival? RivalOf(Replay r) => Session.Roster.FirstOrDefault(x => x.File == r.Rival);
	Texture2D? Face(Replay r) => RivalOf(r) is { } rv ? RivalPanels.FaceTex(rv) : Lan.TheirAvatar;

	void PhoneWatch(Replay r) => Watch(r);

	void PhoneRename((string Path, Replay R) e) => NamePrompt("RENAME THIS REPLAY", e.R.Title, name =>
	{
		e.R.Name = name;
		try { e.R.Write(e.Path); } catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { GD.PrintErr(ex.Message); }
		PhoneBuild();
	});

	/// DELETE asks first: it goes to the recycle bin, but on a phone there is no bin to look in.
	void PhoneDelete((string Path, Replay R) e)
	{
		CloseSheet?.Invoke();
		Ask(Lang.F("Delete \"{0}\"?", e.R.Title), ("DELETE", () => { CloseToast(); if (OS.MoveToTrash(e.Path) == Error.Ok) { all.Remove(e); PhoneBuild(); } }), ("KEEP", CloseToast));
	}

	/// A round rival face with a gold ring when you won.
	void FaceDisc(Control host, Vector2 c, float d, Replay r)
	{
		var ring = new ColorRect { Position = c - new Vector2(d, d) / 2, Size = new Vector2(d, d), Color = r.Winner == 0 ? GoldC : Silver * new Color(1, 1, 1, 0.3f), Material = Kit.RoundedMat(1, 0.5f), MouseFilter = MouseFilterEnum.Ignore };
		host.AddChild(ring);
		Pic(host, Face(r), c - new Vector2(d, d) / 2 + new Vector2(3, 3), new Vector2(d - 6, d - 6)).Material = Kit.RoundedMat(1, 0.5f);
	}

	/// "Match 2" → MATCH 2 in the game language; the rest are GameMode names (REGULAR, CHAOS…), TOURNAMENT or LAN.
	static string ModeName(string m) => m.StartsWith("Match ") ? $"{Lang.Tr("MATCH")} {m[6..]}" : Lang.Tr(m.ToUpperInvariant());

	/// Its name, or VS + rival in the game language. Dates stay left-to-right (isolated) inside Arabic lines.
	static string Name(Replay r) => (r.Name.Length > 0 ? r.Name : $"{Lang.Tr("VS")} {r.Them}").ToUpperInvariant();
	static string When(Replay r) => Ltr(r.When);

	string Meta(Replay r) => $"{Res(r)}  ·  {ModeName(r.Mode)}  ·  {When(r)}";

	void Row(Control host, (string Path, Replay R) e, Rect2 r, bool light, bool on, Action tap)
	{
		var rp = e.R;
		var ink = light ? Ink : Silver;
		var root = new Control { Position = r.Position, Size = r.Size };
		host.AddChild(root);
		root.Draw += () =>
		{
			if (on) root.DrawStyleBox(Box(light ? new Color(0, 0, 0, 0.06f) : new Color(1, 1, 1, 0.07f), default, 0, 18), new Rect2(Vector2.Zero, r.Size - new Vector2(0, 8)));
			root.DrawLine(new Vector2(0, r.Size.Y - 4), new Vector2(r.Size.X, r.Size.Y - 4), ink with { A = 0.08f }, 1);
		};
		float cy = (r.Size.Y - 8) / 2, right = 20;
		FaceDisc(root, new Vector2(52, cy), 72, rp);
		Put(root, Name(rp), Title, 20, on ? (light ? GoldDeep : GoldLight) : ink, new Vector2(104, cy - 36), new Vector2(r.Size.X - 104 - right, 34)).ClipText = true;
		Put(root, Meta(rp), Body, 18, ink * new Color(1, 1, 1, 0.65f), new Vector2(104, cy + 4), new Vector2(r.Size.X - 104 - right, 30)).ClipText = true;
		Click(root, tap);
	}

	/// The chosen replay in a box: rival bust, VS line, result, turns; then WATCH and the two quiet buttons.
	void Detail(Control host, (string Path, Replay R) e, Rect2 box)
	{
		var r = e.R;
		float x = box.Position.X, w = box.Size.X, y = box.Position.Y;
		if (RivalOf(r) is { } rv)
		{
			float bh = w < 760 ? 170 : 220, bw = bh / 1.35f;
			var b = Pic(host, RivalPanels.Bust(rv), new Vector2(x, y), new Vector2(bw, bh));
			b.Material = Kit.RoundedMat(bw / bh, 0.08f);
			x += bw + 30; w -= bw + 30;
		}
		// shrink to fit, never cut (Fit falls back to the narrow body font)
		void Line(string t, Font f, int size, Color c, float dy, float h) => Fit(host, t, f, size, 15, c, new Rect2(x, y + dy, w, h)).HorizontalAlignment = HorizontalAlignment.Left;
		Line(Name(r), Title, 34, Silver, 0, 50);
		Line($"{r.You.ToUpperInvariant()}  {Lang.Tr("VS")}  {r.Them.ToUpperInvariant()}", Title, 20, Mist, 56, 34);
		Line($"{Res(r)}  ·  {Lang.Tr(r.Reason)}", Title, 20, r.Winner == 0 ? GoldLight : Mist, 96, 34);
		Line(Lang.F("{0}  ·  {1} turns", ModeName(r.Mode), r.Turns), Body, 18, Mist, 136, 30);
		Line(When(r), Body, 18, Mist, 168, 30);
		float by = box.End.Y - CH * 2 - 16, bx = box.Position.X, fw = box.Size.X;
		if (r.Plays()) PButton(host, new Rect2(bx, by, fw, CH), "WATCH", false, () => PhoneWatch(r), main: true);
		else Put(host, "Saved by an older version: cards have changed since, so it can't be played back.", Body, 18, Mist, new Vector2(bx, by), new Vector2(fw, CH)).AutowrapMode = TextServer.AutowrapMode.WordSmart;
		float hw = (fw - 16) / 2;
		PButton(host, new Rect2(bx, by + CH + 16, hw, CH), "RENAME", false, () => PhoneRename(e));
		PButton(host, new Rect2(bx + hw + 16, by + CH + 16, hw, CH), "DELETE", false, () => PhoneDelete(e));
	}

	bool Empty(Control host, Vector2 at, bool light)
	{
		if (all.Count > 0) return false;
		Put(host, "NO REPLAYS YET", Title, 28, light ? Graphite : Silver, at);
		Put(host, "After a duel, press SAVE REPLAY on the results screen.", Body, 20, light ? Graphite : Mist, at + new Vector2(0, 50));
		return true;
	}

	void Head(float w)
	{
		BackChip(this, new Vector2(M, 24), "", true);
		Seg(this, new Rect2(M + CH + 20, 24, w, CH), new PRow("", new[] { "ACHIEVEMENTS", "REPLAYS" }, () => 1, i => { if (i == 0) Transition.Go(this, "res://ui/Achievements.tscn"); }), true);
	}

	void PhoneA()
	{
		Rift(0.6f, 0.55f);
		float lw = 0.55f * W - M - 30;
		Head(Math.Min(560, lw - CH - 20));
		if (Empty(this, new Vector2(M + 10, 170), true)) return;
		sel = Math.Clamp(sel, 0, all.Count - 1);
		Put(this, Lang.F("{0} SAVED", all.Count), Title, 18, Graphite, new Vector2(M + 4, 128));
		var content = TouchScroll(this, new Rect2(M, 170, lw, H - 170), out _);
		for (int i = 0; i < all.Count; i++) { int k = i; Row(content, all[i], new Rect2(0, i * 104, lw, 104), true, i == sel, () => { sel = k; UiSound(false); PhoneBuild(); }); }
		content.CustomMinimumSize = new Vector2(lw, all.Count * 104 + 20);
		var dark = new Control { Size = new Vector2(W, H), MouseFilter = MouseFilterEnum.Ignore };
		dark.SetMeta("dark", true);
		AddChild(dark);
		float x0 = CrackX(H * 0.5f) + 60;
		Detail(dark, all[sel], new Rect2(x0, 40, W - M - x0, H - 80));
	}
}
