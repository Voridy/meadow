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
using PalCalc.UI.ViewModel.Mapped;
namespace Meadow;

internal partial class Planner {
    string activeMission="";
    static Objective ItemTask(FieldCard c,int qty)=>new("Item",c.Id,qty,c.Name);
    static Objective VisitTask(Spot spot)=>new("Visit",spot.Id,1,spot.Name+"   ·   "+spot.Coords);
    Mission CurrentMission()=>desk.Missions.FirstOrDefault(x=>x.Id==activeMission)??desk.Missions.FirstOrDefault(x=>x.Id==SavedOpt("lastMission",""))??desk.Missions.FirstOrDefault();
    void ShowMission(Mission m){
        activeMission=m?.Id??"";desk.Options["lastMission"]=activeMission;PersistDesk();
        paint.Remove(GoalsTab);SelectPage(GoalsTab);
    }
    void NewMission(string label,List<Objective> entries){
        var m=new Mission{Name=label.Trim(),Tasks=entries};
        desk.Missions.Insert(0,m);ShowMission(m);
    }
    void AppendTask(Objective item){
        var m=CurrentMission();
        if(m==null){NewMission(item.Label,[item]);return;}
        m.Tasks.Add(item);ShowMission(m);
    }
    sealed record Need8(Objective Task,int Index,bool Done,string Status,MatchRow Owner=null,MilestoneRow Unlock=null,Spot Place=null,int ToBreed=0);
    sealed class Roadmap {
        internal List<Need8> Rows=new();
        internal Dictionary<string,long> Inputs=new(FieldData.CI),Missing=new(FieldData.CI),Orders=new(FieldData.CI);
        internal List<string> Notes=new();
        internal Dictionary<int,List<string>> WorkerSteps=new();
        internal Dictionary<string,long> ImplantStock;
        internal long Used;
        internal int Copies;
        internal int Training;
    }
    static void Increase8(Dictionary<string,long> map,string name,long count){
        if(count>0)map[name]=checked(map.GetValueOrDefault(name)+count);
    }
    static void Spend8(FieldData atlas,Roadmap plan,Dictionary<string,long> stash,Dictionary<string,int> recipes){
        // All objectives reserve from the same stock. Prior batch leftovers become inventory for subsequent work.
        foreach(var goal in plan.Inputs){
            if(!atlas.Goods.ContainsKey(goal.Key))throw new InvalidOperationException("Missing item in this data pack: "+goal.Key);
            var sheet=OrderSheet.Plan(atlas,goal.Key,goal.Value,stash,recipes,true);
            foreach(var x in sheet.Spent){stash[x.Key]-=x.Value;plan.Used=checked(plan.Used+x.Value);}
            foreach(var x in sheet.Extra)Increase8(stash,x.Key,x.Value);
            foreach(var x in sheet.Missing)Increase8(plan.Missing,x.Key,x.Value);
            foreach(var x in sheet.Steps.AsEnumerable().Reverse()){
                Increase8(plan.Orders,x.Item,x.Made);
                if(x.Cycle)plan.Notes.Add("Gather "+atlas.Title(x.Item)+" to break the recipe loop.");
            }
        }
    }
    Roadmap Evaluate(Mission m,bool inventory,bool overrides,ISet<Objective> solving=null){
        var plan=new Roadmap();
        var stash=StockForBreeding(inventory,overrides);
        var tasks=m.Tasks.Select((t,i)=>(t,i)).ToArray();
        var ledger=tasks.Any(x=>x.t.Kind=="Milestone")?Checklist().GroupBy(x=>x.Key).ToDictionary(g=>g.Key,g=>g.First()):new Dictionary<string,MilestoneRow>();
        var usedPals=new HashSet<PalInstance>();
        var neededKeys=new HashSet<string>(FieldData.CI);
        var fixedKeys=tasks.Where(x=>x.t.Owners!=null&&!m.Checked.Contains(x.i.ToString(CultureInfo.InvariantCulture))).SelectMany(x=>x.t.Owners).ToHashSet();
        var pending=new Dictionary<string,long>(stash,FieldData.CI);
        var locked=new HashSet<string>();
        var stock=new Dictionary<string,long>(stash,FieldData.CI);
        foreach(var (entry,index) in tasks){
            if(entry.Kind=="Item"&&!m.Checked.Contains(index.ToString(CultureInfo.InvariantCulture)))
                stock[entry.Id]=Math.Max(0,stock.GetValueOrDefault(entry.Id)-entry.Count);
        }
        var seats=AllocateCrew(m,plan,usedPals,fixedKeys,stock);
        void AddQuote(Objective item,int count){
            if(item.Path is not {} path||count<=0||solving?.Contains(item)==true)return;
            Increase8(plan.Inputs,"Cake",checked(path.Normal*count));
            Increase8(plan.Inputs,"Cake05",checked(path.Special*count));
            Increase8(plan.Inputs,"Money",checked(path.Gold*count));
            foreach(var id in path.Implants??[]){
                Increase8(plan.Inputs,id,count);
                stock[id]=stock.GetValueOrDefault(id)-count;
                if(stock[id]<0)plan.Notes.Add(item.Label+" needs additional disposable implants. Solve again to check current inventory.");
            }
            if(path.StockChecked!=OptimizeCost)plan.Notes.Add(item.Label+" was solved with different cost settings. Solve again to update.");
            if(path.Stamp!=0&&storeData?.Modified.Ticks!=path.Stamp)plan.Notes.Add(item.Label+" has a breeding estimate from an earlier scan. Solve again to update it.");
        }
        plan.ImplantStock=stock;
        foreach(var (t,i) in tasks){
            string pos=i.ToString(CultureInfo.InvariantCulture);
            if(m.Checked.Contains(pos)){plan.Rows.Add(new(t,i,true,"Completed manually"));continue;}
            switch(t.Kind){
                case "Milestone":{
                    var x=ledger.GetValueOrDefault(t.Id);bool done=x!=null&&Done(x);
                    if(!done&&x?.Source?.Cost is {} cost&&locked.Add(t.Id))foreach(var pair in cost){
                        if(Product(pair.Key) is {} item)Increase8(plan.Inputs,item.Id,pair.Value);
                        else plan.Notes.Add("Unmapped material: "+pair.Key);
                    }
                    if(!done&&x?.Group=="Schematics"&&x.Card!=null&&locked.Add("item:"+t.Id))Increase8(plan.Inputs,x.Card.Id,1);
                    plan.Rows.Add(new(t,i,done,x==null?"Entry unavailable":x.Group+"   ·   "+x.Hint,null,x,x?.Pin));break;}
                case "Pal":{
                    if(seats.TryGetValue(i,out var seat)){
                        int remaining=seat.Remaining(t);
                        var state=$"{seat.Kept.Count-seat.Changes} / {t.Count} match";
                        if(seat.Changes>0)state+=$"   ·   {seat.Changes} surgery";
                        if(remaining>0)state+=$"   ·   {remaining} to breed";
                        if(t.Path!=null&&remaining>0)state+="   ·   path budgeted";
                        AddQuote(t,remaining);plan.WorkerSteps[i]=seat.Operations;
                        plan.Rows.Add(new(t,i,remaining==0&&seat.Changes==0,state,seat.Kept.FirstOrDefault(),ToBreed:remaining));
                        break;
                    }
                    var movePlan=MoveSteps(t);
                    bool MissingMove(PalInstance p,MoveStep step)=>!(p.ActiveSkills??[]).Concat(p.EquippedActiveSkills??[]).Any(x=>x?.InternalName==step.Skill?.InternalName);
                    int hits(PalInstance p)=>(t.Traits??[]).Count(s=>Skills(p).Any(z=>Fold(z)==Fold(s)));
                    var chosen=t.Owners?.ToHashSet();
                    var owners=roster.Where(r=>Species(r.Pal)==t.Id&&(!t.Alpha||r.Pal.IsAlpha==true)&&!usedPals.Contains(r.Pal)&&(chosen==null?!fixedKeys.Contains(KeyOf(r.Pal)):chosen.Contains(KeyOf(r.Pal))))
                        .OrderByDescending(r=>hits(r.Pal)-movePlan.Count(move=>move.Required&&MissingMove(r.Pal,move))).ThenByDescending(r=>Stars(r.Pal)).ThenByDescending(r=>r.Pal.Level).Take(t.Count).ToArray();
                    int needTraits=0,missing=0,training=0,needsMoves=0;
                    foreach(var unit in owners){
                        var p=unit.Pal;usedPals.Add(p);
                        if(hits(p)<(t.Traits?.Length??0))needTraits++;
                    }
                    missing=t.Count-owners.Length;string note=$"{owners.Length:N0} / {t.Count:N0} reserved";
                    if(missing>0)note+=chosen==null?$"   ·   Acquire {missing:N0}":$"   ·   {missing:N0} assigned Pals not found";
                    int breed=missing+owners.Count(o=>hits(o.Pal)<(t.Traits?.Length??0)||movePlan.Any(m=>m.Required&&MissingMove(o.Pal,m)));
                    bool fixedSource=PassiveCatalog.NoEgg.Contains(t.Id);
                    if(chosen!=null||fixedSource)breed=0;
                    if(fixedSource&&missing>0)plan.Notes.Add(PassiveCatalog.Limit(t.Id));
                    if(t.Moves?.Length>0&&t.Train&&(chosen!=null||fixedSource)){
                        var operations=new List<string>();
                        void DirectCosts(PalInstance pal,int count){
                            if(count==0)return;
                            foreach(string n in t.Traits??[]){
                                if(!Traits.TryGetValue(Fold(n),out var trait)||PassiveCatalog.Carries(pal,trait))continue;
                                if(!t.DirectOnly&&!fixedSource&&Donors.Get(t.Id,trait)!=null){
                                    operations.Add(n+" · use a replacement hatchling. Breeding cannot change an existing individual.");
                                    continue;
                                }
                                if(!trait.SupportsSurgery){
                                    if(pal!=null||n!="Homeostasis")operations.Add(n+" · another Pal is required. No surgery option.");
                                    continue;
                                }
                                Increase8(plan.Inputs,"Money",(long)trait.SurgeryCost*count);
                                string key=trait.SurgeryRequiredItem;
                                if(Consumable(trait)){
                                    Increase8(plan.Inputs,key,count);
                                    stock[key]=stock.GetValueOrDefault(key)-count;
                                    if(stock[key]<0)plan.Notes.Add(t.Label+" · "+n+" requires additional disposable stock. Hover over the passive for its source.");
                                }else if(key!=null&&!ManualKey(trait)&&stock.GetValueOrDefault(key)<1&&neededKeys.Add(key)){
                                    Increase8(plan.Inputs,key,1);
                                }
                                operations.Add($"{(pal==null?t.Label:pal.NickName??t.Label)} · {n} ×{count}   ·   {trait.SurgeryCost*(long)count:N0} gold"+
                                    (key==null?"":Consumable(trait)?"   ·   disposable":"   ·   reusable key"));
                            }
                        }
                        foreach(var person in owners)DirectCosts(person.Pal,1);
                        if(fixedSource)DirectCosts(null,missing);
                        if(operations.Count>0)plan.WorkerSteps[i]=operations;
                    }
                    AddQuote(t,breed);
                    if(t.Path!=null&&breed>0)note+=$"   ·   {breed:N0} paths budgeted";
                    foreach(var step in movePlan){
                        if(step.Native)continue;
                        int needed=owners.Count(o=>MissingMove(o.Pal,step))+missing;
                        if(needed==0)continue;
                        if(step.Fruit!=null)Increase8(plan.Inputs,step.Fruit,needed);
                        else if(!step.Inherit)plan.Notes.Add($"Check {step.Name} for {needed} × {t.Label}.");
                        string verb=step.Fruit!=null?"Teach":step.Inherit?"Inherit":"Check";
                        note+=$"   ·   {verb} {step.Name} ×{needed}";needsMoves+=needed;
                    }
                    if(needTraits>0)note+=$"   ·   {needTraits} need traits";
                    if(t.Train){
                        var soul=new SoulPlan();int copies=0;
                        void Budget(PalInstance p,int qty){
                            if(qty<=0)return;
                            var ranks=p?.SoulRanks is {Length:4}?p.SoulRanks:new int[4];
                            int[] target=[20,20,20,ranks[3]];
                            var iv=Ivs(p);int extra=TrainingMath.Need(Stars(p),4,TrainingMath.Credit(Stars(p),Meta(p))??0);
                            copies=checked(copies+extra*qty);
                            soul.Add(ranks,target,qty);
                            for(int k=0;k<3;k++)Increase8(plan.Inputs,fruitIds[k],TrainingMath.Fruit(iv[k],100)*(long)qty);
                            int trustPoints=t.ProjectedTrust is >0 and <=10?Math.Max(0,TrainingMath.Trust[t.ProjectedTrust]-(Meta(p)?.Points??0)):0;
                            if(trustPoints>0)Increase8(plan.Inputs,"AffectionFruit_01",((trustPoints+19999)/20000)*(long)qty);
                            if(p==null||p.Level<t.Level||extra>0||iv.Min()<100||ranks.Take(3).Min()<20||trustPoints>0)training+=qty;
                        }
                        foreach(var o in owners)Budget(o.Pal,1);Budget(null,missing);
                        for(int k=0;k<4;k++)Increase8(plan.Inputs,soulIds[k],soul.Direct[k]);
                        plan.Copies=checked(plan.Copies+copies);plan.Training+=training;
                        note+=$"   ·   {training:N0} to train   ·   {copies:N0} feeder copies";
                    }
                    plan.Rows.Add(new(t,i,missing+needTraits+training+needsMoves==0,note,owners.FirstOrDefault(),ToBreed:breed));break;}
                case "Item":{
                    long reserve=Math.Min(t.Count,pending.GetValueOrDefault(t.Id));
                    pending[t.Id]=pending.GetValueOrDefault(t.Id)-reserve;
                    Increase8(plan.Inputs,t.Id,t.Count);
                    plan.Rows.Add(new(t,i,reserve==t.Count,$"{reserve:N0} / {t.Count:N0} held before crafting"));break;}
                case "Visit":plan.Rows.Add(new(t,i,false,"Travel to the marked position",Place:atlas.Points.FirstOrDefault(p=>p.Id==t.Id)));break;
                default:plan.Rows.Add(new(t,i,false,"Manual step"));break;
            }
        }
        if(plan.Copies>0)Increase8(plan.Inputs,"Cake",plan.Copies);
        Spend8(atlas,plan,stash,prefsBook.Recipes);
        return plan;
    }
    static string CopyMission(Mission m,Roadmap p,FieldData data){
        var t=new StringBuilder(m.Name+"\n");
        foreach(var x in p.Rows)t.AppendLine($"{(x.Done?"[x]":"[ ]")} {x.Task.Count} × {x.Task.Label}  {x.Status}  {string.Join(", ",x.Task.Traits??[])}");
        foreach(var group in p.WorkerSteps.Values)foreach(var change in group)t.AppendLine("Surgery   "+change);
        foreach(var row in p.Rows.Where(x=>x.ToBreed>0&&x.Task.Path!=null)){
            t.AppendLine($"Breeding ×{row.ToBreed}   {row.Task.Label}");
            foreach(var line in row.Task.Path.Steps)t.AppendLine("    "+line);
        }
        foreach(var obj in m.Tasks.Where(x=>x.Moves?.Length>0))t.AppendLine(obj.Label+"    "+string.Join(", ",obj.Moves));
        foreach(var kv in p.Missing)t.AppendLine($"Source\t{data.Title(kv.Key)}\t{kv.Value}");
        foreach(var kv in p.Orders)t.AppendLine($"Make\t{data.Title(kv.Key)}\t{kv.Value}");
        foreach(var s in p.Notes)t.AppendLine(s);
        return t.ToString();
    }
    static void RemoveObjective(Mission m,int index){
        m.Tasks.RemoveAt(index);
        m.Checked=m.Checked.Select(s=>int.Parse(s,CultureInfo.InvariantCulture)).Where(i=>i!=index)
            .Select(i=>(i>index?i-1:i).ToString(CultureInfo.InvariantCulture)).ToHashSet();
    }
}

