using System;
using System.Collections.Generic;
using System.Linq;
using PalCalc.Model;

namespace Meadow;

// The item list also includes retired key items and seven nonexistent drops.
// The surgery table, keyed by passive ID, is the authority for usable items.
internal static class PassiveCatalog {
    internal static readonly PalDB Db=PalDB.LoadEmbedded();
    internal static readonly PalBreedingDB Pairs=PalBreedingDB.LoadEmbedded(Db);
    internal static readonly Dictionary<string,Pal> Species=Db.Pals.ToDictionary(p=>p.InternalName,StringComparer.OrdinalIgnoreCase);
    internal static readonly Dictionary<string,PassiveSkill> Named=Db.StandardPassiveSkills.Where(s=>s.Name!=null).ToDictionary(s=>s.Name);
    internal static readonly Dictionary<string,PassiveSkill> Implants=Named.Values.Where(s=>s.SupportsSurgery&&s.SurgeryRequiredItem!=null)
        .ToDictionary(s=>s.SurgeryRequiredItem,StringComparer.OrdinalIgnoreCase);
    internal static readonly ILookup<string,Pal> Innate=Db.Pals.SelectMany(p=>p.GuaranteedPassivesInternalIds.Select(id=>(id,p))).ToLookup(x=>x.id,x=>x.p);
    internal static readonly HashSet<string> NoEgg=Db.Pals.Where(p=>!Pairs.BreedingRowsByChild.Contains(p)).Select(p=>p.InternalName).ToHashSet();
    internal static bool Disposable(PassiveSkill t)=>t.SurgeryRequiredItem?.Contains("Consumable",StringComparison.OrdinalIgnoreCase)==true;
    internal static string Label(Pal p)=>p.InternalName switch{"ChickenPal_Gold"=>"Golden Chikipi","PlantSlime_Flower"=>"Flower Gumoss",_=>p.Name};
    internal static string Limit(string id)=>id switch{
        "WorldTreeDragon"=>"Astralym comes from Zenara’s quest egg. Keep Homeostasis and use the Surgery Table for the other slots.",
        "ChickenPal_Gold"=>"Hatch Golden Chikipi from Radiant Mutated Eggs at the Ancient Hatchery. The breeding table has no direct egg recipe for the golden variant.",
        "PlantSlime_Flower"=>"Catch Flower Gumoss. There is no direct egg recipe for the flower variant.",
        "KingWhale"=>"Use the Echoing Flute at the Deserted Islet and capture Panthalus. There is no egg recipe in this breeding table.",
        _=>"No egg recipe in the loaded breeding table."};
    internal static bool Carries(PalInstance p,PassiveSkill t)=>p?.PassiveSkills?.Any(s=>s?.InternalName==t.InternalName)==true;
    internal static bool CanReach(Pal from,Pal to)=>from==to||from.InternalName is not ("WorldTreeDragon" or "KingWhale") &&
        Pairs.MinBreedingSteps.TryGetValue(from,out var m)&&m.TryGetValue(to,out var d)&&d<PalBreedingDB.NotReachableBreedingSteps;

