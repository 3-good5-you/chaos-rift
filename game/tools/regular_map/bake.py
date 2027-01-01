"""python bake.py [name ...] : paints the REGULAR duel screens into Godot/assets/regular (about half a minute for all).
<place>_day.jpg   the left 3/4 of the scene in daylight    <place>_night.jpg   its right half at night (one drawing, so they line up)
rail_<place>.webp what the rival stands behind on the pick screen
wall_day / wall_night.jpg   the poster wall, and the same wall at night under a lamp (RANDOM)
posters.webp      every rival's poster without its words, 7 to a row (order: ORDER, the same as RegularMap.Order in the game)
random.webp       RANDOM's big poster. Which rival lives where: RiftMenu.Places.cs, samples_shots/regular/PLACES.md."""
import sys,subprocess
from concurrent.futures import ThreadPoolExecutor
from kit import *
import places as PL, pen, ten, wall
OUT=ROOT+"/Godot/assets/regular"; EDGE=r"C:\Program Files (x86)\Microsoft\Edge\Application\msedge.exe"
HEAD=f'''<meta charset=utf8><style>@font-face{{font-family:C;src:url({G}/fonts/Cinzel.ttf);font-weight:400 900}}body{{margin:0;background:transparent}}svg{{font-family:C;font-weight:700;display:block}}</style>'''
F="".join(f'<filter id="b{n}" x="-50%" y="-50%" width="200%" height="200%"><feGaussianBlur stdDeviation="{n}"/></filter>' for n in (2,4,8,14,30,60))+'''<filter id="ds" x="-20%" y="-20%" width="150%" height="150%"><feDropShadow dx="4" dy="5" stdDeviation="4" flood-color="#000" flood-opacity=".5"/></filter>
<filter id="grain" x="0" y="0" width="100%" height="100%"><feTurbulence type="fractalNoise" baseFrequency=".035 .05" numOctaves="5" seed="3"/><feColorMatrix values="0 0 0 0 .18  0 0 0 0 .13  0 0 0 0 .1  1.5 0 0 0 -.62"/></filter>
<filter id="ngt" x="0" y="0" width="100%" height="100%" color-interpolation-filters="sRGB"><feColorMatrix values=".26 .06 .02 0 .02  .06 .24 .05 0 .03  .10 .16 .22 0 .10  0 0 0 1 0"/></filter>'''
def shot(name,w,h,body,k=1):
    f=TMP+"/"+name; open(f+".html","w",encoding="utf-8").write(HEAD+f'<svg xmlns="http://www.w3.org/2000/svg" width="{w*k}" height="{h*k}" viewBox="0 0 {w} {h}"><defs>{F}{PL.DEFS}{wall.DEFS}</defs>{body}</svg>')
    subprocess.run([EDGE,"--headless=new","--disable-gpu","--allow-file-access-from-files","--user-data-dir="+f+"_e","--hide-scrollbars","--default-background-color=00000000",f"--window-size={int(w*k)},{int(h*k)}","--virtual-time-budget=6000",f"--screenshot={f}.png","file:///"+(f+".html").replace(" ","%20")],stdout=subprocess.DEVNULL,stderr=subprocess.DEVNULL,timeout=120)
    return Image.open(f+".png")
def jpg(im,name): im.convert("RGB").save(f"{OUT}/{name}.jpg",quality=90,subsampling=0)
SCENES=dict(city=lambda n:PL.city(-20,1960,1795,840,n),coast=lambda n:PL.sea(-20,1960,1315 if n else 634,624,n,845,moon=324 if n else 348,lf=.905),
    academy=ten.academy,town=ten.town,temple=ten.temple,castle=ten.castle,swamp=ten.swamp,volcano=ten.volcano,peaks=ten.peaks,fair=ten.fair,haunted=ten.haunted,crystal=ten.crystal)
def scene(k):
    for n in (False,True): im=shot(f"{k}{int(n)}",1920,1200,SCENE_SVG[k,n]); jpg(im.crop((960,0,1920,1200)) if n else im.crop((0,0,1440,1200)),f"{k}_{'night' if n else 'day'}")
