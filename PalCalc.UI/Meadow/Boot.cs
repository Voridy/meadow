using System;
using System.Collections.Generic;
using System.Linq;
using PalCalc.Model;
using PalCalc.UI.Model;
using PalCalc.UI.ViewModel.SaveSelection;
using PalCalc.UI.ViewModel.Solver;

namespace Meadow;
public static class Boot
{
#if MEADOW_PORTABLE
    public static int Run(string[] args)
    {
        Bootstrap.testing=args.Contains("--smoke");
        return Entry.Main(args);
    }
#endif
    // Personal stores belong to their player even when the saved Pal was traded.
    // In a guild base or viewing cage the container is shared, so check the individual record.
    internal static Dictionary<string,string> Stores(IEnumerable<IPalContainer> containers)
    {
        var result=new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase);
        foreach(var c in containers??[]){
            var player=c switch {
                PalboxPalContainer b=>b.PlayerId, PlayerPartyContainer t=>t.PlayerId,
                DimensionalPalStorageContainer d=>d.PlayerId, GlobalPalStorageContainer g=>g.PlayerId, _=>null
            };
            if(!string.IsNullOrWhiteSpace(player)&&!string.IsNullOrWhiteSpace(c.Id))
                result[c.Id]=player;
        }
        return result;
    }
    internal static string Owner(PalInstance pal, Dictionary<string,string> stores) =>
        pal.Location?.Type switch{
            LocationType.Base or LocationType.ViewingCage=>pal.OwnerPlayerId,
            LocationType.DimensionalPalStorage or LocationType.GlobalPalStorage=>stores.GetValueOrDefault(pal.Location.ContainerId??""),
            _=>stores.GetValueOrDefault(pal.Location?.ContainerId??"")??pal.OwnerPlayerId
        };
    internal static IEnumerable<PalInstance> Filter(CachedSaveGame data, IEnumerable<string> ids){
        var selection=ids.ToHashSet(StringComparer.OrdinalIgnoreCase);
        var all=selection.Contains("ANY");
        if(all)return data.OwnedPals;
        if(selection.Count==0)return Array.Empty<PalInstance>();
        var allowed=data.Players.Where(p=>selection.Contains("PLAYER="+p.PlayerId)
            || (data.GuildsByPlayerId.GetValueOrDefault(p.PlayerId) is {} guild && selection.Contains("GUILD="+guild.Id)))
            .Select(p=>p.PlayerId).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var stores=Stores(data.PalContainers);
        return data.OwnedPals.Where(p=>Owner(p,stores) is string owner && allowed.Contains(owner));
    }
    public static IEnumerable<PalInstance> Scope(PalSourceViewModel src,SaveGameViewModel save){
        if(src.PlayerSources!=null){
            foreach(var pal in Filter(save.CachedValue,src.SerializedSelectionIds)){
                if(pal.Location==null||pal.Pal?.InternalName is "WorldTreeDragon" or "KingWhale")continue;
                if(!src.IncludeBasePals&&pal.Location.Type==LocationType.Base)continue;
                if(!src.IncludeCagedPals&&pal.Location.Type==LocationType.ViewingCage)continue;
                if(!src.IncludeGlobalStoragePals&&pal.Location.Type==LocationType.GlobalPalStorage)continue;
                if(!src.IncludeExpeditionPals&&pal.IsOnExpedition)continue;
                yield return pal;
            }
        }
        if(src.IncludeCustomPals)
            foreach(var p in save.Customizations.CustomContainers.SelectMany(c=>c.Contents))
                if(p.IsValid&&p.ModelObject.Pal?.InternalName is not ("WorldTreeDragon" or "KingWhale"))yield return p.ModelObject;
    }
}
