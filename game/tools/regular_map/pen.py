"""The painting kit of the REGULAR places. Everything is given in its daylight colour; at night the same drawing is turned to
moonlight (Sc.c), so both halves of a scene line up by construction. Lamps and windows are lit only at night."""
from kit import *
import places as PL
W,H=1920,1200
def rgb(c): return [int(c[i:i+2],16) for i in (1,3,5)]
class Sc:
    def __init__(s,n,seed,haze,nhaze="#5468a8"):
        s.n=n; s.r=random.Random(seed); s.rl=random.Random(seed+500); s.o=[]; s.haze=nhaze if n else haze
    def c(s,c):
        if not s.n or c.startswith("url"): return c
        r,g,b=rgb(c); l=.3*r+.59*g+.11*b; return "#%02x%02x%02x"%tuple(int(min(255,max(0,v))) for v in (.36*r+.02*l+8,.37*g+.06*l+12,.40*b+.17*l+36))
    def a(s,*t): s.o.append("".join(t))
    def g(s,*st,x=0,raw=False):
        i=PL.uid(); s.a(f'<defs><linearGradient id="{i}" x1="0" y1="0" x2="{x}" y2="{0 if x else 1}">'+"".join(f'<stop offset="{q[0]}" stop-color="{q[1] if raw else s.c(q[1])}" stop-opacity="{q[2] if len(q)>2 else 1}"/>' for q in st)+"</linearGradient></defs>"); return f"url(#{i})"
    def fade(s,c,t=.55,m=.4):
        """A colour that sinks into the haze at its foot."""
        c=s.c(c); return s.g((0,c),(m,c),(1,mix(c,s.haze,t)),raw=True)
    def round(s,c,d=.45): return s.g((0,mix(c,"#fff6dc",.22)),(.38,c),(1,mix(c,"#3a3550",d)),x=1)
    def p(s,pts,fill,ink=None,w=1.8,o=1,close=True):
        if ink is None: ink=s.c(mix(fill,"#2a2438",.55)) if fill.startswith("#") else "none"
        f=fill if fill.startswith("url") or fill=="none" else s.c(fill); s.a(f'<path d="M'+" L".join(f"{x:.1f},{y:.1f}" for x,y in pts)+("Z" if close else "")+f'" fill="{f}" stroke="{ink}" stroke-width="{w}" stroke-linejoin="round" opacity="{o}"/>')
    def d(s,d,fill="none",ink="none",w=1.8,o=1,ex=""): s.a(f'<path d="{d}" fill="{s.c(fill) if fill.startswith("#") else fill}" stroke="{s.c(ink) if ink.startswith("#") else ink}" stroke-width="{w}" stroke-linejoin="round" stroke-linecap="round" opacity="{o}" {ex}/>')
    def e(s,x,y,rx,ry,fill,ink="none",w=1.6,o=1,ex=""): s.a(f'<ellipse cx="{x:.1f}" cy="{y:.1f}" rx="{rx:.1f}" ry="{ry:.1f}" fill="{s.c(fill) if fill.startswith("#") else fill}" stroke="{s.c(ink) if ink.startswith("#") else ink}" stroke-width="{w}" opacity="{o}" {ex}/>')
    def q(s,x,y,w,h,fill,ink="none",sw=1.6,rx=0,o=1): s.a(f'<rect x="{x:.1f}" y="{y:.1f}" width="{w:.1f}" height="{h:.1f}" rx="{rx}" fill="{s.c(fill) if fill.startswith("#") else fill}" stroke="{s.c(ink) if ink.startswith("#") else ink}" stroke-width="{sw}" opacity="{o}"/>')
    def glow(s,x,y,r,c="#ffcf70",o=.8,b=14,day=False):
        if s.n or day: s.a(f'<ellipse cx="{x:.0f}" cy="{y:.0f}" rx="{r}" ry="{r}" fill="{c}" opacity="{o}" filter="url(#b{b})"/>')
    def mist(s,y,ry,o,x=960,rx=1250,b=30): s.a(f'<ellipse cx="{x}" cy="{y}" rx="{rx}" ry="{ry}" fill="{s.haze}" opacity="{o}" filter="url(#b{b})"/>')
    def shadow(s,x,y,rx,ry=10,o=.35): s.a(f'<ellipse cx="{x:.0f}" cy="{y:.0f}" rx="{rx:.0f}" ry="{ry:.0f}" fill="#1a1430" opacity="{o}" filter="url(#b8)"/>')
    # ---- sky
    def sky(s,a="#86b4e2",b="#cfe2ec",hz=760,na="#0a1130",nb="#26388a",sun=(560,330),moon=(1330,250),mr=46):
        g=s.g((0,na if s.n else a),(.55,nb if s.n else b),(1,s.haze),raw=True); s.a(f'<rect x="-20" y="-10" width="1960" height="{hz+14}" fill="{g}"/>')
        if s.n:
            s.a("".join(f'<circle cx="{s.rl.uniform(1000,1940):.0f}" cy="{s.rl.uniform(0,hz*.75):.0f}" r="{s.rl.uniform(.6,2):.1f}" fill="#fff" opacity="{s.rl.uniform(.3,.95):.2f}"/>' for _ in range(230)))
            if moon: x,y=moon; s.glow(x,y,mr*2.4,"#cfe0ff",.4,30); s.a(f'<circle cx="{x}" cy="{y}" r="{mr}" fill="#f6f2dc"/><circle cx="{x-mr*.33}" cy="{y-mr*.27}" r="{mr*.17}" fill="#dfdac0"/><circle cx="{x+mr*.32}" cy="{y+mr*.26}" r="{mr*.22}" fill="#dfdac0"/>')
        elif sun: x,y=sun; s.glow(x,y,200,"#fff2c4",.62,60,True); s.a(f'<circle cx="{x}" cy="{y}" r="50" fill="#fffbe6"/>')
    def clouds(s,L,o=.9):
        for x,y,w in L: s.a(PL.soft_cloud(x,y,w,s.r,"#5468b0" if s.n else "#fff","#2b3c82" if s.n else "#c6d3e4",o*(.45 if s.n else 1)))
    # ---- land
    def ridge(s,y,amp,c,fog=.5,x0=-30,x1=1950,rough=1,base=1210,ends=False,shade=True,f=None,ink=None):
        """A hill line from left to right, darker folds running down it, its foot in the haze."""
        P=[(s.r.uniform(.7,1.3)*k*rough,s.r.uniform(0,6.3),1/k**.9) for k in (1,2.1,4.3,9,19)]; N=max(8,int((x1-x0)/14)); L=[]
        for i in range(N+1):
            t=i/N; v=sum(a*math.sin(t*6.283*k*(x1-x0)/1300+ph) for k,ph,a in P)/1.9; v=.5+.5*v; e=min(1,min(t,1-t)*5) if ends else 1
            z=(f(x0+(x1-x0)*t) if f else 0); L.append((x0+(x1-x0)*t,y-(amp*v+z)*e))
        s.p(L+[(x1,base),(x0,base)],s.fade(c,fog,.12),"none"); s.p(L,"none",ink or s.c(mix(c,"#2a2438",.45)),1.8,.55,False)
        if shade:
            for _ in range(int((x1-x0)/26)):
                x,yy=L[s.r.randrange(len(L))]; l=s.r.uniform(.2,.7)*max(30,amp)*1.2; dx=s.r.uniform(-14,22); q=s.r.uniform(6,20); s.d(f"M{x:.0f},{yy+3:.0f} l{q:.0f},{l*.45:.0f} l{dx:.0f},{l*.55:.0f} l{-q-dx*.6:.0f},{-l*.3:.0f}Z",mix(c,"#2f2c4c",.4) if s.r.random()<.6 else mix(c,"#fff4d0",.4),o=.28)
        return lambda x:min(L,key=lambda p:abs(p[0]-x))[1]
    def ground(s,y,a,b,tuft=None,n=220,x0=-20,x1=1940,ybot=1200):
        s.a(f'<rect x="{x0}" y="{y}" width="{x1-x0}" height="{ybot-y+10}" fill="{s.g((0,mix(a,"#f4ead0",.35)),(.12,a),(1,b))}"/>')
        for _ in range(26): x=s.r.uniform(x0,x1); yy=y+(ybot-y)*s.r.random()**.8; s.e(x,yy,s.r.uniform(70,230),s.r.uniform(5,17)*(1+(yy-y)/300),mix(b,"#241c30",.3) if s.r.random()<.5 else mix(a,"#fff4cc",.35),o=.22)
        if tuft:
            for _ in range(n):
                x=s.r.uniform(x0,x1); t=s.r.random()**.8; yy=y+6+(ybot-y)*t; z=5+17*t; c=mix(tuft,s.r.choice(["#fff2b0","#24304a"]),s.r.uniform(0,.3)); s.d("".join(f"M{x+k*z*.3:.0f},{yy:.0f} q{k*z*.2:.0f},{-z*.7:.0f} {k*z*.55:.0f},{-z:.0f} " for k in (-1,0,1)),ink=c,w=1.2+1.6*t,o=.75)
    def water(s,y,y1=1210,a="#a9d3dc",b="#4f93ad",x0=-20,x1=1940,lit=None,waves=170):
        s.a(f'<rect x="{x0}" y="{y}" width="{x1-x0}" height="{y1-y}" fill="{s.g((0,mix(a,"#fff0d4",.4)),(.2,a),(1,b))}"/><rect x="{x0}" y="{y-8}" width="{x1-x0}" height="16" fill="{s.haze}" opacity=".5" filter="url(#b8)"/>')
        for _ in range(waves): t=s.r.random()**1.3; yy=y+8+(y1-y)*t; q=8+34*t; x=s.r.uniform(x0,x1); s.d(f"M{x:.0f},{yy:.0f} q{q:.0f},{-2-4*t:.0f} {2*q:.0f},0",ink="#ffffff" if not s.n else "#cfe0ff",w=1+1.8*t,o=.5 if not s.n else .55)
        for x,c in lit or []:
            for _ in range(70): t=s.rl.random()**1.2; yy=y+6+(y1-y)*.7*t; q=(6+34*t)*s.rl.uniform(.4,1); xx=x+s.rl.gauss(0,10+46*t); s.a(f'<path d="M{xx-q:.0f},{yy:.0f} q{q:.0f},-5 {2*q:.0f},0 q{-q:.0f},5 {-2*q:.0f},0Z" fill="{c}" opacity="{s.rl.uniform(.25,.75):.2f}"/>')
    # ---- plants
    def tree(s,x,y,z,c="#7f9c62"):
        s.shadow(x+z*.2,y,z*.9,z*.16); s.p([(x-z*.12,y+2),(x+z*.12,y+2),(x+z*.08,y-z),(x-z*.08,y-z)],"#7a5b48")
        for dx,dy,q in ((.42,.95,.5),(-.45,1.0,.52),(.12,1.5,.62),(-.12,1.05,.5),(.3,1.35,.45)): k=mix(c,"#2c3a4c",.24 if dx>0 else .05); s.e(x+dx*z,y-dy*z,q*z,q*z*.88,k,mix(k,"#1c2034",.4))
        for dx,dy,q in ((-.28,1.68,.3),(-.62,1.16,.24),(-.02,1.3,.2)): s.e(x+dx*z,y-dy*z,q*z,q*z*.7,mix(c,"#fff4b8",.34),o=.7)
    def pine(s,x,y,h,c="#5f8468",snow=0):
        s.shadow(x+h*.06,y,h*.24,h*.05); s.p([(x-h*.03,y+2),(x+h*.03,y+2),(x+h*.03,y-h*.2),(x-h*.03,y-h*.2)],"#6a5046")
        for i in range(4):
            b=y-h*(.12+.2*i); w=h*(.27-.052*i); t=b-h*.36; s.p([(x-w,b),(x-w*.4,b-h*.03),(x,b+h*.01),(x+w*.45,b-h*.03),(x+w,b),(x,t)],mix(c,"#fff4c0",.05*i)); s.p([(x,b+h*.01),(x+w*.45,b-h*.03),(x+w,b),(x,t)],mix(c,"#22304a",.4),"none")
            if snow: s.p([(x-w*.82,b-h*.035),(x-w*.3,b-h*.07),(x+w*.1,b-h*.045),(x+w*.5,b-h*.08),(x,t)],"#f6f9ff","none",o=snow)
    def palm(s,x,y,h,lean=.15,c="#6f9a58"):
        s.shadow(x,y,h*.2,h*.04); tx,ty=x+h*lean,y-h; s.d(f"M{x-h*.035:.0f},{y} Q{x+h*lean*.2:.0f},{y-h*.55:.0f} {tx-h*.018:.0f},{ty:.0f} L{tx+h*.018:.0f},{ty:.0f} Q{x+h*lean*.2+h*.06:.0f},{y-h*.55:.0f} {x+h*.04:.0f},{y}Z","#a98560","#5a4238")
        for i in range(1,9): t=i/9; xx=x+(tx-x)*t*t; s.d(f"M{xx-h*.03:.0f},{y-h*t:.0f} q{h*.03:.0f},{h*.014:.0f} {h*.06:.0f},0",ink="#6a4c3c",w=1.4,o=.6)
        for a in (-170,-140,-105,-70,-38,-8,18,198):
            q=math.radians(a); L_=h*.42; ex,ey=tx+math.cos(q)*L_,ty+math.sin(q)*L_*.7+L_*.32; mx,my=tx+math.cos(q)*L_*.55,ty+math.sin(q)*L_*.9-L_*.1; k=mix(c,"#22384a" if a>-80 else "#fff2a8",.22); s.d(f"M{tx:.0f},{ty:.0f} Q{mx:.0f},{my:.0f} {ex:.0f},{ey:.0f} Q{mx+L_*.05:.0f},{my+L_*.24:.0f} {tx:.0f},{ty:.0f}Z",k,mix(k,"#1c2834",.5),1.4)
    def dead(s,x,y,h,m=1):
        def br(x,y,a,l,w,k):
            ex,ey=x+math.cos(a)*l,y-math.sin(a)*l; s.d(f"M{x:.0f},{y:.0f} Q{x+math.cos(a+.25*m)*l*.5:.0f},{y-math.sin(a+.25*m)*l*.5:.0f} {ex:.0f},{ey:.0f}",ink="#5c4c56",w=w)
            if k: [br(ex,ey,a+q*s.r.uniform(.7,1.2),l*s.r.uniform(.55,.75),w*.6,k-1) for q in (-.6,.5)]
        s.shadow(x,y,h*.2,8); s.d(f"M{x-h*.10:.0f},{y+4} Q{x-h*.03:.0f},{y-6} {x-h*.03:.0f},{y-h*.16:.0f} H{x+h*.035:.0f} Q{x+h*.04:.0f},{y-6} {x+h*.12:.0f},{y+5} Q{x},{y-4} {x-h*.10:.0f},{y+4}Z","#5c4c56"); br(x,y,1.57+.12*m,h*.42,h*.07,4)
    def reeds(s,x,y,n,h=60,c="#7f9a5a"):
        for _ in range(n): a=x+s.r.uniform(-60,60); q=h*s.r.uniform(.6,1.2); l=s.r.uniform(-.25,.25)*q; k=mix(c,s.r.choice(["#fff0a0","#24384a"]),s.r.uniform(0,.35)); s.d(f"M{a:.0f},{y:.0f} q{l*.2:.0f},{-q*.6:.0f} {l:.0f},{-q:.0f}",ink=k,w=3); (s.r.random()<.35) and s.e(a+l,y-q,4,11,"#8a5f42")
    # ---- buildings
    def win(s,x,y,w,h,arch=True,lit=.75,frame=None):
        on=s.rl.random()<lit; f=("#ffd98a" if on else "#2a3568") if s.n else "#5f7390"; d=f"M{x-w/2:.1f},{y:.1f} V{y-h+(w/2 if arch else 0):.1f} "+(f"A{w/2:.1f},{w/2:.1f} 0 0 1 {x+w/2:.1f},{y-h+w/2:.1f}" if arch else f"H{x+w/2:.1f}")+f" V{y:.1f}Z"
        if frame: s.d(d,"none",frame,w*.32)
        if s.n and on: s.a(f'<path d="{d}" fill="#ffc45a" opacity=".7" filter="url(#b8)"/>')
        s.a(f'<path d="{d}" fill="{f}" stroke="{s.c("#4a4048")}" stroke-width="1.5"/><path d="M{x:.1f},{y:.1f} V{y-h:.1f} M{x-w/2:.1f},{y-h*.5:.1f} H{x+w/2:.1f}" stroke="{s.c("#6a5a58")}" stroke-width="1.3" opacity=".8"/>')
    def bricks(s,x,y,w,h,c,n=24):
        for _ in range(n): q=s.r.uniform(14,26); a,b=x+s.r.uniform(2,max(3,w-q-2)),y+s.r.uniform(4,max(5,h-12)); s.q(a,b,q,q*.42,mix(c,s.r.choice(["#6a4a48","#fff2d4"]),s.r.uniform(.1,.3)),o=.6)
    def house(s,x,y,w,h,c,roof,k="gable",cols=2,rows=2,lit=.75,door=False,arch=False):
        """Front with a shaded side strip, x = left, y = foot."""
        s.shadow(x+w/2,y,w*.6,9); ink=mix(c,"#2a2438",.6); s.q(x,y-h,w,h,s.fade(c,.22,.6),ink); s.bricks(x,y-h,w,h,c,int(w*h/1500)); s.q(x+w*.8,y-h,w*.2,h,"#3a3058",o=.17)
        rh=w*.42
        if k=="gable": R=[(x-w*.07,y-h+2),(x+w*.5,y-h-rh),(x+w*1.07,y-h+2)]; s.p(R,roof); s.p([(x+w*.5,y-h-rh),(x+w*1.07,y-h+2),(x+w*.72,y-h+2)],mix(roof,"#2c2444",.32),"none")
        elif k=="hip": R=[(x-w*.07,y-h+2),(x+w*.14,y-h-rh*.72),(x+w*.86,y-h-rh*.72),(x+w*1.07,y-h+2)]; s.p(R,roof); s.p([(x+w*.86,y-h-rh*.72),(x+w*1.07,y-h+2),(x+w*.78,y-h+2)],mix(roof,"#2c2444",.32),"none")
        else: s.q(x-w*.03,y-h-12,w*1.06,16,roof,mix(roof,"#2a2438",.5))
        if k!="flat":
            for t in (.28,.52,.76): yy=y-h-(rh if k=="gable" else rh*.72)*(1-t); hw=(w*.57*t if k=="gable" else w*(.36+.21*t)); s.d(f"M{x+w/2-hw:.0f},{yy:.0f} H{x+w/2+hw:.0f}",ink=mix(roof,"#2a2438",.45),w=1.3,o=.6)
        ww=w/(cols*2.1); wh=min(h/(rows*1.75),ww*1.5)
        for j in range(rows):
            for i in range(cols):
                if door and j==rows-1 and i==cols//2: q=ww*1.05; s.d(f"M{x+w*(i+.5)/cols-q/2:.0f},{y} V{y-wh*1.15:.0f} a{q/2:.0f},{q/2:.0f} 0 0 1 {q:.0f},0 V{y}Z","#7a5040","#3a2a2c"); continue
                s.win(x+w*(i+.5)/cols,y-h+h*(j+.86)/rows,ww,wh,arch,lit,mix(c,"#fff8e4",.6))
    def tower(s,x,y,w,h,c,roof,k="cone",rh=None,wins=3,lit=.8,flag=None):
        """A round tower, x = its middle, y = foot."""
        ink=s.c(mix(c,"#2a2438",.6)); s.shadow(x,y,w*.7,8); s.q(x-w/2,y-h,w,h,s.round(c),mix(c,"#2a2438",.6)); s.bricks(x-w/2,y-h,w*.75,h,c,int(w*h/1600)); rh=rh or w*1.3
        s.a(f'<rect x="{x-w/2}" y="{y-h*.35:.0f}" width="{w}" height="{h*.35:.0f}" fill="{s.g((0,s.haze,0),(1,s.haze,.45),raw=True)}"/>')
        for i in range(wins): s.win(x-w*.06,y-h+h*(i+.62)/(wins+.4),w*.24,w*.42,True,lit)
        if k=="cren": s.q(x-w*.6,y-h-w*.16,w*1.2,w*.2,mix(c,"#fff4dc",.15),mix(c,"#2a2438",.6)); [s.q(x-w*.6+i*w*.27,y-h-w*.32,w*.14,w*.17,mix(c,"#fff4dc",.1),mix(c,"#2a2438",.6)) for i in range(5)]
        elif k=="ball": s.d(f"M{x-w*.5:.0f},{y-h} A{w*.5:.0f},{rh:.0f} 0 0 1 {x+w*.5:.0f},{y-h}Z",s.round(roof),mix(roof,"#2a2438",.6)); s.q(x-w*.57,y-h-6,w*1.14,13,mix(c,"#fff4dc",.2),mix(c,"#2a2438",.6)); s.d(f"M{x},{y-h-rh+3:.0f} v-24",ink="#8a8794",w=4)
        elif k=="dome": s.q(x-w*.55,y-h-6,w*1.1,12,mix(c,"#fff4dc",.2),mix(c,"#2a2438",.6)); s.d(f"M{x-w*.5:.0f},{y-h-6} C{x-w*.52:.0f},{y-h-rh*.75:.0f} {x-w*.12:.0f},{y-h-rh*.85:.0f} {x},{y-h-rh:.0f} C{x+w*.12:.0f},{y-h-rh*.85:.0f} {x+w*.52:.0f},{y-h-rh*.75:.0f} {x+w*.5:.0f},{y-h-6}Z",s.round(roof),mix(roof,"#2a2438",.6))
        else: s.p([(x-w*.64,y-h+3),(x,y-h-rh),(x+w*.64,y-h+3)],s.round(roof),ink)
        if flag: f=y-h-rh; s.d(f"M{x},{f+4:.0f} v-34",ink="#4a4048",w=2.4); s.p([(x,f-30),(x+30,f-23),(x,f-14)],flag)
    def lamp(s,x,y,h=150):
        s.glow(x,y-h,52,"#ffca6a",.75,30); s.d(f"M{x},{y} V{y-h+14}",ink="#3d3844",w=5); s.p([(x-11,y),(x+11,y),(x+5,y-20),(x-5,y-20)],"#3d3844"); s.a(f'<path d="M{x-11},{y-h-12} H{x+11} L{x+7},{y-h+16} H{x-7}Z" fill="{"#ffe9a8" if s.n else "#f6f0dc"}" stroke="{s.c("#3d3844")}" stroke-width="3"/>'); s.p([(x-15,y-h-11),(x,y-h-26),(x+15,y-h-11)],"#3d3844")
    def out(s,lo=0): return "".join(s.o)
