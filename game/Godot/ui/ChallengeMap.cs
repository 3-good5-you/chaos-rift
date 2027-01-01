using Godot;
using PoC.Engine;

namespace PoC.Game.UI;

/// The Challenges map: the painted land (tools/challenge_map/paint.py), the dotted trail on it, and what is open:
/// solving a stop opens the ones its trail leads to (user 2026-12-25), so a split gives a way round a hard one.
public partial class ChallengeSelect
{
    internal static readonly bool all = OS.GetCmdlineUserArgs().Contains("--openall");   // dev: every stop open, for playtests

    public static bool Open(int i, ICollection<string> solved) =>
        all || Trail.All(t => t.B != i) || solved.Contains(Puzzles.All[i].Id) || Trail.Any(t => t.B == i && solved.Contains(Puzzles.All[t.A].Id));

    /// Where to go after `z`: an open unsolved stop its trail leads to, else the open unsolved one nearest to it; null = all solved.
    public static Puzzles.Puzzle? NextOpen(Puzzles.Puzzle? z, ICollection<string> solved)
    {
        int from = z == null ? -1 : Array.IndexOf(Puzzles.All, z);
        var left = Enumerable.Range(0, Puzzles.All.Length).Where(i => !solved.Contains(Puzzles.All[i].Id) && Open(i, solved)).ToList();
        return left.Count == 0 ? null : Puzzles.All[left.OrderBy(i => Trail.Any(t => t.A == from && t.B == i) ? 0 : 1).ThenBy(i => Math.Abs(i - from)).First()];
    }

    /// One land, two sides of the rift: by day on the left (it dissolves into the light under the title), and mirrored in the
    /// dark at night on the right, darker behind the words (user 2026-12-25: rich left, plain right looked lopsided).
    const string LandCode = @"shader_type canvas_item;
uniform float head;    // the title's height, of the screen
uniform float across;  // the screen's width in map widths
uniform vec2 cut;      // the part of the picture shown, top to bottom (the rest is its neighbours', so no seam shows)
uniform float burst = 0.0;   // the rift flaring (results)
" + CrackFn + @"
void fragment() {
  float d = crack_d(SCREEN_UV, TIME);
  float x = UV.x * across;
  vec3 c = texture(TEXTURE, vec2(clamp(x < 1.0 ? x : 2.0 - x, 0.0, 1.0), mix(cut.x, cut.y, UV.y))).rgb;
  if (d < 0.0) {
    c *= mix(1.0, 0.72, smoothstep(-0.07, 0.0, d));
    c = mix(vec3(0.965, 0.963, 0.955), c, smoothstep(head * 0.72, head * 1.25, SCREEN_UV.y));
  } else {
    float t = (SCREEN_UV.x - top) / (1.0 - top);
    vec3 night = pow(dot(c, vec3(0.3, 0.59, 0.11)), 1.25) * vec3(0.34, 0.38, 0.62) + c * 0.07;
    night *= (1.0 - 0.62 * exp(-pow((t - 0.25) / 0.33, 2.0))) * mix(0.75, 1.0, clamp(d * 2.0, 0.0, 1.0));
    c = night + vec3(0.55, 0.5, 0.75) * exp(-d * 11.0) * 0.3;
  }
  COLOR = vec4(min(c + exp(-abs(d) * max(230.0 - 170.0 * burst, 40.0)) * (1.4 + burst * 2.0), vec3(1.0)), 1.0);
}";

    internal static Vector2[] StopsOnMap => Stops.Select(s => new Vector2(s.X, s.Y)).ToArray();
    const float PartPx = 1748, PadPx = 8, PxPerUnit = 1.5f, Lap = 2;   // as painted (paint.py); Lap = how far a part runs under the next
    float scale = 1;                      // screen units per map unit
    readonly List<Vector2> at = new();    // each stop, from the map's top edge
    readonly List<(TextureRect Part, string File, float Top, float Bottom)> land = new();

    /// Where you left off: the one just played, or the next open one once it is solved.
    static int First()
    {
        var last = Last is { } l && !P.Solved.Contains(l.Id) && Open(Array.IndexOf(Puzzles.All, l), P.Solved) ? l : NextOpen(Last, P.Solved) ?? Last ?? Puzzles.All[0];
        return Array.IndexOf(Puzzles.All, last);
    }
    static float TopEdge(float up, float h, float scale) => Math.Clamp(h * 0.6f + up, h - MapHigh * scale, 0);
    static float ScaleFor(float top, float w, float h) => (top * w + 0.012f * h) / MapWide;
    static ShaderMaterial Look(float w, float h, float top, float bottom, float scale)
    {
        float tall = PartPx + 2 * PadPx;
        return new ShaderMaterial { Shader = ShaderOf(LandCode) }.P("aspect", w / h).P("top", top).P("bottom", bottom).P("head", (TouchInput.Phone ? 150f : 170f) / h)
            .P("across", w / (MapWide * scale)).P("cut", new Vector2(PadPx / tall, (PadPx + PartPx + Lap * PxPerUnit / scale) / tall));
    }
    internal static readonly (float Top, float Bottom) Line = (0.55f, 0.52f);

    /// The map as this screen opens it, for the DUEL list: its pieces in view and the material they share.
    internal static (ShaderMaterial Look, List<(string File, Rect2 At)> Parts) Opening(float w, float h)
    {
        float scale = ScaleFor(Line.Top, w, h), y0 = TopEdge(-Stops[First()].Y * scale, h, scale);
        return (Look(w, h, Line.Top, Line.Bottom, scale), InView(y0, w, h, scale));
    }
    static List<(string File, Rect2 At)> InView(float y0, float w, float h, float scale)
    {
        float tall = PartPx / PxPerUnit * scale;
        return Enumerable.Range(0, MapParts).Select(i => (File: $"res://assets/challenge_map/map_{i}.jpg", At: new Rect2(0, y0 + i * tall, w, tall + Lap))).Where(p => p.At.Position.Y < h && p.At.End.Y > 0).ToList();
    }