    // Keep the exceptional pools separate from ordinary egg rolls. A closed
    // line only gets a special fish or Lucky trait when we can place a source.
    static bool Possible(Pal goal,PassiveSkill t){
        if(t.Name=="Homeostasis")return goal.InternalName=="WorldTreeDragon";
        if(t.SupportsSurgery)return true;
        if(Innate[t.InternalName].Any(p=>CanReach(p,goal)))return true;
        if(NoEgg.Contains(goal.InternalName))return goal.InternalName=="PlantSlime_Flower"&&t.RandomInheritanceAllowed;
        if(t.RandomInheritanceAllowed)return true;
        if(t.Name=="Lucky")return CanReach(Species["SheepBall"],goal) || goal.InternalName=="MimicDog";
        if(t.Name=="Whopper")return CanReach(Species["BlueDragon"],goal);
        return false;
    }
    static readonly Lazy<Dictionary<string,HashSet<string>>> legal=new(()=>Db.Pals.ToDictionary(p=>p.InternalName,
        p=>Named.Values.Where(t=>Possible(p,t)).Select(t=>t.Name).ToHashSet(),StringComparer.OrdinalIgnoreCase));
    internal static bool Legal(string id,string name)=>id!=null&&legal.Value.TryGetValue(id,out var allowed)&&allowed.Contains(name);
    internal static string Find(PassiveSkill t){
        string fixedSources=string.Join(", ",Innate[t.InternalName].Select(Label).Order());
        string special=t.Name switch{
            "Homeostasis"=>"Keep the starting passive on Astralym. It has no verified transfer route.",
            "Invader"=>"Defeat Xenolord at the Summoning Altar and hatch the raid egg. Pass Invader along a compatible breeding line.",
            "Eternal Flame"=>"Hatch a Blazamut Ryu raid egg, then breed from that line.",
            "Siren of the Void"=>"Hatch a Bellanoir Libero raid egg and breed from it.",
            "Savior"=>"Hatch a Hartalis raid egg and breed from it.",
            "Lucky"=>"Catch a sparkling Lucky Pal and breed from a compatible line.",
            "Whopper"=>"Fish a shadow with purple sparkles and breed from a compatible catch.",
            "Lunker"=>"Fish a white-glowing shadow or start with Neptilius.",
            "Gimme That!" or "Defender's Verdict" or "Flameheart" or "Above the Law" or "DNA Modification" or
            "Moonflower Blade" or "Conviction" or "Tenacity" or "Still Waters"=>"Tower leader or paired ally only. No ordinary Pal source.",
            _=>""};
        if(special.Length>0)return special;
        if(fixedSources!="")return "Innate carriers · "+fixedSources+". Acquire a compatible carrier and breed from it.";
        if(t.RandomInheritanceAllowed)return "Check new catches and hatched eggs for a "+(t.RandomInheritanceWeight<100?"rare ":"")+"random roll. Then breed from that carrier.";
        if(t.InternalName.StartsWith("WorldTree_",StringComparison.Ordinal))return "Check World Tree catches for this passive, then breed from a compatible carrier.";
        if(t.InternalName.StartsWith("MutationPal_",StringComparison.Ordinal)||t.Name=="Sky Strider")return "Check mutated hatchlings for this passive or use its disposable implant.";
        return "No verified random roll or innate source.";
    }
    internal static string Surgery(PassiveSkill t){
        if(!t.SupportsSurgery)return "No Surgery Table option or usable implant.";
        string fee=t.SurgeryCost>0?$"{t.SurgeryCost:N0} gold per application.":"No additional gold fee.";
        if(t.SurgeryRequiredItem==null)return "Pal Surgery Table (Lv 38) · "+fee+" No implant required.";
        if(!Disposable(t)){
            string shop=t.Name switch{
                "Musclehead" or "Burly Body" or "Artisan" or "Vanguard" or "Stronghold Strategist" or "Motivational Leader" or "Wellness Watcher"
                    =>"Spend 15 Successful Bounty Tokens at a PIDF Bounty Officer, e.g. Small Settlement.",
                "Serenity" or "Infinite Stamina" or "Runner" or "Ace Swimmer" or "Noble" or "Healing Coach" or "Reload Master"
                    =>"Spend 50 Battle Tickets at the Arena Merchant.",
                _=>"Check the merchant list for this item's source."};
            return "Reusable implant · "+shop+" Keep the key item for the Pal Surgery Table (Lv 38). "+fee;
        }
        string relic=t.Rank==6?"Glistening Ancient Relics only, up to 3.888% per relic":"Any Ancient Relic grade. Use Glistening for the highest chance, up to 0.813% per relic";
        string reward=t.Name switch{"Swift"=>"Waterlily Gorge (-554, -1431)","Heart of the Immovable King"=>"Enchanted Firmament (-327, -1487)","Mastery of Fasting"=>"Dragonmark Peak (-525, -1375)",_=>null};
        return "Disposable implant · Ancient Relic Recycler (Lv 74). "+relic+". Random reward."+
            (reward==null?"":" Also a fixed Ancient Ruin reward at "+reward+".")+" Use one per Pal at the Surgery Table (Lv 38). "+fee;
    }
}

