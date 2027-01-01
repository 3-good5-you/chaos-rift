"""python bake.py [day|night|dial|packs|mouth ...] : paints the PACK DUEL's observatory into Godot/assets/observatory (about 10 s for all).
day / day_phone .jpg      the left 3/4 of the rotunda in daylight     night / night_phone .jpg   its right half at night (one drawing, so they line up)
dial.webp                 the brass dial behind the touched card, fading out at its foot
pack_0..5.webp            the wrappers, 384 x 624 cells x 1.25 (5 = the bonus pack); mouth.webp the silver inside of an opened one
Reference: the art of the card Celestial Observatory (Yugipedia: a stone ring and arcade open to stars and comets).
RiftMenu.Observatory.cs stretches only the plain sky: the roof (top 180 of 1200, phone 110 of 720) and the ledge with its arcade (foot 300, phone 130) keep their shape."""
import time,subprocess,shutil,tempfile
from concurrent.futures import ThreadPoolExecutor
import packs; from packs import *
import places as PL; from pen import Sc
OUT=ROOT+"/Godot/assets/observatory"; EDGE=r"C:\Program Files (x86)\Microsoft\Edge\Application\msedge.exe"; TMP=tempfile.mkdtemp(prefix="obs_").replace("\\","/")
DEF="".join(f'<filter id="b{n}" x="-50%" y="-50%" width="200%" height="200%"><feGaussianBlur stdDeviation="{n}"/></filter>' for n in (2,4,8,14,30,60))+'''<filter id="pt" x="-5%" y="-5%" width="110%" height="110%"><feTurbulence type="fractalNoise" baseFrequency=".02" numOctaves="2" seed="3"/><feDisplacementMap in="SourceGraphic" scale="8"/></filter>
<filter id="pw" x="-2%" y="-2%" width="104%" height="104%" color-interpolation-filters="sRGB"><feTurbulence type="fractalNoise" baseFrequency=".018" numOctaves="2" seed="5" result="w"/><feDisplacementMap in="SourceGraphic" in2="w" scale="3" result="s"/><feTurbulence type="fractalNoise" baseFrequency=".008 .03" numOctaves="4" seed="12" result="t"/><feColorMatrix in="t" values="0 0 0 0 .12  0 0 0 0 .08  0 0 0 0 .16  .40 0 0 0 -.19" result="d"/><feComposite in="d" in2="s" operator="in" result="d2"/><feMerge><feMergeNode in="s"/><feMergeNode in="d2"/></feMerge></filter>'''
class G:
    def __init__(s,ph):
        s.ph=ph
        if ph: s.W,s.H,s.a,s.b,s.led,s.cx,s.cy,s.r=1600,720,968,906,690,1096,186,170
        else:  s.W,s.H,s.a,s.b,s.led,s.cx,s.cy,s.r=1920,1200,1352,1247,1058,1616,500,268
        r=random.Random(4); u=.62 if ph else 1; s.u=u
        s.L=" ".join(f"{s.a+(s.b-s.a)*(i/40)+r.uniform(-9,9)*u+14*u*math.sin(i/40*9):.0f},{i/40*s.H:.0f}" for i in range(41))
