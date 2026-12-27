using System;
using System.Linq;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using PalCalc.Model;
using PalCalc.UI.ViewModel.Mapped;
using PalCalc.UI.ViewModel.Solver;
using static Meadow.UI;
namespace Meadow;

internal partial class Planner {
    static string Sex(PalGender gender)=>gender==PalGender.MALE?"♂":gender==PalGender.FEMALE?"♀":"–";
    static string SexColor(PalGender gender)=>gender==PalGender.MALE?Blue:gender==PalGender.FEMALE?"#FFA3BD":Dim;
    TextBox Search(DockPanel pane,string hint,Action<string> action){
        var box=Field(hint,action,out var frame);pane.Place(frame.Sp(0,0,0,13),Dock.Top);
        box.Text=query;box.CaretIndex=box.Text.Length;
        if(!Entry.testing && !busy)Later(()=>{if(box.IsLoaded && drop=="")box.Focus();});
        return box;
    }
    DockPanel Section(string heading,FrameworkElement controls, out TextBlock number){
        var shell=picker.Add(new DockPanel());
        var top=shell.Place(new DockPanel().Sp(0,0,0,6),Dock.Top);
        if(controls!=null)top.Place(controls,Dock.Right);
        number=T("",11.5,Dim,true).Sp(7);top.Add(Row(T(heading,13,Ink,true),number));
        return shell;
    }
    void Picker(bool skills){
        var pane=Section(skills?"Choose passives":"Choose a target",skills?
            Btn(new[]{"For target","Ready","All skills"}[sourceFilter]+"   ▾",()=>{sourceFilter=(sourceFilter+1)%3;Refresh();},Card,Line,12,35)
                .Tip("Cycle between compatible passives, available sources and the full reference. Hover over a row for acquisition steps."):
            null,out var number);
        var wrap=new System.Windows.Controls.Primitives.UniformGrid{Columns=skills?1:2,VerticalAlignment=VerticalAlignment.Top};
        var scroll=Scroll(wrap);
        var index=owned.GroupBy(p=>p.Pal).ToDictionary(g=>g.Key,g=>g.Count());
        var av=target.AvailablePassiveSkills.Passives;
        Action first=null;
        void Render(){
            wrap.Columns=skills?1:2;
            string q=Fold(query);first=null;
            wrap.Children.Clear();
            if(skills){
                var chosen=req.AsEnumerable().ToHashSet();
                string id=spec.TargetPal?.ModelObject.InternalName;
                var rows=av.Where(o=>Fold(o.Passive.Name.Value+" "+o.Passive.Description?.Value).Contains(q))
                    .Select(a=>{
                        var t=a.Passive.ModelObject;
                        var info=Source(id,t.Name,wild:a.Availability.Wild?.IsAvailable==true);
                        bool wildMate=controls.MaxWildPals>0&&a.Availability.Owned.IsAvailable;
                        bool can=info.Legal&&a.IsAvailable&&(info.Ready||wildMate||a.Availability.Wild?.IsAvailable==true);
                        if(wildMate&&!info.Ready&&info.Legal)info=info with{Short=info.Short+" · try wild mate"};
                        return (a,info,can);
                    }).Where(x=>chosen.Contains(x.a.Passive)||sourceFilter==2||(sourceFilter==1?x.can:x.info.Legal))
                    .OrderByDescending(x=>x.can).ThenByDescending(x=>x.info.Legal)
                    .ThenByDescending(x=>x.a.Passive.Rank).ThenBy(x=>x.a.Passive.Name.Value);
                foreach(var (a,info,can) in rows){
                    var skill=a.Passive;var selected=chosen.Contains(skill);var col=Rank(skill.Rank);
                    var d=new DockPanel();d.Place(Badge(skill,19).Sp(0,0,10),Dock.Left);
                    d.Place(I(selected?"\uE73E":"\uE710",14,selected?Mint:Dim).Sp(7),Dock.Right);
                    d.Add(Col(T(skill.Name.Value,13.5,col,true),T(info.Short,11.5,Hue(info)).Sp(0,3)));
                    Action toggle=()=>Toggle(skill);
                    var b=Btn(d,toggle,selected?"#183D3A":Side,selected?Mint:Line,9,48);
                    b.IsEnabled=selected||(chosen.Count<4&&can);b.HorizontalContentAlignment=HorizontalAlignment.Stretch;
                    b.Tip(info.Tip+(can||!info.Legal?"":"\n\nThis search has no confirmed source. Review inventory, pairing and surgery settings."));ToolTipService.SetShowOnDisabled(b,true);
                    wrap.Add(b.Sp(0,0,5,5));if(b.IsEnabled)first??=toggle;
                }
            }else{
                foreach(var p in PalViewModel.All.Where(x=>Fold(x.Label.Value).Contains(q)).OrderByDescending(x=>Fold(x.Name.Value).StartsWith(q)).ThenBy(x=>x.ModelObject.Id)){
                    var selected=p.Equals(spec.TargetPal);var qty=index.GetValueOrDefault(p.ModelObject);
                    var tile=new DockPanel();
                    var name=T(p.Name.Value,11.5,selected?Mint:Ink,true);
                    tile.Place(Img(p.Icon,40).Sp(0,0,5),Dock.Left);tile.Add(name);
                    Action pick=()=>Pick(p);first??=pick;
                    var b=Btn(tile,pick,selected?"#1D362D":Card,selected?Mint:Card,3,45);
                    b.HorizontalContentAlignment=HorizontalAlignment.Stretch;
                    wrap.Add(b.Sp(0,0,5,5)).Tip(p.Label.Value+"   ·   "+qty+" owned");
                }
            }
            number.Text=wrap.Children.Count.ToString()+(skills?"":" / "+PalViewModel.All.Count);
            if(wrap.Children.Count==0)wrap.Columns=1;
            if(first==null && wrap.Children.Count==0)wrap.Add(T(skills && counts.Count==0?"Select a player or switch to All skills.":"No matches. Try another search.",14,Dim,false,true).Sp(0,15));
        }
        var edit=Search(pane,skills?"Search passives or effects":"Search target Pal",q=>{query=q;scroll.ScrollToTop();Render();});
        edit.KeyDown+=(s,e)=>{if(e.Key==Key.Enter && Keyboard.Modifiers==ModifierKeys.None){first?.Invoke();e.Handled=true;}};
        pane.Add(scroll);Render();
    }
    void Roster(){
        var pane=Section("My Pals",Btn("Choose target",()=>Switch("Target")),out var num);
        var rows=Col();
        var scroll=Scroll(rows);
        var all=owned.Select(p=>{
            var pal=PalViewModel.Make(p.Pal);
            var traits=p.PassiveSkills.Select(PassiveSkillViewModel.Make).ToList();
            string name=pal.Name.Value+(string.IsNullOrWhiteSpace(p.NickName)?"":"  ·  "+p.NickName);
            var gender=p.Gender.ToString().ToLowerInvariant();
            var term=Fold(name+" "+string.Join(" ",traits.Select(x=>x.Name.Value))+" "+p.Location.Type);
            return new {p,pal,traits,name,gender,term};
        }).OrderBy(x=>x.name).ThenByDescending(x=>x.p.Level).ToList();
        void Fill(){
            var words=query.ToLowerInvariant().Split(' ',StringSplitOptions.RemoveEmptyEntries);
            var filtered=all.Where(x=>words.All(q=>q is "male" or "female"?q==x.gender:x.term.Contains(Fold(q)))).ToList();
            num.Text=$"{filtered.Count:N0} / {owned.Count:N0}";rows.Children.Clear();scroll.ScrollToTop();
            int shown=0;
            void Next(){
                foreach(var x in filtered.Skip(shown).Take(60)){
                    var d=new DockPanel();
                    d.Place(Img(x.pal.Icon,38).Sp(0,0,7),Dock.Left);
                    d.Place(IconBtn("\uE76C","Use as target",()=>Pick(x.pal)).Sp(8),Dock.Right);
                    var data=Col();
                    var nm=new DockPanel();nm.Place(T(Sex(x.p.Gender),17,SexColor(x.p.Gender),true).Sp(0,0,8),Dock.Left);
                    nm.Place(T("Lv. "+x.p.Level,12,Dim).Sp(8),Dock.Right);
                    nm.Add(T(x.name,13,Ink,true));data.Add(nm);
                    var chips=data.Add(new WrapPanel());
                    foreach(var a in x.traits)chips.Add(T(a.Name.Value,12,Rank(a.Rank),true).Sp(0,4,15).Tip(a.Description?.Value));
                    d.Add(data);rows.Add(Box(d,Card,8,7,Line).Sp(0,0,7,8));shown++;
                }
                if(shown<filtered.Count){
                    Button more=null;more=Btn("Show more Pals",()=>{rows.Children.Remove(more);Next();});rows.Add(more);
                }
            }
            Next();if(filtered.Count==0)rows.Add(T("No Pals match the current search and player filters.",14,Dim,false,true).Sp(0,12));
        }
        Search(pane,"Name, passive, nickname or sex",q=>{query=q;Fill();});pane.Add(scroll);Fill();
    }
}

