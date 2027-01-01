"""python stage.py : the theatre stage of the COLLECTION (user's pick 2026-12-26), into Godot/assets/regular, about 15 s, then --import.
curtain_day.jpg / curtain_phone_day.jpg     the left 3/4 by day       curtain_night.jpg / curtain_phone_night.jpg   the right 60 % at night
curtain_lamp.webp     the brass lamp over the chosen piece, 256 x 150 for 1920 x 1200, its rod's middle in the middle
curtain_frame.webp    the gilded frame (nine-patch, 24 of shadow round it, 26 wide: margins 60)
curtain_red.webp      a picked choice on the ticket (nine-patch, margins 12)
The boards start at 1078 of 1200 (PC) and 644 of 720 (phone), the beam ends at 18: RiftMenu.Stage.cs. Pennants, ticket and flags are drawn by the game.
Approved mockups: samples_shots/collection (src/sets.py, src/pages.py)."""
from concurrent.futures import ThreadPoolExecutor
import inspect
from bake import *
MF='<filter id="mt" filterUnits="userSpaceOnUse" x="-40" y="-40" width="2000" height="1280" color-interpolation-filters="sRGB"><feTurbulence type="fractalNoise" baseFrequency=".006 .02" numOctaves="4" seed="8" result="n"/><feColorMatrix in="n" values="0 0 0 0 .5  0 0 0 0 .4  0 0 0 0 .3  .22 .18 0 0 -.17" result="m"/><feComposite in="m" in2="SourceAlpha" operator="in" result="k"/><feMerge><feMergeNode in="SourceGraphic"/><feMergeNode in="k"/></feMerge></filter>'
class V:
    """A plain SVG pen: colours are given per side, nothing is recoloured."""
    def __init__(s,seed): s.r=random.Random(seed); s.o=[]; s.k=0
    def a(s,*t): s.o.append("".join(t))
    def g(s,*c,x=0):
        i=PL.uid(); st=[(q if isinstance(q,tuple) else (k/(len(c)-1),q)) for k,q in enumerate(c)]; s.a(f'<defs><linearGradient id="{i}" x1="0" y1="0" x2="{x}" y2="{0 if x else 1}">'+"".join(f'<stop offset="{q[0]}" stop-color="{q[1]}" stop-opacity="{q[2] if len(q)>2 else 1}"/>' for q in st)+"</linearGradient></defs>"); return f"url(#{i})"
    def rg(s,*c):
        i=PL.uid(); s.a(f'<defs><radialGradient id="{i}">'+"".join(f'<stop offset="{o}" stop-color="{q}" stop-opacity="{p}"/>' for o,q,p in c)+"</radialGradient></defs>"); return f"url(#{i})"
    def q(s,x,y,w,h,f,st="none",sw=1.5,rx=0,o=1): s.a(f'<rect x="{x:.1f}" y="{y:.1f}" width="{w:.1f}" height="{h:.1f}" rx="{rx}" fill="{f}" stroke="{st}" stroke-width="{sw}" opacity="{o}"/>')
    def d(s,d,f="none",st="none",sw=1.5,o=1,fl=""): s.a(f'<path d="{d}" fill="{f}" stroke="{st}" stroke-width="{sw}" stroke-linejoin="round" stroke-linecap="round" opacity="{o}"'+(f' filter="url(#{fl})"' if fl else "")+"/>")
    def e(s,x,y,a,b,f,st="none",sw=1.5,o=1,fl=""): s.a(f'<ellipse cx="{x:.1f}" cy="{y:.1f}" rx="{a:.1f}" ry="{b:.1f}" fill="{f}" stroke="{st}" stroke-width="{sw}" opacity="{o}"'+(f' filter="url(#{fl})"' if fl else "")+"/>")
    def out(s): return "".join(s.o)
SHIFT=-240; CX=1550
def folds(s,x0,x1,y0,y1,lo,mid,hi,w=74,hem=None):
    """Heavy velvet: every fold a dark valley, a body and a soft crest."""
    s.a('<g filter="url(#mt)">'); s.q(x0,y0,x1-x0,y1-y0,mid); x=x0-20
    while x<x1:
        b=w*s.r.uniform(.72,1.35); a=s.r.uniform(-10,10); l=y1+s.r.uniform(-7,5); f=s.g((0,lo),(.16,mix(lo,mid,.7)),(.42,mix(mid,hi,.55)),(.55,hi),(.72,mid),(1,lo),x=1)
        s.d(f"M{x:.0f},{y0} H{x+b:.0f} C{x+b+a:.0f},{y0+(y1-y0)*.4:.0f} {x+b-a:.0f},{y0+(y1-y0)*.7:.0f} {x+b:.0f},{l:.0f} Q{x+b/2:.0f},{l+13:.0f} {x:.0f},{l:.0f} C{x-a:.0f},{y0+(y1-y0)*.7:.0f} {x+a:.0f},{y0+(y1-y0)*.4:.0f} {x:.0f},{y0}Z",f)
        if hem: s.d(f"M{x:.0f},{l-30:.0f} Q{x+b/2:.0f},{l-17:.0f} {x+b:.0f},{l-30:.0f} V{l-14:.0f} Q{x+b/2:.0f},{l-1:.0f} {x:.0f},{l-14:.0f}Z",s.g((0,mix(hem,"#3a2008",.55)),(.5,mix(hem,"#fff4c8",.35)),(1,mix(hem,"#3a2008",.55)),x=1))
        x+=b
    s.a("</g>")
