using Godot;
using PoC.Engine;

namespace PoC.Game.UI;

/// The regular duel's own look (user's picks 2026-12-26): the rivals as posters on a brick wall by day, and beyond the rift
/// the picked rival at home at night: twelve painted places shared by the 33 rivals. The duel's setup and its results stand
/// in that place, one wide scene the rift only turns from day into night (never the same view twice: user). Shared by
/// RivalSelect, DuelSetup and Results.Place.cs. Paintings: tools/regular_map (bake.py).
public abstract partial class RiftMenu
{
    static readonly Dictionary<string, string> HomeOf = new()
    {
        ["kaiba"] = "city", ["noah"] = "city", ["espa"] = "city", ["aster"] = "city", ["mako"] = "coast", ["rafael"] = "coast",
        ["jaden"] = "academy", ["zane"] = "academy", ["alexis"] = "academy", ["syrus"] = "academy", ["bastion"] = "academy", ["crowler"] = "academy",
        ["yugi"] = "town", ["joey"] = "town", ["ishizu"] = "temple", ["marik"] = "temple", ["odion"] = "temple", ["pegasus"] = "castle", ["paradox"] = "castle",
        ["weevil"] = "swamp", ["viper"] = "swamp", ["rex"] = "volcano", ["jim"] = "volcano", ["axel"] = "volcano", ["chazz"] = "peaks", ["adrian"] = "peaks",
        ["mai"] = "fair", ["keith"] = "fair", ["arkana"] = "fair", ["bakura"] = "haunted", ["yubel"] = "haunted", ["jesse"] = "crystal", ["sartorius"] = "crystal",
    };
    /// Where a rival lives (a new one without a place of their own: the city).
    public static string PlaceOf(string rival) => HomeOf.GetValueOrDefault(rival, "city");

    // posters.webp: RANDOM first, then everyone in this order, 7 to a row (bake.py ORDER)
    protected static readonly string[] PosterOrder = "random yugi kaiba joey mai pegasus marik bakura ishizu odion weevil rex mako keith rafael arkana paradox noah espa jaden zane chazz alexis bastion syrus aster crowler jesse sartorius axel jim adrian viper yubel".Split(' ');
    protected const float PosterRatio = 230f / 172;

    /// The part of a 1920 x 1200 painting on this screen (origin, size), `y` = which part of its height where the screen is wider: 0 top, 1 foot.
    /// A narrower screen keeps the right end: that is where the landmarks stand.
    Vector4 PartOf(string place)
    {
        if (place == "hall") return HallPart();   // RiftMenu.Hall.cs
        float s = Math.Max(W / 1920, H / 1200), w = W / (1920 * s), h = H / (1200 * s);
        return new Vector4(1 - w, (1 - h) * HighOf(place), w, h);
    }
    static float HighOf(string place) => place switch { "wall" or "town" => 0, "city" => 0.12f, "castle" => 0.1f, "temple" => 0.5f, "shopwall" => 1, _ => 0.35f };