P_,F_=G(False),G(True)
# ---------------------------------------------------------------- the place
FIG=[[(0,0),(70,-34),(128,8),(196,-20),(250,40)],[(0,0),(46,60),(120,72),(150,10),(60,-14),(0,0)],[(0,0),(60,-50),(130,-40),(176,-92)],[(0,0),(34,70),(-20,120),(60,150)]]
def rotunda(g,n):
    ph,u,W_,H_=g.ph,g.u,g.W,g.H; s=Sc(n,31,"#f6e6d2","#7a68b8")
    s.sky("#86b6e4","#dcebf2",g.led,"#060b28","#2c3390",(800,112) if not ph else (505,64),(1840,96) if not ph else (1476,286),(30 if not ph else 20))
    # thin high cloud, not the Gauntlet's puffs
    for _ in range(16 if not ph else 9):
        x,y=s.r.uniform(-60,W_),s.r.uniform(120*u,g.led*.96); w=s.r.uniform(160,460)*u; s.a(f'<path d="M{x:.0f},{y:.0f} q{w*.3:.0f},{-15*u:.0f} {w*.6:.0f},{-5*u:.0f} t{w*.4:.0f},{-6*u:.0f} q{-w*.4:.0f},{20*u:.0f} {-w:.0f},{11*u:.0f}Z" fill="{"#a9b4f0" if n else "#ffffff"}" opacity="{.16 if n else .55}" filter="url(#b4)"/>')
    # one star chart over the whole sky: drawn in white by day, alight by night
    for k,(x,y) in enumerate([(330,190),(760,205),(1010,560),(1400,150),(1405,700),(1800,560),(90,520),(560,650)] if not ph else [(520,60),(840,300),(1010,520),(1320,540)]):
        P=[(x+a*u*.9,y+b*u*.9) for a,b in FIG[k%4]]; s.a(f'<g opacity="{.62 if n else .5}"><polyline points="{" ".join(f"{a:.0f},{b:.0f}" for a,b in P)}" fill="none" stroke="{"#9fb4ff" if n else "#fff"}" stroke-width="1.6"/>'+"".join(f'<circle cx="{a:.0f}" cy="{b:.0f}" r="{3.4*max(.75,u)}" fill="#fff"/>' for a,b in P)+"</g>")
    if n:
        for x,y,l in (((1395,262,150),(1846,250,84)) if not ph else ((1262,340,84),)): s.a(f'<path d="M{x},{y} l{l},{-l*.45:.0f}" stroke="#dff0ff" stroke-width="5" stroke-linecap="round" opacity=".5" filter="url(#b4)"/><path d="M{x},{y} l{l*.5:.0f},{-l*.225:.0f}" stroke="#fff" stroke-width="2.6" stroke-linecap="round"/>')
    st,ink="#dcc19a","#6b5142"
    s.a('<g filter="url(#pw)">')
    # the arcade that closes the ring, low on the horizon
    t=g.led-150*u; p=118*u
    for i in range(int(W_/p)+2):
        x=i*p-30; dy=26*u*((x-W_/2)/(W_/2))**2; y=t+dy
        s.d(f"M{x:.0f},{g.led+6} V{y:.0f} H{x+p:.0f} V{g.led+6} H{x+p*.86:.0f} V{y+66*u:.0f} a{p*.36:.0f},{p*.38:.0f} 0 0 0 {-p*.72:.0f},0 V{g.led+6}Z",s.fade(mix(st,"#c9d6e8",.25 if not n else 0),.5,.2),ink,1.6,.9)
    s.d(f"M-20,{t+26*u:.0f} Q{W_/2},{t-26*u:.0f} {W_+20},{t+26*u:.0f} v{-15*u:.0f} Q{W_/2},{t-41*u:.0f} -20,{t+11*u:.0f}Z","#eed6b0",ink,1.8)
    s.mist(g.led,34*u,.55,W_/2,W_*.7,14)
    # the roof's ring and its two pillars at the screen's edges
    hh=38*u
    s.d(f"M-20,-20 H{W_+20} V{hh*.5:.0f} Q{W_/2},{hh*2.1:.0f} -20,{hh*.5:.0f}Z",s.g((0,"#b9966f"),(1,"#ecd3aa")),ink,2.4)
    for i in range(int(W_/(92*u))+1): x=46*u+i*92*u; z=(x-W_/2)/(W_/2); s.e(x,hh*(1.3-.8*z*z)-15*u,4.6*u+1,4.6*u+1,"#e2b64e","#7a5a2c",1.2)
    for x,m in ((-26*u,1),(W_-24*u,-1)):
        w=50*u; s.q(x,20*u,w,g.led-20*u,s.g((0,mix(st,"#fff4dc",.35)),(.45,st),(1,mix(st,"#4a3850",.5)),x=1),ink,2)
        for k in (.3,.55,.8): s.d(f"M{x+w*k:.0f},{60*u:.0f} V{g.led-30*u:.0f}",ink="#8d7160",w=2,o=.5)
        s.q(x-8*u,20*u,w+16*u,34*u,"#eed6b0",ink,2,4); s.q(x-8*u,g.led-34*u,w+16*u,36*u,"#eed6b0",ink,2,4)
    # the ledge
    s.q(-20,g.led,W_+40,H_-g.led+30,s.g((0,"#e8d0aa"),(1,"#a98a6c")),ink,2.4); s.q(-20,g.led-8*u,W_+40,20*u,"#f6e6c8",ink,2)
    if not ph:
        for i in range(12): s.d(f"M{i*176-40},{g.led+62} h176 M{i*176+50},{g.led+13} v48 M{i*176-34},{g.led+64} V{H_}",ink="#8d7160",w=1.8,o=.42)
    s.a("</g>")
    return s.out()