# ---- ledges: kind, top light -> dark, face light -> dark, extra
RAIL=dict(city=("stone","#a9b6e6","#46559a","#2c3a78","#0a0f2c","blue"),coast=("wood","#c4a27a","#54404a","#4a3c54","#171226","rope"),academy=("stone","#d8dcf0","#6a74a4","#46507c","#141a38",""),town=("stone","#b8a8b4","#5c5070","#4a4260","#171428",""),
    temple=("stone","#e8c080","#8a5c48","#6e4a48","#241628","fire"),castle=("stone","#b4b4cc","#585878","#424462","#141630",""),swamp=("wood","#93a07c","#3c4a4c","#33444c","#10202a","moss"),volcano=("stone","#a8848c","#50384c","#47303f","#170d1c",""),
    peaks=("stone","#f4f8ff","#8c9cd0","#4a5688","#161c40","snow"),fair=("wood","#d0a078","#5c4050","#54385a","#1a1230","bulbs"),haunted=("stone","#8a84a4","#403a5c","#322c4c","#100c20","moss"),crystal=("stone","#e4dcfa","#8078b4","#544c8c","#1a1840","gem"))
def rail(k):
    """860 x 420; the ledge's top edge at y 60, posts and lights may stand above it."""
    kind,a,b,c,d,x=RAIL[k]; r=random.Random(k); W_,Y=860,60; o=""; g,df=PL.lg((0,c,1),(.45,mix(c,d,.55),1),(1,d,1)); o+=f'<defs>{df}</defs><g filter="url(#pt)"><rect x="-20" y="{Y}" width="900" height="380" fill="url(#{g})"/>'
    dk=mix(d,"#000000",.4)
    if kind=="stone":
        y=Y+30; j=0
        while y<430:
            h=46+j*4; q=-20-(j%2)*70
            while q<880: w=r.uniform(110,170); o+=f'<rect x="{q:.0f}" y="{y}" width="{w-4:.0f}" height="{h-4}" rx="4" fill="{mix(c,r.choice([a,d]),r.uniform(.04,.22))}" opacity=".5"/><path d="M{q+3:.0f},{y+1.5} h{w-10:.0f}" stroke="{a}" stroke-width="1.6" opacity=".22"/><path d="M{q-2:.0f},{y-2} v{h} M{q-2:.0f},{y+h-2} h{w:.0f}" stroke="{dk}" stroke-width="2.6" opacity=".55" fill="none"/>'; q+=w
            y+=h; j+=1
    else:
        y=Y+34
        while y<430: o+=f'<path d="M-20,{y} H880" stroke="{dk}" stroke-width="3.5" opacity=".8"/><path d="M-20,{y+3.5} H880" stroke="{a}" stroke-width="1.4" opacity=".28"/>'+"".join(f'<path d="M{r.uniform(0,840):.0f},{y+r.uniform(10,32):.0f} h{r.uniform(30,110):.0f}" stroke="{dk}" stroke-width="1.6" opacity=".45"/>' for _ in range(7)); y+=40
    g,df=PL.lg((0,a,1),(.35,mix(a,b,.5),1),(1,b,1)); o+=f'<defs>{df}</defs><rect x="-20" y="{Y+24}" width="900" height="18" fill="#04061a" opacity=".5" filter="url(#b4)"/><rect x="-20" y="{Y-4}" width="900" height="32" fill="url(#{g})"/><path d="M-20,{Y-3} H880" stroke="{mix(a,"#ffffff",.5)}" stroke-width="2.4" opacity=".7"/><path d="M-20,{Y+28} H880" stroke="{dk}" stroke-width="2.4" opacity=".8"/>'
    if kind=="wood":
        for p in (150,790):
            g,df=PL.lg((0,mix(a,b,.2),1),(.5,mix(a,b,.55),1),(1,b,1),x2=1,y2=0); o+=f'<defs>{df}</defs><rect x="{p-19}" y="{Y-50}" width="38" height="124" rx="5" fill="url(#{g})" stroke="{dk}" stroke-width="2"/><ellipse cx="{p}" cy="{Y-49}" rx="19" ry="7" fill="{mix(a,"#ffffff",.15)}" stroke="{dk}" stroke-width="1.6"/>'
            if x=="rope": o+="".join(f'<path d="M{p-21},{Y+q} q21,9 42,0" fill="none" stroke="#dcc08c" stroke-width="7"/><path d="M{p-21},{Y+q+3.5} q21,9 42,0" fill="none" stroke="#5a4326" stroke-width="1.2"/>' for q in (-28,-18,-8))
    if x=="snow": o+="".join(f'<ellipse cx="{p:.0f}" cy="{Y+r.uniform(-4,3):.0f}" rx="{r.uniform(34,70):.0f}" ry="{r.uniform(9,15):.0f}" fill="#eef3ff"/>' for p in range(-10,880,46))+"".join(f'<path d="M{p},{Y+24} l5,{r.uniform(12,30):.0f} l5,-{12}Z" fill="#dfe8ff" opacity=".9"/>' for p in range(20,860,61))
    if x=="moss": o+="".join(f'<ellipse cx="{r.uniform(0,860):.0f}" cy="{Y+r.uniform(-4,8):.0f}" rx="{r.uniform(16,44):.0f}" ry="{r.uniform(5,10):.0f}" fill="{r.choice(["#4f6a50","#5f7a54","#42584c"])}" opacity=".85"/>' for _ in range(24))+"".join(f'<path d="M{(p:=r.uniform(0,860)):.0f},{Y+4} q{r.uniform(-8,8):.0f},{r.uniform(16,40):.0f} {r.uniform(-8,8):.0f},{r.uniform(40,80):.0f}" stroke="#4f6a50" stroke-width="{r.uniform(2,4):.1f}" fill="none" opacity=".8"/>' for _ in range(26))
    o+="</g>"
    glow=dict(blue=("#6fb4ff","#e6f5ff"),bulbs=("#ffb45a","#fff0b8"),fire=("#ff9a3c","#fff0a8"),gem=("#b89aff","#f0e8ff")).get(x)
    if glow: st=150 if x!="bulbs" else 62; o+="".join(f'<circle cx="{p}" cy="{Y+10}" r="20" fill="{glow[0]}" opacity=".7" filter="url(#b8)"/><circle cx="{p}" cy="{Y+10}" r="5.5" fill="{glow[1]}"/>' for p in range(75 if st==150 else 30,860,st))
    shot("rail_"+k,860,420,o).save(f"{OUT}/rail_{k}.webp",quality=88)
