using Godot;
using PoC.Engine;

namespace PoC.Game.UI;

/// Main menu (Chaos Rift; the open sky since 2026-12-27, kit RiftMenu.Sky.cs): two cards drawn at random from the whole pool on every visit, one in
/// the day, one in the night, each side's sky in its card's main colour. The words stand on the rift; the picked one shines gold in an opening of it.
/// The logo top right, your profile top left (click it for Options), a gold cup by RECORDS while a prize waits. Questions and the starter pick
/// are of the same sky. The first time the menu opens in a session the loading intro plays: the Yu-Gi-Oh! logo in the void, "Chaos Rift" rises,
/// the rift tears down the screen, the light floods in, the logo morphs to the top right.
/// `-- --intro` forces the intro; `-- --seed=N` fixes the two cards (screenshots).
public partial class MainMenu : RiftMenu
{
	/// Holo-foil shimmer over a rival's card art (rival select, LAN lobby).
	public const string Foil = @"shader_type canvas_item;
uniform vec4 tint : source_color = vec4(0.4, 0.15, 0.6, 1.0);
uniform float phase = 0.0;
vec3 hue(float h) { return clamp(abs(fract(h + vec3(0.0, 0.6667, 0.3333)) * 6.0 - 3.0) - 1.0, 0.0, 1.0); }
float hash(vec2 p) { return fract(sin(dot(p, vec2(41.3, 289.1))) * 43758.5); }
void fragment() {
  vec2 px = TEXTURE_PIXEL_SIZE * 0.7;
  vec3 c = texture(TEXTURE, UV).rgb * 0.4
         + (texture(TEXTURE, UV + vec2(px.x, 0)).rgb + texture(TEXTURE, UV - vec2(px.x, 0)).rgb
          + texture(TEXTURE, UV + vec2(0, px.y)).rgb + texture(TEXTURE, UV - vec2(0, px.y)).rgb) * 0.15;
  c = mix(c, tint.rgb * dot(c, vec3(0.33)) * 1.6, 0.22) * 0.78;
  float t = TIME * 0.12 + phase;
  float band = exp(-pow((UV.x + UV.y * 0.45 - (fract(t) * 2.4 - 0.6)) * 7.0, 2.0));
  c += hue(UV.x * 0.9 + UV.y * 0.6 + TIME * 0.04 + phase) * (0.07 + band * 0.25);
  c += vec3(1.0, 0.97, 0.9) * band * 0.22;
  vec2 cell = floor(UV * vec2(26.0, 34.0)) + vec2(17.31, 9.73);
  float tw = pow(max(0.0, sin(TIME * (1.5 + hash(cell) * 2.0) + hash(cell + 3.1) * 6.28)), 24.0) * step(0.86, hash(cell + 7.7));
  vec2 f = fract(UV * vec2(26.0, 34.0)) - 0.5;
  tw *= smoothstep(0.02, 0.08, UV.y);
  c += vec3(1.0) * tw * smoothstep(0.12, 0.0, min(abs(f.x), abs(f.y))) * smoothstep(0.5, 0.1, length(f));
  c = mix(c, tint.rgb * 0.22, smoothstep(0.5, 1.0, UV.y));
  c *= smoothstep(-0.1, 0.25, UV.y) * 0.4 + 0.6;
  COLOR = vec4(c, 1.0);
}";

	static bool introPlayed;
	/// The menu entries; `-- --modes` previews the menu with CHALLENGES added (game-mode samples, 2026-11-08).
	static readonly string[] PcMenu = OS.GetCmdlineUserArgs().Contains("--modes")
		? new[] { "Duel", "Tournament", "Challenges", "LAN Duel", "Deck Builder", "Card List", "Shop", "Options", "Quit" }
		: new[] { "Duel", "Decks", "Collection", "Records", "Options", "Quit" };   // 2026-11-17: Tournament + LAN moved into DUEL, Card List | Shop and Achievements | Replays share an entry
	/// Phone: no QUIT (the Back gesture asks instead, OnBack).
	static string[] Menu => TouchInput.Phone ? PhoneMenu : PcMenu;
	protected override int ItemCount => Menu.Length;
	const int MenuSize = 46;
	/// A word of the menu: its middle, half as wide as its letters, the opening behind it.
	sealed record Row(Label L, Vector2 Mid, float Half, ColorRect Tear);
	readonly List<Row> rows = new();
	Control words = null!, profile = null!;   // all the entries; your picture and name
	readonly List<Control> pair = new();      // the two cards
	CardData dayCard = null!, nightCard = null!;
	TextureRect? cup;
	TextureRect logoPic = null!, namePic = null!;
	double newsAt;
	Rect2 logoHome, nameHome;
	ColorRect bgRect = null!;

