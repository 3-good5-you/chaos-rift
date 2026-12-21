using Godot;
using PoC.Engine;

namespace PoC.Game.UI;

/// Options tabs (PLAN_ANDROID_SCREENS §3.6, LOCKED 2026-12-06 as round-1 variant A; the PC uses it too since 2.6): a tab
/// rail on the light side, the open tab's rows on the dark side, each a name over an 84 u switch or slider
/// (RiftMenu.Touch.cs). Phone: PROFILE, GAME, SOUND, GRAPHICS, TOUCH. PC: PROFILE, GAME, SOUND, SYSTEM (SCREEN, SAVE
/// FILE + SYNC, UPDATES); GRAPHICS / TOUCH only drive the phone. RESET PROGRESS ends PROFILE (phone) / SYSTEM (PC). The
/// unbuilt placeholder rows (TEXT SIZE, HAND, HAND CARD TAP, FIELD WORLDS, CUT-INS) were removed 2026-12-10. Dev: `--phonetab=GAME`.
public partial class OptionsScreen
{
	static PRow FieldWorldsRow => new("FIELD WORLDS", new[] { "OFF", "ON" }, () => Settings.FieldWorlds ? 1 : 0, i => Settings.FieldWorlds = i == 1);

	PRow[] Section(string s) => s switch
	{
		"GAME" => new PRow[]
		{
			new("LANGUAGE", Lang.All.Select(l => l.Name).ToArray(), () => Lang.Index, i => { Lang.Set(Lang.All[i].Code); Session.Save(); Transition.Go(this, "res://ui/Options.tscn"); }),
			new("DUEL SPEED", Settings.Speeds.Select(x => x.Name).ToArray(), () => Settings.Speed, i => Settings.Speed = i),
			new("RESPONSES", Settings.ResponseModes, () => Settings.Responses, i => Settings.Responses = i),
		},
		"SOUND" => new PRow[]
		{
			new("MUSIC", GetF: () => Settings.Music, SetF: v => { Settings.Music = v; Settings.Apply(false); }),
			new("SOUND", GetF: () => Settings.Sound, SetF: v => { Settings.Sound = v; Settings.Apply(false); }),
		},
		"GRAPHICS" => new[]
		{
			new PRow("QUALITY", Settings.QualityModes, () => Settings.Quality, i => Settings.Quality = i),
			new PRow("FRAME RATE", Settings.FrameRates, () => Settings.FrameRate, i => Settings.FrameRate = i),
			new PRow("FPS COUNTER", new[] { "OFF", "ON" }, () => Settings.ShowFps ? 1 : 0, i => Settings.ShowFps = i == 1),
			FieldWorldsRow,
		},
		"TOUCH" => new PRow[] { new("VIBRATION", Settings.HapticModes, () => Settings.Haptics, i => { Settings.Haptics = i; Settings.Buzz(40); }) },
		"SAVE FILE" => TouchInput.Phone
			? new PRow[] { new("SAVE FILE", new[] { "EXPORT", "IMPORT" }, () => -1, i => { if (i == 0) ExportSave(); else ImportSave(); }) }
			: new PRow[] { new("SAVE FILE", new[] { "EXPORT", "IMPORT", "SYNC" }, () => -1, i => { if (i == 0) ExportSave(); else if (i == 1) ImportSave(); else SyncSave(); }) },
		"SYSTEM" => new PRow[] { new("SCREEN", new[] { "FULLSCREEN", "WINDOW" }, () => Settings.Fullscreen ? 0 : 1, i => { Settings.Fullscreen = i == 0; Settings.Apply(); }), FieldWorldsRow },
		"RESET" => new PRow[] { new("RESET PROGRESS", new[] { "START OVER" }, () => -1, _ => AskReset()) },
		_ => Array.Empty<PRow>(),
	};

