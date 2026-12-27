using System;
using System.Linq;
using System.IO;
using System.Text;
using System.Text.Json;
using System.Collections.Generic;
using PalCalc.Model;
namespace Meadow;

internal sealed record Journey(string Name,string Tier,int Minutes,int Power,string Type,int Count,string Unlock,Dictionary<string,double> Drops);
internal sealed record Milestone(string Group,string Name,string Hint,Dictionary<string,int> Cost,string SaveId=null);
internal sealed record Listing(string Shop,string Name,string Currency,int Qty,int Price,bool Pal);
internal sealed record StrategyBook(Journey[] Expeditions,Milestone[] Progress,Listing[] Trades){
    internal static StrategyBook Checked(byte[] bytes){
        var s=JsonSerializer.Deserialize<StrategyBook>(bytes);
        bool Empty(string key)=>string.IsNullOrWhiteSpace(key);
        if(s?.Expeditions is not {Length:>0}||s.Progress is not {Length:>0}||s.Trades is not {Length:>0}||
            s.Expeditions.Any(e=>e==null||Empty(e.Name)||Empty(e.Tier)||e.Minutes<=0||e.Power<=0||e.Count<0||e.Type==null||e.Unlock==null||
                e.Drops==null||e.Drops.Any(k=>Empty(k.Key)||k.Value<0))||
            s.Progress.Any(m=>m==null||Empty(m.Name)||Empty(m.Group)||m.Hint==null||m.Cost==null||m.Cost.Any(k=>Empty(k.Key)||k.Value<=0))||
            s.Trades.Any(t=>t==null||Empty(t.Name)||Empty(t.Currency)||Empty(t.Shop)||t.Price<0||t.Qty<=0))
            throw new InvalidDataException("Review the expedition, milestone and shop tables. The current pack is unchanged.");
        return s;
    }
    internal static readonly Lazy<StrategyBook> Bundled=new(()=>{
        using var s=typeof(StrategyBook).Assembly.GetManifestResourceStream("Meadow.Strategy.json");
        return JsonSerializer.Deserialize<StrategyBook>(s);
    });
}
internal sealed record BreedingQuote(long Normal,long Special,long Gold,string[] Steps,string[] Wild,long Stamp,string[] Implants=null,bool StockChecked=false);
internal sealed record Objective(string Kind,string Id,int Count,string Label,string[] Traits=null,bool Train=false,string[] Owners=null,string[] Moves=null,int Level=80,BreedingQuote Path=null,int WorkJob=-1,bool Alpha=false,string[] HatchMoves=null,bool DirectOnly=false,int ProjectedTrust=0,bool Awaken=false);
internal sealed class Mission {
    public string Id {get;set;}=Guid.NewGuid().ToString("N");
    public string Name {get;set;}
    public List<Objective> Tasks {get;set;}=new();
    public HashSet<string> Checked {get;set;}=new();
}
internal sealed record Balance(string Id,double Stock,double Made,double Used,double Hours,double? Depletion=null){
    internal double Net=>Made-Used;
    internal double Empty=>Depletion??(Net<0?Stock/-Net:double.PositiveInfinity);
    internal double Future=>Depletion.HasValue?Math.Max(0,Stock+Hours*Net):Stock+Hours*Net;
}
internal static class Forecast {
    internal static (double Avg,double Peak) Demand(IEnumerable<Device> devices)=>
        (devices.Sum(d=>d.Count*d.Watts*d.Duty/100),devices.Where(d=>d.Duty>0).Sum(d=>d.Count*d.Watts));
    internal static List<Balance> Model(IEnumerable<Flow> lines,double hours,Dictionary<string,long> supplies)=>
        lines.GroupBy(t=>t.Item,FieldData.CI).Select(g=>new Balance(g.Key,supplies.GetValueOrDefault(g.Key),g.Sum(t=>t.Made),g.Sum(t=>t.Spent),hours))
            .OrderBy(b=>b.Empty).ThenBy(b=>b.Net).ToList();
    internal static List<Balance> Changes(Snapshot start,Snapshot end,double hours){
        double t=(end.Time-start.Time).TotalHours;
        if(t<=0)return new();
        return start.Totals.Keys.Union(end.Totals.Keys,FieldData.CI).Select(k=>{
            long stock=end.Totals.GetValueOrDefault(k);
            double net=(stock-start.Totals.GetValueOrDefault(k))/t;
            return new Balance(k,stock,Math.Max(0,net),Math.Max(0,-net),hours);
        }).Where(b=>b.Net!=0).OrderBy(b=>b.Empty).ThenByDescending(b=>Math.Abs(b.Net)).ToList();
    }
}
internal static class TrainingMath {
    internal static readonly int[] Trust=[0,6000,13000,21000,30000,40000,55000,80000,110000,150000,200000];
    internal static readonly int[] Copies=[0,4,12,24,48];
    internal static int Rank(int points)=>Math.Max(0,Array.FindLastIndex(Trust,x=>x<=points));
    internal static int Fruit(int from,int to)=>Math.Max(0,(to-from+9)/10);
    internal static int? Credit(int from,Training info)=>from>=4?0:info!=null&&info.Progress>=0&&info.Progress<Need(from,from+1)?info.Progress:null;
    internal static int Need(int from,int to,int progress=0)=>Math.Max(0,Copies[to]-Copies[from]-progress);
    internal static int Books(Pal species,PalInstance p,int job,int stars,int target,string[] passives){
        if((species.WorkSuitability?.GetValueOrDefault((WorkType)job)??0)<1)return 0;
        var projected=new PalInstance{Pal=species,Rank=1+stars,WorkBonuses=p?.WorkBonuses,PassiveSkills=[]};
        int rank=WorkLevels.Read(projected,true)[job];
        if(job==11){if(passives.Contains("Ranch Master"))rank+=2;if(passives.Contains("Farmhand"))rank++;}
        return Math.Max(0,target-rank);
    }
}
// Only persist keys and plans here. A live Pal object becomes stale on re-import.
internal sealed record Batch(DateTime Time,string Pair,string Recipe,int Eggs,int Mutated,int Radiant,int Hits,string Target);
internal sealed record Snapshot(DateTime Time,Dictionary<string,long> Totals);
internal sealed record Flow(string Item,double Made,double Spent);
internal sealed record Device(string Name,int Count,double Watts,double Duty);
internal sealed class Desk {
    public HashSet<string> Marks{get;set;}=new();
    public List<Mission> Missions{get;set;}=new();
    public HashSet<string> Keep{get;set;}=new();
    public HashSet<string> Implants{get;set;}=new();
    public List<Batch> Batches{get;set;}=new();
    public List<Snapshot> History{get;set;}=new();
    public List<ProcessLine> Processes{get;set;}=new();
    public List<Flow> Lines{get;set;}=new();
    public List<Device> Devices{get;set;}=new();
    public Dictionary<string,string> Options{get;set;}=new();
    public int[] Seats{get;set;}=[1,1,1,1,1,1,1,1,1,1,2,1];
    public WorkSettings Work{get;set;}=new();
    [System.Text.Json.Serialization.JsonExtensionData]
    public Dictionary<string,JsonElement> ExtraFields{get;set;}
    internal readonly ProfileGuard Guard=new();
    internal static Desk Read(string path)=>ProfileGuard.Load<Desk>(path,12000000,ProfileGuard.ParseDesk,d=>d.Guard);
}