	protected override string? MusicPath => Md("menu_01");
	protected override void OnBack()
	{
		if (keys.Count > 0 && starter == null && keys[^1].Do == CloseToast) { again = null; CloseToast(); return; }   // LATER, STAY, OK: as if pressed
		if (toast == null && news != null) { CloseNews(); return; }
		if (quitting && toast != null) Stay(); else if (TouchInput.Phone) AskQuit();
	}

	protected override void Build()
	{
		Demo.Ensure();
		// Every visit, not only at start-up: a cloud folder can bring the other PC's save in late (SyncNews says what happened).
		// The folder is read in the background (a share that is off took 21 s a call); its news waits for the intro.
		if (Session.Syncs) SaveSync.Check(Session.Current, o => GetTree().CreateTimer(Math.Max(0.1, newsAt - Time.GetTicksMsec() / 1000.0)).Timeout += () =>
		{
			if (!IsInstanceValid(this) || !IsInsideTree()) return;   // left the menu: the next visit checks again
			if (o is { Theirs: not null, Both: false }) { SaveSync.Take(o); SaveSync.Took = true; Transition.Go(this, "res://ui/MainMenu.tscn"); }   // rebuilt with that profile; it says so
			else { SaveSync.AtStart = o; SyncNews(); }
		});
		Session.LastReplay = null;   // SAVE REPLAY belongs to the screen right after the duel, not to a later LAN lobby
		RenderingServer.SetDefaultClearColor(new Color(0.008f, 0.008f, 0.012f));
		Session.ClearMode();   // back at the menu: no mode left over (a puzzle, a chaos duel ...)   // the intro's shake shows the clear colour at the edges
		var pool = Pool(); var rng = new Random(int.TryParse(Demo.Arg("seed"), out var sd) ? sd : System.Environment.TickCount);
		(dayCard, nightCard) = (pool[rng.Next(pool.Count)], pool[rng.Next(pool.Count)]);
		if (Demo.Arg("pair").Split('/') is [var dc, var nc]) (dayCard, nightCard) = (Db.Named(dc), Db.Named(nc));   // trailer: `--pair=Day card/Night card`
		bgRect = OpenSky(RiftAt.Top, RiftAt.Bottom, dayCard, nightCard);
		if (TouchInput.Phone) PhoneBuild();
		else { Logo(); Words(H * 0.343f, H * 0.0885f); You(new Vector2(34, 28), 168, 44, 27, 420); }

		int newsPage = int.TryParse(Demo.Arg("news"), out var np) ? np - 1 : 0; newsBack = NewsPlease; bool newsNow = NewsPlease || Demo.Arg("news") != ""; NewsPlease = false;
		bool intro = !newsNow && OS.GetCmdlineUserArgs().Contains("--intro") || !newsNow && !introPlayed && !Shooting && !OS.GetCmdlineUserArgs().Contains("--nointro");
		introPlayed = true;
		double late = Loading.LogoShown >= 0.5f ? 2.1 : 0;   // the intro skips its logo part then: what waits for it comes sooner
		newsAt = Time.GetTicksMsec() / 1000.0 + (intro ? 5.0 - late : 0.5);
		if (Demo.Arg("sky") == "bare") { foreach (var c in Front()) c.Visible = false; intro = true; } else if (intro) Intro(); else { TheCards(); if (newsNow) { foreach (var c in Front()) c.Visible = false; News(newsPage); } }
		void Later(double s, System.Action run) => GetTree().CreateTimer(s).Timeout += () => { if (IsInstanceValid(this) && IsInsideTree()) run(); };   // not once you have left the menu
		Later(intro ? 4.6 - late : 0.6, () => { if (Focus < 0) SetFocus(0); });
		if (SaveSync.Took || SaveSync.AtStart != null) Later(intro ? 5.0 - late : 0.5, SyncNews);
		Updater.Check(this, v => GetTree().CreateTimer(intro ? 5.2 - late : 0.7).Timeout += () => { if (news != null) { newsThen = v; return; } if (starter == null && toast == null) { AskUpdate(v); if (OS.GetCmdlineUserArgs().Contains("--doupdate")) Update(v); } });   // --doupdate (dev): press UPDATE
		if (OS.GetCmdlineUserArgs().Contains("--starter") || Session.NeedsStarter && !Shooting) Later(intro ? 5.0 - late : 1.0, StarterPick);
		if (NewsDue && !Shooting) Later(intro ? 5.6 - late : 1.2, TryNews);
	}

	void AskUpdate(string v) { Ask(Lang.F("Chaos Rift {0} is out (you have {1}).", v, Updater.Current), ("UPDATE", () => Update(v)), ("LATER", CloseToast)); again = () => AskUpdate(v); }
	/// The question that is open now: STAY on the phone's quit question brings it back.
	Action? again;