def shot(name,w,h,body,k=1):
    f=TMP+"/"+name; W_,H_=int(w*k),int(h*k)
    open(f+".html","w",encoding="utf-8").write(f'<meta charset=utf8><style>body{{margin:0;background:transparent;overflow:hidden}}svg{{display:block}}</style><svg xmlns="http://www.w3.org/2000/svg" width="{W_}" height="{H_}" viewBox="0 0 {w} {h}"><defs>{DEF}{packs.D2}</defs>{body}</svg>')
    # Edge often writes the picture and never exits: wait for the file, not for Edge
    e=subprocess.Popen([EDGE,"--headless=new","--disable-gpu","--allow-file-access-from-files","--user-data-dir="+f+"_e","--hide-scrollbars","--default-background-color=00000000",f"--window-size={W_},{H_}","--virtual-time-budget=6000",f"--screenshot={f}.png","file:///"+(f+".html").replace(" ","%20")],stdout=subprocess.DEVNULL,stderr=subprocess.DEVNULL); t=time.time()
    while time.time()-t<40:
        time.sleep(.4)
        try: im=Image.open(f+".png"); im.load(); break
        except OSError: pass
    else: e.kill(); raise SystemExit(name+": no picture after 40 s")
    if e.poll() is None: e.kill()
    return im
def jpg(im,name): im.convert("RGB").save(f"{OUT}/{name}.jpg",quality=90,subsampling=0)
P_,F_=G(False),G(True)
def day():
    for g,k,n in ((P_,1,"day"),(F_,1.25,"day_phone")): im=shot(n,g.W,g.H,rotunda(g,False),k); jpg(im.crop((0,0,im.width*3//4,im.height)),n)
def night():
    for g,k,n in ((P_,1,"night"),(F_,1.25,"night_phone")): im=shot(n,g.W,g.H,rotunda(g,True),k); jpg(im.crop((im.width//2,0,im.width,im.height)),n)
def dial():
    c,r=300,268; s='<linearGradient id="dg" gradientUnits="userSpaceOnUse" x1="0" y1="300" x2="0" y2="555"><stop offset="0" stop-color="#fff"/><stop offset="1" stop-color="#000"/></linearGradient><mask id="dm"><rect width="600" height="600" fill="url(#dg)"/></mask><g mask="url(#dm)">'
    s+=f'<circle cx="{c}" cy="{c}" r="{r}" fill="#0b1040" opacity=".45"/><circle cx="{c}" cy="{c}" r="{r}" fill="none" stroke="#5a4218" stroke-width="13"/><circle cx="{c}" cy="{c}" r="{r}" fill="none" stroke="#e0b451" stroke-width="8"/><circle cx="{c}" cy="{c}" r="{r*.88:.0f}" fill="none" stroke="#e0b451" stroke-width="1.6" opacity=".8"/>'
    for k in range(72): q=k*math.pi/36; b=r*(.90 if k%6 else .885); e=r*(.94 if k%6 else .975); s+=f'<path d="M{c+math.cos(q)*b:.1f},{c+math.sin(q)*b:.1f} L{c+math.cos(q)*e:.1f},{c+math.sin(q)*e:.1f}" stroke="#ffe2a0" stroke-width="{1.4 if k%6 else 3}"/>'
    shot("dial",600,600,s+"</g>",1.4).save(OUT+"/dial.webp",quality=90)
def packs_():
    def one(k): shot(f"pack_{k}",384,624,f'<g transform="translate(12 12)"><g clip-path="url(#pkS)">{face(k)}</g><path d="{packs.SHUT}" fill="none" stroke="#1a1026" stroke-width="1.8" stroke-linejoin="round"/></g>',1.25).save(f"{OUT}/pack_{k}.webp",quality=90)
    with ThreadPoolExecutor(3) as ex: list(ex.map(one,range(6)))
def mouth():
    T_=TY; shot("mouth",384,140,f'<g transform="translate(12 12)"><path d="M1,{T_+3} Q8,{T_-13} 60,{T_-17} Q180,{T_-23} 300,{T_-17} Q352,{T_-13} 359,{T_+3} L356,{T_+50} H4Z" fill="url(#pkin)" stroke="#1a1026" stroke-width="1.8"/><ellipse cx="180" cy="{T_}" rx="150" ry="17" fill="#fff3bc" filter="url(#b8)"/></g>',1.25).save(OUT+"/mouth.webp",quality=90)
ALL_=dict(day=day,night=night,dial=dial,packs=packs_,mouth=mouth)
if __name__=="__main__":
    os.makedirs(OUT,exist_ok=True)
    for f in sys.argv[1:] or ALL_: ALL_[f](); print(f)
