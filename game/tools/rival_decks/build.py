"""Builds the 3.0 rival decks: every tools/rival_decks/*.txt -> Engine/remastered_decks.json + Engine/rival_deck_names.json.

    python tools/rival_decks/build.py          check, then write both files
    python tools/rival_decks/build.py check    check only

The .txt files are the source of every deck marked "exp" in the JSON (hand-written decks from before 3.0 are left alone).
A deck:

    # mai 5 | Harpies' Hunting Ground | Harpie Lady 1 | what the deck does
    3 Harpie Lady 1; 2 Harpie Queen; -Dark Hole; ...
    F 1 Some Fusion
    C 43                        (optional: a main deck of 43 cards, 40-60; default 40)
    S 2 Dust Tornado            (optional: a side deck is picked by level)

`# rival level | name | cover card | idea`. Cards are "copies name", ";" between them. The main deck is filled up to 40
from the level's staples in order (PACK); "-Name" keeps one out. Moving a deck to another level = its number here. The
first deck of a level is x_lvN when that level had none, then x_b_lvN, x_c_lvN.
"""
import collections, difflib, glob, json, os, re, sys

HERE = os.path.dirname(os.path.abspath(__file__)); GAME = os.path.dirname(os.path.dirname(HERE)); ENG = GAME + '/Engine/'
load = lambda p: json.load(open(p, encoding='utf-8'))

EASY = "1 Monster Reborn; 2 Trap Hole; 2 Fissure; 2 Reinforcements; 1 Waboku; 1 Castle Walls; 1 Kunai with Chain; 1 Swords of Revealing Light; 1 Acid Trap Hole; 1 Dian Keto the Cure Master; 1 Hinotama; 1 Two-Pronged Attack; 1 Ookazi"
NORMAL = "1 Pot of Greed; 1 Monster Reborn; 1 Mystical Space Typhoon; 2 Trap Hole; 1 Call Of The Haunted; 1 Magic Cylinder; 1 Dark Hole; 1 Swords of Revealing Light; 1 Waboku; 1 Bottomless Trap Hole; 1 Smashing Ground; 1 Reinforcements; 1 Dust Tornado; 1 Fissure; 1 Negate Attack; 1 Spellbinding Circle; 1 Shrink; 1 Magic Jammer"
HARD = "1 Pot of Greed; 1 Graceful Charity; 1 Monster Reborn; 1 Mystical Space Typhoon; 1 Mirror Force; 1 Torrential Tribute; 1 Call Of The Haunted; 1 Magic Cylinder; 1 Bottomless Trap Hole; 1 Smashing Ground; 1 Premature Burial; 1 Sakuretsu Armor; 1 Swords of Revealing Light; 1 Nobleman of Crossout; 1 Dust Tornado; 1 Dark Hole; 1 Trap Hole; 1 Waboku; 1 Dimensional Prison; 1 Shrink"
EXPERT = "1 Pot of Greed; 1 Graceful Charity; 1 Monster Reborn; 1 Mystical Space Typhoon; 1 Heavy Storm; 1 Snatch Steal; 1 Mirror Force; 1 Torrential Tribute; 1 Premature Burial; 1 Ring of Destruction; 1 Call Of The Haunted; 1 Magic Cylinder; 1 Smashing Ground; 1 Bottomless Trap Hole; 1 Solemn Judgment; 1 Sakuretsu Armor; 1 Lightning Vortex; 1 Nobleman of Crossout; 1 Swords of Revealing Light; 1 Dust Tornado; 1 Trap Hole; 1 Dimensional Prison; 1 Dark Hole"
PACK = {1: EASY, 2: EASY, 3: NORMAL, 4: NORMAL, 5: HARD, 6: EXPERT, 7: EXPERT}
SIDE = {**{l: "1 Trap Hole; 1 Kuriboh; 1 Waboku" for l in range(1, 5)},
        **{l: "2 Dust Tornado; 1 Royal Decree; 1 Nobleman of Crossout; 1 Magic Jammer; 1 Trap Hole; 1 Kuriboh; 1 Fissure" for l in (5, 6, 7)}}
