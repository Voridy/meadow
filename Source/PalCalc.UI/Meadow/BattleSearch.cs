using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;

namespace Meadow;

internal readonly record struct AttackOption(string Name,string Element,double Power,double Seconds,bool Fruit,int Type);
internal readonly record struct Slot(int Id,double Hit,double Rate,bool Fruit):IComparable<Slot>{
    public double Value=>Hit*Rate;
    public int CompareTo(Slot other){
        int x=other.Value.CompareTo(Value);
        if(x==0)x=Fruit.CompareTo(other.Fruit);
        if(x==0)x=other.Hit.CompareTo(Hit);
        return x==0?Id.CompareTo(other.Id):x;
    }
}
internal readonly record struct Loadout(Slot A,Slot B,Slot C,double Dps,double Burst){
    internal int Fruits=>(A.Fruit?1:0)+(B.Fruit?1:0)+(C.Fruit?1:0);
    internal double Value(bool burst)=>burst?Burst:Dps;
    internal static Loadout Make(Slot a,Slot b,Slot c,double capacity){
        if(a.Hit<b.Hit)(a,b)=(b,a);
        if(b.Hit<c.Hit)(b,c)=(c,b);
        if(a.Hit<b.Hit)(a,b)=(b,a);
        double first=Math.Min(a.Rate,capacity);capacity-=first;
        double second=Math.Min(b.Rate,capacity);capacity-=second;
        return new(a,b,c,a.Hit*first+b.Hit*second+c.Hit*Math.Min(c.Rate,capacity),a.Hit+b.Hit+c.Hit);
    }
    internal static bool Better(Loadout x,Loadout y,bool burst){
        double delta=x.Value(burst)-y.Value(burst);
        if(Math.Abs(delta)>1e-9)return delta>0;
        if(x.Fruits!=y.Fruits)return x.Fruits<y.Fruits;
        return x.Value(!burst)>y.Value(!burst)+1e-9;
    }
}

// Optimize the three slots jointly. Sorting by hit / cooldown alone overvalues
// short attacks that all need the same animation time. The unconstrained sum
// for a triple bounds its score even when the three casts won't fit.
internal sealed class RotationSearch(AttackOption[] moves,double cast,bool burst){
    readonly Dictionary<(UInt128,int),Loadout> cache=new();
    readonly Slot[] scratch=new Slot[moves.Length];
    readonly double cap=1/cast;
    internal Loadout Best(UInt128 boost,int haste){
        if(cache.TryGetValue((boost,haste),out var result))return result;
        int n=moves.Length;
        double recovery=Math.Max(.1,1-haste/100d);
        Slot a=default,b=default,c=default;
        for(int i=0;i<n;i++){
            ref readonly var m=ref moves[i];
            var s=scratch[i]=new Slot(i,m.Power*(1+Buff.Get(boost,m.Type)/100d),1/Math.Max(cast,m.Seconds*recovery),m.Fruit);
            if(Prefer(s,a)){c=b;b=a;a=s;}
            else if(Prefer(s,b)){c=b;b=s;}
            else if(Prefer(s,c))c=s;
        }
        bool Prefer(Slot x,Slot y)=>burst?(x.Hit>y.Hit||x.Hit==y.Hit&&(x.Fruit!=y.Fruit?!x.Fruit:x.CompareTo(y)<0)):x.CompareTo(y)<0;
        result=Loadout.Make(a,b,c,cap);
        if(!burst&&n>3&&a.Rate+b.Rate+c.Rate>cap+1e-12){
            Array.Sort(scratch);
            for(int i=0;i<n-2;i++){
                var u=scratch[i];
                if(u.Value+scratch[i+1].Value+scratch[i+2].Value<result.Dps-1e-9)break;
                for(int j=i+1;j<n-1;j++){
                    var v=scratch[j];double pair=u.Value+v.Value;
                    if(pair+scratch[j+1].Value<result.Dps-1e-9)break;
                    for(int k=j+1;k<n;k++){
                        var w=scratch[k];
                        if(pair+w.Value<result.Dps-1e-9)break;
                        var trial=Loadout.Make(u,v,w,cap);
                        if(Loadout.Better(trial,result,false))result=trial;
                    }
                }
            }
        }
        cache[(boost,haste)]=result;
        return result;
    }
}

