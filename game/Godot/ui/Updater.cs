using System.IO;
using Godot;

namespace PoC.Game.UI;

/// Update check (2026-11-10): once per launch the main menu asks itch.io which version is up on this platform's
/// channel (butler's public "wharf/latest" endpoint, the --userversion of the last push). If it is newer than this
/// build's version, the menu offers UPDATE.
/// UPDATE (2026-11-14): on Windows, when the game was installed with Setup.exe (uninstall.exe beside it), the game
/// downloads the new Setup.exe itself (itch hands out a signed link to a free project's file without a sign-in: POST
/// <page>/file/<upload id>), then starts it with --update=<install folder> and quits; Setup waits for the game to
/// close, installs over it and starts it again.
/// Small updates (2026-11-15): package.py --base also makes a patch per platform holding only what changed since a
/// base release, put on GitHub (2026-11-22, see Patches) with patch.txt "<version> base <base version>". When
/// one is up for this install's base it is taken instead of the full game: Windows runs it like Setup (it installs
/// over the folder without wiping it); Mac and Linux unpack it over the game here, then restart. The patch's
/// resources are patch.pck, loaded at startup (LoadPatch); patch.json beside it says which version this now is.
/// Anywhere the game cannot update itself, and on any failure, UPDATE opens the download page.
/// itch answers bursts of requests with 429 Too Many Requests (2026-11-21: Windows UPDATE failed "link: Success 429",
/// and a Mac's launch check came back empty): every request here waits and tries again (Itch).
/// Android (2026-12-11): the APK holds the code and the small files only; the art and audio are one content pack the
/// game downloads on its first start (Content*, Loading.Content.cs) into its own storage. Android lets no app change
/// its own code, so a code fix is a new (small) APK from the itch page; art / data fixes come as patch.pck in the
/// game's storage, like the PC patches (ChaosRift-Patch-Android.zip on the same GitHub release). Code inside a patch
/// was tried on a phone (2026-12-12): the new code ran, then the old code again after a scene reload in the same run
/// (two copies loaded = two copies of the game's state), so android_apk.ps1 refuses a patch that carries code.
public static class Updater
{
    public const string Page = "https://3good5you.itch.io/chaos-rift";
    const string Latest = "https://itch.io/api/1/x/wharf/latest?target=3good5you/chaos-rift&channel_name=";
    static bool asked;

    const long SetupUpload = 20408561;   // the windows-setup channel's upload on itch (stable across butler pushes)
    /// Patches (2026-11-22): off the itch page (a patch alone is no game, and itch gives no link to a hidden upload), on the
    /// public code repo's newest GitHub release instead: patch.txt ("<version> base <base version>") + one file per
    /// platform, always under the same names (publish/itch/push.ps1 -Base makes the release). Plain file downloads, not
    /// GitHub's API, so its 60-an-hour limit does not apply.
    /// An "android_test" build (android_apk.ps1 -Test) takes the content pack, patch.txt and the patch from TestServer
    /// instead, so a test never touches players. Set it before a test build: a throwaway public repo's release download
    /// folder (2026-12-12 test: github.com/<user>/<repo>/releases/download/test/, deleted after), or this PC on the home
    /// Wi-Fi (android_test_server.ps1; blocked by the firewall on 2026-12-12). Empty = test builds use the real hosts.
    const string TestServer = "";
    static bool Test => OS.HasFeature("android_test") && TestServer != "";
    static string Patches => Test ? TestServer : "https://github.com/3-good5-you/chaos-rift/releases/latest/download/";
    static readonly Dictionary<string, string> PatchFile = new() { ["windows"] = "ChaosRift-Patch-Windows.exe", ["mac"] = "ChaosRift-Patch-Mac.zip", ["linux"] = "ChaosRift-Patch-Linux.zip", ["android"] = "ChaosRift-Patch-Android.zip" };

    static bool Mac => OS.GetName() == "macOS";
    static bool Windows => OS.GetName() == "Windows";
    static bool Android => OS.HasFeature("android");
    static string GameDir => Path.GetDirectoryName(OS.GetExecutablePath())!;
    /// Where the game's .pck lies (patch.pck and patch.json go beside it): Chaos Rift.app/Contents/Resources on a Mac.
    static string PackDir => Android ? OS.GetUserDataDir() : Mac ? Path.GetFullPath(Path.Combine(GameDir, "..", "Resources")) : GameDir;
    /// What a patch's file names are relative to: the .app on a Mac, the game folder elsewhere.
    static string PatchRoot => Android ? OS.GetUserDataDir() : Mac ? Path.GetFullPath(Path.Combine(GameDir, "..", "..")) : GameDir;

