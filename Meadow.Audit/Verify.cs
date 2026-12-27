using PalCalc.Model;
using System.Text;
using System.Text.Json;
using System.IO.Compression;
using System.Diagnostics;
using System.Globalization;
namespace Meadow;

internal partial class Planner {
    static void Check(bool condition,string reason){
        if(!condition)throw new InvalidDataException(reason);
    }
    static string Csv(params object[] row)=>string.Join(",",row.Select(x=>"\""+(x?.ToString()??"").Replace("\"","\"\"")+"\""));
    static PalInstance Example(string id,PalGender gender,params string[] names)=>new(){
        Pal=PassiveCatalog.Species[id],Gender=gender,Level=80,Rank=5,IV_HP=100,IV_Shot=100,IV_Defense=100,SoulRanks=[20,20,20,0],
        PassiveSkills=names.Select(n=>PassiveCatalog.Named[n]).ToList(),EquippedActiveSkills=[],ActiveSkills=[]
    };
    void AuditSources(string dir){
        var catalog=PassiveCatalog.Named.Values.OrderBy(s=>s.Name).ToArray();
        var species=atlas.Pals.OrderBy(p=>p.Name).ToArray();
        int yes=0;
        Check(catalog.Length==125&&species.Length==301&&PassiveCatalog.Pairs.Breeding.Count==45452,"snapshot changed");
        Check(PassiveCatalog.NoEgg.SetEquals(["WorldTreeDragon","ChickenPal_Gold","PlantSlime_Flower","KingWhale"]),"no-egg group");
        Check(TrustGrowth.Rates.Count==301&&species.All(p=>TrustGrowth.Rates.ContainsKey(p.Id)),"Trust coverage");
        Check(BattleEffects.All.Keys.All(k=>PassiveCatalog.Named.ContainsKey(k)),"unresolved combat effect");
        using var availability=new StreamWriter(Path.Combine(dir,"Passive-eligibility.csv"),false,Encoding.UTF8);
        availability.WriteLine(Csv(new object[]{"Species","Game ID"}.Concat(catalog.Select(t=>t.Name)).ToArray()));
        foreach(var pal in species){
            List<object> row=[pal.Name,pal.Id];
            foreach(var t in catalog){
                bool ok=PassiveCatalog.Legal(pal.Id,t.Name);
                var a=PassiveSource.For(pal.Id,t,null,Donors,0,false);
                Check(ok==a.Legal&&a.Tip.Length>20,"advice "+pal.Name+" "+t.Name);
                if(!ok)Check(a.Kind==Origin.Blocked&&!a.Ready,"blocked "+pal.Name+" "+t.Name);
                if(ok)yes++;
                if(t.Name=="Homeostasis")Check(ok==(pal.Id=="WorldTreeDragon"),"Homeostasis");
                if(t.Name=="Invader"||t.Name=="Legend"||t.Name=="Divine Dragon"||t.Name=="Eternal Flame"||t.Name=="Savior"||t.Name=="Siren of the Void")
                    Check(ok==PassiveCatalog.Innate[t.InternalName].Any(from=>PassiveCatalog.Pairs.MinBreedingSteps[from][PassiveCatalog.Species[pal.Id]]<10000),"exclusive "+pal.Name+" "+t.Name);
                row.Add(!ok?"Unavailable":t.Name=="Homeostasis"?"Quest":PassiveCatalog.Innate[t.InternalName].Contains(PassiveCatalog.Species[pal.Id])?"Native":
                    t.SupportsSurgery?(t.SurgeryRequiredItem==null?"Gold":PassiveCatalog.Disposable(t)?"Disposable":"Reusable"):
                    t.RandomInheritanceAllowed?"Roll":"Special line");
            }
            availability.WriteLine(Csv(row.ToArray()));
        }
        Console.WriteLine($"PASS   {catalog.Length*species.Length:N0} species/passive checks, {yes:N0} supported and {catalog.Length*species.Length-yes:N0} unavailable in the reference view.");
        var surgery=catalog.Where(t=>t.SupportsSurgery).ToArray();
        Check(surgery.Length==54&&surgery.Count(t=>t.SurgeryRequiredItem==null)==19&&surgery.Count(PassiveCatalog.Disposable)==21,"surgery totals");
        using var z=ZipFile.OpenRead(Path.Combine(AppContext.BaseDirectory,"Fieldbook.meadow"));
        using var json=JsonDocument.Parse(z.GetEntry("strategy.json").Open());
        using var sources=new StreamWriter(Path.Combine(dir,"Passive-sources.csv"),false,Encoding.UTF8);
        sources.WriteLine(Csv("Passive","Rank","Effect","Combat model","Source","Surgery","Required item ID","Gold"));
        foreach(var t in catalog){
            var hint=PassiveCatalog.Surgery(t);
            sources.WriteLine(Csv(t.Name,t.Rank,t.Description.Replace("\n"," / "),BattleEffects.All.ContainsKey(t.Name)?"Pal modifier or tie-break":"Outside ordinary combat stats",PassiveCatalog.Find(t),hint,t.SurgeryRequiredItem,t.SupportsSurgery?t.SurgeryCost:null));
            if(t.SurgeryRequiredItem==null)continue;
            Check(atlas.Goods.ContainsKey(t.SurgeryRequiredItem),t.Name+" item");
            var empty=PassiveSource.For("Anubis",t,null,Donors,0,false);
            var held=PassiveSource.For("Anubis",t,null,Donors,1,false);
            var multi=PassiveSource.For("Anubis",t,null,Donors,1,false,copies:2);
            var manual=PassiveSource.For("Anubis",t,null,Donors,0,true);
            var limited=PassiveSource.For("Anubis",t,null,Donors,1,false,false,"excluded");
            Check(!limited.Ready&&limited.Tip.Contains("excluded"),"excluded surgery");
            Check(empty.Kind==Origin.Acquire&&!empty.Ready&&empty.Tip.Contains(hint)&&held.Ready,t.Name+" source");
            if(PassiveCatalog.Disposable(t)){
                Check(!manual.Ready&&!multi.Ready&&held.Kind==Origin.Disposable&&hint.Contains("Recycler")&&hint.Contains("only")== (t.Rank==6),t.Name+" disposable");
            }else{
                var trade=json.RootElement.GetProperty("Trades").EnumerateArray().Single(e=>e.GetProperty("Name").GetString()==atlas.Goods[t.SurgeryRequiredItem].Name);
                Check(multi.Ready&&manual.Ready&&held.Kind==Origin.Reusable&&hint.Contains(trade.GetProperty("Currency").GetString())&&hint.Contains(trade.GetProperty("Price").ToString()),t.Name+" key");
            }
        }
        Check(atlas.Items.Count(i=>i.Name.Contains("Implant: ")&&!PassiveCatalog.Implants.ContainsKey(i.Id))==33,"unexpected extra items");
        Console.WriteLine($"PASS   54 surgeries. Checked all 14 merchant prices and currencies, 21 disposable sources, 19 gold-only traits and 33 excluded item rows. {BattleEffects.All.Count} combat effect records.");
    }
    void AuditDonors(){
        var d=Example("DarkMechaDragon",PalGender.MALE,"Invader","Demon God");
        var mate=Example("DarkMechaDragon",PalGender.FEMALE);
        var jet=Example("JetDragon",PalGender.FEMALE,"Legend","Divine Dragon");
        var implant=PassiveCatalog.Named["Demon God"];var inv=PassiveCatalog.Named["Invader"];
        var group=new DonorRoutes([d,mate,jet],6,false);
        Check(PassiveSource.For("DarkMechaDragon",implant,d,group,3,false).Kind==Origin.Learned,"already learned");
        Check(PassiveSource.For("DarkMechaDragon",implant,null,group,3,false).Kind==Origin.Donor,"prefer donor");
        Check(PassiveSource.For("JetDragon",implant,jet,group,3,false).Kind==Origin.Disposable,"unreachable donor");
        Check(PassiveSource.For("JetDragon",implant,jet,group,0,false).Kind==Origin.Acquire,"missing implant");
        Check(PassiveSource.For("JetDragon",inv,jet,group,999,true).Kind==Origin.Blocked,"fake Invader implant");
        Check(PassiveSource.For("Anubis",inv,null,new([],6,false),0,false).Kind==Origin.Acquire,"breedable Invader");
        Check(PassiveSource.For("Anubis",implant,null,new([],6,false),0,false,complete:false).Tip.Contains("unconfirmed"),"unscanned");
        Check(new DonorRoutes([d],6,true).Get("DarkMechaDragon",inv)==null,"cannot self pair");
        mate.Gender=PalGender.MALE;
        Check(new DonorRoutes([d,mate],6,false).Get("DarkMechaDragon",inv)==null,"same sex");
        Check(new DonorRoutes([d,mate],6,true).Get("DarkMechaDragon",inv) is {Reverse:true},"reverser");
        mate.Gender=PalGender.FEMALE;mate.IsOnExpedition=true;
        Check(new DonorRoutes([d,mate],6,false).Get("DarkMechaDragon",inv)==null,"expedition");
        var all=PassiveCatalog.Db.Pals.SelectMany(p=>new[]{Example(p.InternalName,PalGender.MALE),Example(p.InternalName,PalGender.FEMALE)}).Append(d).ToArray();
        var six=new DonorRoutes(all,6,false);
        var routes=new DonorRoutes(all,8,false);
        Check(six.BlockReason("Ganesha",inv).Contains("7 breeding steps")&&six.Get("Ganesha",inv)==null&&routes.Get("Ganesha",inv)?.Steps==7,"Teafant needs seven steps");
        var multi=atlas.Pals.First(p=>routes.Get(p.Id,inv)?.Steps>=2);
        int steps=routes.Get(multi.Id,inv).Steps;
        Check(new DonorRoutes(all,steps-1,false).Get(multi.Id,inv)==null,"step cap");
        Check(new DonorRoutes(all,steps,false).Get(multi.Id,inv)?.Path.Contains("→")==true,"multi-generation");
        Check(new DonorRoutes(all,6,false,[PassiveCatalog.Species[multi.Id]]).Get(multi.Id,inv)==null,"excluded child");
        Check(new DonorRoutes(all.SkipLast(1),6,false).Get(multi.Id,inv)==null,"scope reset");
        int reachable=0;
        foreach(var c in atlas.Pals){
            var route=routes.Get(c.Id,inv);
            Check((route!=null)==PassiveCatalog.Legal(c.Id,"Invader"),"Invader mismatch "+c.Name);
            if(route!=null)reachable++;
        }
        Console.WriteLine($"PASS   Learned, donor-first, incompatible, absent, reversed, solo, expedition, limited, excluded and multi-step cases. Invader can reach {reachable} species with the complete parent pool.");
    }
    void AuditWork(){
        var engine=new WorkEngine(new(),new(100,10,0,0,0,0));
        int checkedRows=0;
        foreach(var card in atlas.Pals)for(int j=0;j<12;j++){
            var input=new WorkerInput(j,10,4,20,10,5,300,200,card.Facts.GetValueOrDefault("Nocturnal")=="Yes",0,0,0,0);
            var build=engine.Best(input,card.Id);
            Check(build.Distinct().Count()==4&&build.All(n=>PassiveCatalog.Legal(card.Id,n)),card.Name+" worker "+j);
            var row=new JobPick(j,card,null,"",1,input,[],build,default,[],[],0);
            for(int k=0;k<4;k++){
                var alternatives=engine.Alternatives(row,k,[]);
                Check(alternatives.All(t=>PassiveCatalog.Legal(card.Id,t)&&!build.Contains(t)),card.Name+" alternative");
            }
            checkedRows++;
        }
        Console.WriteLine($"PASS   {checkedRows:N0} worker and transport cases, including slot alternatives.");
    }
}