	/// The shared-folder save on this menu visit (ui/SaveSync.cs): taken already (say so), can't be loaded, or both PCs
	/// played since the last sync (pick one; the folder one is kept as user://sync-replaced.crsave if you keep yours).
	void SyncNews()
	{
		if (SaveSync.Took) { SaveSync.Took = false; Ask(Lang.Tr("Loaded your newer progress from the sync folder.")); return; }
		if (SaveSync.AtStart is not { } o) return;
		SaveSync.AtStart = null;
		if (o.Theirs == null) { Ask(Lang.Tr("The save in your sync folder can't be loaded. It may be from a newer version of the game."), ("OK", CloseToast)); return; }
		AskSync(SaveSync.Sum(o.Theirs), SaveSync.Sum(Session.Current), () => { CloseToast(); SaveSync.Take(o); Transition.Go(this, "res://ui/MainMenu.tscn"); }, () => { CloseToast(); SaveSync.Keep(o); });
	}

	/// The two saves side by side, each over its own button.
	void AskSync(string theirs, string mine, Action take, Action keep)
	{
		bool ph = TouchInput.Phone; float half = Math.Min(ph ? 700 : 800, W / 2 - 24), high = ph ? 206 : 250, cell = half * 0.77f, x = cell / 2 + 14, k = ph ? 0.86f : 1;
		var p = AskTear(new Vector2(half, high), ph ? H * 0.575f : null); toastText = AskLine(p, "Both PCs played since the last sync.", -150 * k, half * 1.5f);
		foreach (var (at, name, sum, label, act) in new[] { (-x, "Folder", theirs, "USE FOLDER SAVE", take), (x, "This PC", mine, "KEEP THIS PC'S", keep) })
		{
			Edged(Exact(p, Lang.Tr(name).ToUpperInvariant(), Title, 32, NightGold, new Rect2(at - cell / 2, -112 * k, cell, 46)), NightEdge, 8);
			AskLine(p, sum, -18 * k, cell - 10, 27, at); AskKeys(p, at, 92 * k, Math.Min(440, cell - 12), at < 0, (label, act));
		}
		var line = new ColorRect { Position = new Vector2(-1, -96 * k), Size = new Vector2(2, 226 * k), Color = new Color(0.79f, 0.8f, 1, 0.45f), MouseFilter = MouseFilterEnum.Ignore }; p.AddChild(line);
		again = () => AskSync(theirs, mine, take, keep);
	}

	/// While a question or the starter pick is open the arrow keys and Enter belong to it; Esc closes a question that can wait.
	public override void _UnhandledInput(InputEvent e)
	{
		if (toast == null && news != null) { if (e.IsActionPressed("ui_cancel")) CloseNews(); else NewsKey(e); return; }
		if (toast == null && starter == null) { base._UnhandledInput(e); return; }
		if (e.IsActionPressed("ui_cancel")) OnBack(); else KeyMoves(e);
	}

	protected override void DevOverlay(string o)
	{
		if (o == "sync") AskSync("NOR: 12,300 DP, 1,204 cards, 6 decks.", "NOR: 11,850 DP, 1,198 cards, 6 decks.", CloseToast, CloseToast);
		else if (o == "load") { Loading_("3.1.0"); Loaded("Downloading the update...  212 / 640 MB"); }
		else base.DevOverlay(o);
	}

	// ---------------------------------------------------------------- pieces

	void Logo(float cx = -1, float top = 30, float lw = 560)
	{
		logoPic = Pic(this, GD.Load<Texture2D>("res://assets/title/rift/R0_logo.png"), Vector2.Zero, Vector2.One);
		namePic = Pic(this, GD.Load<Texture2D>("res://assets/title/rift/R0_name.png"), Vector2.Zero, Vector2.One);
		float lh = lw * logoPic.Texture.GetHeight() / logoPic.Texture.GetWidth();
		float nw = lw * 0.8f, nh = nw * namePic.Texture.GetHeight() / namePic.Texture.GetWidth();
		if (cx < 0) cx = W - 360;
		logoHome = new Rect2(cx - lw / 2, top, lw, lh);
		nameHome = new Rect2(cx - nw / 2, top + lh * 0.86f, nw, nh);
		Place(logoPic, logoHome); Place(namePic, nameHome);
	}
	static void Place(Control c, Rect2 r) { c.Position = r.Position; c.Size = r.Size; }

