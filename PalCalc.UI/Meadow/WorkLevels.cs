using PalCalc.Model;
using System;
using System.Linq;
using System.Collections.Generic;
namespace Meadow;

internal static class WorkLevels {
    // The audited 1.1 tables disagree with the early-rank heuristic for these jobs.
    // Apply the four-star reference *before* handbook investments and ranch passives.
    internal static readonly Dictionary<string,(int Job,int Value,int Other,int OtherValue)> FourStar=new(StringComparer.OrdinalIgnoreCase){
        ["CandleGhost"]=(0,5,11,4),["Serpent"]=(1,5,11,5),["LazyCatfish"]=(1,4,11,3),
        ["VioletFairy"]=(2,5,11,4),["BerryGoat"]=(2,4,11,4),["BerryGoat_Dark"]=(2,4,11,4),
        ["DarkCrow"]=(6,4,11,4),["FlowerPrince"]=(8,8,10,4),["IceFox"]=(9,6,11,6)
    };
    // The save records stars, species and handbook investments independently.
    // Stars 1–3 use the observed allocation order. Keep this estimate optional.
    internal static int[] Read(PalInstance p,bool estimate){
        var work=new int[12];
        foreach(var kv in p.Pal.WorkSuitability??new())
            if(kv.Value>0&&(uint)kv.Key<12)work[(int)kv.Key]=kv.Value;
        var active=Enumerable.Range(0,12).Where(k=>work[k]>0).ToArray();
        if(active.Length==0)return work;
        const int farm=(int)WorkType.Farming;
        if(estimate){
            int used=0;
            for(int star=0;star<Math.Min(3,p.Rank-1);star++){
                int within=star%active.Length;
                if(within==0)used=0;
                if(work[farm]>0&&work[farm]<work.Max()){
                    work[farm]++;
                    continue;
                }
                int best=-1;
                foreach(int job in active){
                    if((used&(1<<job))!=0)continue;
                    if(best<0||(within==2?work[job]<work[best]:work[job]>work[best])||
                        (work[job]==work[best]&&job==farm))best=job;
                }
                if(best>=0){work[best]++;used|=1<<best;}
            }
            if(p.Rank>=5){
                foreach(int job in active)work[job]++;
                if(p.Pal.InternalName is string id&&FourStar.TryGetValue(id,out var pair)){
                    if(work[pair.Job]>0)work[pair.Job]=pair.Value;
                    if(work[pair.Other]>0)work[pair.Other]=pair.OtherValue;
                }
            }
        }
        foreach(int job in active){
            long tier=work[job]+(long)(p.WorkBonuses?.GetValueOrDefault((WorkType)job)??0);
            if(job==farm)foreach(var skill in p.PassiveSkills??[])
                tier+=skill.InternalName switch{"WorkSuitabilityAddRank_MonsterFarm_1"=>1,"WorkSuitabilityAddRank_MonsterFarm_2"=>2,_=>0};
            work[job]=(int)Math.Clamp(tier,0,10);
        }
        return work;
    }
}
