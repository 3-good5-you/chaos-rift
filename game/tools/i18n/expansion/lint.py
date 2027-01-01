"""3.0 card texts: a rules word in the English must have its counterpart in the translation (dropped or swapped clauses). python -X utf8 lint.py"""
import re, texts, unicodedata
R = [  # English pattern | es | id | ar
 (r'\bbanish|remove[sd]? from play|removing from play', r'desti?err', r'ingkirkan', r'نف[يى]|بنفي|المنفي|يُزال|تُنفى|ينفي|نُفي|اللعب'),
 (r'\bnegat', r'nieg|neg[au]', r'atalkan|membatalkan', r'بطل|بطال'), (r'\btribut', r'sacrif', r'[tn]umbal', r'ضح|تضحي'),
 (r'\bdestroy', r'destru', r'hancur', r'دمر|تدمير|دُم'), (r'\bdiscard', r'descart', r'buang', r'تخلص|تخلّص'),
 (r'\brandom', r'azar', r'acak', r'عشوائي'), (r'\bpiercing', r'penetraci', r'tembus', r'خارق'), (r'\bshuffl', r'baraj', r'kocok|ngocok', r'خلط'),
 (r'\bspecial summon', r'modo especial|especial', r'khusus', r'خاص'), (r'\bcannot|can only|can\'t', r'no |ningún|solo|ni ', r'tidak|hanya', r'لا |ألا|إلا|فقط'),
 (r'\bhand\b', r'mano', r'tangan', r'يد'), (r'\bdeck\b', r'deck', r'dek', r'مجموع'), (r'graveyard|\bGYs?\b', r'cementerio', r'kuburan', r'مقبر|المقابر'),
 (r'\bfield\b', r'campo', r'arena', r'ميدان'), (r'defense position', r'posición de defensa|posición', r'posisi', r'الدفاع|وضع'), (r'attack position', r'posición', r'posisi', r'وضع'),
 (r'\bcontrol of|swap control', r'control', r'kendali', r'سيطر|السيطرة|استول'), (r'your opponent', r'adversario|le ', r'lawan', r'خصم'), (r'\bhalf|halve', r'mitad', r'setengah|separuh|paruh', r'نصف'),
 (r'\bdouble', r'doble|dobl|duplic', r'dua kali|ganda|gandakan|kali|lipat', r'ضعف|ضاعف|مزدوج|مضاعف'), (r'once per turn', r'una vez por turno|una vez cada turno', r'sekali per giliran|sekali dalam', r'مرة واحدة في كل دور'),
 (r'\bcounters?\b(?! trap)', r'contador', r'penanda', r'عداد'), (r'\bcounter trap', r'contratrampa', r'jebakan balasan', r'فخ مضاد|فخاخ مضادة|الفخ المضاد'),
 (r'end phase', r'fase final|fases finales', r'fase akhir', r'مرحل[ةت] (ال)?نهاية|مراحل النهاية'), (r'standby phase', r'fases? de espera', r'fase siaga', r'(ال)?استعداد'), (r'battle phase', r'fases? de batalla', r'fase tempur', r'مرحل[ةت] (ال)?معركة'),
 (r'main phase', r'fases? principal', r'fase utama', r'المرحلة الرئيسية|الرئيسية'), (r'draw phase', r'fases? de robo', r'fase ambil', r'سحب'), (r'\bface-down', r'boca abajo', r'tertutup', r'مقلوب|وجهها لأسفل'), (r'\bface-up', r'boca arriba', r'terbuka', r'مكشوف'),
 (r'\bsecond|\bnext', r'próxim|segund|siguiente', r'berikut|kedua', r'التالي|الثاني|ثاني|تالي|القادم'),
]
A = {'DARK': ('OSCURIDAD', 'KEGELAPAN', 'ظلام'), 'LIGHT': ('LUZ', 'CAHAYA', 'نور'), 'EARTH': ('TIERRA', 'BUMI', 'أرض'), 'WATER': ('AGUA', r'\bAIR\b', 'ماء'), 'FIRE': ('FUEGO', r'\bAPI\b', 'نار'), 'WIND': ('VIENTO', 'ANGIN', 'رياح'),
     'Warrior': ('Guerrero', 'Prajurit', 'محارب'), 'Spellcaster': ('Lanzador', 'Penyihir', 'ساحر|سحرة'), 'Zombie': ('Zombi', 'Zombi', 'زومبي'), 'Fiend': ('Demonio', 'Iblis', 'شيطان|شياطين'), 'Fairy': ('Hada', 'Peri', 'جنية|جنيات'),
     'Dragon': ('Dragón|Dragon', 'Naga', 'تنين|تنانين'), 'Machine': ('Máquina', 'Mesin', 'آل'), 'Rock': ('Roca', 'Batu', 'صخر'), 'Reptile': ('Reptil', 'Reptil', 'زاحف|زواحف'), 'Fish': ('Pez|Peces', 'Ikan', 'سمك|أسماك'), 'Insect': ('Insecto', 'Serangga', 'حشر'),
     'Thunder': ('Trueno', 'Petir', 'رعد'), 'Plant': ('Planta', 'Tumbuhan', 'نبات'), 'Dinosaur': ('Dinosaurio', 'Dinosaurus', 'ديناصور'), 'Pyro': ('Piro', 'Piro', 'ناري'), 'Aqua': ('Aqua', 'Aqua', 'مائي')}
strip = lambda s: re.sub('[\u0300-\u0302\u0308\u064b-\u0652]', '', unicodedata.normalize('NFD', re.sub(r'"[^"]*"', '"', s)).replace('n\u0303', 'ñ'))
n = 0
for li, lang in enumerate(('es', 'id', 'ar')):
    t = texts.load(lang)
    for i, e in enumerate(texts.en):
        e, v = strip(e), strip(t[i]); bad = []
        if len(e) > 40 and not re.search(r'activat|summon|destroy|gain|draw|target|damage|equip|counter|card', e, re.I): continue   # flavour text
        for r in map(lambda r: [strip(x) for x in r], R):
            if re.search(r[0], e, re.I) and not re.search(r[1 + li], v, re.I): bad.append(r[0][:18])
        for k, w in ((k, [strip(x) for x in w]) for k, w in A.items()):
            if re.search(rf'\b{k}\b', e) and not re.search(w[li], v, 0 if li < 2 else re.I): bad.append(k)
        if bad: n += 1; print(lang, i, bad, '|', e[:170].replace('\n', ' '), '|', v[:200].replace('\n', ' '))
print('to look at:', n)
