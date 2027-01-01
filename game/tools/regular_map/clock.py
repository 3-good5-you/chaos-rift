"""python clock.py : the clock tower, the look of OPTIONS (user's pick 2026-12-27), into Godot/assets/regular, about 15 s, then --import.
clock_day.jpg / clock_phone_day.jpg   the left 3/4 by day       clock_night.jpg / clock_phone_night.jpg   the right 3/4 at night (the rift lies far left here)
clock_dial.webp    PROFILE: the tower's clock face with its light, 800 square, the face 292 in radius, the hole for your picture 181
clock_glass.webp   GAME: an hourglass, 640 x 480, its foot at 415       clock_bell.webp    SOUND: a bell, 700 x 600, hanging from the top
clock_swing.webp   TOUCH: the pendulum, 160 x 330, its pivot at (80, 4)
clock_gear.webp / clock_gear2.webp   a gold and a copper gear, 160 square, 74 in radius (they turn, so they are lit evenly)
clock_key.webp / clock_gold.webp / clock_red.webp   a plate: white enamel, gold (picked), red (RESET); nine-patch, 12 of shadow round it, margins 28
clock_board.webp   the board under questions and pickers (nine-patch, 24 of shadow round it, margins 84, a screw in each corner)
The floor rail lies at 1096 of 1200 (PC) and 680 of 720 (phone): RiftMenu.Clock.cs. Approved mockups: samples_shots/options/final (src/final.py)."""
from concurrent.futures import ThreadPoolExecutor
from bake import *
from stage import V
CN=1270; TF="C"
pt=lambda cx,cy,r,a:f"{cx+r*math.cos(a):.1f},{cy+r*math.sin(a):.1f}"
def gear(s,cx,cy,r,n,c,a=0,spokes=5,rim=.2):
    """A cast gear: teeth, a bright rim, spokes, a hub with a bolt."""
    dk=mix(c,"#120a06",.72); hi=mix(c,"#fff6d8",.55); th=r*.10; q=2*math.pi/n; d=""
    for i in range(n):
        b=a+i*q; d+=("M" if i==0 else "L")+" L".join((pt(cx,cy,r-th,b),pt(cx,cy,r,b+q*.14),pt(cx,cy,r,b+q*.40),pt(cx,cy,r-th,b+q*.54)))+" "
    ri=r*(1-rim)-th; hole=""
    for i in range(spokes):
        b=a+i*2*math.pi/spokes; w=2*math.pi/spokes; g_=.17; h=r*.30; hole+=f"M{pt(cx,cy,ri,b+g_)} A{ri:.1f},{ri:.1f} 0 0 1 {pt(cx,cy,ri,b+w-g_)} L{pt(cx,cy,h,b+w-g_*2.2)} A{h:.1f},{h:.1f} 0 0 0 {pt(cx,cy,h,b+g_*2.2)}Z "
    s.a(f'<path d="{d}Z {hole}" transform="translate(4,8)" fill="#02090e" opacity=".45" fill-rule="evenodd" filter="url(#b4)"/><path d="{d}Z {hole}" fill="{s.g(hi,c,mix(c,"#1a0c06",.42))}" stroke="{dk}" stroke-width="2" fill-rule="evenodd" stroke-linejoin="round"/>')
    for q_,w_,o_ in ((r-th*1.5,2.4,.75),(ri+r*.02,1.8,.5)): s.e(cx,cy,q_,q_,"none",hi,w_,o_)
    s.e(cx,cy,r*.19,r*.19,s.g(hi,mix(c,"#1a0c06",.35)),dk,2); s.e(cx,cy,r*.08,r*.08,s.g(mix(c,"#1a0c06",.5),hi),dk,1.6)
ROM="XII I II III IV V VI VII VIII IX X XI".split()
def dial(s,cx,cy,R,n=1,hole=.62):
    """The tower's clock face from the front: brass ring, white enamel, numerals; the middle stays free."""
    s.e(cx+4,cy+16,R+22,R+22,"#02090e",o=.6,fl="b14"); s.e(cx,cy,R+24,R+24,s.g("#fff0b8","#d99a2e","#7a4c12"),"#3a2206",2.4); s.e(cx,cy,R+13,R+13,"none","#fff6d4",2.4,o=.8); s.e(cx,cy,R+4,R+4,"#6a4210","#3a2206",1.6)
    s.e(cx,cy,R,R,s.rg((0,"#ffffff",1),(.8,"#fdf8ea",1),(1,"#e6d8b8",1)),"#8a6a34",1.4)
    for i in range(60): a=i*math.pi/30; s.d(f"M{pt(cx,cy,R*.965,a)} L{pt(cx,cy,R*(.90 if i%5==0 else .94),a)}",st="#2a2a34",sw=5 if i%5==0 else 1.8)
    z=R*.155
    for i,t in enumerate(ROM): a=i*30; s.a(f'<g transform="translate({cx},{cy}) rotate({a})"><text x="0" y="{-R*.735:.1f}" text-anchor="middle" style="font:700 {z:.0f}px {TF}" fill="#23232e">{t}</text></g>')
    s.e(cx,cy,R*hole+13,R*hole+13,s.g("#fff0b8","#d99a2e","#7a4c12"),"#3a2206",2); s.e(cx,cy,R*hole,R*hole,s.rg((0,"#2f8ea4",1),(1,"#0b2a38",1)),"#3a2206",2)