# ---- wall and posters
ORDER=ALL
def walls():
    W0=wall.wall(); jpg(shot("wd",1440,1200,f'<g transform="translate(1312,0)">{W0}</g>{W0}'+wall.ivy(500,1430,64,3)+'<linearGradient id="ft2" x1="0" y1="0" x2="0" y2="1"><stop offset="0" stop-color="#3a2028" stop-opacity="0"/><stop offset="1" stop-color="#3a2028" stop-opacity=".5"/></linearGradient><rect y="1080" width="1440" height="120" fill="url(#ft2)"/>'),"wall_day")
    d=f'<g filter="url(#ngt)">{W0}<g transform="translate(1312,0)">{W0}</g>{wall.ivy(1180,1420,22,8)}{wall.ivy(1740,1925,16,9)}</g><path d="M1585,40 L1200,1010 H1970Z" fill="#ffcf78" opacity=".30" filter="url(#b30)"/><ellipse cx="1585" cy="450" rx="330" ry="400" fill="#ffc860" opacity=".34" filter="url(#b60)"/><rect x="900" width="1020" height="1200" fill="url(#vg)"/><rect x="900" y="820" width="1020" height="380" fill="url(#lo)"/>'
    d+='<path d="M1585,0 V30" stroke="#0c0a14" stroke-width="8"/><path d="M1530,66 Q1535,26 1585,24 Q1635,26 1640,66Z" fill="#1d1a28" stroke="#0c0a14" stroke-width="4"/><ellipse cx="1585" cy="67" rx="52" ry="11" fill="#fff0b8"/><ellipse cx="1585" cy="72" rx="80" ry="34" fill="#ffd67a" opacity=".8" filter="url(#b14)"/>'
    jpg(shot("wn",1920,1200,d).crop((960,0,1920,1200)),"wall_night")
