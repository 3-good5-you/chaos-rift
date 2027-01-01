"""python shrine.py : the hall of the stone tablets, YOUR DECKS + the DECK BUILDER (user's pick 2026-12-26), into Godot/assets/regular, about 10 s, then --import.
shrine_day.jpg / shrine_phone_day.jpg       the left 3/4 by day       shrine_night.jpg / shrine_phone_night.jpg   the right 60 % at night
stone_day.webp / stone_night.webp           the tablet (nine-patch, 24 of shadow round it, margins 84)
plate_day.webp                              the flat stone of the search bar and the filters (nine-patch, 16 of shadow, margins 44)
plate_gold.webp                             the picked choice on it (nine-patch, margins 12)      signs.webp   the six attributes as printed on the cards (DARK LIGHT EARTH WATER FIRE WIND)
Only the wall between the band and the step may stretch: band 60 high, step 138 (PC, of 1200) and 40 / 130 (phone, of 720): RiftMenu.Shrine.cs.
Approved mockups: samples_shots/decks/screens (src/third.py)."""
from concurrent.futures import ThreadPoolExecutor
from bake import *
from pen import Sc
import ten
PL.DEFS=PL.DEFS.replace("0.46 0 0 0 -.20","0.20 0 0 0 -.09").replace("0.34 0 0 0 -.155","0.15 0 0 0 -.07")   # calmer brush marks: large quiet walls
DF='''<linearGradient id="ray" x1="0" y1="0" x2="0" y2="1"><stop offset="0" stop-color="#fffce8" stop-opacity=".75"/><stop offset="1" stop-color="#fffce8" stop-opacity="0"/></linearGradient>
<filter id="w30" filterUnits="userSpaceOnUse" x="-100" y="-100" width="2120" height="1400"><feGaussianBlur stdDeviation="30"/></filter>
<linearGradient id="slab" x1="0" y1="0" x2="1" y2="1"><stop offset="0" stop-color="#8d86ac"/><stop offset=".45" stop-color="#676088"/><stop offset="1" stop-color="#6e5468"/></linearGradient>
<linearGradient id="face" x1="0" y1="0" x2="0" y2="1"><stop offset="0" stop-color="#1d1f4c"/><stop offset=".6" stop-color="#24255a"/><stop offset="1" stop-color="#3a2c50"/></linearGradient>
<linearGradient id="slabL" x1="0" y1="0" x2="1" y2="1"><stop offset="0" stop-color="#f4dfb0"/><stop offset=".5" stop-color="#d9b77c"/><stop offset="1" stop-color="#bd9658"/></linearGradient>
<linearGradient id="faceL" x1="0" y1="0" x2="0" y2="1"><stop offset="0" stop-color="#fdf6e4"/><stop offset="1" stop-color="#f3e3c0"/></linearGradient>
<linearGradient id="gd" x1="0" y1="0" x2="1" y2="1"><stop offset="0" stop-color="#ffe9a8"/><stop offset=".5" stop-color="#e0a53d"/><stop offset="1" stop-color="#b87c22"/></linearGradient>'''
def hall(n,w,h,led,k):
    s=Sc(n,72,"#f6e8cc"); top=46*k; rh=118*k; ink="#8a6a40"
    with ten.G(s):
        s.q(-20,-20,w+40,h+40,s.g((0,"#eed8ac"),(.55,"#f6e8c8"),(1,"#e2c898"))); j=0; y=top
        while y<led:
            x=-60-(j%2)*110*k
            while x<w: b=s.r.uniform(200,270)*k; s.q(x+2,y+2,b-4,rh-4,mix("#efdcb4",s.r.choice(["#fff4d8","#d8b880"]),s.r.uniform(.05,.32)),"none",0,5,.55); s.d(f"M{x},{y} h{b:.0f} v{rh:.0f}",ink="#b8955e",w=1.6*k,o=.42); x+=b
            y+=rh; j+=1
        for _ in range(int(26*k)): x,y=s.r.uniform(0,w),s.r.uniform(top,led); s.d(f"M{x:.0f},{y:.0f} l{s.r.uniform(-14,14):.0f},{s.r.uniform(12,30):.0f} l{s.r.uniform(-10,16):.0f},{s.r.uniform(8,22):.0f}",ink="#a07c48",w=1.3,o=.35)
        s.q(-20,-20,w+40,20+top,s.g((0,"#c4965c"),(1,"#ecd09a")),ink,2.2); z=44*k
        for i in range(int(w/z)+1): x=i*z; s.p([(x+5*k,top-13*k),(x+z/2,8*k),(x+z-5*k,top-13*k)],["#3f8aa4","#c25a42","#e6b84c"][i%3],"#7a5630",1.1)
        s.q(-20,top-7*k,w+40,8*k,"#e6b84c",ink,1.4); s.q(-20,top+1*k,w+40,5*k,"#3f8aa4",ink,1)
        s.q(-20,led,w+40,h-led+30,s.g((0,"#e8cd98"),(.2,"#d8b67c"),(1,"#a67e4e")),ink,2.2)
        for i in range(int(w/(190*k))+1): s.d(f"M{i*190*k-40*k:.0f},{led+16*k:.0f} V{h}",ink="#8a6438",w=1.8,o=.3)
        s.q(-20,led-9*k,w+40,20*k,"#fbecc4",ink,1.8)
    if not n: s.a(f'<g filter="url(#w30)"><path d="M{w*.13:.0f},0 h{w*.12:.0f} L{w*.10:.0f},{h} h{-w*.2:.0f}Z M{w*.31:.0f},0 h{w*.08:.0f} L{w*.30:.0f},{h} h{-w*.13:.0f}Z" fill="url(#ray)"/></g><rect width="{w}" height="{led-8*k}" fill="#fffaf0" opacity=".26"/>')
    else: s.a(f'<rect width="{w}" height="{h}" fill="#0b0f3a" opacity=".42"/><rect y="{led-9*k}" width="{w}" height="{h-led+20}" fill="#0b0f3a" opacity=".22"/>')
    return f"<defs>{DF}</defs>"+s.out()
