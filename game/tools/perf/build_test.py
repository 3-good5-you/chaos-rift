"""3.0 test builds from the main tree as it is now (uncommitted changes too), in a build tree of their own.

    python build_test.py --tree D:/cr-3.0 hand      a normal game to try by hand: no self-play, no logger
    python build_test.py --tree D:/cr-3.0 tour      the same game driving itself (probe/), "Chaos Rift PERF"
    ... --sync                                      only bring the tree up to date (for a PC run)

The tree is a git worktree whose card scans (WebP) and music (96 kbps) are already shrunk: they are never overwritten here. What a
3.0 test build needs beyond the main tree is all in SWITCHES: art and audio inside the APK, everything unlocked.
"""
import os, re, shutil, subprocess, sys
HERE = os.path.dirname(os.path.abspath(__file__)); MAIN = os.path.normpath(os.path.join(HERE, "../../.."))
GODOT = r"C:\Users\norma\tools\godot\Godot_v4.7.2-stable_mono_win64\Godot_v4.7.2-stable_mono_win64.exe"
SKIP = re.compile(r"^game/(Godot/(cards/|assets/(audio/.*\.mp3$|New folder/|fieldworld/|fieldlab/))|out/|samples|labs|graphify-out)|\.impeccable/|\.godot/")
SWITCHES = [
    ("game/Godot/ui/Updater.cs", "public static bool HasContent => !Android || File.Exists(ContentFile);", "public static bool HasContent => true;"),
    ("game/Godot/ui/Session.cs", 'static bool UnlockAll => OS.GetCmdlineUserArgs()', 'static bool UnlockAll => OS.HasFeature("unlock_all") || OS.GetCmdlineUserArgs()'),
    ("game/Godot/ui/Session.cs", "    static void Unlock()\n    {\n", "    static void Unlock()\n    {\n        if (Decks.Count == 0) { for (int i = 0; i < DeckRules.Starters.Length; i++) Decks.Add(DeckRules.GrantStarter(Profile, i)); Playing = Decks[0]; }\n"),
]
D = "game/Godot/ui/field/DuelField.cs"; M = "game/Godot/ui/MenuBase.cs"
HOOKS = [
    ("game/Godot/project.godot", "[autoload]\n\n", '[autoload]\n\nPerfProbe="*res://ui/PerfProbe.cs"\n'),
    (D, "        D = new Duel(setup);\n        bot = ", "        PerfProbe.Stack(setup, Me);\n        D = new Duel(setup);\n        bot = "),
    (D, 'Godot.FileAccess.FileExists("user://ai_probe_on")) {', 'Godot.FileAccess.FileExists("user://ai_probe_on") || PerfProbe.Playing) {'),
    (D, "await Remote() : await Task.Run(() => mind != null", "await Remote() : PerfProbe.Scripted ? Bot(p) : await Task.Run(() => mind != null"),
    (D, "                    if (Ai.Probe != null && cpu.ProbeRoot) Ai.Probe.AppendCsv(", "                    if (PerfProbe.Playing) PerfProbe.Cpu(D);\n                    else if (Ai.Probe != null && cpu.ProbeRoot) Ai.Probe.AppendCsv("),
    (D, "    Command Bot(Prompt p)\n    {\n        var o = p.Options;\n", "    Command Bot(Prompt p)\n    {\n        if (PerfProbe.Scripted && ProbeMove(p) is { } sm) return sm;\n        var o = p.Options;\n"),
    (M, "if (!shaders.TryGetValue(code, out var sh)) { shaders[code] = sh = NewShader(code); if (WorldTag == null) Record(code); }", 'if (!shaders.TryGetValue(code, out var sh)) { ulong pt = Time.GetTicksUsec(); shaders[code] = sh = NewShader(code); PerfProbe.Shader(sh, code, "first use", pt); }'),
    (M, "if (!shaders.TryGetValue(code, out var sh)) { shaders[code] = sh = NewShader(code); sh.GetRid(); }", 'if (!shaders.TryGetValue(code, out var sh)) { ulong pt = Time.GetTicksUsec(); shaders[code] = sh = NewShader(code); sh.GetRid(); PerfProbe.Shader(sh, code, "warm", pt); }'),
    (M, 'if (!OS.HasFeature("editor")) return;', 'return;'),
    ("game/Godot/ui/TouchInput.cs", "        Input.WarpMouse(at);\n", '        if (OS.HasFeature("mobile")) Input.WarpMouse(at);\n'),   # a PC test must not move the real pointer
    ("game/Godot/ui/field/CardArt.cs", '(OS.HasFeature("mobile") ? 160L', "(PerfProbe.PhoneLimits ? 160L"),
    ("game/Godot/ui/field/CardArt.cs", 'static bool Browsing => OS.HasFeature("mobile")', 'public static string Store() { long all = 0, idle = 0; int n = 0; foreach (var k in cache.Values) if (k.Tex != null) { n++; all += k.Size; if (k.Tex.GetReferenceCount() <= 1) idle += k.Size; } return $"kept={n} keptmb={all >> 20} unshownmb={idle >> 20}"; }\n    public static string Held() => string.Join(", ", cache.Where(k => k.Value.Tex != null && k.Value.Tex.GetReferenceCount() > 1).OrderByDescending(k => k.Value.Size).Take(30).Select(k => $"{k.Key.Split((char)47)[^1]} {k.Value.Size >> 20}x{k.Value.Tex!.GetReferenceCount()}"));\n    static bool Browsing => PerfProbe.PhoneLimits'),
]
HAND = dict(code=44, version="3.0.0-test7", package="org.chaosrift.game.test", name="Chaos Rift 3.0 Test", features="android_test,unlock_all", args="", dir="3.0.0-test7")
TOUR = dict(code=43, version="3.0.0-perf24", package="org.chaosrift.game.perf", name="Chaos Rift PERF", features="android_test,unlock_all,self_play,costs_run", args="", dir="3.0.0-perf24")


