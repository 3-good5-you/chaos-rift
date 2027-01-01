"""The six booster packs of the PACK DUEL: full art over the whole wrapper (own drawings, the observatory's sky), real crimped ends.
Everything in a 360 x 600 box. Painted by bake.py; the tear is the game's (RiftMenu.Observatory.cs, PackCode)."""
import sys,os; sys.path.insert(0,os.path.join(os.path.dirname(os.path.abspath(__file__)),"../regular_map"))
from kit import *
lin=lambda i,*st,d=0:f'<linearGradient id="{i}" x1="0" y1="0" x2="{d}" y2="1">'+"".join(f'<stop offset="{a}" stop-color="{c}" stop-opacity="{o[0] if o else 1}"/>' for a,c,*o in st)+"</linearGradient>"
NAME=U+"/Godot/assets/title/rift/R0_name.png"
def st(r,n,y1=600,c="#fff"): return "".join(f'<circle cx="{r.uniform(0,360):.0f}" cy="{r.uniform(20,y1):.0f}" r="{r.choice([.8,1,1.3,2]):.1f}" fill="{c}" opacity="{r.uniform(.35,1):.2f}"/>' for _ in range(n))
def spark(x,y,q,c="#fff6d8"): return f'<path d="M{x},{y-q} Q{x},{y} {x+q},{y} Q{x},{y} {x},{y+q} Q{x},{y} {x-q},{y} Q{x},{y} {x},{y-q}Z" fill="{c}"/>'
def sky(i,*s): return lin(f"ps{i}",*s)+f'<rect width="360" height="600" fill="url(#ps{i})"/>'
def hills(r,y,a,c,o=1):
    P=[(x,y-a*(.5+.5*math.sin(x/47+y)+.35*math.sin(x/17+a))) for x in range(-10,380,10)]; return f'<path d="M-10,610 '+" ".join(f"L{x},{b:.0f}" for x,b in P)+f' L380,610Z" fill="{c}" opacity="{o}"/>'
def moon():
    r=random.Random(1); s=sky(0,(0,"#170a3a"),(.55,"#5b2f9c"),(1,"#d08ad8"))+st(r,90,420)
    s+='<circle cx="180" cy="215" r="150" fill="#d9b8ff" opacity=".35" filter="url(#b30)"/><path d="M236,92 A132,132 0 1 0 292,292 A108,108 0 1 1 236,92Z" fill="#fff3d2"/><path d="M236,92 A132,132 0 1 0 292,292 A122,122 0 1 1 236,92Z" fill="#e7bd86" opacity=".55"/>'+spark(232,196,30)+spark(272,150,13)+spark(202,246,10)
    for y,o in ((410,.35),(445,.55),(490,.8)): s+=f'<path d="M-20,{y+60} q30,-60 80,-44 q30,-46 84,-20 q44,-34 84,4 q56,-26 90,12 q40,-14 70,30 V620 H-20Z" fill="{mix("#f0c4f0","#6a3aa8",(y-400)/110)}" opacity="{o}"/>'
    return s
def comet():
    r=random.Random(2); s=sky(1,(0,"#1c0610"),(.5,"#8c1f2c"),(1,"#ff9a5c"))+st(r,70,380)
    for w,o,c in ((92,.30,"#ff7a4a"),(56,.5,"#ffb878"),(24,.95,"#fff2cc")): s+=f'<path d="M{118-w*.35:.0f},{318-w*.30:.0f} L392,-28 L{118+w*.38:.0f},{318+w*.34:.0f} A{w*.52:.0f},{w*.52:.0f} 0 0 1 {118-w*.35:.0f},{318-w*.30:.0f}Z" fill="{c}" opacity="{o}" {"filter=\'url(#b8)\'" if w>30 else ""}/>'
    s+='<circle cx="116" cy="320" r="46" fill="#ffd9a0" filter="url(#b14)"/><circle cx="116" cy="320" r="21" fill="#fffbe8"/>'+spark(116,320,74,"#fff6da")+spark(60,150,12)+spark(300,300,14)
    return s+hills(r,470,50,"#7c2232",.75)+hills(r,520,70,"#4a1024")+hills(r,585,54,"#24060f")
