"""python shop.py [name ...] : paints Grandpa's game shop for RIVAL DECKS into Godot/assets/shop (about 20 s), in pieces that scroll and
fit every screen shape; RiftMenu.Shop.cs puts them together. The look: samples_shots/rival_decks/redesign. The room is the anime's
(Yugipedia, File:Kame inside.jpg): violet walls, light wooden shelves, a glass counter, game boxes on top.
strips    strip_day / strip_night / strip_night_phone.jpg   the wall over the shelves, with the unit's cornice
rows      shelf.jpg (three pigeonhole rows)   case.jpg, case_phone.jpg (one lit glass row)   counter.jpg (the front, its board on top)
windows   window.webp, window_phone.webp   step 2's wall and window; its panes are clear, the rival's place shows through
boxes     boxes.webp   every duelist's deck box, 7 to a row (order: kit.ALL, as posters.webp), then the gold rim of the picked one
tags      tags.webp    the paper tags: day, night, picked
wall      assets/regular/shopwall_day / _night.jpg   the bare wall, behind RIVAL DECKS in the DUEL list
street    assets/regular/street_night.jpg   Yugi's street without the shop: what its own window looks out on
A new rival needs `python bake.py posters` and `python shop.py boxes`, then `--import`."""
import sys
from bake import *; import bake
from pen import Sc
OUT=ROOT+"/Godot/assets/shop"
PW='''<filter id="pw" x="-2%" y="-2%" width="104%" height="104%" color-interpolation-filters="sRGB"><feTurbulence type="fractalNoise" baseFrequency=".018" numOctaves="2" seed="5" result="w"/><feDisplacementMap in="SourceGraphic" in2="w" scale="3" result="s"/><feTurbulence type="fractalNoise" baseFrequency=".008 .03" numOctaves="4" seed="12" result="t"/><feColorMatrix in="t" values="0 0 0 0 .12  0 0 0 0 .08  0 0 0 0 .16  .40 0 0 0 -.18" result="d"/><feComposite in="d" in2="s" operator="in" result="d2"/><feMerge><feMergeNode in="s"/><feMergeNode in="d2"/></feMerge></filter>'''
wrap=lambda b:f'<defs>{PW}</defs><g filter="url(#pw)">{b}</g>'
def lin(*st,d=0): i,g=PL.lg(*[(a,c,1) for a,c in st],x2=d); return f"url(#{i})",f"<defs>{g}</defs>"
def save(im,name): im.save(f"{OUT}/{name}",quality=92) if name.endswith("webp") else im.convert("RGB").save(f"{OUT}/{name}",quality=92,subsampling=0)
def grain(s,x0,x1,y0,y1,k):
    for _ in range(k): s.d(f"M{s.r.uniform(x0,x1):.0f},{s.r.uniform(y0,y1):.1f} q{s.r.uniform(20,60):.0f},{s.r.uniform(-2,2):.1f} {s.r.uniform(60,190):.0f},0",ink=s.r.choice(["#5c3c28","#6c4830","#d8ac74"]),w=1.4,o=.26)
def turtle(s,x,y,z):
    for a in (-140,-40,40,140): q=math.radians(a); s.e(x+math.cos(q)*z*.8,y+math.sin(q)*z*.62,z*.26,z*.2,"#7fb458","#33502c",2)
    s.e(x+z*1.08,y-z*.1,z*.28,z*.24,"#7fb458","#33502c",2); s.e(x+z*1.17,y-z*.15,z*.05,z*.05,"#1c2418"); s.e(x,y,z*.86,z*.68,"#4f8a45","#2c4a2a",3)
    s.d(f"M{x-z*.3},{y-z*.34} h{z*.6} l{z*.24},{z*.34} l{-z*.24},{z*.34} h{-z*.6} l{-z*.24},{-z*.34}Z M{x-z*.54},{y} h{-z*.3} M{x+z*.54},{y} h{z*.3} M{x-z*.3},{y-z*.34} l{-z*.14},{-z*.2} M{x+z*.3},{y-z*.34} l{z*.14},{-z*.2} M{x-z*.3},{y+z*.34} l{-z*.14},{z*.2} M{x+z*.3},{y+z*.34} l{z*.14},{z*.2}","#6aa653","#2c4a2a",2.2)
