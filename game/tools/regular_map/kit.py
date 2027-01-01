"""Pens shared by the painters of the REGULAR duel screens (SVG). See bake.py."""
import math,random,re,json,os,tempfile
from PIL import Image
ROOT=os.path.abspath(os.path.join(os.path.dirname(os.path.abspath(__file__)),"../..")).replace("\\","/"); U="file:///"+ROOT.replace(" ","%20"); G=U+"/Godot/assets"; TMP=tempfile.mkdtemp(prefix="regular_"); RM="file:///"+TMP.replace("\\","/")
W,H=1920,1200; Q=1585
D={k:(n,c) for k,n,c in re.findall(r'new\("(\w+)", "([^"]+)", "[^"]+", \d, "[^"]+", "(\w+)"\)',open(ROOT+"/Engine/Tournament.cs",encoding="utf-8").read())}; assert len(D)==33
ALL="yugi kaiba joey mai pegasus marik bakura ishizu odion weevil rex mako keith rafael arkana paradox noah espa".split(); ALL+=[k for k in D if k not in ALL]
nm=lambda k:D[k][0].upper(); col=lambda k:"#"+D[k][1]
LV={k:random.Random(k+"7").choice([1,1,2,2,2,3,4,5]) for k in D}; LV.update(kaiba=4,yugi=5,joey=3,mai=2,pegasus=6)
tier=lambda l:"EASY" if l<=2 else "NORMAL" if l<=4 else "HARD" if l==5 else "EXPERT"
TC=dict(EASY="#7fe39a",NORMAL="#85c2ff",HARD="#ffa24e",EXPERT="#ff6b6b")
r_=random.Random(4); PT=[(1290-120*(i/40)+r_.uniform(-9,9)+14*math.sin(i/40*9),i/40*H) for i in range(41)]; L=" ".join(f"{x:.0f},{y:.0f}" for x,y in PT)
def T(x,y,t,z,c,ls=2,a="middle",ex="",f=None): return f'<text x="{x}" y="{y}" text-anchor="{a}" font-size="{z}" letter-spacing="{ls}" fill="{c}" {ex} {f"style=font-family:{f}" if f else ""}>{t}</text>'
def fit(k,w,z): n=nm(k); return min(z,w/(len(n)*.80))
def bust(k,x,y,w,ex=""): return f'<image href="{RM}/{k}_b.png" x="{x-w/2:.1f}" y="{y:.1f}" width="{w}" height="{w*.8:.1f}" {ex}/>'
def full(k,cx,bot,h,ex=""):
    w0,h0=Image.open(f"{ROOT}/Godot/assets/rivals/{k}.png").size; w=h*w0/h0; return f'<image href="{G}/rivals/{k}.png" x="{cx-w/2:.0f}" y="{bot-h:.0f}" width="{w:.0f}" height="{h}" {ex}/>'
def mix(a,b,t):
    p=lambda c:[int(c[i:i+2],16) for i in (1,3,5)]; return "#"+"".join(f"{int(x+(y-x)*t):02x}" for x,y in zip(p(a),p(b)))
def cloud(x,y,w,r,c="#fff",o=.9,sh="#c3d2e4"):
    P=[(x+w*(i/8-.5),y-w*.10*math.sin(math.pi*i/8)*r.uniform(.6,1.4),w*(.045+.075*math.sin(math.pi*i/8))*r.uniform(.8,1.25)) for i in range(9)]
    return f'<g opacity="{o}">'+"".join(f'<g fill="{q}">'+"".join(f'<circle cx="{a:.0f}" cy="{b+dy:.0f}" r="{z*k:.0f}"/>' for a,b,z in P)+f'<rect x="{x-w*.52:.0f}" y="{y+dy-2:.0f}" width="{w*1.04:.0f}" height="{w*.05:.0f}" rx="{w*.025:.0f}"/></g>' for q,dy,k in ((sh,w*.022,1),(c,0,.95)))+"</g>"
def stars(n,y1=700,s=7): r=random.Random(s); return "".join(f'<circle cx="{r.uniform(1150,1920):.0f}" cy="{r.uniform(0,y1):.0f}" r="{r.uniform(.6,1.9):.1f}" fill="#fff" opacity="{r.uniform(.3,.95):.2f}"/>' for _ in range(n))