TIER = {1: 'EASY', 2: 'EASY', 3: 'NORMAL', 4: 'NORMAL', 5: 'HARD', 6: 'EXPERT', 7: 'EXPERT'}

cards = {}
for f in (GAME + '/../remake/data/cards.json', ENG + 'pool_cards.json', ENG + 'expansion_cards.json'):
    for c in load(f):
        if c.get('name'): cards.setdefault(c['name'].lower(), c)
frame = lambda c: (c.get('frame') or c.get('subtype') or '')

# copy limits as the engine has them: Joey's table by Konami id, then Data.cs ExpansionLimits; forbidden counts as 1
raw = {l['id']: max(1, l['max']) for l in load(GAME + '/../remake/data/rule_tables.json')['joey']['limits']}
modern = dict((n.lower(), max(1, int(m))) for n, m in re.findall(r'\("([^"]+)", (\d)\)', open(ENG + 'Data.cs', encoding='utf-8').read().split('ExpansionLimits =')[1].split('};')[0]))
limit = lambda c: modern.get(c['name'].lower(), raw.get(c['konami_id'], 3)) if c['idx'] >= 2000 else raw.get(c['konami_id'], 3)


def parse(text, where, errs):
    out, skip = collections.OrderedDict(), set()
    for part in filter(None, (p.strip() for p in text.split(';'))):
        m = re.match(r'(-|\d+ )\s*(.+)$', part)
        c = cards.get(m[2].strip().lower()) if m else None
        if not c:
            near = difflib.get_close_matches((m[2] if m else part).lower(), cards, 3, 0.6)
            errs.append(f"{where}: no card '{part}' (near: {', '.join(cards[n]['name'] for n in near)})"); continue
        if m[1] == '-': skip.add(c['name'])
        else: out[c['name']] = out.get(c['name'], 0) + int(m[1])
    return out, skip


# Partners (user 2026-12-31: a Yugi deck with Skilled Magicians and no magician to call "makes no sense"). A card whose text names other
# cards needs one of them in the deck, or three of the family it names, unless it stands on its own (ALONE) or plays on another one's name (ALSO).
ALONE = {n.lower() for n in """Opticlops; Nova Summoner; Dekoichi the Battlechanted Locomotive; Mystic Swordsman LV2; Dark Balter the Terrible; Ryu Senshi; Elemental HERO Neos Alius; Insect Queen;
Elemental HERO Stratos; Kaitoptera; Temple of the Kings; Statue of the Wicked; Warrior of Atlantis; Volcanic Rocket; Macro Cosmos; Hecatrice; Renge, Gatekeeper of Dark World; Eternal Dread; Last Resort; Crystal Beast Cobalt Eagle;
Familiar-Possessed - Eria; Familiar-Possessed - Wynn; Familiar-Possessed - Hiita; Familiar-Possessed - Aussa; Mystic Swordsman LV4; Relinquished; Pitch-Dark Dragon; Goblin Calligrapher; Backs to the Wall; Penguin Sword; Alien Warrior; Jam Breeding Machine; Elemental HERO Rampart Blaster;
Yubel; Raviel, Lord of Phantasms; Dark Deal; Hyena; Elemental HERO Captain Gold; Chimeratech Fortress Dragon; Flame Cerebrus; Dark Sanctuary; Pumpking the King of Ghosts; Dragon Piper; Flame Manipulator; Attack Reflector Unit; Second Goblin; Metal Armored Bug; Cranium Fish; Zeradias, Herald of Heaven;
Volcanic Eruption; Amazoness Archers; Rampart Blaster; Archfiend Soldier; Maiden of the Aqua; Ambush Fangs; Toon Kingdom; Destiny HERO - Double Dude; Rainbow Dark Dragon; Fossil Fusion; Legend of Heart; Arsenal Summoner""".replace(chr(10), ' ').split(';') for n in [n.strip()]}
ALSO = {'umi': ['a legendary ocean'], 'harpie lady': ['harpie lady 1', 'harpie lady 2', 'harpie lady 3', 'cyber harpie', 'harpie queen'], 'toon world': ['toon kingdom'], 'polymerization': ['fusion gate', 'future fusion', 'power bond', 'fusion sage'],
        'blaze accelerator': ['tri-blaze accelerator'], 'necrovalley': [], 'elemental hero neos': ['elemental hero neos alius']}


