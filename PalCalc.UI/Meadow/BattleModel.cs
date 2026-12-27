using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Globalization;
using System.IO;
using System.Text.Json;
using PalCalc.Model;
using static Meadow.UI;
namespace Meadow;
internal partial class Planner {

    sealed record Encounter(string Name,string Types,int Level,int HP=0,double Guard=0,string Shift="",string Slab="",bool Tower=false);
    static readonly string[] elements8=BattleEffects.Elements;
    static Encounter[] Encounters(){
        List<Encounter> all=new(){
            new("Xenolord • Ultra","Dark Dragon",80,2562000,91.5,"","DarkMechaDragon_2"),
            new("Bellanoir","Dark",35,333000,0,"","NightLady"),
            new("Bellanoir Libero","Dark",45,411000,60,"Ice","NightLady_Dark"),
            new("Bellanoir Libero • Ultra","Dark",80,2394000,91,"Ice","NightLady_Dark_2"),
            new("Blazamut Ryu","Dragon Fire",55,512680,60,"Electric","KingBahamut_Dragon"),
            new("Blazamut Ryu • Ultra","Dragon Fire",80,2550000,91,"Electric","KingBahamut_Dragon_2"),
            new("Xenolord","Dark Dragon",65,1414000,65,"","DarkMechaDragon"),
            new("Moon Lord","Neutral",50,422500,0,"","YakushimaBoss002"),
            new("Moon Lord • Master","Neutral",80,2352000,75,"","YakushimaBoss002_2"),
            new("Hartalis","Grass Water",70,972000,50,"Neutral","LegendDeer"),
            new("Hartalis • Ultra","Grass Water",80,1952000,80,"Neutral","LegendDeer_2")};
        void Tower(string name,string type,int normal,int hard){
            all.Add(new(name+" • Hard",type,hard,Tower:true));all.Add(new(name,type,normal,Tower:true));
        }
        Tower("Zoe & Grizzbolt","Electric",10,72);Tower("Lily & Lyleen","Grass",20,74);
        Tower("Axel & Orserk","Dragon Electric",30,76);Tower("Marcus & Faleris","Fire",40,78);
        Tower("Victor & Shadowbeak","Dark",50,80);Tower("Saya & Selyne","Dark Neutral",55,80);
        Tower("Bjorn & Bastigor","Ice",60,80);Tower("Auri & Shaolong","Dragon Water",68,80);Tower("Zenara & Astralym","None",80,100);
        all.AddRange(elements8.Select(x=>new Encounter("Practice • "+x,x,0)));return all.ToArray();
    }
    static bool Beats(string a,string b)=>(a,b) switch{
        ("Dark","Neutral") or ("Dragon","Dark") or ("Ice","Dragon") or ("Fire","Ice" or "Grass") or
        ("Water","Fire") or ("Electric","Water") or ("Ground","Electric") or ("Grass","Ground")=>true,_=>false};
    static double ElementRate(string a,string[] target){
        int net=0;foreach(var b in target)net+=Beats(a,b)?1:Beats(b,a)?-1:0;
        return net>0?Math.Pow(1.5,net):net<0?Math.Pow(.5,-net):1;
    }
    sealed record Strike(string Name,string Type,double Damage,double Time,bool Fruit);
    sealed record Combatant(FieldCard Card,MatchRow Row,Vitals Stats,string[] Build,Strike[] Moves,double Offense,double Bulk,double Score,int Compared=0,int Trust=0);
    Dictionary<string,ActiveSkill> actions8;
    Dictionary<string,(int Level,ActiveSkill Attack)[]> learn8;
    static string MoveType(ActiveSkill skill)=>skill.Element?.InternalName switch{
        "Leaf"=>"Grass","Earth"=>"Ground","Normal"=>"Neutral","Electricity"=>"Electric",
        "Water" or "Ice" or "Fire" or "Dark" or "Dragon"=>skill.Element.InternalName,
        _=>skill.Element?.Name??"Elementless"
    };
    static bool Usable(ActiveSkill m)=>m?.Name!=null&&m.Power>0&&m.CooldownSeconds>0&&
        m.InternalName is not ("SelfDestruct" or "SelfDestruct_Bee" or "SelfExplosion");
    ActiveSkill[] fruits8;
    void IndexMoves(){
        if(actions8!=null)return;
        var db=PalDB.LoadEmbedded();
        actions8=db.ActiveSkills.Where(Usable)
            .GroupBy(a=>Fold(a.Name)).ToDictionary(g=>g.Key,g=>g.OrderByDescending(a=>a.Power).First());
        fruits8=actions8.Values.Where(x=>x.HasSkillFruit&&atlas.Goods.ContainsKey("SkillCard_"+x.InternalName)).ToArray();
        var ids=db.ActiveSkills.Where(Usable).GroupBy(m=>m.InternalName).ToDictionary(g=>g.Key,g=>g.First());
        learn8=db.Pals.GroupBy(p=>p.InternalName).ToDictionary(g=>g.Key,g=>g.First().InternalAttackLeveling.Where(t=>ids.ContainsKey(t.AttackInternalId)).Select(t=>(t.Level,ids[t.AttackInternalId])).ToArray());
        (int,string)[] astral=[(1,"Earthgrazer"),(7,"Cascade Shower"),(15,"Hyper Blazar"),(22,"Dragon Meteor"),(30,"Rocky Impact"),(40,"Holy Burst"),(50,"Meteorain"),(70,"Psycho Gravity")];
        learn8["WorldTreeDragon"]=astral.Where(t=>actions8.ContainsKey(Fold(t.Item2))).Select(t=>(t.Item1,actions8[Fold(t.Item2)])).ToArray();
    }
    IEnumerable<ActiveSkill> Native8(FieldCard c,int level){
        if(learn8.TryGetValue(c.Id,out var known)&&known.Length>0){
            foreach(var x in known)if(x.Level<=level)yield return x.Attack;
            yield break;
        }
        foreach(var s in c.Moves){
            var name=s.Split(' ',StringSplitOptions.RemoveEmptyEntries);
            if(name.Length>2&&int.TryParse(name[1],out var lv)&&lv<=level&&actions8.TryGetValue(Fold(string.Join(" ",name.Skip(2))),out var a))yield return a;
        }
    }
    IEnumerable<CombatChoice> CombatPool(string id,PalInstance p,int preset,bool readyOnly,bool direct){
        foreach(var (name,effect) in BattleEffects.All){
            if(name=="Homeostasis"||!PassiveCatalog.Named.TryGetValue(name,out var trait))continue;
            if(preset==2&&(effect.Health<0||effect.Defense<0||effect.Attack<0))continue;
            if(preset==4&&trait.Rank>3)continue;
            if(preset==5&&effect.Attack<=0)continue;
            bool learned=PassiveCatalog.Carries(p,trait);
            if(!learned&&direct&&!trait.SupportsSurgery)continue;
            bool possible=PassiveCatalog.Legal(id,name);
            if(!learned&&!possible&&(PassiveCatalog.NoEgg.Contains(id)||Donors.Get(id,trait)==null))continue;
            var route=learned||direct?null:Donors.Get(id,trait);
            bool usable=trait.SupportsSurgery&&(trait.SurgeryRequiredItem==null||ManualKey(trait)||StockCount(trait.SurgeryRequiredItem)>0);
            bool copy=!direct&&p==null&&Donors.Held(trait,id)&&!PassiveCatalog.NoEgg.Contains(id);
            if(readyOnly&&!learned&&!usable&&route==null&&!copy)continue;
            int effort=learned?0:route!=null?1:copy?2:usable?3:PassiveCatalog.Innate[trait.InternalName].Contains(PassiveCatalog.Species[id])?4:
                trait.RandomInheritanceAllowed?5:trait.SurgeryRequiredItem==null?6:7;
            yield return new(name,effect,effort);
        }
    }
    static readonly double[] whalePower=[1.1,1.3,1.6,2,2.5];
    sealed record FightInput(FieldCard Card,MatchRow Row,Vitals Raw,int Trust,AttackOption[] Options,Exposure[] Enemy,
        CombatChoice[] Choices,string[] Actual,string Keep,double Factor);
    List<Combatant> Combat(string types,int pool,int preset,int style,bool fruit,bool free,int level,double guard,double contact,double delay,
        bool readyOnly=false,bool direct=false,int trust=10,bool awakened=false,double sameType=1.5,double ownedAlpha=1.2)
=> 
        PrepareCombat(types,pool,preset,style,fruit,free,level,guard,contact,delay,readyOnly,direct,trust,awakened,sameType,ownedAlpha)(default);
    Func<System.Threading.CancellationToken,List<Combatant>> PrepareCombat(string types,int pool,int preset,int style,bool fruit,bool free,int level,double guard,double contact,double delay,
        bool readyOnly=false,bool direct=false,int trust=10,bool awakened=false,double sameType=1.5,double ownedAlpha=1.2)
{
        IndexMoves();
        var target=types.Split(' ',StringSplitOptions.RemoveEmptyEntries);
        var db=PalDB.LoadEmbedded();
        bool current=pool==1;
        direct&=pool==2;
        IEnumerable<(FieldCard,MatchRow)> group=pool==0?atlas.Pals.Select(x=>(x,(MatchRow)null)):Candidates(free).Select(r=>(atlas.Species[Species(r.Pal)],r));
        var work=new List<FightInput>();
        foreach(var (card,row) in group){
            var p=row?.Pal;
            var known=current?p.AvailableActiveSkills(db).Concat(p.EquippedActiveSkills??[]).Concat(Native8(card,p.Level)):
                Native8(card,level).Concat(p?.ActiveSkills??[]).Concat(p?.EquippedActiveSkills??[]);
            var moves=known.Where(Usable).DistinctBy(m=>m.Name).ToArray();
            var held=moves.Select(m=>m.Name).ToHashSet();
            var kin=Types(card);
            var options=(fruit?moves.Concat(fruits8).DistinctBy(m=>m.Name):moves.AsEnumerable()).Select(m=>{
                string type=MoveType(m);
                double power=m.Power*ElementRate(type,target)*(type!="Elementless"&&kin.Contains(type)?sameType:1);
                return new AttackOption(m.Name,type,power,m.CooldownSeconds,!held.Contains(m.Name),BattleEffects.Index(type));
            }).ToArray();
            if(options.Length==0)continue;
            var enemy=target.Select(t=>new Exposure(BattleEffects.Index(t),ElementRate(t,kin))).ToArray();
            int rank=current?TrainingMath.Rank(Meta(p)?.Points??0):trust;
            var raw=Stats8(card,current?p:null,level,trust:rank,awakened:!current&&awakened,
                alphaMultiplier:p?.IsAlpha==true?ownedAlpha:1.0);
            string keep=card.Id=="WorldTreeDragon"&&(p==null||PassiveCatalog.Carries(p,PassiveCatalog.Named["Homeostasis"]))?"Homeostasis":null;
            double factor=card.Id=="KingWhale"?whalePower[current?Stars(p):4]:1;
            work.Add(new(card,row,raw,rank,options,enemy,current?[]:CombatPool(card.Id,p,preset,readyOnly,direct).ToArray(),current?Skills(p):null,keep,factor));
        }
        return token=>{
            token.ThrowIfCancellationRequested();
            var scores=new Combatant[work.Count];
            // Copy the roster, source decisions and settings above on the UI thread.
            // Only numerical work and immutable data are shared by the workers.
            System.Threading.Tasks.Parallel.For(0,work.Count,new System.Threading.Tasks.ParallelOptions{CancellationToken=token,MaxDegreeOfParallelism=Math.Min(6,Environment.ProcessorCount)},i=>{
                var w=work[i];
                double coefficient=.008*w.Raw.Attack*contact*(1-guard/100)*w.Factor;
                var engine=new BattleSearch(w.Options,w.Enemy,style,delay,coefficient,w.Raw.HP*w.Raw.Defense/1000);
                var pick=current?engine.Current(w.Actual):engine.Solve(w.Choices.Where(t=>engine.Relevant(t.Mod))
                    .OrderByDescending(t=>t.Mod.Attack+t.Mod.Defense*.5+t.Mod.Haste).ThenBy(t=>t.Name,StringComparer.Ordinal).ToArray(),preset,w.Keep);
                var mod=pick.Mod;
                var adjusted=new Vitals(w.Raw.HP*(1+mod.Health*.01),w.Raw.Attack*(1+mod.Attack*.01),w.Raw.Defense*(1+mod.Defense*.01));
                var chosen=new[]{pick.Moves.A,pick.Moves.B,pick.Moves.C}.Where(s=>s.Rate>0).Select(s=>{
                    var m=w.Options[s.Id];
                    return new Strike(m.Name,m.Element,s.Hit*coefficient*(1+mod.Attack*.01),1/s.Rate,m.Fruit);
                }).ToArray();
                scores[i]=new(w.Card,w.Row,adjusted,pick.Names,chosen,pick.Offense,pick.Bulk,pick.Score,pick.Compared,w.Trust);
            });
            return scores.OrderByDescending(x=>x.Score).ThenByDescending(x=>x.Offense).ThenBy(x=>x.Card.Name).ToList();
        };
    }
    static List<Combatant> Assemble(IEnumerable<Combatant> ranks,int seats,int cap,bool theory,bool tower=false){
        var team=new List<Combatant>();
        var taken=new Dictionary<string,int>();
        foreach(var x in ranks){
            if(tower&&x.Card.Id=="KingWhale")continue;
            int allowed=x.Card.Id is "WorldTreeDragon" or "KingWhale"?1:cap;
            int n=Math.Min(seats-team.Count,Math.Min(allowed-taken.GetValueOrDefault(x.Card.Id),theory?seats:1));
            if(n<1)continue;
            taken[x.Card.Id]=taken.GetValueOrDefault(x.Card.Id)+n;
            for(int i=0;i<n;i++)team.Add(x);
            if(team.Count==seats)break;
        }
        return team;
    }

}

