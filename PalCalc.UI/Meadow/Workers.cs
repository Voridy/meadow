using System;
using System.Threading;
using System.Threading.Tasks;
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

    string jobFocus="";
    void ShowWorker(FieldCard c){
        // Among equally strong roles choose the one with fewer eligible species.
        chosenJob=Enumerable.Range(0,12).OrderByDescending(j=>Base(c,j)).ThenBy(j=>atlas.Pals.Count(p=>Base(p,j)>0)).First();
        jobFocus=c.Id;paint.Remove(WorkerTab);SelectPage(WorkerTab);
    }
    static readonly string[] workScopes=["All species","My Pals  ·  current","My Pals  ·  projected"];
    static readonly string[] facilities=["Automatic by role","Workshop","Weapon line","Ancient Workbench","Ancient Kitchen","Cold Food Box","Crop plantation","Material Synthesizer","No station specialty","Ancient Clinic","Ancient Furnace","Ancient Power Generator"];
    static readonly string[] drainModes=["% of capacity per min","Fixed points per min","Appetite bars (9.4)"];
    static string FacilityNotes(int i)=>i switch{
        3=>"Ancient Workbench needs Handiwork 6+ and Medicine 6+. The slower stage sets the batch time.",
        4=>"Ancient Kitchen needs Kindling 6+ and Handiwork 6+. Check both progress bars.",
        5=>"Cold Food Box ranks Cooling level × attendance. Keep the worker assigned to avoid gaps.",
        9=>"Ancient Clinic ranks Medicine level × attendance. Work Speed is excluded. SAN loss is optional.",
        10=>"Ancient Furnace needs Kindling 6+ and Cooling 6+. Use a Gigantic Furnace for charcoal.",
        11=>"Ancient Power Generator needs Electricity 6+ and access to Watering at any level for overheating.",
        _=>""};
    FrameworkElement WorkerPage(){
        var s=desk.Work;
        var left=TitleBar("Work optimizer","Rank a single role or allocate the whole base.");
        var main=Col();var scroll=Scroll(main);string query="";int page=0;
        var warning=Note("",Gold);var pending=Note("",Gold);
        var team=false;var seats=new TextBox[12];var keys=new List<(string Name,TextBox Box,double High,Action<double> Apply)>();
        var capacity=Edit(s.Limit.ToString(),2,"Total base slots");
        var help=Note("");var scope=Col();
        var cropPanel=Col();var routePanel=Col();var ranchPanel=Col();
        // Page changes and text filtering can reuse the same scored roster.
        int scoredJob=-1;
        WorkEngine engine=null;
        List<JobPick> enabled=null,disabled=null,contrast=null;
        var search=Field("Filter rankings by Pal or trait",text=>{query=Fold(text);page=0;jobFocus="";Draw();},out var box);
        var selector=Pick(jobLabels,chosenJob,j=>{chosenJob=j;team=false;page=0;jobFocus="";search.Clear();Draw();scroll.ScrollToTop();});
        left.Add(Buttons(Small("Rankings",()=>{team=false;Draw();scroll.ScrollToTop();}),Small("Build a crew",Plan,true)));
        left.Add(Form("Work suitability",selector));left.Add(box.Sp(0,0,0,6));
        left.Add(Form("Roster",Pick(workScopes,s.Scope,i=>{s.Scope=i;jobFocus="";Refresh();})));
        left.Add(Tick("Min/Max",s.Maximize,b=>{s.Maximize=b;Refresh();}));
        left.Add(Tick("Base Pal Bonuses",s.Bonuses,b=>{s.Bonuses=b;Refresh();}));
        left.Add(help);
        var context=Col();
        left.Add(context);
        context.Add(Form("Facility context",Pick(facilities,s.Facility,i=>{s.Facility=i;Refresh();})));
        scope.Add(Tick("4★ Alpha beyond workshops",s.ExtendedAlpha,b=>{s.ExtendedAlpha=b;Refresh();}));
        scope.Add(Note("Includes reported work at mines and other crafting stations. Turn off for a workshop-only estimate.",Dim,12));
        context.Add(scope);
        var meals=atlas.Items.Where(c=>Stat(c,"Nutrition")>0).OrderByDescending(c=>c.Id=="Hamburger_2").ThenBy(c=>c.Name).ToArray();
        if(!meals.Any(t=>t.Id==s.Food))s.Food=meals[0].Id;
        left.Add(Form("Food",Pick(meals.Select(c=>c.Name),Array.FindIndex(meals,c=>c.Id==s.Food),i=>{s.Food=meals[i].Id;Refresh();})));
        left.Add(cropPanel);left.Add(routePanel);left.Add(ranchPanel);
        left.Add(warning);
        var teamPane=Col(Form("Total slots",capacity));
        for(int i=0;i<12;i++){
            seats[i]=Edit(desk.Seats[i].ToString(),2,jobLabels[i]);var dock=new DockPanel();dock.Place(seats[i].Sp(0,1,0,3),Dock.Right);seats[i].Width=55;
            dock.Add(T(jobLabels[i],13,Ink));teamPane.Add(dock);
        }
        teamPane.Add(Buttons(Small("Allocate slots",Plan,true),Small("Clear",()=>{foreach(var n in seats)n.Text="0";})));
        teamPane.Add(Note("Include workers only. Partners can work another job or fill spare slots."));
        var seatEditor=ExpandArea("Workforce targets",teamPane);left.Add(seatEditor);
        var a=Col();
        a.Add(Tick("Add skill % to passive speed",s.AddSkillSpeed,b=>{s.AddSkillSpeed=b;Refresh();}));
        a.Add(Note("For Handiwork and Mining, compare adding the skill and passive percentages with multiplying their factors. The stacking rule is uncertain."));
        a.Add(Tick("Job buildings (+20% each role)",s.Structures,b=>{s.Structures=b;Refresh();}));
        a.Add(Note("One applicable structure per job. Excludes service duty, hauling and ranching. Leave its bonus out of Work boost %."));
        a.Add(Tick("Suitability helpers (+1)",s.Aura,b=>{s.Aura=b;Refresh();}));
        a.Add(Tick("Prunelia  ·  crop yield",s.Harvest,b=>{s.Harvest=b;Refresh();}));
        a.Add(Tick("Lullu  ·  growth speed",s.Growth,b=>{s.Growth=b;Refresh();}));
        a.Add(Tick("Compact first on coverage ties",s.Compact,b=>{s.Compact=b;Refresh();}));
        a.Add(Tick("Clinic duty drains SAN",s.ClinicRest,b=>{s.ClinicRest=b;Refresh();}));
        a.Add(Tick("Woolipop  ·  hunger",s.Snacks,b=>{s.Snacks=b;Refresh();}));
        a.Add(Tick("Shroomer Noct  ·  SAN",s.Spores,b=>{s.Spores=b;Refresh();}));
        a.Add(Note("Base Pal Bonuses includes checked helpers and pairs. Both owned views exclude Pals on expeditions from work and support."));
        left.Add(ExpandArea("Partner settings",a));
        var bld=Col();
        bld.Add(Cells(Form("Stars",Pick(Enumerable.Range(0,5).Select(x=>x+" ★"),s.Stars,i=>{s.Stars=i;Refresh();})),Form("Books per Pal",Pick(Enumerable.Range(0,11).Select(x=>x.ToString()),s.Books,i=>{s.Books=i;Refresh();}))));
        bld.Add(Cells(Form("Work souls",Pick(Enumerable.Range(0,21).Select(x=>x.ToString()),s.Souls,i=>{s.Souls=i;Refresh();})),Form("Trust",Pick(Enumerable.Range(0,11).Select(x=>x.ToString()),s.Trust,i=>{s.Trust=i;Refresh();}))));
        bld.Add(Note("Min/Max applies these goals to projected builds. Current uses imported progress and passives. Stars 1–3 are estimates. Four stars use PalDB 1.1 reference levels before books and passives."));
        left.Add(ExpandArea("Upgrade goals",bld));
        FrameworkElement Input(string name,double val,double max,Action<double> change){
            var entry=Edit(Fmt(val),9,name);keys.Add((name,entry,max,change));return Form(name,entry);
        }
        void Commit(){if(Apply()){warning.Text="";Refresh();}else warning.Text=pending.Text;}
        cropPanel.Add(ExpandArea("Crop cycle",Col(
            Note("Single rankings credit the first specialist. Check existing coverage to compare the next worker. Crews always use deployed partners."),
            Tick("Prunelia already present",s.HasYield,b=>{s.HasYield=b;Refresh();}),
            Tick("Lullu already present",s.HasGrowth,b=>{s.HasGrowth=b;Refresh();}),
            Input("Growth share %",s.GrowthShare,100,x=>s.GrowthShare=x),
            Note("Estimated share of a reference cycle waiting for growth. Use 0 for a work bottleneck."),
            Small("Apply crop timing",Commit))));
        routePanel.Add(ExpandArea("Transport route",Col(
            Note("Measure one complete trip. Handling includes pickup, drop-off and any delays."),
            Cells(Input("Empty m",s.EmptyMeters,10000,x=>s.EmptyMeters=x),Input("Loaded m",s.LoadedMeters,10000,x=>s.LoadedMeters=x)),
            Cells(Input("Handling sec",s.Handling,3600,x=>s.Handling=x),Input("Stack size",s.Stack,99999,x=>s.Stack=x)),
            Input("Alpha Eidrolon saved m / leg",s.AlphaReach,1000,x=>s.AlphaReach=x),
            Note("Leave reach at 0 until measured. A positive value adds an Alpha comparison."),
            Tick("Favor uptime on short trips",s.HaulUptime,b=>{s.HaulUptime=b;Refresh();}),
            Small("Apply route",Commit))));
        var products=atlas.Pals.Where(c=>Base(c,11)>0).Select(c=>RanchDrop(c.Name)).Distinct().Order().Prepend("All  ·  cycle speed only").ToArray();
        int productIndex=Array.IndexOf(products,s.RanchProduct);
        if(productIndex<1)s.RanchProduct="";
        ranchPanel.Add(Form("Ranch product",Pick(products,Math.Max(0,productIndex),i=>{s.RanchProduct=i==0?"":products[i];jobFocus="";Refresh();})));
        left.Add(Tick("Time food effects",s.TimedBuffs,x=>{s.TimedBuffs=x;Refresh();}));
        var cond=Col(Form("Hunger model",Pick(drainModes,s.DrainMode,i=>{s.DrainMode=i;Refresh();})),
            Cells(Input("Capacity %/min",s.PercentMinute,100,x=>s.PercentMinute=x),Input("Points/min",s.PointsMinute,5000,x=>s.PointsMinute=x)),
            Cells(Input("Night %",s.Night,100,x=>s.Night=x),Input("Feed trip sec",s.Seconds,3600,x=>s.Seconds=x)),
            Cells(Input("Food/bar/h",s.Hunger,5000,x=>s.Hunger=x),Input("SAN/h",s.San,5000,x=>s.San=x)),
            Cells(Input("Sec / 40 SAN",s.Bath,3600,x=>s.Bath=x),Input("SAN relief %",s.SanRelief,100,x=>s.SanRelief=x)),
            Cells(Input("Work boost %",s.Station,1000,x=>s.Station=x),Input("Soul cap %",s.SoulMax,500,x=>s.SoulMax=x)),
            Input("Work % per Trust level",s.TrustPerLevel,100,x=>s.TrustPerLevel=x),
            Note("Only the selected hunger rate applies. The 3% community estimate and 12s trip are editable. Clear Time food effects for continuous coverage. Trust defaults to zero extra speed until measured."),
            Small("Apply conditions",()=>{if(Apply())Refresh();},true),pending);
        left.Add(ExpandArea("Timing and base conditions",cond));
        left.Add(ExpandArea("Calibrate from a timed trial",WorkTrial(keys,()=>{if(Apply())Refresh();})));
        left.Add(ImplantBox(Draw));
        bool Apply(){
            pending.Text="";
            try{
                var values=keys.Select(k=>Num(k.Box.Text,0,k.High,k.Name)).ToArray();
                double V(string key)=>values[keys.FindIndex(x=>x.Name==key)];
                if(V("Stack size")<1||V("Stack size")!=Math.Truncate(V("Stack size")))throw new ArgumentException("Stack size must be a positive whole number.");
                if(V("Handling sec")==0&&Math.Max(V("Empty m"),V("Loaded m"))<=V("Alpha Eidrolon saved m / leg"))
                    throw new ArgumentException("Use a positive handling time or a longer route.");
                for(int i=0;i<values.Length;i++)keys[i].Apply(values[i]);
                return true;
            }catch(ArgumentException ex){pending.Text=ex.Message;return false;}
        }
        void Refresh(){scoredJob=-1;page=0;crew.Clear();supportSeats=[];warning.Text="";PersistDesk();Draw();scroll.ScrollToTop();}
        void Plan(){
            try{
                int cap=Integer(capacity.Text,1,50,"Slot limit");
                var targets=seats.Select((t,i)=>Integer(t.Text,0,50,jobLabels[i])).ToArray();
                if(targets.Sum()>cap||targets.Sum()==0)throw new ArgumentException($"Choose 1–{cap} workers. Adjust Workforce targets below.");
                if(!Apply()){warning.Text=pending.Text;return;}
                desk.Options["allocated"]="1";
                s.Limit=cap;desk.Seats=targets;team=true;Refresh();
            }catch(ArgumentException ex){warning.Text=ex.Message;}
        }
        void Draw(){
            pendingCrew?.Cancel();
            main.Children.Clear();int j=chosenJob;
            cropPanel.Visibility=team||j is 2 or 5?Visibility.Visible:Visibility.Collapsed;
            routePanel.Visibility=team||j==10?Visibility.Visible:Visibility.Collapsed;
            ranchPanel.Visibility=team||j==11?Visibility.Visible:Visibility.Collapsed;
            scope.Visibility=team||j is 4 or 7?Visibility.Visible:Visibility.Collapsed;
            help.Text=(s.Maximize?"Sustained output first. Movement breaks ties, then natural level.":"Natural level first. Output and movement break ties.")+
                (s.Scope==1?" Current gear and traits only.":" Uses recommended passives.");
            if(s.Compact&&s.Coverage(j))help.Text="Coverage uses level and attendance. Equal scores favor smaller Pals, then movement.";
            if(team){CrewView(main,s);return;}
            if(scoredJob!=j){
                engine=Engine(s);
                var support=AvailablePartners(s);
                enabled=Workers(j,s,engine,support,true);
                disabled=Workers(j,s,engine,support,false);
                var opposite=s.Copy();opposite.TimedBuffs=!s.TimedBuffs;
                contrast=Workers(j,opposite,Engine(opposite),support,s.Bonuses).Where(r=>r.Eligible).ToList();
                scoredJob=j;
            }
            var pool=s.Bonuses?enabled:disabled;
            var ranked=s.RequiresSix(j)?pool.Where(r=>r.Eligible).ToList():pool;
            var list=ranked.Where(r=>query==""||Fold(r.Label+" "+(r.Alpha?r.Card.Name+" Alpha ":"")+r.Pal?.NickName+" "+r.Where+" "+string.Join(" ",r.Current.Concat(r.Build))).Contains(query)).ToList();
            JobPick picked=list.FirstOrDefault(r=>r.Key==jobFocus)??list.FirstOrDefault(r=>r.Card.Id==jobFocus)??list.FirstOrDefault();
            var positions=ranked.Select((r,i)=>(r.Key,Rank:i+1)).DistinctBy(p=>p.Key).ToDictionary(p=>p.Key,p=>p.Rank);
            var header=new DockPanel();
            header.Place(Small("Copy ranking",()=>Clipboard.SetText("Rank\tSpecies\tBase\tTier\tIndex\tActive %\tMeals/h\tMovement\tBuff %\tWork min/h\tFeed sec/h\tRest sec/h\tWork min/meal\tStation index\tItems/min\tProduct\tScored passives\tSuggested\n"+
                string.Join("\n",list.Select(r=>$"{positions[r.Key]}\t{r.Label}\t{r.Natural}\t{r.E.Level}\t{r.E.Output:F3}\t{r.E.Active*100:F2}\t{r.E.Meals:F3}\t{r.E.Motion:F1}\t{100*r.E.Coverage:F2}\t{60*r.E.Active:F2}\t{r.E.FeedTime:F2}\t{r.E.RestTime:F2}\t{r.E.Interval/60:F2}\t{r.E.Raw:F3}\t{r.E.Delivery:F2}\t{(j==11?RanchDrop(r.Card.Name):"")}\t{string.Join(", ",s.Projected?r.Build:r.Current)}\t{string.Join(", ",r.Build)}")))),Dock.Right);
            header.Add(T($"{jobLabels[j]}    /    {list.Count} of {ranked.Count}",21,Ink,true));main.Add(header);
            main.Add(Note($"{atlas.Goods[s.Food].Name}   /   {(s.TimedBuffs?"Timed":"Continuous")}   ·   {s.RateLabel}   ·   {s.Seconds:g}s per trip",Blue));
            if(FacilityNotes(s.Facility)!="")main.Add(Note(FacilityNotes(s.Facility)+(s.RequiresSix(j)?$"   {pool.Count-ranked.Count} below minimum.":""),Blue));
            if(j is 2 or 5)main.Add(Note($"Crop output includes {(j==5?"gathering level, ":"")}yield and growth. Growth share {s.GrowthShare:g}%. See Crop cycle for existing specialists."));
            if(j==10)main.Add(Note(s.HaulUptime?"Short trips prioritize load × attendance, with movement as a tiebreaker.":"Ranked by delivered items per minute. Set the two distances and handling time under Transport route."));
            if(j==11)main.Add(Note(s.RanchProduct==""?"Choose a product to compare suppliers. Mixed results compare cycle speed only, without item values or drop rates.":"Ranch product   /   "+s.RanchProduct));
            if(picked==null){main.Add(Banner("No matching workers",s.Scope>0&&roster.Count==0?"Select a player in an imported world or switch to All species.":"Try a different role or clear the search filter.",Gold));return;}
            int index=positions[picked.Key];
            double score=ranked.Max(x=>x.E.Output);
            double Relative(JobPick x)=>score<=0?0:100*x.E.Output/score;
            string Grade(JobPick x)=>Relative(x).ToString("0.##")+"/100";
            var hero=Col(PalHead(picked.Card,$"#{index}   {picked.Label}    ·    {Grade(picked)}",picked.Where+(picked.Pal?.NickName?.Length>0?"   /   "+picked.Pal.NickName:"")),
                Gauge(Relative(picked)/100),Cells(T($"Lv {picked.Natural} → {picked.E.Level}",14,Mint,true),T($"{picked.E.Active:P1} active",14,Blue,true),T($"{picked.E.Meals:0.##} meals/h",14,Gold,true)));
            hero.Add(Note($"{60*picked.E.Active:N2} min at work/h   ·   {picked.E.Coverage:P1} food coverage   ·   {(picked.E.Interval>0?$"{picked.E.Interval/60:N2} work min/meal":"no feeding trips")}",Ink));
            if(j<10&&!s.Coverage(j)&&contrast.Count>0){
                int otherRank=contrast.FindIndex(r=>r.Key==picked.Key);
                if(otherRank>=0){
                    string timed=s.TimedBuffs?$"#{index}":$"#{otherRank+1}";
                    string continuous=s.TimedBuffs?$"#{otherRank+1}":$"#{index}";
                    hero.Add(Note($"Timed {timed}   /   continuous {continuous}   ·   {(s.TimedBuffs?"Continuous":"Timed")} leader   {contrast[0].Label}",Blue));
                }
            }
            if(s.Coverage(j))hero.Add(Note($"Size {picked.Card.Facts.GetValueOrDefault("Size")}   ·   {picked.E.Motion:N0} movement   ·   {(1-picked.E.Active)*3600:N1}s away/h",Blue));
            if(j==10)hero.Add(Note($"{picked.E.Delivery:N1} items/min   ·   {picked.E.Load:g} per load   ·   {picked.E.Trip:N2}s per trip",Mint));
            if(j==11)hero.Add(Note("Produces   ·   "+RanchDrop(picked.Card.Name),Mint));
            if(picked.Specialty>0){
                var where=j==7?"Mining":s.Facility switch{2=>"Weapon line",4=>"Ancient Kitchen",7=>"Material Synthesizer",_=>"Workshop"};
                bool reported=j==7||s.Facility is 2 or 4 or 7&&picked.Card.Id=="Sekhmet";
                hero.Add(Note($"{picked.Card.Partner}   ·   +{picked.Specialty:0}% at {where}   ·   {picked.Input.Stars} ★"+(reported?"   ·   reported":""),
                    reported?Gold:Mint,14));
            }
            var on=enabled.First(x=>x.Key==picked.Key);var off=disabled.First(x=>x.Key==picked.Key);
            int r1=enabled.IndexOf(on)+1,r0=disabled.IndexOf(off)+1;
            string gain=off.E.Output==0?"—":(on.E.Output/off.E.Output-1).ToString("+0.##%;-0.##%;0%");
            if(!off.Eligible)hero.Add(Note($"Needs {WorkEngine.Auras[j]} to reach Lv 6.   /   Supported   #{r1}   ·   {on.E.Output:N1}",Gold));
            else hero.Add(Note($"Solo   #{r0}   ·   {off.E.Output:N1}     /     Supported   #{r1}   ·   {on.E.Output:N1}     /     {gain}   ·   {on.Helpers.Length} extra slot(s)",Ink));
            var details=Col();
            bool wide=host.ActualWidth>=1290;
            void Jump(){host.UpdateLayout();details.BringIntoView(new Rect(0,0,1,Math.Min(450,details.ActualHeight)));}
            hero.Add(Buttons(Small("Plan upgrades",()=>QuoteWorker(picked),true),TargetButton(WorkerTarget(picked)),Small("Palpedia",()=>Open(picked.Card)),WikiButton(picked.Card),picked.Pal==null?null:Small("Find Pal",()=>FindOwned(picked.Pal)),wide?null:Small("Build details ↓",Jump)));
            main.Add(Block(hero));
            var leader=ranked.MaxBy(r=>r.E.Output);
            string comparison=score<=0?"No output with these conditions.":picked.E.Output==score?
                "100 marks the highest modeled output within this role.":
                $"{1-Relative(picked)/100:P2} below {leader.Label} in estimated output.";
            int peers=ranked.Count(x=>Relative(x)>=99);
            if(peers>1&&Relative(picked)>99)main.Add(Note($"{peers} estimates within 1% of best. Treat as a practical tie and check travel or existing upgrades.",Gold));
            main.Add(Note(comparison+" Select a row for its build and downtime."));
            void Inspect(JobPick x){jobFocus=x.Key;Draw();scroll.ScrollToTop();}
            const int per=10;page=Math.Clamp(page,0,Math.Max(0,(list.Count-1)/per));
            var footer=new DockPanel();var n=footer.Place(Small("›",()=>{page++;Draw();}),Dock.Right);n.IsEnabled=(page+1)*per<list.Count;
            var p=footer.Place(Small("‹",()=>{page--;Draw();}),Dock.Right);p.IsEnabled=page>0;
            footer.Add(T($"Rankings    ·    {page+1} / {(list.Count+per-1)/per}",15,Ink,true));main.Add(footer);
            var table=Col();
            foreach(var row in list.Skip(page*per).Take(per)){
                var e=row.E;bool sel=row==picked;
                var line=new DockPanel();
                line.Place(T("#"+(positions[row.Key]),12,Dim,true).Sp(0,0,10),Dock.Left);
                if(Portrait(row.Card,29) is {} pic)line.Place(pic.Sp(0,0,7),Dock.Left);
                line.Place(T(Grade(row),13,sel?Mint:Ink,true).Sp(14),Dock.Right);
                line.Place(T($"Lv {row.Natural} → {e.Level}   ·   {e.Active*60:F1} min/h   ·   {e.Coverage:P0} buff",12.5,Dim).Sp(8),Dock.Right);
                line.Add(T(row.Label+(row.Pal==null?"":"    /    "+row.Where),14,sel?Mint:Ink,true));
                var button=Btn(line,()=>Inspect(row),sel?Card:Side,sel?Mint:Line,12,42).Sp(0,0,0,3);button.HorizontalContentAlignment=HorizontalAlignment.Stretch;
                button.Tip(row.Label+"    "+row.Where+"   /   "+(row.Job==11?RanchDrop(row.Card.Name)+"   /   ":"")+$"{row.Input.Appetite}/10 hunger   /   "+string.Join(", ",s.Projected?row.Build:row.Current));table.Add(button);
            }
            WorkerDetail(details,picked,engine,s,on);
            var grid=new Grid();
            if(wide){
                grid.ColumnDefinitions.Add(new(){Width=new GridLength(1.13,GridUnitType.Star)});grid.ColumnDefinitions.Add(new());
                grid.Add(table.Sp(0,0,14));Grid.SetColumn(details,1);grid.Add(details);main.Add(grid);
            }else{main.Add(table);main.Add(details.Sp(0,10));}
        }
        paint[WorkerTab]=()=>{scoredJob=-1;Draw();};return WorkPanel(left,scroll,316);
    }
    void WorkerDetail(StackPanel dest,JobPick x,WorkEngine engine,WorkSettings s,JobPick on){
        var v=x.Input;var t=x.E;
        if(v.Stars==4&&WorkLevels.FourStar.ContainsKey(x.Card.Id))dest.Add(Note("4★ reference allocation · PalDB 1.1, before books and passives. Check against the in-game work panel.",Blue));
        if(x.Specialty>0&&x.Alpha&&x.Job==7)dest.Add(Note("Mining assumes the reported 4★ Alpha extension. Disable ‘4★ Alpha beyond workshops’ for the conservative ranking.",Gold));
        var body=Col(T("Recommended passives",16,Ink,true,true));
        if(x.Pal!=null)body.Add(Note("Saved   ·   "+(x.Current.Length==0?"No passives":string.Join(", ",x.Current)),Blue));
        var unlocked=Unlimited();body.Add(Note(StockNote()));
        if(x.Build is not {Length:4}){
            body.Add(Note("Passive compatibility unavailable for this entry. Restore bundled data in Updates.",Gold));
            dest.Add(Block(body));return;
        }
        for(int slot=0;slot<x.Build.Length;slot++){
            string name=x.Build[slot];var alt=engine.Alternatives(x,slot,unlocked);
            body.Add(PassiveLine(x.Card.Id,name,x.Pal,$"{slot+1}    "));
            var choices=body.Add(new WrapPanel());
            foreach(var n in alt){
                var src=Source(x.Card.Id,n,x.Pal);
                choices.Add(T(n,12.5,Dim).Sp(0,3,14,6).Tip(src.Short+"\n\n"+src.Tip));
            }
        }
        body.Add(Note("Each row lists replacements in order. Reusable implants and the other three picks stay out of the alternatives."));
        dest.Add(Block(body));
        var why=Col(T(s.Bonuses?"Partners and stations":"Solo and available partners",16,Ink,true));
        if(!s.Bonuses)why.Add(Note("Solo includes personal station skills. Optional partners below are excluded from this ranking.",Gold));
        if(on.Effects.Length==0)why.Add(Note("No extra boost from this configuration."));
        foreach(var fact in on.Effects)why.Add(Note(fact,Ink));
        var allies=roster.Where(r=>atlas.Species.ContainsKey(Species(r.Pal))).ToLookup(r=>atlas.Species[Species(r.Pal)].Name);
        foreach(var name in on.Helpers){
            var count=allies[name].Count();why.Add(Note($"{name}   ·   {count} owned"+(count>0?$"   /   best {allies[name].Max(r=>Stars(r.Pal))} ★":""),count>0?Mint:Gold));
        }
        if(s.Coverage(x.Job)&&x.Job==8)why.Add(Note("These builds minimize time away. For a quick clinic return, compare Swift and Runner in the last two slots. Unmeasured movement between patients is excluded."));
        if(x.Job==1&&x.Card.Name is "Jellroy" or "Jelliette")why.Add(Note("Keep the other jelly at the base. Its presence unlocks the effect. The worker’s own stars set its multiplier."));
        if(x.Job is 2 or 5)why.Add(Note($"Raw station index {t.Raw:N1}   /   crop index {t.Output:N1}. Prunelia changes yield. Lullu shortens growth only. Credit each once per base."));
        if(x.Job is 0 or 4&&s.Facility==4)why.Add(Note("Ancient Kitchen needs both Kindling 6 and Handiwork 6. The +500% facility modifier applies to these roles here. Confirm both individual assignments in game.",t.Level<6?Gold:Blue));
        if(x.Job==3)why.Add(Note("An Ancient Power Generator also needs Watering. Use observed output, including cooling downtime, in Production."));
        if(x.Job is 4 or 7){
            if(x.Job==4)why.Add(Note("Automatic uses a production workbench. Choose Weapon line to include Ribbuny Botan’s weapon skill."));
            if(x.Card.Id=="Sekhmet"){
                why.Add(Note(x.Alpha?"Alpha Desert Empress grants +200 / 220 / 260 / 320 / 400% at eligible workshops. The broader 4★ effect is version-sensitive.":"Regular Desert Empress grants +30 / 36 / 42 / 48 / 60% at eligible workshops."));
                why.Add(Note($"Buff to Anubis   ·   +{WorkEngine.AnubisSpeed[x.Input.Stars]}% work speed for Anubis. Excluded from Sekhmet’s personal score."));
            }
            if(x.Input.Boost>0)why.Add(Note(s.AddSkillSpeed?"Skill and passive percentages add in this scenario.":"Skill and passive factors multiply in this scenario."));
        }
        if(x.Job==6)why.Add(Note("If other Pals take long breaks, try Shroomer Noct on logging. Enable its SAN effect in Partner settings and check the whole crew."));
        if(x.Job==9&&s.Facility!=5)why.Add(Note("This ranks cooling work. Food preservation also depends on interruptions at the box."));
        if(x.Job==11)why.Add(Note("Compare like drops at the ranch. Each species has its own loot table. "+x.Card.Note));
        if(x.Job==10)why.Add(Note("Open floor   ·   measure Alpha Eidrolon’s pickup reach. Long loaded leg   ·   compare Eye of Cthulhu. Narrow aisles   ·   test Mimog. Include detours in the distances you enter."));
        if(x.Job==10)why.Add(Note($"Empty {s.EmptyMeters:g} m   /   loaded {s.LoadedMeters:g} m   /   handling {s.Handling:g}s. Each leg saves {v.Reach:g} m of measured reach. Movement affects travel. Work Speed has no load bonus."));
        if(WorkEngine.Structures[x.Job]!=""&&!s.Coverage(x.Job)){
            var structure=WorkEngine.Structures[x.Job];
            why.Add(Note($"{structure}   /   +20% once per base   ·   {(s.Structures?"included":"off in Partner settings")}",s.Structures?Mint:Dim));
        }
        var aura=WorkEngine.Auras[x.Job];
        why.Add(Note($"Role helper   ·   {aura} adds one level to other workers at any stars, capped here at 10. {allies[aura].Count()} owned. Helpers count once each. Intermediate partner bonuses use estimates where only the range is known."));
        dest.Add(Block(why));
        var metrics=Col(T("Where the time goes",16,Ink,true),
            Note($"{v.Stars} ★   ·   Trust {v.Trust}   ·   Work souls {v.Souls}   ·   {x.Books} books to apply",Mint),
            Note($"{(v.Awake?"Naturally nocturnal":"Day species")}   /   awake {t.Awake:P0}   ·   {v.Appetite}/10 hunger   ·   {v.Capacity} capacity"),
            Note($"Food used {t.Drain:N1}/h   ·   {t.FeedTime:N1}s feeding   ·   {t.NetSan:N1} SAN/h after food   ·   {t.RestTime:N1}s recovery per hour"),
            Note($"Run {Stat(x.Card,"Run")}   /   carry {Stat(x.Card,"Transport")}   ·   adjusted tie break {t.Motion:N1}"),
            Note(s.Coverage(x.Job)?"Attendance and effective tier determine coverage.":x.Job==10?"Route time includes both legs and handling.":$"Tier power {WorkEngine.Power(v.Job,t.Level):N0}   ×   speed {t.Speed:N2}   ×   working time {t.Active:P1}   ×   partner/station modifiers.",Ink));
        if(x.Specialty>0){
            var traits=WorkEngine.Sum(s.Projected?x.Build:x.Current);
            var plain=engine.Predict(v with{Boost=0},traits);
            metrics.Add(Note($"Without personal skill   {plain.Output:N1}    /    with skill   {t.Output:N1}",Blue));
        }
        if(x.Pal!=null){
            var adjusted=engine.Predict(v,WorkEngine.Sum(x.Build));var initial=engine.Predict(v,WorkEngine.Sum(x.Current));
            metrics.Add(Note($"Same training, saved traits {initial.Output:N1}   /   recommended {adjusted.Output:N1}",Blue));
        }
        metrics.Add(Note("Forecast assumes meals at half capacity, the configured drain rates and recovery per 40 SAN. Set local timings under Timing and base conditions."));
        var slowerCfg=s.Copy();slowerCfg.Seconds+=10;
        var slower=Engine(slowerCfg);
        var swap=s.Copy();swap.TimedBuffs=!s.TimedBuffs;
        var other=Engine(swap).Predict(v,WorkEngine.Sum(s.Projected?x.Build:x.Current));
        var meal=Meal.Read(atlas.Goods[s.Food]);
        metrics.Add(Note($"Meal   ·   {meal.Food:g} nutrition   ·   {meal.San:g} SAN   ·   +{meal.Speed:g}% work speed   ·   {meal.Duration/60:g} min   ·   −{meal.Calm:g}% SAN loss   ·   −{meal.Resist:g}% hunger"));
        if(s.TimedBuffs&&meal.Duration>0&&t.Interval>0)metrics.Add(Note($"Without buff between meals   ·   {Math.Max(0,t.Interval-meal.Duration)/60:N2} work min"));
        metrics.Add(Note($"Same build   /   timed {(s.TimedBuffs?t.Output:other.Output):N2}   ·   continuous {(s.TimedBuffs?other.Output:t.Output):N2}",Blue));
        var sensitivity=slower.Predict(v,WorkEngine.Sum(s.Projected?x.Build:x.Current));
        metrics.Add(Note($"If feeding takes another 10s per meal, active time moves from {t.Active:P2} to {sensitivity.Active:P2}.",Blue));
        dest.Add(Block(metrics));
    }
    CancellationTokenSource pendingCrew;
    async void CrewView(StackPanel main,WorkSettings s){
        pendingCrew?.Cancel();
        using var request=CancellationTokenSource.CreateLinkedTokenSource(closing.Token);
        pendingCrew=request;
        var token=request.Token;
        try{
            var state=new WorkSession(this,token);
            var cfg=s.Copy();var demand=desk.Seats.ToArray();
            (List<JobPick> rows,string[] helpers) Calculate(){
                var items=state.MakeCrew(cfg,demand,out var supporters);
                return (items,supporters);
            }
            var wait=Note("Matching available workers and checking support slots…",Blue);
            main.Add(wait);
            var result=Entry.testing?Calculate():await Task.Run(Calculate,token);
            if(token.IsCancellationRequested||!ReferenceEquals(s,desk.Work))return;
            main.Children.Remove(wait);
            crew=result.rows;supportSeats=result.helpers;helperTrials=state.helperTrials;
            RenderCrew(main,s);
        }catch(OperationCanceledException) when(token.IsCancellationRequested){}
        catch(Exception e) when(!Entry.testing){
            if(!token.IsCancellationRequested){main.Children.Clear();main.Add(Note("Crew calculation stopped. "+e.Message,Gold));Entry.Log(e.ToString());}
        }finally{if(pendingCrew==request)pendingCrew=null;}
    }
    void RenderCrew(StackPanel main,WorkSettings s){
        int used=crew.Count+supportSeats.Length;int lacking=desk.Seats.Sum()-crew.Count;
        main.Add(Banner($"{used} of {s.Limit} slots   /   {crew.Count} working",$"{supportSeats.Length} support only    ·    {lacking} unfilled    ·    {crew.Sum(r=>r.Books)} total handbooks",lacking>0?Gold:Mint));
        if(FacilityNotes(s.Facility)!="")main.Add(Note(FacilityNotes(s.Facility),Blue));
        (int a,int b)=s.Facility switch{3=>(4,8),4=>(0,4),10=>(0,9),11=>(3,1),_=>(-1,-1)};
        if(a>=0&&crew.Any(r=>r.Job==a||r.Job==b)){
            int countA=crew.Count(r=>r.Job==a),countB=crew.Count(r=>r.Job==b);
            if(s.Facility==11?countB==0||countA==0:countA!=countB)
                main.Add(Note($"Check paired assignments   /   {countA} {jobLabels[a]} and {countB} {jobLabels[b]}.",Gold));
        }
        if(desk.Seats[11]>0)main.Add(Note(s.RanchProduct==""?"Ranch seats optimize for cycle speed. Select a product to target a specific drop.":"Ranch product   ·   "+s.RanchProduct));
        main.Add(Note($"{atlas.Goods[s.Food].Name}   /   {crew.Sum(x=>x.E.Meals):N1} meals/h for assigned workers, excluding support-only seats. {s.RateLabel}."));
        main.Add(Note(workScopes[s.Scope]+"   /   Requested slots are matched across roles. Owned individuals are used once. Each trial crew checks its feasible support combinations by estimated output. Joint seat selection is iterative. Only deployed partners contribute."));
        if(helperTrials>0)main.Add(Note($"{helperTrials:N0} support combinations evaluated across trial crews.",Mint));
        if(s.Scope==0)main.Add(Note("Species plans allow repeat copies of the same Pal.",Blue));
        if(supportSeats.Length>0)main.Add(Note("Support only    /    "+string.Join(", ",supportSeats),Lilac));
        if(crew.Count>0){
            main.Add(Buttons(Small("Breed entire crew",QueueCrew,true).Tip("Create a goal for the recommended builds. Review missing workers before starting any searches."),save!=null?CostToggle(DrawCrew):null));
            main.Add(Note("Create a queue from recommended passives. Matching Pals in the selected roster are reserved once. Review the plan in Goals before solving."));
            void DrawCrew(){main.Children.Clear();CrewView(main,s);}
        }
        if(crew.Count>0)main.Add(Buttons(Small("Forecast supplies",()=>SelectPage(ProductionTab),true),Small("Copy crew",()=>Clipboard.SetText("Job\tPal\tLocation\tLevel\tBooks\tMeals/h\tBuff %\tWork min/h\tProduct\tHelpers\n"+
            string.Join("\n",crew.Select(x=>$"{jobLabels[x.Job]}\t{x.Label}\t{x.Where}\t{x.E.Level}\t{x.Books}\t{x.E.Meals:F2}\t{x.E.Coverage*100:F2}\t{x.E.Active*60:F2}\t{(x.Job==11?RanchDrop(x.Card.Name):"")}\t{string.Join(", ",x.Helpers)}"))+"\nSupport only\t"+string.Join(", ",supportSeats)))));
        for(int j=0;j<12;j++)if(desk.Seats[j]>0){
            var rows=crew.Where(r=>r.Job==j).ToArray();main.Add(Heading($"{jobLabels[j]}    /    {rows.Length} of {desk.Seats[j]}"));
            foreach(var g in rows.GroupBy(x=>x.Key)){
                var r=g.First();var card=Col(PalHead(r.Card,$"{g.Count()} × {r.Label}   ·   Lv {r.E.Level}",r.Where),
                    Note($"{r.E.Active*60:N1} min/h   ·   {r.E.Coverage:P0} buff   ·   {g.Sum(x=>x.E.Meals):N2} meals/h   ·   {g.Sum(x=>x.Books)} books    /    "+string.Join(", ",s.Projected?r.Build:r.Current),Ink));
                if(!s.Projected)card.Add(Note("Breeding target   ·   "+string.Join(", ",r.Build),Mint));
                foreach(var e in r.Effects)card.Add(Note(e));
                card.Add(Buttons(Small("Upgrade plan",()=>QuoteWorker(r)),TargetButton(WorkerTarget(r)),WikiButton(r.Card),r.Pal==null?null:Small("Find Pal",()=>FindOwned(r.Pal))));
                main.Add(Block(card));
            }
            if(rows.Length<desk.Seats[j])main.Add(Note("Insufficient eligible workers in this selection.",Gold));
        }
    }

}

