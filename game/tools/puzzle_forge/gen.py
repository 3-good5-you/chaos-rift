# picked.json (+ names.json: "hand0|hand1.." -> [name, goal]) -> Engine/Puzzles.Levels.cs
import json,os
W="D:/YI-GI-OH Power Of Chaos Remastered/game/"
rows=json.load(open('picked.json',encoding='utf-8')); names=json.load(open('names.json',encoding='utf-8')) if os.path.exists('names.json') else {}
q=lambda x:json.dumps(x,ensure_ascii=False); arr=lambda l:"new[] { "+", ".join(map(q,l))+" }" if l else "Array.Empty<string>()"
def on(l): return "new On[] { "+", ".join(f'new({q(o["Name"])}'+(", Def: true" if o["Def"] else "")+")" for o in l)+" }" if l else "Array.Empty<On>()"
out=['namespace PoC.Engine;','','/// The levels found and proven by the solver (2026-12-23): the rival holds a hand and answers perfectly (PuzzleMind), and',
 '/// every turn, not only the first, has few ways to stay on the winning line.','public static partial class Puzzles','{','    static readonly Puzzle[] Levels =','    {']
for i,d in enumerate(rows):
    z=d['z']; key='|'.join(z['Hand']+(z['Draws'] or [])+[str(z['TheirLp']),z['TheirHand'][0] if z['TheirHand'] else '']); n=names.get(key,[f'LEVEL {i+1}',''])
    dp={1:150,2:300,3:500}[z['Turns']]
    out.append(f'        new({q(d.get("id") or f"p{i+1:02}")}, {q(n[0])}, {q(n[1])}, {z["TheirLp"]}, {arr(z["Hand"])},')
    out.append(f'            {on(z["Mine"])}, {on(z["Theirs"])},')
    tail=[]
    if z['Grave']: tail.append('Grave: '+arr(z['Grave']))
    if z['TheirGrave']: tail.append('TheirGrave: '+arr(z['TheirGrave']))
    tail+= [f'YourLp: {z["YourLp"]}',f'Dp: {dp}',f'Turns: {z["Turns"]}']
    if z['Draws']: tail.append('Draws: '+arr(z['Draws']))
    if z['TheirDraws']: tail.append('TheirDraws: '+arr(z['TheirDraws']))
    tail.append('TheirHand: '+arr(z['TheirHand']))
    out.append('            '+', '.join(tail)+'),')
out+=['    };','}','']
open(W+'Engine/Puzzles.Levels.cs','w',encoding='utf-8',newline='\n').write('\n'.join(out)); print(len(rows),'levels written')
