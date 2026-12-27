using PalCalc.Model;
using PalCalc.Solver.PalReference.Properties;
using PalCalc.Solver.Processing;
using PalCalc.Solver.Processing.Search;
using PalCalc.Solver.Probabilities;
using static PalCalc.Solver.Tests.SolverTestScenario;
namespace PalCalc.Solver.Tests;

[TestClass]
public class MeadowPerformanceTests
{
    static (BreedingSolverRequest Request,PalInstance Mother) Job()
    {
        var mother=Owned("Wixen",PalGender.FEMALE);
        var father=Owned("Katress",PalGender.MALE);
        var setup=SolverTestScenario.Solver([mother,father],maxBreedingSteps:1,maxSolverIterations:1);
        return (new BreedingSolverRequest(new PalSpecifier{Pal="Wixen Noct".ToPal(DB)},setup.Settings),mother);
    }
    [TestMethod] public void AllIVPatternsMatchOriginal()
    {
        var m=DB.BreedingMechanics;
        var table=InheritanceTable.For(m);
        IV_Set Parent(int mask)=>new(new((mask&1)!=0,0,1),new((mask&2)!=0,0,1),new((mask&4)!=0,0,1));
        for(int a=0;a<8;a++)for(int b=0;b<8;b++)
        {
            float exact=IVs.ProbabilityInheritedTargetIVs(m,Parent(a),Parent(b));
            Assert.AreEqual(BitConverter.SingleToInt32Bits(exact),BitConverter.SingleToInt32Bits(table.ForIVs(Parent(a),Parent(b))));
        }
    }
    [TestMethod] public void AllPassiveTableCellsMatchBothCakeRules()
    {
        var m=DB.BreedingMechanics;
        var table=InheritanceTable.For(m);
        for(int p=0;p<=8;p++)for(int d=0;d<=Math.Min(p,4);d++)
        {
            var parents=DB.PassiveSkills.Take(p).ToList();
            var desired=parents.Take(d).ToList();
            for(int f=d;f<=4;f++)
            {
                float exact=Passives.ProbabilityInheritedTargetPassives(m,parents,desired,f);
                Assert.AreEqual(BitConverter.SingleToInt32Bits(exact),BitConverter.SingleToInt32Bits(table.Ordinary(p,d,f)));
            }
            float cake=Passives.ProbabilityInheritedTargetPassivesForOverride(m,parents,desired,4,4);
            Assert.AreEqual(BitConverter.SingleToInt32Bits(cake),BitConverter.SingleToInt32Bits(table.Special(p,d)));
        }
    }
    [TestMethod] public void EveryEmbeddedParentPairAndDistanceMatches()
    {
        var recipes=PalBreedingDB.LoadEmbedded(DB);
        var matrix=SpeciesMatrix.For(recipes);
        foreach(var (first,row) in recipes.BreedingByParent)
            foreach(var (second,children) in row)
                Assert.AreSame(children,matrix.Children(first,second));
        foreach(var (child,row) in recipes.MinBreedingSteps)
            foreach(var (target,steps) in row)
                Assert.AreEqual(steps,matrix.Distance(child,target));
    }
    [TestMethod] public void SetKeyUsesExactOrdinalNamesAndMultiplicity()
    {
        var first=new PassiveSkill("One","abc",1);
        var second=new PassiveSkill("Other","abc",2);
        var third=new PassiveSkill("One","ABC",1);
        Assert.AreEqual(new PassiveSetKey([first,third]),new PassiveSetKey([third,second]));
        Assert.AreNotEqual(new PassiveSetKey([first]),new PassiveSetKey([third]));
        Assert.AreNotEqual(new PassiveSetKey([first,second]),new PassiveSetKey([second]));
        Assert.AreEqual(new PassiveSetKey([new RandomPassiveSkill()]),new PassiveSetKey([new RandomPassiveSkill()]));
        Assert.IsTrue(System.Runtime.CompilerServices.Unsafe.SizeOf<PassiveSetKey>()<=24);
    }
    [TestMethod] public void CacheReusesOnlyIdenticalSearch()
    {
        var (req,mother)=Job();
        var session=new MeadowSearchSession{LimitMiB=64};
        var normal=new BreedingSolver().Solve(req,new());
        var first=session.Run(new(),req,new());
        Assert.IsFalse(session.Stats.Hit);Assert.IsTrue(first.Results.Count>0);
        Assert.AreEqual(normal.Results.Count,first.Results.Count);
        CollectionAssert.AreEquivalent(Signatures(normal.Results).ToList(),Signatures(first.Results).ToList());
        var again=session.Run(new(),new(req.Target,req.Settings),new());
        Assert.AreSame(first,again);Assert.IsTrue(session.Stats.Hit);
        Assert.AreEqual(0L,session.Stats.Pairs);
        mother.Gender=PalGender.MALE;
        var newRoster=session.Run(new(),req,new());
        Assert.IsFalse(session.Stats.Hit);Assert.AreEqual(0,newRoster.Results.Count);
        session.Clear();Assert.AreEqual(0,session.Cache.Count);
    }
    [TestMethod] public void ChangedIVsSettingsPlayerSlotSkillOrTimerInvalidate()
    {
        var (req,pal)=Job();
        var key=MeadowSearchSession.KeyOf(req);
        void Changed()=>Assert.AreNotEqual(key,MeadowSearchSession.KeyOf(req));
        pal.IV_HP++;Changed();pal.IV_HP--;
        pal.Location.Index++;Changed();pal.Location.Index--;
        pal.PassiveSkills.Add(DB.PassiveSkills[0]);Changed();pal.PassiveSkills.Clear();
        pal.ActiveSkills.Add(DB.ActiveSkills[0]);Changed();pal.ActiveSkills.Clear();
        pal.OwnerPlayerId+="x";Changed();pal.OwnerPlayerId="solver-test-player";
        pal.Level++;Changed();pal.Level--;
        Assert.AreEqual(key,MeadowSearchSession.KeyOf(req));
        var target=req.Target;
        target.IV_Attack=61;
        Assert.AreNotEqual(key,MeadowSearchSession.KeyOf(new(target,req.Settings)));
        req.Settings.GameSettings.BreedingTime=TimeSpan.FromSeconds(5);Changed();
        Assert.AreNotEqual(key,MeadowSearchSession.KeyOf(Job().Request));
    }
    [TestMethod] public void DisabledCacheAndCancelNeverPopulate()
    {
        var (req,_)=Job();
        var session=new MeadowSearchSession();
        session.Run(new(),req,new());
        Assert.AreEqual(0,session.Cache.Count);
        session.LimitMiB=1;
        Assert.ThrowsException<OperationCanceledException>(()=>session.Run(new(),req,new(new CancellationToken(true))));
        Assert.AreEqual(0,session.Cache.Count);
        using var token=new CancellationTokenSource();
        var solver=new BreedingSolver();
        solver.StatusUpdated+=_=>token.Cancel();
        Assert.IsTrue(session.Run(solver,req,new(token.Token)).IsCanceled);
        Assert.AreEqual(0,session.Cache.Count);
    }
    [TestMethod] public void ShrinkingAndClearingRamLimitEvicts()
    {
        var session=new MeadowSearchSession{LimitMiB=1};
        var (req,mother)=Job();
        for(int i=0;i<42;i++){mother.IV_HP=i;session.Run(new(),req,new());}
        Assert.IsTrue(session.Cache.Count>0 && session.Cache.Count<42);
        Assert.IsTrue(session.Cache.Bytes<=1048576L);
        session.LimitMiB=0;
        Assert.AreEqual(0,session.Cache.Count);
        Assert.AreEqual(0L,session.Cache.Bytes);
        session.LimitMiB=int.MaxValue;
        Assert.AreEqual(32768,session.LimitMiB);
    }
    [TestMethod] public void WorkerCountDoesNotChangeSimpleBestRoute()
    {
        var inputs=new[]{Owned("Katress",PalGender.MALE),Owned("Wixen",PalGender.FEMALE)};
        foreach(int requested in new[]{1,4,8,14,20,0})
        {
            var job=SolverTestScenario.Solver(inputs,maxBreedingSteps:1,maxSolverIterations:1,maxThreads:requested);
            var output=Solve(job,"Wixen Noct");
            Assert.IsTrue(output.Count>0);
            Assert.AreEqual(1,output.Min(r=>r.NumTotalBreedingSteps));
            Assert.AreEqual(Math.Min(Environment.ProcessorCount,requested==0?Environment.ProcessorCount:requested),job.Settings.MaxThreads);
        }
    }
}
