using Godot;
using PoC.Engine;

namespace PoC.Game.UI;

/// WHAT'S NEW: six pages about a big update, on the main menu's own rift (user's pick 2026-12-31). The day side is one whole picture of the news, the
/// night side tells it. Light sweeps out of the rift over the day from page to page. Shown once after the update (not to someone who starts
/// new: Settings.News), again from OPTIONS beside UPDATES. For the next big update: new `Pages()`, a new `NewsOf`.
/// Dev: `--news=N` opens page N (from 1).
public partial class MainMenu
{
	/// The update the pages are about; Settings.News holds the last one this player has seen.
	public const string NewsOf = "3.0";
	/// Set by OPTIONS: this visit opens on the pages and goes back there.
	public static bool NewsPlease;
	static bool NewsDue => Settings.News != NewsOf && !Session.NeedsStarter && !Demo.On;

	/// `Big`: a number that counts up, or 0. `Night`: the hue of its night. `Art`: draws the day side on the control it is given.
	sealed record Sheet_(int Big, string Title, string Text, float Night, Action<Control> Art);
	Sheet_[] pages = null!;
	Sheet_[] Pages() => new Sheet_[]
	{
		new(1031, "NEW CARDS", "Lightsworn, Gladiator Beasts, the Six Samurai and many more from the Duel Monsters and GX years.", 0.63f, NewCards),
		new(12, "NEW RIVALS", "Jesse, Yubel, Axel, Arkana and more. Together with the rivals you know they bring 303 new decks.", 0.93f, NewRivals),
		new(60, "NEW CHALLENGES", "There are 71 now, on a map through six lands. Solve one and the trail opens the way to the next.", 0.5f, NewMap),
		new(0, "A NEW LOOK", "Every menu and game mode is redrawn, and every rival has a place of their own, by day and by night.", 0.76f, NewLook),
		new(16, "FLOORS", "The Gauntlet is a tower now, with new rivals on every climb. Reach the top for 6,000 DP and 12 cards.", 0.1f, NewTower),
		new(0, "GOOD TO KNOW", "Close the game during a Gauntlet or Tournament duel and you lose that duel. Between duels you can stop any time.", 0.6f, GoodToKnow),
	};

	Control? news, newsArt, newsWords;
	ColorRect newsLight = null!;
	readonly List<ColorRect> newsPips = new();
	int newsAtPage = -1, newsWant;
	bool newsTurning, newsBack;
	string? newsThen;          // an update found meanwhile: asked about afterwards
	Vector2 newsDown;

	/// Once nothing else is being asked.
	void TryNews()
	{
		if (!IsInstanceValid(this) || !IsInsideTree() || news != null || !NewsDue) return;
		if (toast != null || starter != null || Transition.Busy) { GetTree().CreateTimer(0.5).Timeout += TryNews; return; }
		News();
	}

	void News(int page = 0)
	{
		if (news != null) return;
		pages = Pages(); newsAtPage = -1; newsTurning = false; newsPips.Clear(); KeysOff();
		if (Settings.News != NewsOf) { Settings.News = NewsOf; Session.Save(); }
		foreach (var c in Front()) Shows(c, false, 0.25);
		news = new Control { Name = "News", Size = new Vector2(W, H), ZIndex = 14, MouseFilter = MouseFilterEnum.Stop, ClipContents = true }; news.SetMeta("dark", true); AddChild(news);
		news.GuiInput += Swipe;
		newsArt = new Control { Size = news.Size, MouseFilter = MouseFilterEnum.Ignore }; news.AddChild(newsArt);
		newsLight = new ColorRect { Size = news.Size, MouseFilter = MouseFilterEnum.Ignore, Visible = false, Material = new ShaderMaterial { Shader = S(ref newsSweep, SweepCode) }.P("aspect", W / H).P("top", Top).P("bottom", Bottom) }; news.AddChild(newsLight);
		// the night and the rift again, over whatever the day side holds: nothing of it has to know where the rift runs
		news.AddChild(new ColorRect { Size = news.Size, MouseFilter = MouseFilterEnum.Ignore, Color = Colors.Black, Material = bg });
		newsWords = new Control { Size = news.Size, MouseFilter = MouseFilterEnum.Ignore }; news.AddChild(newsWords);
		NewsKeys(); TurnTo(Math.Clamp(page, 0, pages.Length - 1));
	}

	// ---------------------------------------------------------------- turning the pages

