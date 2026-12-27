using PalCalc.Model;
using System.Runtime.CompilerServices;

namespace PalCalc.Solver.Processing;

// Keep all gender-specific results, in their original order. Compact the
// immutable embedded database only. Tests and custom databases can be mutable.
internal sealed class SpeciesMatrix
{
    private static readonly ConditionalWeakTable<PalBreedingDB,Lazy<SpeciesMatrix>> tables=new();
    internal static SpeciesMatrix For(PalBreedingDB db) =>
        db.IsEmbedded ? tables.GetValue(db,static d=>new(()=>new(d))).Value : new(db);
    readonly PalBreedingDB db;
    readonly int[] slots;
    readonly BreedingResult[][] results;
    readonly int[] distance;
    readonly int width;
    static int Tag(Pal p)=>p.Id.PalDexNo*2+(p.Id.IsVariant?1:0);
    private SpeciesMatrix(PalBreedingDB db)
    {
        this.db=db;
        if(!db.IsEmbedded)return;
        var species=db.BreedingByParent.Keys.ToArray();
        if(species.Length==0 || species.Length>1024 || species.Any(p=>(uint)Tag(p)>65535))return;
        width=species.Length;
        slots=new int[species.Max(Tag)+1];
        Array.Fill(slots,-1);
        for(int i=0;i<width;i++)slots[Tag(species[i])]=i;
        results=new BreedingResult[width*width][];
        distance=new int[width*width];
        Array.Fill(distance,-1);
        for(int i=0;i<width;i++)
        {
            foreach(var (other,children) in db.BreedingByParent[species[i]])
                if(Slot(other) is int k && k>=0)results[i*width+k]=children;
            if(!db.MinBreedingSteps.TryGetValue(species[i],out var steps))continue;
            foreach(var (child,n) in steps)
                if(Slot(child) is int k && k>=0)distance[i*width+k]=n;
        }
    }
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    int Slot(Pal p)
    {
        int t=Tag(p);
        return slots!=null && (uint)t<(uint)slots.Length ? slots[t] : -1;
    }
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal BreedingResult[] Children(Pal a,Pal b)
    {
        int x=Slot(a),y=Slot(b);
        if((x|y)>=0 && results[x*width+y] is { } row)return row;
        return db.BreedingByParent[a][b];
    }
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal int Distance(Pal child,Pal target)
    {
        int x=Slot(child),y=Slot(target);
        if((x|y)>=0)
        {
            int n=distance[x*width+y];
            if(n>=0)return n;
        }
        return db.MinBreedingSteps[child][target];
    }
}
