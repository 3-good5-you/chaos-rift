using Godot;
using PoC.Engine;

namespace PoC.Game.UI;

/// Grandpa's game shop, the look of RIVAL DECKS (user's pick 2026-12-26): one room from day to night. By day the shelf with
/// every duelist's deck box; beyond the rift the lit glass counter with their decks, or (step 2) the counter alone, the rival
/// behind it and their own place through the shop's window. Paintings: tools/regular_map/shop.py; the places outside: Places.cs.
public abstract partial class RiftMenu
{
    // The whole room in one pass: the wall over the shelves, shelf rows that scroll with their list, the glass rows that scroll
    // with theirs, the counter's front, the window. All lengths in screen units.
    const string ShopCode = @"shader_type canvas_item;
uniform sampler2D strip_day : filter_linear, repeat_disable; uniform sampler2D strip_night : filter_linear, repeat_disable;
uniform sampler2D shelf : filter_linear, repeat_enable; uniform sampler2D glass : filter_linear, repeat_enable; uniform sampler2D counter : filter_linear, repeat_enable;
uniform sampler2D window : filter_linear, repeat_disable;
uniform sampler2D night : filter_linear, repeat_disable, hint_default_black; uniform sampler2D before : filter_linear, repeat_disable, hint_default_black;
uniform vec4 night_part; uniform vec4 before_part; uniform float come = 1.0;   // as in the places' shader, but of the picture itself
uniform vec2 view; uniform float strip_h; uniform float strip_end;   // the day strip's right end
uniform float shelf_row; uniform float shelf_y = 0.0;
uniform float glass_h; uniform float glass_row; uniform float glass_y = 0.0; uniform float glass_end;   // the night strip's height, a glass row, where the counter's front begins
uniform float rival = 0.0;     // 1 = step 2
uniform float ledge; uniform vec4 panes;   // step 2: the counter's height, the window's panes (x, y, w, h)
uniform vec2 halo;
uniform float burst = 0.0;
" + CrackFn + @"
vec3 front(vec2 p, float y) { return texture(counter, vec2(p.x / (view.y * COUNTER), min((p.y - y) / (view.y * COUNTER) * 3.529, 0.995))).rgb; }
void fragment() {
  vec2 uv = SCREEN_UV, p = uv * view; float d = crack_d(uv, TIME); vec3 c;
  if (d < 0.0) {
    if (p.y < strip_h) c = texture(strip_day, vec2(clamp(1.0 - (strip_end - p.x) / (strip_h * 6.5455), 0.001, 0.999), p.y / strip_h)).rgb;
    else { c = texture(shelf, vec2(p.x / (shelf_row * 5.8537), (p.y - strip_h + shelf_y) / (shelf_row * 3.0))).rgb; c *= mix(0.55, 1.0, smoothstep(0.0, shelf_row * 0.1, p.y - strip_h)); }
    float ray = uv.x - mix(0.41, 0.19, uv.y); c += vec3(1.0, 0.92, 0.7) * 0.13 * smoothstep(0.17, 0.05, abs(ray));   // sun from a window behind you
    c = mix(c, vec3(0.972, 0.953, 0.902), smoothstep(1.0, 0.45, length((uv - vec2(0.1, 0.04)) / halo)) * 0.95);
    c *= mix(1.0, 0.86, smoothstep(-0.06, 0.0, d));
  } else {
    if (rival > 0.5) {
      if (p.y < ledge) {
        vec4 w = texture(window, vec2((uv.x - 0.46) / 0.54, p.y / ledge));
        vec2 o = clamp((p - panes.xy) / panes.zw, 0.0, 1.0);
        vec3 out_ = texture(night, night_part.xy + o * night_part.zw).rgb;
        if (come < 1.0) out_ = mix(texture(before, before_part.xy + o * before_part.zw).rgb, out_, come);
        out_ = mix(out_, vec3(0.024, 0.031, 0.094), 0.45 * smoothstep(0.3, 0.0, o.y));
        float s = o.x + o.y * 0.4; out_ += vec3(0.87, 0.96, 1.0) * 0.06 * (step(0.32, s) * step(s, 0.46) + step(0.98, s) * step(s, 1.03));
        c = mix(out_, w.rgb, w.a);
      } else c = front(p, ledge);
      vec2 g = (p - vec2(view.x * 0.77, ledge)) / vec2(view.x * 0.3, view.y * 0.2); c += vec3(1.0, 0.66, 0.3) * 0.16 * exp(-dot(g, g));
    }
    else if (p.y < glass_h) c = texture(strip_night, vec2(clamp(1.0 - (view.x - p.x) / (strip_h * 6.5455), 0.001, 0.999), min(p.y / strip_h, 0.995))).rgb;
    else if (p.y < glass_end) {
      c = texture(glass, vec2(0.5, (p.y - glass_h + glass_y) / glass_row)).rgb;
      float s = (p.x - view.x * 0.47) / (view.x * 0.53) + 0.42 * (p.y - glass_h) / (glass_end - glass_h);
      c += vec3(0.87, 0.96, 1.0) * 0.035 * (step(0.24, s) * step(s, 0.39) + step(0.8, s) * step(s, 0.85));
    }
    else c = front(p, glass_end);
    c += vec3(0.55, 0.5, 0.75) * exp(-d * 16.0) * 0.26;
  }
  c += exp(-abs(d) * max(230.0 - 170.0 * burst, 40.0)) * (1.4 + burst * 2.0);
  COLOR = vec4(min(c, vec3(1.0)), 1.0);
}";
    static Shader? shopShader;
    static readonly string[] ShopParts = { "strip_day", "shelf", "counter" };

