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
internal static class TrainingMath {
    internal static readonly int[] Trust=[0,6000,13000,21000,30000,40000,55000,80000,110000,150000,200000];
    internal static readonly int[] Copies=[0,4,12,24,48];
    internal static int Rank(int points)=>Math.Max(0,Array.FindLastIndex(Trust,x=>x<=points));
    internal static int Fruit(int from,int to)=>Math.Max(0,(to-from+9)/10);
    internal static int? Credit(int from,Training info)=>from>=4?0:info!=null&&info.Progress>=0&&info.Progress<Need(from,from+1)?info.Progress:null;
    internal static int Need(int from,int to,int progress=0)=>Math.Max(0,Copies[to]-Copies[from]-progress);
    internal static int Books(Pal species,PalInstance p,int job,int stars,int target,string[] passives){
        if((species.WorkSuitability?.GetValueOrDefault((WorkType)job)??0)<1)return 0;
        var projected=new PalInstance{Pal=species,Rank=1+stars,WorkBonuses=p?.WorkBonuses,PassiveSkills=[]};
        int rank=WorkLevels.Read(projected,true)[job];
        if(job==11){if(passives.Contains("Ranch Master"))rank+=2;if(passives.Contains("Farmhand"))rank++;}
        return Math.Max(0,target-rank);
    }
}
internal partial class Planner{
    static readonly string[] fruitIds=["Fruit_hp_01","Fruit_attack_01","Fruit__defense_01"];
    static readonly string[] soulIds=["PalUpgradeStone","PalUpgradeStone2","PalUpgradeStone3","PalUpgradeStone4"];
    static readonly string[] attrs=["Health","Attack","Defense","Work speed"];
    FrameworkElement ImplantBox(Action refresh){
        var pane=Col();
        var frame=ExpandArea("Reusable implants",pane);
        void Fill(){
            pane.Children.Clear();
            pane.Add(Note("Mark reusable keys you already own. Scanned keys and Craft overrides count automatically. Hover for merchant, price and surgery fee."));
            foreach(var item in atlas.Items.Where(x=>PassiveCatalog.Implants.TryGetValue(x.Id,out var t)&&!Consumable(t)).OrderBy(x=>x.Name)){
                var implant=PassiveCatalog.Implants[item.Id];var name=implant.Name;var key=Fold(name);
                bool inStock=StockCount(item.Id)>0;
                var check=Tick(name+(inStock?"  ·  in stock":""),inStock||desk.Implants.Contains(key),yes=>{
                    if(yes)desk.Implants.Add(key);else desk.Implants.Remove(key);PersistDesk();refresh();
                });
                check.IsEnabled=!inStock;check.Tip(PassiveCatalog.Surgery(implant));ToolTipService.SetShowOnDisabled(check,true);pane.Add(check);
            }
        }
        frame.Expanded+=(s,e)=>Fill();
        return frame.Sp(0,9,0,12);
    }
    FrameworkElement UpgradePage(){
        var left=TitleBar("Upgrade planner","Use a fresh species or an exact individual from Pal Finder or Palbox.");
        var right=Col();var scroll=Scroll(right);
        var options=atlas.Pals.Where(p=>portraits.ContainsKey(p.Id)).OrderBy(p=>p.Name).ToArray();
        var card=options.FirstOrDefault(c=>c.Id==plannedSpecies)??options.FirstOrDefault(x=>x.Name=="Wistella")??options.First();
        var choice=Pick(options.Select(c=>c.Name),Array.IndexOf(options,card),i=>GoUpgrade(null,null,options[i].Id));
        left.Add(Form("Species",choice));
        var picker=left.Add(Col());
        var quoteFrom=workerQuote;workerQuote=null;
        bool worker=plannedJob>=0;
        bool combat=!worker&&plannedBuild!=null;
        var stars=Pick(Enumerable.Range(0,5).Select(i=>i+" ★"),quoteFrom?.Input.Stars??4);
        var trust=Pick(Enumerable.Range(0,11).Select(i=>i.ToString()),quoteFrom?.Input.Trust??plannedTrust);
        var points=Edit("",9,"Optional current trust points");
        var copies=Edit("",4,"Extra progress toward the next star");
        left.Add(Cells(Form("Target stars",stars),Form("Target Trust",trust)));
        left.Add(Cells(Form("Trust override",points),Form("Partial copies",copies)));
        left.Add(Note("Blank fields use valid save values. Enter partial progress only for copies already fed toward the next star."));
        var iv=Enumerable.Range(0,3).Select(i=>Edit(worker?"0":"100",3,"Target "+attrs[i]+" IV")).ToArray();
        left.Add(Heading("Potential goals"));
        left.Add(Cells(iv.Select((f,i)=>Form(attrs[i],f)).ToArray()));
        left.Add(Heading("Soul ranks"));
        var ranks=Enumerable.Range(0,4).Select(i=>Edit((worker&&i<3||combat&&i==3)?"0":(quoteFrom?.Input.Souls??20).ToString(),2,"Rank "+attrs[i])).ToArray();
        for(int i=0;i<4;i+=2)left.Add(Cells(Form(attrs[i],ranks[i]),Form(attrs[i+1],ranks[i+1])));
        left.Add(Heading("Handbook goals"));
        var levels=new Dictionary<int,TextBox>();
        foreach(int i in Enumerable.Range(0,12).Where(i=>Base(card,i)>0)){
            int target=quoteFrom!=null?(i==quoteFrom.Job?Math.Max(0,quoteFrom.E.Level-quoteFrom.Input.Plus):0):combat||worker&&i!=plannedJob?0:10;
            var e=levels[i]=Edit(target.ToString(),2,jobLabels[i]);
            left.Add(Form(jobLabels[i],e));
        }
        left.Add(Note("Set a goal to zero to leave it alone. Handbook estimates use permanent levels, with star gains estimated."));
        left.Add(Heading("Desired passives"));
        var names=Modes("Keep existing slot",Traits.Values.Where(t=>PassiveCatalog.Legal(card.Id,t.Name)||Donors.Held(t,card.Id)||Donors.Get(card.Id,t)!=null).Select(t=>t.Name).Distinct().Order());
        var passives=Enumerable.Range(0,4).Select(i=>Pick(names,Math.Max(0,Array.FindIndex(names,t=>Fold(t)==Fold(plannedBuild?.ElementAtOrDefault(i)))))).ToArray();
        foreach(var c in passives)left.Add(c.Sp(0,0,0,5));
        if(plannedBuild?.Any(n=>!names.Any(t=>Fold(t)==Fold(n)))==true)left.Add(Note("Unavailable here · "+string.Join(", ",plannedBuild.Where(n=>!names.Any(t=>Fold(t)==Fold(n)))),Gold));
        bool use=true;var errors=Note("",Gold);
        left.Add(ImplantBox(Draw));
        left.Add(Tick("Use scanned stock",true,b=>{use=b;Draw();}));
        left.Add(Small("Calculate costs",()=>{Draw();scroll.ScrollToTop();},true));
        left.Add(errors);
        foreach(var c in passives.Append(stars).Append(trust))c.SelectionChanged+=(s,e)=>Draw();
        foreach(var e in levels.Values.Concat(iv).Concat(ranks).Append(points).Append(copies))e.KeyDown+=(s,a)=>{if(a.Key==Key.Enter)Draw();};
        void Draw(){
            right.Children.Clear();picker.Children.Clear();errors.Text="";
            var ownedRows=roster.Where(r=>Species(r.Pal)==card.Id&&KeyOf(r.Pal)!="").OrderByDescending(r=>r.Pal.Level).ThenBy(r=>r.Where).ToList();
            var row=ownedRows.FirstOrDefault(r=>KeyOf(r.Pal)==currentPlanKey);
            if(ownedRows.Count>0||currentPlanKey!=null)picker.Add(Form("Individual",Pick(Modes("Fresh Pal",ownedRows.Select(r=>$"{(r.Pal.IsAlpha==true?"Alpha   ·   ":"")}Lv {r.Pal.Level}   ·   {r.Where}  ·  {r.Name}")),row==null?0:ownedRows.IndexOf(row)+1,i=>{
                currentPlanKey=i==0?null:KeyOf(ownedRows[i-1].Pal);points.Clear();copies.Clear();Draw();
            })));
            if(currentPlanKey!=null&&(row==null||ownedRows.Count(r=>KeyOf(r.Pal)==currentPlanKey)!=1)){
                right.Add(Banner("Individual unavailable","Select an individual from this roster or return to a fresh Pal.",Gold));right.Add(Small("Use fresh Pal",()=>GoUpgrade(null,null,card.Id)));return;
            }
            var pal=row?.Pal;var meta=Meta(pal);
            foreach(var box in passives)box.Tip(box.SelectedIndex>0?Source(card.Id,names[box.SelectedIndex],pal,inventory:use).Tip:"Keep this slot as it is.");
            var code=portraits[card.Id].ModelObject;
            var requirements=new Dictionary<string,long>(FieldData.CI);
            void Add(string item,long qty){if(qty>0)requirements[item]=requirements.GetValueOrDefault(item)+qty;}
            long Stock(string id)=>StockCount(id,use);
            try{
                int from=Stars(pal),goal=Math.Max(from,stars.SelectedIndex);
                var readCredit=TrainingMath.Credit(from,meta);
                int credit=copies.Text.Length==0?readCredit??0:Integer(copies.Text,0,from>=4?0:TrainingMath.Need(from,from+1)-1,"Partial copies");
                int needed=TrainingMath.Need(from,goal,credit);
                int xp=points.Text==""?Math.Max(0,meta?.Points??0):Integer(points.Text,0,1000000,"Trust");
                int remaining=Math.Max(0,TrainingMath.Trust[trust.SelectedIndex]-xp);
                var existing=Skills(pal).ToList();
                string[] requested=passives.Where(c=>c.SelectedIndex>0).Select(c=>names[c.SelectedIndex]).ToArray();
                if(requested.Distinct().Count()!=requested.Length)throw new ArgumentException("Choose different passives.");
                if(card.Id=="WorldTreeDragon"&&requested.Length==4&&!requested.Contains("Homeostasis"))
                    throw new ArgumentException("Reserve a slot for Homeostasis on Astralym.");
                // Preserve desired traits already learned before filling extra slots.
                var final=requested.Concat(existing.OrderByDescending(n=>n=="Homeostasis").Where(x=>!requested.Any(n=>Fold(n)==Fold(x)))).Take(4).ToArray();
                bool alpha=pal?.IsAlpha==true||pal==null&&quoteFrom?.Alpha==true&&quoteFrom.Card.Id==card.Id;
                string title=(alpha?"Alpha ":"")+(row?.Name??card.Name);
                right.Add(Block(Col(PalHead(card,title,row?.Where??"Fresh Pal   ·   no prior investment"),
                    Note($"{from} ★ → {goal} ★   ·   {needed:N0} additional uncondensed copies    /    {ownedRows.Count} in roster",Ink),
                    Note($"Trust {TrainingMath.Rank(xp)}   ·   {xp:N0} points    /    {remaining:N0} more for your goal"),
                    Gauge(Math.Min(1,xp/200000d)))));
                if(quoteFrom?.Alpha==true&&card.Id=="Sekhmet"&&!alpha)
                    right.Add(Note("This individual is not Alpha. Upgrades cannot give it the Alpha version of Desert Empress.",Gold));
                if(pal!=null&&from<4)right.Add(Note(copies.Text!=""?$"{credit} partial copies entered manually.":readCredit!=null?$"{credit} partial copies from the save.":"No usable partial rank value. Assuming zero until you enter a credit.",readCredit==null&&copies.Text==""?Gold:Dim));
                if(pal!=null&&meta==null&&points.Text=="")right.Add(Note("No Trust data linked yet. This quote assumes zero points unless you enter a current value.",Gold));
                if(pal!=null&&pal.SoulRanks==null)right.Add(Note("Current soul ranks unavailable. Estimate starts at zero.",Gold));
                if(needed>0&&save!=null){
                    var pool=AnalyzeBox().Where(x=>Species(x.Row.Pal)==card.Id&&x.Reasons.Length==0&&KeyOf(x.Row.Pal)!=currentPlanKey).ToList();
                    right.Add(Note($"{pool.Count} idle duplicates to review   ·   {Math.Max(0,needed-pool.Count)} additional if all are used. Confirm each one in game."));
                    right.Add(Small("Review duplicates",()=>{warehouseFocus=card.Id;paint.Remove(BoxTab);SelectPage(BoxTab);}).At());
                }
                int big=(int)Math.Min(Stock("AffectionFruit_01"),(remaining+19999)/20000);
                int rest=Math.Max(0,remaining-big*20000);
                int small=(int)Math.Min(Stock("AffectionFruit_02"),(rest+1999)/2000);
                int needMore=Math.Max(0,rest-small*2000);
                Add("AffectionFruit_01",big+(needMore+19999)/20000);Add("AffectionFruit_02",small);
                if(remaining>0)right.Add(Note($"Equivalent Trust   ·   {(remaining+19999)/20000} regular peaches or {(remaining+1999)/2000} little ones. Stock uses regular first."));
                var start=Ivs(pal);for(int i=0;i<3;i++)Add(fruitIds[i],TrainingMath.Fruit(start[i],Integer(iv[i].Text,0,100,attrs[i])));
                var soul=new SoulPlan();soul.Add(pal?.SoulRanks??new int[4],ranks.Select(t=>Integer(t.Text,0,20,"Soul goal")).ToArray());
                soul.Solve(soulIds.Select(k=>(int)Math.Min(Stock(k),int.MaxValue)).ToArray(),true);
                for(int i=0;i<4;i++)Add(soulIds[i],soul.Direct[i]);
                foreach(var (i,f) in levels)Add(BookId(i),TrainingMath.Books(code,pal,i,goal,Integer(f.Text,0,10,jobLabels[i]),final));
                int blocked=0;
                right.Add(Heading("Passive sources"));right.Add(Note(StockNote()));
                if(requested.Length==0)right.Add(Note("No passive changes requested."));
                if(existing.Count>0)right.Add(Note("Already learned   ·   "+string.Join(", ",existing)));
                foreach(var name in requested){
                    var t=Traits[Fold(name)];
                    var item=t.SurgeryRequiredItem;
                    var source=Source(card.Id,name,pal,inventory:use);
                    right.Add(PassiveLine(card.Id,name,pal,use:use));
                    if(source.Kind==Origin.Learned)continue;
                    if(source.Kind==Origin.Donor||source.Kind==Origin.Copy){
                        right.Add(Note("Breeding means a different Pal. To change this individual directly, use surgery if available.",Dim,12));
                        if(pal==null)continue;
                    }
                    if(!t.SupportsSurgery){
                        if(pal!=null||source.Kind!=Origin.Innate)blocked++;
                        continue;
                    }
                    Add("Money",t.SurgeryCost);
                    if(Consumable(t))Add(item,1);
                    else if(item!=null&&!HasKey(t,use)){
                        Add(item,1);
                        right.Add(Note("Obtain the reusable implant once. Hover the passive for the exchange.",Gold));
                    }
                }
                if(blocked>0)right.Add(Note("Breeding or acquisition is still needed for some passives. Their acquisition cost is excluded.",Gold));
                right.Add(Heading("Total materials and gold"));
                var report=new StringBuilder(title+"   ·   "+needed+" copies\nItem\tRequired\tIn stock\tMissing\n");
                foreach(var line in requirements){
                    var balance=Math.Max(0,line.Value-Stock(line.Key));
                    var area=new DockPanel();area.Place(Small("Find",()=>ViewStock(line.Key)),Dock.Right);
                    area.Add(Col(T(atlas.Title(line.Key),14,Ink,true,true),Note($"Need {line.Value:N0}    ·    Held {Stock(line.Key):N0}    ·    Missing {balance:N0}",balance>0?Gold:Mint)));
                    report.AppendLine($"{atlas.Title(line.Key)}\t{line.Value}\t{Stock(line.Key)}\t{balance}");right.Add(area);
                }
                if(requirements.Count==0)right.Add(Note("No known item costs remain.",Mint));
                if(soul.Upgrades>0){
                    right.Add(Note($"Soul rows above show direct costs. With combining and crushing, {soul.Additional:N0} additional Giant Pal Souls cover all four tiers.",Blue));
                    report.AppendLine($"Giant equivalents after conversion\t{soul.Additional}");
                }
                right.Add(Buttons(Small("Copy costs",()=>Clipboard.SetText(report.ToString()),true),Small("Palpedia",()=>Open(card)),WikiButton(card),pal==null?null:Small("Find Pal",()=>FindOwned(pal))));
                right.Add(Note("Prices use the bundled surgery table. Disposable items count once per change, unlocked reusable implants never add a copy. Unpriced trades and your time are excluded."));
            }catch(ArgumentException e){errors.Text=e.Message;right.Add(Note(e.Message,Gold));}
        }
        paint[UpgradeTab]=Draw;return WorkPanel(left,scroll,310);
    }
}
