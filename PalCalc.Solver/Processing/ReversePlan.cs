using PalCalc.Model;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace PalCalc.Solver.Processing;

internal enum SearchStyle { Full, Shortest, Reference }
internal enum ComputeMode { Cpu, Auto, Gpu }

// A relaxed recipe graph gives lower bounds. Dropping gender, passive and IV
// constraints can only make a recipe cheaper, so a failed bound is safe to skip.
// Keep the complete PalCalc checks on every survivor, including special recipes.
internal sealed class ReversePlan : IDisposable
{
    internal const int Infinity=65535;
    private readonly record struct Edge(int A,int B,int Child);
    private sealed class Graph
    {
        internal readonly Dictionary<Pal,int> Slots;
        internal readonly Edge[] Rows;
        internal Graph(PalBreedingDB db)
        {
            Slots=db.BreedingByParent.Keys.Select((p,i)=>(p,i)).ToDictionary(k=>k.p,k=>k.i);
            Rows=db.Breeding.Select(r=>new Edge(Slots[r.Parent1.Pal],Slots[r.Parent2.Pal],Slots[r.Child])).ToArray();
        }
    }
    static readonly ConditionalWeakTable<PalBreedingDB,Lazy<Graph>> graphs=new();
    readonly Graph graph;
    internal readonly uint[] Bounds;
    internal readonly int Width;
    internal readonly int Minimum;
    internal int Slot(Pal p)=>graph.Slots[p];
    internal readonly SolverStateController Controller;
    internal OpenClScreen Accelerator;
    internal bool AttemptedGpu,CheckedFirstBatch;
    public void Dispose()=>Accelerator?.Dispose();

    internal ReversePlan(BreedingSolverRequest request,SolverStateController controller)
    {
        Controller=controller;
        var s=request.Settings;
        graph=s.BreedingDB.IsEmbedded?graphs.GetValue(s.BreedingDB,static db=>new(()=>new(db))).Value:new Graph(s.BreedingDB);
        Width=graph.Slots.Count;
        int target=Slot(request.CapturedTarget.Pal);
        var blocked=new bool[Width];
        foreach(var p in s.BannedBredPals)
            if(graph.Slots.TryGetValue(p,out int v)&&v!=target)blocked[v]=true;
        var cost=Enumerable.Repeat(Infinity,Width).ToArray();
        foreach(var p in s.OwnedPals)
            if(graph.Slots.TryGetValue(p.Pal,out int v))cost[v]=0;
        if(s.MaxWildPals>0)foreach(var p in s.AllowedWildPals)
            if(graph.Slots.TryGetValue(p,out int v) && v!=target)cost[v]=0;

        // Minimum tree cost from the available species, counting both subtrees.
        // A banned offspring can still be used as a parent if already owned.
        bool changed;
        do
        {
            controller.PauseIfRequested();
            if(controller.CancellationToken.IsCancellationRequested)break;
            changed=false;
            foreach(var e in graph.Rows)
            {
                int n=cost[e.A]+cost[e.B]+1;
                if(n>=cost[e.Child]||blocked[e.Child])continue;
                cost[e.Child]=n;changed=true;
            }
        }while(changed);
        Minimum=cost[target];

        // Traverse backwards. Following a single edge costs one breeding plus
        // the least work needed to supply the partner on its other side.
        var remaining=Enumerable.Repeat(Infinity,Width).ToArray();
        var generations=Enumerable.Repeat(Infinity,Width).ToArray();
        remaining[target]=generations[target]=0;
        do
        {
            controller.PauseIfRequested();
            if(controller.CancellationToken.IsCancellationRequested)break;
            changed=false;
            foreach(var e in graph.Rows)
            {
                if(blocked[e.Child]||generations[e.Child]==Infinity)continue;
                Relax(e.A,e.B,e.Child);
                Relax(e.B,e.A,e.Child);
            }
        }while(changed);
        void Relax(int a,int b,int child)
        {
            if(cost[b]==Infinity)return;
            int n=remaining[child]+cost[b]+1;
            int d=generations[child]+1;
            if(n<remaining[a]){remaining[a]=n;changed=true;}
            if(d<generations[a]){generations[a]=d;changed=true;}
        }

        Bounds=new uint[Width*Width];
        Array.Fill(Bounds,uint.MaxValue);
        foreach(var e in graph.Rows)
        {
            if(blocked[e.Child])continue;
            int offset=e.A*Width+e.B;
            uint old=Bounds[offset];
            // For gender-dependent recipes each minimum is independent.
            // This may admit extra pairs but never rejects a legal alternative.
            uint best=Math.Min(old&65535u,(uint)remaining[e.Child]) |
                (Math.Min(old>>16,(uint)generations[e.Child])<<16);
            Bounds[offset]=Bounds[e.B*Width+e.A]=best;
        }
    }
}

// Same five 32-bit fields on the managed and OpenCL sides.
[StructLayout(LayoutKind.Sequential)]
internal readonly record struct ParentFact(int Species,int Steps,int Wild,int Cost,int Gender);
internal readonly record struct PairLimits(int Width,int Steps,int Depth,int Wild,int Cost,bool ReverseGender)
{
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal bool Accept(in ParentFact a,in ParentFact b,uint[] bounds)
    {
        int remaining=Steps-1-a.Steps-b.Steps;
        if(remaining<0||a.Wild+b.Wild>Wild||a.Cost+b.Cost>Cost||
            (!ReverseGender && a.Gender!=(int)PalGender.WILDCARD && a.Gender==b.Gender))return false;
        uint v=bounds[a.Species*Width+b.Species];
        return (v&65535u)<=remaining && (v>>16)<=Depth;
    }
}
