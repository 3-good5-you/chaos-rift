"""python champions.py : the hall of champions, the look of RECORDS (user's pick 2026-12-27), into Godot/assets/regular, about 15 s, then --import.
champions_day.jpg / champions_phone_day.jpg   the left 3/4 by day       champions_night.jpg / champions_phone_night.jpg   the right 60 % at night (both tabs)
champions_niche.webp / champions_phone_niche.webp   ACHIEVEMENTS only: the lit niche, the shelf and two cups, 1000 wide, its middle in the middle; the shelf at 640 (phone 400)
champions_key.webp      the quiet button (nine-patch, 12 of shadow round it, margins 24)
champions_paper.webp    the award sheet of a question (nine-patch, 24 of shadow round it, margins 60)
The step starts at 1070 of 1200 (PC) and 604 of 720 (phone): RiftMenu.Champions.cs. Ribbons, medals, rows and the screen are drawn by the game.
Approved mockups: samples_shots/records/final (src/final.py)."""
from concurrent.futures import ThreadPoolExecutor
import inspect
from bake import *
from stage import V
CXN=1550
def cup(s,x,y,h,n,seed=0):
    """A gold cup standing at y, h high: turned metal, bright on the left, a dark core, a warm rim of light."""
    k=h/300; P=lambda a,b:f"{x+a*k:.1f},{y-b*k:.1f}"; dk="#4a2c08"
    M=s.g("#6e4410","#e9b64c","#fff3c4","#d99a2e","#8a5614","#c98a2c","#f3cf78","#7a4c12",x=1); s.e(x,y+4*k,92*k,11*k,"#04140e",o=.55,fl="b8")
    for m in (-1,1):
        d=f"M{P(m*74,262)} C{P(m*150,268)} {P(m*150,170)} {P(m*52,150)}"; s.d(d,st=dk,sw=17*k); s.d(d,st="#c98a2c",sw=13*k); s.d(d,st="#ffe9a8",sw=4*k,o=.85)
    s.d(f"M{P(-62,0)} H{x+62*k:.1f} L{P(54,34)} H{x-54*k:.1f}Z",s.g("#2c1a12","#6a4028","#8a5a38","#3a2216",x=1),"#1a0e08",1.6)
    s.q(x-26*k,y-25*k,52*k,15*k,s.g("#ffe9a8","#b87c22"),dk,1)
    s.d(f"M{P(-40,34)} H{x+40*k:.1f} C{P(34,52)} {P(12,56)} {P(11,84)} C{P(11,98)} {P(24,104)} {P(24,112)} H{x-24*k:.1f} C{P(-24,104)} {P(-11,98)} {P(-11,84)} C{P(-12,56)} {P(-34,52)} {P(-40,34)}Z",M,dk,1.8)
    s.d(f"M{P(-84,286)} C{P(-84,190)} {P(-62,124)} {P(0,108)} C{P(62,124)} {P(84,190)} {P(84,286)}Z",M,dk,2)
    s.e(x,y-286*k,84*k,13*k,s.g("#8a5614","#fff0b8","#b87c22",x=1),dk,1.8); s.e(x,y-285*k,72*k,8.5*k,s.g("#5a3608","#a8701e"))
    s.d(f"M{P(-58,262)} C{P(-58,196)} {P(-44,150)} {P(-22,132)}",st="#fffbe6",sw=9*k,o=.55)
    r=30*k; cx_,cy_=x,y-205*k; st=" ".join(f"{cx_+(r if i%2==0 else r*.42)*math.sin(i*math.pi/5):.1f},{cy_-(r if i%2==0 else r*.42)*math.cos(i*math.pi/5):.1f}" for i in range(10)); s.a(f'<polygon points="{st}" fill="#fff0b4" stroke="#8a5614" stroke-width="{2*k:.1f}"/>')
def leaf(s,x,y,l,a,c1,c2):
    s.a(f'<g transform="translate({x:.1f},{y:.1f}) rotate({a:.0f})"><path d="M0,0 C{l*.25:.1f},{-l*.26:.1f} {l*.75:.1f},{-l*.24:.1f} {l},0 C{l*.75:.1f},{l*.24:.1f} {l*.25:.1f},{l*.26:.1f} 0,0Z" fill="{c1}" stroke="{mix(c2,"#02140c",.45)}" stroke-width="1"/><path d="M{l*.08:.1f},0 H{l*.9:.1f}" stroke="{mix(c1,"#ffffff",.4)}" stroke-width="1.2" opacity=".7"/></g>')
def garland(s,x0,x1,y,dip,n):
    N=int((x1-x0)/11)
    for i in range(N+1):
        t=i/N; x=x0+(x1-x0)*t; yy=y+dip*4*t*(1-t); a=math.degrees(math.atan2(dip*4*(1-2*t),x1-x0)); fl=0 if t<.5 else 180
        for q in (-34,34,0): c=s.r.choice(["#2f7d4c","#3f9458","#59a866","#2a6c48"]); c=mix(c,"#123a3c",.42) if n else c; leaf(s,x,yy+s.r.uniform(-3,3),s.r.uniform(27,35),a+q+fl+s.r.uniform(-8,8),c,"#1c5434")
        if i%5==2: s.e(x+s.r.uniform(-4,4),yy+s.r.uniform(-7,7),4.6,4.6,"#e8b448" if not n else "#b98a3c","#6a4508",1)
