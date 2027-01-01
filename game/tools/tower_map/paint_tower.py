"""Paints the Gauntlet's sky tower (Godot/assets/gauntlet/tower_0..3.jpg, top to bottom) with the Challenges painter's own pens; the halls,
rivals and plaques are laid over it by the game (RiftMenu.Tower.cs, same numbers as tlay.py). python paint_tower.py (about a minute), then kit.py."""
import math,random,os
import numpy as np
from PIL import Image,ImageDraw,ImageFilter
from tlay import *
R=1.5; SS=2; W,H=int(WIDE*R),int(HIGH*R); rng=random.Random(5)
src=open(os.path.join(os.path.dirname(os.path.abspath(__file__)),"../challenge_map/paint.py"),encoding="utf-8").read()
def part(a,b): i=src.index(a); return src[i:src.index(b,i)]
exec("def lerp"+part("(a,b,t): return a+(b-a)*t","\ndef noise")); exec("hexc="+part("lambda c:np.array([int","\n")); exec(part("def mix","things=[]"))
Y,X=np.mgrid[0:H,0:W].astype(np.float32); X/=R; Y/=R
def vn(u,v,seed,n=1):
    out=0;tot=0
    for o in range(n):
        g=np.random.default_rng(seed+o).random((256,256)).astype(np.float32); a,b=u*2**o+40,v*2**o+40
        ui,vi=np.floor(a).astype(int),np.floor(b).astype(int); fu,fv=(a-ui).astype(np.float32),(b-vi).astype(np.float32); fu=fu*fu*(3-2*fu); fv=fv*fv*(3-2*fv); q=lambda i,j:g[(vi+j)%256,(ui+i)%256]
        out=out+.5**o*((q(0,0)*(1-fu)+q(1,0)*fu)*(1-fv)+(q(0,1)*(1-fu)+q(1,1)*fu)*fv); tot+=.5**o
    return out/tot
def blur_(m,s): return np.asarray(Image.fromarray((np.clip(m,0,1)*255).astype(np.uint8)).filter(ImageFilter.GaussianBlur(s*R))).astype(np.float32)/255
def over(b,c,a): return b+(c-b)*a[...,None]
def layer(): return Image.new("RGBA",(W*SS,H*SS),(0,0,0,0))
def put(b,lay,soft=0):
    lay=lay.resize((W,H),Image.BOX); lay=lay.filter(ImageFilter.GaussianBlur(soft)) if soft else lay; a=np.asarray(lay).astype(np.float32)/255; return over(b,a[...,:3],a[...,3])
def cloud(d,x,y,w,seed,a=255):
    """Heaped puffs: a dark rim, shade below, light above."""
    r=random.Random(seed); u=R*SS; n=int(10+w/22); P=[]
    for i in range(n):
        t=i/(n-1)*2-1; e=math.sqrt(max(0,1-t*t)); P.append((x+t*w*.5,y-r.uniform(0,.13)*w*e,w*(.03+.075*e)*r.uniform(.75,1.25)))
    for dx,dy,q,c in ((0,.05,1.07,(150,166,192)),(0,.03,1.0,(196,209,227)),(-.12,-.12,.86,(232,238,246)),(-.25,-.3,.6,(255,254,250))):
        for a_,b_,z in P: d.ellipse([(a_+dx*z-z*q)*u,(b_+dy*z-z*q*.82)*u,(a_+dx*z+z*q)*u,(b_+dy*z+z*q*.82)*u],fill=c+(a,))