	void TurnTo(int page)
	{
		if (news == null || page < 0 || page >= pages.Length) return;
		newsWant = page; for (int i = 0; i < newsPips.Count; i++) { newsPips[i].Modulate = i == page ? Colors.White : new Color(0.9f, 0.92f, 1.3f, 0.8f); newsPips[i].Scale = Vector2.One * (i == page ? 1.45f : 0.85f); }
		if (newsTurning || page == newsAtPage) return;
		newsTurning = true; newsLight.Visible = true; var m = newsLight.Mat().P("front", 0f).P("tail", 0f); var words = newsWords!;
		SkyHued(SkyHues.Of(dayCard.Idx), pages[page].Night, 0.6, 0.2f);
		var t = CreateTween(); t.TweenMethod(Callable.From<float>(v => m.P("front", v)), 0f, 1f, 0.3).SetTrans(Tween.TransitionType.Quad).SetEase(Tween.EaseType.In);
		t.Parallel().TweenProperty(words, "modulate:a", 0f, 0.16);
		t.TweenCallback(Callable.From(() =>
		{
			if (news == null) return;
			foreach (var c in newsArt!.GetChildren().Concat(words.GetChildren())) c.QueueFree();
			newsAtPage = newsWant; bgRect.Visible = false;   // the picture and the cover hide it
			pages[newsAtPage].Art(newsArt); NewsText(pages[newsAtPage]); words.Modulate = Colors.White;
		}));
		t.TweenInterval(0.05);
		t.TweenMethod(Callable.From<float>(v => m.P("tail", v)), 0f, 1f, 0.55).SetTrans(Tween.TransitionType.Cubic).SetEase(Tween.EaseType.Out);
		t.TweenCallback(Callable.From(() => { newsLight.Visible = false; newsTurning = false; if (newsWant != newsAtPage) TurnTo(newsWant); }));
	}

	void NextPage()
	{
		if (newsWant < pages.Length - 1) TurnTo(newsWant + 1); else OS.ShellOpen(Updater.Page + "/devlog");
	}

	void CloseNews()
	{
		if (news == null) return;
		if (newsBack) { newsBack = false; OptionsScreen.OpenAt = TouchInput.Phone ? "GAME" : "SYSTEM"; Transition.Go(this, "res://ui/Options.tscn"); return; }
		var n = news; news = null; n.MouseFilter = MouseFilterEnum.Ignore; foreach (var c in n.FindChildren("*", "Control", true, false).OfType<Control>()) c.MouseFilter = MouseFilterEnum.Ignore;
		n.Name = "OldNews"; newsLight.Visible = true; var m = newsLight.Mat().P("front", 0f).P("tail", 0f); SkyTurns(dayCard, nightCard);
		var t = CreateTween(); t.TweenMethod(Callable.From<float>(v => m.P("front", v)), 0f, 1f, 0.26).SetTrans(Tween.TransitionType.Quad).SetEase(Tween.EaseType.In);
		t.Parallel().TweenProperty(newsWords!, "modulate:a", 0f, 0.16); t.Parallel().TweenProperty(newsKeys!, "modulate:a", 0f, 0.16);
		t.TweenCallback(Callable.From(() => { newsArt!.QueueFree(); bgRect.Visible = true; foreach (var c in Front()) Shows(c, true, 0.4); }));
		t.TweenMethod(Callable.From<float>(v => m.P("tail", v)), 0f, 1f, 0.5).SetTrans(Tween.TransitionType.Cubic).SetEase(Tween.EaseType.Out);
		t.TweenCallback(Callable.From(() => { n.QueueFree(); if (newsThen is { } v) { newsThen = null; if (toast == null && starter == null) AskUpdate(v); } }));
	}

	/// The arrow keys turn, Enter goes on, Esc closes.
	bool NewsKey(InputEvent e)
	{
		if (e.IsActionPressed("ui_right") || e.IsActionPressed("ui_down")) TurnTo(newsWant + 1);
		else if (e.IsActionPressed("ui_left") || e.IsActionPressed("ui_up")) TurnTo(newsWant - 1);
		else if (e.IsActionPressed("ui_accept")) { UiSound(true); NextPage(); }
		else return false;
		return true;
	}
	/// A swipe or the mouse wheel turns too.
	void Swipe(InputEvent e)
	{
		if (e is not InputEventMouseButton b) return;
		if (b.Pressed && b.ButtonIndex is MouseButton.WheelDown or MouseButton.WheelUp) { if (b.Pressed && !newsTurning) TurnTo(newsWant + (b.ButtonIndex == MouseButton.WheelDown ? 1 : -1)); }
		else if (b.ButtonIndex == MouseButton.Left && b.Pressed) newsDown = b.Position;
		else if (b.ButtonIndex == MouseButton.Left && Math.Abs(b.Position.X - newsDown.X) > 90) TurnTo(newsWant + (b.Position.X < newsDown.X ? 1 : -1));
	}

	// ---------------------------------------------------------------- the night side

	Control? newsKeys; Control newsNext = null!;
	/// The column of words: its middle and half its width at the buttons' and at the title's height.
	(float X, float Half) NewsRoom { get { bool ph = TouchInput.Phone; float left = CrackX(H * 0.2f) + (ph ? 26 : 60), right = W - (ph ? 34 : 70); return ((left + right) / 2, (right - left) / 2); } }

