"""The ten places. Left of about x 1150 is seen by day, right of it by night with a rival in front of x 1300-1830."""
from pen import *
class G:                       # with G(s): everything inside wears the brushed texture
    def __init__(g,s): g.s=s
    def __enter__(g): g.s.a('<g filter="url(#pt)">')
    def __exit__(g,*a): g.s.a("</g>")
def academy(n):
    """Duel Academy as in the show: the island with its volcano, sea cliffs and waterfalls; the main building of golden obelisks
    round a white dome on a dark glass drum, the rock wall behind it; the Slifer Red dorm with its balcony and outside stairs."""
    s=Sc(n,3,"#f0ead8"); s.sky("#7fb2e6","#cfe4f0",hz=560,sun=(250,210),moon=(1226,170),mr=38); s.clouds([(150,330,260),(470,130,300),(1720,300,260)])
    with G(s): s.ridge(562,26,"#a4b9cf",.75,-30,330,ends=True,base=566)
    s.water(560,a="#8fc4e0",b="#2f6aa8",lit=[(250,"#fff2c0")] if not n else [(1160,"#fff2cc")],waves=220)
    with G(s):
        s.a('<g opacity=".8" filter="url(#b4)">')
        for i in range(40): t=i/39; s.e(812+t*620+s.r.uniform(-1,1)*(10+34*t),236-t**.7*190+s.r.uniform(-1,1)*(6+26*t),22+66*t,(22+66*t)*.8,mix("#8f8784","#d8d2cc",s.r.random()*.8))
        s.a("</g>")
        # the volcano, bare above and wooded below
        V=[(196,800),(250,730),(330,668),(430,604),(560,510),(660,410),(734,300),(770,250),(800,266),(838,256),(872,300),(930,372),(1010,450),(1100,512),(1220,560),(1400,610),(1700,660),(1960,690),(1960,800)]
        s.p(V,s.g((0,"#8a5a40"),(.42,"#a8744e"),(.75,"#7f8a5c"),(1,"#6f9458")),s.c("#4a3430"),2.2)
        for _ in range(130):
            t=s.r.random()**.8; k=s.r.uniform(-1,1); y=280+t*330; hw=30+t*t*420; x=806+k*hw*(.66 if k<0 else 1); l=s.r.uniform(26,90)*(1 if k>0 else 1-.5*t); s.d(f"M{x:.0f},{y:.0f} l{k*l*.7+3:.0f},{l*.6:.0f} l{k*l*.4:.0f},{l*.5:.0f} l{-9-k*l*.5:.0f},{-l*.5:.0f}Z","#5a3630" if k>-.1 or s.r.random()<.35 else "#d8a074",o=.32)
        s.d("M770,250 Q804,284 838,256 Q806,268 770,250Z","#3a2628"); s.mist(690,46,.35,900,900)
        def wood(x0,x1,f,n_,z0,z1):
            """Treetops seen as one canopy."""
            T_=sorted(((s.r.uniform(0,1),s.r.uniform(x0,x1)) for _ in range(n_)))
            for t,x in T_: z=z0+(z1-z0)*t; y=f(x,t); c=mix("#5f8f4c","#86b060",s.r.random()); s.e(x,y,z,z*.72,mix(c,"#1c3440",.30),mix(c,"#142430",.42),1); [s.e(x+math.cos(a)*z*.62,y-z*.10+math.sin(a)*z*.36,z*.36,z*.28,mix(c,"#1c3440",.10 if a<0 else .26)) for a in [s.r.uniform(-3.1,3.1) for _ in range(6)]]; [s.e(x+s.r.uniform(-.55,.3)*z,y-s.r.uniform(.12,.5)*z,z*.22,z*.14,mix(c,"#fff6a8",.26),o=.7) for _ in range(5)]
        wood(430,1960,lambda x,t:640+t*72+max(0,(820-x)*.10),300,15,27)
        # the plateau: grass above, cliffs below, two waterfalls
        E_=[(188,800),(280,772),(420,756),(640,750),(860,756),(1080,752),(1300,744),(1960,740)]; C_=[(1960,960),(1700,972),(1500,950),(1330,968),(1220,944),(1080,962),(930,938),(800,966),(660,946),(500,962),(340,956),(200,940),(120,952),(128,900),(168,858),(160,826),(188,800)]
        s.p(E_+C_,s.g((0,"#a57656"),(.6,"#7d5644"),(1,"#5a4650")),s.c("#3f2c30"),2.4)
        for _ in range(190): x=s.r.uniform(200,1950); y=s.r.uniform(806,890); l=s.r.uniform(30,100); q=s.r.uniform(5,18); s.p([(x,y),(x+q,y+l*.3),(x+q*.7,y+l),(x-q*.4,y+l*.6)],"#4a323c" if s.r.random()<.62 else "#d8a47c","none",o=.42)
        s.p(E_+[(1960,808)]+[(x,802+s.r.uniform(-9,13)+(12 if i%2 else 0)) for i,x in enumerate(range(1930,250,-38))]+[(206,812)],s.g((0,"#9cc46a"),(1,"#6f9c50")),s.c("#4a6a40"),1.6)
        for x,w in ((890,30),(1196,24)):
            s.p([(x-w/2,776),(x+w/2,776),(x+w*.62,958),(x-w*.62,958)],s.g((0,"#d8f0fa"),(1,"#ffffff")),"none",o=.95); [s.d(f"M{x+s.r.uniform(-w*.4,w*.4):.0f},{s.r.uniform(784,840):.0f} v{s.r.uniform(40,100):.0f}",ink="#8fc8e4",w=2,o=.8) for _ in range(7)]; [s.e(x+s.r.uniform(-w,w),962+s.r.uniform(-8,8),s.r.uniform(12,26),s.r.uniform(6,12),"#ffffff",o=.75) for _ in range(12)]
        for _ in range(120): s.e(s.r.uniform(110,1950),956+s.r.uniform(-14,14),s.r.uniform(10,34),s.r.uniform(3,7),"#ffffff",o=s.r.uniform(.35,.8))
        s.d("M640,800 C760,776 900,800 1010,782 C1120,768 1240,790 1420,756",ink="#e6d6ae",w=9,o=.9)
        # Slifer Red
        x,y,w,h=350,776,300,112; s.shadow(x+w/2,y+2,200,9); s.q(x+w,y-86,58,86,s.fade("#e6cf90",.1,.7),"#6a5440",2); s.p([(x+w-6,y-84),(x+w+6,y-108),(x+w+54,y-108),(x+w+66,y-84)],"#8a4a34"); s.win(x+w+30,y-22,34,38,False,.9,"#7a5636")
        s.q(x,y-h,w,h,s.fade("#ecd592",.1,.7),"#6a5440",2); s.p([(x-16,y-h+3),(x+10,y-h-44),(x+w-10,y-h-44),(x+w+14,y-h+3)],"#98503a"); [s.d(f"M{x+10+i*20:.0f},{y-h-43} L{x-16+i*23.6:.0f},{y-h+2}",ink="#6a3428",w=1.6,o=.75) for i in range(1,14)]; s.q(x-14,y-h,w+28,6,"#f4ecd8","#8a7458",1)
        for r_ in (0,1):
            for i in range(4): a=x+30+i*70; b=y-r_*58; s.q(a,b-44,24,42,"#a87c44","#5a4030",1.6); s.q(a+7,b-38,9,8,"#fbf4e0"); s.q(a+31,b-44,14,8,"#7a8490" if not n else "#ffd98a","#5a5a5a",1)
        s.q(x-4,y-60,w+8,7,"#9aa0a4","#5a5a60",1.4); [s.d(f"M{x+i*w/24:.1f},{y-60} v-24",ink="#7a5636",w=2.2) for i in range(25)]; s.d(f"M{x-4},{y-84} h{w+8}",ink="#7a5636",w=4); [s.d(f"M{x+4+i*(w-8)/4:.0f},{y-56} v56",ink="#7a5636",w=5) for i in range(5)]
        s.p([(x-6,y-60),(x-6,y-50),(x-60,y),(x-74,y)],"#8a8f94"); [s.d(f"M{x-10-i*8.6:.0f},{y-54+i*7.4:.0f} h-14",ink="#e4e4dc",w=3) for i in range(7)]; s.d(f"M{x-6},{y-84} L{x-68},{y-26} V{y}",ink="#7a5636",w=4); [s.d(f"M{x-6-i*15.5:.0f},{y-84+i*14.5:.0f} v26",ink="#7a5636",w=2.2) for i in range(1,4)]
        wood(170,1140,lambda x,t:822-t*8+(0 if x<330 or x>740 else 6),30,12,17)
        for x_,z in ((222,34),(286,28),(742,34),(800,40),(980,36),(1040,44),(1100,34)): s.tree(x_,796,z,"#7aa856")
        # the main building
        y=752; ln=s.c("#4a3424"); s.shadow(1560,y,420,18)
        s.p([(1130,y+4),(1160,650),(1196,520),(1236,430),(1280,372),(1326,300),(1376,318),(1420,240),(1476,262),(1540,196),(1610,222),(1668,186),(1730,262),(1784,250),(1830,330),(1872,360),(1910,470),(1950,560),(1960,y+4)],s.g((0,"#9a6a4c"),(1,"#6f4c3e")),ln,2.4)
        for _ in range(120): x=s.r.uniform(1180,1930); y0=s.r.uniform(330 if 1330<x<1800 else 520,700); l=s.r.uniform(40,130); q=s.r.uniform(8,24); s.p([(x,y0),(x+q,y0+l*.4),(x+q*.5,y0+l),(x-q*.5,y0+l*.6)],"#4a302c" if s.r.random()<.6 else "#d09a70","none",o=.34)
        def drum(x,yb,rx,h,c):
            s.d(f"M{x-rx},{yb-h} V{yb} Q{x},{yb+rx*.22:.0f} {x+rx},{yb} V{yb-h}Z",s.round(c,.55),"#1c2434",2); 
            for i in range(9): u=math.sin((i-4)/4*1.4)*rx; s.d(f"M{x+u:.0f},{yb-h} V{yb+rx*.1*(1-(u/rx)**2):.0f}",ink="#c8d4e0",w=3,o=.75)
            for j in range(1,int(h/34)): s.d(f"M{x-rx},{yb-j*34} Q{x},{yb-j*34+rx*.2:.0f} {x+rx},{yb-j*34}",ink="#c8d4e0",w=2.4,o=.6)
            if n:
                for j in range(int(h/34)):
                    for i in range(8):
                        if s.rl.random()<.72: u0,u1=(math.sin((i+k-4)/4*1.4)*rx for k in (.12,.88)); b=yb-j*34+rx*.1*(1-((u0+u1)/2/rx)**2)-5; s.a(f'<path d="M{x+u0:.0f},{b:.0f} H{x+u1:.0f} v-25 H{x+u0:.0f}Z" fill="{s.rl.choice(["#ffd98a","#ffe6b0","#bfe4ff"])}" opacity="{s.rl.uniform(.55,.95):.2f}"/>')
        def facet(x,yb,rx,ry,c):
            """A dome of flat panels."""
            s.glow(x,yb-ry*.4,rx*.9,mix(c,"#ffffff",.3),.4,30); R_=4; N=10; Pt=lambda i,j:(x+math.sin((i/N-.5)*math.pi)*rx*math.cos(j/R_*math.pi/2),yb-ry*math.sin(j/R_*math.pi/2)+(rx*.13*math.cos((i/N-.5)*math.pi)*math.cos(j/R_*math.pi/2)))
            for j in range(R_):
                for i in range(N):
                    k=(i+.5)/N; sh=max(0,min(1,.08+.75*max(0,k-.35)+.14*(1-j/R_)+s.r.uniform(-.05,.05))); f=mix(c,"#5a6a94",sh) if not n else mix(mix(c,"#5f78b8",.45),"#1c2a62",sh*.8); s.a(f'<path d="M'+" L".join("%.1f,%.1f"%Pt(*q) for q in ((i,j),(i+1,j),(i+1,j+1),(i,j+1)))+f'Z" fill="{f}" stroke="{mix(f,"#ffffff",.35)}" stroke-width="1.6" stroke-linejoin="round"/>')
            s.d("M"+" L".join("%.1f,%.1f"%Pt(i,0) for i in range(N+1)),ink="#5a6478",w=3)
        def spike(x,yb,h,w):
            """A golden obelisk: lit left face, shaded right face, ribbed foot."""
            s.shadow(x+6,yb,w,8); t=w*.34; s.p([(x-w/2,yb),(x-t,yb-h),(x,yb-h-w*1.5),(x+w*.12,yb)],s.g((0,"#ffd98a"),(.5,"#e2a245"),(1,"#c08038")),ln,2); s.p([(x+w*.12,yb),(x,yb-h-w*1.5),(x+t,yb-h),(x+w/2,yb)],s.g((0,"#b87a34"),(1,"#7f4f2c")),ln,2); s.d(f"M{x-t},{yb-h} L{x+w*.03},{yb-h+w*.16} L{x+t},{yb-h}",ink="#6a4024",w=2)
            for i in range(1,7): v=yb-h*i/7.2; q=w/2-(w/2-t)*i/7.2; s.d(f"M{x-q:.0f},{v:.0f} L{x+w*.10:.0f},{v+4:.0f} L{x+q:.0f},{v:.0f}",ink="#6a4024",w=1.6,o=.7)
            if n: gi,gd=PL.lg((0,"#ffcf70",.45),(1,"#ffb03c",.85)); s.a(f'<defs>{gd}</defs><path d="M{x-w/2},{yb} L{x-t},{yb-h} L{x},{yb-h-w*1.5} L{x+w*.12},{yb}Z" fill="url(#{gi})"/><path d="M{x+w*.12},{yb} L{x},{yb-h-w*1.5} L{x+t},{yb-h} L{x+w/2},{yb}Z" fill="#e08a30" opacity=".30"/>')
        for x_,h in ((1396,330),(1476,392),(1650,398),(1736,340)): spike(x_,y-70,h,38)
        drum(1562,y-120,150,250,"#3f5068"); facet(1562,y-368,164,150,"#ffffff")
        drum(1310,y-60,74,150,"#4a5c70"); facet(1310,y-208,82,72,"#f0c23c"); drum(1818,y-60,72,140,"#4a5c70"); s.glow(1818,y-240,70,"#ff8a70",.4,30); s.e(1818,y-238,66,66,s.round("#d8483c"),"#5a2424",2.2); s.e(1796,y-262,20,14,"#ffffff",o=.5); s.d(f"M{1752},{y-238} q66,24 132,0",ink="#7a2a28",w=2,o=.7)
        s.p([(1190,y+6),(1216,y-70),(1920,y-70),(1946,y+6)],s.g((0,"#e8b45c"),(1,"#a8703a")),ln,2.2); [s.d(f"M{1230+i*46},{y-68} l{(i-7)*2.4:.0f},72",ink="#7a4a28",w=2,o=.6) for i in range(15)]; [s.win(1262+i*56,y-14,24,36,True,.9) for i in range(12)]
        for x_,h in ((1206,372),(1400,300),(1722,300),(1912,380)): spike(x_,y+12,h,54)
        for i in range(3): a=1470+i*70; s.p([(a,y-6),(a+42,y-6),(a+62+(i-1)*36,y+62),(a-20+(i-1)*36,y+62)],"#dfe2e4"); [s.d(f"M{a-j*3.3+(i-1)*j*6:.0f},{y-6+j*11} h{42+j*6.6:.0f}",ink="#8a929c",w=2) for j in range(1,6)]
        wood(1090,1950,lambda x,t:772+t*22+(14 if 1440<x<1700 else 0),62,14,24)
    return s.out()