# ---- sky by height, then the sea and the island
SEA=FOOT-215; ys=[0,500,1300,2300,SEA-330,SEA]; cs=["f0dfe8","dcd9ee","c4d8ee","cfe3ee","f3e8cd","f7dcae"]
b=np.stack([np.interp(Y,ys,[hexc(c)[i] for c in cs]) for i in range(3)],-1).astype(np.float32)
rays=np.clip(vn(np.arctan2(X-CX,Y+300)*14,Y*0+2,71,2)-.42,0,1)*smooth(1500,100,Y); b=over(b,hexc("fff6dc"),np.clip(rays*1.5,0,.55))
sea=smooth(SEA-1,SEA+1,Y); d_=np.maximum(Y-SEA,0); wv=vn(X/(30+d_*.35),np.sqrt(d_)*2.1,31,3); c=hexc("b9d9da")+(hexc("478093")-hexc("b9d9da"))*smooth(0,330,d_)[...,None]; b=over(b,c*(.84+.3*wv)[...,None],sea)
gl=np.exp(-((X-CX-250)/90)**2)*sea*smooth(.55,.75,wv); b=over(b,hexc("fff0c8"),gl*.6)
e=((X-CX)/(590*(1+.1*(vn(X/60,Y/60,5,3)-.5))))**2+((Y-FOOT-36)/(128*(1+.25*(vn(X/70,Y/50,6,3)-.5))))**2
b=over(b,hexc("f4f2e2"),smooth(1.2,1.1,e)*.8); b=over(b,hexc("e4d09c")*(.88+.2*vn(X/20,Y/10,9,3))[...,None],smooth(1.05,1.02,e)); b=over(b,hexc("93aa68")*(.78+.4*vn(X/40,Y/22,81,4))[...,None],smooth(.88,.82,e+.25*(vn(X/50,Y/40,12,3)-.5)))
L=layer(); d=ImageDraw.Draw(L); r_=random.Random(12)
for i in range(30):
    y=260+i*(SEA-420)/30+r_.uniform(-40,40); s=-1 if i%2 else 1; cloud(d,CX+s*r_.uniform(400,620),y,r_.uniform(190,380),100+i,240)
b=put(b,L)
# ---- the tower
half=np.interp(Y,[TOP,FOOT],[R0,R1]).astype(np.float32); s=(X-CX)/half; cs_=np.sqrt(np.clip(1-s*s,0,1)); v=Y-cs_*BUL; ins=((np.abs(s)<1)&(v>TOP)&(v<FOOT)).astype(np.float32); th=np.arcsin(np.clip(s,-1,1))
q=(FOOT-v)/FL; fi=np.clip(np.floor(q),0,N-1).astype(int); fy=(FOOT-v)-fi*FL             # fy: height above this floor's foot
zone=fi//4; ZC=np.stack([hexc(c) for c in ("e0cfa8","dcbfa6","e6e6ea","f3e6bd")]); ZT=np.stack([hexc(c) for c in ("7f9d62","b5604e","5f8fc4","d9a53c")])
row=np.floor(fy/15).astype(int)+fi*20; bx=th*9+(row%2)*.5; fx=np.abs(bx-np.round(bx))*half/9*cs_; my=np.abs(fy/15-np.round(fy/15))*15; mort=((my<.9)|(fx<.9)).astype(np.float32); tone=np.random.default_rng(3).random((400,97))[row%400,np.floor(bx).astype(int)%97].astype(np.float32)
st=ZC[zone]*(.9+.13*tone)[...,None]*(1-.15*mort*np.where(zone==2,.6,1))[...,None]*(.92+.16*vn(X/46,Y/46,15,4))[...,None]
st*=(1-.18*smooth(.6,.8,vn(th*14,Y/190,19,3))*smooth(FL,60,fy))[...,None]                          # rain streaks under the ledges
# half columns beside each hall
for cx_ in (-.565,.565):
    a=np.abs(s-cx_)/.034; sh=np.clip(1.08-.38*(s-cx_)/.034,.6,1.15); st=np.where((a<1)[...,None],np.clip(hexc("f6eed8")*sh[...,None],0,1),st); st=np.where((np.abs(a-1)<.09)[...,None],hexc("5a4c44"),st)
    cap=((a<1.45)&(((fy>FL-24)&(fy<FL-10))|((fy>LED)&(fy<LED+12)))); st=np.where(cap[...,None],hexc("fbf4e0"),st)