	void NewsKeys()
	{
		bool ph = TouchInput.Phone; var (x, half) = NewsRoom; float h = ph ? CH : 76, y = ph ? H - 118 : H * 0.815f, gap = ph ? 18 : 26, w = Math.Min(ph ? 260 : 270, half - gap / 2);
		newsKeys = new Control { Size = news!.Size, MouseFilter = MouseFilterEnum.Ignore }; news.AddChild(newsKeys);
		Solid(newsKeys, new Rect2(x - gap / 2 - w, y - h / 2, w, h), "CLOSE", CloseNews, false);
		void Next(bool last) { newsNext?.QueueFree(); newsNext = Solid(newsKeys!, new Rect2(x + gap / 2, y - h / 2, w, h), last ? "PATCH NOTES" : "NEXT", NextPage, true, last ? 0.31f : 0.36f); }
		nextIs = Next; Next(false);
		float step = ph ? 46 : 38, py = y - h / 2 - (ph ? 48 : 58);
		for (int i = 0; i < pages.Length; i++)
		{
			int k = i; var at = new Vector2(x + (i - (pages.Length - 1) / 2f) * step, py); newsPips.Add(Pip(newsKeys, at, ph ? 15 : 14));
			var hit = new Control { Position = at - new Vector2(step / 2, ph ? 42 : 24), Size = new Vector2(step, ph ? 84 : 48) }; newsKeys.AddChild(hit); Click(hit, () => { UiSound(false); TurnTo(k); });
		}
	}
	Action<bool> nextIs = null!; bool nextLast;

	void NewsText(Sheet_ p)
	{
		bool ph = TouchInput.Phone, last = p == pages[^1]; if (last != nextLast) { nextLast = last; nextIs(last); }
		var host = newsWords!; var (x, half) = NewsRoom; float u = ph ? 1 : H / 1200, w = 2 * half; double at = 0.12;
		void In(CanvasItem c, Vector2 by)
		{
			c.Modulate = new Color(1, 1, 1, 0); var t = c.CreateTween().SetParallel(); t.TweenProperty(c, "modulate:a", 1f, 0.35).SetDelay(at); var to = (Vector2)c.Get("position");
			c.Set("position", to + by); t.TweenProperty(c, "position", to, 0.6).SetDelay(at).SetTrans(Tween.TransitionType.Quart).SetEase(Tween.EaseType.Out); at += 0.08;
		}
		float y = ph ? (p.Big > 0 ? 54 : 88) + (H - 720) * 0.4f : H * (p.Big > 0 ? 0.215f : 0.275f);
		In(NightText(host, Lang.F("NEW IN {0}", NewsOf), Title, ph ? 22 : 25 * u, new Color(0.83f, 0.85f, 1), new Rect2(x - half, y - 20, w, 40)), new Vector2(0, 18)); y += ph ? 26 : 46 * u;
		if (p.Big > 0)
		{
			int size = ph ? 104 : (int)(172 * u); string all = Lang.F("{0:N0}", p.Big); y += size * 0.5f;
			var n = SkyWord(host, all, Title, size, new Vector2(x, y), ph ? 16 : 22, w); n.AutoTranslateMode = AutoTranslateModeEnum.Disabled; n.Mat().P("lit", 1f); In(n, new Vector2(0, 40)); y += size * 0.5f;
			n.CreateTween().TweenMethod(Callable.From<int>(v => n.Text = Lang.F("{0:N0}", v)), 0, p.Big, 0.95).SetDelay(0.15).SetTrans(Tween.TransitionType.Cubic).SetEase(Tween.EaseType.Out);
		}
		int ts = ph ? (p.Big > 0 ? 40 : 54) : (int)((p.Big > 0 ? 56 : 80) * u); y += ts * (p.Big > 0 ? 0.5f : 0.95f);
		var title = SkyWord(host, p.Title, Title, ts, new Vector2(x, y), ph ? 12 : 16, w); title.Mat().P("lit", 1f); In(title, new Vector2(0, 30)); y += ts * 0.5f + (ph ? 24 : 42 * u);
		var line = new Control { Position = new Vector2(x, y), MouseFilter = MouseFilterEnum.Ignore }; host.AddChild(line); float arm = ph ? 120 : 190 * u;
		line.Draw += () => { foreach (int s in new[] { -1, 1 }) line.DrawPolygon(new[] { new Vector2(s * 16, -1.4f), new Vector2(s * arm, 0), new Vector2(s * 16, 1.4f) }, new[] { GoldLight, GoldLight with { A = 0 }, GoldLight }); };
		Pip(line, Vector2.Zero, ph ? 10 : 11); line.Scale = new Vector2(0, 1); line.CreateTween().TweenProperty(line, "scale:x", 1f, 0.7).SetDelay(at).SetTrans(Tween.TransitionType.Quart).SetEase(Tween.EaseType.Out);
		// the text: as large as there is room above the page marks
		y += ph ? 22 : 40 * u; float foot = newsPips[0].Position.Y - (ph ? 22 : 34), tw = Math.Min(w, ph ? 620 : 640 * u); int bs = ph ? 29 : (int)(35 * u);
		while (bs > 20 && Body.GetMultilineStringSize(Lang.Tr(p.Text), HorizontalAlignment.Center, tw, bs).Y > foot - y) bs--;
		float Tall(float room) => Body.GetMultilineStringSize(Lang.Tr(p.Text), HorizontalAlignment.Center, room, bs).Y;
		for (float full = Tall(tw); tw > 200 && Tall(tw - 12) <= full; ) tw -= 12;   // as narrow as the same number of lines allows: no single word at the end
		float bh = Body.GetMultilineStringSize(Lang.Tr(p.Text), HorizontalAlignment.Center, tw, bs).Y + 4;
		In(AskLine(host, p.Text, y + bh / 2, tw, bs, x), new Vector2(0, 24));
	}