def town(n,shop=True):
    s=Sc(n,8,"#f6e6cc"); s.sky("#8fbbe4","#d9e6ea",700,sun=(330,230),moon=(1236,262),mr=40); s.clouds([(180,150,280),(640,110,320),(980,220,260),(1460,130,300)])
    with G(s):
        s.ridge(560,120,"#a4b79a",.7,base=720); s.mist(640,60,.5)
        x=-20; W_=["#d9c6ac","#cfb29c","#c6c9c0","#ddcdb4"]; RF=["#a86a56","#8a7a86","#7f8f7c","#96685c"]
        while x<1940: w=s.r.uniform(70,120); s.house(x,770,w,s.r.uniform(120,250),mix(s.r.choice(W_),"#d8d4d8",.35),mix(s.r.choice(RF),"#c8c4cc",.3),s.r.choice(["gable","hip"]),2,3,.5); x+=w*.92
        s.mist(690,70,.45); s.q(-20,770,1960,440,"#c9b796"); y=852
        L=[(-30,190,330,"#e8cfa0","#a5503f","gable",2,3),(170,160,270,"#cf9a80","#5d7088","hip",2,3),(338,210,390,"#c4d0bc","#7a5a48","gable",3,4),(558,170,300,"#e3bd96","#4f7a6c","hip",2,3),(738,200,360,"#d8cbe0","#8a4b5c","gable",3,4),(946,184,310,"#ecd9ac","#a5503f","hip",2,3),(1136,96,360,"#c98f78","#5d7088","gable",1,4)]
        for x,w,h,c,r,k,a,b in L: s.house(x,y,w,h,c,r,k,a,b,.8,True)
        if shop:
            # the game shop
            s.shadow(1560,y,360,14); s.q(1240,y-440,640,440,s.fade("#efe0b8",.18,.7),"#6a5440",2.2); s.bricks(1240,y-440,640,440,"#efe0b8",90); s.p([(1206,y-430),(1290,y-540),(1830,y-540),(1914,y-430)],"#4f8f62"); [s.d(f"M{1206+84*t:.0f},{y-430-110*t:.0f} H{1914-84*t:.0f}",ink="#2f5a44",w=2,o=.7) for t in (.25,.5,.75)]
            s.glow(1560,y-585,190,"#ffc45a",.55,30); s.q(1400,y-640,320,104,"#c8432e","#4a2420",4,14); s.q(1412,y-628,296,80,"#ffdf7a" if not n else "url(#none)","#7a3a20",2,9)
            if n: s.a(f'<rect x="1412" y="{y-628}" width="296" height="80" rx="9" fill="#ffe28a"/>')
            s.a(f'<text x="1562" y="{y-567}" text-anchor="middle" font-size="62" letter-spacing="10" fill="{"#9a2c18" if not n else "#a8321a"}">GAME</text>')
            for x in (1304,1816): s.win(x,y-250,70,104,False,1,"#fff8e4"); s.q(x-46,y-250,92,12,"#fff4d8","#6a5440")
            for x0 in (1262,1750): s.q(x0,y-160,108,120,"#6b8aa8" if not n else "#d9b25a","#5a4030",5); (n and s.a(f'<rect x="{x0}" y="{y-160}" width="108" height="120" fill="#ffd98a" stroke="#4a3430" stroke-width="5"/>')); [s.q(x0+10+i*24,y-78,17,25,c,"#2c2030",1.2) for i,c in enumerate(("#c98f3c","#3f7a5c","#8a4a7a","#c98f3c"))]
            n_=12
            for i in range(n_): a=1228+i*664/n_; s.d(f"M{a:.0f},{y-206} h{664/n_:.0f} l0,34 q{-332/n_:.0f},20 {-664/n_:.0f},0Z","#d2503c" if i%2==0 else "#fff4dc","#5a3430",1.5)
        else:                                        # the same street without it, for the view out of the shop's own window
            for x,w,h,c,r,k,a,b in [(1250,190,360,"#e3bd96","#4f7a6c","gable",2,3),(1450,170,410,"#cfd4c0","#8a4b5c","hip",2,4),(1632,150,320,"#e8cfa0","#5d7088","gable",2,3),(1790,170,380,"#cf9a80","#7a5a48","hip",2,3)]: s.house(x,y,w,h,c,r,k,a,b,.8,True)
        # the street
        s.q(-20,y,1960,20,"#e4d6b8","#8a7458"); s.a(f'<rect x="-20" y="{y+20}" width="1960" height="340" fill="{s.g((0,"#a8957c"),(1,"#8c7a6c"))}"/>'); yy=y+26; j=0
        while yy<1210:
            hh=12+(yy-y)*.10; q=hh*2.6; x=-20-(j%2)*q/2
            while x<1940: s.q(x+1.5,yy+1.5,q-3,hh-3,mix("#b3a084","#dccdae",s.r.random()),rx=hh*.34,o=.9); x+=q
            yy+=hh; j+=1
        for x in (110,560,960,1200,1905): s.lamp(x,y+44,190)
        for x,c in ((330,"#7f9f62"),(730,"#8fae70")): s.tree(x,y+30,46,c)
    return s.out()
