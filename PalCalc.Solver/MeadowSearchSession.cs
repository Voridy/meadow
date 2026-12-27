using System.Diagnostics;
using System.Runtime.CompilerServices;
using PalCalc.Model;
using PalCalc.Solver.Processing;
using PalCalc.Solver.ResultPruning;

namespace PalCalc.Solver;

// Scope result reuse to the desktop planner. The public solver and user-supplied
// pruning rules retain their normal fresh-run behaviour. Only the read-only
// output stage sees cached graphs. We never retain a live search frontier.
internal sealed class MeadowSearchSession
{
    private sealed class Token
    {
        static long next;
        public readonly long Number=Interlocked.Increment(ref next);
    }
    private static readonly ConditionalWeakTable<object,Token> tokens=new();
    private static long Id(object x)=>x==null?0:tokens.GetValue(x,static _=>new()).Number;
    internal sealed class Key(byte[] bytes):IEquatable<Key>
    {
        readonly byte[] data=bytes;
        readonly int hash=Hash(bytes);
        static int Hash(byte[] bytes){var h=new HashCode();h.AddBytes(bytes);return h.ToHashCode();}
        public int Size=>data.Length;
        internal byte[] Digest()=>System.Security.Cryptography.SHA256.HashData(data);
        public override int GetHashCode()=>hash;
        public bool Equals(Key other)=>other!=null && hash==other.hash && data.AsSpan().SequenceEqual(other.data);
        public override bool Equals(object obj)=>obj is Key k && Equals(k);
    }
    internal static Key KeyOf(BreedingSolverRequest request,SearchStyle style=SearchStyle.Reference,ComputeMode mode=ComputeMode.Cpu,bool stable=false)
    {
        using var ms=new MemoryStream();
        using var w=new BinaryWriter(ms);
        void Text(string s){w.Write(s!=null);if(s!=null)w.Write(s);}
        void Identity(object obj)
        {
            if(!stable){w.Write(Id(obj));return;}
            Text(obj switch
            {
                null=>null,Pal p=>p.InternalName,ActiveSkill a=>a.InternalName,
                PassiveSkill t=>t.InternalName,PalInstance instance=>instance.PalInstanceId?.ToString(),
                _=>throw new InvalidDataException()
            });
        }
        void Objects<T>(IReadOnlyList<T> seq) where T:class
        {
            w.Write(seq?.Count??-1);
            if(seq!=null)foreach(var item in seq)Identity(item);
        }
        w.Write((int)style);w.Write((int)mode);
        var s=request.Settings;
        var t=request.CapturedTarget;
        var g=s.GameSettings;
        // Include identity as well as mutable data. Reloading the same world
        // can replace a Pal at the same slot with a different individual.
        if(stable)
        {
            w.Write(typeof(BreedingSolver).Module.ModuleVersionId.ToByteArray());
            w.Write(typeof(Pal).Module.ModuleVersionId.ToByteArray());
        }
        else {w.Write(Id(s.DB));w.Write(Id(s.BreedingDB));w.Write(Id(s.DB.BreedingMechanics));}
        Text(s.DB.Version);
        Identity(t.Pal);w.Write((int)t.RequiredGender);
        w.Write(t.IV_HP);w.Write(t.IV_Attack);w.Write(t.IV_Defense);
        Objects(t.RequiredPassives);Objects(t.OptionalPassives);Objects(t.RequiredAttacks);
        w.Write(s.MaxBreedingSteps);w.Write(s.MaxSolverIterations);w.Write(s.MaxWildPals);
        w.Write(s.MaxThreads);w.Write(s.MaxEffort.Ticks);w.Write(s.MaxSurgeryCost);w.Write(s.RequireNewCopy);
        w.Write(s.MaxInputIrrelevantPassives);w.Write(s.MaxBredIrrelevantPassives);
        w.Write(s.UseGenderReversers);w.Write(s.SkipSurgeryPassivesDuringSearch);
        w.Write((int)s.SpecialCakePolicy);w.Write(s.TrainPals);
        Objects(s.AllowedWildPals);Objects(s.BannedBredPals);Objects(s.SurgeryPassives);
        w.Write(g.BreedingTime.Ticks);w.Write(g.MassiveEggIncubationTime.Ticks);
        w.Write(g.MultipleBreedingFarms);w.Write(g.MultipleIncubators);w.Write(g.PlayerPartySize);
        w.Write(g.LocationTypeGridWidths.Count);
        foreach(var (k,v) in g.LocationTypeGridWidths){w.Write((int)k);w.Write(v);}
        w.Write(g.LocationTypeGridHeights.Count);
        foreach(var (k,v) in g.LocationTypeGridHeights){w.Write((int)k);w.Write(v.HasValue);w.Write(v.GetValueOrDefault());}
        w.Write(s.OwnedPals.Count);
        foreach(var pal in s.OwnedPals)
        {
            Identity(pal);Identity(pal.Pal);w.Write(pal.Rank);w.Write(pal.Level);
            Text(pal.OwnerPlayerId);Text(pal.NickName);Text(pal.ExternalStorageContainerId);
            w.Write(pal.Location!=null);
            if(pal.Location!=null){Text(pal.Location.ContainerId);w.Write((int)pal.Location.Type);w.Write(pal.Location.Index);}
            w.Write((int)pal.Gender);w.Write(pal.IsOnExpedition);w.Write(pal.IV_HP);w.Write(pal.IV_Shot);
            w.Write(pal.IV_Defense);w.Write(pal.IV_Melee);
            Objects(pal.PassiveSkills);Objects(pal.ActiveSkills);Objects(pal.EquippedActiveSkills);
        }
        return new(ms.ToArray());
    }