	/// The entries down the rift: the first word's middle at `y0`, `step` from one to the next. Phone: each row a whole thumb high to the finger.
	void Words(float y0, float step)
	{
		words = new Control { Size = new Vector2(W, H), MouseFilter = MouseFilterEnum.Ignore }; AddChild(words);
		var at = Menu.Select((_, i) => new Vector2(CrackX(y0 + i * step), y0 + i * step)).ToArray();
		float Half(string s) => Title.GetStringSize(Lang.Tr(s.ToUpperInvariant()), HorizontalAlignment.Left, -1, MenuSize).X / 2;
		var tears = at.Select((p, i) => Tear(words, p, new Vector2(Half(Menu[i]) + 78, 43), i * 7 + 5)).ToArray();   // all of them under all the words
		for (int i = 0; i < Menu.Length; i++)
		{
			var l = SkyWord(words, Menu[i].ToUpperInvariant(), Title, MenuSize, at[i]);
			if (TouchInput.Phone) { var band = new Control { Position = at[i] - new Vector2(300, step / 2), Size = new Vector2(600, step) }; words.AddChild(band); Hook(band, i); }
			else Hook(l, i);   // hover area = the word
			rows.Add(new Row(l, at[i], Half(Menu[i]), tears[i]));
		}
		// a prize waits to be claimed in RECORDS
		if (!OS.GetCmdlineUserArgs().Contains("--cup") && !Achievements.All.Any(a => Achievements.Ready(a, P, Session.Decks.Count))) return;
		cup = SkyCup(words, CupAt(false)); cup.Name = "RecordsCup";
	}
	Vector2 CupAt(bool open) { var r = rows[Array.IndexOf(Menu, "Records")]; return r.Mid + new Vector2(r.Half + (open ? 124 : 62), -4); }
	/// The first and last x the words and their openings reach between two heights.
	(float From, float To) Reach(float top, float bottom)
	{
		var near = rows.Where(r => r.Mid.Y > top - 40 && r.Mid.Y < bottom + 40).ToList();
		return (near.Min(r => r.Mid.X - r.Half) - 84, near.Max(r => r.Mid.X + r.Half + (cup != null && r == rows[Array.IndexOf(Menu, "Records")] ? 86 : 0)) + 84);
	}

	/// Your picture, name and DP top left; click for Options (name, picture, frame live there).
	void You(Vector2 at, float d, int name, int dp, float wide)
	{
		profile = new Control { Name = "You", Position = at, Size = new Vector2(wide, d) }; AddChild(profile);
		if (!TouchInput.Phone) profile.TooltipText = "Profile and options";
		profile.AddChild(Cosmetics.Framed(Avatar, P.Frame, d));
		float x = d * 1.1f; var n = DayText(profile, Settings.PlayerName.ToUpperInvariant(), Title, name, new Rect2(x, d * 0.5f - name * 1.25f, wide - x, name * 1.3f)); DayText(profile, Lang.F("{0:N0} DP", P.Dp), BodyBold, dp, new Rect2(x, d * 0.5f + 4, wide - x, dp * 1.4f));
		Click(profile, () => { UiSound(true); Transition.Go(this, "res://ui/Options.tscn"); }, on => n.AddThemeColorOverride("font_color", on ? new Color(0.62f, 0.36f, 0.03f) : DayInk));
	}

	protected override double PopupAt => Math.Max(0.6, newsAt - Time.GetTicksMsec() / 1000.0 + 0.2);   // not during the intro

	// PackMask != 0: collectible cards, as in the Card List (skips internal entries such as idx 1107, which has no picture).
	static List<CardData> Pool() => Db.ByIdx.Values.Where(c => c.PackMask != 0 && Db.Canon(c.Idx) == c.Idx && c.Name.Length > 0 && !c.Name.EndsWith("Token")).GroupBy(c => c.Name).Select(g => g.First()).ToList();

	/// The two cards of this visit; they stay put while you browse. Each as large as its side has room beside the words.
	void TheCards()
	{
		bool ph = TouchInput.Phone; float s = H / 1200;
		var spots = ph ? new[] { (Left: true, Y: H * 0.61f, High: H * 0.695f, Tilt: -0.045f), (Left: false, Y: H * 0.647f, High: H * 0.65f, Tilt: 0.045f) }
			: new[] { (Left: true, Y: 690 - 504 * (1 - s), High: 748 - 580 * (1 - s), Tilt: -0.045f), (Left: false, Y: 716 - 360 * (1 - s), High: 748 - 580 * (1 - s), Tilt: 0.045f) };
		foreach (var (left, y, high, tilt) in spots)
		{
			var (from, to) = Reach(y - high / 2, y + high / 2); float edge = ph ? M - 10 : 72, room = left ? from - edge : W - edge - to, h = Math.Min(high, (room - 14) / (0.686f + Math.Abs(tilt)));
			float side = ph ? h * 0.36f + edge : Math.Max(h * 0.36f + edge, left ? 376 : 390), x = left ? Math.Min(side, from - h * 0.37f) : Math.Max(W - side, to + h * 0.37f);
			var c = Card(this, left ? dayCard : nightCard, new Vector2(x, y), h, tilt, 1f, large: true); pair.Add(c);
			MoveChild(c, bgRect.GetIndex() + 1);
			c.Modulate = new Color(1, 1, 1, 0);
			var tw = CreateTween().SetParallel();
			tw.TweenProperty(c, "modulate:a", 1f, 0.35);
			tw.TweenProperty(c, "position:y", c.Position.Y, 0.5).From(c.Position.Y + 34).SetTrans(Tween.TransitionType.Cubic).SetEase(Tween.EaseType.Out);
		}
	}