internal sealed record BattlePick(string[] Names,Buff Mod,Loadout Moves,double Offense,double Bulk,double Score,int Compared);
internal readonly record struct CombatChoice(string Name,Buff Mod,int Effort);
internal readonly record struct Exposure(int Element,double Factor);
internal sealed class BattleSearch {
    readonly AttackOption[] options;
    readonly RotationSearch rotations;
    readonly Exposure[] enemy;
    readonly int style;
    readonly double coefficient,durability;
    readonly UInt128 outgoing,incoming;
    readonly Loadout[] neutral=new Loadout[4];
    readonly bool burst;
    double bestScore=-1,bestOff,bestBulk;
    int bestCost=int.MaxValue,bestSkills,compared;
    Buff bestMod;
    Loadout best;
    int a,b,c,d;
    internal BattleSearch(AttackOption[] moves,Exposure[] target,int metric,double cast,double damage,double bulk){
        enemy=target;options=moves;style=metric;coefficient=damage;durability=bulk;burst=style==3;
        foreach(var m in moves)outgoing|=Buff.Tag(m.Type,255);
        foreach(var m in target)incoming|=Buff.Tag(m.Element,255);
        rotations=new(moves,cast,burst);
        for(int i=0;i<4;i++)neutral[i]=rotations.Best(0,15*i);
    }
    internal bool Relevant(Buff effect)=>effect.Attack>0||effect.Defense>0||effect.Health>0||effect.Haste>0||
        (effect.Power&outgoing)!=0||(effect.Resist&incoming)!=0||effect.Drain>0||effect.Regen>0||effect.Control!=0;
    double Bulk(Buff e){
        double exposure=0;
        foreach(var x in enemy)exposure+=x.Factor*Math.Max(.01,1-Buff.Get(e.Resist,x.Element)*.01);
        return durability*(1+.01*e.Health)*(1+.01*e.Defense)*enemy.Length/Math.Max(.01,exposure);
    }
    internal static double Score(int style,double dps,double bulk,double burst)=>style switch{
        1=>dps,2=>bulk*Math.Pow(dps,.2),3=>burst,_=>dps*Math.Sqrt(bulk)};
    static int Utility(Buff buff)=>buff.Drain*10000+buff.Regen*10+BitOperations.PopCount((uint)buff.Control);
    internal BattlePick Current(string[] names){
        var mod=BattleEffects.Sum(names);
        var x=rotations.Best(mod.Power,mod.Haste);
        double power=coefficient*(1+.01*mod.Attack),bulk=Bulk(mod);
        return new(names,mod,x,power*x.Dps,bulk,Score(style,power*x.Dps,bulk,power*x.Burst),1);
    }
    internal BattlePick Solve(CombatChoice[] pool,int preset,string keep=null){
        int n=pool.Length;
        Buff locked=keep==null?default:BattleEffects.All[keep];
        int slots=4-(keep==null?0:1);
        if(n<=slots){
            var selected=pool.Select(f=>f.Name).ToList();
            if(keep!=null)selected.Insert(0,keep);
            return Current(selected.ToArray());
        }
        // Astralym keeps its original quest passive in one of the four slots.
        if(slots==3){pool=[new(keep,locked,0),..pool];n++;}
        bool lifesteal=preset==3&&pool.Any(p=>p.Mod.Drain>0);
        bool specialist=preset==1&&pool.Any(p=>(p.Mod.Power&outgoing)!=0);
        for(int i=0;i<(slots==3?1:n-3);i++){
            var p=pool[i];
            for(int j=i+1;j<n-2;j++){
                Buff two=p.Mod+pool[j].Mod;int cost=p.Effort+pool[j].Effort;
                for(int k=j+1;k<n-1;k++){
                    Buff trio=two+pool[k].Mod;int fee=cost+pool[k].Effort;
                    for(int l=k+1;l<n;l++){
                        Buff e=trio+pool[l].Mod;
                        if(lifesteal&&e.Drain==0||specialist&&(e.Power&outgoing)==0)continue;
                        compared++;
                        double bulk=Bulk(e),power=coefficient*(1+.01*e.Attack);
                        UInt128 boost=e.Power&outgoing;
                        var x=neutral[e.Haste/15];
                        if(boost!=0){
                            // Even if every hit got the largest elemental buff,
                            // the unboosted optimum scales by at most this much.
                            int ceiling=0;
                            for(var h=boost;h!=0;h>>=8)ceiling=Math.Max(ceiling,(byte)h);
                            double upper=power*(1+.01*ceiling);
                            if(Score(style,upper*x.Dps,bulk,upper*x.Burst)<bestScore*(1-1e-12))continue;
                            x=rotations.Best(boost,e.Haste);
                        }
                        double off=power*x.Dps,score=Score(style,off,bulk,power*x.Burst);
                        int effort=fee+pool[l].Effort;
                        double tolerance=1e-11*Math.Max(1,bestScore);
                        if(score<bestScore-tolerance)continue;
                        if(score<=bestScore+tolerance){
                            if(bulk<bestBulk-1e-8)continue;
                            if(Math.Abs(bulk-bestBulk)<1e-8){
                                if(off<bestOff-1e-9)continue;
                                if(Math.Abs(off-bestOff)<1e-9&&(effort>bestCost||effort==bestCost&&Utility(e)<=bestSkills))continue;
                            }
                        }
                        bestScore=score;bestBulk=bulk;bestOff=off;best=x;bestCost=effort;bestMod=e;bestSkills=Utility(e);
                        a=i;b=j;c=k;d=l;
                    }
                }
            }
        }
        return new([pool[a].Name,pool[b].Name,pool[c].Name,pool[d].Name],bestMod,best,bestOff,bestBulk,bestScore,compared);
    }
}
