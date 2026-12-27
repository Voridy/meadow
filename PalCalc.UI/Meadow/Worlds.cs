using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using System.Windows.Input;
using System.ComponentModel;
using System.Linq;
using System.Collections.Specialized;
using System.Collections.Generic;
using PalCalc.UI;
using PalCalc.UI.View;
using PalCalc.UI.ViewModel.Mapped.Saves;
using PalCalc.UI.ViewModel.SaveSelection;
using PalCalc.UI.ViewModel.Mapped;
using static Meadow.UI;
namespace Meadow;

internal abstract class Screen {
    public readonly UserControl host;
    protected readonly object vm;
    readonly FrameworkElement original;
    protected readonly DockPanel root=new(){Background=B(Bg)};
    protected Screen(UserControl page){
        host=page;vm=host.DataContext;original=(FrameworkElement)page.Content;
        host.FontFamily=new System.Windows.Media.FontFamily("Segoe UI");
        host.Foreground=B(Ink);host.Background=B(Bg);
        host.HorizontalContentAlignment=HorizontalAlignment.Stretch;
        host.VerticalContentAlignment=VerticalAlignment.Stretch;
        host.Content=root;
    }
    public void Classic(){
        var classic=new DockPanel();
        host.Content=null;
        var h=classic.Place(new DockPanel{Background=B(Side)},Dock.Top);
        h.Place(Btn("Back to Meadow",()=>{classic.Children.Remove(original);host.Content=root;Refresh();},Mint,null).Sp(12,6,15,6),Dock.Left);
        h.Add(T("PalCalc   /   Classic view",14,Dim,true));
        classic.Add(original);host.Content=classic;
    }
    protected abstract void Refresh();
    protected void Later(Action a)=>host.Dispatcher.BeginInvoke(a,DispatcherPriority.Background);
    protected void After(int ms, Action a){
        var timer=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(ms)};
        timer.Tick+=(s,e)=>{timer.Stop();a();};timer.Start();
    }
}
internal class Worlds:Screen {
    readonly List<SavesCollectionViewModel> groups;
    readonly StackPanel sources=new(), worlds=new(),details=new();
    readonly DockPanel middle=new();
    SavesCollectionViewModel group=>Get<SavesCollectionViewModel>(vm,"SelectedCollection");
    SaveGameViewModel save=>Get<SaveGameViewModel>(vm,"SelectedSave");
    UserControl quick;
    internal Planner standalone;
    UserControl browse;
    internal Planner atlasOnly;
    void Browse(){
        if(browse==null){
            browse=new UserControl();
            atlasOnly=new Planner(browse,()=>host.Content=root,true);
        }
        host.Content=browse;
    }
    void ManualCalculator(){
        // Keep the same manual plan when the user returns to the world picker.
        if(quick==null){
            quick=new UserControl();
            standalone=new Planner(quick,()=>host.Content=root);
        }
        host.Content=quick;
    }
    public Worlds(UserControl page):base(page){
        groups=Get<IEnumerable<SavesCollectionViewModel>>(vm,"AvailableSaveGameCollections").ToList();
        root.Place(Bar(Row(Btn("Explore offline",Browse,Mint,null).Sp(0,0,9),Btn("Soul Calculator",ManualCalculator).Sp(0,0,12),ImportView.Remember(ImportOptions.Current.Folder).Sp(0,0,14),Btn("Classic view",Classic))),Dock.Top);
        var full=new DockPanel{MaxWidth=1340,LastChildFill=true};
        var hero=new DockPanel{Height=118};
        var images=new Grid{Width=245,ClipToBounds=true};
        int idx=0;
        foreach(string name in new[]{"Lamball","Chikipi","Cattiva"}){
            var pal=PalViewModel.All.FirstOrDefault(x=>x.Name.Value==name);
            if(pal==null)continue;
            var icon=Img(pal.Icon,idx==2?112:90).At(HorizontalAlignment.Left,VerticalAlignment.Bottom).Sp(new[]{0,147,65}[idx],0,0,idx==2?-9:-6);
            images.Add(icon);idx++;
        }
        hero.Place(images.Sp(0,0,15),Dock.Right);
        hero.Add(Col(T("Choose a world",29,Ink,true),T("Open a local save to breed, find Pals and plan soul upgrades.",14,Dim).Sp(0,5)).At().Sp(23));
        var banner=Box(hero,Card,15,0,Line);banner.Background=Grad("#182F40","#1B3E40",8);full.Place(banner.Sp(0,0,0,16),Dock.Top);
        var src=new DockPanel();src.Place(Label("Sources").Sp(8,0,0,17),Dock.Top);src.Add(Scroll(sources));
        var two=Split(228,Box(src,Side,12,14,Line).Sp(0,0,12),Box(middle,Side,12,16,Line));
        var grid=new Grid();grid.ColumnDefinitions.Add(new(){Width=new GridLength(1,GridUnitType.Star)});grid.ColumnDefinitions.Add(new(){Width=new GridLength(312)});grid.Add(two);var info=grid.Add(Box(Scroll(details),Side,12,17,Line).Sp(12));Grid.SetColumn(info,1);
        full.Add(grid);root.Add(full.Sp(24,21,24,23));
        if(group==null)Set(vm,"SelectedCollection",groups.FirstOrDefault(x=>x.SaveType.ToString()=="LocalFile")??groups.First());
        foreach(var g in groups) ((INotifyCollectionChanged)g.AvailableSaves).CollectionChanged+=(s,e)=>Later(()=>{
            if(g==group && e.NewItems?.Count>0)Set(vm,"SelectedSave",e.NewItems[0]);Refresh();
        });
        ((INotifyPropertyChanged)vm).PropertyChanged+=(s,e)=>{if(e.PropertyName=="SelectedSave"||e.PropertyName=="SelectedCollection")Later(Refresh);};
        Refresh();
        if(Entry.testing)After(650,async ()=>{
            #if MEADOW_QA
            ManualCalculator();
            if(standalone.ManualQuote!=143L)throw new InvalidOperationException("Standalone quote failed.");
            Browse();
            await atlasOnly.TestOffline();
            host.Content=root;
            var input=Environment.GetEnvironmentVariable("MEADOW_FIXTURE");
            if(!string.IsNullOrEmpty(input)){
                var game=new PalCalc.SaveReader.StandardSaveGame(input);
                var selected=PalCalc.UI.ViewModel.Mapped.Saves.Detection.ManualSaves.FromSave(groups.First(x=>x.SaveType==SaveType.LocalFile),game);
                Do(vm,"LoadSaveCommand", selected);
                return;
            }
#endif
            var book=await System.Threading.Tasks.Task.Run(()=>FieldData.Load(FieldData.SmallFile(FieldData.BuiltIn)));
            if(book.Pals.Length==0||book.Points.Length==0||book.Recipes.Length==0)throw new System.IO.InvalidDataException("Fieldbook unavailable.");
            foreach(string name in new[]{"pali.jpg","wori.jpg"})
                if(!System.IO.File.Exists(name))throw new System.IO.FileNotFoundException("Missing offline map",name);
            Entry.Log("World picker ready. Species: "+PalViewModel.All.Count());
            Environment.Exit(host.IsLoaded && PalViewModel.All.Any()?0:4);
        });
    }
    protected override void Refresh(){
        if(group==null)return;
        sources.Children.Clear();worlds.Children.Clear();middle.Children.Clear();details.Children.Clear();
        foreach(var g in groups){
            bool sel=g==group;
            var line=new DockPanel();line.Place(T(g.AvailableSaves.Count.ToString(),13,sel?Mint:Dim,true),Dock.Right);
            line.Add(T(g.TypeLabel.Value,14,sel?Mint:Ink,true));
            var btn=Btn(line,()=>{if(group==g)return;Set(vm,"SelectedCollection",g);Set(vm,"SelectedSave",g.AvailableSaves.FirstOrDefault());},sel?"#193C3C":Side,sel?"#327963":Side,12,45);
            btn.HorizontalContentAlignment=HorizontalAlignment.Stretch;sources.Add(btn.Sp(0,0,0,5)).Tip(g.Title?.Value);
        }
        var header=middle.Place(new DockPanel().Sp(0,0,0,16),Dock.Top);
        if(group.AddSaveCommand!=null) header.Place(Btn(group.SaveType.ToString()=="LocalFile"?"+  Add Level.sav":"+  Add save",()=>Do(group,"AddSaveCommand"),Mint,null,12,35),Dock.Right);
        if(group.OpenFolderCommand!=null)header.Place(IconBtn("\uE838","Open folder",()=>Do(group,"OpenFolderCommand")),Dock.Right);
        header.Add(T(group.TypeLabel.Value,17,Ink,true));
        if(group.AvailableSaves.Count==0){
            worlds.Add(T("No worlds here yet",16,Ink,true).Sp(0,15));
            worlds.Add(T(group.SaveType.ToString()=="LocalFile"?"Select Add Level.sav to load a downloaded server world. Keep its Players and storage folders beside it.":"Choose another source or add a world where available.",13,Dim,false,true).Sp(0,8));
        }
        foreach(var item in group.AvailableSaves){
            bool sel=item==save;
            var head=new DockPanel();
            head.Place(I(sel?"\uE73E":"\uE76C",15,sel?Mint:Dim),Dock.Right);
            head.Add(Col(T(item.CombinedLabel?.Value??item.WorldName??"World",15,Ink,true),T(item.LastModified.ToString("MMM d, yyyy   ·   h:mm tt"),12,Dim).Sp(0,5)));
            var line=Btn(head,()=>Set(vm,"SelectedSave",item),sel?"#19383B":Card,sel?"#56C8AB":Line,14,68);
            line.HorizontalContentAlignment=HorizontalAlignment.Stretch;worlds.Add(line.Sp(0,0,0,7)).Tip(item.Value.BasePath);
        }
        middle.Add(Scroll(worlds));
        details.Add(Label("Selected world").Sp(0,0,0,14));
        if(save==null){details.Add(T("Choose a save to see players and storage.",14,Dim,false,true));return;}
        var selected=save;
        details.Add(T(save.WorldName??save.CombinedLabel.Value,19,Ink,true,true));
        details.Add(T(save.DayNumber.HasValue?"Day "+save.DayNumber:save.LastModified.ToShortDateString(),13,Dim).Sp(0,3,0,14));
        var open=details.Add(Btn("Open Meadow   →",()=>Do(vm,"LoadSaveCommand",selected),Mint,null,10,44));
        open.IsEnabled=save.IsValid;open.IsDefault=true;
        if(selected.Warnings!=null) foreach(var w in selected.Warnings)details.Add(T(w.Value,12,Gold,false,true).Sp(0,7));
        var controls=Row();
        if(save.OpenFolderCommand!=null)controls.Add(Link("Open folder",()=>Do(selected,"OpenFolderCommand")));
        if(group.RemoveSaveCommand!=null)controls.Add(Link("Remove from list",()=>Do(group,"RemoveSaveCommand",selected)));
        details.Add(controls.Sp(0,6,0,18));
        details.Add(Label("Detected players").Sp(0,4,0,8));
        var rows=details.Add(new StackPanel());
        void Players(){
            rows.Children.Clear();
            if(selected.IsLoadingPlayerDetails)rows.Add(T("Reading players…",13,Dim));
            else if(selected.PlayerDetails.Count==0)rows.Add(T("Player details unavailable. Check the source after opening.",13,Dim,false,true));
            else foreach(var p in selected.PlayerDetails){
                var d=new DockPanel();
                if(p.HasDpsFile)d.Place(T("Storage",11,Mint,true).Tip("Dimensional Pal Storage detected"),Dock.Right);
                d.Add(T(p.Name,13,Ink).Tip(p.Name));rows.Add(Box(d,Card,7,10).Sp(0,0,0,5));
            }
        }
        Players();
        if(selected.IsLoadingPlayerDetails) {
            PropertyChangedEventHandler done=null;
            done=(s,e)=>{ if(!selected.IsLoadingPlayerDetails){selected.PropertyChanged-=done;Later(Players);}};
            selected.PropertyChanged+=done;
        }
        details.Add(T("Choose whose Pals to use inside the planner.",12,Dim,false,true).Sp(0,7));
    }
}