	protected override void OnFocus(int old, int now)
	{
		if (old >= 0) { var r = rows[old]; var m = r.L.Mat(); Tears(r.Tear, false, v => m.P("lit", v)); }
		if (now >= 0) { var r = rows[now]; var m = r.L.Mat(); Tears(r.Tear, true, v => m.P("lit", v)); }
		int k = Array.IndexOf(Menu, "Records"); if (cup == null || old != k && now != k) return;
		Ink_.Only(this, cup).TweenProperty(cup, "position", CupAt(now == k) - new Vector2(40, 38), 0.25).SetTrans(Tween.TransitionType.Quad).SetEase(Tween.EaseType.Out);
	}

	/// The words step aside for a question. Hidden, not only faint: nothing under it takes the mouse.
	protected override void SkyClears(bool away) { again = null; Shows(words, !away && starter == null && news == null, 0.18); }
	void Shows(CanvasItem c, bool on, double secs)
	{
		var t = Ink_.Only(this, c, "shows"); if (on) c.Visible = true;
		t.TweenProperty(c, "modulate:a", on ? 1f : 0f, secs); if (!on) t.TweenCallback(Callable.From(() => c.Visible = false));
	}

	protected override void OnChoose(int i)
	{
		if (Session.NeedsStarter && Menu[i] != "Quit" && Menu[i] != "Options") { StarterPick(); return; }
		switch (Menu[i])
		{
			case "Duel": Transition.Go(this, "res://ui/DuelModes.tscn"); break;
			case "Tournament": Transition.Go(this, "res://ui/Tournament.tscn"); break;
			case "LAN Duel": Transition.Go(this, "res://ui/LanLobby.tscn"); break;
			case "Decks": Transition.Go(this, "res://ui/DeckSelect.tscn"); break;
			case "Collection": Transition.Go(this, "res://ui/CardList.tscn"); break;
			case "Records": Transition.Go(this, "res://ui/Achievements.tscn"); break;
			case "Options": Transition.Go(this, "res://ui/Options.tscn"); break;
			case "Quit": GetTree().CreateTimer(0.4).Timeout += () => GetTree().Quit(); break;
		}
	}

	// ---------------------------------------------------------------- loading intro

	/// This menu's rift (x at the top and bottom edge); the loading screen tears it.
	public static (float Top, float Bottom) RiftAt => TouchInput.Phone ? (0.6f, 0.46f) : (0.58f, 0.44f);

	/// Where the logo and the name stand while the game loads and until the rift strikes (Loading shows them there first).
	public static (Rect2 Logo, Rect2 Name) IntroSpots(float w, float h)
	{
		var logo = GD.Load<Texture2D>("res://assets/title/rift/R0_logo.png");
		var name = GD.Load<Texture2D>("res://assets/title/rift/R0_name.png");
		float lw = 1040, lh = lw * logo.GetHeight() / logo.GetWidth(), nw = lw * 0.8f, nh = nw * name.GetHeight() / name.GetWidth();
		var at = new Rect2(w / 2 - lw / 2, h * 0.42f - lh / 2 - 40, lw, lh);
		return (at, new Rect2(w / 2 - nw / 2, at.Position.Y + lh * 0.86f, nw, nh));
	}

	/// The soft light behind them.
	public static ColorRect IntroGlow(float w, Rect2 logoMid)
	{
		return new ColorRect { Position = new Vector2(w / 2 - 900, logoMid.Position.Y + logoMid.Size.Y * 0.55f - 500), Size = new Vector2(1800, 1000), MouseFilter = MouseFilterEnum.Ignore,
			Material = new ShaderMaterial { Shader = new Shader { Code = "shader_type canvas_item; void fragment(){ vec2 p = (UV - 0.5) * vec2(1.8, 1.0); float r = length(p); /* fades to 0 before the rect edge: no hard top/bottom line (playtest 2026-11-19) */ COLOR = vec4(0.62, 0.58, 0.75, exp(-r * r * 5.0) * 0.32 * (1.0 - smoothstep(0.55, 1.0, length((UV - 0.5) * 2.0)))); }" } } };
	}

