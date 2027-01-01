using System.Diagnostics; using System.Text.Json; using PoC.Engine;
using P = PoC.Engine.Puzzles.Puzzle; using On = PoC.Engine.Puzzles.On;
// forge <turns> <seconds> <seed> <out.jsonl> [threads]
int turns=int.Parse(args[0]); double total=double.Parse(args[1]); ulong seed0=ulong.Parse(args[2]); string file=args[3]; int threads=args.Length>4?int.Parse(args[4]):6;
Ai.Threads=1; _=new Duel(Puzzles.Setup(Puzzles.All[0])); Pool.Check();
var clock=Stopwatch.StartNew(); var g=new object(); var why=new Dictionary<string,int>(); var cost=new Dictionary<string,double>(); int n=0;
void Out(string w,double secs=0){ lock(why){ why[w]=why.GetValueOrDefault(w)+1; cost[w]=cost.GetValueOrDefault(w)+secs; } }
var longer=turns==3?File.ReadAllLines("z2.jsonl").Select(l=>JsonSerializer.Deserialize<JsonElement>(l).GetProperty("z").Deserialize<P>()!).ToList():new List<P>();
Parallel.For(0,threads,new ParallelOptions{MaxDegreeOfParallelism=threads},w=>{
  var r=new Rng(seed0*1000+(ulong)w+7); P? cur=null; int stage=0,tries=0;
  while(clock.Elapsed.TotalSeconds<total){
    Interlocked.Increment(ref n); var z=cur==null?(longer.Count>0?Pool.Longer(r,longer[r.Int(longer.Count)]):Pool.Make(r,turns)):Pool.Change(r,cur);
    int st; string msg=""; var one=Stopwatch.StartNew();
    try{ st=Eval(ref z,r,cur?.TheirLp??(longer.Count>0?z.TheirLp:0),out msg); }catch(Exception e){ st=0; msg="ERR "+e.Message.Split('\n')[0]; }
    Out((cur==null?"new: ":"changed: ")+msg,one.Elapsed.TotalSeconds);
    if(st==9){ cur=null; continue; }
    if(cur==null){ if(st>0){ cur=z; stage=st; tries=0; } }
    else { if(st>=stage){ cur=z; if(st>stage) tries=0; stage=st; } if(++tries>14+stage*8) cur=null; }
  }});
int Eval(ref P z0,Rng r,int near,out string msg){
  var z=z0; bool Win(int lp,int t,int nodes,out bool cut){ var m=new PuzzleMind(25,nodes); bool x=m.Win(new Duel(Puzzles.Setup(z with{TheirLp=lp,Turns=t}))); cut=m.Cut; return x; }
  int lo=0,first=near>0?near:turns>1?2000:2500;
  if(Win(first,turns,near>0?60000:25000,out _)) lo=first; else if(near>0&&Win(first-600>800?first-600:800,turns,40000,out _)) lo=Math.Max(800,first-600);
  if(lo==0){msg="no win";return 0;}
  if(turns>1&&near==0&&Win(lo+400,turns-1,15000,out _)){msg="quick: a turn too many";return 0;}
  for(int step=800;step>=100;){ if(lo+step<=8500&&Win(lo+step,turns,60000,out _)) lo+=step; else step/=2; }
  if(lo>8000){msg="too strong";return 0;}
  z=z with{TheirLp=lo}; z0=z;
  if(turns>1){ if(Win(lo,turns-1,60000,out bool cut)||cut){msg="a turn too many";return 0;} }
  int lucky=0; for(int i=0;i<250;i++) if(PuzzleMind.Loose(new Duel(Puzzles.Setup(z)),r)) lucky++;
  if(lucky>7){msg="random wins";return 1;}
  var rep=Judge.Run(z,r,out msg); if(rep==null) return msg.Contains("turn 1")?2:msg.Contains("turn 2")?3:msg.Contains("turn 3")?4:1;
  if(rep.Turn.Count<turns){msg="over early";return 1;}
  var idle=new List<string>(); foreach(var(name,y) in Pool.Without(z)){ var m=new PuzzleMind(15,90000); if(m.Win(new Duel(Puzzles.Setup(y)))) idle.Add(name); }
  if(idle.Count>2){ // take one idle card off the board and judge what is left
    var cut=Pool.Without(z).Where(x=>x.Item2.Draws!.SequenceEqual(z.Draws!)&&idle.Contains(x.Item1)).ToArray();
    if(cut.Length>0&&z.Hand.Length+z.Mine.Length>(turns==1?5:3)){ z0=cut[r.Int(cut.Length)].Item2; return Eval(ref z0,r,lo,out msg); }
    msg="idle cards";return 5;}
  msg="KEPT"; lock(g){ File.AppendAllText(file,JsonSerializer.Serialize(new{z,rep,idle})+"\n"); Console.WriteLine($"{clock.Elapsed.TotalSeconds,5:0}s LP {lo} turns [{string.Join(" ",rep.Turn.Select(t=>$"{t.P*100:0.0}%/{t.Plus}"))}] replies {string.Join(",",rep.Replies)} rivalplays {rep.RivalPlays} idle[{string.Join(",",idle)}] | me {z.YourLp} hand {string.Join(", ",z.Hand)} | field {string.Join(", ",z.Mine.Select(Pool.F))} | gy {string.Join(", ",z.Grave!)} | draws {string.Join(", ",z.Draws!)} || them hand {string.Join(", ",z.TheirHand!)} | field {string.Join(", ",z.Theirs.Select(Pool.F))} | gy {string.Join(", ",z.TheirGrave!)} | draws {string.Join(", ",z.TheirDraws!)}"); }
  return 9; }
