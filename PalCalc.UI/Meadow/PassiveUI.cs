using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using PalCalc.Model;
using static Meadow.UI;
namespace Meadow;

internal partial class Planner {
    DonorRoutes donorIndex;
    DonorRoutes Donors=>donorIndex??=new DonorRoutes(owned??Enumerable.Empty<PalInstance>(),controls?.MaxBreedingSteps??6,
        controls?.UseGenderReversers==true,controls?.BannedBredPals);
    long StockCount(string item,bool inventory=true,bool overrides=true){
        if(item==null)return 0;
        if(overrides&&prefsBook?.Stock!=null&&prefsBook.Stock.TryGetValue(item,out var n))return Math.Max(0,n);
        return inventory?available.GetValueOrDefault(item):0;
    }
    bool ManualKey(PassiveSkill t)=>t.SurgeryRequiredItem!=null&&!Consumable(t)&&desk?.Implants.Contains(Fold(t.Name))==true;
    bool HasKey(PassiveSkill t,bool use=true)=>t.SurgeryRequiredItem!=null&&!Consumable(t)&&(ManualKey(t)||StockCount(t.SurgeryRequiredItem,use)>0);
    HashSet<string> Unlimited()=>PassiveCatalog.Implants.Values.Where(t=>HasKey(t)).Select(t=>Fold(t.Name)).ToHashSet();
    bool SourceReady=>storeData?.AllBagsMatched==true;
    Advice Source(string id,string name,PalInstance p=null,bool wild=false,int copies=1,bool inventory=true,bool overrides=true){
        if(!Traits.TryGetValue(Fold(name),out var t))return new(Origin.Unknown,"Unverified","No verified catalog data for "+name+".",false,false);
        var restriction=controls==null?"":controls.BannedSurgeryPassives.Contains(t)?
            "Excluded from breeding surgery. To use it, allow this passive in Settings → Search limits, surgery & performance.":
            controls.MaxGoldCost<t.SurgeryCost?"Increase Max gold per path under Settings → Breeding cost and implants.":"";
        var a=PassiveSource.For(id,t,p,Donors,StockCount(t.SurgeryRequiredItem,inventory,overrides),ManualKey(t),
            restriction=="",restriction,SourceReady||save==null||!inventory,wild,copies);
        if(a.Via!=null&&roster.FirstOrDefault(r=>ReferenceEquals(r.Pal,a.Via.Donor)) is {} donor)
            a=a with{Tip=a.Tip+"\n\n"+donor.Name+"  ·  "+donor.Where};
        if(t.SurgeryRequiredItem is {} item){
            if(overrides&&prefsBook?.Stock?.ContainsKey(item)==true)a=a with{Tip=a.Tip+"\n\nUsing the Craft stock override."};
            else if(inventory&&storeData?.With(item).FirstOrDefault() is {} bin)
                a=a with{Tip=a.Tip+"\n\n"+bin.Base+"  ·  "+bin.Name};
        }
        return a;
    }
    static string Hue(Advice a)=>a.Kind==Origin.Blocked?"#FFA298":a.Ready?Mint:Gold;
    FrameworkElement PassiveLine(string id,string name,PalInstance p=null,string prefix="",int copies=1,bool use=true,bool overrides=true){
        var a=Source(id,name,p,copies:copies,inventory:use,overrides:overrides);
        return T(prefix+name+"    ·    "+a.Short,13,Hue(a),true,true).Sp(0,4,0,3).Tip(a.Tip);
    }
    FrameworkElement TraitPanel(string id,IEnumerable<string> names,PalInstance p=null,int copies=1,bool use=true,bool overrides=true,bool direct=false){
        var panel=new WrapPanel();
        foreach(var name in names){
            var a=Source(id,name,p,copies:copies,inventory:use,overrides:overrides);
            if(direct&&a.Kind is Origin.Donor or Origin.Copy&&Traits.TryGetValue(Fold(name),out var t)){
                long n=StockCount(t.SurgeryRequiredItem,use,overrides);
                bool ready=t.SurgeryRequiredItem==null||n>=(Consumable(t)?copies:1)||ManualKey(t);
                a=a with{Short=t.SurgeryRequiredItem==null?$"Surgery · {t.SurgeryCost:N0}g":ready?Consumable(t)?$"Disposable ×{n:N0}":"Reusable implant":n>0?$"Disposable ×{n:N0} · short":SourceReady||!use?"Get implant":"Check implant",Ready=ready,
                    Tip="This individual requires surgery.\n"+PassiveCatalog.Surgery(t)+"\n\n"+t.Description};
            }
            var chip=Box(Col(T(name,13,Ink,true,true),T(a.Short,12,Hue(a),false,true).Sp(0,3)),Card,7,9,Line);
            chip.MinWidth=144;chip.MaxWidth=205;panel.Add(chip.Sp(0,4,7,5).Tip(a.Tip));
        }
        return panel;
    }
    IEnumerable<string> ImplantWarnings(List<Combatant> team,bool direct){
        var demand=new Dictionary<string,int>();
        foreach(var x in team)foreach(var name in x.Build){
            if(!Traits.TryGetValue(Fold(name),out var t)||!Consumable(t)||PassiveCatalog.Carries(x.Row?.Pal,t))continue;
            if(!direct&&Donors.Get(x.Card.Id,t)!=null)continue;
            demand[name]=demand.GetValueOrDefault(name)+1;
        }
        foreach(var (name,n) in demand){
            long held=StockCount(Traits[Fold(name)].SurgeryRequiredItem);
            if(held<n)yield return $"{name} · {n} direct surgeries, {held:N0} in stock. Short by {n-held:N0}."+(!direct?" Breeding from an implanted parent can reduce this.":"");
        }
    }
    // A display name or inventory string alone must never enable a phantom implant.
    static bool InvalidImplant(FieldCard c)=>(c.Name.StartsWith("Implant: ",StringComparison.Ordinal)||c.Name.StartsWith("Disposable Implant: ",StringComparison.Ordinal))&&
        !PassiveCatalog.Implants.ContainsKey(c.Id);
    string StockNote()=>save==null?"Offline projection · Hover over a passive for its source.":
        scanning!=null?"Checking selected bags and storage…":!SourceReady?"Personal bags unverified. Include the matching Players folder. Shared storage and overrides still count.":
        "Selected player and storage · Hover over a passive for sources and costs.";
}
