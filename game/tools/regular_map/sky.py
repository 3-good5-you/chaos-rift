"""python sky.py : the main menu's sky (user's pick 2026-12-27), about 40 s, then --import of the Godot project.
Godot/assets/regular/sky.webp       only the clouds, no colour (the menu's shader mixes the sky, RiftMenu.Sky.cs): red = how much cloud, green = how lit it is.
                                    One picture 1488 x 750: on the left the day's part (x 0 - 0.64 of the screen), on the right the night's (x 0.40 - 1)
Godot/assets/regular/sky_cup.webp   the gold cup by RECORDS while a prize waits, 160 x 140, shown at half size
Godot/ui/rift/SkyHues.cs            the strongest colour of every card's picture, one letter per card: run this again when cards are added
Approved mockups: samples_shots/main_menu/final (src/final5.py; round3m.py hue(), round2m.py sky_())."""
import os,sys,glob
from concurrent.futures import ThreadPoolExecutor
import numpy as np
from PIL import Image
HERE=os.path.dirname(os.path.abspath(__file__)); GODOT=HERE+"/../../Godot"; OUT=GODOT+"/assets/regular"
def fbm(w,h,seed,sx,sy,octaves,gain):
    r=np.random.default_rng(seed); o=np.zeros((h,w)); a=1; t=0
    for i in range(octaves): g=Image.fromarray(r.random((max(2,sy*2**i+2),max(2,sx*2**i+2))).astype("float32")); o+=a*np.asarray(g.resize((w,h),Image.BICUBIC)); t+=a; a*=gain
    return o/t
def sm(x,a,b): t=np.clip((x-a)/(b-a),0,1); return t*t*(3-2*t)
def clouds(seed,lo,hi,amt,low):
    w,h,p=1920,1200,200; W,H=w+2*p,h+2*p; n=fbm(W,H,seed,4,5,7,.52); dx,dy=fbm(W,H,seed+1,4,3,3,.55),fbm(W,H,seed+2,4,3,3,.55); Y,X=np.mgrid[0:H,0:W]
    f=n[np.clip(Y+(dy-.5)*240,0,H-1).astype(int),np.clip(X+(dx-.5)*240,0,W-1).astype(int)]; m=sm(f[p:-p,p:-p],lo,hi)*amt
    if low: m=m*sm(np.mgrid[0:h,0:w][0]/h,low-.25,low+.35)
    return m,np.clip((np.roll(f,(16,10),(0,1))-f)[p:-p,p:-p]*5+.6,0,1)
def sky():
    small=lambda a,x0,x1:np.asarray(Image.fromarray(a[:,int(x0*1920):int(x1*1920)].astype("float32")).resize((round((x1-x0)*1200),750),Image.LANCZOS))
    with ThreadPoolExecutor(2) as ex: (dm,dl),(nm,nl)=ex.map(lambda a:clouds(*a),((21,.46,.64,.90,0),(33,.46,.70,.72,.45)))
    m,l=[np.hstack([small(a,0,.64),small(b,.40,1)]) for a,b in ((dm,nm),(dl,nl))]; im=np.stack([m,l,np.zeros_like(m)],-1); Image.fromarray((np.clip(im,0,1)*255+.5).astype("uint8")).save(OUT+"/sky.webp",lossless=True,quality=100,method=6); print("sky.webp",im.shape,os.path.getsize(OUT+"/sky.webp")//1024,"KB")
def cup_():
    from bake import shot; from stage import V; from champions import cup
    s=V(2); cup(s,80,126,116,1); shot("sky_cup",160,140,s.out()).save(OUT+"/sky_cup.webp",quality=95); print("sky_cup.webp")
def hue(f):
    a=Image.open(f).convert("RGB"); a=a.resize((813,1185)) if a.size!=(813,1185) else a; v=np.asarray(a.crop((98,218,715,835)).resize((48,48),Image.BOX).convert("HSV"),float)/255
    w=(v[...,1]**1.6*v[...,2]).ravel(); H=np.histogram(v[...,0].ravel(),24,(0,1),weights=w)[0]; H=H+.5*np.roll(H,1)+.5*np.roll(H,-1); return int(H.argmax())
def hues():
    F={int(os.path.basename(f)[:-4]):f for f in glob.glob(GODOT+"/cards/hd/*.jpg") if os.path.basename(f)[:-4].isdigit()}
    with ThreadPoolExecutor(8) as ex: got=dict(zip(F,ex.map(hue,F.values())))
    s="".join(chr(97+got[i]) if i in got else "." for i in range(max(got)+1)); rows="\n        + ".join(f'"{s[i:i+200]}"' for i in range(0,len(s),200))
    open(GODOT+"/ui/rift/SkyHues.cs","w",encoding="utf-8",newline="\n").write(f"""namespace PoC.Game.UI;

/// The strongest colour of every card's picture, for the main menu's sky: the letter at a card's index is one of 24 hues (a = red, b = orange ...),
/// a dot = no picture. Written by tools/regular_map/sky.py, not by hand.
static class SkyHues
{{
    public static float Of(int idx) => idx >= 0 && idx < All.Length && All[idx] != '.' ? (All[idx] - 'a' + 0.5f) / 24 : 0.58f;

    const string All =
        {rows};
}}
"""); print("SkyHues.cs",len(got),"cards, last",len(s)-1)
if __name__=="__main__": [dict(sky=sky,cup=cup_,hues=hues)[k]() for k in sys.argv[1:] or ("sky","cup","hues")]