	// ---------------------------------------------------------------- the day side

	const string SweepCode = @"shader_type canvas_item;
uniform float front = 0.0; uniform float tail = 0.0;   // how far the light has come from the rift, and how far it is gone again
" + CrackFn + @"
void fragment() {
  float d = -crack_d(UV, TIME), far = top * aspect + 0.25;
  float jag = (n1(UV.y * 9.0) - 0.5) * 0.12 + (n1(UV.y * 34.0) - 0.5) * 0.03;
  float a = front * far - d + jag * step(0.001, front), b = d - (tail * (far + 0.1) - 0.1) - jag;   // inside the light: both above 0
  float in_ = smoothstep(-0.10, 0.0, a) * smoothstep(-0.16, 0.0, b);
  COLOR = vec4(mix(vec3(1.0, 0.93, 0.78), vec3(1.0, 0.995, 0.97), smoothstep(-0.1, 0.05, min(a, b))), step(0.0, d) * in_ * step(0.001, front));
}";
	// a sky with the sun's rays turning slowly behind what stands in it
	const string RaysCode = @"shader_type canvas_item;
uniform vec3 high; uniform vec3 low; uniform vec3 ray; uniform vec2 sun = vec2(0.3, 0.6); uniform float aspect = 1.6;
uniform sampler2D clouds : filter_linear, repeat_disable;
void fragment() {
  vec3 c = mix(high, low, smoothstep(0.0, 0.9, UV.y)); vec2 p = (UV - sun) * vec2(aspect, 1.0); float r = length(p), a = atan(p.y, p.x);
  float beam = smoothstep(-0.12, 0.12, sin(a * 11.0 + TIME * 0.05)) * 0.65 + smoothstep(-0.2, 0.2, sin(a * 7.0 - TIME * 0.035 + 1.3)) * 0.35;
  vec2 k = texture(clouds, vec2(clamp(UV.x + TIME * 0.0006, 0.001, 0.638) / 1.24, UV.y)).rg;
  c = mix(c, mix(low * 0.93, vec3(1.0, 0.996, 0.98), k.g), k.r * 0.75);
  c = mix(c, ray, beam * 0.5 * smoothstep(1.25, 0.1, r)); c = mix(c, vec3(1.0, 0.99, 0.94), exp(-r * r * 5.5) * 0.85);
  COLOR = vec4(c, 1.0);
}";
	// the challenge map lying before you: nearer at the foot, the far end in the haze
	const string TiltCode = @"shader_type canvas_item;
uniform sampler2D m0 : filter_linear_mipmap, repeat_disable; uniform sampler2D m1 : filter_linear_mipmap, repeat_disable; uniform sampler2D m2 : filter_linear_mipmap, repeat_disable;
uniform vec2 size; uniform float cam; uniform float g; uniform float reach; uniform float mid;
void fragment() {
  float z = 2.43 * size.y / (UV.y * size.y + 1.43 * size.y), y = cam - (z - 1.0) * reach, x = (480.0 + (UV.x * size.x - mid) * z / g) / 960.0;
  x = x < 0.0 ? -x : x > 1.0 ? 2.0 - x : x; float part = y / 1165.3333, i = floor(part), lod = max(log2(1.5 * z / g), 0.0);
  vec2 q = vec2(clamp(x, 0.001, 0.999), (8.0 + (part - i) * 1748.0) / 1764.0);
  vec3 c = i < 5.5 ? textureLod(m0, q, lod).rgb : i < 6.5 ? textureLod(m1, q, lod).rgb : textureLod(m2, q, lod).rgb;
  c = mix(c, vec3(0.93, 0.95, 0.96), smoothstep(0.22, -0.08, UV.y)); c = mix(vec3(dot(c, vec3(0.3, 0.59, 0.11))), c, 1.18);
  COLOR = vec4(c, 1.0);
}";
	// three rivals' places beside each other; night comes over them and goes again
	const string PlacesCode = @"shader_type canvas_item;
uniform sampler2D d0 : filter_linear, repeat_disable; uniform sampler2D d1 : filter_linear, repeat_disable; uniform sampler2D d2 : filter_linear, repeat_disable;
uniform sampler2D n0 : filter_linear, repeat_disable; uniform sampler2D n1_ : filter_linear, repeat_disable; uniform sampler2D n2 : filter_linear, repeat_disable;
uniform vec2 size; uniform vec4 lay[3];   // screen px per painting px, the screen's x of the painting's left edge, the painting's top row
uniform float clock = 0.0;
" + CrackFn + @"
void fragment() {
  float rift = mix(top, bottom, UV.y) + 0.02, jag = (n1(UV.y * 9.0 + 5.0) - 0.5) * 0.016 + (n1(UV.y * 37.0) - 0.5) * 0.005, x = (UV.x + jag) / rift * 3.0;
  int k = int(clamp(floor(x), 0.0, 2.0)); vec4 l = lay[k]; vec2 p = (UV * size - l.yz) / l.x / vec2(1920.0, 1200.0);
  vec2 dq = vec2(clamp(p.x / 0.75, 0.001, 0.999), clamp(p.y, 0.001, 0.999)), nq = vec2(clamp((p.x - 0.5) * 2.0, 0.001, 0.999), dq.y);
  vec3 day = k == 0 ? texture(d0, dq).rgb : k == 1 ? texture(d1, dq).rgb : texture(d2, dq).rgb, night = k == 0 ? texture(n0, nq).rgb : k == 1 ? texture(n1_, nq).rgb : texture(n2, nq).rgb;
  float line = (UV.x * size.x / size.y + UV.y * 0.45) / 1.45, t = fract(clock), come = smoothstep(0.18, 0.42, t) * 1.5 - 0.25, go = smoothstep(0.68, 0.92, t) * 1.5 - 0.25;
  float dark = smoothstep(line - 0.12, line + 0.12, come) * (1.0 - smoothstep(line - 0.12, line + 0.12, go));
  vec3 c = mix(day, night, dark) + vec3(1.0, 0.62, 0.36) * dark * (1.0 - dark) * 0.55;   // dusk and dawn
  float e = min(abs(x - 1.0), abs(x - 2.0)) * rift / 3.0 * size.x / size.y * 1200.0;
  c = mix(c, vec3(0.8, 0.82, 1.0), exp(-e * 0.09) * 0.55); c = mix(c, vec3(1.0), smoothstep(5.0, 3.0, e));
  COLOR = vec4(c, 1.0);
}";
	static Shader? newsSweep, newsRays, newsTilt, newsPlaces;

