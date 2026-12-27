#if MEADOW_QA
using System;
using System.IO;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using PalCalc.Model;
using PalCalc.Solver.PalReference;
using PalCalc.UI.ViewModel.Mapped;
using PalCalc.Solver.Utils;
using PalCalc.UI.ViewModel.Solver;
using static Meadow.UI;
namespace Meadow;
internal partial class Planner {
    async void RunQA(){
        void Check(bool ok,string message){
            if(!ok)throw new Exception("Failed: "+message);
            File.AppendAllText("regression.txt",message+Environment.NewLine);
        }
        File.WriteAllText("regression.txt","");
        var win=Window.GetWindow(host);
        if(win!=null){win.WindowState=WindowState.Normal;win.Width=1340;win.Height=886;win.Left=-14050;win.Top=-14050;win.UpdateLayout();}
        var a=live.OwnedPals;
        Check(a.Count>1&&a.All(p=>p.SoulRanks?.Length==4),"Loaded "+a.Count+" current records / "+live.ReaderVersion);
        Check(a.All(p=>p.SoulRanks.All(v=>v>=0&&v<=20)),"Enhancement column sums "+string.Join(" ",Enumerable.Range(0,4).Select(i=>a.Sum(p=>p.SoulRanks?[i]??0))));
        Check(live.Players.Count>0,$"Players {players.Count}, enhanced {a.Count(p=>p.SoulRanks.Sum()>0)}, alpha {a.Count(p=>p.IsAlpha==true)}, book upgrades {a.Count(p=>p.WorkBonuses?.Count>0)}");
        var best=players.OrderByDescending(p=>Boot.Filter(live,["PLAYER="+p.ModelObject.PlayerId]).Count()).First();
        string id=best.ModelObject.PlayerId;
        var expected=Boot.Filter(live,["PLAYER="+id]).ToHashSet();
        if(Environment.GetEnvironmentVariable("MEADOW_RESUME")=="1")
            Check(roster.Select(r=>r.Pal).ToHashSet().SetEquals(expected),"Reopened selected player without prompting");
        Dropdown("Players");Only(best);Refresh();
        Check(drop==""&&roster.Count==expected.Count&&src.AvailablePals.All(expected.Contains),"Only player and visible roster match");
        Check(!Boot.Filter(live,["PLAYER=missing"]).Any()&&!Boot.Filter(live,[]).Any(),"Unresolved and empty selections stay empty");
        void Render(string title){
            world.Text="Meadow Valley";playersBtn.Content=T("Player 1  ▾",13,Ink,true);
            host.UpdateLayout();Shot(host,title);
        }
        Render("breeding");
        await readyBook;
        if(Environment.GetEnvironmentVariable("MEADOW_AUDIT")=="1"){ProfileDesktop();return;}
        await TestBook(Check,Render);
        SelectPage(Souls);
        Check(quote?.Additional==143&&quote.Direct.SequenceEqual(new long[]{40,24,24,120}),"Fresh four-stat quote, 143 Giants");
        Render("souls");
        goalRank[0].IsDropDownOpen=true;host.UpdateLayout();
        goalRank[0].SelectedIndex=0;goalRank[0].IsDropDownOpen=false;
        Check(quote?.Additional==108,"Rank dropdown recomputes individual goals");
        goalRank[0].SelectedIndex=20;
        palAmount.Text="1e3";Check(quote==null,"Reject scientific notation and erase stale result");
        palAmount.Text="1,000";Check(quote?.Additional==143000,"Comma input, shared rounding");
        ResetSouls();inventoryFields[0].Text="1144";Check(quote.Additional==0,"Combine the entire lower-tier stock");
        conversions.SelectedIndex=1;Check(quote.Additional==138,"Original crush-only mode");
        ResetSouls();
        SelectPage(Finder);var sample=roster.Where(x=>x.Pal.SoulRanks.Sum()>0).OrderByDescending(x=>x.Pal.SoulRanks.Sum()).FirstOrDefault()??roster.First();
        var record=sample.Pal;
        var menu=TreeActions(new OwnedPalReference(record,[],default,default));
        ((MenuItem)menu.Items[0]).RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
        Check(matches.Count==1&&matches[0].Pal.Equals(record)&&expanded==record,"Tree Find Pal selects exact individual");
        CheckFinderWiki(Check,record,menu);
        ResetFilters();nameFilter.Text=record.Pal.Name;filterTimer.Stop();FilterRoster();
        Check(matches.Any(x=>x.Pal==record),"Name filter");
        ResetFilters();Render("finder");
        foreach(var i in new[]{1,2,3,4,5,6,7,8}){
            placeFilter.SelectedIndex=i;filterTimer.Stop();FilterRoster();
            var n=roster.Count(x=>i==8?x.Pal.IsOnExpedition:(int)x.Pal.Location.Type==i-1);
            if(matches.Count!=n)throw new InvalidOperationException("Storage filter");
        }
        ResetFilters();
        Check(matches.Count==expected.Count,"All location filters reset within selected player");
        var other=players.FirstOrDefault(p=>p.ModelObject.PlayerId!=id);
        if(other!=null){
            Dropdown("Players");Only(other);Refresh();
            Check(roster.All(x=>!expected.Contains(x.Pal)),"Explicit player switch isolates results");
            Dropdown("Players");Only(best);Refresh();
        }
        if(a.FirstOrDefault(p=>!expected.Contains(p)) is {} absent){
            FindOwned(absent);
            Check(matches.Count==0&&missingExact,"No cross-player fallback from tree");
        }
        ResetFilters();
        var next=roster.First(x=>x.Pal!=record).Pal;
        selectedPals.UnionWith([record,next]);ForSouls();
        var q=quote;
        Check(q.Count==2&&q.Upgrades==160-record.SoulRanks.Sum()-next.SoulRanks.Sum(),"Multi-Pal quote skips enhanced ranks");
        Render("fromsave");
        SelectPage(Preferences);Render("settings");
        layout.Icons[1]=7;layout.Style=2;layout.Hidden[0]=true;layout.Names[2]="Custom";layout.Startup=2;
        layout.Store();RenderTabs();var saved=LayoutPrefs.Load();
        Check(saved.Names[2]=="Custom"&&saved.Icons[1]==7&&saved.Startup==2&&saved.Style==2&&tabs.Children.Count==LayoutPrefs.Count-1,"Icons, names, startup and visibility saved");
        MoveTab(2,0);Check(LayoutPrefs.Load().Order[0]==2,"Tab order persisted");
        layout=new();layout.Store();SelectPage(Souls);
        Check(quote?.Additional==q.Additional,"Plan retained across tabs");
        Check(tabs.Children.Count==LayoutPrefs.Count&&tabControls[Breeding].Button!=null&&tabControls[Souls].Label.Text=="Soul Calculator","Restoring the layout rebuilds hidden and renamed tabs");
        var handles=live.OwnedPals;
        RequestRead(true);
        void Finish(){
            if(reading||waiting){After(150,Finish);return;}
            Refresh();
            Check(!ReferenceEquals(handles,live.OwnedPals)&&quote?.Count==2&&quote.Additional==q.Additional&&activeTab==Souls,"Fresh import rebinds selection and costs");
            Check(src.SerializedSelectionIds.SequenceEqual(["PLAYER="+id]),"Manual refresh keeps selected player");
            Check(selectedPals.All(p=>live.OwnedPals.Any(x=>ReferenceEquals(x,p))),"No stale instances");
            Check(selectedPals.All(p=>expected.Contains(p)),"Roster isolated after update");
            SelectPage(Breeding);New();
            controls.MaxThreads=4;controls.MaxSolverIterations=2;controls.MaxBreedingSteps=1;controls.MaxWildPals=0;
            var male=owned.Where(p=>p.Gender==PalGender.MALE).Select(p=>p.Pal).ToHashSet();
            var female=owned.Where(p=>p.Gender==PalGender.FEMALE).Select(p=>p.Pal).ToHashSet();
            var db=PalBreedingDB.LoadEmbedded(PalDB.LoadEmbedded());
            var cross=db.Breeding.First(r=>male.Contains(r.Parent1.Pal)&&female.Contains(r.Parent2.Pal)
                &&r.Parent1.Gender!=PalGender.FEMALE&&r.Parent2.Gender!=PalGender.MALE
                &&!male.Contains(r.Child)&&!female.Contains(r.Child));
            spec.TargetPal=PalViewModel.Make(cross.Child);
            Refresh();Check(CanRun,"Live solver accepts target");Run();
            SelectPage(Souls);
            async void Solved(){
                if(busy||solverInUse){After(150,Solved);return;}
                Refresh();
                Check(activeTab==Souls&&quote?.Count==2,"Background search leaves current tab and inputs in place");
                SelectPage(Breeding);
                var path=results?.SelectedResult;
                Check(path?.NumBreedingSteps==1,"Found a real one-step breeding path");
                var parent=path.DisplayedResult.AllReferences().OfType<OwnedPalReference>().First();
                var menu=TreeActions(parent);
                ((MenuItem)menu.Items[0]).RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
                Check(activeTab==Finder&&matches.Count==1&&matches[0].Pal.Equals(parent.UnderlyingInstance),"Real solver parent links to current Pal");
                CheckTreeWiki(Check,path.DisplayedResult);
                SelectPage(Breeding);details=true;Refresh();host.UpdateLayout();
                Check(results?.SelectedResult==path,"Detailed tree opens without losing selection");
                var goals=RouteTasks(path);
                Check(goals.Where(x=>x.Id=="Cake"||x.Id=="Cake05").Sum(x=>x.Count)==path.NumEggs&&goals.Last().Id==path.DisplayedResult.Pal.InternalName,"Real breeding path transfers expected cakes and final target");
                var sampleGoal=new Objective("Pal",cross.Child.InternalName,2,cross.Child.Name);
                var old=desk;var oldPath=deskFile;desk=new Desk();deskFile="data/automation-test.json";
                NewMission("Route test",[sampleGoal]);var mission=CurrentMission();
                await SolveGoals(mission,[sampleGoal]);
                var linked=mission.Tasks.Single();
                Check(linked.Path!=null&&linked.Path.Steps.Length>0&&linked.Path.Normal+linked.Path.Special==path.NumEggs,"Solver linked a path directly to the goal");
                var tally=Evaluate(mission,false,false);
                Check(tally.Inputs.GetValueOrDefault("Cake")+tally.Inputs.GetValueOrDefault("Cake05")==2*path.NumEggs,"Two missing targets reserve two independent paths");
                await SolveGoals(mission,[linked]);
                Check(mission.Tasks.Count==1&&mission.Tasks[0].Path!=null&&Desk.Read(deskFile).Missions.Single().Tasks.Single().Path!=null,"Re-solve replaces the previous path and persists it");
                var next=linked with{Count=1,Path=null};
                NewMission("Multiple routes",[next,linked with {Path=null}]);
                var batch=CurrentMission();
                await SolveGoals(batch,batch.Tasks.ToArray());
                Check(batch.Tasks.Count==2&&batch.Tasks.All(t=>t.Path!=null)&&!goalSolving,"Two-objective queue saves two routes and releases the solver");
                // Use a real, reachable one-step species. Pick a disposable
                // that this save has no donor for so a free route can't mask a
                // broken restriction or stale cached solve.
                var trait=Traits.Values.First(p=>p.SupportsSurgery&&Consumable(p)&&p.SurgeryCost==0&&p.TrackedEffects.Count==0&&
                    atlas.Goods.ContainsKey(p.SurgeryRequiredItem)&&!controls.BannedSurgeryPassives.Contains(p)&&
                    !owned.Any(o=>o.PassiveSkills.Contains(p)));
                var stockBefore=available;available=new(FieldData.CI){{trait.SurgeryRequiredItem,1}};
                controls.MaxGoldCost=0;ToggleCost(true);
                var unit=new Objective("Pal",cross.Child.InternalName,1,cross.Child.Name,[trait.Name],WorkJob:0);
                NewMission("Inventory queue",[unit,unit with{WorkJob=1}]);
                var queue=CurrentMission();
                var bans=controls.BannedSurgeryPassives;
                await SolveGoals(queue,queue.Tasks.ToArray(),true,false);
                Check(queue.Tasks[0].Path is {StockChecked:true} craft&&craft.Implants.SequenceEqual([trait.SurgeryRequiredItem])&&craft.Normal+craft.Special>0,
                    "Solver uses an available free implant on a fresh worker");
                Check(queue.Tasks[1].Path==null&&Evaluate(queue,true,false).Inputs[trait.SurgeryRequiredItem]==1,
                    "Second queued target cannot reuse the first disposable or its cached path");
                Check(ReferenceEquals(bans,controls.BannedSurgeryPassives)&&PalCalc.Solver.MeadowRunPolicy.Current==null,
                    "Temporary stock restriction never changes the global surgery preferences");
                var first=queue.Tasks[0];
                Check(first.Path!=null,"The valid first crew route survives a later miss");
                available.Clear();
                await SolveGoals(queue,[first],true,false);
                Check(queue.Tasks[0].Path==null&&!Evaluate(queue,true,false).Inputs.ContainsKey(trait.SurgeryRequiredItem),
                    "A finished search with no route releases the previous implant estimate");
                available=stockBefore;ToggleCost(false);
                var native=Native8(atlas.Species[cross.Child.InternalName],80).First();
                var withMove=next with{Moves=[native.Name]};
                NewMission("Retain moves",[withMove]);
                var saved=CurrentMission();
                await SolveGoals(saved,[withMove]);
                var targetFile=Desk.Read(deskFile);
                Check(saved.Tasks.Single().Path!=null&&targetFile.Options.ContainsKey("target."+spec.Id)&&ActiveHandoff()?.Moves.Single()==native.Name,
                    "Saved path retains a natural move after a real search");
                handoffId=null;handoff=null;desk=targetFile;
                Check(ActiveHandoff()?.Moves.Single()==native.Name&&RouteTasks(results.SelectedResult).Last().Moves.Single()==native.Name,
                    "Reloading saved build metadata and exporting the route both retain the move");
                var duplicate=db.Breeding.First(r=>male.Contains(r.Parent1.Pal)&&female.Contains(r.Parent2.Pal)
                    &&r.Parent1.Gender!=PalGender.FEMALE&&r.Parent2.Gender!=PalGender.MALE
                    &&r.Child!=r.Parent1.Pal&&r.Child!=r.Parent2.Pal&&(male.Contains(r.Child)||female.Contains(r.Child))
                    &&atlas.Species.ContainsKey(r.Child.InternalName)&&portraits.ContainsKey(r.Child.InternalName)).Child;
                var allSeats=roster.Count(p=>Species(p.Pal)==duplicate.InternalName&&!p.Pal.IsOnExpedition);
                var repeat=new Objective("Pal",duplicate.InternalName,allSeats+1,duplicate.Name,[],WorkJob:12);
                NewMission("One extra support worker",[repeat]);
                var extra=CurrentMission();
                await SolveGoals(extra,[repeat]);
                Check(allSeats>0&&Evaluate(extra,false,false).Rows.Single().ToBreed==1&&extra.Tasks[0].Path is {} additional&&additional.Normal+additional.Special>0,
                    "When every matching Pal is reserved, the solver supplies a genuinely new worker");
                desk=old;deskFile=oldPath;
                Entry.Log("All UI checks passed");Environment.Exit(0);
            }
            After(400,Solved);
        }
        After(200,Finish);
    }
}
#endif
