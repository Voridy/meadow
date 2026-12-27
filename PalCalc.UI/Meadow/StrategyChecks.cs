#if MEADOW_QA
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
namespace Meadow;

internal partial class Planner {
    void TestStrategy(Action<bool,string> check,Action<string> shot){
        var b=Book8;var a=b.Progress;
        Verify9(check);
        check(a.Length==980&&a.Count(x=>x.Group=="Achievements")==84&&a.Count(x=>x.Group=="Research")==168&&a.Count(x=>x.Group=="Technology")==603,"Achievement, research, quest and technology indexes");
        check(a.Where(x=>x.Group=="Technology").Sum(x=>int.Parse(x.Hint.Split(' ')[^2]))==1616,"Available tech costs agree with 1,429 regular plus 187 ancient");
        check(a.SelectMany(x=>x.Cost).All(x=>Product(x.Key)!=null&&x.Value>0),"Research recipes resolve to catalog goods");
        check(b.Expeditions.Length==19&&b.Expeditions.All(x=>x.Power>0&&x.Minutes>0&&x.Drops.Count>0&&x.Drops.All(d=>d.Value>0&&Product(d.Key)!=null)),"All expedition drops resolve and quantities are positive");
        check(b.Trades.Length==694&&b.Trades.All(x=>x.Qty>0&&x.Price>0&&Product(x.Currency)!=null&&(x.Pal?atlas.Pals.Any(p=>p.Name==x.Name):Product(x.Name)!=null)),"Every shop offer maps to a Pal or item and valid currency");
        var rows=Checklist().ToArray();
        check(rows.DistinctBy(x=>x.Key).Count()==rows.Length,"No overlapping checklist IDs across "+rows.Length+" milestones");
        check(rows.Count(x=>x.Group=="Paldeck"&&x.Observed)==roster.Select(r=>Species(r.Pal)).Distinct().Count(k=>atlas.Species.ContainsKey(k)),"Paldeck evidence uses selected roster");
        check(Encounters().Where(x=>x.Slab!="").All(x=>atlas.Goods.ContainsKey("PalSummon_"+x.Slab))&&Encounters().Count(x=>x.Tower)==18,"Eleven raid items and eighteen tower profiles");
        check(ElementRate("Fire",["Grass","Ice"])==2.25&&ElementRate("Dragon",["Dark"])==1.5&&ElementRate("Water",["Electric"])==.5,"Dual weakness, single weakness and resistance");
        var mo=BattleEffects.Sum(["Demon God","Serenity"]);
        check(mo.Attack==40&&mo.Haste==30&&mo.Defense==5,"Attack, defense and cooldown bonuses");
        var sw=System.Diagnostics.Stopwatch.StartNew();
        var normal=Combat("Dark Dragon",0,0,0,false,false,80,91.5,.8,2);
        long baseline=sw.ElapsedMilliseconds;sw.Restart();
        var extended=Combat("Dark Dragon",0,0,0,true,false,80,91.5,.8,2);
        long all=sw.ElapsedMilliseconds;sw.Restart();
        var actual=Combat("Dark Dragon",1,0,0,false,false,80,91.5,.8,2);
        long elapsed=sw.ElapsedMilliseconds;
        check(normal.Count==301&&extended.Count==atlas.Pals.Length&&extended.All(x=>x.Moves.Length==3&&x.Score>0&&double.IsFinite(x.Score)),"Ranked "+normal.Count+" natural movesets and "+extended.Count+" fruit-enabled builds");
        check(normal.Single(x=>x.Card.Name=="Astralym").Moves.Any(x=>x.Type=="Elementless")&&
            MoveType(actions8[Fold("Dragon Meteor")])=="Dragon"&&MoveType(actions8[Fold("Holy Burst")])=="Neutral"&&
            extended.All(x=>x.Moves.All(s=>elements8.Contains(s.Type)||s.Type=="Elementless")),"Map internal move types, Astralym and both variants");
        check(actual.Count>0&&actual.All(x=>roster.Contains(x.Row)&&!x.Row.Pal.IsOnExpedition&&x.Moves.All(m=>!m.Fruit)),"Imported combat pool uses owned skills and respects dispatched Pals");
        var team=Assemble(actual,50,50,false);
        check(team.Count==Math.Min(50,actual.Count)&&team.DistinctBy(x=>x.Row.Pal).Count()==team.Count,"Mass deployment has unique owned Pals");
        check(Assemble(normal,50,5,true).GroupBy(x=>x.Card.Id).Count()==10,"Projected army honors species limits");
        check(YieldScale(.95)==0&&YieldScale(1)==1&&YieldScale(5)==4&&YieldScale(12)==10,"Expedition interpolation endpoints and cap");
        var unit=normal[0];var area=b.Expeditions[0] with{Power=100,Count=1,Type="Fire"};
        DispatchPal[] test=[new(unit.Card,null,100,["Grass"]),new(unit.Card,null,70,["Neutral"]),new(unit.Card,null,5,["Fire"])];
        var example=Dispatch(area,test,2,area.Drops.Keys.First(),1,1);
        check(example.Ready&&example.Strength==105&&!Dispatch(area,test[..2],2,"Ore",1,1).Ready,"Required expedition elements reserved before unconstrained picks");
        var payout=b.Trades.Single(x=>x.Name=="Gold Coin"&&x.Currency=="Successful Bounty Token");
        check(Quote(payout,2001,1,0)==new Sale(2,2,1,1999),"Bounty bundles round up and deduct only spendable funds");
        var sheet=new Roadmap();sheet.Inputs.Add("Cake",2);sheet.Inputs.Add("Flour",2);
        Spend8(atlas,sheet,new(){{"Flour",6},{"Wheat",3}},new());
        check(sheet.Missing["Wheat"]==15,"Two goals share ingredients without spending them twice");
        var batchData=new FieldData{Goods=new(){{"A",new()},{"B",new()},{"X",new()},{"Y",new()}},Methods=new(){
            ["A"]=[new(){Qty=1,Cost=new(){{"X",1}}}],["B"]=[new(){Qty=1,Cost=new(){{"X",2}}}],["X"]=[new(){Qty=4,Cost=new(){{"Y",2}}}]}};
        var joint=new Roadmap();joint.Inputs.Add("A",1);joint.Inputs.Add("B",1);
        Spend8(batchData,joint,new(),new());
        check(joint.Missing["Y"]==2&&joint.Orders["X"]==4,"Independent goals share batch surplus");
        var old=desk;var file=deskFile;var selected=activeMission;
        IEnumerable<DependencyObject> Walk(DependencyObject node){
            yield return node;for(int j=0;j<VisualTreeHelper.GetChildrenCount(node);j++)
                foreach(var item in Walk(VisualTreeHelper.GetChild(node,j)))yield return item;
        }
        void Show(int id){paint.Remove(id);SelectPage(id);host.UpdateLayout();}
        void Press(string text){
            var btn=Walk(views[activeTab]).OfType<Button>().First(x=>(x.Content as TextBlock)?.Text==text);
            btn.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));host.UpdateLayout();
        }
        try{
            desk=new Desk();deskFile="data/test-eight.json";activeMission="";
            Show(BattleTab);
            var choices=Walk(views[BattleTab]).OfType<ComboBox>().ToArray();
            choices[0].SelectedIndex=4;choices[1].SelectedIndex=1;host.UpdateLayout();
            check(Walk(views[BattleTab]).OfType<TextBlock>().Any(x=>x.Text.Contains("Ground ×1.5")),"Ryu phase swap changes effective counters");
            choices[0].SelectedIndex=12;host.UpdateLayout();
            check(Walk(views[BattleTab]).OfType<TextBlock>().Any(x=>x.Text.Contains("5 / 5 slots")),"Towers cap a large party at five");
            choices[0].SelectedIndex=0;host.UpdateLayout();
            Press("Plan this team");shot("army");
            var army=CurrentMission();
            check(Evaluate(army,false,false).Rows.Where(x=>x.Task.Kind=="Pal").All(x=>x.Owner!=null&&x.Task.Owners.Contains(KeyOf(x.Owner.Pal))),"Owned combat plans preserve exact individual IDs");
            check(activeTab==GoalsTab&&army!=null&&army.Tasks.Where(t=>t.Kind=="Pal").Sum(t=>t.Count)==team.Count&&army.Tasks.Any(t=>t.Kind=="Item"),"Combat passes full team and slab into saved objectives");
            Show(ProgressTab);Press("Open Achievements");Press("Complete");
            check(Desk.Read(deskFile).Marks.Count==1,"Tracker writes through to its own workspace");
            TrackGroup("Research","");host.UpdateLayout();Press("Add to goal");shot("research");
            check(CurrentMission().Tasks.Last().Kind=="Milestone"&&Evaluate(army,false,false).Inputs.ContainsKey("Wood"),"Unfinished laboratory research contributes materials");
            Show(ExpeditionTab);Press("Team  (100)");shot("dispatch");Press("Add to goal");
            check(activeTab==GoalsTab,"Reward target handoff");
            PriceCheck("Wheat");host.UpdateLayout();Press("Compare farm");shot("profit");
            check(activeTab==EconomyTab,"Merchant list opens farm comparison");
            NewMission("Sample",[ItemTask(Product("Cake"),100),new("Pal",normal[0].Card.Id,4,normal[0].Card.Name,normal[0].Build,true),VisitTask(atlas.Points[0])]);
            host.UpdateLayout();Press("Source");shot("source");Press("Make");shot("make");
            var order=CurrentMission();order.Checked.Add("2");RemoveObjective(order,1);
            check(order.Checked.Single()=="1"&&order.Tasks[1].Kind=="Visit","Removing an objective preserves checked-state identity");
            PersistDesk();check(Desk.Read(deskFile).Missions.Count==2,"Named goals and outcomes survive reopening");
            var repeated=team[0].Row.Pal;
            var twice=new Objective("Pal",Species(repeated),1,repeated.Pal.Name,Owners:[KeyOf(repeated)]);
            var reserved=Evaluate(new Mission{Name="Test",Tasks=[twice,twice]},false,false);
            check(reserved.Rows[0].Done&&!reserved.Rows[1].Done,"One Pal cannot fill two goal rows");
            var prev=spec.TargetPal;var traitsBefore=req.AsEnumerable().Select(p=>p.ModelObject).ToArray();
            BreedGoal(new("Pal","JetDragon",1,"Jetragon",["Demon God","Legend"]));
            check(activeTab==Breeding&&spec.TargetPal.ModelObject.InternalName=="JetDragon"&&req.AsEnumerable().Count()==2,"Goal target and passives reach the breeding editor");
            spec.TargetPal=prev;req.CopyFrom(new(traitsBefore));Refresh();
            File.WriteAllText("strategy-checks.txt",$"Combat rankings, one warm run in ms\nNatural  {baseline}\nWith fruit  {all}\nImported  {elapsed}  ({actual.Count} eligible)\nTracker entries  {rows.Length}\nWorking set at sample  {System.Diagnostics.Process.GetCurrentProcess().WorkingSet64/1048576} MiB\n");
        }finally{
            desk=old;deskFile=file;activeMission=selected;
            for(int i=BattleTab;i<=GoalsTab;i++)paint.Remove(i);
        }
    }
}
#endif