def git(*a): return subprocess.run(["git", "-C", MAIN, *a], capture_output=True, text=True, encoding="utf-8", check=True).stdout


def edit(tree, edits):
    for rel, old, new in edits:
        p = os.path.join(tree, rel); b = open(p, "rb").read(); crlf = b"\r\n" in b; s = b.decode("utf-8").replace("\r\n", "\n")
        if s.count(old) != 1: sys.exit(f"{rel}: found {s.count(old)} times: {old[:100]!r}")
        s = s.replace(old, new); open(p, "wb").write((s.replace("\n", "\r\n") if crlf else s).encode("utf-8"))


def sync(tree, probe):
    want = [f for f in git("-c", "core.quotepath=off", "ls-files", "-co", "--exclude-standard", "game").splitlines() if not SKIP.search(f)]
    n = 0
    for f in want:
        a, b = os.path.join(MAIN, f), os.path.join(tree, f)
        if not os.path.exists(a):
            if os.path.exists(b): os.remove(b)
            continue
        same = os.path.exists(b) and os.path.getsize(a) == os.path.getsize(b) and open(a, "rb").read() == open(b, "rb").read()
        if not same: os.makedirs(os.path.dirname(b), exist_ok=True); shutil.copyfile(a, b); n += 1
    keep = {os.path.normcase(os.path.normpath(os.path.join(tree, f))) for f in want}
    for r, _, fs in os.walk(os.path.join(tree, "game/Godot/ui")):   # screens the main tree no longer has, the probe of a build before
        for x in fs:
            p = os.path.join(r, x)
            if os.path.normcase(os.path.normpath(p)) not in keep and not x.endswith((".uid", ".import")): os.remove(p); n += 1
    edit(tree, SWITCHES)
    if probe:
        for x in ("PerfProbe.cs", "PerfProbe.Tour.cs", "PerfProbe.Costs.cs"): shutil.copyfile(os.path.join(HERE, "probe", x), os.path.join(tree, "game/Godot/ui", x))
        edit(tree, HOOKS)
        # The phone's own arguments come from PerfProbe.Args, never from the preset: what follows a "--" there is not read by the engine,
        # so the restart in OpenGL (Loading.cs) came back in Vulkan on the Pixel 3 (perf19, 2026-12-31).
        for r, _, fs in os.walk(os.path.join(tree, "game/Godot/ui")):
            for x in fs:
                p = os.path.join(r, x)
                if x.endswith(".cs"):
                    b = open(p, "rb").read(); c = b.replace(b"OS.GetCmdlineUserArgs()", b"PerfProbe.Args")
                    if c != b: open(p, "wb").write(c)
    print(f"{n} files brought up to date in {tree}")


