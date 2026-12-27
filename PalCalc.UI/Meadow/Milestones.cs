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

    sealed record MilestoneRow(string Key,string Group,string Name,string Hint,bool Observed=false,FieldCard Card=null,Spot Pin=null,Milestone Source=null);
    IEnumerable<MilestoneRow> Checklist(){
        var owned8=roster.GroupBy(x=>Species(x.Pal),FieldData.CI).ToDictionary(g=>g.Key,g=>g.Count(),FieldData.CI);
        var evidence=storeData?.Evidence??new List<SaveStock.PlayerBags>();
        bool Saved(Milestone m){
            if(m.Group=="Technology")return m.SaveId!=null&&storeData?.Unlocks.Contains(m.SaveId)==true;
            if(m.Group is "Side quests" or "Story")return m.SaveId!=null&&evidence.Any(b=>b.Completed.Contains(m.SaveId));
            if(m.Group!="Achievements")return false;
            return evidence.Any(b=>m.Name switch{
                "Overhunting"=>b.Count>=1000,
                "Beginning of the Legend"=>b.Captures.Any(atlas.Species.ContainsKey),
                "Legendary Celestial Dragon"=>b.Captures.Contains("JetDragon"),
                "Legendary Steed of Ice"=>b.Captures.Contains("IceHorse"),
                "Holy Knight of Legend"=>b.Captures.Contains("SaintCentaur"),
                "Dark Knight of Legend"=>b.Captures.Contains("BlackCentaur"),
                _=>m.Hint.Contains("species captured")&&int.TryParse(m.Hint.Split(' ')[0],out var need)&&b.Captures.Count(atlas.Species.ContainsKey)>=need
            });
        }
        foreach(var c in atlas.Pals){
            int count=owned8.GetValueOrDefault(c.Id);bool caught=storeData?.Captures.Contains(c.Id)==true;
            yield return new("pal:"+c.Id,"Paldeck",c.Name,c.Number+"    ·    "+c.Group+$"    ·    {count:N0} owned"+(caught?"    ·    capture recorded":""),caught||count>0,c);
        }
        var seen=new Dictionary<string,int>();
        foreach(var m in Book8.Progress){
            var key=m.Group+":"+m.Name+(m.Group=="Research"||m.Group=="Technology"?":"+m.Hint:"");
            int index=seen[key]=seen.GetValueOrDefault(key)+1;
            bool side=m.Group=="Side quests";
            yield return new(side?key+":"+index:key,m.Group,m.Name+(side&&index>1?"  ·  "+index:""),m.Hint+(Saved(m)?"   ·   player record":""),Saved(m),Product(m.Name),null,m);
        }
        foreach(var x in Book8.Expeditions)yield return new("journey:"+x.Name,"Expeditions",x.Name,x.Unlock);
        foreach(var c in atlas.Items.Where(x=>x.Group=="Blueprint")){
            long count=available.GetValueOrDefault(c.Id);
            yield return new("print:"+c.Id,"Schematics",c.Name,c.Rarity+$"    ·    {count:N0} in storage",count>0,c);
        }
        foreach(var pin in atlas.Points.Where(x=>x.Kind is "Note" or "Pal Effigy" or "Fast Travel" or "Dungeon" or "Syndicate Tower" or "Bounty Targets")){
            var label=pin.Kind switch{"Note"=>"Journals","Pal Effigy"=>"Effigies","Fast Travel"=>"Fast travel","Dungeon"=>"Dungeons","Syndicate Tower"=>"Tower sites",_=>"Bounties"};
            yield return new("pin:"+pin.Id,label,pin.Name,pin.Coords+"    ·    "+pin.World+(pin.Tokens>0?$"   ·   {pin.Tokens} tokens":""),evidence.Any(x=>pin.Kind=="Fast Travel"?x.Travel.Contains(pin.Id):pin.Kind=="Pal Effigy"&&x.Relics.Contains(pin.Id)),null,pin);
        }
    }
    string milestoneGroup="",milestoneFilter="";
    void TrackGroup(string group,string query){
        milestoneGroup=group;milestoneFilter=query;paint.Remove(ProgressTab);SelectPage(ProgressTab);
    }
    bool Done(MilestoneRow x)=>x.Observed||desk.Marks.Contains(x.Key);
    Objective MarkTask(MilestoneRow x)=>new("Milestone",x.Key,1,x.Name);
    FrameworkElement ProgressPage(){
        var left=TitleBar("Progress","Local checklist for this world and player selection.");
        var right=Col();var scroll=Scroll(right);
        var groups=Modes("Overview",Checklist().Select(x=>x.Group).Distinct());
        string section=groups.Contains(milestoneGroup)?milestoneGroup:groups[0],raw=milestoneFilter,filter=Fold(raw);
        milestoneGroup=milestoneFilter="";
        int page=0,state=0;
        ComboBox dropdown=null;
        var search=Field("Name or requirement",s=>{filter=Fold(s);page=0;Draw();},out var frame);
        dropdown=DropList(groups,section,s=>{section=s;page=0;Draw();});
        left.Add(Form("Tracker",dropdown));
        left.Add(Form("Show",Pick(new[]{"Everything","Missing","Completed","Visible in save","Manually marked"},0,i=>{state=i;page=0;Draw();})));
        left.Add(frame.Sp(0,2,0,12));
        left.Add(Note("Paldeck and schematic checks reflect the roster and storage you can see. Mark one to remember it if it disappears on a later scan."));
        left.Add(Note("Matching selected player records can confirm captures, quests, technology and map flags. Achievement checks reflect recorded conditions. Other entries need manual marks."));
        left.Add(Buttons(Small("Remember visible",()=>{
            foreach(var x in Rows().Where(x=>x.Observed))desk.Marks.Add(x.Key);
            PersistDesk();Draw();
        }),Small("Copy list",()=>Clipboard.SetText("Section\tName\tDetail\tStatus\n"+string.Join("\n",Rows().Select(x=>$"{x.Group}\t{x.Name}\t{x.Hint}\t{(Done(x)?"Complete":"Missing")}"))))));
        left.Add(Note("Remember visible saves all owned or stocked matches in the current filter across pages."));
        if(raw!="")search.Text=raw;
        bool FilterRow(MilestoneRow x)=>(section==groups[0]||x.Group==section)
            &&(filter==""||Fold(x.Name+" "+x.Hint+" "+x.Group).Contains(filter))
            &&(state switch{1=>!Done(x),2=>Done(x),3=>x.Observed,4=>desk.Marks.Contains(x.Key),_=>true});
        IEnumerable<MilestoneRow> Rows()=>Checklist().Where(FilterRow);
        void Draw(){
            right.Children.Clear();scroll.ScrollToTop();
            right.Add(Note(storeData?.VerifiedPlayers>0?$"{storeData.VerifiedPlayers} player records   ·   {storeData.Unlocks.Count} technology IDs   ·   {storeData.Evidence.SelectMany(e=>e.Completed).Distinct().Count()} quest IDs":"No matching player files scanned. Unknown unlocks remain unmarked.",Mint));
            var all=Checklist().Where(x=>section==groups[0]||x.Group==section).ToList();
            int total=all.Count,done=all.Count(Done);
            var list=all.Where(FilterRow).ToList();
            right.Add(Block(Col(T($"{section}     {done:N0} / {total:N0}",21,Ink,true,true),Gauge(done/(double)Math.Max(1,total)),
                Note($"{total-done:N0} remaining   ·   {list.Count:N0} match the current filter"))));
            if(section==groups[0]&&filter==""){
                foreach(var g in list.GroupBy(x=>x.Group)){
                    var pool=all.Where(x=>x.Group==g.Key).ToArray();int k=pool.Count(Done);
                    right.Add(Block(Col(Pair(g.Key,$"{k:N0} / {pool.Length:N0}",Ink,16),Gauge(k/(double)pool.Length),
                        Small($"Open {g.Key}",()=>dropdown.SelectedItem=g.Key))));
                }
                return;
            }
            if(section=="Technology"){
                int points=list.Where(x=>!Done(x)).Sum(x=>int.TryParse(x.Hint.Split(' ')[^2],out var n)?n:0);
                right.Add(Note($"{points:N0} points across matching missing unlocks, including Ancient Technology. The two currencies are spent separately.",Gold));
            }
            if(list.Count==0)right.Add(Note("No entries match. Clear the search or change the status filter."));
            page=Math.Min(page,Math.Max(0,(list.Count-1)/12));
            Paging(right,list.Count,page,12,i=>{page=i;Draw();});
            foreach(var entry in list.Skip(page*12).Take(12)){
                bool marked=desk.Marks.Contains(entry.Key);
                var card=Col(T(entry.Name,17,Ink,true,true),Note((section==groups[0]?entry.Group+"   ·   ":"")+entry.Hint),
                    Note(entry.Observed?(marked?"In save   ·   remembered":"In save"):marked?"Marked complete":"Missing",Done(entry)?Mint:Gold));
                if(entry.Source?.Cost.Count>0)card.Add(Note(Commodity(entry.Source.Cost),Ink));
                card.Add(Buttons(Small(marked?"Unmark":entry.Observed?"Remember":"Complete",()=>{
                    if(!desk.Marks.Remove(entry.Key))desk.Marks.Add(entry.Key);
                    PersistDesk();Draw();
                },!Done(entry)),entry.Card==null?null:Small("Details",()=>Open(entry.Card)),
                entry.Pin==null?null:Small("Map",()=>Locate(entry.Pin)),
                entry.Group=="Paldeck"&&atlas.Habitat[entry.Card.Id].Any()?Small("Habitats",()=>ShowPlaces(entry.Card.Id,"")):null,
                Small("Add to goal",()=>AppendTask(entry.Group=="Paldeck"?new("Pal",entry.Card.Id,1,entry.Name):MarkTask(entry)))));
                right.Add(Block(card));
            }
            Paging(right,list.Count,page,12,i=>{page=i;Draw();});
        }
        paint[ProgressTab]=Draw;return WorkPanel(left,scroll,290);
    }

}

