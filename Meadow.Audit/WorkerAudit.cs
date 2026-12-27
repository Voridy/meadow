using PalCalc.Model;
using System.Text;

namespace Meadow;

internal partial class Planner {
    // Use the production engine and crew selector on the distributed cards.
    // Keep guide scenarios separate from any live save or game measurements.
    void AuditRankings(string dir){
        int cases=0,checks=0;
        void Test(bool ok,string name){Check(ok,name);checks++;}
        void Near(double x,double y,string name,double delta=1e-7)=>Test(Math.Abs(x-y)<delta,$"{name}  {x} / {y}");
        List<JobPick> Rank(int j,WorkSettings cfg,bool on=true)=>Workers(j,cfg,Engine(cfg),AvailablePartners(cfg),on);
        JobPick Pick(List<JobPick> list,string name)=>list.Single(r=>r.Label==name);
        var s=new WorkSettings();
        var w=Engine(s);
        var profile=Meal.Read(atlas.Goods[s.Food]);
        Test(profile==new Meal(162,20,50,0,25,600),"hamburger profile");
        var full=s.Copy();full.TimedBuffs=false;
        var fullEngine=Engine(full);
        var fast=s.Copy();fast.PercentMinute=4.5;
        var fastEngine=Engine(fast);
        var all=AvailablePartners(s);
        var rankings=new List<JobPick>[12];
        var report=new List<string>{Csv("Role","Rank","Species","Natural","Level","Stars","Hunger icons","Capacity","Work min per meal","Buff %","Meals per hour","Minutes active","Seconds feeding","Seconds recovery","Seconds asleep","Speed factor","Station index","Role index","% of best","Within 1%","Continuous index","Continuous rank","4.5% index","4.5% rank","Solo index","Helpers","Effects","Passives","Ranch product","Items per min")};
        var scenarios=new List<string>{Csv("Scenario","Role","Rank","Species","Role index","Within 1%","Buff %","Work min per hour","Meals per hour","Passives","Helpers","Ranch product","Items per min")};
        void Sample(string title,List<JobPick> rows,int count=5){
            int i=0;
            foreach(var r in rows.Where(x=>x.Eligible).Take(count))
                scenarios.Add(Csv(title,jobLabels[r.Job],++i,r.Label,r.E.Output.ToString("F4"),r.E.Output>=rows.First().E.Output*.99,
                    (r.E.Coverage*100).ToString("F2"),(60*r.E.Active).ToString("F3"),r.E.Meals.ToString("F3"),string.Join(" / ",r.Build),
                    string.Join(" / ",r.Helpers),r.Job==11?RanchDrop(r.Card.Name):"",r.E.Delivery.ToString("F3")));
        }
        for(int j=0;j<12;j++){
            var list=rankings[j]=Workers(j,s,w,all,true);
            var continuous=Workers(j,full,fullEngine,all,true);
            var faster=Workers(j,fast,fastEngine,all,true);
            var solo=Workers(j,s,w,all,false);
            foreach(var group in new[]{list,continuous,faster,solo}){
                Test(group.Count==atlas.Pals.Count(c=>Base(c,j)>0)+(j is 4 or 7?1:0),"roster size "+j);
                Test(group.Select(r=>r.Key).Distinct().Count()==group.Count,"unique keys "+j);
                Test(group.Zip(group.Skip(1)).All(z=>z.First.E.Output>=z.Second.E.Output),"ranking "+j);
                foreach(var row in group){
                    var e=row.E;cases++;
                    Test(e.Level==10&&e.Output>0&&double.IsFinite(e.Output)&&e.Coverage>=0&&e.Coverage<=1,"finite capped score "+row.Label);
                    Near(3600*e.Active+e.FeedTime+e.RestTime,3600*e.Awake,"time budget");
                    Near(e.Meals*e.Interval,3600*e.Active,"meal cycle");
                    Test(row.Build.Distinct().Count()==4&&row.Build.All(n=>PassiveCatalog.Legal(row.Card.Id,n)),"four legal traits "+row.Label);
                }
            }
            Sample("Timed 3%",list);Sample("Continuous",continuous);Sample("Timed 4.5%",faster);Sample("Solo",solo);
            int rank=0;
            foreach(var x in list){
                var e=x.E;var v=x.Input;
                for(int k=0;k<4;k++){
                    var alt=w.Alternatives(x,k,[]);
                    Test(alt.Distinct().Count()==3&&alt.All(n=>!x.Build.Contains(n)&&PassiveCatalog.Legal(x.Card.Id,n)),"alternatives "+x.Label);
                }
                var f=Pick(continuous,x.Label);var g=Pick(faster,x.Label);
                string N(double val)=>val.ToString("F4");
                report.Add(Csv(jobLabels[j],++rank,x.Label,x.Natural,e.Level,v.Stars,v.Appetite,v.Capacity,N(e.Interval/60),N(100*e.Coverage),
                    N(e.Meals),N(60*e.Active),N(e.FeedTime),N(e.RestTime),N(3600*(1-e.Awake)),N(e.Speed),N(e.Raw),N(e.Output),N(e.Output*100/list[0].E.Output),
                    e.Output>=list[0].E.Output*.99,N(f.E.Output),1+continuous.IndexOf(f),N(g.E.Output),1+faster.IndexOf(g),N(Pick(solo,x.Label).E.Output),
                    string.Join(" / ",x.Helpers),string.Join(" / ",x.Effects),string.Join(" / ",x.Build),j==11?RanchDrop(x.Label):"",N(e.Delivery)));
            }
            Console.WriteLine($"{jobLabels[j]}   {list.Count}   {list[0].Label} / {list[1].Label}");
        }
        File.WriteAllLines(Path.Combine(dir,"Worker-rankings.csv"),report,Encoding.UTF8);
        var maj=Pick(rankings[0],"Majex");var loo=Pick(rankings[0],"Loomen");var wix=Pick(rankings[0],"Wixen Noct");
        Near(maj.E.Interval,540,"Majex duration");Near(loo.E.Coverage,530d/540,"Loomen coverage");
        Near(wix.E.Coverage,.6,"Wixen coverage");Near(maj.E.Coverage,1,"Majex coverage");
        Test(maj.E.Output>loo.E.Output&&loo.E.Output>maj.E.Output*.99&&loo.E.Output>wix.E.Output,"timed kindling");
        var pure=Rank(0,new(){San=0});
        Near(Pick(pure,"Majex").E.Output/Pick(pure,"Wixen Noct").E.Output,1.142,"raw Majex gain",.001);
        Near(Pick(pure,"Loomen").E.Output/Pick(pure,"Wixen Noct").E.Output,1.138,"raw Loomen gain",.001);
        var untrained=Rank(0,new(){Maximize=false},false);
        Test(untrained[0].Label=="Renjishi"&&untrained[0].Natural==8,"natural level first");
        var shortWork=Rank(0,full);
        Test(Pick(shortWork,"Wixen Noct").E.Output>Pick(shortWork,"Majex").E.Output,"continuous ranking reverses");
        Near(Rank(0,new(){Structures=true})[0].E.Output/maj.E.Output,1.2,"one applicable job building");
        Near(Rank(10,new(){Structures=true})[0].E.Output,rankings[10][0].E.Output,"no transport building");
        Near(Rank(11,new(){Structures=true})[0].E.Output,rankings[11][0].E.Output,"no ranch building");
        var noHunger=Engine(new(){PercentMinute=0}).Predict(maj.Input,default);
        Test(noHunger.Meals==0&&noHunger.Coverage==0&&double.IsFinite(noHunger.Output),"zero drain");
        Near(Engine(new(){DrainMode=1}).Predict(maj.Input,default).Interval,972,"fixed points");
        Near(Engine(new(){DrainMode=2}).Predict(maj.Input,default).Interval,972,"legacy bars");
        var chow=new WorkEngine(s,new Meal(170,21,50,25,0,600));
        Near(chow.Predict(maj.Input,default).Interval,170d/18*60+150,"two-phase resistance");
        Near(chow.Predict(maj.Input with{Capacity=1000},default).Interval,170d/30*60/.75,"uninterrupted resistance");
        Near(w.Predict(maj.Input,new TraitEffect("test",Hunger:-50)).Coverage,5d/9,"hunger reduction lowers coverage");
        Test(w.Predict(maj.Input with{Awake=false},default).Active<maj.E.Active,"night penalty");
        foreach(int j in new[]{2,5}){
            Test(rankings[j][0].Label=="Prunelia","first yield specialist "+j);
            var covered=Rank(j,new(){HasYield=true,HasGrowth=true});
            Test(covered.All(x=>x.Input.Yield==35&&x.Input.Growth==70),"no double crop bonuses");
            Sample("Both crop specialists present",covered);
            Test(Rank(j,new(){GrowthShare=90})[0].Label=="Lullu","growth bottleneck");
        }
        var low=new WorkSettings{Maximize=true,Books=0,Stars=0};
        var helped=Rank(0,low);
        var notHelped=Rank(0,low,false);
        Test(helped.All(r=>r.E.Level==Math.Min(10,r.Natural+(r.Label=="Katress Ignis"?0:1)))&&notHelped.All(r=>r.E.Level==r.Natural),"no self aura");
        var pair=Pick(rankings[1],"Jellroy");
        Near(pair.E.Output/Pick(Rank(1,s,false),"Jellroy").E.Output,2.2,"paired water");
        Test(rankings[4][0].Specialty==400&&Pick(rankings[4],"Sekhmet").Specialty==60,"separate Alpha");
        Test(Rank(7,new(){ExtendedAlpha=false})[0].Label=="Anubis","mining fallback");
        Test(Rank(4,new(){AddSkillSpeed=false})[0].E.Output>rankings[4][0].E.Output,"alternate stacking");
        Test(Pick(Rank(4,new(){Facility=2}),"Ribbuny Botan").Specialty==400,"weapon specialty");
        Near(Rank(0,new(){Facility=4})[0].E.Output,maj.E.Output*6,"kitchen");
        foreach(var (facility,job) in new[]{(3,4),(3,8),(4,0),(4,4),(10,0),(10,9),(11,3)}){
            var rows=Rank(job,new(){Maximize=false,Facility=facility});
            Test(rows.All(r=>r.Eligible==(r.E.Level>=6))&&rows.Any(r=>!r.Eligible),"paired gates "+facility);
        }
        Test(Rank(1,new(){Maximize=false,Facility=11}).All(r=>r.Eligible),"water at any level");
        foreach(var (facility,job,label) in new[]{(5,9,"Cold Food Box"),(9,8,"Ancient Clinic")}){
            var cfg=new WorkSettings{Facility=facility};
            var rows=Rank(job,cfg);Sample(label,rows);var v=rows[0].Input;
            Console.WriteLine($"{label}   {rows[0].Label}  {string.Join(", ",rows[0].Build)}");
            Test(rows[0].Label==(job==9?"Smokie Cryst":"Dazzi Noct"),"compact coverage tie");
            var plainCfg=cfg.Copy();plainCfg.Compact=false;
            Near(rows[0].E.Output,Rank(job,plainCfg)[0].E.Output,"size only breaks a tie");
            Near(Engine(cfg).Predict(v,default).Output,Engine(cfg).Predict(v,new TraitEffect("",Speed:90)).Output,"coverage excludes speed");
        }
        var route=rankings[10][0].Input;
        var plain=w.Predict(route,default);
        Near(plain.Trip,2+1500d/route.Motion+1500d/route.Empty,"round trip");
        Near(plain.Output,plain.Delivery,"route objective");Near(plain.Output,w.Predict(route,new TraitEffect("",Speed:500)).Output,"ignore work speed");
        Test(w.Predict(route,new TraitEffect("",Move:10)).Output>plain.Output,"faster route");
        Test(Engine(new(){Stack=6}).Predict(route,default).Load==6,"partial loads");
        var reach=Rank(10,new(){AlphaReach=5});
        Test(Pick(reach,"Alpha Eidrolon").E.Trip<Pick(reach,"Eidrolon").E.Trip,"measured reach");
        Sample("Measured example, 5 m saved per leg",reach);Sample("Short trips, attendance",Rank(10,new(){HaulUptime=true}));
        var drops=rankings[11].GroupBy(x=>RanchDrop(x.Label)).ToArray();
        foreach(var set in drops){
            var rows=Rank(11,new(){RanchProduct=set.Key});
            Test(set.Key!="Other"&&rows.Count==set.Count()&&rows.All(x=>RanchDrop(x.Label)==set.Key),"ranch filter "+set.Key);
            Sample("Ranch by product",rows,rows.Count);
        }
        void Crew(int[] demand,int cap,string[] expected,int helpers,WorkSettings cfg=null){
            cfg??=new();cfg.Limit=cap;
            var crew=MakeCrew(cfg,demand,out var extra);
            Console.WriteLine($"Crew {cap}   {string.Join(", ",crew.Select(r=>r.Label).Distinct())}   + {string.Join(", ",extra)}");
            Test(crew.Count==demand.Sum()&&crew.Count+extra.Length<=cap&&crew.All(r=>r.Eligible),"seats");
            Test(crew.All(r=>r.Helpers.All(n=>extra.Contains(n)||crew.Any(t=>t.Card.Name==n))),"actual helpers");
            Test(expected.All(n=>crew.Any(r=>r.Label==n))&&(helpers<0||extra.Length==helpers),"crew choice "+string.Join(", ",expected));
            Test(cfg.Scope==0||crew.Select(x=>x.Key).Distinct().Count()==crew.Count,"unique owned individuals");
        }
        int[] seats=new int[12];seats[1]=1;Crew(seats,1,["Ghangler"],0);Crew(seats,2,["Jellroy"],1);
        seats[1]=2;Crew(seats,2,["Jellroy","Jelliette"],0);
        seats[1]=0;seats[2]=1;Crew(seats,1,["Prunelia"],0);
        seats[5]=1;Crew(seats,2,["Prunelia","Lullu"],0);
        seats[2]=seats[5]=0;seats[11]=1;Crew(seats,1,["Golden Chikipi"],0,new(){RanchProduct="Golden Eggs"});
        int[] base50=[4,5,3,3,5,4,4,4,3,3,8,4];
        Crew(base50,50,[],0);
        Crew(base50,50,[],0,new(){Snacks=true,Spores=true});
        var old=roster.ToArray();
        try{
            roster.Clear();
            foreach(var c in atlas.Pals){
                var p=Example(c.Id,PalGender.MALE);p.NickName=c.Id;roster.Add(new(p));
            }
            Crew(base50,50,[],0,new(){Scope=1});
            Crew(base50,50,[],0,new(){Scope=2});
        }finally{roster.Clear();roster.AddRange(old);}
        File.WriteAllLines(Path.Combine(dir,"Worker-scenarios.csv"),scenarios,Encoding.UTF8);
        Console.WriteLine($"PASS   {checks:N0} worker assertions, {cases:N0} scored rows across four profiles. {report.Count-1} default rows, 12 roles, {drops.Length} product groups.");
    }
}
