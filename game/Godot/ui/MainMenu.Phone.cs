using Godot;
using PoC.Engine;

namespace PoC.Game.UI;

/// Main menu on a phone: the PC's menu with every row a full thumb-high tap band, no QUIT (the Back gesture asks), your profile one big chip top
/// left, the logo top right (shrinks on 16:9), the two cards at the edges as large as they have room. Laid out on the 720-tall canvas whose width
/// follows the phone (Galaxy S23 = 1560, 16:9 = 1280, tablet 4:3 = 1280x960).
public partial class MainMenu
{
	static readonly string[] PhoneMenu = { "Duel", "Decks", "Collection", "Records", "Options" };

	/// STAY brings back what it stood over (an update loading, a question).
	void AskQuit() { under = again; Ask(Lang.Tr("Leave Chaos Rift?"), ("QUIT", () => GetTree().Quit()), ("STAY", Stay)); quitting = true; }
	Action? under; bool quitting;
	void Stay() { quitting = false; var back = under; under = null; CloseToast(); back?.Invoke(); }

	void PhoneBuild()
	{
		float lw = Math.Min(380, W * 0.24f);   // narrower on 16:9 phones, or it runs into DUEL
		Logo(W - M - lw / 2, 22, lw);
		const float step = 95;   // one row = one thumb (84 u minimum) + a gap
		Words(H / 2 + 20 - step * (PhoneMenu.Length - 1) / 2, step);   // the first word stays clear of the achievement pop-up
		You(new Vector2(M - 8, 10), 122, 32, 24, 400);
	}
}
