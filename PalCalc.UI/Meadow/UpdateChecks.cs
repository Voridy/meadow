#if MEADOW_QA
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
    void Verify9(Action<bool,string> check){
        check(atlas.Strategy!=null&&atlas.Info.Hashes.ContainsKey("strategy.json"),"Strategy tables loaded through pack validation");
        bool rejected=false;
        try{StrategyBook.Checked(Encoding.UTF8.GetBytes("{}"));}catch(InvalidDataException){rejected=true;}
        check(rejected,"Reject a partial strategy replacement");
        check(atlas.HandbookPages.Length>=110&&atlas.HandbookPages.All(p=>p.Note.Length>0&&p.Search!=null)&&atlas.HandbookPages.Select(x=>x.Id).Distinct().Count()==atlas.HandbookPages.Length,"Offline guides have unique searchable keys");
        check(atlas.Pals.SelectMany(c=>c.Drops).All(k=>Product(k)!=null),"Reported drop links resolve to items");
        check(atlas.Strategy.Progress.Count(x=>x.SaveId!=null)==695,"Unique unlock and mission IDs mapped");
        var bag=new SaveStock.PlayerBags();
        bag.VisitString(".SaveData.UnlockedRecipeTechnologyNames","Workbench");
        bag.VisitString(".SaveData.RecordData.PalCaptureCount.Key","BOSS_JetDragon");bag.VisitInt(".SaveData.RecordData.PalCaptureCount.Value",1);
        bag.VisitString(".SaveData.RecordData.PalCaptureCount.Key","IceHorse");bag.VisitInt(".SaveData.RecordData.PalCaptureCount.Value",0);
        bag.VisitString(".SaveData.CompletedQuestArray","old");bag.VisitString(".SaveData.CompletedQuestArray_FullRelease","live");
        check(bag.Unlocks.Contains("Workbench")&&bag.Captures.SetEquals(["JetDragon"])&&bag.Completed.SetEquals(["live"]),"Synthetic player properties distinguish capture, full release and legacy flags");
        var p=new Spot{Id="test",X=0,Y=0,Z=0};var q=new Spot{Id="end",X=3000,Y=0,Z=4000};
        var flight=new Flight(4,6,2,10,10,0,new(){{"end",1}});
        var route=Itinerary.Build(p,[q],1,1,10,0,0,1,false,0,[],null,default,flight);
        check(route.Meters==50&&route.Time==20&&route.Trips[0].Recharge==2&&route.Trips[0].Wait==8,"3D flight includes climb, stamina stop and the next day window");
        check(new Flight().Fly(p,new(){X=3000},10).distance==30,"Missing altitude falls back to map distance");
        var prefs=new AtlasPrefs();prefs.Windows[q.Id]=2;prefs.Found["chest"]=["Flour","Cake"];
        var copy=JsonSerializer.Deserialize<AtlasPrefs>(JsonSerializer.Serialize(prefs));
        check(copy.Found["chest"].Contains("Flour")&&copy.Windows[q.Id]==2,"Chest observations and schedules persist");
        var relic=atlas.Goods["WorldTreeRelic_05"];
        check(relic.Chests.Contains("World Tree Chest")&&atlas.Points.Count(p=>p.Tables.Contains("World Tree Chest"))==38,"Glistening relic links to 38 regional chest pins");
        check(atlas.Habitat[atlas.Pals.First(p=>p.Name=="Jellroy").Id].Where(p=>p.Kind=="Habitats").All(p=>p.Window==2),"Jellroy night rule attached to habitat pins");
        var w=Chances.Interval(0,500);
        check(w.low==0&&w.high>.007&&w.high<.008&&Chances.Interval(500,500).high==1,"Zero hits in 500 keeps a finite Wilson upper bound");
        check(TrainingMath.Credit(1,new(0,false,false,5))==5&&TrainingMath.Credit(1,new(0,false,false,8))==null&&TrainingMath.Credit(0,new(0,false,false,-1))==null,"Only valid partial condensation is deducted");
        var trial=TrialRates(600,3,50,8,100,110,10);
        check(trial.Hunger==100&&trial.San==48&&Math.Abs(trial.Trust.Value-1)<1e-5,"Timed hunger, SAN and controlled Trust test");
        var flows=new List<ProcessLine>{new("Flour",10,new(){{"Wheat",30}}),new("Cake",2,new(){{"Flour",10},{"Egg",16}})};
        var demand=SupplyNetwork.Demand(flows);
        var plan=SupplyNetwork.Simulate(demand,flows,4,new(){{"Wheat",45},{"Egg",100}});
        double Closing(string key)=>plan.Balances.Single(b=>b.Id==key).Future;
        check(Closing("Cake")==3&&Closing("Wheat")==0&&Closing("Egg")==76&&plan.Products.Single(x=>x.Item=="Cake").FirstStop==1.5,"Flour and cake stop together on wheat depletion without spending spare eggs");
        var rest=SupplyNetwork.Simulate(demand.Append(new("Wheat",15,0)),flows,4,new(){{"Egg",64}});
        check(rest.Balances.Single(x=>x.Id=="Cake").Future==4,"Continuous input caps downstream output");
        var zero=SupplyNetwork.Simulate(demand,flows,4,new());
        check(zero.Balances.All(b=>b.Future==0&&b.Made==0),"An empty chain cannot generate a finished product");
        check(Encounters().Where(e=>e.Slab!="").All(e=>RaidHealth(e.Slab,e.Level)==e.HP),"All eleven raid health values reproduced from level, scaling and multipliers");
        check(Timeline([new("A","Fire",100,5,false),new("B","Ice",30,4,false)],2,10)==new Rotation(260,4,2),"Cast lock and cooldown share a timed sequence");
        check(!PassiveCatalog.Legal("JetDragon","Invader")&&PassiveCatalog.Legal("DarkMechaDragon","Invader")&&
            PassiveCatalog.Legal("Anubis","Invader"),"Invader follows ancestry");
        var full=Combat("Dark Dragon",0,0,1,false,false,80,91.5,.8,2);
        check(full.Count==301&&full.All(x=>x.Build.Distinct().Count()==4&&x.Score>0),"Combination search covers all projected species");
        var example=new RunPlan(Book8.Expeditions.First(),[],100000000,100,1,30,1);
        var rate=CalibrateTrip(example,2,10,30);
        check(rate.Hourly==20&&rate.Samples==2&&CalibrateTrip(example,5,0,100).Yield==0,"Observed expeditions retain zero-reward runs");
    }
}
#endif
