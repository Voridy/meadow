using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Globalization;
using System.IO;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Input;
using PalCalc.Model;
using static Meadow.UI;
using PalCalc.UI.ViewModel.Solver;
using PalCalc.Solver.PalReference;
using PalCalc.Solver.Utils;
using System.Threading.Tasks;
namespace Meadow;

internal partial class Planner {
    bool goalSolving,goalStop;
    string goalReport="";
    SolverJobViewModel goalJob;
    bool NeedsPath(Need8 row)=>row.Task.Kind=="Pal"&&row.Task.Owners==null&&row.ToBreed>0&&!row.Done&&portraits.ContainsKey(row.Task.Id)&&!PassiveCatalog.NoEgg.Contains(row.Task.Id);
    void StopGoals(){
        goalStop=true;
        if(goalJob?.IsActive==true&&goalJob==controls.CurrentJob)goalJob.Cancel();
    }
    BreedingQuote PathQuote(BreedingResultViewModel result){
        var refs=result.DisplayedResult.AllReferences().ToList();
        var lines=RouteTasks(result).SkipLast(1).Where(x=>x.Kind is "Task" or "Pal")
            .Select(x=>x.Kind=="Pal"?"Find "+x.Label:x.Label).ToList();
        var operations=refs.OfType<SurgeryTablePalReference>().ToList();
        foreach(var op in operations)lines.Add(op.Pal.Name+"   ·   "+string.Join(", ",op.Operations.Select(o=>o.ToString())));
        if(lines.Count==0)lines.Add("Already available in this breeding pool. Check other reservations and the required number of copies.");
        return new(result.NumEggs-result.NumSpecialCakes,result.NumSpecialCakes,result.DisplayedResult.TotalCost,
            lines.ToArray(),refs.OfType<WildPalReference>().Select(x=>x.Pal.InternalName).Distinct().ToArray(),storeData?.Modified.Ticks??0,Consumed(operations),OptimizeCost);
    }
    async Task SolveGoals(Mission mission,Objective[] work,bool inventory=true,bool overrides=true){
        if(goalSolving||solverInUse||save==null||work.Length==0)return;
        goalSolving=true;goalStop=false;
        var initial=desk;var source=live.OwnedPals;int solved=0;
        var misses=new List<string>();
        bool Valid()=>desk==initial&&desk.Missions.Contains(mission)&&ReferenceEquals(source,live?.OwnedPals)&&host.Content==root;
        void Redraw(){if(Valid()&&activeTab==GoalsTab&&paint.TryGetValue(GoalsTab,out var draw))draw();}
        try{
            var pendingWork=new HashSet<Objective>(work,ReferenceEqualityComparer.Instance);
            var initialPlan=Evaluate(mission,inventory,overrides,pendingWork);
            var stock=initialPlan.ImplantStock;
            foreach(var t in work){
                if(goalStop||!Valid()||solverInUse)break;
                if(!mission.Tasks.Any(x=>ReferenceEquals(x,t)))continue;
                if(!portraits.ContainsKey(t.Id)||Unresolved(t)!=null){misses.Add(t.Label+" ("+(Unresolved(t)??"unknown target")+")");continue;}
                var need=initialPlan.Rows.FirstOrDefault(r=>ReferenceEquals(r.Task,t));
                if(need==null||!NeedsPath(need))continue;
                goalReport=$"Solving {solved+misses.Count+1} / {work.Length}    ·    {t.Label}. Open Breeding to inspect progress.";Redraw();
                if(!BreedGoal(t,false)){misses.Add(t.Label+" (target unavailable)");continue;}
                if(!CanRun||spec.TargetPal?.ModelObject.InternalName!=t.Id){misses.Add(t.Label+" (review solver settings)");continue;}
                var previous=controls.CurrentJob;
                var policy=SurgeryPolicy(stock,need.ToBreed,t.WorkJob>=0);
                RunWith(policy);goalJob=controls.CurrentJob;
                if(goalJob==null||goalJob==previous){misses.Add(t.Label+" (solver unavailable)");continue;}
                var job=goalJob;
                while((job.IsActive||solverInUse)&&Valid()&&!goalStop)await Task.Delay(125);
                if(!Valid()||goalStop)break;
                if(job.Results==null||controls.CurrentJob!=job){goalStop=true;break;}
                var paths=results?.Results?.Where(x=>x.HasValue&&x.DisplayedResult?.Pal.InternalName==t.Id)??Enumerable.Empty<BreedingResultViewModel>();
                var best=(OptimizeCost?CheapestFirst(paths):paths.OrderBy(x=>x.NumBreedingSteps).ThenBy(x=>x.TimeEstimate).ThenBy(x=>x.NumEggs)).FirstOrDefault();
                int slot=mission.Tasks.FindIndex(x=>ReferenceEquals(x,t));
                if(slot<0||mission.Checked.Contains(slot.ToString(CultureInfo.InvariantCulture)))continue;
                if(best==null){
                    // A completed search can invalidate an older quote, particularly
                    // when another seat has already consumed the only implant.
                    if(t.Path!=null){mission.Tasks[slot]=t with{Path=null};PersistDesk();}
                    misses.Add(t.Label+" (no route)");continue;
                }
                var path=PathQuote(best);
                if(path.Normal<0||path.Special<0||path.Normal+path.Special>999999999){misses.Add(t.Label+" (estimate out of range)");continue;}
                foreach(var item in path.Implants)stock[item]=stock.GetValueOrDefault(item)-need.ToBreed;
                mission.Tasks[slot]=t with{Path=path};PersistDesk();solved++;
            }
            goalReport=(goalStop?"Stopped. ":"")+$"Updated {solved} of {work.Length} breeding estimates. "+string.Join(", ",misses);
        }catch(Exception ex){goalReport="Queue stopped. "+ex.Message;}
        finally{goalJob=null;goalSolving=false;if(!Valid())goalReport="";else QueueUpdate();Redraw();}
    }
}
