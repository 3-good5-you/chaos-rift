using Godot;
using PoC.Engine;

namespace PoC.Game.UI;

/// Tournament on a phone: the PC's painting and bracket (TournamentScreen.cs, `ph`); here only its dark side, where the
/// prize table has no room: it says just what the next win (or your finish) pays.
public partial class TournamentScreen
{
	void PNext(Control host)
	{
		float cx = DarkX, w = DarkW, by = H - M - CH, line = by - 50;
		if (tour.Foe is { } foe)
		{
			Head(host, "NEXT MATCH", Tournament.RoundNames[tour.Round], GoldLight);
			float d = Math.Min(128, w / 3.4f), off = Math.Min(w / 4 + 10, d * 0.78f + 20);
			float y = Pair(host, 116, d, foe.Key, false);
			var pick = new OpponentPick(foe.Key, foe.Deck, foe.Level);
			Fit(host, $"{Lang.Tr(pick.Tier)}  ·  {Lang.Tr("LEVEL")} {foe.Level}", BodyBold, 15, 12, Session.TierColor(foe.Level), new Rect2(cx + 6, y, 2 * off - 12, 24));
			string win = tour.Round == 2 ? Lang.F("Win: champion  ·  {0:N0} DP", Tournament.Ladder[0].Dp) : Lang.F("Win: on to the {0}  ·  {1:N0} DP sure", Lang.Tr(Tournament.RoundNames[tour.Round + 1]), Tournament.Ladder[2 - tour.Round].Dp);
			Fit(host, win, Body, 18, 12, Silver, new Rect2(cx - w / 2, line, w, 36));
			Solid(host, new Rect2(cx - w / 2, by, w, CH), DuelWord, Duel, true, 0.4f);
			return;
		}
		if (tour.Champion == Tournament.You)
		{
			Head(host, "YOU ARE THE", "CHAMPION", GoldLight);
			Rockets(host);
			Face(host, new Vector2(cx, 204), 170, Tournament.You, true);
			Cup(host, new Vector2(cx, H * 0.56f), 170);
		}
		else
		{
			Head(host, Tournament.RoundNames[tour.LostRound], "KNOCKED OUT", Silver);
			float y = Pair(host, 124, Math.Min(120, w / 3.6f), Beater, true);
			OutWords(host, new Rect2(cx - w / 2, y + 8, w, 66), 17);
		}
		if (tour.Place is { } place && !tour.NoPrize)
		{
			var (dp, n, _) = Tournament.Ladder[place];
			if (place == 0) n++;   // the champion also gets the finalist's ace (Results)
			Fit(host, Lang.F("{0:N0} DP", dp) + Cards(n), Title, 24, 15, GoldLight, new Rect2(cx - w / 2, line, w, 38));
		}
		Solid(host, new Rect2(cx - w / 2, by, w, CH), "NEW TOURNAMENT", NewOne, true, 0.33f);
	}
}