    const string LandCode = @"shader_type canvas_item;
uniform sampler2D day : filter_linear, repeat_disable; uniform sampler2D night : filter_linear, repeat_disable; uniform sampler2D before : filter_linear, repeat_disable;
uniform vec4 day_part; uniform vec4 night_part; uniform vec4 before_part;   // of the whole painting; `day` holds its left 3/4, the others its right half
uniform float come = 1.0;      // from `before` to `night`
uniform float paper = 0.0;     // over the light side: 1 = all of it, thinning downwards (setup), 2 = round the words, top left (results)
uniform vec2 halo = vec2(0.0); // the title's corner
uniform float cap = 0.0;       // > 0: only the light side's top strip, for what scrolls away under it
uniform float shade = 0.0;     // darker at the dark side's top, for the name
uniform float burst = 0.0;
" + CrackFn + @"
vec3 dark(sampler2D t, vec4 part, vec2 uv) { return texture(t, vec2(clamp((part.x + uv.x * part.z - 0.5) * 2.0, 0.001, 0.999), part.y + uv.y * part.w)).rgb; }
void fragment() {
  vec2 uv = SCREEN_UV; float d = crack_d(uv, TIME); vec3 c;
  if (d < 0.0) {
    c = texture(day, vec2(clamp((day_part.x + uv.x * day_part.z) / 0.75, 0.001, 0.999), day_part.y + uv.y * day_part.w)).rgb;
    c *= mix(1.0, 0.86, smoothstep(-0.06, 0.0, d));
    vec3 sheet = vec3(0.972, 0.953, 0.902);
    if (halo.x > 0.0) c = mix(c, sheet, smoothstep(1.0, 0.4, length((uv - vec2(0.1, 0.05)) / halo)));
    if (paper > 1.5) { float r = length(uv - vec2(0.12, 0.1)) / 0.75; c = mix(c, sheet, r < 0.45 ? mix(0.92, 0.6, r / 0.45) : mix(0.6, 0.0, min((r - 0.45) / 0.55, 1.0))); }
    else if (paper > 0.5) c = mix(c, sheet, uv.y < 0.3 ? mix(0.88, 0.66, uv.y / 0.3) : mix(0.66, 0.5, (uv.y - 0.3) / 0.7));
  } else {
    c = come < 1.0 ? mix(dark(before, before_part, uv), dark(night, night_part, uv), come) : dark(night, night_part, uv);
    c = mix(c, vec3(0.024, 0.031, 0.094), shade * (uv.y < 0.2 ? mix(0.62, 0.14, uv.y / 0.2) : mix(0.14, 0.0, min((uv.y - 0.2) * 10.0, 1.0))));
    c += vec3(0.55, 0.5, 0.75) * exp(-d * 16.0) * 0.26;
  }
  c += exp(-abs(d) * max(230.0 - 170.0 * burst, 40.0)) * (1.4 + burst * 2.0);
  COLOR = vec4(min(c, vec3(1.0)), cap > 0.0 ? (d < 0.0 ? smoothstep(cap, cap * 0.82, uv.y) : 0.0) : 1.0);
}";

    // what stands on the dark side: nothing of it crosses the rift, and the rift's light falls on it; `rim` = a cool edge of light round a rival
    const string AfterDarkCode = @"shader_type canvas_item;
uniform float rim = 0.0; uniform float foot = 0.0;   // foot: how dark it gets towards its lower end
" + CrackFn + @"
void fragment() {
  float d = crack_d(SCREEN_UV, TIME);
  vec4 c = texture(TEXTURE, UV);
  if (rim > 0.0 && c.a < 0.98) {
    float a = 0.0;
    for (int i = 0; i < 8; i++) { float k = float(i) * 0.7854; vec2 o = vec2(cos(k), sin(k)) * TEXTURE_PIXEL_SIZE * rim; a += texture(TEXTURE, UV + o).a + texture(TEXTURE, UV + o * 0.5).a; }
    a *= 0.0625 * 0.75;
    c = vec4(mix(vec3(0.62, 0.77, 1.0), c.rgb, c.a), max(c.a, a));
  }
  c.rgb *= 1.0 - foot * smoothstep(0.15, 1.0, UV.y);
  c.rgb = min(c.rgb + exp(-max(d, 0.0) * 200.0), vec3(1.0));
  COLOR = vec4(c.rgb, c.a * smoothstep(0.0, 0.002, d) * COLOR.a);
}";
    static Shader? landShader, afterDark;
    /// A picture for a shader, without the C# copy of it that would keep it in memory until .NET next collects.
    protected static void Give(ShaderMaterial m, string name, Texture2D? t) { using Variant v = t!; m.SetShaderParameter(name, v); }

    /// Paintings read side by side on Godot's own threads, asked for before they are needed (one after another they were most of a screen's opening).
    protected static void Soon(params string[] paths) { foreach (var p in paths) if (!ResourceLoader.HasCached(p) && ResourceLoader.LoadThreadedGetStatus(p) == ResourceLoader.ThreadLoadStatus.InvalidResource) ResourceLoader.LoadThreadedRequest(p); }
    protected static Texture2D Now(string path) => ResourceLoader.LoadThreadedGetStatus(path) is ResourceLoader.ThreadLoadStatus.InProgress or ResourceLoader.ThreadLoadStatus.Loaded ? (Texture2D)ResourceLoader.LoadThreadedGet(path) : GD.Load<Texture2D>(path);

    /// The painting behind a whole screen. Its night can change (another rival picked): the new one is read in the
    /// background and fades in. At most three pictures (5-7 MB of video memory each) are held, none of them for a duel.
    protected sealed partial class PlaceLand : ColorRect
    {
        public Func<string, Vector4> Part = null!;
        ShaderMaterial m = null!;
        Texture2D? day, night, before;
        string shown = "", want = "", coming = "";
        Tween? fade;
        static string File(string place, bool dark) => $"res://assets/regular/{place}_{(dark ? "night" : "day")}.jpg";

