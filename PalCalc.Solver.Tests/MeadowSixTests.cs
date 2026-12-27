using Meadow;
using PalCalc.Model;
using PalCalc.Solver.Processing;
using PalCalc.Solver.Processing.Search;
using PalCalc.Solver.PalReference;
using PalCalc.Solver.PalReference.Properties;
using PalCalc.SaveReader.SaveFile;
using static PalCalc.Solver.Tests.SolverTestScenario;
using static PalCalc.Model.PalGender;
namespace PalCalc.Solver.Tests;

[TestClass]
public class MeadowSixTests
{
    static BreedingSolverRequest Job(int steps=2,PalGender gender=FEMALE,bool reverse=false)
    {
        var a=Owned("Katress",MALE);a.Location.Index=2;
        var b=Owned("Wixen",gender);b.Location.Index=3;
        return new(new PalSpecifier{Pal="Wixen Noct".ToPal(DB)},SolverTestScenario.Solver(
            [a,b],maxBreedingSteps:steps,maxSolverIterations:steps,useGenderReversers:reverse).Settings);
    }
    static BreedingSolverResult Run(BreedingSolverRequest request,SearchStyle style)=>new BreedingSolver().Solve(request,new(){Style=style});
    static void Same(BreedingSolverResult first,BreedingSolverResult second)
    {
        Assert.IsFalse(first.IsCanceled||second.IsCanceled);
        CollectionAssert.AreEquivalent(Signatures(first.Results).ToArray(),Signatures(second.Results).ToArray());
        CollectionAssert.AreEquivalent(first.Results.Select(r=>(r.ExpectedSpecialCakes,r.NumTotalEggs,r.TotalRequiredLevels)).ToArray(),
            second.Results.Select(r=>(r.ExpectedSpecialCakes,r.NumTotalEggs,r.TotalRequiredLevels)).ToArray());
    }
    static void Roundtrip(BreedingSolverRequest request,BreedingSolverResult result)
    {
        Assert.IsTrue(result.Results.Count>0);
        Same(result,RouteCodec.Decode(request,RouteCodec.Encode(request,result)));
    }
    [TestMethod] public void DirectAndGenderReverserParity()
    {
        foreach(var g in new[]{MALE,FEMALE})
        foreach(bool flip in new[]{true,false})
        {
            var q=Job(1,g,flip);
            var original=Run(q,SearchStyle.Reference);
            Same(original,Run(q,SearchStyle.Full));
            Same(original,Run(q,SearchStyle.Shortest));
            Assert.AreEqual(g==FEMALE||flip,original.Results.Count!=0);
            if(original.Results.Count>0)Roundtrip(q,original);
        }
    }
    [TestMethod] public void ZeroBreedingAndMissingSpecies()
    {
        var q=Job(3);
        var target=new PalSpecifier{Pal="Katress".ToPal(DB)};
        var owned=new BreedingSolverRequest(target,q.Settings);
        var c=new SolverStateController{Style=SearchStyle.Shortest};
        var answer=new BreedingSolver().Solve(owned,c);
        Assert.AreEqual(0,c.ActiveBudget);Assert.AreEqual(0,answer.Results.Single().NumTotalBreedingSteps);
        Roundtrip(owned,answer);
        var impossible=new BreedingSolverRequest(new PalSpecifier{Pal="Jetragon".ToPal(DB)},q.Settings);
        using var plan=new ReversePlan(impossible,new());
        Assert.AreEqual(ReversePlan.Infinity,plan.Minimum);
        Assert.AreEqual(0,Run(impossible,SearchStyle.Full).Results.Count);
        Assert.AreEqual(0,Run(impossible,SearchStyle.Shortest).Results.Count);
    }
    [TestMethod] public void TwoStepRecipeAndBannedChild()
    {
        var db=PalBreedingDB.LoadEmbedded(DB);
        var wixen="Wixen".ToPal(DB);var katress="Katress".ToPal(DB);
        var pair=db.Breeding.First(x=>x.Child==wixen&&x.Parent1.Pal!=wixen&&x.Parent2.Pal!=wixen&&
            x.Parent1.Pal!=katress&&x.Parent2.Pal!=katress&&x.Parent1.Pal!=x.Parent2.Pal&&
            x.Parent1.Pal.Name!="Wixen Noct"&&x.Parent2.Pal.Name!="Wixen Noct");
        var roster=new[]{Owned(pair.Parent1.Pal.Name,MALE),Owned(pair.Parent2.Pal.Name,FEMALE),Owned("Katress",MALE)};
        foreach(bool blocked in new[]{false,true})
        {
            var setup=SolverTestScenario.Solver(roster,maxBreedingSteps:2,maxSolverIterations:2,useGenderReversers:true,bannedBredPals:blocked?[wixen]:[]);
            var q=new BreedingSolverRequest(new PalSpecifier{Pal="Wixen Noct".ToPal(DB)},setup.Settings);
            var expected=Run(q,SearchStyle.Reference);
            var actual=Run(q,SearchStyle.Full);
            Same(expected,actual);Same(expected,Run(q,SearchStyle.Shortest));
            if(blocked)Assert.AreEqual(0,actual.Results.Count);
            else{Assert.AreEqual(2,actual.Results.Min(r=>r.NumTotalBreedingSteps));Roundtrip(q,actual);}
        }
    }
    [TestMethod] public void ShortestMustWidenPastUnqualifiedOwnedTarget()
    {
        var artisan=DB.PassiveSkills.First(p=>p.Name=="Artisan");
        var q=new BreedingSolverRequest(new PalSpecifier{Pal="Wixen Noct".ToPal(DB),RequiredPassives=[artisan]},
            SolverTestScenario.Solver([Owned("Wixen Noct",MALE),Owned("Wixen",FEMALE,[artisan]),Owned("Katress",MALE)]).Settings);
        using var plan=new ReversePlan(q,new());
        Assert.AreEqual(0,plan.Minimum);
        var results=Run(q,SearchStyle.Shortest);
        Assert.IsTrue(results.Results.Count>0 && results.Results.All(p=>p.NumTotalBreedingSteps==1));
        Roundtrip(q,results);
    }
    [TestMethod] public void WildGenderAndSurgeryRoundtrip()
    {
        var target=new PalSpecifier{Pal="Wixen Noct".ToPal(DB)};
        var q=new BreedingSolverRequest(target,SolverTestScenario.Solver([Owned("Katress",MALE)],maxBreedingSteps:1,maxSolverIterations:1,
            maxWildPals:1,allowedWildPals:["Wixen".ToPal(DB)]).Settings);
        var full=Run(q,SearchStyle.Full);
        Same(Run(q,SearchStyle.Reference),full);Roundtrip(q,full);
        var passive=DB.PassiveSkills.First(p=>p.SurgeryCost>0);
        var input=Job(1);
        var owned=new OwnedPalReference(input.Settings.OwnedPals[0],[],default,AttackProfile.Inactive);
        var surgery=new SurgeryTablePalReference(owned,[new AddPassiveSurgeryOperation(passive)]);
        var ownJob=new BreedingSolverRequest(new PalSpecifier{Pal=owned.Pal},input.Settings);
        Roundtrip(ownJob,new([surgery],false));
    }
    [TestMethod] public void AttackAndCakeRecordsSurviveDisk()
    {
        var q=Job(1);
        var attack=DB.ActiveSkills.First(a=>a.CanInherit&&!q.Target.Pal.Level1ActiveSkills(DB).Contains(a));
        var trait=DB.PassiveSkills.First(p=>p.Name=="Artisan");
        q.Settings.OwnedPals[0].ActiveSkills=[attack];q.Settings.OwnedPals[0].PassiveSkills=[trait];
        q.Settings.OwnedPals[1].ActiveSkills=[DB.ActiveSkills.First(a=>!a.CanInherit)];
        var setup=SolverTestScenario.Solver(q.Settings.OwnedPals,maxBreedingSteps:1,maxSolverIterations:1,specialCakePolicy:SpecialCakePolicy.AttacksAndPassives);
        var target=new PalSpecifier{Pal=q.Target.Pal,RequiredAttacks=[attack],RequiredPassives=[trait]};
        var request=new BreedingSolverRequest(target,setup.Settings);
        var answer=Run(request,SearchStyle.Full);
        Same(Run(request,SearchStyle.Reference),answer);
        Roundtrip(request,answer);
        var loaded=RouteCodec.Decode(request,RouteCodec.Encode(request,answer));
        Assert.IsTrue(loaded.Results.OfType<BredPalReference>().Any(b=>b.MaterializedAttackInheritance.ChildLearnedAttacks.Contains(attack)));
    }
    [TestMethod] public void DiskRebindsOwnedAndInvalidates()
    {
        var root=Directory.CreateTempSubdirectory();
        try
        {
            var session=new MeadowSearchSession();
            session.Disk.Configure(root.FullName,1,DiskBudget.WriteBytes);
            var first=session.Run(new(),Job(1),new());
            Assert.AreEqual(1,session.Disk.Stats.Count,session.Disk.Stats.Issue);
            var next=new MeadowSearchSession();
            next.Disk.Configure(root.FullName,1,DiskBudget.WriteBytes);
            var q=Job(1);
            var loaded=next.Run(new(),q,new());
            Assert.AreEqual("Disk hit",next.Stats.Stage,next.Disk.Stats.Issue);
            Same(first,loaded);
            var pair=(BredPalReference)loaded.Results.First();
            foreach(var child in new[]{pair.Parent1,pair.Parent2}.Cast<OwnedPalReference>())
                Assert.IsTrue(q.Settings.OwnedPals.Any(o=>ReferenceEquals(o,child.UnderlyingInstance)));
            q.Settings.OwnedPals[0].Location.Index++;
            next.Run(new(),q,new());Assert.IsFalse(next.Stats.Hit);
            next.Run(new(),q,new(){Style=SearchStyle.Full});Assert.IsFalse(next.Stats.Hit);
            q.Settings.GameSettings.BreedingTime=TimeSpan.FromSeconds(4);
            next.Run(new(),q,new());Assert.IsFalse(next.Stats.Hit);
            next.Run(new(),Job(1,MALE),new());Assert.IsFalse(next.Stats.Hit);
            next.Disk.Clear();Assert.AreEqual(0,root.GetFiles().Length);
        }
        finally{root.Delete(true);}
    }
    [TestMethod] public void CorruptionCancellationAndWriteFailureFallBack()
    {
        var root=Directory.CreateTempSubdirectory();
        try
        {
            var session=new MeadowSearchSession();
            session.Disk.Configure(root.FullName,1,DiskBudget.WriteBytes);
            var q=Job(1);var result=session.Run(new(),q,new());
            var file=root.GetFiles().Single();
            var data=File.ReadAllBytes(file.FullName);data[^1]^=1;
            File.WriteAllBytes(file.FullName,data);
            Same(result,session.Run(new(),q,new()));Assert.IsFalse(session.Stats.Hit);
            Same(result,session.Run(new(),q,new()));Assert.IsTrue(session.Stats.Hit);
            session.Disk.Clear();
            using var cts=new CancellationTokenSource();
            var solver=new BreedingSolver();solver.StatusUpdated+=_=>cts.Cancel();
            Assert.IsTrue(session.Run(solver,q,new(cts.Token){Style=SearchStyle.Full}).IsCanceled);
            Assert.AreEqual(0,root.GetFiles().Length);
            session.Disk.Configure(root.FullName,1,(_,_)=>throw new IOException("storage full"));
            Same(result,session.Run(new(),q,new()));Assert.IsNotNull(session.Disk.Stats.Issue);
            session.Disk.Configure(root.FullName,0,DiskBudget.WriteBytes);
            Same(result,session.Run(new(),q,new()));Assert.AreEqual(0,root.GetFiles().Length);
        }
        finally{root.Delete(true);}
    }
    [TestMethod] public void QuotaAndClearProtectOtherFiles()
    {
        var root=Directory.CreateTempSubdirectory();
        try
        {
            for(int i=0;i<6;i++)File.WriteAllBytes(Path.Combine(root.FullName,i.ToString("X64")+".route"),new byte[260000]);
            File.WriteAllText(Path.Combine(root.FullName,"notes.route"),"unrelated");
            var cache=new PersistentRoutes();
            cache.Configure(root.FullName,1,DiskBudget.WriteBytes);
            Assert.IsTrue(cache.Stats.Bytes<=1048576 && cache.Stats.Count==4);
            cache.Clear();Assert.AreEqual("notes.route",root.GetFiles().Single().Name);
        }
        finally{root.Delete(true);}
    }
    [TestMethod] public void IncrementalReadsReparseChangedFilesAndDiscardFailedStages()
    {
        var root=Directory.CreateTempSubdirectory();
        try
        {
            string world=Path.Combine(root.FullName,"Level.sav"),player=Path.Combine(root.FullName,"p.sav");
            File.WriteAllText(world,"A");File.WriteAllText(player,"B");
            var stage=new IncrementalSaveParts();
            string Read(string f)=>stage.Read("test",[f],()=>File.ReadAllText(f));
            Assert.AreEqual("A",Read(world));Assert.AreEqual("B",Read(player));stage.Commit();
            var good=stage;
            File.WriteAllText(player,"BC");stage=new(good);
            Assert.AreEqual("A",Read(world));Assert.AreEqual("BC",Read(player));
            Assert.AreEqual(1,stage.Reused);Assert.AreEqual(1,stage.Parsed);
            File.WriteAllText(world,"");Assert.ThrowsException<IOException>(()=>Read(world));
            File.WriteAllText(world,"A2");stage=new(good);
            Assert.AreEqual("A2",Read(world));Assert.AreEqual("BC",Read(player));
            Assert.AreEqual(2,stage.Parsed);
            stage=new();Read(world);Assert.AreEqual(1,stage.Parsed);
        }
        finally{root.Delete(true);}
    }
    [TestMethod] public void RosterReuseNeedsExactGameKeyAndState()
    {
        var id=new PalInstanceId(Guid.NewGuid(),Guid.NewGuid());
        PalInstance Make(int level=1)=>new(){PalInstanceId=id,Level=level,Pal="Wixen".ToPal(DB)};
        var a=Make();var b=Make();List<PalInstance> next=[b];
        Assert.AreEqual(1,RosterDelta.Reuse([a],next));Assert.AreSame(a,next[0]);
        Assert.AreEqual(0,RosterDelta.Reuse([a],[Make(2)]));
        Assert.AreEqual(0,RosterDelta.Reuse([a,a],[Make()]));
        Assert.AreEqual(0,RosterDelta.Reuse([a],[new(){Pal=a.Pal,Level=1}]));
    }
    [TestMethod] public void PairGridParityForTailsTrianglesAndMultipleTiles()
    {
        bool software=Environment.GetEnvironmentVariable("MEADOW_SOFTWARE_TEST")=="1";
        if(software)Assert.IsTrue(OpenClScreen.Compare(2,true,true).Verified);
        var input=Job(1);
        List<IPalReference> items=Enumerable.Range(0,743).Select(i=>(IPalReference)new OwnedPalReference(
            input.Settings.OwnedPals[i%2],[],default,AttackProfile.Inactive)).ToList();
        foreach(bool triangle in new[]{true,false})
        foreach(var backend in new[]{ComputeMode.Cpu,ComputeMode.Gpu})
        {
            var control=new SolverStateController{Compute=backend,TestSoftware=software};
            using var plan=new ReversePlan(input,control);
            var grid=triangle?AntiDiagonalLazyCartesianProduct<IPalReference>.Unordered(items):
                new AntiDiagonalLazyCartesianProduct<IPalReference>(items,items.Take(509).ToList());
            var filter=new ScreenedPairs(plan,new(plan.Width,1,0,0,0,false),2);
            var seen=new HashSet<(int,int)>();
            var index=new Dictionary<IPalReference,int>(ReferenceEqualityComparer.Instance);
            for(int i=0;i<items.Count;i++)index.Add(items[i],i);
            foreach(var batch in filter.Chunks(grid))
            foreach(var (a,b) in batch)
            {
                var x=index[a];var y=index[b];
                if(x%2==y%2 || (triangle && y<x) || !seen.Add((x,y)))Assert.Fail("Extra or duplicate pair");
            }
            Assert.AreEqual(triangle?372*371:372*254+371*255,seen.Count);
            Assert.AreEqual(grid.Count,seen.Count+filter.Rejected);
            if(backend==ComputeMode.Gpu && software)Assert.AreEqual(grid.Count,control.GpuPairs);
        }
    }

