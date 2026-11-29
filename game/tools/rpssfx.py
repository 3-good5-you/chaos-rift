"""Own sounds for the pre-duel screen (rock-paper-scissors on the rift, then the 1st / 2nd pick), Round 3 Lab 2026-11-22.
The user rejected reusing duel sounds there. Built with sfxforge's pieces; timed to the animations in
DuelField.FxLab.Round3.cs (comments give the moments). Out: assets/audio/gen/G_rps_*.wav

    python game/tools/rpssfx.py              (writes into game/Godot/assets/audio/gen)
"""
import os, sys
import numpy as np
sys.path.insert(0, os.path.dirname(__file__))
import sfxforge as F
from sfxforge import T, silence, noise, env_ad, env_swell, fade, sine, glide, band, partials, thump, click, room, mix, whoosh, crackle

C5, E5, G5, B5, D6 = 523.25, 659.25, 783.99, 987.77, 1174.66


def open_tear():        # the screen opens: the rift tears across in 0.5 s, a dark airy swell under it
    d = 1.1
    tear = whoosh(0.6, 400, 5200, 0.42, 2.2, 1, air=0.5)
    sparks = crackle(0.55, 50, 3000, 11000, grow=1.5, seed=2) * 0.35
    low = sine(glide(70, 48, d), d) * env_swell(d, 0.45, 0.6) * 0.5
    return room(mix(d, (0, tear, 0.8), (0, sparks, 1), (0, low, 1)), 0.7, 0.2, 5000)


def hover():            # a tile lifts: a soft paper tick with a tiny glassy top
    d = 0.12
    tick = band(noise(d, 4), 1800, 7000) * env_ad(d, 0.001, 0.012)
    glass = sine(2350, d) * env_ad(d, 0.002, 0.035) * 0.25
    return fade(tick + glass)


def pick():             # you lock a sign: a firm card press, a low body and a bright two-note glint
    d = 0.5
    press = band(noise(d, 5), 600, 5000) * env_ad(d, 0.001, 0.02)
    body = thump(180, 120, d, 0.06) * 0.7
    glint = partials(G5 * 2, [1, 2.01], [0.12, 0.06], [0.5, 0.2], d) + mix(d, (0.06, partials(B5 * 2, [1, 2.0], [0.14, 0.06], [0.45, 0.15], d), 1))
    return room(mix(d, (0, press, 1), (0, body, 1), (0, glint, 0.35)), 0.5, 0.14)


def rise():             # both signs fly to the rift (0.36 s): two sweeps meeting, upward and downward
    d = 0.55
    up = whoosh(d, 300, 2400, 0.34, 1.5, 6)
    dn = whoosh(d, 2600, 500, 0.34, 1.5, 7)
    return mix(d, (0, up, 0.7), (0, dn, 0.5))


def flip():             # the rival's tile turns (two 0.12 s halves): a crisp snap with a short airy tail
    d = 0.32
    snap = band(noise(d, 8), 2000, 9000) * env_ad(d, 0.0008, 0.008)
    tail = whoosh(0.24, 3000, 1200, 0.1, 1.4, 9) * 0.4
    return fade(mix(d, (0, snap, 1), (0.02, tail, 1)))


def clash():            # the signs meet on the rift: a deep hit, a glass shimmer ringing out and a fizz of sparks
    d = 1.6
    hit = thump(110, 46, d, 0.18) * 1.1
    crack = band(noise(d, 10), 1200, 9000) * env_ad(d, 0.0008, 0.03)
    shimmer = partials(1400, [1, 1.51, 2.27, 3.1], [0.5, 0.4, 0.3, 0.2], [0.4, 0.3, 0.22, 0.12], d, detune=0.004)
    sparks = crackle(0.7, 60, 3500, 12000, grow=-0.7, seed=11) * 0.4
    return room(mix(d, (0, hit, 1), (0, crack, 0.8), (0.01, shimmer, 0.45), (0.02, sparks, 1)), 0.9, 0.24, 6500)


