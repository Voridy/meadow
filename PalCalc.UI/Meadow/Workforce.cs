using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Globalization;
using System.IO;
using System.Text.Json;
using PalCalc.Model;
using static Meadow.UI;
namespace Meadow;
internal partial class Planner {

    static readonly string[] jobs=["Kindling","Watering","Planting","Generate Electricity","Handiwork","Gathering","Lumbering","Mining","Medicine Production","Cooling","Transporting","Farming"];
    static readonly string[] jobLabels=["Kindling","Watering","Planting","Generating Electricity","Handiwork","Gathering","Lumbering","Mining","Medicine Production","Cooling","Transporting","Ranching"];
    static int Base(FieldCard p,int job)=>p.Jobs.GetValueOrDefault(jobs[job]);
    internal static string RanchDrop(string name)=>name switch{
        "Golden Chikipi"=>"Golden Eggs","Chikipi"=>"Eggs","Beegarde"=>"Honey","Mozzarina"=>"Milk",
        "Woolipop"=>"Cotton Candy","Woolipop Terra"=>"Caramel Cotton Candy","Kelpsea"=>"Pal Fluids",
        "Cawgnito" or "Sootseer"=>"Bones","Rooby" or "Flambelle" or "Kelpsea Ignis"=>"Flame Organs",
        "Sparkit"=>"Electric Organs","Mau Cryst" or "Foxcicle"=>"Ice Organs","Sibelyx" or "Sibelyx Primo"=>"High Quality Cloth",
        "Dumud" or "Dumud Gild"=>"High Quality Pal Oil","Caprity"=>"Red Berries","Mau"=>"Gold Coins",
        "Vixy"=>"Spheres and mixed loot","Surfent"=>"Leather","Shroomer"=>"Mushrooms","Vaelet"=>"Seeds",
        "Depresso" or "Caprity Noct"=>"Venom Glands","Cremis" or "Lamball" or "Melpaca"=>"Wool",_=>"Other"};
    internal static string WorkId(PalInstance p)=>KeyOf(p);
    static int Stat(FieldCard c,string key,int fallback=0)=>int.TryParse((c.Facts.GetValueOrDefault(key)??"").Split(' ')[0],out int n)?n:fallback;
    string[] supportSeats=[];
    int helperTrials;
    WorkEngine Engine(WorkSettings s)=>new(s,Meal.Read(atlas.Goods.GetValueOrDefault(s.Food)));
    Dictionary<string,int> AvailablePartners(WorkSettings s)=>new WorkSession(this).AvailablePartners(s);
    List<JobPick> Workers(int j,WorkSettings s,WorkEngine engine,Dictionary<string,int> allies,bool with,JobPick only=null,bool crewMode=false)=>
        new WorkSession(this).Workers(j,s,engine,allies,with,only,crewMode);
    List<JobPick> MakeCrew(WorkSettings cfg,int[] demand,out string[] extra){
        var session=new WorkSession(this);
        var picks=session.MakeCrew(cfg,demand,out extra);
        helperTrials=session.helperTrials;
        return picks;
    }

