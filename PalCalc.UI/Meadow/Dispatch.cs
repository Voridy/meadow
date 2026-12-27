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

    sealed record DispatchPal(FieldCard Card,MatchRow Row,long Value,string[] Affinities);
    sealed record RunPlan(Journey Area,DispatchPal[] Team,long Strength,int Matched,double Scale,double Minutes,double Yield,long Samples=0){
        internal bool Ready=>Matched>=Area.Count&&Scale>0;
        internal double Hourly=>Yield*60/Minutes;
    }
    static RunPlan Dispatch(Journey e,DispatchPal[] pool,int size,string target,double bonus,double duration,long? manual=null,int? matches=null){
        var matching=pool.Where(x=>x.Affinities.Contains(e.Type)).Take(Math.Min(e.Count,size)).ToArray();
        var taken=matching.ToHashSet();
        var team=matching.Concat(pool.Where(x=>!taken.Contains(x))).Take(size).ToArray();
        var score=manual??team.Sum(x=>x.Value);
        int count=matches??matching.Length;
        double factor=count>=e.Count?YieldScale((double)score/e.Power)*bonus:0;
        return new(e,team,score,count,factor,e.Minutes*duration,e.Drops.GetValueOrDefault(target)*factor);
    }
    static RunPlan CalibrateTrip(RunPlan source,long trips,long items,double minutes){
        if(!source.Ready||trips<1||items<0||minutes<=0)return source;
        return source with{Yield=(double)items/trips,Minutes=minutes/trips,Samples=trips};
    }
    string dispatchFocus="";
    void ToExpeditions(string name){
        dispatchFocus=name;paint.Remove(ExpeditionTab);SelectPage(ExpeditionTab);
    }
    FrameworkElement ExpeditionPage(){
        var left=TitleBar("Expeditions","Maximize target drops per hour.");
        var right=Col();var scroll=Scroll(right);
        var runs=Book8.Expeditions;
        left.Add(Note("Owned Alpha HP includes an estimated 20% bonus. Use displayed power to calibrate the team."));
        var items=runs.SelectMany(e=>e.Drops.Keys).Distinct().Order().ToArray();
        string goal=items.Contains(dispatchFocus)?dispatchFocus:"Glistening Ancient Relic";dispatchFocus="";
        int source=save==null?1:0,page=0,output=0;
        bool free=false,eligible=false;
        string selected="";
        bool measured=SavedOpt("dispatch-observed","1")=="1";
        var capacity=Edit("100",3,"Maximum team size");
        var need=Edit("100",8,"Desired count");
        var bonus=Edit("0",6,"Displayed reward bonus, percent");
        var faster=Edit("0",5,"Reduction from nominal dispatch time");
        var power=Edit("10000000",10,"Use the total displayed on your station");
        var count=Edit("20",3,"Number matching the element of each area");
        StackPanel manualBox=null;
        var selector=DropList(items,goal,s=>{goal=s;selected="";Refresh();});
        left.Add(Form("Desired drop",selector));
        left.Add(Cells(Form("Goal qty",need),Form("Slots",capacity)));
        left.Add(Form("Team source",Pick(new[]{"Imported roster","Manual firepower","Perfect copies • estimate"},source,i=>{source=i;Refresh();})));
        left.Add(Tick("Idle Palbox only",free,b=>{free=b;Refresh();}));
        left.Add(Tick("Show eligible only",eligible,b=>{eligible=b;selected="";Refresh();}));
        manualBox=Col(Form("Station firepower",power),Form("Matching element count",count));
        left.Add(manualBox);
        left.Add(Cells(Form("Reward +%",bonus),Form("Time −%",faster)));
        left.Add(Buttons(Small("Recalculate",Refresh,true),Small("Max yield",()=>{bonus.Text="34.8";Refresh();})));
        left.Add(Tick("Prefer measured runs",measured,v=>{measured=v;SaveOpt("dispatch-observed",v?"1":"0");selected="";Refresh();}));
        left.Add(Note("Research and server settings vary. Enter the effective bonus and time reduction shown in your game. Check unlocks before sending."));
        left.Add(Buttons(Small("Research",()=>TrackGroup("Research","Expedition")),Small("Economy",()=>SelectPage(EconomyTab))));
        void Refresh(){page=0;Show();}
        void Show(){
            right.Children.Clear();scroll.ScrollToTop();
            manualBox.Visibility=source==1?Visibility.Visible:Visibility.Collapsed;
            try{
                int n=Integer(capacity.Text,1,100,"Slots"),qty=Integer(need.Text,1,99999999,"Goal");
                double boost=1+Num(bonus.Text,0,1000,"Reward bonus")/100,time=1-Num(faster.Text,0,95,"Time reduction")/100;
                long? manual=source==1?Integer(power.Text,0,2000000000,"Firepower"):null;
                int? matches=source==1?Math.Min(n,Integer(count.Text,0,100,"Matching Pals")):null;
                DispatchPal[] bank=[];
                if(source==0)bank=Candidates(free).Select(r=>{
                    var c=atlas.Species[Species(r.Pal)];return new DispatchPal(c,r,Stats8(c,r.Pal).Strength(Stars(r.Pal)),Types(c));
                }).OrderByDescending(x=>x.Value).ToArray();
                if(source==2)bank=atlas.Pals.Select(c=>new DispatchPal(c,null,Stats8(c).Strength(4),Types(c))).OrderByDescending(x=>x.Value).ToArray();
                string Key(RunPlan r)=>FormattableString.Invariant($"dispatch|{r.Area.Name}|{r.Area.Tier}|{goal}|{r.Strength}|{boost:R}|{time:R}");
                (long n,long items,double mins) Recorded(RunPlan r){
                    var entry=SavedOpt(Key(r),"").Split('|');
                    if(entry.Length==3&&long.TryParse(entry[0],out long n)&&long.TryParse(entry[1],out long items)&&double.TryParse(entry[2],NumberStyles.Float,CultureInfo.InvariantCulture,out double mins))return(n,items,mins);
                    return (0,0,0);
                }
                var results=runs.Where(e=>e.Drops.ContainsKey(goal)).Select(e=>{
                    var pool=bank;
                    if(source==2&&bank.Length>0){
                        var first=bank.FirstOrDefault(x=>x.Affinities.Contains(e.Type));
                        var units=Enumerable.Range(0,n).Select(i=>i<e.Count&&first!=null?first:bank[0]).OrderByDescending(x=>x.Value).ToArray();
                        var total=units.Sum(x=>x.Value);
                        int k=units.Count(x=>x.Affinities.Contains(e.Type));
                        return Dispatch(e,[],n,goal,boost,time,total,k) with {Team=units};
                    }
                    return Dispatch(e,pool,n,goal,boost,time,manual,matches);
                }).Select(x=>{var (n9,i9,t9)=Recorded(x);return measured?CalibrateTrip(x,n9,i9,t9):x;}).Where(x=>!eligible||x.Ready).OrderByDescending(x=>x.Hourly).ThenBy(r=>r.Area.Power).ToArray();
                var best=results.FirstOrDefault(x=>x.Area.Name==selected)??results.FirstOrDefault();
                if(best==null){right.Add(Banner("No eligible routes","Uncheck Show eligible only to review missing firepower and type requirements.",Gold));return;}
                var e=best.Area;
                var product=Product(goal);
                long have=product==null?0:available.GetValueOrDefault(product.Id);long leftToGet=Math.Max(0,qty-have);
                var top=Col(T(goal,21,Ink,true,true),Note($"{have:N0} on hand    ·    {leftToGet:N0} remaining    ·    {results.Length} matching areas"),
                    T(best.Ready?$"{best.Hourly:N2} / h   ·   {best.Yield:N2} per trip":"Team requirements unmet",18,best.Ready?Mint:Gold,true,true));
                if(best.Samples>0)top.Add(Note($"Recorded mean of {best.Samples} trips at this power and bonus.",Mint));else top.Add(Note("Modeled reward rate. Log a station run below to calibrate."));
                if(best.Ready&&best.Yield>0){
                    var trips=Math.Ceiling(leftToGet/best.Yield);
                    top.Add(Note($"{trips:N0} trips at mean yield   ·   {BriefHours(trips*best.Minutes/60)} without downtime. Actual drops vary."));
                }
                top.Add(Buttons(product==null?null:Small("Item details",()=>Open(product)),product==null?null:WikiButton(product),product==null?null:Small("Add to goal",()=>AppendTask(ItemTask(product,qty)),true)));
                right.Add(Block(top));
                if(best.Ready){
                    var r0=Recorded(best);
                    var trips9=Edit("1",7,"Run count");var drops9=Edit("",9,"Total drops");var minutes9=Edit("",9,"Total minutes");
                    var status=Note($"Matched trips {r0.n:N0}    ·    {r0.items:N0} drops over {r0.mins:N2} min");
                    right.Add(ExpandArea("Record trips for "+e.Name,Col(status,Note("Match the area, item, exact team power and station modifiers. Enter totals including runs with zero drops. Other drops retain their reference rates."),
                        Cells(Form("Trips",trips9),Form("Drops",drops9),Form("Minutes",minutes9)),Buttons(Small("Save observations",()=>{
                            try{
                                var t9=Integer(trips9.Text,1,1000000,"Trips");var i9=Integer(drops9.Text,0,999999999,"Items");double mins9=Num(minutes9.Text,.01,99999999,"Minutes");
                                SaveOpt(Key(best),FormattableString.Invariant($"{r0.n+t9}|{r0.items+i9}|{r0.mins+mins9:R}"));selected=e.Name;Refresh();
                            }catch(ArgumentException ex){status.Text=ex.Message;}
                        },true),Small("Clear observations",()=>{SaveOpt(Key(best),"");Refresh();})))));
                }
                foreach(var run in results){
                    var a=run.Area;var active=run==best;
                    right.Add(PagerBar(a.Name,$"{a.Tier}   ·   {run.Minutes:0.#} min   ·   {(run.Ready?$"{run.Hourly:N2}/h{(run.Samples>0?" recorded":" model")}":$"{Math.Max(0,a.Power-run.Strength):N0} power short")}" +
                        (a.Count>0?$"    ·    {Math.Min(run.Matched,a.Count)}/{a.Count} {a.Type}":"    ·    Any type"),
                        Buttons(Small(active?"Selected":"Inspect",()=>{selected=a.Name;Refresh();},active),Small("Mark unlock",()=>TrackGroup("Expeditions",a.Name)))));
                }
                right.Add(Heading(e.Name));
                right.Add(Note(e.Unlock+"   ·   "+(desk.Marks.Contains("journey:"+e.Name)?"marked unlocked":"unlock unconfirmed"),Gold));
                right.Add(Pair("Power",$"{best.Strength:N0} / {e.Power:N0}",Mint));right.Add(Gauge((double)best.Strength/e.Power));
                right.Add(Note($"×{(double)best.Strength/e.Power:N2} required power   ·   ×{best.Scale:N2} modeled rewards. Below minimum, no returns are projected."));
                right.Add(Buttons(Small("Rewards",()=>{output=0;Refresh();},output==0),Small($"Team  ({best.Team.Length})",()=>{output=1;Refresh();},output==1)));
                if(output==0){
                    foreach(var drop in e.Drops.OrderByDescending(x=>x.Key==goal).ThenBy(x=>x.Key))
                        right.Add(Pair(drop.Key,$"{(drop.Key==goal?best.Yield:drop.Value*best.Scale):N2} / trip",drop.Key==goal?Mint:Ink,13));
                }else if(source==1)right.Add(Note("Switch to your imported roster or perfect copies to see a team."));
                else{
                    var pool=best.Team;
                    right.Add(Buttons(Small("Copy team",()=>Clipboard.SetText(string.Join("\n",pool.Select(x=>$"{x.Card.Name}\t{x.Row?.Where??"Projected"}\t{x.Value}")))),
                        Small("Plan team",()=>NewMission(e.Name,pool.GroupBy(x=>x.Card.Id).Select(g=>new Objective("Pal",g.Key,g.Count(),g.First().Card.Name,null,source==2,source==0?g.Select(p=>KeyOf(p.Row.Pal)).ToArray():null))
                        .Append(new("Task","",1,"Dispatch to "+e.Name)).ToList()))));
                    Paging(right,pool.Length,page,10,i=>{page=i;Show();});
                    foreach(var p in pool.Skip(page*10).Take(10)){
                        right.Add(PagerBar(p.Card.Name+"    ·    "+p.Value.ToString("N0"),p.Row?.Where??"Projected Lv 80, four stars",
                            Buttons(Small("Details",()=>Open(p.Card)),WikiButton(p.Card),p.Row==null?null:Small("Find Pal",()=>FindOwned(p.Row.Pal)))));
                    }
                }
                right.Add(ExpandArea("Model and limits",Col(
                    Note("Each unit adds (HP / 5 + attack + defense) × (stars + 1)². Uses known IVs and souls, excluding passives and unavailable ranks. The strongest required types are reserved before filling open seats. Each route is independent."),
                    Note("Reward factor interpolates 1, 1.49, 2.19, 4 and 10 at 1×, 2×, 3×, 5× and 10× power. Each drop slot uses the midpoint of its range and normalized choice weights. Special rewards may scale differently."))));
            }catch(ArgumentException ex){right.Add(Note(ex.Message,Gold));}
        }
        paint[ExpeditionTab]=Show;return WorkPanel(left,scroll,292);
    }

}