def rosette(s,x,y,r,n):
    g="#e8b448" if not n else "#c0924a"
    for i in range(8): a=i*math.pi/4; s.e(x+math.cos(a)*r*.62,y+math.sin(a)*r*.62,r*.4,r*.4,s.g(mix(g,"#fff4cc",.5),mix(g,"#5a3a08",.25)),mix(g,"#3a2008",.6),1.1)
    s.e(x,y,r*.42,r*.42,s.g("#fff6d0",g),mix(g,"#3a2008",.6),1.2)
def wall_(n):
    s=V(8); gd="#dba845" if not n else "#b98a3c"; L=lambda a,b:b if n else a
    s.q(-20,-20,1960,1100,s.g("#062f26","#0d5140","#0a4034") if n else s.g("#cfe3cf","#e3efdd","#d3e6d2"))
    # silk stripes, wide and quiet
    for x in range(-20,1940,120): s.q(x,40,60,1036,L("#b3d3b8","#17705a"),o=L(.30,.26)); s.q(x+58,40,2,1036,L("#8fbb98","#2b8d72"),o=.35)
    if n: s.e(CXN,360,520,460,s.rg((0,"#3aa884",.75),(.5,"#1c7a5e",.45),(1,"#1c7a5e",0)))
    # the marble step in front
    s.q(-20,1078,1960,150,s.g("#dfe6dc","#b8c4b4") if not n else s.g("#1a5a4a","#0c362c")); s.q(-20,1070,1960,14,s.g("#ffffff","#d0d8c8") if not n else s.g("#4aa088","#1a5a4a"),L("#7a8a74","#042018"),1.2); s.q(-20,1084,1960,6,s.g(mix(gd,"#fff4cc",.4),mix(gd,"#4a2c08",.3)))
    s.q(-20,1090,1960,18,s.g((0,"#0a2a20",.28),(1,"#0a2a20",0)))
    # cornice and laurel
    s.q(-20,-20,1960,46,s.g("#ffffff","#e4e8da") if not n else s.g("#2f8a72","#125040"),L("#8a9a80","#042018"),1.4); s.q(-20,26,1960,9,s.g(mix(gd,"#fff4cc",.45),mix(gd,"#4a2c08",.3)),mix(gd,"#3a2008",.6),1)
    s.q(-20,35,1960,26,s.g((0,"#0a2a20",.30),(1,"#0a2a20",0)))
    if not n:
        s.q(0,70,1920,1000,"#fbfff6",o=.26)
    return s.out()
def niche_():
    s=V(8); n=True
    # the lit niche in the wall
    x,y,w,b=CXN-195,96,390,640; arch=lambda d:f"M{x-d},{b} V{y+195} A{195+d},{195+d} 0 0 1 {x+w+d},{y+195} V{b}Z"
    s.e(CXN,400,420,430,s.rg((0,"#ffe09a",.5),(.6,"#e8b45a",.18),(1,"#e8b45a",0)))
    s.d(arch(34),s.g("#f6eeda","#c9bfa4"),"#3a3420",2); s.d(arch(22),"none","#a89a78",1.6); s.d(arch(12),s.g("#ffe9a8","#b87c22"),"#4a2e08",1.6); s.d(arch(0),s.g("#0a3a30","#12604a","#1a7a5c"),"#042018",2)
    s.a(f'<clipPath id="nich"><path d="{arch(0)}"/></clipPath><g clip-path="url(#nich)">'); s.e(CXN,330,250,330,s.rg((0,"#fff2c0",.95),(.4,"#ffd67a",.55),(1,"#ffce6a",0)))
    for i in range(-6,7): s.d(f"M{CXN},{y+215} L{CXN+i*62-20},{y-90} H{CXN+i*62+20}Z","#fff4cc",o=.10)
    s.a("</g>"); s.q(CXN-26,y-44,52,66,s.g("#fff6e0","#c9bfa4"),"#3a3420",1.6,4)
    # the marble shelf with two cups
    s.q(1040,b,1020,34,s.g("#fffaf0","#d8d0bc"),"#4a4430",1.6); s.q(1040,b+34,1020,9,s.g("#ffe9a8","#a8701e"),"#4a2e08",1); s.q(1040,b+43,1020,26,s.g((0,"#02140e",.55),(1,"#02140e",0)))
    for r_ in range(9): q=s.r.uniform(1170,1880); s.d(f"M{q:.0f},{b+4} q{s.r.uniform(8,30):.0f},8 {s.r.uniform(20,60):.0f},{s.r.uniform(14,26):.0f}",st="#a8a08c",sw=1.3,o=.5)
    s.a('<g opacity=".95">'); [garland(s,1190+i*250,1440+i*250,b+50,34,n) for i in range(-1,4)]; [rosette(s,1190+i*250,b+50,17,n) for i in range(4)]; s.a("</g>")
    cup(s,CXN-228,642,186,1); cup(s,CXN+228,642,186,1)
    return s.out()