    // Shortest augmenting paths for a rectangular linear assignment. Every physical
    // Pal has a single column, even when it can perform several requested roles.
    static List<JobPick> Assign(Dictionary<int,List<JobPick>> byJob,int[] demand,bool ideal,bool max){
        var todo=Enumerable.Range(0,12).SelectMany(j=>Enumerable.Repeat(j,demand[j])).ToArray();
        if(ideal)return todo.Where(j=>byJob[j].Count>0&&byJob[j][0].Eligible).Select(j=>byJob[j][0]).ToList();
        int n=todo.Length;if(n==0)return new();
        var keys=byJob.Values.SelectMany(l=>l).Select(r=>r.Key).Distinct().ToArray();
        int m=keys.Length+n;
        var options=byJob.ToDictionary(e=>e.Key,e=>e.Value.DistinctBy(r=>r.Key).ToDictionary(r=>r.Key));
        var utility=new Dictionary<int,double[]>();
        foreach(var (job,list) in byJob){
            var weights=utility[job]=new double[m+1];
            double highest=list.Count==0?1:Math.Max(1,list.Max(r=>r.E.Output));
            var place=list.Select((r,i)=>(r.Key,i)).DistinctBy(pair=>pair.Key).ToDictionary(pair=>pair.Key,pair=>pair.i);
            for(int k=0;k<keys.Length;k++)if(options[job].TryGetValue(keys[k],out var row)&&row.Eligible){
                double quality=WorkEngine.Utility(row,max,highest);
                weights[k+1]=1000+quality+1e-7*(1-place[row.Key]/(double)list.Count);
            }
        }
        int[] p=new int[m+1],from=new int[m+1];
        var u=new double[n+1];var v=new double[m+1];
        for(int i=1;i<=n;i++){
            p[0]=i;int j0=0;var used=new bool[m+1];var best=Enumerable.Repeat(double.PositiveInfinity,m+1).ToArray();
            do{
                used[j0]=true;int i0=p[j0],next=0;double step=double.PositiveInfinity;
                var weight=utility[todo[i0-1]];
                for(int j=1;j<=m;j++)if(!used[j]){
                    double delta=-weight[j]-u[i0]-v[j];
                    if(delta<best[j]){best[j]=delta;from[j]=j0;}
                    if(best[j]<step){step=best[j];next=j;}
                }
                for(int j=0;j<=m;j++)if(used[j]){u[p[j]]+=step;v[j]-=step;}else best[j]-=step;
                j0=next;
            }while(p[j0]!=0);
            do{int last=from[j0];p[j0]=p[last];j0=last;}while(j0!=0);
        }
        var result=new List<JobPick>();
        for(int j=1;j<=keys.Length;j++)if(p[j]>0&&options[todo[p[j]-1]].TryGetValue(keys[j-1],out var row)&&row.Eligible)result.Add(row);
        return result.OrderBy(r=>r.Job).ToList();
    }
    // Capture the selected roster and training points once. The numerical search must
    // never enumerate WPF models or write to the active planner from a worker thread.
    sealed class WorkSession {
        readonly FieldData atlas;
        readonly MatchRow[] roster;
        readonly Dictionary<PalInstance,int> points=new(ReferenceEqualityComparer.Instance);
        readonly System.Threading.CancellationToken cancel;
        internal WorkSession(Planner source,System.Threading.CancellationToken cancel=default){
            this.cancel=cancel;atlas=source.atlas;roster=source.roster.ToArray();
            foreach(var row in roster)if(row.Pal!=null)points[row.Pal]=source.Meta(row.Pal)?.Points??0;
        }
        internal WorkEngine Engine(WorkSettings s)=>new(s,Meal.Read(atlas.Goods.GetValueOrDefault(s.Food)));
        // Finder intentionally includes away Pals. Both owned planning modes need a deployable roster.
        IEnumerable<MatchRow> AvailableWorkers()=>roster.Where(r=>r.Pal!=null&&!r.Pal.IsOnExpedition&&KeyOf(r.Pal)!=""&&atlas.Species.ContainsKey(Species(r.Pal)));
        internal Dictionary<string,int> AvailablePartners(WorkSettings s){
            if(s.Scope==0)return atlas.Pals.GroupBy(c=>c.Name).ToDictionary(g=>g.Key,g=>s.Maximize?s.Stars:0);
            return AvailableWorkers()
                .GroupBy(r=>atlas.Species[Species(r.Pal)].Name).ToDictionary(g=>g.Key,g=>Math.Max(g.Max(r=>Stars(r.Pal)),s.Maximize&&s.Projected?s.Stars:0));
        }
        internal List<JobPick> Workers(int j,WorkSettings s,WorkEngine engine,Dictionary<string,int> allies,bool with,JobPick only=null,bool crewMode=false){
            var candidates=new List<JobPick>();
            void Add(FieldCard c,MatchRow row,bool alphaModel=false){
                cancel.ThrowIfCancellationRequested();
                var pal=row?.Pal;
                if(pal?.IsOnExpedition==true)return;
                bool alpha=pal!=null?pal.IsAlpha==true:alphaModel;
                int raw=Base(c,j);if(raw==0)return;
                if(j==11&&!string.IsNullOrEmpty(s.RanchProduct)&&RanchDrop(c.Name)!=s.RanchProduct)return;
                int stars=Math.Clamp(Math.Max(Stars(pal),s.Maximize&&s.Projected?s.Stars:0),0,4);
                int souls=Math.Max(pal?.SoulRanks?.ElementAtOrDefault(3)??0,s.Maximize&&s.Projected?s.Souls:0);
                int trust=Math.Max(TrainingMath.Rank(pal==null?0:points.GetValueOrDefault(pal)),s.Maximize&&s.Projected?s.Trust:0);
                int current=raw;
                if(PassiveCatalog.Species.TryGetValue(c.Id,out var species)){
                    var projected=new PalInstance{Pal=species,Rank=stars+1,WorkBonuses=pal?.WorkBonuses,PassiveSkills=[]};
                    current=Math.Max(raw,WorkLevels.Read(projected,true)[j]);
                }
                int additional=s.Maximize&&s.Projected?s.Books:0;
                var helpers=new List<string>();var effects=new List<string>();int extra=0;double boost=0,diet=0,calm=0;
                bool Use(string name,string effect){
                    if(!with||!allies.TryGetValue(name,out int lvl)||name==c.Name&&name==WorkEngine.Auras[j])return false;
                    if(name!=c.Name)helpers.Add(name);
                    effects.Add($"{name}  ·  {lvl} ★   /   {effect}");return true;
                }
                int RankOf(string name)=>Math.Clamp(allies.GetValueOrDefault(name),0,4);
                var existing=Skills(pal);
                int savedExtra=j==11&&!s.Projected?WorkEngine.Sum(existing).Ranch:0;
                if(s.Aura&&current+additional+savedExtra<10&&Use(WorkEngine.Auras[j],"+1 "+jobLabels[j]))extra++;
                if(j==1&&c.Name is "Jellroy" or "Jelliette"){
                    string other=c.Name=="Jellroy"?"Jelliette":"Jellroy";int rate=WorkEngine.Pairing[stars];
                    if(Use(other,$"+{rate}% watering from this worker’s {stars} ★ skill"))boost=rate;
                }
                if(c.Name=="Anubis"&&j!=10){
                    double pct=WorkEngine.AnubisSpeed[RankOf("Sekhmet")];if(Use("Sekhmet",$"+{pct:g}% work speed"))boost=pct;
                }
                // A single-role comparison prices the first grower or yield specialist.
                // A crew counts the strongest deployed copy once, wherever it works.
                double Crop(string name,double[] rates,bool supplied,string effect){
                    if(!with||j is not (2 or 5))return 0;
                    int self=c.Name==name?stars:-1;
                    int partner=crewMode||supplied?allies.GetValueOrDefault(name,-1):-1;
                    int rank=Math.Max(self,partner);
                    if(rank<0)return 0;
                    double amount=rates[Math.Clamp(rank,0,4)];
                    if(partner>self)helpers.Add(name);
                    effects.Add($"{name}  ·  {rank} ★   /   +{amount:g}% {effect} once per base");
                    return amount;
                }
                double yieldBonus=s.Harvest?Crop("Prunelia",WorkEngine.YieldByStars,s.HasYield,"crop yield"):0;
                double growth=s.Growth?Crop("Lullu",WorkEngine.GrowthByStars,s.HasGrowth,"growth speed"):0;
                if(s.Spores&&c.Name!="Shroomer Noct"){
                    double pct=WorkEngine.ShroomerCalm[RankOf("Shroomer Noct")];if(Use("Shroomer Noct",$"−{pct:g}% SAN loss"))calm=pct;
                }
                // Self skills work on a solo seat. The base-bonus switch controls
                // other Pals, including Sekhmet's separate boost to Anubis.
                int own=WorkEngine.StationSkill(j,c.Id,alpha,stars,s);
                if(own>0){
                    boost=own;
                    effects.Add($"{c.Partner}   /   {stars} ★   ·   +{own}% own efficiency");
                }
                var input=new WorkerInput(j,Math.Min(10,current+additional),stars,souls,trust,Stat(c,"Hunger",5),Stat(c,"Food capacity",300),
                    Stat(c,j==10?"Transport":"Run"),c.Facts.GetValueOrDefault("Nocturnal")=="Yes",extra,boost,calm,diet,Stat(c,"Run"),yieldBonus,growth,
                    j==10&&alpha&&c.Name=="Eidrolon"?s.AlphaReach:0);
                var build=engine.Best(input,c.Id);
                var applied=WorkEngine.Sum(s.Projected?build:existing);
                var estimate=engine.Predict(input,applied);
                if(s.Snacks&&with){
                    // A longer interval can lower meal buff uptime. Score both helpers with the
                    // actual meal and route. The crew allocator separately tests unfilled seats.
                    string chosen=null;
                    foreach(var name in new[]{"Woolipop","Woolipop Terra"}){
                        if(!allies.ContainsKey(name))continue;
                        var table=name=="Woolipop"?WorkEngine.WoolipopDiet:WorkEngine.TerraDiet;
                        var test=input with{Diet=table[RankOf(name)]};
                        var options=engine.Best(test,c.Id);
                        var traits=WorkEngine.Sum(s.Projected?options:existing);
                        var score=engine.Predict(test,traits);
                        if(chosen!=null&&(score.Output<estimate.Output||score.Output==estimate.Output&&test.Diet<=input.Diet))continue;
                        chosen=name;input=test;build=options;applied=traits;estimate=score;
                    }
                    if(chosen!=null)Use(chosen,$"−{input.Diet:g}% hunger loss");
                }
                int books=Math.Min(additional,Math.Max(0,10-current-extra-(j==11?applied.Ranch:0)));
                candidates.Add(new(j,c,pal,row?.Where??"Species model",raw,input,existing,build,estimate,helpers.Distinct().ToArray(),effects.ToArray(),books,alpha,own,!s.RequiresSix(j)||estimate.Level>=6));
            }
            if(only!=null)Add(only.Card,only.Pal==null?null:roster.First(r=>ReferenceEquals(r.Pal,only.Pal)),only.Alpha);
            else if(s.Scope==0){
                foreach(var c in atlas.Pals){
                    Add(c,null);
                    // Separate species projections only where the Alpha changes the skill.
                    if(c.Id=="Sekhmet"&&j is 4 or 7||c.Name=="Eidrolon"&&j==10&&s.AlphaReach>0)Add(c,null,true);
                }
            }
            else foreach(var r in AvailableWorkers())Add(atlas.Species[Species(r.Pal)],r);
            return WorkEngine.Sort(candidates,s.Maximize,s.Compact&&s.Coverage(j));
        }