# side windows, narrower as the wall turns away
win=np.zeros((H,W),np.float32)
for wx in WINS:
    ww=17*math.sqrt(1-wx*wx)/.75; dx=(X-(CX+wx*half)); 
    def arch(p): hh=LED+100; return ((np.abs(dx)<ww+p)&(fy>LED+38-p)&(fy<hh))|(((dx/(ww+p))**2+((fy-hh)/(20+p))**2<1)&(fy>=hh))
    st=np.where(arch(7)[...,None],hexc("f7efd8"),st); st=np.where(arch(1.6)[...,None],hexc("4a3e3c"),st); w_=arch(0); st=np.where(w_[...,None],hexc("56607c")*(1.15-.5*(fy-LED-38)/90)[...,None],st); st=np.where((w_&((np.abs(dx)<1.2)|(np.abs(fy-LED-78)<1.2)))[...,None],hexc("3a3440"),st); win=np.maximum(win,w_*ins)
# the ledge of every floor: a coloured frieze between two mouldings; each fourth is grander
led=fy<LED; k=fy/LED; fr=hexc("f7efd8")*np.where((k>.86)|(k<.12),1.03,.93)[...,None]; fr=np.where(((np.abs(k-.86)<.035)|(np.abs(k-.12)<.03)|(np.abs(k-1)<.03))[...,None],hexc("5a4c44"),fr)
tri=np.abs((th*22)%1-.5)*2; pat=(k>.2)&(k<.78)&(tri<(k-.2)/.58); fr=np.where((pat&(np.abs(s)>.6))[...,None],ZT[zone]*.95,fr)
st=np.where(led[...,None],fr,st); st*=(1-.42*np.exp(-np.maximum(FL-fy,0)/9))[...,None]
lit=np.clip(1.09-.6*smooth(-.3,1.05,s)-.16*smooth(-.72,-1,s),.3,1.1); c=st*lit[...,None]; c=c+(hexc("6d6a90")-c)*(.30*smooth(.2,1,s))[...,None]
b=over(b,c,ins); b=over(b,hexc("3a322e"),np.clip(1-np.abs(np.abs(s)-1)*half/2.3,0,1)*(v>TOP)*(v<FOOT))
# ---- the roof: a duelling floor in a ring of columns under a gold dome
L=layer(); d=ImageDraw.Draw(L); P=Pen(d,CX,TOP,1,0,0); r0=R0
def ring(y,rx,ry,h,c,w=3): P.oval(0,y,rx,ry,mix(c,INK,.3)); P.poly([(-rx,y),(rx,y),(rx,y+h),(-rx,y+h)],mix(c,INK,.12),None); P.line([(-rx,y),(-rx,y+h)],w=w); P.line([(rx,y),(rx,y+h)],w=w); P.oval(0,y+h,rx,ry,c,w=w)
ring(-BUL,r0+20,34,22,(247,236,204)); ring(-BUL+22,r0-4,30,12,(236,214,160)); P.oval(0,BUL-12,r0-40,20,(244,220,150),(190,150,96),3); P.oval(0,BUL-12,r0-90,12,(252,236,184),(190,150,96),3)
rr=r0-26; hC=128
def colu(t): 
    x,y=math.cos(t)*rr,16-math.sin(t)*22; c=(250,242,220) if x<60 else (216,202,182)
    P.poly([(x-10,y),(x+10,y),(x+8,y+hC),(x-8,y+hC)],c); P.poly([(x+2,y),(x+10,y),(x+8,y+hC),(x+2,y+hC)],mix(c,INK,.22),None); P.poly([(x-14,y-3),(x+14,y-3),(x+14,y+6),(x-14,y+6)],(252,246,228)); P.poly([(x-14,y+hC-6),(x+14,y+hC-6),(x+14,y+hC+3),(x-14,y+hC+3)],(252,246,228))
