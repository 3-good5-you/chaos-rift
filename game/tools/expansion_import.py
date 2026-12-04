"""Bring the 3.0 expansion cards (game/tools/expansion_waves.json) into the game, for the card labs.

    python game/tools/expansion_import.py

Writes game/Engine/expansion_cards.json (embedded by Engine.csproj) and copies each HD scan from game/expansion_scans
to Godot/cards/hd/<idx>.jpg (+ a 400px copy in cards/small). idx = 6000 + the card's position in expansion_waves.json,
so it never changes between runs (saves store idx). The cards have no pack bits until 3.0 ships: rewards, the Shop,
the Card List and rival decks never see them; only the labs and the sandbox do. Re-run after the manifest changes.
"""
import json, os, re, shutil
from PIL import Image

ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), '..'))
CARDS = os.path.join(ROOT, 'Godot', 'cards')
waves = json.load(open(os.path.join(ROOT, 'tools', 'expansion_waves.json'), encoding='utf-8'))['waves']

out, missing = [], []
i = 0
for w in waves:
    for c in w['cards']:
        idx = 6000 + i; i += 1
        t = c['ytype']
        if c['kind'] == 'monster':
            frame = 'Fusion' if 'Fusion' in t else 'Ritual' if 'Ritual' in t else 'Normal' if t == 'Normal Monster' else 'Effect'
        else:
            frame = c['race'] or 'Normal'   # YGOPRODeck keeps a Spell/Trap's property in "race"
        out.append({
            'idx': idx, 'konami_id': 1_000_000 + idx, 'name': c['name'], 'passcode': c['passcode'] or 0,
            'kind': c['kind'], 'frame': frame, 'attribute': c['attribute'] or '',
            'race': c['race'] if c['kind'] == 'monster' else '', 'level': c['level'] or 0,
            'atk': c['atk'] or 0, 'def': c['def'] or 0, 'desc': c['desc'], 'archetype': (c['archetypes'] or [''])[0],
            'rulings': [], 'series': [], 'set': w['set'], 'group': c.get('group', ''), 'diff': c.get('diff', ''),
            'day': c.get('day', 0), 'twin': c.get('twin') or '', 'locked': c.get('status') == 'locked',
        })
        src = os.path.join(ROOT, 'expansion_scans', f"{c['passcode']}.jpg" if c['passcode'] else
                           'name-' + re.sub(r'[^a-z0-9]+', '-', c['name'].lower()).strip('-') + '.jpg')
        if not os.path.exists(src): missing.append(c['name']); continue
        hd = os.path.join(CARDS, 'hd', f'{idx}.jpg')
        if not os.path.exists(hd): shutil.copyfile(src, hd)
        small = os.path.join(CARDS, 'small', f'{idx}.jpg')
        if not os.path.exists(small):
            im = Image.open(src).convert('RGB')
            im.resize((400, round(400 * im.height / im.width)), Image.LANCZOS).save(small, quality=90)

json.dump(out, open(os.path.join(ROOT, 'Engine', 'expansion_cards.json'), 'w', encoding='utf-8'), ensure_ascii=False, indent=1)
print(f'{len(out)} cards, {len(missing)} without a scan', missing)
