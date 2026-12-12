using Godot;
using PoC.Engine;

namespace PoC.Game.UI;

/// Duel modes on a phone (PLAN_ANDROID_SCREENS §3.3, LOCKED 2026-12-06 as round-2 variant A): the PC words on the
/// rift, one full-width tap band per mode, the picked one gold with a diamond. A tap picks a mode and shows it on the
/// dark side (name, rule, today's line, reward); tapping the picked one again, or PLAY, goes. Dev: `--pick=N` (0-8).
public partial class DuelModes
{
	static int psel;
	Control page = null!;
	readonly List<Action> redraw = new();

	void PhoneBuild()
	{
		if (int.TryParse(Demo.Arg("pick"), out var pk)) psel = Math.Clamp(pk, 0, Items.Length - 1);
		Rift(0.5f, 0.44f);
		BackChip(this, new Vector2(M, 24), "DUEL", true);
		page = new Control { Size = new Vector2(W, H), MouseFilter = MouseFilterEnum.Ignore };
		page.SetMeta("dark", true);
		AddChild(page);
		Words(0.44f * W - M - 30);
		Show(psel);
	}

	void Show(int k)
	{
		psel = k;
		foreach (var c in page.GetChildren()) c.QueueFree();
		foreach (var f in redraw) f();
		Detail(page, Items[k]);
	}

	/// A tap: the picked one goes, another one is picked.
	void Tap(int k)
	{
		if (psel == k) { UiSound(true); PhoneGo(); return; }
		UiSound(false);
		Show(k);
	}

	/// The PC words on the rift, one full-width tap band per mode; the picked one gold, with a diamond.
	void Words(float lw)
	{
		float y0 = 124, step = (H - y0 - 20) / Items.Length;
		int fs = step < 70 ? 30 : 36;
		var pip = Pip(this, Vector2.Zero, 12);
		for (int i = 0; i < Items.Length; i++)
		{
			int k = i;
			var band = new Control { Position = new Vector2(0, y0 + i * step), Size = new Vector2(lw + M + 20, step) };
			AddChild(band);
			var l = Put(band, Items[i].Name, Title, fs, Ink, new Vector2(M + 48, (step - Z(fs) * 1.3f) / 2), new Vector2(lw - 48, Z(fs) * 1.3f));
			l.PivotOffset = new Vector2(0, Z(fs) * 0.65f);
			redraw.Add(() =>
			{
				bool on = psel == k;
				l.AddThemeColorOverride("font_color", on ? GoldDeep : Ink * new Color(1, 1, 1, 0.6f));
				l.Scale = on ? new Vector2(1.12f, 1.12f) : Vector2.One;
				if (on) pip.Position = band.Position + new Vector2(M + 12, step / 2 - 14);
			});
			Click(band, () => Tap(k));
		}
	}

	void PhoneGo() => OnChoose(psel);

	/// The picked mode: name, gold hairline, rule, today's extra line, reward; PLAY at the bottom.
	void Detail(Control host, Modes.Info m)
	{
		float x0 = CrackX(H * 0.5f) + 60, w = W - M - x0, y = 40;
		Fit(host, m.Name, Title, 44, 22, Silver, new Rect2(x0, y, w, 60)).HorizontalAlignment = HorizontalAlignment.Left;
		Hair(host, new Vector2(x0 + 2, y + 70), 140, GoldC);
		// rule, today's line, reward: stacked by a VBox so wrapped lines push the next one down
		var col = new VBoxContainer { Position = new Vector2(x0, y + 96), Size = new Vector2(w, 0), MouseFilter = MouseFilterEnum.Ignore };
		col.AddThemeConstantOverride("separation", 10);
		host.AddChild(col);
		void Add(string t, Font f, int size, Color c, float gap = 0)
		{
			if (gap > 0) col.AddChild(new Control { CustomMinimumSize = new Vector2(0, gap) });
			var l = Put(col, t, f, size, c, Vector2.Zero);
			l.CustomMinimumSize = new Vector2(w, 0);
			l.AutowrapMode = TextServer.AutowrapMode.WordSmart;
		}
		// no Hamachi on a phone: LAN means the same Wi-Fi
		Add(m.Name == "LAN DUEL" ? "Duel a friend on the same Wi-Fi." : m.Line, Body, w < 560 ? 22 : 24, Silver);
		if (Extra(m) is { Length: > 0 } ex) Add(ex, m.Mode == GameMode.Limited ? Body : Title, m.Mode == GameMode.Limited ? 20 : 18, Mist, 12);
		Add("REWARD", Title, 16, Mist, 14);
		Add(m.Ready ? Lang.Tr(m.Reward).ToUpperInvariant() : "COMING NEXT", Title, 20, m.Ready ? GoldLight : Mist);
		if (m.Ready) PButton(host, new Rect2(x0, H - M - CH, w, CH), "PLAY", false, PhoneGo, main: true);
	}
}