def planet():
    r=random.Random(3); s=sky(2,(0,"#04102e"),(.6,"#124a96"),(1,"#3fc0e0"))+st(r,120)
    s+='<circle cx="172" cy="286" r="150" fill="#6fd0ff" opacity=".4" filter="url(#b30)"/><g transform="rotate(-22 172 286)">'
    ring=lambda half:"".join(f'<path d="M{172-a},286 A{a},{b} 0 0 {half} {172+a},286" fill="none" stroke="{c}" stroke-width="{w}" opacity="{o}"/>' for a,b,c,w,o in ((214,48,"#ffe6b4",13,.95),(190,41,"#d59a5a",9,.95),(170,35,"#fff3d8",5,.8)))
    s+=ring(1)+'<radialGradient id="pl" cx=".34" cy=".28" r=".85"><stop offset="0" stop-color="#e8fbff"/><stop offset=".4" stop-color="#5ab4ec"/><stop offset="1" stop-color="#0c2a6c"/></radialGradient><clipPath id="pc"><circle cx="172" cy="286" r="118"/></clipPath><circle cx="172" cy="286" r="118" fill="url(#pl)"/><g clip-path="url(#pc)">'
    s+="".join(f'<path d="M40,{y} q66,{d} 132,0 t140,0 v{w} q-70,{-d} -140,0 t-132,0Z" fill="{c}" opacity=".34"/>' for y,d,w,c in ((206,12,14,"#fff"),(246,-10,22,"#0c3a86"),(300,12,12,"#fff"),(338,-10,24,"#0c3a86")))+"</g>"+ring(0)+"</g>"
    return s+'<circle cx="292" cy="120" r="19" fill="#f2e6cc"/><path d="M292,101 a19,19 0 0 1 0,38 a26,26 0 0 0 0,-38Z" fill="#8a7a78"/>'+spark(70,110,18)+spark(300,430,20)+spark(60,452,11)
def aurora():
    r=random.Random(4); s=sky(3,(0,"#04141f"),(.55,"#0c4a50"),(1,"#5fd0a0"))+st(r,100,400)
    s+="".join(f'<linearGradient id="au{k}" x1="0" y1="1" x2="0" y2="0"><stop offset="0" stop-color="{c}" stop-opacity="0"/><stop offset=".10" stop-color="{c}" stop-opacity=".95"/><stop offset=".45" stop-color="{d}" stop-opacity=".45"/><stop offset="1" stop-color="{d}" stop-opacity="0"/></linearGradient>' for k,(c,d) in enumerate((("#5affc8","#38c8ff"),("#a8ffd8","#b088ff"))))
    for k,(y0,a,hh) in enumerate(((250,34,190),(372,40,270))):          # curtains of light: thin rays standing on a winding line
        s+=f'<g filter="url(#b2)">'+"".join(f'<rect x="{x}" y="{y0+a*math.sin(x/52+k*2)+x*(.16 if k else -.2)-q:.0f}" width="6.5" height="{q:.0f}" fill="url(#au{k})" opacity="{r.uniform(.62,1):.2f}"/>' for x in range(-6,366,5) for q in (hh*(.72+.28*math.sin(x/19+k)+r.uniform(-.07,.07)),))+"</g>"
    s+=spark(92,92,15)+spark(286,70,20)+hills(r,455,54,"#1c6a64",.8)+hills(r,500,44,"#0d4048")
    for x,h in ((18,150),(58,104),(98,128),(262,118),(302,160),(344,122),(218,84),(140,78)): s+="".join(f'<path d="M{x-h*(.27-.05*i):.0f},{570-h*.2*i:.0f} H{x+h*(.27-.05*i):.0f} L{x},{570-h*(.2*i+.42):.0f}Z" fill="#06222a"/>' for i in range(4))
    return s+'<rect y="560" width="360" height="40" fill="#06222a"/>'
