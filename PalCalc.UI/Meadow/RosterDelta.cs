using System;
using System.Linq;
using System.Collections.Generic;
using PalCalc.Model;

namespace Meadow;
internal static class RosterDelta
{
    static bool Same<T>(List<T> a,List<T> b) where T:class =>
        ReferenceEquals(a,b) || (a!=null&&b!=null&&a.Count==b.Count&&a.Zip(b).All(x=>ReferenceEquals(x.First,x.Second)));

    static bool Matches(PalInstance a,PalInstance b)=>
        ReferenceEquals(a.Pal,b.Pal) && a.PalInstanceId==b.PalInstanceId &&
        a.ExternalStorageContainerId==b.ExternalStorageContainerId && a.OwnerPlayerId==b.OwnerPlayerId &&
        a.IsAlpha==b.IsAlpha && (a.SoulRanks??[]).SequenceEqual(b.SoulRanks??[]) &&
        (a.WorkBonuses?.Count??0)==(b.WorkBonuses?.Count??0) &&
        (a.WorkBonuses==null || a.WorkBonuses.All(x=>b.WorkBonuses!=null && b.WorkBonuses.TryGetValue(x.Key,out var n)&&n==x.Value)) &&
        a.NickName==b.NickName && a.Rank==b.Rank && a.Level==b.Level && a.IsOnExpedition==b.IsOnExpedition &&
        a.Gender==b.Gender && a.IV_HP==b.IV_HP && a.IV_Shot==b.IV_Shot && a.IV_Melee==b.IV_Melee && a.IV_Defense==b.IV_Defense &&
        a.Location?.Index==b.Location?.Index && a.Location?.ContainerId==b.Location?.ContainerId && a.Location?.Type==b.Location?.Type &&
        Same(a.PassiveSkills,b.PassiveSkills)&&Same(a.ActiveSkills,b.ActiveSkills)&&Same(a.EquippedActiveSkills,b.EquippedActiveSkills);

    // Never match by Palbox slot alone. A newly hatched Pal can take the same slot.
    internal static int Reuse(IReadOnlyList<PalInstance> old,List<PalInstance> next)
    {
        var lookup=old.Where(p=>p.PalInstanceId.HasValue)
            .GroupBy(p=>(p.PalInstanceId,p.ExternalStorageContainerId))
            .Where(g=>g.Count()==1).ToDictionary(g=>g.Key,g=>g.First());
        int reused=0;
        for(int i=0;i<next.Count;i++)
        {
            var item=next[i];
            if(lookup.Remove((item.PalInstanceId,item.ExternalStorageContainerId),out var prior)&&Matches(prior,item))
            {next[i]=prior;reused++;}
        }
        return reused;
    }
}
