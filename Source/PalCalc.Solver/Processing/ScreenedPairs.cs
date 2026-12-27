using PalCalc.Solver.PalReference;
using PalCalc.Solver.Processing.Search;
using System.Numerics;
using static PalCalc.Solver.Processing.OpenClScreen;

namespace PalCalc.Solver.Processing;

// Preserve the original orientation of gender-sensitive pairs and the order of
// tiles. We hand the existing expander only pairs which pass the cheap tests.
internal sealed class ScreenedPairs(ReversePlan plan,PairLimits limits,int workers)
{
    internal long Rejected;
    readonly record struct Tile(int A,int EndA,int B,int EndB);
    readonly SolverStateController ctl=plan.Controller;

    internal IEnumerable<IEnumerable<(IPalReference,IPalReference)>> Chunks(ILazyCartesianProduct<IPalReference> work)
    {
        if(work is ConcatenatedLazyCartesianProduct<IPalReference> products)
        {
            foreach(var part in products.Parts)
                foreach(var chunk in Chunks(part))yield return chunk;
            yield break;
        }
        if(work is not AntiDiagonalLazyCartesianProduct<IPalReference> grid || work.Count==0)
        {
            foreach(var chunk in work.Chunks(65536))yield return chunk;
            yield break;
        }
        ParentFact[] Encode(IReadOnlyList<IPalReference> input)
        {
            var result=new ParentFact[input.Count];
            for(int i=0;i<result.Length;i++)
            {
                var p=input[i];
                result[i]=new(plan.Slot(p.Pal),p.NumTotalBreedingSteps,p.NumTotalWildPals,p.TotalCost,(int)p.Gender);
            }
            return result;
        }
        var left=Encode(grid.Left);
        var right=grid.Triangular?left:Encode(grid.Right);
        int batch=(int)Math.Clamp(work.Count/Math.Max(1,workers*2),128,65536);
        bool big=work.Count>=262144 && Math.Min(left.Length,right.Length)>=64;
        if(big && ctl.Compute!=ComputeMode.Cpu && !plan.AttemptedGpu)
        {
            plan.AttemptedGpu=true;
            try
            {
                var bench=Compare(workers,ctl.TestSoftware);
                if(bench.Verified && (ctl.Compute==ComputeMode.Gpu || UseInAuto(workers,ctl.TestSoftware,bench)))
                {
                    plan.Accelerator=Open(ctl.TestSoftware);
                    ctl.Backend=ctl.TestSoftware?"OpenCL test device":"GPU";
                }
                else ctl.Backend=bench.Verified?"CPU · benchmark":"CPU · no verified GPU";
            }
            catch(Exception){ctl.Backend="CPU · OpenCL unavailable";}
        }
        if(!big || plan.Accelerator==null)
        {
            var rows=big?RepeatRows.Create(left,right,limits,plan.Bounds,ctl):null;
            foreach(var t in grid.Tiles(batch))
                yield return Screen(new(t.A,t.EndA,t.B,t.EndB),grid,left,right,null,0,rows);
            yield break;
        }
        // One bounded staging buffer per product. The iterator that owns this
        // buffer is locked by ParallelBatchExecutor. Workers only read masks.
        var staging=new ParentFact[Tiles*FactsPerTile];
        foreach(var tiles in Split(grid).Chunk(Tiles))
        {
            if(ctl.CancellationToken.IsCancellationRequested)yield break;
            uint[] masks=null;
            if(plan.Accelerator!=null)
            {
                try
                {
                    for(int i=0;i<tiles.Length;i++)
                    {
                        var t=tiles[i];int start=i*FactsPerTile;
                        Array.Fill(staging,new ParentFact(-1,0,0,0,0),start,FactsPerTile);
                        Array.Copy(left,t.A,staging,start,t.EndA-t.A);
                        Array.Copy(right,t.B,staging,start+Side,t.EndB-t.B);
                    }
                    masks=plan.Accelerator.Evaluate(staging,tiles.Length,plan.Bounds,limits);
                    if(!plan.CheckedFirstBatch)
                    {
                        var cpu=CpuMasks(staging,tiles.Length,plan.Bounds,limits,workers);
                        if(!masks.AsSpan().SequenceEqual(cpu))throw new InvalidOperationException("Mask mismatch.");
                        plan.CheckedFirstBatch=true;
                    }
                }
                catch(Exception)
                {
                    masks=null;plan.Accelerator.Dispose();plan.Accelerator=null;
                    ctl.Backend="CPU · OpenCL fallback";
                }
            }
            for(int i=0;i<tiles.Length;i++)
                yield return Screen(tiles[i],grid,left,right,masks,i*WordsPerTile);
        }
    }

    static IEnumerable<Tile> Split(AntiDiagonalLazyCartesianProduct<IPalReference> grid)
    {
        foreach(var t in grid.Tiles(Side*Side))
        for(int a=t.A;a<t.EndA;a+=Side)
        for(int b=t.B;b<t.EndB;b+=Side)
            yield return new(a,Math.Min(t.EndA,a+Side),b,Math.Min(t.EndB,b+Side));
    }

    IEnumerable<(IPalReference,IPalReference)> Screen(Tile tile,AntiDiagonalLazyCartesianProduct<IPalReference> grid,
        ParentFact[] left,ParentFact[] right,uint[] masks,int offset,RepeatRows rows=null)
    {
        long seen=0,yielded=0;
        for(int a=tile.A;a<tile.EndA;a++)
        {
            if(ctl.CancellationToken.IsCancellationRequested)yield break;
            if(ctl.IsPaused)ctl.PauseIfRequested();
            int start=grid.Triangular?Math.Max(a,tile.B):tile.B;
            if(start>=tile.EndB)continue;
            seen+=tile.EndB-start;
            var first=grid.Left[a];
            var cached=rows?.Row(left[a]);
            if(cached!=null)
            {
                for(int word=start>>6; word<=((tile.EndB-1)>>6); word++){
                    ulong bits=cached[word];
                    while(bits!=0){
                        int b=word*64+BitOperations.TrailingZeroCount(bits);
                        bits&=bits-1;
                        if(b<start||b>=tile.EndB)continue;
                        yielded++;yield return (first,grid.Right[b]);
                    }
                }
            }
            else if(masks==null)
            {
                for(int b=start;b<tile.EndB;b++)
                    if(limits.Accept(left[a],right[b],plan.Bounds))
                    {yielded++;yield return (first,grid.Right[b]);}
            }
            else
            {
                for(int word=(start-tile.B)/32;word<Words;word++)
                {
                    uint bits=masks[offset+(a-tile.A)*Words+word];
                    while(bits!=0)
                    {
                        int b=tile.B+word*32+BitOperations.TrailingZeroCount(bits);
                        bits&=bits-1;
                        if(b<start||b>=tile.EndB)continue;
                        yielded++;yield return (first,grid.Right[b]);
                    }
                }
            }
        }
        Interlocked.Add(ref Rejected,seen-yielded);
        Interlocked.Add(ref ctl.Rejected,seen-yielded);
        if(masks!=null)Interlocked.Add(ref ctl.GpuPairs,seen);
    }
}
