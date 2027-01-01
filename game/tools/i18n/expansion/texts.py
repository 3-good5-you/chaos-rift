"""3.0 card texts. texts.en.json = the unique English texts, in card order; texts.<lang>.<nn>.txt = "index|translation" lines (\\n written as \\n).
  python -X utf8 texts.py show A B     English texts A..B-1
  python -X utf8 texts.py check        what is missing or changed a quoted name, a number, a line break or ATK/DEF/LP"""
import glob, json, os, re, sys
H = os.path.dirname(os.path.abspath(__file__)); EN = os.path.join(H, 'texts.en.json')
if not os.path.exists(EN):
    cards = json.load(open(os.path.join(H, '../../../Engine/expansion_cards.json'), encoding='utf8'))
    json.dump(list(dict.fromkeys(c['desc'] for c in cards)), open(EN, 'w', encoding='utf8'), ensure_ascii=False, indent=0)
en = json.load(open(EN, encoding='utf8'))

def load(lang):
    out = {}
    for f in sorted(glob.glob(os.path.join(H, f'texts.{lang}.*.txt'))):
        for line in open(f, encoding='utf8').read().split('\n'):
            if '|' in line:
                k, v = line.split('|', 1); out[int(k)] = v.strip().replace('\\n', '\n')
    return out

def quoted(t): return sorted(re.findall(r'"([^"]*)"', t))
def nums(t): return sorted(re.findall(r'\d+', re.sub(r'"[^"]*"', '', t)))

if __name__ == '__main__':
    if sys.argv[1] == 'show':
        for i in range(int(sys.argv[2]), min(int(sys.argv[3]), len(en))): print(f'{i}|' + en[i].strip().replace('\r', '').replace('\n', '\\n'))
    else:
        for lang in ('es', 'id', 'ar'):
            t = load(lang); top = max(t, default=-1)
            gaps = [i for i in range(top + 1) if i not in t]
            print(lang, len(t), 'of', len(en), 'gaps', gaps)
            for i, v in sorted(t.items()):
                e = en[i].strip().replace('\r', ''); bad = []
                if quoted(e) != quoted(v): bad.append(f'quotes {sorted(set(quoted(e)) ^ set(quoted(v)))}')
                if [n for n in nums(e) if n != '1' or lang != 'ar'] != [n for n in nums(v) if n != '1' or lang != 'ar']:   # Arabic writes one as a word
                    bad.append(f'numbers {nums(e)} / {nums(v)}')
                if e.count('\n') != v.count('\n'): bad.append('line breaks')
                if e.count('●') != v.count('●'): bad.append('bullets')
                for w in ('ATK', 'DEF'):
                    w2 = 'ATQ' if lang == 'es' and w == 'ATK' and 'ATQ' in v else w
                    if (w in e) != (w2 in v): bad.append(w)
                if bad: print(lang, i, '; '.join(bad))