	/// Your picture (tap = choose), your name (tap = keyboard), RENAME / PICTURE / FRAME as real buttons.
	void ProfileBlock(Control host, Vector2 at, float w, bool light)
	{
		const float d = 128;
		var pic = Cosmetics.Framed(Avatar, P.Frame, d);
		pic.Position = at;
		host.AddChild(pic);
		var hit = new Control { Position = at, Size = new Vector2(d, d) };
		host.AddChild(hit);
		Click(hit, Pictures);
		var name = new LineEdit { Text = Settings.PlayerName, Position = at + new Vector2(d + 20, 6), Size = new Vector2(w - d - 20, 60), Flat = true, MaxLength = Settings.NameMax, SelectAllOnFocus = true, VirtualKeyboardEnabled = true };
		name.AddThemeFontOverride("font", Title); name.AddThemeFontSizeOverride("font_size", 36);
		name.AddThemeColorOverride("font_color", light ? Ink : Silver); name.AddThemeColorOverride("caret_color", light ? Ink : Silver);
		name.TextChanged += t => { if (t.Trim().Length > 0) Settings.PlayerName = t.Trim(); };
		name.TextSubmitted += _ => name.ReleaseFocus();
		name.FocusExited += () => { name.Text = Settings.PlayerName; Session.Save(); };
		host.AddChild(name);
		Put(host, Lang.F("{0:N0} DP", P.Dp), BodyBold, 20, (light ? Ink : Silver) * new Color(1, 1, 1, 0.6f), at + new Vector2(d + 22, 70));
		float bw = (w - 2 * 14) / 3, by = at.Y + d + 24;
		var acts = new (string, Action)[] { ("RENAME", () => name.GrabFocus()), ("PICTURE", Pictures), ("FRAME", Frames) };
		for (int i = 0; i < 3; i++) PButton(host, new Rect2(at.X + i * (bw + 14), by, bw, CH), acts[i].Item1, light, acts[i].Item2);
	}


	static string[] Tabs => TouchInput.Phone ? new[] { "PROFILE", "GAME", "SOUND", "GRAPHICS", "TOUCH" } : new[] { "PROFILE", "GAME", "SOUND", "SYSTEM" };
	int tab = 1;

	void TabBuild()
	{
		Rift(0.34f, 0.28f);
		tab = Math.Max(0, Array.IndexOf(Tabs, Demo.Arg("phonetab", "GAME").ToUpperInvariant()));
		BackChip(this, new Vector2(M, 24), "OPTIONS", true);
		float tw = Math.Min(320, 0.28f * W - M - 40), y0 = 150;
		var page = new Control { Size = new Vector2(W, H), MouseFilter = MouseFilterEnum.Ignore };
		page.SetMeta("dark", true);
		AddChild(page);
		var tabCtl = new List<Action>();
		void Open(int t)
		{
			tab = t;
			foreach (var c in page.GetChildren()) c.QueueFree();
			foreach (var f in tabCtl) f();
			float x0 = Math.Max(0.34f * W + 90, 0.42f * W), w = Math.Min(W - M - x0, 860);
			Put(page, Tabs[t], Title, 40, Silver, new Vector2(x0, 40));
			Hair(page, new Vector2(x0 + 2, 96), 140, GoldC);
			// the rows in a swipe list: GRAPHICS ran off the bottom of the screen (phone test 2026-12-10)
			var list = TouchScroll(page, new Rect2(x0 - 10, 118, w + 20, H - 118), out _);
			float end;
			if (Tabs[t] == "PROFILE")
			{
				ProfileBlock(list, new Vector2(10, 12), w, false);
				end = 12 + 128 + 24 + CH + 30;
				if (TouchInput.Phone) end = Stack(list, Section("SAVE FILE").Concat(Section("RESET")).ToArray(), new Vector2(10, end), w, false);
			}
			else if (Tabs[t] == "SYSTEM")
			{
				end = Stack(list, Section("SYSTEM").Concat(Section("SAVE FILE")).ToArray(), new Vector2(10, 10), w, false);
				end = Updates(list, new Vector2(10, end), w);
				end = Stack(list, Section("RESET"), new Vector2(10, end), w, false);
			}
			else if (Tabs[t] == "GAME" && TouchInput.Phone)   // phone: no SYSTEM tab, so UPDATES sits under the game rows
			{
				end = Stack(list, Section("GAME"), new Vector2(10, 10), w, false);
				end = Updates(list, new Vector2(10, end), w);
			}
			else end = Stack(list, Section(Tabs[t]), new Vector2(10, 10), w, false);
			list.CustomMinimumSize = new Vector2(w + 20, end + 30);
		}
		for (int i = 0; i < Tabs.Length; i++)
		{
			int k = i;
			var r = new Control { Position = new Vector2(M, y0 + i * (CH + 14)), Size = new Vector2(tw, CH) };
			AddChild(r);
			var l = Put(r, Tabs[i], Title, 22, Ink, new Vector2(34, Z(22) * 0.12f), new Vector2(tw - 34, CH));
			l.VerticalAlignment = VerticalAlignment.Center;
			r.Draw += () => { if (tab == k) r.DrawStyleBox(Box(Ink, default, 0, (int)(CH / 2), 8, new Color(0, 0, 0, 0.25f), new Vector2(0, 3)), new Rect2(Vector2.Zero, r.Size)); };
			tabCtl.Add(() => { r.QueueRedraw(); l.AddThemeColorOverride("font_color", tab == k ? GoldLight : Ink * new Color(1, 1, 1, 0.7f)); });
			Click(r, () => { if (tab != k) { UiSound(false); Open(k); } });
		}
		Open(tab);
		TouchChanged = () => { if (tab == 0) Open(0); };
	}
}