def wall_(n,ph=False):
    """ph: the phone's painting, 1600 x 720."""
    s=V(8); L=lambda a,b:b if n else a; br=L("#d9a040","#a8762c"); co=L("#c9764a","#8f4c30"); st_=L("#9fb0b8","#5a7480"); F,k_,C=(680,.44,1090) if ph else (1096,1,CN)
    s.q(-20,-20,1960,1240,L(s.g("#a9d6e2","#d8eef0","#bfe0e4") if not ph else s.g((0,"#a9d6e2"),(.3,"#d8eef0"),(.6,"#bfe0e4")),s.g((0,"#0a2a38"),(.5 if not ph else .28,"#15506a"),(1 if not ph else .56,"#0d3446"))))
    for x in range(-60,1960,240): s.q(x,40,3,F-60,L("#9fbcc6","#062230"),o=.55); s.q(x+3,40,2,F-60,L("#ffffff","#3a8098"),o=.5)
    if n: s.e(C,F*.43,700,F*.47,s.rg((0,"#5fc4d8",.42),(.55,"#2a8aa4",.20),(1,"#2a8aa4",0)))
    else: s.e(330*(.85 if ph else 1),F*.43,560,F*.55,s.rg((0,"#ffffff",.70),(1,"#ffffff",0)))
    bh=24 if not ph else 14; s.q(-20,-20,1960,20+bh,L(s.g("#b98a5a","#8a5c36"),s.g("#4a3a3a","#2a2026")),L("#5a3820","#0c0a10"),1.6); s.q(-20,bh,1960,7,s.g(mix(br,"#fff4cc",.5),br,mix(br,"#2a1406",.4)),mix(br,"#1a0c04",.65),1.2); s.q(-20,bh+7,1960,22,s.g((0,"#04141c",.4),(1,"#04141c",0)))
    # the gear train along the floor, half behind the cast rail
    cs=[br,co,st_]; x=-40; k=0; R_=(150,96,176,112,134,166,90,148); pr=None
    while x<2000:
        r=R_[k%8]*k_
        if pr: x+=(pr+r)*.955
        gear(s,x,F+32*k_+(0 if r>120*k_ else -34*k_),r,int(R_[k%8]/5.2),cs[k%3],k*.31,5 if r>120*k_ else 4); pr=r; k+=1
    s.q(-20,F,1960,130,L(s.g("#c79a6a","#96663e"),s.g("#3f3238","#1c161c")),L("#5a3820","#0a080c"),1.8)
    if not ph:                                                                # the wooden foot has raised panels
        for x in range(-110,1960,320): s.q(x,F+34,296,56,L(s.g("#b3834f","#a4733f"),s.g("#2c2228","#30262c")),L("#7a5230","#0e0a0e"),1.6,4); s.d(f"M{x+4},{F+88} h288",st=L("#e2bb8a","#5a4850"),sw=1.6,o=.7)
    s.q(-20,F-8,1960,14,s.g(mix(br,"#fff4cc",.6),br,mix(br,"#2a1406",.4)),mix(br,"#1a0c04",.65),1.6); s.q(-20,F+8,1960,16,s.g((0,"#04141c",.4),(1,"#04141c",0)))
    for x in range(30,1960,120): s.e(x,F-1,4.5,4.5,mix(br,"#fff4cc",.5),mix(br,"#1a0c04",.6),1.2)
    if n: s.q(-20,F-150*k_,1960,150*k_-8,s.g((0,"#0d3446",0),(1,"#07202c",.42)))
    return s.out()