def goods(s,x0,x1,y,seed,k):
    r=random.Random(seed); x=x0; last=None
    while True:
        i=r.choice([j for j in range(5) if j!=last]); last=i; w,h=[(42,72),(78,42),(34,84),(62,56),(92,34)][i]; w*=k; h*=k
        if x+w>x1: break
        c=r.choice(["#b04a40","#4a7f6c","#d8a84e","#5a72b4","#8a5288","#d6c49a"]); ink=mix(c,"#2a1c28",.6); s.shadow(x+w/2,y,w*.6,6); s.q(x,y-h,w,h,s.g((0,mix(c,"#fff4d8",.18)),(1,mix(c,"#2a1c28",.12))),ink,2,3); s.q(x+w*.86,y-h+1,w*.14,h-2,"#20142c",o=.28)
        if h>w: s.q(x+w*.14,y-h*.84,w*.6,h*.26,mix(c,"#fff4d8",.72),rx=2); s.e(x+w*.44,y-h*.36,w*.2,w*.2,mix(c,"#fff4d8",.45))
        else: s.q(x+w*.1,y-h*.72,w*.42,h*.44,mix(c,"#fff4d8",.72),rx=2); s.q(x+w*.58,y-h*.6,w*.2,h*.12,mix(c,"#fff4d8",.45))
        x+=w+r.uniform(5,22)*k
def planks(s,w,h):
    s.q(-20,-20,w+40,h+40,s.g((0,"#957fbd"),(.35,"#7c68a4"),(1,"#5e4c86")))
    for x in range(40,w+40,96): s.d(f"M{x},0 V{h+20}",ink="#4c3c70",w=2.2,o=.42); s.d(f"M{x+3},0 V{h+20}",ink="#c0acdc",w=1.4,o=.3)
    s.q(-20,-20,w+40,35,s.g((0,"#d8a870"),(1,"#a87848")),"#5a3c28",2.4)
# the strips are 1440 x 220; the day one's right end lies 40 past the rift, the night ones' at the screen's right edge
def strip(n,ph):
    W_=1440; s=Sc(n,3,"#cbb8d8"); planks(s,W_,1000); y=176
    s.q(-20,y+34,W_+40,60,"#3e2920" if not n else "#241a3c"); s.q(-20,y,W_+40,38,s.g((0,"#eac48a"),(.5,"#c89258"),(1,"#9c6a40")),"#5c3e28",2.2); s.d(f"M-20,{y+6} H{W_+20}",ink="#fff0c8",w=2.6,o=.75); grain(s,-20,W_,y+12,y+30,30)
    if not n:
        x=W_-192; goods(s,x-400,x-14,y,5,.95); s.shadow(x+50,y,55,6); s.q(x,y-112,100,112,"#dcb47a","#5a3c28",2.6,4); s.q(x+8,y-104,84,96,"#f8e8c0","#a87c4c",1.5,2); turtle(s,x+46,y-56,29)
    else:
        if not ph: goods(s,W_-828,W_-670,y,9,.95)
        x,y0,w,h=W_-198,30,152,110; s.q(x-9,y0-9,w+18,h+18,"#c4935c","#3a2618",2.6,3); f=s.g((0,"#0a1238"),(1,"#3450a8"),raw=True); mx,my=x+w*.7,y0+h*.36
        s.a(f'<rect x="{x}" y="{y0}" width="{w}" height="{h}" fill="{f}"/><circle cx="{mx}" cy="{my}" r="{h*.4}" fill="#cfe0ff" opacity=".45" filter="url(#b14)"/><circle cx="{mx}" cy="{my}" r="{h*.19}" fill="#f6f2dc"/>'+"".join(f'<circle cx="{x+a*w}" cy="{y0+b*h}" r="{c}" fill="#fff"/>' for a,b,c in ((.12,.2,1.6),(.27,.6,1.2),(.38,.18,1.8),(.2,.84,1.3),(.42,.72,1.6),(.9,.8,1.5),(.6,.86,1.1),(.93,.14,1.2)))); s.d(f"M{x+w/2},{y0} v{h} M{x},{y0+h/2} h{w}","none","#c4935c",5)
    name="strip_"+("night" if n else "day")+("_phone" if ph else ""); save(shot(name,W_,220,wrap(s.out())),name+".jpg")
