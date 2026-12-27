#if MEADOW_QA
using System;
using System.Diagnostics;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Media;
using System.Windows.Controls;
using static Meadow.UI;
namespace Meadow;
internal partial class Planner {
    void VerifyNavigation(Action<bool,string> check,Action<string> shot){
        // Use real WPF controls to catch regressions across template and cache changes.
        SelectPage(ExpeditionTab);host.UpdateLayout();
        var expander=WikiControls(views[ExpeditionTab]).OfType<Expander>().First();
        var toggle=(System.Windows.Controls.Primitives.ToggleButton)expander.Template.FindName("HeaderSite",expander);
        var body=(ContentPresenter)expander.Template.FindName("Body",expander);
        toggle.SetCurrentValue(System.Windows.Controls.Primitives.ToggleButton.IsCheckedProperty,true);
        shot("expanded");
        check(expander.IsExpanded&&body.IsVisible,"Expedition form expands");
        toggle.SetCurrentValue(System.Windows.Controls.Primitives.ToggleButton.IsCheckedProperty,false);
        host.UpdateLayout();
        check(!expander.IsExpanded&&!body.IsVisible,"Expedition form collapses");
        Open(atlas.Species["MoonChild"]);host.UpdateLayout();
        var panel=WikiControls(views[Dex]).OfType<ScrollViewer>().OrderByDescending(s=>s.ActualWidth).First();
        panel.ScrollToVerticalOffset(130);host.UpdateLayout();
        var offset=panel.VerticalOffset;
        var oldCard=WikiControls(views[Dex]).OfType<TextBlock>().First(t=>t.Text=="Wistella"&&t.FontSize==29);
        var strip=tabControls[Dex].Button;
        SelectPage(Items);host.UpdateLayout();SelectPage(Dex);host.UpdateLayout();
        check(offset>0&&panel.VerticalOffset==offset&&WikiControls(views[Dex]).Contains(oldCard),"Returning to Palpedia preserves position and controls");
        check(strip==tabControls[Dex].Button&&tabControls[Dex].Icon.Foreground==B(Mint)&&tabControls[Items].Icon.Foreground==B(Dim),"Tab selection updates the correct icon in place");
        Open(atlas.Species["MimicDog"]);host.UpdateLayout();
        check(panel.VerticalOffset==0&&!WikiControls(views[Dex]).Contains(oldCard),"A different species starts at the top");
        SelectPage(Items);browserRevision++;SelectPage(Dex);host.UpdateLayout();
        check(WikiControls(views[Dex]).OfType<TextBlock>().Any(t=>t.Text=="Mimog"&&t.FontSize==29),"Catalog refresh preserves the selected species");
        foreach(string coords in new[]{"604, 261","-604, 261"}){
            var points=atlas.Points.Where(p=>p.Matches(Fold(coords),Spot.ParseCoords(coords))).ToArray();
            check(points.Length>0&&points.All(p=>p.Coords==coords),"Coordinate search preserves the sign of "+coords);
        }
        check(Spot.ParseCoords("  604, -261 ")==(604,-261)&&Spot.ParseCoords("604, -261, 2")==null,"Negative Y and malformed coordinate handling");
        Go(Discover,"e");host.UpdateLayout();
        // Reference search uses the previous full list and a complete stable sort.
        var records=atlas.Pals.Concat(atlas.Items).Concat(atlas.Reading).Concat(atlas.Skills).Concat(articles).Concat(StockCards())
            .Where(c=>c.Search.Contains("e")).Select(c=>c.Name)
            .Concat(AllSpots().Where(p=>p.Matches("e",null)||FoundAt(p,"e")).DistinctBy(p=>p.Kind=="Habitats"?p.Pal:p.Id).Select(p=>p.Name))
            .OrderBy(n=>Fold(n)=="e"?-3:Fold(n).StartsWith("e")?-2:Fold(n).Contains("e")?-1:0).ThenBy(n=>n).ToArray();
        var left=((Grid)((Border)views[Discover]).Child).Children[0];
        string[] Names()=>WikiControls(left).OfType<Button>().Where(b=>b.Height==54).Select(b=>(b.ToolTip as TextBlock)?.Text).ToArray();
        check(Names().SequenceEqual(records.Take(24))&&WikiControls(left).OfType<TextBlock>().Any(t=>t.Text.StartsWith($"{records.Length:N0} matches")),"Broad search count and first page match a full reference sort");
        var next=WikiControls(left).OfType<Button>().First(b=>(b.Content as TextBlock)?.Text=="›");
        next.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));host.UpdateLayout();
        check(Names().SequenceEqual(records.Skip(24).Take(24)),"Search pagination matches reference order");
        Go(Discover,"Mimog");host.UpdateLayout();
        check(Names().First()=="Mimog","Exact Pal name comes first after a filter change");
    }
    void ProfileDesktop(){
        void Log(string line)=>File.AppendAllText("desktop-timing.txt",line+Environment.NewLine);
        File.WriteAllText("desktop-timing.txt","Desktop run in ms. Measurements include WPF layout, exclude PNG export.\n");
        void Time(string name,int repeats,Action test){
            var times=new List<double>();var sizes=new List<long>();
            for(int i=0;i<repeats;i++){
                long from=GC.GetAllocatedBytesForCurrentThread();var sw=Stopwatch.StartNew();
                test();host.UpdateLayout();sw.Stop();
                times.Add(sw.Elapsed.TotalMilliseconds);sizes.Add(GC.GetAllocatedBytesForCurrentThread()-from);
            }
            Log($"{name,-25} {times.Order().ElementAt(repeats/2),7:F2} ms   {sizes.Order().ElementAt(repeats/2)/1024d,9:F1} KiB");
        }
        void Scan(int id){
            var issues=new HashSet<string>();
            void Walk(DependencyObject obj){
                if(obj is UIElement hidden&&!hidden.IsVisible)return;
                if(obj is Button b&&b.ActualHeight>0&&b.ActualWidth>0&&b.Content is TextBlock name&&name.Text.Length>0){
                    var pt=b.TranslatePoint(new Point(),views[id]);
                    if(pt.X< -2||pt.X+b.ActualWidth>views[id].ActualWidth+2)issues.Add("Outside "+name.Text);
                    var t=new FormattedText(name.Text,System.Globalization.CultureInfo.CurrentCulture,FlowDirection.LeftToRight,
                        new Typeface(name.FontFamily,name.FontStyle,name.FontWeight,name.FontStretch),name.FontSize,name.Foreground,1.0);
                    if(t.Width>name.ActualWidth+6)issues.Add("Clipped "+name.Text);
                }
                for(int n=0;n<VisualTreeHelper.GetChildrenCount(obj);n++)Walk(VisualTreeHelper.GetChild(obj,n));
            }
            Walk(views[id]);
            if(issues.Count>0)Log(layout.Names[id]+"   "+issues.Count+" button labels   "+string.Join(" | ",issues.Take(6)));
        }
        world.Text="Meadow Valley";playersBtn.Content=T("Player 1",13,Ink,true);
        Log($"Viewport {host.ActualWidth} x {host.ActualHeight}");
        for(int id=0;id<LayoutPrefs.Count;id++){
            SelectPage(id);host.UpdateLayout();
            Time(layout.Names[id],3,()=>SelectPage(id));Scan(id);Shot(host,"review-"+id);
        }
        SelectPage(Discover);
        string[] queries={"Mimog","Wistella","a","ore","e","zzwwxx"};
        foreach(string s in queries){
            setSearch[Discover](s);
            Time("Search "+s,5,()=>setSearch[Discover](s));
        }
        Time("Show Dog Coin",5,()=>Open(atlas.Goods["DogCoin"]));
        Time("Show Cake",5,()=>Open(atlas.Goods["Cake"]));
        Time("Show Wistella",5,()=>Open(atlas.Species["MoonChild"]));
        Time("Show Mimog habitats",5,()=>ShowPlaces("MimicDog",""));
        Time("Switch Palpedia / Items",5,()=>{SelectPage(Dex);SelectPage(Items);});
        Entry.Log("Desktop timings completed");Environment.Exit(0);
    }
}
#endif
