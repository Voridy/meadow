namespace PalCalc.Solver.Processing;

// Different histories (including different skills and IVs) often have identical cheap constraints.
// Cache only the boolean screen for that row. The original expander still sees each surviving pair,
// with its original identities, in the same order. These bitsets never get written to disk.
internal sealed class RepeatRows
{
    const int Bits=4*1024*1024*8;
    readonly Dictionary<ParentFact,Lazy<ulong[]>> rows=new();
    public ulong[] Row(ParentFact left)=>rows.TryGetValue(left,out var row)?row.Value:null;
    public static RepeatRows Create(ParentFact[] left,ParentFact[] right,PairLimits limits,uint[] bounds,SolverStateController ctl){
        int words=(right.Length+63)>>6;
        if(words==0||left.Length<256||words>Bits/64)return null;
        int capacity=Math.Min(2048,Bits/64/words);
        var counts=new Dictionary<ParentFact,int>();
        foreach(var fact in left){
            if(counts.TryGetValue(fact,out int v))counts[fact]=v+1;
            else if(counts.Count<8192)counts.Add(fact,1);
        }
        var result=new RepeatRows();
        foreach(var (key,n) in counts.Where(x=>x.Value>=12).OrderByDescending(x=>x.Value).Take(capacity)){
            // A Lazy publishes only complete rows to workers processing neighboring tiles.
            result.rows.Add(key,new Lazy<ulong[]>(()=>{
                var mask=new ulong[words];
                for(int i=0;i<right.Length;i++){
                    if((i&4095)==0){
                        if(ctl.CancellationToken.IsCancellationRequested)return null;
                        if(ctl.IsPaused)ctl.PauseIfRequested();
                    }
                    if(limits.Accept(key,right[i],bounds))mask[i>>6]|=1UL<<(i&63);
                }
                return mask;
            }));
        }
        return result.rows.Count==0?null:result;
    }
}
