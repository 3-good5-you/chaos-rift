"""Rock / paper / scissors hand signs for the who-goes-first screen (Round 3 Lab, 2026-11-22).

Own art: hands built from capsules, embossed like the Chaos Rift chrome (black outline, gold inline).
Two finishes: 'ink' (graphite, for the light half) and 'chrome' (silver, for the dark half).
Out: tools/rps/{rock,paper,scissors}_{ink,chrome}.png (512 px), the hands on the medals (tools/rps/medals.py).
Run: python tools/rpsforge.py
"""
from pathlib import Path
import numpy as np
from PIL import Image, ImageDraw, ImageFilter

SS = 4                     # supersampling
N = 512 * SS
OUT = Path(__file__).resolve().parent.parent / "tools" / "rps"


def cap(d, a, b, w, fill=255):
    """A capsule from a to b, w wide (canvas units of 512)."""
    a = (a[0] * SS, a[1] * SS); b = (b[0] * SS, b[1] * SS); r = w * SS / 2
    d.line([a, b], fill=fill, width=int(w * SS))
    for p in (a, b):
        d.ellipse([p[0] - r, p[1] - r, p[0] + r, p[1] + r], fill=fill)


def rrect(d, x0, y0, x1, y1, r, fill=255):
    d.rounded_rectangle([x0 * SS, y0 * SS, x1 * SS, y1 * SS], radius=r * SS, fill=fill)


def fist(d):
    rrect(d, 128, 190, 392, 430, 78)                       # the closed hand
    rrect(d, 196, 410, 328, 492, 30)                       # wrist
    for i, x in enumerate((168, 232, 296, 356)):            # knuckles along the top
        cap(d, (x, 196 - (8 if i in (1, 2) else 0)), (x, 262), 66)


def fist_lines(d):
    for x in (200, 264, 327):                               # gaps between the curled fingers
        cap(d, (x, 200), (x, 278), 7)
    cap(d, (150, 330), (300, 302), 9)                       # the thumb's edge across the front
    cap(d, (300, 302), (318, 318), 9)


def rock(d):
    fist(d)
    cap(d, (140, 330), (296, 300), 70)                      # thumb wrapped over the fingers


def paper(d):
    rrect(d, 148, 238, 372, 446, 70)
    rrect(d, 196, 424, 324, 500, 28)
    cap(d, (184, 258), (166, 92), 54)                       # index
    cap(d, (238, 252), (242, 62), 56)                       # middle
    cap(d, (292, 258), (310, 82), 54)                       # ring
    cap(d, (344, 284), (372, 146), 48)                      # pinky
    cap(d, (170, 368), (84, 262), 58)                       # thumb


def paper_lines(d):
    for a, b in (((211, 270), (206, 175)), ((265, 268), (275, 160)), ((318, 276), (338, 190))):
        cap(d, a, b, 6)
    cap(d, (196, 380), (256, 344), 7)                       # palm crease


def scissors(d):
    rrect(d, 146, 236, 384, 446, 74)
    rrect(d, 200, 426, 326, 500, 28)
    cap(d, (214, 262), (146, 70), 56)                       # index, out to the left
    cap(d, (272, 258), (338, 68), 56)                       # middle, out to the right
    for x in (318, 364):                                    # ring + pinky curled
        cap(d, (x, 250), (x, 312), 60)
    cap(d, (160, 360), (300, 326), 68)                      # thumb over the curled fingers


def scissors_lines(d):
    cap(d, (341, 252), (341, 316), 6)
    cap(d, (176, 362), (292, 334), 7)
    cap(d, (243, 262), (243, 290), 6)


SIGNS = {"rock": (rock, fist_lines), "paper": (paper, paper_lines), "scissors": (scissors, scissors_lines)}

FINISH = {
    # top colour, bottom colour, inline, outline, crease
    "ink": ((92, 92, 104), (22, 22, 28), (214, 164, 70), (8, 8, 10), (6, 6, 8)),
    "chrome": ((250, 252, 255), (128, 134, 152), (246, 206, 118), (0, 0, 0), (70, 74, 88)),
}


def forge(name, finish):
    body, lines = SIGNS[name]
    mask = Image.new("L", (N, N), 0)
    body(ImageDraw.Draw(mask))
    crease = Image.new("L", (N, N), 0)
    lines(ImageDraw.Draw(crease))

    m = np.asarray(mask, np.float32) / 255
    # emboss: light from the top left over a blurred height of the shape
    h = np.asarray(mask.filter(ImageFilter.GaussianBlur(26 * SS / 4)), np.float32) / 255
    gy, gx = np.gradient(h)
    shade = np.clip(0.78 + (-gx * 0.7 - gy * 0.9) * 60, 0.35, 1.35)
    top, bot, inline, outline, crease_c = (np.array(c, np.float32) for c in FINISH[finish])
    t = np.linspace(0, 1, N, dtype=np.float32)[:, None, None]
    base = top * (1 - t) + bot * t
    col = np.clip(base * shade[..., None], 0, 255)

    # gold inline a little inside the edge, black outline outside it
    inner = np.asarray(mask.filter(ImageFilter.MinFilter(1 + 2 * (5 * SS // 2))), np.float32) / 255
    inner2 = np.asarray(mask.filter(ImageFilter.MinFilter(1 + 2 * (9 * SS // 2))), np.float32) / 255
    ring = np.clip(inner - inner2, 0, 1)
    col = col * (1 - ring[..., None]) + inline * ring[..., None]
    cr = np.asarray(crease.filter(ImageFilter.GaussianBlur(SS)), np.float32)[..., None] / 255 * m[..., None]
    col = col * (1 - cr * 0.85) + crease_c * cr * 0.85
    outer = np.asarray(mask.filter(ImageFilter.MaxFilter(1 + 2 * (9 * SS // 2))), np.float32) / 255
    edge = np.clip(outer - m, 0, 1)[..., None]
    col = col * (1 - edge) + outline * edge
    alpha = np.clip(np.maximum(m, outer), 0, 1) * 255

    img = Image.fromarray(np.dstack([col, alpha]).astype(np.uint8), "RGBA").resize((512, 512), Image.LANCZOS)
    OUT.mkdir(parents=True, exist_ok=True)
    img.save(OUT / f"{name}_{finish}.png")


if __name__ == "__main__":
    for n in SIGNS:
        for f in FINISH:
            forge(n, f)
    print("forged", sorted(p.name for p in OUT.glob("*.png")))