    /// Android content pack: bump ContentVersion (and android_apk.ps1 -Content) when an APK needs a new one; the
    /// GitHub release "android-content-<n>" holds it (never marked latest, so the PC patch check never sees it).
    public const int ContentVersion = 2;
    static string ContentFile => Path.Combine(OS.GetUserDataDir(), $"content-{ContentVersion}.pck");
    const string ContentUrl = "https://github.com/3-good5-you/chaos-rift/releases/download/android-content-{0}/ChaosRift-Android-Content.pck";
    /// The content pack is in place (always, off Android). Mounted by LoadPatch.
    public static bool HasContent => !Android || File.Exists(ContentFile);

    /// Android first start: the content pack into the game's storage (a .part first, renamed when whole). Older
    /// packs are deleted once the new one is in.
    public static void GetContent(Node host, Action<long, long> progress, Action<string?> done)
    {
        var part = ContentFile + ".part";
        Fetch(host, Test ? TestServer + "ChaosRift-Android-Content.pck" : string.Format(ContentUrl, ContentVersion), part, progress, why =>
        {
            if (why != null) { try { File.Delete(part); } catch { } done(why); return; }
            File.Move(part, ContentFile, true);
            foreach (var old in Directory.GetFiles(OS.GetUserDataDir(), "content-*.pck")) if (old != ContentFile) try { File.Delete(old); } catch { }
            done(null);
        });
    }

    /// The version of the main .pck (project.godot application/config/version at export).
    public static string Base => ProjectSettings.GetSetting("application/config/version").AsString();
    static string? patched;
    public static string Current => patched ?? Base;

    /// Startup, before any scene past the loading screen: the installed patch's resources over the main pack's.
    public static void LoadPatch()
    {
        // replaceFiles false: the content pack also carries the export's code and project files (Godot adds them to every
        // Android pack); the APK's own, newer ones must stay
        if (Android && File.Exists(ContentFile) && !ProjectSettings.LoadResourcePack(ContentFile, false)) GD.PrintErr("update: could not load " + ContentFile);
        string json = Path.Combine(PackDir, "patch.json"), pck = Path.Combine(PackDir, "patch.pck");
        if (OS.HasFeature("editor") || !File.Exists(json)) return;
        var d = Json.ParseString(File.ReadAllText(json));
        if (d.VariantType != Variant.Type.Dictionary || d.AsGodotDictionary().GetValueOrDefault("base").AsString() != Base) return;   // left by an older install
        // Android: patch-content.pck (art, against the content pack) first, then patch.pck (against the APK) on top
        foreach (var p in new[] { Path.Combine(PackDir, "patch-content.pck"), pck })
            if (File.Exists(p) && !ProjectSettings.LoadResourcePack(p)) { GD.PrintErr("update: could not load " + p); return; }
        patched = d.AsGodotDictionary()["version"].AsString();
    }

    static string? patch;   // the patch file to take (PatchFile), when the check found one that fits this install

    /// The game can update itself here: a patch fits this install, or Windows with Setup.exe's install.
    public static bool CanInstall => !OS.HasFeature("editor") && (patch != null || Windows && File.Exists(Path.Combine(GameDir, "uninstall.exe")));
    /// Android: a new APK (code changed) is installed from the itch page; only patches install in the game.

    /// Downloads the update (reporting "x / y MB"), installs it and restarts the game. `failed(why)` on any error.
    public static void Install(Node host, Action<string> progress, Action<string> failed)
    {
        if (patch != null)
        {
            // any patch failure: the full update where the game can install one, else the download page
            Download(host, Patches + patch, !Windows, progress, why =>
            {
                GD.PrintErr($"update: {patch}: {why}, taking the full update");
                patch = null;
                if (CanInstall) Install(host, progress, failed); else failed(why);
            });
            return;
        }
        Itch(host, $"{Page}/file/{SetupUpload}?source=game_download", true, (result, code, body) =>
        {
            var json = result == (long)HttpRequest.Result.Success && code == 200 ? Json.ParseString(System.Text.Encoding.UTF8.GetString(body)) : default;
            if (json.VariantType != Variant.Type.Dictionary || !json.AsGodotDictionary().TryGetValue("url", out var url)) { failed($"link: {(HttpRequest.Result)result} {code}"); return; }
            Download(host, url.AsString(), false, progress, failed);
        });
    }

