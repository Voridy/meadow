using System;
using System.Linq;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Data;
using PalCalc.UI;
using PalCalc.UI.View.Main;
using PalCalc.UI.ViewModel.Solver;
using PalCalc.UI.ViewModel.Mapped;
using static Meadow.UI;
namespace Meadow;

internal partial class Planner {
    string initialSpec="";
    string Signature()=>spec==null?"":string.Join("|",perf.Mode,spec.TargetPal?.Name.Value, spec.RequiredGender?.Value,spec.MinIv_Attack,spec.MinIv_Defense,spec.MinIv_HP,string.Join(",",req.AsEnumerable().Select(s=>s.Name.Value)),string.Join(",",spec.OptionalPassives.AsEnumerable().Select(s=>s.Name.Value)),string.Join(",",spec.RequiredAttacks.AsModelEnumerable().Select(a=>a.InternalName)));
    void CloseDrop(){
        if(drop=="")return;
        Keyboard.ClearFocus();overlay.Children.Clear();overlay.Visibility=Visibility.Collapsed;
        if(initialSpec!=Signature()&&results!=null)dirty=true;
        if(drop=="Players")SavePlayers();
        drop="";Refresh();
    }
    void Only(PlayerSourceTreeNodeViewModel p){
        src.PlayerSources.Selections=new(){new SourceTreePlayerSelection(p.ModelObject)};
        src.PersistedSelectionIds=new(){new SourceTreePlayerSelection(p.ModelObject).SerializedId};
        src.IncludeBasePals=true;src.IncludeCagedPals=true;src.IncludeGlobalStoragePals=true;src.IncludeCustomPals=false;
        owned=null;CloseDrop();
    }
    void Dropdown(string key){
        if(key=="Players"&&busy)return;
        if(drop==key){CloseDrop();return;}
        if(drop!="")CloseDrop();
        drop=key;initialSpec=Signature();
        overlay.Visibility=Visibility.Visible;
        var inner=new DockPanel();
        var header=inner.Place(new DockPanel().Sp(0,0,0,15),Dock.Top);
        header.Place(IconBtn("\uE711","Close",CloseDrop),Dock.Right);
        header.Add(T(key,21,Ink,true));
        var body=Col();
        var done=inner.Place(Btn("Done",CloseDrop,Mint,null,10,40).Sp(0,12,0,0),Dock.Bottom);
        inner.Add(Scroll(body));
        var frame=Box(inner,Side,14,18,Line).Sp(16,6,18,17).At(HorizontalAlignment.Right,VerticalAlignment.Top);
        frame.Width=Math.Min(key=="Settings"||key=="Target options"?635:464,Math.Max(360,host.ActualWidth-55));
        frame.MaxHeight=Math.Max(260,host.ActualHeight-99);
        overlay.Add(frame);
        void Choice(string title,Action fn){
            var b=Btn(title,()=>{CloseDrop();fn();},Card,Line,14,44);b.HorizontalContentAlignment=HorizontalAlignment.Left;body.Add(b.Sp(0,0,0,7));
        }
        void Foldout(string title,FrameworkElement child,bool open=false){
            var box=Box(child,Card,9,12,Line).Sp(0,0,0,8);box.Visibility=open?Visibility.Visible:Visibility.Collapsed;
            Button b=null;
            var symbol=I(open?"\uE70E":"\uE70D",13,Mint);var d=new DockPanel();d.Place(symbol,Dock.Right);d.Add(T(title,14,Ink,true));
            b=Btn(d,()=>{open=!open;box.Visibility=open?Visibility.Visible:Visibility.Collapsed;symbol.Text=open?"\uE70E":"\uE70D";},Card,Line,13,43);b.HorizontalContentAlignment=HorizontalAlignment.Stretch;
            body.Add(b.Sp(0,0,0,6));body.Add(box);
        }
        CheckBox Flag(string text, string prop,object from)=>new CheckBox{Content=T(text,13,Ink),VerticalContentAlignment=VerticalAlignment.Center}.Bind(CheckBox.IsCheckedProperty,prop,from,true).Sp(0,5,0,6);
        if(key=="Performance"){body.Add(PerformancePanel());}
        else if(key=="Save refresh"){body.Add(RefreshOptions());}
        else if(key=="Players"){
            body.Add(T("Choose whose Pals Meadow can use. “Only” includes that player’s Pals across all available storage and bases.",13,Dim,false,true).Sp(0,0,0,8));
            var row=Row(Link("Select all",()=>src.PlayerSources.Selections=new(){new SourceTreeAllSelection()}),Link("Clear",()=>src.PlayerSources.Selections=new()));
            body.Add(row.Sp(0,0,0,7));
            foreach(var p in players){
                var d=new DockPanel();d.Place(Btn("Only",()=>Only(p),Card,Line,13,31),Dock.Right);
                var name=T(p.Label.Value,14,Ink,true);name.MaxWidth=248;
                d.Add(new CheckBox{Content=name,VerticalAlignment=VerticalAlignment.Center,VerticalContentAlignment=VerticalAlignment.Center}.Bind(CheckBox.IsCheckedProperty,"IsChecked",p,true).Tip(p.Label.Value));
                body.Add(Box(d,Bg,8,9,Line).Sp(0,0,0,6));
            }
            if(players.Count==0)body.Add(T("No player records. Use custom containers in Classic view for a virtual save.",13,Gold,false,true).Sp(0,5,0,12));
            Foldout("Storage & guilds",new SourcePalsView{DataContext=src,MinHeight=235});
        }else if(key=="Settings"){
            body.Add(T("Changes are saved automatically. These options control the search and estimates in PalCalc.",13,Dim,false,true).Sp(0,0,0,12));
            var opts=Col(Flag("Allow Special Cake for passive inheritance","AllowSpecialCakesForPassives",controls),Flag("Allow gender reversers","UseGenderReversers",controls));
            var ownedOnly=opts.Add(new CheckBox{Content=T("Only use owned Pals",13),IsChecked=controls.MaxWildPals==0}.Sp(0,5,0,6));
            ownedOnly.Click+=(s,e)=>controls.MaxWildPals=ownedOnly.IsChecked==true?0:Math.Max(1,controls.MaxWildPals);
            System.ComponentModel.PropertyChangedEventManager.AddHandler(controls,(s,e)=>ownedOnly.IsChecked=controls.MaxWildPals==0,"MaxWildPals");
            Foldout("Breeding options",opts,true);
            if(desk!=null)Foldout("Breeding cost and implants",CostSettings(Refresh));
            Foldout("Search, CPU, GPU and cache settings",PerformancePanel());
            if(live!=null)Foldout("Level.sav refresh",RefreshOptions());
            var view=new SolverControlsView{DataContext=controls,HorizontalContentAlignment=HorizontalAlignment.Left};
            Foldout("Search limits, surgery & performance",view);
            Foldout("Server timing, farms & Palbox",new GameSettingsView().Bind(FrameworkElement.DataContextProperty,"SelectedGameSettings",vm));
            Foldout("Results display",Col(T("Present returned paths in this order",13,Dim),Btn(byTime?"Fastest estimated time":"Fewest breeding steps",()=>{byTime=!byTime;routed=null;Meadow.DiskBudget.TrySave("meadow.order",byTime?"time":"steps");CloseDrop();if(results!=null)Switch("Route");}).Sp(0,8)).Tip("Switch result order"));
            opts.IsEnabled=!busy;
        }else if(key=="Target options"){
            var instructions=BuildInstructions(false);
            if(instructions.Children.Count>0)body.Add(Block(instructions));
            var native=new PalTargetView{DataContext=target};
            var labels=new[]{"Species & gender","Attack skills","Required, optional & presets","Minimum IVs"};
            var views=native.Children.Cast<FrameworkElement>().ToArray();native.Children.Clear();
            for(int n=0;n<views.Length;n++){
                var child=views[n];child.DataContext=target;
                // Preserve template lookups on PalCalc's native trait and attack controls.
                var wrap=new StackPanel{Resources=native.Resources};wrap.Add(child);
                Foldout(n<labels.Length?labels[n]:"Other options",wrap,n==0);
            }
        }else if(key=="Plans"){
            Choice("+   New plan",New);
            var queue=Get<object>(vm,"SolverQueue");
            if(Get<System.Collections.ICollection>(queue,"QueuedItems").Count>0)Foldout("Active jobs",new SolverQueueView{DataContext=queue},true);
            if(list.Targets.Count<=1)body.Add(T("Run a search to save your first plan.",14,Dim,false,true).Sp(0,11));
            foreach(var entry in list.Targets.Where(x=>x.TargetPal!=null)){
                var d=new DockPanel();d.Place(Img(entry.TargetPal.Icon,42).Sp(0,0,10),Dock.Left);
                var traits=string.Join("  ·  ",entry.RequiredPassives.AsEnumerable().Select(x=>x.Name.Value));
                d.Add(Col(T(entry.TargetPal.Name.Value,14,Ink,true),T(traits==""?"Any passives":traits,12,Dim).Sp(0,3)));
                var row=new DockPanel();
                row.Place(IconBtn("\uE74D","Delete saved plan",()=>{CloseDrop();entry.DeleteCommand?.Execute(entry);}).Sp(8),Dock.Right);
                var open=Btn(d,()=>{CloseDrop();list.SelectedTarget=entry;mode="Route";Refresh();},Card,Line,10,61);open.HorizontalContentAlignment=HorizontalAlignment.Stretch;row.Add(open.Tip(traits));body.Add(row.Sp(0,0,0,6));
            }
        }else if(key=="Tools"){
            Choice("Pal Finder",()=>SelectPage(Finder));
            Choice("Passive reference",()=>Do(target,"OpenPassivesSearchCommand"));
            Choice("Classic view  ·  full PalCalc controls",Classic);
            Choice("Return to worlds",()=>Do(Get<object>(vm,"SaveOperations"),"NavigateSaveSelectionPageCommand"));
        }
    }
}