def stage(n):
    s=V(5); gd="#d8a848" if not n else "#b98a3c"
    if n: folds(s,-20,1940,-20,1090,"#12123e","#26276a","#4548a0",hem="#b98a3c")
    else: folds(s,-20,1940,-20,1090,"#d3b389","#efdcbc","#fff8ea",hem="#d8a848")
    if n: s.e(CX,430,400,520,s.rg((0,"#ffe4a0",.62),(.45,"#ffcf7a",.30),(1,"#ffb84a",0)))
    # the boards in front, running to a point far behind
    s.q(-20,1078,1960,170,s.g("#2a1c40","#4a2f52","#241830") if n else s.g("#a9744a","#d29c68","#b27c4c"))
    for k in range(-14,15): s.d(f"M{960+k*132:.0f},1078 L{960+k*176:.0f},1210",st="#1a1030" if n else "#7a4c2c",sw=1.6,o=.55)
    s.q(-20,1078,1960,26,s.g((0,"#0c0820" if n else "#5a3820",.6),(1,"#0c0820" if n else "#5a3820",0)))
    if n: s.e(CX,1140,330,40,"#ffd88a",o=.34,fl="b14")
    # the valance: a band of cloth in even swags under a gilded beam
    lo,mi,hi=("#3a0f30","#6c1f48","#a2406a") if n else ("#8e2434","#bb3b48","#e2737a"); w=240
    s.a('<g transform="translate(0,8) scale(1,.52)">')
    for i in range(10):
        x=SHIFT+i*w; s.d(f"M{x},14 H{x+w} C{x+w-18},{118} {x+18},{118} {x},14Z",s.g(lo,mi,hi,mi),mix(lo,"#000000",.3),1.2)
        for j in range(1,5): t=j/5; s.d(f"M{x+w*.03*j},{16} C{x+w*.16*t+20},{24+84*t:.0f} {x+w-w*.16*t-20},{24+84*t:.0f} {x+w-w*.03*j},16",st=hi if j%2 else lo,sw=5 if j%2 else 4,o=.42)
        s.d(f"M{x},14 C{x+18},118 {x+w-18},118 {x+w},14",st=mix(gd,"#5a3a10",.35),sw=10); s.d(f"M{x},14 C{x+18},118 {x+w-18},118 {x+w},14",st=mix(gd,"#fff0c0",.35),sw=4)
        s.d(f"M{x-13},14 H{x+13} L{x+9},60 H{x-9}Z",s.g(mix(gd,"#fff0c0",.3),gd,mix(gd,"#4a2c08",.4)),mix(gd,"#3a2008",.6),1.2); s.d(f"M{x-11},60 H{x+11} L{x+14},92 H{x-14}Z",s.g(gd,mix(gd,"#4a2c08",.45)),mix(gd,"#3a2008",.6),1); [s.d(f"M{x+q},62 L{x+q*1.25},91",st=mix(gd,"#3a2008",.5),sw=1.1) for q in (-6,-2,2,6)]
    s.a("</g>")
    s.q(-20,-20,1960,38,s.g(mix(gd,"#fff4cc",.45),gd,mix(gd,"#4a2c08",.45)),mix(gd,"#3a2008",.6),1.5); [s.e(24+i*48,3,6,6,mix(gd,"#fff8dc",.55),mix(gd,"#3a2008",.5),1.2) for i in range(41)]
    if not n: s.q(0,60,1920,1010,s.g((0,"#fffaf0",0),(.16,"#fffaf0",.30),(.9,"#fffaf0",.30),(1,"#fffaf0",0)))
    return s.out()

