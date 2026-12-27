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
    void TestV6(Action<bool,string> check,Action<string> shot){
        var layoutFile="data/meadow-tabs.json";
        string savedLayout=File.Exists(layoutFile)?File.ReadAllText(layoutFile):null;
        try{
            var legacy=new LayoutPrefs{Order=Enumerable.Range(0,12).Reverse().ToArray(),Icons=new int[12],
                Names=Enumerable.Range(0,12).Select(j=>"Old "+j).ToArray(),Hidden=new bool[12],Last=6,Startup=12};
            legacy.Hidden[3]=true;
            File.WriteAllText(layoutFile,JsonSerializer.Serialize(legacy));
            var parsed=LayoutPrefs.Load();
            check(parsed.Order.Take(12).SequenceEqual(legacy.Order)&&parsed.Hidden[3]&&parsed.Names[4]=="Old 4"&&parsed.Startup==22&&parsed.Last==6&&
                parsed.Order.Distinct().Count()==22,"Upgrade keeps prior tab names, order, visibility and resume behavior");
            var prior=new LayoutPrefs{Order=Enumerable.Range(0,17).Reverse().ToArray(),Icons=new int[17],
                Names=Enumerable.Range(0,17).Select(j=>"Tool "+j).ToArray(),Hidden=new bool[17],Last=16,Startup=17};
            prior.Hidden[11]=true;
            File.WriteAllText(layoutFile,JsonSerializer.Serialize(prior));
            var expanded=LayoutPrefs.Load();
            check(expanded.Order.Take(17).SequenceEqual(prior.Order)&&expanded.Last==16&&expanded.Startup==22&&expanded.Names[16]=="Tool 16"&&
                expanded.Hidden[11]&&expanded.Order.Skip(17).Order().SequenceEqual(Enumerable.Range(17,5)),"6.0 migration preserves all 17 prior positions and appends 5 tools");
        }finally{if(savedLayout!=null)File.WriteAllText(layoutFile,savedLayout);else File.Delete(layoutFile);}
        var all=AnalyzeBox();var now=DateTime.UtcNow;
        check(all.Count==roster.Count&&all.Count>0&&all.Any(x=>Meta(x.Row.Pal)!=null),"Selected roster links to training records");
        check(storeData.Details.Values.Any(t=>t.Points>0)&&storeData.Details.Values.Any(t=>t.Favorite),"Trust and favorite flags parsed");
        var loose=all.Where(r=>r.Reasons.Length==0).Select(x=>x.Row.Pal).ToArray();
        check(loose.All(p=>Meta(p) is {Favorite:false,Lucky:false,Points:<6000}&&p.Location.Type==LocationType.Palbox&&!p.IsOnExpedition&&Stars(p)==0&&p.IsAlpha!=true&&Ivs(p).Max()<90),"Condensation review excludes favorites, active Pals and high IVs");
        var point=loose.FirstOrDefault()??all[0].Row.Pal;
        desk.Keep.Add(KeyOf(point));
        check(AnalyzeBox().Any(r=>KeyOf(r.Row.Pal)==KeyOf(point)&&r.Reasons.Contains("pinned")),"Review pin survives recomputation");
        desk.Keep.Remove(KeyOf(point));
        check(Chances.Create(false,true,true,1,.6,1).Radiant==0&&Chances.Create(true,false,false,0,.6,1).Radiant==0,"Facility and eligibility gates");
        var p=Chances.Create(true,true,true,1,.6,5d/265);
        check(Math.Abs(p.Target-.03*5/265)<1e-10&&Math.Abs(p.Mutation-.05)<1e-10,"Nested conditional egg rates");
        check(Chances.Hit(0,40)==0&&Chances.Hit(1,2)==1&&double.IsPositiveInfinity(Chances.Attempts(0,.5))&&Chances.Attempts(.5,.75)==2,"Zero, certain and median trial bounds");
        check(!Chances.Valid(20,1,2,0)&&Chances.Valid(20,2,1,1)&&!Chances.Valid(20,2,1,2),"Batch subsets cannot exceed totals");
        check(TrainingMath.Need(0,4)==48&&TrainingMath.Need(2,4,4)==32&&TrainingMath.Need(4,4)==0,"Condensation totals and partial copies");
        check(TrainingMath.Fruit(99,100)==1&&TrainingMath.Fruit(70,100)==3&&TrainingMath.Fruit(100,80)==0,"Fruit rounding and no refunds");
        check(TrainingMath.Rank(5999)==0&&TrainingMath.Rank(6000)==1&&TrainingMath.Rank(199999)==9&&TrainingMath.Rank(200000)==10,"Trust thresholds");
        check(fruitIds.Concat(soulIds).Concat(Enumerable.Range(0,12).Select(BookId)).Append("AffectionFruit_01").Append("AffectionFruit_02").All(k=>atlas.Goods.ContainsKey(k)),"All upgrade items resolve to the offline catalog");
        var cfg=new WorkSettings();var engine=Engine(cfg);var partners=AvailablePartners(cfg);
        check(Meal.Read(atlas.Goods["Hamburger_2"])==new Meal(162,20,50,0,25,600),"Meal nutrition, SAN and timed bonuses decoded");
        var free=Unlimited();
        for(int j=0;j<12;j++){
            var list=Workers(j,cfg,engine,partners,true);
            check(list.Count==atlas.Pals.Count(c=>Base(c,j)>0)+(j is 4 or 7?1:0)&&list.Select(r=>r.Key).Distinct().Count()==list.Count&&list.Zip(list.Skip(1)).All(z=>z.First.E.Output>=z.Second.E.Output)&&list.All(x=>x.E.Level==10&&x.Build.Distinct().Count()==4&&x.E.Active>=0&&x.E.Active<=1&&double.IsFinite(x.E.Output)),"Complete max ranking for "+jobLabels[j]);
            foreach(var x in list){
                if(!x.Build.All(n=>Traits.ContainsKey(Fold(n))))throw new Exception("Unresolved build for "+x.Card.Name+" "+string.Join(",",x.Build));
                for(int i=0;i<4;i++){
                    var alt=engine.Alternatives(x,i,free);
                    if(alt.Length!=3||alt.Any(t=>free.Contains(Fold(t))||x.Build.Contains(t)))throw new Exception("Alternatives for "+x.Card.Name);
                }
            }
        }
        check(true,"All four slots offer three replacements, excluding selected traits and reusable implants");
        var roy=Workers(1,cfg,engine,partners,true)[0];var solo=Workers(1,cfg,engine,partners,false).Single(x=>x.Card.Id==roy.Card.Id);
        check(roy.Card.Name=="Jellroy"&&roy.Helpers.SequenceEqual(["Jelliette"])&&Math.Abs(roy.E.Output/solo.E.Output-2.2)<1e-8,"Watering pair, exact four-star skill and bonus switch");
        CheckWorkerRanks(check);
        var natural=new WorkSettings{Maximize=false};var fire=Workers(0,natural,Engine(natural),AvailablePartners(natural),false);
        check(fire[0].Card.Name=="Renjishi"&&fire[0].Natural==8,"Natural Kindling orders base suitability first");
        var fast=solo with{Natural=1,E=solo.E with{Motion=2000}};
        var slow=solo with{Natural=5,E=solo.E with{Motion=50}};
        check(WorkEngine.Sort([slow,fast],true).First()==fast&&WorkEngine.Sort([slow,fast],false).First()==slow&&
            WorkEngine.Sort([fast,slow with{E=slow.E with{Output=fast.E.Output+1}}],true).First().Natural==5,"Movement breaks ties before native level only in Min/Max");
        var carry=Workers(10,cfg,engine,partners,true)[0].Input;
        check(engine.Predict(carry,default).Output==engine.Predict(carry,new TraitEffect("Test",Speed:90)).Output,"Carrying ignores work speed");
        var ordinary=roy.Input with{Awake=false};
        check(engine.Predict(ordinary,default).Active<engine.Predict(ordinary,new TraitEffect("Test",Night:true)).Active,"Insomnia and natural night operation");
        var hard=new WorkSettings{Seconds=160,San=500};var longWalk=Engine(hard);
        check(longWalk.Predict(roy.Input,default).Active<engine.Predict(roy.Input,default).Active&&longWalk.Predict(roy.Input,new TraitEffect("Test",San:-50)).Active>longWalk.Predict(roy.Input,default).Active,"Food distance and SAN recovery change uptime");
        cfg.Limit=1;var single=new int[12];single[1]=1;
        var one=MakeCrew(cfg,single,out var spare);
        check(one.Count==1&&spare.Length==0&&one[0].Helpers.Length==0,"One slot has no imaginary helper");
        cfg.Limit=2;var duo=MakeCrew(cfg,single,out spare);
        check(duo[0].Card.Name=="Jellroy"&&spare.SequenceEqual(["Jelliette"]),"Shared support consumes a real slot");
        single[1]=2;
        var pair=MakeCrew(cfg,single,out spare);
        check(pair.Count==2&&pair.Select(x=>x.Card.Name).Order().SequenceEqual(["Jelliette","Jellroy"])&&spare.Length==0,"Two working jellies support each other on a full base");
        var ancient=new WorkSettings{Facility=4};
        var ancientKindling=Workers(0,ancient,Engine(ancient),partners,false).First();
        var regular=Workers(0,new(),Engine(new()),partners,false).First();
        check(Math.Abs(ancientKindling.E.Output/regular.E.Output-6)<1e-7,"Ancient Kitchen facility modifier");
        check(Workers(4,ancient,Engine(ancient),partners,true).Single(r=>r.Label=="Sekhmet").Input.Boost==0,"Ancient Kitchen excludes regular Sekhmet’s workshop specialty");
        int[] demand=[4,5,3,3,5,4,4,4,3,3,8,4];
        cfg.Scope=1;cfg.Limit=50;
        var real=MakeCrew(cfg,demand,out spare);
        check(real.Count>0&&real.Count+spare.Length<=50&&real.DistinctBy(x=>x.Key).Count()==real.Count&&real.All(r=>roster.Any(q=>ReferenceEquals(q.Pal,r.Pal))),"50-slot assignment has no duplicated or out-of-scope workers");
        check(real.All(r=>r.Helpers.All(n=>spare.Contains(n)||real.Any(t=>t.Card.Name==n))),"Every applied support is present");
        check(real.All(r=>r.E.Level==Math.Min(10,roster.First(x=>x.Pal==r.Pal).Estimated[r.Job]+r.Input.Plus)),"Current projections agree with Finder");
        cfg.Scope=2;
        var projected=Workers(1,cfg,Engine(cfg),AvailablePartners(cfg),true);
        check(projected.Count>0&&projected.All(x=>x.Pal!=null&&x.E.Level==10),"Projected roster keeps the exact imported individuals");
        check(Forecast.Demand([new("A",2,50,50),new("B",1,500,100)])==(550d,600d),"Average and simultaneous loads");
        var chain=Forecast.Model([new("Flour",50,80),new("Flour",0,20),new("Egg",40,2)],4,new(){{"Flour",150}});
        check(chain[0].Id=="Flour"&&chain[0].Empty==3&&chain[0].Future==-50&&double.IsInfinity(chain[1].Empty),"Supply aggregation, stockout order and projected gap");
        var start=new Snapshot(now.AddHours(-2),new(){{"Egg",20},{"Flour",10}});
        var end=new Snapshot(now,new(){{"Flour",50}});
        check(Forecast.Changes(start,end,2).Select(x=>x.Net).SequenceEqual([-10d,20d])&&Forecast.Changes(end,end,1).Count==0,"Timed changes include depleted stacks and reject duplicate timestamps");
        var previous=desk.History.Count;TakeSample();check(previous>0&&previous==desk.History.Count,"Repeat scans do not inflate history");
        var old=desk;var path=deskFile;
        deskFile="data/regression-desk.json";desk=new Desk();
        try{
            void OpenTool(int id){paint.Remove(id);SelectPage(id);host.UpdateLayout();}
            IEnumerable<DependencyObject> Elements(DependencyObject root){
                yield return root;
                for(int i=0;i<VisualTreeHelper.GetChildrenCount(root);i++)foreach(var item in Elements(VisualTreeHelper.GetChild(root,i)))yield return item;
            }
            void Tap(string name){
                var b=Elements(views[activeTab]).OfType<Button>().First(x=>(x.Content as TextBlock)?.Text==name);
                b.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));host.UpdateLayout();
            }
            OpenTool(HatchTab);Tap("Log batch");
            check(Desk.Read(deskFile).Batches.Count==1,"Log batch persists to the active profile");
            Tap("Undo latest");check(Desk.Read(deskFile).Batches.Count==0,"Undo survives reopening");
            OpenTool(WorkerTab);
            var work=Elements(views[activeTab]).OfType<ComboBox>().First();
            work.SelectedIndex=1;shot("jellroy");
            check(chosenJob==1&&Elements(views[activeTab]).OfType<TextBlock>().Any(x=>x.Text.Contains("#1   Jellroy")),"Watering selector renders the expected leader");
            work.SelectedIndex=4;shot("sekhmet");
            check(Elements(views[activeTab]).OfType<TextBlock>().Any(x=>x.Text.Contains("#1   Alpha Sekhmet")),"Handiwork shows Alpha Sekhmet separately");
            work.SelectedIndex=7;shot("alpha-mine");
            var toggle=Elements(views[activeTab]).OfType<CheckBox>().First(t=>t.Content is TextBlock label&&label.Text.Contains("beyond workshops"));
            toggle.IsChecked=false;toggle.RaiseEvent(new RoutedEventArgs(CheckBox.ClickEvent));
            check(Elements(views[activeTab]).OfType<TextBlock>().Any(x=>x.Text.Contains("#1   Anubis")),"Mining toggle refreshes the ranking without a stale cached leader");
            toggle.IsChecked=true;toggle.RaiseEvent(new RoutedEventArgs(CheckBox.ClickEvent));
            check(Elements(views[activeTab]).OfType<TextBlock>().Any(x=>x.Text.Contains("#1   Alpha Sekhmet")),"Mining toggle restores Alpha with extension");
            Tap("Build a crew");shot("crew");
            check(crew.Count>0&&crew.Count+supportSeats.Length<=desk.Work.Limit,"Crew interface applies saved target counts");
            Tap("Forecast supplies");check(activeTab==ProductionTab,"Crew links to Production");
            OpenTool(ProductionTab);Tap("Full chain");shot("cakeplan");
            check(desk.Lines.Single(x=>x.Item=="Wheat").Spent==1500&&desk.Lines.Single(x=>x.Item=="Cake").Made==100,"100 Cake per hour recipe feeds the forecast");
            var mode=Elements(views[activeTab]).OfType<ComboBox>().First();
            mode.SelectedIndex=1;shot("meals");mode.SelectedIndex=2;Tap("Add load");shot("load");
            check(desk.Devices.Single().Watts==2000&&Desk.Read(deskFile).Devices.Count==1,"Load preset is saved");
            desk.History.AddRange([start,end]);mode.SelectedIndex=3;shot("trends");
            QuoteWorker(real.First());shot("individual");
            check(currentPlanKey==real.First().Key&&activeTab==UpgradeTab,"Individual and build handed to upgrade planner");
            ShowWorker(atlas.Species["MoonChild"]);check(activeTab==WorkerTab&&chosenJob==8,"Palpedia opens strongest work role");
        }finally{desk=old;deskFile=path;crew.Clear();supportSeats=[];plannedBuild=null;currentPlanKey=null;plannedSpecies=null;jobFocus="";
            for(int i=BoxTab;i<=ProductionTab;i++)paint.Remove(i);}
    }
}
#endif

