"""Paints the Tournament bracket's land (Godot/assets/tournament/desert.jpg) with the Challenges painter's own source
(../challenge_map/paint.py: its functions, another layout). TournamentScreen.cs lays the bracket over the same roads.
python paint_bracket.py (about a minute; `city` = the Battle City version the user passed over)."""
import sys, re, random, math
import os; HERE=os.path.dirname(os.path.abspath(__file__)); OUT=os.path.join(HERE,"../../Godot/assets/tournament"); SRC=os.path.join(HERE,"../challenge_map/paint.py")
K=(sys.argv+["desert"])[1]; WIDE,HIGH=1300,1200
ys=[222+i*120 for i in range(8)]; m=[(ys[2*i]+ys[2*i+1])/2 for i in range(4)]; f=[(m[0]+m[1])/2,(m[2]+m[3])/2]; c=sum(f)/2
TR=[((325,ys[i]),(425,m[i//2])) for i in range(8)]+[((655,m[i]),(735,f[i//2])) for i in range(4)]+[((930,f[0]),(1030,c-70)),((930,f[1]),(985,c+99))]
ST=[(x,y) for y in ys for x in (100,170,240,300)]+[(x,y) for y in m for x in (450,530,620)]+[(x,y) for y in f for x in (760,840,910)]+[(x,y) for x in (985,1040,1100,1165) for y in (c-70,c-10,c+50)]
def curve(a,b,n=60):
    dx=b[0]-a[0]; return [((1-t)**3*a[0]+3*t*(1-t)**2*(a[0]+dx*.65)+3*t*t*(1-t)*(b[0]-dx*.65)+t**3*b[0],(1-t)**3*a[1]+3*t*(1-t)**2*a[1]+3*t*t*(1-t)*b[1]+t**3*b[1]) for t in (i/n for i in range(n+1))]
if __name__=="__main__":
    src=open(SRC,encoding="utf-8").read(); L=4 if K=="city" else 3
    def sub(a,b):
        global src
        assert src.count(a)==1,(src.count(a),a); src=src.replace(a,b)
    sub("from layout import *",""); sub("way=near([p for a,b in TRAIL for p in curve(a,b,26)]); stop=near([pos(i) for i in STOPS])","way=near([p for a,b in TR for p in curve(a,b,26)]); stop=near(ST)")
    sub("stop-26","stop-30"); e=re.search(r"^edges=.*$",src,re.M).group(0); sub(e,f"edges={[1200]*L+[0]*(5-L)}")
    sub("LW=land_w();",f"_z=np.zeros((h3,w3),np.float32); LW=[_z+(1 if i=={L} else 0) for i in range(6)];")
    sub("SEA=.415","SEA=.415\nwet=wet+%s"%(".03" if K=="city" else ".13"))
    if K=="city":
        sub("relief=hgt*150","relief=hgt*62"); sub('("c4c8c9","9aa3aa")','("dcd6c6","bdb9ae")')
    i=src.index("big(0,14,"); k2=src.index("things.sort(")
    own=f"C0={c}\n"+"""
def bowl(P,r):
    c=(214,206,190) if L==4 else (232,208,154); dk=mix(c,(60,50,60),.45); w=132
    P.oval(4,30,w,72,dk); P.poly([(-w+4,30),(w+4,30),(w+4,62),(-w+4,62)],dk,None); P.oval(4,62,w,72,c)
    for i in range(19):
        a=math.pi+i*math.pi/18; x,y=4+math.cos(a)*w*.985,46+math.sin(a)*70
        P.poly([(x-5,y-9),(x+5,y-9),(x+5,y+4),(x,y+9),(x-5,y+4)],(74,62,62),INK,2)
    for k,s in ((.88,.93),(.77,.82),(.66,.7)): P.oval(4,60,w*k,72*s*.96,mix(c,(110,84,80),.16 if k!=.77 else .3))
    P.oval(4,56,w*.56,72*.56,(236,214,160)); P.oval(4,56,w*.46,72*.45,(244,226,178),(190,150,96),2)
    for i in range(10):
        a=.25+i*(math.pi-.5)/9; x,y=4+math.cos(a)*w*.97,62+math.sin(a)*70; P.line([(x,y),(x,y+30)],INK,3); P.poly([(x,y+30),(x+17,y+25),(x,y+19)],[(186,72,60),(214,164,66),(70,110,150)][i%3])
def put(x,y,k,rx,up,f): taken.append((x,y,rx*k,up*k)); things.append((y,x,k,rx,f,rng.random(),up))
def tent(P,r):
    c=rgb(pick(r,'b5564a','4f7a9c','d0a048','6f8f5a')); w=(244,236,214)
    P.poly([(-20,0),(20,0),(20,16),(-20,16)],w); P.poly([(6,0),(20,0),(20,16),(6,16)],mix(w,INK,.25),None)
    for i in range(4): P.poly([(-24+i*12,16),(-12+i*12,16),(0,42)],c if i%2==0 else w)
    P.line([(0,42),(0,54)],INK,3); P.poly([(0,54),(12,50),(0,46)],c); P.poly([(-5,0),(5,0),(0,14)],(70,54,50))
put(1072,C0+72,1.0,140,130,bowl)
"""
    own=own.replace("L==4",str(L==4))
    if L==4: own+="""
for x,y in ((985,880),(1130,860),(560,470)): put(x,y,.95,24,50,tent)
big(4,26,24,120,lambda P,r:tower(P,r,r.uniform(76,122)),.8,1.05,2500); big(4,75,22,62,lambda P,r:tower(P,r,r.uniform(26,60)),.7,1.0,5000); small(4,20,lambda P,r:oak(P,r,G(r,"7c9a78","8aa582")),120,.6,seed=8)
"""
    else: own+="""
for x,y in ((985,880),(1130,860),(560,470),(1010,905),(560,960)): put(x,y,.95,24,50,tent)
big(3,9,60,88,lambda P,r:pyramid(P,r,1),.55,1.1,2500); big(3,9,11,62,obelisk); big(3,9,26,46,lambda P,r:house(P,r,(236,214,170),(198,150,104)),.9,1.1); small(3,26,lambda P,r:palm(P,r),110,.5,14,34,seed=6); small(3,50,lambda P,r:stones(P,r,(214,186,136)),90,.4,12,12,seed=7)
"""
    src=src[:i]+own+src[k2:]; src=src[:src.index("dest=os.path.join(")]+"os.makedirs(OUT,exist_ok=True); img.save(f'{OUT}/{K}.jpg',quality=90)\n"   # night is made from it in the game (RiftMenu.Desert.cs)
    exec(compile(src,SRC,"exec"))
