# picks a varied set from z?.jsonl -> picked.json: hard first, no two puzzles sharing most of their cards
import json,sys
want={1:int(sys.argv[1]),2:int(sys.argv[2]),3:int(sys.argv[3])}; out=[]
for t in (1,3,2):
    rows=[]
    for l in open(f'z{t}.jsonl',encoding='utf-8'):
        d=json.loads(l); z,rep=d['z'],d['rep']; p=[x['P'] for x in rep['Turn']]
        d['score']=(-100*sum(p)/len(p)-120*p[-1]-1.5*sum(x['Plus'] for x in rep['Turn'])+min(10,sum(rep['Replies'])/2)/2+rep['RivalPlays']-3*len(d['idle']))
        d['cards']=set(z['Hand'])|{m['Name'] for m in z['Mine']}|set(z['Draws'] or [])
        rows.append(d)
    rows.sort(key=lambda d:-d['score']); got=[]
    use={}
    for d in rows:
        if len(got)>=want[t]: break
        if any(len(d['cards']&g['cards'])>=(3 if g['z']['Turns']==t else 5) for g in got+out): continue
        if any(use.get(c,0)>=max(3,want[t]//4) for c in d['cards']): continue
        for c in d['cards']: use[c]=use.get(c,0)+1
        got.append(d)
    print(f'{t} turns: {len(rows)} found, {len(got)} picked'); out+=got
out.sort(key=lambda d:(d['z']['Turns'],d['score']))
for d in out: d.pop('cards')
json.dump(out,open('picked.json','w',encoding='utf-8'),indent=0)
