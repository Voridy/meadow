using System;
using System.Collections.Generic;
using System.Linq;
using PalCalc.Model;
namespace Meadow;
internal partial class Planner {
    static string[] Types(FieldCard c)=>c.Group.Split('•',StringSplitOptions.RemoveEmptyEntries|StringSplitOptions.TrimEntries);
    IEnumerable<MatchRow> Candidates(bool freeOnly){
        var seen=new HashSet<string>();
        foreach(var r in roster){
            if(!atlas.Species.ContainsKey(Species(r.Pal)))continue;
            if(r.Pal.IsOnExpedition||freeOnly&&r.Pal.Location.Type!=LocationType.Palbox)continue;
            var k=KeyOf(r.Pal);
            if(k!=""&&!seen.Add(k))continue;
            yield return r;
        }
    }
    sealed record Vitals(double HP,double Attack,double Defense){
        public long Strength(int stars)=>(long)Math.Floor((HP/5+Attack+Defense)*(stars+1)*(stars+1));
    }
    static Vitals Stats8(FieldCard c,PalInstance p=null,int level=80,int stars=4,int iv=100,int soul=20,int trust=0,bool awakened=false,double? alphaMultiplier=null){
        int[] ivs=p==null?[iv,iv,iv]:Ivs(p);
        if(p!=null){level=Math.Clamp(p.Level,1,100);stars=Stars(p);}
        double Value(int i,double flat,double scale){
            var rate=TrustGrowth.Rates.GetValueOrDefault(c.Id);
            double growth=i==0?rate.Hp:i==1?rate.Attack:rate.Defense;
            double basis=(Stat(c,attrs[i],0)*(awakened?1.1:1)+growth*trust)*(1+.003*Math.Clamp(ivs[i],0,100));
            int rank=p==null?soul:p.SoulRanks is {Length:4}?p.SoulRanks[i]:0;
            return Math.Floor(Math.Floor(Math.Floor(flat+(basis+(i==0?10:0))*level*scale)*(1+.05*stars))*(1+.03*Math.Clamp(rank,0,20)));
        }
        // The exact in-game rounding order is unverified. Keep this estimate selectable.
        double alpha=alphaMultiplier??(p?.IsAlpha==true?1.2:1.0);
        return new(Math.Floor(Value(0,500,.5)*alpha),Value(1,100,.075),Value(2,50,.075));
    }
}
