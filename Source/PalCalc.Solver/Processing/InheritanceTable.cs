using System.Runtime.CompilerServices;
using PalCalc.Model;
using PalCalc.Solver.PalReference.Properties;
using PalCalc.Solver.Probabilities;

namespace PalCalc.Solver.Processing;

// One table per immutable mechanics instance. Use the original formulae as the
// source of truth and keep the same single-precision summation order as before.
internal sealed class InheritanceTable
{
    private static readonly ConditionalWeakTable<BreedingMechanics,Lazy<InheritanceTable>> tables=new();
    internal static InheritanceTable For(BreedingMechanics mechanics) =>
        tables.GetValue(mechanics,static m=>new(()=>new(m))).Value;
    private readonly float[] ordinary=new float[9*5*5];
    private readonly float[] special=new float[9*5];
    private readonly float[] iv=new float[27];
    private InheritanceTable(BreedingMechanics mechanics)
    {
        var pool=Enumerable.Range(0,8).Select(i=>new PassiveSkill("table",i.ToString(),0)).ToList();
        for(int p=0;p<=8;p++)
        for(int d=0;d<=Math.Min(p,4);d++)
        {
            var parents=pool.Take(p).ToList();
            var desired=pool.Take(d).ToList();
            for(int f=d;f<=4;f++)
                ordinary[p*25+d*5+f]=Passives.ProbabilityInheritedTargetPassives(mechanics,parents,desired,f);
            special[p*5+d]=Passives.ProbabilityInheritedTargetPassivesForOverride(mechanics,parents,desired,4,4);
        }
        for(int hp=0;hp<=2;hp++)
        for(int atk=0;atk<=2;atk++)
        for(int def=0;def<=2;def++)
        {
            IV_Set Parent(int n)=>new(new(hp>=n,1,1),new(atk>=n,1,1),new(def>=n,1,1));
            iv[hp+3*atk+9*def]=IVs.ProbabilityInheritedTargetIVs(mechanics,Parent(1),Parent(2));
        }
    }
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal float Ordinary(int parents,int desired,int count)=>ordinary[parents*25+desired*5+count];
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal float Special(int parents,int desired)=>special[parents*5+desired];
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal float ForIVs(IV_Set a,IV_Set b)
    {
        static int Index(IV_Set v)=>(v.HP.IsRelevant?1:0)+(v.Attack.IsRelevant?3:0)+(v.Defense.IsRelevant?9:0);
        return iv[Index(a)+Index(b)];
    }
}
