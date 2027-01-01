"""One page from the logs of every phone: a flame chart of where time was lost, and all phones side by side.

python flame.py [name=]log.txt [[name=]log2.txt ...] -o report.html     python flame.py --selftest
Lost time = what each frame took beyond 17 ms (60 a second). Reads whole and cut-off logs (selfplay_report.read).
"""
import json, os, re, sys
from selfplay_report import read

SECTIONS = [("Start", ("Cold", "Main menu", "Saving")), ("Menus", ("Menu:",)), ("Collection", ("Collection",)), ("Scripted duels", ("Scripted",)), ("Long duels", ("Long",)),
            ("Plain table", ("Baked worlds", "Plain table", "Table")), ("Field Spell worlds", ("World", "Field Spells")), ("Playmats", ("Mat",)), ("Big scenes", ("Staged",)),
            ("Card effects", ("Effect", "Arrival", "Destroys", "Moment", "3.0", "Emotes", "Special win"))]
FREE = " flat out", "Flat out", "Mat costs", "Mat cleaning"   # measured with no frame limit, or the test's own work: not what a player sees


def section(name):
    return next((s for s, starts in SECTIONS if name.startswith(starts)), "Other")


def group(why, ms, gpu):
    if gpu > 17 and gpu >= 0.7 * ms or why.startswith("waiting"):
        return "Graphics chip too slow"
    if "compiled" in why:
        return "Shaders being prepared"
    return "Drawing work" if why.startswith("drawing") else "Game code"


def add(node, path, ms):
    node["v"] += ms
    if path:
        name, kind = path[0]
        add(node["c"].setdefault(name, dict(n=name, k=kind, v=0.0, c={})), path[1:], ms)


def load(arg):
    name, path = arg.split("=", 1) if "=" in arg else ("", arg)
    d = read(path)
    head = next((h for h in d["head"] if h.startswith("start ")), "")
    model = re.match(r"start (.*?) android=", head)
    name = name or (model[1] if model and model[1] not in ("", "GenericDevice") else os.path.splitext(os.path.basename(path))[0])
    tree, steps = dict(n=name, k="phone", v=0.0, c={}), []
    for p in d["parts"]:
        if any(p["name"].startswith(f) or p["name"].endswith(f) for f in FREE):
            continue
        at, lost = [(section(p["name"]), "section"), (p["name"], "step")], 0
        for s in p["slow"]:
            ms = s["ms"] - 17
            lost += ms
            g = group(s["why"], s["ms"], s["gpu"])
            what = s["names"] or s["why"]
            add(tree, at + [(g, g), (what[:90], g)], ms)
        e = p["end"]
        if e:
            rest = e.get("tlost", 0) - lost   # frames between 17 and 33 ms: no line of their own
            if rest > 1:
                chip = e["gpu"] > 14
                g = "Graphics chip too slow" if chip else "Small delays"
                add(tree, at + [(g, g), ("frames of 17-33 ms", g)], rest)
            steps.append([p["name"], section(p["name"]), e["secs"], e["frames"], e["fps"], e["worst"], e["over33"], e["over100"], e["gpu"], e["ram"], e["video"]])
    def pack(n):
        kids = sorted((pack(c) for c in n["c"].values()), key=lambda c: -c["v"])
        return dict(n=n["n"], k=n["k"], v=round(n["v"]), c=kids)
    gpu = re.search(r"gpu=(.*?) \d+\.\d", head)
    ram = re.search(r"ram total=(\d+)", " ".join(d["head"]))
    return dict(name=name, gpu=gpu[1] if gpu else "", ram=int(ram[1]) if ram else 0, done=d["done"], fails=d["fails"], last=d["parts"][-1]["name"] if d["parts"] else "nothing",
                totals=any("tlost" in (p["end"] or {}) for p in d["parts"]), tree=pack(tree), steps=steps, mats=d["mats"])


