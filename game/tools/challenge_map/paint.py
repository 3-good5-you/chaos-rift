"""Paints the Challenges map (Godot/assets/challenge_map/map_N.jpg, top to bottom) round the trail in layout.py.
Relief, water with old-map coast lines, then woods, rocks and buildings drawn back to front. python paint.py [preview.jpg]"""
import sys, os, math, random
import numpy as np
from PIL import Image, ImageDraw, ImageFilter
from layout import *
R = 1.5            # picture pixels per map unit
SS = 2             # the drawn things are painted this much larger, then shrunk
PARTS = 8
W, H = int(WIDE*R), int(HIGH*R)
rng = random.Random(11); nr = np.random.default_rng(11)

def lerp(a,b,t): return a+(b-a)*t
def smooth(a,b,x): t=np.clip((x-a)/(b-a),0,1); return t*t*(3-2*t)
def noise(cell, seed, w=W//3, h=H//3):
    """Soft value noise, `cell` map units across, at a third of the picture's size."""
    g=np.random.default_rng(seed).random((int(HIGH/cell)+4,int(WIDE/cell)+4)).astype(np.float32)
    ys=np.linspace(0,HIGH/cell,h,dtype=np.float32); xs=np.linspace(0,WIDE/cell,w,dtype=np.float32)
    yi=ys.astype(int); xi=xs.astype(int); fy=(ys-yi)[:,None]; fx=(xs-xi)[None,:]; fy=fy*fy*(3-2*fy); fx=fx*fx*(3-2*fx)
    a=g[np.ix_(yi,xi)];b=g[np.ix_(yi,xi+1)];c=g[np.ix_(yi+1,xi)];d=g[np.ix_(yi+1,xi+1)]
    return (a*(1-fx)+b*fx)*(1-fy)+(c*(1-fx)+d*fx)*fy
def fbm(cell,seed,n=5): return sum(noise(cell/2**i,seed+i)*.5**i for i in range(n))/sum(.5**i for i in range(n))

# ---- how far each spot is from the trail and the stops (at a third of the size)
h3,w3=H//3,W//3
def near(points):
    out=np.full((h3,w3),9e3,np.float32); k=3/R; reach=int(170/k)
    for x,y in points:
        cx,cy=int(x/k),int(y/k); y0,y1=max(0,cy-reach),min(h3,cy+reach); x0,x1=max(0,cx-reach),min(w3,cx+reach)
        yy,xx=np.ogrid[y0:y1,x0:x1]; out[y0:y1,x0:x1]=np.minimum(out[y0:y1,x0:x1],np.hypot(xx*k-x,yy*k-y))
    return out
way=near([p for a,b in TRAIL for p in curve(a,b,26)]); stop=near([pos(i) for i in STOPS])
keep=np.minimum(way,stop-26)

# ---- the six lands blend into one another
edges=[pos(12)[1]+90,pos(24)[1]+70,pos(36)[1]+60,pos(48)[1]+90,pos(60)[1]+80]
yy=np.linspace(0,HIGH,h3,dtype=np.float32)[:,None]+(fbm(300,40)-.5)*330
def land_w():
    s=[smooth(e+70,e-70,yy) for e in edges]; w=[1-s[0]]+[s[i]*(1-s[i+1]) for i in range(4)]+[s[4]]
    return w
LW=land_w(); LAND=np.argmax(np.stack(LW),0)
hexc=lambda c:np.array([int(c[i:i+2],16) for i in (0,2,4)],np.float32)/255
GROUND=[("c9cda0","aab37f"),("cfc6b4","a99f92"),("b3b7ab","8b9390"),("e8d3a0","cfae74"),("c4c8c9","9aa3aa"),("e4d9b4","c3b683")]
hgt=fbm(420,3,7); ridge=1-np.abs(fbm(260,60,6)*2-1); dune=np.sin((yy*0.9+(fbm(240,70,3)-.5)*420+np.linspace(0,WIDE,w3)[None,:]*.35)/15)*.5+.5
wet=fbm(520,90,5)-.5*LW[3]*.35                                                   # low = water
wet=wet+.42*np.exp(-(np.maximum(keep,0)/62)**2)+.03*LW[4]
SEA=.415
base=sum(w[...,None]*(hexc(a)*(1-m[...,None])+hexc(b)*m[...,None]) for w,(a,b),m in zip(LW,GROUND,[smooth(.35,.65,fbm(150,100+i*9,5)) for i in range(6)]))
relief=hgt*150+ridge*70*(LW[1]*1.1+LW[2]*.4+.25)+dune*9*LW[3]*smooth(60,130,keep)
gy,gx=np.gradient(relief); light=1/np.sqrt(1+gx**2+gy**2)*(1+gx*1.0+gy*1.0)
base*=np.clip(.62+.38*light,.55,1.22)[...,None]
base*=(.94+.12*noise(5,7))[...,None]
# the worn way
base=base+(hexc("f3e6c4")-base)*(.62*np.exp(-(way/20)**2))[...,None]
base*=(1-.16*np.exp(-((way-30)/9)**2))[...,None]
# water: rounded shores, then everything on it by true distance from the shore and at the picture's full size (painted
# small and enlarged, the thin coast lines broke into dots)
def blur(a,sig):
    r=int(sig*3); k=np.exp(-np.arange(-r,r+1)**2/(2*sig*sig)).astype(np.float32); k/=k.sum()
    for ax in (0,1):
        p=np.pad(a,[(r,r) if q==ax else (0,0) for q in (0,1)],mode="edge"); out=np.zeros_like(a)
        for i,w in enumerate(k): out+=w*(p[i:i+a.shape[0]] if ax==0 else p[:,i:i+a.shape[1]])
        a=out
    return a
def away(mask):
    """Distance in map units to the nearest spot of `mask`, up to about 200 (jump flooding)."""
    yy_,xx_=np.mgrid[0:h3,0:w3].astype(np.int32); far=10**6; sy=np.where(mask,yy_,far); sx=np.where(mask,xx_,far)
    best=np.where(mask,0,4*10**9).astype(np.float64)
    for st in (64,32,16,8,4,2,1,1):
        for dy in (-st,0,st):
            for dx in (-st,0,st):
                if dy==dx==0: continue
                a=slice(max(0,dy),h3+min(0,dy)); b=slice(max(0,dx),w3+min(0,dx)); a2=slice(max(0,-dy),h3+min(0,-dy)); b2=slice(max(0,-dx),w3+min(0,-dx))
                cy,cx=sy[a2,b2],sx[a2,b2]; d=(cy-yy_[a,b]).astype(np.float64)**2+(cx-xx_[a,b]).astype(np.float64)**2; w=(d<best[a,b])&(cy<far)
                sy[a,b]=np.where(w,cy,sy[a,b]); sx[a,b]=np.where(w,cx,sx[a,b]); best[a,b]=np.where(w,d,best[a,b])
    return np.minimum(np.sqrt(best)*3/R,200).astype(np.float32)
lake=blur((wet<SEA).astype(np.float32),8)>.5
shore=blur(away(~lake)-away(lake),2.2)             # map units: above 0 = that far out on the water, below = inland
up=lambda a:np.asarray(Image.fromarray(a.astype(np.float32),"F").resize((W,H),Image.BICUBIC))
sd=up(shore); base=np.stack([up(base[...,c]) for c in range(3)],-1); gloom=up(LW[2]); swell=up(noise(9,19))
deep=np.clip(sd/75,0,1)[...,None]
sea=(hexc("9fc0c1")*(1-deep)+hexc("4f7f8d")*deep)*(.97+.06*swell[...,None])*(1-gloom[...,None]*.22)
for d,a in ((9,.5),(18,.34),(29,.2)): sea+=(hexc("f2f3e6")-sea)*(a*np.exp(-((sd-d)/1.15)**2))[...,None]
base+=(hexc("f7ecc9")-base)*(.5*np.exp(-((sd+7)/5)**2))[...,None]
water=smooth(-.6,.6,sd)[...,None]; base=base*(1-water)+sea*water
base*=(1-.62*np.exp(-(sd/1.7)**2))[...,None]
del sea,swell,gloom,deep
print("ground done",flush=True)
img=Image.fromarray((np.clip(base,0,1)*255).astype(np.uint8)); del base

# ---- the drawn things
def at(a,x,y): return a[min(h3-1,max(0,int(y*R/3))),min(w3-1,max(0,int(x*R/3)))]
def mix(c,d,t): return tuple(int(lerp(p,q,t)) for p,q in zip(c,d))
def rgb(h): return tuple(int(h[i:i+2],16) for i in (0,2,4))
INK=(58,50,46)
class Pen:
    """Draws in map units round a foot point, y up."""
    def __init__(s,d,x,y,k,ox,oy): s.d,s.x,s.y,s.k,s.ox,s.oy=d,x,y,k,ox,oy
    def p(s,pts): return [((s.x+a*s.k-s.ox)*R*SS,(s.y-b*s.k-s.oy)*R*SS) for a,b in pts]
    def poly(s,pts,fill,ink=INK,w=2):
        q=s.p(pts); s.d.polygon(q,fill=fill)
        if ink: s.d.line(q+[q[0]],fill=ink,width=w,joint="curve")
    def line(s,pts,ink=INK,w=2): s.d.line(s.p(pts),fill=ink,width=w,joint="curve")
    def oval(s,cx,cy,rx,ry,fill,ink=INK,w=2): s.d.ellipse(s.p([(cx-rx,cy+ry),(cx+rx,cy-ry)]),fill=fill,outline=ink,width=w)
    def shadow(s,w,l=1.0): pass
def pine(P,r,c):
    dk=mix(c,(20,30,30),.42); P.poly([(-2,0),(2,0),(2,8),(-2,8)],(92,70,52))
    for y,w,h in ((6,14,17),(16,11,16),(26,8,16)):
        P.poly([(-w,y),(-w*.45,y-2.5),(0,y-1),(w*.5,y-3),(w,y),(0,y+h)],c); P.poly([(0,y-1),(w*.5,y-3),(w,y),(0,y+h)],dk,None)
def oak(P,r,c):
    dk=mix(c,(20,30,30),.4); P.poly([(-2.5,0),(2.5,0),(2,12),(-2,12)],(96,74,56))
    for x,y,q in ((6,17,10),(-7,18,10),(0,26,12)): P.oval(x,y,q,q*.92,dk if x>0 else mix(c,dk,.35))
    P.oval(-2,27,8.5,7.5,c,None); P.oval(-8,19,6,5.5,c,None)
def rock(P,r,c,w,h):
    """A faceted crag: a jagged skyline, a lit and a shaded face, strokes down the shade."""
    n=5; top=[(0,h)]; l=[]; q=[]
    for i in range(1,n): t=i/n; l.append((-w*t*r.uniform(.8,1.15),h*(1-t**r.uniform(.8,1.3)))); q.append((w*t*r.uniform(.8,1.15),h*(1-t**r.uniform(.8,1.3))))
    l.append((-w,0)); q.append((w,0)); keel=[(0,h),(w*.1,h*.72),(-w*.06,h*.45),(w*.12,h*.2),(w*.04,-3)]
    dk=mix(c,(52,46,60),.5); P.poly(top+l+[(w*.04,-3)]+keel[::-1][1:],c); P.poly(keel+q[::-1],dk)
    P.poly([l[1],l[2],(-w*.2,h*.12),(-w*.12,h*.5)],mix(c,(255,250,238),.35),None)
    for i in range(5):
        t=.18+.16*i; x=w*t; y=h*(1-t)*.86; P.line([(x,y),(x+w*.03,y-h*(1-t)*.5)],mix(dk,INK,.55),2)
    P.line(top+l,INK,3); P.line(top+q,INK,3)
    P.line([l[-1],(w*.04,-3),q[-1]],INK,2)
    for t in (-.92,-.55,.3,.62,.95):                  # rubble round its foot
        x=w*t; z=r.uniform(4,8); P.poly([(x-z,-4),(x+z*.9,-5),(x+z,-1),(x+z*.2,z*.7),(x-z*.8,z*.4)],mix(c,(70,62,70),.12 if t<0 else .4))
def box(P,x,y,w,d,h,c,win=None,ink=INK):
    """A block seen from above: front, right side, top."""
    s=d*.5; dk=mix(c,(45,45,62),.42); P.poly([(x,y),(x+w,y),(x+w,y+h),(x,y+h)],c,ink); P.poly([(x+w,y),(x+w+d,y+s),(x+w+d,y+s+h),(x+w,y+h)],dk,ink); P.poly([(x,y+h),(x+w,y+h),(x+w+d,y+h+s),(x+d,y+h+s)],mix(c,(255,255,255),.42),ink)
    if win:
        for j in range(int(h//9)):
            for i in range(int((w-3)//7)): P.poly([(x+3+i*7,y+4+j*9),(x+7+i*7,y+4+j*9),(x+7+i*7,y+9+j*9),(x+3+i*7,y+9+j*9)],win if (i*3+j*5+int(P.x))%4 else (250,226,150),None)
def house(P,r,wall,roof,k=1):
    w,d,h=26*k,15*k,15*k; s=d*.5; x=-w/2-d/3
    P.poly([(x,0),(x+w,0),(x+w,h),(x,h)],wall); P.poly([(x+w,0),(x+w+d,s),(x+w+d,s+h),(x+w+d/2,h+s/2+13*k),(x+w,h)],mix(wall,(60,50,60),.35))
    P.poly([(x-3,h-1),(x+w+1,h-1),(x+w+d/2+1,h+s/2+14*k),(x+d/2-2,h+s/2+14*k)],roof); 
    for i in range(1,4): t=i/4; P.line([(lerp(x-3,x+d/2-2,t),lerp(h-1,h+s/2+14*k,t)),(lerp(x+w+1,x+w+d/2+1,t),lerp(h-1,h+s/2+14*k,t))],mix(roof,INK,.4),1)
    P.poly([(x+w*.4,0),(x+w*.62,0),(x+w*.62,9*k),(x+w*.4,9*k)],(88,62,48)); P.poly([(x+w*.12,5*k),(x+w*.28,5*k),(x+w*.28,11*k),(x+w*.12,11*k)],(250,222,140))
def tomb(P,r):
    c=mix((168,172,172),(130,138,142),r.random()); t=r.randrange(3)
    if t==0: P.poly([(-7,0),(7,0),(7,13),(5,18),(0,20),(-5,18),(-7,13)],c); P.poly([(7,0),(10,2),(10,14),(7,20),(4,20),(7,13)],mix(c,INK,.45)); P.line([(-3,12),(4,12)],mix(c,INK,.6)); P.line([(-3,8),(4,8)],mix(c,INK,.6))
    elif t==1: P.poly([(-6,0),(6,0),(4,22),(0,28),(-4,22)],c); P.poly([(6,0),(9,2),(6,23),(0,28),(4,22)],mix(c,INK,.45))
    else: box(P,-9,0,16,8,6,c)
def dead(P,r):
    c=(84,74,72)
    def limb(x,y,a,l,w):
        x2,y2=x+math.cos(a)*l,y+math.sin(a)*l; P.line([(x,y),(x2,y2)],c,max(2,int(w)))
        if l>6:
            for s in (-1,1): limb(x2,y2,a+s*r.uniform(.3,.75),l*r.uniform(.58,.75),w*.65)
    limb(0,0,math.pi/2+r.uniform(-.15,.15),17,9)
def crypt(P,r):
    c=(176,178,176); box(P,-24,0,44,26,30,c); P.poly([(-29,30),(24,30),(-2,54)],mix(c,(255,255,255),.25)); P.poly([(24,30),(51,43),(24,67),(-2,54)],mix(c,(60,60,82),.5)); P.poly([(-10,0),(6,0),(6,17),(-2,24),(-10,17)],(46,44,54))
    for x in (-20,13): P.poly([(x,0),(x+5,0),(x+5,29),(x,29)],mix(c,(255,255,255),.4))
def pyramid(P,r,k,c=(232,204,142)):
    dk=mix(c,(112,72,52),.52); a,b,m,t=(-56*k,0),(62*k,12*k),(16*k,-14*k),(4*k,84*k); P.poly([a,m,t],c); P.poly([m,b,t],dk)
    for i in range(1,10):
        q=i/10; P.line([(lerp(a[0],t[0],q),lerp(a[1],t[1],q)),(lerp(m[0],t[0],q),lerp(m[1],t[1],q))],mix(c,INK,.32),1); P.line([(lerp(m[0],t[0],q),lerp(m[1],t[1],q)),(lerp(b[0],t[0],q),lerp(b[1],t[1],q))],mix(dk,INK,.35),1)
    P.line([a,t,b],INK,3)
def palm(P,r):
    P.line([(0,0),(2,12),(5,26)],(116,86,56),7)
    for a in (-.35,.15,.7,1.4,2.2,2.8,3.4):
        x,y=5+math.cos(a)*17,26+math.sin(a)*9; P.poly([(5,26),(5+math.cos(a)*9,31+math.sin(a)*8),(x,y-3),(5+math.cos(a)*9,26+math.sin(a)*6)],(104,134,84) if a<1.5 else (134,160,100),INK,1)
def obelisk(P,r): c=(226,204,156); P.poly([(-10,0),(8,0),(8,5),(-10,5)],c); P.poly([(-6,5),(4,5),(3,54),(-1,62),(-5,54)],c); P.poly([(4,5),(8,7),(6,55),(-1,62),(3,54)],mix(c,(90,60,50),.5)); [P.line([(-3,y),(1,y)],(150,116,80),2) for y in range(12,50,7)]
def tower(P,r,h):
    c=[(176,192,206),(150,172,194),(196,202,208),(136,152,172)][r.randrange(4)]; w=r.choice([16,20,24]); box(P,-w*.7,0,w,w*.7,h,c,(84,112,142))
    if h>70: box(P,-w*.45,h,w*.6,w*.4,14,c); P.line([(0,h+18),(0,h+38)],INK,3)
def dome(P,r):
    c=(206,212,218); P.oval(0,14,62,24,(150,160,172)); P.poly([(-62,14),(62,14),(62,26),(-62,26)],(150,160,172),None); P.line([(-62,14),(-62,26)]); P.line([(62,14),(62,26)]); P.oval(0,27,62,24,c); P.oval(0,31,46,17,(92,122,152)); P.oval(0,31,30,10,(136,178,204))
    for i in range(12): a=i*math.pi/6; P.line([(math.cos(a)*46,31+math.sin(a)*17),(math.cos(a)*61,27+math.sin(a)*23)],(120,130,142),2)
def temple(P,r,k=1):
    c=(238,226,194); dk=mix(c,(96,74,70),.45); w,d=88*k,40*k; s=d*.45
    for i in range(3): box(P,-w/2-d/3-6+i*3,i*4,w+12-i*6,d,4,c)
    b=12; x=-w/2-d/3; P.poly([(x,b),(x+w,b),(x+w,b+36*k),(x,b+36*k)],(92,78,76)); P.poly([(x+w,b),(x+w+d,b+s),(x+w+d,b+s+36*k),(x+w,b+36*k)],dk)
    for i in range(6): q=x+3+i*(w-12)/5; P.poly([(q,b),(q+7*k,b),(q+7*k,b+36*k),(q,b+36*k)],c); P.line([(q+5*k,b+2),(q+5*k,b+34*k)],mix(c,INK,.35),2)
    t=b+36*k; P.poly([(x-4,t),(x+w+4,t),(x+w+4,t+6),(x-4,t+6)],c); P.poly([(x-4,t+6),(x+w+4,t+6),(x+w/2,t+26*k)],mix(c,(255,255,255),.3)); P.poly([(x+w+4,t+6),(x+w+d+4,t+6+s),(x+w/2+d,t+26*k+s),(x+w/2,t+26*k)],(196,134,92))
def column(P,r): c=(232,222,196); h=r.choice([14,26,40]); box(P,-9,0,14,7,4,c); P.poly([(-6,4),(3,4),(3,4+h),(-2,8+h),(-6,2+h)],c); P.poly([(3,4),(6,6),(6,5+h),(3,4+h)],mix(c,(90,70,70),.5)); P.line([(-2,5),(-2,3+h)],mix(c,INK,.35),2)
def stones(P,r,c):
    for x in (6,-5): P.poly([(x-7,0),(x+6,0),(x+7,5),(x+1,10),(x-6,7)],mix(c,(70,62,70),.15 if x<0 else .45))

things=[]; taken=[]
def free(x,y,rx,up,gap=0,own=True):
    """Room for something `rx` wide and `up` tall standing at x, y: off the trail, the water and the other big things?"""
    if y<50 or y>HIGH+30: return False
    for u in (-.16,0,.25,.5,.75,1):
        for v in (-1,-.6,-.3,0,.3,.6,1):
            if at(keep,x+v*rx,y-up*u)<13+gap: return False
    for v in (-1,0,1):
        if at(shore,x+v*rx,y)>-7: return False
    return not own or all(abs(x-a)>(rx+b)*.86 or not(-up*.5-8<y-c<e*.5+8) for a,c,b,e in taken)
def big(land,n,rx,up,draw,kmin=.85,kmax=1.2,tries=700,built=True):
    got=0
    ys=[HIGH]+edges+[0]
    for _ in range(tries):
        if got>=n: break
        k=rng.uniform(kmin,kmax); x=rng.uniform(-10,WIDE+10); y=rng.uniform(ys[land+1]-30,ys[land]+30)
        if at(LAND,x,y)!=land or not free(x,y,rx*k,up*k): continue
        s=rng.random(); taken.append((x,y,rx*k,up*k)); things.append((y,x,k,rx,draw,s,up if built else 0)); got+=1
    return got
def small(land,step,draw,cell,cut,rx=9,up=24,kmin=.8,kmax=1.15,seed=0):
    dens=fbm(cell,200+seed,3); y=0.0
    while y<HIGH+30:
        x=rng.uniform(-step,0)
        while x<WIDE+12:
            q,z=x+rng.uniform(-.35,.35)*step,y+rng.uniform(-.35,.35)*step*.62
            if at(LAND,q,z)==land and at(dens,q,z)>cut and free(q,z,rx,up): things.append((z,q,rng.uniform(kmin,kmax),rx,draw,rng.random(),0))
            x+=step
        y+=step*.62
pick=lambda r,*c: c[r.randrange(len(c))]
G=lambda r,*c:(lambda a:mix(a,(255,240,200),r.uniform(0,.16)))(rgb(pick(r,*c)))
big(0,14,28,46,lambda P,r:house(P,r,(236,222,190),rgb(pick(r,"b5654a","a8574a","9b6a48"))),.9,1.2)
small(0,17,lambda P,r:(pine if r.random()<.62 else oak)(P,r,G(r,"6f9160","7f9d62","5f8560")),170,.45,seed=1)
CR=("cbbba6","bfae9f","d3c4ad")
big(1,20,44,104,lambda P,r:rock(P,r,G(r,*CR),44,104),.8,1.3,built=False); big(1,26,28,58,lambda P,r:rock(P,r,G(r,*CR),28,58),built=False); small(1,18,lambda P,r:pine(P,r,G(r,"6d8a72","7f9676")),150,.5,seed=2); small(1,40,lambda P,r:stones(P,r,G(r,*CR)),90,.42,12,12,seed=3)
big(2,6,44,68,crypt,.95,1.15); big(2,34,17,48,dead,.9,1.5,built=False); small(2,27,tomb,150,.47,11,24,seed=4); small(2,19,lambda P,r:pine(P,r,G(r,"5d7070","68786e")),130,.56,seed=5)
big(3,9,60,88,lambda P,r:pyramid(P,r,1),.6,1.35); big(3,8,11,62,obelisk); small(3,34,lambda P,r:palm(P,r),120,.55,14,34,seed=6); small(3,60,lambda P,r:stones(P,r,(214,186,136)),90,.4,12,12,seed=7)
big(4,3,66,56,dome,.9,1.05); big(4,34,24,120,lambda P,r:tower(P,r,r.uniform(76,122)),.85,1.1,1500); big(4,70,22,62,lambda P,r:tower(P,r,r.uniform(28,60)),.85,1.1,2500); small(4,22,lambda P,r:oak(P,r,G(r,"7c9a78","8aa582")),130,.5,seed=8)
big(5,8,72,82,lambda P,r:temple(P,r),.75,1.15,1500); big(5,2,60,88,lambda P,r:pyramid(P,r,1,(236,196,104)),1.2,1.5); big(5,26,12,46,column); small(5,19,lambda P,r:(oak if r.random()<.6 else pine)(P,r,G(r,"8a9c5c","9aa866","778f5c")),160,.5,seed=9)
wetstops=[i for i in STOPS if at(shore,*pos(i))>-34]; assert not wetstops, f"stops in the water: {wetstops}"
things.sort(key=lambda t:t[0]); print(len(things),"things",flush=True)

# ---- buildings settle into the land: the same shapes in the same places, but in its colours and by the same hand
ground_small=np.asarray(img.resize((W//12,H//12),Image.BOX)).astype(np.float32)
GREENS=[("6f9160","7f9d62","5f8560"),("6d8a72","7f9676"),("5d7070","68786e","7b8272"),("8f9a62","a59a62","7d8f5c"),("7c9a78","6f8d70","8aa582"),("8a9c5c","778f5c","6f8a58")]
sheets={}
def soft(h,w,cell,g):
    """Smooth noise, -1..1, for a patch h x w: cut from one large sheet per cell size (a new one each time was slow)."""
    if cell not in sheets:
        n=2200//cell+3; a=np.random.default_rng(cell).random((n,n)).astype(np.float32)
        sheets[cell]=np.asarray(Image.fromarray(a,"F").resize((n*cell,n*cell),Image.BICUBIC))*2-1
    a=sheets[cell]; y,x=int(g.integers(0,a.shape[0]-h)),int(g.integers(0,a.shape[1]-w)); return a[y:y+h,x:x+w]
def soft_gap(i,s): return math.sin(i*1.35+s*40)+.55*math.sin(i*2.9+s*90)>-.35     # clumps with bare stretches between
def bush(P,r,c):
    dk=mix(c,(20,30,30),.4)
    for x,y,q in ((4.5,3.5,5),(-5,4,5.2),(0,6.5,5.8)): P.oval(x,y,q,q*.85,dk if x>0 else mix(c,dk,.3))
    P.oval(-1.2,7.4,3.6,3,c,None); P.oval(-5.6,4.8,2.8,2.4,c,None)
def grass(P,r,c):
    dk=mix(c,INK,.45)
    for i in range(r.randrange(4,7)):
        x=r.uniform(-6,6); h=r.uniform(5,10); b=r.uniform(-3,3); P.poly([(x-1.1,0),(x+1.1,0),(x+b,h)],mix(c,dk,r.uniform(0,.5)),dk,1)
def settle(lay,dr,x,y,k,rx,up_,f,s,y0):
    r=random.Random(s*7919+1); g=np.random.default_rng(int(s*1e9)); land_=int(at(LAND,x,y)); u=R*SS
    left,right,high,low=rx*k*1.9+14,rx*k*2.1+14,up_*k*1.55+30,rx*k*.45+16
    tw,th=int((left+right)*u),int((high+low)*u); ox,oy=x-left,y-high
    tile=Image.new("RGBA",(tw,th),(0,0,0,0)); f(Pen(ImageDraw.Draw(tile),x,y,k,ox,oy),random.Random(s))
    # lines that waver like the trees' do
    a=np.asarray(tile).astype(np.float32); yy_,xx_=np.mgrid[0:th,0:tw]; amp=.8
    sx=np.clip(xx_+amp*soft(th,tw,26,g)+.3*soft(th,tw,9,g),0,tw-1); sy=np.clip(yy_+amp*soft(th,tw,26,g)+.3*soft(th,tw,9,g),0,th-1)
    x0,y1=sx.astype(int),sy.astype(int); fx,fy=(sx-x0)[...,None],(sy-y1)[...,None]; x2,y2=np.minimum(x0+1,tw-1),np.minimum(y1+1,th-1)
    a[...,:3]*=a[...,3:]/255; a=(a[y1,x0]*(1-fx)+a[y1,x2]*fx)*(1-fy)+(a[y2,x0]*(1-fx)+a[y2,x2]*fx)*fy
    al=a[...,3]/255; c=np.where(al[...,None]>.01,a[...,:3]/np.maximum(al,.01)[...,None],0)/255
    # the land's colours: less of its own, some of the ground's and of the green round it
    gy_,gx_=min(H//12-1,max(0,int(y*R/12))),min(W//12-1,max(0,int(x*R/12))); here=ground_small[max(0,gy_-4):gy_+5,max(0,gx_-4):gx_+5].mean((0,1))/255
    tint=here*.55+np.array(rgb(GREENS[land_][0]),np.float32)/255*.45; lum=c@np.array([.3,.59,.11],np.float32)
    c=lum[...,None]+(c-lum[...,None])*.88; c=c*.86+(lum[...,None]*tint/max(.2,float(tint@np.array([.3,.59,.11]))))*.14
    # brushed texture, worn patches, and shade gathering towards the foot
    lowest=np.where(al.max(0)>.4,th-1-np.argmax(al[::-1]>.4,0),-1); rise=(lowest[None,:]-yy_)/u
    c*=(1+.018*soft(th,tw,3,g)+.028*soft(th,tw,14,g)+.04*soft(th,tw,48,g))[...,None]
    streak=soft(th,tw*3,6,g)[:,::3] if tw*3<2000 else soft(th,tw,6,g); c*=(1-.04*np.clip(streak-.25,0,1))[...,None]
    c*=(1-.22*np.exp(-np.clip(rise,0,None)/(4+up_*k*.09)))[...,None]
    moss=np.clip(soft(th,tw,11,g)*.9+.25,0,1)*np.exp(-np.clip(rise,0,None)/4.5)*.4; c+=(np.array(rgb(GREENS[land_][1]),np.float32)/255*.72-c)*moss[...,None]
    # where it stands: a tight dark line and a soft pool under it
    dest=(int(round((ox)*u)),int(round((oy-y0)*u)))
    foot=np.zeros((th,tw),np.float32); cols=np.where(lowest>=0)[0]
    for d in range(-int(5*u),int(2.5*u)): foot[np.clip(lowest[cols]+d,0,th-1),cols]=1
    pool=np.asarray(Image.fromarray((foot*255).astype(np.uint8)).filter(ImageFilter.GaussianBlur(3.6*u))).astype(np.float32)/255; tight=np.asarray(Image.fromarray((foot*255).astype(np.uint8)).filter(ImageFilter.GaussianBlur(1.3*u))).astype(np.float32)/255
    under=np.zeros((th,tw,4),np.uint8); under[...,:3]=(44,44,48); under[...,3]=(np.clip(pool*.55+tight*.3,0,.7)*255).astype(np.uint8)
    out=np.concatenate([np.clip(c,0,1)*255,(al*255)[...,None]],-1).astype(np.uint8)
    paste(lay,Image.fromarray(under),dest); paste(lay,Image.fromarray(out),dest)
    # plants along its foot, over the edge of it
    if len(cols)<8: return
    span=(cols[-1]-cols[0])/u; n=max(3,int(span/(10 if span<70 else 13)))
    spots=sorted(((lowest[q],q) for q in (cols[min(len(cols)-1,int((i+r.uniform(.05,.95))/n*len(cols)))] for i in range(n) if span<45 or soft_gap(i,s))))
    for b,q in spots:
        px,py=ox+q/u,oy+b/u+r.uniform(.5,4)
        if at(keep,px,py)<11 or at(shore,px,py)>-4: continue
        col=mix(rgb(r.choice(GREENS[land_])),(255,240,200),r.uniform(0,.12)); P=Pen(dr,px,py,r.uniform(.6,1.05),0,y0); t=r.random()
        if land_==3: (stones(P,r,(206,180,132)) if t<.45 else grass(P,r,col))
        elif t<(.3 if land_==2 else .58): bush(P,r,col)
        else: grass(P,r,col)
def paste(lay,t,dest):
    """alpha_composite that may hang over the edges."""
    x,y=dest; l,o=max(0,-x),max(0,-y); w,h=min(t.width,lay.width-x),min(t.height,lay.height-y)
    if w>l and h>o: lay.alpha_composite(t.crop((l,o,w,h)),(x+l,y+o))

# shadows first: one soft layer, all falling to the lower right
sh=Image.new("L",(W//2,H//2),0); d=ImageDraw.Draw(sh)
for y,x,k,rx,_,_,_ in things:
    q=R/2; a=rx*k; d.polygon([((x-a*.8)*q,(y-1)*q),((x+a*.9)*q,(y-a*.35)*q),((x+a*2.1)*q,(y+a*.25)*q),((x+a*.9)*q,(y+a*.42)*q)],fill=120)
sh=sh.filter(ImageFilter.GaussianBlur(2.5)).resize((W,H)); img=Image.composite(Image.new("RGB",(W,H),(52,48,62)),img,sh.point(lambda v:int(v*.8)))
band=700; k=0                                    # painted in bands, so the large copy stays small in memory
for top in range(0,HIGH,band):
    pad=170; box_=(0,int(top*R),W,min(H,int((top+band)*R))); y0=top-pad
    lay=Image.new("RGBA",(W*SS,int((band+2*pad)*R)*SS),(0,0,0,0)); dr=ImageDraw.Draw(lay)
    for y,x,kk,rx,f,s,up_ in things:
        if not top-40<y<top+band+pad: continue
        if up_: settle(lay,dr,x,y,kk,rx,up_,f,s,y0)
        else: f(Pen(dr,x,y,kk,0,y0),random.Random(s))
    a=np.asarray(lay).astype(np.float32); al=a[...,3:]/255; pm=np.concatenate([a[...,:3]*al,a[...,3:]],2); hh,ww=pm.shape[0]//SS,pm.shape[1]//SS
    pm=pm.reshape(hh,SS,ww,SS,4).mean((1,3)); cut=int(pad*R); n=box_[3]-box_[1]; pm=pm[cut:cut+n]
    g=np.asarray(img.crop(box_)).astype(np.float32); out=g*(1-pm[...,3:]/255)+pm[...,:3]; img.paste(Image.fromarray(np.clip(out,0,255).astype(np.uint8)),box_[:2])
# one grade over all of it: a little paper, softer blacks, so it sits with the light side of the menus
a=np.asarray(img).astype(np.float32)/255; g=a.mean(2,keepdims=True); a=g+(a-g)*.86; a=a*.9+hexc("f4efe2")*.1; img=Image.fromarray((np.clip(a,0,1)*255).astype(np.uint8))
dest=os.path.join(os.path.dirname(os.path.abspath(__file__)),"../../Godot/assets/challenge_map"); os.makedirs(dest,exist_ok=True); part=-(-H//PARTS)
# each part carries PAD more pixels of its neighbours above and below, or a line shows where two meet
PAD=8; whole=Image.fromarray(np.pad(np.asarray(img),((PAD,PAD+part*PARTS-H),(0,0),(0,0)),mode="edge"))
assert part==1748, "ChallengeMap.cs, PartPx"
for i in range(PARTS): whole.crop((0,i*part,W,(i+1)*part+2*PAD)).save(f"{dest}/map_{i}.jpg",quality=88)
if len(sys.argv)>1:
    p=img.copy(); d=ImageDraw.Draw(p)
    for a,b in TRAIL:
        for x,y in curve(a,b,11)[1:-1]: d.ellipse([(x-7)*R,(y-7)*R,(x+7)*R,(y+7)*R],fill="white",outline=(40,40,46),width=3)
    for i in STOPS: x,y=pos(i); d.ellipse([(x-34)*R,(y-34)*R,(x+34)*R,(y+34)*R],fill=(18,18,20),outline="white",width=6)
    n=3; s=Image.new("RGB",(W*n+40,H//n)); [s.paste(p.crop((0,H-(j+1)*(H//n),W,H-j*(H//n))),(j*(W+20),0)) for j in range(n)]
    p.crop((0,H-1900,W,H-250)).save(sys.argv[1].replace(".jpg","_a.jpg")); p.crop((0,int(3000*R),W,int(4100*R))).save(sys.argv[1].replace(".jpg","_b.jpg")); s.thumbnail((2000,2000)); s.save(sys.argv[1])