# the phone's own: the same hall, 1600 x 720
def phone(f,*swap):
    s=inspect.getsource(f).replace("def "+f.__name__,"def "+f.__name__+"ph")
    for a,b in swap: assert a in s,a; s=s.replace(a,b)
    exec(s,globals())
phone(wall_,("1960,1100,s.g(\"#062f26\"","1960,630,s.g(\"#062f26\""),("s.q(-20,1078,1960,150","s.q(-20,612,1960,130"),("s.q(-20,1070,1960,14","s.q(-20,604,1960,12"),("s.q(-20,1084,1960,6","s.q(-20,616,1960,5"),("s.q(-20,1090,1960,18","s.q(-20,621,1960,14"),("40,60,1036","40,60,570"),("40,2,1036","40,2,570"),("70,1920,1000","70,1920,534"),("CXN,360,520,460","1280,220,420,330"))
phone(niche_,("CXN-195,96,390,640","CXN-140,76,280,400"),("y+195","y+140"),("195+d","140+d"),("CXN,400,420,430","CXN,240,330,300"),("CXN,330,250,330","CXN,190,190,240"),("b,1020,34,","b,1020,24,"),("b+34,1020,9","b+24,1020,7"),("b+43,1020,26","b+31,1020,20"),("y-44,52,66","y-38,52,50"),
    ("s.a('<g opacity=\".95\">'); [garland(s,1190+i*250,1440+i*250,b+50,34,n) for i in range(-1,4)]; [rosette(s,1190+i*250,b+50,17,n) for i in range(4)]; s.a(\"</g>\")","pass"),("b+4} q{s.r.uniform(8,30):.0f},8 {s.r.uniform(20,60):.0f},{s.r.uniform(14,26):.0f}","b+3} q{s.r.uniform(8,30):.0f},5 {s.r.uniform(20,60):.0f},{s.r.uniform(9,17):.0f}"),("CXN-228,642,186","CXN-188,404,136"),("CXN+228,642,186","CXN+188,404,136"))
def scene_(n,ph):
    w,h,z=(1600,720,1.25) if ph else (1920,1200,1); im=shot(f"chm{int(n)}{int(ph)}",w,h,f"{(wall_ph if ph else wall_)(n)}",z)
    jpg(im.crop((int(im.width*.4),0,im.width,im.height) if n else (0,0,im.width*3//4,im.height)),"champions_"+("phone_" if ph else "")+("night" if n else "day"))
def niches(ph):
    h=540 if ph else 830; shot(f"chn{int(ph)}",1000,h,f'<g transform="translate({500-CXN},0)">{(niche_ph if ph else niche_)()}</g>',1.25 if ph else 1).save(f"{OUT}/champions_{'phone_' if ph else ''}niche.webp",quality=92)
IV='<linearGradient id="iv" x1="0" y1="0" x2="0" y2="1"><stop offset="0" stop-color="#fffdf4"/><stop offset=".5" stop-color="#f1e8d0"/><stop offset="1" stop-color="#dccfae"/></linearGradient><linearGradient id="pp" x1="0" y1="0" x2="0" y2="1"><stop offset="0" stop-color="#fffdf4"/><stop offset="1" stop-color="#f8eed2"/></linearGradient>'
def key(): shot("chk",184,80,f'<defs>{IV}</defs><rect x="14" y="18" width="160" height="56" rx="8" fill="#02140e" opacity=".45" filter="url(#b4)"/><rect x="12" y="12" width="160" height="56" rx="8" fill="url(#iv)" stroke="#8a7a50" stroke-width="1.8"/><rect x="19" y="19" width="146" height="42" rx="4" fill="none" stroke="#c9a04a" stroke-width="1.8"/>').save(f"{OUT}/champions_key.webp",quality=95)
def paper(): shot("chp",348,348,f'<defs>{IV}</defs><rect x="28" y="34" width="300" height="300" fill="#000" opacity=".5" filter="url(#b8)"/><rect x="24" y="24" width="300" height="300" rx="6" fill="url(#pp)" stroke="#6a4508" stroke-width="2"/><rect x="37" y="37" width="274" height="274" rx="2" fill="none" stroke="#e0a53d" stroke-width="5"/><rect x="46" y="46" width="256" height="256" fill="none" stroke="#c98a2c" stroke-width="1.5"/>').save(f"{OUT}/champions_paper.webp",quality=95)
if __name__=="__main__":
    with ThreadPoolExecutor(4) as ex: [f.result() for f in [ex.submit(scene_,n,p) for n in (False,True) for p in (False,True)]+[ex.submit(niches,p) for p in (False,True)]+[ex.submit(key),ex.submit(paper)]]