	/// The middle of the day side at height `y` (0..1 of the screen).
	float DayMid(float y) => CrackX(H * y) / 2;
	ColorRect NewsGround(Control host, ref Shader? s, string code)
	{
		var r = new ColorRect { Size = new Vector2(W, H), MouseFilter = MouseFilterEnum.Ignore, Material = new ShaderMaterial { Shader = S(ref s, code) } }; host.AddChild(r); return r;
	}
	/// A picture for a page's shader, let go with the page.
	static void Lend(ColorRect r, string name, string path) { var t = Now(path); var m = r.Mat(); Give(m, name, t); r.TreeExiting += () => { m.P(name, default); t.Dispose(); }; }

	void Rays(Control host, Vector2 sun, Color high, Color low, Color ray)
	{
		static Vector3 V(Color c) => new(c.R, c.G, c.B);
		var r = NewsGround(host, ref newsRays, RaysCode); var m = r.Mat().P("aspect", W / H).P("sun", sun / new Vector2(W, H)).P("high", V(high)).P("low", V(low)).P("ray", V(ray)); Give(m, "clouds", GD.Load<Texture2D>("res://assets/regular/sky.webp")); r.TreeExiting += () => m.P("clouds", default);
	}

	static readonly string[][] Fans =
	{
		new[] { "Great Shogun Shien", "Celestia, Lightsworn Angel", "Judgment Dragon", "Gladiator Beast Heraklinos", "Dark Armed Dragon" },
		new[] { "Blizzard Dragon", "Lumina, Lightsworn Summoner", "Gladiator Beast Darius", "Phantom Dragon", "Darklord Zerato", "Chaos Sorcerer", "Grandmaster of the Six Samurai", "Il Blud" },
		new[] { "The Six Samurai - Zanji", "Garoth, Lightsworn Warrior", "Solar Recharge", "Gemini Summoner", "Gladiator Beast Gyzarus", "Allure of Darkness", "Enishi, Shien's Chancellor", "Wulf, Lightsworn Beast", "Mystical Cards of Light" },
	};
	/// Three fans of new cards behind one another, spreading out of one pack; the farther ones lighter, as in haze.
	void NewCards(Control host)
	{
		float k = Math.Min(H / 1200, CrackX(H * 0.6f) / 1010), x = DayMid(0.55f), foot = H * (TouchInput.Phone ? 1.13f : 1.09f);
		Rays(host, new Vector2(x, H * 0.52f), new Color(0.36f, 0.62f, 0.9f), new Color(0.84f, 0.93f, 0.98f), new Color(0.98f, 0.98f, 0.9f));
		if (TouchInput.Phone) k = Math.Min(H / 1070, CrackX(H * 0.5f) / 860);
		for (int f = 2; f >= 0; f--)
		{
			var names = Fans[f].Where(n => Db.ByName.ContainsKey(n)).ToArray(); float h = (f == 0 ? 470 : f == 1 ? 330 : 270) * k, r = (f == 0 ? 560 : f == 1 ? 860 : 1075) * k, wide = f == 0 ? 15.5f : f == 1 ? 11.5f : 9.6f;
			foreach (int i in Enumerable.Range(0, names.Length).OrderByDescending(i => Math.Abs(i - (names.Length - 1) / 2f)))   // the middle one on top
			{
				float a = Mathf.DegToRad((i - (names.Length - 1) / 2f) * wide); int row = f;
				var c = Card(host, Db.ByName[names[i]][0], new Vector2(x, foot - r), h, 0, 1f, large: f == 0); c.PivotOffset = new Vector2(c.Size.X / 2, h / 2 + r); float dim = f == 0 ? 0 : f == 1 ? 0.12f : 0.26f;
				c.Rotation = 0; c.Modulate = f == 0 ? Colors.White : new Color(1, 1, 1).Lerp(new Color(0.72f, 0.82f, 0.95f), dim * 2.4f);
				var t = c.CreateTween(); t.TweenProperty(c, "rotation", a, 1.0 + f * 0.15).SetDelay(0.2 + (2 - f) * 0.1).SetTrans(Tween.TransitionType.Quart).SetEase(Tween.EaseType.Out);
				t.TweenCallback(Callable.From(() => { var s = c.CreateTween().SetLoops(); foreach (float to in new[] { 0.012f, -0.012f }) s.TweenProperty(c, "rotation", a + to * (row == 1 ? -1 : 1), 3.6).SetTrans(Tween.TransitionType.Sine).SetEase(Tween.EaseType.InOut); }));
			}
		}
	}

