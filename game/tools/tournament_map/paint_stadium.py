"""Paints the stadium behind the tournament's results (Godot/assets/tournament/stadium.jpg) with the Challenges painter's
own source (../challenge_map/paint.py). python paint_stadium.py (about a minute)."""
import re, math, random
import os; HERE=os.path.dirname(os.path.abspath(__file__)); OUT=os.path.join(HERE,"../../Godot/assets/tournament"); SRC=os.path.join(HERE,"../challenge_map/paint.py")
src=open(SRC,encoding="utf-8").read(); WIDE,HIGH=1920,1200
TR=[((960,1190),(960,1150))]; ST=[(x,y) for x in range(0,1921,40) for y in range(180,1201,40) if math.hypot((x-960)/985,(y-(770 if y<770 else 835))/530)<1]
def curve(a,b,n=60): return [a,b]
def sub(a,b):
    global src
    assert src.count(a)==1,(src.count(a),a); src=src.replace(a,b)
sub("from layout import *",""); sub("R = 1.5 ","R = 1.0 ")
sub("way=near([p for a,b in TRAIL for p in curve(a,b,26)]); stop=near([pos(i) for i in STOPS])","way=near([p for a,b in TR for p in curve(a,b,26)]); stop=near(ST)")
e=re.search(r"^edges=.*$",src,re.M).group(0); sub(e,"edges=[1200,1200,1200,0,0]"); sub("LW=land_w();","_z=np.zeros((h3,w3),np.float32); LW=[_z+(1 if i==3 else 0) for i in range(6)];"); sub("SEA=.415","SEA=.415\nwet=wet+.13")
i=src.index("big(0,14,"); k2=src.index("things.sort(")
src=src[:i]+"""
CX,CY=960,770
def E(P,rx,ry,c,ink=INK,w=2,dy=0): P.oval(0,-dy,rx,ry,c,ink,w)
def bowl(P,r):
    c=(232,208,154); dk=mix(c,(60,50,60),.45)
    E(P,1010,560,dk,INK,4,70); P.poly([(-1010,0),(1010,0),(1010,-70),(-1010,-70)],dk,None); E(P,1010,560,c,INK,4)
    n=9
    for j in range(n):
        t=j/n; rx,ry=lerp(975,560,t),lerp(535,268,t); E(P,rx,ry,mix(c,(120,84,76),.10+.05*(j%2)+.18*t),mix(c,INK,.55),2,t*26)
        E(P,rx-9,ry-6,mix(c,(120,84,76),.34+.12*t),None,0,t*26+5)
        # the crowd on this step
        m=int(230-90*t)
        for q in range(m):
            a=q/m*2*math.pi+r.uniform(-.006,.006); rr=.965; x,y=math.cos(a)*rx*rr,math.sin(a)*ry*rr-t*26
            if r.random()<.1: continue
            col=mix(rgb(pick(r,'b5564a','4f7a9c','d0a048','6f8f5a','efe6d2','8a6a86','5a5560','c98a5a')),(235,214,170),.28); s=lerp(7.2,5.2,t)*(1.12 if y<0 else .92)
            P.oval(x,y+s*.2,s,s*1.15,col,mix(col,INK,.6),1); P.oval(x,y+s*1.7,s*.62,s*.66,mix((236,196,150),(120,80,60),r.random()*.5),INK,1)
    for q in range(16):                                              # stairs down to the sand
        a=q/16*2*math.pi+.19; w=.012; P.poly([(math.cos(a-w)*970,math.sin(a-w)*532),(math.cos(a+w)*970,math.sin(a+w)*532),(math.cos(a+w)*565,math.sin(a+w)*270-24),(math.cos(a-w)*565,math.sin(a-w)*270-24)],mix(c,(255,250,230),.4),mix(c,INK,.5),1)
    E(P,565,272,mix(c,(70,50,56),.5),INK,3,26); E(P,548,258,(222,190,130),INK,3,46); E(P,470,216,(240,214,156),(184,142,90),3,50); E(P,440,200,(236,208,148),(184,142,90),2,50)
    for q in range(26):
        a=q/26*2*math.pi+.1; x,y=math.cos(a)*1000,math.sin(a)*553
        if y<-30: continue
        P.line([(x,y),(x,y+74)],INK,5); cc=[(186,72,60),(214,164,66),(70,110,150)][q%3]; P.poly([(x,y+74),(x+44,y+61),(x,y+46)],cc)
def put(x,y,k,rx,up,f): taken.append((x,y,rx*k,up*k)); things.append((y,x,k,rx,f,rng.random(),up))
for x,y,k in ((330,190,1.5),(1290,150,1.45),(1760,235,1.1),(90,250,1.0),(700,120,.9)): put(x,y,k,60,88,lambda P,r:pyramid(P,r,1))

for x,y,k in ((52,1150,1.5),(1868,1140,1.5)): put(x,y,k,26,46,lambda P,r:house(P,r,(236,214,170),(198,150,104)))
big(3,14,11,62,obelisk,1.0,1.5); big(3,5,26,46,lambda P,r:house(P,r,(236,214,170),(198,150,104)),1.0,1.3); small(3,30,lambda P,r:palm(P,r),110,.42,14,34,1.1,1.6,seed=6); small(3,50,lambda P,r:stones(P,r,(214,186,136)),90,.4,12,12,seed=7)
"""+src[k2:]
# the bowl is far larger than a painting band: draw it once on its own layer, over the finished land
src=src[:src.index("dest=os.path.join(")]+"""
lay=Image.new("RGBA",(W*2,H*2),(0,0,0,0)); bowl(Pen(ImageDraw.Draw(lay),CX,CY,1,0,0),random.Random(5))
# the bowl settles into the land as the other buildings do: wavering lines, the ground's tint, brushed patches, darker and mossier to its foot
g=np.random.default_rng(3); q=np.asarray(lay).astype(np.float32); hh,ww=q.shape[:2]; yy_,xx_=np.mgrid[0:hh,0:ww]
def big_soft(cell,seed): 
    a=np.random.default_rng(seed).random((hh//cell+3,ww//cell+3)).astype(np.float32); return np.asarray(Image.fromarray(a,"F").resize((ww,hh),Image.BICUBIC))*2-1
ix=np.clip(xx_+2.6*big_soft(60,1)+1.0*big_soft(16,2),0,ww-1).astype(int); iy=np.clip(yy_+2.6*big_soft(60,3)+1.0*big_soft(16,4),0,hh-1).astype(int); q=q[iy,ix]; c=q[...,:3]/255
lum=c@np.array([.3,.59,.11],np.float32); tint=np.array([.80,.69,.49],np.float32); c=lum[...,None]+(c-lum[...,None])*.88; c=c*.84+lum[...,None]*tint/float(tint@np.array([.3,.59,.11]))*.16
c*=(1+.03*big_soft(4,5)+.05*big_soft(26,6)+.07*big_soft(120,7))[...,None]
u_=np.hypot((xx_/2-CX)/1010,(yy_/2-CY-0)/560); low=np.clip((np.hypot((xx_/2-CX)/1010,(yy_/2-CY-70)/560)-.90)/.10,0,1)*(yy_/2>CY); c*=(1-.30*low)[...,None]
moss=np.clip(big_soft(30,8)*.9+.2,0,1)*np.clip((u_-.955)/.045,0,1)*.5; c+=(np.array([.50,.53,.34],np.float32)-c)*moss[...,None]
lay=Image.fromarray(np.concatenate([np.clip(c,0,1)*255,q[...,3:]],-1).astype(np.uint8)); dr=ImageDraw.Draw(lay); rr=random.Random(12)
# plants and stones over its edge, clumps with bare stretches between; then whatever stands in front of it
def edge(a,out=0): 
    s_=math.sin(a); return CX+math.cos(a)*(1010+out),(CY+s_*(560+out*.6)+(70 if s_>0 else 0))
for i in range(330):
    a=i/330*2*math.pi; x,y=edge(a,rr.uniform(-3,12))
    if not(-20<x<W+20 and -20<y<H+30) or not soft_gap(i,.37): continue
    P=Pen(dr,x,y+rr.uniform(0,6),rr.uniform(.9,1.6),0,0); t=rr.random(); col=mix(rgb(rr.choice(GREENS[3])),(255,240,200),rr.uniform(0,.15))
    (stones(P,rr,(206,180,132)) if t<.3 else bush(P,rr,col) if t<.68 else grass(P,rr,col))
for y,x,k,rx,f,s_,up_ in things:
    if y>CY:
        if up_: settle(lay,dr,x,y,k,rx,up_,f,s_,0)
        else: f(Pen(dr,x,y,k,0,0),random.Random(s_))
lay=lay.resize((W,H),Image.LANCZOS)
sha=lay.getchannel("A").filter(ImageFilter.GaussianBlur(16)); img.paste((60,48,52),(0,14),sha.point(lambda v:int(v*.5))); img.paste(lay,(0,0),lay)
a=np.asarray(img).astype(np.float32)/255; Y,X=np.mgrid[0:H,0:W]; mask=np.asarray(lay.getchannel("A"))[...,None]/255
gr=noise(4,3); gr=np.asarray(Image.fromarray(gr.astype(np.float32),"F").resize((W,H),Image.BICUBIC))[...,None]; g2=np.asarray(Image.fromarray(fbm(120,77,5).astype(np.float32),"F").resize((W,H),Image.BICUBIC))[...,None]
a=a*(1-mask*(.10*(gr-.3)+.34*(g2-.45))); a=np.clip(a,0,1); os.makedirs(OUT,exist_ok=True); Image.fromarray((a*255).astype(np.uint8)).save(OUT+'/stadium.jpg',quality=90)
"""
exec(compile(src,"stad","exec"))
