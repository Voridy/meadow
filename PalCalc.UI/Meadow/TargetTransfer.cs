using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using PalCalc.Model;
using PalCalc.UI.ViewModel.Mapped;
using static Meadow.UI;
namespace Meadow;

internal partial class Planner {
    // A finished build can include moves that cannot appear on the hatchling.
    // Keep the entire list visible, but only ask PalCalc for inheritance constraints.
    internal sealed record TargetInfo(string Id,string[] Moves,int Level,int Job,bool Alpha);
    sealed record MoveStep(string Name,ActiveSkill Skill,int Learn,string Fruit){
        public bool Native=>Learn>0;
        public bool Inherit=>Skill?.CanInherit==true;
        public bool Required=>!Native&&Fruit==null&&Inherit;
        public bool Unavailable=>!Native&&Fruit==null&&!Inherit;
    }
    TargetInfo handoff;
    string handoffId,handDesk;
    Dictionary<string,ActiveSkill> transferMoves;
    MoveStep[] MoveSteps(string id,string[] names,int level){
        if(names==null||names.Length==0||atlas==null||!atlas.Species.TryGetValue(id,out var card))return [];
        IndexMoves();
        transferMoves??=PalDB.LoadEmbedded().ActiveSkills.Where(a=>!string.IsNullOrEmpty(a.Name))
            .GroupBy(a=>Fold(a.Name)).ToDictionary(g=>g.Key,g=>g.OrderByDescending(a=>a.Power).First());
        var native=Native8(card,level).Select(m=>Fold(m.Name)).ToHashSet();
        return names.Where(n=>!string.IsNullOrWhiteSpace(n)).DistinctBy(Fold).Select(n=>{
            var skill=transferMoves.GetValueOrDefault(Fold(n));
            int learn=0;
            if(native.Contains(Fold(n))){
                learn=(learn8.GetValueOrDefault(id)??[]).Where(a=>a.Level<=level&&Fold(a.Attack.Name)==Fold(n))
                    .Select(a=>a.Level).DefaultIfEmpty(level).Min();
            }
            string fruit=skill?.HasSkillFruit==true?"SkillCard_"+skill.InternalName:null;
            if(fruit!=null&&!atlas.Goods.ContainsKey(fruit))fruit=null;
            return new MoveStep(n,skill,learn,fruit);
        }).ToArray();
    }
    MoveStep[] MoveSteps(Objective t){
        var moves=MoveSteps(t.Id,t.Moves,t.Level);
        if(t.HatchMoves?.Length is not >0)return moves;
        var atHatch=t.HatchMoves.Select(Fold).ToHashSet();
        return moves.Select(m=>atHatch.Contains(Fold(m.Name))?m with{Learn=0,Fruit=null}:m).ToArray();
    }
    TargetInfo ActiveHandoff(){
        if(spec?.TargetPal==null||desk==null||atlas==null)return null;
        if(handDesk!=deskFile||handoffId!=spec.Id){
            handoff=null;handoffId=spec.Id;handDesk=deskFile;
            if(desk.Options.TryGetValue("target."+spec.Id,out var json)){
                try{handoff=JsonSerializer.Deserialize<TargetInfo>(json);}
                catch(JsonException){handoff=null;}
            }
        }
        return handoff?.Id==spec.TargetPal.ModelObject.InternalName?handoff:null;
    }
    void RememberHandoff(TargetInfo context){
        if(desk==null||spec?.Id==null||target.InitialPalSpecifier==null)return;
        string k="target."+spec.Id;
        if(context==null){if(desk.Options.Remove(k))PersistDesk();return;}
        handoff=context;handoffId=spec.Id;handDesk=deskFile;
        SaveOpt(k,JsonSerializer.Serialize(context));
    }
    static string BuildKey(IEnumerable<string> traits)=>string.Join("|",traits.Select(Fold).Distinct().Order(StringComparer.Ordinal));
    static Objective WorkerTarget(JobPick x)=>new("Pal",x.Card.Id,1,x.Card.Name,x.Build,WorkJob:x.Job,Alpha:x.Alpha&&x.Card.Id=="Sekhmet"&&x.Job is 4 or 7);
    static Objective FinderTarget(PalInstance p)=>new("Pal",Species(p),1,p.Pal.Name,Skills(p),Moves:
        (p.EquippedActiveSkills??[]).OfType<ActiveSkill>().Select(a=>a.Name).Distinct().ToArray(),Level:Math.Max(80,p.Level),Alpha:p.IsAlpha==true);
    static Objective CombatTarget(Combatant x,int pool,int level)=>new("Pal",x.Card.Id,1,x.Card.Name,x.Build,pool!=1,
        x.Row==null?null:[KeyOf(x.Row.Pal)],x.Moves.Select(m=>m.Name).ToArray(),pool==1?Math.Max(80,x.Row.Pal.Level):level);
    static List<Objective> TeamTargets(IEnumerable<Combatant> team,int pool,int level)=>
        team.Select(x=>CombatTarget(x,pool,level)).GroupBy(t=>(t.Id,Traits:BuildKey(t.Traits),Moves:BuildKey(t.Moves),t.Level))
            .Select(g=>g.First() with{Count=g.Count(),Owners=pool==0?null:g.SelectMany(t=>t.Owners).ToArray()}).ToList();