    /// `url` to a temp file, then: Windows runs it as Setup (--update), Mac / Linux unpack it over the game (`unpack`); restart.
    static void Download(Node host, string url, bool unpack, Action<string> progress, Action<string> failed)
    {
        var path = Path.Combine(Android ? OS.GetUserDataDir() : Path.GetTempPath(), unpack ? "ChaosRift-Update.zip" : "ChaosRift-Update-Setup.exe");
        Fetch(host, url, path, (n, all) => progress(all > 0 ? Lang.F("Downloading the update...  {0} / {1} MB", n >> 20, all >> 20) : "Downloading the update..."), why =>
        {
            if (why != null) { failed(why); return; }
            progress("Installing: the game restarts when it is done.");
            if (!unpack)
            {
                if (OS.CreateProcess(path, new[] { "--update=" + GameDir }) <= 0) { failed("could not start the installer"); return; }
            }
            else
            {
                var bad = Unpack(path);
                if (Android) try { File.Delete(path); } catch { }
                if (bad != null) { failed(bad); return; }
                if (Android) OS.SetRestartOnExit(true);   // patch.pck is read at startup
                else if (Mac) OS.CreateProcess("/usr/bin/open", new[] { "-n", PatchRoot }); else OS.CreateProcess(OS.GetExecutablePath(), System.Array.Empty<string>());
            }
            host.GetTree().Quit();
        });
    }

    /// `url` to the file `path`, reporting (bytes so far, total or -1) 4 times a second; `done(null)` when it is all
    /// there, else `done(why)`.
    static void Fetch(Node host, string url, string path, Action<long, long> progress, Action<string?> done)
    {
        var get = new HttpRequest { DownloadFile = path, DownloadChunkSize = 1 << 20, AcceptGZip = false };   // no gzip: a compressed reply has no known size (no progress)   // follows GitHub's redirect to its file host
        host.AddChild(get);
        var tick = new Godot.Timer { WaitTime = 0.25, Autostart = true };
        host.AddChild(tick);
        tick.Timeout += () => progress(get.GetDownloadedBytes(), get.GetBodySize());
        get.RequestCompleted += (r2, c2, h2, b2) =>
        {
            long all = get.GetBodySize(), got = File.Exists(path) ? new FileInfo(path).Length : 0;
            tick.QueueFree(); get.QueueFree();
            if (r2 != (long)HttpRequest.Result.Success || c2 != 200 || got == 0 || all > 0 && got != all) { done($"download: {(HttpRequest.Result)r2} {c2}"); return; }
            done(null);
        };
        if (get.Request(url) is var e2 and not Error.Ok) { tick.QueueFree(); get.QueueFree(); done($"download: {e2}"); }
    }

    /// One request to itch; on 429 it waits 3, 6, 12, then 24 s and asks again. `done(result, code, body)`.
    static void Itch(Node host, string url, bool post, Action<long, long, byte[]> done, int tries = 0)
    {
        var http = new HttpRequest { Timeout = 20 };
        host.AddChild(http);
        http.RequestCompleted += (result, code, headers, body) =>
        {
            http.QueueFree();
            if (code == 429 && tries < 4) { host.GetTree().CreateTimer(3 << tries).Timeout += () => { if (GodotObject.IsInstanceValid(host)) Itch(host, url, post, done, tries + 1); }; return; }
            done(result, code, body);
        };
        if (http.Request(url, null, post ? Godot.HttpClient.Method.Post : Godot.HttpClient.Method.Get) is var e and not Error.Ok)
        { http.QueueFree(); GD.PrintErr($"update: {url}: {e}"); done((long)HttpRequest.Result.CantConnect, 0, System.Array.Empty<byte>()); }
    }

