using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Globalization;
using System.IO;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Input;
using PalCalc.Model;
using static Meadow.UI;
namespace Meadow;
internal sealed record Chances(double Mutation,double Radiant,double Target){
    internal static Chances Create(bool ancient,bool extra,bool victor,double eligible,double radiantRoll,double target){
        foreach(double f in new[]{eligible,radiantRoll,target})if(!double.IsFinite(f)||f<0||f>1)throw new ArgumentOutOfRangeException();
        double m=(extra?.03:.01)+(victor?.02:0),r=ancient?m*eligible*radiantRoll:0;
        return new(m,r,r*target);
    }
    internal static (double low,double high) Interval(long hits,long n){
        if(n<=0||hits<0||hits>n)throw new ArgumentException("Invalid observations.");
        const double z=1.95996398454;
        double p=(double)hits/n,baseP=p+z*z/(2*n),radius=z*Math.Sqrt((p*(1-p)+z*z/(4*n))/n),denom=1+z*z/n;
        return (hits==0?0:Math.Max(0,(baseP-radius)/denom),hits==n?1:Math.Min(1,(baseP+radius)/denom));
    }
    internal static double Hit(double p,long n)=>p>=1&&n>0?1:p<=0||n==0?0:1-Math.Pow(1-p,n);
    internal static double Attempts(double p,double confidence)=>p<=0?double.PositiveInfinity:p>=1?1:Math.Ceiling(Math.Log(1-confidence)/Math.Log(1-p));
    internal static bool Valid(int eggs,int special,int radiant,int target)=>eggs>0&&eggs>=special&&special>=radiant&&radiant>=target&&target>=0;
}
internal partial class Planner{
    FrameworkElement HatchPage(){
        var left=TitleBar("Mutation calculator","Compare breeding setups and log your actual hatches.");
        var main=Col();var bottom=Col();var scroll=Scroll(Col(main,bottom));
        var cards=atlas.Pals.GroupBy(p=>p.Name).ToDictionary(g=>g.Key,g=>g.First());
        string[] species=cards.Keys.Order().ToArray();
        var pairs=PalBreedingDB.LoadEmbedded(PalDB.LoadEmbedded()).BreedingByParent;
        var parents=species.Where(n=>portraits.TryGetValue(cards[n].Id,out var model)&&pairs.ContainsKey(model.ModelObject)).ToArray();
        string[] cakeNames=["Cake","Mushroom Cake","Vegetable Cake","Extravagant Vegetable Cake","Special Cake"];
        string parentA=SavedOpt("egg-a","Jetragon"),parentB=SavedOpt("egg-b","Jetragon"),target=SavedOpt("egg-t","Golden Chikipi"),cake=SavedOpt("egg-c",cakeNames[3]);
        bool ancient=SavedOpt("egg-station","1")=="1",victor=SavedOpt("egg-victor","0")=="1";
        if(!parents.Contains(parentA))parentA=parents[0];
        if(!parents.Contains(parentB))parentB=parents[0];
        if(!cards.ContainsKey(target))target=species[0];
        if(!cakeNames.Contains(cake))cake=cakeNames[0];
        BreedingResult[] NormalPair()=>pairs[portraits[cards[parentA].Id].ModelObject].GetValueOrDefault(portraits[cards[parentB].Id].ModelObject)??[];
        var eligible=Edit(SavedOpt("egg-share","100"),10,"Percent of mutations eligible");
        var radiantRate=Edit(SavedOpt("egg-roll","60"),10,"Conditional radiant roll");
        var hatchRate=Edit(SavedOpt("egg-chance",""),10,"Override target chance per Radiant");
        var trials=Edit(SavedOpt("egg-total","500"),10,"Number of eggs");
        var seconds=Edit(SavedOpt("egg-seconds","300"),10,"Measured seconds per laying cycle");
        var farms=Edit(SavedOpt("egg-farms","1"),4,"Parallel pairs");
        bool measured=SavedOpt("egg-measured","1")=="1";
        var error=Note("",Gold);var log=Col();
        left.Add(Tick("Use matched batch history",measured,b=>{measured=b;Draw();}));
        left.Add(Form("Parent one",DropList(parents,parentA,n=>{parentA=n;ParentChange();})));
        left.Add(Form("Parent two",DropList(parents,parentB,n=>{parentB=n;ParentChange();})));
        left.Add(Form("Radiant target",DropList(species,target,n=>{target=n;hatchRate.Clear();Draw();})));
        left.Add(Form("Facility",Pick(["Ancient Hatchery","Breeding Farm"],ancient?0:1,i=>{ancient=i==0;Draw();})));
        left.Add(Form("Cake",DropList(cakeNames,cake,n=>{cake=n;Draw();})));
        left.Add(Tick("Victor at base  ·  DNA Modification",victor,x=>{victor=x;Draw();}));
        left.Add(Cells(Form("Eggs",trials),Form("Pairs",farms)));
        left.Add(Form("Seconds per pair per lay",seconds));
        left.Add(Cells(Form("Eligible %",eligible),Form("Radiant roll %",radiantRate)));
        left.Add(Form("Target % per Radiant  ·  optional",hatchRate));
        left.Add(Small("Recalculate",Draw,true));left.Add(error);
        left.Add(Note("Use a measured cycle to account for breeding speed. Blank target odds use 5/265 for Golden Chikipi or 1/265 for an ordinary eligible form. Specify zero for excluded forms."));
        var total=Edit("10",9,"Eggs in this batch");var mutated=Edit("0",9,"All mutations including Radiant");
        var bright=Edit("0",9,"Radiants in this batch");var hits=Edit("0",9,"Target hatches among Radiants");var message=Note("",Gold);
        bottom.Add(Heading("Record a batch"));bottom.Add(Note("Enter all mutations in the second field, including the Radiant subset. Record only target hatches from Radiant eggs."));
        bottom.Add(Cells(Form("Eggs",total),Form("Mutated",mutated),Form("Radiant",bright),Form("Target",hits)));
        string PairName()=>parentA+" × "+parentB;
        string Setup()=>(ancient?"Ancient":"Farm")+" · "+cake+(victor?" + Victor":"");
        bottom.Add(Buttons(Small("Log batch",()=>{
            try{
                int n=Integer(total.Text,1,999999999,"Eggs"),m=Integer(mutated.Text,0,n,"All mutations"),r=Integer(bright.Text,0,m,"Radiant"),h=Integer(hits.Text,0,r,"Target hits");
                if(NormalPair().Length==0)throw new ArgumentException("Choose a breedable pair.");
                if(!ancient&&r>0)throw new ArgumentException("Select Ancient Hatchery to log a Radiant.");
                if(!Chances.Valid(n,m,r,h))throw new ArgumentException("Check batch counts.");
                if(desk.Batches.Count>=10000)throw new ArgumentException("History holds 10,000 batches. Copy your log first.");
                desk.Batches.Add(new(DateTime.UtcNow,PairName(),Setup(),n,m,r,h,target));PersistDesk();
                message.Text="Batch saved.";mutated.Text=bright.Text=hits.Text="0";Draw();
            }catch(ArgumentException ex){message.Text=ex.Message;}
        },true),Small("Undo latest",()=>{if(desk.Batches.Count>0){desk.Batches.RemoveAt(desk.Batches.Count-1);PersistDesk();message.Text="Removed the last batch.";Draw();}}),
        Small("Copy log",()=>Clipboard.SetText("UTC\tParents\tSetup\tEggs\tMutated\tRadiant\tHits\tTarget\n"+string.Join("\n",desk.Batches.Select(b=>$"{b.Time:O}\t{b.Pair}\t{b.Recipe}\t{b.Eggs}\t{b.Mutated}\t{b.Radiant}\t{b.Hits}\t{b.Target}"))))));
        bottom.Add(message);bottom.Add(log);
        void ParentChange(){
            eligible.Text=parentA==parentB&&parentA is "Jetragon" or "Aegidron"?"100":"";
            Draw();
        }
        string Rank(string name)=>atlas.Pals.FirstOrDefault(p=>p.Name==name)?.Facts.GetValueOrDefault("Breeding power")??"—";
        void Draw(){
            main.Children.Clear();log.Children.Clear();error.Text="";
            var same=desk.Batches.Where(b=>b.Pair==PairName()&&b.Recipe==Setup()&&b.Target==target).ToList();
            long n=same.Sum(b=>(long)b.Eggs),m=same.Sum(b=>(long)b.Mutated),r=same.Sum(b=>(long)b.Radiant),h=same.Sum(b=>(long)b.Hits);
            log.Add(Note(n==0?"No batches for this combination yet.":$"This setup   ·   {n:N0} eggs    /    {m:N0} mutations ({m/(double)n:P2})    /    {r:N0} Radiants    /    {h:N0} hits",Mint));
            foreach(var record in desk.Batches.TakeLast(8).Reverse())log.Add(Note($"{record.Time.ToLocalTime():g}   ·   {record.Pair}   ·   {record.Recipe}\n{record.Eggs:N0} eggs    /    {record.Mutated} mutations    /    {record.Radiant} Radiants    /    {record.Hits} {record.Target}"));
            main.Add(PalHead(atlas.Pals.FirstOrDefault(x=>x.Name==target),target,PairName()+"   ·   ranks "+Rank(parentA)+" / "+Rank(parentB)));
            var ordinary=NormalPair().Select(r=>r.Child.Name).Distinct().ToArray();
            if(ordinary.Length==0){main.Add(Banner("No ordinary pairing","This combination is missing from the breeding database. Choose different parents.",Gold));return;}
            main.Add(Note("Ordinary offspring   ·   "+string.Join(" or ",ordinary)+(ordinary.Length>1?" (depends on sex)":""),Mint));
            main.Add(Note("Community model for 1.1. Eligibility is the share of mutations that first roll Aegidron or Eidrolon Ignis (rank 140 or lower). Parent ranks alone cannot determine it."));
            try{
                var count=Integer(trials.Text,1,1000000000,"Eggs");int pairs=Integer(farms.Text,1,1000,"Pairs");
                double cycle=Num(seconds.Text,.01,604800,"Cycle");
                double roll=Num(radiantRate.Text,0,100,"Radiant roll")/100;
                bool missing=ancient&&eligible.Text.Length==0;
                double share=missing||!ancient?0:Num(eligible.Text,0,100,"Eligible share")/100;
                bool custom=hatchRate.Text.Length>0;
                double rate=custom?Num(hatchRate.Text,0,100,"Target share")/100:target=="Golden Chikipi"?5d/265:1d/265;
                var v=Chances.Create(ancient,cake==cakeNames[3],victor,share,roll,rate);
                int each=cake==cakeNames[2]?2:1;
                var config=new Dictionary<string,string>{{"egg-measured",measured?"1":"0"},{"egg-a",parentA},{"egg-b",parentB},{"egg-t",target},{"egg-c",cake},{"egg-station",ancient?"1":"0"},{"egg-victor",victor?"1":"0"},{"egg-share",eligible.Text},{"egg-roll",radiantRate.Text},{"egg-chance",hatchRate.Text},{"egg-total",trials.Text},{"egg-seconds",seconds.Text},{"egg-farms",farms.Text}};
                foreach(var kv in config)desk.Options[kv.Key]=kv.Value;PersistDesk();
                void Chance(string name,double p,long? observed=null){
                    var card=Col(Pair(name,$"{p:P5} per egg",Mint,15),Gauge(Chances.Hit(p,count)));
                    if(observed is long seen){
                        var (lo,hi)=Chances.Interval(seen,n);
                        card.Add(Note($"{seen:N0} of {n:N0} observed   ·   95% Wilson interval {lo:P4} – {hi:P4}",Blue));
                        if(seen==0){card.Add(Note("No observations yet for this outcome. More batches will narrow the range.",Gold));main.Add(Block(card));return;}
                    }
                    double hit=Chances.Hit(p,count);
                    string percent=hit>=.99995&&p<1?">99.99%":hit>0&&hit<.00005?"<0.01%":hit.ToString("P2");
                    card.Add(Note($"At least one in {count:N0}   {percent}    ·    Expected count  {count*p:N3}",Ink));
                    if(p>0){
                        double mean=1/p;
                        card.Add(Note($"Mean  {mean:N1} eggs    ·    50%  {Chances.Attempts(p,.5):N0}    /    90%  {Chances.Attempts(p,.9):N0}    /    95%  {Chances.Attempts(p,.95):N0}"));
                    }else card.Add(Note("Unreachable with these settings.",Gold));
                    main.Add(Block(card));
                }
                main.Add(Note($"{Setup()}   ·   {Math.Ceiling(count/(double)each):N0} cakes   ·   {TimeText(Math.Ceiling(count/(double)(each*pairs))*cycle)} laying time",Blue));
                if(measured&&n>0){
                    main.Add(Heading("Observed rates"));
                    main.Add(Note("Only this pair, recipe, station, bonuses and target count. The interval describes sample uncertainty. The forecast assumes similar independent eggs."));
                    Chance("Any mutation",m/(double)n,m);
                    if(ancient){Chance("Radiants",r/(double)n,r);Chance(target,h/(double)n,h);}
                    main.Add(Heading("Compare with provisional rates"));
                }else if(measured)main.Add(Note("Log a matching batch to replace the provisional forecast with measured rates."));
                Chance("Any mutation",v.Mutation);
                if(missing)main.Add(Banner("Eligibility unknown","Set Eligible % to the share of mutations that can roll Radiant. Use 100 for a best-case bound or 0 for no qualifying results. Your log works either way.",Gold));
                else{
                    Chance("Radiant subset",v.Radiant);
                    if(!custom&&target!="Golden Chikipi")main.Add(Note("Conditional estimate only. Pool membership for this form is unverified.",Gold));
                    Chance(target+" via Radiant",v.Target);
                    main.Add(Heading("Expected yield per 100 cakes"));
                    foreach(var c in cakeNames){
                        var u=Chances.Create(ancient,c==cakeNames[3],victor,share,roll,rate);int size=c==cakeNames[2]?200:100;
                        main.Add(Note($"{c}    ·    {size*u.Mutation:0.##} mutated   /   {size*u.Radiant:0.###} radiant",c==cake?Mint:Ink));
                    }
                }
                main.Add(Buttons(Small("Cake recipe",()=>Lookup(cake)),Small("View target",()=>Open(atlas.Pals.First(x=>x.Name==target)))));
                main.Add(Note("Palpedia reports a 60% roll at the Ancient Hatchery after a qualifying mutation and fivefold Golden Chikipi weight. These are provisional. The Jetragon and Aegidron same-species presets assume all mutations qualify. Independent trials do not guarantee a hatch."));
            }catch(ArgumentException ex){error.Text=ex.Message;main.Add(Note(ex.Message,Gold));}
        }
        foreach(var b in new[]{trials,seconds,farms,eligible,radiantRate,hatchRate})b.KeyDown+=(s,e)=>{if(e.Key==Key.Enter)Draw();};
        paint[HatchTab]=Draw;return WorkPanel(left,scroll,321);
    }
}
