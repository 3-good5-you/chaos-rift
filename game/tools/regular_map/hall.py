"""python hall.py : LIMITED DUEL's exam hall (user's pick 2026-12-26) into Godot/assets/regular, about 5 s, then --import.
hall_day.jpg    the left 3/4 of the room by day      hall_night.jpg   its right half at night, books and the green lamp left on the desk
hall_board.webp the empty blackboard, a nine-patch (margins 40, 40, 300, 48: the chalk and the sponge keep their shape)
The room is 1920 x 1400 with the desk's edge at y 844, taller than any screen: RiftMenu.Hall.cs slides it to where a screen wants the desk."""
from concurrent.futures import ThreadPoolExecutor
from bake import *
from pen import Sc
import ten
ten_pt=PL.DEFS.replace("0.46 0 0 0 -.20","0.24 0 0 0 -.105").replace("0.34 0 0 0 -.155","0.18 0 0 0 -.08"); PL.DEFS=ten_pt   # calmer brush marks: these walls are large
Wd,Ht,D=1920,1400,844
def grain(s,y0,y1,n,cs):
    for _ in range(n): s.d(f"M{s.r.uniform(-60,Wd):.0f},{s.r.uniform(y0,y1):.1f} q{s.r.uniform(40,120):.0f},{s.r.uniform(-3,3):.1f} {s.r.uniform(120,420):.0f},0",ink=s.r.choice(cs),w=1.6,o=.25)
def room(n):
    s=Sc(n,41,"#f0e4cc"); wx,wy,wh=(1390,1580,1770),170,276
    with ten.G(s):
        s.q(-20,-20,Wd+40,D+40,s.g((0,"#f4e8cc"),(1,"#dcc7a0"))); s.q(-20,-20,Wd+40,146,s.g((0,"#7d5236"),(1,"#9c6a44")),"#54301f",2.4)
        for j,x in enumerate(wx):
            s.q(x-83,wy,166,wh,"#a8764c","#54301f",3,6); s.a(f'<rect x="{x-70}" y="{wy+14}" width="140" height="{wh-28}" fill="{s.g((0,"#0a1238" if n else "#8fbbe6"),(1,"#3450a8" if n else "#e6f2f2"),raw=True)}"/>')
            if n: s.a("".join(f'<circle cx="{x+s.rl.uniform(-61,61):.0f}" cy="{s.rl.uniform(wy+20,wy+wh-20):.0f}" r="{s.rl.uniform(.8,2):.1f}" fill="#fff" opacity=".8"/>' for _ in range(14)))
            if n and j==2: s.a(f'<circle cx="{x+34}" cy="{wy+74}" r="27" fill="#f6f2dc"/><circle cx="{x+25}" cy="{wy+67}" r="5" fill="#dfdac0"/>')
            s.d(f"M{x},{wy+12} V{wy+wh-12} M{x-76},{wy+wh/2} H{x+76}",ink="#a8764c",w=8)
        s.q(-20,D-104,Wd+40,110,s.g((0,"#a8754c"),(1,"#80523a")),"#54301f",2.4)
        for x in range(10,Wd,120): s.q(x,D-84,96,90,"none","#6a412c",2,3)
        s.q(-20,D,Wd+40,Ht-D+40,s.g((0,"#d6a06c"),(.15,"#c48c58"),(1,"#94603c"))); grain(s,D+24,Ht-5,130,["#6a4028","#e8bc88"]); s.q(-20,D-6,Wd+40,15,"#f0c894","#54301f",2)
        if n:
            y=D+58
            for i,(c,w) in enumerate((("#8a3f4a",132),("#3f6f8a",118),("#c89a48",124))): s.q(1352-w/2+(i%2)*8,y-(i+1)*25,w,25,c,"#241c38",2,3); s.q(1360-w/2+(i%2)*8,y-(i+1)*25+7,w*.9,4,"#f6ead0","none",o=.7)
            lx=1836; s.e(lx,y,44,11,"#d8ac50","#3a2610",2); s.q(lx-4,y-150,8,150,"#d8ac50","#3a2610",1.6)
    if n:
        s.a(f'<path d="M{lx-62},{y-136} L{lx-150},{y+20} H{lx+110} L{lx+62},{y-136}Z" fill="#ffe9a8" opacity=".30" filter="url(#b14)"/><path d="M{lx-66},{y-134} Q{lx-56},{y-186} {lx},{y-186} Q{lx+56},{y-186} {lx+66},{y-134}Z" fill="#3fae7a" stroke="#0e3a2c" stroke-width="2.5"/><path d="M{lx-62},{y-137} H{lx+62}" stroke="#fff3c0" stroke-width="5"/>')
        s.a(f'<ellipse cx="1580" cy="{D-30}" rx="330" ry="250" fill="#ffc45a" opacity=".30" filter="url(#b60)"/>')
    else: s.a(f'<path d="M560,0 L860,0 L520,{Ht} L60,{Ht}Z" fill="#fff6d0" opacity=".13" filter="url(#b30)"/>')
    return s.out()
def scene_(n): im=shot(f"hall{int(n)}",Wd,Ht,room(n)); jpg(im.crop((960,0,Wd,Ht) if n else (0,0,1440,Ht)),"hall_"+("night" if n else "day"))
def board():
    s=Sc(False,44,"#fff"); w,h=900,440
    with ten.G(s):
        s.q(6,6,w-12,h-16,s.g((0,"#b98654"),(1,"#8a5a38")),"#4a2c1c",3,6); s.q(28,28,w-56,h-62,s.g((0,"#33644f"),(1,"#274d40")),"#1c3830",2)
        s.q(20,h-26,w-40,17,"#c89464","#4a2c1c",2,3)
        for x,c in ((636,"#ffffff"),(680,"#ffe08a"),(724,"#ffb0a8")): s.q(x,h-33,30,8,c,"#8a8278",1,3)
        s.q(780,h-44,86,19,"#4a5a70","#2a2438",1.6,4)
    shot("hallboard",w,h,s.out()).save(OUT+"/hall_board.webp",quality=92)
if __name__=="__main__":
    with ThreadPoolExecutor(3) as ex: [f.result() for f in (ex.submit(scene_,False),ex.submit(scene_,True),ex.submit(board))]
