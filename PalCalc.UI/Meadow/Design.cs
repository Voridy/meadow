using System.Windows.Media.Imaging;
using System;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Data;
using System.Windows.Shapes;
using System.Collections.Generic;
using System.Windows.Automation;

namespace Meadow;
internal static partial class UI {
    public const string Bg="#1A232D", Side="#10181F", Card="#192731", Line="#283942", Ink="#F2F7FB", Dim="#97ADBF", Mint="#47F887", Gold="#FFCF78", Blue="#92BBFF", Lilac="#C4ADFF";
    static readonly Dictionary<string, SolidColorBrush> colors=new();
    public static SolidColorBrush B(string s){
        if (!colors.TryGetValue(s,out var b)){ b=new SolidColorBrush((Color)ColorConverter.ConvertFromString(s));b.Freeze();colors[s]=b; } return b;
    }
    public static LinearGradientBrush Grad(string a,string b,double angle=45)=>new(B(a).Color,B(b).Color,angle);
    public static T Get<T>(object o,string key)=>o==null?default:(T)o.GetType().GetProperty(key).GetValue(o);
    public static void Set(object o,string key,object val)=>o.GetType().GetProperty(key).SetValue(o,val);
    public static void Do(object o,string name,object arg=null){var c=Get<ICommand>(o,name);if(c!=null && c.CanExecute(arg))c.Execute(arg);}
    public static T Add<T>(this Panel p,T el) where T:UIElement { p.Children.Add(el); return el; }
    public static T Sp<T>(this T el,double l=0,double t=0,double r=0,double b=0) where T:FrameworkElement { el.Margin=new Thickness(l,t,r,b);return el; }
    public static T At<T>(this T el,HorizontalAlignment h=HorizontalAlignment.Left,VerticalAlignment v=VerticalAlignment.Center) where T:FrameworkElement {el.HorizontalAlignment=h; el.VerticalAlignment=v;return el;}
    public static T Tip<T>(this T el,string tooltip) where T:FrameworkElement{ if(!string.IsNullOrWhiteSpace(tooltip)){el.ToolTip=new TextBlock{Text=tooltip,MaxWidth=380,TextWrapping=TextWrapping.Wrap};ToolTipService.SetInitialShowDelay(el,250);if(tooltip.Length>90)ToolTipService.SetShowDuration(el,60000);AutomationProperties.SetName(el,tooltip);}return el;}
    public static T Place<T>(this DockPanel d,T item,Dock side) where T:FrameworkElement{DockPanel.SetDock(item,side);d.Children.Add(item);return item;}
    public static StackPanel Row(params UIElement[] items){var p=new StackPanel{Orientation=Orientation.Horizontal}; foreach(var el in items)if(el!=null)p.Add(el);return p;}
    public static StackPanel Col(params UIElement[] items){var p=new StackPanel();foreach(var el in items)if(el!=null)p.Add(el);return p;}
    public static Grid Split(double left,FrameworkElement l,FrameworkElement r) {
        var g=new Grid();g.ColumnDefinitions.Add(new(){Width=new GridLength(left)});g.ColumnDefinitions.Add(new(){Width=new GridLength(1,GridUnitType.Star)});g.Add(l);Grid.SetColumn(g.Add(r),1);return g;
    }
    public static TextBlock T(string s,double size=14,string color=Ink,bool heavy=false,bool wrap=false)=>new(){Text=s??"",FontSize=size,Foreground=B(color),FontWeight=heavy?FontWeights.SemiBold:FontWeights.Normal,VerticalAlignment=VerticalAlignment.Center,TextTrimming=TextTrimming.CharacterEllipsis,TextWrapping=wrap?TextWrapping.Wrap:TextWrapping.NoWrap};
    public static TextBlock Label(string s)=>T(s.ToUpperInvariant(),11,Dim,true);
    public static TextBlock I(string symbol,double size=16,string color=Dim){var x=T(symbol,size,color); x.FontFamily=new FontFamily("Segoe Fluent Icons, Segoe MDL2 Assets"); return x;}
    public static Border Box(UIElement child,string bg=Side,int radius=12,double pad=0,string edge=null)=> new(){Child=child,Background=B(bg),BorderBrush=B(edge??bg),BorderThickness=new Thickness(edge==null?0:1),CornerRadius=new CornerRadius(radius),Padding=new Thickness(pad),ClipToBounds=true};
    public static Image Img(ImageSource bitmap,double size)=>new(){Source=bitmap,Width=size,Height=size,Stretch=Stretch.Uniform,VerticalAlignment=VerticalAlignment.Center};
    public static ScrollViewer Scroll(UIElement item)=>new(){Content=item,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled,CanContentScroll=false,Focusable=false,Background=Brushes.Transparent};
    static readonly ControlTemplate template=(ControlTemplate)XamlReader.Parse("""
    <ControlTemplate xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation" xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml" TargetType="Button">
     <Grid><Border x:Name="Frame" Background="{TemplateBinding Background}" BorderBrush="{TemplateBinding BorderBrush}" BorderThickness="{TemplateBinding BorderThickness}" CornerRadius="9" Padding="{TemplateBinding Padding}">
     <ContentPresenter HorizontalAlignment="{TemplateBinding HorizontalContentAlignment}" VerticalAlignment="Center" RecognizesAccessKey="False"/></Border>
     <Border CornerRadius="9" x:Name="Glaze" IsHitTestVisible="False"/></Grid>
     <ControlTemplate.Triggers>
      <Trigger Property="IsMouseOver" Value="True"><Setter TargetName="Glaze" Property="Background" Value="#12FFFFFF"/><Setter TargetName="Frame" Property="BorderBrush" Value="#47F887"/></Trigger>
      <Trigger Property="IsKeyboardFocused" Value="True"><Setter TargetName="Glaze" Property="BorderBrush" Value="#92BBFF"/><Setter TargetName="Glaze" Property="BorderThickness" Value="2"/></Trigger>
      <Trigger Property="IsPressed" Value="True"><Setter TargetName="Glaze" Property="Background" Value="#26000000"/></Trigger>
      <Trigger Property="IsEnabled" Value="False"><Setter Property="Opacity" Value=".48"/></Trigger>
     </ControlTemplate.Triggers>
    </ControlTemplate>
    """);
    public static Button Btn(object content,Action click=null,string bg=Card,string edge=Line,int pad=13,int height=37){
        var btn=new Button{Template=template,Foreground=B(bg==Mint?Bg:Ink),Content=content is string s ? T(s,13.5,bg==Mint?Bg:Ink,true):content,Background=B(bg),BorderThickness=new Thickness(1),BorderBrush=B(edge??bg),Padding=new Thickness(pad,0,pad,0),VerticalContentAlignment=VerticalAlignment.Center,HorizontalContentAlignment=HorizontalAlignment.Center,Cursor=Cursors.Hand,FocusVisualStyle=null};
        if(height>0)btn.Height=height;
        if(click!=null)btn.Click+=(s,e)=>click();
        if(content is string a) AutomationProperties.SetName(btn,a);
        return btn;
    }
    public static Button IconBtn(string icon,string help,Action click)=>Btn(I(icon,15,Ink),click,Card,Line,10,35).Tip(help);
    public static Button Link(string name,Action click)=>Btn(name,click,"Transparent",null,8,32);
    public static TextBox Field(string hint,Action<string> filter,out Border frame){
        var edit=new TextBox{Style=null,Background=Brushes.Transparent,BorderThickness=new Thickness(0),Foreground=B(Ink),CaretBrush=B(Mint),FontSize=14,VerticalContentAlignment=VerticalAlignment.Center,Padding=new Thickness(0),FocusVisualStyle=null};
        var water=T(hint,14,Dim);water.IsHitTestVisible=false;var grid=new Grid();grid.Add(water);grid.Add(edit);
        var d=new DockPanel();d.Place(I("\uE721",15,Dim).Sp(12,0,10),Dock.Left);
        var clear=d.Place(IconBtn("\uE711","Clear search",()=>edit.Clear()).Sp(0,0,3),Dock.Right);
        clear.Visibility=Visibility.Collapsed;d.Add(grid);
        var f=frame=Box(d,Bg,9,0,Line);f.Height=42;
        edit.TextChanged+=(s,e)=>{water.Visibility=edit.Text.Length==0?Visibility.Visible:Visibility.Collapsed;clear.Visibility=edit.Text.Length==0?Visibility.Collapsed:Visibility.Visible;filter(edit.Text.Trim());};
        edit.GotKeyboardFocus+=(s,e)=>f.BorderBrush=B(Mint);edit.LostKeyboardFocus+=(s,e)=>f.BorderBrush=B(Line);
        AutomationProperties.SetName(edit,hint);
        return edit;
    }
    public static FrameworkElement Badge(PalCalc.UI.ViewModel.Mapped.PassiveSkillViewModel sk,int size){try{return Img(sk.RankIcon,size);}catch(KeyNotFoundException){return I("\uE735",size,Rank(sk.Rank));}}
    public static string Rank(int rank)=>rank>=4?Mint:rank==3?Gold:rank<0?"#FF959D":rank==2?Blue:Ink;
    public static FrameworkElement Logo(){
        var c=new Canvas{Width=34,Height=34};
        c.Add(new Path{Data=Geometry.Parse("M 8 10 L 8 15 Q8 18 12 18 L22 18 Q26 18 26 14 L26 10 M17 18 L17 24"),Stroke=B(Mint),StrokeThickness=2.6});
        foreach(var pt in new[]{(8,8),(26,8),(17,26)}){var o=c.Add(new Ellipse{Width=9,Height=9,StrokeThickness=2.4,Stroke=B(pt.Item1==17?Gold:Mint),Fill=B(Side)});Canvas.SetLeft(o,pt.Item1-4.5);Canvas.SetTop(o,pt.Item2-4.5);}
        return Row(c,T("Meadow",20,Ink,true).Sp(7),T(" /  PalCalc",14,Dim).Sp(7,3)).At();
    }
    public static DockPanel Bar(FrameworkElement actions,UIElement mid=null){
        var h=new DockPanel{Height=66,Background=B(Side)};h.Place(Logo().Sp(21,0,26),Dock.Left);h.Place(actions.Sp(10,0,20),Dock.Right);h.Add(mid??new Grid());return h;
    }
    public static T Bind<T>(this T el,DependencyProperty prop,string path,object source=null,bool two=false) where T:FrameworkElement{
        var b=new Binding(path){Mode=two?BindingMode.TwoWay:BindingMode.OneWay};if(source!=null)b.Source=source;el.SetBinding(prop,b);return el;
    }
    public static string Fold(string s)=>TextKey.Fold(s);
    [System.Diagnostics.Conditional("MEADOW_QA")]
    public static void Shot(FrameworkElement host,string name){
        host.UpdateLayout();
        var bm=new RenderTargetBitmap((int)host.ActualWidth,(int)host.ActualHeight,96,96,PixelFormats.Pbgra32);bm.Render(host);var enc=new PngBitmapEncoder();enc.Frames.Add(BitmapFrame.Create(bm));using var stream=System.IO.File.Create(name+".png");enc.Save(stream);
    }
}


