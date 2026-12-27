#if MEADOW_QA
using System;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Threading;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using System.Text.Json;
using System.Globalization;
using PalCalc.UI.ViewModel.Mapped;
using static Meadow.UI;
namespace Meadow;
internal partial class Planner {

    internal async Task TestOffline(){
        await readyBook;
        if(atlas==null||save!=null)throw new Exception("Offline catalog unavailable "+infoMessage);
        foreach(int tab in Enumerable.Range(Discover,18)){SelectPage(tab);host.UpdateLayout();}
        Go(Discover,"Wistella");Open(atlas.Species["ChickenPal_Gold"]);Open(atlas.Goods["DogCoin"]);
        UseSource("Glistening hunt");UseSource("Bounty Targets");
        if(routeStart?.World!="palpagos")throw new Exception("Route region did not reset");
        SetOrder("Cake");host.UpdateLayout();
        if(scanning!=null||storeData!=null||tabs.Children.Count!=18)throw new Exception("Disconnected tool started a scan");
        Entry.Log("Offline pages passed");
    }

    async Task TestBook(Action<bool,string> check,Action<string> shot){
        check(atlas!=null, "Fieldbook loaded "+infoMessage);
        check(atlas.Pals.Length>=300&&atlas.Items.Length>=2500&&atlas.Points.Length>=68000,"Catalog depth and locations");
        check(atlas.Species["MoonChild"].Jobs["Medicine Production"]==6&&atlas.Species["MoonChild"].Facts["Hunger"]=="5 / 10","Wistella base fields");
        check(atlas.Methods["Flour"].First().At.Contains("Mill"),"Mill corrected");
        var x=OrderSheet.Plan(atlas,"Cake",100,new(),new(),false);
        check(x.Missing["Wheat"]==1500&&x.Missing["Egg"]==800&&x.Missing["Honey"]==200,"100 cakes from scratch");
        x=OrderSheet.Plan(atlas,"Cake",100,new(){["Wheat"]=14,["Flour"]=10,["Cake"]=5},new(),true);
        check(x.Missing["Wheat"]==1381&&x.Spent.Count==3,"Nested inventory before expansion");
        x=OrderSheet.Plan(atlas,"Cake",10,new(),new(){["Flour"]=-1},false);
        check(!x.Missing.ContainsKey("Wheat")&&x.Missing["Flour"]==50,"Stop at bought intermediates");
        var d=new FieldData{Methods=new(){
            ["A"]=[new(){Qty=1,Cost=new(){{"B",1},{"C",1}}}],
            ["B"]=[new(){Qty=1,Cost=new(){{"D",4}}}],["C"]=[new(){Qty=1,Cost=new(){{"D",3}}}],
            ["D"]=[new(){Qty=3,Cost=new(){{"E",1}}}]
        }};
        x=OrderSheet.Plan(d,"A",1,new(){["D"]=2},new(),false);
        check(x.Spent["D"]==2&&x.Missing["E"]==2&&x.Extra["D"]==1,"Shared stock and surplus batches");
        d.Methods["E"]=[new(){Qty=1,Cost=new(){{"A",1}}}];
        check(OrderSheet.Plan(d,"A",1,new(),new(),false).Steps.Any(s=>s.Cycle),"Circular recipe guard");
        foreach(var item in atlas.Methods.Keys)OrderSheet.Plan(atlas,item,1,new(),new(),false);
        check(true,"Expanded every craftable product");
        var b=atlas.Points.Where(p=>p.Tokens>0).ToArray();
        check(b.Length==32&&b.Single(p=>p.Name=="Ram").Tokens==5,"32 normal bounties with reward data");
        var t=atlas.Points.Where(p=>p.Kind=="Fast Travel").ToArray();
        var start=t.First(p=>p.Name=="Small Settlement");
        var run=Itinerary.Build(start,b,22,40,30,25,6,1,true,0,t,start,default);
        check(run.Yield>=22&&run.Trips.Last().To==start&&run.Trips.Sum(l=>l.Yield)==run.Yield,"Token goal and return");
        check(run.Trips.DistinctBy(l=>l.To.Id).Count()==run.Trips.Count,"No duplicate targets");
        check(Itinerary.Build(start,b,999,1,30,0,0,1,true,1,[],null,default).Short,"Shortfall");
        check(!atlas.Habitat["MimicDog"].Any(p=>p.Radius<=0)&&atlas.Habitat["MimicDog"].Any(),"Mimog habitats");
        var xml="<mediawiki xmlns=\"http://www.mediawiki.org/xml/export-0.11/\"><page><title>Test</title><ns>0</ns><revision><id>6</id><text>Letters [[Ab|Go]] {{T}}</text></revision></page><page><title>Test Two</title><ns>0</ns><revision><id>7</id><text>Second article</text></revision></page></mediawiki>";
        File.WriteAllText("Test.xml",xml);
        var entries=WikiPages.Import("Test.xml");
        using(var zip=new System.IO.Compression.GZipStream(File.Create("Test.xml.gz"),System.IO.Compression.CompressionLevel.Fastest))zip.Write(File.ReadAllBytes("Test.xml"));
        check(WikiPages.Import("Test.xml.gz").Length==entries.Length,"Wiki gzip imports match plain XML");
        check(entries.Length==2&&entries[0].Note=="Letters Go","Offline XML and link label");
        CheckWikiLinks(check,entries[1],shot);
        var pack=FieldData.SmallFile(FieldData.BuiltIn);
        var corrupt=(byte[])pack.Clone();corrupt[130]^=1;
        bool rejected=false;try{FieldData.Load(corrupt);}catch{rejected=true;}
        check(rejected,"Corrupt pack rejected");
        byte[] Delta(string from){
            using var ms=new MemoryStream();
            using(var zip=new ZipArchive(ms,ZipArchiveMode.Create,true)){
                var fresh=JsonSerializer.SerializeToUtf8Bytes(new[]{new FieldCard{Id="proof",Name="Patch test"}});
                using(var part=zip.CreateEntry("guides.json").Open())part.Write(fresh);
                using var header=zip.CreateEntry("manifest.json").Open();
                JsonSerializer.Serialize(header,new FieldPack{Game="1.1",BasedOn=from,Release="2099.1.1.0",Schema=1,
                    Hashes=new(){["guides.json"]=Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(fresh))}});
            }
            return ms.ToArray();
        }
        var original=FieldData.Load(pack);
        var sample=Environment.GetEnvironmentVariable("MEADOW_SOURCE_DATA");
        if(!string.IsNullOrWhiteSpace(sample)){
            using var sp=JsonDocument.Parse(File.ReadAllBytes(Path.Combine(sample,"sp.json")));
            using var data=JsonDocument.Parse(File.ReadAllBytes(Path.Combine(sample,"items.json")));
            using var recipes=JsonDocument.Parse(File.ReadAllBytes(Path.Combine(sample,"rec.json")));
            var update=ReferencePatch(FieldData.Load(pack),sp.RootElement.GetProperty("extractedAt").GetString(),data.RootElement,sp.RootElement,recipes.RootElement);
            var merged=FieldData.Load(FieldData.Merge(pack,update));
            check(merged.Info.Release!=original.Info.Release&&merged.Strategy.Trades.Length==694&&merged.Goods["Cake"].Facts["Nutrition"]==original.Goods["Cake"].Facts["Nutrition"]&&merged.Methods["Cake"].First().Cost.Count==original.Methods["Cake"].First().Cost.Count,"Rebuilt and validated the catalog patch from a recorded PalSphere response");
        }
        try{
            var diff=Delta(original.Info.Release);
            rejected=false;
            try{FieldData.Merge(pack,Delta("1900.1.0"));}catch(InvalidDataException){rejected=true;}
            check(rejected,"Reject patches built against a different release");
            if(!File.Exists(FieldData.Installed)&&!File.Exists(FieldData.Rollback)){
                try{
                    Install(diff,default);
                    var current=FieldData.Load(FieldData.SmallFile(FieldData.Current));
                    check(current.Guides.Single().Id=="proof"&&current.Points.Length==original.Points.Length,"One-table update preserves other tables");
                    Install(FieldData.SmallFile(FieldData.Rollback),default,true);
                    check(FieldData.SmallFile(FieldData.Current).SequenceEqual(pack),"Rollback matches original bytes");
                }finally{File.Delete(FieldData.Installed);File.Delete(FieldData.Rollback);}
            }
        }finally{check(FieldData.Load(FieldData.SmallFile(FieldData.BuiltIn)).Info.Release==original.Info.Release,"Bundled copy preserved");}
        SelectPage(Discover);setSearch[Discover]("Mimog");shot("search");
        Open(atlas.Species["MoonChild"]);shot("dex");
        Open(atlas.Guides[0]);shot("wiki");
        SelectPage(MapTab);shot("world");
        ShowPlaces("MimicDog","");shot("mimog");
        var habitats=canvas.Points.ToArray();
        check(habitats.Length>0&&habitats.All(p=>FieldData.CI.Equals(p.Pal,"MimicDog")),"Species link shows only selected habitats");
        mapTime.SelectedIndex=2;
        check(speciesLayer=="MimicDog"&&canvas.Points.SequenceEqual(habitats.Where(p=>WindowAt(p) is 2 or 3)),"Night availability refines the selected species");
        locationQuery.Text="Mimog";locationQuery.Clear();
        check(speciesLayer=="MimicDog","Map text filtering preserves species");
        mapRegion.SelectedIndex=1-mapRegion.SelectedIndex;
        check(speciesLayer=="MimicDog"&&canvas.Points.All(p=>FieldData.CI.Equals(p.Pal,"MimicDog")&&p.World==canvas.World),"Region change preserves species");
        Locate(habitats[0]);
        check(mapTime.SelectedIndex==0&&speciesLayer==null&&canvas.Points.Contains(habitats[0])&&canvas.Selected==habitats[0],"Map link clears stale filters and reveals target");
        MapSource("World Tree chests");shot("tree");
        check(atlas.LootTables.All(g=>g.SequenceEqual(atlas.Points.Where(p=>p.Tables.Contains(g.Key)))),"Chest table index preserves the full location list in map order");
        TableMap("World Tree Chest","worldtree",false);
        check(canvas.Points.Length==38&&canvas.Points.All(p=>p.Tables.Contains("World Tree Chest")),"Chest link opens the matching map layer and region");
        TableMap("World Tree Chest","worldtree",true);
        check(routeQuery.Text=="pool=World Tree Chest"&&prefsBook.Region=="worldtree","Route retains its chest table and region");
        UseSource("Mimog");
        check(routeQuery.Text==""&&prefsBook.Region=="palpagos","Mimog shortcut clears the previous chest route filter");
        ChestRoute("worldtree",atlas.Goods["WorldTreeRelic_05"]);
        routePreset.SelectedIndex=0;
        check(routeQuery.Text==""&&prefsBook.Region=="palpagos","Switching presets clears the generated observation filter");
        routeStart=start;prefsBook.Region="palpagos";SelectPage(Routes);itinerary=run;paint[Routes]();shot("routes");
        ViewRoute();shot("trip");
        Open(atlas.Goods["Flour"]);
        await ScanStock();
        check(storeData!=null,stockMessage);
        check(storeData.Bins.Count>0,"Storage "+storeData.Status);
        check(storeData.Bins.Any(bin=>bin.Pin!=null&&bin.Contents.Count>0),"Base coordinates and stacks");
        var area=storeData.Centers;
        check(area.Count>0&&storeData.Bins.Where(b=>b.Pin!=null).All(b=>area.Any(a=>a.World==b.Pin.World&&a.Distance(b.Pin)<100)),"Mapped containers within 100 m of selected bases");
        var pin=storeData.Bins.First(b=>b.Pin!=null&&b.Contents.Count>0).Pin;
        Locate(pin);shot("closeup");
        check(canvas.Selected==pin&&canvas.Points.Contains(pin),"Base storage map selection");
        Go(Discover,pin.Coords);Go(Discover,"Mimog");
        check(pin.Matches("",null),"Dynamic spot searchable after import");
        check(storeData.Bins.Select(bin=>bin.Container).Distinct().Count()==storeData.Bins.Count,"Containers unique");
        check(storeData.Bins.Any(bin=>bin.Name=="Guild Chest"&&bin.Contents.Count>0),"Guild chest linked");
        check(!available.ContainsKey("None")&&available.Count>10,"Real items with positive stacks");
        Open(atlas.Goods["Flour"]);shot("items");SetOrder("Cake");shot("order");
        SelectPage(DataTab);shot("data");
        foreach(var i in Enumerable.Range(4,18)){SelectPage(i);host.UpdateLayout();if(i>=BoxTab)shot("page"+i);}
        check(views.All(v=>v!=null)&&tabs.Children.Count==22,"All 22 pages rendered");
        VerifyNavigation(check,shot);
        TestV6(check,shot);
        TestStrategy(check,shot);
        TestTransfer(check,shot);
        SelectPage(Breeding);
    }
}
#endif