def temple(n):
    s=Sc(n,5,"#f5e8c4"); s.sky("#7fb6dc","#cfe6dc",660,sun=(470,250),moon=(1222,176),mr=38); s.clouds([(190,200,240),(860,170,260),(1700,150,260)],.7)
    with G(s):
        s.ridge(672,46,"#d3c59a",.7,base=760)
        def pyr(x,y,w,h,fog,k=.30):
            """A pyramid: sunlit left face, shaded right face, worn courses, the old smooth casing left at the tip."""
            t=(x,y-h); a,b,c=(x-w*.56,y),(x+w*k*.5,y+w*.035),(x+w*.44,y); L_="#ecd29a"; D_="#b08a68"; s.p([a,t,b],s.fade(L_,fog,.35),s.c(mix("#8a6a4c",L_,fog)),1.8); s.p([b,t,c],s.fade(D_,fog,.35),s.c(mix("#8a6a4c",D_,fog)),1.8); N=int(h/11)
            for i in range(3,N):
                q=i/N; P_=lambda e:(t[0]+(e[0]-t[0])*q,t[1]+(e[1]-t[1])*q); u,v,z=P_(a),P_(b),P_(c); s.d(f"M{u[0]:.0f},{u[1]:.0f} L{v[0]:.0f},{v[1]:.0f}",ink="#a8844e",w=1.5,o=.42*(1-fog*.6)); s.d(f"M{v[0]:.0f},{v[1]:.0f} L{z[0]:.0f},{z[1]:.0f}",ink="#6a4c44",w=1.5,o=.42*(1-fog*.6))
                for _ in range(max(1,int(q*w/60))): e=s.r.random(); bx,by=u[0]+(v[0]-u[0])*e,u[1]+(v[1]-u[1])*e; s.q(bx,by,s.r.uniform(8,20),h/N*.8,mix(L_,s.r.choice(["#8a6a4c","#fff6d8"]),.4),o=.4)
            e=.17; m=lambda q,f:(t[0]+(q[0]-t[0])*f,t[1]+(q[1]-t[1])*f); s.p([m(a,e),t,m(b,e*1.15)],"#fbf0d0","none",o=.9); s.p([m(b,e*1.15),t,m(c,e*.9)],"#cdb394","none",o=.9)
        pyr(880,716,300,196,.42); pyr(300,722,430,300,.30); pyr(610,728,520,388,.14); [pyr(*q) for q in ((770,730,110,66,.2),(842,732,90,52,.25))]; s.mist(728,26,.5); s.ridge(700,44,"#93ab6c",.45,base=835)
        for i in range(34): x=s.r.uniform(-10,1200); s.palm(x,720+s.r.uniform(0,30),s.r.uniform(50,90),s.r.uniform(-.2,.2),"#86a262")
        s.mist(735,40,.5)
        s.d("M700,822 C900,776 1120,770 1240,766 H1950 V860 H700Z",s.g((0,"#a3b574"),(1,"#c2b07a")),"none")
        y=806                 # the gate: two leaning towers, a winged sun, seated kings, banners
        for x0,m in ((1200,1),(1650,-1)):
            w=270; s.shadow(x0+w/2,y,w*.6,12); T_=y-470; s.p([(x0,y),(x0+26,T_),(x0+w-26,T_),(x0+w,y)],s.fade("#e6cf98",.25,.6),s.c("#7a6440"),2.4); s.p([(x0+w*.78,T_),(x0+w-26,T_),(x0+w,y),(x0+w*.82,y)],"#6a4c50","none",o=.25); s.p([(x0+10,T_),(x0+4,T_-30),(x0+w-4,T_-30),(x0+w-10,T_)],"#f2dfae"); [s.d(f"M{x0+26*(1-t)+3:.0f},{y-470*t:.0f} H{x0+w-26*(1-t)*0-26*t-3:.0f}",ink="#a58a58",w=1.6,o=.55) for t in [i/13 for i in range(1,13)]]; [s.d(f"M{s.r.uniform(x0+34,x0+w-34):.0f},{y-470*(i//4)/13:.0f} v-34",ink="#a58a58",w=1.6,o=.5) for i in range(52)]; s.q(x0+22,T_+18,w-44,20,"#c8583c",o=.75); s.q(x0+21,T_+42,w-42,9,"#3f7fa8",o=.8); s.q(x0+7,y-60,w-14,12,"#3f7fa8",o=.7); [s.d(f"M{x0+14+i*20},{T_-28} v26",ink=("#c8583c","#3f7fa8")[i%2],w=7) for i in range(13)]
            for r_ in range(4):
                for i in range(1): a=x0+(228 if m>0 else 44); b=T_+150+r_*62; k=s.r.randrange(4); s.d({0:f"M{a},{b} v-26 m-7,8 h14",1:f"M{a-9},{b} q9,-34 18,0Z",2:f"M{a-9},{b-14} q9,-11 18,0 q-9,11 -18,0Z M{a},{b-14} v14",3:f"M{a-8},{b} h16 M{a-8},{b-9} h16 M{a-8},{b-18} h16"}[k],ink="#a57f4c",w=3,o=.75)
            fx=x0+w*(.34 if m>0 else .62); Y_=y-74; K=1.42; ln=s.c("#5a3a30"); q=lambda u,v:(fx+m*u*K,Y_-v*K); pp=lambda P_,c,w_=2:s.p([q(*a) for a in P_],c,ln,w_); sk="#b06a44"      # one great painted king, seen from the side
            pp([(-20,0),(-20,8),(-4,8),(0,58),(14,58),(6,8),(20,6),(20,0)],sk); pp([(10,0),(10,8),(26,8),(12,58),(26,58),(38,8),(50,6),(50,0)],sk)
            pp([(-12,52),(-16,112),(20,112),(38,54)],"#f6eedb"); pp([(6,54),(4,108),(16,108),(24,54)],"#e0b04a",1.4); pp([(-14,108),(-28,168),(32,168),(20,108)],sk); pp([(-16,106),(-16,116),(22,116),(22,106)],"#3f7fa8")
            s.d("M%.0f,%.0f L%.0f,%.0f L%.0f,%.0f"%(*q(28,162),*q(44,132),*q(66,146)),ink="#5a3a30",w=17); s.d("M%.0f,%.0f L%.0f,%.0f L%.0f,%.0f"%(*q(28,162),*q(44,132),*q(66,146)),ink=sk,w=13); s.d("M%.0f,%.0f L%.0f,%.0f"%(*q(-24,162),*q(-34,104)),ink="#5a3a30",w=16); s.d("M%.0f,%.0f L%.0f,%.0f"%(*q(-24,162),*q(-34,104)),ink=sk,w=12)
            s.d("M%.0f,%.0f L%.0f,%.0f"%(*q(68,0),*q(68,206)),ink="#5a3a30",w=9); s.d("M%.0f,%.0f L%.0f,%.0f"%(*q(68,0),*q(68,206)),ink="#e0b04a",w=6); pp([(62,204),(62,214),(84,206),(74,200)],"#e0b04a")
            s.d("M%.0f,%.0f Q%.0f,%.0f %.0f,%.0f"%(*q(-24,166),*q(2,146),*q(28,166)),ink="#5a3a30",w=16); s.d("M%.0f,%.0f Q%.0f,%.0f %.0f,%.0f"%(*q(-24,166),*q(2,146),*q(28,166)),ink="#4fa0b8",w=11)
            pp([(-4,164),(-6,182),(12,182),(10,164)],sk); pp([(-8,178),(-6,206),(18,206),(20,194),(25,189),(20,186),(19,180),(10,175)],sk); s.d("M%.0f,%.0f L%.0f,%.0f"%(*q(8,195),*q(17,195)),ink="#2a1c20",w=4); pp([(14,176),(18,164),(11,164),(9,175)],"#3a2a30",1)
            pp([(-20,160),(-22,196),(-10,212),(16,210),(16,203),(2,200),(-2,184),(-4,160)],"#3f7fa8"); pp([(-14,206),(-22,250),(-12,252),(-4,226),(18,222),(18,207)],"#c8483e"); pp([(-4,222),(-4,250),(4,268),(11,250),(12,222)],"#f8f2e2")
            for d_ in (.07,.93): a=x0+w*d_; s.d(f"M{a},{y} V{T_-70}",ink="#7a5038",w=6); s.p([(a,T_-68),(a+46*m,T_-56),(a+40*m,T_-34),(a,T_-28)],"#c8483e" if d_<.5 else "#3f7fa8")
        s.q(1450,y-330,210,330,"#4a3a40"); s.q(1440,y-352,230,44,"#f0dcaa","#7a6440",2.2)
        if n:                 # torchlight on the stone
            for x0 in (1200,1650):
                w=270; T_=y-500; i,g=PL.lg((0,"#ffb45a",.06),(.45,"#ff9f45",.26),(1,"#ff8a2e",.62)); s.a(f'<defs>{g}</defs><path d="M{x0},{y} L{x0+4},{T_} H{x0+w-4} L{x0+w},{y}Z" fill="url(#{i})"/>'); s.a(f'<clipPath id="tc{x0}"><path d="M{x0},{y} L{x0+4},{T_} H{x0+w-4} L{x0+w},{y}Z"/></clipPath><g clip-path="url(#tc{x0})">'+"".join(f'<ellipse cx="{a}" cy="{y-70}" rx="70" ry="250" fill="#ffd07a" opacity=".40" filter="url(#b30)"/>' for a in (x0+30,x0+w-30))+"</g>")
            s.a(f'<ellipse cx="1555" cy="{y-110}" rx="90" ry="190" fill="#ffb04a" opacity=".55" filter="url(#b30)"/>')
        for x in (1160,1900): s.p([(x-17,y+8),(x-10,y-330),(x,y-362),(x+10,y-330),(x+17,y+8)],s.round("#e9d29c"),s.c("#7a6440"),2); [s.d(f"M{x-6},{y-40-i*34} h12",ink="#a57f4c",w=2.4) for i in range(8)]
        for x in (1204,1440,1676,1880): s.glow(x,y-60,60,"#ff9a3c",.9,14); s.q(x-14,y-46,28,46,"#7a5038","#3a2a2c"); (n and s.a(f'<path d="M{x-15},{y-46} C{x-22},{y-74} {x-4},{y-78} {x},{y-104} C{x+6},{y-80} {x+22},{y-74} {x+15},{y-46}Z" fill="#ffb03c"/><path d="M{x-7},{y-46} C{x-9},{y-62} {x},{y-66} {x+1},{y-80} C{x+5},{y-66} {x+10},{y-60} {x+7},{y-46}Z" fill="#fff0a8"/>'))
    s.water(822,a="#9fcfc4",b="#3f8a94",lit=[(470,"#fff2c0")] if not n else [(1204,"#ffb45a"),(1440,"#ffb45a"),(1676,"#ffb45a"),(1880,"#ffb45a"),(1222,"#fff2cc")])
    with G(s):
        s.d("M-20,838 C120,816 330,820 470,834 C380,856 120,866 -20,872Z",s.g((0,"#93ab6c"),(1,"#b3a066")),"none")
        for x,h,l in ((60,300,.12),(190,240,-.12),(330,200,.16)): s.palm(x,842,h,l)
        for x in (30,140,1010,1130,1230,1890): s.reeds(x,s.r.uniform(1090,1210),16,120)
        for _ in range(16): x,y=s.r.uniform(0,1180),s.r.uniform(1000,1190); s.e(x,y,34,9,"#7fa062","#46664a"); (s.r.random()<.5) and s.p([(x-12,y-3),(x-6,y-19),(x,y-7),(x+6,y-21),(x+13,y-3)],"#f0b0c4")
    # the boat: a painted river barge with raised lotus ends, a cabin, a striped square sail; its own reflection
    x,y=640,944; ln=s.c("#4a2e24")
    def boat():
        H=lambda t:(x-250+500*t, y-6-96*(abs(2*t-1)**2.6)); top=[H(i/40) for i in range(41)]; bot=[(x-250+500*t+(18 if t<.5 else -18)*(abs(2*t-1)**2),y+44-132*(abs(2*t-1)**3.2)) for t in [i/40 for i in range(41)]]
        s.d(f"M{x+20},{y+4} V{y-296}",ink="#4a2e24",w=11); s.d(f"M{x+20},{y+4} V{y-296}",ink="#a8744a",w=7)
        for u,v in ((-218,-66),(222,-70)): s.d(f"M{x+20},{y-290} L{x+u},{y+v}",ink="#6a4a34",w=1.8,o=.9)
        sl=lambda a,b:(x+20-128+256*a+ (30*math.sin(b*3.14))*(1), y-272+190*b+10*math.sin(a*3.14)); N=8
        for i in range(N):
            P=[sl(i/N,j/10) for j in range(11)]+[sl((i+1)/N,j/10) for j in range(10,-1,-1)]; c="#f8efd8" if i%2 else "#c8503a"; s.p(P,mix(c,"#4a3050",.04+.24*abs(i/N-.30)),"none")
        s.p([sl(j/12,0) for j in range(13)]+[sl(1,j/10) for j in range(11)]+[sl(1-j/12,1) for j in range(13)]+[sl(0,1-j/10) for j in range(11)],"none",ln,2.4); s.d(f"M{x-122},{y-272} Q{x+20},{y-286} {x+162},{y-272}",ink="#4a2e24",w=11); s.d(f"M{x-122},{y-272} Q{x+20},{y-286} {x+162},{y-272}",ink="#b8804e",w=7); s.d("M%.0f,%.0f Q%.0f,%.0f %.0f,%.0f"%(*sl(0,1),x+40,y-66,*sl(1,1)),ink="#8a5c3c",w=5)
        e_=sl(.5,.46); s.e(*e_,34,34,"#f0c040","#7a4a24",2.4); s.d(f"M{e_[0]-34:.0f},{e_[1]:.0f} q-30,-30 -62,-24 q14,30 62,40 M{e_[0]+34:.0f},{e_[1]:.0f} q30,-30 62,-24 q-14,30 -62,40","#3f7fa8","#2a4a68",1.8)
        for u in (-176,-92): s.d(f"M{x+u},{y-40+(u<-100)*-14} v-62",ink="#4a2e24",w=6)
        s.q(x-178,y-92,88,70,s.g((0,"#efdcae"),(1,"#c8a472")),ln,2); s.q(x-150,y-76,30,52,"#5a3a34",ln,1.6); s.d(f"M{x-192},{y-92} Q{x-134},{y-122} {x-76},{y-92}Z","#3f7fa8","#2a4a68",2); [s.d(f"M{x-192+i*29},{y-92} q14,13 29,0","#f4e6c4" if i%2 else "#c8503a","#6a3a30",1.2) for i in range(4)]
        s.p(top+bot[::-1],s.g((0,"#c88e54"),(.5,"#9a6238"),(1,"#5f3a2c")),ln,2.6); band=[(a[0],a[1]+ (b[1]-a[1])*.22) for a,b in zip(top,bot)]; band2=[(a[0],a[1]+(b[1]-a[1])*.46) for a,b in zip(top,bot)]; s.p(band+band2[::-1],"#e8c25a",ln,1.4); [s.d(f"M{band[i][0]:.0f},{band[i][1]:.0f} L{band2[i+1][0]:.0f},{band2[i+1][1]:.0f} L{band[i+2][0]:.0f},{band[i+2][1]:.0f}Z",("#3f7fa8","#c8503a")[i//2%2]) for i in range(3,37,2)]
        for f in (.64,.82): s.d(crv([(a[0],a[1]+(b[1]-a[1])*f) for a,b in list(zip(top,bot))[3:38:3]],False),ink="#4a2e24",w=1.5,o=.55)
        for m,(u,v) in ((-1,top[0]),(1,top[-1])):
            s.d(f"M{u-m*14:.0f},{v+10:.0f} C{u+m*4:.0f},{v-20:.0f} {u-m*2:.0f},{v-52:.0f} {u-m*24:.0f},{v-58:.0f} C{u-m*8:.0f},{v-40:.0f} {u-m*18:.0f},{v-14:.0f} {u-m*34:.0f},{v+4:.0f}Z",s.round("#e0a850"),"#4a2e24",2)
            tx_,ty_=u-m*24,v-57          # an open lotus on each end
            for ang,l_,c in ((-62,40,"#5f9f7a"),(62,40,"#5f9f7a"),(-34,46,"#f0b0c4"),(34,46,"#f0b0c4"),(0,52,"#fbe0e8")):
                q=math.radians(ang-90-m*24); ex,ey=tx_+math.cos(q)*l_,ty_+math.sin(q)*l_; nx,ny=-math.sin(q)*9,math.cos(q)*9; hx,hy=(tx_*.45+ex*.55),(ty_*.45+ey*.55); s.d(f"M{tx_:.0f},{ty_:.0f} Q{hx+nx*1.5:.0f},{hy+ny*1.5:.0f} {ex:.0f},{ey:.0f} Q{hx-nx*1.5:.0f},{hy-ny*1.5:.0f} {tx_:.0f},{ty_:.0f}Z",c,"#4a3040",1.6)
            s.e(tx_,ty_,8,7,"#e8c25a","#4a2e24",1.8)
        s.d(f"M{x+206},{y-70} L{x+282},{y+58}",ink="#4a2e24",w=8); s.d(f"M{x+206},{y-70} L{x+282},{y+58}",ink="#b8804e",w=5); s.p([(x+262,y+26),(x+274,y+20),(x+302,y+72),(x+284,y+80)],"#b8804e",ln,2)
        for i in range(7): a=x-60+i*34; s.d(f"M{a},{y+8} l-30,58",ink="#4a2e24",w=6); s.d(f"M{a},{y+8} l-30,58",ink="#c89058",w=3.6)
    k0=len(s.o); boat(); B="".join(s.o[k0:]); del s.o[k0:]
    s.a(f'<clipPath id="bt{int(n)}"><rect x="0" y="{y+38}" width="1920" height="300"/></clipPath><g clip-path="url(#bt{int(n)})"><g transform="translate(0,{2*y+78}) scale(1,-1)" opacity=".30" filter="url(#rp)">{B}</g></g><ellipse cx="{x}" cy="{y+46}" rx="226" ry="15" fill="{s.c("#1f5a68")}" opacity=".55" filter="url(#b8)"/>{B}')
    for i in range(26): t=s.r.random(); a=x-210+430*t; s.d(f"M{a:.0f},{y+44+s.r.uniform(-4,12):.0f} q{s.r.uniform(12,30):.0f},-6 {s.r.uniform(30,64):.0f},0",ink="#ffffff",w=s.r.uniform(1.6,3.4),o=.75)
    return s.out()
def castle(n):
    s=Sc(n,12,"#f4e6d2"); s.sky("#8cb6e4","#dbe3ec",600,sun=(380,240),moon=(1218,250),mr=42); s.clouds([(160,160,280),(640,210,320),(1010,130,260),(1480,240,340),(1840,170,240)])
    with G(s): s.ridge(604,34,"#a9b9cc",.75,-30,520,ends=True,base=608)
    s.water(604,b="#4a88ac",lit=[(380,"#fff2c0")] if not n else [(1218,"#fff2cc")])
    with G(s):
        L=[(620,790),(700,736),(770,716),(860,664),(980,636),(1080,592),(1180,560),(1940,540),(1940,860),(560,860)]; s.p(L,s.g((0,"#93ad6e"),(.35,"#a49a7c"),(1,"#8f8a7c")),s.c("#5a5548")); 
        for _ in range(60): x=s.r.uniform(720,1920); y=s.r.uniform(690,770); l=s.r.uniform(30,80); s.d(f"M{x:.0f},{y:.0f} l{s.r.uniform(6,18):.0f},{l*.5:.0f} l-4,{l*.5:.0f} l-14,{-l*.4:.0f}Z","#6a6470" if s.r.random()<.6 else "#f0e2c0",o=.3)
        for i in range(46): x=s.r.uniform(720,1920); y=max(600,780-(x-600)*.33)+s.r.uniform(0,40); s.tree(x,min(y,720),s.r.uniform(16,26),"#7f9c62")
        y=626; st,rf="#dcd4cc","#b1384a"      # the castle
        for x,w,h,r in ((1330,60,360,100),(1440,70,440,120),(1690,70,450,120),(1800,60,370,100)): s.tower(x,y,w,h,mix(st,"#b8bcd0",.35),rf,"cone",r,4)
        s.house(1290,y,540,250,st,rf,"flat",9,3,.85,False,True); [s.q(1282+i*37,y-280,22,20,st,"#6a6070") for i in range(15)]
        for x,w,h,r,f in ((1232,84,330,140,"#ffd067"),(1884,84,340,140,"#ffd067")): s.tower(x,y+12,w,h,st,rf,"cone",r,3,.9,f)
        s.tower(1565,y,130,400,st,rf,"cone",170,3,.9,"#ffd067")
    # the hedge maze on the island's near shore
    with G(s):
        s.d("M-20,900 C300,850 700,836 1000,836 H1950 V1210 H-20Z",s.g((0,"#c9c68c"),(1,"#a5a066")),"#7a7a50",1.6); s.d("M-20,900 C300,850 700,836 1000,836",ink="#ffffff",w=6,o=.6)
        rows=[(872+i*17+i*i*5.6) for i in range(7)]; vx=1180
        for i,y in enumerate(rows):
            k=.42+i*.17; h=34*k*1.5; x=-60+(i%2)*60; 
            while x<1960:
                l=s.r.uniform(120,330)*k; c=mix("#5f8a52","#7fa562",s.r.random()); s.shadow(x+l/2,y+3,l*.52,7*k); s.q(x,y-h,l,h,s.g((0,mix(c,"#fff2a8",.12)),(1,mix(c,"#22304a",.35))),mix(c,"#1c2834",.55)); s.q(x,y-h-10*k,l,11*k,mix(c,"#fff2a8",.35),mix(c,"#1c2834",.4),1.2)
                for _ in range(int(l/14)): s.e(x+s.r.uniform(4,l-4),y-s.r.uniform(3,h-3),4*k+2,3*k+1.5,mix(c,s.r.choice(["#fff2a8","#1c3040"]),.3),o=.7)
                if s.r.random()<.55 and i<6: q=26*k; y2=rows[i+1]; s.p([(x+l-q,y-h-10*k),(x+l,y-h-10*k),(x+l+(x+l-vx)*.10,y2-h*1.25),(x+l-q*1.2+(x+l-vx)*.10,y2-h*1.25)],mix(c,"#fff2a8",.28)); s.p([(x+l,y-h-10*k),(x+l+(x+l-vx)*.10,y2-h*1.25),(x+l+(x+l-vx)*.10,y2),(x+l,y)],mix(c,"#22304a",.4)) if x+l<vx else None
                x+=l+s.r.uniform(34,70)*k
        for x,y,k in ((620,1010,1),(1120,930,.7)): s.d(f"M{x-34*k},{y} h{68*k} l-8,{-14*k} h{-52*k}Z","#d8d0c0","#6a6070"); s.e(x,y-40*k,24*k,30*k,"#6f9a58","#34504a"); s.e(x,y-84*k,17*k,20*k,"#7fa862","#34504a")
    return s.out()
def swamp(n):
    s=Sc(n,17,"#dfe8b8","#4a7a8a"); s.sky("#a5cfa8","#d3e2b0",820,"#071a2a","#1c4a5c",sun=(520,300),moon=(1262,200),mr=38)
    with G(s):
        for l,(c,w,N) in enumerate((("#b4c69a",(14,26),34),("#8fab80",(22,40),24),("#6d8f6c",(34,60),15))):
            for i in range(N):
                x=-20+1960*(i+s.r.random())/N; q=s.r.uniform(*w); y=800+l*18; s.d(f"M{x-q*.9:.0f},{y} Q{x-q*.4:.0f},{y-120} {x-q*.42:.0f},{y-420} L{x-q*.5:.0f},-20 H{x+q*.5:.0f} L{x+q*.42:.0f},{y-420} Q{x+q*.4:.0f},{y-120} {x+q*.9:.0f},{y}Z",s.fade(mix("#7a6a58",c,.75-l*.2),.55,.45),"none")
                if l>0: s.d(f"M{x+q*.1:.0f},-20 V{y-60} L{x+q*.4:.0f},{y-60} V-20Z","#2c3448",o=.16)
            for i in range(26): x=-30+1990*(i+s.r.random())/26; z=s.r.uniform(50,120); s.e(x,s.r.uniform(-20,70+l*34),z,z*.55,mix(c,"#4f7a50",.35),o=.8)
            s.mist(790,80,.5-.08*l)
        if not n: s.a("".join(f'<path d="M{x},-20 L{x+90},-20 L{x-150+q},840 L{x-330+q},840Z" fill="#fff6c0" opacity=".20" filter="url(#b14)"/>' for x,q in ((330,0),(560,40),(860,0),(1080,20))))
        # the hollow giant
        B="#7d6652"; s.shadow(1560,846,460,18); s.d("M1120,860 C1210,830 1262,760 1268,640 C1274,480 1236,330 1180,180 C1160,120 1190,60 1160,-20 H1960 C1920,70 1960,150 1930,240 C1884,370 1850,500 1862,650 C1870,760 1910,820 1990,862Z",s.round(B,.5),"#3f3038",3)
        for i in range(30): x=1290+i*19.5; w=(x-1560)*.18; s.d(f"M{x+w*1.6:.0f},{-10} C{x-w*.3+s.r.uniform(-14,14):.0f},{260} {x-w*.2+s.r.uniform(-12,12):.0f},{520} {x+w+s.r.uniform(-10,10):.0f},{840}",ink=mix(B,s.r.choice(["#2c2030","#2c2030","#f4dcae"]),.45),w=s.r.uniform(2,7),o=.5)
        for a,b,w in ((1270,1010,58),(1360,1180,46),(1850,1960,60)): s.d(f"M{a},790 Q{(a+b)/2},{800} {b},{872} L{b+(26 if b<a else -26)},{880} Q{(a+b)/2+20},{850} {a+(60 if b<a else -60)},{860}Z",mix(B,"#2c2438",.12),"#3f3038",2)
        s.glow(1560,560,230,"#9fe08a",.5,60); s.d("M1380,860 C1390,700 1400,420 1560,400 C1720,420 1730,700 1740,860Z",s.g((0,"#2c2430"),(1,"#4a4038")),"#2c2028",6); s.d("M1380,860 C1390,700 1400,420 1560,400 C1720,420 1730,700 1740,860",ink="#a88a68",w=9,o=.6)
        for i in range(40): x=1130+s.r.random()*840; z=s.r.uniform(60,130); s.e(x,s.r.uniform(-30,80),z,z*.5,mix("#4f7a50","#7fa060",s.r.random()),o=.93)
        for i in range(34): x=s.r.uniform(-10,1930); l=s.r.uniform(80,330); s.d(f"M{x:.0f},{s.r.uniform(0,60):.0f} q{s.r.uniform(-20,20):.0f},{l*.5:.0f} {s.r.uniform(-10,10):.0f},{l:.0f}",ink="#5f8250",w=s.r.uniform(2,5),o=.8)
        for x,y,z in ((1236,700,46),(1868,640,50),(1246,560,34),(1850,770,40)): s.d(f"M{x-z},{y} Q{x},{y-z*.7:.0f} {x+z},{y} Q{x},{y+z*.35:.0f} {x-z},{y}Z","#d98a4c","#5a3430"); s.d(f"M{x-z*.7:.0f},{y+4} Q{x},{y+z*.3:.0f} {x+z*.7:.0f},{y+4}",ink="#fff0d0",w=4); s.glow(x,y,z,"#ffb45a",.5,14)
    s.water(850,a="#8fb08c",b="#3f6a5c",waves=110)
    with G(s):
        s.d("M-20,872 C140,846 380,846 560,868 C420,900 120,908 -20,910Z",s.g((0,"#8aa862"),(1,"#6a8050")),"none"); s.d("M700,858 C900,838 1100,840 1230,850 H1950 V884 C1500,906 950,896 700,858Z",s.g((0,"#8aa862"),(1,"#5f7850")),"none")
        for x,y,z,c in ((120,868,60,"#d8583e"),(190,880,40,"#e8a03c"),(430,866,50,"#8a5fa8"),(860,862,58,"#e8a03c"),(930,872,36,"#d8583e"),(1880,880,54,"#8a5fa8"),(1220,872,44,"#d8583e")):
            s.d(f"M{x-z*.17},{y} Q{x-z*.08},{y-z*.6} {x-z*.14},{y-z} H{x+z*.14} Q{x+z*.08},{y-z*.6} {x+z*.2},{y}Z","#f0e4cc","#6a5a58"); s.glow(x,y-z,z*1.1,"#ffd98a",.6,14); s.d(f"M{x-z*.75},{y-z*.85} Q{x-z*.6},{y-z*1.7} {x},{y-z*1.75} Q{x+z*.6},{y-z*1.7} {x+z*.75},{y-z*.85} Q{x},{y-z*.6} {x-z*.75},{y-z*.85}Z",s.round(c),mix(c,"#2a2438",.6)); [s.e(x+a*z,y-b*z,z*.1,z*.08,"#fff6e0") for a,b in ((-.3,1.2),(.1,1.45),(.36,1.1))]
        for _ in range(46): x,y=s.r.uniform(0,1930),s.r.uniform(930,1190); z=20+(y-900)*.1; s.d(f"M{x:.0f},{y:.0f} L{x+z:.0f},{y-z*.12:.0f} A{z:.0f},{z*.3:.0f} 0 1 1 {x+z*.85:.0f},{y-z*.2:.0f}Z",mix("#6f9a58","#9fbc6c",s.r.random()),"#3a5a48",1.4); (s.r.random()<.3) and s.p([(x-13,y-3),(x-7,y-22),(x,y-8),(x+7,y-24),(x+14,y-3)],"#f4c0d4")
        for x in (40,620,690,1090,1190,1900): s.reeds(x,s.r.uniform(1000,1205),15,130)
    if n: s.a("".join(f'<circle cx="{(x:=s.rl.uniform(1100,1910)):.0f}" cy="{(y:=s.rl.uniform(260,1050)):.0f}" r="11" fill="#c8ff8a" opacity=".6" filter="url(#b4)"/><circle cx="{x:.0f}" cy="{y:.0f}" r="2.6" fill="#f4ffd0"/>' for _ in range(46)))
    return s.out()
def volcano(n):
    s=Sc(n,21,"#f6dcb8","#8a4a5c"); s.sky("#e0b48c","#f2d8b0",760,"#140a22","#4a2448",sun=(360,280),moon=None); s.clouds([(200,190,280),(700,140,300),(1010,260,260)],.7)
    with G(s):
        s.a('<g opacity=".7" filter="url(#b4)">')
        for i in range(48): t=i/47; x=1262+t*560+s.r.uniform(-1,1)*(20+50*t); y=300-t**.8*270+s.r.uniform(-1,1)*(8+36*t); z=26+80*t; s.e(x,y,z,z*.84,mix("#8a7078","#d8c0b0",s.r.random()*.8))
        s.a("</g>")
        s.glow(1262,300,170,"#ff8a3c",.8,30)
        s.ridge(690,120,"#b09a8c",.7,base=835); s.mist(700,60,.45)
        s.a('<g transform="translate(-298,0)">'); c="#86706c"; P=[(880,818),(1000,784),(1130,720),(1230,650),(1330,540),(1410,430),(1470,330),(1500,312),(1540,322),(1590,310),(1625,326),(1690,430),(1780,560),(1870,640),(1980,696),(2120,740),(2300,770),(2300,860),(900,860)]; s.p(P,s.g((0,"#6a5660"),(.5,c),(1,mix(c,"#c9a888",.4))),s.c("#3a2c38"),2.4)
        for _ in range(110):
            t=s.r.random(); k=s.r.uniform(-1,1); y=330+t*430; x=1560+k*(40+t*330); l=s.r.uniform(30,110); s.d(f"M{x:.0f},{y:.0f} l{k*l*.7+6:.0f},{l*.6:.0f} l{k*l*.3-4:.0f},{l*.4:.0f} l{-10-k*l*.3:.0f},{-l*.4:.0f}Z","#3f3040" if s.r.random()<.62 else "#d8b498",o=.32)
        def lava(d,w): 
            s.a(f'<path d="{d}" fill="none" stroke="#ff6a1e" stroke-width="{w*2.6}" opacity="{.6 if n else .35}" filter="url(#b14)"/><path d="{d}" fill="none" stroke="#3a1c1c" stroke-width="{w*1.4}" stroke-linecap="round"/><path d="{d}" fill="none" stroke="#f0561c" stroke-width="{w}" stroke-linecap="round"/><path d="{d}" fill="none" stroke="#ffc24a" stroke-width="{w*.42}" stroke-linecap="round"/>')
        lava("M1520,322 C1500,400 1440,440 1410,520 C1380,590 1310,610 1276,690 C1250,750 1180,770 1130,830",15); lava("M1600,320 C1640,400 1700,470 1760,560 C1800,620 1850,660 1880,740 C1890,780 1900,800 1930,850",15); lava("M1410,520 C1420,600 1390,660 1370,740",9)
        s.a('<ellipse cx="1560" cy="318" rx="62" ry="10" fill="#ffb03c"/></g>'); s.mist(800,50,.4)
    with G(s):
        s.ground(812,"#b5a06c","#8a7450","#8f9a52",200)
        for i in range(26): x=s.r.uniform(-10,1200); y=s.r.uniform(816,860); s.palm(x,y,s.r.uniform(60,120),s.r.uniform(-.2,.2),"#7f9a56")
        BN,BD,BL="#dccba6","#8a7262","#f4e8c8"; ln=s.c("#5a463c")
        def horn(P_,w0,w1,wm=None,far=0,crack=True):
            """One tapering bone: body, shaded edge, light edge, a few cracks. far = how much it sinks into the air."""
            c=mix(BN,"#cdb48c",far); L_,R_=taper(P_,w0,w1,wm); s.p(L_+R_[::-1],c,s.c(mix("#5a463c",c,far*.7)),1.7); m=[((u[0]*.38+v[0]*.62),(u[1]*.38+v[1]*.62)) for u,v in zip(L_,R_)]; s.p(m+R_[::-1],mix(BD,c,.25+far*.5),"none",o=.75); s.d("M"+" L".join(f"{u[0]*.8+v[0]*.2:.1f},{u[1]*.8+v[1]*.2:.1f}" for u,v in list(zip(L_,R_))[2:-3]),ink=BL,w=max(1.4,w0*.13),o=.8*(1-far))
            if crack:
                for _ in range(3): i=s.r.randrange(3,15); u,v=L_[i],R_[i]; q=s.r.uniform(.2,.6); s.d(f"M{u[0]:.0f},{u[1]:.0f} L{u[0]+(v[0]-u[0])*q:.0f},{u[1]+(v[1]-u[1])*q+4:.0f}",ink="#5a463c",w=1.3,o=.6)
        def soil(x,y,w,h,k=1.0):
            """Earth heaped against a bone's foot, grass growing on it."""
            s.d(crv([(x-w,y+h*.5),(x-w*.55,y-h*.35),(x,y-h*.6),(x+w*.5,y-h*.3),(x+w,y+h*.5),(x+w*.4,y+h*.9),(x-w*.4,y+h*.9)]),s.g((0,"#b09a64"),(.6,"#9c8656"),(1,"#978152",0))); 
            for _ in range(int(w/7)): a=x+s.r.uniform(-w*.9,w*.9); z=s.r.uniform(9,22)*k; c=mix("#8f9a4c",s.r.choice(["#e6d88a","#46583c"]),s.r.uniform(0,.4)); b_=y+s.r.uniform(-h*.2,h*.5); s.d("".join(f"M{a+q*z*.2:.0f},{b_:.0f} q{q*z*.15:.0f},{-z*.6:.0f} {q*z*.5:.0f},{-z:.0f} " for q in (-1,0,1)),ink=c,w=2,o=.9)
        def ribs(x,y,k,N,dx=66,fade=.0):
            """A rib cage lying in the ground: the far row first, then the backbone, then the near row bending over it."""
            hs=[(150+105*math.sin((i+.7)/N*3.0))*k for i in range(N)]
            s.e(x+N*dx*k*.5,y+4,N*dx*k*.62,26*k,"#4a3438",o=.30,ex='filter="url(#b8)"')
            for i in range(N): a=x+i*dx*k+34*k; h=hs[i]*.93; horn([(a,y-26*k),(a+58*k,y-26*k-h*.5),(a+52*k,y-h*1.02),(a-16*k,y-h*1.10)],15*k,4*k,13*k,.45+fade,False)
            for i in range(int(N*2.2)): a=x-26*k+i*dx*k*.47; v=y-15*k-10*k*math.sin(i/(N*2.2)*3.1); z=(19-5*abs(i/(N*2.2)-.4))*k; s.p([(a-z*.3,v-z*.8),(a,v-z*2.0),(a+z*.45,v-z*.8)],mix(BN,BD,.2+fade*.4),s.c("#5a463c"),1.4); c=mix(BN,BD,.34); s.d(f"M{a-z*.62:.1f},{v-z*.62:.1f} Q{a:.1f},{v-z*.42:.1f} {a+z*.62:.1f},{v-z*.62:.1f} L{a+z*.52:.1f},{v:.1f} L{a+z*.66:.1f},{v+z*.7:.1f} Q{a:.1f},{v+z*.5:.1f} {a-z*.66:.1f},{v+z*.7:.1f} L{a-z*.52:.1f},{v:.1f}Z",s.g((0,mix(c,BL,.3)),(1,mix(c,"#5a463c",.35))),mix("#5a463c",BN,.15+fade*.5),1.4)
            for i in range(N): a=x+i*dx*k; h=hs[i]; horn([(a+6*k,y+16*k),(a-74*k,y-h*.42),(a-58*k,y-h*1.0),(a+34*k,y-h*1.16)],21*k,5*k,18*k,fade)
            for i in range(N): soil(x+i*dx*k+2*k,y+16*k,42*k,20*k,k)
        def skull(x,y,k,rot):
            """A great hunter's skull in profile, facing left, its jaw sunk in the earth."""
            s.e(x+150*k,y+6*k,185*k,24*k,"#4a3438",o=.35,ex='filter="url(#b8)"'); s.a(f'<g transform="rotate({rot} {x+150*k:.0f} {y:.0f})">'); q=lambda P_:[(x+u*k,y-v*k-26*k) for u,v in P_]
            s.d(crv(q([(262,20),(274,-4),(236,-30),(160,-40),(70,-36),(18,-20),(10,-4),(34,-6),(90,-14),(160,-12),(214,2),(240,20)])),s.g((0,mix(BN,BD,.12)),(1,mix(BN,BD,.6))),"#5a463c",2.2)
            for i in range(9): u=30+i*17; z=s.r.uniform(12,21); a_,b_=q([(u,-12),(u-3,-12+z)]); L_,R_=taper([a_,(a_[0]-4*k,(a_[1]+b_[1])/2),b_],8*k,1.5*k,7*k,6); s.p(L_+R_[::-1],"#e8dcc0",ln,1.3)
            for i in range(11):
                u=16+i*14.6; z=(17+11*math.sin(i/10*2.6))*s.r.uniform(.8,1.1); a_,b_=q([(u,34),(u+5,34-z)]); L_,R_=taper([a_,(a_[0]-2*k,(a_[1]+b_[1])/2),b_],10*k,1.6*k,9*k,6); s.p(L_+R_[::-1],"#f0e6cc",ln,1.4)
            top=q([(0,44),(1,70),(16,92),(48,102),(92,110),(128,118),(146,134),(174,142),(214,146),(252,136),(282,112),(288,82),(272,64),(270,34),(258,14),(238,18),(226,44),(196,46),(166,42),(120,34),(66,28),(22,28)])
            s.d(crv(top),s.g((0,BL),(.45,BN),(1,mix(BN,BD,.55))),"#5a463c",2.6); i_=f"sk{int(n)}{int(x)}"; s.a(f'<clipPath id="{i_}"><path d="{crv(top)}"/></clipPath><g clip-path="url(#{i_})">')
            s.d(crv(q([(300,130),(236,120),(190,60),(120,44),(0,40),(0,0),(300,0)])),mix(BD,"#5a4450",.3),o=.30); [s.d(crv(q([(20+i*30,s.r.uniform(60,110)),(34+i*30,s.r.uniform(50,90)),(40+i*30,s.r.uniform(40,70))]),False),ink="#6a5244",w=1.6,o=.55) for i in range(9)]; s.d(crv(q([(10,64),(60,70),(110,92),(150,118)]),False),ink=BL,w=5*k,o=.55); s.a("</g>")
            for P_ in ([(22,74),(34,88),(52,84),(46,70),(30,66)],[(70,58),(88,84),(118,96),(134,76),(126,52),(96,48)],[(152,112),(164,128),(184,122),(182,98),(170,72),(160,88)],[(204,112),(226,122),(246,104),(240,70),(222,60),(210,84)]): s.d(crv(q(P_)),s.g((0,"#3a2a2c"),(1,"#6a5148")),"#4a363a",2.2); s.d(crv(q([(u+2.5,v-3) for u,v in P_[-3:]]),False),ink=BL,w=2.2,o=.6)
            for u,v,z in ((190,134,16),(214,138,20),(238,130,14),(104,106,12)): a_=q([(u,v)])[0]; s.e(a_[0],a_[1],z*k,z*.42*k,"#7f9450",o=.85); s.e(a_[0]-3*k,a_[1]-2*k,z*.6*k,z*.2*k,"#a8b868",o=.8)
            s.a("</g>"); [soil(x+u*k,y+v*k,w*k,22*k,k) for u,v,w in ((40,20,80),(130,26,96),(230,22,90),(290,6,50))]
        s.mist(822,16,.35,960,1100,14)
        for i in range(9): a=940+i*19; z=17-i*1.4; s.e(a,900+i*5,z,z*.85,s.round(mix(BN,"#bba67c",.25+i*.04)),"#5a463c",1.5); s.p([(a-4,900+i*5-z*.6),(a,900+i*5-z*1.7),(a+6,900+i*5-z*.6)],mix(BN,BD,.25),ln,1.2)
        [soil(950+i*34,914+i*9,34,14) for i in range(5)]
        ribs(520,930,1.0,7); skull(120,990,1.18,-7); ribs(1850,886,.45,5,fade=.3)
        for x,y,z in ((20,884,52),(1060,1040,62),(1210,960,50),(1890,930,70),(760,1130,90)): s.shadow(x,y,z*1.2,10); s.p([(x-z,y),(x-z*.8,y-z*.6),(x-z*.2,y-z),(x+z*.5,y-z*.8),(x+z,y-z*.2),(x+z*.95,y)],s.g((0,"#b59c88"),(1,"#7a6668")),s.c("#4a3a40"),2); s.p([(x-z*.2,y-z),(x+z*.5,y-z*.8),(x+z,y-z*.2),(x+z*.95,y),(x+z*.2,y)],"#4a3a50","none",o=.3)
        for x in (20,640,860,1140,1880): 
            for a in range(-80,81,20): q=math.radians(a-90); l=80; y=1190; s.d(f"M{x},{y} Q{x+math.cos(q)*l*.6:.0f},{y+math.sin(q)*l:.0f} {x+math.cos(q)*l*1.3:.0f},{y+math.sin(q)*l*.7:.0f}",ink=mix("#7f9a4c","#4f7048",s.r.random()),w=8)
    if n: s.a("".join(f'<circle cx="{s.rl.gauss(1290,170):.0f}" cy="{s.rl.uniform(120,760):.0f}" r="{s.rl.uniform(1.5,4):.1f}" fill="{s.rl.choice(["#ffb04a","#ff7a2a","#ffe08a"])}" opacity="{s.rl.uniform(.5,1):.2f}"/>' for _ in range(90)))
    return s.out()
def mount(s,px,py,w,y,c,fog,snow=.45,seed=1):
    """A peak seen from the front: lit left face, blue right face, snow running down the gullies."""
    r=random.Random(seed); L=[(px,py)]; R=[(px,py)]; N=11
    for i in range(1,N+1): t=i/N; L.append((px-w*t*r.uniform(.86,1.12),py+(y-py)*t)); R.append((px+w*t*r.uniform(.86,1.12),py+(y-py)*t))
    keel=[(px,py)]+[(px+w*.10*math.sin(i*1.9+seed)*(i/N)+w*.05*i/N,py+(y-py)*i/N) for i in range(1,N+1)]
    s.p(L+keel[::-1],s.fade(c,fog,.3),"none"); s.p(R+keel[::-1],s.fade(mix(c,"#4a5688",.42),fog,.3),"none")
    m=int(N*snow)
    for E,k in ((L,"#ffffff"),(R,"#c3d2ee")):
        z=[]
        for i in range(m,-1,-1): a,b=E[i],keel[i]; z.append((b[0]*.7+a[0]*.3 if i==m else b[0],b[1]))
        bot=[]; 
        for j in range(6): t=j/5; x=E[m][0]+(keel[m][0]-E[m][0])*t; bot.append((x,E[m][1]+(r.uniform(20,90) if j%2 else -r.uniform(0,50))*(y-py)/500))
        s.p(E[:m+1]+bot+keel[:m+1][::-1],k,"none",o=.95)
    for _ in range(22): t=r.uniform(.15,.9); k=r.uniform(-.8,.8); x=px+k*w*t; yy=py+(y-py)*t; l=(y-py)*r.uniform(.06,.16); s.d(f"M{x:.0f},{yy:.0f} l{k*l*.8+4:.0f},{l:.0f} l-8,{-l*.4:.0f}Z",mix(c,"#2c3258",.5),o=.35)
    s.p(L[::-1]+R[1:],"none",s.c(mix(c,"#2a3050",.5)),1.8,.6,False)
def peaks(n):
    s=Sc(n,31,"#f3ead8","#7088c8"); s.sky("#6fa6e0","#cbe0f0",860,sun=(420,220),moon=(1236,240)); s.clouds([(120,330,260),(700,150,300),(1040,300,240)],.8)
    with G(s):
        for x,y,w,d in ((90,430,330,1),(520,360,380,2),(930,420,330,3),(1260,470,260,4),(1920,400,300,5)): mount(s,x,y,w,900,"#a3adc4",.75,.5,d)
        s.mist(800,90,.6); mount(s,290,350,400,960,"#8791ae",.5,.52,6); mount(s,800,470,330,960,"#8791ae",.5,.45,7); s.mist(880,60,.55)
        # the school on its rock
        s.p([(1130,960),(1160,800),(1210,742),(1230,690),(1900,690),(1950,760),(1960,960)],s.fade("#7f88a4",.45,.3),s.c("#4a5070"),2.4)
        for _ in range(60): x=s.r.uniform(1180,1930); y=s.r.uniform(710,860); l=s.r.uniform(30,90); s.d(f"M{x:.0f},{y:.0f} l8,{l*.5:.0f} l-4,{l*.5:.0f} l-14,{-l*.5:.0f}Z",s.r.choice(["#4a5278","#f4f8ff"]),o=.4)
        y=704; st,rf="#c3c6d2","#55678f"
        for x,w,h in ((1340,66,380),(1790,66,390)): s.tower(x,y,w,h,mix(st,"#9aa4c4",.3),rf,"cone",110,4)
        s.house(1300,y,530,270,st,rf,"flat",8,3,.85,False,True); s.house(1430,y,270,350,mix(st,"#fff4e0",.2),rf,"gable",4,3,.9,False,True)
        s.q(1210,y-150,700,150,st,"#5a6078",2.2); s.bricks(1210,y-150,700,150,st,60); [s.q(1210+i*41.5,y-176,24,28,st,"#5a6078") for i in range(17)]; [s.p([(1208+i*41.5,y-176),(1212+i*41.5,y-186),(1232+i*41.5,y-186),(1236+i*41.5,y-176)],"#ffffff","none") for i in range(17)]
        for x in (1240,1880): s.tower(x,y+10,92,270,st,rf,"cone",130,3,.9,"#d8b24a")
        for x,yy,w,h in ((1240,y-257,59,133),(1880,y-257,59,133),(1340,y-378,42,112),(1790,y-388,42,112)): s.p([(x,yy-h),(x-w*.62,yy-h*.3),(x-w*.3,yy-h*.42),(x-w*.08,yy-h*.24),(x+w*.2,yy-h*.44),(x+w*.6,yy-h*.3)],"#ffffff","none",o=.95)
        s.p([(1565,y-463),(1470,y-384),(1520,y-396),(1560,y-378),(1610,y-398),(1660,y-384)],"#ffffff","none"); s.d("M1200,708 Q1300,690 1420,702 T1700,700 T1920,704 V722 Q1700,730 1500,718 T1200,722Z","#ffffff",o=.95)
    with G(s):
        s.p([(-20,860),(120,826),(300,846),(470,900),(620,986),(560,1210),(-20,1210)],s.g((0,"#ffffff"),(.3,"#dfe8f6"),(1,"#a9b8d8")),s.c("#8a98bc"))
        for x,h in ((30,220),(120,260),(220,210),(320,240),(410,180),(500,150)): s.pine(x,860+max(0,x-250)*.4,h,"#5f8478",.9)
    s.a(f'<rect x="-20" y="930" width="1960" height="290" fill="{"#7f94d0" if n else "#eef3fa"}" filter="url(#b30)"/>')
    A_,B_=("#a6b8ee","#6478bc") if n else ("#ffffff","#c4d2e8")
    for l in range(5):                                   # the sea of clouds: billows, each row in front of the last
        y=905+l*66; i,g=PL.lg((0,A_,1),(.55,mix(A_,B_,.35),1),(1,mix(A_,B_,.75),1)); s.a(f'<defs>{g}</defs>'); z=62+l*15; x=-80+(l%2)*50; o=""
        while x<2000: q=z*s.r.uniform(.7,1.25); o+=f'<ellipse cx="{x:.0f}" cy="{y+s.r.uniform(-14,18):.0f}" rx="{q*1.25:.0f}" ry="{q*.72:.0f}" fill="url(#{i})"/>'; x+=q*1.25
        s.a(f'<g filter="url(#dp)"><g transform="translate(0,-7)" opacity=".55" filter="url(#b8)">{o}</g>{o}<rect x="-30" y="{y+22}" width="1980" height="320" fill="{mix(A_,B_,.45)}" filter="url(#b14)"/></g>')
    return s.out()
def fair(n):
    s=Sc(n,41,"#f8e0c8","#6a5aa8"); s.sky("#8fb4e8","#f0dcd8",720,"#0c0c2c","#3a2c78",sun=(330,260),moon=(1220,220),mr=38); s.clouds([(190,170,280),(700,120,320),(1060,240,240)],.8)
    def bulbs(P,r=3.4,c=None):
        for i,(x,y) in enumerate(P): k=c or ("#ffe08a","#ff9a8a","#a8e0ff")[i%3]; (n and s.a(f'<circle cx="{x:.0f}" cy="{y:.0f}" r="{r*2.6:.1f}" fill="{k}" opacity=".55" filter="url(#b4)"/>')); s.a(f'<circle cx="{x:.0f}" cy="{y:.0f}" r="{r}" fill="{mix(k,"#ffffff",.4) if n else mix(k,"#c8a880",.3)}"/>')
    with G(s):
        s.ridge(700,60,"#b4b6c8",.75,base=870); s.mist(720,50,.5)
        cx,cy,R=1600,470,262; s.glow(cx,cy,R*.95,"#ff9ac0",.35,60)      # the wheel
        for m in (-1,1): s.p([(cx+m*8,cy),(cx+m*20,cy),(cx+m*170,836),(cx+m*138,836)],"#c86a6a"); 
        for i in range(16): a=i*math.pi/8; s.d(f"M{cx},{cy} L{cx+math.cos(a)*R:.0f},{cy+math.sin(a)*R:.0f}",ink="#e8dce4",w=4)
        for q,w in ((R,9),(R-26,5),(R*.45,4)): s.e(cx,cy,q,q,"none","#d8c8d8",w)
        s.e(cx,cy,26,26,"#ffd067","#7a4a30",3)
        for i in range(16): a=i*math.pi/8+.2; x,y=cx+math.cos(a)*R,cy+math.sin(a)*R; c=("#d8483e","#ffd067","#4f8fd0","#6fae6a")[i%4]; s.d(f"M{x-23:.0f},{y+14:.0f} h46 q0,30 -23,30 q-23,0 -23,-30Z",c,mix(c,"#2a2438",.6)); s.d(f"M{x-26:.0f},{y+10:.0f} Q{x:.0f},{y-20:.0f} {x+26:.0f},{y+10:.0f}Z",mix(c,"#fff4e0",.5),mix(c,"#2a2438",.6)); s.d(f"M{x-19:.0f},{y+10:.0f} v8 M{x+19:.0f},{y+10:.0f} v8",ink="#4a4048",w=2)
        bulbs([(cx+math.cos(i*math.pi/32)*(R-13),cy+math.sin(i*math.pi/32)*(R-13)) for i in range(64)])
        def tent(x,y,w,h,a,b,flag=True):
            s.shadow(x,y,w*.6,12); N=10; e=y-h*.46
            for i in range(N): t0,t1=-.5+i/N,-.5+(i+1)/N; c=a if i%2==0 else b; s.p([(x+t0*w,e),(x+t1*w,e),(x+t1*w*1.02,y),(x+t0*w*1.02,y)],mix(c,"#3a3058",.1+.22*max(0,t0+.2)),"none"); s.d(f"M{x},{y-h} Q{x+t0*w*.42:.0f},{e-h*.16:.0f} {x+t0*w*1.1:.0f},{e} H{x+t1*w*1.1:.0f} Q{x+t1*w*.42:.0f},{e-h*.16:.0f} {x},{y-h}Z",mix(c,"#3a3058",.02+.26*max(0,t0+.15)),"none"); s.d(f"M{x+t0*w*1.1:.0f},{e} h{w*1.1/N:.0f} v10 q{-w*.055:.0f},22 {-w*1.1/N:.0f},0Z",c,mix(c,"#2a2438",.5),1.2)
            s.d(f"M{x},{y-h} Q{x-w*.21},{e-h*.16} {x-w*.55},{e} M{x},{y-h} Q{x+w*.21},{e-h*.16} {x+w*.55},{e} M{x-w*.5},{e} L{x-w*.51},{y} H{x+w*.51} L{x+w*.5},{e}",ink="#5a3a48",w=2.4); s.glow(x,y-h*.1,w*.16,"#ffc45a",.9,14); s.p([(x-w*.07,y),(x,y-h*.38),(x+w*.07,y)],"#4a3040"); (n and s.a(f'<path d="M{x-w*.06},{y} L{x},{y-h*.34} L{x+w*.06},{y}Z" fill="#ffd98a"/>'))
            if flag: s.d(f"M{x},{y-h+4} v-46",ink="#5a4048",w=3); s.p([(x,y-h-42),(x+44,y-h-30),(x,y-h-18)],a)
        x=-20
        for i in range(8): w=s.r.uniform(120,190); tent(x+w/2,812,w,s.r.uniform(110,170),mix(s.r.choice(["#d8887a","#8aa4d0","#d8b878","#9ab88a"]),"#e8d8d0",.35),"#f4e6dc",False); x+=w*1.02+20
        s.mist(780,40,.4); y=850; tent(520,y,560,430,"#cc3f42","#fff2dc"); tent(130,y+6,240,210,"#4a78c0","#fff2dc"); tent(900,y+4,260,230,"#e0a53d","#fff2dc"); tent(1130,y+8,170,170,"#5f9f6a","#fff2dc"); tent(1880,y+8,230,220,"#8a5ab0","#fff2dc")
        for a,b,h in ((-20,300,120),(300,740,170),(740,1080,130),(1080,1330,110),(1330,1940,140)):
            y0=y-150; s.d(f"M{a},{y0} Q{(a+b)/2},{y0+h*.6} {b},{y0}",ink="#5a4048",w=2); bulbs([(a+(b-a)*t,y0+h*.6*2*t*(1-t)+4) for t in [i/12 for i in range(1,12)]],4.4)
            s.d(f"M{b},{y+20} V{y0-10}",ink="#6a4a48",w=6)
        # boardwalk
        s.q(-20,980,1960,90,"#35506a")
        s.a(f'<rect x="-20" y="{y}" width="1960" height="150" fill="{s.g((0,"#d0a87c"),(1,"#a57a58"))}"/>'); [s.d(f"M{960+(i-22)*50},{y} L{960+(i-22)*66},{y+150}",ink="#6f4c3c",w=2,o=.7) for i in range(-6,52)]; s.q(-20,y+146,1960,20,"#8a624a","#4a3230")
        for i in range(17): x=-10+i*122; s.q(x,y+160,20,90,"#6f4e40","#3a2830")
        for x in (60,330,760,1010,1210,1905): s.lamp(x,y+96,170)
    s.water(1050,a="#8fb4c8",b="#48749a",waves=80,lit=[(330,"#fff0c0")] if not n else [(1210,"#ffca6a"),(1500,"#ff9ac0"),(1700,"#a8e0ff"),(1905,"#ffca6a")])
    return s.out()
def haunted(n):
    s=Sc(n,51,"#e8dcdc","#5a5a98"); s.sky("#8f94ae","#c2bcc8",760,"#0c0a24","#342c68",sun=None,moon=(1560,330),mr=150); s.clouds([(120,150,340),(520,220,380),(900,120,340),(1160,260,300),(1800,200,280)],.85)
    with G(s):
        s.ridge(680,90,"#a49cae",.75,base=790); s.mist(720,60,.5)
        for i in range(30): x=s.r.uniform(-10,1200); s.pine(x,760+s.r.uniform(0,20),s.r.uniform(70,130),"#77807e")
        s.mist(770,50,.5); f=s.ridge(800,40,"#7f8a6c",.2,base=1210,f=lambda x:150*max(0,min(1,(x-760)/440))**1.5)
        y=678; st,rf="#8f8698","#4a4460"        # the manor, nothing on it quite straight
        def crook(x,y,w,h,rh,lean,k=3):
            s.shadow(x,y,w*.7,9); s.p([(x-w/2,y),(x-w/2+lean,y-h),(x+w/2+lean,y-h),(x+w/2,y)],s.round(st),s.c("#3a3248"),2.2); [s.d(f"M{x-w/2+lean*t+4:.0f},{y-h*t:.0f} l{w-8:.0f},{s.r.uniform(-4,4):.0f}",ink="#5a5068",w=1.5,o=.55) for t in [i/ (h/16) for i in range(1,int(h/16))]]
            for i in range(k): t=(i+.35)/k; s.win(x+lean*t,y-h*t-6,w*.3,w*.5,True,.8,"#6a5f78")
            s.p([(x-w*.66+lean,y-h+4),(x+lean*1.5-w*.1,y-h-rh*.55),(x+lean*2.6,y-h-rh),(x+lean*1.5+w*.14,y-h-rh*.5),(x+w*.66+lean,y-h+4)],s.round(rf),s.c("#2a2438"),2.2); s.d(f"M{x+lean*2.6:.0f},{y-h-rh+4:.0f} v-30 m-9,10 h18",ink="#3a3248",w=2.6)
        crook(1390,y,100,360,150,-10,4); crook(1740,y,100,380,160,12,4); s.house(1290,y,540,230,st,rf,"hip",7,2,.7,False,True); crook(1565,y,150,330,170,6,3); crook(1240,y+14,100,300,170,-16,3); crook(1880,y+10,104,320,180,14,3)
        s.d("M1470,690 C1440,780 1330,800 1180,880 C1060,940 900,960 700,1210 H1010 C1120,1010 1260,960 1370,900 C1520,820 1600,780 1600,690Z",s.g((0,"#c4b69c"),(1,"#a89a88")),"#6a6058",1.4,.85)
        s.mist(800,36,.35)
    with G(s):
        def grave(x,y,k,t):
            c=mix("#b4b4ba","#8f94a0",s.r.random()); s.shadow(x+8*k,y,34*k,7*k); q=s.r.uniform(-7,7); s.a(f'<g transform="rotate({q:.1f} {x:.0f} {y:.0f})">')
            if t==0: s.d(f"M{x-24*k},{y} V{y-50*k} a{24*k},{24*k} 0 0 1 {48*k},0 V{y}Z",s.round(c),"#4a4858",2)
            elif t==1: s.p([(x-7*k,y),(x-7*k,y-46*k),(x-26*k,y-46*k),(x-26*k,y-60*k),(x-7*k,y-60*k),(x-7*k,y-84*k),(x+7*k,y-84*k),(x+7*k,y-60*k),(x+26*k,y-60*k),(x+26*k,y-46*k),(x+7*k,y-46*k),(x+7*k,y)],s.round(c),s.c("#4a4858"),2)
            else: s.p([(x-26*k,y),(x-22*k,y-60*k),(x,y-78*k),(x+22*k,y-60*k),(x+26*k,y)],s.round(c),s.c("#4a4858"),2)
            if t!=1: s.d(f"M{x-12*k},{y-46*k} h{24*k} M{x-12*k},{y-36*k} h{20*k}",ink="#5f5f70",w=2.4*k)
            s.a("</g>"); s.d("".join(f"M{x+j*9*k:.0f},{y+3:.0f} l{s.r.uniform(-5,5):.0f},{-s.r.uniform(8,20)*k:.0f} " for j in range(-4,5)),ink="#7f8a5c",w=2.2)
        for i,(x,y,k) in enumerate(((60,900,.9),(190,880,.8),(330,910,.95),(470,884,.8),(600,914,.9),(760,890,.8),(890,880,.7),(1000,860,.62),(110,1010,1.4),(300,1040,1.5),(520,1010,1.35),(690,1050,1.4),(1200,1040,1.4),(1880,960,1.2),(1250,930,.9))): grave(x,y,k,i%3)
        for x,y,h,m in ((240,930,360,1),(840,960,300,-1),(1170,860,300,1)): s.dead(x,y,h,m)
        s.d("M-20,1150 H1940 M-20,1090 H1940",ink="#3f3a4c",w=6)
        for i in range(66): x=-14+i*30; 
        [s.d(f"M{-14+i*30},1200 V{1070-(16 if i%8==0 else 0)}",ink="#3f3a4c",w=5 if i%8 else 11) for i in range(66)]; [s.p([(-14+i*30-7,1072),(-14+i*30,1050),(-14+i*30+7,1072)],"#3f3a4c") for i in range(66) if i%8]
    s.mist(960,26,.30); s.mist(1070,30,.32)
    if n: [s.a(f'<path d="M{x},{y} q{-12*k},{-16*k} {-26*k},{-6*k} q{6*k},{2*k} {6*k},{10*k} q{8*k},{-4*k} {12*k},{4*k} l{8*k},{2*k} l{8*k},{-2*k} q{4*k},{-8*k} {12*k},{-4*k} q0,{-8*k} {6*k},{-10*k} q{-14*k},{-10*k} {-26*k},{6*k}Z" fill="#120c22"/>') for x,y,k in ((1290,240,1.5),(1360,190,1),(1230,320,1.1),(1850,150,1.4),(1780,220,.9))]
    return s.out()
def crystal(n):
    s=Sc(n,61,"#f8ecf0","#7a7ed0"); s.sky("#8cc0ee","#e2e4f6",740,"#0c1038","#3a3c98",sun=(560,440),moon=(1868,196),mr=40); s.clouds([(150,150,280),(620,300,300),(1000,170,260)],.8)
    C=("#e8505c","#f09a48","#f4d860","#74c47c","#5fa8e8","#8f78d8"); s.a(f'<g fill="none" opacity="{.55 if not n else .42}" filter="url(#b4)">'+"".join(f'<path d="M{-60+i*15},{800} A{840-i*15},{690-i*15} 0 0 1 {1620-i*15},{800}" stroke="{c}" stroke-width="16"/>' for i,c in enumerate(C))+"</g>")
    with G(s):
        s.ridge(690,150,"#b8bcd8",.75,base=790); s.mist(720,60,.5); s.ridge(740,70,"#a3c09c",.5,base=830); s.mist(770,40,.4)
        y=800; st="#f4f0f6"; rf="#b9a4e0"           # the white palace
        s.glow(1560,560,300,"#c8c0ff",.4,60)
        for x,w,h,r in ((1340,62,360,190),(1445,72,450,230),(1680,72,460,230),(1786,62,370,190)): s.tower(x,y-60,w,h-40,mix(st,"#d0d0ec",.3),rf,"dome",r*.55,4)
        s.house(1230,y,660,200,st,"#d8cdf0","flat",12,2,.9,False,True); s.d(f"M1440,{y-200} A122,150 0 0 1 1684,{y-200}Z",s.round("#d8cdf4"),"#8a80b0",2.2); s.tower(1562,y-330,40,60,st,"#ffd067","cone",150,1)
        for x in (1232,1892): s.tower(x,y+10,84,340,st,rf,"dome",130,4)
        for i in range(11): s.q(1254+i*61,y-196,9,196,"#ffffff","#a8a0c8",1.2)
        s.q(1210,y-8,700,18,"#ffffff","#a8a0c8"); s.q(1190,y+8,740,14,"#e8e2f2","#a8a0c8")
    with G(s):
        s.ground(818,"#a9c892","#7fa684","#8fb878",170)
        s.d("M1560,822 C1500,870 1180,880 1080,930 C940,1000 760,1010 640,1210 H1240 C1260,1090 1340,1010 1480,950 C1600,900 1660,870 1660,822Z",s.g((0,"#cfeaf4"),(1,"#7fc0dc")),"#ffffff",5); [s.d(f"M{s.r.uniform(860,1230):.0f},{s.r.uniform(960,1190):.0f} q30,-7 60,0",ink="#ffffff",w=3,o=.8) for _ in range(16)]
        def gem(x,y,w,h,a,c):
            q=math.radians(a); ux,uy=math.sin(q),-math.cos(q); vx,vy=math.cos(q),math.sin(q); P=lambda u,v:(x+vx*u*w+ux*v*h,y+vy*u*w+uy*v*h); lit=mix(c,"#ffffff",.15); s.n and s.a(f'<ellipse cx="{x+ux*h*.5:.0f}" cy="{y+uy*h*.5:.0f}" rx="{w}" ry="{h*.5:.0f}" fill="{lit}" opacity=".28" filter="url(#b14)"/>'); ink=s.c(mix(c,"#3a3070",.5))
            s.p([P(-.5,0),P(-.5,.72),P(-.12,1),P(-.1,0)],mix(c,"#ffffff",.55),"none"); s.p([P(-.1,0),P(-.12,1),P(.22,.74),P(.24,0)],c,"none"); s.p([P(.24,0),P(.22,.74),P(-.12,1),P(.5,.66),P(.5,0)],mix(c,"#4a3a90",.34),"none"); s.p([P(-.5,0),P(-.5,.72),P(-.12,1),P(.5,.66),P(.5,0)],"none",ink,2); s.n and s.a('<path d="M'+' L'.join('%.0f,%.0f'%P(*q_) for q_ in ((-.5,0),(-.5,.72),(-.12,1),(.5,.66),(.5,0)))+f'Z" fill="{lit}" opacity=".42"/>'); s.d("M%.0f,%.0f L%.0f,%.0f"%(*P(-.4,.12),*P(-.4,.62)),ink="#ffffff",w=3,o=.8)
        def cluster(x,y,k,c):
            s.shadow(x,y,110*k,14*k); s.glow(x,y-70*k,110*k,c,.6,30)
            for a,w,h in [(a+s.r.uniform(-7,7),w,h*s.r.uniform(.7,1.25)) for a,w,h in ((-34,34,110),(30,36,120),(-16,44,170),(14,46,190),(-52,24,70),(50,26,74),(0,50,150))]: gem(x+a*1.0*k,y+4,w*k,h*k,a,mix(c,s.r.choice(["#ffffff","#8f78d8","#5fa8e8"]),s.r.uniform(0,.25)))
        for x,y,k,c in ((150,900,1.0,"#e88ab4"),(420,880,.7,"#74c4e8"),(640,900,.85,"#a88ae8"),(940,866,.55,"#f0c060"),(1190,900,.8,"#74c4e8"),(1880,930,1.0,"#a88ae8"),(60,1120,1.7,"#74c4e8"),(430,1150,1.4,"#8fd49a"),(1290,1130,1.4,"#e88ab4")): cluster(x,y,k,c)
        for x,z in ((290,40),(800,34),(1080,30)): s.tree(x,880,z,"#8fb878")
    if n: s.a("".join(f'<circle cx="{s.rl.uniform(1090,1910):.0f}" cy="{s.rl.uniform(500,1150):.0f}" r="{s.rl.uniform(1.5,3.4):.1f}" fill="#fff" opacity="{s.rl.uniform(.4,1):.2f}"/>' for _ in range(70)))
    return s.out()
ALL10=[("03_academy",academy,"jaden"),("04_old_town",town,"yugi"),("05_river_temple",temple,"ishizu"),("06_castle_island",castle,"pegasus"),("07_swamp_forest",swamp,"weevil"),("08_volcano_valley",volcano,"axel"),("09_peaks",peaks,"chazz"),("10_night_fair",fair,"mai"),("11_haunted_hill",haunted,"bakura"),("12_crystal_valley",crystal,"jesse")]