    /// Mac / Linux: the patch's files over the game. Every file is written beside its target first, then all are
    /// renamed into place (the running game keeps the copies it has open), patch.json last; the .app is signed again.
    static string? Unpack(string zip)
    {
        var z = new ZipReader();
        if (z.Open(zip) != Error.Ok) return "patch: unreadable";
        var done = new List<string>();
        try
        {
            string root = PatchRoot.TrimEnd('/') + "/";
            foreach (var name in z.GetFiles().Where(n => !n.EndsWith("/")).OrderBy(n => n.EndsWith("patch.json")))
            {
                var to = Path.GetFullPath(Path.Combine(root, name));
                if (!to.StartsWith(root)) continue;   // never outside the game
                Directory.CreateDirectory(Path.GetDirectoryName(to)!);
                File.WriteAllBytes(to + ".new", z.ReadFile(name));
                done.Add(to);
                if (!OperatingSystem.IsWindows() && (name.StartsWith("Contents/MacOS/") || name.EndsWith(".x86_64")))
                    File.SetUnixFileMode(to + ".new", (UnixFileMode)0b111_101_101);   // rwxr-xr-x
            }
            foreach (var to in done) File.Move(to + ".new", to, true);
            var art = Path.Combine(root, "patch-content.pck");   // Android: left by an earlier patch that changed art
            if (Android && !done.Contains(art) && File.Exists(art)) File.Delete(art);
        }
        catch (Exception e) { foreach (var to in done) try { File.Delete(to + ".new"); } catch { } return "patch: " + e.Message; }
        finally { z.Close(); }
        if (Mac && OS.Execute("/usr/bin/codesign", new[] { "--force", "--deep", "--sign", "-", PatchRoot }) != 0) GD.PrintErr("update: codesign failed");
        return null;
    }

    /// Launch: calls `found(version)` on the main thread when a newer build is up. Quiet on any failure (offline, draft page).
    public static void Check(Node host, Action<string> found)
    {
        if (OS.GetCmdlineUserArgs().FirstOrDefault(a => a.StartsWith("--fakeupdate=")) is { } fake) { asked = true; found(fake[13..]); return; }   // dev: see the prompt
        if (asked || OS.HasFeature("editor") || OS.GetCmdlineUserArgs().Any(a => a.StartsWith("--"))) return;
        asked = true;
        Look(host, v => { if (!string.IsNullOrEmpty(v)) found(v); });
    }

    /// Options' CHECK FOR UPDATES (and the launch check): `done(version)` when a newer build is up, `done("")` when
    /// this is the newest, `done(null)` when itch could not be reached.
    public static void Look(Node host, Action<string?> done)
    {
        if (OS.HasFeature("editor")) { done(""); return; }
        patch = null;
        var plat = Android ? "android" : Mac ? "mac" : OS.GetName() == "Linux" ? "linux" : "windows";
        LatestOn(host, plat == "windows" ? "windows-setup" : plat, full => Itch(host, Patches + "patch.txt", false, (result, code, body) =>
        {
            string? small = result == (long)HttpRequest.Result.Success && code == 200 ? System.Text.Encoding.UTF8.GetString(body).Trim() : null;
            string? best = full != null && Newer(full, Current) ? full : null;
            // "<version> base <base version>": only for the install it was made against, and only when it is the newest
            if (small?.Split(" base ") is [var v, var b] && b == Base && Newer(v, Current) && (best == null || !Newer(best, v))) { patch = PatchFile[plat]; best = v; }
            // reached = itch or the patch host answered (Android has no itch channel yet: its patch host alone counts)
            done(best ?? (full == null && small == null ? null : ""));
        }));
    }

    /// The --userversion of the channel's last push, or null (no channel, offline, unreadable).
    static void LatestOn(Node host, string? channel, Action<string?> got)
    {
        if (channel == null) { got(null); return; }
        Itch(host, Latest + channel, false, (result, code, body) =>
        {
            var json = result == (long)HttpRequest.Result.Success && code == 200 ? Json.ParseString(System.Text.Encoding.UTF8.GetString(body)) : default;
            if (json.VariantType != Variant.Type.Dictionary) GD.PrintErr($"update: {channel}: {(HttpRequest.Result)result} {code}");
            got(json.VariantType == Variant.Type.Dictionary && json.AsGodotDictionary().TryGetValue("latest", out var v) ? v.AsString() : null);
        });
    }

    /// "1.0.2" vs "1.0.1": dotted numbers, missing parts count as 0; anything unreadable is never newer.
    public static bool Newer(string a, string b)
    {
        int[]? P(string s) { var p = s.Trim().Split('.'); var n = new int[p.Length]; for (int i = 0; i < p.Length; i++) if (!int.TryParse(p[i], out n[i])) return null; return n; }
        if (P(a) is not { } x || P(b) is not { } y) return false;
        for (int i = 0; i < Math.Max(x.Length, y.Length); i++)
        {
            int l = i < x.Length ? x[i] : 0, r = i < y.Length ? y[i] : 0;
            if (l != r) return l > r;
        }
        return false;
    }
}
