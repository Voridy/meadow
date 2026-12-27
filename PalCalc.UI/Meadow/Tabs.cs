using System;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Collections.Generic;
using System.Text.Json;
using PalCalc.UI.ViewModel.Solver;
using static Meadow.UI;

namespace Meadow;

internal sealed class LayoutPrefs {
    public const int Count=22;
    public int[] Order {get;set;}=[0,1,21,17,18,19,20,12,13,14,15,16,2,4,5,6,7,8,9,10,11,3];
    public int[] Icons {get;set;}=[0,1,2,3,6,5,10,7,8,11,12,13,11,4,12,0,9,4,8,9,0,12];
    public string[] Names {get;set;}=["Breeding","Pal Finder","Soul Calculator","Settings","Search","Palpedia","Wiki","Map","Routes","Items","Craft","Data Center","Palbox","Mutations","Upgrades","Workers","Production","Combat","Expeditions","Economy","Progress","Goals"];
    public bool[] Hidden {get;set;}=new bool[Count];
    public int Style {get;set;}
    public int Startup {get;set;}
    public int Last {get;set;}
    const string FileName="data/meadow-tabs.json";
    public static LayoutPrefs Load(){
        try{
            if(File.Exists(FileName)){
                var s=JsonSerializer.Deserialize<LayoutPrefs>(File.ReadAllText(FileName));
                int n=s?.Names?.Length??0;
                if((n==4||n==12||n==17||n==Count)&&s.Names.All(a=>!string.IsNullOrWhiteSpace(a)&&a.Length<=25)&&
                    s.Icons?.Length==n&&s.Icons.All(i=>i>=0&&i<14)&&s.Order!=null&&s.Order.Order().SequenceEqual(Enumerable.Range(0,n)) &&
                    s.Hidden?.Length==n&&s.Hidden.Any(v=>!v)&&s.Style is >=0 and <=2&&s.Startup>=0&&s.Startup<=n&&s.Last>=0&&s.Last<n){
                    if(n<Count){
                        var defaults=new LayoutPrefs();
                        s.Order=s.Order.Concat(defaults.Order.Where(i=>i>=n)).ToArray();
                        s.Icons=s.Icons.Concat(defaults.Icons.Skip(n)).ToArray();
                        s.Names=s.Names.Concat(defaults.Names.Skip(n)).ToArray();
                        s.Hidden=s.Hidden.Concat(defaults.Hidden.Skip(n)).ToArray();
                        if(s.Startup==n)s.Startup=Count;
                    }
                    return s;
                }
            }
        }catch(Exception ex) when(ex is IOException or UnauthorizedAccessException or JsonException){}
        return new();
    }
    public void Store()=>DiskBudget.TrySave(FileName,JsonSerializer.Serialize(this));
}