def strips(): strip(False,False); strip(True,False); strip(True,True)
def rows():
    s=Sc(False,3,"#cbb8d8"); PY,LIP=205,46                              # a pigeonhole 159 high over a board 46 high
    for j in range(-1,4):
        y=PY*j; f=y+PY-LIP; s.q(-20,y,1240,PY-LIP,s.g((0,"#3e2920"),(.3,"#6a4830"),(1,"#93683f"))); grain(s,-20,1200,y+20,f,26); s.a(f'<rect x="-20" y="{y}" width="1240" height="34" fill="#140a10" opacity=".35" filter="url(#b8)"/>')
        s.q(-20,f-3,1240,10,"#f2d29c","#6a4830",1.8); s.q(-20,f+7,1240,LIP-7,s.g((0,"#cc9a60"),(.8,"#a47340"),(1,"#7c5234")),"#5c3e28",1.8); s.d(f"M-20,{f+10} H1220",ink="#ffe6b8",w=1.8,o=.55); grain(s,-20,1200,f+14,f+LIP-4,12)
    save(shot("shelf",1200,3*PY,wrap(s.out())),"shelf.jpg")
    for name,h,lab in (("case",276,54),("case_phone",238,53)):
        f=h-lab; b,d1=lin((0,"#a8705c"),(.35,"#7a4e50"),(1,"#3c2440")); l,d2=lin((0,"#6e4a48"),(1,"#34202e"))
        o=d1+d2+f'<rect width="256" height="{f}" fill="{b}"/><rect y="{f-26}" width="256" height="26" fill="#0e0816" opacity=".45" filter="url(#b8)"/><rect x="-30" y="-3" width="316" height="13" fill="#ffd98a" opacity=".75" filter="url(#b4)"/><rect width="256" height="4.5" fill="#fff8e0"/>'
        save(shot(name,256,h,o+f'<rect y="{f}" width="256" height="{lab}" fill="{l}"/><rect y="{f-4}" width="256" height="8" fill="#d8f4f4" opacity=".85"/><rect y="{f+4}" width="256" height="3.4" fill="#5f9ca6" opacity=".9"/>'),name+".jpg")
    b,d1=lin((0,"#5e3e3e"),(.5,"#392228"),(1,"#251624")); t,d2=lin((0,"#c8986a"),(1,"#7a5244")); r=random.Random(5)
    o=f'<rect x="-20" y="-20" width="1240" height="400" fill="{b}"/>'+"".join(f'<path d="M{r.uniform(0,1200):.0f},{r.uniform(30,340):.0f} h{r.uniform(50,170):.0f}" stroke="{r.choice(["#1c1018","#8a6058"])}" stroke-width="1.4" opacity=".3"/>' for _ in range(90))
    o+=f'<rect x="-20" y="18" width="1240" height="16" fill="#0a0510" opacity=".55" filter="url(#b4)"/><rect x="-20" y="0" width="1240" height="24" fill="{t}" stroke="#1c1018" stroke-width="2.2"/><path d="M-20,3 H1220" stroke="#ffe0ac" stroke-width="2.4" opacity=".75"/>'
    save(shot("counter",1200,340,d1+d2+wrap(o)),"counter.jpg")
