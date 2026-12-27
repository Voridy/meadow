#if MEADOW_QA
using System;
using System.Linq;
using System.IO;
using System.Collections.Generic;
using PalCalc.Model;
namespace Meadow;

internal partial class Planner {
    void CheckWorkerRanks(Action<bool,string> check){
        var cfg=new WorkSettings();
        var engine=Engine(cfg);
        var partners=AvailablePartners(cfg);
        var report=new List<string>{
            "Worker ranking sample   /   9.6",
            "All species, Min/Max, default meal and timing, Base Pal Bonuses enabled.",
            "Automatic facility, 4-star extensions enabled, additive station skills.",
            "Indexes are modeled within each role. Ties use movement then natural tier.",
            "Extended Mining is a reported interaction. Disable the extension to compare."
        };
        for(int j=0;j<12;j++){
            var ranked=Workers(j,cfg,engine,partners,true);
            report.Add("");
            report.Add(jobLabels[j]+"  /  "+ranked.Count+" entries");
            report.AddRange(ranked.Take(5).Select((r,i)=>FormattableString.Invariant(
                $"  {i+1}. {r.Label,-25} {r.E.Output*100/ranked[0].E.Output,6:F2}   Lv {r.Natural} -> {r.E.Level}   {r.E.Meals:F2} meals/h   {100*r.E.Active:F2}% active   {r.E.Motion:g} movement")));
            report.Add("  Leader traits   "+string.Join(", ",ranked[0].Build));
            if(ranked[0].Helpers.Length>0)report.Add("  Support   "+string.Join(", ",ranked[0].Helpers));
        }
        File.WriteAllLines("worker-ranks.txt",report);
        List<JobPick> Rank(int j,WorkSettings s,bool with=true)=>Workers(j,s,Engine(s),AvailablePartners(s),with);
        var list=Rank(4,cfg);
        var first=list[0];
        var normal=list.Single(x=>x.Label=="Sekhmet");
        check(first.Label=="Alpha Sekhmet"&&first.Specialty==400&&first.Input.Stars==4&&first.Key!=normal.Key&&normal.Specialty==60,"Alpha and normal Sekhmet have distinct IDs, ranks and efficiency curves");
        foreach(var alpha in new[]{true,false}){
            int[] expected=alpha?[200,220,260,320,400]:[30,36,42,48,60];
            check(Enumerable.Range(0,5).All(n=>WorkEngine.StationSkill(4,"Sekhmet",alpha,n,cfg)==expected[n]),"Workshop rates at every rank for "+(alpha?"Alpha":"regular")+" Sekhmet");
        }
        var solo=Rank(4,cfg,false);
        check(solo[0].Label=="Alpha Sekhmet"&&solo[0].Helpers.Length==0&&solo[0].Specialty==400&&
            list.Single(x=>x.Label=="Anubis").Input.Boost==40&&solo.Single(x=>x.Label=="Anubis").Input.Boost==0,
            "Solo retains personal efficiency and drops the separate Anubis buff");
        check(Rank(10,cfg).Single(x=>x.Card.Name=="Anubis").Input.Boost==0,"No crafting bonus on transport");
        var conservative=new WorkSettings{ExtendedAlpha=false};
        var mine=Rank(7,cfg);
        check(mine[0].Label=="Alpha Sekhmet"&&mine[0].Specialty==400&&Rank(7,conservative).All(r=>r.Specialty==0),"Optional mining estimate changes only when enabled");
        check(Rank(4,conservative)[0].Specialty==400&&WorkEngine.StationSkill(7,"Sekhmet",true,3,cfg)==0,"Workshop remains eligible with extended effects disabled and mining requires four stars");
        foreach(int i in new[]{2,4,7}){
            var s=new WorkSettings{Facility=i};
            check(WorkEngine.StationSkill(4,"Sekhmet",true,4,s)==400&&WorkEngine.StationSkill(4,"Sekhmet",false,4,s)==0&&
                WorkEngine.StationSkill(4,"Sekhmet",true,3,s)==0&&WorkEngine.StationSkill(4,"Sekhmet",true,4,new(){Facility=i,ExtendedAlpha=false})==0,
                "Optional crafting comparison for "+facilities[i]);
        }
        check(Rank(4,new(){Facility=2}).Single(r=>r.Label=="Ribbuny Botan").Specialty==400,"Weapon line applies Ribbuny Botan's own bonus");
        check(new[]{4,7}.All(j=>WorkEngine.StationSkill(j,"Sekhmet",true,4,new(){Facility=8})==0),"No station specialty switch disables all personal station effects");
        var alternate=Rank(4,new(){AddSkillSpeed=false});
        check(alternate[0].Label=="Alpha Sekhmet"&&alternate[0].E.Output>first.E.Output,"Alpha still leads Handiwork under multiplicative stacking");
        var lower=first with{Natural=4,E=first.E with{Level=9}};
        var other=normal with{Natural=6,E=normal.E with{Level=10}};
        check(WorkEngine.Sort([other,lower],true)[0]==lower&&WorkEngine.Sort([other,lower],false)[0]==other,"Higher output at a lower level can win only in Min/Max");
        var seats=new int[12];seats[4]=1;
        var team=MakeCrew(new(){Limit=1},seats,out var extra);
        check(team.Count==1&&team[0].Label==first.Label&&team[0].Specialty==400&&extra.Length==0,"Solo crew preserves variant and specialty");
        var kitchen=new WorkSettings{Maximize=false,Facility=4};
        foreach(int j in new[]{0,4}){
            var supported=Rank(j,kitchen);
            var unassisted=Rank(j,kitchen,false);
            var limited=supported.First(x=>x.Natural==5&&x.Input.Plus==1);
            check(supported.Any(x=>!x.Eligible)&&supported.All(x=>x.Eligible==(x.E.Level>=6))&&
                limited.Eligible&&!unassisted.Single(x=>x.Key==limited.Key).Eligible,
                "Ancient Kitchen gates "+jobLabels[j]+" after the helper's level");
        }
        var low=normal with{Eligible=false};
        var choice=new Dictionary<int,List<JobPick>>{{4,new(){low}}};
        check(Assign(choice,seats,true,true).Count==0&&Assign(choice,seats,false,true).Count==0,
            "No crew assignment for an ineligible worker");
        check(Rank(7,conservative)[0].Label=="Anubis","Mining without extended bonuses favors Anubis with a deployed Sekhmet");
        // Add two temporary workers in memory, without touching the save or persistent state.
        var position=roster.Count;
        try{
            foreach(bool alpha in new[]{false,true}){
                var pal=new PalInstance{Pal=portraits["Sekhmet"].ModelObject,PalInstanceId=new(Guid.Empty,Guid.NewGuid()),Rank=5,IsAlpha=alpha,PassiveSkills=[]};
                roster.Add(new(pal,"Sekhmet","","test","","","","","",new int[12],new int[12]));
            }
            foreach(int scope in new[]{1,2}){
                var rows=Rank(4,new(){Scope=scope});
                check(rows.All(r=>r.Pal!=null&&r.Alpha==(r.Pal.IsAlpha==true))&&rows.Count(r=>r.Where=="test"&&r.Specialty==(r.Alpha?400:60))==2,
                    "Owned context reads both Alpha flags and creates no synthetic workers in "+workScopes[scope]);
            }
        }finally{roster.RemoveRange(position,roster.Count-position);}
    }
}
#endif
