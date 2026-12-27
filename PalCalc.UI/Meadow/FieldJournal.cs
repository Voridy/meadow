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

    TextBox routeQuery;
    int WindowAt(Spot p)=>prefsBook.Windows.GetValueOrDefault(p.Id,p.Window);
    static bool PoolMatch(Spot p,string text)=>p.Tables.Length>0&&text.StartsWith("pool=",StringComparison.Ordinal)&&p.Tables.Contains(text[5..]);
    void TableMap(string table,string region,bool route){
        if(route){
            prefsBook.Sources=["Chest"];UseSource("Custom",region,"pool="+table);
        }else{
            NavigateMap(region,"Chest",query:"pool="+table);
        }
    }
    bool FoundAt(Spot p,string search)=>p.Kind=="Chest"&&prefsBook.Found.TryGetValue(p.Id,out var items)
        &&items.Any(i=>Fold(i+" "+atlas.Title(i)).Contains(search));
    void ChestRoute(string world,FieldCard c){
        prefsBook.Sources=["Chest"];UseSource("Custom",world,"loot="+c.Id);
    }
    void EditObservation(StackPanel card,Spot point,Action refresh){
        if(point.Kind is "Base storage" or "Bases" or "Fast Travel" or "Coordinate")return;
        if(point.Kind is "Habitats" or "Alpha Pals"){
            string label=point.Window switch{2=>"Night only",3=>"Day and night",_=>"Mixed or unconfirmed"};
            card.Add(Note("Reference   ·   "+label,Blue));
        }
        var pick=Pick(new[]{"Use reference","Day only","Night only","Day and night"},Math.Clamp(prefsBook.Windows.GetValueOrDefault(point.Id),0,3));
        void Set(bool species){
            var points=species?atlas.Habitat[point.Pal].Where(p=>p.World==point.World&&p.Kind==point.Kind):new[]{point}.AsEnumerable();
            foreach(var p in points){
                if(pick.SelectedIndex<=0)prefsBook.Windows.Remove(p.Id);
                else prefsBook.Windows[p.Id]=pick.SelectedIndex;
            }
            Remember();refresh();
        }
        card.Add(Form("Personal timing",pick));
        var bar=card.Add(new WrapPanel());
        bar.Add(Small("Set here",()=>Set(false)));
        if(point.Kind=="Habitats"&&point.Pal!="")bar.Add(Small("All local habitats of this Pal",()=>Set(true)));
        if(point.Kind!="Chest")return;
        if(point.Tables.Length!=0){
            var choices9=atlas.Items.Where(x=>x.Chests.Intersect(point.Tables).Any()).OrderBy(x=>x.Name).ToArray();
            var wrap=new WrapPanel();
            int page=0;
            void MoreLoot(){
                foreach(var i in choices9.Skip(page).Take(12))wrap.Add(Small(i.Name,()=>Open(i)));
                page+=12;
                if(page<choices9.Length){
                    Button more=null;more=Small("More",()=>{wrap.Children.Remove(more);MoreLoot();});
                    wrap.Add(more);
                }
            }
            MoreLoot();
            card.Add(ExpandArea("Regional possibilities   ·   "+choices9.Length,wrap));
        }
        card.Add(Note("Record loot here to find this chest from an item page. Rolls can change."));
        foreach(var id in prefsBook.Found.GetValueOrDefault(point.Id)??[]){
            card.Add(Small("Remove  ·  "+atlas.Title(id),()=>{
                var items=prefsBook.Found[point.Id];items.Remove(id);if(items.Count==0)prefsBook.Found.Remove(point.Id);
                Remember();refresh();
            }));
        }
        var input=Edit("",96,"Item name or ID");var choices=Col();
        card.Add(Form("Found in this chest",input));card.Add(choices);
        input.TextChanged+=(_,_)=>{
            choices.Children.Clear();string q=Fold(input.Text);
            if(q.Length==0)return;
            foreach(var c in atlas.Items.Where(c=>Fold(c.Name+" "+c.Id).Contains(q)).OrderByDescending(c=>Fold(c.Name)==q).Take(6)){
                var b=Small("+ "+c.Name,()=>{
                    if(!prefsBook.Found.TryGetValue(point.Id,out var items))prefsBook.Found[point.Id]=items=new();
                    items.Add(c.Id);Remember();refresh();
                });
                b.Tip(c.Id);choices.Add(b);
            }
        };
    }
}

