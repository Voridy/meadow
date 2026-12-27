using PalCalc.Model;
using PalCalc.Solver.ResultPruning;
using System.Diagnostics;

namespace PalCalc.Solver.Processing;

// One reproducible fixture shared by the desktop and command-line tests.
// The live player roster and both caches are kept out of these comparisons.
internal static class MeadowTrial
{
    internal static BreedingSolverRequest Create(int count,int workers,int depth)
    {
        var db=PalDB.LoadEmbedded();
        var recipes=PalBreedingDB.LoadEmbedded(db);
        var parents= new List<PalInstance>();
        var traits=new[]{"Artisan","Swift","Runner","Serious"}.Select(name=>db.PassiveSkills.First(p=>p.Name==name)).ToList();
        var species=new[]{"Katress","Wixen","Cattiva","Lamball","Chikipi","Foxparks","Tanzee","Chillet","Anubis","Jormuntide","Rushoar","Melpaca","Pengullet","Sparkit","Fuack","Gumoss","Teafant","Nitewing","Daedream","Vixy","Lifmunk","Depresso","Hoocrates","Daedream","Relaxaurus","Fuddler","Rooby","Mossanda","Vanwyrm","Direhowl","Bushi","Dumud"};
        for(int i=0;i<count;i++){
            parents.Add(new PalInstance{
                OwnerPlayerId="synthetic",Pal=db.PalsById.Values.First(p=>p.Name==species[i%species.Length]),
                Gender=i%2==0?PalGender.MALE:PalGender.FEMALE,
                Level=1+i%60,Location=new PalLocation{Index=i,ContainerId="bench",Type=LocationType.Palbox},
                PassiveSkills=i<2?[traits[i*2],traits[i*2+1]]:[traits[(i+i/5)%4]],
                IV_HP=10+i%91,IV_Shot=44,IV_Defense=76,ActiveSkills=[],EquippedActiveSkills=[]
            });
        }
        var settings=new BreedingSolverSettings(db,recipes,new GameSettings(),parents,ResultPruningPolicy.Default,depth,depth,0,[],[],4,1,TimeSpan.MaxValue,workers,0,[],false,false,SpecialCakePolicy.AttacksAndPassives,true);
        return new BreedingSolverRequest(new PalSpecifier{Pal="Wixen Noct".ToPal(db),RequiredPassives=traits},settings);
    }

    internal static string Compare(int workers,CancellationToken token,bool software=false)
    {
        workers=Math.Clamp(workers,1,Environment.ProcessorCount);
        var filter=OpenClScreen.Compare(workers,software,true);
        if(!filter.Verified)return filter.ToString();
        OpenClScreen.ReportTrial(workers,software,false);
        using var timeout=CancellationTokenSource.CreateLinkedTokenSource(token);
        timeout.CancelAfter(TimeSpan.FromSeconds(60));
        var request=Create(32,workers,4);
        (double ms,long ticks,int steps,long processed) Measure(ComputeMode mode)
        {
            timeout.Token.ThrowIfCancellationRequested();
            var control=new SolverStateController(timeout.Token){Style=SearchStyle.Full,Compute=mode,TestSoftware=software};
            var timer=Stopwatch.StartNew();
            var answer=new BreedingSolver().Solve(request,control);
            timer.Stop();
            timeout.Token.ThrowIfCancellationRequested();
            if(answer.IsCanceled || answer.Results.Count==0)throw new InvalidDataException();
            return (timer.Elapsed.TotalMilliseconds,answer.Results.Min(r=>r.BreedingEffort.Ticks),
                answer.Results.Min(r=>r.NumTotalBreedingSteps),control.GpuPairs);
        }
        var cpu=new double[3];var gpu=new double[3];
        for(int i=-1;i<3;i++)
        {
            var first=Measure(i%2==0?ComputeMode.Cpu:ComputeMode.Gpu);
            var second=Measure(i%2==0?ComputeMode.Gpu:ComputeMode.Cpu);
            var (a,b)=i%2==0?(first,second):(second,first);
            if(b.processed==0||a.ticks!=b.ticks||a.steps!=b.steps)
                return filter+"\nFull search comparison failed. Auto will use CPU.";
            if(i>=0){cpu[i]=a.ms;gpu[i]=b.ms;}
        }
        Array.Sort(cpu);Array.Sort(gpu);
        bool faster=filter.Faster && gpu[1]<cpu[1]*0.95;
        OpenClScreen.ReportTrial(workers,software,faster);
        return filter+$"\nWixen Noct  ·  32 parents  ·  median of 3 solves\nCPU  {cpu[1]:N0} ms     OpenCL  {gpu[1]:N0} ms"+
            "\nBest effort and fewest steps matched. Auto will use "+(faster?"OpenCL.":"CPU.");
    }
}
