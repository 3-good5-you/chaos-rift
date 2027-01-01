"""The rivals' places, day and night, painted so that nothing looks pasted on: every building fades into the haze at its foot,
wears the same brushed texture and a soft outline in its own colour, and has something standing in front of it."""
from kit import *
_n=[0]
def uid(): _n[0]+=1; return f"q{_n[0]}"
DEFS='''<filter id="dp" x="-2%" y="-2%" width="104%" height="104%"><feTurbulence type="fractalNoise" baseFrequency=".022" numOctaves="3" seed="5" result="w"/><feDisplacementMap in="SourceGraphic" in2="w" scale="5"/></filter><linearGradient id="bm" x1="1" x2="0" y1="0" y2="0"><stop offset="0" stop-color="#fff0b8" stop-opacity=".5"/><stop offset="1" stop-color="#fff0b8" stop-opacity="0"/></linearGradient>
<filter id="pt" x="-4%" y="-20%" width="108%" height="130%" color-interpolation-filters="sRGB"><feTurbulence type="fractalNoise" baseFrequency=".022" numOctaves="3" seed="5" result="w"/><feDisplacementMap in="SourceGraphic" in2="w" scale="5" result="s"/>
<feTurbulence type="fractalNoise" baseFrequency=".012 .035" numOctaves="5" seed="12" result="t"/><feColorMatrix in="t" values="0 0 0 0 .12  0 0 0 0 .12  0 0 0 0 .24  0.46 0 0 0 -.20" result="d"/><feComposite in="d" in2="s" operator="in" result="d2"/>
<feTurbulence type="fractalNoise" baseFrequency=".02 .05" numOctaves="4" seed="31" result="t3"/><feColorMatrix in="t3" values="0 0 0 0 1  0 0 0 0 .96  0 0 0 0 .86  0.34 0 0 0 -.155" result="l"/><feComposite in="l" in2="s" operator="in" result="l2"/><feMerge><feMergeNode in="s"/><feMergeNode in="d2"/><feMergeNode in="l2"/></feMerge></filter>
<filter id="rp" x="0" y="0" width="100%" height="100%"><feTurbulence type="fractalNoise" baseFrequency=".008 .09" numOctaves="2" seed="4" result="n"/><feDisplacementMap in="SourceGraphic" in2="n" scale="30" result="m"/><feGaussianBlur in="m" stdDeviation="2 1"/></filter>'''
def lg(*st,x2=0,y2=1):
    i=uid(); return i,f'<linearGradient id="{i}" x1="0" y1="0" x2="{x2}" y2="{y2}">'+"".join(f'<stop offset="{o}" stop-color="{c}" stop-opacity="{a}"/>' for o,c,a in st)+"</linearGradient>"
def soft_cloud(x,y,w,r,c,sh,o): return f'<g filter="url(#pt)">{cloud(x,y,w,r,c,o,sh)}</g>'
def trees(x0,w,y,n,r,q=(13,24)):
    c=["#1c3242","#22384a","#182a3c"] if n else ["#7f9c6c","#8fae78","#6d8c62"]; s=""; x=x0
    while x<x0+w:
        z=r.uniform(*q); k=r.choice(c); s+=f'<ellipse cx="{x:.0f}" cy="{y-z*.7:.0f}" rx="{z:.0f}" ry="{z*.9:.0f}" fill="{k}" stroke="{mix(k,"#10182c",.4)}" stroke-width="1.4"/><ellipse cx="{x-z*.25:.0f}" cy="{y-z:.0f}" rx="{z*.55:.0f}" ry="{z*.42:.0f}" fill="{mix(k,"#fff6d0",.10 if n else .25)}"/>'; x+=z*r.uniform(.8,1.5)
    return s