	/// Everyone new, in three rows: the middle of the face (0..1 of the day side's width at that height, of the screen's height), the face's width in
	/// screen heights. Many pictures end at the waist or the knees: the row in front stands over that end, and mist (an empty name) lies between the rows.
	static readonly (string Who, float X, float Y, float Face)[] Crowd =
	{
		("yubel", 0.5f, 0.2f, 0.135f), ("rafael", 0.17f, 0.225f, 0.125f), ("viper", 0.83f, 0.225f, 0.115f), ("", 0, 0.40f, 0.62f),
		("adrian", 0.37f, 0.38f, 0.118f), ("jim", 0.68f, 0.385f, 0.13f), ("axel", 0.09f, 0.455f, 0.145f), ("sartorius", 0.93f, 0.475f, 0.135f), ("", 0, 0.60f, 0.86f),
		("noah", 0.28f, 0.6f, 0.125f), ("espa", 0.9f, 0.67f, 0.125f), ("arkana", 0.54f, 0.615f, 0.155f), ("paradox", 0.17f, 0.825f, 0.155f), ("jesse", 0.72f, 0.745f, 0.165f),
	};
	void NewRivals(Control host)
	{
		var low = new Color(1, 0.85f, 0.66f); Rays(host, new Vector2(DayMid(0.3f), H * 0.3f), new Color(0.98f, 0.56f, 0.38f), low, new Color(1, 0.95f, 0.78f)); double at = 0.15; float k = TouchInput.Phone ? Math.Clamp(CrackX(H * 0.5f) / H / 0.816f * 0.83f, 0.9f, 1.17f) : 1;
		foreach (var (who, x, y, face) in Crowd)
		{
			if (who == "")
			{
				var g = new GradientTexture2D { Width = 4, Height = 128, FillFrom = Vector2.Zero, FillTo = Vector2.Down, Gradient = new Gradient { Offsets = new[] { 0f, 1f }, Colors = new[] { low with { A = 0 }, low } } };
				Pic(host, g, new Vector2(0, H * y), new Vector2(W, H * (face - y))); Pic(host, g, new Vector2(0, H * face), new Vector2(W, H)).FlipV = true; continue;
			}
			if (Tournament.Everyone.FirstOrDefault(d => d.Key == who) is not { } d) continue;
			var rv = RivalPanels.Of(d); if (!RivalPanels.HasPortrait(rv)) continue;
			var t = RivalPanels.Portrait(rv); var f = RivalPanels.Face(rv); float s = face * k * H / (f.Z * t.GetWidth()); var size = new Vector2(t.GetWidth(), t.GetHeight()) * s;
			var to = new Vector2(CrackX(H * y) * x - (f.X + f.Z / 2) * size.X, H * y - (f.Y + f.W / 2) * size.Y);
			var p = Pic(host, t, to + new Vector2(0, 150), size); p.Modulate = new Color(1, 1, 1, 0);
			var tw = p.CreateTween().SetParallel(); tw.TweenProperty(p, "modulate:a", 1f, 0.25).SetDelay(at); tw.TweenProperty(p, "position", to, 0.7).SetDelay(at).SetTrans(Tween.TransitionType.Quart).SetEase(Tween.EaseType.Out); at += 0.05;
		}
	}