for i in range(1,8): colu(-math.pi*i/8)
yb=16+hC; ring(yb,rr+22,26,22,(250,240,212)); 
dome=[(math.cos(a)*(rr+6),yb+24+math.sin(a)*150) for a in [math.pi*i/40 for i in range(41)]]; P.poly(dome+[(-(rr+6)+j*(rr+6)/10,yb+24-math.sin(math.pi*j/20)*20) for j in range(21)],(226,170,66),w=4)
rib=lambda f,j:(f*math.cos(math.pi/2*j/16)*(rr+6),yb+24+math.sin(math.pi/2*j/16)*150-(1-math.sin(math.pi/2*j/16))*math.sqrt(max(0,1-f*f))*20)
G_=60
for i in range(G_):                                            # gores: light from the left, a soft shine
    f0,f1=(math.cos(math.pi*(1-(i+o)/G_)) for o in (0,1.05)); m_=(f0+f1)/2; li=1.0-.42*smooth(-.35,1,m_)-.16*smooth(-.7,-1,m_)+.0; sh=math.exp(-((m_+.42)/.13)**2)
    for j in range(16):
        c=mix(mix((238,186,80),(120,70,30),1-float(li)),(255,240,186),min(.85,sh*(.25+.6*math.exp(-((j-7)/4)**2)))); P.poly([rib(f0,j),rib(f1,j),rib(f1,j+1.04),rib(f0,j+1.04)],c,None)
P.line(dome,w=4); P.line([rib(-1+k/20,0) for k in range(41)],w=3)
for i in range(1,10): P.line([rib(math.cos(math.pi*i/10),j) for j in range(17)],(140,90,30),3)
P.oval(0,yb+178,17,16,(244,196,92)); P.poly([(-6,yb+190),(6,yb+190),(0,yb+246)],(244,196,92)); P.oval(0,yb+172,30,8,(214,156,56))
for i in (1.5,2.5,5.5,6.5): colu(math.pi*i/8+0)
b=put(b,L)
# ---- trees and vines round the foot, a door
things=[]
for _ in range(1500):
    x,y=rng.uniform(CX-560,CX+560),rng.uniform(FOOT-20,FOOT+150); k=((x-CX)/540)**2+((y-FOOT-36)/104)**2
    if k<1 and (abs(x-CX)>R1+6 or y>FOOT+62) and abs(x-CX)>50+(y-FOOT)*.35: things.append((y,x,rng.uniform(.95,1.5),(lambda P,r:palm(P,r)) if rng.random()<.3 else (lambda P,r:oak(P,r,rgb(("7f9d62","6f9160","8fa866")[r.randrange(3)]))),rng.random()))
way=smooth(1,.75,np.abs(X-CX)/(46+np.maximum(Y-FOOT,0)*.33))*(Y>FOOT+BUL*.9)*smooth(1.12,1.04,e); b=over(b,hexc("ecdcb2")*(.9+.16*vn(X/14,Y/7,8,3))[...,None],way)
things.sort(key=lambda t:t[0]); L=layer(); d=ImageDraw.Draw(L)
for y,x,k,f,z in things: f(Pen(d,x,y,k,0,0),random.Random(z))
r_=random.Random(4)
for side in (-1,1):                                            # ivy up the lowest floors
    for _ in range(620):
        h=abs(r_.gauss(0,1))*250; t=side*(1-abs(r_.gauss(0,.10))-h/9000); 
        if abs(t)<.62: continue
        y=FOOT-h; hf=np.interp(y,[TOP,FOOT],[R0,R1]); x=CX+t*hf; z=r_.uniform(3.5,7.5); g=mix(rgb(r_.choice(("6f9160","7f9d62","5b8052"))),INK,.32 if t>0 else .06); d.ellipse([(x-z)*3,(y+BUL*math.sqrt(1-t*t)-z*.8)*3,(x+z)*3,(y+BUL*math.sqrt(1-t*t)+z*.8)*3],fill=g+(255,),outline=mix(g,INK,.5)+(255,),width=2)