# ---- finer shapes
def crv(P,close=True):
    """A smooth line through the points (Catmull-Rom as Beziers)."""
    n=len(P); g=(lambda i:P[i%n]) if close else (lambda i:P[max(0,min(n-1,i))]); d=f"M{P[0][0]:.1f},{P[0][1]:.1f}"
    for i in range(n if close else n-1):
        a,b,c,e=g(i-1),g(i),g(i+1),g(i+2); d+=f" C{b[0]+(c[0]-a[0])/6:.1f},{b[1]+(c[1]-a[1])/6:.1f} {c[0]-(e[0]-b[0])/6:.1f},{c[1]-(e[1]-b[1])/6:.1f} {c[0]:.1f},{c[1]:.1f}"
    return d+("Z" if close else "")
def taper(P,w0,w1,wm=None,n=18):
    """Outline of a curved horn or rib along the bezier P (3 or 4 points), w0 thick at its foot, w1 at its tip."""
    B=(lambda t:tuple((1-t)**2*P[0][k]+2*t*(1-t)*P[1][k]+t*t*P[2][k] for k in (0,1))) if len(P)==3 else (lambda t:tuple((1-t)**3*P[0][k]+3*t*(1-t)**2*P[1][k]+3*t*t*(1-t)*P[2][k]+t**3*P[3][k] for k in (0,1)))
    L,R=[],[]
    for i in range(n+1):
        t=i/n; x,y=B(t); a,b=B(min(1,t+.02)),B(max(0,t-.02)); dx,dy=a[0]-b[0],a[1]-b[1]; l=math.hypot(dx,dy) or 1; w=(w0+(w1-w0)*t)/2 if wm is None else ((1-t)**2*w0+2*t*(1-t)*wm+t*t*w1)/2; L.append((x-dy/l*w,y+dx/l*w)); R.append((x+dy/l*w,y-dx/l*w))
    return L,R
