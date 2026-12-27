using System;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Input;
using System.Collections.Generic;
using static Meadow.UI;
namespace Meadow;

internal sealed class OfflineMap:FrameworkElement {
    internal Spot[] Points=[];
    internal Spot Selected;
    internal HashSet<string> Visited=new();
    internal List<Leg> PathLines=new();
    internal string World="palpagos";
    internal Action<Spot> PickSpot,AddPin;
    internal Action<string> Position;
    readonly Dictionary<string,BitmapImage> maps=new();
    readonly List<(Point point,Spot spot)> hits=new();
    double zoom=1,u=.5,v=.5;
    double side=>Math.Max(1,Math.Min(ActualHeight,ActualWidth)*zoom);
    double span=>World=="worldtree"?341797:1448800;
    double west=>World=="worldtree"?-818197:-724400;
    double north=>World=="worldtree"?689148.5:349400;
    Point start,last;
    bool drag;
    internal OfflineMap(){
        ClipToBounds=true;Cursor=Cursors.Hand;
        MouseWheel+=(s,e)=>{Zoom(e.Delta>0?1.45:1/1.45,e.GetPosition(this));e.Handled=true;};
        MouseLeftButtonDown+=(s,e)=>{start=last=e.GetPosition(this);drag=false;CaptureMouse();};
        MouseLeftButtonUp+=(s,e)=>{
            ReleaseMouseCapture();
            if(!drag&&Nearest(e.GetPosition(this)) is Spot p)PickSpot?.Invoke(p);
        };
        MouseRightButtonUp+=(s,e)=>{
            var p=AtMouse(e.GetPosition(this));
            if(p.X>=north-span&&p.X<=north&&p.Y>=west&&p.Y<=west+span)AddPin?.Invoke(p);
        };
        MouseMove+=(s,e)=>{
            var p=e.GetPosition(this);
            if(IsMouseCaptured&&e.LeftButton==MouseButtonState.Pressed){
                if((p-start).Length>3)drag=true;
                if(drag){u=Math.Clamp(u-(p.X-last.X)/side,0,1);v=Math.Clamp(v-(p.Y-last.Y)/side,0,1);InvalidateVisual();}
                last=p;
            }
            var a=AtMouse(p);var hit=Nearest(p);
            Position?.Invoke($"{a.East:F1}, {a.North:F1}"+(hit==null?"":"    /    "+hit.Name));
        };
    }
    Spot Nearest(Point pt){
        double dist=180;Spot found=null;
        foreach(var h in hits){
            double d=(pt-h.point).LengthSquared;
            if(d<=dist){dist=d;found=h.spot;}
        }
        return found;
    }
    Spot AtMouse(Point p)=>new(){Id="pin-"+Guid.NewGuid().ToString("N"),Kind="My pins",World=World,
        Y=west+(u+(p.X-ActualWidth/2)/side)*span,X=north-(v+(p.Y-ActualHeight/2)/side)*span};
    Point Screen(Spot p)=>new(ActualWidth/2+side*((p.Y-west)/span-u),ActualHeight/2+side*((north-p.X)/span-v));
    internal void Center(Spot p=null,double scale=10){
        if(p!=null)World=p.World;
        u=p==null?.5:(p.Y-west)/span;v=p==null?.5:(north-p.X)/span;zoom=p==null?1:scale;InvalidateVisual();
    }
    internal void Zoom(double multiplier,Point? at=null){
        var pos=at??new Point(ActualWidth/2,ActualHeight/2);
        double old=side;zoom=Math.Clamp(zoom*multiplier,1,1024);
        u=Math.Clamp(u+(pos.X-ActualWidth/2)*(1/old-1/side),0,1);
        v=Math.Clamp(v+(pos.Y-ActualHeight/2)*(1/old-1/side),0,1);InvalidateVisual();
    }
    static string Color(Spot p)=>p.Kind switch{
        "Habitats"=>p.Aura?Gold:Lilac,"Base storage"=>Mint,"Bases"=>Gold,"My pins"=>Ink,"Bounty Targets"=>"#FF907E",
        "Fast Travel"=>Blue,"Alpha Pals"=>"#FB88B5","Chest"=>Gold,"Pal Effigy"=>"#70E9FF",_=>"#76EDBB"};
    protected override void OnRender(DrawingContext dc){
        base.OnRender(dc);
        dc.DrawRectangle(B("#0A161F"),null,new Rect(RenderSize));
        hits.Clear();
        if(ActualWidth<1||ActualHeight<1)return;
        if(!maps.TryGetValue(World,out var bitmap)){
            var path=Path.Combine(AppContext.BaseDirectory,World=="worldtree"?"wori.jpg":"pali.jpg");
            try{
                bitmap=new BitmapImage();bitmap.BeginInit();bitmap.CacheOption=BitmapCacheOption.OnLoad;
                bitmap.UriSource=new Uri(path);bitmap.EndInit();bitmap.Freeze();
            }catch(Exception){bitmap=null;Position?.Invoke("Missing map background. Check extraction.");}
            maps[World]=bitmap;
        }
        var r=new Rect(ActualWidth/2-side*u,ActualHeight/2-side*v,side,side);
        if(bitmap!=null)dc.DrawImage(bitmap,r);
        // At base scale a survey grid is more useful than terrain pixels.
        double five=500*side/span;
        if(five>21&&Points.Any(p=>p.Kind=="Bases")){
            var baseAt=Points.Where(p=>p.Kind=="Bases").MinBy(p=>(Screen(p)-new Point(ActualWidth/2,ActualHeight/2)).LengthSquared);
            var origin=Screen(baseAt);
            dc.PushOpacity(.78);dc.DrawRectangle(B(Side),null,new Rect(RenderSize));dc.Pop();
            var fine=new Pen(B("#365163"),.8);
            for(double x=origin.X%five;x<ActualWidth;x+=five)dc.DrawLine(fine,new(x,0),new(x,ActualHeight));
            for(double y=origin.Y%five;y<ActualHeight;y+=five)dc.DrawLine(fine,new(0,y),new(ActualWidth,y));
            var label=new FormattedText("N ↑    /    5 m grid    /    gold = center",System.Globalization.CultureInfo.InvariantCulture,FlowDirection.LeftToRight,new Typeface("Segoe UI"),12,B(Ink),VisualTreeHelper.GetDpi(this).PixelsPerDip);
            dc.DrawText(label,new Point(12,10));
        }
        var occupied=new HashSet<(int,int)>();
        var edge=new Pen(B(Side),1.2);
        void Mark(Spot p,bool selected=false){
            var pos=Screen(p);
            if(pos.X< -12||pos.Y< -12||pos.X>ActualWidth+12||pos.Y>ActualHeight+12)return;
            if(!selected&&Points.Length>350&&!occupied.Add(((int)(pos.X/9),(int)(pos.Y/9))))return;
            hits.Add((pos,p));var color=B(Visited.Contains(p.Id)?Dim:Color(p));
            if(p.Radius>0&&(selected||Points.Length<130)){
                var rad=p.Radius/span*side;
                dc.PushOpacity(.19);dc.DrawEllipse(color,null,pos,rad,rad);dc.Pop();
                dc.PushOpacity(.55);dc.DrawEllipse(null,new Pen(color,1),pos,rad,rad);dc.Pop();
            }
            var size=selected?6.5:Points.Length>350?3.2:4.6;
            dc.DrawEllipse(color,edge,pos,size,size);
            if(selected)dc.DrawEllipse(null,new Pen(B(Ink),2.1),pos,10,10);
        }
        foreach(var p in Points)Mark(p);
        var pathPen=new Pen(B(Mint),2.8);var warpPen=new Pen(B(Blue),2){DashStyle=DashStyles.Dash};
        foreach(var l in PathLines){
            if(l.From.World!=World)continue;
            var a=Screen(l.From);var b=Screen(l.To);
            if(l.Via==null)dc.DrawLine(pathPen,a,b);
            else{var m=Screen(l.Via);var n=Screen(l.Landing);dc.DrawLine(pathPen,a,m);dc.DrawLine(warpPen,m,n);dc.DrawLine(pathPen,n,b);}
        }
        int step=0;
        foreach(var l in PathLines){
            if(l.To.World!=World)continue;
            var b=Screen(l.To);
            hits.Add((b,l.To));dc.DrawEllipse(B(Side),pathPen,b,11,11);
            var label=new FormattedText((++step).ToString(),System.Globalization.CultureInfo.InvariantCulture,FlowDirection.LeftToRight,new Typeface("Segoe UI"),11,B(Ink),VisualTreeHelper.GetDpi(this).PixelsPerDip);
            dc.DrawText(label,new Point(b.X-label.Width/2,b.Y-label.Height/2));
        }
        if(Selected!=null&&Selected.World==World)Mark(Selected,true);
    }
}