b=put(b,L); L=layer(); d=ImageDraw.Draw(L); r_=random.Random(31)
for i in range(17): y=1000+i*(SEA-1250)/17; s_=-1 if i%2 else 1; cloud(d,CX+s_*r_.uniform(430,560),y+60,r_.uniform(170,260),300+i,250)
b=put(b,L,1); raw=np.clip(b,0,1); g=raw.mean(2,keepdims=True); day=(g+(raw-g)*.94)*.94+hexc("f4efe2")*.06; 
OUT=os.path.join(os.path.dirname(os.path.abspath(__file__)),"../../Godot/assets/gauntlet"); PART,PAD=1580,8      # each part carries PAD more pixels of its neighbours, or a line shows where two meet
w8=np.pad((day*255).astype(np.uint8),((PAD,PAD+4*PART-H),(0,0),(0,0)),mode="edge")
for i in range(4): Image.fromarray(w8[i*PART:(i+1)*PART+2*PAD]).save(f"{OUT}/tower_{i}.jpg",quality=88)
# ---- night, smaller: only the far view needs it; every hall lit
l=raw@np.array([.3,.59,.11],np.float32); n=np.stack([l*.20,l*.24+.01,l*.42+.035],-1)*(.8+.25*raw); hall=((np.abs(X-CX)<HW)&(fy>LED)&(fy<LED+HH-60))|((((X-CX)/HW)**2+((fy-LED-HH+60)/60)**2<1)&(fy>=LED+HH-60)); hall=hall*ins
lit_=np.maximum(hall,win*(np.random.default_rng(4).random((99,99))[fi%99,(s*9).astype(int)%99]>.35)).astype(np.float32); n=over(n,hexc("ffcf70"),lit_*.92)+(blur_(lit_,10)*(1-lit_)*.75)[...,None]*np.array([1.,.7,.3],np.float32)
rs=np.random.default_rng(8); st=np.zeros((H,W),np.float32); st[rs.integers(0,int(SEA*R),2400),rs.integers(0,W,2400)]=rs.uniform(.3,1,2400); st=np.minimum(1,blur_(st,.9)*12)*(1-ins)*(1-((np.abs(X-CX)<R0+22)&(Y>TOP-250)&(Y<FOOT))); n=n+st[...,None]*.8*(sea<.5)[...,None]
# curtains drawn in every hall, their folds against the light
fold=.5+.5*np.sin((X-CX)/HW*math.pi*12); n=n*(1-(hall*(.18+.3*fold))[...,None]*np.array([.6,.85,1.],np.float32))
far=Image.fromarray((np.clip(n,0,1)*255).astype(np.uint8)); Z=.40; WN,HN=1400,1200                       # the dark side: this tower from far off, under the stars
far=np.asarray(far.resize((int(WIDE*Z),int(HIGH*Z)),Image.LANCZOS)).astype(np.float32)/255
yy,xx=np.mgrid[0:HN,0:WN].astype(np.float32); sk=np.zeros((HN,WN,3),np.float32)+np.array([.086,.125,.29],np.float32); rs=np.random.default_rng(7)
st=np.zeros((HN,WN),np.float32); st[rs.integers(0,HN,420),rs.integers(0,WN,420)]=rs.uniform(.3,1,420); st=np.asarray(Image.fromarray((st*255).astype(np.uint8)).filter(ImageFilter.GaussianBlur(.8))).astype(np.float32)/255; sk+=np.minimum(st*7,.9)[...,None]
y0,x0=505-30,WN//2-int(CX*Z); fh=min(far.shape[0],HN-y0); fx=np.arange(far.shape[1])/far.shape[1]; a=(np.clip(fx/.17,0,1)*np.clip((1-fx)/.14,0,1))[None,:]*np.clip(np.arange(fh)/60,0,1)[:,None]
sk[y0:y0+fh,x0:x0+far.shape[1]]=sk[y0:y0+fh,x0:x0+far.shape[1]]*(1-a[...,None])+far[:fh]*a[...,None]
gl=np.exp(-(((xx-WN/2)/190)**2+((yy-620)/70)**2)); sk+=gl[...,None]*np.array([1.,.8,.4],np.float32)*.16
t=yy/HN; d_=np.interp(t,[0,.36,.5,.66,.84,1],[.85,.4,0,.1,.8,.92])[...,None]; sk=sk*(1-d_)+np.array([.024,.031,.094],np.float32)*d_
Image.fromarray((np.clip(sk,0,1)*255).astype(np.uint8)).save(f"{OUT}/night.jpg",quality=90); print("ok",W,H)