// The unconstrained ancestry graph answers which species can ever inherit a
// trait. For actual donors we also need the other parent at every generation.
// A state is a species and sex. Costs count both branches of the tree.
internal sealed class DonorRoutes {
    internal sealed record Route(PalInstance Donor,int Steps,string Path,bool Reverse);
    readonly record struct Edge(int Mate,int Child);
    readonly record struct Link(int Child,int Mate,int Cost);
    static readonly Pal[] all=PassiveCatalog.Db.Pals.ToArray();
    static readonly Dictionary<string,int> ids=all.Select((p,i)=>(p,i)).ToDictionary(x=>x.p.InternalName,x=>x.i*2,StringComparer.OrdinalIgnoreCase);
    static readonly List<Edge>[] pairs=Build();
    static List<Edge>[] Build(){
        var result=Enumerable.Range(0,all.Length*2).Select(_=>new List<Edge>()).ToArray();
        foreach(var row in PassiveCatalog.Pairs.Breeding){
            var a=row.Parent1;var b=row.Parent2;
            if(a.Pal.InternalName is "WorldTreeDragon" or "KingWhale"||b.Pal.InternalName is "WorldTreeDragon" or "KingWhale")continue;
            int x=ids[a.Pal.InternalName],y=ids[b.Pal.InternalName],z=ids[row.Child.InternalName];
            void Pair(int m,int f){result[m].Add(new(f,z));result[f].Add(new(m,z));}
            if(a.Gender!=PalGender.FEMALE&&b.Gender!=PalGender.MALE)Pair(x,y+1);
            if(x!=y&&a.Gender!=PalGender.MALE&&b.Gender!=PalGender.FEMALE)Pair(y,x+1);
        }
        return result;
    }
    readonly Dictionary<string,List<(int Node,PalInstance Pal,bool Reversed)>> seeds=new();
    readonly Dictionary<string,Route[]> cache=new();
    readonly Dictionary<string,HashSet<string>> carriers=new();
    readonly List<Link>[] links;
    readonly int limit;
    readonly bool[] changed;
    internal DonorRoutes(IEnumerable<PalInstance> roster,int steps,bool reverse,IEnumerable<Pal> banned=null){
        limit=Math.Clamp(steps,0,9999);
        var blocked=(banned??[]).Where(p=>ids.ContainsKey(p.InternalName)).Select(p=>ids[p.InternalName]).ToHashSet();
        var people=roster.Where(p=>p?.Pal!=null&&ids.ContainsKey(p.Pal.InternalName)&&!p.IsOnExpedition).Distinct().ToArray();
        var count=people.GroupBy(p=>p.Pal.InternalName).ToDictionary(g=>g.Key,g=>g.Count());
        int n=pairs.Length;
        int[] cost=Enumerable.Repeat(limit+1,n).ToArray();
        changed=new bool[n];var pending=new PriorityQueue<int,int>();
        foreach(var p in people){
            bool specific=p.Gender is PalGender.MALE or PalGender.FEMALE;
            if(!specific&&p.Gender!=PalGender.WILDCARD)continue;
            int kind=ids[p.Pal.InternalName];
            for(int sex=0;sex<2;sex++){
                bool flip=specific&&(sex==0)!=(p.Gender==PalGender.MALE);
                if(flip&&!reverse)continue;
                int i=kind+sex;
                if(cost[i]!=0){cost[i]=0;changed[i]=flip;pending.Enqueue(i,0);}
                else if(!flip)changed[i]=false;
                foreach(var t in p.PassiveSkills??[]){
                    if(t?.InternalName==null||t.Name=="Homeostasis")continue;
                    if(!carriers.TryGetValue(t.InternalName,out var c))carriers[t.InternalName]=c=new();
                    c.Add(p.Pal.InternalName);
                    if(!seeds.TryGetValue(t.InternalName,out var list))seeds[t.InternalName]=list=new();
                    list.Add((i,p,flip));
                }
            }
        }
        bool Valid(int i,Edge e)=>!blocked.Contains(e.Child)&&((i>>1)!=(e.Mate>>1)||
            count.GetValueOrDefault(all[i>>1].InternalName)>1||cost[i]>0||cost[e.Mate]>0);
        while(pending.TryDequeue(out int i,out int val)){
            if(val!=cost[i]||val>=limit)continue;
            foreach(var e in pairs[i]){
                int v=val+cost[e.Mate]+1;
                if(v>limit||!Valid(i,e))continue;
                for(int j=e.Child;j<=e.Child+1;j++)if(v<cost[j]){
                    cost[j]=v;changed[j]=changed[i]||changed[e.Mate];pending.Enqueue(j,v);
                }
            }
        }
        links=new List<Link>[n];
        for(int i=0;i<n;i++){
            links[i]=new();if(cost[i]>=limit)continue;
            var best=new Dictionary<int,Link>();
            foreach(var e in pairs[i]){
                int v=cost[e.Mate]+1;
                if(v+cost[i]>limit||!Valid(i,e))continue;
                if(!best.TryGetValue(e.Child,out var old)||v<old.Cost||v==old.Cost&&changed[old.Mate]&&!changed[e.Mate])
                    best[e.Child]=new(e.Child,e.Mate,v);
            }
            links[i].AddRange(best.Values);
        }
    }
    internal string BlockReason(string target,PassiveSkill t){
        if(target==null||!carriers.TryGetValue(t.InternalName,out var from)||!PassiveCatalog.Species.TryGetValue(target,out var goal))return "";
        int lower=from.Select(k=>PassiveCatalog.Pairs.MinBreedingSteps[PassiveCatalog.Species[k]][goal]).Min();
        if(lower>=PalBreedingDB.NotReachableBreedingSteps)return "This species cannot inherit from the selected carriers.";
        if(lower>limit)return $"Requires at least {lower} breeding steps. Your limit is {limit}. Raise it in Settings → Search limits.";
        return "Check the other parent, gender, storage filters, excluded species and breeding step limit.";
    }
    internal bool Held(PassiveSkill t,string id=null)=>carriers.TryGetValue(t.InternalName,out var c)&&(id==null||c.Contains(id));
    internal Route Get(string target,PassiveSkill t){
        if(target==null||!ids.TryGetValue(target,out int k)||!seeds.TryGetValue(t.InternalName,out var inputs))return null;
        if(!cache.TryGetValue(t.InternalName,out var result)){
            cache[t.InternalName]=result=new Route[all.Length];
            var reached=new Route[links.Length];
            var pending=new PriorityQueue<int,int>();
            foreach(var (i,p,flip) in inputs){
                if(reached[i]!=null&&(!reached[i].Reverse||flip))continue;
                reached[i]=new(p,0,PassiveCatalog.Label(p.Pal),flip);
                pending.Enqueue(i,0);
            }
            while(pending.TryDequeue(out int i,out int value)){
                var r=reached[i];if(value!=r.Steps||value>=limit)continue;
                foreach(var e in links[i]){
                    int v=value+e.Cost,j=e.Child>>1;
                    bool flipped=r.Reverse||changed[e.Mate];
                    if(v>limit||result[j] is {} old&&(v>old.Steps||v==old.Steps&&(!old.Reverse||flipped)))continue;
                    var child=result[j]=new(r.Donor,v,r.Path+" × "+PassiveCatalog.Label(all[e.Mate>>1])+
                        (e.Cost>1?" (breed mate)":"")+" → "+PassiveCatalog.Label(all[j]),flipped);
                    for(int at=e.Child;at<=e.Child+1;at++){
                        if(reached[at] is {} prev&&(v>prev.Steps||v==prev.Steps&&(!prev.Reverse||flipped)))continue;
                        reached[at]=child;pending.Enqueue(at,v);
                    }
                }
            }
        }
        return result[k>>1];
    }
}

