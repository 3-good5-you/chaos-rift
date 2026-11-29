"""Own sounds for a Field Spell taking the field (Round 3 Lab row 503, 2026-11-23), timed to the reveal in
DuelField.FxLab.World3D.cs: shatter = the mat breaks into tiles over 1.4 s, burn = it burns away from the Field Zone over
1.9 s. Built from sfxforge's pieces. Out: assets/audio/gen/G_field_*.wav

    python game/tools/fieldsfx.py
"""
import os, sys
import numpy as np
sys.path.insert(0, os.path.dirname(__file__))
import sfxforge as F
from sfxforge import T, silence, noise, env_ad, env_swell, fade, sine, glide, band, partials, thump, click, room, mix, whoosh, crackle


def shatter():
    """0.0 the first crack (a hard stone-glass snap and a low hit), then ~45 tiles breaking, densest at 0.4-0.9 s,
    each a short glassy chip with its own pitch, a dropping rumble under them, a shimmer tail as the world shows."""
    d = 2.8
    r = np.random.default_rng(11)
    out = mix(d, (0, band(noise(0.25, 1), 1500, 11000) * env_ad(0.25, 0.0005, 0.03), 1.0), (0, thump(140, 45, 0.9, 0.22), 0.9))
    times = np.sort(np.clip(r.normal(0.62, 0.32, 45), 0.04, 1.4))
    for i, t0 in enumerate(times):
        f0 = r.uniform(1800, 5200)
        chip = F.add(partials(f0, [1, 1.47, 2.13], [0.05, 0.035, 0.02], [1, 0.5, 0.3], 0.18, detune=0.01), band(noise(0.05, 100 + i), 2500, 12000) * env_ad(0.05, 0.0004, 0.006) * 1.5)
        knock = thump(r.uniform(160, 260), 90, 0.12, 0.03) * 0.4
        out = mix(d, (0, out, 1), (t0, chip, r.uniform(0.18, 0.4)), (t0, knock, 1))
    rumble = band(noise(d, 7), 40, 260) * env_swell(d, 0.7, 1.6) * 0.8
    shimmer = partials(1320, [1, 1.5, 2.0, 2.5], [0.9, 0.8, 0.6, 0.5], [0.4, 0.3, 0.2, 0.12], 1.6, a=0.08)
    return room(mix(d, (0, out, 1), (0, rumble, 1), (1.1, shimmer, 0.22)), 0.9, 0.22, 7000)


def burn():
    """0.0 ignition (a soft gas whoosh catching), a roar that swells as the fire spreads to 1.3 s and dies by 2.2 s,
    crackle and pops riding on it, embers sizzling out at the end."""
    d = 3.0
    ignite = whoosh(0.7, 300, 2400, 0.18, 1.2, 3, air=0.6)
    roar = band(noise(d, 4), 90, 1400) * env_swell(d, 1.2, 1.6) * 0.9
    roar *= 0.8 + 0.2 * np.interp(T(d), [0, 3], [1, 1]) * (1 + 0.3 * np.sin(2 * np.pi * 5.5 * T(d)))
    crack = crackle(2.2, 22, 1800, 9000, grow=1.2, seed=5) * env_swell(2.2, 1.0, 1.2)
    pops = silence(d)
    r = np.random.default_rng(9)
    for t0 in r.uniform(0.2, 2.0, 14):
        pops = mix(d, (0, pops, 1), (t0, F.add(click(0.02, 800, 5000, int(r.integers(1e6))), thump(r.uniform(200, 400), 120, 0.08, 0.02) * 0.6), r.uniform(0.4, 0.9)))
    sizzle = band(noise(1.2, 8), 4000, 12000) * env_swell(1.2, 0.2, 1.0) * 0.25
    return room(mix(d, (0, ignite, 0.7), (0, roar, 1), (0.1, crack, 0.8), (0, pops, 0.7), (1.7, sizzle, 1)), 0.8, 0.2, 6000)


S = {"field_shatter": shatter, "field_burn": burn}

if __name__ == "__main__":
    out = os.path.join(os.path.dirname(__file__), "..", "Godot", "assets", "audio", "gen")
    for name, f in S.items():
        F.rng = np.random.default_rng(sum(map(ord, name)))
        F.write(os.path.join(out, f"G_{name}.wav"), f(), name)
        print(name)
