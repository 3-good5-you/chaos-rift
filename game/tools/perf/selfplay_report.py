"""Reads one log of the self-playing test (Godot/ui/PerfProbe*.cs) and writes what was slow, why, and where memory went.

python selfplay_report.py perf_XXXX.txt|logcat.txt [-o report.md]     python selfplay_report.py --selftest
"""
import re, sys
from collections import defaultdict
from statistics import median

NUM = re.compile(r"(\w+)=(-?\d+(?:\.\d+)?)(?![\d.])")
SLOW = re.compile(r"PERF slow (\d+) ms \(game (\d+) draw (\d+) after (\d+) wait (\d+) gpu (\d+)\) at (.*?)(?: \| |$)(.*)")


def cause(ms, game, draw, after, wait, rest):
    """Why one frame was slow, the most certain reason first."""
    made = re.search(r"shaders made \d+, (\d+) ms: (.*?)(?: \| |$)", rest)
    if made and int(made[1]) >= ms * 0.4:
        return ("shader compiled on first use" if "first use" in made[2] else "shaders compiled ahead of time"), re.sub(r" [\d.]+ ms (warm|first use)", "", made[2])
    pipe = re.search(r"pipelines(.*?)(?: first drawn: (.*?))?(?: \| |$)", rest)
    if pipe and draw >= ms * 0.4 and re.search(r" (2d|mesh|surface|draw)\+", pipe[1]):
        return "graphics pipelines compiled while drawing", pipe[2] or pipe[1].strip()
    if after >= ms * 0.5:
        return "game code run right after a drawn frame (a Field Spell being built)", ""
    if wait >= ms * 0.5:
        return "waiting for the graphics chip or the screen", ""
    just = re.search(r"finishing shaders made just before: (.*?)(?: \| |$)", rest)
    if just and draw >= ms * 0.4:
        return "shaders compiled ahead of time", re.sub(r" [\d.]+ ms (warm|first use)", "", just[1])
    if draw >= ms * 0.5:
        return "drawing: uploads and draw calls", (pipe and pipe[2]) or ""
    gc = re.search(r"garbage (\d+)/(\d+)", rest)
    if gc and int(gc[2]):
        return "game code, with a full garbage collection", ""
    return "game code", ""


def read(path):
    parts, cur = [], None
    out = dict(head=[], parts=parts, fails=[], cpu=[], secs=[], heat=[], scenes=[], loads=[], saves=[], shaders=[], mats=[], done=False)
    for raw in open(path, encoding="utf-8", errors="replace"):
        at = raw.find("PERF ")
        if at < 0:
            continue
        line = raw[at:].rstrip()
        stamp = re.match(r"(\d+) ", raw)
        t = int(stamp[1]) / 1000 if stamp else None
        kind = line.split(" ", 2)[1]
        nums = {k: float(v) for k, v in NUM.findall(line)}
        if kind == "part-start":
            cur = dict(name=line[16:], slow=[], mem=[], open=None, world=None, t=t, end=None)
            parts.append(cur)
        elif kind == "part" and cur:
            cur["end"] = {k: float(v) for k, v in NUM.findall(line.split(" | ", 1)[1])}
        elif kind == "slow" and (m := SLOW.match(line)):
            ms, game, draw, late, wait, gpu = map(int, m.groups()[:6])
            why, names = cause(ms, game, draw, late, wait, m[8])
            after = re.search(r"(\d+ ms after .*)$", m[8])
            (cur["slow"] if cur else []).append(dict(ms=ms, game=game, draw=draw, late=late, wait=wait, gpu=gpu, where=m[7], why=why, names=names, after=after[1] if after else "", part=cur["name"] if cur else ""))
        elif kind == "mem" and cur:
            cur["mem"].append((line.split(" | ")[0][9:], nums))
        elif kind == "open" and cur:
            cur["open"] = nums["ms"]
        elif kind == "note" and "field world" in line and cur:
            cur["world"] = [float(x) for x in re.findall(r"in (\d+) ms", line)]
        elif kind == "cpu":
            out["cpu"].append(nums | dict(kind=re.search(r"kind=(\w+)", line)[1]))
        elif kind == "sec":
            out["secs"].append(nums | dict(t=t, part=cur["name"] if cur else ""))
        elif kind == "heat":
            out["heat"].append(nums | dict(t=t, part=cur["name"] if cur else ""))
        elif kind in ("start", "launch"):
            out["head"].append(line[5:])
        elif kind == "scene":
            out["scenes"].append(line[11:])
        elif kind == "load":
            out["loads"].append((nums["ms"], line[10:].split(" | ")[0]))
        elif kind == "save":
            out["saves"].append(nums["ms"])
        elif kind == "shader":
            out["shaders"].append((float(re.search(r" ([\d.]+) ms ", line)[1]), line[12:]))
        elif kind == "mat" and "mat look" in line:
            out["mats"].append([c.strip() for c in line.split(" | ")[1:]])
        elif kind == "FAIL":
            out["fails"].append(line[10:])
        elif kind == "done":
            out["done"] = True
    return out


