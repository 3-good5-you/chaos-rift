"""The poster wall and its paper."""
from kit import *
def wall():
    r=random.Random(8); s='<rect width="1340" height="1200" fill="#dccbab"/>'; y=0; j=0
    while y<H:
        x=-(j%2)*41
        while x<1340:
            c=mix("#c4866a","#dba783",r.random()); 
            if r.random()<.07: c=mix(c,"#8f5a4a",.45)
            w=82; s+=f'<rect x="{x+2}" y="{y+2}" width="{w-4}" height="28" rx="3.5" fill="{c}"/><path d="M{x+4},{y+4} h{w-9}" stroke="#fff3dc" stroke-width="2" opacity=".35"/><path d="M{x+4},{y+29} h{w-8} v-24" fill="none" stroke="#5a2f2a" stroke-width="2" opacity=".28"/>'; x+=w
        y+=32; j+=1
    for cx,cy,qx,qy in ((1010,120,230,74),(60,560,120,190),(620,1010,260,110),(1240,760,120,170)):   # old plaster, smooth, with a chipped edge
        pts=[(cx+math.cos(t/40*6.283)*qx*r.uniform(.86,1.06),cy+math.sin(t/40*6.283)*qy*r.uniform(.84,1.08)) for t in range(40)]; p=" ".join(f"{a:.0f},{b:.0f}" for a,b in pts)
        s+=f'<polygon points="{p}" transform="translate(3,6)" fill="#4a2a24" opacity=".35" filter="url(#b2)"/><polygon points="{p}" fill="#eadfc6" stroke="#b79c78" stroke-width="2.5"/>'
        a=r.uniform(-.6,.6); q=[(cx-qx*.5,cy)]; 
        for _ in range(7): q.append((q[-1][0]+qx*.14,q[-1][1]+r.uniform(-12,12)))
        s+='<path d="M'+" L".join(f"{u:.0f},{v:.0f}" for u,v in q)+'" fill="none" stroke="#a48d6c" stroke-width="1.8" opacity=".7"/>'
    s+='<rect width="1340" height="1200" filter="url(#grain)" opacity=".16"/><rect width="1340" height="1200" fill="url(#sun)"/>'
    lv="".join(f'<ellipse cx="{r.uniform(760,1330):.0f}" cy="{r.uniform(-10,330):.0f}" rx="{r.uniform(12,26):.0f}" ry="{r.uniform(6,12):.0f}" transform="rotate({r.uniform(-60,60):.0f} 1050 120)"/>' for _ in range(95))
    return s+f'<g fill="#3d2440" opacity=".17" filter="url(#b4)">{lv}</g>'     # shade of a tree outside the picture
def ivy(x0,x1,n,seed):
    q=random.Random(seed); s=""
    for _ in range(n):
        x=q.uniform(x0,x1); l=q.uniform(20,130)*(1-.4*q.random())
        for i in range(int(l/9)):
            y=i*9; a=x+math.sin(i*.6+x)*7; z=q.uniform(6,10)*(1-i*9/l*.4); c=q.choice(["#6f9a5c","#5c8650","#8bb06a","#4d7448"]); s+=f'<path d="M{a:.0f},{y+z:.0f} q{-z*1.2:.0f},{-z:.0f} 0,{-2*z:.0f} q{z*1.2:.0f},{z:.0f} 0,{2*z:.0f}Z" fill="{c}" stroke="#2f4630" stroke-width="1" transform="rotate({q.uniform(-70,70):.0f} {a:.0f} {y:.0f})"/>'
    return s
def rays(cx,cy,q,c): return "".join(f'<path d="M{cx},{cy} L{cx+q*math.cos(t):.0f},{cy+q*math.sin(t):.0f} L{cx+q*math.cos(t+.13):.0f},{cy+q*math.sin(t+.13):.0f}Z" fill="{c}" opacity=".28"/>' for t in [i*math.pi/12 for i in range(24)])
def torn(w,h,q,a=3): 
    P=[(x,q.uniform(0,a)) for x in range(0,int(w),14)]+[(w-q.uniform(0,a),y) for y in range(0,int(h),14)]+[(w-x,h-q.uniform(0,a)) for x in range(0,int(w),14)]+[(q.uniform(0,a),h-y) for y in range(0,int(h),14)]; return " ".join(f"{x:.1f},{y:.1f}" for x,y in P)
DEFS='''<linearGradient id="sun" x1="0" y1="0" x2="1" y2="1"><stop offset="0" stop-color="#fff4d0" stop-opacity=".55"/><stop offset=".45" stop-color="#fff4d0" stop-opacity=".08"/><stop offset="1" stop-color="#5a2a40" stop-opacity=".22"/></linearGradient><linearGradient id="age" x1="0" y1="0" x2="1" y2="1"><stop offset="0" stop-color="#fff" stop-opacity=".10"/><stop offset=".5" stop-color="#fff" stop-opacity="0"/><stop offset="1" stop-color="#6a4420" stop-opacity=".22"/></linearGradient><radialGradient id="vg" gradientUnits="userSpaceOnUse" cx="1585" cy="420" r="640"><stop offset=".35" stop-color="#070818" stop-opacity="0"/><stop offset="1" stop-color="#070818" stop-opacity=".88"/></radialGradient><linearGradient id="lo" x1="0" y1="0" x2="0" y2="1"><stop offset="0" stop-color="#070818" stop-opacity="0"/><stop offset=".5" stop-color="#070818" stop-opacity=".75"/></linearGradient>'''