    internal readonly PersistentRoutes Disk=new();
    private readonly object gate=new();
    private sealed record Entry(Key Key,BreedingSolverResult Result,long Charge);
    readonly LinkedList<Entry> lru=new();
    readonly Dictionary<Key,LinkedListNode<Entry>> map=new();
    long budget,charge,generation,hits,misses;
    const long MiB=1024L*1024;
    internal int LimitMiB
    {
        get {lock(gate)return (int)(budget/MiB);}
        set {lock(gate){budget=Math.Clamp(value,0,32768)*MiB;generation++;Trim(0);}}
    }
    internal (long Bytes,int Count,long Hits,long Misses) Cache
    {
        get {lock(gate)return (charge,map.Count,hits,misses);}
    }
    internal void Clear()
    {
        lock(gate){generation++;charge=hits=misses=0;lru.Clear();map.Clear();}
    }
    void Trim(long incoming)
    {
        while(lru.Last!=null && (charge+incoming>budget || (incoming>0 && map.Count>=128)))
        {
            var oldest=lru.Last.Value;
            lru.RemoveLast();map.Remove(oldest.Key);charge-=oldest.Charge;
        }
    }
    internal sealed record Statistics(bool Running,bool Hit,bool Cancelled,long Pairs,TimeSpan Elapsed,
        long Allocated,int Gen0,int Gen2,int Workers,int Routes,double CpuPercent,long WorkingSet,string Stage,long Rejected,long GpuPairs,string Backend,int StepBudget);
    private volatile Statistics stats;
    internal Statistics Stats=>stats;
    internal BreedingSolverResult Run(BreedingSolver solver,BreedingSolverRequest request,SolverStateController controller)
    {
        controller.ResetMetrics();
        var start=Stopwatch.StartNew();
        using var process=Process.GetCurrentProcess();
        var cpu=process.TotalProcessorTime;
        long allocated=GC.GetTotalAllocatedBytes(false);
        int gen0=GC.CollectionCount(0), gen2=GC.CollectionCount(2);
        int step=-1;
        long pairs=0,prior=0;
        var observed=new object();
        void Snapshot(string stage,bool running=true,bool hit=false,int routes=0)
        {
            process.Refresh();
            var elapsed=start.Elapsed;
            var utilization=(process.TotalProcessorTime-cpu).TotalSeconds/Math.Max(0.001,elapsed.TotalSeconds)/Environment.ProcessorCount;
            stats=new(running,hit,controller.CancellationToken.IsCancellationRequested,pairs,elapsed,
                Math.Max(0,GC.GetTotalAllocatedBytes(false)-allocated),GC.CollectionCount(0)-gen0,GC.CollectionCount(2)-gen2,
                request.Settings.MaxThreads,routes,Math.Clamp(100*utilization,0,100),process.WorkingSet64,stage,controller.Rejected,controller.GpuPairs,controller.Backend,controller.ActiveBudget);
        }
        void Observe(SolverStatus s)
        {
            lock(observed)
            {
                if(s.CurrentPhase==SolverPhase.Breeding)
                {
                    if(s.CurrentStepIndex!=step){step=s.CurrentStepIndex;prior=s.TotalWorkProcessedCount;}
                    pairs=Math.Max(pairs,prior+s.WorkProcessedCount);
                }
                else {pairs=s.TotalWorkProcessedCount;if(s.CurrentPhase==SolverPhase.Initializing)step=-1;}
                Snapshot(s.IsPaused?"Paused":s.CurrentPhase.ToString());
            }
        }
        long epoch;
        bool reuse,memory;
        lock(gate){epoch=generation;memory=budget>0;reuse=request.Settings.BreedingDB.IsEmbedded &&
            ReferenceEquals(request.Settings.ResultPruning,ResultPruningPolicy.Default);}
        try
        {
            controller.PauseIfRequested();
            controller.CancellationToken.ThrowIfCancellationRequested();
            var key=reuse && memory?KeyOf(request,controller.Style,controller.Compute):null;
            if(key!=null)lock(gate)
            {
                if(map.TryGetValue(key,out var node))
                {
                    controller.CancellationToken.ThrowIfCancellationRequested();
                    lru.Remove(node);lru.AddFirst(node);hits++;
                    var answer=node.Value.Result;
                    Snapshot("RAM hit",false,true,answer.Results.Count);
                    return answer;
                }
                misses++;
            }
            long ticket=reuse?Disk.Ticket:-1;
            var hash=ticket>=0 ? KeyOf(request,controller.Style,controller.Compute,true).Digest() : null;
            var cached=hash==null ? null : Disk.TryGet(ticket,hash,request);
            controller.CancellationToken.ThrowIfCancellationRequested();
            solver.StatusUpdated+=Observe;
            var result=cached??solver.Solve(request,controller);
            if(cached==null && hash!=null && !result.IsCanceled)
                Disk.Put(ticket,hash,request,result,controller.CancellationToken);
            if(key!=null && !result.IsCanceled && !controller.CancellationToken.IsCancellationRequested)
            {
                // Conservative charge, independent of how many nodes are shared.
                long bytes=key.Size+4096L+request.Settings.OwnedPals.Count*1024L;
                foreach(var root in result.Results)
                    bytes+=8192L*(1+2L*Math.Max(0,root.NumTotalBreedingSteps));
                lock(gate)
                {
                    if(epoch==generation && bytes<=budget && !map.ContainsKey(key) && !controller.CancellationToken.IsCancellationRequested)
                    {
                        Trim(bytes);
                        map.Add(key,lru.AddFirst(new Entry(key,result,bytes)));
                        charge+=bytes;
                    }
                }
            }
            Snapshot(result.IsCanceled?"Cancelled":cached!=null?"Disk hit":"Complete",false,cached!=null,result.Results.Count);
            return result;
        }
        catch
        {
            Snapshot(controller.CancellationToken.IsCancellationRequested?"Cancelled":"Stopped",false);
            throw;
        }
        finally{solver.StatusUpdated-=Observe;}
    }
}