def paper(i,k,w,h,m,foot,seed):
    P_=wall.torn(w,h,random.Random(seed),3); bh=h-m-foot
    s=f'<polygon points="{P_}" transform="translate(5,7)" fill="#000" opacity=".45" filter="url(#b4)"/><polygon points="{P_}" fill="#f6ead0" stroke="#7a6544" stroke-width="1.5"/><clipPath id="p{i}"><rect x="{m}" y="{m}" width="{w-2*m}" height="{bh}"/></clipPath><g clip-path="url(#p{i})">'
    s+=(f'<rect width="{w}" height="{h}" fill="#1b1822"/>'+wall.rays(w/2,h*.36,h,"#e0a53d")+T(w/2,m+bh*(.72 if w<300 else .64),"?",w*.62,"#ffd067",0)) if k=="random" else f'<rect width="{w}" height="{h}" fill="{mix(col(k),"#f6ead0",.25)}"/>'+wall.rays(w/2,h*.33,h,"#fff6dc")+bust(k,w/2,m+6,h*1.14,'filter="url(#ds)"')
    return s+f'</g><rect x="{m}" y="{m}" width="{w-2*m}" height="{bh}" fill="none" stroke="#3a2a22" stroke-width="2"/><rect width="{w}" height="{h}" fill="url(#age)"/>'
def busts():
    Fc={k:tuple(float(v.strip("f ")) for v in s.split(",")) for k,s in re.findall(r'\["(\w+)"\] = new\(([^)]+)\)',open(ROOT+"/Godot/ui/RivalPanels.cs",encoding="utf-8").read())}
    for k in ORDER:                       # the bust of the Gauntlet's halls: the face 0.36 of its width
        a=Image.open(f"{ROOT}/Godot/assets/rivals/{k}.png").convert("RGBA"); x,y,q=Fc[k]; w0,h0=a.size; fw=q*w0; s=fw/.36; b=Image.new("RGBA",(int(s),int(s*.8))); b.paste(a,(int(-((x*w0+fw/2)-s/2)),int(-(y*h0-fw*.06)))); b.resize((600,480),Image.LANCZOS).save(f"{TMP}/{k}_b.png")
def posters():
    busts()
    cw,ch,pin=196,256,'<circle cx="86" cy="9" r="6" fill="#c9a04a" stroke="#3a2a12" stroke-width="2"/><circle cx="84.5" cy="7" r="2" fill="#fff"/>'
    o="".join(f'<g transform="translate({i%7*cw+10},{i//7*ch+10})">{paper(i,k,172,230,9,56,i+5)}{pin}</g>' for i,k in enumerate(["random"]+ORDER)); im=shot("posters",7*cw,5*ch,o,1.5); im.save(f"{OUT}/posters.webp",quality=90)
    pins="".join(f'<circle cx="{x}" cy="10" r="8" fill="#c9a04a" stroke="#3a2a12" stroke-width="2"/><circle cx="{x-2}" cy="8" r="2.4" fill="#fff"/>' for x in (24,376)); shot("random",424,714,f'<g transform="translate(10,10)">{paper(99,"random",400,690,20,118,99)}{pins}</g>',1.5).save(f"{OUT}/random.webp",quality=90)
if __name__=="__main__":
    os.makedirs(OUT,exist_ok=True); a=sys.argv[1:]; want=lambda n:not a or n in a; SCENE_SVG={(k,n):f(n) for k,f in SCENES.items() if want(k) for n in (False,True)}
    jobs=[(scene,k) for k in SCENES if want(k)]+[(rail,k) for k in RAIL if want("rails") or k in a]+([(lambda _:walls(),0)] if want("wall") else [])+([(lambda _:posters(),0)] if want("posters") else [])
    with ThreadPoolExecutor(5) as ex: [f.result() for f in [ex.submit(*j) for j in jobs]]