def eclipse():
    r=random.Random(5); s=sky(4,(0,"#120616"),(.6,"#8a3410"),(1,"#ffb04a"))+st(r,70,420)
    s+='<circle cx="180" cy="250" r="176" fill="#ff8a2a" opacity=".55" filter="url(#b30)"/>'+"".join(f'<path d="M180,250 L{180+math.cos(a-.05)*q:.0f},{250+math.sin(a-.05)*q:.0f} L{180+math.cos(a+.05)*q:.0f},{250+math.sin(a+.05)*q:.0f}Z" fill="#ffdc90" opacity=".32" filter="url(#b4)"/>' for i in range(24) for a,q in ((i*math.pi/12,(300 if i%2 else 210)),))
    s+='<circle cx="180" cy="250" r="118" fill="#fff0c0" filter="url(#b8)"/><circle cx="180" cy="250" r="106" fill="#140810"/><path d="M96,185 A106,106 0 0 1 245,166 A112,112 0 0 0 96,185Z" fill="#fffbe6"/>'+spark(250,168,62,"#fffdf0")
    return s+hills(r,480,44,"#8a3a18",.7)+hills(r,530,54,"#4a1a14")+hills(r,590,40,"#1e0a10")
def sun():
    r=random.Random(6); s=sky(5,(0,"#fff0b0"),(.5,"#f0b030"),(1,"#a85c10"))+"".join(f'<path d="M180,252 L{180+math.cos(a-.065)*620:.0f},{252+math.sin(a-.065)*620:.0f} L{180+math.cos(a+.065)*620:.0f},{252+math.sin(a+.065)*620:.0f}Z" fill="#fff8d0" opacity=".42"/>' for a in [i*math.pi/12 for i in range(24)])
    for i in range(16):
        a=i*math.pi/8; q=172 if i%2==0 else 142; f=lambda d,g:f"{180+math.cos(a+d)*g:.1f},{252+math.sin(a+d)*g:.1f}"
        s+=(f'<path d="M{f(-.17,92)} L{f(0,q)} L{f(.17,92)}Z" fill="#fff3c0" stroke="#9a5a10" stroke-width="2.4" stroke-linejoin="round"/>' if i%2==0 else f'<path d="M{f(-.15,92)} Q{f(-.16,122)} {f(.06,q)} Q{f(.16,118)} {f(.15,92)}Z" fill="#e8892a" stroke="#8a4a10" stroke-width="2.2" stroke-linejoin="round"/>')
    s+='<radialGradient id="su"><stop offset="0" stop-color="#fffdf0"/><stop offset=".6" stop-color="#ffe28a"/><stop offset="1" stop-color="#e8a52c"/></radialGradient><circle cx="180" cy="252" r="94" fill="url(#su)" stroke="#9a5a10" stroke-width="3"/><circle cx="180" cy="252" r="80" fill="none" stroke="#b87a1c" stroke-width="1.6"/>'+spark(180,252,66,"#fffef6")
    return s+"".join(spark(*p) for p in ((58,86,16),(304,86,16),(48,420,12),(312,420,12)))