def city(x0,w,tx,wl,n,seed=5,k=1.0,H=1200):
    """Kaiba's city over the bay. tx = KaibaCorp, wl = water line, k = height of everything."""
    r=random.Random(seed); rl=random.Random(seed+90); haze="#5468b4" if n else "#f1e6d2"; sg,d=lg((0,"#0a1130" if n else "#8db7e0",1),(.55,"#26388a" if n else "#cfe0ea",1),(1,haze,1)); s=f"<defs>{d}</defs>"
    s+=f'<rect x="{x0}" width="{w}" height="{wl+4}" fill="url(#{sg})"/>'
    if n: s+="".join(f'<circle cx="{rl.uniform(x0,x0+w):.0f}" cy="{rl.uniform(0,wl*.6):.0f}" r="{rl.uniform(.6,2):.1f}" fill="#fff" opacity="{rl.uniform(.3,.95):.2f}"/>' for _ in range(int(w*.2)))
    else: s+=f'<circle cx="{x0+w*.42:.0f}" cy="{wl*.62:.0f}" r="{wl*.4:.0f}" fill="#fff0bd" opacity=".85" filter="url(#b60)"/>'
    for _ in range(max(3,int(w/260))): s+=soft_cloud(x0+w*r.random(),wl*r.uniform(.12,.5),r.uniform(220,360),r,"#4a5ca4" if n else "#fff",*(("#26367a",.38) if n else ("#c6d3e4",.88)))
    b=""; dk="#0a1030" if n else "#3e4668"
    def block(x,q,h,c,l,lit):
        """One house front: lit face, shaded side, a roof of its own, windows; all of it dissolving into the haze below."""
        y=wl-h; g1,d1=lg((0,mix(c,"#fff4d8",.05 if n else .2),1),(.45,c,1),(1,mix(c,haze,.62 if l<2 else .34),1)); c2=mix(c,dk,.30); g2,d2=lg((0,c2,1),(.5,c2,1),(1,mix(c2,haze,.6 if l<2 else .34),1)); e=mix(c,dk,.42); sx=x+q*.68; o=f"<defs>{d1}{d2}</defs>"; t=r.random()
        if t<.22: o+=f'<path d="M{x+q*.12:.0f},{y+2:.0f} v{-q*.16:.0f} h{q*.44:.0f} v{q*.16:.0f}Z" fill="{c2}"/><path d="M{x+q*.34:.0f},{y-q*.16:.0f} v-{r.uniform(18,46)*k:.0f}" stroke="{e}" stroke-width="2.2"/>'
        elif t<.42: o+=f'<path d="M{x:.0f},{y+2:.0f} L{x+q*.34:.0f},{y-q*.32:.0f} L{sx:.0f},{y+2:.0f}Z" fill="{mix(c,"#fff4d8",.12)}"/><path d="M{sx:.0f},{y+2:.0f} L{x+q*.34:.0f},{y-q*.32:.0f} L{x+q*.72:.0f},{y-q*.24:.0f} L{x+q:.0f},{y+8:.0f}Z" fill="{c2}"/>'
        elif t<.6: o+=f'<path d="M{x+q*.1:.0f},{y+2:.0f} v{-q*.12:.0f} h{q*.5:.0f} v{q*.12:.0f}Z M{x+q*.2:.0f},{y-q*.11:.0f} v{-q*.13:.0f} h{q*.3:.0f} v{q*.13:.0f}Z" fill="{mix(c,dk,.12)}"/>'
        o+=f'<path d="M{x:.1f},{wl+4} V{y:.1f} H{sx:.1f} V{wl+4}Z" fill="url(#{g1})"/><path d="M{sx-.6:.1f},{wl+4} V{y:.1f} L{x+q:.1f},{y+8:.1f} V{wl+4}Z" fill="url(#{g2})"/><path d="M{x:.1f},{wl-h*.25:.0f} V{y:.1f} H{sx:.1f} L{x+q:.1f},{y+8:.1f} V{wl-h*.25:.0f}" fill="none" stroke="{e}" stroke-width="{1+.35*l:.1f}" opacity="{.35+.18*l:.2f}"/>'
        m=max(2,int(q*.6/(9+l*2))); st=q*.62/m; yy=y+12
        while yy<wl-20:
            f=1-(yy-y)/h*.55
            for i in range(m):
                if n:
                    if rl.random()<lit: o+=f'<rect x="{x+q*.05+i*st:.1f}" y="{yy:.1f}" width="{st*.55:.1f}" height="{6+l}" fill="{rl.choice(["#ffd488","#ffe6b0","#ffc46a","#a8ccff"])}" opacity="{rl.uniform(.45,1)*f:.2f}"/>'
                else: o+=f'<rect x="{x+q*.05+i*st:.1f}" y="{yy:.1f}" width="{st*.55:.1f}" height="{6+l}" fill="{mix(c,"#ffffff",.45) if rl.random()<.22 else mix(c,dk,.26)}" opacity="{.8*f:.2f}"/>'
            yy+=13+l*1.5
        return o
    def row(l,hs,ws,c,lit,skip=None):
        x=x0-30; o=""
        while x<x0+w+10:
            q=r.uniform(*ws); a=abs(x+q/2-tx); h=r.uniform(*hs)*k*(1.18 if a<330 else 1-.18*r.random())
            if skip and a<skip[0]: h=min(h,skip[1]*k*r.uniform(.75,1.05))
            o+=block(x,q,h,mix(c,r.choice(["#7a88c0","#4c5aa0"] if n else ["#e8d9c4","#a9b6d2"]),r.uniform(0,.28)),l,lit); x+=q+r.uniform(-9,5)
        return o
    def mist(y,ry,o): return f'<ellipse cx="{x0+w/2:.0f}" cy="{y:.0f}" rx="{w*.7:.0f}" ry="{ry:.0f}" fill="{haze}" opacity="{o}" filter="url(#b30)"/>'
    b+=row(0,(210,420),(44,76),"#34469a" if n else "#c3cbd9",.16)+mist(wl-60,90,.5)+row(1,(150,320),(54,92),"#26367c" if n else "#a9b4cb",.24)+mist(wl-30,70,.5)
    # KaibaCorp: glass blade between two stone fins, the same colours and haze as its neighbours, their roofs in front of its foot
    th=690*k; top=wl-th; ga,da=lg((0,"#4a78d8" if n else "#9fc4e6",1),(.5,"#28489c" if n else "#7ea6d2",1),(1,mix("#28489c" if n else "#7ea6d2",haze,.65),1)); gb,db=lg((0,"#2a4a9e" if n else "#7198c6",1),(.5,"#1a2f74" if n else "#587db0",1),(1,mix("#1a2f74" if n else "#587db0",haze,.6),1)); f1="#7888c4" if n else "#e9e5dc"; f2="#46559a" if n else "#aeb5c8"; gc,dc=lg((0,f1,1),(.5,mix(f1,f2,.35),1),(1,mix(f1,haze,.7),1)); gd,dd=lg((0,f2,1),(.5,f2,1),(1,mix(f2,haze,.65),1)); e=mix(f2,dk,.5); a=62*k**.5; q=30*k**.5
    b+=f'<defs>{da}{db}{dc}{dd}</defs><ellipse cx="{tx}" cy="{top+th*.42:.0f}" rx="{a*2.6:.0f}" ry="{th*.5:.0f}" fill="{"#5f8fff" if n else "#fff6dc"}" opacity="{.42 if n else .5}" filter="url(#b30)"/>'
    b+=f'<path d="M{tx-a},{wl} V{top+62*k} L{tx},{top+26*k} V{wl}Z" fill="url(#{ga})"/><path d="M{tx},{wl} V{top+26*k} L{tx+a},{top+62*k} V{wl}Z" fill="url(#{gb})"/>'
    y=top+78*k
    while y<wl-30:
        f=1-(y-top)/th*.7; b+=f'<path d="M{tx-a},{y+7:.0f} L{tx},{y:.0f} L{tx+a},{y+7:.0f}" fill="none" stroke="{"#0e1c52" if n else "#dcebf6"}" stroke-width="1.5" opacity="{.6*f:.2f}"/>'
        for i in range(10):
            xx=tx-a+4+i*(2*a-8)/10
            if n and rl.random()<.42: b+=f'<rect x="{xx:.1f}" y="{y+6-(3 if 3<i<7 else 0):.1f}" width="{a*.13:.1f}" height="{7*k:.1f}" fill="{rl.choice(["#cfe6ff","#a9ceff","#ffe3a8"])}" opacity="{rl.uniform(.35,.95)*f:.2f}"/>'
        y+=15*k
    if not n: b+=f'<path d="M{tx-a*.75},{wl-60*k} V{top+80*k} L{tx-a*.3},{top+58*k} V{wl-60*k}Z" fill="#fff" opacity=".16"/>'
    for m,g_ in ((-1,gc),(1,gd)): b+=f'<path d="M{tx+m*(a-5)},{wl} V{top+44*k} L{tx+m*(a+q*.45)},{top-18*k} L{tx+m*(a+q)},{top+86*k} V{wl}Z" fill="url(#{g_})"/><path d="M{tx+m*(a-5)},{wl-th*.3} V{top+44*k} L{tx+m*(a+q*.45)},{top-18*k} L{tx+m*(a+q)},{top+86*k} V{wl-th*.3}" fill="none" stroke="{e}" stroke-width="1.8" stroke-linejoin="round" opacity=".7"/>'
    lr=a*.60; logo=(f'<circle cx="{tx}" cy="{top+136*k}" r="{lr*1.5:.0f}" fill="#7db0ff" opacity=".6" filter="url(#b14)"/>' if n else "")+f'<circle cx="{tx}" cy="{top+136*k}" r="{lr:.0f}" fill="{"#16307c" if n else "#3f669f"}" stroke="{"#d4e8ff" if n else "#eef4fa"}" stroke-width="{3.5*k:.1f}"/>'+T(tx,top+136*k+lr*.36,"KC",lr,"#f2f8ff",0)
    b+=mist(wl-10,60,.55)+row(2,(60,190),(60,112),"#1a2862" if n else "#8d9cb8",.32,(130,120))+trees(x0-20,w+40,wl+6,n,r)
    f=f'<g filter="url(#pt)">{b}</g>'; wa="#2b3f8e" if n else "#b4d2dc"; wb="#0a1236" if n else "#5e97b4"; wg,d=lg((0,mix(wa,haze,.45),1),(.22,wa,1),(1,wb,1)); c=uid(); s+=f+logo
    s+=f'<defs>{d}<clipPath id="{c}"><rect x="{x0}" y="{wl+4}" width="{w}" height="{H}"/></clipPath></defs><rect x="{x0}" y="{wl+4}" width="{w}" height="{max(1,H-wl)}" fill="url(#{wg})"/><g clip-path="url(#{c})"><g transform="translate(0,{2*wl+8}) scale(1,-1)" opacity="{.55 if n else .42}" filter="url(#rp)">{b}</g><rect x="{x0}" y="{wl+4}" width="{w}" height="{H}" fill="url(#{wg})" opacity=".32"/>'
    for _ in range(int(w*.12)):
        y=wl+12+(H-wl)*r.random()**1.4; q=(y-wl)*.16+8; x=x0+r.uniform(0,w); s+=f'<path d="M{x:.0f},{y:.0f} q{q:.0f},-4 {2*q:.0f},0" fill="none" stroke="{"#9fbcff" if n else "#fff"}" stroke-width="{1+(y-wl)/200:.1f}" opacity="{.3 if n else .55}"/>'
    return s+f'</g><rect x="{x0}" y="{wl-26}" width="{w}" height="46" fill="{haze}" opacity=".30" filter="url(#b14)"/>'
