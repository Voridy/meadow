using System;
using System.Linq;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using PalCalc.UI.ViewModel.Mapped;
using PalCalc.Model;
using static Meadow.UI;
namespace Meadow;
internal partial class Planner {
    static readonly string[] places={"Party","Palbox","Base","Viewing cage","Custom","Dimensional storage","Global Palbox"};
    static readonly string[] workNames={"Kindling","Watering","Planting","Electricity","Handiwork","Gathering","Lumbering","Mining","Medicine","Cooling","Transporting","Farming"};
    sealed record MatchRow(PalInstance Pal,string Name,string Owner,string Where,string Skills,string Attacks,string Text,string Passives,string Moves,int[] Work,int[] Estimated);
    readonly List<MatchRow> roster=new();
    readonly StackPanel cards=Col();
    readonly DispatcherTimer filterTimer=new(){Interval=TimeSpan.FromMilliseconds(125)};
    List<MatchRow> matches=new();
    bool suspendFinder,missingExact;
    TextBox nameFilter,traitFilter,moveFilter;
    ComboBox placeFilter,sexFilter,alphaFilter,starsFilter,sortBy,workType,workMin,levelMin,levelMax;
    readonly ComboBox[] rankFilters=new ComboBox[4],ivFilters=new ComboBox[3];
    CheckBox selectedOnly,estimateStars;
    TextBlock countLabel,pageLabel;
    Button prevMatches,nextMatches,sendSelected;
    ScrollViewer cardScroll;
    PalInstance exactPal,expanded;
    int matchPage;
    const int pageSize=24;
    static string Location(PalInstance pal,GameSettings settings,Dictionary<string,string> site){
        var loc=pal.Location;
        string title=places[(int)loc.Type];
        if(loc.Type==LocationType.PlayerParty)return $"Party   ·   Slot {loc.Index+1}";
        var where=PalDisplayCoord.FromLocation(settings,loc);
        if(loc.Type==LocationType.Base||loc.Type==LocationType.ViewingCage)
            return site.GetValueOrDefault(loc.ContainerId??"",title)+$"   ·   Slot {loc.Index+1}";
        return title+(where.Tab.HasValue?$"   ·   Page {where.Tab}":"")+$"   ·   Row {where.Row}   ·   Col {where.Column}"+(pal.IsOnExpedition?"   ·   Expedition":"");
    }
    void IndexRoster(){
        var data=save.CachedValue;
        if(data?.OwnedPals==null)return;
        var stores=Boot.Stores(data.PalContainers);
        var site=new Dictionary<string,string>();
        foreach(var b in data.Bases??[]){
            string coords="";
            if(b.Position!=null){var c=MapCoord.UIFromWorldCoord(b.Position);coords=$" ({c.X:F0}, {c.Y:F0})";}
            if(b.Container?.Id!=null)site[b.Container.Id]="Base"+coords;
            int n=0;
            foreach(var cage in b.ViewingCages??[])if(cage.Id!=null)site[cage.Id]=$"Viewing cage {++n}"+coords;
        }
        var settings=Get<GameSettingsViewModel>(vm,"SelectedGameSettings")?.ModelObject??GameSettings.Defaults;
        var db=PalDB.LoadEmbedded();
        roster.Clear();
        foreach(var p in Boot.Filter(data,src.SerializedSelectionIds)){
            if(p.Pal==null||p.Location==null)continue;
            string owner=data.PlayersById.GetValueOrDefault(Boot.Owner(p,stores)??"")?.Name??"Unassigned";
            string name=PalViewModel.Make(p.Pal).Name.Value;
            if(!string.IsNullOrWhiteSpace(p.NickName))name=p.NickName+"  ·  "+name;
            var where=Location(p,settings,site);
            var traits=(p.PassiveSkills??[]).Select(x=>PassiveSkillViewModel.Make(x).Name.Value).ToArray();
            var moves=p.AvailableActiveSkills(db).Concat(p.EquippedActiveSkills??[]).Where(x=>x!=null).Select(x=>x.Name).Distinct().ToArray();
            string passive=string.Join("  ·  ",traits);
            string active=string.Join("  ·  ",moves);
            string text=Fold(name+"|"+p.Pal.Name+"|"+p.Pal.Id.PalDexNo+"|"+where+"|"+passive+"|"+active);
            roster.Add(new(p,name,owner,where,passive,active,text,Fold(passive),Fold(active),WorkLevels.Read(p,false),WorkLevels.Read(p,true)));
        }
        // An ID can appear in a world and a dimensional store at once. Never guess between duplicates.
        var index=roster.Where(r=>r.Pal.PalInstanceId.HasValue).Select(r=>r.Pal).GroupBy(p=>p)
                         .Where(g=>g.Count()==1).ToDictionary(g=>g.Key,g=>g.First());
        var keep=selectedPals.Where(index.ContainsKey).Select(p=>index[p]).ToArray();
        selectedPals.Clear();selectedPals.UnionWith(keep);
        if(exactPal!=null){exactPal=index.GetValueOrDefault(exactPal);missingExact=exactPal==null;}
        if(expanded!=null)expanded=index.GetValueOrDefault(expanded);
        FilterRoster(false);
    }
    FrameworkElement BuildFinder(){
        suspendFinder=true;
        var left=Col(Brand("Pal Finder","Search the selected player’s storage and bases",glyphs[Finder]).Sp(0,0,0,14));
        void Changed(){if(!suspendFinder){exactPal=null;missingExact=false;filterTimer.Stop();filterTimer.Start();}}
        filterTimer.Tick+=(s,e)=>{filterTimer.Stop();FilterRoster();};
        host.Unloaded+=(s,e)=>filterTimer.Stop();
        TextBox Search(string hint){
            var box=Field(hint,_=>Changed(),out var frame);left.Add(frame.Sp(0,0,0,7));return box;
        }
        nameFilter=Search("Name, nickname, number or skill");
        traitFilter=Search("Passives, separated by commas");
        moveFilter=Search("Active skills, separated by commas");
        ComboBox Choice(IEnumerable<string> names)=>Pick(names,0,_=>Changed());
        ComboBox Min(int max)=>Choice(Enumerable.Range(0,max+1).Select(i=>i==0?"Any":i+"+"));
        FrameworkElement Labeled(string s,ComboBox input)=>Col(T(s,12,Dim,true).Sp(0,0,0,5),input);
        void Group(params FrameworkElement[] parts)=>left.Add(Cells(parts).Sp(0,5,0,4));
        Group(Labeled("Location",placeFilter=Choice(new[]{"All locations"}.Concat(places).Append("Expedition"))));
        Group(Labeled("Gender",sexFilter=Choice(["Any","Male","Female","Other"])),Labeled("Alpha",alphaFilter=Choice(["Any","Alpha","Non-Alpha"])),
            Labeled("Stars",starsFilter=Choice(["Any","0 ★","1 ★","2 ★","3 ★","4 ★"])));
        Group(Labeled("Min level",levelMin=Min(100)),Labeled("Max level",levelMax=Choice(new[]{"Any"}.Concat(Enumerable.Range(1,100).Select(n=>n.ToString())))));
        Group(Enumerable.Range(0,3).Select(i=>Labeled(statNames[i]+" IV",ivFilters[i]=Min(100))).ToArray());
        left.Add(Label("Minimum soul ranks").Sp(1,11,0,3));
        Group(Enumerable.Range(0,4).Select(i=>Labeled(i==3?"Work":statNames[i],rankFilters[i]=Min(20))).ToArray());
        Group(Labeled("Work suitability",workType=Choice(new[]{"Any"}.Concat(workNames))),Labeled("Min level",workMin=Min(10)));
        estimateStars=new CheckBox{Template=checkTemplate,Content=T("Include estimated star bonuses",13),IsChecked=true,VerticalContentAlignment=VerticalAlignment.Center};
        estimateStars.Click+=(s,e)=>Changed();left.Add(estimateStars.Sp(1,8,0,5));
        left.Add(T("Includes handbooks and ranch passives. Stars 1–3 are estimated. Four stars use 1.1 reference levels. Clear to remove star bonuses. Temporary buffs are excluded.",11.8,Dim,false,true).Sp(2,3,0,7));
        selectedOnly=new CheckBox{Template=checkTemplate,Content=T("Only selected Pals",13),VerticalContentAlignment=VerticalAlignment.Center};
        selectedOnly.Click+=(s,e)=>Changed();
        left.Add(selectedOnly.Sp(2,6,0,7));
        left.Add(Btn("Clear filters",()=>ResetFilters()).Sp(0,3));
        var right=new DockPanel();
        var heading=right.Place(new DockPanel().Sp(0,0,0,12),Dock.Top);
        sortBy=Pick(new[]{"Name","Level ↓","IV total ↓","Stars ↓","Souls ↓","Location","Work level ↓"},0,i=>FilterRoster());
        sortBy.Width=138;
        heading.Place(sortBy,Dock.Right);countLabel=heading.Add(T("Your Pals",20,Ink,true));
        var bar=right.Place(new DockPanel().Sp(0,0,0,12),Dock.Top);
        sendSelected=bar.Place(Btn("Calculate Souls",()=>ForSouls(),Mint,null,10,35),Dock.Right);
        bar.Place(Link("Select results",()=>{selectedPals.UnionWith(matches.Select(x=>x.Pal));FilterRoster(false);}),Dock.Left);
        bar.Place(Link("Deselect all",()=>{selectedPals.Clear();FilterRoster(false);}),Dock.Left);
        bar.Add(new Border());
        var foot=right.Place(new DockPanel().Sp(0,10),Dock.Bottom);
        nextMatches=foot.Place(IconBtn("\uE76C","Next page",()=>{matchPage++;PaintMatches();}),Dock.Right);
        prevMatches=foot.Place(IconBtn("\uE76B","Previous page",()=>{matchPage--;PaintMatches();}).Sp(8,0,5),Dock.Right);
        pageLabel=foot.Add(T("",12,Dim));
        cardScroll=right.Add(Scroll(cards));
        suspendFinder=false;return WorkPanel(left,right,361);
    }
    void ResetFilters(bool redraw=true){
        filterTimer.Stop();suspendFinder=true;exactPal=expanded=null;missingExact=false;
        foreach(var box in new[]{nameFilter,traitFilter,moveFilter})box.Clear();
        foreach(var c in new[]{placeFilter,sexFilter,starsFilter,alphaFilter,workType,workMin,levelMin,levelMax}.Concat(rankFilters).Concat(ivFilters))c.SelectedIndex=0;
        selectedOnly.IsChecked=false;suspendFinder=false;if(redraw)FilterRoster();
    }
    void FilterRoster(bool restart=true){
        if(suspendFinder||nameFilter==null)return;
        string q=Fold(nameFilter.Text);
        string[] Parts(string s)=>s.Split(new[]{',',';'},StringSplitOptions.TrimEntries|StringSplitOptions.RemoveEmptyEntries).Select(Fold).ToArray();
        string[] traits=Parts(traitFilter.Text),moves=Parts(moveFilter.Text);
        int where=placeFilter.SelectedIndex,gender=sexFilter.SelectedIndex,alpha=alphaFilter.SelectedIndex,rank=starsFilter.SelectedIndex;
        int min=levelMin.SelectedIndex,max=levelMax.SelectedIndex,job=workType.SelectedIndex-1,w=workMin.SelectedIndex;
        int[] iv=ivFilters.Select(x=>x.SelectedIndex).ToArray(),souls=rankFilters.Select(x=>x.SelectedIndex).ToArray();
        bool only=selectedOnly.IsChecked==true;
        var estimate=estimateStars.IsChecked==true;
        int Work(MatchRow x){var w=estimate?x.Estimated:x.Work;return job<0?w.Max():w[job];}
        bool Accept(MatchRow x){
            var p=x.Pal;
            if(missingExact||exactPal!=null&&!p.Equals(exactPal)||only&&!selectedPals.Contains(p))return false;
            if(where==8?!p.IsOnExpedition:where!=0&&(int)p.Location.Type!=where-1)return false;
            if(gender!=0&&gender!=(p.Gender==PalGender.MALE?1:p.Gender==PalGender.FEMALE?2:3))return false;
            if(alpha!=0&&p.IsAlpha!=(alpha==1)||rank>0&&p.Rank!=rank)return false;
            if(p.Level<min||max>0&&p.Level>max||p.IV_HP<iv[0]||p.IV_Attack<iv[1]||p.IV_Defense<iv[2])return false;
            if((job>=0||w>0)&&Work(x)<Math.Max(w,1))return false;
            for(int i=0;i<4;i++)if(souls[i]>0&&(p.SoulRanks is not {Length:4}||p.SoulRanks[i]<souls[i]))return false;
            return x.Text.Contains(q)&&traits.All(x.Passives.Contains)&&moves.All(x.Moves.Contains);
        }
        var list=roster.Where(Accept);
        var sorted=sortBy.SelectedIndex switch{
            1=>list.OrderByDescending(x=>x.Pal.Level),
            2=>list.OrderByDescending(x=>x.Pal.IV_HP+x.Pal.IV_Attack+x.Pal.IV_Defense),
            3=>list.OrderByDescending(x=>x.Pal.Rank),4=>list.OrderByDescending(x=>x.Pal.SoulRanks?.Sum()),
            5=>list.OrderBy(x=>x.Pal.Location.Type).ThenBy(x=>x.Pal.Location.ContainerId).ThenBy(x=>x.Pal.Location.Index),
            6=>list.OrderByDescending(Work),_=>list.OrderBy(x=>x.Name,StringComparer.CurrentCultureIgnoreCase)
        };
        matches=sorted.ThenByDescending(x=>x.Pal.Level).ToList();
        if(restart)matchPage=0;PaintMatches();
    }
    void SelectionCaption(){
        sendSelected.IsEnabled=selectedPals.Count>0;
        sendSelected.Content=T($"Calculate Souls  ·  {selectedPals.Count:N0}",13,Bg,true);
    }
    void PaintMatches(){
        int pages=Math.Max(1,(matches.Count+pageSize-1)/pageSize);matchPage=Math.Clamp(matchPage,0,pages-1);
        countLabel.Text=exactPal!=null?"Exact match":$"{matches.Count:N0} of {roster.Count:N0} Pals";
        prevMatches.IsEnabled=matchPage>0;nextMatches.IsEnabled=matchPage+1<pages;
        pageLabel.Text=$"Page {matchPage+1} of {pages}    ·    Click a Pal for details, right-click for actions.";
        SelectionCaption();cards.Children.Clear();cardScroll.ScrollToTop();
        if(matches.Count==0){
            cards.Add(Box(Col(T(missingExact?"This Pal is unavailable in the current selection.":"No matching Pals",18,Ink,true,true),
                T("Try a different name or clear the filters.",13,Dim,false,true).Sp(0,7,0,14),
                Btn("Clear filters",()=>ResetFilters()).At()),Side,12,18,Line));
        }else if(exactPal!=null)cards.Add(Link("←  Show all selected player Pals",()=>ResetFilters()).At().Sp(0,0,0,7));
        foreach(var x in matches.Skip(matchPage*pageSize).Take(pageSize)){
            var p=x.Pal;bool detail=p.Equals(expanded);
            var d=new DockPanel();
            var tick=d.Place(new CheckBox{Template=checkTemplate,IsChecked=selectedPals.Contains(p),VerticalAlignment=VerticalAlignment.Center}.Sp(0,0,10).Tip("Include in soul plan"),Dock.Left);
            tick.Click+=(s,e)=>{
                if(tick.IsChecked==true)selectedPals.Add(p);else selectedPals.Remove(p);
                if(selectedOnly.IsChecked==true)FilterRoster(false);else SelectionCaption();
            };
            d.Place(Img(PalViewModel.Make(p.Pal).Icon,48).Sp(0,0,11),Dock.Left);
            var info=Col();
            var top=new DockPanel();
            top.Place(T($"Lv. {p.Level}   ·   {Math.Max(0,p.Rank-1)} ★",12,Gold,true).Sp(9),Dock.Right);
            top.Place(T(Sex(p.Gender),15,SexColor(p.Gender),true).Sp(0,0,6),Dock.Left);
            if(p.IsAlpha==true)top.Place(T("ALPHA",10,"#FF959D",true).Sp(0,0,7),Dock.Left);
            top.Add(T(x.Name,15,Ink,true));info.Add(top);
            info.Add(T(x.Where,13,Mint,true,true).Sp(0,3,0,3));
            info.Add(T(x.Skills.Length==0?"No passives":x.Skills,12.6,Dim,false,detail));
            if(detail){
                info.Add(T("Owner   "+x.Owner,13,Dim).Sp(0,7));
                info.Add(T("HP / Attack / Defense    ·    Work Speed is last for souls",11.5,Dim,false,true).Sp(0,5));
                info.Add(T($"IVs   {p.IV_HP} / {p.IV_Attack} / {p.IV_Defense}      ·      Souls   {Levels(p)}",13,Ink,true,true).Sp(0,4).Tip("HP / Attack / Defense. Souls include Work Speed last."));
                info.Add(T("Moves   "+x.Attacks,13,Blue,false,true).Sp(0,6));
                var work=estimateStars.IsChecked==true?x.Estimated:x.Work;
                info.Add(T((estimateStars.IsChecked==true&&p.Rank>1?"Est. work   ":"Work   ")+string.Join("  ·  ",workNames.Select((s,i)=>work[i]>0?s+" "+work[i]:null).Where(s=>s!=null)),13,Lilac,false,true).Sp(0,6));
            }
            if(detail){
                var actionsPanel=Col(WikiButton(SpeciesWiki(p.Pal)));
                if(TargetButton(FinderTarget(p)) is {} send)actionsPanel.Add(send.Sp(0,7));
                d.Place(actionsPanel.At(HorizontalAlignment.Center).Sp(8),Dock.Right);
            }
            var hit=d.Add(Btn(info,()=>{double y=cardScroll.VerticalOffset;expanded=detail?null:p;PaintMatches();cardScroll.ScrollToVerticalOffset(y);},Side,null,5,0));
            hit.HorizontalContentAlignment=HorizontalAlignment.Stretch;
            var panel=Box(d,Side,11,11,detail?Mint:Line);
            var actions=new ContextMenu();
            if(portraits.ContainsKey(Species(p))){
                var send=new MenuItem{Header="Set breeding target"};
                send.Click+=(s,e)=>{if(CanTransfer())BreedGoal(FinderTarget(p));};
                actions.Opened+=(s,e)=>send.IsEnabled=CanTransfer();
                actions.Items.Add(send);
            }
            var upgrade=new MenuItem{Header="Plan upgrades"};upgrade.Click+=(s,e)=>GoUpgrade(p);actions.Items.Add(upgrade);
            var compare=new MenuItem{Header="Review species in Palbox"};compare.Click+=(s,e)=>{warehouseFocus=Species(p);paint.Remove(BoxTab);SelectPage(BoxTab);};actions.Items.Add(compare);
            var wiki=new MenuItem{Header="View on Wiki"};wiki.Click+=(s,e)=>VisitWiki(SpeciesWiki(p.Pal));actions.Items.Add(wiki);
            var calc=new MenuItem{Header="Calculate Souls"};calc.Click+=(s,e)=>ForSouls(p);actions.Items.Add(calc);
            var bulk=new MenuItem{Header="Calculate Souls for selection"};bulk.Click+=(s,e)=>ForSouls();actions.Items.Add(bulk);
            actions.Opened+=(s,e)=>bulk.Visibility=selectedPals.Count>0?Visibility.Visible:Visibility.Collapsed;
            panel.ContextMenu=actions;cards.Add(panel.Sp(0,0,0,7));
        }
    }
}