def table(head, rows):
    return ["| " + " | ".join(head) + " |", "|" + "---|" * len(head)] + ["| " + " | ".join(str(c) for c in r) + " |" for r in rows] + [""]


def report(d):
    o = ["# Self-playing performance test", ""] + ["- " + h for h in d["head"]] + [""]
    parts, slow = d["parts"], [s for p in d["parts"] for s in p["slow"]]
    ended = [p for p in parts if p["end"]]
    g = lambda p, k: p["end"].get(k, 0)
    if not d["done"]:
        o += [f"**The test did not finish.** The last step was: {parts[-1]['name'] if parts else '?'}", ""]
    if d["fails"]:
        o += ["## Failed", ""] + ["- " + f for f in d["fails"]] + [""]

    o += ["## Start-up", ""] + ["- " + s for s in d["scenes"][:2]]
    if d["loads"]:
        o += ["- held the loading screen still: " + "; ".join(f"{w} {ms:.0f} ms" for ms, w in d["loads"])]
    if d["shaders"]:
        late = [s for s in d["shaders"] if " first use" in s[1]]
        o += [f"- shaders made in the whole test: {len(d['shaders'])}, {sum(s[0] for s in d['shaders']) / 1000:.1f} s; {len(late)} of them on first use (the player waits)"]
        o += ["- slowest shaders: " + "; ".join(s[1] for s in sorted(d["shaders"], reverse=True)[:6])]
    o += [""]

    o += ["## Slow frames by cause (over 33 ms)", ""]
    by = defaultdict(list)
    for s in slow:
        by[s["why"]].append(s)
    o += table(["cause", "frames", "total ms", "worst ms", "worst at"], [[w, len(l), sum(s["ms"] for s in l), max(s["ms"] for s in l), max(l, key=lambda s: s["ms"])["part"]] for w, l in sorted(by.items(), key=lambda x: -sum(s["ms"] for s in x[1]))])
    o += ["## 25 worst frames", ""]
    o += table(["ms", "game / draw / after / wait / gpu", "step", "cause", "what", "when"], [[s["ms"], f"{s['game']} / {s['draw']} / {s['late']} / {s['wait']} / {s['gpu']}", s["part"], s["why"], s["names"][:140], s["after"]] for s in sorted(slow, key=lambda s: -s["ms"])[:25]])

    def frames(title, keep, extra=None):
        nonlocal o
        l = [p for p in ended if keep(p["name"])]
        if l:
            o += [f"## {title}", ""]
            o += table(["step", "open ms", "fps", "p99 ms", "worst ms", ">33", ">50", "gpu avg / max ms", "RAM MB (change)", "video MB (change)"],
                       [[p["name"], f"{p['open']:.0f}" if p["open"] else "", f"{g(p, 'fps'):.0f}", f"{g(p, 'p99'):.0f}", f"{g(p, 'worst'):.0f}", f"{g(p, 'over33'):.0f}", f"{g(p, 'over50'):.0f}", f"{g(p, 'gpu'):.1f} / {g(p, 'gpumax'):.1f}",
                         f"{g(p, 'ram'):.0f} ({g(p, 'dram'):+.0f})", f"{g(p, 'video'):.0f} ({g(p, 'dvideo'):+.0f})"] for p in l])

    frames("Start and menus", lambda n: n.startswith(("Cold", "Main menu", "Menu:", "Saving")))
    if d["saves"]:
        o += [f"Saving the game: {', '.join(f'{s:.0f}' for s in d['saves'])} ms", ""]
    frames("Collection, memory", lambda n: n.startswith("Collection"))
    mem = [[p["name"], a, f"{m['ram']:.0f}", f"{m['heap']:.0f}", f"{m['video']:.0f}", f"{m['free']:.0f}"] for p in parts for a, m in p["mem"]]
    if mem:
        o += table(["step", "point", "RAM MB", "of it C# MB", "video MB", "phone's free RAM MB"], mem)
    backs = [p for p in ended if "back on the menu" in p["name"]]
    if len(backs) == 2:
        o += [f"**Second round added** {g(backs[1], 'ram') - g(backs[0], 'ram'):+.0f} MB RAM and {g(backs[1], 'video') - g(backs[0], 'video'):+.0f} MB video memory over the first (near 0 = nothing leaks).", ""]
    frames("Scripted duel (same moves both times: 1 = first time, 2 = all compiled)", lambda n: n.startswith("Scripted"))
    frames("Staged duels", lambda n: n.startswith("Staged"))
    frames("Long duels", lambda n: n.startswith("Long"))

    fx = {p["name"]: p for p in ended if p["name"].startswith(("Effect", "Arrival", "Destroys", "Moment", "3.0", "Emotes", "Special win"))}
    if fx:
        o += ["## Effects, heaviest first", ""]
        first = [(n, p, fx.get(n + " (again)")) for n, p in fx.items() if not n.endswith("(again)")]
        first.sort(key=lambda x: -g(x[1], "worst"))
        o += table(["effect", "worst ms, first / again", ">33, first / again", "gpu max ms", "compiled while playing", "video MB"],
                   [[n, f"{g(p, 'worst'):.0f} / " + (f"{g(q, 'worst'):.0f}" if q else "-"), f"{g(p, 'over33'):.0f} / " + (f"{g(q, 'over33'):.0f}" if q else "-"), f"{max(g(p, 'gpumax'), g(q, 'gpumax') if q else 0):.1f}", f"{g(p, 'pipes'):.0f} pipelines, {g(p, 'late'):.0f} shaders", f"{g(p, 'dvideo'):+.0f}"] for n, p, q in first])
    worlds = [p for p in ended if p["name"].startswith("World:")]
    if worlds:
        warm = {p["name"][15:]: p for p in ended if p["name"].startswith("World shaders:")}
        o += ["## Field Spell worlds, slowest to appear first", ""]
        worlds.sort(key=lambda p: -sum(p["world"] or [0]))
        o += table(["world", "built ms", "first drawn ms", "fps", "worst ms", "gpu avg ms", "shaders ahead: ms", "late shaders", "video MB"],
                   [[p["name"][7:], *(f"{x:.0f}" for x in (p["world"] or [0, 0])[:2]), f"{g(p, 'fps'):.0f}", f"{g(p, 'worst'):.0f}", f"{g(p, 'gpu'):.1f}", f"{g(warm[p['name'][7:]], 'shaderms'):.0f}" if p["name"][7:] in warm else "", f"{g(p, 'late'):.0f}", f"{g(p, 'dvideo'):+.0f}"] for p in worlds])

    if d["mats"]:
        o += ["## Playmats", ""]
        frames("Playmats as played", lambda n: n.startswith("Mat:"))
        o += table(["mat", "scenery", "gpu ms, no frame limit", "without the scenery", "without the mat", "memory"], d["mats"])

    if d["cpu"]:
        real = [c for c in d["cpu"] if c["options"] > 1]
        o += ["## CPU thinking", ""]
        rows = []
        for k in sorted({c["kind"] for c in real}):
            l = sorted(c["ms"] for c in real if c["kind"] == k)
            rows.append([k, len(l), f"{median(l):.0f}", f"{l[int(0.95 * (len(l) - 1))]:.0f}", f"{l[-1]:.0f}", f"{max(c['framemax'] for c in real if c['kind'] == k):.0f}", f"{sum(c['over33'] for c in real if c['kind'] == k):.0f}"])
        o += table(["decision", "times", "median ms", "95% under ms", "longest ms", "worst frame while thinking", "frames over 33 ms while thinking"], rows)
        turns = defaultdict(list)
        for c in real:
            turns[int((c["turn"] - 1) // 10)].append(c["ms"])
        o += table(["turns", "decisions", "median ms", "longest ms"], [[f"{k * 10 + 1}-{k * 10 + 10}", len(v), f"{median(v):.0f}", f"{max(v):.0f}"] for k, v in sorted(turns.items())])

    if d["secs"] and d["secs"][0]["t"] is not None:
        o += ["## Over time (each minute)", ""]
        mins = defaultdict(list)
        for s in d["secs"]:
            mins[int(s["t"] // 60)].append(s)
        heat = defaultdict(list)
        for h in d["heat"]:
            heat[int(h["t"] // 60)].append(h)
        o += table(["minute", "step", "fps avg", "slow frames", "gpu avg ms", "RAM MB", "video MB", "heat (0-6) / headroom / top MHz"],
                   [[k, v[len(v) // 2]["part"], f"{sum(s['fps'] for s in v) / len(v):.0f}", f"{sum(s['slow'] for s in v):.0f}", f"{sum(float(s.get('gpu', 0)) for s in v) / len(v):.1f}", f"{v[-1]['mem']:.0f}", f"{v[-1]['video']:.0f}",
                     f"{heat[k][-1].get('heat', -1):.0f} / {heat[k][-1].get('headroom', -1):.2f} / {heat[k][-1].get('mhz', 0):.0f}" if heat[k] else ""] for k, v in sorted(mins.items())])
    return "\n".join(o)


def selftest():
    assert cause(100, 95, 5, 0, 0, "shaders made 1, 60 ms: NGrassShader 60.0 ms first use | 3 ms after x") == ("shader compiled on first use", "NGrassShader")
    assert cause(90, 5, 85, 0, 0, "pipelines surface+6 draw+2 first drawn: NRock, NFern | 9 ms after x") == ("graphics pipelines compiled while drawing", "NRock, NFern")
    assert cause(90, 5, 85, 0, 0, "pipelines background+6 | 9 ms after x")[0].startswith("drawing")
    assert cause(90, 5, 5, 0, 80, "")[0].startswith("waiting")
    assert cause(90, 5, 5, 78, 2, "")[0].startswith("game code run right after")
    assert cause(90, 5, 85, 0, 0, "finishing shaders made just before: CLand 60.0 ms warm | 9 ms after x") == ("shaders compiled ahead of time", "CLand")
    m = SLOW.match("PERF slow 428 ms (game 62 draw 2 after 360 wait 4 gpu 6) at DuelField/duel | garbage 1/0 | 5 ms after x")
    assert m and m[7] == "DuelField/duel" and m[4] == "360"
    assert cause(90, 88, 1, 0, 1, "garbage 2/1 | 9 ms after x")[0].endswith("garbage collection")
    assert cause(90, 88, 1, 0, 1, "garbage 2/0")[0] == "game code"
    print("ok")


if __name__ == "__main__":
    sys.stdout.reconfigure(encoding="utf-8")
    if "--selftest" in sys.argv:
        selftest()
    else:
        text = report(read(sys.argv[1]))
        if "-o" in sys.argv:
            open(sys.argv[sys.argv.index("-o") + 1], "w", encoding="utf-8").write(text)
        else:
            print(text)