def win():              # you win the call: a bright rising arpeggio landing on a held major chord
    d = 1.8
    notes = [(0.0, C5), (0.07, E5), (0.14, G5), (0.21, C5 * 2)]
    out = silence(d)
    for t0, f in notes:
        out = mix(d, (0, out, 1), (t0, partials(f, [1, 2, 3], [0.9, 0.35, 0.18], [1, 0.3, 0.1], d - t0, a=0.004), 0.32))
    pad = sum(sine(f, d) for f in (C5, E5, G5)) * env_swell(d, 0.35, 1.4) * 0.12
    return room(out + pad, 1.0, 0.28, 7000)


def lose():             # the rival wins the call: two falling notes, muted, a low air
    d = 1.5
    a = partials(E5 / 2, [1, 2], [0.5, 0.2], [1, 0.25], d, a=0.006)
    b = partials(C5 / 2 * 0.944, [1, 2], [0.8, 0.25], [1, 0.25], d, a=0.006)   # B4 flat-ish: a minor fall
    air = band(noise(d, 12), 200, 1200) * env_swell(d, 0.3, 1.1) * 0.25
    return room(mix(d, (0, a, 0.4), (0.18, b, 0.45), (0, air, 1)), 0.9, 0.25, 3500)


def draw():             # a tie: an unresolved suspended chord that dissolves
    d = 1.2
    pad = sum(sine(f, d) for f in (C5, 698.46, G5)) * env_ad(d, 0.01, 0.35) * 0.2
    glint = partials(G5 * 2, [1], [0.2], [0.4], d)
    return room(pad + glint * 0.3, 0.8, 0.25, 6000)


def lean():             # hovering a half pushes the rift: a low velvet swell
    d = 0.6
    s = whoosh(d, 140, 420, 0.22, 0.9, 13) + sine(glide(60, 80, d), d) * env_swell(d, 0.2, 0.4) * 0.4
    return fade(s)


def choose():           # FIRST / SECOND chosen: a struck bell with the light (or dark) flooding the screen
    d = 2.0
    bell = partials(G5, [1, 2.0, 2.76, 4.07, 5.4], [1.2, 0.8, 0.5, 0.3, 0.2], [1, 0.5, 0.35, 0.2, 0.1], d, detune=0.002)
    flood = whoosh(1.0, 200, 3000, 0.5, 0.8, 14, air=0.4)
    return room(mix(d, (0, bell, 0.45), (0.02, flood, 0.6)), 1.2, 0.3, 7000)


def enter():            # into the duel: the rift flares (a rising tear), a white flash boom, a long tail
    d = 2.4
    rise_ = whoosh(0.45, 300, 6000, 0.42, 2.0, 15, air=0.8)
    boom = thump(90, 38, d - 0.4, 0.5) * 1.1
    flash = band(noise(d, 16), 2500, 12000) * env_ad(d, 0.002, 0.25) * 0.5
    chord = sum(sine(f, d) for f in (C5 / 2, G5 / 2, C5, E5)) * env_swell(d, 0.6, 1.6) * 0.1
    return room(mix(d, (0, rise_, 0.8), (0.4, boom, 1), (0.4, flash, 1), (0.4, chord, 1)), 1.4, 0.3, 6000)


S = {"rps_open": open_tear, "rps_hover": hover, "rps_pick": pick, "rps_rise": rise, "rps_flip": flip, "rps_clash": clash,
     "rps_win": win, "rps_lose": lose, "rps_draw": draw, "rps_lean": lean, "rps_choose": choose, "rps_enter": enter}

if __name__ == "__main__":
    out = os.path.join(os.path.dirname(__file__), "..", "Godot", "assets", "audio", "gen")
    for name, f in S.items():
        F.rng = np.random.default_rng(sum(map(ord, name)))
        F.write(os.path.join(out, f"G_{name}.wav"), f(), name)
        print(name)
