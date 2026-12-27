using System;
using System.IO;
using System.Text;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Buffers.Binary;
using PalCalc.SaveReader;
using PalCalc.SaveReader.FArchive;
using PalCalc.SaveReader.FArchive.Custom;
using PalCalc.Model;
namespace Meadow;

internal sealed record BinLine(int Slot,string Item,int Amount);
internal sealed record Training(int Points,bool Favorite,bool Lucky,int Progress);
internal sealed class StoreBin {
    internal string Name,Base,Owner;
    internal Guid Container;
    internal int Capacity;
    internal Spot Pin;
    internal List<BinLine> Contents=new();
}
internal sealed class SaveStock {
    internal Dictionary<Guid,Training> Details=new();
    internal HashSet<string> Unlocks=new(FieldData.CI);
    internal HashSet<string> Captures=new(FieldData.CI);
    internal List<PlayerBags> Evidence=new();
    internal int VerifiedPlayers;
    internal bool AllBagsMatched;
    internal List<StoreBin> Bins=new();
    internal List<Spot> Centers=new();
    internal string Status;
    internal DateTime Modified;
    internal IEnumerable<StoreBin> With(string id)=>Bins.Where(b=>b.Contents.Any(s=>FieldData.CI.Equals(s.Item,id)));
    internal Dictionary<string,long> Totals()=>Bins.SelectMany(x=>x.Contents).GroupBy(x=>x.Item,FieldData.CI).ToDictionary(g=>g.Key,g=>g.Sum(s=>(long)s.Amount),FieldData.CI);
    internal static SaveStock Scan(ISaveGame game,HashSet<Guid> players,HashSet<Guid> guilds,Dictionary<Guid,(Guid group,WorldCoord whereAt)> bases,CancellationToken token) {
        var result=new SaveStock{Modified=game.Level.LastModified};
        var personal=new Dictionary<Guid,StoreBin>();
        int unreadable=0;
        foreach(var f in game.Players??new()){
            token.ThrowIfCancellationRequested();
            try {
                var who=new PlayerBags(); f.ParseGvas(who);
                if(who.Owner==Guid.Empty||!players.Contains(who.Owner))continue;
                result.VerifiedPlayers++;result.Evidence.Add(who);
                result.Captures.UnionWith(who.Captures);
                result.Unlocks.UnionWith(who.Unlocks);
                foreach(var (id,name) in who.Bags)personal.TryAdd(id,new(){Name=name,Base="Player inventory",Owner=who.Owner.ToString(),Container=id});
            }catch(Exception ex)when(ex is not OutOfMemoryException){unreadable++;}
        }
        var t=new Containers(token);
        game.Level.ParseGvas(t);
        result.Details=t.Details;
        token.ThrowIfCancellationRequested();
        if(result.Modified!=game.Level.LastModified)throw new IOException("The save changed during the scan. Refresh to read a consistent copy.");
        var included=new HashSet<Guid>();
        void Insert(StoreBin b){
            if(b.Container==Guid.Empty||!t.Slots.TryGetValue(b.Container,out var items)||!included.Add(b.Container))return;
            b.Contents=items;b.Capacity=t.Capacity.GetValueOrDefault(b.Container);result.Bins.Add(b);
        }
        foreach(var b in personal.Values)Insert(b);
        result.AllBagsMatched=players.Count>0&&players.All(owner=>result.Evidence.Any(
            evidence=>evidence.Owner==owner&&evidence.Bags.Keys.Any(included.Contains)));
        foreach(var (guild,id) in t.Shared)if(guilds.Contains(guild))Insert(new(){Name="Guild Chest",Base="Shared across bases",Container=id,Owner=guild.ToString()});
        foreach(var (siteId,site) in bases){
            var point=site.whereAt;
            if(!guilds.Contains(site.group)||point==null||!double.IsFinite(point.X+point.Y+point.Z))continue;
            var pin=new Spot{Id="bin-center-"+siteId,Kind="Bases",World=Spot.Map(point.X,point.Y),X=point.X,Y=point.Y,Z=point.Z};
            pin.Name="Base  "+pin.Coords;pin.Note="Base center. Use Base storage to inspect individual containers.";
            result.Centers.Add(pin);
        }
        foreach(var o in t.Objects){
            if(!bases.TryGetValue(o.Site,out var site)||!guilds.Contains(site.group)||o.Group!=Guid.Empty&&o.Group!=site.group)continue;
            string place="Base "+o.Site.ToString("N")[..6];
            if(site.whereAt!=null){var c=MapCoord.UIFromWorldCoord(site.whereAt);place=$"Base  {c.X:F0}, {c.Y:F0}";}
            var label=System.Text.RegularExpressions.Regex.Replace(o.Name.Replace('_',' '),@"(?<=[a-z])(?=[A-Z])"," ");
            var b=new StoreBin{Base=place,Name=label,Owner=site.group.ToString(),Container=o.Id};
            if(o.Pos is VectorLiteral p && double.IsFinite(p.x+p.y+p.z)){
                b.Pin=new(){Id="bin-"+o.Id,Name=label,Note=place,Kind="Base storage",World=Spot.Map(p.x,p.y),X=p.x,Y=p.y,Z=p.z};
                if(site.whereAt!=null){
                    var dx=(p.y-site.whereAt.Y)/100;var dy=(p.x-site.whereAt.X)/100;
                    b.Pin.Note+=$"   •   {Math.Abs(dx):F1} m {(dx<0?"W":"E")}   {Math.Abs(dy):F1} m {(dy<0?"S":"N")}   {(p.z-site.whereAt.Z)/100:+0.0;-0.0;0} m vertical from center";
                }
            }
            Insert(b);
        }
        result.Status=$"{result.Bins.Count:N0} containers   ·   {result.Bins.Sum(b=>b.Contents.Count):N0} stacks   ·   {result.Modified:g}"+
            (personal.Count==0?"   ·   No player bags linked":"")+(unreadable>0?$"   ·   {unreadable} player files unreadable":"")+
            (t.Skipped>0?$"   ·   {t.Skipped} unrecognized slot records":"");
        return result;
    }
    internal sealed class PlayerBags():IVisitor(".SaveData") {
        internal HashSet<string> Unlocks=new(FieldData.CI),Captures=new(FieldData.CI);
        const string captured=".SaveData.RecordData.PalCaptureCount";
        internal HashSet<string> Legacy=new(FieldData.CI),Quests=new(FieldData.CI),Travel=new(FieldData.CI),Relics=new(FieldData.CI);
        internal bool FullRelease;
        internal long Count;
        internal HashSet<string> Completed=>FullRelease?Quests:Legacy;
        public override IEnumerable<IVisitor> VisitArrayEntryBegin(string path,int index,ArrayPropertyMeta m){
            if(path==".SaveData.CompletedQuestArray_FullRelease")FullRelease=true;
            return [];
        }
        const string travel=".SaveData.RecordData.FastTravelPointUnlockFlag",relic=".SaveData.RecordData.RelicObtainForInstanceFlag";
        string pendingSpecies,flag;
        public override void VisitBool(string p,bool value){
            if(p!=travel+".Value"&&p!=relic+".Value")return;
            if(value&&flag!=null)(p==travel+".Value"?Travel:Relics).Add(flag);
            flag=null;
        }
        public override void VisitString(string p,string value){
            if(string.IsNullOrWhiteSpace(value)||value=="None")return;
            if(p==captured+".Key")pendingSpecies=value;
            if(p==travel+".Key"||p==relic+".Key")flag=value;
            if(p==".SaveData.CompletedQuestArray_FullRelease"){FullRelease=true;Quests.Add(value);}
            if(p==".SaveData.CompletedQuestArray")Legacy.Add(value);
            if(p==".SaveData.UnlockedRecipeTechnologyNames"||p.StartsWith(".SaveData.UnlockedRecipeTechnologyNames.",StringComparison.Ordinal))Unlocks.Add(value);
        }
        public override void VisitInt(string p,int value){
            if(p!=captured+".Value")return;
            if(value>0&&pendingSpecies!=null)Count+=value;
            if(value>0&&pendingSpecies!=null)Captures.Add(pendingSpecies.StartsWith("BOSS_",StringComparison.OrdinalIgnoreCase)?pendingSpecies.Substring(5):pendingSpecies);
            pendingSpecies=null;
        }
        internal Guid Owner;
        internal Dictionary<Guid,string> Bags=new();
        public override bool Matches(string p)=>p.StartsWith(".SaveData.",StringComparison.OrdinalIgnoreCase);
        public override void VisitGuid(string p,Guid g){
            if(p.EndsWith(".IndividualId.PlayerUId",StringComparison.OrdinalIgnoreCase))Owner=g;
            if(g!=Guid.Empty&&p.Contains(".InventoryInfo.",StringComparison.OrdinalIgnoreCase)&&p.EndsWith(".ID",StringComparison.OrdinalIgnoreCase))
                Bags[g]=p.Split('.')[^2].Replace("ContainerId","").Replace("Container","").Replace("Inventory"," inventory").Trim();
        }
    }
    sealed class StorageObject {
        internal Guid Id,Site,Group;
        internal string Name="Container";
        internal VectorLiteral? Pos;
    }
    const string Item=".worldSaveData.ItemContainerSaveData",Extra=".worldSaveData.GuildExtraSaveDataMap",ObjectsPath=".worldSaveData.MapObjectSaveData";
    sealed class Containers(CancellationToken cancel):IVisitor(".worldSaveData") {
        internal Dictionary<Guid,List<BinLine>> Slots=new();
        internal Dictionary<Guid,int> Capacity=new();
        internal Dictionary<Guid,Guid> Shared=new();
        internal List<StorageObject> Objects=new();
        internal int Skipped;
        Guid container,guild;
        int cap,slot,count;
        string name;
        StorageObject obj;
        List<BinLine> pending;
        bool module,packed;
        const string Chars=".worldSaveData.CharacterSaveParameterMap",Attr=Chars+".Value.RawData.SaveParameter.";
        internal Dictionary<Guid,Training> Details=new();
        Guid current;
        int trust,progress;
        bool favorite,lucky;
        public override bool Matches(string p)=>p.StartsWith(Item,StringComparison.Ordinal)||p.StartsWith(Extra,StringComparison.Ordinal)||p.StartsWith(ObjectsPath,StringComparison.Ordinal)||p.StartsWith(Chars,StringComparison.Ordinal);
        public override IEnumerable<IVisitor> VisitMapEntryBegin(string p,int index,MapPropertyMeta m){
            if(p==Item){container=default;pending=new();cap=0;cancel.ThrowIfCancellationRequested();}
            if(p==Extra)guild=default;
            if(p==Chars){current=default;trust=0;progress=-1;favorite=lucky=false;cancel.ThrowIfCancellationRequested();}
            return [];
        }
        public override void VisitMapEntryEnd(string p,int index,MapPropertyMeta m){
            if(p==Item&&container!=Guid.Empty){Slots[container]=pending;Capacity[container]=cap;}
            if(p==Chars&&current!=Guid.Empty)Details[current]=new(trust,favorite,lucky,progress);
        }
        public override IEnumerable<IVisitor> VisitArrayEntryBegin(string p,int index,ArrayPropertyMeta m){
            if(p==ObjectsPath){cancel.ThrowIfCancellationRequested();obj=new();module=false;}
            if(p==Item+".Value.Slots"){slot=index;count=0;name=null;packed=false;}
            return [];
        }
        public override void VisitArrayEntryEnd(string p,int i,ArrayPropertyMeta m){
            if(p==ObjectsPath&&obj.Id!=Guid.Empty)Objects.Add(obj);
            if(p==Item+".Value.Slots"&&!packed&&count>0&&!string.IsNullOrEmpty(name)&&name!="None")pending.Add(new(slot,name,count));
        }
        public override void VisitGuid(string p,Guid g){
            if(p==Item+".Key.ID")container=g;
            if(p==Extra+".Key")guild=g;
            if(p==Chars+".Key.InstanceId")current=g;
        }
        public override void VisitBool(string p,bool v){if(p==Attr+"IsRarePal")lucky=v;}
        public override void VisitByte(string p,byte n){if(p.StartsWith(Attr,StringComparison.Ordinal))Number(p,n);}
        public override void VisitInt64(string p,long n){if(p.StartsWith(Attr,StringComparison.Ordinal))Number(p,(int)Math.Clamp(n,0,1000000));}
        public override void VisitFloat(string p,float n){if(float.IsFinite(n)&&n>=0&&n<=1000000&&(p==Attr+"FriendshipPoint"||n==Math.Truncate(n)))Number(p,(int)n);}
        void Number(string p,int n){
            if(p==Attr+"FavoriteIndex")favorite=true;
            if(p==Attr+"FriendshipPoint")trust=n;
            if(p==Attr+"Rank_EXP"||p==Attr+"RankExp"||p==Attr+"Rank_Exp")progress=n;
        }
        public override void VisitVector(string p,VectorLiteral v){if(p==ObjectsPath+".MapObjectSaveData.WorldLocation")obj.Pos=v;}
        public override void VisitMapModelProperty(string p,MapModelDataProperty v){
            if(obj==null)return;
            obj.Group=v.GroupIdBelongTo;obj.Site=v.BaseCampIdBelongTo;
            // 1.1 omits the separate WorldLocation in many saves. Fixed objects
            // retain their placement transform in the model's packed RawData.
            var t=v.InitialTransformCache.Translation;
            if(t.x!=0||t.y!=0||t.z!=0)obj.Pos??=t;
        }
        public override void VisitInt(string p,int n){
            if(p.StartsWith(Attr,StringComparison.Ordinal)){Number(p,n);return;}
            if(p==Item+".Value.SlotNum")cap=n;
            else if(p.EndsWith(".StackCount"))count=n;
            else if(p.EndsWith(".SlotIndex"))slot=n;
        }
        public override void VisitString(string p,string v){
            if(p.EndsWith(".ModuleMap.Key"))module=v.EndsWith("::ItemContainer");
            if(p==ObjectsPath+".MapObjectSaveData.MapObjectId")obj.Name=v;
            if(p.EndsWith(".StaticId")||p.EndsWith(".StaticID"))name=v;
        }
        public override void VisitByteArray(string p,byte[] v){
            if(p==Item+".Value.Slots.Slots.RawData"){
                var row=Decode(v);if(row!=null){pending.Add(row);packed=true;}else if(v.Length>0&&(v.Length<8||BitConverter.ToInt32(v,4)>0))Skipped++;
            }else if(module&&p.EndsWith(".ModuleMap.Value.RawData")){
                if(v.Length>=16)obj.Id=FArchiveReader.ParseGuid(v);module=false;
            }else if(p==Extra+".Value.GuildItemStorage.RawData"&&guild!=Guid.Empty&&v.Length>=16)Shared[guild]=FArchiveReader.ParseGuid(v);
        }
    }
    // Current saves store a sparse index, stack count, then an Unreal FString.
    // Older saves supply fields separately. Never add both representations.
    internal static BinLine Decode(ReadOnlySpan<byte> v){
        if(v.Length<13)return null;
        int i=BinaryPrimitives.ReadInt32LittleEndian(v),n=BinaryPrimitives.ReadInt32LittleEndian(v[4..]),l=BinaryPrimitives.ReadInt32LittleEndian(v[8..]);
        if(i<0||n<=0||l is <-1024 or >1024 or 0)return null;
        int bytes=l<0?-2*l:l;
        if(bytes>v.Length-12)return null;
        var item=(l<0?Encoding.Unicode:Encoding.UTF8).GetString(v.Slice(12,bytes)).TrimEnd('\0');
        return string.IsNullOrWhiteSpace(item)||item=="None"||item.Any(char.IsControl)?null:new(i,item,n);
    }
}
