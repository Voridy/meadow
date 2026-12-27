using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Collections.Generic;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace Meadow;

// A missing profile is the only case where it's safe to start from scratch.
// Keep a byte-for-byte recovery copy before allowing any repaired state to replace it.
internal sealed class ProfileGuard {
    internal static Action<string> Warn;
    internal static Func<string,bool> Confirm;
    internal bool ReadOnly {get;private set;}
    byte[] original;
    bool recovering;
    internal string Backup {get;private set;}
    static bool Recoverable(Exception e)=>e is JsonException or InvalidDataException or FormatException or OverflowException or ArgumentException;
    static byte[] Fetch(string path,int limit){
        try{return FieldData.SmallFile(path,limit);}
        catch(FileNotFoundException){return null;}
        catch(DirectoryNotFoundException){return null;}
    }
    internal static T Load<T>(string path,int limit,Func<byte[],(T value,string changes)> parse,Func<T,ProfileGuard> guard) where T:class,new(){
        T Disabled(string why){
            var blank=new T();guard(blank).ReadOnly=true;
            Warn?.Invoke($"{path}\n\n{why}\n\nSaving is disabled for this file. The original is untouched. Close Meadow and restore a known good copy before editing.");
            return blank;
        }
        try{
            byte[] bytes=Fetch(path,limit);
            if(bytes==null && !File.Exists(path+".previous"))return new T();
            T value;string changes;
            try{
                if(bytes==null)throw new InvalidDataException("Main file is missing.");
                (value,changes)=parse(bytes);
            }catch(Exception err) when(Recoverable(err)){
                var prev=Fetch(path+".previous",limit);
                if(prev==null)return Disabled("Could not load this profile. "+err.Message);
                (value,changes)=parse(prev);
                changes="Recovered the previous saved version. "+changes;
            }
            var state=guard(value);
            state.original=bytes;
            if(string.IsNullOrEmpty(changes))return value;
            state.ReadOnly=true;
            state.recovering=true;
            if(bytes!=null){
                var backup=path+".damaged-"+DateTime.UtcNow.ToString("yyyyMMddHHmmss")+"-"+Guid.NewGuid().ToString("N")[..8];
                DiskBudget.WriteBytes(backup,bytes);
                state.Backup=backup;
            }
            var note=state.Backup==null?"The previous copy will be retained.":"Original bytes preserved in "+state.Backup;
            var prompt=$"{path}\n\n{changes}\n{note}\n\nSave this recovered profile and allow edits? No opens it read-only for this session.";
            if(Confirm?.Invoke(prompt)==true){
                state.ReadOnly=false;
                if(!state.Store(path,JsonSerializer.Serialize(value),limit))state.ReadOnly=true;
            }else if(Confirm==null)Warn?.Invoke(prompt);
            return value;
        }catch(Exception e) when(Recoverable(e)||e is IOException or UnauthorizedAccessException){
            return Disabled(e.Message);
        }
    }
    internal bool Store(string path,string json,int limit){
        if(ReadOnly)return false;
        try{
            var next=Encoding.UTF8.GetBytes(json);
            if(next.Length>limit)throw new InvalidDataException("This profile exceeds its size limit.");
            var current=Fetch(path,limit);
            if((current==null)!=(original==null)||current!=null&&!current.AsSpan().SequenceEqual(original)){
                ReadOnly=true;
                Warn?.Invoke(path+" changed outside this session. Saving is paused to protect your work. Reopen Meadow to read it again.");
                return false;
            }
            if(current!=null&&next.AsSpan().SequenceEqual(current))return true;
            if(!recovering&&current!=null)DiskBudget.WriteBytes(path+".previous",current);
            DiskBudget.WriteBytes(path,next);
            recovering=false;original=next;
            return true;
        }catch(Exception e) when(e is IOException or UnauthorizedAccessException or InvalidDataException){
            DiskBudget.Notice?.Invoke(path+" could not be saved. "+e.Message);
            return false;
        }
    }
    internal static (Desk,string) ParseDesk(byte[] bytes){
        var root=JsonNode.Parse(bytes) as JsonObject??throw new InvalidDataException("Workspace must be a JSON object.");
        var changed=new List<string>();
        if(root.TryGetPropertyValue("Work",out var raw)&&raw is not JsonObject){
            root["Work"]=new JsonObject();changed.Add("Work");
        }
        var work=root["Work"] as JsonObject;
        // Keep unrelated settings and tasks when an old or malformed field has the wrong type.
        if(work!=null)foreach(var property in typeof(WorkSettings).GetProperties().Where(p=>p.CanWrite)){
            if(!work.TryGetPropertyValue(property.Name,out var node))continue;
            try{
                if(node==null)throw new JsonException();
                var obj=node.Deserialize(property.PropertyType);
                if(obj is double d&&!double.IsFinite(d))throw new JsonException();
            }catch(Exception e) when(Recoverable(e)){
                work.Remove(property.Name);changed.Add(property.Name);
            }
        }
        if(root.TryGetPropertyValue("Seats",out var seats)){
            try{
                if(seats?.Deserialize<int[]>() is not {Length:12})throw new JsonException();
            }catch(Exception e) when(Recoverable(e)){root.Remove("Seats");changed.Add("Seats");}
        }
        var data=root.Deserialize<Desk>()??throw new InvalidDataException("No workspace data.");
        if(data.Marks==null||data.Missions==null||data.Keep==null||data.Implants==null||data.Batches==null||data.History==null||
           data.Processes==null||data.Lines==null||data.Devices==null||data.Options==null||data.Work==null||data.Seats==null||
           data.Missions.Any(m=>m?.Tasks==null||m.Checked==null||m.Tasks.Any(t=>t==null||t.WorkJob is < -1 or >12||t.Kind==null||t.Id==null))||
           data.History.Any(h=>h?.Totals==null)||data.Processes.Any(p=>p?.Inputs==null||string.IsNullOrEmpty(p.Item))||
           data.Batches.Any(b=>b==null)||data.Lines.Any(x=>x?.Item==null)||data.Devices.Any(x=>x==null))
            throw new InvalidDataException("Incomplete profile collections.");
        var s=data.Work;
        if(work!=null&&!work.ContainsKey("DrainMode")){
            if(s.Hunger==75)s.TimedBuffs=true;else s.DrainMode=2;
            if(s.Bath==40)s.Bath=20;
        }
        int Bound(int x,int hi,string key,int low=0){int v=Math.Clamp(x,low,hi);if(v!=x)changed.Add(key);return v;}
        s.Stars=Bound(s.Stars,4,"Stars");s.Trust=Bound(s.Trust,10,"Trust");s.Books=Bound(s.Books,10,"Books");
        s.Souls=Bound(s.Souls,20,"Souls");s.DrainMode=Bound(s.DrainMode,2,"DrainMode");
        s.Scope=Bound(s.Scope,2,"Scope");s.Facility=Bound(s.Facility,11,"Facility");s.Limit=Bound(s.Limit,50,"Limit",1);
        int free=s.Limit;
        for(int i=0;i<data.Seats.Length;i++){data.Seats[i]=Bound(data.Seats[i],free,"Seats");free-=data.Seats[i];}
        if(free==s.Limit){data.Seats[0]=1;changed.Add("Seats");}
        double D(double x,double max,string key,double min=0){
            var v=Math.Clamp(x,min,max);if(v!=x)changed.Add(key);return v;
        }
        s.Night=D(s.Night,100,"Night");s.Seconds=D(s.Seconds,3600,"Seconds");
        s.Hunger=D(s.Hunger,5000,"Hunger");s.San=D(s.San,5000,"San");s.Bath=D(s.Bath,3600,"Bath");
        s.PercentMinute=D(s.PercentMinute,100,"PercentMinute");s.PointsMinute=D(s.PointsMinute,5000,"PointsMinute");
        s.SanRelief=D(s.SanRelief,100,"SanRelief");s.Station=D(s.Station,1000,"Station");
        s.SoulMax=D(s.SoulMax,500,"SoulMax");s.TrustPerLevel=D(s.TrustPerLevel,100,"TrustPerLevel");
        s.GrowthShare=D(s.GrowthShare,100,"GrowthShare");s.EmptyMeters=D(s.EmptyMeters,10000,"EmptyMeters");
        s.LoadedMeters=D(s.LoadedMeters,10000,"LoadedMeters");s.AlphaReach=D(s.AlphaReach,1000,"AlphaReach");
        s.Handling=D(s.Handling,3600,"Handling");s.Stack=D(s.Stack,99999,"Stack",1);
        if(s.Stack!=Math.Truncate(s.Stack)){s.Stack=Math.Truncate(s.Stack);changed.Add("Stack");}
        if(s.Handling==0&&Math.Max(s.EmptyMeters,s.LoadedMeters)<=s.AlphaReach){s.Handling=2;changed.Add("Handling");}
        return (data,changed.Count==0?"":"Repaired settings: "+string.Join(", ",changed.Distinct())+".");
    }
    internal static (AtlasPrefs,string) ParseNotes(byte[] bytes){
        var p=JsonSerializer.Deserialize<AtlasPrefs>(bytes);
        if(p?.Pins==null||p.Pins.Any(x=>x==null)||p.Windows==null||p.Found==null||p.Found.Values.Any(v=>v==null)||p.Done==null||
            p.Saved==null||p.Stock==null||p.Recipes==null||p.Routes==null||p.Sources==null||p.Options==null||p.Locked==null)
            throw new InvalidDataException("Incomplete field notes.");
        return (p,"");
    }
}