    // 9.2's current-team export lost the passive list, but kept the IDs.
    // Never look outside the selected player's roster to rebuild it.
    Objective[] RecoverBuilds(Objective t){
        if(t.Traits!=null||t.Owners==null||t.Moves?.Length is not >0)return [t];
        var ids=t.Owners.ToHashSet();
        return roster.Where(r=>Species(r.Pal)==t.Id&&ids.Contains(KeyOf(r.Pal))).GroupBy(r=>BuildKey(Skills(r.Pal)))
            .Select(g=>t with{Traits=Skills(g.First().Pal),Owners=g.Select(r=>KeyOf(r.Pal)).ToArray(),Count=g.Count(),Path=null}).ToArray();
    }
    void TargetNotice(string text)=>MessageBox.Show(text,"Breeding target",MessageBoxButton.OK,MessageBoxImage.Information);
    bool CanTransfer()=>save!=null&&spec!=null&&!solverInUse&&!goalSolving;
    Button TargetButton(Objective t){
        if(save==null||!portraits.ContainsKey(t.Id))return null;
        if(PassiveCatalog.NoEgg.Contains(t.Id))return Small("Acquisition info",()=>TargetNotice(PassiveCatalog.Limit(t.Id))).Tip(PassiveCatalog.Limit(t.Id));
        Button button=null;
        button=Small("Set breeding target",()=>{
            if(!CanTransfer()){TargetNotice("Wait for the current search or breeding queue to finish.");return;}
            if(atlas==null){TargetNotice(fieldLoading?"The move index is still loading. Try again in a moment.":"The move index is unavailable. Open Palpedia to reload it.");return;}
            var options=RecoverBuilds(t);
            if(options.Length==0){TargetNotice("This older goal has no saved passives. Its assigned Pals are missing from the current roster. Recreate the team in Combat.");return;}
            if(options.Length==1){BreedGoal(options[0]);return;}
            var menu=new ContextMenu();
            foreach(var option in options){
                var item=new MenuItem{Header=option.Count+" × "+option.Label+"   ·   "+(option.Traits.Length==0?"No passives":string.Join(" / ",option.Traits))};
                item.Click+=(s,e)=>BreedGoal(option);menu.Items.Add(item);
            }
            menu.PlacementTarget=button;menu.IsOpen=true;
        });
        button.Tip("Open a new breeding draft with this build. Review moves and passives before searching.");
        return button;
    }
    string Unresolved(Objective t){
        var unknown=(t.Traits??[]).Where(n=>!Traits.ContainsKey(Fold(n))).ToArray();
        if(unknown.Length>0)return "Unknown passive   ·   "+string.Join(", ",unknown);
        if((t.Traits??[]).DistinctBy(Fold).Count()>4)return "Choose at most four passives.";
        if(PassiveCatalog.NoEgg.Contains(t.Id))return PassiveCatalog.Limit(t.Id);
        foreach(var name in t.Traits??[]){
            var advice=Source(t.Id,name);
            if(!advice.Legal)return name+" · "+advice.Short+"\n"+advice.Tip;
        }
        var moves=MoveSteps(t);
        if(t.HatchMoves?.Any(n=>!moves.Any(m=>Fold(m.Name)==Fold(n)&&m.Inherit))==true)return "A requested hatch move cannot be inherited. Review the target.";
        if(moves.Any(m=>m.Unavailable))return "No acquisition method for "+string.Join(", ",moves.Where(m=>m.Unavailable).Select(m=>m.Name));
        if(moves.Count(m=>m.Required)>6)return "Choose at most six inherited attacks.";
        return null;
    }
    bool BreedGoal(Objective t,bool navigate=true){
        if(save==null||spec==null||solverInUse||navigate&&goalSolving||!portraits.TryGetValue(t.Id,out var card))return false;
        if(Unresolved(t) is {} error){if(navigate)TargetNotice(error);return false;}
        var defs=(t.Traits??[]).DistinctBy(Fold).Select(n=>Traits[Fold(n)]).ToArray();
        var moves=MoveSteps(t);
        // Start from a new spec. Reusing the previous result used to leave
        // its tree visible and risk overwriting that saved plan on the next run.
        New();
        spec.TargetPal=card;
        spec.RequiredAttacks.CopyFrom(new(moves.Where(m=>m.Required).Select(m=>m.Skill)));
        spec.OptionalPassives.CopyFrom(new());
        spec.RequiredGender=PalGenderViewModel.Wildcard;spec.MinIv_Attack=spec.MinIv_HP=spec.MinIv_Defense=0;
        req.CopyFrom(new PalSpecifierPassiveSkillCollectionViewModel(defs));
        handoff=new(t.Id,t.Moves??[],t.Level,t.WorkJob,t.Alpha);handoffId=spec.Id;handDesk=deskFile;
        mode="Skills";query="";dirty=false;completed=false;
        if(navigate)SelectPage(Breeding);
        Refresh();
        return true;
    }
    StackPanel BuildInstructions(bool edit){
        var targetInfo=ActiveHandoff();
        var box=Col();
        var inherited=spec.RequiredAttacks.AsModelEnumerable().ToList();
        var moves=targetInfo==null?Array.Empty<MoveStep>():MoveSteps(targetInfo.Id,targetInfo.Moves,targetInfo.Level);
        if(targetInfo?.Alpha==true)box.Add(Note("Alpha requested   ·   Check the hatch. The solver cannot guarantee Alpha status.",Gold));
        if(targetInfo?.Job is >=0 and <12)box.Add(Note(jobLabels[targetInfo.Job]+"   ·   Passives are breeding goals. Apply work upgrades separately.",Blue));
        if(moves.Length!=0||inherited.Count!=0){
            box.Add(T("Combat moves",15,Ink,true).Sp(0,6,0,5));
            foreach(var m in moves){
                bool selected=inherited.Contains(m.Skill);
                string method=selected?"Inherit":m.Native?"Learn at Lv "+m.Learn:m.Fruit!=null?"Skill Fruit":"Requires inheritance";
                var row=new DockPanel();
                row.Place(T(method,12,selected?Mint:m.Required?Gold:Blue,true),Dock.Right);
                row.Add(T(m.Name,13,Ink,true,true).Sp(0,0,6));
                box.Add(row.Sp(0,2,0,3));
                if(edit&&m.Inherit&&!m.Required){
                    var toggle=Tick("Require at hatch",selected,b=>{
                        var current=spec.RequiredAttacks.AsModelEnumerable().ToList();
                        if(b&&!current.Contains(m.Skill)&&current.Count<6)current.Add(m.Skill);
                        if(!b)current.Remove(m.Skill);
                        spec.RequiredAttacks.CopyFrom(new(current));dirty=results!=null;completed=false;Refresh();
                    });
                    toggle.IsEnabled=selected||inherited.Count<6;
                    box.Add(toggle);
                }
            }
            foreach(var a in inherited.Where(x=>moves.All(m=>!Equals(x,m.Skill))))box.Add(Note(a.Name+"   ·   Inherit",Mint));
            if(edit)box.Add(Note("Only moves marked Inherit constrain the search. Level-up and fruit moves stay on your build.",Dim,12));
        }
        return box;
    }
}
