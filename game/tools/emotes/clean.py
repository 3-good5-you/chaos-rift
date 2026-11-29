import sys, os
import numpy as np, cv2
from PIL import Image, ImageFilter

SRC, OUT = sys.argv[1], sys.argv[2]
NAMES = ["thumbs_up", "cheer", "cry", "happy", "surprised", "smug", "knife", "nervous",
         "confused", "sleep", "shout", "peek", "headpat", "blush", "peace", "pout"]
SIZE, PAD, STROKE = 512, 20, 10   # final canvas, margin, white outline px (at output scale)

rgb = np.asarray(Image.open(SRC).convert("RGB")).astype(np.int16)
r, g, b = rgb[..., 0], rgb[..., 1], rgb[..., 2]
# lavender backdrop: pale and blue-tinted (sticker white border is neutral, art is darker/warmer)
cand = ((b - r) > 7) & (rgb.min(2) > 180)
n, lab = cv2.connectedComponents(cand.astype(np.uint8), connectivity=4)
edge = set(np.unique(np.r_[lab[0], lab[-1], lab[:, 0], lab[:, -1]])) - {0}
bg = np.isin(lab, list(edge))
fg = (~bg).astype(np.uint8) * 255
fg = cv2.morphologyEx(fg, cv2.MORPH_OPEN, np.ones((3, 3), np.uint8))

def cuts(prof, L):  # best gutter (most backdrop) near each quarter line
    return [0] + [int(q * L / 4 - 40 + np.argmax(prof[int(q * L / 4) - 40:int(q * L / 4) + 40])) for q in (1, 2, 3)] + [L]
xs, ys = cuts(bg.mean(0), bg.shape[1]), cuts(bg.mean(1), bg.shape[0])

crops = []
for row in range(4):
    for col in range(4):
        cell = fg[ys[row]:ys[row + 1], xs[col]:xs[col + 1]]
        n, lab, stats, _ = cv2.connectedComponentsWithStats(cell, connectivity=8)
        keep = [i for i in range(1, n) if stats[i, cv2.CC_STAT_AREA] > 40]  # sticker + sparkles/"??"
        m = np.isin(lab, keep).astype(np.uint8) * 255
        yy, xx = np.nonzero(m)
        y0, y1, x0, x1 = yy.min(), yy.max() + 1, xx.min(), xx.max() + 1
        m = m[y0:y1, x0:x1]
        # fill interior holes so only the outer silhouette defines alpha
        ff = np.pad(m, 1); cv2.floodFill(ff, None, (0, 0), 128)
        m = np.where(ff[1:-1, 1:-1] == 128, 0, 255).astype(np.uint8)
        art = rgb[ys[row] + y0:ys[row] + y1, xs[col] + x0:xs[col] + x1].astype(np.uint8)
        crops.append((art, m))

# one global scale so every face ends up the same size
inner = SIZE - 2 * (PAD + STROKE)
scale = inner / max(max(m.shape) for _, m in crops)
os.makedirs(OUT, exist_ok=True)
tiles = []
for k, (art, m) in enumerate(crops):
    h, w = m.shape
    W, H = round(w * scale), round(h * scale)
    big = Image.fromarray(art).resize((W, H), Image.LANCZOS).filter(
        ImageFilter.UnsharpMask(radius=2, percent=60, threshold=2))
    mb = cv2.resize(m, (W, H), interpolation=cv2.INTER_CUBIC)
    mb = cv2.GaussianBlur(mb, (0, 0), 1.2)
    mb = np.clip((mb.astype(np.float32) - 128) * 3 + 128, 0, 255).astype(np.uint8)  # crisp AA edge
    # erode a touch so the old fringe (lavender halo) never shows, then new uniform white stroke
    art_a = cv2.erode(mb, np.ones((3, 3), np.uint8))
    canvas = Image.new("RGBA", (SIZE, SIZE), (0, 0, 0, 0))
    ox, oy = (SIZE - W) // 2, (SIZE - H) // 2
    full = np.zeros((SIZE, SIZE), np.uint8); full[oy:oy + H, ox:ox + W] = mb
    k_ = cv2.getStructuringElement(cv2.MORPH_ELLIPSE, (2 * STROKE + 1,) * 2)
    stroke = cv2.GaussianBlur(cv2.dilate(full, k_), (0, 0), 0.8)
    # soft drop shadow for readability on any background
    shadow = cv2.GaussianBlur(np.roll(stroke, 4, axis=0), (0, 0), 5)
    canvas.paste(Image.new("RGBA", (SIZE, SIZE), (20, 10, 40, 255)), (0, 0),
                 Image.fromarray((shadow * 0.45).astype(np.uint8)))
    canvas.paste(Image.new("RGBA", (SIZE, SIZE), (255, 255, 255, 255)), (0, 0), Image.fromarray(stroke))
    rgba = big.convert("RGBA"); rgba.putalpha(Image.fromarray(art_a))
    canvas.alpha_composite(rgba, (ox, oy))
    path = os.path.join(OUT, f"yami_{k + 1:02d}_{NAMES[k]}.png")
    canvas.save(path, optimize=True)
    tiles.append(canvas)

# review sheet on dark + light halves
sheet = Image.new("RGBA", (SIZE * 4, SIZE * 4), (24, 18, 36, 255))
for k, t in enumerate(tiles):
    x, y = (k % 4) * SIZE, (k // 4) * SIZE
    if (k % 4 + k // 4) % 2: sheet.paste((210, 205, 220, 255), (x, y, x + SIZE, y + SIZE))
    sheet.alpha_composite(t, (x, y))
sheet.convert("RGB").resize((1024, 1024), Image.LANCZOS).save(os.path.join(sys.argv[3], "sheet.png"))
print("ok", scale)