def glasses(s,cx,b,k):
    """An hourglass: brass plates, turned posts, sand half run through."""
    h=350*k; y=b-h; dk="#3a2206"; M=s.g("#6e4410","#e0a53d","#fff3c4","#d08f2a","#7a4c12",x=1); P=lambda a,q:f"{cx+a*k:.1f},{y+q*k:.1f}"
    s.e(cx,b-h/2,330*k,240*k,s.rg((0,"#ffd98a",.42),(1,"#ffd98a",0))); s.e(cx,b+6,150*k,10*k,"#02090e",o=.6,fl="b8")
    for m in (-1,1): s.q(cx+m*108*k-9*k,y+20*k,18*k,h-40*k,M,dk,1.6,6); [s.q(cx+m*108*k-14*k,y+q*k,28*k,14*k,M,dk,1.4,5) for q in (52,168,284)]
    g=f"M{P(-78,30)} C{P(-84,110)} {P(-60,146)} {P(-11,170)} V{y+180*k:.1f} C{P(-60,204)} {P(-84,240)} {P(-78,320)} H{cx+78*k:.1f} C{P(84,240)} {P(60,204)} {P(11,180)} V{y+170*k:.1f} C{P(60,146)} {P(84,110)} {P(78,30)}Z"
    s.d(g,s.g("#bfeaf2","#e8fafc","#9fd2de"),"#4a8494",2.4,.62); sd=s.g("#ffe9a8","#f0b44a","#c98428")
    s.d(f"M{P(-66,104)} Q{P(0,120)} {P(66,104)} C{P(54,138)} {P(34,152)} {P(7,168)} H{cx-7*k:.1f} C{P(-34,152)} {P(-54,138)} {P(-66,104)}Z",sd,"#9a6420",1.2); s.d(f"M{P(0,168)} V{y+284*k:.1f}",st="#ffd67a",sw=4*k)
    s.d(f"M{P(-75,320)} C{P(-60,292)} {P(-26,262)} {P(0,256)} C{P(26,262)} {P(60,292)} {P(75,320)}Z",sd,"#9a6420",1.2); s.d(f"M{P(-60,44)} C{P(-64,100)} {P(-48,130)} {P(-26,146)}",st="#ffffff",sw=8*k,o=.65); s.d(f"M{P(-60,306)} C{P(-66,250)} {P(-52,222)} {P(-34,208)}",st="#ffffff",sw=6*k,o=.5)
    for q in (0,320): s.q(cx-138*k,y+q*k,276*k,30*k,M,dk,2,8); s.d(f"M{P(-130,q+7)} h{260*k:.0f}",st="#fff6d4",sw=2.4,o=.8)
def bell(s,cx,y,k):
    dk="#3a2206"; M=s.g("#6e4410","#e0a53d","#fff3c4","#d08f2a","#7a4c12","#c98a2c","#5a3408",x=1); P=lambda a,b:f"{cx+a*k:.1f},{y+b*k:.1f}"
    s.e(cx,y+210*k,330*k,250*k,s.rg((0,"#ffd98a",.45),(1,"#ffd98a",0))); s.q(cx-13*k,48,26*k,y-40,s.g("#6a4a3a","#c0906a","#4a2e22",x=1),dk,1.6); s.q(cx-46*k,y-14*k,92*k,30*k,M,dk,2,8)
    s.e(cx,y+312*k,34*k,34*k,s.g("#e8c070","#6a4210"),dk,2)
    s.d(f"M{P(-50,14)} C{P(-112,40)} {P(-108,120)} {P(-122,190)} C{P(-132,240)} {P(-168,262)} {P(-182,292)} H{cx+182*k:.1f} C{P(168,262)} {P(132,240)} {P(122,190)} C{P(108,120)} {P(112,40)} {P(50,14)}Z",M,dk,2.4)
    s.d(f"M{P(-182,292)} Q{P(0,322)} {P(182,292)} L{P(176,276)} Q{P(0,304)} {P(-176,276)}Z",s.g("#fff0b8","#a8701e"),dk,1.6)
    for q,w in ((70,104),(84,107),(206,125),(220,129)): s.d(f"M{P(-w,q)} Q{P(0,q+16)} {P(w,q)}",st="#5a3408",sw=2.4*k,o=.8)
    s.d(f"M{P(-70,40)} C{P(-92,100)} {P(-84,170)} {P(-104,236)}",st="#fffbe6",sw=10*k,o=.5)

