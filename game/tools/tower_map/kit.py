"""The furniture of the Gauntlet's halls (Godot/assets/gauntlet): drawn as SVG, pictured by Edge, cut here. python kit.py
hall_drapes / home_drapes: curtains and carpet in white and grey, the game gives them the rival's colour; *_over: planks and gold on top of
them; closed_0..3: curtains drawn, one for each kind of stone; frame / frame_gold: the arch round a hall, PAD beyond it each way."""
import os, subprocess, tempfile, math
import numpy as np
from PIL import Image
from tlay import HW, HH
OUT=os.path.join(os.path.dirname(os.path.abspath(__file__)),"../../Godot/assets/gauntlet"); TMP=tempfile.mkdtemp(); EDGE=r"C:\Program Files (x86)\Microsoft\Edge\Application\msedge.exe"
W,H,RISE,PAD=2*HW,HH+6,62,44
def shot(name,w,h,body,k=2):
    f=os.path.join(TMP,name); open(f+".html","w",encoding="utf-8").write(f'<style>body{{margin:0;background:transparent}}@font-face{{font-family:C;src:url("file:///{os.path.abspath(OUT)}/../fonts/Cinzel.ttf")}}svg{{display:block;font-family:C;font-weight:700}}</style><svg width="{w*k}" height="{h*k}" viewBox="0 0 {w} {h}"><defs><filter id="b" x="-30%" y="-60%" width="160%" height="220%"><feGaussianBlur stdDeviation="11"/></filter></defs>{body}</svg>'.replace("\\","/"))
    subprocess.run([EDGE,"--headless=new","--disable-gpu","--allow-file-access-from-files","--user-data-dir="+f+"_e","--hide-scrollbars","--default-background-color=00000000",f"--window-size={w*k},{h*k}","--virtual-time-budget=1500",f"--screenshot={f}.png",f"file:///{f}.html".replace("\\","/")],check=True,capture_output=True)
    return np.asarray(Image.open(f+".png").convert("RGBA")).astype(np.float32)/255
def save(a,name): Image.fromarray((np.clip(a,0,1)*255).round().astype(np.uint8)).save(f"{OUT}/{name}.png",optimize=True)
def under(lo,hi):
    """`lo` only where nothing of `hi` covers it, so the game can lay both on in one go."""
    lo=lo.copy(); lo[...,3]*=1-hi[...,3]; return lo
def merge(a,b):
    al=b[...,3:]; o=al+a[...,3:]*(1-al); return np.concatenate([(b[...,:3]*al+a[...,:3]*a[...,3:]*(1-al))/np.maximum(o,1e-4),o],-1)
S=lambda d,f,s="none",w=0,o=1:f'<path d="{d}" fill="{f}" stroke="{s}" stroke-width="{w}" opacity="{o}"/>'
# ---- an open hall, W x H, its floor at y = HH
y=HH; cx=HW; dr=ti=""
dr+=S(f"M{cx-96},{y+6} L{cx-70},{y-26} H{cx+70} L{cx+96},{y+6}Z","#d8d8d8","#3a2a22",1.5)
gold=S(f"M{cx-84},{y+6} L{cx-62},{y-26}","none","#ffe2a0",2.5)+S(f"M{cx+84},{y+6} L{cx+62},{y-26}","none","#ffe2a0",2.5)
for m in (1,-1):
    X=lambda t:cx-m*(HW-t); dr+=S(f"M{X(-4)},0 H{X(92)} C{X(88)},{y-96} {X(50)},{y-74} {X(24)},{y-58} C{X(34)},{y-36} {X(40)},{y-18} {X(42)},{y+6} H{X(-4)}Z","#fff","#2a2226",2.5)
    for q in (14,32,52): dr+=S(f"M{X(q*1.5)},0 C{X(q*1.4)},{y-100} {X(q*.7)},{y-76} {X(q*.4)},{y-60}","none","#000",5,.24)
    for q in (12,26): dr+=S(f"M{X(q*.7)},{y-54} C{X(q)},{y-34} {X(q*1.2)},{y-16} {X(q*1.25)},{y+6}","none","#000",4,.24)
    ti+=S(f"M{X(-4)},{y-66} L{X(27)},{y-65} L{X(27)},{y-53} L{X(-4)},{y-50}Z","#ffd067","#2a2226",2)
