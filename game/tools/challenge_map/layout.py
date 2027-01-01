"""The Challenges map's trail, laid by hand: stop -> (x 0..1, row up, stops it opens from). Writes Godot/ui/ChallengeMap.Layout.cs."""
import os, math
ROW, WIDE, BELOW, ABOVE = 190, 960, 420, 560      # map units; the map is WIDE across, the game scales it to the light side
STOPS = {
 # Joey: woods
 1:(.50,0,[]), 2:(.28,.9,[1]), 3:(.46,1.9,[2]), 4:(.73,2.5,[3]), 5:(.82,3.7,[4]), 6:(.30,3.3,[3]), 7:(.55,4.6,[5,6]), 8:(.30,5.4,[7]), 9:(.15,6.5,[8]), 10:(.40,7.3,[9]), 11:(.67,7.9,[10]),
 # Mai: cliffs
 12:(.84,9.0,[11]), 13:(.62,9.9,[12]), 14:(.35,9.8,[13]), 15:(.14,10.9,[14]), 16:(.43,11.4,[14]), 17:(.22,12.4,[15]), 18:(.74,11.3,[13]), 19:(.86,12.6,[18]), 20:(.46,13.2,[16,17]), 21:(.68,14.1,[19,20]), 22:(.38,14.7,[21]), 23:(.18,15.8,[22]),
 # Bakura: graveyard
 24:(.42,16.6,[23]), 25:(.70,16.8,[24]), 26:(.86,17.9,[25]), 27:(.61,18.7,[26]), 28:(.34,18.3,[27]), 29:(.14,19.3,[28]), 30:(.33,20.3,[29]), 31:(.61,20.1,[30]), 32:(.84,21.0,[31]), 33:(.46,21.6,[30]), 34:(.72,22.3,[32,33]), 35:(.48,23.1,[34]),
 # Marik: desert
 36:(.24,23.8,[35]), 37:(.13,25.1,[36]), 38:(.42,25.0,[36]), 39:(.72,24.2,[35]), 40:(.86,25.4,[39]), 41:(.27,26.4,[37,38]), 42:(.64,26.4,[38,40]), 43:(.46,27.6,[41,42]), 44:(.74,28.1,[43]), 45:(.86,29.3,[44]), 46:(.58,29.7,[45]), 47:(.30,29.4,[46]),
 # Kaiba: city
 48:(.14,30.5,[47]), 49:(.35,31.4,[48]), 50:(.63,31.1,[49]), 51:(.86,31.9,[50]), 52:(.17,32.6,[49]), 53:(.52,32.5,[50]), 54:(.77,33.3,[51,53]), 55:(.35,33.7,[52,53]), 56:(.60,34.6,[54,55]), 57:(.84,35.5,[56]), 58:(.57,36.3,[57]), 59:(.28,36.0,[58]),
 # Yugi: temples
 60:(.13,37.1,[59]), 61:(.36,38.0,[60]), 62:(.65,37.7,[61]), 63:(.86,38.7,[62]), 64:(.45,39.2,[61]), 65:(.17,39.7,[64]), 66:(.68,40.0,[63,64]), 67:(.31,40.9,[65]), 68:(.84,41.1,[66]), 69:(.58,41.8,[67,68]), 70:(.33,42.6,[69]), 71:(.52,43.9,[70]),
}
HIGH = int(43.9*ROW) + BELOW + ABOVE
def pos(i): x,r,_ = STOPS[i]; return (x*WIDE, HIGH-BELOW-r*ROW)          # y down, from the map's top edge
TRAIL = [(a,b) for b,(_,_,froms) in STOPS.items() for a in froms]
def curve(a,b,n=60):
    """The bend of the way from a to b; ChallengeMap.cs draws its dots on the same one."""
    p,q = pos(a),pos(b); dx,dy = q[0]-p[0],q[1]-p[1]; k = (0.17 if (a*7+b*3)%2 else -0.17)
    c = ((p[0]+q[0])/2-dy*k, (p[1]+q[1])/2+dx*k)
    return [((1-t)**2*p[0]+2*t*(1-t)*c[0]+t*t*q[0], (1-t)**2*p[1]+2*t*(1-t)*c[1]+t*t*q[1]) for t in (i/n for i in range(n+1))]
def check():
    assert sorted(STOPS)==list(range(1,72)) and all(a<b for a,b in TRAIL)
    out = {a for a,_ in TRAIL}; assert out==set(range(1,71)), "a stop leads nowhere"
    for i in STOPS:
        for j in STOPS:
            if i<j and math.dist(pos(i),pos(j))<170: print("close stops",i,j,round(math.dist(pos(i),pos(j))))
        for a,b in TRAIL:
            if i not in (a,b) and (m:=min(math.dist(pos(i),p) for p in curve(a,b)))<80: print("trail",a,b,"grazes",i,round(m))
    for n,(a,b) in enumerate(TRAIL):
        for c,d in TRAIL[n+1:]:
            if not {a,b}&{c,d} and min(math.dist(p,q) for p in curve(a,b,24) for q in curve(c,d,24))<45: print("ways touch",(a,b),(c,d))
if __name__=="__main__":
    check()
    f=lambda v: f"{v:.1f}f"
    out="namespace PoC.Game.UI;\n\n/// Written by tools/challenge_map/layout.py: the trail the map picture is painted round. Change it there, then run paint.py.\npublic partial class ChallengeSelect\n{\n"
    out+=f"    const float MapWide = {WIDE}, MapHigh = {HIGH};\n    const int MapParts = 8;\n"
    out+="    static readonly (float X, float Y)[] Stops =\n    {\n"+"".join("        "+", ".join(f"({f(pos(i)[0])}, {f(pos(i)[1])})" for i in range(r,min(r+6,72)))+",\n" for r in range(1,72,6))+"    };\n"
    out+="    /// Solving A opens B (counted from 0).\n    static readonly (int A, int B)[] Trail =\n    {\n"+"".join("        "+", ".join(f"({a-1}, {b-1})" for a,b in TRAIL[r:r+12])+",\n" for r in range(0,len(TRAIL),12))+"    };\n}\n"
    open(os.path.join(os.path.dirname(os.path.abspath(__file__)),"../../Godot/ui/ChallengeMap.Layout.cs"),"w",encoding="utf-8",newline="\n").write(out)
    print("ok",WIDE,HIGH,len(TRAIL),"ways")