        internal int helperTrials;
        internal List<JobPick> MakeCrew(WorkSettings cfg,int[] demand,out string[] extra){
            cancel.ThrowIfCancellationRequested();
            helperTrials=0;var evaluator=Engine(cfg);var all=AvailablePartners(cfg);
            var active=Enumerable.Range(0,12).Where(i=>demand[i]>0).ToArray();
            Dictionary<int,List<JobPick>> Options(Dictionary<string,int> pool)=>active.ToDictionary(j=>j,j=>Workers(j,cfg,evaluator,pool,cfg.Bonuses,crewMode:true));
            var options=Options(all);
            var group=Assign(options,demand,cfg.Scope==0,cfg.Maximize);
            if(!cfg.Bonuses||group.Count==0){extra=[];return group;}
            Dictionary<string,int> Present(List<JobPick> members)=>members.GroupBy(r=>r.Card.Name).ToDictionary(g=>g.Key,g=>g.Max(r=>r.Input.Stars));
            var max=options.ToDictionary(k=>k.Key,k=>Math.Max(1,k.Value.Select(r=>r.E.Output).DefaultIfEmpty().Max()));
            var index=options.ToDictionary(k=>k.Key,k=>k.Value.DistinctBy(x=>x.Key).ToDictionary(x=>x.Key));
            double Value(List<JobPick> x)=>x.Where(r=>r.Eligible).Sum(r=>1000+WorkEngine.Utility(r,cfg.Maximize,max[r.Job]));
            // For a fixed assignment, cache each worker's contribution under the relevant
            // subset. A support seat can benefit several roles with a single deployment.
            Dictionary<string,int> Partners(List<JobPick> batch){
                var actual=Present(batch);
                int seats=Math.Max(0,cfg.Limit-batch.Count);
                if(seats==0)return actual;
                var diets=cfg.Snacks?new[]{"Woolipop","Woolipop Terra"}.Where(all.ContainsKey).ToArray():Array.Empty<string>();
                var requested=batch.Select(r=>index[r.Job][r.Key].Helpers.Concat(diets).Where(n=>!actual.ContainsKey(n)).Distinct().ToArray()).ToArray();
                var names=requested.SelectMany(x=>x).Distinct().Order(StringComparer.Ordinal).ToArray();
                if(names.Length==0)return actual;
                if(names.Length>22)throw new InvalidOperationException("Helper pool too large.");
                int bits=1<<names.Length;
                var scores=new double[bits];
                var contributions=new Dictionary<int,Dictionary<int,double>>();
                for(int i=0;i<batch.Count;i++){
                    var row=batch[i];
                    int mask=requested[i].Aggregate(0,(v,k)=>v|(1<<Array.IndexOf(names,k)));
                    if(mask==0)continue;
                    if(!contributions.TryGetValue(mask,out var table))contributions[mask]=table=new();
                    for(int pick=mask;;pick=(pick-1)&mask){
                        var shown=new Dictionary<string,int>(actual);
                        foreach(var k in requested[i])if((pick&(1<<Array.IndexOf(names,k)))!=0)shown[k]=all[k];
                        var r=Workers(row.Job,cfg,evaluator,shown,true,row,true).Single();
                        table[pick]=table.GetValueOrDefault(pick)+(r.Eligible?1000:0)+WorkEngine.Utility(r,cfg.Maximize,max[r.Job]);
                        if(pick==0)break;
                    }
                }
                int best=0;
                for(int i=0;i<bits;i++){
                    if((i&1023)==0)cancel.ThrowIfCancellationRequested();
                    if(System.Numerics.BitOperations.PopCount((uint)i)>seats)continue;
                    helperTrials++;
                    foreach(var term in contributions)scores[i]+=term.Value[i&term.Key];
                    if(scores[i]>scores[best]+1e-10||Math.Abs(scores[i]-scores[best])<=1e-10&&System.Numerics.BitOperations.PopCount((uint)i)<System.Numerics.BitOperations.PopCount((uint)best))best=i;
                }
                for(int j=0;j<names.Length;j++)if((best&(1<<j))!=0)actual[names[j]]=all[names[j]];
                return actual;
            }
            List<JobPick> Rescore(List<JobPick> batch){
                var pool=Partners(batch);
                return batch.Select(r=>Workers(r.Job,cfg,evaluator,pool,true,r,true).Single()).ToList();
            }
            // Scoring a roster against itself avoids circular bonuses where two
            // alternative assignments for the same seat both relied on each other.
            var final=Rescore(group);
            void Consider(List<JobPick> trial){
                var adjusted=Rescore(trial);
                int Support(List<JobPick> staff)=>staff.SelectMany(r=>r.Helpers).Except(staff.Select(r=>r.Card.Name)).Count();
                double gain=Value(adjusted)-Value(final);
                if(gain>1e-8||Math.Abs(gain)<=1e-8&&Support(adjusted)<Support(final))final=adjusted;
            }
            var initial=Partners(group);
            if(group.Any(r=>r.Helpers.Any(n=>!initial.ContainsKey(n)))||cfg.Snacks||cfg.Spores){
                Consider(Assign(Options(new()),demand,cfg.Scope==0,cfg.Maximize));
                Consider(Assign(Options(initial),demand,cfg.Scope==0,cfg.Maximize));
            }
            // Keeping one of each jelly on an already full watering team can
            // benefit the entire team without taking an idle support slot.
            if(demand[1]>=2){
                var trial=group.ToList();
                foreach(string name in new[]{"Jellroy","Jelliette"}){
                    if(trial.Any(r=>r.Card.Name==name))continue;
                    var option=options[1].FirstOrDefault(r=>r.Card.Name==name&&trial.All(q=>q.Key!=r.Key));
                    var replace=trial.LastOrDefault(r=>r.Job==1&&(r.Card.Name is not ("Jellroy" or "Jelliette")||trial.Count(t=>t.Card.Name==r.Card.Name)>1));
                    if(option!=null&&replace!=null)trial[trial.LastIndexOf(replace)]=option;
                }
                Consider(trial);
            }
            // A helper can do useful work in a requested seat. Try substitutions
            // even with no idle slots, then recompute every dependent worker.
            void StaffHelpers(){
                var names=new List<string>();
                if(demand[2]+demand[5]>0){
                    if(cfg.Harvest)names.Add("Prunelia");
                    if(cfg.Growth)names.Add("Lullu");
                }
                if(cfg.Spores)names.Add("Shroomer Noct");
                if(cfg.Snacks)names.AddRange(["Woolipop Terra","Woolipop"]);
                foreach(var name in names){
                    if(!all.ContainsKey(name))continue;
                    var start=final.ToList();
                    foreach(int j in active){
                        var option=options[j].FirstOrDefault(r=>r.Eligible&&r.Card.Name==name&&(cfg.Scope==0||start.All(t=>t.Key!=r.Key)));
                        if(option==null)continue;
                        foreach(int i in Enumerable.Range(0,start.Count).Where(i=>start[i].Job==j).Reverse().DistinctBy(i=>start[i].Card.Name)){
                            var trial=start.ToList();trial[i]=option;Consider(trial);
                        }
                    }
                }
            }
            StaffHelpers();
            // Alternate support selection and constrained assignment. Accept strict gains only.
            for(int round=0;round<3;round++){
                var pool=Partners(final);double before=Value(final);
                Consider(Assign(Options(pool),demand,cfg.Scope==0,cfg.Maximize));
                StaffHelpers();
                if(Value(final)<=before+1e-8)break;
            }
            // Losing a helper can put a worker below a facility minimum. Recheck
            // the remaining staff so each helper still has an actual seat.
            while(final.RemoveAll(r=>!r.Eligible)>0)final=Rescore(final);
            extra=final.SelectMany(r=>r.Helpers).Except(final.Select(r=>r.Card.Name)).Distinct().ToArray();
            return final;
        }
    }
}
