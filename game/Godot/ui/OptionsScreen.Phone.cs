using Godot;
using PoC.Engine;

namespace PoC.Game.UI;

/// The tabs and rows of Options, PC and phone (the clock tower, 2026-12-27): each row a name and its control beside it, on narrow phones and tablets the name
/// above it. Every tab has its own side at night: PROFILE your picture in the tower clock, GAME (PC) an hourglass, SOUND the bell, TOUCH the pendulum.
/// Nothing scrolls. Dev: `--phonetab=GAME`, `--state=pictures|frames|upd4|upd5|reset|resethold`.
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

	static string[] Tabs => TouchInput.Phone ? new[] { "PROFILE", "GAME", "SOUND", "GRAPHICS", "TOUCH" } : new[] { "PROFILE", "GAME", "SOUND", "SYSTEM" };
	int tab = 1;
	/// The tab the next visit opens on (back from WHAT'S NEW).
	internal static string? OpenAt;

	/// The night side: left and right end of what stands there, its middle, the gears' tops. `Tight`: no room for a name beside its control.
	float X0 => TouchInput.Phone ? CrackX(0) + 58 : 770 * Sx;
	float X1 => TouchInput.Phone ? W - 42 : W - 140 * Sx;
	float Mid_ => (X0 + X1) / 2;
	float Foot => Up(TouchInput.Phone ? 612 : 950);
	static bool Phone => TouchInput.Phone;
	bool Tight => Phone && W < 1450;

	int nameSize;
	/// One size for every row's name on every tab: the longest word of them fits its column (a long name goes on to a second line).
	int NameSize(float w)
	{
		if (nameSize > 0) return nameSize;
		var names = Tabs.SelectMany(t => Section(t)).Concat(Section("SAVE FILE")).Concat(Section("RESET")).Select(r => r.Name).Append("UPDATES").SelectMany(n => Lang.Tr(n).Split(' '));
		return nameSize = OneSize(names, Award, w, Phone ? 26 : 28, 18);
	}

	/// A row at `y` (its control's middle): the name, then `ctl` in what is left. Returns nothing: rows stand where the painting has room.
	void Row(Control page, float y, string name, Action<Rect2> ctl, float h = CH, float ctlW = 0)
	{
		if (Tight)
		{
			var a = Edged(Kit.Put(page, name, Award, Math.Min(24, NameSize(X1 - X0)), Night1, new Vector2(X0, y - h / 2 - 36), new Vector2(X1 - X0, 34), HorizontalAlignment.Left, wrap: true), NightEdge, 7); a.VerticalAlignment = VerticalAlignment.Center;
			ctl(new Rect2(X0, y - h / 2, X1 - X0, h)); return;
		}
		float cw = ctlW > 0 ? ctlW : Phone ? 640 : 650 * Sx, lw = X1 - cw - X0 - 24;
		var l = Edged(Kit.Put(page, name, Award, NameSize(X1 - (Phone ? 640 : 650 * Sx) - X0 - 24), Night1, new Vector2(X0, y - 50), new Vector2(lw, 100), HorizontalAlignment.Left, wrap: true), NightEdge, 7); l.VerticalAlignment = VerticalAlignment.Center;
		ctl(new Rect2(X1 - cw, y - h / 2, cw, h));
	}
	void Row(Control page, float y, PRow row)
	{
		if (row.Ch == null) { Row(page, y, row.Name, r => RackSlider(page, r, row), 130, X1 - X0 - (Phone ? 180 : 250)); return; }
		Row(page, y, row.Name, r =>
		{
			if (row.Get!() < 0) Keys(page, r, row);
			else if (row.Ch.SequenceEqual(new[] { "OFF", "ON" })) GearSwitch(page, r, row);
			else RailChoice(page, r, row);
		});
	}
	/// An action row (EXPORT | IMPORT | SYNC): plates side by side; a single one is only as wide as the others' row needs.
	void Keys(Control page, Rect2 r, PRow row)
	{
		int n = row.Ch!.Length; const float gap = 14; float h = Phone ? CH : 70, w = n == 1 ? Math.Min(300, r.Size.X) : (r.Size.X - gap * (n - 1)) / n, x = n == 1 ? r.End.X - w : r.Position.X;
		int size = OneSize(row.Ch, Award, w - 24, 23, 18); for (int i = 0; i < n; i++) { int k = i; EnamelKey(page, new Rect2(x + i * (w + gap), r.GetCenter().Y - h / 2, w, h), row.Ch[i], () => row.Set!(k), size); }
	}

	/// Your picture in the tower clock (a press = choose), your name (a press = change it), your DP; RENAME, PICTURE, FRAME.
	void Profile(Control page)
	{
		var acts = new Action[3]; acts[1] = Pictures; acts[2] = Frames; var words = new[] { "RENAME", "PICTURE", "FRAME" }; string dp = Lang.F("{0:N0} DP", P.Dp);
		void Face(Vector2 mid, float r)
		{
			TowerFace(page, mid, r); float d = r * 1.472f; var pic = Cosmetics.Framed(Avatar, P.Frame, d); pic.Position = mid - new Vector2(d, d) / 2; page.AddChild(pic);
			var hit = new Control { Position = mid - new Vector2(r, r) * 0.62f, Size = new Vector2(r, r) * 1.24f, TooltipText = "PICTURE" }; page.AddChild(hit); Click(hit, () => { UiSound(true); Pictures(); }, on => { if (on) UiSound(false); });
		}
		if (!Phone)
		{
			float k = Math.Min(Sx, Sy); Face(new Vector2(Mid_, Up(392)), 292 * k);
			var name = NameField(page, Settings.PlayerName, new Rect2(Mid_ - 330, Up(728), 660, 66), 44, HorizontalAlignment.Center); name.MaxLength = Settings.NameMax; acts[0] = () => name.GrabFocus();
			name.AddThemeStyleboxOverride("focus", new StyleBoxEmpty()); name.AddThemeColorOverride("selection_color", new Color(0.66f, 0.863f, 0.91f)); name.AddThemeColorOverride("font_selected_color", Enamel); name.AddThemeConstantOverride("caret_width", 3);
			var field = new Panel { Position = name.Position + new Vector2(60, 0), Size = new Vector2(540, 66), Visible = false, MouseFilter = MouseFilterEnum.Ignore }; page.AddChild(field); page.MoveChild(field, name.GetIndex());
			field.AddThemeStyleboxOverride("panel", Box(Silk0, Gold1, 7, 8, 8, new Color(0, 0.05f, 0.08f, 0.45f), new Vector2(0, 4)));
			void Typing(bool on) { field.Visible = on; name.AddThemeColorOverride("font_color", on ? Enamel : NightGold); name.AddThemeColorOverride("caret_color", Enamel); name.AddThemeConstantOverride("outline_size", on ? 0 : 9); }
			name.TextChanged += t => { if (t.Trim().Length > 0) Settings.PlayerName = t.Trim(); };
			name.FocusEntered += () => Typing(true); name.FocusExited += () => { Session.Save(); if (!IsInstanceValid(field) || field.IsQueuedForDeletion()) return; Typing(false); name.Text = Settings.PlayerName; };   // another tab opened while typing: the field is gone
			NightText(page, dp, Body, 27, Night1, new Rect2(Mid_ - 300, Up(808) - 8, 600, 36));
			float bw = Math.Min(268, (X1 - X0 - 48) / 3), x = Mid_ - bw * 1.5f - 24; int one = OneSize(words, Award, bw - 24, 23, 18); for (int i = 0; i < 3; i++) EnamelKey(page, new Rect2(x + i * (bw + 24), Up(900) - 39, bw, 78), words[i], acts[i], one);
			return;
		}
		acts[0] = () => NamePrompt("YOUR NAME", Settings.PlayerName, t => { Settings.PlayerName = t; Session.Save(); if (tab == 0) Open(0); }, Settings.NameMax);
		float cw = Math.Clamp((X1 - X0) * 0.5f, 300, 488), cx = X1 - cw, room = cx - 40 - X0, R = Math.Min(188 * H / 720, room / 2 - 6), mx = X0 + room / 2; if (W >= 1450) mx = Math.Min(mx, X0 + 196); float top = Math.Max(26, (Foot - 2 * R - 140) / 2);
		Face(new Vector2(mx, top + 14 + R), R); float ny = top + 2 * R + 44;
		int had = page.GetChildCount(); Slides(page, Settings.PlayerName, Award, 40, NightGold, new Rect2(mx - room / 2, ny, room, 48), HorizontalAlignment.Center, edge: NightEdge);
		page.GetChild(had).AutoTranslateMode = AutoTranslateModeEnum.Disabled;   // a player may be called SOUND
		NightText(page, dp, Body, 26, Night1, new Rect2(mx - room / 2, ny + 46, room, 34));
		var tap = new Control { Position = new Vector2(mx - room / 2, ny), Size = new Vector2(room, 84) }; page.AddChild(tap); Click(tap, acts[0]);
		// the buttons in their column, SAVE FILE and RESET PROGRESS named above theirs
		const float gap = 14, head = 46; float y = Math.Max(24, (Foot - (4 * CH + gap + 2 * head)) / 2 - 6), half = (cw - gap) / 2; int size = OneSize(words.Skip(1).Concat(Section("SAVE FILE")[0].Ch!), Award, half - 24, 23, 18);   // one size for the whole column
		void Name(string s) { NightText(page, s, Award, 24, Night1, new Rect2(cx, y, cw, head), HorizontalAlignment.Left); y += head; }
		EnamelKey(page, new Rect2(cx, y, cw, CH), words[0], acts[0], size); y += CH + gap; for (int i = 1; i < 3; i++) EnamelKey(page, new Rect2(cx + (i - 1) * (half + gap), y, half, CH), words[i], acts[i], size); y += CH;
		foreach (var row in Section("SAVE FILE").Concat(Section("RESET"))) { Name(row.Name); float w = (cw - gap * (row.Ch!.Length - 1)) / row.Ch.Length; for (int i = 0; i < row.Ch.Length; i++) { int k = i; EnamelKey(page, new Rect2(cx + i * (w + gap), y, w, CH), row.Ch[i], () => row.Set!(k), size); } y += CH; }
	}

	Action<int> open = null!;
	void Open(int t) => open(t);

	void TabBuild()
	{
		Rift(Phone ? 0.352f : 0.345f, Phone ? 0.307f : 0.295f); ClockTower();
		tab = Math.Max(0, Array.IndexOf(Tabs, OpenAt ?? Demo.Arg("phonetab", "GAME").ToUpperInvariant())); OpenAt = null;
		TopBack(this, "OPTIONS");
		var page = new Control { Size = new Vector2(W, H), MouseFilter = MouseFilterEnum.Ignore };
		page.SetMeta("dark", true);
		AddChild(page);
		var mark = PlateTabs(this, Tabs, tab, t => Open(t));
		open = t =>
		{
			tab = t; mark(t); foreach (var c in page.GetChildren()) c.QueueFree(); updHost = null; float k = Math.Min(Sx, Sy), four = (Foot - 36) / 4;
			float Line(int i) => Tight ? 36 + i * four + 36 + CH / 2 : Up(92 + i * 130);   // a phone's rows, four at most
			switch (Tabs[t])
			{
				case "PROFILE": Profile(page); break;
				case "GAME":
					var game = Section("GAME");
					if (Phone) { for (int i = 0; i < game.Length; i++) Row(page, Line(i), game[i]); Row(page, Line(3), "UPDATES", r => Updates(page, r)); break; }
					Piece(page, "glass", new Vector2(640, 480), new Vector2(320, 415), new Vector2(Mid_, Up(458)), k);
					for (int i = 0; i < game.Length; i++) Row(page, Up(600 + i * 132), game[i]); break;
				case "SOUND":
					if (Phone) Piece(page, "bell", new Vector2(700, 600), new Vector2(350, 100), new Vector2(Mid_, Up(46)), 0.63f * H / 720); else Piece(page, "bell", new Vector2(700, 600), new Vector2(350, 100), new Vector2(Mid_, Up(100)), k);
					var sound = Section("SOUND"); for (int i = 0; i < 2; i++) Row(page, Phone ? Up(Tight ? 400 + i * 160 : 392 + i * 136) : Up(640 + i * 170), sound[i]); break;
				case "TOUCH":
					var swing = Piece(page, "swing", new Vector2(160, 330), new Vector2(80, 4), new Vector2(Mid_, Up(20)), H / 720); swing.PivotOffset = new Vector2(80, 4) * H / 720; swing.Rotation = -0.2f;
					var tw = swing.CreateTween().SetLoops(); foreach (float a in new[] { 0.2f, -0.2f }) tw.TweenProperty(swing, "rotation", a, 1.0).SetTrans(Tween.TransitionType.Sine).SetEase(Tween.EaseType.InOut);
					Row(page, Up(Tight ? 480 : 466), Section("TOUCH")[0]); break;
				case "SYSTEM":
					var sys = Section("SYSTEM").Concat(Section("SAVE FILE")).ToArray(); for (int i = 0; i < sys.Length; i++) Row(page, Up(176 + i * 164), sys[i]);
					Row(page, Up(176 + 3 * 164), "UPDATES", r => Updates(page, r)); Row(page, Up(176 + 4 * 164), Section("RESET")[0]); break;
				default: var rows = Section(Tabs[t]); for (int i = 0; i < rows.Length; i++) Row(page, Line(i), rows[i]); break;
			}
		};
		Open(tab);
		TouchChanged = () => { if (tab == 0) Open(0); };
	}
}