def scene_(n,ph):
    w,h,z=(1600,720,1.25) if ph else (1920,1200,1); im=shot(f"clk{int(n)}{int(ph)}",w,h,wall_(n,ph),z)
    jpg(im.crop((im.width//4,0,im.width,im.height) if n else (0,0,im.width*3//4,im.height)),"clock_"+("phone_" if ph else "")+("night" if n else "day"))
def save(name,w,h,body,k=1,q=94): shot(name,w,h,body,k).save(f"{OUT}/{name}.webp",quality=q)
def face():
    s=V(8); s.e(400,408,398,392,s.rg((0,"#ffe6a8",.55),(.6,"#ffce7a",.22),(1,"#ffce7a",0))); dial(s,400,400,292); save("clock_dial",800,800,s.out())
def sand(): s=V(8); glasses(s,320,415,1); save("clock_glass",640,480,s.out())
def ring(): s=V(8); bell(s,350,100,1.05); save("clock_bell",700,600,s.out())
def swing():
    s=V(8); M=s.g("#8a5a14","#f3cf78","#fff6d4","#d08f2a","#7a4c12",x=1); cx,y=80,4
    s.q(cx-6,y,12,210,M,"#3a2206",1.6); s.e(cx+3,y+250,66,66,"#02090e",o=.45,fl="b8"); s.e(cx,y+242,66,66,s.g("#fff0b8","#d99a2e","#8a5614"),"#3a2206",2.2); s.e(cx,y+242,54,54,s.rg((0,"#fff6d4",1),(.7,"#eab650",1),(1,"#c98a2c",1)),"#8a5a14",1.6); s.e(cx,y+242,20,20,M,"#6a4210",1.6); s.q(cx-5,y+306,10,16,M,"#3a2206",1.4,3)
    save("clock_swing",160,330,s.out(),1.25)
def wheel(name,c):
    s=V(8); gear(s,80,80,74,18,c,.05,5,.2); o=s.out(); o=o[o.index("<defs>") if "<defs>" in o[:7] else 0:]
    save(name,160,160,o.replace('transform="translate(4,8)" fill="#02090e" opacity=".45"','transform="translate(0,0)" fill="#02090e" opacity="0"'),1.25)
LG=lambda i,*c:f'<linearGradient id="{i}" x1="0" y1="0" x2="0" y2="1">'+"".join(f'<stop offset="{k/(len(c)-1)}" stop-color="{q}"/>' for k,q in enumerate(c))+"</linearGradient>"
GD=LG("gdH","#fff0b8","#eeb94c","#c98a2c")
def plate(name,*c,rim="#8a5a14"): save(name,184,100,f'<defs>{GD}{LG("en",*c)}</defs><rect x="15" y="20" width="160" height="76" rx="10" fill="#04060e" opacity=".45" filter="url(#b4)"/><rect x="12" y="12" width="160" height="76" rx="10" fill="url(#gdH)" stroke="#3a2206" stroke-width="2"/><rect x="17" y="17" width="150" height="66" rx="6" fill="url(#en)" stroke="{rim}" stroke-width="1.6"/>',1,97)
def board():
    w=400; x=y=24; W_=w-48; s=f'<defs>{GD}{LG("bd","#fffdf6","#f8f0dc","#ecdfc0")}</defs><rect x="28" y="36" width="{W_}" height="{W_}" rx="22" fill="#000" opacity=".5" filter="url(#b8)"/><rect x="{x}" y="{y}" width="{W_}" height="{W_}" rx="22" fill="url(#gdH)" stroke="#3a2206" stroke-width="2.4"/><rect x="{x+6}" y="{y+6}" width="{W_-12}" height="{W_-12}" rx="17" fill="none" stroke="#fff6d4" stroke-width="2" opacity=".8"/><rect x="{x+15}" y="{y+15}" width="{W_-30}" height="{W_-30}" rx="11" fill="url(#bd)" stroke="#8a5a14" stroke-width="2"/>'
    s+="".join(f'<circle cx="{X}" cy="{Y}" r="8.5" fill="url(#gdH)" stroke="#4a2e08" stroke-width="1.6"/><path d="M{X-5},{Y-3} l10,6" stroke="#4a2e08" stroke-width="2.2"/>' for X in (x+38,x+W_-38) for Y in (y+38,y+W_-38)); save("clock_board",w,w,s,1,95)
if __name__=="__main__":
    jobs=[(scene_,n,p) for n in (False,True) for p in (False,True)]+[(face,),(sand,),(ring,),(swing,),(wheel,"clock_gear","#e0a53d"),(wheel,"clock_gear2","#c9764a"),(plate,"clock_key","#fffdf6","#f4ead2","#ddcda6"),(plate,"clock_gold","#fff0b8","#eeb94c","#c98a2c"),(board,)]
    with ThreadPoolExecutor(5) as ex: [f.result() for f in [ex.submit(*j) for j in jobs]+[ex.submit(plate,"clock_red","#f2685c","#cf3a34","#9c2024",rim="#6a1418")]]
