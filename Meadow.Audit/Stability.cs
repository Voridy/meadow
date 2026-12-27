// Independent tests on a throwaway working directory. No live worlds, saved profiles or network.
using System.Diagnostics;
using System.Reflection;
using System.Globalization;
using System.Text.Json;
using PalCalc.Model;
using PalCalc.SaveReader.SaveFile;
namespace Meadow;
internal partial class Planner {
    static string dest;
    static void Say(string x)=>Console.WriteLine(x);
    static void Expect(bool ok,string msg){if(!ok)throw new Exception(msg);}
    void Stability(string[] args){
        if(args.Length!=4)throw new ArgumentException("--stability output-directory published-App portable-Data");
        dest=Path.GetFullPath(args[1]);var app=Path.GetFullPath(args[2]);var data=Path.GetFullPath(args[3]);
        Directory.CreateDirectory(dest);
        var original=Environment.CurrentDirectory;
        var temp=Directory.CreateTempSubdirectory("Meadow96-audit-");
        try{
            Directory.SetCurrentDirectory(temp.FullName);
            File.Copy(Path.Combine(app,"Fieldbook.meadow"),"Fieldbook.meadow");
            foreach(var n in new[]{"sp","items","rec"})File.Copy(Path.Combine(data,n+".json"),n+".json");
            Souls();Ranks();Import().GetAwaiter().GetResult();
            Profile();Work();RosterAndProfiles();CombatChecksExtra();Supply();PlayerDiscovery(app);CatalogAudit();Routes();Sweep();Shipped(app);
            Say("PASS | Meadow 9.6 stability and accuracy regression run complete.");
        }finally{
            Directory.SetCurrentDirectory(original);
            temp.Delete(true);
        }
    }
    static void Souls(){
        int[] small=[0,1,3,6,10],middle=[0,1,3,6],giant=[0,1,3,5,8,11,14,18,22,26,30];
        int[] Costs(int rank)=>[small[Math.Min(rank,4)],middle[Math.Clamp(rank-4,0,3)],middle[Math.Clamp(rank-7,0,3)],giant[Math.Max(0,rank-10)]];
        var rng=new Random(951123);
        var q=new SoulPlan(); q.Add([0,0,0,0],[20,20,20,20]); q.Solve([0,0,0,0],true);
        Expect(q.Additional==143&&q.Direct.SequenceEqual(new long[]{40,24,24,120}),"full costs");
        for(int i=0;i<50000;i++){
            int[] V()=>Enumerable.Range(0,4).Select(k=>rng.Next(21)).ToArray();
            var from=V();var to=V();int count=i%3==0?9999:rng.Next(1,21);
            var bag=V().Select(x=>x*count).ToArray(); q=new();q.Add(from,to,count);
            var want=new long[4];for(int s=0;s<4;s++)for(int j=0;j<4;j++)want[j]+=count*Math.Max(0,Costs(to[s])[j]-Costs(from[s])[j]);
            Expect(want.SequenceEqual(q.Direct),"rank charges");
            foreach(var combine in new[]{true,false}){
                q.Solve(bag,combine);
                // For crush only, every prefix of denominations from the largest down must have enough value.
                long net=0,low=0;
                for(int j=3;j>=0;j--){net+=(bag[j]-want[j])*(1L<<j); low=Math.Min(low,net);}
                long minimum=(Math.Max(0,combine?-net:-low)+7)/8;
                Expect(minimum==q.Additional,"too many souls");
                for(int j=0;j<4;j++){
                    long final=bag[j]-want[j]+(j==3?minimum:2*q.Crush[j+1]-2*q.Combine[j])+(j==0?0:q.Combine[j-1]-q.Crush[j]);
                    Expect(final==q.Left[j]&&final>=0,"unbalanced souls");
                }
            }
        }
        Say("PASS | 100000 soul solves, both modes, 50000 seeded rank/stock combinations. Full cost = 143 Giant equivalents.");
    }
    static void Ranks(){
        int[] trust=[6000,13000,21000,30000,40000,55000,80000,110000,150000,200000];
        for(int i=0;i<10;i++) foreach(int delta in new[]{-1,0,1})Expect(TrainingMath.Rank(trust[i]+delta)==i+(delta>=0?1:0),"trust");
        int[] cond=[4,8,12,24];int cases=0;
        for(int i=0;i<5;i++)for(int j=i;j<5;j++)for(int c=0;c<(i==4?1:cond[i]);c++){
            Expect(TrainingMath.Need(i,j,c)==Math.Max(0,cond.Skip(i).Take(j-i).Sum()-c),"copies");cases++;
        }
        for(int i=0;i<=100;i++)for(int j=0;j<=100;j++)Expect(TrainingMath.Fruit(i,j)==Math.Max(0,Math.Ceiling((j-i)/10d)),"fruit");
        Say($"PASS | 30 Trust boundaries, {cases} condensation cases, 10201 IV pairs.");
    }
    static async Task Import(){
        string f=Path.GetFullPath("synthetic.bin");File.WriteAllText(f,"ABCD");
        string Probe()=>StableImport.Fingerprint([f],[]);
        int calls=0;
        var old=new IncrementalSaveParts();
        var a=await StableImport.Read(Probe,()=>old.Read("test",[f],()=>File.ReadAllText(f)),null,default,0); old.Commit();
        var when=File.GetLastWriteTimeUtc(f);
        File.WriteAllText(f,"WXYZ");File.SetLastWriteTimeUtc(f,when);
        var next=new IncrementalSaveParts(old);
        string Parse(){calls++;return next.Read("test",[f],()=>File.ReadAllText(f));}
        var b=await StableImport.Read(Probe,Parse,a.Stamp,default,0);
        var cached=next.Read("test",[f],()=>File.ReadAllText(f));
        var manual=await StableImport.Read(Probe,()=>new IncrementalSaveParts().Read("test",[f],()=>File.ReadAllText(f)),null,default,0);
        Expect(calls==1&&b.Data=="WXYZ"&&cached=="WXYZ"&&manual.Data=="WXYZ","metadata-preserving refresh");
        Say($"PASS | Same size and restored timestamp. File WXYZ, auto parse calls {calls}, auto result {b.Data??"unchanged"}, component {cached}, forced {manual.Data}.");
        int refused=0;
        try{await StableImport.Read(Probe,()=>{File.AppendAllText(f,"!");return "bad";},null,default,0);}catch(IOException){refused++;}
        using var aborted=new CancellationTokenSource();aborted.Cancel();
        try{await StableImport.Read(Probe,()=>"bad",null,aborted.Token,0);}catch(OperationCanceledException){refused++;}
        File.WriteAllText(f,"");
        try{Probe();}catch(IOException){refused++;}
        File.Delete(f);try{Probe();}catch(IOException){refused++;}
        Expect(refused==4,"missing/torn/cancel");Say("PASS | Missing, empty, changed-during-parse and pre-cancelled input rejected.");
        int writes=0;
        Parallel.For(0,200,i=>{if(DiskBudget.TrySave("temp/profile.json",JsonSerializer.Serialize(new{n=i,txt=new string('a',300)})))Interlocked.Increment(ref writes);});
        using var obj=JsonDocument.Parse(File.ReadAllText("temp/profile.json"));
        Expect(writes==200&&Directory.GetFiles("temp").Length==1,"atomic writes"); Say("PASS | 200 writes to one synthetic profile, valid final JSON, no temporary files left.");
    }
    void Profile(){
        var good=new Desk();good.Missions.Add(new Mission{Name="Keep my goals"});
        good.Missions.Single().Tasks.Add(new("Pal","Anubis",1,"Support",WorkJob:12));
        good.Seats[0]=8;good.Work.Food="existing";good.Work.San=62;
        string normal=JsonSerializer.Serialize(good);
        string bad=normal.Replace("\"Stars\":4","\"Stars\":\"invalid\"");
        int warnings=0;
        ProfileGuard.Warn=_=>warnings++;ProfileGuard.Confirm=_=>false;
        void Open(string path,string payload){
            deskFile=path;lastDeskPayload=lastDeskPath=null;
            File.WriteAllText(path,payload);desk=Desk.Read(path);
        }
        Open("normal.json",normal);desk.Work.Snacks=true;PersistDesk();
        Expect(!desk.Guard.ReadOnly&&Desk.Read(deskFile).Work.Snacks&&File.ReadAllText(deskFile+".previous")==normal,"normal migration and backup");
        Open("rejected.json",bad);desk.Work.Bonuses=false;PersistDesk();
        Expect(desk.Guard.ReadOnly&&File.ReadAllText(deskFile)==bad&&File.ReadAllText(desk.Guard.Backup)==bad&&desk.Missions.Count==1,"declined recovery");
        ProfileGuard.Confirm=_=>true;
        Open("fixed.json",bad);desk.Work.Bonuses=false;PersistDesk();
        var check=Desk.Read(deskFile);
        Expect(!desk.Guard.ReadOnly&&File.ReadAllText(desk.Guard.Backup)==bad&&!check.Work.Bonuses&&check.Work.Food=="existing"&&check.Work.San==62&&check.Missions.Single().Name=="Keep my goals"&&check.Seats[0]==8,"goal recovery");
        Open("short.json","{\"Work\":");desk.Work.Bonuses=false;PersistDesk();
        Expect(desk.Guard.ReadOnly&&File.ReadAllText(deskFile)=="{\"Work\":","truncated file");
        File.WriteAllText("fallback.json.previous",normal);Open("fallback.json","{");
        Expect(desk.Missions.Count==1&&!desk.Guard.ReadOnly&&File.ReadAllText(desk.Guard.Backup)=="{"&&Desk.Read(deskFile).Missions.Count==1,"prior revision");
        File.WriteAllText("lock.json",normal);
        using(var locked=File.Open("lock.json",FileMode.Open,FileAccess.ReadWrite,FileShare.None)){
            deskFile="lock.json";desk=Desk.Read(deskFile);
            Expect(desk.Guard.ReadOnly,"transient read lock");
        }
        PersistDesk();Expect(File.ReadAllText("lock.json")==normal,"locked profile preserved");
        Open("external.json",normal);File.WriteAllText(deskFile,"external");PersistDesk();
        Expect(desk.Guard.ReadOnly&&File.ReadAllText(deskFile)=="external","external changes");
        foreach(int v in new[]{-1,0,4,5,int.MaxValue}){
            var cfg=good.Work;cfg.Stars=v;cfg.Books=v;cfg.Trust=v;cfg.Scope=v;cfg.Souls=v;cfg.DrainMode=v;cfg.Facility=v;cfg.Limit=v;
            good.Seats=Enumerable.Repeat(v,12).ToArray();
            Open("range"+v+".json",JsonSerializer.Serialize(good));var q=desk.Work;
            Expect(q.Stars==Math.Clamp(v,0,4)&&q.Books is >=0 and <=10&&q.Trust is >=0 and <=10&&q.Souls is >=0 and <=20&&q.Scope is >=0 and <=2&&q.Facility is >=0 and <=11&&q.DrainMode is >=0 and <=2&&q.Limit is >=1 and <=50&&desk.Seats.Sum()<=q.Limit&&desk.Missions.Count==1,"nested bounds");
            q.Scope=0;Expect(Workers(1,q,Engine(q),AvailablePartners(q),true).Count>0,"Watering bounds");
        }
        File.WriteAllText("notes.json","{");
        var notes=AtlasPrefs.Read("notes.json");notes.Store("notes.json");
        Expect(notes.Guard.ReadOnly&&File.ReadAllText("notes.json")=="{"&&warnings>=4,"field notes");
        ProfileGuard.Warn=null;ProfileGuard.Confirm=null;
        Say("PASS | Profile migration, original backup, repaired and declined settings, previous recovery, locked and malformed files, external edits, range checks and field notes.");
    }
    PalInstance PalFor(string name,int stars=4,bool away=false,int instance=1){
        var id=atlas.Pals.First(x=>x.Name==name).Id;
        return new(){NickName="pal"+instance,Pal=PassiveCatalog.Species[id],PalInstanceId=new(Guid.Empty,new Guid(instance,0,0,new byte[8])),
           Gender=PalGender.FEMALE,Level=80,Rank=stars+1,IsOnExpedition=away,Location=new(){Type=LocationType.Palbox,Index=instance,ContainerId="test"},
           IV_HP=100,IV_Shot=100,IV_Defense=100,SoulRanks=[20,20,20,20],ActiveSkills=[],EquippedActiveSkills=[],PassiveSkills=[]};
    }
    void Work(){
        var cat=new WorkSettings{Books=0,Bonuses=false};var eng=Engine(cat);
        using(var log=new StreamWriter(Path.Combine(dest,"tiers.csv"))){
            log.WriteLine("job,name,natural,fourStars,powerByTier");
            for(int j=0;j<12;j++){
                string powers=string.Join("/",Enumerable.Range(1,10).Select(i=>WorkEngine.Power(j,i)));
                foreach(var r in Workers(j,cat,eng,AvailablePartners(cat),false).Where(x=>!x.Alpha)){
                    int permanent=WorkLevels.Read(new PalInstance{Pal=PassiveCatalog.Species[r.Card.Id],Rank=5,PassiveSkills=[]},true)[j];
                    log.WriteLine($"{j},{r.Label},{r.Natural},{permanent},{powers}");
                }
            }
        }
        foreach(var n in Enumerable.Range(0,5)){
            var s=new WorkSettings{Stars=n,Snacks=true,Spores=true,HasYield=true};
            var all=AvailablePartners(s);
            all.Remove("Woolipop");
            var a=Workers(2,s,Engine(s),all,true).First(x=>x.Label=="Prunelia");
            all.Remove("Woolipop Terra");all.Add("Woolipop",n);
            var b=Workers(2,s,Engine(s),all,true).First(x=>x.Label=="Prunelia");
            Expect(a.Input.Yield==new[]{18,22,26,30,35}[n]&&b.Input.Diet==new[]{10,12,14,16,20}[n]&&a.Input.Diet==new[]{15,17,19,21,25}[n]&&a.Input.Calm==new double[]{10,11.5,13,14,15}[n],"partner curves");
            Say($"PASS | Stars {n}: Prunelia yield {a.Input.Yield}%, Woolipop {b.Input.Diet}%, Terra {a.Input.Diet}%, Shroomer Noct {a.Input.Calm}%.");
        }
        roster.Clear();roster.Add(new(PalFor("Jellroy",4,false,1)));roster.Add(new(PalFor("Jelliette",4,true,2)));
        foreach(var k in new[]{1,2}){
            var owned=new WorkSettings{Scope=k,Limit=2};int[] demand=new int[12];demand[1]=2;
            var picks=MakeCrew(owned,demand,out var support);
            Expect(picks.Count==1&&picks[0].Input.Boost==0&&!picks[0].Pal.IsOnExpedition&&support.Length==0,"away worker");
            Say($"PASS | Scope {k} watering. Crew {picks.Count}, away assigned {picks.Count(p=>p.Pal.IsOnExpedition)}, bonuses {string.Join("/",picks.Select(r=>r.Input.Boost))}; combat candidates {Candidates(false).Count()}.");
            demand[1]=1;
            var single=Workers(1,owned,Engine(owned),AvailablePartners(owned),true).First(x=>x.Label=="Jellroy");
            var solo=Workers(1,owned,Engine(owned),AvailablePartners(owned),false).First(x=>x.Label=="Jellroy");
            Expect(single.E.Output==solo.E.Output,"away partner");
            roster[1].Pal.IsOnExpedition=false;demand[1]=2;
            var back=MakeCrew(owned,demand,out _);Expect(back.Count==2&&back.All(x=>x.Input.Boost==120),"returned pair");
            roster[1].Pal.IsOnExpedition=true;
            Say($"PASS | Jellroy output ratio with only an away partner available: {single.E.Output/solo.E.Output:F3}.");
        }
        roster.Clear();roster.Add(new(PalFor("Wixen Noct")));roster.Add(new(PalFor("Woolipop",4,false,2)));roster.Add(new(PalFor("Woolipop Terra",0,false,3)));
        var current=new WorkSettings{Scope=1,Snacks=true,TimedBuffs=false};
        var chosen=Workers(0,current,Engine(current),AvailablePartners(current),true).Single();
        var noTerra=AvailablePartners(current);noTerra.Remove("Woolipop Terra");
        var other=Workers(0,current,Engine(current),noTerra,true).Single();
        Expect(chosen.Input.Diet==20&&chosen.E.Output==other.E.Output,"stronger regular Woolipop");
        Say($"PASS | 4-star Woolipop + 0-star Terra in roster: selected {chosen.Input.Diet}% vs {other.Input.Diet}% without Terra. Continuous output {chosen.E.Output:F3} vs {other.E.Output:F3}.");
        roster.Clear();var watch=Stopwatch.StartNew();
        var cfg=new WorkSettings{Limit=50,Scope=2};
        for(int i=0;i<1000;i++)roster.Add(new(PalFor(atlas.Pals[i%atlas.Pals.Length].Name,4,false,i+1)));
        var crew=MakeCrew(cfg,[4,4,4,4,4,4,4,4,4,4,6,4],out var idle);
        Expect(crew.Count==50&&crew.Select(x=>x.Key).Distinct().Count()==50&&idle.Length==0,"large roster");
        Say($"PASS | 1000 Pal fixture, 50 distinct assignments across 12 jobs, {watch.ElapsedMilliseconds} ms.");
        roster.Clear();
    }
    void RosterAndProfiles(){
        var old=PalFor("Anubis");
        var edits=new Action<PalInstance>[]{
            p=>p.NickName="new",p=>p.SoulRanks[1]=3,p=>p.IV_HP=64,p=>p.IV_Shot=55,p=>p.IV_Defense=80,p=>p.Rank=2,
            p=>p.Level=21,p=>p.IsAlpha=true,p=>p.Gender=PalGender.MALE,p=>p.IsOnExpedition=true,p=>p.Location.Index=200,
            p=>p.Location.ContainerId="moved",p=>p.WorkBonuses=new(){{WorkType.Farming,1}}
        };
        foreach(var change in edits){var b=PalFor("Anubis");change(b);Expect(RosterDelta.Reuse([old],[b])==0,"unexpected roster reuse");}
        Expect(RosterDelta.Reuse([old],[PalFor("Anubis")])==1,"unchanged");
        Expect(RosterDelta.Reuse([old],[PalFor("Anubis",4,false,2)])==0,"new ID");
        Expect(RosterDelta.Reuse([old,old],[PalFor("Anubis")])==0,"ambiguous ID");
        Say($"PASS | {edits.Length} changed roster fields, unchanged row, replacement ID and duplicate old ID.");
        foreach(bool extended in new[]{true,false})foreach(bool support in new[]{true,false}){
            var w=new WorkSettings{ExtendedAlpha=extended,Bonuses=support};
            var list=Workers(7,w,Engine(w),AvailablePartners(w),support);
            Say($"ALPHA | 4-star mining, extension {extended}, base partners {support}. "+string.Join(", ",list.Take(2).Select(x=>$"{x.Label} {x.E.Output:F3}")));
        }
    }
    void CombatChecksExtra(){
        var p=PalFor("Lamball");p.IsAlpha=false;var stats=Stats8(atlas.Species[p.Pal.InternalName],p,trust:10);
        p.IsAlpha=true; var alpha=Stats8(atlas.Species[p.Pal.InternalName],p,trust:10);
        var off=Stats8(atlas.Species[p.Pal.InternalName],p,trust:10,alphaMultiplier:1);
        Expect(alpha.HP==Math.Floor(stats.HP*1.2)&&stats==off&&stats.Attack==alpha.Attack&&stats.Defense==alpha.Defense,"owned Alpha health estimate");
        Say($"PASS | Level 80 Trust 10 Lamball HP normal {stats.HP} and Alpha {alpha.HP}.");
        var times=new List<double>();
        foreach(var fruit in new[]{false,true,true}){
            var w=Stopwatch.StartNew();var r=Combat("Ice",0,0,0,fruit,false,80,0,.8,2);w.Stop();times.Add(w.Elapsed.TotalMilliseconds);
            Expect(r.Count==301&&r.All(x=>double.IsFinite(x.Score)),"combat");
            Say($"PASS | Ice opponent, 301 scores, fruits {fruit}, {times.Last():F1} ms headless.");
        }
    }
    void Supply(){
        List<ProcessLine> jobs=[new("A",10,new(){{"Raw",10},{"Tool",10}}),new("B",10,new(){{"Raw",10}})];
        var flows=SupplyNetwork.Demand(jobs);flows.Add(new("Raw",10,0));
        var a=SupplyNetwork.Simulate(flows,jobs,1,new());
        Expect(a.Balances.Single(x=>x.Id=="B").Future==10&&a.Balances.Single(x=>x.Id=="Raw").Future==0,"redistribute capacity");
        foreach(bool reverse in new[]{true,false})foreach(double tools in new[]{0,2,4,5,6,10}){
            var list=reverse?jobs.AsEnumerable().Reverse().ToList():jobs;
            var trial=SupplyNetwork.Demand(list);trial.Add(new("Raw",10,0));trial.Add(new("Tool",tools,0));
            var r=SupplyNetwork.Simulate(trial,list,1,new()).Balances.ToDictionary(x=>x.Id,x=>x.Future);
            Expect(Math.Abs(r["A"]-Math.Min(tools,5))<1e-8&&Math.Abs(r["A"]+r["B"]-10)<1e-8&&r["Raw"]<1e-8,"shared inputs and row order");
        }
        Say("PASS | Shared raw 10/h, A also needs absent Tool. End of 1h: "+string.Join(", ",a.Balances.Select(x=>$"{x.Id}={x.Future:F1}")));
        List<ProcessLine> basic=[new("A",10,new(){{"Raw",20}}),new("B",5,new(){{"A",10}})];
        var b=SupplyNetwork.Simulate(SupplyNetwork.Demand(basic),basic,2,new(){{"Raw",20}});
        Expect(b.Balances.Single(x=>x.Id=="B").Future==5,"chain");
        Say("PASS | Two-stage supply line with finite inventory.");
    }
    void Shipped(string app){
        var asm=Assembly.LoadFrom(Path.Combine(app,"PalCalc.UI.dll"));
        Type T(string name)=>asm.GetType("Meadow."+name,true);
        MethodInfo F(string type,string method)=>T(type).GetMethod(method,BindingFlags.Static|BindingFlags.NonPublic|BindingFlags.Public);
        Expect(FileVersionInfo.GetVersionInfo(asm.Location).FileVersion=="9.6.0.0","release version");
        int checks=0;
        for(int j=0;j<12;j++)for(int n=1;n<=10;n++){
            Expect((int)F("WorkEngine","Power").Invoke(null,[j,n])==WorkEngine.Power(j,n),"binary table");checks++;
        }
        foreach(bool ext in new[]{true,false})foreach(bool alpha in new[]{true,false})foreach(string id in new[]{"Sekhmet","PinkRabbit_Grass"})
        for(int facility=0;facility<12;facility++){
            var cfg=new WorkSettings{Facility=facility,ExtendedAlpha=ext};
            var settings=JsonSerializer.Deserialize(JsonSerializer.Serialize(cfg),T("WorkSettings"));
            foreach(int job in new[]{4,7})for(int star=0;star<=4;star++){
                Expect((int)F("WorkEngine","StationSkill").Invoke(null,[job,id,alpha,star,settings])==WorkEngine.StationSkill(job,id,alpha,star,cfg),"station mismatch");
                checks++;
            }
        }
        var path="shipped.json";var sample=new Desk();sample.Missions.Add(new Mission{Name="First goal"});
        var damaged=JsonSerializer.Serialize(sample).Replace("\"Stars\":4","\"Stars\":\"invalid\"");
        File.WriteAllText(path,damaged);
        var obj=F("Desk","Read").Invoke(null,[path]);
        Expect(((System.Collections.IList)T("Desk").GetProperty("Missions").GetValue(obj)).Count==1&&File.ReadAllText(path)==damaged,"binary goal recovery");
        var lines=new ProcessLine[]{new("A",10,new(){{"Raw",10},{"Tool",10}}),new("B",10,new(){{"Raw",10}})};
        var runs=JsonSerializer.Deserialize(JsonSerializer.Serialize(lines),typeof(List<>).MakeGenericType(T("ProcessLine")));
        var flows=(System.Collections.IList)F("SupplyNetwork","Demand").Invoke(null,[runs]);
        flows.Add(Activator.CreateInstance(T("Flow"),["Raw",10d,0d]));
        var results=F("SupplyNetwork","Simulate").Invoke(null,[flows,runs,1d,new Dictionary<string,long>()]);
        var balances=(System.Collections.IList)results.GetType().GetField("Item1").GetValue(results);
        var qty=T("Balance").GetProperty("Future",BindingFlags.NonPublic|BindingFlags.Instance);
        var row=balances.Cast<object>().Single(x=>(string)T("Balance").GetProperty("Id").GetValue(x)=="B");
        Expect((double)qty.GetValue(row)==10,"binary supply redistribution");
        Say($"PASS | Published 9.6 UI DLL. Profile recovery, supply redistribution, {checks} power and station comparisons.");
    }
    void PlayerDiscovery(string app){
        try{
            // Windows keeps loaded DLLs locked until exit. Only the synthetic world
            // should live in the scratch folder that we delete before returning.
            Assembly.LoadFrom(Path.Combine(app,"ICSharpCode.SharpZipLib.dll"));
            var lib=Assembly.LoadFrom(Path.Combine(app,"PalCalc.SaveReader.dll"));var ty=lib.GetType("PalCalc.SaveReader.StandardSaveGame",true);
            var folder=Path.GetFullPath("synthetic-world");string people=Path.Combine(folder,"Players");
            Directory.CreateDirectory(people);
            string file=Path.Combine(people,"00000000000000000000000000000001.sav");
            // Only the GVAS header is used here. No Palworld data is present.
            File.WriteAllBytes(file,[]);
            using var game=(IDisposable)Activator.CreateInstance(ty,[folder]);
            int Count(object o)=>((System.Collections.ICollection)ty.GetProperty("Players").GetValue(o)).Count;
            var initial=Count(game);
            using(var writer=new BinaryWriter(File.OpenWrite(file))){
                writer.Write(0x53415647);writer.Write(3);writer.Write(0);writer.Write(0);writer.Write(new byte[10]);writer.Write(0);writer.Write(3);
            }
            int after=Count(game);using var again=(IDisposable)Activator.CreateInstance(ty,[folder]);
            Expect(initial==0&&after==1&&Count(again)==1,"player recovery");
            ty.GetMethod("InvalidatePlayerDiscovery").Invoke(game,null);Expect(Count(game)==1,"manual discovery");
            Say($"PASS | Shipped save reader. Files recognized during incomplete copy {initial}; same name, completed GVAS header {after}; re-open {Count(again)}.");
        }catch(Exception ex){throw new Exception("Player discovery failed.",ex);}
    }
    void CatalogAudit(){
        var f=File.ReadAllBytes("Fieldbook.meadow");int rejected=0;
        foreach(int len in new[]{0,10,512,f.Length/2,f.Length-4}){
            try{FieldData.Load(f[..len]);}catch(InvalidDataException){rejected++;}
        }
        Expect(rejected==5,"truncated pack");Say($"PASS | {rejected}/5 truncated archives rejected.");
        using var items=JsonDocument.Parse(File.ReadAllBytes("items.json"));
        using var sp=JsonDocument.Parse(File.ReadAllBytes("sp.json"));
        using var recipes=JsonDocument.Parse(File.ReadAllBytes("rec.json"));
        var edition=items.RootElement.GetProperty("extractedAt").GetString();
        var fresh=FieldData.Load(f);
        byte[] patch=ReferencePatch(fresh,edition,items.RootElement,sp.RootElement,recipes.RootElement);
        var merged=FieldData.Merge(f,patch);var d=FieldData.Load(merged);
        var changes=atlas.Recipes.Zip(d.Recipes).Where(row=>row.First.Qty!=row.Second.Qty||row.First.Work!=row.Second.Work||
            !row.First.Cost.OrderBy(x=>x.Key).SequenceEqual(row.Second.Cost.OrderBy(x=>x.Key))).ToArray();
        Expect(changes.Length==0,"canonical material IDs");
        Say($"PASS | Deliberate replay at same reference date (bypasses date guard), recipes changed {changes.Length} of {atlas.Recipes.Length}, e.g. "+string.Join(",",changes.Take(5).Select(c=>c.First.Id)));
        Expect(changes.All(c=>c.First.Qty==c.Second.Qty&&c.First.Work==c.Second.Work&&c.First.Cost.Count==c.Second.Cost.Count&&c.First.Cost.All(x=>c.Second.Cost.Any(y=>FieldData.CI.Equals(x.Key,y.Key)&&x.Value==y.Value))),"recipe divergence");
        Say("PASS | Replay preserves canonical material IDs.");
        using var token=new CancellationTokenSource();token.Cancel();
        bool cancelled=false;
        try{Install(patch,token.Token);}catch(OperationCanceledException){cancelled=true;}
        Expect(cancelled&&!File.Exists(FieldData.Installed),"cancelled install");
        Install(patch,default);Expect(File.ReadAllBytes(FieldData.Rollback).SequenceEqual(f),"rollback copy");
        Install(FieldData.SmallFile(FieldData.Rollback),default,true);
        Expect(File.ReadAllBytes(FieldData.Installed).SequenceEqual(f),"restore");
        Say("PASS | Reference patch merge and validation, cancelled install, backup and byte-exact rollback.");
        // Confirm that an update from a different roster is safe to use before the UI renders slots 0..3.
        var season=FieldData.Load(f);
        var sample=JsonSerializer.Deserialize<FieldCard>(JsonSerializer.Serialize(season.Pals.First(p=>p.Name=="Majex")));
        sample.Id="SyntheticWorker";sample.Name="Synthetic Worker";season.Pals=[..season.Pals,sample];
        byte[] plus=ReferencePatch(season,edition,items.RootElement,sp.RootElement,recipes.RootElement);
        bool declined=false;
        try{Install(plus,default);}catch(InvalidDataException e) when(e.Message.Contains("Unknown species")){declined=true;}
        Expect(declined&&File.ReadAllBytes(FieldData.Installed).SequenceEqual(f)&&File.ReadAllBytes(FieldData.Rollback).SequenceEqual(f),"mismatched catalog");
        Say("PASS | Unknown worker rejected before activation. Active and rollback packs unchanged.");
        int tested=0,cycles=0; var random=new Random(95);
        foreach(var kv in atlas.Methods) for(int pick=0;pick<kv.Value.Length;pick++){
            var rule=kv.Value[pick];
            foreach(int mode in new[]{0,1,2}){
            var supply=mode==0?new Dictionary<string,long>(FieldData.CI):rule.Cost.Keys.Append(kv.Key).Distinct(FieldData.CI).ToDictionary(k=>k,k=>(long)random.Next(0,21),FieldData.CI);
            long need=mode==2?Math.Max(0,13-supply[kv.Key]):13;
            var order=OrderSheet.Plan(atlas,kv.Key,13,supply,new(){{kv.Key,pick}},mode==2);
            Expect(order.Steps[0].Made==((need+rule.Qty-1)/rule.Qty)*rule.Qty,"craft amount");
            var ledger=new Dictionary<string,long>(order.Missing,FieldData.CI);
            foreach(var (key,amount) in order.Spent){
                Expect(amount<=supply.GetValueOrDefault(key),"overdraw");
                ledger[key]=ledger.GetValueOrDefault(key)+amount;
            }
            foreach(var x in order.Steps.Where(x=>x.Made>0)){
                ledger[x.Item]=ledger.GetValueOrDefault(x.Item)+x.Made;
                foreach(var mat in x.Method.Cost)ledger[mat.Key]=ledger.GetValueOrDefault(mat.Key)-mat.Value*x.Batches;
            }
            ledger[kv.Key]=ledger.GetValueOrDefault(kv.Key)-13;
            Expect(ledger.All(x=>x.Value==order.Extra.GetValueOrDefault(x.Key)),"material ledger");
            if(order.Steps.Any(x=>x.Cycle))cycles++;tested++;
            }
        }
        Say($"PASS | {tested} orders across {tested/3} recipe variants, with empty, ingredient and product stock checked for batch rounding and conservation of materials; {cycles} had cycle cutoffs.");
        int errors=atlas.Points.Count(pt=>Spot.ParseCoords(pt.Coords) is not {} xy || !pt.Matches("",xy));
        Expect(errors==0,"signed coordinates");
        Say($"PASS | {atlas.Points.Length} signed map coordinate round trips, {errors} mismatches.");
        foreach(var p in new[]{"Beegarde","Sootseer","Jellroy","Jelliette","Wixen Noct","Alpha Sekhmet","Eidrolon","Dualith Noct","Prunelia","Dandilord","Lullu"}) {
            var card=atlas.Pals.Single(x=>x.Name==p.Replace("Alpha ","")); Say($"CAP | {p} = "+card.Facts["Food capacity"]);
        }
    }
    void Routes(){
        var a=new Spot{Id="A",X=0,Y=0,Z=0};
        var b=new Spot{Id="B",X=3000,Y=4000,Z=0,Tokens=3};
        var excluded=new Spot{Id="E",World="worldtree",Tokens=7};
        var round=Itinerary.Build(a,[b,b,excluded],4,2,10,12,1,1,true,0,[],a,default);
        Expect(round.Short&&round.Yield==3&&round.Trips.Count==2&&round.Meters==100&&round.Time==22,"world/duplicate/return");
        var express=Itinerary.Build(a,[b],1,2,10,12,1,1,false,0,[a,b],null,default);
        Expect(!express.Short&&express.Time==13&&express.Trips[0].Via==a&&express.Trips[0].Landing==b,"fast travel");
        var flight=new Flight(Vertical:5,Endurance:4,Rest:10,Day:60,Night:40,Schedule:new(){{"B",2}});
        var timed=Itinerary.Build(a,[b],1,2,10,12,1,1,false,0,[],null,default,flight);
        Expect(timed.Time==72&&timed.Trips[0].Wait==45&&timed.Trips[0].Recharge==10,"night scheduling and rest");
        var c=new Spot{Id="C",Z=6000};
        Expect(flight.Fly(a,c,10)==(60d,32d,20d),"vertical speed");
        var rng=new Random(922);
        for(int i=0;i<200;i++){
            int quantity=rng.Next(1,20),limit=rng.Next(1,9);
            var points=Enumerable.Range(1,8).Select(n=>new Spot{Id="X"+n,X=rng.Next(-10000,10000),Y=rng.Next(-10000,10000),Tokens=rng.Next(1,5)}).ToArray();
            var route=Itinerary.Build(a,points,quantity,limit,10,2,3,1,true,i%3,[],a,default);
            var legs=route.Trips;var stops=legs.Where(x=>x.Yield>0).ToArray();
            Expect(stops.Length<=limit&&stops.DistinctBy(x=>x.To.Id).Count()==stops.Length&&route.Short==(route.Yield<quantity),"stop limits");
            Expect(stops.Sum(x=>x.To.Tokens)==route.Yield&&legs.First().From==a&&legs.Last().To==a&&legs.Zip(legs.Skip(1)).All(x=>x.First.To==x.Second.From),"route continuity");
            double meters=legs.Sum(x=>Math.Sqrt(Math.Pow(x.To.X-x.From.X,2)+Math.Pow(x.To.Y-x.From.Y,2)))/100;
            Expect(Math.Abs(meters-route.Meters)<1e-8&&Math.Abs(meters/10+stops.Length*2-route.Time)<1e-8,"distance and time");
        }
        Say("PASS | 200 seeded round trips plus fixed tests for world isolation, duplicate pins, fast travel, elevation, rest and time windows.");
    }
    void Sweep(){
        int count=0,different=0;double biggest=0;string example="";
        using var res=new StreamWriter(Path.Combine(dest,"partner-sweep.csv"));
        res.WriteLine("Job,Stars,Timed,Original winner,Score,Substituted winner,Score with reference values,Max score deviation percent");
        foreach(int n in new[]{1,2,3})foreach(bool timer in new[]{true,false}){
            var w=new WorkSettings{Stars=n,Snacks=true,Spores=true,HasYield=true,TimedBuffs=timer};
            var pool=AvailablePartners(w);pool.Remove("Woolipop"); var e=Engine(w);
            for(int j=0;j<12;j++){
                double max=0; var old=Workers(j,w,e,pool,true); var correct=new List<JobPick>();
                foreach(var v in old){
                    var a=v.Input;
                    var x=a with{Yield=a.Yield>0?new[]{18,22,26,30,35}[n]:0,Calm=a.Calm>0?new double[]{10,11.5,13,14,15}[n]:0,Diet=a.Diet>0?new[]{15,17,19,21,25}[n]:0};
                    var est=e.Predict(x,WorkEngine.Sum(e.Best(x,v.Card.Id)));
                    correct.Add(v with{Input=x,E=est});
                    double delta=Math.Abs(v.E.Output/est.Output-1);
                    max=Math.Max(max,delta); if(delta>biggest){biggest=delta; example=$"{v.Label} {jobLabels[j]} {n} stars, timed={timer}, {v.E.Output:F2} vs {est.Output:F2}";}
                }
                var ranks=WorkEngine.Sort(correct,true,false);
                res.WriteLine($"{jobLabels[j]},{n},{timer},{old[0].Label},{old[0].E.Output:F7},{ranks[0].Label},{ranks[0].E.Output:F7},{100*max:F5}");
                if(old[0].Key!=ranks[0].Key){
                    foreach(var row in new[]{old[0],ranks[0]}) Say($"SCORE | {row.Label} {old.Single(x=>x.Key==row.Key).E.Output:F7} -> {ranks.Single(x=>x.Key==row.Key).E.Output:F7}");
                    Say($"CHANGE | {jobLabels[j]}, {n} stars, timed={timer}: {old[0].Label} -> {ranks[0].Label}");different++;}
                count++;
            }
        }
        Expect(count==72&&different==0&&biggest<1e-10,"reference sweep");
        Say($"PASS | All {count} intermediate partner scenarios matched the reference values, including first place. Max deviation {biggest:P3}.");
        using var paper=JsonDocument.Parse(File.ReadAllBytes(Path.Combine(AppContext.BaseDirectory,"WorkerReference.json")));
        var checkedLevels=0;
        for(int j=0;j<12;j++){
            var row=paper.RootElement[j];
            for(int step=1;step<=10;step++)Expect(WorkEngine.Power(j,step)==row.GetProperty("Power")[step-1].GetInt32(),"reference power");
            foreach(var pair in row.GetProperty("Levels").EnumerateObject()){
                var worker=new PalInstance{Pal=PassiveCatalog.Species[pair.Name],Rank=5,PassiveSkills=[]};
                int natural=pair.Value[0].GetInt32(),total=pair.Value[1].GetInt32();
                Expect(Base(atlas.Species[pair.Name],j)==natural&&WorkLevels.Read(worker,false)[j]==natural,"base "+pair.Name);
                Expect(WorkLevels.Read(worker,true)[j]==total,"four stars "+pair.Name);
                Expect(TrainingMath.Books(worker.Pal,null,j,4,10,[])==10-total,"upgrade "+pair.Name);
                worker.WorkBonuses=new(){{(WorkType)j,1}};
                Expect(WorkLevels.Read(worker,true)[j]==Math.Min(10,total+1),"book correction");
                checkedLevels++;
            }
        }
        Expect(checkedLevels==760,"reference scope");
        Say($"PASS | 120 powers, {checkedLevels} base levels, four-star levels, book requirements and additive upgrades.");
        var cancel=new CancellationToken(true);bool crewAborted=false,battleAborted=false;
        try{new WorkSession(this,cancel).MakeCrew(new WorkSettings(),new int[12],out _);}catch(OperationCanceledException){crewAborted=true;}
        try{PrepareCombat("Ice",0,0,0,true,false,80,0,.8,2)(cancel);}catch(OperationCanceledException){battleAborted=true;}
        Expect(crewAborted&&battleAborted,"cancelled calculations");
        Say("PASS | Cancelled crew and combat jobs ignored.");
    }
}
