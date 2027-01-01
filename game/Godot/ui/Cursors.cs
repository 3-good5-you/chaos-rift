using Godot;

namespace PoC.Game.UI;

/// The PC mouse pointer (picked 2026-12-25, samples in game/samples_cursor): a folded ivory and gold arrow, yellow and
/// orange over something you can click, a red wing and a no-entry sign over something you can't. Screens only set the usual
/// cursor shapes (PointingHand, Forbidden); the duel table sets its own (DuelField.PointCursor). Text fields keep the
/// system's I-beam. Never installed on a touch screen (TouchInput).
public static class Cursors
{
    const string All = "M78,77 L183,115 L135,135 L115,183 Z", Top = "M78,77 L183,115 L135,135 Z";
    const string Sign = "<circle cx='168' cy='168' r='27' fill='#121214'/><circle cx='168' cy='168' r='18' fill='#fff' stroke='#d3222a' stroke-width='9'/><path d='M155,155 L181,181' fill='none' stroke='#d3222a' stroke-width='9'/>";

    static string Arrow(string top, string under, string extra = "") =>
        "<svg xmlns='http://www.w3.org/2000/svg' width='32' height='32' viewBox='66 65 130 130'><g stroke-linejoin='round' stroke-linecap='round'>"
        + $"<path d='{All}' fill='#121214' stroke='#121214' stroke-width='21'/><path d='{All}' fill='{under}' stroke='{under}' stroke-width='7'/>"
        + $"<path d='{Top}' fill='{top}' stroke='{top}' stroke-width='7'/>{extra}</g></svg>";

    static readonly (Input.CursorShape Shape, string Svg)[] Set =
    {
        (Input.CursorShape.Arrow, Arrow("#f7f1e3", "#d19e42")),
        (Input.CursorShape.PointingHand, Arrow("#ffe3a0", "#f08a24")),
        (Input.CursorShape.Forbidden, Arrow("#f7f1e3", "#c22a2f", Sign)),
    };

    static float drawn;

    public static void Install(Window root)
    {
        if (DisplayServer.GetName() == "headless") return;
        root.SizeChanged += () => Draw(root);
        Draw(root);
    }

    /// 32 px on a 1080p window and larger with it (64 on 4K): the system draws a pointer in screen pixels, not the canvas's.
    static void Draw(Window root)
    {
        float k = Mathf.Clamp(Mathf.Snapped(root.Size.Y / 1080f, 0.25f), 1f, 4f);
        if (k == drawn) return;
        drawn = k;
        foreach (var (shape, svg) in Set)
        {
            var img = new Image();
            if (img.LoadSvgFromString(svg, k) != Error.Ok) return;   // the system's pointer stays
            Input.SetCustomMouseCursor(ImageTexture.CreateFromImage(img), shape, new Vector2(2, 2) * k);
        }
    }
}
