using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Globalization;
using System.IO;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Input;
using PalCalc.Model;
using static Meadow.UI;
namespace Meadow;

internal partial class Planner {
    StrategyBook Book8=>atlas?.Strategy??StrategyBook.Bundled.Value;
    FieldData priceBook;
    Dictionary<string,FieldCard> goodsByName;
    FieldCard Product(string name){
        if(priceBook!=atlas){
            goodsByName=atlas.Items.GroupBy(x=>Fold(x.Name)).ToDictionary(g=>g.Key,g=>g.First());
            priceBook=atlas;
        }
        return goodsByName.GetValueOrDefault(Fold(name));
    }
    static void Paging(StackPanel panel,int count,int page,int limit,Action<int> jump){
        if(count<=limit)return;
        panel.Add(Buttons(page>0?Small("‹  Back",()=>jump(page-1)):null,
            T($"{page*limit+1:N0} – {Math.Min((page+1)*limit,count):N0}  of  {count:N0}",13,Dim).Sp(5,6,12),
            (page+1)*limit<count?Small("Next  ›",()=>jump(page+1)):null));
    }
    static double YieldScale(double ratio){
        double[] levels=[1,2,3,5,10],yield=[1,1.49,2.19,4,10];
        if(ratio<1)return 0;
        for(int i=1;i<levels.Length;i++)if(ratio<=levels[i])
            return yield[i-1]+(yield[i]-yield[i-1])*(ratio-levels[i-1])/(levels[i]-levels[i-1]);
        return 10;
    }
    static string BriefHours(double hours)=>hours<=0?"now":hours<1?$"{hours*60:N1} min":hours<24?$"{hours:N1} h":$"{hours/24:N1} d";
    static string Commodity(Dictionary<string,int> cost)=>string.Join("   ·   ",cost.Select(x=>$"{x.Key} ×{x.Value:N0}"));
    static FrameworkElement PagerBar(string title,string text,UIElement actions)=>Block(Col(T(title,17,Mint,true,true),Note(text),actions));
}

