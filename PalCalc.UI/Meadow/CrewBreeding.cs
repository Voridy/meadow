using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using PalCalc.Model;
using PalCalc.Solver;
using PalCalc.Solver.Utils;
using PalCalc.UI.ViewModel.Mapped;
using PalCalc.Solver.PalReference;
using PalCalc.UI.ViewModel.Solver;
using static Meadow.UI;

namespace Meadow;
internal partial class Planner {
    bool OptimizeCost=>desk?.Options.GetValueOrDefault("optimizeBreeding")=="1";
    void ToggleCost(bool on){
        if(desk==null)return;
        SaveOpt("optimizeBreeding",on?"1":"0");
        routed=null;
        if(on)EnsureStock();
        if(results!=null)dirty=true;
        if(activeTab!=Breeding&&save!=null)QueueUpdate();
    }
    bool WaitingForStock=>scanning!=null&&storeData==null&&(OptimizeCost||req?.AsEnumerable().Any(v=>v.ModelObject.SurgeryRequiredItem!=null)==true);
    void EnsureStock(){
        wantScan=true;
        if(storeData==null&&scanning==null&&live!=null)_=ScanStock();
    }
    CheckBox CostToggle(Action redraw){
        var toggle=Tick("Optimize breeding cost",OptimizeCost,on=>{ToggleCost(on);redraw();});
        toggle.IsEnabled=!goalSolving&&!solverInUse;
        return toggle.Tip("Use owned implants and allowed surgery. Prefer fewer breeding steps, then fewer eggs and lower surgery costs.");
    }
    FrameworkElement CostSettings(Action redraw,bool showToggle=true){
        var cap=Edit(controls.MaxGoldCost.ToString(),10,"Maximum surgery cost in gold per path");
        var status=Note("");
        var pane=Col(showToggle?CostToggle(redraw):null,Note("Use scanned or unlocked implants and Craft stock overrides. The surgery limit applies per Pal. Zero allows free operations only.",Dim,12),
            Form("Max gold per path",cap),Small("Apply limit",()=>{
                if(!int.TryParse(cap.Text,out int limit)||limit<0){status.Text="Enter a whole number from 0 to 2,147,483,647.";return;}
                controls.MaxGoldCost=limit;status.Text=$"Saved   ·   {limit:N0} gold";
                if(results!=null)dirty=true;
                if(activeTab!=Breeding)QueueUpdate();
                redraw();
            }),status,Note("This updates Max Gold Cost in solver settings. Excluded surgery traits stay excluded.",Dim,12));
        pane.IsEnabled=!solverInUse&&!goalSolving;
        return pane;
    }
    Dictionary<string,long> StockForBreeding(bool inventory=true,bool overrides=true){
        var stock=inventory?new Dictionary<string,long>(available,FieldData.CI):new(FieldData.CI);
        if(overrides)foreach(var pair in prefsBook.Stock)stock[pair.Key]=pair.Value;
        return stock;
    }
    static bool Consumable(PassiveSkill p)=>PassiveCatalog.Disposable(p);
    bool CanApply(PassiveSkill p,Dictionary<string,long> stock,int copies=1){
        if(p==null||!p.SupportsSurgery||controls.BannedSurgeryPassives.Contains(p)||p.SurgeryCost>controls.MaxGoldCost)return false;
        if(p.SurgeryRequiredItem==null)return true;
        if(Consumable(p))return stock.GetValueOrDefault(p.SurgeryRequiredItem)>=copies;
        return ManualKey(p)||stock.GetValueOrDefault(p.SurgeryRequiredItem)>0;
    }
    MeadowRunPolicy SurgeryPolicy(Dictionary<string,long> stock,int copies,bool fresh){
        // A repeated route must be affordable for every missing worker.
        // Allocate single-use stock to existing workers first.
        var goal=spec?.TargetPal?.ModelObject.InternalName;
        var allowed=Traits.Values.Where(p=>CanApply(p,stock,copies)&&
            (OptimizeCost||Donors.Get(goal,p)==null)).Select(p=>p.InternalName).ToHashSet();
        return new(fresh,allowed);
    }
    static string[] Consumed(IEnumerable<SurgeryTablePalReference> surgeries)=>surgeries
        .SelectMany(s=>s.Operations).Select(op=>op switch{
            AddPassiveSurgeryOperation add=>add.AddedPassive,
            ReplacePassiveSurgeryOperation change=>change.AddedPassive,_=>null})
        .Where(p=>p!=null&&Consumable(p)).Select(p=>p.SurgeryRequiredItem).ToArray();
    static int Disposables(BreedingResultViewModel result)=>Consumed(result.DisplayedResult.AllReferences().OfType<SurgeryTablePalReference>()).Length;

    static IOrderedEnumerable<BreedingResultViewModel> CheapestFirst(IEnumerable<BreedingResultViewModel> paths)=>
        paths.OrderBy(x=>x.NumBreedingSteps).ThenBy(x=>x.NumEggs).ThenBy(x=>x.NumSpecialCakes)
            .ThenBy(Disposables).ThenBy(x=>x.DisplayedResult.TotalCost).ThenBy(x=>x.TimeEstimate);