def sea(x0,w,mx,hz,n,cx=None,k=1.0,H=1200,moon=None,lf=.70):
    """Mako's coast: mx = the sun or moon over the water, hz = horizon, cx = left foot of the cliff."""
    r=random.Random(4); rl=random.Random(94); haze="#6f9cd8" if n else "#f8ecd0"; sg,d=lg((0,"#081030" if n else "#82b4e2",1),(.6,"#2c4c9c" if n else "#c6e0ec",1),(1,haze,1)); R=x0+w; my=moon or hz*.55
    s=f'<defs>{d}</defs><rect x="{x0}" width="{w}" height="{hz+4}" fill="url(#{sg})"/>'
    if n: s+="".join(f'<circle cx="{rl.uniform(x0,R):.0f}" cy="{rl.uniform(0,hz*.8):.0f}" r="{rl.uniform(.6,2):.1f}" fill="#fff" opacity="{rl.uniform(.3,.95):.2f}"/>' for _ in range(int(w*.22)))
    s+=f'<circle cx="{mx}" cy="{my}" r="{200*k}" fill="{"#cfe6ff" if n else "#fff0b4"}" opacity="{.4 if n else .8}" filter="url(#b60)"/>'+(f'<circle cx="{mx}" cy="{my}" r="{60*k}" fill="#f6f2dc"/><circle cx="{mx-20*k}" cy="{my-16*k}" r="{10*k}" fill="#dfdac0"/><circle cx="{mx+20*k}" cy="{my+16*k}" r="{13*k}" fill="#dfdac0"/>' if n else f'<circle cx="{mx}" cy="{my}" r="{54*k}" fill="#fffbe6"/>')
    for i in range(max(3,int(w/280))): s+=soft_cloud(x0+w*(i+r.random())/max(3,int(w/280)),hz*r.uniform(.2,.82),r.uniform(220,360)*k,r,"#6078b8" if n else "#fff",*(("#2e4084",.5) if n else ("#c6d6e6",.9)))
    # far headlands, almost lost in the haze
    for a,b_,h,o in ((.0,.34,54,.45),(.22,.62,34,.3)):
        c="#4a68ac" if n else "#a7bccb"; g_,d=lg((0,c,1),(1,haze,1)); X0,X1=x0+w*a-60,x0+w*b_; P=[(X0+(X1-X0)*i/14,hz-h*k*math.sin(math.pi*i/14)*r.uniform(.65,1.15)) for i in range(15)]; s+=f'<defs>{d}</defs><path d="M{X0:.0f},{hz+2} '+" ".join(f"L{u:.0f},{v:.0f}" for u,v in P)+f' L{X1:.0f},{hz+2}Z" fill="url(#{g_})" opacity="{o+.4}" filter="url(#pt)"/>'
    wg,d=lg((0,mix("#4a86c0" if n else "#a8d3dc",haze,.35),1),(.3,"#23588f" if n else "#5fa8bf",1),(1,"#0f2c55" if n else "#2f7896",1)); s+=f'<defs>{d}</defs><rect x="{x0}" y="{hz}" width="{w}" height="{H-hz+4}" fill="url(#{wg})"/><rect x="{x0}" y="{hz-14}" width="{w}" height="26" fill="{haze}" opacity=".5" filter="url(#b8)"/>'
    for _ in range(190):
        y=hz+4+(H-hz)*.6*r.random()**1.3; q=(y-hz)/((H-hz)*.6); x=mx+r.gauss(0,16+70*q)*k; a=(7+q*46*r.random())*k; s+=f'<path d="M{x-a:.0f},{y:.0f} q{a:.0f},{-3-4*q:.1f} {2*a:.0f},0 q{-a:.0f},{3+3*q:.1f} {-2*a:.0f},0Z" fill="#fff3cc" opacity="{r.uniform(.3,.9):.2f}"/>'
    if cx is not None:
        U=lambda a,b:(cx+(R+40-cx)*a,b); g0=hz-150*k; ed=[U(0,hz+(H-hz)*.165),U(.07,hz+(H-hz)*.11),U(.13,hz+36*k),U(.22,hz+14*k),U(.28,hz-40*k),U(.40,hz-78*k),U(.45,hz-118*k),U(.60,g0),U(.80,g0-14*k),U(1,g0-6*k)]
        a,b_=("#53649e","#232d5c") if n else ("#cdb597","#8f7d7c"); g_,d=lg((0,a,1),(.6,mix(a,b_,.55),1),(1,mix(b_,"#2f6f94" if not n else "#143a6c",.55),1)); bot=hz+(H-hz)*.17
        P=" ".join(f"{u:.0f},{v:.0f}" for u,v in ed); s+=f'<defs>{d}</defs><g filter="url(#pt)"><polygon points="{P} {R+40},{bot} {cx-8:.0f},{bot}" fill="url(#{g_})"/>'
        for (u0,v0),(u1,v1) in zip(ed,ed[1:]):
            for t in (.05,.3,.55,.8):
                u,v=u0+(u1-u0)*t,v0+(v1-v0)*t; l=(bot-v)*r.uniform(.3,.8); q=r.uniform(8,24)*k; dx=r.uniform(-6,16)*k
                s+=f'<path d="M{u:.0f},{v+4:.0f} l{q:.0f},{l*.4:.0f} l{dx:.0f},{l*.6:.0f} l{-q*1.3-dx:.0f},{-l*.2:.0f}Z" fill="{b_ if r.random()<.6 else mix(a,"#fff2d0",.10 if n else .35)}" opacity="{r.uniform(.25,.5):.2f}"/>'
        s+=f'<polyline points="{P}" fill="none" stroke="{mix(b_,"#0a1030",.35)}" stroke-width="{2.4*k:.1f}" opacity=".7"/>'
        gr=["#33506a","#2a4460"] if n else ["#94ad6c","#7f9b60"]; tp=ed[6:]; s+=f'<path d="M{tp[0][0]-8*k:.0f},{tp[0][1]+4*k:.0f} '+" ".join(f"L{u:.0f},{v-5*k:.0f}" for u,v in tp)+" "+" ".join(f"L{u-6*k:.0f},{v+r.uniform(12,30)*k:.0f}" for u,v in tp[::-1])+f'Z" fill="{gr[0]}"/>'
        lx,ly=U(lf,g0-6*k); u=k*1.12; wc,ws=("#c6d0ec","#7583b8") if n else ("#f6efdf","#c2b6b0"); rc="#a24a5c" if n else "#c4574a"; e=mix(ws,"#141a3a",.55); g_,d=lg((0,wc,1),(.45,wc,1),(1,ws,1),x2=1,y2=0); g2,d2=lg((0,rc,1),(.45,rc,1),(1,mix(rc,"#2a2040",.4),1),x2=1,y2=0)
        s+=f'<defs>{d}{d2}</defs><path d="M{lx-24*u},{ly+6*u} L{lx-15*u},{ly-122*u} H{lx+15*u} L{lx+24*u},{ly+6*u}Z" fill="url(#{g_})" stroke="{e}" stroke-width="1.8"/>'
        for p,q in ((.18,.38),(.6,.8)): f=lambda t:15+9*t; s+=f'<path d="M{lx-f(p)*u},{ly-122*u+128*u*p} Q{lx},{ly-117*u+128*u*p} {lx+f(p)*u},{ly-122*u+128*u*p} L{lx+f(q)*u},{ly-122*u+128*u*q} Q{lx},{ly-117*u+128*u*q} {lx-f(q)*u},{ly-122*u+128*u*q}Z" fill="url(#{g2})"/>'
        s+=(f'<circle cx="{lx}" cy="{ly-138*u}" r="{44*u}" fill="#ffd87a" opacity=".85" filter="url(#b14)"/>' if n else "")+f'<rect x="{lx-20*u}" y="{ly-126*u}" width="{40*u}" height="{6*u}" rx="2" fill="{ws}" stroke="{e}" stroke-width="1.5"/><rect x="{lx-11*u}" y="{ly-150*u}" width="{22*u}" height="{25*u}" fill="{"#fff0b8" if n else "#dfeaf0"}" stroke="{e}" stroke-width="2"/><path d="M{lx-17*u},{ly-149*u} Q{lx-8*u},{ly-168*u} {lx},{ly-172*u} Q{lx+8*u},{ly-168*u} {lx+17*u},{ly-149*u}Z" fill="{rc}" stroke="{e}" stroke-width="1.8"/>'
        s+=f'<path d="M{lx+26*u},{ly+6*u} V{ly-22*u} L{lx+48*u},{ly-40*u} L{lx+72*u},{ly-22*u} V{ly+8*u}Z" fill="{wc}" stroke="{e}" stroke-width="1.5"/><path d="M{lx+22*u},{ly-20*u} L{lx+48*u},{ly-43*u} L{lx+77*u},{ly-20*u}Z" fill="{rc}" stroke="{e}" stroke-width="1.5"/><rect x="{lx+42*u}" y="{ly-16*u}" width="{11*u}" height="{12*u}" fill="{"#ffd98a" if n else "#7c8aa0"}"/>'
        for _ in range(60): x=r.uniform(tp[0][0],R); y=ly+r.uniform(0,14)*k; z=r.uniform(5,13)*k; s+=f'<ellipse cx="{x:.0f}" cy="{y:.0f}" rx="{z:.0f}" ry="{z*.6:.0f}" fill="{r.choice(gr)}"/>'     # grass grows over their feet
        s+="</g>"+(f'<path d="M{lx},{ly-144*u} L{lx-1100*k},{ly-330*k} V{ly-110*k} L{lx},{ly-130*u}Z" fill="url(#bm)" opacity=".7" filter="url(#b8)"/>' if n else "")
        for _ in range(70): t=r.random(); x=cx-26*k+(R-cx+30)*t; y=bot-r.uniform(-6,10)*k; z=r.uniform(8,26)*k; s+=f'<ellipse cx="{x:.0f}" cy="{y:.0f}" rx="{z:.0f}" ry="{z*.34:.0f}" fill="{"#cfe6fa" if n else "#fff"}" opacity="{r.uniform(.35,.8):.2f}"/>'
    s+='<g filter="url(#dp)">'
    for l in range(6):
        y0=hz+(H-hz)*(.18+.15*l); a=(8+7*l)*k; w_=(92+30*l)*k; x=x0-l*31-40; c=mix("#2a649c" if n else "#6fb4c6","#0f2c55" if n else "#2f7896",l/5); e="#8cc2ea" if n else "#f4fbf8"; dd=f"M{x:.0f},{H+5} V{y0:.0f}"; f=f"M{x:.0f},{y0:.0f}"
        while x<R+60: q=f" C{x+w_*.35:.0f},{y0:.0f} {x+w_*.55:.0f},{y0-a*1.4:.0f} {x+w_*.74:.0f},{y0-a:.0f} C{x+w_*.70:.0f},{y0-a*.5:.0f} {x+w_*.8:.0f},{y0:.0f} {x+w_:.0f},{y0:.0f}"; dd+=q; f+=q; x+=w_
        g_,d=lg((0,c,.75),(.4,c,.35),(1,c,0)); s+=f'<defs>{d}</defs><path d="{dd} V{H+5}Z" fill="url(#{g_})"/><path d="{f}" fill="none" stroke="{e}" stroke-width="{1.6+l*.7:.1f}" opacity="{.4+.07*l:.2f}"/><path d="{f}" transform="translate(6,{7+l*2})" fill="none" stroke="{e}" stroke-width="{1+l*.4:.1f}" opacity=".22" stroke-dasharray="{30+l*8} {40+l*9}"/>'
    return s+"</g>"