    [TestMethod] public void DifferentSpeciesWithAndWithoutRestrictionsAgreeOnMinima()
    {
        var db=PalBreedingDB.LoadEmbedded(DB);
        var roster=new[]{Owned("Lamball",MALE),Owned("Chillet",FEMALE),Owned("Foxparks",FEMALE),Owned("Mossanda",MALE)};
        var species=roster.Select(p=>p.Pal).ToHashSet();
        var first=db.Breeding.Where(x=>species.Contains(x.Parent1.Pal)&&species.Contains(x.Parent2.Pal))
            .Select(x=>x.Child).Where(p=>!species.Contains(p)).ToHashSet();
        var second=db.Breeding.Where(x=>first.Contains(x.Parent1.Pal)&&species.Contains(x.Parent2.Pal) ||
            first.Contains(x.Parent2.Pal)&&species.Contains(x.Parent1.Pal)).Select(x=>x.Child)
            .Distinct().Where(p=>!species.Contains(p)&&!first.Contains(p)).Take(7).ToArray();
        Assert.IsTrue(second.Length>1);
        foreach(var pal in second.Concat(first.Take(4)))
        foreach(bool flip in new[]{true,false})
        {
            var q=new BreedingSolverRequest(new PalSpecifier{Pal=pal},
                SolverTestScenario.Solver(roster,maxBreedingSteps:3,maxSolverIterations:3,useGenderReversers:flip).Settings);
            var baseline=Run(q,SearchStyle.Reference).Results;
            var full=Run(q,SearchStyle.Full).Results;
            var shortest=Run(q,SearchStyle.Shortest).Results;
            Assert.AreEqual(baseline.Count>0,full.Count>0,pal.Name);
            Assert.AreEqual(baseline.Count>0,shortest.Count>0,pal.Name);
            if(baseline.Count==0)continue;
            Assert.AreEqual(baseline.Min(p=>p.BreedingEffort.Ticks),full.Min(p=>p.BreedingEffort.Ticks),pal.Name);
            var min=baseline.Min(p=>p.NumTotalBreedingSteps);
            Assert.IsTrue(shortest.All(p=>p.NumTotalBreedingSteps==min),pal.Name);
        }
    }