    /// Rift() with the shop instead of its own ground. The returned land's Night(place) changes what the window shows.
    protected PlaceLand ShopRoom(float strip, float glassTop, float glassRow, float glassEnd, float ledge, Rect2 panes)
    {
        ((CanvasItem)GetChild(GetChildCount() - 1)).Visible = false;   // its smoke is the dearest part of a menu
        string ph = TouchInput.Phone ? "_phone" : "";
        bg = new ShaderMaterial { Shader = S(ref shopShader, ShopCode.Replace("COUNTER", TouchInput.Phone ? "1.6" : "1.0")) }.P("aspect", W / H).P("top", Top).P("bottom", Bottom)
            .P("view", new Vector2(W, H)).P("strip_h", strip).P("strip_end", CrackX(0) + strip * 0.18f).P("glass_h", glassTop).P("glass_row", glassRow).P("glass_end", glassEnd)
            .P("ledge", ledge).P("panes", new Vector4(panes.Position.X, panes.Position.Y, panes.Size.X, panes.Size.Y)).P("halo", TouchInput.Phone ? new Vector2(0.24f, 0.17f) : new Vector2(0.15f, 0.13f));
        var held = new List<Texture2D>();
        void Lay(string name, string file) { var t = GD.Load<Texture2D>($"res://assets/shop/{file}"); held.Add(t); Give(bg, name, t); }
        foreach (var s in ShopParts) Lay(s, s + ".jpg");
        Lay("strip_night", $"strip_night{ph}.jpg"); Lay("glass", $"case{ph}.jpg"); Lay("window", $"window{ph}.webp");
        boxSheet = GD.Load<Texture2D>("res://assets/shop/boxes.webp"); tagSheet = GD.Load<Texture2D>("res://assets/shop/tags.webp");
        held.Add(boxSheet); held.Add(tagSheet);
        float a = panes.Size.X / panes.Size.Y;   // the painting's right half (4 : 5) fills the panes
        var land = new PlaceLand { Size = new Vector2(W, H), Part = place => { float h = Math.Min(1, 0.8f / a), w = Math.Min(1, a / 0.8f); return new Vector4((1 - w) / 2, (1 - h) * (place == "street" ? 0.6f : HighOf(place)), w, h); } };
        land.Lay(bg);
        var mine = bg;
        land.TreeExiting += () => { foreach (var s in ShopParts.Append("strip_night").Append("glass").Append("window")) mine.P(s, default); foreach (var t in held) t.Dispose(); };
        AddChild(land);
        return land;
    }

