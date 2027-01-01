"""Adds the 3.0 (expansion) names, card texts and duel prompts to Godot/i18n/{names,cards,duel}.<lang>.json; entries that are
already there and are not 3.0 ones stay as they are. Run LAST: merge_cards / merge_names / merge_prompts rebuild those files without 3.0.
  python -X utf8 merge.py          write     |     python -X utf8 merge.py check     only report what is left in English"""
import json, os, re, sys
H = os.path.dirname(os.path.abspath(__file__)); os.chdir(H)
sys.path[:0] = [H, os.path.join(H, '..', 'quoted')]
import texts                                    # noqa: E402
import translations                             # noqa: E402
T, ID = translations.T, getattr(translations, 'ID', {})
DEST = '../../../Godot/i18n/'
LANGS = ('es', 'ar', 'id')
HAVE = [l for l in LANGS if os.path.exists(DEST + f'names.{l}.json')]

# phrases new in 3.0: English -> (es, ar, id)
X = {
    "Gladiator Beast": ("Bestia Gladiador", "وحش المصارع", "Binatang Gladiator"), "Six Samurai": ("Seis Samuráis", "الساموراي الستة", "Enam Samurai"),
    "Lightsworn": ("Luminoso", "أقسم للنور", "Lightsworn"), "Alien": ("Alienígena", "الفضائي", "Alien"), "Ninja": ("Ninja", "النينجا", "Ninja"),
    "Bamboo Sword": ("Espada de Bambú", "سيف الخيزران", "Pedang Bambu"), "Frog": ("Rana", "الضفدع", "Katak"), "Gadget": ("Artilugio", "الأداة", "Gawai"),
    "Skyblaster": ("Skyblaster", "سكاي بلاستر", "Skyblaster"), "sphinx": ("esfinge", "سفنكس", "sphinx"),
    "Allure Queen": ("Reina Encantadora", "الملكة الفاتنة", "Ratu Pemikat"), "Horus the Black Flame Dragon": ("Horus el Dragón de la Llama Negra", "حورس تنين اللهب الأسود", "Horus Naga Api Hitam"),
    "Skull Knight #2": None, "Cu Chulainn the Awakened": None, "Frog the Jam": None,   # filled from names.json below
    "Poisonous Snake Token": ("Ficha Serpiente Venenosa", "رمز الأفعى السامة", "Token Ular Berbisa"), "Mirage Token": ("Ficha Espejismo", "رمز السراب", "Token Fatamorgana"),
    "Wicked Plant Token": ("Ficha Planta Malvada", "رمز النبتة الشريرة", "Token Tanaman Keji"), "Option Token": ("Ficha Opción", "رمز الخيار", "Token Opsi"),
    "Skyblaster Tokens": ("Fichas Skyblaster", "رموز سكاي بلاستر", "Token Skyblaster"), "Grinder Tokens": ("Fichas Trituradora", "رموز الطاحنة", "Token Penggiling"),
    "Doomsday Tokens": ("Fichas Fin del Mundo", "رموز يوم القيامة", "Token Kiamat"), "Metabo Tokens": ("Fichas Metabo", "رموز ميتابو", "Token Metabo"),
    "Thunder Option Token": ("Ficha Opción de Trueno", "رمز خيار الرعد", "Token Opsi Petir"),
    "Emblem of the Awakening": None, "Harpie": (None, None, "Harpie"), "roid": (None, None, "roid"),
}
ALIAS = {"Skull Knight #2": "Skull Knight 2", "Cu Chulainn the Awakened": "Cú Chulainn the Awakened", "Frog the Jam": "Frog The Jam"}

def arabic(s):   # the raw files keep ATK / DEF / LP; released Arabic texts write them out
    s = re.sub(r'(?<![\d.,])([1-9]\d*) LP(?![A-Za-z])', r'\1 من نقاط الحياة', s)
    for a, b in ((r'(ال)?ATK و ?DEF الأصليتين', 'الهجوم والدفاع الأصليين'), (r'ATK الأصلية', 'الهجوم الأصلي'), (r'DEF الأصلية', 'الدفاع الأصلي'),
                 (r'تصبح (?=ATK|DEF|الهجوم|الدفاع)', 'يصبح '), (r'تكون (?=ATK|DEF)', 'يكون '), (r'كانت (?=ATK|DEF)', 'كان '), (r'تُخفَّض (?=ATK)', 'يُخفَّض '),
                 (r'تزيد (?=الهجوم)', 'يزيد '), (r'(البطاقة|المهاجَم|تكسب|يكسب) ATK و ?DEF تساوي ', r'\1 هجومًا ودفاعًا يساويان '), (r'(البطاقة|المهاجَم|تكسب|يكسب) ATK تساوي ', r'\1 هجومًا يساوي '),
                 (r'(البطاقة) ATK/DEF تساوي ', r'\1 هجومًا/دفاعًا يساوي '), (r'(البطاقة) ATK و ?DEF بمقدار', r'\1 هجومًا ودفاعًا بمقدار'),
                 (r'تساوي (?=ATK الخاصة|ATK و ?DEF هذه|الدفاع الأصلي ل)', 'يساوي '), (r'ATK و ?DEF الخاصة به(ا?)', r'هجومه\1 ودفاعه\1'),
                 (r'ATK الخاصة به(ا?)', r'هجومه\1'), (r'DEF الخاصة به(ا?)', r'دفاعه\1'), (r'ATK مقدارها', 'هجومًا مقداره'),
                 (r'ATK و ?DEF', 'هجوم ودفاع'), (r'ATK', 'هجوم'), (r'DEF', 'دفاع'), (r'LP الخاصة ب(ك|خصمك|ه)', r'نقاط حيات\1'), (r'LP', 'نقاط الحياة'), (r'(?<= )و (?=هجوم|دفاع)', 'و')):
        s = re.sub(a, b, s)
    return s.replace('نقاط حياتخصمك', 'نقاط حياة خصمك')

