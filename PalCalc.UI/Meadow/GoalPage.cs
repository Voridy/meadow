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

    FrameworkElement GoalsPage(){
        var left=TitleBar("Goal planner","Combine builds, supplies and travel in one checklist.");
        var right=Col();var scroll=Scroll(right);
        var m=CurrentMission();int page=0,kind=0,mode=0;
        bool use=true,overrides=true,train=false,confirm=false;
        var caption=Edit("",65,"Name for a new plan or rename");
        var qty=Edit("1",7,"Quantity to add");
        var hits=Col();var hint=T("",12,Gold,false,true);
        var cost=Col();TextBox lookup=null;
        lookup=Field("Search or add a task",Search,out var frame);
        if(m!=null){
            left.Add(Form("Active plan",Pick(desk.Missions.Select(x=>x.Name),desk.Missions.IndexOf(m),i=>ShowMission(desk.Missions[i]))));
        }
        left.Add(Form("Plan name",caption));
        left.Add(Buttons(Small("New plan",()=>NewMission(caption.Text.Trim()==""?"Plan "+(desk.Missions.Count+1):caption.Text,[]),true),
            m==null?null:Small("Rename",()=>{if(caption.Text.Trim()!=""){m.Name=caption.Text.Trim();ShowMission(m);}})));
        left.Add(Form("Add objective",Pick(new[]{"Item or recipe","Pal","Map stop","Progress milestone","Custom task"},0,i=>{kind=i;lookup.Clear();Search("");})));
        left.Add(Cells(Form("Quantity",qty),Form("Pal training",Tick("Max stats",false,b=>train=b))));
        left.Add(frame);left.Add(hint);left.Add(hits);
        left.Add(Heading("Inventory"));
        if(save!=null)left.Add(cost);
        left.Add(Tick("Use scanned stock",true,b=>{use=b;Refresh();}));
        left.Add(Tick("Use Craft stock overrides",true,b=>{overrides=b;Refresh();}));
        left.Add(Note("Each plan has its own budget. A task checked by hand is treated as fulfilled and its inputs are released."));
        if(m!=null){
            var delete=Small("Remove plan",null);delete.Click+=(s,e)=>{
                if(!confirm){confirm=true;delete.Content="Confirm removal";return;}
                desk.Missions.Remove(m);ShowMission(desk.Missions.FirstOrDefault());
            };left.Add(delete);
        }
        void Search(string s){
            hits.Children.Clear();hint.Text="";
            var q=Fold(s);if(q=="")return;
            void Choice(string name,Func<int,Objective> build){
                var b=Small(name,()=>{
                    if(kind<=1&&!Whole(qty.Text,1,kind==1?999:9999999,out _)){hint.Text=kind==1?"Use 1–999 Pals.":"Use 1–9,999,999 items.";return;}
                    var task=build(kind>1?1:int.Parse(qty.Text,CultureInfo.InvariantCulture));
                    if(m==null){NewMission(caption.Text.Trim()==""?task.Label:caption.Text,[task]);return;}
                    m.Tasks.Add(task);PersistDesk();lookup.Clear();mode=0;Refresh();
                });
                b.ToolTip=name;b.HorizontalContentAlignment=HorizontalAlignment.Left;hits.Add(b);
            }
            if(kind<2){
                var list=kind==0?atlas.Items:atlas.Pals;
                foreach(var x in list.Where(x=>(kind!=0||!InvalidImplant(x))&&Fold(x.Name+x.Id).Contains(q)).OrderByDescending(x=>x.FoldedName==q).ThenByDescending(x=>x.FoldedName.StartsWith(q)).ThenBy(x=>x.Name).Take(7))
                    Choice(x.Name,n=>kind==0?ItemTask(x,n):new("Pal",x.Id,n,x.Name,null,train));
            }else if(kind==2){
                var coords=Spot.ParseCoords(s);
                foreach(var x in atlas.Points.Where(x=>x.Matches(q,coords)).Take(7))
                    Choice(x.Name+"   "+x.Coords,n=>VisitTask(x));
            }else if(kind==3){
                foreach(var x in Checklist().Where(x=>Fold(x.Name+x.Hint+x.Group).Contains(q)).OrderByDescending(x=>Fold(x.Name)==q).Take(7))
                    Choice(x.Name+"   ·   "+x.Group,n=>MarkTask(x));
            }else Choice("Add task",n=>new("Task","",1,s.Trim()));
            if(hits.Children.Count==0)hint.Text="No matches in this category.";
        }
        void Refresh(){page=0;Draw();}
        void Draw(){
            right.Children.Clear();scroll.ScrollToTop();
            cost.Children.Clear();
            if(save!=null)cost.Add(ExpandArea("Breeding and surgery",CostSettings(Refresh,m==null||m.Tasks.Count==0)));
            if(m==null||m.Tasks.Count==0){
                right.Add(Banner(m?.Name??"Start a plan","Choose an objective on the left and search for a Pal, item, location or milestone. Clicking a result adds it immediately."));
                right.Add(Heading("Quick starts"));
                right.Add(PagerBar("Breeding supply run","Budget 100 cakes after stock, including milling wheat into flour.",
                    Buttons(Small("Plan 100 cakes",()=>NewMission("Breeding supplies",[ItemTask(atlas.Goods["Cake"],100)]),true),Small("Open breeding supplies",()=>SetOrder("Cake")))));
                right.Add(PagerBar("Build a raid army","Use Combat to choose a boss, compare skills and send a lineup and summon item to a new plan.",
                    Buttons(Small("Choose a boss",()=>SelectPage(BattleTab)),Small("Expeditions",()=>SelectPage(ExpeditionTab)))));
                right.Add(PagerBar("Finish an unlock","Add research projects with their supply lists or pick missing entries from your Paldeck.",
                    Buttons(Small("Research",()=>TrackGroup("Research","")),Small("Paldeck",()=>TrackGroup("Paldeck","")))));
                return;
            }
            Roadmap result;
            try{result=Evaluate(m,use,overrides);}
            catch(Exception ex) when(ex is ArgumentException or InvalidOperationException or OverflowException){
                right.Add(Banner("Review plan size or data",ex.Message,Gold));
                foreach(var pair in m.Tasks.Select((t,i)=>(t,i)).Reverse().Take(20))right.Add(Small("Remove "+pair.t.Label,()=>{RemoveObjective(m,pair.i);PersistDesk();Refresh();}));return;
            }
            int k=result.Rows.Count(x=>x.Done);
            var summary=Col(T(m.Name,21,Ink,true,true),Gauge(k/(double)m.Tasks.Count),
                Note($"{k:N0} / {m.Tasks.Count:N0} complete    ·    Source {result.Missing.Count:N0}    ·    Make {result.Orders.Count:N0}",Ink),
                Buttons(Small("Objectives",()=>{mode=0;Refresh();},mode==0),Small("Source",()=>{mode=1;Refresh();},mode==1),
                    Small("Make",()=>{mode=2;Refresh();},mode==2),Small("Copy plan",()=>Clipboard.SetText(CopyMission(m,result,atlas)))));
            if(m.Tasks.Any(t=>t.WorkJob>=0))summary.Add(Note($"Worker builds   ·   {result.Rows.Where(r=>r.Task.WorkJob>=0).Sum(r=>r.ToBreed)} to breed. Training, stars and work levels are separate. Check Alpha hatches manually.",Blue));
            if(save!=null){
                summary.Add(CostToggle(Refresh));
                var queue=result.Rows.Where(NeedsPath).Select(x=>x.Task).ToArray();
                if(goalSolving)summary.Add(Small("Stop queue",StopGoals));
                else if(queue.Length>0&&!solverInUse&&!(use&&WaitingForStock))summary.Add(Small($"Solve breeding paths  ·  {queue.Length}",()=>_=SolveGoals(m,queue,use,overrides),true).Tip("Starts one solver target at a time using the current breeding settings. Replaces the active draft."));
                if(goalReport!="")summary.Add(Note(goalReport,Blue));
            }
            if(use&&storeData==null)summary.Add(Note(save==null?"Offline plan. Enter stock in Craft to model supplies.":"Storage unavailable or scanning. Estimates will update on scan.",Gold));
            if(result.Training>0)summary.Add(Note($"{result.Training} training targets    ·    {result.Copies:N0} additional feeder copies. Allow one cake per feeder, extra eggs for donors and failed rolls. Training budgets the selected level (default 80), 100 IVs, four stars and +20 combat souls. New units start from zero. Valid partial copies are deducted.",Gold));
            foreach(string note in result.Notes.Distinct())summary.Add(Note(note,Gold));
            right.Add(Block(summary));
            if(mode==0){
                Paging(right,result.Rows.Count,page,8,i=>{page=i;Draw();});
                foreach(var row in result.Rows.Skip(page*8).Take(8)){
                    var t=row.Task;var key=row.Index.ToString(CultureInfo.InvariantCulture);
                    var body=Col(T((row.Index+1)+".   "+(t.Count>1?t.Count+" × ":"")+t.Label,17,Ink,true,true),
                        Note((row.Done?"Ready   ·   ":"")+row.Status,row.Done?Mint:Dim));
                    if(t.WorkJob>=0)body.Add(Note(t.WorkJob<12?jobLabels[t.WorkJob]:"Support slot",Blue));
                    if(t.Alpha)body.Add(Note("Alpha needed. Confirm the hatch before counting this worker.",Gold));
                    if(t.Moves?.Length>0&&t.Traits==null&&t.Owners!=null)body.Add(Note("Older combat plan. Set breeding target recovers passive sets from your assigned Pals.",Gold));
                    if(result.WorkerSteps.TryGetValue(row.Index,out var steps)&&steps.Count>0){
                        var notes=Col();foreach(var step in steps)notes.Add(Note(step,Ink));
                        body.Add(ExpandArea("Passive changes   ·   "+steps.Count,notes));
                    }
                    if(t.Moves?.Length>0)body.Add(Note(string.Join("   ·   ",t.Moves),Ink));
                    if(t.Train&&t.Moves?.Length>0)body.Add(Note((t.DirectOnly?"Direct upgrades   ·   ":"")+$"Target Trust {t.ProjectedTrust}"+(t.Awaken?"   ·   Awakening assumed. Check in game.":""),Blue));
                    if(t.HatchMoves?.Length>0)body.Add(Note("Required at hatch   ·   "+string.Join(", ",t.HatchMoves),Mint));
                    if(t.Traits?.Length>0)body.Add(TraitPanel(t.Id,t.Traits,t.Count==1?row.Owner?.Pal:null,t.Count,use,overrides,t.DirectOnly));
                    var tools=Buttons();
                    if(t.Kind=="Pal"&&atlas.Species.TryGetValue(t.Id,out var c)){
                        tools.Add(Small("Palpedia",()=>Open(c)));tools.Add(WikiButton(c));
                        if(TargetButton(t) is {} send)tools.Add(send);
                        if(save!=null&&!solverInUse&&!goalSolving&&!(use&&WaitingForStock)&&NeedsPath(row))tools.Add(Small("Solve & budget",()=>_=SolveGoals(m,[t],use,overrides)));
                        if(t.Path is {} path){
                            var details=Col(Note($"{path.Normal:N0} normal cakes   ·   {path.Special:N0} special   ·   {path.Gold:N0} gold per path",Blue),
                                Note("Each missing unit repeats the full estimate. Reusing intermediate parents may reduce it. Moves and training are budgeted separately."));
                            foreach(var entry in path.Steps)details.Add(Note(entry,Ink));
                            foreach(var wild in path.Wild)if(atlas.Habitat[wild].Any())details.Add(Small("Find wild "+atlas.Species.GetValueOrDefault(wild)?.Name,()=>ShowPlaces(wild,"")));
                            details.Add(Small("Remove estimate",()=>{m.Tasks[row.Index]=t with{Path=null};PersistDesk();Draw();}));
                            body.Add(ExpandArea("Breeding steps",details));
                        }
                        if(atlas.Habitat[t.Id].Any())tools.Add(Small("Habitats",()=>ShowPlaces(t.Id,"")));
                        tools.Add(Small("Upgrades",()=>GoUpgrade(row.Owner?.Pal,t.Traits,t.Id,job:t.WorkJob,trust:t.Train?t.ProjectedTrust:10)));
                        if(!row.Done&&t.Owners!=null&&t.Traits?.Length>0&&save!=null&&!goalSolving)tools.Add(Small("Plan replacements separately",()=>NewMission("Breed "+t.Label,[t with{Owners=null,Path=null,DirectOnly=false}])));
                        if(row.Owner!=null)tools.Add(Small("Find Pal",()=>FindOwned(row.Owner.Pal)));
                    }
                    if(t.Kind=="Item"&&atlas.Goods.TryGetValue(t.Id,out var item)){
                        tools.Add(Small("Item",()=>Open(item)));tools.Add(WikiButton(item));
                        if(atlas.Methods.ContainsKey(item.Id))tools.Add(Small("Craft quantity",()=>CraftGoal(item.Id,t.Count)));
                    }
                    if(row.Place!=null)tools.Add(Small("Map",()=>Locate(row.Place)));
                    if(row.Unlock!=null)tools.Add(Small("Progress",()=>TrackGroup(row.Unlock.Group,row.Unlock.Name)));
                    if(t.Kind is "Pal" or "Item")tools.Add(Small("Set quantity",()=>{
                        if(!Whole(qty.Text,1,t.Kind=="Pal"?999:9999999,out int n)){hint.Text="Enter a valid quantity on the left.";return;}
                        m.Tasks[row.Index]=t with {Count=n,Owners=t.Owners!=null&&n>t.Owners.Length?null:t.Owners};m.Checked.Remove(key);PersistDesk();Draw();
                    }).Tip("Apply Quantity from the left panel"));
                    tools.Add(Small(m.Checked.Contains(key)?"Reopen":"Mark done",()=>{
                        if(!m.Checked.Remove(key))m.Checked.Add(key);PersistDesk();Draw();
                    }));
                    tools.Add(Small("Remove",()=>{RemoveObjective(m,row.Index);PersistDesk();Refresh();}));
                    body.Add(tools);right.Add(Block(body));
                }
            }else{
                var values=(mode==1?result.Missing.OrderByDescending(x=>x.Value).ToArray():result.Orders.ToArray());
                if(values.Length==0)right.Add(Note(mode==1?"No outstanding raw materials.":"No products left to make."));
                Paging(right,values.Length,page,10,i=>{page=i;Draw();});
                foreach(var (id,count) in values.Skip(page*10).Take(10)){
                    var name=atlas.Title(id);
                    var tools=Buttons(Small("Details",()=>ViewStock(id)));
                    string status=mode==1?"Outstanding supply":"Gross batch output";
                    var line=desk.Lines.Where(x=>x.Item==id).Sum(x=>x.Made-x.Spent);
                    if(line>0)status+=$"    ·    {BriefHours(count/line)} at {line:N1} / h";
                    if(FieldData.Nodes.TryGetValue(id,out var node))tools.Add(Small("Farm route",()=>UseSource(node)));
                    if(Book8.Expeditions.Any(x=>x.Drops.ContainsKey(name)))tools.Add(Small("Expeditions",()=>ToExpeditions(name)));
                    if(Book8.Trades.Any(x=>x.Name==name))tools.Add(Small("Offers",()=>PriceCheck(name)));
                    if(atlas.Methods.ContainsKey(id)&&count<=1000000000)tools.Add(Small("Craft quantity",()=>CraftGoal(id,(int)count)));
                    if(id=="DogCoin")tools.Add(Small("Mimog route",()=>UseSource("Mimog")));
                    if(id=="BountyProof_1")tools.Add(Small("Bounty route",()=>UseSource("Bounty Targets")));
                    right.Add(PagerBar($"{count:N0} × {name}",status,tools));
                }
            }
        }
        paint[GoalsTab]=Draw;return WorkPanel(left,scroll,300);
    }

}