# step 2's wall, from 46 % of the screen's width to its right edge and from the top down to the counter; the panes' places are Panes in the game
def window(ph):
    w,h,X,Y,a,b=(1037,868,209,196,786,640) if not ph else (864,468,100,22,738,422); s=Sc(True,3,"#cbb8d8"); planks(s,w,h) if not ph else (planks(s,w,900)); f,d=lin((0,"#a87c5c"),(1,"#6e4a40")); ink='stroke="#1c1018" stroke-width="2.4"'
    hole="".join(f'<rect x="{x}" y="{y}" width="{ww}" height="{hh}" fill="#000"/>' for x,ww in ((X,a/3-6),(X+a/3+6,a/3-12),(X+a*2/3+6,a/3-6)) for y,hh in ((Y,b*.34-6),(Y+b*.34+6,b*.66-6)))
    o=d+s.out()+f'<rect x="{X-18}" y="{Y-18}" width="{a+36}" height="{b+36}" rx="4" fill="{f}" {ink}/>'; edge=hole.replace('fill="#000"',f'fill="none" {ink}')
    name="window"+("_phone" if ph else ""); save(shot(name,w,h,f'<defs><mask id="m"><rect width="{w}" height="{h}" fill="#fff"/>{hole}</mask></defs><g mask="url(#m)">{wrap(o)}{edge}</g>'),name+".webp")
def windows(): window(False); window(True)
def box(k):
    """A duelist's deck box in a cell of 150 x 176, its front's foot at (10, 162), 120 x 150: tuck lid with a thumb notch, their picture on the front."""
    w,h,x,foot=120,150,10,162; y=foot-h; c=col(k); i=k; ink="#1c1420"; dk=mix(c,ink,.42); lt=mix(c,"#fff6dc",.42); d=9; g=lambda n,*st:f'<linearGradient id="{n}{i}" x1="0" y1="0" x2="0" y2="1">'+"".join(f'<stop offset="{a}" stop-color="{q}" stop-opacity="{o}"/>' for a,q,o in st)+"</linearGradient>"
    s=f'<ellipse cx="{x+w/2+7}" cy="{foot-1}" rx="{w*.56}" ry="7" fill="#140810" opacity=".6" filter="url(#b4)"/><path d="M{x+w},{y+3} l{d},-7 V{foot-7} l{-d},7Z" fill="{mix(c,"#120c18",.62)}" stroke="{ink}" stroke-width="1.6" stroke-linejoin="round"/><path d="M{x},{y+3} l{d},-7 H{x+w+d} l{-d},7Z" fill="{lt}" stroke="{ink}" stroke-width="1.6" stroke-linejoin="round"/><rect x="{x}" y="{y+3}" width="{w}" height="{h-3}" rx="3" fill="{dk}" stroke="{ink}" stroke-width="1.8"/>'
    fx,fy,fw,fh=x+6,y+10,w-12,h-16; r=f'x="{fx}" y="{fy}" width="{fw}" height="{fh}" rx="3"'
    s+=f'<clipPath id="k{i}"><rect {r}/></clipPath>'+g("f",(0,mix(c,"#fff4dc",.12),1),(.55,mix(c,"#fff4dc",.38),1),(1,mix(c,"#fff4dc",.2),1))+g("v",(0,dk,0),(1,dk,.95))+g("l",(0,mix(c,"#fff4dc",.22),1),(1,mix(c,ink,.22),1))
    s+=f'<g clip-path="url(#k{i})"><rect {r} fill="url(#f{i})"/><ellipse cx="{x+w/2}" cy="{y+h*.5}" rx="{w*.42}" ry="{w*.42}" fill="#fff" opacity=".35" filter="url(#b8)"/>{bust(k,x+w/2,y+h*.165,w*1.4)}<rect x="{fx}" y="{foot-h*.24}" width="{fw}" height="{h*.24}" fill="url(#v{i})"/><path d="M{x+w*.02},{y+h*.8} L{x+w*.55},{y} H{x+w*.78} L{x+w*.02},{y+h*1.15}Z" fill="#fff" opacity=".10"/></g><rect {r} fill="none" stroke="{lt}" stroke-width="1.6" opacity=".65"/>'
    n,l=w*.17,h*.14; lid=f"M{x},{y+3} H{x+w} V{y+3+l} H{x+w/2+n} a{n},{n*.72} 0 0 1 {-2*n},0 H{x}Z"
    return s+f'<path d="{lid}" transform="translate(0,4)" fill="#0c0610" opacity=".5" filter="url(#b2)" clip-path="url(#k{i})"/><path d="{lid}" fill="url(#l{i})" stroke="{ink}" stroke-width="1.6" stroke-linejoin="round"/><path d="M{x+4},{y+6.5} H{x+w-4}" stroke="{lt}" stroke-width="2" opacity=".85"/>'
