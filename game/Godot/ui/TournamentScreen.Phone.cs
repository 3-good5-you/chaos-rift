using Godot;
using PoC.Engine;

namespace PoC.Game.UI;

/// Tournament on a phone (PLAN_ANDROID_SCREENS §3.14, round 1, one layout). Light side: back button + TOURNAMENT and
/// the PC bracket itself (Bracket(), its columns sized to the light side, every text at least 15): round names on top,
/// your plate gold with YOU, your rival's with NEXT, your road in gold, the cup at the end. Dark side: NEXT MATCH, the
/// round, you VS them with their difficulty, what winning is worth, DUEL (or NEW TOURNAMENT when it is over).
/// Dev: `--demo --state=new|mid|won|out`.
public partial class TournamentScreen
{
	void PhoneBuild()
	{
		Rift(0.6f, 0.55f);
		BackChip(this, new Vector2(M, 24), "TOURNAMENT", true);
		float lw = 0.55f * W - M - 30;
		Bracket(new Rect2(M, 122, lw, H - 122 - 16), false);
		var page = new Control { Size = new Vector2(W, H), MouseFilter = MouseFilterEnum.Ignore };
		page.SetMeta("dark", true);
		AddChild(page);
		PNext(page);
	}

	/// The next match: the round, you VS them, their difficulty, what a win is worth; DUEL. Over: the result and
	/// NEW TOURNAMENT.
	void PNext(Control host)
	{
		float x0 = CrackX(H * 0.5f) + 60, w = W - M - x0, cx = x0 + w / 2, y = 40;
		Put(host, tour.Foe != null ? "NEXT MATCH" : "RESULT", Title, 16, Mist, new Vector2(x0, y));
		Fit(host, Status, Title, 36, 22, GoldLight, new Rect2(x0, y + 28, w, 52)).HorizontalAlignment = HorizontalAlignment.Left;
		Hair(host, new Vector2(x0 + 2, y + 90), 140, GoldC);
		float by = H - M - CH;
		if (tour.Foe is { } foe)
		{
			float d = w < 520 ? 120 : 150, fy = y + 120, half = w / 2;
			var yb = UI.Cosmetics.Framed(Avatar, P.Frame, d);
			yb.Position = new Vector2(x0 + half / 2 - d / 2, fy);
			host.AddChild(yb);
			Face(host, new Vector2(x0 + half + half / 2, fy + d / 2), d, foe.Key, true);
			Mid(host, "VS", Title, 30, Silver, new Rect2(cx - 40, fy + d / 2 - 24, 80, 48));
			Fit(host, Settings.PlayerName.ToUpperInvariant(), Title, 18, 15, Silver, new Rect2(x0, fy + d + 12, half, 28));
			Fit(host, foe.Name.ToUpperInvariant(), Title, 18, 15, Silver, new Rect2(x0 + half, fy + d + 12, half, 28));
			var pick = new OpponentPick(foe.Key, foe.Deck, foe.Level);
			Fit(host, $"{Lang.Tr(pick.Tier)}  ·  {Lang.Tr("LEVEL")} {foe.Level}", Title, 16, 15, Session.TierColor(foe.Level), new Rect2(x0 + half, fy + d + 42, half, 26));
			int next = Math.Min(2, tour.Round + 1);
			string win = tour.Round == 2 ? Lang.F("Win: champion  ·  {0:N0} DP", Tournament.Ladder[0].Dp) : Lang.F("Win: on to the {0}  ·  {1:N0} DP sure", Lang.Tr(Tournament.RoundNames[next]), Tournament.Ladder[2 - tour.Round].Dp);
			var l = Put(host, win, Body, 19, Mist, new Vector2(x0, fy + d + 84), new Vector2(w, 0));
			l.AutowrapMode = TextServer.AutowrapMode.WordSmart;
			PButton(host, new Rect2(x0, by, w, CH), "DUEL", false, () => Transition.Go(this, "res://ui/DuelSetup.tscn"), main: true);
		}
		else
		{
			if (tour.Place is { } place)
			{
				var (dp, cards, _) = Tournament.Ladder[place];
				if (place == 0) cards++;   // the champion also gets the finalist's ace (Results)

				Put(host, Lang.Tr(Tournament.PlaceNames[place]), Title, 18, Silver, new Vector2(x0, y + 120));
				Put(host, Lang.F("{0:N0} DP", dp) + (cards == 1 ? Lang.Tr("  +  1 card") : Lang.F("  +  {0} cards", cards)), Title, 22, GoldLight, new Vector2(x0, y + 152));
			}
			PButton(host, new Rect2(x0, by, w, CH), "NEW TOURNAMENT", false, () => { Session.Tour = new Tournament(new Rng((ulong)Session.Rng.Int(1 << 30))); Transition.Go(this, "res://ui/Tournament.tscn"); }, main: true);
		}
	}
}
