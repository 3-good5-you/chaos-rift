"""Renders the summons lab's sound tracks: one designed track per summon effect, timed to its animation (seconds from
the effect's start in DuelField.FxLab.Summons.cs), built from Master Duel samples layered with sfxforge's synth pieces.

    python game/tools/summonsfx.py "D:/Yu-Gi-Oh Extras/md_assets/sound" game/Godot/assets/audio/gen
"""
import glob, os, sys, wave
import numpy as np

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from sfxforge import SR, T, silence, noise, env_ad, env_swell, glide, svf, band, partials, thump, room, mix, whoosh, crackle, pad, sine  # noqa: E402

SRC = sys.argv[1]
OUT = sys.argv[2]


def load(name, k=1.0):
    """A Master Duel sample, mono, optionally re-pitched (k > 1 higher and shorter)."""
    f = (glob.glob(f"{SRC}/**/{name}.wav", recursive=True) + glob.glob(f"{OUT}/{name}.wav"))[0]   # MD sample, or one of our own renders
    with wave.open(f) as w:
        sr, ch, sw, n = w.getframerate(), w.getnchannels(), w.getsampwidth(), w.getnframes()
        x = np.frombuffer(w.readframes(n), dtype="<i2" if sw == 2 else "<i4").astype(float)
    if ch > 1: x = x.reshape(-1, ch).mean(1)
    x /= 32768.0 if sw == 2 else 2147483648.0
    step = sr / SR * k
    return np.interp(np.arange(0, len(x) - 1, step), np.arange(len(x)), x)


def onset(x, frac=0.5):
    return int(np.argmax(np.abs(x) > np.abs(x).max() * frac)) / SR


def at_hit(x, t_hit, frac=0.5):
    """The start time that puts the sample's loud moment on `t_hit`."""
    return max(0.0, t_hit - onset(x, frac))


def trim(x, d, fade=0.2):
    y = x[:int(d * SR)].copy()
    n = min(len(y), int(fade * SR)); y[-n:] *= np.linspace(1, 0, n) ** 2
    return y


def norm(x, peak=0.89):
    return x * (peak / (np.abs(x).max() + 1e-9))


def write(name, x):
    x = np.clip(norm(x), -1, 1)
    n = int(0.01 * SR); x[-n:] *= np.linspace(1, 0, n)
    with wave.open(os.path.join(OUT, name + ".wav"), "wb") as w:
        w.setnchannels(1); w.setsampwidth(2); w.setframerate(SR); w.writeframes((x * 32767).astype("<i2").tobytes())
    print(f"{name}: {len(x) / SR:.2f}s")


def riser(d, f0, f1, q=2.0, seed=None):
    """Noise sweeping up and swelling, cut dead at the end (into a hit)."""
    n = svf(noise(d, seed), glide(f0, f1, d, 1.6), q)
    return n * (T(d) / d) ** 2.2


def bells(times, freqs, d, ring=0.6, gain=1.0):
    """Glassy bell pings (partials 1, 2.76, 5.4) at the given times."""
    out = silence(d)
    for t, f in zip(times, freqs):
        b = partials(f, [1, 2.76, 5.4], [ring, ring * 0.45, ring * 0.25], [1, 0.35, 0.18], min(d - t, ring * 4 + 0.05))
        out = mix(d, (0, out, 1), (t, b, gain))
    return out


# ---------------------------------------------------------------- Summoned Skull B: violet mist (with the skull)
# 0.00 mist and wisps start spiralling up   0.55 the skull looms in the mist   1.25 the mist snaps in (ring closes)
# 1.53 the hit, the card burns in           1.98 card placed                   ~2.8 end

def skull_mist():
    d = 3.2
    wind = svf(noise(d, 11), 260 + 900 * (0.5 + 0.5 * np.sin(2 * np.pi * 1.1 * T(d))) * np.clip(T(d) / 1.3, 0.3, 1), 1.6)
    wind *= env_swell(d, 1.2, 0.35) * (T(d) < 1.53)
    drone = pad([41.2, 61.7, 49.0], d, 1.25, 0.4, vib=3.0, depth=0.01) * (T(d) < 1.6)
    hum = svf(noise(d, 12), 120, 4) * env_swell(d, 1.3, 0.3) * (T(d) < 1.55)
    cr = crackle(1.2, 18, 1500, 8000, grow=1.5, seed=13)
    elec = trim(load("SE_SOLO_GATE078_ELECTRIC"), 1.0, 0.4)
    roar = trim(load("SE_MONSTERATTACK_RE_01", 0.72), 1.3, 0.5)          # Red-Eyes' roar, slowed and lowered: the skull
    ghost = riser(0.5, 300, 1400, 3, 14)[::-1] * 0.6                      # a reversed breath as it looms
    rise = riser(0.5, 400, 5000, 2.5, 15)                                 # sucked in toward the hit
    hit = load("SE_ATTACK_A_DARK_SPECIAL_02")
    crack = load("SE_SOLO_KAMINARI_01")
    boom = thump(90, 32, 1.4, 0.45)
    burst = band(noise(0.6, 16), 200, 6000) * env_ad(0.6, 0.002, 0.12)
    smoke = trim(load("C_smoke_blast"), 1.2, 0.6)
    sizzle = band(noise(1.2, 18), 3000, 9000) * env_ad(1.2, 0.05, 0.35)
    x = mix(d,
            (0.0, wind, 0.55), (0.0, drone, 0.9), (0.0, hum, 0.5),
            (0.3, cr, 0.35), (0.35, elec, 0.3),
            (0.3, ghost, 0.5), (at_hit(roar, 0.62, 0.3), roar, 0.95),
            (1.03, rise, 0.55),
            (at_hit(hit, 1.53), hit, 1.0), (at_hit(crack, 1.53, 0.4), crack, 0.6), (1.53, boom, 1.2), (1.53, burst, 0.5),
            (1.58, smoke, 0.5), (1.7, sizzle, 0.18))
    write("C_SUM_SKULL_MIST", room(x, 0.9, 0.22)[:int(d * SR)])


