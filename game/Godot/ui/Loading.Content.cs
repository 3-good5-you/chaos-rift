using Godot;

namespace PoC.Game.UI;

/// Android first start (2026-12-11): the APK carries the code only, so the art and audio (the content pack, about
/// 630 MB) download once into the game's storage before anything else loads (Updater.GetContent). Asks first (mobile
/// data); on a failure says why and offers TRY AGAIN. Then the normal loading screen.
public partial class Loading
{
    Label? cText;
    Button? cGo;

    void ContentBuild()
    {
        Session.Load();   // the save's language
        var vp = GetViewportRect().Size;
        cText = new Label { Position = new Vector2(0, vp.Y / 2 - 80), Size = new Vector2(vp.X, 80), HorizontalAlignment = HorizontalAlignment.Center, AutowrapMode = TextServer.AutowrapMode.WordSmart };
        cText.AddThemeFontOverride("font", RiftMenu.Body);
        cText.AddThemeFontSizeOverride("font_size", 26);
        cText.AddThemeColorOverride("font_color", new Color(0.82f, 0.84f, 0.9f));
        AddChild(cText);
        float w = vp.X * 0.4f, x = (vp.X - w) / 2, y = vp.Y / 2 + 20;
        AddChild(new ColorRect { Position = new Vector2(x, y), Size = new Vector2(w, 2), Color = new Color(1, 1, 1, 0.12f) });
        bar = new ColorRect { Position = new Vector2(x, y), Size = new Vector2(0, 2), Color = new Color(0.86f, 0.7f, 0.36f) };
        AddChild(bar);
        cGo = new Button { Position = new Vector2(vp.X / 2 - 160, y + 40), Size = new Vector2(320, 72) };
        cGo.AddThemeFontOverride("font", RiftMenu.Body);
        cGo.AddThemeFontSizeOverride("font_size", 26);
        cGo.Pressed += ContentGet;
        AddChild(cGo);
        ContentSay(Lang.Tr("The first start downloads the card art and sounds (about 630 MB). Wi-Fi is best."), "DOWNLOAD");
    }

    void ContentSay(string text, string? button)
    {
        cText!.Text = text;
        cGo!.Visible = button != null;
        if (button != null) cGo.Text = Lang.Tr(button);
    }

    void ContentGet()
    {
        ContentSay(Lang.Tr("Downloading the game data..."), null);
        bar!.Size = new Vector2(0, 2);
        double tLast = Time.GetTicksMsec() / 1000.0, speed = 0;
        long nLast = -1;   // the first report sets it: a resumed download starts at what is already on disk
        Updater.GetContent(this, (n, all) =>
        {
            if (!IsInstanceValid(this)) return;
            double now = Time.GetTicksMsec() / 1000.0;
            if (nLast < 0 || n < nLast) { nLast = n; tLast = now; }   // start, or a failed piece asked again
            else if (now - tLast >= 1) { double s = (n - nLast) / (now - tLast); speed = speed == 0 ? s : speed * 0.7 + s * 0.3; tLast = now; nLast = n; }   // smoothed bytes/s
            string mb(long b) => (b / 1048576.0).ToString("0");
            var line = all > 0 ? $"{mb(n)} / {mb(all)} MB" : $"{mb(n)} MB";
            if (speed > 0) line += $"   ·   {speed / 1048576.0:0.0} MB/s";
            if (speed > 0 && all > n) { var left = TimeSpan.FromSeconds((all - n) / speed); line += "   ·   " + Lang.F("{0} left", left.TotalMinutes >= 1 ? $"{(int)left.TotalMinutes}:{left.Seconds:00}" : $"0:{left.Seconds:00}"); }
            cText!.Text = Lang.Tr("Downloading the game data...") + "\n" + line;
            if (all > 0) bar!.Size = new Vector2(GetViewportRect().Size.X * 0.4f * Mathf.Clamp((float)n / all, 0, 1), 2);
        }, why =>
        {
            if (!IsInstanceValid(this)) return;
            if (why != null) { GD.PrintErr("content: " + why); ContentSay(Lang.Tr("The download stopped. Check the connection and try again.") + $"\n({why})", "TRY AGAIN"); return; }
            foreach (var n in GetChildren()) if (n != GetChild(0)) n.QueueFree();
            bar = null;
            Begin();
        });
    }
}
