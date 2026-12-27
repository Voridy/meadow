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

    OfflineMap canvas;
    Spot focusSpot,routeStart;
    TextBox locationQuery;
    ComboBox mapRegion,mapLayer,mapTime;
    ScrollViewer mapResults;
    bool settingMap;
    string speciesLayer;
    int pointPage;
    readonly string[] worldsList={"palpagos","worldtree"};
    string[] mapLayers;
    static string WorldLabel(string id)=>id=="palpagos"?"Palpagos":"World Tree";
    IEnumerable<Spot> AllSpots()=>prefsBook.Pins.Concat(storeData?.Centers??[]).Concat(storeData?.Bins.Select(b=>b.Pin).Where(p=>p!=null)??Enumerable.Empty<Spot>()).Concat(atlas.Points);
    // Follow a link in one transition. A previous filter or list page should
    // never hide the new target, even if it is in the same layer and region.
    void NavigateMap(string world,string kind,Spot point=null,string species=null,string query=""){
        SelectPage(MapTab,false);
        settingMap=true;
        try{
            mapRegion.SelectedIndex=Math.Max(0,Array.IndexOf(worldsList,world));
            if(prefsBook.Region!=canvas.World){prefsBook.Region=canvas.World;Remember();}
            mapLayer.SelectedIndex=Math.Max(0,Array.IndexOf(mapLayers,kind));
            mapTime.SelectedIndex=0;
            locationQuery.Text=query;
            speciesLayer=species;focusSpot=point;pointPage=0;
            mapResults.ScrollToTop();
            if(point==null)canvas.Center();
            else canvas.Center(point,point.Kind is "Base storage" or "Bases"?280:12);
        }finally{settingMap=false;}
        paint[MapTab]();
    }
    void Locate(Spot p)=>NavigateMap(p.World,p.Kind,p);
    void ShowPlaces(string pal,string kind){
        var all=pal==null?atlas.Points.Where(p=>p.Kind==kind):atlas.Habitat[pal];
        var first=all.FirstOrDefault(p=>p.World==prefsBook.Region)??all.FirstOrDefault();
        NavigateMap(first?.World??prefsBook.Region,pal==null?kind:"All layers",species:pal);
    }
    void MapSource(string name){
        if(name=="World Tree chests")NavigateMap("worldtree","Chest");
        else if(name=="Mimog")ShowPlaces("MimicDog","");
        else ShowPlaces(null,name);
    }
    void ViewRoute(){
        var origin=itinerary?.Trips.FirstOrDefault()?.From;
        if(origin==null)return;
        NavigateMap(origin.World,"Current route");
    }
    FrameworkElement MapPage(){
        var aside=new DockPanel{Background=B(Side)};
        var top=aside.Place(Col().Sp(13,12,13,0),Dock.Top);
        var body=Col();var resultsScroll=mapResults=aside.Add(Scroll(body.Sp(13,0,13,15)));
        var right=new DockPanel();
        var head=right.Place(new DockPanel().Sp(10,9,5,4),Dock.Top);
        var foot=right.Place(new DockPanel().Sp(10,6,9,7),Dock.Bottom);
        var readout=head.Add(T("Hover for coordinates",13,Ink,true));
        canvas=right.Add(new OfflineMap{World=prefsBook.Region,Position=s=>readout.Text=s});
        head.Children.Clear();
        head.Place(Row(Small("−",()=>canvas.Zoom(.65)),Small("+",()=>canvas.Zoom(1.5)),Small("Fit",()=>canvas.Center()),Small("Routes",()=>SelectPage(Routes))),Dock.Right);
        head.Add(readout);
        foot.Add(T("Scroll to zoom   /   Drag to pan   /   Right-click to save a pin   /   Zoom in to separate nearby points",12,Dim,false,true));
        top.Add(T("World map",21,Ink,true).Sp(0,0,0,10));
        mapLayers=new[]{"All layers","Current route","My pins","Bases","Base storage"}.Concat(atlas.Points.Select(x=>x.Kind).Distinct().Order()).ToArray();
        var text=Note("",Mint);
        int window=0;
        void Refine(){
            if(settingMap)return;
            pointPage=0;focusSpot=null;resultsScroll.ScrollToTop();Draw();
        }
        void Clear(){speciesLayer=null;Refine();}
        mapRegion=Pick(new[]{"Palpagos","World Tree"},Math.Max(0,Array.IndexOf(worldsList,prefsBook.Region)),i=>{
            prefsBook.Region=canvas.World=worldsList[i];Remember();if(!settingMap)canvas.Center();Refine();});
        mapLayer=Pick(mapLayers,Math.Max(0,Array.IndexOf(mapLayers,"Fast Travel")),i=>Clear());
        top.Add(Split(120,mapRegion.Sp(0,0,7),mapLayer));
        locationQuery=Field("Place, Pal or X, Y",_=>Refine(),out var frame);top.Add(frame.Sp(0,9,0,8));
        
        top.Add(mapTime=Pick(new[]{"Any time","Day available","Night available","Known windows","Unconfirmed"},0,i=>{window=i;Refine();}));
        top.Add(text);
        void Select(Spot p,bool center){
            focusSpot=p;if(center)canvas.Center(p,p.Kind is "Base storage" or "Bases"?280:Math.Max(9,p.Radius>0?12:22));
            resultsScroll.ScrollToTop();Draw();
        }
        canvas.PickSpot=p=>Select(p,false);
        canvas.AddPin=p=>{
            var dialog=new Window{Title="Save map pin",Width=360,Height=175,WindowStartupLocation=WindowStartupLocation.CenterOwner,Owner=Window.GetWindow(host),Background=B(Bg),ResizeMode=ResizeMode.NoResize};
            var name=Edit("Pin "+p.Coords,64,"Pin label");
            var add=Small("Save pin",()=>{if(name.Text.Trim().Length>0)dialog.DialogResult=true;},true);add.IsDefault=true;
            var cancel=Small("Cancel",()=>dialog.Close());cancel.IsCancel=true;
            dialog.Content=Col(Form(WorldLabel(p.World)+"   /   "+p.Coords,name),Row(add,cancel)).Sp(16,10,16,0);
            if(dialog.ShowDialog()==true){p.Name=name.Text.Trim();prefsBook.Pins.Add(p);Remember();Locate(p);}
        };
        void Draw(){
            string q=Fold(locationQuery.Text);
            string kind=mapLayers[Math.Max(0,mapLayer.SelectedIndex)];
            var list=speciesLayer!=null?atlas.Habitat[speciesLayer]:kind=="Current route"?(itinerary?.Trips.Select(l=>l.To)??Enumerable.Empty<Spot>()):AllSpots();
            if(kind!="All layers"&&kind!="Current route"&&speciesLayer==null)list=list.Where(x=>x.Kind==kind||kind=="Base storage"&&x.Kind=="Bases");
            list=list.Where(p=>p.World==canvas.World);
            string input=locationQuery.Text;
            var coords=Spot.ParseCoords(input);
            if(q.Length>0)list=list.Where(p=>p.Matches(q,coords)||coords==null&&(prefsBook.Found.Count>0&&FoundAt(p,q)||PoolMatch(p,input)));
            if(window!=0)list=list.Where(p=>{int w=WindowAt(p);return window switch{1=>w is 1 or 3,2=>w is 2 or 3,3=>w>0,_=>w==0};});
            var a=canvas.Points=list.ToArray();canvas.Selected=focusSpot;
            canvas.Visited=prefsBook.Done.Where(pair=>pair.Value>DateTime.UtcNow).Select(x=>x.Key).ToHashSet();
            canvas.PathLines=itinerary?.Trips??new();canvas.InvalidateVisual();
            text.Text=$"{a.Length:N0} locations"+(speciesLayer==null?"":"   ·   "+atlas.Species.GetValueOrDefault(speciesLayer)?.Name);
            body.Children.Clear();pointPage=Math.Clamp(pointPage,0,Math.Max(0,(a.Length-1)/20));
            if(speciesLayer!=null)body.Add(Small("Clear species filter",Clear));
            var parts=locationQuery.Text.Split(',');
            if(parts.Length==2&&double.TryParse(parts[0],NumberStyles.Float,CultureInfo.InvariantCulture,out var ex)&&double.TryParse(parts[1],NumberStyles.Float,CultureInfo.InvariantCulture,out var ny)&&Math.Abs(ex)<4000&&Math.Abs(ny)<4000){
                var p=new Spot{Name="Coordinate",Id="vector-"+q,Kind="Coordinate",X=ny*459-123888,Y=ex*459+158000,World=canvas.World};
                body.Add(Small("Go to   "+p.Coords,()=>Select(p,true),true));
            }
            if(focusSpot is {} hit){
                var card=Col(T(hit.Name,18,Mint,true,true),Note(hit.Detail,Ink));
                EditObservation(card,hit,Draw);
                if(hit.Note!="")card.Add(Note(hit.Note));
                if(hit.Radius>0)card.Add(Note($"Possible habitat   ·   {hit.Radius/100:N0} m radius",Lilac));
                if(hit.Tokens>0)card.Add(Note($"{hit.Tokens} Successful Bounty Tokens",Gold));
                var buttons=card.Add(new WrapPanel());
                buttons.Add(Small("Start here",()=>{routeStart=hit;prefsBook.Start=hit.Id;Remember();SelectPage(Routes);}));
                buttons.Add(Small("Copy X, Y",()=>Clipboard.SetText(hit.Coords)));
                if(LocationWiki(atlas,hit) is {} wiki)buttons.Add(WikiButton(wiki));
                if(hit.Kind=="Fast Travel")buttons.Add(Small(prefsBook.Locked.Contains(hit.Id)?"Allow travel":"Exclude travel",()=>{
                    if(!prefsBook.Locked.Remove(hit.Id))prefsBook.Locked.Add(hit.Id);Remember();Draw();}));
                if(!string.IsNullOrEmpty(hit.Pal)&&atlas.Species.TryGetValue(hit.Pal,out var pal))buttons.Add(Small("Palpedia",()=>Open(pal)));
                if(hit.Kind=="My pins")buttons.Add(Small("Delete pin",()=>{prefsBook.Pins.Remove(hit);if(hit==routeStart)routeStart=null;focusSpot=null;Remember();Draw();}));
                else if(hit.Kind is not ("Base storage" or "Coordinate" or "Bases"))buttons.Add(Small(canvas.Visited.Contains(hit.Id)?"Reset visit":"Mark visited",()=>{VisitSpot(hit);Draw();}));
                if(hit.Kind=="Bases"){
                    buttons.Add(Small("Inspect storage",()=>NavigateMap(hit.World,"Base storage",hit)));
                }
                if(hit.Kind=="Base storage"&&storeData?.Bins.FirstOrDefault(b=>b.Pin==hit) is StoreBin bin){
                    card.Add(Note($"{bin.Contents.Count:N0} occupied slots of {bin.Capacity:N0}",Mint));
                    foreach(var group in bin.Contents.GroupBy(s=>s.Item,FieldData.CI).OrderBy(g=>atlas.Title(g.Key))){
                        var key=group.Key;
                        var entry=Small($"{group.Sum(s=>(long)s.Amount):N0} × {atlas.Title(key)}",()=>{
                            if(atlas.Goods.TryGetValue(key,out var item))Open(item);else Go(Items,key);
                        });
                        entry.Tip("Slots "+string.Join(", ",group.Select(s=>s.Slot+1)));card.Add(entry);
                    }
                }
                body.Add(Box(card,Card,10,12,Line).Sp(0,0,0,9));
            }
            if(a.Length>20){
                var prev=Small("‹",()=>{pointPage--;Draw();});var next=Small("›",()=>{pointPage++;Draw();});
                prev.IsEnabled=pointPage>0;next.IsEnabled=(pointPage+1)*20<a.Length;
                body.Add(Row(prev,next,Note($"Page {pointPage+1:N0} / {(a.Length+19)/20:N0}")));
            }
            if(a.Length==0)body.Add(Note(kind is "Base storage" or "Bases"?(save==null?"Open a local world to view storage.":stockMessage):"No results in this layer. Try another region or clear the search."));
            foreach(var p in a.Skip(pointPage*20).Take(20)){
                var b=Btn(Col(T(p.Name,14,Ink,true),T(p.Kind+"   ·   "+p.Coords,12,canvas.Visited.Contains(p.Id)?Gold:Dim)),()=>Select(p,true),Card,Line,10,51);
                b.HorizontalContentAlignment=HorizontalAlignment.Stretch;body.Add(b.Sp(0,0,0,5));
            }
        }
        paint[MapTab]=Draw;return Split(335,aside,right);
    }
}