def partners(name, deck):
    """What `name` misses in `deck` (names -> copies), or None."""
    c = cards[name.lower()]; low = {n.lower() for n in deck}
    if name.lower() in ALONE: return None
    refs = [r for r in dict.fromkeys(re.findall(r'"([^"]+)"', c.get('desc') or '')) if r.lower() != name.lower() and 'token' not in r.lower()]
    real = [r for r in refs if r.lower() in cards]; family = [r for r in refs if r.lower() not in cards]
    if any(r.lower() in low or low & set(ALSO.get(r.lower(), ())) for r in real): return None
    kin = lambda r: sum(k for n, k in deck.items() if r.lower() in n.lower() and (n != name or k > 1))
    if any(kin(r.rstrip('s')) >= 3 for r in family): return None
    return real + family or None


def build(errs, notes):
    decks = []
    for path in sorted(glob.glob(HERE + '/0*.txt')):
        cur = None
        for n, line in enumerate(open(path, encoding='utf-8'), 1):
            line = line.strip()
            if not line or line.startswith('//'): continue
            if line.startswith('#'):
                h = [x.strip() for x in line[1:].split('|')]; rival, level = h[0].split()
                cur = dict(rival=rival, level=int(level), name=h[1], cover=h[2], idea=h[3], main='', F='', S='', at=f"{os.path.basename(path)}:{n} {h[0]}"); decks.append(cur)
            elif line[:2] in ('F ', 'S '): cur[line[0]] += ';' + line[2:]
            elif line[:2] == 'C ': cur['size'] = int(line[2:])   # more than 40 cards: a plan with many parts keeps its staples too
            else: cur['main'] += ';' + line
    for d in decks:
        w = d['at']
        main, skip = parse(d['main'], w, errs); fus, _ = parse(d['F'], w, errs)
        L = lambda name: limit(cards[name.lower()])
        side, _ = parse(d['S'], w, errs)
        have = lambda n: main.get(n, 0) + fus.get(n, 0) + side.get(n, 0)
        pack, _ = parse(PACK[d['level']], w, errs)
        for n, k in pack.items():
            if n in skip: continue
            for _ in range(k):
                if sum(main.values()) < d.get('size', 40) and main.get(n, 0) < k and have(n) < L(n): main[n] = main.get(n, 0) + 1
        if not side:
            for n, k in parse(SIDE[d['level']], w, errs)[0].items():
                for _ in range(k):
                    if have(n) < L(n): side[n] = side.get(n, 0) + 1
        total = sum(main.values())
        if not 40 <= total <= 60 or total != max(40, d.get('size', 40)) and total <= 40: errs.append(f"{w}: {total} cards in the main deck")
        for n in {*main, *fus, *side}:
            if have(n) > L(n): errs.append(f"{w}: {have(n)} {n}, limit {L(n)}")
        for n in main:
            if 'Fusion' in frame(cards[n.lower()]): errs.append(f"{w}: {n} is a Fusion")
        for n in fus:
            if 'Fusion' not in frame(cards[n.lower()]): errs.append(f"{w}: {n} is not a Fusion")
        cv = cards.get(d['cover'].lower())
        if not cv or cv['name'] not in {**main, **fus}: errs.append(f"{w}: cover {d['cover']} is not in the deck")
        else: d['cover'] = cv['name']
        # dead cards: a monster that needs a named card the deck lacks
        for n in {**main, **fus}:
            c = cards[n.lower()]; desc = c.get('desc') or ''
            if c['kind'] == 'monster' and (re.search(r'(only|must) be .{0,20}Summoned', desc) or 'Fusion' in frame(c) or 'Ritual' in frame(c)):
                first = desc.split('\n')[0] if 'Fusion' in frame(c) else desc
                miss = [q for q in dict.fromkeys(re.findall(r'"([^"]+)"', first)) if q.lower() in cards and q != n and cards[q.lower()]['name'] not in {**main, **fus}]
                if miss: notes.append(f"{w}: {n} names {', '.join(miss)}: not in the deck")
        for n in {**main, **fus}:
            if (miss := partners(n, {**main, **fus})): errs.append(f"{w}: {n} has no partner in the deck ({', '.join(miss[:5])})")
        d.update(main=main, fusion=fus, side=side)
    return decks


