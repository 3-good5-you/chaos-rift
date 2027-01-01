"""python medals.py : the ROCK PAPER SCISSORS screen's pictures into Godot/assets/rps (about 15 s), then --import of the Godot project.
gold_<sign>.webp / silver_<sign>.webp   your medals and the rival's (the hands: the pngs here, from tools/rpsforge.py)
silver_seal.webp, gold_1.webp, silver_2.webp   the closed one, first and second        glow.webp   the light round the picked one
day.webp / night.webp   the two skies, no stars (DuelField.Call.cs adds them): the plain blue sky of RiftMenu.Sky.cs
Every medal is 560 x 560 with a radius of 245. Approved mockups: samples_shots/rps/round2 (src/round2.py)."""
import os,sys
from concurrent.futures import ThreadPoolExecutor
import numpy as np
from PIL import Image
HERE=os.path.dirname(os.path.abspath(__file__)); sys.path.insert(0,HERE+"/../regular_map"); os.chdir(HERE+"/../regular_map")
from bake import shot
from sky import clouds,sm
OUT=HERE+"/../../Godot/assets/rps"; N,C,R=560,280,245
def medal(gold,inside):
    a,b,c=("url(#gd)","#5a3a08","#fff3cf") if gold else ("#c9d2ea","#3a4468","#141a3c")
    o='<linearGradient id="gd" x1="0" y1="0" x2="1" y2="1"><stop offset="0" stop-color="#ffe9a8"/><stop offset=".5" stop-color="#e0a53d"/><stop offset="1" stop-color="#a86f1a"/></linearGradient>'
    o+=f'<circle cx="{C+2}" cy="{C+10}" r="{R-4}" fill="#04081c" opacity=".55" filter="url(#b8)"/><circle cx="{C}" cy="{C}" r="{R}" fill="{a}" stroke="{b}" stroke-width="3"/><circle cx="{C}" cy="{C}" r="{R*.84}" fill="{c}" stroke="{b}" stroke-width="3"/>'
    if inside!="seal": o+="".join(f'<path d="M0,{-R*.965} l{R*.035},{R*.05} l{-R*.035},{R*.05} l{-R*.035},{-R*.05}Z" fill="{b}" transform="translate({C},{C}) rotate({q*15})"/>' for q in range(24))
    else: o+=f'<path d="M{C-R*.5},{C} Q{C},{C-R*.52} {C+R*.5},{C} Q{C},{C+R*.4} {C-R*.5},{C}Z" fill="none" stroke="{a}" stroke-width="{R*.07}"/><circle cx="{C}" cy="{C-R*.02}" r="{R*.17}" fill="{a}"/>'
    if inside in "12": o+=f'<text x="{C}" y="{C+R*.36}" text-anchor="middle" font-size="{R*1.05}" fill="{"#17151c" if gold else "#e9eeff"}">{inside}</text>'
    n=("gold_" if gold else "silver_")+inside; im=shot("rps_"+n,N,N,o).convert("RGBA")
    if inside in ("rock","paper","scissors"):
        h=Image.open(f"{HERE}/{inside}_{'ink' if gold else 'chrome'}.png").convert("RGBA"); x0,y0,x1,y1=h.getchannel("A").point(lambda v:255*(v>40)).getbbox(); h=h.crop((x0,y0,x1,y1)); z=R*1.30/max(h.width,h.height,400)
        h=h.resize((round(h.width*z),round(h.height*z)),Image.LANCZOS); im.alpha_composite(h,(C-h.width//2,C-h.height//2))
    im.save(f"{OUT}/{n}.webp",quality=92,method=6)
def glow():
    y,x=np.mgrid[0:256,0:256]; d=np.hypot(x-127.5,y-127.5)/128; a=np.where(d<.72,1,np.clip(1-(d-.72)/.27,0,1)**2)*255       # the medal covers .72 of it
    Image.fromarray(np.dstack([np.full_like(a,255),np.full_like(a,194),np.full_like(a,61),a]).astype("uint8")).save(OUT+"/glow.webp",lossless=True)
def sky(n):
    w,h=1920,1200; Y,X=np.mgrid[0:h,0:w]; hx=lambda *c:np.array(c,float)
    st,lit,sh,arg=((0,.45,1),hx(1,.996,.98),hx(.69,.792,.886),(21,.46,.64,.90,0)) if not n else ((0,.4,.78,1),hx(.486,.455,.745),hx(.078,.078,.22),(33,.46,.70,.72,.45))
    col=((.373,.651,.863),(.663,.827,.933),(.965,.937,.878)) if not n else ((.043,.051,.157),(.09,.11,.29),(.165,.155,.37),(.227,.173,.4))
    c=np.stack([np.interp(Y/h,st,[k[i] for k in col]) for i in range(3)],-1)
    gy,gr,gc,ga=(690,760,hx(1,.996,.965),.75) if not n else (750,690,hx(.424,.439,.808),.42)                                   # the light stands on the middle line here
    d=np.hypot(X-w/2,(Y-gy)*1.15)/gr; c+=(gc-c)*(np.exp(-d*d*2.2)*ga)[...,None]; m,l=clouds(*arg); c+=(sh+(lit-sh)*l[...,None]-c)*m[...,None]
    Image.fromarray((np.clip(c,0,1)*255+.5).astype("uint8")).resize((1152,720),Image.LANCZOS).save(f"{OUT}/{'night' if n else 'day'}.webp",quality=93,method=6)
if __name__=="__main__":
    glow(); J=[(medal,(g,i)) for g in (True,False) for i in ("rock","paper","scissors")]+[(medal,(False,"seal")),(medal,(True,"1")),(medal,(False,"2")),(sky,(0,)),(sky,(1,))]
    with ThreadPoolExecutor(4) as ex: list(ex.map(lambda j:j[0](*j[1]),J))