PAGE = r"""<!DOCTYPE html><html lang="en"><head><meta charset="utf-8"><meta name="viewport" content="width=device-width"><title>Chaos Rift phone test</title><style>
:root{color-scheme:light;--bg:#fff;--soft:#f3f3f3;--bar:#e4e4e4;--line:#d5d5d5;--ink:#191919;--dim:#5e5e5e;--c1:#257de0;--c2:#f47230;--c3:#00b894;--c4:#f2a600;--c0:#8a8a8a;--bad:#c42b2c}
@media(prefers-color-scheme:dark){:root{color-scheme:dark;--bg:#191919;--soft:#232323;--bar:#363636;--line:#444;--ink:#efefef;--dim:#a8a8a8;--c1:#338ced;--c2:#e76624;--c3:#00a888;--c4:#d28e05;--c0:#8a8a8a;--bad:#ff8a8a}}
*{box-sizing:border-box}body{margin:0 auto;max-width:1500px;padding:24px;background:var(--bg);color:var(--ink);font:15px/1.45 "Segoe UI",system-ui,sans-serif}
h1{font-size:24px;margin:0 0 4px}h2{font-size:18px;margin:32px 0 6px}p{margin:4px 0 12px;color:var(--dim);max-width:80ch}
.row{display:flex;flex-wrap:wrap;gap:8px 18px;align-items:center;margin:10px 0}label{cursor:pointer}select,input[type=search],button{font:inherit;color:inherit;background:var(--soft);border:1px solid var(--line);border-radius:6px;padding:5px 10px}
.key i{display:inline-block;width:12px;height:12px;border-radius:3px;margin-right:6px;vertical-align:-1px}
#flame{position:relative;width:100%}#flame button{position:absolute;height:25px;padding:0 6px;border:0;border-left:3px solid var(--dim);border-radius:3px;background:var(--bar);text-align:left;font-size:13px;white-space:nowrap;overflow:hidden;text-overflow:ellipsis;cursor:pointer;color:var(--ink)}
#flame button.thin{padding:0;border-left:0}#flame button:hover,#flame button:focus-visible{outline:2px solid var(--ink);z-index:2}
#tip{position:fixed;pointer-events:none;background:var(--ink);color:var(--bg);padding:7px 11px;border-radius:6px;font-size:13px;max-width:440px;display:none;z-index:9}
.wrap{overflow-x:auto}table{border-collapse:collapse;font-size:14px}th,td{padding:5px 12px;border-bottom:1px solid var(--line);text-align:right;font-variant-numeric:tabular-nums;white-space:nowrap}th:first-child,td:first-child{text-align:left;position:sticky;left:0;background:var(--bg)}
th{font-weight:600;vertical-align:bottom}td small{color:var(--dim)}.bad{color:var(--bad);font-weight:700}
</style></head><body><h1>Chaos Rift phone test</h1><p id="sum"></p>
<h2>Where time was lost</h2><p>Lost time is what each frame took beyond 17 ms, so a phone at a steady 60 fps loses nothing. Wider = more time lost. Click a bar to look inside it, click the top bar to go back.</p>
<div class="row"><label>Order <select id="by"><option value="phone">phone, then step</option><option value="step">step, then phone</option></select></label><span id="pick" class="row" style="margin:0"></span></div><div class="row key" id="key"></div><div id="flame"></div>
<h2>Phones side by side</h2><p>Average fps, and the longest single frame in ms under it. Bold with ▼ = under 30 fps; ! = a freeze over 300 ms.</p><div class="wrap"><table id="cmp"></table></div>
<h2>Every step</h2><div class="row"><input type="search" id="find" placeholder="Find a step, e.g. Umi"><span id="count"></span></div><div class="wrap"><table id="all"></table></div>
<h2 id="mh">Playmats: cost per frame on the graphics chip, no frame limit</h2><div class="wrap"><table id="mats"></table></div><div id="tip"></div>
<script>const D=/*DATA*/;
const $=q=>document.querySelector(q),esc=s=>String(s).replace(/[&<>"]/g,c=>'&#'+c.charCodeAt(0)+';'),sec=ms=>ms>=9950?(ms/1000).toFixed(0)+' s':ms>=100?(ms/1000).toFixed(1)+' s':Math.round(ms)+' ms';
const COL={'Game code':'--c1','Drawing work':'--c2','Graphics chip too slow':'--c3','Shaders being prepared':'--c4','Small delays':'--c0'},on=new Set(D.map((_,i)=>i));let root,zoom=[];
$('#sum').innerHTML=D.map(d=>`<b>${esc(d.name)}</b>${d.gpu?' ('+esc(d.gpu)+(d.ram>0?', '+(d.ram/1024).toFixed(1)+' GB':'')+')':''}: ${d.done?'finished':'<span class="bad">stopped at “'+esc(d.last)+'”</span>'}, ${d.fails.length} failure${d.fails.length==1?'':'s'}${d.totals?'':', old log: only frames over 33 ms counted'}`).join('<br>');
$('#key').innerHTML=Object.entries(COL).map(([k,c])=>`<span><i style="background:var(${c})"></i>${k}</span>`).join('');
$('#pick').innerHTML=D.map((d,i)=>`<label><input type="checkbox" checked value="${i}"> ${esc(d.name)}</label>`).join('');
function merge(kids){const m=new Map;for(const k of kids){const h=m.get(k.n);if(h){h.v+=k.v;h.c=h.c.concat(k.c)}else m.set(k.n,{...k})}return[...m.values()].map(k=>({...k,c:merge(k.c)})).sort((a,b)=>b.v-a.v)}
function build(){const ds=D.map((d,i)=>({...d.tree,n:d.name+(D.filter(x=>x.name==d.name).length>1?' #'+(i+1):'')})).filter((_,i)=>on.has(i));
 let c=ds;if($('#by').value=='step')c=merge(ds.flatMap(p=>p.c.map(s=>({...s,c:s.c.map(t=>({...t,c:[{n:p.n,k:'phone',v:t.v,c:t.c}]}))}))));
 root={n:'All selected phones',k:'all',v:ds.reduce((a,p)=>a+p.v,0),c};zoom=[];draw()}
function draw(){const F=$('#flame'),W=F.clientWidth,top=zoom.length?zoom[zoom.length-1]:root,H=27;F.innerHTML='';let deep=0;
 const put=(n,x,w,y,back)=>{const b=document.createElement('button'),tight=w<30;b.style.cssText=`left:${x}px;top:${y*H}px;width:${Math.max(1,w-2)}px`;if(tight)b.className='thin';else b.textContent=n.n+'  '+sec(n.v);
  const c=COL[n.k];if(c){b.style.background=`color-mix(in srgb,var(${c}) 42%,var(--bg))`;b.style.borderColor=`var(${c})`}
  const t=`${n.n}: ${sec(n.v)} lost, ${(100*n.v/Math.max(1,top.v)).toFixed(1)} % of ${top.n}`;b.setAttribute('aria-label',t);b.onmousemove=e=>{const T=$('#tip');T.textContent=t;T.style.display='block';T.style.left=Math.min(e.clientX+14,innerWidth-T.offsetWidth-8)+'px';T.style.top=Math.min(e.clientY+16,innerHeight-T.offsetHeight-8)+'px'};b.onmouseleave=()=>$('#tip').style.display='none';
  b.onclick=()=>{$('#tip').style.display='none';if(back!=null)zoom=zoom.slice(0,back);else if(n.c.length)zoom.push(n);draw()};F.append(b);deep=Math.max(deep,y+1)};
 const line=[root,...zoom];line.forEach((n,i)=>put(n,0,W,i,Math.max(0,i==line.length-1?i-1:i)));
 const go=(n,x,w,y)=>{let at=x;for(const c of n.c){const cw=w*c.v/Math.max(1,n.v);if(cw>=1.5){put(c,at,cw,y);go(c,at,cw,y+1)}at+=cw}};go(top,0,W,line.length);
 F.style.height=deep*H+'px';if(!root.v)F.textContent='No time lost.'}
const cell=(fps,worst)=>fps==null?'<td>–</td>':`<td${fps<30?' class="bad"':''}>${fps<30?'▼ ':''}${fps.toFixed(0)} fps<br><small>${worst.toFixed(0)} ms${worst>300?' !':''}</small></td>`;
const heads='<tr><th></th>'+D.map(d=>`<th>${esc(d.name)}</th>`).join('')+'</tr>',secs=[...new Set(D.flatMap(d=>d.steps.map(s=>s[1])))];
$('#cmp').innerHTML=heads+secs.map(s=>`<tr><td>${s}</td>`+D.map(d=>{const l=d.steps.filter(x=>x[1]==s),t=l.reduce((a,x)=>a+x[2],0);return cell(t?l.reduce((a,x)=>a+x[3],0)/t:null,Math.max(...l.map(x=>x[5])))}).join('')+'</tr>').join('')
 +'<tr><td>Most memory</td>'+D.map(d=>`<td>${d.steps.length?Math.max(...d.steps.map(x=>x[9])).toFixed(0)+' MB':'–'}</td>`).join('')+'</tr>';
const names=[...new Set(D.flatMap(d=>d.steps.map(s=>s[0])))],maps=D.map(d=>new Map(d.steps.map(s=>[s[0],s])));
function list(){const q=$('#find').value.toLowerCase(),l=names.filter(n=>n.toLowerCase().includes(q));$('#count').textContent=l.length+' steps';$('#all').innerHTML=heads+l.map(n=>`<tr><td>${esc(n)}</td>`+maps.map(m=>{const s=m.get(n);return cell(s?s[4]:null,s?s[5]:0)}).join('')+'</tr>').join('')}
const mk=[...new Set(D.flatMap(d=>d.mats.map(m=>m[0])))],num=s=>parseFloat(s);if(!mk.length)$('#mh').style.display='none';else $('#mats').innerHTML=heads+mk.map(k=>`<tr><td>${esc(k)}</td>`+D.map(d=>{const m=d.mats.find(x=>x[0]==k);return m?`<td>${num(m[2]).toFixed(1)} ms${m[3]?`<br><small>scenery ${(num(m[2])-num(m[3])).toFixed(1)}, mat ${(num(m[2])-num(m[4])).toFixed(1)}</small>`:''}</td>`:'<td>–</td>'}).join('')+'</tr>').join('');
$('#pick').onchange=e=>{const i=+e.target.value;e.target.checked?on.add(i):on.delete(i);build()};$('#by').onchange=build;$('#find').oninput=list;addEventListener('resize',draw);build();list()</script></body></html>"""


