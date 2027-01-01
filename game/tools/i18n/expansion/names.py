"""3.0 card names: names{1,2}.<lang>.txt (10 per line, expansion_cards.json order) -> names.<lang>.json, checked."""
import json, collections, re, os
os.chdir(os.path.dirname(os.path.abspath(__file__)))
FIX = {'es': {'Trade-In': 'Canje', 'Goblin Thief': 'Duende Hurtador', 'Ante': 'Puja', 'Destruction Ring': 'Aro de Destrucción', 'Magical Explosion': 'Estallido Mágico'},
       'id': {'Destruction Ring': 'Gelang Penghancur', 'Apprentice Magician': 'Penyihir Magang', 'Armor Break': 'Patahkan Zirah', 'Magical Explosion': 'Letusan Sihir'},
       'ar': {'The Dark Creator': 'خالق الظلام', 'Magical Explosion': 'التفجير السحري'}}
# the released names' and quoted/translations.py's words for an archetype
WORDS = {'id': [('Dunia Gelap', 'Dunia Kegelapan'), ('Batteryman', 'Manusia Baterai'), ('Binatang Hantu', 'Binatang Fantom'), ('Ksatria', 'Kesatria')],
         'es': [('Paladín Luminosa', 'Paladín Luminoso')],
         'ar': [('جاين، فارسة أقسمت', 'جاين، فارس أقسم')]}
ex = [c['name'] for c in json.load(open('../../../Engine/expansion_cards.json', encoding='utf8'))]
for l in 'es', 'id', 'ar':
    out = []
    for i, x in enumerate((open(f'names1.{l}.txt', encoding='utf8').read().strip() + '\n' + open(f'names2.{l}.txt', encoding='utf8').read().strip()).split('\n')):
        k, v = x.split(': ', 1); v = v.split(' | '); assert int(k) == i and len(v) == (10 if i < 103 else 1), (l, k); out += v
    assert len(out) == len(ex)
    d = dict(zip(ex, map(str.strip, out))); d.update(FIX[l])
    for a, b in WORDS.get(l, []): d = {k: v.replace(a, b) for k, v in d.items()}
    old = json.load(open(f'../../../Godot/i18n/names.{l}.json', encoding='utf8')); old = {a: b for a, b in old.items() if a not in d}
    n = collections.Counter(list(old.values()) + list(d.values())); assert not [b for b in d.values() if n[b] > 1], [b for b in d.values() if n[b] > 1]
    json.dump(d, open(f'names.{l}.json', 'w', encoding='utf8'), ensure_ascii=False, indent=0); print(l, len(d))