    /// What the shop's window looks out on: the rival's place; for those who live in the shop's own street, the street.
    public static string ViewOf(string rival) => PlaceOf(rival) is "town" ? "street" : PlaceOf(rival);

    Texture2D boxSheet = null!, tagSheet = null!;   // let go with the room
    /// A duelist's deck box (`key` "": the picked one's gold rim) standing at `foot` (its front's middle), `w` wide.
    protected TextureRect DeckBox(Control host, string key, Vector2 foot, float w)
    {
        const float k = 1.5f, cw = 150 * k, ch = 176 * k; int i = key == "" ? PosterOrder.Length - 1 : Math.Max(0, Array.IndexOf(PosterOrder, key) - 1);   // the posters lead with RANDOM
        var t = new AtlasTexture { Atlas = boxSheet, Region = new Rect2(i % 7 * cw, i / 7 * ch, cw, ch) };
        float s = w / 120;
        var p = Pic(host, t, foot - new Vector2(70, 162) * s, new Vector2(150, 176) * s);
        t.Dispose();   // the node keeps it; C#'s own hold would keep the sheet in memory until .NET next collects
        return p;
    }

    /// A paper tag in a shelf's edge, `kind` 0 day, 1 night, 2 picked.
    protected NinePatchRect PaperTag(Control host, Rect2 r, int kind)
    {
        var t = new NinePatchRect { Texture = tagSheet, Position = r.Position - new Vector2(4, 4), Size = r.Size + new Vector2(11, 12), MouseFilter = MouseFilterEnum.Ignore,
            RegionRect = TagPart(kind), PatchMarginLeft = 11, PatchMarginRight = 13, PatchMarginTop = 11, PatchMarginBottom = 14 };
        host.AddChild(t);
        return t;
    }
    protected static Rect2 TagPart(int kind) => new(0, kind * 48, 96, 48);

    /// Words on a tag, on two lines when they need it, as large as fits; the longest names get narrower letters rather than tiny ones.
    protected static Label TagWords(Control host, string text, Rect2 r, float size)
    {
        string t = Lang.Tr(text); bool ph = TouchInput.Phone;
        int n = (int)MathF.Round(size), min = ph ? 14 : 12; float thin = 1;
        // lines sit close together: Arabic letters come with far more air above and below than they use
        float One() => BodyBold.GetStringSize(t, HorizontalAlignment.Left, -1, n).Y;
        int Gap() => Lang.Code == "ar" ? -(int)(One() * 0.3f) : -3;
        float High() { float h = BodyBold.GetMultilineStringSize(t, HorizontalAlignment.Center, r.Size.X / thin, n).Y; return h + ((int)MathF.Round(h / One()) - 1) * (Gap() + (Lang.Code == "ar" ? 0 : 3)); }
        float Wide() => t.Split(' ').Max(s => BodyBold.GetStringSize(s, HorizontalAlignment.Left, -1, n).X);
        bool Big() => Wide() * thin > r.Size.X || High() > r.Size.Y + 2;
        while (n > min && Big()) n--;
        while (thin > 0.56f && Big()) thin -= 0.04f;
        var l = Kit.Put(host, t, BodyBold, n, new Color(0.14f, 0.095f, 0.07f), r.Position, r.Size, HorizontalAlignment.Center);
        l.VerticalAlignment = VerticalAlignment.Center; l.MouseFilter = MouseFilterEnum.Ignore;
        l.AutowrapMode = TextServer.AutowrapMode.WordSmart; l.AddThemeConstantOverride("line_spacing", Gap());
        void Lay() { l.Position = r.Position; l.Size = new Vector2(r.Size.X / thin, r.Size.Y); l.Scale = new Vector2(thin, 1); }
        Lay();   // again: it had grown to one line
        while (l.GetLineCount() > 2 && thin > 0.5f) { thin -= 0.04f; Lay(); }   // the label breaks lines a little sooner than the font's measure
        l.Position -= new Vector2(0, Math.Max(0, l.Size.Y - r.Size.Y) / 2);   // a line's own air may stand out over and under the tag alike
        return l;
    }
}
