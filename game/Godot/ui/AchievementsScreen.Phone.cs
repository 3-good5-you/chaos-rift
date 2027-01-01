using Godot;
using PoC.Engine;

namespace PoC.Game.UI;

/// Achievements on a phone (the hall of champions 2026-12-27): the two ribbons beside the back button, the list by day down to the step (swipe, no
/// pages), how many are done on the step, the tapped one large in the niche with CLAIM. Dev: `--phonesel=N` (the row shown).
public partial class AchievementsScreen
{
	int keep = -1;   // children from before the phone layout: the hall and the niche stay

	void PhoneBuild()
	{
		if (keep < 0)
		{
			Rift(0.6f, 0.555f);
			Champions();
			niche = Niche(this);
			keep = GetChildCount();
		}
		for (int i = GetChildCount() - 1; i >= keep; i--) if (GetChild(i) is { } gone && gone is not Label { ZIndex: 41 }) { gone.Name = "Gone"; gone.QueueFree(); }   // the rising "+300 DP" stays
		CloseSheet = null; rowAt.Clear(); slides.Clear();
		TopBack(this);
		Ribbons(this, 0);
		var list = Ordered(); float lw = 0.55f * W - M - 30; const float rowH = 104;
		int was = focus == null ? int.TryParse(Demo.Arg("phonesel"), out var s) ? s : 0 : at;   // after CLAIM: the next one in its place
		focus = list[at = Math.Clamp(was, 0, list.Count - 1)];
		var content = TouchScroll(this, new Rect2(M - 16, Up(122), lw + 32, Up(604) - Up(122)), out _, "achievements");
		ribbon = RowRibbon(content, new Vector2(lw + 28, rowH - 8));
		RowsSoon(content, list.Count, rowH, "achievements", k =>
		{
			Click(Row(content, list[k], new Vector2(16, k * rowH), lw, rowH), () => { if (k == at) return; at = k; UiSound(false); Focus(list[k]); });
			if (k == at) Mark(list[k]);
		});
		content.CustomMinimumSize = new Vector2(lw + 32, list.Count * rowH + 8);
		Count(this, new Rect2(M + 4, Up(664) - 20, lw - 8, 40), 24, 300);
		spot = new Control { Size = new Vector2(W, H), MouseFilter = MouseFilterEnum.Ignore };
		spot.SetMeta("dark", true);
		AddChild(spot);
		Focus(focus);
	}
	int at;
}