def scene_(n,ph):
    w,h,led,k,z=(1600,720,590,.66,1.25) if ph else (1920,1200,1062,1,1); im=shot(f"shr{int(n)}{int(ph)}",w,h,hall(n,w,h,led,k),z); jpg(im.crop((int(im.width*.4),0,im.width,im.height) if n else (0,0,im.width*3//4,im.height)),"shrine_"+("phone_" if ph else "")+("night" if n else "day"))
def stone(n):
    a,b,pad,r,f=(568,970,24,34,17) if n else (464,930,24,34,17); x=y=pad; R=random.Random(9)
    p=lambda i,c=0:f'M{x+i},{y+b-(i if c else 0)} V{y+r+i} Q{x+i},{y+i} {x+r+i},{y+i} H{x+a-r-i} Q{x+a-i},{y+i} {x+a-i},{y+r+i} V{y+b-(i if c else 0)}Z'
    c=(("#1c1a38","#100e26","slab","#17152e",("#3a3660","#a8a0c4"),"#c4bcdc","face","#121028","#7a74a4","#d9a850") if n else ("#8a6638","#5c4020","slabL","#6e4e28",("#9c7a4a","#fff4d8"),"#fff6dc","faceL","#8a6638","#fffaf0","#c08a30"))
    s=f'<defs>{DF}</defs><ellipse cx="{x+a/2}" cy="{y+b}" rx="{a*.5}" ry="13" fill="{"#05061c" if n else "#5a3c18"}" opacity=".7" filter="url(#b8)"/><g filter="url(#pt)"><path d="{p(0)}" transform="translate(9,4)" fill="{c[0]}" stroke="{c[1]}" stroke-width="2"/><path d="{p(0)}" fill="url(#{c[2]})" stroke="{c[3]}" stroke-width="2"/>'
    for _ in range(150): e=R.random()*2*(a+b); q=R.uniform(3,f-3); X,Y=(x+e,y+q) if e<a else (x+a-q,y+e-a) if e<a+b else (x+q,y+e-a-b) if e<a+2*b else (x+e-a-2*b,y+b-q); s+=f'<ellipse cx="{X:.0f}" cy="{Y:.0f}" rx="{R.uniform(1.2,4):.1f}" ry="{R.uniform(1,2.4):.1f}" fill="{R.choice(c[4])}" opacity=".5"/>'
    s+=f'<path d="{p(2.5)}" fill="none" stroke="{c[5]}" stroke-width="1.8" opacity=".7"/><path d="{p(f,1)}" fill="url(#{c[6]})" stroke="{c[7]}" stroke-width="3.5"/><path d="{p(f+3,1)}" fill="none" stroke="{c[8]}" stroke-width="1.2" opacity=".6"/><path d="{p(f+9,1)}" fill="none" stroke="{c[9]}" stroke-width="2" opacity=".9"/></g>'
    shot(f"st{int(n)}",a+2*pad,b+2*pad,s).save(f"{OUT}/stone_{'night' if n else 'day'}.webp",quality=92)
def plate():
    w,h,m,rx,f=600,240,16,14,8
    s=f'<defs>{DF}</defs><rect x="{m+3}" y="{m+7}" width="{w}" height="{h}" rx="{rx}" fill="#4a3010" opacity=".5" filter="url(#b4)"/><rect x="{m}" y="{m}" width="{w}" height="{h}" rx="{rx}" fill="url(#slabL)" stroke="#6e4e28" stroke-width="2"/><rect x="{m+1.6}" y="{m+1.6}" width="{w-3.2}" height="{h-3.2}" rx="{rx-1}" fill="none" stroke="#fff6dc" stroke-width="1.2" opacity=".7"/><rect x="{m+f}" y="{m+f}" width="{w-2*f}" height="{h-2*f}" rx="{rx*.6}" fill="url(#faceL)" stroke="#8a6638" stroke-width="2"/><rect x="{m+f+4}" y="{m+f+4}" width="{w-2*f-8}" height="{h-2*f-8}" rx="{rx*.45}" fill="none" stroke="#c08a30" stroke-width="1.2" opacity=".75"/>'
    shot("plate",w+2*m,h+2*m,s,1).save(f"{OUT}/plate_day.webp",quality=94)
    shot("gold",160,48,f'<defs>{DF}</defs><rect x="1" y="1" width="158" height="46" rx="7" fill="url(#gd)" stroke="#6a4508" stroke-width="1.6"/><rect x="4" y="4" width="152" height="40" rx="5" fill="none" stroke="#fff0c0" stroke-width="1" opacity=".7"/>',1).save(f"{OUT}/plate_gold.webp",quality=94)
def signs():
    from PIL import ImageDraw
    C={}; [C.update({c["idx"]:c for c in json.load(open(f"{ROOT}/{f}",encoding="utf-8"))}) for f in ("../remake/data/cards.json",)]
    o=Image.new("RGBA",(6*96,96))
    for k,a in enumerate(("DARK","LIGHT","EARTH","WATER","FIRE","WIND")):
        i=min(i for i,c in C.items() if c.get("attribute")==a and c.get("frame")=="Normal" and os.path.exists(f"{ROOT}/Godot/cards/hd/{i}.jpg")); im=Image.open(f"{ROOT}/Godot/cards/hd/{i}.jpg").convert("RGB").resize((813,1185)).crop((681,52,751,122)).resize((96,96),Image.LANCZOS)
        m=Image.new("L",(384,384)); ImageDraw.Draw(m).ellipse((6,6,378,378),fill=255); o.paste(im,(k*96,0),m.resize((96,96),Image.LANCZOS))
    o.save(f"{OUT}/signs.webp",quality=95)
if __name__=="__main__":
    with ThreadPoolExecutor(5) as ex: [f.result() for f in [ex.submit(scene_,n,p) for n in (False,True) for p in (False,True)]+[ex.submit(stone,n) for n in (False,True)]+[ex.submit(plate),ex.submit(signs)]]
