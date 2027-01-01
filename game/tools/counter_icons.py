"""Draws our own duel mark icons (64 px, black outline like the counter icons, which are Master Duel's Icon_Counter_*) into Godot/assets/counters: python tools/counter_icons.py"""
import os
from PIL import Image, ImageDraw, ImageFilter
N, OUT = 512, os.path.join(os.path.dirname(__file__), '..', 'Godot', 'assets', 'counters')
new = lambda: Image.new('RGBA', (N, N), (0, 0, 0, 0))

def save(im, name, line=15):
    a = im.split()[3].filter(ImageFilter.MaxFilter(line * 2 + 1))
    out = Image.new('RGBA', (N, N), (0, 0, 0, 255)); out.putalpha(a); out.alpha_composite(im)
    out.resize((64, 64), Image.LANCZOS).save(os.path.join(OUT, name + '.png'))

# Gemini: two linked rings
im = new(); d = ImageDraw.Draw(im)
d.ellipse((30, 116, 310, 396), outline=(255, 206, 90, 255), width=58)
d.ellipse((202, 116, 482, 396), outline=(110, 200, 255, 255), width=58)
top = new(); ImageDraw.Draw(top).ellipse((30, 116, 310, 396), outline=(255, 206, 90, 255), width=58); im.alpha_composite(top.crop((256, 116, 330, 256)), (256, 116))
save(im, 'gemini')

# Unaffected by Spells: a shield with a barred Spell-green stone
im = new(); d = ImageDraw.Draw(im)
sh = lambda k: [(256 + x * k, 250 + y * k) for x, y in [(0, -215), (90, -170), (185, -160), (185, 20), (130, 140), (0, 220), (-130, 140), (-185, 20), (-185, -160), (-90, -170)]]
d.polygon(sh(1), fill=(205, 220, 238, 255)); d.polygon(sh(0.8), fill=(44, 66, 104, 255))
d.ellipse((166, 146, 346, 326), fill=(28, 170, 128, 255)); d.line((150, 350, 362, 122), fill=(255, 255, 255, 255), width=44)
save(im, 'ward')