internal enum Origin { Learned, Donor, Reusable, Disposable, Gold, Copy, Innate, Acquire, Blocked, Unknown }
internal sealed record Advice(Origin Kind,string Short,string Tip,bool Legal,bool Ready,DonorRoutes.Route Via=null);

internal static class PassiveSource {
    // Quantity here is the effective value, including a manual stock override.
    // A manual unlock only ever applies to a reusable surgery-table key.
    internal static Advice For(string id,PassiveSkill t,PalInstance current,DonorRoutes routes,long quantity,bool unlock,
        bool surgeryAllowed=true,string restriction="",bool complete=true,bool wild=false,int copies=1){
        bool learned=PassiveCatalog.Carries(current,t);
        bool known=id!=null&&PassiveCatalog.Species.TryGetValue(id,out _);
        bool held=routes.Held(t,id);
        var route=routes.Get(id,t);
        bool legal=learned||route!=null||held||PassiveCatalog.Legal(id,t.Name);
        bool single=PassiveCatalog.Disposable(t);
        bool stocked=t.SupportsSurgery&&t.SurgeryRequiredItem!=null&&(single?quantity>0:quantity>0||unlock);
        string target=known?PassiveCatalog.Label(PassiveCatalog.Species[id]):"this target";
        var lines=new List<string>{t.Name,t.Description};
        if(!learned&&route!=null)lines.Add($"Owned route · {route.Steps} breeding step(s)"+(route.Reverse?" with gender reversal":"")+"\n"+route.Path+
            "\nChecks this passive separately. Run Find path to verify the whole build.");
        else if(!learned&&routes.Held(t))lines.Add(held?"A copy already has this passive. No breeding pair found under the current settings.":
            "Owned elsewhere, but no donor route to "+target+". "+routes.BlockReason(id,t));
        if(known&&PassiveCatalog.NoEgg.Contains(id))lines.Add(PassiveCatalog.Limit(id));
        if(!legal&&known)lines.Add("No supported path into "+target+".");
        if(t.SurgeryRequiredItem!=null){
            lines.Add(stocked?(single?$"{quantity:N0} disposable in stock."+(copies>quantity?$" Short by {copies-quantity:N0} for {copies} direct surgeries.":""):
                quantity>0?"Reusable key in stock.":"Reusable key marked unlocked."):complete?"No matching implant in the selected stock.":"Stock unconfirmed. Include the matching Players folder or enter stock manually.");
        }
        lines.Add(PassiveCatalog.Surgery(t));
        lines.Add(PassiveCatalog.Find(t));
        if(t.SupportsSurgery&&!surgeryAllowed&&restriction.Length>0)lines.Add(restriction);
        Advice Answer(Origin kind,string label,bool ready=false)=>new(kind,label,string.Join("\n\n",lines.Where(x=>!string.IsNullOrEmpty(x))),legal,ready,route);
        if(learned)return Answer(Origin.Learned,"Learned",true);
        if(!known)return Answer(Origin.Unknown,"Choose a target");
        if(!legal)return Answer(Origin.Blocked,"No route to "+target);
        if(route!=null)return Answer(Origin.Donor,"Breed · "+PassiveCatalog.Label(route.Donor.Pal),true);
        if(t.Name=="Homeostasis")return Answer(Origin.Innate,"Quest egg · keep",true);
        if(stocked){
            bool enough=!single||quantity>=copies;
            return Answer(single?Origin.Disposable:Origin.Reusable,(single?$"Disposable ×{quantity:N0}":"Reusable implant")+
                (!enough?" · short":!surgeryAllowed?" · check settings":""),enough&&surgeryAllowed);
        }
        if(held&&(!PassiveCatalog.NoEgg.Contains(id)||current==null))return Answer(Origin.Copy,"Owned copy",true);
        if(t.SupportsSurgery&&t.SurgeryRequiredItem==null)
            return Answer(Origin.Gold,$"Surgery · {t.SurgeryCost:N0}g"+(!surgeryAllowed?" · limit":""),surgeryAllowed);
        if(t.SurgeryRequiredItem!=null)return Answer(Origin.Acquire,complete?"Get implant":"Check implant");
        if(PassiveCatalog.Innate[t.InternalName].Contains(PassiveCatalog.Species[id]))return Answer(Origin.Innate,"Native · "+target,wild);
        return Answer(Origin.Acquire,wild?"Wild source":"Acquire donor",wild);
    }
}