Console.WriteLine($"{n} boards in {clock.Elapsed.TotalSeconds:0}s: "+string.Join(", ",why.OrderByDescending(x=>x.Value).Select(x=>$"\n   {x.Key} {x.Value} ({cost[x.Key]:0}s)")));

sealed record TurnRep(double P,int Plus); sealed record Report(List<TurnRep> Turn,List<int> Replies,int RivalPlays);
static class Judge{
  const int Samples=60;
  public static Report? Run(P z,Rng r,out string bad){
    bad=""; var m=new PuzzleMind(75,1500000); var d=new Duel(Puzzles.Setup(z)); if(!m.Win(d)){bad="lost it";return null;}
    var turn=new List<TurnRep>(); var replies=new List<int>(); int plays=0;
    while(true){
      double p=Careless(m,d,r,Samples); if(m.Cut){bad="judge: too big";return null;}
      if(p>0.10){bad=$"turn {turn.Count+1} too easy";return null;}
      int plus=0; for(int i=0;i<4;i++) if(Through(m,d,q=>new Ai(0,r.Next(),Brain.Plus).Decide(q),r)!=null) plus++;
      if(plus>2){bad=$"turn {turn.Count+1} CPU finds it";return null;}
      turn.Add(new(p,plus));
      // go on along a winning line, the rival answering as nastily as it can
      var e=Through(m,d,q=>Good(m,q,r),r); if(e==null||m.Cut){bad="judge: too big";return null;}
      if(e.Over) return new(turn,replies,plays);
      var outs=new Dictionary<string,Duel>(); int hand=e.P(1).Hand.Count;
      for(int i=0;i<40;i++){ var c=e.Copy(); while(!c.Over&&c.TurnPlayer==1) { var q=c.Pending!; var ms=PuzzleMind.Moves(c,q); c.Submit(new Command(q.Player,q.Player==0?Good(m,c,r):ms[r.Int(ms.Count)])); if(m.Cut){bad="judge: too big";return null;} } if(!c.Over) outs.TryAdd(Look(c),c); }
      if(outs.Count==0){bad="rival never reaches next turn";return null;}
      replies.Add(outs.Count);
      var hard=outs.Values.Take(14).Select(c=>(c,p:Careless(m,c,r,16))).OrderBy(x=>x.p).First().c; if(m.Cut){bad="judge: too big";return null;}
      plays+=Math.Max(0,hand+1-hard.P(1).Hand.Count); d=hard;
    }
  }
  static string Look(Duel d)=>string.Join("|",new[]{0,1}.Select(i=>d.P(i).Lp+string.Join(",",d.P(i).Monsters.Concat(d.P(i).Spells).Where(c=>c!=null).Select(c=>$"{c!.Name}{c.FaceUp}{c.Defense}").Order())+"/"+string.Join(",",d.P(i).Hand.Select(c=>c.Name).Order())));
  static int[] Good(PuzzleMind m,Duel d,Rng r){ var ms=PuzzleMind.Moves(d,d.Pending!); if(ms.Count==1) return ms[0]; var l=ms.OrderBy(_=>r.Next()).ToList(); foreach(var x in l) if(m.WinAfter(d,x)) return x; return l[0]; }
  /// Play your turn to its end; null = the win slipped away.
  static Duel? Through(PuzzleMind m,Duel from,Func<Duel,object> you,Rng r){
    var d=from.Copy(); int t=d.Turn;
    for(int k=0;k<200&&!d.Over&&d.Turn==t;k++){ var p=d.Pending!; if(p.Player==1){ var ms=PuzzleMind.Moves(d,p); d.Submit(new Command(1,ms[r.Int(ms.Count)])); continue; }
      var o=you(d); d.Submit(o is Command c?c:new Command(0,(int[])o)); if(!d.Over&&!m.Win(d)) return null; }
    return d.Over&&d.Winner!=0?null:d; }
  /// How often careless but busy play (rarely ends the turn early) keeps the win through this turn.
  static double Careless(PuzzleMind m,Duel d,Rng r,int n){ int ok=0; for(int i=0;i<n&&!m.Cut;i++) if(Through(m,d,q=>{ var p=q.Pending!; var ms=PuzzleMind.Moves(q,p); if(p.Kind is Ask.Main or Ask.Battle&&ms.Count>1&&r.Int(4)!=0){ var b=ms.Where(x=>p.Options[x[0]].Act is not (Act.EndTurn or Act.ToMain2)).ToList(); if(b.Count>0) ms=b; } return ms[r.Int(ms.Count)]; },r)!=null) ok++; return ok/(double)n; }
}
static class Pool{
  static string[] L(string s)=>s.Split('|');
  static string[] Big=L("Summoned Skull|Jinzo|Blue-Eyes White Dragon|Dark Magician|Red-Eyes B. Dragon"), Mid=L("Gemini Elf|La Jinn the Mystical Genie of the Lamp|Celtic Guardian|Cannon Soldier|Man-Eater Bug|Hane-Hane|Penguin Soldier|Magician of Faith|Mask of Darkness|Exiled Force|Breaker the Magical Warrior|Tsukuyomi|Spirit Reaper|Marshmallon|Injection Fairy Lily|Goblin Attack Force|Big Shield Gardna|Mystical Elf|Marauding Captain|Inaba White Rabbit|Princess of Tsurugi|Amazon Archer|Kuriboh|Catapult Turtle|Dark Necrofear|Lava Golem"),
   Sp=L("Monster Reborn|Premature Burial|Change of Heart|Snatch Steal|Creature Swap|Enemy Controller|Soul Exchange|Book of Moon|Shrink|Shield & Sword|Rush Recklessly|Axe of Despair|Megamorph|United We Stand|Scapegoat|Emergency Provisions|Tribute to the Doomed|Ookazi|Hinotama|Tremendous Fire|Stop Defense|Mystical Space Typhoon|Heavy Storm|Dark Hole|Fissure|Smashing Ground|Swords of Revealing Light|Mystik Wok|Autonomous Action Unit|Brain Control|Offerings to the Doomed|Wave-Motion Cannon|Giant Trunade|Black Pendant|Raigeki|Nobleman of Crossout"),
   Tr=L("Call of the Haunted|Ring of Destruction|Mirror Force|Magic Cylinder|Waboku|Trap Hole|Torrential Tribute|Just Desserts|Ceasefire|Dust Tornado|Limit Reverse|Negate Attack|Sakuretsu Armor|Threatening Roar|Nightmare Wheel|Reinforcements|Draining Shield"),
   FoeMon=L("Gemini Elf|La Jinn the Mystical Genie of the Lamp|Celtic Guardian|Man-Eater Bug|Big Shield Gardna|Mystical Elf|Spirit Reaper|Marshmallon|Cannon Soldier|Vorse Raider|Exiled Force|Breaker the Magical Warrior|Kuriboh|Hane-Hane|Penguin Soldier|Goblin Attack Force"),
   FoeSp=L("Fissure|Dark Hole|Smashing Ground|Mystical Space Typhoon|Heavy Storm|Book of Moon|Scapegoat|Change of Heart|Monster Reborn|Swords of Revealing Light|Creature Swap|Enemy Controller|Shrink|Rush Recklessly|Nobleman of Crossout|Tribute to the Doomed"),
   FoeTr=L("Mirror Force|Magic Cylinder|Waboku|Trap Hole|Sakuretsu Armor|Dust Tornado|Ring of Destruction|Negate Attack|Threatening Roar|Draining Shield|Call of the Haunted|Torrential Tribute|Magic Jammer|Seven Tools of the Bandit");
  public static void Check(){ foreach(var a in new[]{Big,Mid,Sp,Tr,FoeMon,FoeSp,FoeTr}) foreach(var x in a) try{ CardDb.Shared.Named(x);}catch{ Console.WriteLine("no card "+x);} }
  static string One(Rng r,params (string[] l,int w)[] w){ int t=r.Int(w.Sum(x=>x.w)); foreach(var x in w){ if(t<x.w) return x.l[r.Int(x.l.Length)]; t-=x.w; } return w[0].l[0]; }
  static string[] Many(Rng r,int k,HashSet<string> used,params (string[],int)[] w){ var o=new List<string>(); while(o.Count<k){ var x=One(r,w); if(used.Add(x)) o.Add(x);} return o.ToArray(); }
  public static P Make(Rng r,int turns){
    var mine=new HashSet<string>(); var foe=new HashSet<string>();
    int hand=turns==1?4+r.Int(2):turns==2?3+r.Int(2):2+r.Int(2);
    var h=Many(r,hand,mine,(Big,2),(Mid,6),(Sp,11),(Tr,turns==1?0:5));
    var f=Many(r,turns==1?1+r.Int(3):r.Int(2),mine,(Mid,1)).Where(x=>x is not("Kuriboh" or "Lava Golem")).Select(x=>new On(x,Def:r.Int(4)==0)).ToArray();
    var gy=Many(r,r.Int(3),mine,(Big,3),(Mid,2),(Sp,1));
    var dr=Many(r,turns-1,mine,(Big,1),(Mid,3),(Sp,6),(Tr,turns>2?1:0));
    var tf=Many(r,1+r.Int(turns==1?4:2),foe,(FoeMon,5),(Big,2)).Where(x=>x!="Kuriboh").Select(x=>new On(x,Def:r.Int(3)==0)).ToArray();
    var th=Many(r,turns==1?r.Int(2):2,foe,(FoeMon,3),(FoeSp,3),(FoeTr,4));
    if(turns==1&&th.Length>0) th=new[]{"Kuriboh"};
    var td=Many(r,Math.Max(0,turns-1),foe,(FoeMon,3),(FoeSp,2),(FoeTr,2));
    return new P("x","X","",4000,h,f,tf,gy,null,Many(r,r.Int(2),foe,(Big,1),(FoeMon,1)),(8+r.Int(28))*100,0,turns,dr,td,Puzzles.Aim.Win,th);
  }
  /// A two-turn puzzle over three turns: one card of the hand is drawn later, the rival draws once more.
  public static P Longer(Rng r,P z){ int i=r.Int(z.Hand.Length); var o=Make(r,3);
    var dr=r.Int(2)==0?z.Draws!.Append(z.Hand[i]):z.Draws!.Prepend(z.Hand[i]);
    return z with{Turns=3,TheirLp=z.TheirLp+600,Hand=z.Hand.Where((_,j)=>j!=i).ToArray(),Draws=dr.ToArray(),TheirDraws=z.TheirDraws!.Append(o.TheirDraws![0]).ToArray()}; }
  /// One card swapped, or an LP of yours moved.
  public static P Change(Rng r,P z){
    var o=Make(r,z.Turns); string[] Sw(string[] a,string[] b){ if(a.Length==0||b.Length==0) return b; var c=(string[])a.Clone(); var x=b[r.Int(b.Length)]; if(!c.Contains(x)) c[r.Int(c.Length)]=x; return c; }
    var used=new HashSet<string>(z.Hand.Concat(z.Mine.Select(m=>m.Name)).Concat(z.Grave!).Concat(z.Draws!)); string[] New(string[] b)=>b.Where(x=>!used.Contains(x)).ToArray();
    switch(r.Int(9)){
      case 0: case 1: case 2: return z with{Hand=Sw(z.Hand,New(o.Hand))};
      case 3: return z with{TheirHand=Sw(z.TheirHand!,o.TheirHand!)};
      case 4: return z with{Theirs=o.Theirs};
      case 5: return z with{Mine=o.Mine.Where(m=>!used.Contains(m.Name)).ToArray()};
      case 6: return z with{Grave=New(o.Grave!)};
      case 7: return z.Turns>1?z with{Draws=Sw(z.Draws!,New(o.Draws!)),TheirDraws=r.Int(2)==0?o.TheirDraws:z.TheirDraws}:z with{Hand=Sw(z.Hand,New(o.Hand))};
      default: return z with{YourLp=o.YourLp}; } }
  public static string F(On o)=>o.Name+(o.Def?" (def)":"");
  public static IEnumerable<(string,P)> Without(P z){
    string[] Cut(string[] a,int i)=>a.Where((_,j)=>j!=i).ToArray();
    for(int i=0;i<z.Hand.Length;i++) yield return (z.Hand[i],z with{Hand=Cut(z.Hand,i)});
    for(int i=0;i<z.Mine.Length;i++){int k=i; yield return (z.Mine[i].Name,z with{Mine=z.Mine.Where((_,j)=>j!=k).ToArray()});}
    for(int i=0;i<z.Grave!.Length;i++) yield return (z.Grave[i],z with{Grave=Cut(z.Grave,i)});
    for(int i=0;i<z.Draws!.Length;i++){int k=i; yield return (z.Draws[i],z with{Draws=z.Draws.Select((x,j)=>j==k?"Polymerization":x).ToArray()});}
  }
}