def boxes():
    busts(); rim='<path d="M7,12 l12,-9 H142 V157 l-11,8 H7Z" fill="{}" stroke="{}" stroke-width="{}" stroke-linejoin="round" {}/>'
    cells=[box(k) for k in ALL]+[rim.format("#ffc23d","#ffc23d",9,'filter="url(#b4)"')+rim.format("#ffc94e","#ffc94e",5,"")]
    save(shot("boxes",7*150,5*176,"".join(f'<svg x="{i%7*150}" y="{i//7*176}" width="150" height="176">{c}</svg>' for i,c in enumerate(cells)),1.5),"boxes.webp")
def tags():
    o=""
    for i,(a,b) in enumerate((("#fffaf0","#efe0bc"),("#f0e2c4","#c8b490"),("#ffe9a0","#ffc23d"))):
        f,d=lin((0,a),(1,b)); y=i*48; o+=d+f'<rect x="6" y="{y+9}" width="84" height="34" rx="4" fill="#1a0c10" opacity=".45" filter="url(#b2)"/><rect x="5" y="{y+5}" width="84" height="35" rx="4" fill="{f}" stroke="#5c3e28" stroke-width="1.6"/><path d="M9,{y+7.6} h76" stroke="#fff" stroke-width="1.6" opacity=".6"/>'
    save(shot("tags",96,144,o),"tags.webp")
def wall():                 # assets/regular/shopwall_day / _night.jpg: the bare wall behind the DUEL list (the shelves' edges ran through its words)
    for n in (False,True):
        s=Sc(n,3,"#cbb8d8"); planks(s,1920,1400); x,y=985,372
        if not n: s.shadow(x+80,y+174,90,8); s.q(x,y,150,168,"#dcb47a","#5a3c28",2.6,4); s.q(x+12,y+12,126,144,"#f8e8c0","#a87c4c",1.5,2); turtle(s,x+69,y+84,43)
        s.q(-20,1174,1960,60,s.g((0,"#eac48a"),(.5,"#c89258"),(1,"#9c6a40")),"#5c3e28",2.2)
        if not n: goods(s,650,1040,1174,5,1.5)
        k="night" if n else "day"; shot("shopwall_"+k,1920,1200,wrap(s.out())).crop((960,0,1920,1200) if n else (0,0,1440,1200)).convert("RGB").save(f"{ROOT}/Godot/assets/regular/shopwall_{k}.jpg",quality=90,subsampling=0)
def street(): shot("street",1920,1200,ten.town(True,False)).crop((960,0,1920,1200)).convert("RGB").save(ROOT+"/Godot/assets/regular/street_night.jpg",quality=90,subsampling=0)
if __name__=="__main__":
    os.makedirs(OUT,exist_ok=True)
    for f in sys.argv[1:] or ("strips","rows","windows","boxes","tags","street"): globals()[f](); print(f)
