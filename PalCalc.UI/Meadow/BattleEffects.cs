using System;
using System.Collections.Generic;
using System.Linq;
namespace Meadow;

// Each element owns one byte. Even four 30% bonuses fit without carrying
// into a neighboring element. Use integer percentages so ties stay stable.
internal readonly record struct Buff(int Attack=0,int Defense=0,int Health=0,int Haste=0,UInt128 Power=default,UInt128 Resist=default,
    int Drain=0,int Regen=0,int Control=0){
    internal static UInt128 Tag(int type,int amount)=>(UInt128)amount<<(type*8);
    internal static int Get(UInt128 field,int type)=>(byte)(field>>(type*8));
    public static Buff operator +(Buff a,Buff b)=>new(a.Attack+b.Attack,a.Defense+b.Defense,a.Health+b.Health,a.Haste+b.Haste,
        a.Power+b.Power,a.Resist+b.Resist,a.Drain+b.Drain,a.Regen+b.Regen,a.Control|b.Control);
}

internal static class BattleEffects {
    internal static readonly string[] Elements=["None","Fire","Water","Grass","Electric","Ground","Ice","Dragon","Dark","Neutral"];
    internal static int Index(string type)=>Math.Max(0,Array.IndexOf(Elements,type));
    static UInt128 E(string type,int pct)=>Buff.Tag(Index(type),pct);
    // Explicit v29 Pal effects. Trainer stats and tower-pair triggers never
    // contribute to an ordinary combatant. Control flags break numeric ties.
    internal static readonly Dictionary<string,Buff> All=new(){
        ["Abnormal"]=new(Resist:E("Neutral",10)),
        ["Aggressive"]=new(Attack:10,Defense:-10),
        ["Blood of the Dragon"]=new(Power:E("Dragon",10)),
        ["Botanical Barrier"]=new(Resist:E("Grass",10)),
        ["Brave"]=new(Attack:10),
        ["Brittle"]=new(Defense:-20),
        ["Burly Body"]=new(Defense:20,Control:1),
        ["Capacitor"]=new(Power:E("Electric",10)),
        ["Celestial Emperor"]=new(Power:E("Neutral",30)),
        ["Cheery"]=new(Resist:E("Dark",10)),
        ["Coldblooded"]=new(Power:E("Ice",10)),
        ["Conceited"]=new(Defense:-10),
        ["Coward"]=new(Attack:-10),
        ["Demon God"]=new(Attack:30,Defense:5),
        ["Diamond Body"]=new(Defense:30,Control:3),
        ["Divine Dragon"]=new(Power:E("Dragon",30)),
        ["Downtrodden"]=new(Defense:-10),
        ["Dragonkiller"]=new(Resist:E("Dragon",10)),
        ["Earth Emperor"]=new(Power:E("Ground",30)),
        ["Earthquake Resistant"]=new(Resist:E("Ground",10)),
        ["Easygoing"]=new(Haste:-15),
        ["Eternal Flame"]=new(Power:E("Fire",30)+E("Electric",30)),
        ["Ferocious"]=new(Attack:20),
        ["Flame Emperor"]=new(Power:E("Fire",30)),
        ["Fragrant Foliage"]=new(Power:E("Grass",10)),
        ["God of Destruction"]=new(Attack:40,Defense:20,Health:-50),
        ["Hard Skin"]=new(Defense:10),
        ["Heated Body"]=new(Resist:E("Ice",10)),
        ["Heavily Armored"]=new(Control:16),
        ["Heavyweight"]=new(Defense:20,Control:2),
        ["Homeostasis"]=new(Regen:1000),
        ["Hooligan"]=new(Attack:15),
        ["Hydromaniac"]=new(Power:E("Water",10)),
        ["Ice Emperor"]=new(Power:E("Ice",30)),
        ["Idiosyncratic"]=new(Regen:50,Defense:25,Control:12),
        ["Immortality"]=new(Drain:5,Regen:100,Attack:15),
        ["Impatient"]=new(Haste:15),
        ["Insulated Body"]=new(Resist:E("Electric",10)),
        ["Invader"]=new(Power:E("Dark",30)+E("Dragon",30)),
        ["Legend"]=new(Attack:20,Defense:20),
        ["Lord of Lightning"]=new(Power:E("Electric",30)),
        ["Lord of the Sea"]=new(Power:E("Water",30)),
        ["Lord of the Underworld"]=new(Power:E("Dark",30)),
        ["Lucky"]=new(Attack:15,Defense:15),
        ["Lunker"]=new(Power:E("Water",20)+E("Ice",20),Defense:20),
        ["Masochist"]=new(Defense:15,Attack:-15),
        ["Musclehead"]=new(Attack:30),
        ["Otherworldly Cells"]=new(Attack:10,Resist:E("Fire",15)+E("Electric",15)),
        ["Pacifist"]=new(Attack:-20),
        ["Power of Gaia"]=new(Power:E("Ground",10)),
        ["Pyromaniac"]=new(Power:E("Fire",10)),
        ["Sadist"]=new(Attack:15,Defense:-15),
        ["Sanctified Meat Shield"]=new(Defense:50,Attack:-30),
        ["Savior"]=new(Power:E("Neutral",30)+E("Grass",30)),
        ["Serenity"]=new(Haste:30,Attack:10),
        ["Siren of the Void"]=new(Power:E("Dark",30)+E("Ice",30)),
        ["Spirit Emperor"]=new(Power:E("Grass",30)),
        ["Spirit of Zen"]=new(Power:E("Neutral",10)),
        ["Suntan Lover"]=new(Resist:E("Fire",10)),
        ["Twin-Edged Holy Blade"]=new(Attack:50,Defense:-30),
        ["Vampiric"]=new(Drain:5),
        ["Veil of Darkness"]=new(Power:E("Dark",10)),
        ["Waterproof"]=new(Resist:E("Water",10)),
        ["Whopper"]=new(Power:E("Water",5)+E("Ice",5),Defense:5),
        ["Work Slave"]=new(Attack:-30),
        ["World Tree's Bounty"]=new(Health:-20),
    };
    internal static Buff Sum(IEnumerable<string> names)=>names.Aggregate(default(Buff),(sum,n)=>sum+All.GetValueOrDefault(n));
}