def alike(J, errs):
    """Every new deck needs a plan of its own (user, 2026-12-23): its theme = the cards that are not staples (played by 10+
    rivals) plus its Fusions; 12 or more of them, and less than 70% shared with any other deck of the same rival (half until 2026-12-31:
    keeping apart what belongs together filled the decks with cards that had no use there; the user prefers fewer, good decks)."""
    decks = {k: v for k, v in J.items() if re.search(r'/x_.*lv\d$', k)}
    users = collections.defaultdict(set)
    for k, v in decks.items():
        for n in v['main']: users[n].add(k.split('/')[0])
    theme = {k: collections.Counter({n: c for n, c in v['main'].items() if len(users[n]) < 10}) + collections.Counter(v.get('fusion') or {}) for k, v in decks.items()}
    size = {k: sum(t.values()) for k, t in theme.items()}
    for k, v in decks.items():
        if 'exp' not in v: continue
        if size[k] < 12: errs.append(f"{k}: only {size[k]} cards of its own theme")
        for o in decks:
            if o == k or o.split('/')[0] != k.split('/')[0] or ('exp' in decks[o] and o < k): continue
            same = sum((theme[k] & theme[o]).values()) / ((size[k] + size[o]) / 2 or 1)
            if same >= .7: errs.append(f"{k} and {o}: {same:.0%} the same theme cards ({', '.join(theme[k] & theme[o])})")


def main():
    errs, notes = [], []
    decks = build(errs, notes)
    J, N = load(ENG + 'remastered_decks.json'), load(ENG + 'rival_deck_names.json')
    J = {k: v for k, v in J.items() if k == '_note' or 'exp' not in v}; N = {k: v for k, v in N.items() if k in J}
    for d in decks:
        key = next((k for k in (f"{d['rival']}/x_{a}lv{d['level']}" for a in ('', 'b_', 'c_', 'd_')) if k not in J), None)
        if key is None: errs.append(f"{d['at']}: more than four decks at this level"); continue
        J[key] = dict(exp=1, idea=f"{TIER[d['level']]} - {d['idea']}", main=d['main'], fusion=d['fusion'], side=d['side'])
        N[key] = dict(name=d['name'], cover=d['cover'])
    for n, k in collections.Counter(v['name'].upper() for v in N.values()).items():
        if k > 1: errs.append(f"deck name used {k} times: {n}")
    alike(J, errs)
    # the RIVAL DECKS screen lists a rival's decks in file order: weakest first
    order = list(dict.fromkeys(k.split('/')[0] for k in N))
    level = lambda k: 1.5 if k.endswith('exodia_gy') else 2.5 if k.endswith('exodia_insta') else int(k[-1]) if re.search(r'lv\d$', k) else 9
    N = {k: N[k] for k in sorted(N, key=lambda k: (order.index(k.split('/')[0]), level(k), 'lv' in k.split('_')[1] and ' ' or k))}
    for n in notes: print('NOTE', n)
    for e in errs: print('ERROR', e)
    per = collections.defaultdict(collections.Counter)
    for k in J:
        if re.search(r'/x_.*lv\d$', k): per[k.split('/')[0]][int(k[-1])] += 1
    print(f"{len(decks)} new decks;", '  '.join(f"{r} {''.join(str(c[l]) for l in range(1, 8))}" for r, c in per.items()))
    if errs: sys.exit(1)
    if 'check' in sys.argv: return
    json.dump(J, open(ENG + 'remastered_decks.json', 'w', encoding='utf-8', newline='\n'), ensure_ascii=False, indent=2)
    json.dump(N, open(ENG + 'rival_deck_names.json', 'w', encoding='utf-8', newline='\n'), ensure_ascii=False, indent=1)


if __name__ == '__main__': main()
