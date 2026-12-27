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

internal sealed record Journey(string Name,string Tier,int Minutes,int Power,string Type,int Count,string Unlock,Dictionary<string,double> Drops);
internal sealed record Milestone(string Group,string Name,string Hint,Dictionary<string,int> Cost,string SaveId=null);
internal sealed record Listing(string Shop,string Name,string Currency,int Qty,int Price,bool Pal);
internal sealed record StrategyBook(Journey[] Expeditions,Milestone[] Progress,Listing[] Trades){
    internal static StrategyBook Checked(byte[] bytes){
        var s=JsonSerializer.Deserialize<StrategyBook>(bytes);
        bool Empty(string key)=>string.IsNullOrWhiteSpace(key);
        if(s?.Expeditions is not {Length:>0}||s.Progress is not {Length:>0}||s.Trades is not {Length:>0}||
            s.Expeditions.Any(e=>e==null||Empty(e.Name)||Empty(e.Tier)||e.Minutes<=0||e.Power<=0||e.Count<0||e.Type==null||e.Unlock==null||
                e.Drops==null||e.Drops.Any(k=>Empty(k.Key)||k.Value<0))||
            s.Progress.Any(m=>m==null||Empty(m.Name)||Empty(m.Group)||m.Hint==null||m.Cost==null||m.Cost.Any(k=>Empty(k.Key)||k.Value<=0))||
            s.Trades.Any(t=>t==null||Empty(t.Name)||Empty(t.Currency)||Empty(t.Shop)||t.Price<0||t.Qty<=0))
            throw new InvalidDataException("Review the expedition, milestone and shop tables. The current pack is unchanged.");
        return s;
    }
    internal static readonly Lazy<StrategyBook> Bundled=new(()=>{
        using var s=typeof(StrategyBook).Assembly.GetManifestResourceStream("Meadow.Strategy.json");
        return JsonSerializer.Deserialize<StrategyBook>(s);
    });
}
internal sealed record BreedingQuote(long Normal,long Special,long Gold,string[] Steps,string[] Wild,long Stamp,string[] Implants=null,bool StockChecked=false);
internal sealed record Objective(string Kind,string Id,int Count,string Label,string[] Traits=null,bool Train=false,string[] Owners=null,string[] Moves=null,int Level=80,BreedingQuote Path=null,int WorkJob=-1,bool Alpha=false,string[] HatchMoves=null,bool DirectOnly=false,int ProjectedTrust=0,bool Awaken=false);
internal sealed class Mission {
    public string Id {get;set;}=Guid.NewGuid().ToString("N");
    public string Name {get;set;}
    public List<Objective> Tasks {get;set;}=new();
    public HashSet<string> Checked {get;set;}=new();
}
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