# the phone's own: the same stage, 1600 x 720
P_=inspect.getsource(stage).replace("def stage","def stage_ph")
for a,b in (("1090","654"),("1078","644"),("1210","730"),("1140","686"),("CX,430,400,520","1280,300,360,330"),("1010,s.g((0","580,s.g((0"),("range(-14,15)","range(-10,12)"),("s.e(CX,686","s.e(1280,686")): assert a in P_,a; P_=P_.replace(a,b)
exec(P_)
DW='<filter id="w14" filterUnits="userSpaceOnUse" x="-100" y="-100" width="2120" height="1400"><feGaussianBlur stdDeviation="14"/></filter><linearGradient id="gd" x1="0" y1="0" x2="1" y2="1"><stop offset="0" stop-color="#ffe9a8"/><stop offset=".5" stop-color="#e0a53d"/><stop offset="1" stop-color="#a86f1a"/></linearGradient>'
def scene_(n,ph):
    w,h,fl,z=(1600,720,644,1.25) if ph else (1920,1200,1078,1); body=(stage_ph if ph else stage)(n)+("" if n else f'<rect y="{fl}" width="{w}" height="{h-fl}" fill="#fff0d8" opacity=".40"/>')
    im=shot(f"stg{int(n)}{int(ph)}",w,h,f"<defs>{MF}{DW}</defs>{body}",z); jpg(im.crop((int(im.width*.4),0,im.width,im.height) if n else (0,0,im.width*3//4,im.height)),"curtain_"+("phone_" if ph else "")+("night" if n else "day"))
def lamp():
    v=V(3); b=v.g("#fff0b8","#d8a848","#7a5218"); v.d("M128,0 V80",st="#4a3010",sw=11); v.d("M128,0 V80",st="#d8a848",sw=6); v.q(24,76,208,26,b,"#4a3010",2,13); v.q(34,98,188,7,"#fff6d0","none",0,3); v.e(128,110,112,16,"#fff0b0",o=.6,fl="b8")
    shot("lamp",256,150,v.out(),1.5).save(f"{OUT}/curtain_lamp.webp",quality=94)
def frame():
    w,h,f,m=300,300,26,24; x=y=m+f; W_=w+2*(m+f); s=f'<rect x="{m+6}" y="{m+12}" width="{w+2*f-8}" height="{h+2*f-8}" fill="#04061c" opacity=".7" filter="url(#b8)"/>'
    for i,((a,b,c,d,e,g,k,l),c1,c2) in enumerate((((x-f,y-f,x+w+f,y-f,x+w,y,x,y),"#ffe9a8","#c08a34"),((x-f,y-f,x,y,x,y+h,x-f,y+h+f),"#e6b858","#a87426"),((x+w+f,y-f,x+w,y,x+w,y+h,x+w+f,y+h+f),"#b98230","#7a5014"),((x-f,y+h+f,x+w+f,y+h+f,x+w,y+h,x,y+h),"#9a6a20","#6a430e"))):
        hor=i in (0,3); s+=f'<linearGradient id="fr{i}" x1="0" y1="0" x2="{0 if hor else 1}" y2="{1 if hor else 0}"><stop offset="0" stop-color="{c1}"/><stop offset="1" stop-color="{c2}"/></linearGradient><polygon points="{a},{b} {c},{d} {e},{g} {k},{l}" fill="url(#fr{i})" stroke="#4a2e08" stroke-width="1.4"/>'
    q=f*.36; s+=f'<rect x="{x-f+q}" y="{y-f+q}" width="{w+2*(f-q)}" height="{h+2*(f-q)}" fill="none" stroke="#fff2c0" stroke-width="2" opacity=".6"/><rect x="{x-f+q+4}" y="{y-f+q+4}" width="{w+2*(f-q-4)}" height="{h+2*(f-q-4)}" fill="none" stroke="#5a3a0c" stroke-width="2" opacity=".6"/><rect x="{x-3}" y="{y-3}" width="{w+6}" height="{h+6}" fill="#2a1a08"/>'
    shot("frame",W_,W_,s,1).save(f"{OUT}/curtain_frame.webp",quality=94)
def red():
    shot("red",160,48,'<defs><linearGradient id="r" x1="0" y1="0" x2="0" y2="1"><stop offset="0" stop-color="#8c2034"/><stop offset=".6" stop-color="#b8324a"/><stop offset="1" stop-color="#96243a"/></linearGradient></defs><rect x="1" y="1" width="158" height="46" rx="5" fill="url(#r)" stroke="#5a1420" stroke-width="1.6"/><rect x="3" y="3" width="154" height="42" rx="3.5" fill="none" stroke="#ff9aa4" stroke-width="1" opacity=".35"/>',1).save(f"{OUT}/curtain_red.webp",quality=95)
if __name__=="__main__":
    with ThreadPoolExecutor(4) as ex: [f.result() for f in [ex.submit(scene_,n,p) for n in (False,True) for p in (False,True)]+[ex.submit(lamp),ex.submit(frame),ex.submit(red)]]
