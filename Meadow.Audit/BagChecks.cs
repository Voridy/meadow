using System.Text;
using PalCalc.SaveReader;
namespace Meadow;
internal partial class Planner {
    void AuditBags(){
        var who=new SaveStock.PlayerBags();
        var owner=Guid.NewGuid();var keys=Guid.NewGuid();var pack=Guid.NewGuid();
        who.VisitGuid(".SaveData.IndividualId.PlayerUId",owner);
        who.VisitGuid(".SaveData.InventoryInfo.KeyItemContainerId.ID",keys);
        who.VisitGuid(".SaveData.InventoryInfo.CommonContainerId.ID",pack);
        who.VisitGuid(".SaveData.Equipment.Slot.ID",Guid.NewGuid());
        Check(who.Owner==owner&&who.Bags.Count==2&&who.Bags.ContainsKey(keys)&&who.Bags.ContainsKey(pack),"bag selection");
        var packets=new List<(Guid Bag,byte[] Raw)>();
        var k=new StoreBin{Container=keys,Contents=[]};
        var d=new StoreBin{Container=pack,Contents=[]};

        foreach(var (id,t) in PassiveCatalog.Implants){
            bool disposable=PassiveCatalog.Disposable(t);
            int qty=disposable?3:1;
            foreach(bool wide in new[]{false,true}){
                var bytes=(wide?Encoding.Unicode:Encoding.UTF8).GetBytes(id+"\0");
                using var record=new MemoryStream();
                using var w=new BinaryWriter(record);
                w.Write(7);w.Write(qty);w.Write(wide?-(id.Length+1):bytes.Length);w.Write(bytes);
                var raw=record.ToArray();
                var line=SaveStock.Decode(raw);
                Check(line?.Item==id&&line.Amount==qty&&line.Slot==7,"stack reader "+id);
                Check(SaveStock.Decode(raw.AsSpan(0,raw.Length-2))==null,"truncated stack");
                if(!wide){
                    (disposable?d:k).Contents.Add(line);
                    packets.Add((disposable?pack:keys,raw));
                }
            }
        }
        Guid second=Guid.NewGuid(),otherBag=Guid.NewGuid();
        packets.Add((otherBag,packets.First(a=>a.Bag==pack).Raw));
        FixtureFile player=new(v=>{
            v.VisitGuid(".SaveData.IndividualId.PlayerUId",owner);
            v.VisitGuid(".SaveData.InventoryInfo.KeyItemContainerId.ID",keys);
            v.VisitGuid(".SaveData.InventoryInfo.CommonContainerId.ID",pack);
        });
        FixtureFile other=new(v=>{
            v.VisitGuid(".SaveData.IndividualId.PlayerUId",second);
            v.VisitGuid(".SaveData.InventoryInfo.CommonContainerId.ID",otherBag);
        });
        FixtureFile level=new(v=>{
            const string id=".worldSaveData.ItemContainerSaveData",rows=id+".Value.Slots";
            int i=0;
            foreach(var bag in packets.GroupBy(a=>a.Bag)){
                v.VisitMapEntryBegin(id,i,null);v.VisitGuid(id+".Key.ID",bag.Key);
                int pos=0;
                foreach(var s in bag){
                    v.VisitArrayEntryBegin(rows,pos,null);
                    v.VisitByteArray(rows+".Slots.RawData",s.Raw);
                    v.VisitArrayEntryEnd(rows,pos++,null);
                }
                v.VisitMapEntryEnd(id,i++,null);
            }
        });
        SaveStock Scan(HashSet<Guid> allowed)=>SaveStock.Scan(new ISaveGame(level,[player,other]),allowed,[],new(),CancellationToken.None);
        var data=Scan([owner]);
        Check(data.AllBagsMatched&&data.VerifiedPlayers==1&&data.Bins.Count==2&&data.Bins.All(a=>a.Container!=otherBag),"owner scope");
        Check(!Scan([Guid.NewGuid(),owner]).AllBagsMatched,"missing player file");
        var both=Scan([owner,second]);
        Check(both.AllBagsMatched&&both.Bins.Count==3&&both.Totals().Values.Sum()==14+21*3+3,"explicit multi-owner inclusion");
        var totals=data.Totals();
        Check(totals.Values.Sum()==14+21*3,"no duplicate stacks");
        Check(totals.Count==35&&d.Contents.Count==21&&k.Contents.Count==14,"key bag vs pack");
        foreach(var (id,t) in PassiveCatalog.Implants){
            var src=PassiveSource.For("JetDragon",t,null,Donors,totals[id],false,copies:3);
            Check(src.Ready&&data.With(id).Count()==1,"bag stock recommendation "+id);
        }
        Console.WriteLine("PASS   Synthetic bag links, player isolation, missing files, 35 implant IDs in UTF-8 and UTF-16, truncated stack rejection, quantities and source hints.");
    }
}
