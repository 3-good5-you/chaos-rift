using Godot;

namespace PoC.Game.UI;

/// Replays on a phone (the hall of champions 2026-12-27): the list by day down to the step (swipe, no pages), how many on the step; the chosen one
/// on the screen at night, WATCH on the step under it, RENAME and DELETE above. The rows, the screen and the questions are the PC's (Replays.cs).
public partial class Replays
{
	int keep = -1;

	void PhoneBuild()
	{
		if (keep < 0)
		{
			Rift(0.6f, 0.555f);
			Champions();
			keep = GetChildCount();
		}
		for (int i = GetChildCount() - 1; i >= keep; i--) { var gone = GetChild(i); gone.Name = "Gone"; gone.QueueFree(); }
		CloseSheet = null; rowAt.Clear();
		TopBack(this);
		Ribbons(this, 1);
		float lw = 0.55f * W - M - 30; const float rowH = 104;
		detail = new Control { Size = new Vector2(W, H), MouseFilter = MouseFilterEnum.Ignore };
		detail.SetMeta("dark", true);
		if (all.Count == 0) { None(this, new Rect2(M, Up(122), lw, Up(604) - Up(122))); AddChild(detail); return; }
		sel = Math.Clamp(sel, 0, all.Count - 1);
		var content = TouchScroll(this, new Rect2(M - 16, Up(122), lw + 32, Up(604) - Up(122)), out _, "replays");
		ribbon = RowRibbon(content, new Vector2(lw + 28, rowH - 8));
		RowsSoon(content, all.Count, rowH, "replays", k => { Click(Row(content, k, new Vector2(16, k * rowH), lw, rowH), () => Pick(k)); if (k == sel) Mark(); });
		content.CustomMinimumSize = new Vector2(lw + 32, all.Count * rowH + 8);
		Exact(this, Lang.F("{0} SAVED", all.Count), Award, 24, SilkInk, new Rect2(M + 4, Up(664) - 20, lw - 8, 40), HorizontalAlignment.Left);
		AddChild(detail);
		Mark(); Detail();
	}
}