# prompts call a card by its short name; Arabic writes it in Arabic letters
SHORT = {'Dark Balter': 'بالتر المظلم', 'Vennominaga': 'فينوميناغا', 'Ruin': 'روين', 'Raiza': 'رايزا', 'Caius': 'كايوس', 'Brron': 'برون', 'Theinen': 'ثينين',
         'Diabolos': 'ديابولوس', 'Kuraz': 'كوراز', 'Kahkki': 'كاكي', 'Gren': 'غرين', 'Meltiel': 'ميلتيل', 'Darius': 'داريوس', 'Gyzarus': 'غيزاروس', 'Celestia': 'سيليستيا', 'Ryko': 'رايكو'}

def outside(s, f):   # f on everything but "quoted" parts
    p = re.split(r'("[^"]*")', s); p[::2] = map(f, p[::2]); return ''.join(p)

def build(lang):
    n = LANGS.index(lang)
    J = lambda f: json.load(open(f, encoding='utf8'))
    names = J(DEST + f'names.{lang}.json'); names.update(J(f'names.{lang}.json'))
    ph = {k: v for k, v in (ID if lang == 'id' else {k: v and v[n] for k, v in T.items()}).items() if v}
    ph.update({k: v[n] for k, v in X.items() if v and v[n]})
    ph.update({a: names[b] for a, b in ALIAS.items() if b in names})
    def one(q):
        for k in (q, q[:-1] if q.endswith('s') else q, q[:-2] if q.endswith(('es', "'s")) else q):
            if k in names: return names[k]
        return ph.get(q)
    left = set()
    def quoted(m):
        q = m[1]; t = one(q)
        if t is None and re.search('[A-Za-z]{2}', q) and q in EN_Q: left.add(q)
        return f'"{t or q}"'
    swap = lambda s: re.sub(r'"([^"]*)"', quoted, s)
    word = {'Emblem of the Awakening': names['Emblem of the Awakening']}
    if lang == 'id': word['Toon'] = 'Kartun'
    if lang == 'ar': word['Toon'] = 'تون'
    word['Archfiend'] = ph['Archfiend']
    word.update({k: names[k] for k in names if k.startswith('Batteryman ') or k in ('Green Gadget', 'Red Gadget', 'Yellow Gadget')})   # cards named without quotes
    if lang == 'ar': word.update({'Dekoichi': 'ديكوإيتشي', 'Inpachi': 'إنباتشي', 'Alphard': 'الفرد'})
    def plain(s):
        if lang == 'ar': s = arabic(s)
        return re.sub(r'(?<![A-Za-z])(' + '|'.join(map(re.escape, sorted(word, key=len, reverse=True))) + r')(?![A-Za-z])', lambda m: word[m[1]], s)
    raw = texts.load(lang); at = {t: i for i, t in enumerate(texts.en)}
    cards = {str(c['idx']): swap(outside(raw[at[c['desc']]], plain)) for c in EX}
    tr = dict((int(k), v) for k, v in (l.split('|', 1) for l in open(f'prompts.{lang}.txt', encoding='utf8').read().split('\n') if '|' in l))
    longest = sorted((k for k in names if len(k) > 2 and k != names[k]), key=len, reverse=True)
    bare = re.compile(r'(?<![\w-])(' + '|'.join(map(re.escape, longest)) + r')(?![\w-])')
    duel = {}
    for i, e in enumerate(J('prompts.en.json')):
        v = tr[i].strip().replace('\\n', '\n')
        if not v: continue
        assert sorted(re.findall(r'\{\d+\}', e)) == sorted(re.findall(r'\{\d+\}', v)), (lang, e)
        duel[e] = bare.sub(lambda m: names[m[1]], outside(v, arabic) if lang == 'ar' else v)
        if lang == 'ar': duel[e] = re.sub(r'(?<![A-Za-z])(' + '|'.join(SHORT) + r')(?![A-Za-z])', lambda m: SHORT[m[1]], duel[e])
    return names, cards, duel, left

def put(f, new, over):
    b = open(f, 'rb').read(); d = json.loads(b.decode('utf8')); old = dict(d)
    for k, v in new.items():
        if over or k not in d: d[k] = v
    assert all(d[k] == v for k, v in old.items() if k not in new or not over)
    s = json.dumps(d, ensure_ascii=False, indent=0) + ('\n' if b.endswith(b'\n') else '')
    open(f, 'wb').write((s.replace('\n', '\r\n') if b'\r\n' in b else s).encode('utf8')); return len(d) - len(old)

EX = json.load(open('../../../Engine/expansion_cards.json', encoding='utf8'))
EN_Q = {q for t in texts.en for q in re.findall(r'"([^"]*)"', t)}
if __name__ == '__main__':
    for lang in HAVE:
        names, cards, duel, left = build(lang)
        latin = {i for i, v in cards.items() if lang == 'ar' and re.search('[A-Za-z]{3}', re.sub('"[^"]*"', '', v))}
        print(lang, 'names', len(names), 'texts', len(cards), 'prompts', len(duel), '| still English:', sorted(left), sorted(latin)[:20])
        if 'check' not in sys.argv:
            print('  added', put(DEST + f'names.{lang}.json', names, True), put(DEST + f'cards.{lang}.json', cards, True), put(DEST + f'duel.{lang}.json', duel, False))