    /// The map round stop `i` with the ones it leads to, for the results (Results.Map.cs): their middle at height `mid`, the
    /// land dissolving into the light above `clear`. `At` = every stop on the screen.
    internal static (ShaderMaterial Look, List<(string File, Rect2 At)> Parts, Vector2[] At) Round(int i, float w, float h, float top, float bottom, float mid, float clear)
    {
        float scale = ScaleFor(top, w, h);
        var ys = Trail.Where(t => t.A == i).Select(t => Stops[t.B].Y).Append(Stops[i].Y).ToList();
        float y0 = Math.Clamp(mid - (ys.Min() + ys.Max()) / 2 * scale, h - MapHigh * scale, 0);
        return (Look(w, h, top, bottom, scale).P("head", clear * 1.2f / h), InView(y0, w, h, scale), Stops.Select(s => new Vector2(s.X * scale, s.Y * scale + y0)).ToArray());
    }

    void Land()
    {
        scale = ScaleFor(Top, W, H);
        at.AddRange(Stops.Select(s => new Vector2(s.X, s.Y) * scale));
        float h = PartPx / PxPerUnit * scale;
        var mat = Look(W, H, Top, Bottom, scale);
        for (int i = 0; i < MapParts; i++)
        {
            var p = Pic(back, null, new Vector2(0, i * h), new Vector2(W, h + Lap));
            p.Material = mat;
            land.Add((p, $"res://assets/challenge_map/map_{i}.jpg", i * h, (i + 1) * h + Lap));
        }
    }

    /// Only the parts on the screen and half a screen from it are in memory (each ~13 MB of video memory): the next one is
    /// read on another thread as you come near, the ones left behind are let go.
    void ShowLand(float y0)
    {
        float Gap(float top, float bottom) => Math.Max(-(y0 + bottom), y0 + top - H);   // how far off the screen, below 0 = on it
        // ask for all of them first: when the screen opens, the two in view are then read side by side
        foreach (var (p, file, top, bottom) in land)
            if (p.Texture == null && Gap(top, bottom) < H * 0.4f && coming.Add(file)) ResourceLoader.LoadThreadedRequest(file);
        foreach (var (p, file, top, bottom) in land)
        {
            float gap = Gap(top, bottom);
            if (p.Visible != gap < 0) p.Visible = gap < 0;
            if (p.Texture is { } old)
            {
                if (gap > H * 0.6f) { p.Texture = null; old.Dispose(); }
            }
            else if (coming.Contains(file) && (gap < 0 || ResourceLoader.LoadThreadedGetStatus(file) != ResourceLoader.ThreadLoadStatus.InProgress))
            {
                coming.Remove(file);
                var t = ResourceLoader.LoadThreadedGet(file) as Texture2D;   // waits only for one already on the screen
                if (gap > H * 0.6f) t?.Dispose(); else p.Texture = t;
            }
        }
    }
    readonly HashSet<string> coming = new();   // being read

    /// Nothing of the map stays behind in a duel: let go now, not whenever .NET next collects.
    public override void _ExitTree()
    {
        foreach (var file in coming) (ResourceLoader.LoadThreadedGet(file) as Texture2D)?.Dispose();
        coming.Clear();
        foreach (var l in land) if (l.Part.Texture is { } t) { l.Part.Texture = null; t.Dispose(); }
        base._ExitTree();
    }

    /// The dotted trail: gold out of a solved stop, faint where it isn't open yet.
    void Trails()
    {
        foreach (var (a, b) in Trail)
        {
            var mine = Dots(at, a, b);
            bool gold = Solved(a), dim = !gold && !all;
            var c = new Control { MouseFilter = MouseFilterEnum.Ignore };
            c.Draw += () =>
            {
                foreach (var p in mine) DrawDot(c, p, gold, dim);
            };
            pan.AddChild(c);
            Fades(c, Math.Min(at[a].Y, at[b].Y) + 40);
        }
    }

    internal static void DrawDot(CanvasItem c, Vector2 p, bool gold, bool dim, float a = 1)
    {
        c.DrawCircle(p, 7, Ink with { A = a * (dim ? 0.45f : 1) }, true, -1, true);
        c.DrawCircle(p, 4.8f, (gold ? GoldLight : Colors.White) with { A = a * (dim ? 0.55f : 1) }, true, -1, true);
    }

    /// Along the same bend the land was painted round (layout.py, curve).
    internal static List<Vector2> Dots(IReadOnlyList<Vector2> at, int a, int b)
    {
        Vector2 p = at[a], q = at[b], d = q - p;
        float k = ((a + 1) * 7 + (b + 1) * 3) % 2 != 0 ? 0.17f : -0.17f;
        var c = (p + q) / 2 + new Vector2(-d.Y, d.X) * k;
        var list = new List<Vector2>();
        var prev = p; float gone = 0;
        for (int i = 1; i <= 120; i++)
        {
            float t = i / 120f;
            var v = p.Lerp(c, t).Lerp(c.Lerp(q, t), t);
            gone += v.DistanceTo(prev); prev = v;
            if (gone < 24 || v.DistanceTo(p) < Radius(a) + 14 || v.DistanceTo(q) < Radius(b) + 14) continue;
            list.Add(v); gone = 0;
        }
        return list;
    }
}