	void Intro()
	{
		var menu = GetChildren().OfType<CanvasItem>().Where(c => c != logoPic && c != namePic && c != bgRect).ToList();
		foreach (var c in menu) c.Modulate = c.Modulate with { A = 0 };
		// No input until the menu is on screen: the hidden rows took hover, keys and clicks (playtest 2026-11-09).
		var block = new Control { Size = new Vector2(W, H), MouseFilter = MouseFilterEnum.Stop };
		AddChild(block);
		SetProcessUnhandledInput(false);
		bg.P("draw", Loading.Torn).P("reveal", 0f).P("smoke", 0f);
		var (logoMid, nameMid) = IntroSpots(W, H);
		Place(logoPic, logoMid); Place(namePic, nameMid);
		float seen = Loading.LogoShown;   // the loading screen may have them up already
		logoPic.Modulate = namePic.Modulate = new Color(1, 1, 1, seen);
		var glow = IntroGlow(W, logoMid);
		AddChild(glow); MoveChild(glow, bgRect.GetIndex() + 1);
		glow.Modulate = new Color(1, 1, 1, seen);
		var flash = new ColorRect { Size = new Vector2(W, H), Color = new Color(1, 1, 1, 0), MouseFilter = MouseFilterEnum.Ignore };
		AddChild(flash);
		var sparks = new CpuParticles2D { Emitting = false, Amount = 140, Lifetime = 0.6, Direction = Vector2.Up, Spread = 180, Gravity = new Vector2(0, 900),
			InitialVelocityMin = 250, InitialVelocityMax = 650, ScaleAmountMin = 2, ScaleAmountMax = 5, Color = new Color(1f, 0.92f, 1f) };
		AddChild(sparks);
		// the rift strike (2026-11-09, sfxforge rift_strike): the tear falling, its boom landing with the rift at 0.22 s
		var hit = new AudioStreamPlayer { Stream = GD.Load<AudioStream>("res://assets/audio/gen/G_rift_strike.wav"), VolumeDb = -1, Bus = "Sound" };
		var swoosh = new AudioStreamPlayer { Stream = GD.Load<AudioStream>("res://assets/audio/gen/C_whoosh_gate.wav"), VolumeDb = -6, Bus = "Sound" };
		AddChild(hit); AddChild(swoosh);
		Vector2 CrackAt(float y) => new(Mathf.Lerp(Top, Bottom, y) * W, y * H);
		void Shake(Tween t, float amp, float time, int n)
		{
			for (int k = 0; k < n; k++)
			{
				float a = amp * (1 - (float)k / n);
				t.TweenProperty(this, "position", new Vector2((float)GD.RandRange(-a, a), (float)GD.RandRange(-a, a)), time / n);
			}
			t.TweenProperty(this, "position", Vector2.Zero, time / n);
		}

		var tw = CreateTween();
		if (seen < 0.5f)
		{
			tw.TweenProperty(glow, "modulate:a", 1f, 0.8);
			tw.Parallel().TweenProperty(logoPic, "modulate:a", 1f, 0.8);
			tw.TweenProperty(namePic, "modulate:a", 1f, 0.5);
			tw.Parallel().TweenProperty(namePic, "position:y", nameMid.Position.Y, 0.6).From(nameMid.Position.Y + 30 * (1 - seen)).SetTrans(Tween.TransitionType.Cubic).SetEase(Tween.EaseType.Out);
			tw.TweenInterval(0.35);
			Shake(tw, 3, 0.4f, 10);
		}
		else foreach (var c in new CanvasItem[] { glow, logoPic, namePic }) c.Modulate = Colors.White;   // the rift is torn most of the way already: strike on at once
		tw.TweenCallback(Callable.From(() => { sparks.Emitting = true; if (!Shooting) hit.Play(); }));
		tw.TweenMethod(Callable.From<float>(v => { bg.P("draw", v); sparks.Position = CrackAt(Mathf.Min(v * 1.15f, 1f)); }), Loading.Torn, 1f, 0.22).SetTrans(Tween.TransitionType.Quad).SetEase(Tween.EaseType.In);
		tw.TweenCallback(Callable.From(() => { sparks.Emitting = false; flash.Color = new Color(1, 1, 1, 0.85f); bg.P("smoke", 1f); }));
		tw.TweenProperty(flash, "color:a", 0f, 0.45).SetTrans(Tween.TransitionType.Expo).SetEase(Tween.EaseType.Out);
		tw.Parallel().TweenMethod(Callable.From<float>(v => bg.P("burst", v)), 1f, 0f, 0.9).SetTrans(Tween.TransitionType.Cubic).SetEase(Tween.EaseType.Out);
		tw.Parallel().TweenMethod(Callable.From<float>(v => bg.P("reveal", v)), 0f, 1f, 0.45).SetTrans(Tween.TransitionType.Expo).SetEase(Tween.EaseType.Out);
		tw.Parallel().TweenProperty(glow, "modulate:a", 0f, 0.4);
		tw.Parallel().TweenCallback(Callable.From(() => { var s2 = CreateTween(); Shake(s2, 14, 0.35f, 9); }));
		tw.TweenCallback(Callable.From(() => { if (!Shooting) swoosh.Play(); }));
		foreach (var (pic, home) in new[] { (logoPic, logoHome), (namePic, nameHome) })
		{
			tw.Parallel().TweenProperty(pic, "position", home.Position, 0.85).SetTrans(Tween.TransitionType.Cubic).SetEase(Tween.EaseType.InOut);
			tw.Parallel().TweenProperty(pic, "size", home.Size, 0.85).SetTrans(Tween.TransitionType.Cubic).SetEase(Tween.EaseType.InOut);
		}
		tw.TweenCallback(Callable.From(TheCards));
		for (int i = 0; i < menu.Count; i++)
			if (menu[i] != glow && menu[i] != flash && menu[i] != block) tw.Parallel().TweenProperty(menu[i], "modulate:a", 1f, 0.45).SetDelay(0.05 + i * 0.02);
		tw.TweenCallback(Callable.From(() => { glow.QueueFree(); flash.QueueFree(); block.QueueFree(); SetProcessUnhandledInput(true); }));
	}

