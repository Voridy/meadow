using PalCalc.Model;
using PalCalc.Solver;
using PalCalc.Solver.ResultPruning;
using PalCalc.Solver.Processing;
using System.Diagnostics;
using System.Globalization;

CultureInfo.CurrentCulture=CultureInfo.InvariantCulture;
if(args.Length>0&&args[0]=="rows"){
    // Same input to both screens, no route construction or Pal data. Include the cost of building rows.
    const int width=301,side=10000;
    var random=new Random(20261223);
    var matrix=Enumerable.Range(0,width*width).Select(i=>(uint)(random.Next(8)<<16|random.Next(10))).ToArray();
    var limits=new PairLimits(width,5,3,1,0,false);
    ParentFact Row()=>new(random.Next(width),random.Next(4),0,0,1+random.Next(2));
    var common=Enumerable.Range(0,350).Select(_=>Row()).ToArray();
    var left=Enumerable.Range(0,side).Select(i=>common[i%common.Length]).ToArray();
    var right=Enumerable.Range(0,side).Select(_=>Row()).ToArray();
    long Run(bool reuse){
        var rows=reuse?RepeatRows.Create(left,right,limits,matrix,new()):null;
        long hits=0;
        foreach(var a in left){
            var mask=rows?.Row(a);
            if(mask!=null){
                foreach(var word in mask){
                    ulong bits=word;
                    while(bits!=0){
                        hits+=1+System.Numerics.BitOperations.TrailingZeroCount(bits);
                        bits&=bits-1;
                    }
                }
            }else{
                for(int i=0;i<side;i++)if(limits.Accept(a,right[i],matrix))hits+=1+(i&63);
            }
        }
        return hits;
    }
    for(int pass=0;pass<4;pass++){
        var clock=Stopwatch.StartNew();long old=Run(false);var a=clock.Elapsed.TotalMilliseconds;
        clock.Restart();long newer=Run(true);var b=clock.Elapsed.TotalMilliseconds;
        if(newer!=old)throw new InvalidOperationException();
        Console.WriteLine($"100,000,000 synthetic filter pairs  {a:F2} ms scalar  {b:F2} ms reused  checksum {old}");
    }
    return;
}
if(args.Length>0 && args[0]=="compare"){
    var result=OpenClScreen.Compare(4,args.Contains("software"),true);
    Console.WriteLine(result);
    Environment.ExitCode=result.Verified?0:1;
    return;
}
if(args.Length>0 && args[0]=="trial")
{
    Console.WriteLine(MeadowTrial.Compare(4,default,args.Contains("software")));
    return;
}
int count=args.Length>0 ? int.Parse(args[0]):32;
int workers=args.Length>1 ? int.Parse(args[1]):1;
int depth=args.Length>2 ? int.Parse(args[2]):3;
var request=MeadowTrial.Create(count,workers,depth);
var solver=new BreedingSolver();
long processed=0;
solver.StatusUpdated+=s=>processed=s.TotalWorkProcessedCount;
Console.WriteLine($"Owned {count}, workers {workers}, steps and iterations {depth}, target Wixen Noct, four passives, Special Cakes");
Console.WriteLine("run  | solver ms | allocated MiB | parent pairs | routes | best ticks | fewest steps");
#if !BASELINE
var session=new MeadowSearchSession{LimitMiB=512};
if(args.Contains("disk"))session.Disk.Configure(Path.Combine(AppContext.BaseDirectory,"bench-routes"),64,File.WriteAllBytes);
#endif
int n=args.Length>3?int.Parse(args[3]):5;
for(int i=0;i<n;i++){
    processed=0;
    using var timeout=new CancellationTokenSource(TimeSpan.FromSeconds(150));
    var control=new SolverStateController(timeout.Token)
    {
        Style=args.Contains("original")?SearchStyle.Reference:args.Contains("shortest")?SearchStyle.Shortest:SearchStyle.Full,
        Compute=args.Contains("gpu")?ComputeMode.Gpu:ComputeMode.Cpu,
        TestSoftware=args.Contains("software")
    };
    var start=GC.GetTotalAllocatedBytes(true);
    var timer=Stopwatch.StartNew();
#if BASELINE
    var answer=solver.Solve(request,control);
#else
    if(i<n-1)session.Clear();
    var answer=session.Run(solver,request,control);
#endif
    timer.Stop();
#if !BASELINE
    Console.WriteLine($"{session.Stats.Stage} · cached files {session.Disk.Stats.Count} {session.Disk.Stats.Issue}");
#endif
    var allocated=GC.GetTotalAllocatedBytes(true)-start;
    Console.WriteLine($"Mode {control.Style}, backend {control.Backend}, screened out {control.Rejected}, OpenCL pairs {control.GpuPairs}");
    if(answer.IsCanceled || answer.Results.Count==0)throw new InvalidOperationException("Benchmark did not complete.");
    Console.WriteLine($"{i,4} | {timer.Elapsed.TotalMilliseconds,9:F2} | {allocated/1048576d,13:F2} | {processed,12} | {answer.Results.Count,6} | {answer.Results.Min(r=>r.BreedingEffort.Ticks),10} | {answer.Results.Min(r=>r.NumTotalBreedingSteps),12}");
}
