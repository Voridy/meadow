using System.Diagnostics;
using System.Text;
using PalCalc.Model;
namespace Meadow;

internal partial class Planner {
    static void RotationOracle(){
        var rand=new Random(94);
        for(int trial=0;trial<800;trial++){
            var options=Enumerable.Range(0,rand.Next(3,14)).Select(i=>new AttackOption(i.ToString(),"Fire",rand.Next(5,800),rand.Next(1,40),i%2==0,1)).ToArray();
            int haste=15*rand.Next(4);
            double cast=.5*rand.Next(1,30);
            bool burst=trial%3==0;
            var search=new RotationSearch(options,cast,burst);
            var winner=search.Best(Buff.Tag(1,30),haste);
            double brute=0;
            for(int i=0;i<options.Length-2;i++)for(int j=i+1;j<options.Length-1;j++)for(int k=j+1;k<options.Length;k++){
                double left=1/cast,total=0;
                foreach(var s in new[]{options[i],options[j],options[k]}.OrderByDescending(x=>x.Power)){
                    double rate=Math.Min(left,1/(s.Seconds*(1-.01*haste)));
                    total+=s.Power*1.3*(burst?1:rate);
                    left-=rate;
                }
                brute=Math.Max(brute,total);
            }
            Check(Math.Abs(brute-winner.Value(burst))<1e-7,"cast oracle "+trial);
        }
        Console.WriteLine("PASS   800 randomized move pools match independent enumeration of every triple.");
    }
    static void PassiveOracle(){
        var random=new Random(943);
        var buffs=BattleEffects.All.Where(k=>k.Value.Haste>=0&&k.Value.Health>=-50).ToArray();
        for(int trial=0;trial<64;trial++){
            var metrics=trial%4;
            var pool=buffs.OrderBy(_=>random.Next()).Take(12).Select(v=>new CombatChoice(v.Key,v.Value,1)).ToArray();
            AttackOption[] options=[new("A","Fire",90,1,false,1),new("B","Dragon",450,12,false,7),new("C","Ice",275,8,true,6),new("D","Dark",164,5,true,8)];
            var engine=new BattleSearch(options,[new(1,.5),new(7,1.5)],metrics,2,1.1,1200);
            var pick=engine.Solve(pool,0);
            double brute=0;
            for(int i=0;i<9;i++)for(int j=i+1;j<10;j++)for(int k=j+1;k<11;k++)for(int l=k+1;l<12;l++){
                var a=engine.Current([pool[i].Name,pool[j].Name,pool[k].Name,pool[l].Name]);
                brute=Math.Max(brute,a.Score);
            }
            Check(Math.Abs(brute-pick.Score)<1e-6,"passive bound "+trial);
        }
        Console.WriteLine("PASS   64 × 495 four-passive sets verified against an unpruned search across the four scoring modes.");
    }
    void OwnedCombat(){
        var first=Example("JetDragon",PalGender.MALE,"Legend","Divine Dragon","Easygoing","God of Destruction");
        var second=Example("JetDragon",PalGender.FEMALE,"Legend","Divine Dragon","Impatient","Ferocious");
        var other=Example("DarkMechaDragon",PalGender.FEMALE,"Invader","Otherworldly Cells");
        var away=Example("Anubis",PalGender.MALE,"Demon God");away.IsOnExpedition=true;
        first.NickName="A";second.NickName="B";other.NickName="C";away.NickName="D";
        roster.AddRange(new[]{first,second,other,away}.Select(x=>new MatchRow(x)));
        Donors=new(roster.Select(r=>r.Pal),6,false);
        List<Combatant> Compare(int pool)=>Combat("Dark Dragon",pool,0,1,false,false,80,0,1,2,true,true);
        var now=Compare(1);
        Check(now.Count==3&&now.All(x=>x.Build.SequenceEqual(Skills(x.Row.Pal))&&!x.Row.Pal.IsOnExpedition),"current loadouts");
        var jet=now.Single(x=>x.Row.Pal==first);
        var raw=Stats8(jet.Card,first,trust:10);
        Check(jet.Stats.HP==raw.HP*.5&&Math.Abs(jet.Stats.Defense-1.4*raw.Defense)<1e-6,"health and defense");
        Check(jet.Moves.All(m=>Math.Abs(m.Time-Math.Max(2,actions8[UI.Fold(m.Name)].CooldownSeconds*1.15))<1e-5),"Easygoing");
        var ready=Compare(2);
        Check(ready.All(x=>x.Build.All(n=>Skills(x.Row.Pal).Contains(n)||PassiveCatalog.Named[n] is {SupportsSurgery:true,SurgeryRequiredItem:null})),"direct mode with empty stock");
        keys.Add("Serenity");stock[PassiveCatalog.Named["Demon God"].SurgeryRequiredItem]=1;
        var stocked=Compare(2);
        Check(stocked.Count==3&&stocked.All(x=>new[]{"Serenity","Demon God"}.All(n=>CombatPool(x.Card.Id,x.Row.Pal,0,true,true).Any(c=>c.Name==n))),"stock eligibility");
        Check(stocked.All(x=>x.Build.Contains("Serenity")&&x.Build.Contains(x.Row.Pal==first?"God of Destruction":"Demon God")),"stock vs stronger current trait");
        Check(stocked.Where(x=>x.Card.Id=="JetDragon").All(x=>!x.Build.Contains("Invader")),"closed-line donor");
        Check(Compare(1).All(x=>x.Build.SequenceEqual(Skills(x.Row.Pal))),"no write through");
        stock.Clear();keys.Clear();roster.Clear();Donors=new([],6,false);
        Console.WriteLine("PASS   Synthetic current/projected roster, expeditions, same-species individuals, HP penalty, negative cooldown, empty and stocked direct upgrades.");
    }
    void AuditCombat(string dir){
        RotationOracle();PassiveOracle();OwnedCombat();
        Check(ElementRate("Fire",["Water","Ice"])==1&&ElementRate("Ice",["Dragon","Dark"])==1.5,"type cancellation");
        Check(TrustGrowth.Rates["JetDragon"]==(3.3,1,1.7),"trust increments");
        Check(BattleEffects.Sum(["Serenity","Impatient"]).Haste==45,"cooldown");
        Check(BattleEffects.Sum(["Twin-Edged Holy Blade","God of Destruction"]) is {Attack:90,Defense:-10,Health:-50},"penalties");
        Check(Buff.Get(BattleEffects.Sum(["Siren of the Void","Invader","Lord of the Underworld"]).Power,8)==90,"overlapping boosts");
        using var output=new StreamWriter(Path.Combine(dir,"Combat-builds.csv"),false,Encoding.UTF8);
        output.WriteLine(Csv("Encounter","Phase","Enemy type","Priority","Fruits allowed","Rank","Species","Game ID","HP","Attack","Defense","Passive 1","Passive 2","Passive 3","Passive 4","Move 1","Move 2","Move 3","Fruit lessons","DPS index","Bulk index","Ranking score","Sets compared","Deployment"));
        int passes=0,rows=0;long tested=0;
        var clock=Stopwatch.StartNew();
        void Validate(List<Combatant> rank,bool fruits=false){
            Check(rank.Count==301&&rank.DistinctBy(x=>x.Card.Id).Count()==301,"all species");
            foreach(var x in rank){
                Check(x.Build.Distinct().Count()==4&&x.Build.All(t=>PassiveCatalog.Legal(x.Card.Id,t)),"illegal build "+x.Card.Name);
                int usable=fruits?3:Math.Min(3,Native8(x.Card,80).DistinctBy(s=>s.Name).Count());
                Check(usable>0&&x.Moves.Length==usable&&x.Moves.DistinctBy(s=>s.Name).Count()==usable&&x.Moves.All(m=>m.Damage>0&&m.Time>=2)&&x.Score>0&&double.IsFinite(x.Score),"illegal move "+x.Card.Name);
                Check(x.Moves.All(m=>m.Fruit?fruits8.Any(f=>f.Name==m.Name):Native8(x.Card,80).Any(f=>f.Name==m.Name)),"move path "+x.Card.Name);
                Check(!x.Build.Contains("Homeostasis")==(x.Card.Id!="WorldTreeDragon"),"quest passive");
                tested+=x.Compared;
            }
            Check(rank.Zip(rank.Skip(1)).All(a=>a.First.Score>=a.Second.Score),"ordering");
            Check(rank.All(x=>double.IsFinite(Timeline(x.Moves,2,600).Total)),"nonfinite timed damage");
            var army=Assemble(rank,50,50,true);
            Check(army.Count==50&&army.Count(x=>x.Card.Id=="KingWhale")<=1&&army.Count(x=>x.Card.Id=="WorldTreeDragon")<=1,"base caps");
            Check(Assemble(rank,5,5,true,true).All(x=>x.Card.Id!="KingWhale"),"tower exclusion");
            passes++;
        }
        string[] styles=["Balanced","Sustained","Survival","Burst"];
        foreach(var boss in Encounters()){
            foreach(bool shifted in boss.Shift==""?new[]{false}:new[]{false,true}){
                string type=shifted?boss.Shift:boss.Types;
                bool focus=boss.Slab=="DarkMechaDragon_2";
                for(int style=0;style<4;style++)foreach(bool fruits in new[]{false,true}){
                    var rank=Combat(type,0,0,style,fruits,false,80,boss.Guard,.8,2);
                    Validate(rank,fruits);
                    if(focus&&style==0&&!fruits){
                        Check(rank.Single(c=>c.Card.Id=="JetDragon").Build.Contains("Divine Dragon"),"Jetragon projection");
                        Check(rank.Single(c=>c.Card.Id=="DarkMechaDragon").Build.Contains("Invader"),"Xenolord projection");
                    }
                    int i=0;
                    foreach(var x in rank){
                        bool blocked=boss.Tower&&x.Card.Id=="KingWhale";
                        string label=blocked?"Not deployable in tower":x.Card.Id is "KingWhale" or "WorldTreeDragon"?"Limit 1":"";
                        output.WriteLine(Csv(boss.Name,shifted?"Shift":"Opening",type,styles[style],fruits,blocked?"":(++i).ToString(),x.Card.Name,x.Card.Id,
                            x.Stats.HP.ToString("F1"),x.Stats.Attack.ToString("F1"),x.Stats.Defense.ToString("F1"),x.Build[0],x.Build[1],x.Build[2],x.Build[3],
                            x.Moves[0].Name,x.Moves.ElementAtOrDefault(1)?.Name??"",x.Moves.ElementAtOrDefault(2)?.Name??"",string.Join(" + ",x.Moves.Where(m=>m.Fruit).Select(m=>m.Name)),
                            x.Offense.ToString("F4"),x.Bulk.ToString("F4"),x.Score.ToString("F4"),x.Compared,label));rows++;
                    }
                }
            }
        }
        for(int preset=1;preset<=5;preset++){
            var rank=Combat("Fire Water",0,preset,0,false,false,80,0,.8,2);
            Validate(rank);
            if(preset==3)Check(rank.All(r=>r.Build.Any(n=>BattleEffects.All[n].Drain>0)),"life steal constraint");
            if(preset==4)Check(rank.All(r=>r.Build.All(n=>PassiveCatalog.Named[n].Rank<=3||n=="Homeostasis")),"rank cap");
        }
        Console.WriteLine($"PASS   {passes} full-roster runs, {passes*301:N0} builds, {tested:N0} sets considered. {rows:N0} rows exported in {clock.Elapsed.TotalSeconds:F1} s.");
        Console.WriteLine($"PASS   All {Encounters().Length} encounter profiles and all shifts. Four ranking modes with and without fruit in every phase. Five additional preset runs.");
    }
}
