using System;
using System.Linq;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using PalCalc.Model;
using PalCalc.UI.ViewModel.Mapped;
using static Meadow.UI;
namespace Meadow;
internal partial class Planner {
    internal Planner(UserControl page,Action close):base(page){
        root.Place(Bar(Row(Btn("←  Back to worlds",close)),T("Manual plan",14,Dim)),Dock.Top);
        root.Add(BuildSouls());
        ShowSouls();
    }
#if MEADOW_QA
    internal long? ManualQuote=>quote?.Additional;
#endif
    static readonly string[] statNames={"HP","Attack","Defense","Work Speed"};
    static readonly string[] tiers={"Small","Medium","Large","Giant"};
    static readonly string[] tint={Mint,Blue,Lilac,Gold};
    readonly TextBox[] inventoryFields=new TextBox[4];
    readonly TextBlock[] rankHints=new TextBlock[4];
    readonly ComboBox[] currentRank=new ComboBox[4],goalRank=new ComboBox[4];
    readonly CheckBox[] enabledStats=new CheckBox[4];
    readonly StackPanel soulReport=Col();
    readonly HashSet<PalInstance> selectedPals=new();
    TextBox palAmount;
    Button manualMode,saveMode;
    StackPanel manualFields,selectedFields;
    TextBlock selectedText;
    ComboBox conversions;
    bool useRoster,suspendSoul;
    SoulPlan quote;
    static FrameworkElement Cells(params FrameworkElement[] items){
        var g=new UniformGrid{Rows=1,Columns=items.Length};
        foreach(var item in items)g.Add(item.Sp(2,0,2,0));
        return g;
    }
    static FrameworkElement Pair(string a,string b,string color=Ink,double size=14){
        var line=new DockPanel();
        line.Place(T(b,size,color,true).Sp(8),Dock.Right);
        line.Add(T(a,size,Ink));return line;
    }
    static string Levels(PalInstance p)=>p.SoulRanks is {Length:4}?string.Join(" / ",p.SoulRanks):"Unknown";
    FrameworkElement BuildSouls(){
        suspendSoul=true;
        var left=Col(Brand("Soul Calculator","Plan enhancements at the Statue of Power",glyphs[Souls]).Sp(0,0,0,19));
        void Mode(bool imported){useRoster=imported;ShowSouls();}
        manualMode=Btn("Manual",()=>Mode(false));saveMode=Btn("From save",()=>Mode(true));
        if(save!=null)left.Add(Cells(manualMode,saveMode));
        else left.Add(T("Manual mode   ·   Open a world to use saved ranks.",13,Dim,false,true));
        palAmount=Edit("1",9,"Number of Pals");palAmount.TextChanged+=(s,e)=>ShowSouls();
        void Increment(int delta){if(!SoulPlan.Number(palAmount.Text,9999,out int n))n=0;palAmount.Text=Math.Clamp(n+delta,1,9999).ToString();}
        var stepper=new DockPanel();
        stepper.Place(IconBtn("\uE738","Decrease Pal count",()=>Increment(-1)).Sp(0,0,6),Dock.Left);
        stepper.Place(IconBtn("\uE710","Increase Pal count",()=>Increment(1)).Sp(6),Dock.Right);
        stepper.Add(palAmount);
        manualFields=Col(Label("Number of Pals").Sp(0,14,0,6),stepper);
        left.Add(manualFields);
        selectedText=T("",14,Ink,true);
        selectedFields=Col(selectedText.Sp(0,14,0,5),Btn("Choose Pals in Finder   →",()=>SelectPage(Finder)));
        left.Add(selectedFields);
        var top=new DockPanel();
        top.Place(Link("Max all",()=>{suspendSoul=true;for(int i=0;i<4;i++){enabledStats[i].IsChecked=true;goalRank[i].SelectedIndex=20;}suspendSoul=false;ShowSouls();}),Dock.Right);
        top.Add(Label("Enhancements"));left.Add(top.Sp(0,10));
        var captions=new DockPanel();
        captions.Place(T("Goal",12,Dim,true).Sp(30,0,26),Dock.Right);
        captions.Place(T("Now",12,Dim,true).Sp(0,0,19),Dock.Right);
        captions.Add(T("Stat",12,Dim,true));left.Add(captions.Sp(2,0,1,5));
        for(int i=0;i<4;i++){
            var d=new DockPanel();
            var ranks=Enumerable.Range(0,21).Select(n=>n.ToString()).ToArray();
            var check=enabledStats[i]=new CheckBox{Template=checkTemplate,Content=T(statNames[i],13,Ink,true),IsChecked=true,VerticalAlignment=VerticalAlignment.Center,VerticalContentAlignment=VerticalAlignment.Center};
            check.Click+=(s,e)=>ShowSouls();
            var end=goalRank[i]=Pick(ranks,20,_=>ShowSouls());end.Width=69;
            var start=currentRank[i]=Pick(ranks,0,_=>ShowSouls());start.Width=69;
            var hint=rankHints[i]=T("",13,Mint,true);hint.Width=69;hint.TextAlignment=TextAlignment.Center;
            d.Place(end,Dock.Right);
            d.Place(T("→",13,Dim).Sp(5,0,5),Dock.Right);
            d.Place(start,Dock.Right);d.Place(hint,Dock.Right);d.Add(check);
            left.Add(d.Sp(0,0,0,6));
        }
        left.Add(Label("Souls on hand").Sp(0,11,0,9));
        var grid=new UniformGrid{Columns=2};
        for(int i=0;i<4;i++){
            var input=inventoryFields[i]=Edit("0",12,tiers[i]+" souls");
            input.TextChanged+=(s,e)=>ShowSouls();
            grid.Add(Col(T(tiers[i],12,tint[i],true).Sp(1,0,0,4),input).Sp(0,0,i%2==0?8:0,9));
        }
        left.Add(grid);
        left.Add(Label("Conversion rules").Sp(0,7,0,6));
        conversions=Pick(new[]{"Combine and crush","Crush only  ·  original"},0,_=>ShowSouls());left.Add(conversions);
        left.Add(Btn("Reset calculator",ResetSouls).Sp(0,13,0,2));
        suspendSoul=false;
        return WorkPanel(left,Scroll(soulReport),361);
    }
    void ResetSouls(){
        suspendSoul=true;useRoster=false;palAmount.Text="1";selectedPals.Clear();conversions.SelectedIndex=0;
        for(int i=0;i<4;i++){enabledStats[i].IsChecked=true;currentRank[i].SelectedIndex=0;goalRank[i].SelectedIndex=20;inventoryFields[i].Text="0";}
        suspendSoul=false;ShowSouls();FilterRoster();
    }
    void ForSouls(PalInstance single=null){
        if(single!=null){
            selectedPals.Clear();
            selectedPals.Add(single);
            FilterRoster();
        }
        useRoster=true;SelectPage(Souls);
    }
    void ShowSouls(){
        if(suspendSoul||conversions==null)return;
        quote=null;soulReport.Children.Clear();
        void Notice(string s){soulReport.Add(Box(T(s,15,Gold,true,true),Side,11,18,Line).Sp(0,15));}
        void StyleMode(Button b,bool selected){
            b.Background=B(selected?"#1F3A32":Card);b.BorderBrush=B(selected?Mint:Line);
            ((TextBlock)b.Content).Foreground=B(selected?Mint:Ink);
        }
        StyleMode(manualMode,!useRoster);StyleMode(saveMode,useRoster);
        selectedFields.Visibility=useRoster?Visibility.Visible:Visibility.Collapsed;
        manualFields.Visibility=useRoster?Visibility.Collapsed:Visibility.Visible;
        selectedText.Text=$"{selectedPals.Count:N0} Pals selected";
        var report=new SoulPlan();
        var inv=new int[4];var end=new int[4];var start=new int[4];
        bool valid=SoulPlan.Number(palAmount.Text,9999,out int count)&&count>0;
        palAmount.BorderBrush=B(valid?Line:Gold);
        bool goodStock=true;
        var unknown=selectedPals.Any(p=>p.SoulRanks is not {Length:4}||p.SoulRanks.Any(n=>n<0||n>20));
        for(int i=0;i<4;i++){
            var v=SoulPlan.Number(inventoryFields[i].Text,999999,out inv[i]);
            inventoryFields[i].BorderBrush=B(v?Line:Gold);goodStock&=v;
            currentRank[i].Visibility=useRoster?Visibility.Collapsed:Visibility.Visible;
            rankHints[i].Visibility=useRoster?Visibility.Visible:Visibility.Collapsed;
            if(useRoster){
                int min=unknown||selectedPals.Count==0?-1:selectedPals.Min(p=>p.SoulRanks[i]);
                int max=min<0?min:selectedPals.Max(p=>p.SoulRanks[i]);
                rankHints[i].Text=min<0?"—":min==max?min.ToString():$"{min}–{max}";
            }
            bool enabled=enabledStats[i].IsChecked==true;
            currentRank[i].IsEnabled=goalRank[i].IsEnabled=enabled;
            start[i]=currentRank[i].SelectedIndex;
            end[i]=enabled?goalRank[i].SelectedIndex:0;
            goalRank[i].ToolTip=$"{statNames[i]} goal   ·   +{3*end[i]}%";
            currentRank[i].ToolTip=$"{statNames[i]} now   ·   +{3*start[i]}%";
        }
        var header=new DockPanel();
        if(save!=null)header.Place(Btn("Pal Finder   →",()=>SelectPage(Finder)),Dock.Right);
        header.Add(T("Soul requirements",23,Ink,true));
        soulReport.Add(header.Sp(0,0,0,14));
        if(!enabledStats.Any(c=>c.IsChecked==true)){Notice("Select at least one stat to plan your upgrades.");return;}
        if(useRoster&&selectedPals.Count==0){Notice("Select Pals in Finder to use their current enhancement ranks. You can also switch to Manual.");return;}
        if(useRoster&&unknown){Notice("A selected Pal has missing or invalid ranks. Refresh the save or use Manual.");return;}
        if(!useRoster&&!valid){Notice("Enter a whole number from 1 to 9,999 for your group.");return;}
        if(!goodStock){Notice("Enter a whole number from 0 to 999,999 for each tier. Use 0 for an empty tier.");return;}
        if(useRoster)foreach(var pal in selectedPals)report.Add(pal.SoulRanks,end);else report.Add(start,end,count);
        report.Solve(inv,conversions.SelectedIndex==0);quote=report;
        var banner=new DockPanel();
        banner.Place(Col(T($"{report.Count:N0} "+(report.Count==1?"Pal":"Pals"),18,Ink,true),
            T($"{report.Upgrades:N0} rank increases",13,Dim).Sp(0,5)).At(HorizontalAlignment.Right),Dock.Right);
        banner.Add(Col(Label("Additional Giant souls to collect"),T(report.Additional.ToString("N0"),33,Mint,true).Sp(0,4),
            T(report.Upgrades==0?"No upgrades needed":report.Additional==0?"Your inventory covers this plan.":"After using the souls on hand",13,Ink,false,true)));
        var hero=Box(banner,Card,15,19,"#2A594D");hero.Background=Grad("#182F40","#1B3E40",5);soulReport.Add(hero);
        soulReport.Add(T("Soul balance",17,Ink,true).Sp(0,19,0,10));
        var list=Col(Cells(Label("Tier"),Label("Direct"),Label("Stock"),Label("Crush"),Label("Left")).Sp(0,0,0,7));
        for(int i=0;i<4;i++){
            list.Add(new Border{Height=1,Background=B(Line)});
            list.Add(Cells(T(tiers[i],14,tint[i],true),T(report.Direct[i].ToString("N0"),14,Ink,true),
                T(inv[i].ToString("N0"),14,Dim),T(report.Crush[i].ToString("N0"),14,Ink),T(report.Left[i].ToString("N0"),14,Mint)).Sp(0,9,0,9));
        }
        soulReport.Add(Box(list,Side,12,14,Line));
        soulReport.Add(T("Crusher order",17,Ink,true).Sp(0,19,0,9));
        var steps=Col();
        void Step(string action,int a,long first,int b,long second){
            int no=steps.Children.Count+1;
            var line=new DockPanel();line.Place(T($"{no}    {action}",13,Dim,true).Sp(0,0,14),Dock.Left);
            line.Add(T($"{first:N0} {tiers[a]}    →    {second:N0} {tiers[b]}",14,tint[b],true,true));
            steps.Add(line.Sp(0,6,0,6));
        }
        for(int i=0;i<3;i++)if(report.Combine[i]>0)Step("Combine",i,report.Combine[i]*2,i+1,report.Combine[i]);
        for(int i=3;i>0;i--)if(report.Crush[i]>0)Step("Crush",i,report.Crush[i],i-1,report.Crush[i]*2);
        if(steps.Children.Count==0)steps.Add(T("No conversions needed.",14,Dim));
        soulReport.Add(Box(steps,Side,12,15,Line));
        var detail=Col();
        var subhead=new DockPanel();
        var subtitle=Label("Goal");subtitle.Width=125;subhead.Place(subtitle.Sp(0,0,5),Dock.Left);
        subhead.Add(Cells(tiers.Select((t,i)=>T(t,12,tint[i],true).At(HorizontalAlignment.Right)).ToArray()));
        detail.Add(subhead.Sp(0,0,0,4));
        for(int i=0;i<4;i++){
            if(enabledStats[i].IsChecked!=true)continue;
            var one=new SoulPlan();var aims=new int[4];aims[i]=end[i];
            if(useRoster)foreach(var p in selectedPals)one.Add(p.SoulRanks,aims);else one.Add(start,aims,count);
            var row=new DockPanel();
            var label=T($"{statNames[i]}   +{3*end[i]}%",13,Ink,true);label.Width=125;
            row.Place(label.Sp(0,0,5),Dock.Left);
            row.Add(Cells(one.Direct.Select((n,j)=>T(n.ToString("N0"),13,tint[j],true).At(HorizontalAlignment.Right).Tip(tiers[j])).ToArray()));
            detail.Add(row.Sp(0,4,0,4));
        }
        soulReport.Add(T("Direct cost per stat",17,Ink,true).Sp(0,18,0,8));
        soulReport.Add(Box(detail,Side,11,15,Line));
        soulReport.Add(T("Direct is the total spent at the Statue. Left includes any new Giants and all conversions. Lower goals never refund ranks.",12.5,Dim,false,true).Sp(1,10));
        if(useRoster){
            soulReport.Add(T("Current ranks   ·   HP / Attack / Defense / Work Speed",15,Ink,true,true).Sp(0,18,0,8));
            foreach(var p in selectedPals.Take(35).ToArray()){
                var d=new DockPanel();
                d.Place(IconBtn("\uE711","Remove from plan",()=>{selectedPals.Remove(p);FilterRoster();ShowSouls();}).Sp(8),Dock.Right);
                d.Place(Img(PalViewModel.Make(p.Pal).Icon,31).Sp(0,0,8),Dock.Left);
                d.Add(Pair(string.IsNullOrWhiteSpace(p.NickName)?p.Pal.Name:p.NickName,Levels(p),Mint,13));
                soulReport.Add(Box(d,Card,9,8,Line).Sp(0,0,0,5));
            }
            if(selectedPals.Count>35)soulReport.Add(T($"Showing 35 of {selectedPals.Count:N0}. All selected Pals are counted. Manage the rest in Finder.",13,Dim,false,true));
        }
    }
}
