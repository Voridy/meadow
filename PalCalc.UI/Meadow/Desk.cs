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
    string currentPlanKey;
    string[] plannedBuild;
    string plannedSpecies;
    int plannedJob=-1, plannedTrust=10;
    JobPick workerQuote;
    string warehouseFocus="";
    int chosenJob;
    List<JobPick> crew=new();
    void LoadDesk(){
        string selection=save==null?"offline":string.Join(";",src.SerializedSelectionIds.Order());
        string path="data/desk-"+Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(Encoding.UTF8.GetBytes(bookPath+selection)))[..24]+".json";
        pendingCrew?.Cancel();pendingBattle?.Cancel();
        crew.Clear();supportSeats=[];workerQuote=null;
        if(deskFile==path)return;
        deskFile=path;desk=Desk.Read(path);lastDeskPath=lastDeskPayload=null;
        currentPlanKey=null;plannedBuild=null;plannedSpecies=null;plannedJob=-1;plannedTrust=10;warehouseFocus="";jobFocus="";activeMission="";
        for(int i=BoxTab;i<=GoalsTab;i++){
            paint.Remove(i);
            if(views[i] is Border b)b.Child=null;
        }
    }
    void TakeSample(){
        if(desk.Guard.ReadOnly||storeData==null||storeData.Modified==default||storeData.Bins.Count==0)return;
        var time=storeData.Modified.ToUniversalTime();
        var last=desk.History.LastOrDefault();
        if(last!=null&&last.Time>=time)return;
        desk.History.Add(new(time,new(available,FieldData.CI)));
        desk.History=desk.History.TakeLast(24).ToList();PersistDesk();
    }
    static string KeyOf(PalInstance p)=>p?.PalInstanceId is {} k?$"{p.ExternalStorageContainerId}/{k.PlayerUId:N}/{k.InstanceId:N}":"";
    Training Meta(PalInstance p)=>p?.ExternalStorageContainerId==null&&p?.PalInstanceId is {} id?storeData?.Details.GetValueOrDefault(id.InstanceId):null;
    static string Species(PalInstance p)=>p.Pal.InternalName;
    static string[] Skills(PalInstance p)=>(p?.PassiveSkills??[]).Select(x=>x.Name??x.InternalName).ToArray();
    static int Stars(PalInstance p)=>Math.Clamp((p?.Rank??1)-1,0,4);
    static int[] Ivs(PalInstance p)=>p==null?[0,0,0]:[p.IV_HP,p.IV_Attack,p.IV_Defense];
    static bool Whole(string s,int min,int max,out int n)=>int.TryParse(s,NumberStyles.None,CultureInfo.InvariantCulture,out n)&&n>=min&&n<=max;
    static double Num(string raw,double low,double high,string label){
        if(!double.TryParse(raw.Trim(),NumberStyles.AllowDecimalPoint|NumberStyles.AllowLeadingSign,CultureInfo.InvariantCulture,out var x)||!double.IsFinite(x)||x<low||x>high)
            throw new ArgumentException($"{label} must be {low}–{high}.");
        return x;
    }
    static int Integer(string raw,int low,int high,string label)=>Whole(raw.Trim(),low,high,out int n)?n:throw new ArgumentException($"{label} must be a whole number from {low} to {high}.");
    static string Fmt(double x)=>x.ToString("0.####",CultureInfo.InvariantCulture);
    static FrameworkElement Banner(string name,string text,string color=Mint)=>Block(Col(T(name,21,color,true,true),Note(text,Ink,13.5)));
    static FrameworkElement Gauge(double fraction,string color=Mint){
        var track=new Grid{Height=5,Background=B(Line)};
        track.ColumnDefinitions.Add(new(){Width=new GridLength(Math.Clamp(fraction,0,1),GridUnitType.Star)});
        track.ColumnDefinitions.Add(new(){Width=new GridLength(1-Math.Clamp(fraction,0,1),GridUnitType.Star)});
        track.Add(new Border{Background=B(color),CornerRadius=new CornerRadius(2)});return track.Sp(0,6,0,8);
    }
    static StackPanel TitleBar(string title,string note)=>Col(T(title,22,Ink,true,true),Note(note));
    static WrapPanel Buttons(params UIElement[] buttons){
        var wrap=new WrapPanel();foreach(var b in buttons)if(b!=null)wrap.Add(b);return wrap;
    }
    static string[] Modes(string first,IEnumerable<string> next)=>new[]{first}.Concat(next).ToArray();
    static ComboBox DropList(string[] values,string selected,Action<string> changed)=>Pick(values,Math.Max(0,Array.IndexOf(values,selected)),i=>changed(values[i]));
    string SavedOpt(string key,string fallback)=>desk.Options.GetValueOrDefault(key)??fallback;
    void SaveOpt(string key,string value){if(desk.Options.GetValueOrDefault(key)!=value){desk.Options[key]=value;PersistDesk();}}
    static readonly string[] handbooks={"EmitFlame","Watering","Seeding","GenerateElectricity","Handcraft","Collection","Deforest","Mining","ProductMedicine","Cool","Transport","MonsterFarm"};
    static string BookId(int job)=>"WorkSuitability_AddTicket_"+handbooks[job];
    Dictionary<string,PassiveSkill> traitDB;
    Dictionary<string,PassiveSkill> Traits=>traitDB??=PalDB.LoadEmbedded().StandardPassiveSkills.Where(p=>!string.IsNullOrEmpty(p.Name)).GroupBy(p=>Fold(p.Name)).ToDictionary(g=>g.Key,g=>g.First());
    void QuoteWorker(JobPick pick)=>GoUpgrade(pick.Pal,pick.Build,pick.Card.Id,pick);
    void GoUpgrade(PalInstance p,string[] build=null,string code=null,JobPick quoteFrom=null,int job=-1,int trust=10){
        if(p!=null&&!roster.Any(r=>KeyOf(r.Pal)==KeyOf(p)&&KeyOf(p)!=""))return;
        workerQuote=quoteFrom;plannedJob=quoteFrom?.Job??job;plannedTrust=Math.Clamp(trust,0,10);
        currentPlanKey=p==null?null:KeyOf(p);plannedBuild=build;plannedSpecies=p!=null?Species(p):code;
        paint.Remove(UpgradeTab);SelectPage(UpgradeTab);
    }
    void ViewStock(string id){if(atlas.Goods.TryGetValue(id,out var c))Open(c);else Go(Items,id);}
    FrameworkElement PalHead(FieldCard c,string title,string note){
        var d=new DockPanel();
        if(c!=null&&Portrait(c,60) is {} pic)d.Place(pic.Sp(0,0,11),Dock.Left);
        d.Add(Col(T(title,19,Ink,true,true),Note(note,Mint)));return d;
    }
}

