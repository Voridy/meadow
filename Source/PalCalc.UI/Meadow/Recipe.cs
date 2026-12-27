using System;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using static Meadow.UI;
namespace Meadow;

internal static partial class UI {
    public static FrameworkElement Brand(string title="Breeding Path",string sub="Shortest route from your Pals to your target",string icon="\uE8D4"){
        var head=new DockPanel();
        head.Place(I(icon,25,Mint).Sp(0,0,11),Dock.Left);
        head.Add(Col(Row(T("Palworld ",16,Ink,true),T(title,16,Mint,true)),T(sub,11.3,Dim).Sp(0,2)));
        return head;
    }
    public static FrameworkElement Slots(string left,string right,Image image,Action mine,Action target,bool source,bool end,string label){
        var row=new Grid();foreach(int width in new[]{147,34,147})row.ColumnDefinitions.Add(new(){Width=new GridLength(width)});
        var arrow=T("\u2192",20,Ink,true).At(HorizontalAlignment.Center);Grid.SetColumn(arrow,1);row.Add(arrow);
        void Slot(string name,string sub,Image pic,Action tap,bool active,int col){
            var accent=col==0?Mint:Gold;
            var line=Col();
            var mark=Box(pic!=null?(UIElement)pic:T("+",20,Mint,true).At(HorizontalAlignment.Center),Bg,21,0,pic!=null?accent:Line).At(HorizontalAlignment.Center);
            mark.Height=mark.Width=pic==null?36:40;line.Add(mark);
            var text=T(name,12.5,active||pic!=null?Ink:"#B6C1CA",true).Sp(0,5);text.TextAlignment=TextAlignment.Center;line.Add(text);
            var detail=T(sub,9.5,active?accent:Dim,true).Sp(0,4);detail.TextAlignment=TextAlignment.Center;line.Add(detail);
            var button=Btn(line,tap,active?(col==0?"#142F29":"#292C21"):Side,active?accent:Line,4,96);
            button.HorizontalContentAlignment=HorizontalAlignment.Stretch;Grid.SetColumn(button,col);row.Add(button).Tip(name);
        }
        Slot(left,label,null,mine,source,0);Slot(right,"TARGET",image,target,end,2);return row;
    }
}