def selftest():
    import tempfile
    log = """5 PERF start SM-A546B android=14 cores=8 gpu=Mali-G68 1.3.0 screen=(2340, 1080) 60 Hz args=
100 PERF part-start World: Umi
200 PERF slow 117 ms (game 110 draw 5 after 0 wait 2 gpu 6) at DuelField/duel | 5 ms after x
300 PERF slow 57 ms (game 5 draw 5 after 0 wait 47 gpu 50) at DuelField/duel | 5 ms after x
400 PERF part World: Umi | secs=3.0 frames=100 fps=33.3 worst=117.0 over33=2 over100=1 gpu=20.0 ram=900 video=300 tlost=200.0
500 PERF part-start Mat costs: Tide
600 PERF slow 517 ms (game 500 draw 5 after 0 wait 2 gpu 6) at DuelField/duel | 5 ms after x
"""
    with tempfile.TemporaryDirectory() as t:
        p = os.path.join(t, "a.txt")
        open(p, "w").write(log)
        d = load(p)
    umi = d["tree"]["c"][0]["c"][0]
    assert d["name"] == "SM-A546B" and not d["done"] and d["gpu"] == "Mali-G68"
    assert d["tree"]["v"] == 200 and umi["n"] == "World: Umi"   # the unlimited step is left out, the rest adds up to tlost
    assert {c["n"]: c["v"] for c in umi["c"]} == {"Game code": 100, "Graphics chip too slow": 100}
    print("ok")


if __name__ == "__main__":
    if "--selftest" in sys.argv:
        selftest()
    else:
        out = sys.argv[sys.argv.index("-o") + 1]
        data = [load(a) for a in sys.argv[1:sys.argv.index("-o")]]
        open(out, "w", encoding="utf-8").write(PAGE.replace("/*DATA*/", json.dumps(data, ensure_ascii=False).replace("</", "<\\/")))
        print(out, os.path.getsize(out) >> 10, "KB,", ", ".join(d["name"] for d in data))