	/// The first stretch of the challenge map: you move up it, and the trail turns gold behind you.
	void NewMap(Control host)
	{
		var r = NewsGround(host, ref newsTilt, TiltCode); for (int i = 0; i < 3; i++) Lend(r, $"m{i}", $"res://assets/challenge_map/map_{5 + i}.jpg");
		float mid = DayMid(0.75f) * 1.2f, g = Math.Max(mid * 2 / 890, H / 1200 * 1.1f), reach = 2.43f * H / (0.8f * g);
		var m = r.Mat().P("size", new Vector2(W, H)).P("g", g).P("reach", reach).P("mid", mid); var way = new NewsTrail { Size = new Vector2(W, H), G = g, Reach = reach, Mid = mid, MouseFilter = MouseFilterEnum.Ignore }; host.AddChild(way);
		void Go(float v) { way.Cam = Mathf.Lerp(9080, 7760, v); way.Done = v * 10.99f; m.P("cam", way.Cam); way.QueueRedraw(); }
		Go(0); way.CreateTween().TweenMethod(Callable.From<float>(Go), 0f, 1f, 3.4).SetDelay(0.35).SetTrans(Tween.TransitionType.Cubic).SetEase(Tween.EaseType.InOut);
	}
	sealed partial class NewsTrail : Control
	{
		public float Cam, G, Reach, Mid, Done;
		Vector2[] at = null!; List<(int A, List<Vector2> Dots)> trail = null!;
		public override void _Ready() { at = ChallengeSelect.StopsOnMap; trail = ChallengeSelect.Trail.Where(t => at[t.B].Y > 5700).Select(t => (t.A, ChallengeSelect.Dots(at, t.A, t.B))).ToList(); }
		/// A point of the map on the screen, and how near it is (1 = at the foot).
		(Vector2 At, float K) See(Vector2 p) { float z = Math.Max(0.6f, 1 + (Cam - p.Y) / Reach); return (new Vector2(Mid + (p.X - 480) * G / z, 2.43f * Size.Y / z - 1.43f * Size.Y), 1 / z); }
		public override void _Draw()
		{
			float u = Size.Y / (TouchInput.Phone ? 900 : 1200); int now = (int)Done;
			foreach (var (a, dots) in trail) foreach (var p in dots) { var (q, k) = See(p); if (q.Y < 30 || q.Y > Size.Y + 20) continue; DrawSetTransform(q, 0, new Vector2(k, k * 0.8f) * 1.35f * u); ChallengeSelect.DrawDot(this, Vector2.Zero, a < now, a > now, Math.Clamp((q.Y - 30) / 120, 0, 1)); }
			for (int i = at.Length - 1; i >= 0; i--)   // far ones first
			{
				var (q, k) = See(at[i]); if (q.Y < 40 || q.Y > Size.Y + 90) continue;
				bool on = i == now; float s = k * 1.5f * u * (on ? 1.18f : 1), rad = 36; DrawSetTransform(q, 0, new Vector2(s, s));
				ChallengeSelect.DrawStop(this, Vector2.Zero, rad, on, i < now, i <= now); if (i > now) continue;
				string n = $"{i + 1}"; const int size = 30; float w = Title.GetStringSize(n, HorizontalAlignment.Left, -1, size).X - 6;   // Title puts 6 after every letter
				DrawString(Title, new Vector2(-w / 2, size * 0.36f), n, HorizontalAlignment.Left, -1, size, i < now ? Ink : Silver);
			}
			DrawSetTransform(Vector2.Zero);
		}
	}