internal partial class Planner {
    const int Breeding=0,Finder=1,Souls=2,Preferences=3;
    const int Discover=4,Dex=5,Wiki=6,MapTab=7,Routes=8,Items=9,Craft=10,DataTab=11;
    const int BoxTab=12,HatchTab=13,UpgradeTab=14,WorkerTab=15,ProductionTab=16;
    const int BattleTab=17,ExpeditionTab=18,EconomyTab=19,ProgressTab=20,GoalsTab=21;
    readonly string[] glyphs={"\uE8FD","\uE721","\uE8EF","\uE713","\uE734","\uEB51","\uE80F","\uE774","\uE81C","\uE9D9","\uE82D","\uE7B8","\uE90F","\uE895"};
    readonly string[] iconNames={"List","Search","Calculator","Settings","Star","Heart","Home","World","Map","Chart","Book","Box","Tools","Download"};
    string TabIcon(int id)=>glyphs[layout.Icons[id]];
    readonly Grid pages=new();
    readonly StackPanel tabs=Row();
    readonly StackPanel layoutBody=Col();
    readonly FrameworkElement[] views=new FrameworkElement[LayoutPrefs.Count];
    readonly ScrollViewer tabViewport=new(){HorizontalScrollBarVisibility=ScrollBarVisibility.Hidden,VerticalScrollBarVisibility=ScrollBarVisibility.Disabled,Focusable=false};
    LayoutPrefs layout=LayoutPrefs.Load();
    int activeTab=-1;
    LayoutPrefs renderedLayout;
    bool toolsDirty=true;
    string selectionFile=>Path.Combine("data","players-"+Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(
        System.Text.Encoding.UTF8.GetBytes((save.Value.BasePath??"").ToUpperInvariant())))[..24]+".json");
    void RestorePlayers(){
        if(!File.Exists(selectionFile))return;
        try{
            var ids=JsonSerializer.Deserialize<List<string>>(File.ReadAllText(selectionFile));
            if(ids==null||ids.Any(id=>string.IsNullOrEmpty(id)))return;
            src.PlayerSources.Selections=ids.Select(id=>IPalSourceTreeSelection.SingleFromId(save.CachedValue,id)).OfType<IPalSourceTreeSelection>().ToList();
            src.PersistedSelectionIds=ids;
        }catch(Exception ex)when(ex is IOException or UnauthorizedAccessException or JsonException){}
    }
    void SavePlayers(){
        var ids=src.PersistedSelectionIds??players.Where(p=>p.IsChecked==true).Select(p=>"PLAYER="+p.ModelObject.PlayerId).Distinct().ToList();
        if(players.Count==0&&src.PersistedSelectionIds==null)return;
        src.PersistedSelectionIds=ids;
        DiskBudget.TrySave(selectionFile,JsonSerializer.Serialize(ids));
        owned=null;donorIndex=null;toolsDirty=true;
        UpdateTools();
    }
    void UpdateTools(){
        if(!toolsDirty||activeTab<0||views[Finder]==null)return;
        toolsDirty=false;
        if(owned==null&&save!=null)Inventory();
        IndexRoster();
        ShowSouls();
        FieldScopeChanged();
    }
    void Workspace(FrameworkElement header,FrameworkElement refresh,FrameworkElement perfStrip){
        var shell=layer.Add(new DockPanel());
        var strip=shell.Place(new DockPanel{Height=51,Background=B(Side)},Dock.Top);
        strip.Place(IconBtn("\uE90F","Customize tabs",()=>SelectPage(Preferences)).Sp(8,0,15),Dock.Right);
        TabStrip(strip);
        var top=new DockPanel();
        top.Place(header,Dock.Right);
        top.Add(refresh.Sp(14,0,2));
        shell.Place(top,Dock.Top);
        shell.Place(new Border{Background=B(Line),Height=1},Dock.Top);
        shell.Add(pages);
        var right=new DockPanel();
        right.Place(perfStrip.Sp(14,9,16,5),Dock.Top);
        right.Add(main.Sp(14,4,16,15));
        views[Breeding]=Split(361,Box(rail.Sp(16,0,16,12),Side,0,0).Sp(0,0,1),right);
        views[Finder]=BuildFinder();
        views[Souls]=BuildSouls();
        views[Preferences]=BuildPreferences();
        PrepareFieldbook();
        foreach(var view in views)pages.Add(view);
        int id=layout.Startup==LayoutPrefs.Count?layout.Last:layout.Startup;
        SelectPage(layout.Hidden[id]?layout.Order.First(n=>!layout.Hidden[n]):id);
    }
    readonly (Button Button,TextBlock Icon,TextBlock Label)[] tabControls=new (Button,TextBlock,TextBlock)[LayoutPrefs.Count];
    void HighlightTab(int id,bool on){
        var (button,icon,label)=tabControls[id];
        button.Background=B(on?"#193830":Side);
        button.BorderBrush=B(on?"#2C7951":Side);
        icon.Foreground=B(on?Mint:Dim);
        label.Foreground=B(on?Ink:Dim);
        if(on)RevealTab(id,button);
    }
    void RevealTab(int id,Button b)=>Later(()=>{
        if(activeTab==id&&b.IsVisible)b.BringIntoView();
    });
    void SelectPage(int id,bool draw=true){
        var previous=activeTab;
        if(drop!="")CloseDrop();
        if(activeTab!=id){
            Keyboard.ClearFocus();
            activeTab=id;
            for(int i=0;i<views.Length;i++)if(views[i]!=null)views[i].Visibility=id==i?Visibility.Visible:Visibility.Collapsed;
            if(save!=null&&layout.Startup==LayoutPrefs.Count&&layout.Last!=id){layout.Last=id;layout.Store();}
        }
        // A hidden tab is temporarily present while selected. Only recompose the
        // strip if the set of visible buttons changes or the user edits the layout.
        if(previous<0||renderedLayout!=layout||tabControls[id].Button==null||previous!=id&&layout.Hidden[previous])RenderTabs();
        else if(previous!=id){
            HighlightTab(previous,false);
            HighlightTab(id,true);
        }else RevealTab(id,tabControls[id].Button);
        UpdateTools();
        if(id==Preferences)EditTabs();
        if(id==Souls)ShowSouls();
        if(id>=Discover)ShowFieldPage(id,draw);
    }
    void RenderTabs(){
        renderedLayout=layout;
        tabs.Children.Clear();Array.Clear(tabControls);
        foreach(int id in layout.Order){
            if(views[id]==null)continue;
            if(layout.Hidden[id]&&activeTab!=id)continue;
            bool on=id==activeTab;
            var icon=I(TabIcon(id),16,on?Mint:Dim);
            var label=T(layout.Names[id],14,on?Ink:Dim,true);
            label.MaxWidth=Math.Clamp((host.ActualWidth-304)/4,134,160);
            var b=Btn(Row(layout.Style==1?null:icon,layout.Style==2?null:label.Sp(layout.Style==0?8:0)),()=>{if(activeTab!=id)SelectPage(id);},on?"#193830":Side,on?"#2C7951":Side,13,38).Sp(0,6,5).Tip(layout.Names[id]+"  ·  Drag to reorder");
            System.Windows.Automation.AutomationProperties.SetName(b,layout.Names[id]);
            tabControls[id]=(b,icon,label);
            tabs.Add(b);if(on)RevealTab(id,b);
            if(save==null)continue;
            b.AllowDrop=true;Point start=new();
            b.PreviewMouseLeftButtonDown+=(s,e)=>start=e.GetPosition(tabs);
            b.PreviewMouseMove+=(s,e)=>{
                if(e.LeftButton!=MouseButtonState.Pressed||!b.IsMouseCaptured||(e.GetPosition(tabs)-start).Length<8)return;
                b.ReleaseMouseCapture();
                DragDrop.DoDragDrop(b,new DataObject("Meadow.Tab",id),DragDropEffects.Move);
            };
            b.Drop+=(s,e)=>{
                if(e.Data.GetData("Meadow.Tab") is int from&&from>=0&&from<views.Length&&from!=id)
                    MoveTab(from,Array.IndexOf(layout.Order,id));
            };
        }
    }
    void MoveTab(int id,int index){
        if(index<0||index>=layout.Order.Length)return;
        var order=layout.Order.ToList();order.Remove(id);order.Insert(index,id);layout.Order=order.ToArray();
        layout.Store();RenderTabs();EditTabs();
    }
    static TextBox Edit(string value,int length,string description,double width=double.NaN){
        var e=new TextBox{Template=editTemplate,Text=value,MaxLength=length,FontSize=14,Width=width,Foreground=B(Ink),CaretBrush=B(Mint),
            Background=B(Bg),BorderBrush=B(Line),BorderThickness=new Thickness(1),Padding=new Thickness(8,4,8,4),Height=34,VerticalContentAlignment=VerticalAlignment.Center};
        e.GotKeyboardFocus+=(s,a)=>{e.BorderBrush=B(Mint);e.SelectAll();};e.LostKeyboardFocus+=(s,a)=>e.BorderBrush=B(Line);
        System.Windows.Automation.AutomationProperties.SetName(e,description);return e;
    }
    static ComboBox Pick(IEnumerable<string> choices,int index,Action<int> change=null){
        var c=new ComboBox{Template=choiceTemplate,ItemContainerStyle=choiceItem,Cursor=Cursors.Hand,ItemsSource=choices.ToArray(),SelectedIndex=index,Height=34,MinWidth=55,VerticalContentAlignment=VerticalAlignment.Center};
        c.SelectionChanged+=(s,e)=>{if(c.SelectedIndex>=0)change?.Invoke(c.SelectedIndex);};return c;
    }
    static FrameworkElement WorkPanel(FrameworkElement left,FrameworkElement right,double width=320)=>
        Split(width,Box(Scroll(left.Sp(17,16,17,18)),Side,0),right.Sp(20,15,20,15));
    FrameworkElement BuildPreferences(){
        var links=Col(Brand("Settings","Preferences and workspace layout",glyphs[Preferences]).Sp(0,0,0,21));
        void LinkTo(string text,string section){
            var button=Btn(text+"    ›",()=>Dropdown(section),Card,Line,12,43);
            button.HorizontalContentAlignment=HorizontalAlignment.Left;
            links.Add(button.Sp(0,0,0,7));
        }
        LinkTo("Players & storage","Players");
        if(live!=null)LinkTo("Save refresh","Save refresh");
        LinkTo("Breeding & game settings","Settings");
        LinkTo("CPU, GPU & memory","Performance");LinkTo("More tools","Tools");
        links.Add(T("Select a tab to return to your work. Background searches keep running when you switch tools.",13,Dim,false,true).Sp(1,15));
        return WorkPanel(links,Scroll(layoutBody));
    }
    void EditTabs(){
        layoutBody.Children.Clear();
        var heading=new DockPanel();
        heading.Place(Btn("Restore defaults",()=>{layout=new();layout.Store();RenderTabs();EditTabs();}),Dock.Right);
        heading.Add(T("Tab bar",24,Ink,true));
        layoutBody.Add(heading);
        layoutBody.Add(T("Drag tabs or use the arrows. Click an icon to change it. The wrench always opens settings.",13,Dim,false,true).Sp(0,6,0,18));
        var stack=Col();
        foreach(int id in layout.Order){
            int pos=Array.IndexOf(layout.Order,id);
            var row=new DockPanel();
            var show=row.Place(new CheckBox{Template=checkTemplate,IsChecked=!layout.Hidden[id],VerticalAlignment=VerticalAlignment.Center}.Tip("Show tab").Sp(0,0,11),Dock.Left);
            show.Click+=(s,e)=>{
                if(show.IsChecked!=true&&layout.Hidden.Count(h=>!h)==1){show.IsChecked=true;return;}
                layout.Hidden[id]=show.IsChecked!=true;layout.Store();RenderTabs();
            };
            var up=IconBtn("\uE74A","Move up",()=>MoveTab(id,pos-1));
            var down=IconBtn("\uE74B","Move down",()=>MoveTab(id,pos+1));
            up.IsEnabled=pos>0;down.IsEnabled=pos<views.Length-1;
            row.Place(Row(up,down.Sp(5)).Sp(10),Dock.Right);
            var chooser=IconBtn(TabIcon(id),"Change tab icon",null);
            chooser.Click+=(s,e)=>{
                var menu=new ContextMenu{PlacementTarget=chooser};
                for(int k=0;k<glyphs.Length;k++){
                    int picked=k;
                    var item=new MenuItem{Header=iconNames[picked],Icon=I(glyphs[picked],15,Mint)};
                    item.Click+=(sender,args)=>{layout.Icons[id]=picked;layout.Store();RenderTabs();EditTabs();};
                    menu.Items.Add(item);
                }
                menu.IsOpen=true;
            };
            row.Place(chooser.Sp(0,0,9),Dock.Left);
            var field=row.Add(Edit(layout.Names[id],25,"Tab name"));
            field.LostKeyboardFocus+=(s,e)=>{
                if(field.Text.Trim().Length>0)layout.Names[id]=field.Text.Trim();
                field.Text=layout.Names[id];layout.Store();RenderTabs();
            };
            field.KeyDown+=(s,e)=>{if(e.Key==Key.Enter)Keyboard.ClearFocus();};
            stack.Add(Box(row,Card,10,12,Line).Sp(0,0,0,7));
        }
        layoutBody.Add(stack);
        layoutBody.Add(Label("Show in tab bar").Sp(0,15,0,8));
        layoutBody.Add(Pick(new[]{"Icons and text","Text only","Icons only"},layout.Style,i=>{layout.Style=i;layout.Store();RenderTabs();}));
        layoutBody.Add(Label("Start on").Sp(0,18,0,8));
        layoutBody.Add(Pick(layout.Names.Append("Last open tab"),layout.Startup,i=>{layout.Startup=i;layout.Last=activeTab;layout.Store();}));
        layoutBody.Add(Small("Credits and licenses",ShowCredits));
        layoutBody.Add(T("Meadow 9.6    /    Offline planning and save tools",12,Dim).Sp(0,20));
    }
}