planks=S(f"M0,{y+6} V{y-6} L52,{y-26} H{W-52} L{W},{y-6} V{y+6}Z","#6b5136")+"".join(S(f"M{cx+t*52},{y-26} L{cx+t*70},{y+6}","none","#3f2f22",1.6) for t in (-2.4,-1.6,-.8,0,.8,1.6,2.4))
a=shot("drapes",W,H,dr); save(a,"hall_drapes"); save(merge(under(shot("planks",W,H,planks),a),shot("ties",W,H,gold+ti)),"hall_over")
# ---- a hall you have not reached
ARCH=lambda x,y0:f"M{x},{y0} V{y0-HH+RISE} A{HW},{RISE} 0 0 1 {x+W},{y0-HH+RISE} V{y0} Q{x+HW},{y0+5} {x},{y0}Z"
for i,c in enumerate(("#6f8f55","#a5503f","#4f7db4","#c08f2c")):
    n=14; w=W/n; s=f'<clipPath id="k"><path d="{ARCH(0,HH)}"/></clipPath><g clip-path="url(#k)"><rect width="{W}" height="{H}" fill="{c}"/>'
    for j in range(n): x=j*w; s+=S(f"M{x},0 C{x+3},{y-90} {x-3},{y-50} {x},{y+8} H{x+w*.42} C{x+w*.36},{y-50} {x+w*.5},{y-90} {x+w*.42},0Z","#000",o=.25)+S(f"M{x+w*.62},0 C{x+w*.66},{y-90} {x+w*.56},{y-50} {x+w*.62},{y+8} H{x+w*.8} V0Z","#fff",o=.16)
    s+=S(f"M{cx},0 V{y+8}","none","#1d1719",4,.7)+f'<rect y="{y-9}" width="{W}" height="7" fill="#ffd067" stroke="#3a2a12" stroke-width="1.5"/>'+"".join(S(f"M{j*W/8},-4 Q{(j+.5)*W/8},{84-22*math.cos((j-3.5)/3.5*1.3)} {(j+1)*W/8},-4Z",c,"#ffd067",3) for j in range(8))
    s+=f'<linearGradient id="r" x1="0" y1="0" x2="0" y2="1"><stop offset="0" stop-color="#120c18" stop-opacity=".5"/><stop offset=".4" stop-color="#120c18" stop-opacity=".12"/><stop offset="1" stop-color="#120c18" stop-opacity=".55"/></linearGradient><rect width="{W}" height="{H}" fill="url(#r)"/><circle cx="{cx}" cy="{y-70}" r="35" fill="#1d1a24" stroke="#2c2622" stroke-width="7"/><circle cx="{cx}" cy="{y-70}" r="35" fill="none" stroke="#ffd067" stroke-width="3.5"/><text x="{cx}" y="{y-54}" text-anchor="middle" font-size="46" fill="#ffd67a">?</text></g>'
    save(shot(f"closed{i}",W,H,s),f"closed_{i}")
# ---- the arch
for name,lo,hi in (("frame","#f8f0da","#d8c9a2"),("frame_gold","#ffc63f","#fff0b8")):
    p=ARCH(PAD,PAD+HH); cut=f'<mask id="m"><rect width="100%" height="100%" fill="#fff"/><path d="{p}" fill="#000"/></mask><clipPath id="k"><path d="{p}"/></clipPath>'
    s=cut+f'<g mask="url(#m)">'+(f'<path d="{p}" fill="none" stroke="#ffb52e" stroke-width="40" opacity=".95" filter="url(#b)"/>' if "gold" in name else "")+f'<path d="{p}" fill="none" stroke="#3a322e" stroke-width="25"/><path d="{p}" fill="none" stroke="{lo}" stroke-width="20"/></g><g clip-path="url(#k)"><path d="{p}" fill="none" stroke="#1d1719" stroke-width="14" opacity=".45" filter="url(#b)"/></g><path d="{p}" fill="none" stroke="{hi}" stroke-width="5" mask="url(#m)"/><path d="{p}" fill="none" stroke="#3a322e" stroke-width="2.5"/>'
    save(shot(name,W+2*PAD,H+2*PAD,s),name)
# ---- the same hall large, behind the rival in the duel setup (stretched to the dark side)
w,h=820,1200; f=h*.86; dr=ti=""
for m in (0,1):
    X=lambda t:t*w if m==0 else w-t*w; dr+=S(f"M{X(-.02)},0 H{X(.30)} C{X(.29)},{h*.28} {X(.2)},{h*.46} {X(.1)},{h*.56} C{X(.14)},{h*.7} {X(.16)},{h*.85} {X(.165)},{h} H{X(-.02)}Z","#fff","#120d16",4)
    for q in (.05,.11,.17,.23): dr+=S(f"M{X(q)},0 C{X(q*.95)},{h*.28} {X(q*.62)},{h*.46} {X(q*.36)},{h*.55}","none","#000",12,.3)
    for q in (.04,.09): dr+=S(f"M{X(q)},{h*.58} C{X(q*1.2)},{h*.72} {X(q*1.35)},{h*.86} {X(q*1.4)},{h}","none","#000",10,.3)
    ti+=S(f"M{X(-.02)},{h*.53} L{X(.115)},{h*.54} V{h*.575} L{X(-.02)},{h*.59}Z","#ffd067","#120d16",3)
planks=S(f"M0,{h} V{h*.93} L{w*.1},{f} H{w*.9} L{w},{h*.93} V{h}Z","#3b2a22")+"".join(S(f"M{w/2+t*w*.07},{f} L{w/2+t*w*.13},{h}","none","#1d1411",3) for t in range(-6,7))
a=shot("hd",w,h,dr,1); save(a,"home_drapes"); save(merge(under(shot("hp",w,h,planks,1),a),shot("ht",w,h,ti,1)),"home_over"); print(sorted(os.listdir(OUT)))