ART=[moon,comet,planet,aurora,eclipse,sun]; FOILC=["#b79be0","#e08a80","#86c0f0","#86d8bc","#f0b078","#ffe08a"]; TY=62
def packdefs():
    zz=lambda y,d:"".join(f" L{(k+.5)*10:.0f},{y+d} L{(k+1)*10:.0f},{y}" for k in range(36)); r=random.Random(8)
    P=[(x,TY+7*math.sin(x/360*math.pi)+r.uniform(-1.6,1.6)+(1.8 if k%3==0 else 0)) for k,x in enumerate(range(0,361,12))]; tear=" ".join(f"L{x},{y:.1f}" for x,y in P)
    rev=" ".join(f"L{x},{y:.1f}" for x,y in P[::-1])
    foot=f"L357,300 L360,600"+"".join(f" L{360-(k+.5)*10:.0f},606 L{360-(k+1)*10:.0f},600" for k in range(36))+" L3,300Z"
    global SHUT,TORN,TEAR,STRIP; SHUT="M0,0"+zz(0,-6)+" "+foot; TEAR="M"+tear[1:]; TORN=TEAR+" "+foot; STRIP="M0,0"+zz(0,-6)+" "+rev+"Z"
    return f'<clipPath id="pkS"><path d="{SHUT}"/></clipPath><clipPath id="pkT"><path d="{TORN}"/></clipPath><clipPath id="pkR"><path d="{STRIP}"/></clipPath>'+lin("pkv",(0,"#fff",.0),(1,"#fff",.0))+f'''<linearGradient id="pkp" x1="0" x2="1" y1="0" y2="0"><stop offset="0" stop-color="#0a0614" stop-opacity=".62"/><stop offset=".045" stop-color="#fff" stop-opacity=".45"/><stop offset=".11" stop-color="#fff" stop-opacity="0"/><stop offset=".80" stop-color="#0a0614" stop-opacity="0"/><stop offset=".90" stop-color="#fff" stop-opacity=".30"/><stop offset=".95" stop-color="#0a0614" stop-opacity=".22"/><stop offset="1" stop-color="#0a0614" stop-opacity=".7"/></linearGradient>
<linearGradient id="pkh" x1="0" y1="0" x2="1" y2="1"><stop offset="0" stop-color="#ff9ad0" stop-opacity=".0"/><stop offset=".30" stop-color="#ffd0f0" stop-opacity=".22"/><stop offset=".42" stop-color="#d8f4ff" stop-opacity=".34"/><stop offset=".50" stop-color="#fffbd0" stop-opacity=".16"/><stop offset=".62" stop-color="#fff" stop-opacity="0"/><stop offset=".86" stop-color="#c8e8ff" stop-opacity=".20"/><stop offset="1" stop-color="#fff" stop-opacity="0"/></linearGradient>
<linearGradient id="pkin" x1="0" x2="1" y1="0" y2="0"><stop offset="0" stop-color="#6e7286"/><stop offset=".3" stop-color="#c8ccda"/><stop offset=".55" stop-color="#8c90a4"/><stop offset=".8" stop-color="#d8dce8"/><stop offset="1" stop-color="#5c6074"/></linearGradient>'''
D2=packdefs()
def crimp(y,c):
    s=f'<rect x="-4" y="{y}" width="368" height="42" fill="{c}"/>'+"".join(f'<path d="M{x},{y} v42" stroke="{"#fff" if k%2 else "#2a2036"}" stroke-width="3" opacity="{.5 if k%2 else .26}"/>' for k,x in enumerate(range(2,362,5)))
    return s+f'<path d="M0,{y+(42 if y<300 else 0)} h360" stroke="#1a1026" stroke-width="2" opacity=".5"/><path d="M0,{y+(45 if y<300 else -3)} h360" stroke="#fff" stroke-width="2" opacity=".6"/>'
def face(k):
    g=f'<rect x="17" y="60" width="326" height="482" rx="12" fill="none" stroke="#3a2408" stroke-width="5" opacity=".45"/><rect x="17" y="60" width="326" height="482" rx="12" fill="none" stroke="#ffe2a0" stroke-width="2.4"/>'
    logo=f'<ellipse cx="180" cy="492" rx="150" ry="34" fill="#0c0618" opacity=".55" filter="url(#b14)"/><image href="{NAME}" x="42" y="456" width="276" height="67"/>'
    creases="".join(f'<path d="M{x},{y} l{dx},{d}" stroke="{c}" stroke-width="{w}" opacity=".32" stroke-linecap="round"/>' for x,dx in ((40,8),(86,3),(150,-3),(214,4),(268,-5),(322,-9)) for y,d,c,w in ((46,34,"#fff",3),(49,30,"#120a20",2),(554,-30,"#fff",3)))
    return ART[k]()+g+logo+crimp(0,FOILC[k])+crimp(558,FOILC[k])+creases+'<rect width="360" height="600" fill="url(#pkp)"/><rect width="360" height="600" fill="url(#pkh)"/>'