def presets(tree, k):
    p = os.path.join(tree, "game/Godot/export_presets.cfg"); s = open(p, encoding="utf-8").read().replace("\r\n", "\n")
    i = s.index('name="Android"\n'); j = s.index("[preset.4]"); a = s[i:j]
    def put(old, new):
        nonlocal a
        a, n = re.subn(old, lambda m: new, a, count=1, flags=re.M); assert n == 1, old
    art = "assets/baked/*, assets/regular/*, cards/*, assets/audio/*, assets/fieldlab/*, assets/exodia/*, assets/backs/*, assets/title/*, assets/walls/*, assets/mats/*, assets/rivals/*, assets/emotes/*, assets/frames/*, assets/art/*"
    assert ", " + art + '"' in a; a = a.replace(", " + art + '"', '"').replace('assets/shader_warm_worlds.txt"', 'assets/shader_warm_worlds.txt, ' + art + '"')
    put(r'^custom_features=""', f'custom_features="{k["features"]}"'); put(r"^version/code=\d+", f'version/code={k["code"]}'); put(r'^version/name=".*"', f'version/name="{k["version"]}"')
    put(r'^package/unique_name=".*"', f'package/unique_name="{k["package"]}"'); put(r'^package/name=".*"', f'package/name="{k["name"]}"')
    put(r"^gradle_build/use_gradle_build=false", f'custom_template/release="{tree}/engine-template.apk"\n' + (f'command_line/extra_args="{k["args"]}"\n' if k["args"] else "") + "gradle_build/use_gradle_build=false")
    open(p, "w", encoding="utf-8", newline="\n").write(s[:i] + a + s[j:])


def export(tree, k):
    out = os.path.join(tree, "builds/android", k["dir"]); os.makedirs(out, exist_ok=True); apk = os.path.join(out, f'ChaosRift-{k["version"]}.apk')
    patch = os.path.join(MAIN, "game/tools/android_engine_patch.py")
    subprocess.run([sys.executable, patch, "-o", f"{tree}/engine-template.apk"], check=True)
    key = os.path.expandvars(r"%APPDATA%\Godot\keystores\debug.keystore")
    env = dict(os.environ, DOTNET_ROOT=r"C:\Android\dotnet9", PATH=r"C:\Android\dotnet9;" + os.environ["PATH"], GODOT_ANDROID_KEYSTORE_RELEASE_PATH=key, GODOT_ANDROID_KEYSTORE_RELEASE_USER="androiddebugkey", GODOT_ANDROID_KEYSTORE_RELEASE_PASSWORD="android")
    with open(out + "/export.log", "w") as o, open(out + "/export.err.log", "w") as e:
        code = subprocess.run([GODOT, "--headless", "--path", os.path.join(tree, "game/Godot"), "--export-release", "Android", apk], env=env, stdout=o, stderr=e).returncode
    err = open(out + "/export.err.log", encoding="utf-8", errors="replace").read()
    if code or "Failed to build" in err or not os.path.exists(apk): sys.exit(f"export failed ({code}), see {out}")
    subprocess.run([sys.executable, patch, "--check", apk], check=True)
    if "self_play" in k["features"]: shutil.copyfile(os.path.join(HERE, "robo-wait.json"), os.path.join(out, "robo-wait.json"))   # Firebase: 43 one-minute waits
    print(apk, os.path.getsize(apk) >> 20, "MB")


if __name__ == "__main__":
    a = sys.argv[1:]; tree = os.path.abspath(a[a.index("--tree") + 1]).replace("\\", "/"); tour = "tour" in a; k = TOUR if tour else HAND
    assert os.path.normcase(tree) != os.path.normcase(MAIN) and os.path.exists(tree + "/.git"), "a worktree of its own, never the main tree"
    sync(tree, tour)
    if "--sync" not in a: presets(tree, k); export(tree, k)
