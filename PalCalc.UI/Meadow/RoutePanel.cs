using System;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Threading;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using System.Text.Json;
using System.Globalization;
using PalCalc.UI.ViewModel.Mapped;
using static Meadow.UI;
namespace Meadow;
internal partial class Planner {

    Itinerary itinerary;
    CancellationTokenSource navigating;
    ComboBox routePreset;
    TextBox cooldown,routeGoal;
    static readonly string[] presets={"Bounties","Mimog","World Tree chests","Glistening hunt","Resources","My pins","Custom"};
    static readonly (string name,int price)[] rewards={
        ("Custom goal",0),("Advanced Technical Manual",5),("Pal Reverser",7),("Kinship Peach",15),
        ("Implant • Artisan",15),("Implant • Musclehead",15),("Implant • Burly Body",15),("Implant • Vanguard",15),("Implant • Stronghold Strategist",15),("Implant • Motivational Leader",15),("Implant • Wellness Watcher",15),
        ("Life Fruit",25),("Power Fruit",25),("Stout Fruit",25),("Ripe Starfruit",50)};
    void UseSource(string name,string world=null,string query=""){
        if(name=="World Tree chests"||name=="Glistening hunt")prefsBook.Region="worldtree";
        else if(name!="Custom"&&name!="My pins")prefsBook.Region="palpagos";
        if(name=="Bounty Targets")name="Bounties";
        int i=Array.IndexOf(presets,name);
        if(i<0){prefsBook.Sources=[name];i=4;}
        prefsBook.Preset=presets[i];
        if(world!=null)prefsBook.Region=world;
        Remember();SelectPage(Routes,false);
        routePreset.SelectedIndex=i;
        // A chest filter from a previous item would otherwise hide all bounties and habitats.
        routeQuery.Text=query;
        paint[Routes]();
    }
    void VisitSpot(Spot p){
        int minutes=60;
        if(int.TryParse(cooldown?.Text,out int n))minutes=Math.Clamp(n,1,10080);
        if(prefsBook.Done.GetValueOrDefault(p.Id)>DateTime.UtcNow)prefsBook.Done.Remove(p.Id);
        else prefsBook.Done[p.Id]=DateTime.UtcNow.AddMinutes(minutes);
        Remember();
    }
    FrameworkElement RoutePage(){
        var left=Col(T("Route planner",22,Ink,true).Sp(0,0,0,6));
        var panel=new DockPanel();
        var banner=panel.Place(new DockPanel(),Dock.Top);
        var content=Col();panel.Add(Scroll(content));
        var message=banner.Add(Note("Choose a route. For a custom start, click a point on the map."));
        var kinds=Col();var startBlock=Col();
        ComboBox region=null;StackPanel extra=null;FrameworkElement ordinary=null;Button button=null;
        routePreset=Pick(presets,Math.Max(0,Array.IndexOf(presets,prefsBook.Preset)),i=>{
            if(routeQuery!=null&&(routeQuery.Text.StartsWith("pool=",StringComparison.Ordinal)||routeQuery.Text.StartsWith("loot=",StringComparison.Ordinal)))routeQuery.Clear();
            prefsBook.Preset=presets[i];
            if(i is 2 or 3)prefsBook.Region="worldtree";
            else if(i is 0 or 1 or 4)prefsBook.Region="palpagos";
            Draw();
        });
        left.Add(Form("Goal",routePreset));
        string Opt(int i,string fallback)=>prefsBook.Options.ElementAtOrDefault(i)??fallback;
        var total=routeGoal=Edit(Opt(0,"25"),7,"Count or token goal");
        var hold=Edit(Opt(1,"0"),10,"Tokens held");
        var maxLevel=Edit(Opt(2,"80"),3,"Maximum level");
        var speed=Edit(Opt(3,"30"),6,"Travel speed in meters per second");
        var action=Edit(Opt(4,"15"),6,"Time per encounter in seconds");
        var maxStops=Edit(Opt(5,"50"),3,"Maximum number of visits");
        var yield=Edit(Opt(6,"1"),5,"Yield per stop");
        var delay=Edit(Opt(7,"8"),4,"Loading seconds");
        cooldown=Edit(Opt(8,"60"),5,"Exclude minutes");
        var filter=routeQuery=Edit(Opt(9,""),80,"Filter places or Pals");
        bool fast=Opt(10,"0")=="1",exclude=Opt(11,"1")=="1",loop=Opt(12,"0")=="1",officer=Opt(13,"0")=="1";
        var criteria=Pick(new[]{"Yield per second","Shortest flight","Quickest next stop"},Math.Clamp(int.TryParse(Opt(14,"0"),out int sort)?sort:0,0,2));
        var reward=Pick(rewards.Select(x=>x.name),0,i=>{if(i!=0)total.Text=rewards[i].price.ToString();});
        region=Pick(new[]{"Palpagos","World Tree"},Math.Max(0,Array.IndexOf(worldsList,prefsBook.Region)),i=>{prefsBook.Region=worldsList[i];Draw();});
        left.Add(Form("Region",region));left.Add(startBlock);
        extra=Col(Form("Small Settlement reward",reward),Cells(Form("Already held",hold),Form("Max level",maxLevel)),
            Small("Use scanned tokens",()=>hold.Text=available.GetValueOrDefault("BountyProof_1").ToString()),Tick("End near bounty officer",officer,b=>officer=b));
        left.Add(extra);left.Add(kinds);
        
        left.Add(Cells(Form("Target units",total),Form("Stop limit",maxStops)));
        
        left.Add(Form("Optimize for",criteria));
        ordinary=Form("Estimated units per visit",yield);left.Add(ordinary);
        left.Add(Cells(Form("Flight m/s",speed),Form("Stop time (s)",action)));
        var climb=Edit(Opt(15,"0"),5,"Optional vertical speed");
        var stamina=Edit(Opt(16,"0"),6,"Seconds of continuous flight");
        var refill=Edit(Opt(17,"0"),6,"Rest in seconds");
        var sun=Edit(Opt(18,"0"),6,"Day in real seconds");var moon=Edit(Opt(19,"0"),6,"Night in real seconds");
        var clock=Edit(Opt(20,"0"),7,"Seconds since dawn");
        button=Btn("Build route",()=>_=Build(),Mint,null,10,39);
        left.Children.Insert(left.Children.Count-3,button.Sp(0,4,0,9));
        left.Add(Cells(Form("Climb m/s",climb),Form("Flight limit (s)",stamina)));
        left.Add(Cells(Form("Refill (s)",refill),Form("Since dawn (s)",clock)));
        left.Add(Cells(Form("Day (s)",sun),Form("Night (s)",moon)));
        left.Add(Note("Altitude applies where both endpoints have heights. Flight starts full at each stop. Enter both cycle lengths for timed stops. Zero disables a limit."));
        left.Add(Tick("Return to start",loop,b=>loop=b));
        left.Add(Tick("Use fast travel points",fast,b=>fast=b));
        left.Add(Form("Load time in seconds",delay));
        left.Add(Note("All mapped travel points are assumed open. Exclude locked ones from their map cards. Shortest flight skips warps."));
        left.Add(Tick("Skip recent visits",exclude,b=>exclude=b));
        left.Add(Form("Visit cooldown in real minutes",cooldown));
        left.Add(Note("This is a personal reminder. Actual respawns depend on the world."));
        left.Add(Form("Filter by name or X, Y",filter));
        left.Add(Small("Clear visit history",()=>{prefsBook.Done.Clear();Remember();Draw();}));
        void Draw(){
            var preset=prefsBook.Preset;int idx=Array.IndexOf(presets,preset);
            if(routePreset.SelectedIndex!=idx&&idx>=0){routePreset.SelectedIndex=idx;return;}
            string worldId=prefsBook.Region;
            if(region.SelectedIndex!=Array.IndexOf(worldsList,worldId)){region.SelectedIndex=Array.IndexOf(worldsList,worldId);return;}
            extra.Visibility=idx==0?Visibility.Visible:Visibility.Collapsed;ordinary.Visibility=idx==0?Visibility.Collapsed:Visibility.Visible;
            var anchors=AllSpots().Where(p=>p.World==worldId&&p.Kind is "Fast Travel" or "My pins" or "Bases").OrderBy(p=>p.Kind=="Bases"?0:p.Kind=="My pins"?1:2).ThenBy(p=>p.Name).ToList();
            if(routeStart==null||routeStart.World!=worldId)routeStart=anchors.FirstOrDefault(p=>p.Id==prefsBook.Start)??anchors.FirstOrDefault(p=>p.Name=="Small Settlement")??anchors.FirstOrDefault();
            if(routeStart!=null&&!anchors.Contains(routeStart))anchors.Insert(0,routeStart);
            startBlock.Children.Clear();
            startBlock.Add(Form("Start point",Pick(anchors.Select(p=>p.Name+"  ·  "+p.Coords),anchors.IndexOf(routeStart),i=>{routeStart=anchors[i];prefsBook.Start=routeStart.Id;Remember();})));
            kinds.Children.Clear();
            if(idx==3)kinds.Add(Note("Uses World Tree aura habitats as leads. Glistening drops are not guaranteed.",Gold));
            if(idx is 4 or 6){
                if(prefsBook.Sources.Count==0)prefsBook.Sources.Add("Ore");
                var names=idx==4?new[]{"Ore","Coal","Sulfur","Pure Quartz","Soralite","Crude Oil","Paldium","Mushrooms","Red Berries","Chest","Skill Fruit"}:
                    atlas.Points.Select(p=>p.Kind).Append("My pins").Append("Mimog").Append("Aura habitats").Distinct().Order().ToArray();
                var checks=new WrapPanel();
                foreach(var k in names){
                    var c=Tick(k,prefsBook.Sources.Contains(k),on=>{prefsBook.Sources.Remove(k);if(on)prefsBook.Sources.Add(k);Remember();});
                    c.Width=127;checks.Add(c);
                }
                kinds.Add(Form("Include any of these",checks));
            }
            Report();
        }
        void Report(){
            content.Children.Clear();
            if(itinerary==null){
                content.Add(Block(Col(T("Plan a farming run",23,Ink,true),Note("Choose a target and start point. Adjust your mount speed, fight time and loading time below the build button. For a bounty reward the route stops when your token shortfall is covered."),Note("Use Custom to mix Mimog habitats, chests and resource types. A mixed goal counts combined visits or estimated units. Route order uses a greedy search and removes inefficient crossings."))));
                foreach(var line in prefsBook.Routes.TakeLast(5).Reverse())content.Add(Block(Note(line,Ink)));
                return;
            }
            var r=itinerary;
            if(r.Trips.Count==0){content.Add(Heading("No matching stops"));content.Add(Note("Check the region, name filter, level limit and visit history."));return;}
            var buttons=content.Add(new WrapPanel());
            buttons.Add(Small("View on map",ViewRoute,true));
            string TripText(Leg l)=>$"{l.To.Name}  ({l.To.Coords}){(WindowAt(l.To)==2?"  ·  night":WindowAt(l.To)==1?"  ·  day":"")}   ·   {l.Meters:N0} m   ·   {TimeText(l.Seconds)}"+(l.Via!=null?$"   via {l.Via.Name} → {l.Landing.Name}":"")+(l.Recharge>0?$"   ·   refill {TimeText(l.Recharge)}":"")+(l.Wait>0?$"   ·   wait {TimeText(l.Wait)}":"");
            string Summary()=>$"{r.Trips[0].From.Name} → {r.Trips[^1].To.Name}   •   {TimeText(r.Time)}   •   {r.Yield:N0} units";
            string Directions()=>Summary()+"\n"+string.Join("\n",r.Trips.Select((t,i)=>$"{i+1}. "+TripText(t)));
            buttons.Add(Small("Copy directions",()=>Clipboard.SetText(Directions())));
            buttons.Add(Small("Save directions",()=>{prefsBook.Routes=prefsBook.Routes.TakeLast(4).Append(Directions()).ToList();Remember();message.Text="Saved locally. Clear the active route to see recent directions.";}));
            buttons.Add(Small("Clear",()=>{itinerary=null;Report();}));
            content.Add(Block(Col(T(Summary(),18,Ink,true,true),Note($"{r.Meters:N0} m flight   ·   {r.Trips.Count(t=>t.Yield>0)} stops   ·   {(r.Time>0?r.Yield*3600/r.Time:0):N0} units/hour   ·   {r.Trips.Count(t=>t.Via!=null)} warps",Mint))));
            var flat=r.Trips.Count(l=>!l.To.Z.HasValue||!l.From.Z.HasValue||l.Via!=null&&(!l.Via.Z.HasValue||!l.Landing.Z.HasValue));
            content.Add(Note($"Direct flight estimates   ·   {flat} legs missing elevation   ·   {TimeText(r.Trips.Sum(l=>l.Recharge))} recharging   ·   {TimeText(r.Trips.Sum(l=>l.Wait))} waiting. Terrain obstructions are excluded."));
            if(r.Short)content.Add(Note("The available stops fall short of the target. Increase the stop limit or revisit after cooldown.",Gold));
            int pos=0,units=0;
            foreach(var l in r.Trips){
                units+=l.Yield;int i=++pos;
                var stop=Col(T(i+".  "+TripText(l),14,Ink,true,true));
                if(l.Yield>0)stop.Add(Note($"+{l.Yield}   ·   {units} cumulative    "+l.To.Note));
                var actions=stop.Add(new WrapPanel());
                actions.Add(Small("Map",()=>Locate(l.To)));
                if(l.Yield>0){
                    var until=prefsBook.Done.GetValueOrDefault(l.To.Id);
                    actions.Add(Small(until>DateTime.UtcNow?"Visited • "+until.ToLocalTime().ToShortTimeString():"Mark visited",()=>{VisitSpot(l.To);Report();}));
                }
                content.Add(Block(stop));
            }
        }
        async Task Build(){
            if(navigating!=null){navigating.Cancel();return;}
            int Number(TextBox b,int min,int max,string label)=>int.TryParse(b.Text,NumberStyles.None,CultureInfo.InvariantCulture,out var value)&&value>=min&&value<=max?value:throw new ArgumentException($"{label} must be {min}–{max}.");
            try{
                var preset=prefsBook.Preset;bool bounty=preset=="Bounties";
                var start=routeStart??throw new ArgumentException("Choose a starting point.");
                var goal=Number(total,1,9999999,"Goal")-(bounty?Number(hold,0,int.MaxValue,"Held"):0);
                if(goal<=0){itinerary=null;Report();message.Text="You already have enough tokens.";return;}
                var limit=Number(maxStops,1,200,"Stops");var rate=Number(speed,1,5000,"Flight speed");
                var seconds=Number(action,0,86400,"Stop time");var loading=Number(delay,0,3600,"Load time");var amount=bounty?1:Number(yield,1,99999,"Yield");
                var level=bounty?Number(maxLevel,1,999,"Level"):999;
                Number(cooldown,1,10080,"Cooldown");
                var mode=criteria.SelectedIndex;
                var profile=new Flight(Number(climb,0,9999,"Climb"),Number(stamina,0,99999,"Flight limit"),Number(refill,0,99999,"Recharge"),
                    Number(sun,0,999999,"Day"),Number(moon,0,999999,"Night"),Number(clock,0,9999999,"Since dawn"),new(prefsBook.Windows));
                if((profile.Day==0)!=(profile.Night==0))throw new ArgumentException("Enter both day and night lengths, or leave both at zero.");
                if(profile.Day>0)foreach(var p in atlas.Points)if(p.Window is 1 or 2)profile.Schedule.TryAdd(p.Id,p.Window);
                var sources=prefsBook.Sources.ToHashSet();
                var raw=filter.Text.Trim();
                var query=Fold(raw);
                var coords=Spot.ParseCoords(raw);
                string loot=raw.StartsWith("loot=",StringComparison.Ordinal)?raw[5..]:null;
                string table=raw.StartsWith("pool=",StringComparison.Ordinal)?raw[5..]:null;
                bool Match(Spot p){
                    if(table!=null)return p.Tables.Contains(table);
                    if(loot!=null)return prefsBook.Found.TryGetValue(p.Id,out var drops)&&drops.Contains(loot);
                    return query.Length==0||p.Matches(query,coords)||coords==null&&prefsBook.Found.Count>0&&FoundAt(p,query);
                }
                bool Include(Spot p)=>preset switch{
                    "Bounties"=>p.Tokens>0&&p.Level<=level,"Mimog"=>p.Kind=="Habitats"&&p.Name=="Mimog","Glistening hunt"=>p.Aura,
                    "World Tree chests"=>p.World=="worldtree"&&p.Kind=="Chest","My pins"=>p.Kind=="My pins",
                    "Resources"=>sources.Contains(p.Kind)&&FieldData.Nodes.Values.Concat(new[]{"Chest","Skill Fruit"}).Contains(p.Kind)&&p.Tokens==0,
                    _=>sources.Contains(p.Kind)||(p.Aura&&sources.Contains("Aura habitats"))||(p.Name=="Mimog"&&sources.Contains("Mimog"))};
                var pool=AllSpots().Where(p=>p.World==start.World&&Include(p)&&(!exclude||prefsBook.Done.GetValueOrDefault(p.Id)<=DateTime.UtcNow)
                    &&Match(p)).DistinctBy(p=>(Math.Round(p.X),Math.Round(p.Y),p.Kind)).ToArray();
                var travel=fast?atlas.Points.Where(p=>p.World==start.World&&p.Kind=="Fast Travel"&&!prefsBook.Locked.Contains(p.Id)).ToArray():Array.Empty<Spot>();
                var end=bounty&&officer?atlas.Points.FirstOrDefault(p=>p.World==start.World&&p.Name=="Small Settlement"&&p.Kind=="Fast Travel"):loop?start:null;
                prefsBook.Options=[total.Text,hold.Text,maxLevel.Text,speed.Text,action.Text,maxStops.Text,yield.Text,delay.Text,cooldown.Text,filter.Text,fast?"1":"0",exclude?"1":"0",loop?"1":"0",officer?"1":"0",mode.ToString(),climb.Text,stamina.Text,refill.Text,sun.Text,moon.Text,clock.Text];
                Remember();navigating=new();var cancel=navigating.Token;
                button.Content="Cancel";message.Text="Calculating…";
                var result=await Task.Run(()=>Itinerary.Build(start,pool,goal,limit,rate,seconds,loading,amount,bounty,mode,travel,end,cancel,profile),cancel);
                cancel.ThrowIfCancellationRequested();
                itinerary=result;message.Text=preset+"   /   "+(bounty?"Successful Bounty Tokens":"Estimated units")+"   ·   Results reflect the last calculation.";Report();
            }catch(Exception ex){message.Text=ex is OperationCanceledException?"Cancelled.":ex.Message;}
            finally{navigating?.Dispose();navigating=null;button.Content="Build route";}
        }
        paint[Routes]=Draw;return WorkPanel(left,panel,340);
    }
}