    List<Objective> CrewTargets(IEnumerable<JobPick> picks,IEnumerable<string> helpers){
        var goals=picks.Select(WorkerTarget)
            .GroupBy(t=>(t.Id,t.Alpha,t.WorkJob,Key:BuildKey(t.Traits)))
            .Select(g=>g.First() with{Count=g.Count()}).ToList();
        foreach(var name in helpers.Distinct()){
            var card=atlas.Pals.FirstOrDefault(c=>c.Name==name);
            if(card!=null)goals.Add(new("Pal",card.Id,1,card.Name,[],WorkJob:12));
        }
        return goals;
    }
    void QueueCrew(){
        if(goalSolving||solverInUse){TargetNotice("Wait for the current search or breeding queue to finish.");return;}
        var goals=CrewTargets(crew,supportSeats);
        if(goals.Count==0)return;
        string name="Worker crew   ·   "+goals.Sum(t=>t.Count)+" Pals";
        int number=1;string unique=name;
        while(desk.Missions.Any(m=>m.Name==unique))unique=name+"   /   "+(++number);
        goalReport="";
        NewMission(unique,goals);
    }
    sealed class SeatPlan {
        internal readonly List<MatchRow> Kept=new();
        internal readonly List<string> Operations=new();
        internal int Changes;
        internal int Remaining(Objective t)=>t.Count-Kept.Count;
    }
    Dictionary<int,SeatPlan> AllocateCrew(Mission m,Roadmap plan,HashSet<PalInstance> used,HashSet<string> fixedKeys,Dictionary<string,long> stock){
        var work=m.Tasks.Select((t,i)=>(t,i)).Where(x=>x.t.Kind=="Pal"&&x.t.WorkJob>=0&&!m.Checked.Contains(x.i.ToString(System.Globalization.CultureInfo.InvariantCulture)))
            .OrderByDescending(x=>x.t.Alpha).ThenByDescending(x=>x.t.Traits?.Length??0).ToArray();
        var slots=work.ToDictionary(x=>x.i,_=>new SeatPlan());
        if(work.Length==0)return slots;
        var owned=roster.Where(r=>KeyOf(r.Pal)!=""&&!fixedKeys.Contains(KeyOf(r.Pal))&&!r.Pal.IsOnExpedition)
            .DistinctBy(r=>KeyOf(r.Pal)).ToLookup(r=>Species(r.Pal));
        IEnumerable<MatchRow> Choices(Objective t)=>owned[t.Id].Where(r=>!used.Contains(r.Pal)&&(!t.Alpha||r.Pal.IsAlpha==true))
            .OrderByDescending(r=>t.WorkJob<12?r.Estimated[t.WorkJob]:Stars(r.Pal)).ThenByDescending(r=>Stars(r.Pal));
        static string[] Missing(Objective t,MatchRow r){
            var has=Skills(r.Pal).Select(Fold).ToHashSet();
            return (t.Traits??[]).Where(n=>!has.Contains(Fold(n))).DistinctBy(Fold).ToArray();
        }
        // Reserve matching workers for every role before considering surgery.
        // One worker can otherwise get modified for an earlier row that needs it less.
        foreach(var (t,i) in work){
            var seat=slots[i];
            foreach(var r in Choices(t).Where(r=>Missing(t,r).Length==0)
                .OrderBy(r=>!t.Alpha&&r.Pal.IsAlpha==true).Take(t.Count)){
                used.Add(r.Pal);seat.Kept.Add(r);
            }
        }
        if(!OptimizeCost)return slots;
        foreach(var (t,i) in work){
            var seat=slots[i];if(seat.Remaining(t)<=0)continue;
            var candidates=Choices(t).Select(r=>(r,changes:Missing(t,r).Select(n=>Traits.GetValueOrDefault(Fold(n))).ToArray()))
                .Where(x=>x.changes.All(p=>CanApply(p,stock))&&x.changes.Sum(p=>(long)p.SurgeryCost)<=controls.MaxGoldCost)
                .OrderBy(x=>x.changes.Count(Consumable)).ThenBy(x=>x.changes.Sum(p=>(long)p.SurgeryCost)).ThenBy(x=>x.changes.Length);
            foreach(var (r,changes) in candidates){
                if(changes.Any(p=>!CanApply(p,stock)))continue;
                used.Add(r.Pal);seat.Kept.Add(r);seat.Changes++;
                long gold=changes.Sum(p=>(long)p.SurgeryCost);
                if(gold>0)Increase8(plan.Inputs,"Money",gold);
                foreach(var p in changes.Where(Consumable)){
                    stock[p.SurgeryRequiredItem]--;Increase8(plan.Inputs,p.SurgeryRequiredItem,1);
                }
                seat.Operations.Add($"{r.Name}   /   {r.Where}    ·    {string.Join(", ",changes.Select(p=>p.Name+(Consumable(p)?" (single-use)":"")))}    ·    {gold:N0} gold");
                if(seat.Remaining(t)==0)break;
            }
        }
        return slots;
    }
}