        public void Lay(ShaderMaterial mat, string dayOf, string nightOf)
        {
            Material = m = mat; MouseFilter = MouseFilterEnum.Ignore;
            Soon(File(dayOf, false), File(nightOf, true)); day = Now(File(dayOf, false)); night = Now(File(nightOf, true));
            Give(m, "day", day); Give(m, "night", night);
            m.P("day_part", Part(dayOf)).P("night_part", Part(nightOf));
            shown = want = nightOf;
        }
        /// For a shader without a day picture (the shop): nothing until the first Night().
        public void Lay(ShaderMaterial mat) { Material = m = mat; MouseFilter = MouseFilterEnum.Ignore; }
        public Texture2D? Day => day;
        public string Shown => want;
        public void Night(string place) { want = place; }

        public override void _Process(double delta)
        {
            if (coming != "")
            {
                if (ResourceLoader.LoadThreadedGetStatus(File(coming, true)) == ResourceLoader.ThreadLoadStatus.InProgress) return;
                var t = ResourceLoader.LoadThreadedGet(File(coming, true)) as Texture2D;
                string got = coming; coming = "";
                if (got != want || t == null) t?.Dispose();
                else
                {
                    fade?.Kill(); Forget();
                    before = night; night = t; shown = got;
                    Give(m, "before", before); Give(m, "night", night);
                    m.P("before_part", m.GetShaderParameter("night_part")).P("night_part", Part(got)).P("come", 0f);
                    fade = CreateTween();
                    fade.TweenMethod(Callable.From<float>(v => m.P("come", v)), 0f, 1f, 0.35);
                    fade.TweenCallback(Callable.From(Forget));
                }
            }
            if (coming == "" && want != shown) { coming = want; ResourceLoader.LoadThreadedRequest(File(coming, true)); }
        }
        void Forget() { m.P("come", 1f).P("before", default); before?.Dispose(); before = null; }

        public override void _ExitTree()
        {
            if (coming != "") (ResourceLoader.LoadThreadedGet(File(coming, true)) as Texture2D)?.Dispose();
            coming = ""; want = shown;
            fade?.Kill(); Forget();
            m.P("day", default).P("night", default);
            day?.Dispose(); night?.Dispose(); day = night = null;
        }
    }

    /// Rift() with a painting instead of its own ground: by day `dayOf`, beyond the rift `nightOf`.
    protected PlaceLand Land(string dayOf, string nightOf, float paper = 0, Vector2 halo = default)
    {
        HideGround();
        bg = new ShaderMaterial { Shader = S(ref landShader, LandCode) }.P("aspect", W / H).P("top", Top).P("bottom", Bottom).P("paper", paper).P("halo", halo).P("shade", 1f);
        var land = new PlaceLand { Size = new Vector2(W, H), Part = PartOf };
        land.Lay(bg, dayOf, nightOf);
        (stage ?? this).AddChild(land);
        return land;
    }

    /// The painting's top strip again, over a list that scrolls away under the title.
    protected void LandCap(PlaceLand land, float h, Vector2 halo)
    {
        var m = new ShaderMaterial { Shader = S(ref landShader, LandCode) }.P("aspect", W / H).P("top", Top).P("bottom", Bottom).P("halo", halo).P("cap", h / H).P("day_part", PartOf("wall"));
        Give(m, "day", land.Day);
        var c = new ColorRect { Size = new Vector2(CrackX(0) + 40, h), Material = m, MouseFilter = MouseFilterEnum.Ignore };
        AddChild(c);
        c.TreeExiting += () => m.P("day", default);
    }

    ShaderMaterial AfterDark(float rim = 0, float foot = 0) => new ShaderMaterial { Shader = S(ref afterDark, AfterDarkCode) }.P("aspect", W / H).P("top", Top).P("bottom", Bottom).P("rim", rim).P("foot", foot);

    /// A picture that stays on the dark side of the rift.
    protected TextureRect InTheDark(Control host, Texture2D? t, Rect2 r, float rim = 0, float foot = 0)
    {
        var p = Pic(host, t, r.Position, r.Size);
        p.Material = AfterDark(rim, foot);
        return p;
    }

