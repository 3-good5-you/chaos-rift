"""Wave-Motion Cannon's own sounds (UI Lab round 12, 2026-12-23), built from sfxforge's pieces, timed to CannonFire in
DuelField.Locked30.cs: charge = one Standby Phase's light gathering, fire = 0.45 s wind-up, then the beam.
Out: assets/audio/gen/G_cannon_*.wav

    python game/tools/cannonsfx.py
"""
import os, sys
import numpy as np
sys.path.insert(0, os.path.dirname(__file__))
import sfxforge as F
from sfxforge import T, noise, env_ad, env_swell, sine, glide, band, partials, thump, room, mix, whoosh, saw


def charge():
    """A hum rising a fifth as the light runs in, closing on a soft bell as the count goes up (0.5 s)."""
    d = 1.0
    hum = sine(glide(110, 165, 0.6), 0.6) + 0.5 * sine(glide(220, 330, 0.6), 0.6) + 0.25 * sine(glide(331, 496, 0.6), 0.6)
    hum *= env_swell(0.6, 0.48, 0.12) * (1 + 0.35 * np.sin(2 * np.pi * 14 * T(0.6)))
    return room(mix(d, (0, hum, 0.6), (0, whoosh(0.55, 500, 3200, 0.46, 2.0, 5), 0.5), (0.5, partials(660, [1, 2.0, 3.01], [0.3, 0.18, 0.1], [1, 0.4, 0.2], 0.5), 0.45)), 0.6, 0.22, 6000)


def fire():
    """0.0 a wind-up screaming upwards, a breath of nothing at 0.42, 0.45 the shot: a deep drop, then a second of beam
    whose tone rolls in waves (9 a second, slowing) and sinks away into the room."""
    d, t0, b = 2.6, 0.45, 1.5
    up = (saw(glide(90, 720, 0.42, 1.6), 0.42) * 0.5 + sine(glide(180, 1440, 0.42, 1.6), 0.42)) * env_swell(0.42, 0.4, 0.02)
    up = band(up, 120, 5000)
    t = T(b)
    phase = np.cumsum(9 - 3.5 * t / b) / F.SR   # the wave
    roll = 0.5 + 0.5 * np.sin(2 * np.pi * phase)
    sink = np.interp(t, [0, 0.9, b], [1, 0.94, 0.55])
    tone = sum(saw(f * sink * k, b) for f in (55, 82.4, 110.3) for k in (0.994, 1.006)) / 6
    low, high = band(tone, 40, 700), band(tone, 700, 5200)
    env = np.interp(t, [0, 0.012, 0.75, b], [0, 1, 0.8, 0])
    beam = (low * 1.3 + high * (0.35 + 1.1 * roll) + band(noise(b, 21), 900, 6500) * (0.05 + 0.13 * roll)) * env
    shot = band(noise(0.35, 4), 200, 9000) * env_ad(0.35, 0.001, 0.07)
    return room(mix(d, (0, up, 0.4), (0, whoosh(0.44, 300, 5000, 0.41, 1.4, 8), 0.45), (t0, thump(150, 30, 1.1, 0.4), 0.85), (t0, shot, 0.5), (t0, beam, 1.9)), 1.1, 0.24, 6500)


S = {"cannon_charge": charge, "cannon_fire": fire}

if __name__ == "__main__":
    out = os.path.join(os.path.dirname(__file__), "..", "Godot", "assets", "audio", "gen")
    for name, f in S.items():
        F.rng = np.random.default_rng(sum(map(ord, name)))
        F.write(os.path.join(out, f"G_{name}.wav"), f(), name)
        print(name)