	void NewLook(Control host)
	{
		var where = new[] { "volcano", "castle", "crystal" }; Soon(where.SelectMany(p => new[] { $"res://assets/regular/{p}_day.jpg", $"res://assets/regular/{p}_night.jpg" }).ToArray());
		var r = NewsGround(host, ref newsPlaces, PlacesCode); for (int i = 0; i < 3; i++) { Lend(r, $"d{i}", $"res://assets/regular/{where[i]}_day.jpg"); Lend(r, i == 1 ? "n1_" : $"n{i}", $"res://assets/regular/{where[i]}_night.jpg"); }
		// day and night pictures share only the painting's columns 960 to 1440: each strip shows a part of those
		var lay = new Godot.Collections.Array<Vector4>(); float a = CrackX(0) + 0.02f * W, b = CrackX(H) + 0.02f * W;
		for (int i = 0; i < 3; i++) { float lo = Math.Min(a, b) * i / 3 - 0.012f * W, hi = Math.Max(a, b) * (i + 1) / 3 + 0.012f * W, s = Math.Max(H / 1200, (hi - lo) / 474); lay.Add(new Vector4(s, lo - (963 + (474 - (hi - lo) / s) / 2) * s, (H - 1200 * s) * 0.42f, 0)); }
		var m = r.Mat().P("aspect", W / H).P("top", Top).P("bottom", Bottom).P("size", new Vector2(W, H)).P("lay", lay);
		r.CreateTween().SetLoops().TweenMethod(Callable.From<float>(v => m.P("clock", v)), 0f, 1f, 11.0);
	}

	/// Up the tower to its last floor, the halls open and lit.
	void NewTower(Control host)
	{
		bool ph = TouchInput.Phone; float z = Math.Min(ph ? H / 830 : H / 1200, CrackX(H * 0.75f) / 880), left = DayMid(0.55f) - AxisX * z;
		var land = new TowerLand { Z = z, Left = left }; host.AddChild(land); land.Lay(W, H, 1.2f, 1.2f, false);   // its own rift off the screen: the cover brings the real one
		var run = Gauntlet.Climb(Tournament.Roster, new Rng(5)); var pan = new Control { MouseFilter = MouseFilterEnum.Ignore }; host.AddChild(pan); int n = run.Order.Length;
		var halls = Enumerable.Range(n - 7, 7).Select(i => Hall(pan, run, i, i, z, left)).ToList();
		void Go(float v)
		{
			float y0 = land.Show(Mathf.Lerp(H * 0.62f - HallFoot(n - 5) * z, H * (ph ? 0.80f : 0.70f) - HallFoot(n - 1) * z, v)); pan.Position = new Vector2(0, y0);
			foreach (var h in halls) h.Visible = y0 + h.Position.Y > -60 * z && y0 + h.Position.Y - HallH * z - 50 * z < H;   // only those on the screen
		}
		Go(0); pan.CreateTween().TweenMethod(Callable.From<float>(Go), 0f, 1f, 2.8).SetDelay(0.3).SetTrans(Tween.TransitionType.Cubic).SetEase(Tween.EaseType.InOut);
	}

	/// The stadium at the final: the cup is yours, if you stay for the duel.
	void GoodToKnow(Control host)
	{
		bool ph = TouchInput.Phone; float x = DayMid(0.55f), s = Math.Max(H / 1200, CrackX(0) / 1500), d = H * (ph ? 0.36f : 0.32f), my = H * 0.43f; var t = Now("res://assets/tournament/stadium.jpg");
		var p = Pic(host, t, new Vector2(x - 960 * s, H * 0.70f - 818 * s), new Vector2(1920, 1200) * s); if (p.Position.Y > 0) p.Position = p.Position with { Y = 0 }; if (p.Position.Y + p.Size.Y < H) p.Position = p.Position with { Y = H - p.Size.Y };
		p.TreeExiting += () => { p.Texture = null; t.Dispose(); };
		var c = new Control { Position = new Vector2(x, my), Scale = Vector2.One * 0.8f, Modulate = new Color(1, 1, 1, 0), MouseFilter = MouseFilterEnum.Ignore }; host.AddChild(c);
		Laurel(c, Vector2.Zero, d); var me = Cosmetics.Framed(Avatar, P.Frame, d * 1.12f); me.Position = -Vector2.One * d * 0.56f; me.MouseFilter = MouseFilterEnum.Ignore; c.AddChild(me); Cup(c, new Vector2(0, d * 0.56f), d * 0.42f);
		var tw = c.CreateTween().SetParallel(); tw.TweenProperty(c, "modulate:a", 1f, 0.3).SetDelay(0.2); tw.TweenProperty(c, "scale", Vector2.One, 0.7).SetDelay(0.2).SetTrans(Tween.TransitionType.Quart).SetEase(Tween.EaseType.Out);
		host.AddChild(new Party { Size = new Vector2(CrackX(0), H), Wait = 0.5, Paper = 60, Big = ph ? 70 : 105, Bursts = new[] { new Vector2(x * 0.36f, H * 0.17f), new Vector2(x * 1.68f, H * 0.14f), new Vector2(x * 0.98f, H * 0.09f) }, MouseFilter = MouseFilterEnum.Ignore });
	}
}
