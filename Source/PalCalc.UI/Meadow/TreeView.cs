using System;
using System.Linq;
using System.Collections.Generic;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Input;
using Ellipse=System.Windows.Shapes.Ellipse;
using PalCalc.UI.ViewModel.GraphSharp;
using PalCalc.UI.ViewModel.Mapped;
using PalCalc.UI.ViewModel.Solver;
using PalCalc.UI.View.Main;
using PalCalc.Solver.PalReference;
using PalCalc.Solver.Utils;
using PalCalc.Solver.Tree;
using static Meadow.UI;
namespace Meadow;

internal partial class Planner {
    BreedingResultListViewModel routed;
    bool details;
    List<Objective> RouteTasks(BreedingResultViewModel r){
        var plan=new List<Objective>();
        var result=r.DisplayedResult;
        long total=r.NumEggs,special=r.NumSpecialCakes;
        if(total>=special&&special>=0&&total<=999999999){
            if(total>special)plan.Add(ItemTask(atlas.Goods["Cake"],(int)(total-special)));
            if(special>0)plan.Add(ItemTask(atlas.Goods["Cake05"],(int)special));
        }else plan.Add(new("Task","",1,"Review cake quantities for this very long path"));
        var refs=result.AllReferences().ToArray();
        foreach(var wild in refs.OfType<WildPalReference>())
            plan.Add(new("Pal",wild.Pal.InternalName,1,wild.Pal.Name));
        foreach(var pair in refs.OfType<BredPalReference>().Reverse()){
            string cake=pair.SelfSpecialCakes==0?"Cake":"Special Cake";
            plan.Add(new("Task","",1,$"{pair.Parent1.Pal.Name} × {pair.Parent2.Pal.Name}   →   {pair.Pal.Name}    ·    ~{pair.AvgRequiredBreedings:N0} eggs    ·    {cake}"));
        }
        var context=ActiveHandoff();
        var required=context==null?result.EffectivePassives.Where(x=>x?.IsStandardPassiveSkill==true).Select(x=>x.Name).Distinct().Take(4).ToArray()
            :req.AsEnumerable().Select(p=>p.ModelObject.Name).ToArray();
        var inherit=spec.RequiredAttacks.AsModelEnumerable().Select(a=>a.Name).DistinctBy(Fold).ToArray();
        var moves=(context?.Moves??[]).Concat(inherit).DistinctBy(Fold).ToArray();
        plan.Add(new("Pal",result.Pal.InternalName,1,result.Pal.Name,required,Moves:moves,Level:context?.Level??80,
            WorkJob:context?.Job??-1,Alpha:context?.Alpha==true,HatchMoves:inherit));
        return plan;
    }
    void Route(){
        if(results?.Results?.Any(x=>x.HasValue)!=true){
            var empty=Col(Img(spec.TargetPal?.Icon,91).At(HorizontalAlignment.Center),
                T(results==null?"Search stopped":"No path found",23,Ink,true).At(HorizontalAlignment.Center).Sp(0,14,0,8),
                T("Check your player selection and passives, or increase the breeding step limit in Settings.",14,Dim,false,true),
                Btn("Review passives",()=>Switch("Skills"),Mint,null,16,42).At(HorizontalAlignment.Center).Sp(0,20));
            empty.MaxWidth=390;empty.VerticalAlignment=VerticalAlignment.Center;main.Add(empty);return;
        }
        var valid=results.Results.Where(x=>x.HasValue).ToList();
        bool OnlySpecial(BreedingResultViewModel result) => controls.AllowSpecialCakesForPassives &&
            result.DisplayedResult.AllReferences().OfType<BredPalReference>().All(x=>x.SelfSpecialCakes>0);
        // This is display order only. Keep all candidates and the engine's raw estimates.
        var paths=(OptimizeCost?CheapestFirst(valid):
            byTime?valid.OrderBy(x=>x.TimeEstimate).ThenBy(x=>x.NumBreedingSteps):
            valid.OrderBy(x=>x.NumBreedingSteps).ThenByDescending(OnlySpecial).ThenBy(x=>x.TimeEstimate)).ToList();
        if(routed!=results || !paths.Contains(results.SelectedResult)){routed=results;results.SelectedResult=paths.First();}
        var r=results.SelectedResult;var index=paths.IndexOf(r);
        var page=main.Add(new DockPanel().Sp(4,4,0));
        void Move(int delta){results.SelectedResult=paths[(index+paths.Count+delta)%paths.Count];Refresh();}
        void Order(){byTime=!byTime;Meadow.DiskBudget.TrySave("meadow.order",byTime?"time":"steps");routed=null;Refresh();}
        var head=page.Place(new DockPanel().Sp(0,0,0,12),Dock.Top);
        if(paths.Count>1){
            head.Place(Row(IconBtn("\uE76B","Previous path",()=>Move(-1)),Btn($"Path {index+1} / {paths.Count}   ▾",()=>ChoosePath(paths),Card,Line,10,35).Sp(5,0,5),IconBtn("\uE76C","Next path",()=>Move(1))),Dock.Right);
        }
        head.Add(T("Breeding path",23,Ink,true));
        if(dirty)page.Place(Box(T("Showing your last result. Run again to apply your changes.",13,Gold,true,true),"#372E27",8,10).Sp(0,0,0,10),Dock.Top);
        var sub=page.Place(new DockPanel().Sp(0,0,0,12),Dock.Top);
        if(OptimizeCost)sub.Place(T("Cost optimized",13,Mint,true).Sp(8,5,4),Dock.Right);
        else sub.Place(Btn(byTime?"Fastest first":"Fewest steps first",Order,Side,Line,10,32).Tip("Switch between fewest steps and fastest estimated time"),Dock.Right);
        var stats=new WrapPanel();
        void Metric(string label,string value){stats.Add(Row(T(value,16,Ink,true),T(" "+label,12.5,Dim).Sp(1,2)).Sp(0,4,16,3));}
        Metric(r.NumBreedingSteps==1?"step":"steps",r.NumBreedingSteps.ToString());Metric(r.NumEggs==1?"est. egg":"est. eggs",r.NumEggs.ToString("N0"));Metric(r.NumSpecialCakes==1?"special cake":"special cakes",r.NumSpecialCakes.ToString("N0"));Metric("est.",r.TimeEstimateLabel);sub.Add(stats);
        var buildInfo=BuildInstructions(false);
        if(buildInfo.Children.Count>0)page.Place(ExpandArea("Target build and combat moves",buildInfo).Sp(0,0,0,6),Dock.Top);
        var surface=new DockPanel();
        var bar=surface.Place(new DockPanel().Sp(11,10,11,9),Dock.Top);
        if(atlas!=null&&!dirty&&r.DisplayedResult!=null&&atlas.Goods.ContainsKey("Cake05")){
            bar.Place(IconBtn("\uE8FD","Save this breeding path and cake budget as a goal",()=>
                NewMission("Breed "+r.DisplayedResult.Pal.Name,RouteTasks(r))).Sp(0,0,6),Dock.Right);
        }
        bar.Place(Btn(details?"Simple tree":"Detailed tree",()=>{details=!details;Refresh();},Card,Line,11,34),Dock.Right);
        page.Add(Box(surface,Side,13,0,Line));
        if(details){
            var full=new BreedingResultView{DisplayedResult=r};
            DetailActions(full);surface.Add(full);return;
        }
        if(r.Graph==null){surface.Add(T("This saved route could not be loaded. Run the search again.",14,Gold,false,true).Sp(18));return;}
        var region=surface.Add(new Grid{ClipToBounds=true,Background=B("#101B29")});
        var plot=region.Add(new Canvas());
        var g=r.Graph;
        double next=0,maxX=0;
        const double tileWidth=235, tileHeight=192, dx=282,dy=215;
        var depth=g.Tree.AllNodes.Max(n=>n.Item2);
        Point Draw(IBreedingTreeNode value,int n){
            var links=value.Children.Select(c=>Draw(c,n+1)).ToArray();
            double y=links.Length==0?next++*dy:links.Average(pt=>pt.Y);
            double x=(depth-n)*dx;maxX=Math.Max(maxX,x);
            foreach(var pt in links){
                var start=new Point(pt.X+tileWidth,pt.Y+tileHeight/2);
                var end=new Point(x,y+tileHeight/2);
                var path=new PathGeometry();var fig=new PathFigure{StartPoint=start};
                fig.Segments.Add(new BezierSegment(new Point(start.X+29,start.Y),new Point(end.X-29,end.Y),end,true));path.Figures.Add(fig);
                plot.Add(new System.Windows.Shapes.Path{Data=path,Stroke=B("#51758B"),StrokeThickness=2,IsHitTestVisible=false});
                var dot=plot.Add(new Ellipse{Fill=B(Mint),Width=7,Height=7});Canvas.SetLeft(dot,end.X-4);Canvas.SetTop(dot,end.Y-3.5);
            }
            var item=Node(g.NodeFor(value),value==g.Tree.Root);
            item.Width=tileWidth;item.Height=tileHeight;
            plot.Add(item);Canvas.SetLeft(item,x);Canvas.SetTop(item,y);
            return new Point(x,y);
        }
        Draw(g.Tree.Root,0);
        double width=maxX+tileWidth,height=(next-1)*dy+tileHeight;
        var scale=new ScaleTransform();var translate=new TranslateTransform();
        var group=new TransformGroup();group.Children.Add(scale);group.Children.Add(translate);plot.RenderTransform=group;
        var percent=T("",12,Dim,true);percent.Width=51;percent.TextAlignment=TextAlignment.Center;
        void Zoom(double z,Point? anchor=null){
            z=Math.Clamp(z,.04,2.5);var point=anchor??new Point(region.ActualWidth/2,region.ActualHeight/2);
            var factor=z/scale.ScaleX;translate.X=point.X-(point.X-translate.X)*factor;translate.Y=point.Y-(point.Y-translate.Y)*factor;
            scale.ScaleX=scale.ScaleY=z;percent.Text=z.ToString("P0");
        }
        void Fit(){
            Zoom(Math.Min(1.12,Math.Min((region.ActualWidth-38)/width,(region.ActualHeight-38)/height)));
            translate.X=(region.ActualWidth-width*scale.ScaleX)/2;translate.Y=(region.ActualHeight-height*scale.ScaleY)/2;
        }
        region.SizeChanged+=(s,e)=>Fit();region.Loaded+=(s,e)=>Fit();
        region.PreviewMouseWheel+=(s,e)=>{Zoom(scale.ScaleX*(e.Delta>0?1.15:1/1.15),e.GetPosition(region));e.Handled=true;};
        Point last=new();
        region.MouseLeftButtonDown+=(s,e)=>{last=e.GetPosition(region);region.CaptureMouse();region.Cursor=Cursors.SizeAll;};
        region.MouseMove+=(s,e)=>{if(region.IsMouseCaptured){var p=e.GetPosition(region);translate.X+=p.X-last.X;translate.Y+=p.Y-last.Y;last=p;}};
        region.MouseLeftButtonUp+=(s,e)=>{region.ReleaseMouseCapture();region.Cursor=null;};
        bar.Add(Row(IconBtn("\uE738","Zoom out",()=>Zoom(scale.ScaleX/1.2)),percent,IconBtn("\uE710","Zoom in",()=>Zoom(scale.ScaleX*1.2)),Btn("Fit",Fit,Card,Line,13,35).Sp(7)));
    }
    void ChoosePath(System.Collections.Generic.List<BreedingResultViewModel> paths){
        Dropdown("Paths");var frame=(Border)overlay.Children[0];var dock=(DockPanel)frame.Child;
        var listview=(StackPanel)((ScrollViewer)dock.Children[dock.Children.Count-1]).Content;
        foreach(var route in paths){
            var idx=paths.IndexOf(route)+1;
            var text=$"{route.NumBreedingSteps} step{(route.NumBreedingSteps==1?"":"s")}   ·   {route.NumEggs:N0} egg{(route.NumEggs==1?"":"s")}   ·   {route.NumSpecialCakes:N0} special cake{(route.NumSpecialCakes==1?"":"s")}";
            var data=Col(T($"Path {idx}    /    {route.TimeEstimateLabel}",14,Ink,true),T(text,12,Dim).Sp(0,3));
            var b=Btn(data,()=>{results.SelectedResult=route;CloseDrop();},Card,route==results.SelectedResult?Mint:Line,12,62);b.HorizontalContentAlignment=HorizontalAlignment.Left;
            listview.Add(b.Sp(0,0,0,6));
        }
    }
    Border Node(IBreedingTreeNodeViewModel node,bool final){
        if(node is SurgeryBreedingTreeNodeViewModel surgery){
            var words=string.Join("\n",node.Value.DescriptionLines);
            return Box(Col(T("Surgery",16,Lilac,true),T(words,12,Ink,false,true).Sp(0,8),T(surgery.GoldCost.ToString("N0")+" gold",13,Gold,true)),Card,12,12,Lilac).Tip(words);
        }
        var n=(StandardBreedingTreeNodeViewModel)node;
        var bred=n.Value.PalRef is BredPalReference;var wild=n.Value.PalRef is WildPalReference;
        var medical=n.Value.PalRef is SurgeryTablePalReference;
        var color=final?Gold:bred?Gold:wild?Blue:medical?Lilac:Mint;
        var kind=final?"♛  Target":bred?"Breed":wild?"Catch":medical?"Surgery":"Owned";
        var info=Col();var header=info.Add(new DockPanel());
        if(node.IsCheckable){
            var check=new CheckBox{ToolTip="Mark complete",VerticalAlignment=VerticalAlignment.Center,Cursor=Cursors.Hand};
            check.Bind(CheckBox.IsCheckedProperty,"IsChecked",node,true);header.Place(check,Dock.Right);
        }
        header.Place(Img(n.Pal.Icon,45).Sp(0,0,9),Dock.Left);
        var name=new DockPanel();
        name.Place(T(Sex(n.Gender.Value),17,SexColor(n.Gender.Value),true).Sp(5),Dock.Right);name.Add(T(n.Pal.Name.Value,15,Ink,true));
        header.Add(Col(T(kind.ToUpperInvariant(),11,color,true),name));
        string Loc(SpecificPalRefLocationViewModel loc)=>string.Join("   ",new[]{loc.LocationOwner?.Value,loc.LocationCoordDescription?.Value}.Where(x=>!string.IsNullOrWhiteSpace(x)));
        string where=n.Location switch{
            SpecificPalRefLocationViewModel single=>Loc(single),
            CompositePalRefLocationViewModel pair=>"♂ "+Loc(pair.MaleViewModel)+"   /   ♀ "+Loc(pair.FemaleViewModel),
            _=>""
        };
        string hint=bred?$"~{n.AvgRequiredAttempts} egg{(n.AvgRequiredAttempts.ToString()=="1"?"":"s")}   ·   "+(n.UsesSpecialCake?"Special Cake":"Normal cake"):wild?"Catch in the wild":medical?"Apply surgery":where;
        info.Add(T(hint,12,Dim).Sp(0,5,0,5));
        foreach(var skill in n.PassiveSkills.Take(4))
            info.Add(T(skill.Name.Value,12.5,Rank(skill.Rank),true).Sp(1,2).Tip(skill.Description?.Value));
        if(n.PassiveSkills.Count==0)info.Add(T("No required passives",12,Dim).Sp(0,6));
        var card=Box(info,Card,12,11,color);card.Background=Grad(final?"#332B4B":bred?"#362F29":"#173638",Card,72);
        card.ContextMenu=TreeActions(n.Value.PalRef);
        return card.Tip(n.Pal.Name.Value+"   "+n.Gender.Label.Value+"\n"+hint+"\n"+string.Join("\n",n.PassiveSkills.Select(x=>x.Name.Value))+"\nRight-click to find this Pal or view it on the wiki. Use Detailed tree for all skills and IVs.");
    }
}