	// ---------------------------------------------------------------- first launch: pick a starter deck

	Control? starter;

	/// Four decks on the open sky, two by day and two by night. PC: a click takes the deck. Phone: a tap picks it (it lifts, its name shines), a second
	/// tap or TAKE THIS DECK takes it: on glass a stray touch would commit. Dev: `--starter [--pick=N]`.
	void StarterPick()
	{
		if (starter != null) return;
		if (toast != null) CloseToast();
		bool ph = TouchInput.Phone; KeysOff();
		starter = new Control { Name = "Starter", Size = new Vector2(W, H), ZIndex = 14, MouseFilter = MouseFilterEnum.Stop, Modulate = new Color(1, 1, 1, 0) }; AddChild(starter);
		foreach (var c in Front()) Shows(c, false, 0.25);
		SkyTurns(null, null); CreateTween().TweenProperty(starter, "modulate:a", 1f, 0.35).SetDelay(0.15);
		SkyWord(starter, "CHOOSE YOUR STARTER DECK", Title, ph ? 38 : 52, new Vector2(W / 2, ph ? 68 : H * 0.115f), 16, W - 80);
		int n = DeckRules.Starters.Length, sel = -1; float y = ph ? H * 0.44f : H * 0.5f, x0 = ph ? M : 70, gap = ph ? 44 : 70, crack = CrackX(y), cell = Math.Min(crack - gap - x0, W - x0 - crack - gap) / 2;
		float ch = Math.Min(H * (ph ? 0.47f : 0.392f), (cell - 26) / 0.686f), cw = ch * 0.686f, ny = y + ch / 2 + (ph ? 54 : 78 * H / 1200); int size = ph ? 25 : 31, min = ph ? 20 : 24; Font f = Title;
		float Wide(string s) => f.GetStringSize(Lang.Tr(s.ToUpperInvariant()), HorizontalAlignment.Left, -1, size).X; bool Over() => DeckRules.Starters.Any(s => Wide(s.Name) > cell - 48);
		while (size > min && Over()) size--; if (Over()) { f = BodyBold; size = ph ? 25 : 31; while (size > 15 && Over()) size--; }   // Title's letters are spaced wide
		var spots = new List<(Control Card, Label Name, ColorRect Tear, ColorRect Glow, float Y)>(); Control? take = null;
		var mids = Enumerable.Range(0, n).Select(i => new Vector2(i < n / 2 ? crack - gap - cell * (n / 2 - i - 0.5f) - (crack - gap - x0 - 2 * cell) / 2 : crack + gap + cell * (i - n / 2 + 0.5f) + (W - x0 - crack - gap - 2 * cell) / 2, y)).ToArray();
		void Light(int i, bool on)
		{
			var (c, l, tear, glow, top) = spots[i]; var m = l.Mat(); Tears(tear, on, v => m.P("lit", v));
			var t = Ink_.Only(this, c); t.SetParallel(); t.TweenProperty(c, "position:y", top - (on ? 18 : 0), 0.18); t.TweenProperty(glow, "modulate:a", on ? 1f : 0f, 0.18);
		}
		void Pick(int k)
		{
			if (sel >= 0) Light(sel, false); sel = k; Light(k, true);
			for (int i = 0; i < n; i++) spots[i].Card.Modulate = i == k ? Colors.White : new Color(0.55f, 0.55f, 0.62f);   // darker, not see-through
			take ??= Solid(starter!, new Rect2(W / 2 - 230, H - 30 - CH, 460, CH), "TAKE THIS DECK", () => { if (sel >= 0) TakeStarter(sel); }, true);
		}
		for (int i = 0; i < n; i++)
		{
			int k = i; var (name, key) = DeckRules.Starters[i]; var (main, extra) = Db.Deck(key); var cover = Db.Get(new Deck(name, main, extra).CoverCard());
			var at = new Vector2(mids[i].X, ny); float half = Wide(name) / 2;
			var tear = Tear(starter, at, new Vector2(Math.Min(half + 34, cell / 2 + 10), ph ? 30 : 36), 40 + i);
			var glow = Shadow(starter, mids[i] - new Vector2(cw, ch) / 2 - new Vector2(0, 18), new Vector2(cw, ch), 0.95f, new Color(1, 0.8f, 0.35f)); glow.Modulate = new Color(1, 1, 1, 0);
			var card = Card(starter, cover, mids[i], ch, 0, 1f, large: true);
			spots.Add((card, SkyWord(starter, name.ToUpperInvariant(), f, size, at, 11), tear, glow, card.Position.Y));
			var hit = new Control { Position = new Vector2(mids[i].X - cell / 2, y - ch / 2 - 20), Size = new Vector2(cell, ny + 40 - (y - ch / 2 - 20)) }; starter.AddChild(hit);
			if (ph) Click(hit, () => { UiSound(false); if (sel == k) TakeStarter(k); else Pick(k); });
			else { Click(hit, () => { UiSound(true); TakeStarter(k); }, on => { if (on) UiSound(false); Light(k, on); }); keys.Add((hit, () => TakeStarter(k))); }
		}
		if (int.TryParse(Demo.Arg("pick"), out var pk)) { if (ph) Pick(Math.Clamp(pk, 0, n - 1)); else Light(Math.Clamp(pk, 0, n - 1), true); }
	}
	IEnumerable<CanvasItem> Front() => pair.Concat(new Control[] { words, profile, logoPic, namePic });

