using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Globalization;
using System.IO;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Input;
using PalCalc.Model;
using static Meadow.UI;
namespace Meadow;
internal partial class Planner {

    async System.Threading.Tasks.Task<string> SyncCatalog(System.Threading.CancellationToken cancel){
        const string host="https://palsphere.app/data/v1/";
        async System.Threading.Tasks.Task<JsonDocument> Get(string part)=>JsonDocument.Parse(await Download(host+part+".json","Meadow/9.5",12000000,cancel));
        using var index=await Get("manifest");
        var h=index.RootElement;
        string revision=h.GetProperty("extractedAt").GetString();
        if(h.GetProperty("contract").GetString()!="sphere-data/v1"||h.GetProperty("game").GetProperty("version").GetString()!="1.1")
            throw new InvalidDataException("This catalog version requires a new compatibility check.");
        var current=await System.Threading.Tasks.Task.Run(()=>FieldData.Load(FieldData.SmallFile(FieldData.Current)),cancel);
        if(DateTimeOffset.Parse(revision,CultureInfo.InvariantCulture)<=DateTimeOffset.Parse(current.Info.ReferenceDate??"2026-12-15T12:11:55.171Z",CultureInfo.InvariantCulture))
            return "The local PalSphere records are up to date.";
        using var items=await Get("items");
        using var species=await Get("species");
        using var recipes=await Get("recipes");
        return await System.Threading.Tasks.Task.Run(()=>{
            var patch=ReferencePatch(current,revision,items.RootElement,species.RootElement,recipes.RootElement);
            if(current.Info.Release!=FieldData.Load(FieldData.SmallFile(FieldData.Current)).Info.Release)throw new IOException("The active edition changed. Retry.");
            return Install(patch,cancel);
        },cancel);
    }
    // Keep curated station names, solver data, exceptional species and pinned internal IDs intact.
    static byte[] ReferencePatch(FieldData current,string revision,JsonElement items,JsonElement species,JsonElement recipes){
        foreach(var obj in new[]{items,species,recipes})
            if(obj.GetProperty("gameVersion").GetString()!="1.1"||obj.GetProperty("contract").GetString()!="sphere-data/v1"||obj.GetProperty("extractedAt").GetString()!=revision)
                throw new InvalidDataException("Inconsistent catalog revisions.");
        int goods=0,pals=0,methods=0;
        foreach(var g in items.GetProperty("groups").EnumerateArray())
            foreach(var v in g.GetProperty("variants").EnumerateArray()){
                if(!current.Goods.TryGetValue(v.GetProperty("codename").GetString(),out var item))continue;
                goods++;
                foreach(var (key,label) in new[]{("weight","Weight"),("maxStack","Stack limit")})
                    if(g.TryGetProperty(key,out var value)&&value.ValueKind==JsonValueKind.Number)item.Facts[label]=value.ToString();
                if(v.TryGetProperty("stats",out var stats)&&stats.ValueKind==JsonValueKind.Object)
                    foreach(var kv in stats.EnumerateObject()){
                        var key=kv.Name=="sell"?"Base value":item.Facts.Keys.FirstOrDefault(k=>Fold(k)==Fold(kv.Name));
                        if(key!=null&&kv.Value.ValueKind==JsonValueKind.Number)item.Facts[key]=kv.Value.ToString();
                    }
            }
        foreach(var p in species.GetProperty("species").EnumerateArray()){
            if(!current.Species.TryGetValue(p.GetProperty("codename").GetString(),out var card))continue;
            pals++;
            var stats=p.GetProperty("stats");
            foreach(var (key,label) in new[]{("hp","Health"),("defense","Defense"),("shotAttack","Attack"),("walkSpeed","Walk"),("transportSpeed","Transport"),("runSpeed","Run"),("stamina","Stamina"),("rideSprintSpeed","Sprint")})
                if(stats.TryGetProperty(key,out var val)&&val.TryGetInt32(out int number)&&number>0&&number<100000)card.Facts[label]=number.ToString();
            if(p.TryGetProperty("activeSkills",out var moves)&&moves.ValueKind==JsonValueKind.Array&&moves.GetArrayLength()>0)
                card.Moves=moves.EnumerateArray().Select(m=>$"Lv {m.GetProperty("level")}   {m.GetProperty("name")}").ToArray();
        }
        foreach(var r in recipes.GetProperty("recipes").EnumerateArray()){
            string id=r.GetProperty("productId").GetString();
            if(!current.Methods.TryGetValue(id,out var variants))continue;
            var mats=new Dictionary<string,int>(FieldData.CI);
            foreach(var m in r.GetProperty("materials").EnumerateArray()){
                string key=m.GetProperty("codename").GetString();
                mats[key]=checked(mats.GetValueOrDefault(key)+m.GetProperty("count").GetInt32());
            }
            var matches=variants.Where(v=>v.Cost.Count==mats.Count&&v.Cost.Keys.All(mats.ContainsKey)).ToArray();
            var pick=variants.Length==1?variants[0]:matches.Length==1?matches[0]:null;
            if(pick==null||mats.Count==0||mats.Keys.Any(k=>!current.Goods.ContainsKey(k)))continue;
            pick.Cost=mats;pick.Qty=r.GetProperty("productCount").GetInt32();
            if(r.TryGetProperty("workAmount",out var work)&&work.ValueKind==JsonValueKind.Number)pick.Work=work.GetDouble();
            methods++;
        }
        if(goods<2000||pals<275||methods<900)throw new InvalidDataException("Reference coverage fell below the minimum.");
        var v0=Version.Parse(current.Info.Release);
        var h=new FieldPack{Game="1.1",Schema=1,Release=new Version(v0.Major,v0.Minor,Math.Max(v0.Build,0),checked(Math.Max(0,v0.Revision)+1)).ToString(),
            BasedOn=current.Info.Release,Hashes=new(),ReferenceDate=revision};
        using var buffer=new MemoryStream();
        using(var zip=new System.IO.Compression.ZipArchive(buffer,System.IO.Compression.ZipArchiveMode.Create,true)){
            void Write(string file,object source){
                byte[] part=JsonSerializer.SerializeToUtf8Bytes(source);
                h.Hashes[file]=Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(part));
                using var entry=zip.CreateEntry(file).Open();entry.Write(part);
            }
            Write("pals.json",current.Pals);Write("items.json",current.Items);Write("recipes.json",current.Recipes);
            using var meta=zip.CreateEntry("manifest.json").Open();JsonSerializer.Serialize(meta,h);
        }
        return buffer.ToArray();
    }
}

