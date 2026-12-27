#if MEADOW_QA
using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using PalCalc.Model;
using PalCalc.Solver;
using static Meadow.UI;
namespace Meadow;
internal partial class Planner {
    void TestTransfer(Action<bool,string> check,Action<string> shot){
        var state=desk;var file=deskFile;var selected=activeMission;var job=chosenJob;
        var maximum=controls.MaxGoldCost;
        var previous=roster.ToArray();var inventory=available;
        void OpenPage(int id){paint.Remove(id);SelectPage(id);host.UpdateLayout();}
        void Press(string label){
            host.UpdateLayout();
            var btn=WikiControls(views[activeTab]).OfType<Button>().First(b=>(b.Content as TextBlock)?.Text==label);
            btn.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));host.UpdateLayout();
        }
        string[] Required()=>req.AsModelEnumerable().Select(t=>t.Name).ToArray();
        try{
            desk=new Desk();deskFile="data/transfer-test.json";activeMission="";chosenJob=6;
            var cfg=desk.Work;
            var leader=Workers(6,cfg,Engine(cfg),AvailablePartners(cfg),true)[0];
            OpenPage(WorkerTab);shot("lumber");
            spec.MinIv_Attack=60;
            spec.RequiredAttacks.CopyFrom(new(PalDB.LoadEmbedded().ActiveSkills.Where(x=>x.CanInherit).Take(1)));
            spec.OptionalPassives.CopyFrom(new(new[]{Traits[Fold("Legend")]}));
            Press("Set breeding target");shot("worker-draft");
            check(activeTab==Breeding&&spec.TargetPal.ModelObject.InternalName==leader.Card.Id&&BuildKey(leader.Build)==BuildKey(Required())&&Required().Length==4,"Workers sends the highlighted species and all four recommended passives");
            check(spec.MinIv_Attack==0&&!spec.RequiredAttacks.HasItems&&!spec.OptionalPassives.AsEnumerable().Any()&&spec.RequiredGender.Value==PalGender.WILDCARD,"Worker starts with any gender, zero IV limits and no stale attacks or optional traits");
            OpenPage(WorkerTab);Press("Build a crew");Press("Breed entire crew");shot("crew-goals");
            var mission=CurrentMission();
            check(activeTab==GoalsTab&&mission.Tasks.Sum(t=>t.Count)==crew.Count+supportSeats.Length&&mission.Tasks.All(t=>t.Owners==null&&t.WorkJob>=0&&!t.Train),"Crew queue includes workers and support once with no combat upgrades");
            Press("Set breeding target");
            check(BuildKey(Required())==BuildKey(mission.Tasks.First().Traits),"Crew goal sends its complete recommended build");
            OpenPage(WorkerTab);Press("Build a crew");Press("Set breeding target");
            check(activeTab==Breeding&&Required().Length==4,"Individual crew member opens Breeding");
            OpenPage(BattleTab);Press("Plan this team");
            var combat=CurrentMission().Tasks.Where(t=>t.Kind=="Pal").ToList();
            check(combat.Count>0&&combat.All(t=>t.Traits!=null&&t.Owners.Length==t.Count&&t.Owners.All(k=>BuildKey(Skills(roster.First(r=>KeyOf(r.Pal)==k).Pal))==BuildKey(t.Traits))),"Current team exports every reserved individual's real passive set");
            var known=combat.First();
            check(Unresolved(known)==null,"The imported combat target has a method for every move");
            Press("Set breeding target");
            check(activeTab==Breeding&&BuildKey(Required())==BuildKey(known.Traits)&&ActiveHandoff().Moves.SequenceEqual(known.Moves),"Combat to Goals to Breeding preserves passives and desired moves");
            OpenPage(BattleTab);Press("Set breeding target");
            check(activeTab==Breeding&&ActiveHandoff().Moves.Length>0,"Combat candidate opens a complete draft directly");
            var jet=new Objective("Pal","JetDragon",6,"Jetragon",["Legend","Demon God","Serenity","Musclehead"],Moves:["Beam Comet","Meteorain","Beam Slicer"]);
            NewMission("Jetragon lineup",[jet]);Press("Set breeding target");shot("jet-draft");
            var plan=MoveSteps(jet.Id,jet.Moves,80);
            check(Required().SequenceEqual(jet.Traits)&&ActiveHandoff().Moves.SequenceEqual(jet.Moves)&&plan.Select(x=>x.Learn).SequenceEqual([30,60,55])&&!spec.RequiredAttacks.HasItems,"Jetragon retains its four traits and three natural moves without impossible inheritance constraints");
            var toggles=WikiControls(views[Breeding]).OfType<CheckBox>().Where(b=>(b.Content as TextBlock)?.Text=="Require at hatch").ToList();
            check(toggles.Count==2,"Only inheritable natural moves offer a hatch requirement");
            toggles[0].IsChecked=true;toggles[0].RaiseEvent(new RoutedEventArgs(CheckBox.ClickEvent));
            check(spec.RequiredAttacks.AsModelEnumerable().Single().Name=="Meteorain","Target editor can require Meteorain at hatch");
            var forced=jet with{HatchMoves=["Meteorain"]};
            check(BreedGoal(forced)&&spec.RequiredAttacks.AsModelEnumerable().Single().Name=="Meteorain"&&Unresolved(jet with{HatchMoves=["Beam Comet"]})!=null,
                "Previously pinned hatch moves survive a goal transfer and non-inheritable pins are rejected");
            var test=jet with{Id="PinkCat",Label="Cattiva",Moves=["Meteorain","Holy Burst"]};
            check(BreedGoal(test)&&spec.RequiredAttacks.AsModelEnumerable().Single().Name=="Meteorain"&&MoveSteps(test.Id,test.Moves,80).Last().Fruit!=null,"Non-native move goes to the actual solver and teachable attack to the fruit plan");
            check(Unresolved(test with{Moves=["Beam Comet"]})!=null&&Unresolved(test with{Traits=["Not in the catalog"]})!=null,"Unsupported moves or passives cannot silently disappear from a build");
            Open(atlas.Species["JetDragon"]);Press("Set breeding target");
            check(activeTab==Breeding&&spec.TargetPal.ModelObject.InternalName=="JetDragon"&&Required().Length==0&&!spec.RequiredAttacks.HasItems,"Palpedia opens a clean species-only draft");
            var pal=previous.First(x=>Skills(x.Pal).Length>0&&portraits.ContainsKey(Species(x.Pal))&&Unresolved(FinderTarget(x.Pal))==null).Pal;
            FindOwned(pal);Press("Set breeding target");
            check(activeTab==Breeding&&BuildKey(Required())==BuildKey(Skills(pal))&&ActiveHandoff().Moves.SequenceEqual(FinderTarget(pal).Moves),"Finder copies an individual with its actual passives and equipped moves");
            ResetFilters();
            roster.Clear();available=new(FieldData.CI);
            MatchRow Example(string name,params string[] skills){
                var x=new PalInstance{Pal=portraits["JetDragon"].ModelObject,Rank=1,PalInstanceId=new(Guid.Empty,Guid.NewGuid()),
                    PassiveSkills=skills.Select(n=>Traits[Fold(n)]).ToList()};
                var row=new MatchRow(x,name,"","test","","","","","",new int[12],new int[12]);roster.Add(row);return row;
            }
            var one=Example("one","Legend");var two=Example("two","Demon God");
            var old=jet with{Traits=null,Owners=[KeyOf(one.Pal),KeyOf(two.Pal)],Count=2};
            check(RecoverBuilds(old).Length==2&&RecoverBuilds(old with{Owners=["outside-selected-player"]}).Length==0,"Legacy combat goals recover distinct passive sets only from the selected player's roster");
            var seat=jet with{Traits=["Legend"],Count=1,WorkJob=10,Moves=null};
            var m=new Mission{Tasks=[seat,seat with{WorkJob=4}]};
            var reserve=Evaluate(m,false,false);
            check(reserve.Rows[0].Done&&!reserve.Rows[1].Done&&reserve.Rows[1].ToBreed==1,"A matching Pal fills one crew position and leaves a second copy in the queue");
            var alpha=Evaluate(new(){Tasks=[seat with{Alpha=true}]},false,false);
            check(alpha.Rows.Single().ToBreed==1,"A normal worker cannot fulfill an Alpha request");
            ToggleCost(true);controls.MaxGoldCost=60000;
            var trait=Traits[Fold("Demon’s Hand")];string item=trait.SurgeryRequiredItem;
            desk.Implants.Add(Fold("Artisan"));available[item]=1;
            var need=seat with{Count=2,Traits=["Demon’s Hand","Work Slave","Artisan"]};
            var mixed=new Mission{Tasks=[need]};
            var cost=Evaluate(mixed,true,false);
            check(cost.Rows.Single().ToBreed==1&&cost.Inputs[item]==1&&cost.Inputs["Money"]==60000&&cost.ImplantStock[item]==0,"One disposable cannot pay for two workers and surgery charges the correct fee");
            check(!SurgeryPolicy(cost.ImplantStock,1,true).Allowed.Contains(trait.InternalName)&&!SurgeryPolicy(available,2,true).Allowed.Contains(trait.InternalName),"Queued paths respect reserved disposables and repeated copies");
            available[item]=2;
            cost=Evaluate(mixed,true,false);
            check(cost.Rows.Single().ToBreed==0&&cost.WorkerSteps.Single().Value.Count==2&&cost.Inputs["Money"]==120000&&!cost.Inputs.ContainsKey(Traits[Fold("Artisan")].SurgeryRequiredItem),"Reusable implants serve both workers without consuming extra stock");
            controls.MaxGoldCost=59999;
            check(Evaluate(mixed,true,false).Rows.Single().ToBreed==2,"Per-worker surgery caps apply to the combined cost");
            ToggleCost(false);
            check(Evaluate(mixed,true,false).Rows.Single().ToBreed==2&&MeadowRunPolicy.Current==null,"Opting out leaves no inventory-specific solver override");
        }finally{
            roster.Clear();roster.AddRange(previous);available=inventory;controls.MaxGoldCost=maximum;
            desk=state;deskFile=file;activeMission=selected;chosenJob=job;jobFocus="";crew.Clear();supportSeats=[];
            foreach(int id in new[]{GoalsTab,BattleTab,WorkerTab})paint.Remove(id);
            SelectPage(Breeding);New();ResetFilters();
        }
    }
}
#endif
