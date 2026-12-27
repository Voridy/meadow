using System;
using System.Linq;
using System.IO;
using System.Text;
using System.Text.Json;
using System.Collections.Generic;
using PalCalc.Model;
namespace Meadow;

internal sealed record ProcessLine(string Item,double Output,Dictionary<string,double> Inputs);
internal sealed record Delivery(string Item,double Requested,double Delivered,double Missing,double FirstStop);
internal static class SupplyNetwork {
    internal static List<Flow> Demand(IEnumerable<ProcessLine> runs)=>runs.SelectMany(run=>
        run.Inputs.Select(k=>new Flow(k.Key,0,k.Value)).Append(new Flow(run.Item,run.Output,0)))
        .GroupBy(x=>x.Item,FieldData.CI).Select(g=>new Flow(g.Key,g.Sum(x=>x.Made),g.Sum(x=>x.Spent))).ToList();
    internal static (List<Balance> Balances,List<Delivery> Products) Simulate(IEnumerable<Flow> plan,List<ProcessLine> runs,double hours,Dictionary<string,long> supplies){
        if(hours<=0||runs.Count>512)throw new ArgumentException("Use a positive duration and up to 512 linked recipe steps.");
        var nominal=Forecast.Model(plan,hours,supplies);
        var goods=nominal.Select(x=>x.Id).ToArray();
        var index=goods.Select((s,i)=>(s,i)).ToDictionary(x=>x.s,x=>x.i,FieldData.CI);
        var stock=nominal.Select(x=>x.Stock).ToArray();
        var incoming=nominal.Select(x=>x.Made).ToArray();var outgoing=nominal.Select(x=>x.Used).ToArray();
        int N=goods.Length;
        var graph=Enumerable.Range(0,N).Select(_=>new HashSet<int>()).ToArray();
        int Id(string k)=>index.TryGetValue(k,out int i)?i:throw new ArgumentException("An input row is missing. Re-add the recipe.");
        var nodes=runs.Select(x=>(key:Id(x.Item),output:x.Output,needs:x.Inputs.Select(k=>(key:Id(k.Key),qty:k.Value)).ToArray())).ToArray();
        foreach(var node in nodes){
            incoming[node.key]-=node.output;
            foreach(var t in node.needs){
                outgoing[t.key]-=t.qty;graph[node.key].Add(t.key);
            }
        }
        if(incoming.Concat(outgoing).Any(x=>x< -1e-7))throw new ArgumentException("A manual total is lower than its linked recipe rate.");
        var state=new int[N];
        void Check(int p){
            if(state[p]==1)throw new ArgumentException("Recipes form a loop. Supply one ingredient separately.");
            if(state[p]==2)return;
            state[p]=1;foreach(int k in graph[p])Check(k);state[p]=2;
        }
        foreach(var r in nodes)Check(r.key);
        var made=new double[N];var used=new double[N];var starved=new double[N];var first=Enumerable.Repeat(double.PositiveInfinity,N).ToArray();
        var limited=Enumerable.Repeat(double.PositiveInfinity,N).ToArray();
        var scales=new double[nodes.Length];var input=new double[N];var use=new double[N];
        var canGrow=new bool[nodes.Length];var remaining=new double[N];
        int phase=0;
        for(double elapsed=0;elapsed<hours-1e-10;){
            if(++phase>2*N+20)throw new ArgumentException("Too many supply transitions. Reduce the number of linked chains.");
            Array.Fill(scales,1d);
            // At an empty buffer external demand has priority. Restrict all
            // consumers of the scarce input by the same fraction at each step.
            for(int pass=0;;pass++){
                Array.Copy(incoming,input,N);Array.Copy(outgoing,use,N);
                for(int j=0;j<nodes.Length;j++){
                    var r=nodes[j];input[r.key]+=r.output*scales[j];
                    foreach(var t in r.needs)use[t.key]+=t.qty*scales[j];
                }
                bool change=false;
                for(int j=0;j<nodes.Length;j++){
                    double factor=1;
                    foreach(var t in nodes[j].needs)if(stock[t.key]<=1e-8&&use[t.key]>input[t.key]+1e-8&&use[t.key]>outgoing[t.key])
                        factor=Math.Min(factor,Math.Max(0,input[t.key]-outgoing[t.key])/(use[t.key]-outgoing[t.key]));
                    if(factor<1-1e-12&&scales[j]>0){change=true;scales[j]*=factor;}
                }
                if(!change)break;
                if(pass>nodes.Length+3)throw new ArgumentException("Split this supply network into smaller plans.");
            }
            // The first pass only shrinks rates. A blocked line may have yielded part
            // of a second input. Redistribute its spare capacity in simultaneous rounds,
            // preserving external demand and the relative shares of feasible consumers.
            for(int pass=0;pass<=2*nodes.Length+N;pass++){
                Array.Clear(remaining);
                for(int j=0;j<nodes.Length;j++){
                    var r=nodes[j];
                    canGrow[j]=scales[j]<1-1e-12&&r.needs.All(t=>t.qty<=0||stock[t.key]>1e-8||input[t.key]>use[t.key]+1e-8);
                    if(canGrow[j])foreach(var t in r.needs)remaining[t.key]+=t.qty;
                }
                bool grew=false;
                for(int j=0;j<nodes.Length;j++)if(canGrow[j]){
                    double add=1-scales[j];
                    foreach(var t in nodes[j].needs)if(t.qty>0&&stock[t.key]<=1e-8)
                        add=Math.Min(add,(input[t.key]-use[t.key])/remaining[t.key]);
                    if(add<=1e-12)continue;
                    scales[j]+=add;grew=true;
                }
                if(!grew)break;
                Array.Copy(incoming,input,N);Array.Copy(outgoing,use,N);
                for(int j=0;j<nodes.Length;j++){
                    var r=nodes[j];input[r.key]+=r.output*scales[j];
                    foreach(var t in r.needs)use[t.key]+=t.qty*scales[j];
                }
            }
            double step=hours-elapsed;
            for(int i=0;i<N;i++)if(stock[i]>1e-8&&use[i]>input[i])step=Math.Min(step,stock[i]/(use[i]-input[i]));
            for(int j=0;j<nodes.Length;j++)if(scales[j]<1-1e-8)limited[nodes[j].key]=Math.Min(limited[nodes[j].key],elapsed);
            for(int i=0;i<N;i++){
                double next=stock[i]+(input[i]-use[i])*step;
                if(next<1e-8&&use[i]>input[i])first[i]=Math.Min(first[i],elapsed+stock[i]/(use[i]-input[i]));
                double deficit=Math.Max(0,-next);
                made[i]+=step*input[i];used[i]+=step*use[i]-deficit;
                starved[i]+=deficit;stock[i]=Math.Max(0,next);
            }
            elapsed+=step;
        }
        var balances=nominal.Select((x,i)=>new Balance(x.Id,x.Stock,made[i]/hours,used[i]/hours,hours,first[i])).OrderBy(x=>x.Empty).ToList();
        var deliveries=nominal.Select((x,i)=>new Delivery(x.Id,x.Made*hours,made[i],starved[i],limited[i]))
            .Where(x=>x.Missing>.00001||x.Delivered<x.Requested-.00001).OrderBy(x=>x.FirstStop).ToList();
        return (balances,deliveries);
    }
}