	void TakeStarter(int k)
	{
		var d = DeckRules.GrantStarter(P, k);
		Session.Decks.Add(d);
		Session.Playing = d;
		Settings.News = NewsOf;   // to a new player nothing is new
		Session.Save();
		var s = starter!; starter = null; KeysOff(); s.MouseFilter = MouseFilterEnum.Ignore; s.ProcessMode = ProcessModeEnum.Disabled;
		foreach (var c in s.FindChildren("*", "Control", true, false).OfType<Control>()) c.MouseFilter = MouseFilterEnum.Ignore;   // it fades: no second deck
		SkyTurns(dayCard, nightCard); foreach (var c in Front()) Shows(c, true, 0.4);
		var tw = CreateTween();
		tw.TweenProperty(s, "modulate:a", 0f, 0.35);
		tw.TweenCallback(Callable.From(s.QueueFree));
	}

	/// UPDATE: installs it from inside the game where it can (Updater.CanInstall), else opens the download page.
	void Update(string v)
	{
		if (!Updater.CanInstall) { CloseToast(); OS.ShellOpen(Updater.Page); return; }
		Loading_(v);
		Updater.Install(this, Loaded, why => { crack = null; toastKeep = false; GD.PrintErr("update failed: " + why); Ask(Lang.Tr("The update could not be downloaded here.") + " (" + why + ")", ("DOWNLOAD PAGE", () => { CloseToast(); OS.ShellOpen(Updater.Page); }), ("LATER", CloseToast)); });
	}

	GoldCrack? crack; string loading = "";
	/// The download: its line, and a crack that fills with gold as far as it is.
	void Loading_(string v)
	{
		bool ph = TouchInput.Phone; float half = ph ? Math.Min(560, W / 2 - 60) : 650; var p = AskTear(new Vector2(half, 150)); toastText = AskLine(p, Lang.F("Downloading Chaos Rift {0}...", v), -26, half * 1.5f, 32); toastKeep = true;
		crack = new GoldCrack { Position = new Vector2(-half * 0.66f, 42), Size = new Vector2(half * 1.32f, 30), MouseFilter = MouseFilterEnum.Ignore, Visible = false }; p.AddChild(crack); again = () => { Loading_(v); if (loading != "") Loaded(loading); };
	}
	/// What the update says it is doing ("...  212 / 640 MB").
	void Loaded(string text)
	{
		loading = text; if (!IsInstanceValid(crack) || crack == null || !toastKeep || toastText == null) return;   // the quit question stands over it
		toastText.Text = text; var m = System.Text.RegularExpressions.Regex.Match(text, @"(\d+) / (\d+)"); crack.Visible = m.Success; if (m.Success && float.Parse(m.Groups[2].Value) is > 0 and var all) crack.At = float.Parse(m.Groups[1].Value) / all;
	}
}
