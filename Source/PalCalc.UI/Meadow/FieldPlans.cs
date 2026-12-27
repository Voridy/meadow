using System;
using System.Collections.Generic;
using System.Linq;
using System.IO;
using System.Threading;
using System.Text.Json;
namespace Meadow;

internal sealed record CraftLine(string Item,int Depth,long Needed,long Used,long Made,long Batches,Formula Method,bool Cycle);
internal sealed class OrderSheet {
    internal List<CraftLine> Steps=new();
    internal Dictionary<string,long> Missing=new(FieldData.CI),Spent=new(FieldData.CI),Extra=new(FieldData.CI);
    internal double Work;
    internal static OrderSheet Plan(FieldData db,string id,long quantity,Dictionary<string,long> stock,Dictionary<string,int> picks,bool deductProduct){
        if(quantity<1||quantity>1000000000)throw new ArgumentOutOfRangeException(nameof(quantity));
        var q=new OrderSheet();
        var inventory=new Dictionary<string,long>(stock,FieldData.CI);
        var trail=new HashSet<string>(FieldData.CI);
        long Take(Dictionary<string,long> pool,string key,long amount){
            long use=Math.Min(amount,pool.GetValueOrDefault(key));
            if(use>0)pool[key]-=use;
            return use;
        }
        void Visit(string key,long amount,int depth){
            if(depth>100||q.Steps.Count>=20000)throw new InvalidOperationException("Plan too large. Split the order or mark an intermediate as raw.");
            checked{
                long need=amount-Take(q.Extra,key,amount);
                long used=depth>0||deductProduct?Take(inventory,key,need):0;
                if(used>0)q.Spent[key]=q.Spent.GetValueOrDefault(key)+used;
                need-=used;
                var methods=db.Methods.GetValueOrDefault(key)??[];
                int pick=picks.GetValueOrDefault(key);
                bool cycle=need>0&&trail.Contains(key);
                var formula=cycle||pick<0||pick>=methods.Length?null:methods[pick];
                if(formula==null||need==0){
                    if(need>0)q.Missing[key]=q.Missing.GetValueOrDefault(key)+need;
                    q.Steps.Add(new(key,depth,amount,used,0,0,formula,cycle));
                    return;
                }
                long batches=(need+formula.Qty-1)/formula.Qty;
                long output=batches*formula.Qty;
                q.Steps.Add(new(key,depth,amount,used,output,batches,formula,false));
                q.Work+=batches*formula.Work;
                trail.Add(key);
                foreach(var c in formula.Cost)Visit(c.Key,c.Value*batches,depth+1);
                trail.Remove(key);
                // Surplus is available to siblings, never to a recipe's own inputs.
                if(output>need)q.Extra[key]=q.Extra.GetValueOrDefault(key)+output-need;
            }
        }
        Visit(id,quantity,0);return q;
    }
}
internal sealed record Flight(double Vertical=0,double Endurance=0,double Rest=0,double Day=0,double Night=0,double Elapsed=0,Dictionary<string,int> Schedule=null){
    internal (double distance,double seconds,double rest) Fly(Spot a,Spot b,double speed){
        var planar=a.Distance(b);
        double height=a.Z.HasValue&&b.Z.HasValue?Math.Abs(a.Z.Value-b.Z.Value)/100:0;
        double distance=Math.Sqrt(planar*planar+height*height);
        double air=Math.Max(distance/speed,Vertical>0?height/Vertical:0);
        double pauses=Endurance>0?Math.Max(0,Math.Ceiling(air/Endurance)-1)*Rest:0;
        return (distance,air+pauses,pauses);
    }
    public double Wait(string id,double time){
        if(Schedule==null||Day<=0||Night<=0)return 0;
        var t=(Elapsed+time)%(Day+Night);
        return Schedule.GetValueOrDefault(id) switch{1 when t>=Day=>Day+Night-t,2 when t<Day=>Day-t,_=>0};
    }
}
internal sealed record Leg(Spot From,Spot To,double Meters,double Seconds,int Yield,Spot Via=null,Spot Landing=null,double Wait=0,double Recharge=0);
internal sealed class Itinerary {
    internal List<Leg> Trips=new();
    internal int Yield=>Trips.Sum(t=>t.Yield);
    internal double Time=>Trips.Sum(t=>t.Seconds);
    internal double Meters=>Trips.Sum(t=>t.Meters);
    internal bool Short;
    internal static Itinerary Build(Spot start,IEnumerable<Spot> source,int target,int limit,double speed,double fight,double load,int yield,bool tokens,int sort,Spot[] travel,Spot finish,CancellationToken cancel,Flight flight=null){
        flight??=new();double elapsed=0;
        if(speed<=0||target<1||limit<1||yield<=0)throw new ArgumentException("Check route inputs.");
        var list=source.Where(p=>p.World==start.World&&(!tokens||p.Tokens>0)).DistinctBy(p=>p.Id).OrderBy(p=>p.Id,StringComparer.Ordinal).ToList();
        var result=new Itinerary();
        var closest=new Dictionary<Spot,(Spot point,double dist,double time,double rest)>();
        (Spot point,double dist,double time,double rest) Nearest(Spot p){
            if(!closest.TryGetValue(p,out var pair)){
                pair=(null,0,double.PositiveInfinity,0);
                foreach(var q in travel)if(q.World==p.World){
                    var path=flight.Fly(p,q,speed);
                    if(path.seconds<pair.time)pair=(q,path.distance,path.seconds,path.rest);
                }
                closest[p]=pair;
            }
            return pair;
        }
        Leg Cost(Spot a,Spot b,bool final=false){
            var (dist,seconds,pause)=flight.Fly(a,b,speed);
            int units=final?0:tokens?b.Tokens:yield;
            Spot via=null,landing=null;
            if(travel.Length>1&&sort!=1&&seconds>load){
                var left=Nearest(a);var right=Nearest(b);
                if(left.point!=right.point&&left.time+right.time+load<seconds){
                    via=left.point;landing=right.point;
                    dist=left.dist+right.dist;seconds=left.time+right.time+load;pause=left.rest+right.rest;
                }
            }
            double wait=final?0:flight.Wait(b.Id,elapsed+seconds);
            return new(a,b,dist,seconds+wait+(final?0:fight),units,via,landing,wait,pause);
        }
        double Weight(Leg e)=>sort==1?e.Meters:e.Seconds;
        var chosen=new List<Spot>();
        int need=target;
        var here=start;
        // Score by marginal cost, then shorten the chosen loop with segment reversals.
        while(need>0&&list.Count>0&&chosen.Count<Math.Min(200,limit)){
            cancel.ThrowIfCancellationRequested();
            Spot best=null;double bestScore=double.PositiveInfinity;
            foreach(var p in list){
                var leg=Cost(here,p);
                double score=Weight(leg);
                if(sort==0)score/=Math.Min(leg.Yield,need);
                if(score<bestScore){bestScore=score;best=p;}
            }
            if(best==null)break;
            need-=tokens?best.Tokens:yield;
            elapsed+=Cost(here,best).Seconds;
            list.Remove(best);chosen.Add(best);here=best;
        }
        for(int round=0;round<(flight.Day>0&&flight.Schedule?.Count>0?0:6);round++){
            bool changed=false;
            for(int i=0;i<chosen.Count-1;i++){
                cancel.ThrowIfCancellationRequested();
                for(int j=i+1;j<chosen.Count;j++){
                    var prev=i==0?start:chosen[i-1];var next=j+1==chosen.Count?finish:chosen[j+1];
                    double Score(Spot f,Spot l)=>Weight(Cost(prev,f))+(next==null?0:Weight(Cost(l,next)));
                    if(Score(chosen[j],chosen[i])+.001<Score(chosen[i],chosen[j])){
                        chosen.Reverse(i,j-i+1);changed=true;
                    }
                }
            }
            if(!changed)break;
        }
        here=start;elapsed=0;
        foreach(var p in chosen){
            var leg=Cost(here,p);result.Trips.Add(leg);elapsed+=leg.Seconds;here=p;
            if(result.Yield>=target)break;
        }
        if(finish!=null&&result.Trips.Count>0&&finish!=here)result.Trips.Add(Cost(here,finish,true));
        result.Short=result.Yield<target;
        return result;
    }
}
internal sealed class AtlasPrefs {
    public Dictionary<string,int> Windows{get;set;}=new();
    public Dictionary<string,HashSet<string>> Found{get;set;}=new();
    public List<Spot> Pins{get;set;}=new();
    public Dictionary<string,DateTime> Done{get;set;}=new();
    public Dictionary<string,long> Stock{get;set;}=new();
    public Dictionary<string,int> Recipes{get;set;}=new();
    public List<string> Saved{get;set;}=new();
    public List<string> Routes{get;set;}=new();
    public List<string> Sources{get;set;}=new();
    public HashSet<string> Locked{get;set;}=new();
    public string Region{get;set;}="palpagos";
    public string Craft{get;set;}="Cake";
    public string Order{get;set;}="100";
    public string Start{get;set;}="";
    public string Preset{get;set;}="Bounties";
    public string[] Options{get;set;}=[];
    public static AtlasPrefs Read(string path){
        try{
            if(File.Exists(path)){
                var p=JsonSerializer.Deserialize<AtlasPrefs>(FieldData.SmallFile(path,4000000));
                if(p?.Pins!=null&&p.Windows!=null&&p.Found!=null&&p.Found.Values.All(v=>v!=null)&&p.Done!=null&&p.Saved!=null&&p.Stock!=null&&p.Recipes!=null&&p.Routes!=null&&p.Sources!=null&&p.Options!=null&&p.Locked!=null)return p;
            }
        }catch(Exception){}
        return new();
    }
    public void Store(string path){
        var text=JsonSerializer.Serialize(this);
        if(System.Text.Encoding.UTF8.GetByteCount(text)<=4000000)DiskBudget.TrySave(path,text);
    }
}