    /// A rival standing on the screen's foot in their own place, `h` high at most, their middle at `x`. Two portraits are
    /// cut off at their left side: that edge goes under the rift.
    protected TextureRect AtHome(Control host, RivalPanels.Rival r, string mood, float x, float h, float maxW)
    {
        var t = RivalPanels.Portrait(r, mood);
        bool cut = r.File == "sartorius" || r.File == "kaiba" && mood == "_sad";
        if (cut) maxW = W - CrackX(H) + 12;
        float w = Math.Min(h * t.GetWidth() / t.GetHeight(), maxW); if (cut) w = maxW;
        h = w * t.GetHeight() / t.GetWidth();
        return InTheDark(host, t, new Rect2(cut ? CrackX(H) - 12 : x - w / 2, H + 4 - h, w, h), 9);
    }

    /// A rival behind a ledge at `ledge`: the face about `face` wide for everyone, the head at `top`, never wider than the room
    /// right of `left`, and always long enough to reach the ledge. `q` = where the face should be.
    protected TextureRect BehindLedge(Control host, RivalPanels.Rival r, float q, float ledge, float top, float face, float left)
    {
        var t = RivalPanels.Portrait(r); var f = RivalPanels.Face(r); float u = TouchInput.Phone ? 1 : H / 1200;
        float iw = t.GetWidth(), ih = t.GetHeight(), need = ledge + 14 - top, room = W - left + 30 * u;
        float s = Math.Max(face / (f.Z * iw), Math.Max(need / ih, 0.36f * room / iw));   // a slim one not too small
        if (s * iw > room) { s = room / iw; top = Math.Max(top, ledge + 14 - s * ih); }
        float w = s * iw, mid = (f.X + f.Z / 2) * w;   // between the picture's middle and the face's
        float x = Math.Clamp(q - (w / 2 + mid) / 2, Math.Min(left - 20 * u, W - w), W - w + 30 * u);
        return InTheDark(host, t, new Rect2(x, top, w, s * ih), 9);
    }

    /// The name and how hard, over the night.
    protected void NightName(Control host, float x, float w, string name, OpponentPick pick, bool over)
    {
        bool ph = TouchInput.Phone; float u = ph ? 1 : H / 1200; var ink = new Color(0.024f, 0.04f, 0.11f);
        if (over && !ph) Edged(Exact(host, "YOUR RIVAL", Title, 18 * u, new Color(0.83f, 0.85f, 0.925f), new Rect2(x, 62 * u, w, 30 * u)), ink, 10);
        Edged(Exact(host, name, Title, ph ? 42 : 58 * u, new Color(1, 0.84f, 0.48f), new Rect2(x, ph ? 24 : 90 * u, w, ph ? 52 : 68 * u)), ink, 12);
        float low = Lang.Code == "ar" ? ph ? 8 : 12 * u : 0;   // Arabic names hang lower
        Edged(Exact(host, $"{Lang.Tr(pick.Tier)}  ·  {Lang.Tr("LEVEL")} {pick.Level}", Title, ph ? 18 : 20 * u, Session.TierColor(pick.Level).Lightened(0.15f), new Rect2(x, (ph ? 76 : 158 * u) + low, w, ph ? 28 : 32 * u)), ink, ph ? 6 : 10);
    }

    static Texture2D Sheet34 => GD.Load<Texture2D>("res://assets/regular/posters.webp");
    /// A rival's poster (`key` "random": the question mark) at `r`, its nail on top; words go on its lower strip.
    protected static TextureRect Poster(Control host, string key, Rect2 r)
    {
        const float k = 1.5f, cw = 196 * k, ch = 256 * k; int i = Math.Max(0, Array.IndexOf(PosterOrder, key));
        using var sheet = Sheet34;   // the node keeps both; C#'s own hold would keep the sheet in memory until .NET next collects
        using var t = new AtlasTexture { Atlas = sheet, Region = new Rect2(i % 7 * cw, i / 7 * ch, cw, ch) };
        float s = r.Size.X / 172;
        return Pic(host, t, r.Position - new Vector2(10, 10) * s, new Vector2(196, 256) * s);
    }
    /// A tier's colour in ink on paper.
    protected static Color TierInk(int level) => level switch { <= 2 => new Color(0.16f, 0.5f, 0.27f), <= 4 => new Color(0.14f, 0.38f, 0.69f), 5 => new Color(0.7f, 0.34f, 0.05f), _ => new Color(0.69f, 0.15f, 0.15f) };
}