    [TestMethod] public void FullBenchmarkCanVetoFilterWin()
    {
        // Distinct worker key avoids affecting other tests.
        const int workers=2345;
        var measured=new DeviceComparison(true,true,"test","",4,3);
        OpenClScreen.ReportTrial(workers,false,false);
        Assert.IsFalse(OpenClScreen.UseInAuto(workers,false,measured));
        OpenClScreen.ReportTrial(workers,false,true);
        Assert.IsTrue(OpenClScreen.UseInAuto(workers,false,measured));
        Assert.IsFalse(OpenClScreen.UseInAuto(workers,false,measured with{DeviceMs=3.9}));
    }

    [TestMethod] public void ConcurrentReadersSeeOneRecipeIndex()
    {
        var source=PalBreedingDB.LoadEmbedded(DB);
        var cold=new PalBreedingDB(DB){Breeding=source.Breeding.Take(4000).ToList()};
        var rows=new object[24];var children=new object[24];
        Parallel.For(0,rows.Length,i=>{
            rows[i]=cold.BreedingByParent;
            children[i]=cold.BreedingByChild;
        });
        foreach(var row in rows)Assert.AreSame(cold.BreedingByParent,row);
        foreach(var child in children)Assert.AreSame(cold.BreedingByChild,child);
    }
}
