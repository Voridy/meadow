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

    FieldData atlas;
    AtlasPrefs prefsBook;
    List<FieldCard> articles=new();
    string bookPath=>save==null?"data/field-notes.json":selectionFile.Replace("players-","field-");
    readonly Dictionary<int,Action> paint=new();
    readonly Dictionary<int,TextBox> searches=new();
    readonly Dictionary<int,Action<FieldCard>> openCard=new();
    readonly Dictionary<int,Action<string>> setSearch=new();
    string infoMessage="",stockMessage="Scan to locate stacks in your selected world.";
    SaveStock storeData;
    Dictionary<string,long> available=new(FieldData.CI);
    Dictionary<string,PalViewModel> portraits=new(FieldData.CI);
    string selectedScope;
    bool wantScan,fieldLoading;
    int browserRevision;
    CancellationTokenSource scanning;
    Task readyBook;
    internal Planner(UserControl page,Action close,bool offline):base(page){
        layout=new();
        var strip=root.Place(new DockPanel{Height=54,Background=B(Side)},Dock.Top);
        strip.Place(Btn("‹   Worlds",close).Sp(10,0,4),Dock.Left);
        TabStrip(strip);root.Add(pages);PrepareFieldbook();
        foreach(var view in views.OfType<FrameworkElement>())pages.Add(view);
        SelectPage(Discover);
    }
    void TabStrip(DockPanel strip){
        var jump=IconBtn("\uE70D","All tools",null).Sp(2,0,3);
        jump.Click+=(s,e)=>{
            var menu=new ContextMenu{PlacementTarget=jump};
            foreach(var entry in layout.Order.Where(n=>views[n]!=null)){
                int tab=entry;
                var item=new MenuItem{Header=layout.Names[tab],IsChecked=activeTab==tab};
                item.Click+=(a,b)=>SelectPage(tab);menu.Items.Add(item);
            }
            menu.IsOpen=true;
        };
        strip.Place(jump,Dock.Right);
        strip.Place(IconBtn("\uE721","Search everything  ·  Ctrl+K",FocusSearch).Sp(4,0,5),Dock.Right);
        strip.Place(IconBtn("\uE76C","More tabs",()=>tabViewport.ScrollToHorizontalOffset(tabViewport.HorizontalOffset+300)).Sp(4),Dock.Right);
        strip.Place(IconBtn("\uE76B","Earlier tabs",()=>tabViewport.ScrollToHorizontalOffset(tabViewport.HorizontalOffset-300)).Sp(4),Dock.Right);
        tabViewport.Content=tabs.Sp(9);
        tabViewport.PreviewMouseWheel+=(s,e)=>{tabViewport.ScrollToHorizontalOffset(tabViewport.HorizontalOffset-e.Delta);e.Handled=true;};
        strip.Add(tabViewport);
        host.PreviewKeyDown+=(s,e)=>{if(e.Key==Key.K&&Keyboard.Modifiers==ModifierKeys.Control&&host.Content==root){e.Handled=true;FocusSearch();}};
    }
    void FocusSearch(){
        SelectPage(Discover);
        Later(()=>{if(searches.TryGetValue(Discover,out var b)){b.Focus();b.SelectAll();}});
    }
    void PrepareFieldbook(){
        prefsBook=AtlasPrefs.Read(bookPath);
        LoadDesk();
        foreach(var pal in PalViewModel.All)portraits[pal.ModelObject.InternalName]=pal;
        for(int i=Discover;i<views.Length;i++)views[i]=new Border{Child=T("Opening offline index…",16,Mint,true).At(HorizontalAlignment.Center)};
        readyBook=LoadBook();
    }
    async Task LoadBook(){
        fieldLoading=true;
        try{
            var result=await Task.Run(()=>{
                string warning="";
                FieldData d;
                try{d=FieldData.Load(FieldData.SmallFile(FieldData.Current));}
                catch(Exception e) when(File.Exists(FieldData.Installed)){
                    warning="Using bundled data. "+e.Message;
                    d=FieldData.Load(FieldData.SmallFile(FieldData.BuiltIn));
                }
                var extras=new List<FieldCard>();
                try{extras=WikiPages.Load();}catch(Exception ex){warning+=" Wiki import unavailable. "+ex.Message;}
                return (d,extras,warning);
            });
            atlas=result.d;articles=result.extras;infoMessage=result.warning;
            fieldLoading=false;
            if(save!=null){
                EnsureStock();
                QueueUpdate();
            }
            if(activeTab>=Discover)ShowFieldPage(activeTab);
            if(!Entry.testing)CheckUpdatesIfDue();
        }catch(Exception ex){
            fieldLoading=false;infoMessage=ex.Message;
            for(int i=Discover;i<views.Length;i++)((Border)views[i]).Child=Col(T("Field guide unavailable",21,Ink,true),Note(ex.Message),Btn("Retry",()=>readyBook=LoadBook())).At(HorizontalAlignment.Center);
        }
    }
    void ShowFieldPage(int id,bool draw=true){
        if(atlas==null||fieldLoading)return;
        if(!paint.ContainsKey(id)){
            paint[id]=()=>{};
            ((Border)views[id]).Child=id switch{
                BoxTab=>BoxPage(),HatchTab=>HatchPage(),UpgradeTab=>UpgradePage(),WorkerTab=>WorkerPage(),ProductionTab=>ProductionPage(),
            BattleTab=>BattlePage(),ExpeditionTab=>ExpeditionPage(),EconomyTab=>EconomyPage(),ProgressTab=>ProgressPage(),GoalsTab=>GoalsPage(),
                MapTab=>MapPage(),Routes=>RoutePage(),Craft=>CraftPage(),DataTab=>UpdatePage(),_=>BrowsePage(id)};
        }
        if(id==Items||id==Craft||id==MapTab||id==Routes||id>=BoxTab){
            EnsureStock();
        }
        if(draw)paint[id]();
    }
    void FieldScopeChanged(){
        browserRevision++;
        if(save==null)return;
        var next=string.Join("|",src.SerializedSelectionIds.Order())+"#"+(live?.LastModified.ToString()??"");
        if(next==selectedScope){if(activeTab>=BoxTab)Repaint();return;}
        selectedScope=next;
        LoadDesk();
        scanning?.Cancel();navigating?.Cancel();scanning=null;storeData=null;available.Clear();
        stockMessage="Waiting for a storage scan.";
        if(routeStart?.Id.StartsWith("bin-")==true)routeStart=null;
        if(focusSpot?.Id.StartsWith("bin-")==true)focusSpot=null;
        if(itinerary?.Trips.Any(l=>l.From.Id.StartsWith("bin-")||l.To.Id.StartsWith("bin-"))==true)itinerary=null;
        if(wantScan||OptimizeCost)EnsureStock();
        if(activeTab>=BoxTab&&!paint.ContainsKey(activeTab))ShowFieldPage(activeTab);
        else Repaint();
    }
    void Repaint(){
        if(activeTab>=Discover&&paint.TryGetValue(activeTab,out var f))f();
    }
    async Task ScanStock(){
        if(live==null)return;
        scanning?.Cancel();var cts=scanning=new();
        var data=live;
        var chosen=src.SerializedSelectionIds.ToHashSet(StringComparer.OrdinalIgnoreCase);
        var playersHere=data.Players.Where(p=>chosen.Contains("ANY")||chosen.Contains("PLAYER="+p.PlayerId)||
            data.GuildsByPlayerId.TryGetValue(p.PlayerId,out var g)&&chosen.Contains("GUILD="+g.Id)).ToArray();
        Guid AsId(string id)=>Guid.TryParse(id,out var g)?g:Guid.Empty;
        var people=playersHere.Select(x=>AsId(x.PlayerId)).Where(x=>x!=Guid.Empty).ToHashSet();
        var guilds=playersHere.Select(p=>AsId(data.GuildsByPlayerId.GetValueOrDefault(p.PlayerId)?.Id)).Where(x=>x!=Guid.Empty).ToHashSet();
        var bases=(data.Bases??[]).Where(b=>AsId(b.Id)!=Guid.Empty).DistinctBy(b=>AsId(b.Id)).ToDictionary(b=>AsId(b.Id),b=>(AsId(b.OwnerGuildId),b.Position));
        var game=save.Value;
        if(people.Count==0){
            storeData=new SaveStock{Status="Select a player to see storage."};
            stockMessage=storeData.Status;available.Clear();scanning=null;cts.Dispose();Repaint();return;
        }
        stockMessage="Reading inventory and base storage…";Repaint();
        try{
            var found=await Task.Run(()=>SaveStock.Scan(game,people,guilds,bases,cts.Token),cts.Token);
            if(cts.IsCancellationRequested)return;
            storeData=found;stockMessage=found.Status;available=found.Totals();browserRevision++;TakeSample();
        }catch(OperationCanceledException){}
        catch(Exception ex){if(!cts.IsCancellationRequested)stockMessage="Scan failed. "+ex.Message;}
        finally{if(scanning==cts){scanning=null;Repaint();if(save!=null)QueueUpdate();}cts.Dispose();}
    }
    static TextBlock Note(string s,string color=Dim,double size=13)=>T(s,size,color,false,true).Sp(0,4,0,6);
    static TextBlock Heading(string s)=>T(s,16,Ink,true,true).Sp(0,12,0,7);
    static Button Small(string text,Action action,bool hot=false)=>Btn(text,action,hot?Mint:Card,hot?null:Line,10,32).Sp(0,0,6,6);
    static FrameworkElement Block(UIElement body)=>Box(body,Side,11,15,Line).Sp(0,0,0,10);
    static FrameworkElement Form(string label,UIElement field)=>Col(Label(label).Sp(1,4,0,6),field).Sp(0,0,0,8);
    static CheckBox Tick(string text,bool on,Action<bool> set){
        var c=new CheckBox{Template=checkTemplate,IsChecked=on,Content=T(text,13,Ink,false,true),VerticalAlignment=VerticalAlignment.Center};
        c.Click+=(s,e)=>set(c.IsChecked==true);return c.Sp(1,4,1,7);
    }
    static string TimeText(double seconds)=>seconds>=3600?$"{seconds/3600:0.##} h":seconds>=60?$"{Math.Floor(seconds/60)}m {Math.Floor(seconds%60)}s":$"{seconds:0.#}s";
    void Go(int id,string query){
        SelectPage(id,false);if(setSearch.TryGetValue(id,out var a))a(query);
    }
    void Open(FieldCard c){
        var id=c.Section switch{"Pals"=>Dex,"Items"=>Items,_=>Wiki};
        SelectPage(id,false);if(openCard.TryGetValue(id,out var show))show(c);
    }
    void Lookup(string s){
        var term=Fold(s);
        var card=atlas.Pals.Concat(atlas.Items).Concat(atlas.Reading).Concat(atlas.Skills).Concat(articles).FirstOrDefault(x=>x.FoldedName==term);
        if(card!=null)Open(card);else Go(Discover,s);
    }
    void Remember(){browserRevision++;prefsBook.Store(bookPath);}
    void Saved(string key){
        if(!prefsBook.Saved.Remove(key))prefsBook.Saved.Add(key);
        Remember();Repaint();
    }
    Image Portrait(FieldCard c,int size)=>c.Section=="Pals"&&portraits.TryGetValue(c.Id,out var v)?Img(v.Icon,size):null;
    IEnumerable<FieldCard> StockCards()=>available.Keys.Where(k=>!atlas.Goods.ContainsKey(k)).Select(k=>{
        var c=new FieldCard{Id=k,Name=k,Group="Unlisted save item",Note="This ID is present in your save but lacks a catalog entry."};
        c.Init("Items");return c;
    });
    static string ColorFor(FieldCard c)=>c.Rarity?.ToLowerInvariant() switch{"legendary"=>Gold,"epic"=>Lilac,"rare"=>Blue,"uncommon"=>Mint,_=>c.Section=="Pals"?Mint:Ink};
    static string CardKey(FieldCard c)=>c.Section+"-"+c.Id;
    // Keep references while ranking. Building a full card for every matching
    // point used to format offscreen coordinates and allocate two dictionaries per hit.
    readonly record struct BrowseHit(FieldCard Card,Spot Point,int Rank){
        internal string Title=>Card?.Name??Point.Name;
        internal FieldCard Materialize()=>Card??new FieldCard{Id=Point.Id,Name=Point.Name,Section="Map",Group=Point.Detail,Note=Point.Note};
    }
    static int MatchRank(string name,string term)=>
        name==term?-3:name.StartsWith(term)?-2:name.Contains(term)?-1:0;
    FrameworkElement BrowsePage(int id){
        bool global=id==Discover,dex=id==Dex,items=id==Items;
        var title=global?"Search":dex?"Palpedia":items?"Item finder":"Wiki";
        string hint=global?"Names, skills, recipes and places":dex?"Name, number, task or skill":items?"Item name or internal ID":"Notes, skills and articles";
        var left=new DockPanel{Background=B(Side)};var top=left.Place(Col(),Dock.Top);
        var header=top.Add(new DockPanel().Sp(14,12,12,10));
        var wikiAction=header.Place(new Border(),Dock.Right);
        header.Add(Row(I(glyphs[layout.Icons[id]],18,Mint),T(title,21,Ink,true).Sp(9)));
        var main=Col();var scroller=Scroll(main.Sp(20,14,20,22));
        var rows=Col();var pageScroll=Scroll(rows.Sp(12,0,12,0));
        var footer=left.Place(new DockPanel().Sp(12,6,12,10),Dock.Bottom);
        FieldCard selected=null;
        int page=0;const int perPage=24;
        string q="";string filter="All";bool mine=false,favorites=false;
        var timer=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(135)};
        TextBlock status=null;
        var search=searches[id]=Field(hint,s=>{q=Fold(s);page=0;RunSoon();},out var frame);
        // Use the current text even while the local results are still debouncing.
        void UpdateWikiAction(){
            var query=search.Text.Trim();
            wikiAction.Child=WikiButton(WikiLink.Search(query),query.Length==0?"Wiki home":"Search wiki").Sp();
        }
        search.TextChanged+=(s,e)=>UpdateWikiAction();UpdateWikiAction();
        top.Add(frame.Sp(12,0,12,8));
        var filters=global?new[]{"All","Pals","Items","Skills","Guide","Wiki","Map"}:
            dex?new[]{"All"}.Concat(atlas.Pals.SelectMany(c=>c.Group.Split(" • ")).Distinct().Order()).Concat(atlas.Pals.SelectMany(p=>p.Jobs.Keys).Distinct().Order()).ToArray():
            items?new[]{"All"}.Concat(atlas.Items.Select(i=>i.Group).Distinct().Order()).ToArray():
            new[]{"All","Guide","Vendor","Expedition","Progress reference","Work reference","Workshop","Chest tables","Passive skill","Active skill","Wiki","Pals","Items"};
        string shownKey=null;
        (int Revision,bool Busy,string Status,string Query,string Filter,bool Mine,bool Pinned,int Page)? last=null;
        (int,bool,string,string,string,bool,bool,int) State()=>(browserRevision,save!=null&&busy,stockMessage,search.Text,filter,mine,favorites,page);
        bool resetting=false;
        var combo=Pick(filters,0,i=>{filter=filters[i];page=0;if(!resetting)Draw();});
        var fav=Tick("Pinned",false,b=>{favorites=b;page=0;Draw();});
        top.Add(Split(182,combo,fav.Sp(10,0,0,0)).Sp(12,0,12,6));
        CheckBox ownedBox=null;
        if((dex||items)&&save!=null){
            ownedBox=Tick(items?"In selected storage":"Owned by selection",false,b=>{mine=b;page=0;Draw();});
            top.Add(ownedBox.Sp(14,3,12,8));
        }
        if(items&&live!=null){
            var list=top.Add(new DockPanel().Sp(12,0,12,5));
            list.Place(Small("Scan",()=>_=ScanStock()),Dock.Right);
            status=list.Add(Note("",Dim,11.5).Sp(0,0,6,6));
        }
        if(id==Wiki)top.Add(Link("Import wiki pages   →",()=>SelectPage(DataTab)).Sp(12,0,12,8));
        left.Add(pageScroll);
        timer.Tick+=(s,e)=>{timer.Stop();Draw();};
        void RunSoon(){timer.Stop();timer.Start();}
        void Reset(){
            timer.Stop();mine=false;favorites=false;if(ownedBox!=null)ownedBox.IsChecked=false;fav.IsChecked=false;
            resetting=true;filter="All";combo.SelectedIndex=0;page=0;resetting=false;
        }
        setSearch[id]=term=>{Reset();search.Text=term;timer.Stop();selected=null;Draw();};
        openCard[id]=c=>{Reset();search.Text=c.Name;timer.Stop();selected=c;Draw();};
        void Draw(){
            if(last is not {} prior||prior.Query!=search.Text||prior.Filter!=filter||prior.Mine!=mine||prior.Pinned!=favorites)pageScroll.ScrollToTop();
            if(status!=null)status.Text=stockMessage;
            var pals=new Dictionary<string,int>(FieldData.CI);
            if(!items)foreach(var row in roster){
                var key=row.Pal.Pal.InternalName;
                pals[key]=pals.GetValueOrDefault(key)+1;
            }
            IEnumerable<FieldCard> all=global?atlas.Pals.Concat(atlas.Items).Concat(atlas.Reading).Concat(atlas.Skills).Concat(articles).Concat(StockCards()):
                dex?atlas.Pals:items?atlas.Items.Concat(StockCards()):atlas.Reading.Concat(atlas.Skills).Concat(articles).Concat(atlas.Pals).Concat(atlas.Items);
            long Qty(FieldCard c)=>c.Section=="Pals"?pals.GetValueOrDefault(c.Id):available.GetValueOrDefault(c.Id);
            if(mine)all=all.Where(c=>Qty(c)>0);
            if(favorites)all=all.Where(c=>prefsBook.Saved.Contains(CardKey(c)));
            if(filter!="All")all=all.Where(c=>c.Section==filter||c.Group==filter||dex&&(c.Jobs.ContainsKey(filter)||c.Group.Split(" • ").Contains(filter)));
            all=all.Where(c=>!InvalidImplant(c)||Qty(c)>0);
            if(q.Length>0)all=all.Where(c=>c.Search.Contains(q));
            var hits=new List<BrowseHit>();
            foreach(var c in all){
                int rank=q.Length>0?MatchRank(c.FoldedName,q):(global||id==Wiki)&&c.Section=="Guide"?-1:0;
                hits.Add(new(c,null,rank));
            }
            if(global&&!favorites&&(filter=="Map"||filter=="All"&&q.Length>0)){
                var coords=Spot.ParseCoords(search.Text);
                bool observations=coords==null&&prefsBook.Found.Count!=0;
                var seen=new HashSet<string>();
                foreach(var p in AllSpots()){
                    if(!p.Matches(q,coords)&&!(observations&&FoundAt(p,q)))continue;
                    if(seen.Add(p.Kind=="Habitats"?p.Pal:p.Id))
                        hits.Add(new(null,p,coords!=null?-4:q.Length>0?MatchRank(p.FoldedName,q):0));
                }
            }
            page=Math.Clamp(page,0,Math.Max(0,(hits.Count-1)/perPage));
            // Keep Skip/Take attached to the ordered sequence for partial sorting.
            var showing=hits.OrderBy(h=>h.Rank).ThenBy(h=>h.Title).Skip(page*perPage).Take(perPage).Select(h=>h.Materialize()).ToList();
            selected=showing.FirstOrDefault(c=>selected!=null&&CardKey(c)==CardKey(selected))??showing.FirstOrDefault();
            rows.Children.Clear();footer.Children.Clear();
            foreach(var hit in showing){
                bool on=hit==selected;
                var d=new DockPanel();
                if(Portrait(hit,36) is {} portrait)d.Place(portrait.Sp(0,0,9),Dock.Left);
                else d.Place(I(hit.Section switch{"Map"=>"\uE707","Items"=>"\uE7B8","Skills"=>"\uE945",_=>"\uE82D"},15,on?Mint:Dim).Sp(0,0,10),Dock.Left);
                if(Qty(hit)>0&&hit.Section is "Items" or "Pals")d.Place(T(Qty(hit).ToString("N0"),12,Mint,true).Sp(4),Dock.Right);
                d.Add(Col(T(hit.Name,14,on?Mint:ColorFor(hit),true),T((hit.Number!=""?"#"+hit.Number+"   ":global?hit.Section+"   ":"")+(hit.Rarity.Length>0?hit.Rarity+"   ·   ":"")+hit.Group,11.5,Dim)));
                var b=Btn(d,()=>{selected=hit;Draw();},on?"#153830":Side,on?"#337952":Side,9,54).Sp(0,0,0,3);
                b.HorizontalContentAlignment=HorizontalAlignment.Stretch;b.Tip(hit.Name);rows.Add(b);
            }
            void Jump(int step){page+=step;pageScroll.ScrollToTop();Draw();}
            var next=footer.Place(Small("›",()=>Jump(1)),Dock.Right);next.IsEnabled=hits.Count>(page+1)*perPage;
            var prev=footer.Place(Small("‹",()=>Jump(-1)),Dock.Right);prev.IsEnabled=page>0;
            footer.Add(T($"{hits.Count:N0} matches   ·   {page+1}/{Math.Max(1,(hits.Count+perPage-1)/perPage)}",12,Dim));
            var keyNow=selected==null?null:CardKey(selected);
            main.Children.Clear();
            if(keyNow!=shownKey)scroller.ScrollToTop();
            shownKey=keyNow;last=State();
            if(selected==null){main.Add(Heading("No matching entries"));main.Add(Note("Try a shorter name, clear the filters or check the selected save."));main.Add(Small("Clear filters",()=>setSearch[id]("")));return;}
            Describe(main,selected);
        }
        // Preserve the live controls and reading position on a plain tab switch.
        // User actions call Draw directly. Data, player and wiki changes invalidate State.
        paint[id]=()=>{if(last!=State())Draw();};
        return Split(322,left,scroller);
    }
}
