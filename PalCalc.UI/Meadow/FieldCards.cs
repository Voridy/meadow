using System;
using System.IO;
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

    void Describe(StackPanel main,FieldCard c){
        var hero=new DockPanel();
        if(Portrait(c,112) is {} image)hero.Place(image.Sp(0,0,18),Dock.Left);
        var badges=new WrapPanel();
        if(c.Section!="Map"&&c.Group!="Unlisted save item")badges.Add(WikiButton(c));
        if(c.Section!="Map")badges.Add(Small(prefsBook.Saved.Contains(CardKey(c))?"Unpin":"Pin",()=>Saved(CardKey(c))));
        if(c.Section=="Map"){
            var p=AllSpots().FirstOrDefault(s=>s.Id==c.Id);
            if(p!=null){
                if(LocationWiki(atlas,p) is {} target)badges.Add(WikiButton(target));
                badges.Add(Small("Locate on map",()=>Locate(p),true));badges.Add(Small("Add stop",()=>AppendTask(VisitTask(p))));}
        }else if(c.Section=="Pals"){
            badges.Add(Small("Upgrades",()=>GoUpgrade(null,null,c.Id)));
            badges.Add(Small("Add to goal",()=>AppendTask(new("Pal",c.Id,1,c.Name))));
            if(c.Jobs.Count>0)badges.Add(Small("Workers",()=>ShowWorker(c)));
            if(save!=null){
                var total=roster.Count(x=>FieldData.CI.Equals(x.Pal.Pal.InternalName,c.Id));
                badges.Add(Small($"Find Pal   ·   {total}",()=>{SelectPage(Finder);ResetFilters();nameFilter.Text=portraits.GetValueOrDefault(c.Id)?.Name.Value??c.Name;FilterRoster();}));
                if(portraits.ContainsKey(c.Id))badges.Add(TargetButton(new("Pal",c.Id,1,c.Name)));
            }
            if(atlas.Habitat[c.Id].Any())badges.Add(Small($"Map   ·   {atlas.Habitat[c.Id].Count():N0}",()=>ShowPlaces(c.Id,""),true));
        }else if(c.Section=="Items"){
            if(!InvalidImplant(c))badges.Add(Small("Add to goal",()=>AppendTask(ItemTask(c,1))));
            if(Book8.Trades.Any(x=>x.Name==c.Name))badges.Add(Small("Offers",()=>PriceCheck(c.Name)));
            if(Book8.Expeditions.Any(x=>x.Drops.ContainsKey(c.Name)))badges.Add(Small("Expeditions",()=>ToExpeditions(c.Name)));
            if(atlas.Methods.ContainsKey(c.Id))badges.Add(Small("Plan order",()=>SetOrder(c.Id),true));
            if(FieldData.Nodes.TryGetValue(c.Id,out var node))badges.Add(Small("Route   ·   "+node,()=>UseSource(node)));
        }
        var heading=Col(T((c.Number!=""?"#"+c.Number+"    ":"")+c.Group.ToUpperInvariant()+(c.Rarity!=""?"    /    "+c.Rarity.ToUpperInvariant():""),12,Mint,true,true),
            T(c.Name,29,Ink,true,true).Sp(0,3,0,9),badges);
        hero.Add(heading);main.Add(Block(hero));
        if(PassiveCatalog.Implants.TryGetValue(c.Id,out var implant))main.Add(Note(PassiveCatalog.Surgery(implant),Mint));
        else if(InvalidImplant(c))main.Add(Note("Catalog record only. No matching surgery entry.",Gold));
        if(c.Group=="Passive skill"&&Traits.TryGetValue(Fold(c.Name),out var passive))
            main.Add(Note(PassiveCatalog.Find(passive)+"\n"+PassiveCatalog.Surgery(passive),Mint));
        void Cloud(IEnumerable<string> tags,Action<string> click,int count=24){
            var arr=tags.Distinct().ToArray();if(arr.Length==0)return;
            var wrap=main.Add(new WrapPanel());int at=0;
            void More(){foreach(var t in arr.Skip(at).Take(count))wrap.Add(Small(t,()=>click(t)));at+=count;
                if(arr.Length>at){Button b=null;b=Small($"+ {arr.Length-at} more",()=>{wrap.Children.Remove(b);More();});wrap.Add(b);}}
            More();
        }
        void Sources(IEnumerable<Spot> points){
            foreach(var p in points.Take(5))main.Add(Small(p.Name+"   ·   "+p.Coords+"   →",()=>Locate(p)).At());
        }
        if(c.Section=="Items"){
            var bins=storeData?.With(c.Id).ToArray()??[];
            var qty=available.GetValueOrDefault(c.Id);
            if(live!=null){
                main.Add(Heading(storeData==null?stockMessage:$"Selected storage   ·   {qty:N0} in {bins.Length} containers"));
                foreach(var b in bins){
                    var matches=b.Contents.Where(x=>FieldData.CI.Equals(x.Item,c.Id)).ToArray();
                    var slotNames=string.Join(", ",matches.Select(x=>(x.Slot+1).ToString()));
                    var box=Col(Pair(b.Name,$"{matches.Sum(x=>(long)x.Amount):N0}",Mint,16),Note(b.Base+"   ·   Slots "+slotNames+"   ·   "+b.Contents.Count+" / "+b.Capacity+" occupied"));
                    if(b.Pin!=null){
                        box.Add(Note(b.Pin.Note,Blue));box.Add(Small($"Locate   {b.Pin.Coords}   →",()=>Locate(b.Pin)).At());
                    }
                    main.Add(Block(box));
                }
            }
        }
        if(c.Partner!="")main.Add(Heading(c.Partner));
        if(c.Note!="")main.Add(Note(c.Note,Ink,15));
        if(c.Id=="Sekhmet"&&c.Section=="Pals"){
            main.Add(Note("Alpha Sekhmet has a separate workshop bonus, from +200% to +400% at four stars. Both forms offer the same boost to Anubis. Compare them in Workers under Handiwork.",Mint));
        }
        if(c.Section=="Map")return;
        if(c.Jobs.Count>0){
            main.Add(Heading("Base work suitability"));
            var panel=main.Add(new WrapPanel());
            foreach(var job in c.Jobs.OrderByDescending(x=>x.Value))panel.Add(Box(Row(T(job.Key,13),T("   "+job.Value,16,Mint,true)),Side,8,10,Line).Sp(0,0,7,7));
        }
        if(c.Facts.Count>0){
            main.Add(Heading(c.Section=="Pals"?"Species baseline":"Details"));
            var body=main.Add(new WrapPanel());
            foreach(var fact in c.Facts){
                var box=Box(Col(Label(fact.Key),T(fact.Value,16,Ink,true,true).Sp(0,3)),Side,9,11);
                box.Width=154;body.Add(box.Sp(0,0,7,7));
            }
        }
        if(c.Section=="Pals"){
            var points=atlas.Habitat[c.Id].ToArray();
            main.Add(Heading("Where to find"));
            if(points.Length==0)main.Add(Note("No placement in the local map tables. Check breeding, raid, variant or special acquisition conditions."));
            else{
                main.Add(Note(string.Join("    •    ",points.GroupBy(x=>x.World).Select(g=>WorldLabel(g.Key)+"   "+g.Count().ToString("N0")))+
                    "\nHabitat circles mark search areas. "+(points.Any(x=>x.Kind=="Habitats"&&x.Window==2)?"Wild habitat spawns are listed for nighttime.":points.Any(x=>x.Kind=="Habitats"&&x.Window==3)?"Wild habitats are listed for day and night.":"Timing varies by area or is unknown.")));
                Sources(points.OrderBy(x=>x.Kind=="Habitats"));
            }
            if(c.Drops.Length>0){main.Add(Heading("Reported drops"));Cloud(c.Drops,Lookup);}
            if(c.Id=="ChickenPal_Gold"){main.Add(Heading("Ranch output"));main.Add(Small("Golden Egg",()=>Open(atlas.Goods["Egg_Gold"])).At());}
            var innate=c.Id=="WorldTreeDragon"?new[]{"Homeostasis"}:c.Traits;
            if(innate.Length>0){main.Add(Heading("Innate passives"));main.Add(TraitPanel(c.Id,innate));}
            if(PassiveCatalog.NoEgg.Contains(c.Id))main.Add(Note(PassiveCatalog.Limit(c.Id),Gold));
            var access=Col();
            var full=ExpandArea("Passive sources for "+c.Name,access);
            full.Expanded+=(s,e)=>{
                access.Children.Clear();
                access.Add(Note(StockNote()));
                foreach(var trait in Traits.Values.OrderByDescending(t=>t.Rank).ThenBy(t=>t.Name)){
                    var hint=Source(c.Id,trait.Name);
                    if(hint.Legal)access.Add(PassiveLine(c.Id,trait.Name));
                }
            };
            main.Add(full);
            if(c.Moves.Length>0){
                main.Add(Heading("Skills by level"));
                Cloud(c.Moves,s=>Lookup(s.Split("   ").Last()));
            }
            if(c.Variant.Length>0){main.Add(Heading("Related forms"));main.Add(Note(string.Join("\n",c.Variant)));}
            main.Add(Note("PalCalc v29   /   PalSphere 1.1   /   Drop references from helios57, where available."));
        }
        if(c.Section=="Items"){
            if(atlas.Methods.TryGetValue(c.Id,out var formulas)){
                main.Add(Heading("Crafting methods"));
                foreach(var m in formulas){
                    var inputs=new WrapPanel();
                    foreach(var pair in m.Cost)inputs.Add(Small($"{pair.Value} × {atlas.Title(pair.Key)}",()=>Open(atlas.Goods[pair.Key])));
                    main.Add(Block(Col(Pair("Batch of "+m.Qty,$"{m.Work:N0} work",Blue),Note(string.Join("   ·   ",m.At)),inputs)));
                }
                main.Add(Note("The export can list generic workstations. Verify the exact station and staffing in game."));
            }
            if(FieldData.Nodes.TryGetValue(c.Id,out var layer)){
                main.Add(Heading("Map sources"));
                main.Add(Small("Show "+layer+"   →",()=>MapSource(layer)).At());
                if(c.Id=="WorldTreeRelic_05"){
                    main.Add(Small("Plan an aura hunt",()=>UseSource("Glistening hunt")).At());
                    main.Add(Note("The 38 World Tree chest locations and aura zones are leads. Contents and rarities depend on the encounter."));
                }
            }
            if(c.Chests.Length>0){
                main.Add(Heading("Regional chest sources"));
                main.Add(Note("Each table lists this item as a possible roll. Coordinates are candidates inferred from map spawner classes and regions. Some markers cover multiple grades. Personal finds are tracked separately."));
                foreach(var t in c.Chests){
                    var cluster=atlas.LootTables[t].Where(p=>p.Kind=="Chest").ToArray();
                    if(cluster.Length==0){main.Add(Note(t+"   ·   no linked locations"));continue;}
                    var origin=cluster[0];string region=origin.World;
                    main.Add(Note($"{t}   ·   {cluster.Length:N0} candidates",Mint));
                    main.Add(Buttons(Small("Map",()=>TableMap(t,region,false)),Small("Route",()=>TableMap(t,region,true)),
                        Small(origin.Coords,()=>Locate(origin))));
                }
            }
            if(c.Chests.Length==0&&(c.Group.Contains("Blueprint")||c.Name.Contains("Schematic")||c.Name.EndsWith("Key")||c.Name=="Gold Coin")){
                main.Add(Heading("Chest hunting"));
                main.Add(Note("Loot varies by region and grade. The map shows general chest candidates, not verified drops for this item."));
                main.Add(Row(Small("Chest map",()=>MapSource("Chest")),Small("Loot guide",()=>Lookup("Treasure chests"))));
            }
            var found=atlas.Chests.Where(p=>prefsBook.Found.TryGetValue(p.Id,out var seen)&&seen.Contains(c.Id)).ToArray();
            if(found.Length>0){
                main.Add(Heading("Chest observations   ·   "+found.Length));
                foreach(var p in found)main.Add(Small(p.World+"   ·   "+p.Coords+"   →",()=>Locate(p)).At());
                foreach(var region in found.Select(p=>p.World).Distinct())
                    main.Add(Small("Route observed chests   ·   "+region,()=>ChestRoute(region,c)).At());
            }
            var producers=atlas.Drops[c.Name].ToArray();
            if(producers.Length>0){main.Add(Heading("Possible Pal drops"));Cloud(producers.Select(p=>p.Name),Lookup);}
            var uses=atlas.Recipes.Where(r=>r.Cost.ContainsKey(c.Id)).Select(r=>atlas.Goods[r.Id]).Distinct().ToArray();
            if(uses.Length>0){
                main.Add(Heading("Used in   ·   "+uses.Length));
                var targets=uses.ToDictionary(p=>p.Name+"   ·   "+p.Rarity+"   /   "+p.Id);
                Cloud(targets.Keys,name=>Open(targets[name]));
            }
            var workstations=atlas.Recipes.Where(r=>r.At.Any(station=>FieldData.CI.Equals(station,c.Name))).Select(r=>atlas.Goods[r.Id]).Distinct().ToArray();
            if(workstations.Length>0){
                main.Add(Heading("Made here   ·   "+workstations.Length));
                var targets=workstations.ToDictionary(p=>p.Name+"   ·   "+p.Rarity+"   /   "+p.Id);
                Cloud(targets.Keys,name=>Open(targets[name]));
            }
            var manual=Edit(prefsBook.Stock.GetValueOrDefault(c.Id).ToString(),10,"Available quantity override",140);
            var hint=Note("Manual stock replaces the scanned quantity in Craft. It never changes a save.");
            void SetStock(bool clear){
                if(clear)prefsBook.Stock.Remove(c.Id);
                else if(long.TryParse(manual.Text,NumberStyles.None,CultureInfo.InvariantCulture,out var n)&&n<=9999999999)prefsBook.Stock[c.Id]=n;
                else{hint.Text="Enter a whole number up to 9,999,999,999.";return;}
                Remember();hint.Text=clear?"Using scanned stock.":"Saved for this world.";
            }
            main.Add(Heading("Crafting stock"));main.Add(Row(manual.Sp(0,0,8,6),Small("Set",()=>SetStock(false)),Small("Use scan",()=>SetStock(true))));main.Add(hint);
        }
        if(c.Section=="Wiki"){
            if(WikiLink.Revision(c) is {} revision)main.Add(WikiButton(revision,"View saved revision").At());
            main.Add(Note("Palworld Wiki contributors   ·   CC BY-SA 4.0   ·   Formatting simplified"));
            main.Add(Small("Copy attribution",()=>Clipboard.SetText(c.Name+" • Palworld Wiki contributors • CC BY-SA 4.0 https://creativecommons.org/licenses/by-sa/4.0/ • Formatting simplified • "+string.Join(" ",c.Links))).At());
        }else if(c.Links.Length>0){main.Add(Heading("Related entries"));Cloud(c.Links,Lookup);}
        if(c.Section is "Pals" or "Items" or "Skills"){
            var related=atlas.Reading.Concat(articles).Where(a=>a.Links.Contains(c.Name)||a.Name==c.Name).Take(8).ToList();
            if(related.Count!=0){
                main.Add(Heading("Read more"));
                var wp=main.Add(new WrapPanel());
                foreach(var a in related)wp.Add(Small(a.Name,()=>Open(a)));
            }
            main.Add(Note(c.Id,Dim,12));
        }
    }
}
