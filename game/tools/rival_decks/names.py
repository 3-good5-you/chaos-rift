"""Deck names in Spanish, Arabic and Indonesian: names_*.txt ("English|es|ar|id") -> Godot/i18n/{es,ar,id}.json.
Run from game/: python tools/rival_decks/names.py [check]. A deck named exactly as a card needs no line (Lang.cs takes
the card's translated name). Fails on a deck without a translation, a line no deck uses, or letters of a wrong alphabet."""
import glob, json, os, re, sys
G = os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '..'); L = ('es', 'ar', 'id')
load = lambda p: json.load(open(os.path.join(G, p), encoding='utf-8'))
rows, errs = {}, []
for p in sorted(glob.glob(os.path.join(G, 'tools/rival_decks/names_*.txt'))):
    for l in open(p, encoding='utf-8').read().splitlines():
        f = [x.strip() for x in l.split('|')]
        if len(f) != 4 or not all(f): errs.append(f'bad line: {l}'); continue
        if f[0] in rows: errs.append(f'twice: {f[0]}')
        rows[f[0]] = f[1:]
        if re.search(r'[^\u0000-\u024f’¡¿]', f[1] + f[3]): errs.append(f'es/id letters: {l}')
        if re.search(r'[^\u0600-\u06ff\s\d()A-Z!-]', f[2]) : errs.append(f'ar letters: {l}')
decks = {v['name'] for v in load('Engine/rival_deck_names.json').values()}
errs += [f'no deck has this name: {n}' for n in rows if n not in decks]
for i, lang in enumerate(L):
    d = load(f'Godot/i18n/{lang}.json'); cards = {k.upper() for k in load(f'Godot/i18n/names.{lang}.json')}
    for n, t in rows.items(): d[n], d[n.upper()] = t[i], t[i].upper()
    errs += [f'{lang}: no translation: {n}' for n in sorted(decks) if n.upper() not in d and n.upper() not in cards]
    if not errs and 'check' not in sys.argv:
        with open(os.path.join(G, f'Godot/i18n/{lang}.json'), 'w', encoding='utf-8', newline='') as f:
            f.write(json.dumps(d, ensure_ascii=False, indent=2).replace('\n', '\r\n') + '\r\n')
print('\n'.join(errs) or f'{len(rows)} deck names in {len(L)} languages: OK'); sys.exit(bool(errs))