# ---------------------------------------------------------------- Dark Magician Girl B: ribbon cocoon
# 0.00-0.90 two ribbons spiral up (about 1.7 turns)   0.90 the cocoon glows   1.35 the ribbons whip open + glitter
# 1.35-1.80 the card burns in   1.80 placed   ~2.6 end

def dmg_ribbons():
    d = 3.0
    swish = silence(d)
    for i, (t0, f0, f1) in enumerate([(0.0, 500, 1800), (0.28, 650, 2300), (0.55, 800, 2900)]):
        swish = mix(d, (0, swish, 1), (t0, whoosh(0.42, f0, f1, 0.22, 2.2, 20 + i, air=0.35), 0.7))
    penta = [523.3, 587.3, 659.3, 784.0, 880.0, 1046.5, 1174.7, 1318.5, 1568.0, 1760.0, 2093.0]
    arp = bells(list(np.linspace(0.05, 0.85, 11)), penta, d, ring=0.35, gain=0.32)
    shimmer = pad([1046.5, 1318.5, 1568.0, 2093.0], d, 1.3, 0.25, vib=6, depth=0.006) * (T(d) < 1.4)
    glow = trim(load("SE_SYS_VERIFY_KIRAKIRA_01"), 1.0, 0.4)
    rise = riser(0.35, 1500, 9000, 2.0, 21)
    whip = whoosh(0.5, 3200, 700, 0.06, 1.4, 22, air=0.6)
    pop = mix(0.35, (0, thump(320, 140, 0.35, 0.09), 1), (0, band(noise(0.2, 23), 2000, 12000) * env_ad(0.2, 0.001, 0.04), 1))
    burst = bells([0, 0.03, 0.06, 0.1, 0.14], [2093.0, 2637.0, 3136.0, 2349.3, 3520.0], 1.4, ring=0.4, gain=0.35)
    cute = trim(load("SE_SOLO_CUTE_CARD_01"), 1.2, 0.5)
    twinkle = bells(list(1.55 + np.sort(np.random.default_rng(24).uniform(0, 1.0, 9))), list(np.random.default_rng(25).choice(penta[5:], 9)) , d, ring=0.3, gain=0.18)
    x = mix(d,
            (0.0, swish, 1.0), (0.0, arp, 1.0), (0.0, shimmer, 0.35),
            (at_hit(glow, 0.95, 0.3), glow, 0.45),
            (1.0, rise, 0.4),
            (1.32, whip, 0.8), (1.35, pop, 0.7), (1.35, burst, 1.0), (at_hit(cute, 1.38, 0.3), cute, 0.55),
            (0, twinkle, 1.0))
    write("C_SUM_DMG_RIBBON", room(x, 1.1, 0.28, 9000)[:int(d * SR)])


# ---------------------------------------------------------------- Elemental HERO Neos B: aurora veil
# 0.00-1.10 the curtains rise and ripple, stars twinkle   1.10 they fold in   1.35 the seam of light opens
# 1.45-1.95 Neos burns in (the game's own "land" cue plays after)   ~2.7 end
# Round 3's synth pads and bells were called "really bad": this one is Master Duel's own light sounds only.

def neos_aurora():
    d = 2.9
    swell = trim(load("SE_SOLO_S_LIGHT"), 1.4, 0.35)                          # a light swelling up: the curtains rise
    shine = trim(load("SE_SHINE_LOOP"), 1.4, 0.4)                             # the shimmer they hang in
    twinkle = trim(load("SE_SOLO_KIRAKIRA_02"), 1.1, 0.4)
    fold = load("SE_TDY_COMP_CARDSHINE")[::-1]                                 # a shine played backwards: sucked into the seam
    fold = fold[np.argmax(np.abs(fold) > np.abs(fold).max() * 0.02):]
    open_ = load("SE_1ST_PACK_LIGHT")
    sparkle = trim(load("SE_SYS_VERIFY_KIRAKIRA_01"), 1.2, 0.5)
    x = mix(d, (0.0, swell, 0.8), (0.0, shine, 0.45), (0.2, twinkle, 0.5),
            (1.35 - len(fold) / SR, fold, 0.6),
            (at_hit(open_, 1.35, 0.5), open_, 1.0), (at_hit(sparkle, 1.42, 0.3), sparkle, 0.45))
    write("C_SUM_NEOS_AURORA", room(x, 0.8, 0.15, 9000)[:int(d * SR)])

skull_mist()
dmg_ribbons()
neos_aurora()
