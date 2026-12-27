using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Globalization;
using System.IO;
using System.Text.Json;
using PalCalc.Model;
using static Meadow.TextKey;
namespace Meadow;

// Keep catalog name matching independent of the WPF view layer.
internal static class TextKey {
    public static string Fold(string s)=>(s??"").ToLowerInvariant().Replace("’","'").Replace(" ","").Replace("-","").Replace("#","");
}

// Forecasts compare relative output at a common station. Travel and recovery
// are editable observations, separate from the game's suitability tables.
internal sealed class WorkSettings {
    [System.Text.Json.Serialization.JsonExtensionData]
    public Dictionary<string,JsonElement> ExtraFields{get;set;}
    public bool Maximize{get;set;}=true;
    public bool Bonuses{get;set;}=true;
    public int Scope{get;set;}
    public string Food{get;set;}="Hamburger_2";
    public int Stars{get;set;}=4;
    public int Books{get;set;}=10;
    public int Souls{get;set;}=20;
    public int Trust{get;set;}=10;
    public double TrustPerLevel{get;set;}
    public double SoulMax{get;set;}=60;
    public double Night{get;set;}=25;
    public double Seconds{get;set;}=12;
    public double Hunger{get;set;}=75;
    public double San{get;set;}=80;
    public double Bath{get;set;}=20;
    public double Station{get;set;}
    public bool Structures{get;set;}
    public double SanRelief{get;set;}
    public bool TimedBuffs{get;set;}=true;
    public int DrainMode{get;set;}
    public double PercentMinute{get;set;}=3;
    public double PointsMinute{get;set;}=10;
    public double GrowthShare{get;set;}=50;
    public bool Growth{get;set;}=true;
    public bool HasYield{get;set;}
    public bool HasGrowth{get;set;}
    public string RanchProduct{get;set;}="";
    public double EmptyMeters{get;set;}=15;
    public double LoadedMeters{get;set;}=15;
    public double AlphaReach{get;set;}
    public double Handling{get;set;}=2;
    public double Stack{get;set;}=500;
    public bool HaulUptime{get;set;}
    public bool Compact{get;set;}=true;
    public bool ClinicRest{get;set;}
    internal WorkSettings Copy()=>(WorkSettings)MemberwiseClone();
    internal string RateLabel=>DrainMode switch{1=>$"{PointsMinute:g} pts/min",2=>$"{Hunger:g} pts/bar/h",_=>$"{PercentMinute:g}% capacity/min"};
    internal bool Coverage(int j)=>Facility==5&&j==9||Facility==9&&j==8;
    internal bool RequiresSix(int j)=>Facility switch{3=>j is 4 or 8,4=>j is 0 or 4,10=>j is 0 or 9,11=>j==3,_=>false};
    public int Facility{get;set;}
    // Some game versions reportedly leave the four-star Alpha's station list
    // empty. Keep a conservative, workshop-only comparison available.
    public bool ExtendedAlpha{get;set;}=true;
    public bool AddSkillSpeed{get;set;}=true;
    public int Limit{get;set;}=50;
    public bool Snacks{get;set;}
    public bool Spores{get;set;}
    public bool Aura{get;set;}=true;
    public bool Harvest{get;set;}=true;
    public bool Projected=>Scope!=1;
    internal bool KitchenRole(int job)=>Facility==4&&job is 0 or 4;
}
internal readonly record struct Meal(double Food,double San,double Speed,double Resist,double Calm,double Duration){
    internal static Meal Read(FieldCard c){
        double Get(string field)=>double.TryParse(c?.Facts.GetValueOrDefault(field),NumberStyles.Float,CultureInfo.InvariantCulture,out double n)?n:0;
        double Effect(string key){
            var m=System.Text.RegularExpressions.Regex.Match(c?.Facts.GetValueOrDefault("Status effects")??"","['\"]"+key+@"['""],\s*['""]value['""]:\s*(-?[0-9.]+)");
            return double.TryParse(m.Groups[1].Value,NumberStyles.Float,CultureInfo.InvariantCulture,out double x)?x:0;
        }
        return new(Math.Max(1,Get("Nutrition")),Get("Sanity"),Effect("WorkSpeed"),Effect("HungerResist"),Effect("SANResist"),Get("Effect duration sec"));
    }
}
internal readonly record struct TraitEffect(string Name,int Speed=0,int Hunger=0,int San=0,int Move=0,int Ranch=0,bool Night=false){
    public static TraitEffect operator +(TraitEffect x,TraitEffect y)=>new(null,x.Speed+y.Speed,x.Hunger+y.Hunger,x.San+y.San,x.Move+y.Move,x.Ranch+y.Ranch,x.Night||y.Night);
}
internal readonly record struct WorkerInput(int Job,int Level,int Stars,int Souls,int Trust,int Appetite,int Capacity,int Motion,bool Awake,int Plus,double Boost,double Calm,double Diet,int Empty=0,double Yield=0,double Growth=0,double Reach=0);
internal readonly record struct Estimate(int Level,double Active,double Meals,double Drain,double NetSan,double Motion,double Output,double Awake,double FeedTime,double RestTime,double Speed,
    double Coverage=0,double Interval=0,double Raw=0,double Trip=0,double Load=0,double Delivery=0);
internal sealed record JobPick(int Job,FieldCard Card,PalInstance Pal,string Where,int Natural,WorkerInput Input,string[] Current,string[] Build,Estimate E,string[] Helpers,string[] Effects,int Books,bool Alpha=false,double Specialty=0,bool Eligible=true){
    internal string Key=>Pal==null?(Alpha?"alpha:"+Card.Id:Card.Id):Planner.WorkId(Pal);
    internal string Label=>Alpha?"Alpha "+Card.Name:Card.Name;
}
internal sealed class WorkEngine {
    internal static readonly string[] Structures=["Flame Cauldron","Water Fountain","Silo","Electric Pylon","Large Toolbox","Flower Bed","Stump and Axe","Mining Cart","Witch Cauldron","Snowman","",""];
    internal static readonly string[] Auras=["Katress Ignis","Amione","Petallia","Puffolt","Ribbuny","Clovee","Eikthyrdeer Terra","Tetroise","Mycora","Smokie Cryst","Wumpo","Cinnamoth"];
    // PalDB 1.1, indexed by condensation stars. Intermediate ranks don't interpolate.
    internal static readonly double[] YieldByStars=[18,22,26,30,35], GrowthByStars=[50,55,60,65,70],
        WoolipopDiet=[10,12,14,16,20], TerraDiet=[15,17,19,21,25], ShroomerCalm=[10,11.5,13,14,15];
    internal static readonly int[] Pairing=[50,60,70,90,120];
    internal static readonly int[] AnubisSpeed=[20,24,28,32,40];
    static readonly int[] workshop=[30,36,42,48,60], specialty=[200,220,260,320,400];
    internal static int StationSkill(int job,string id,bool alpha,int stars,WorkSettings s){
        // General Handiwork models a production workbench. Facilities 1 and 3
        // retain the old workshop selections, with the rate set by the Pal.
        bool extended=alpha&&stars==4&&s.ExtendedAlpha;
        if(job==7)return id=="Sekhmet"&&extended&&s.Facility!=8?specialty[4]:0;
        if(job!=4)return 0;
        if(id=="PinkRabbit_Grass"&&s.Facility==2)return specialty[stars];
        if(id!="Sekhmet")return 0;
        if(s.Facility is 0 or 1 or 3 or 5 or 6 or 9 or 10 or 11)return (alpha?specialty:workshop)[stars];
        return extended&&s.Facility is 2 or 4 or 7?specialty[4]:0;
    }
    static readonly int[] craft=[0,50,80,140,240,400,680,1100,1900,3200,5400], gather=[0,50,70,100,140,190,260,370,510,720,1000];
    static readonly int[][] tiers=[craft,gather,gather,[0,250,325,400,500,750,1000,1500,2000,3000,4000],craft,gather,gather,gather,craft,craft,[0,2,5,10,20,40,70,120,200,320,500],[0,12,14,16,18,20,22,24,26,28,30]];
    internal static int Power(int job,int level)=>tiers[job][Math.Clamp(level,0,10)];
    static readonly TraitEffect[] choices=[
        new("Demon’s Hand",90,San:15),new("Remarkable Craftsmanship",75),new("Artisan",50),new("Work Slave",30),new("Serious",20),new("Lucky",20),new("Conceited",10),
        new("Insomnia",Night:true),new("Vampiric",Night:true),
        new("World Tree's Bounty",Hunger:-50),new("Mastery of Fasting",Hunger:-20),new("Diet Lover",Hunger:-15),new("Dainty Eater",Hunger:-10),
        new("Hermit Sage",-20,San:-50),new("Heart of the Immovable King",San:-20),new("Workaholic",San:-15),new("Positive Thinker",San:-10),
        new("Swift",Move:30),new("Runner",Move:20),new("Legend",Move:20),new("Nimble",Move:10),new("Dimensional Leap",Hunger:15,Move:50),
        new("Ranch Master",Ranch:2),new("Farmhand",Ranch:1)];
    static readonly Dictionary<string,TraitEffect> known=choices.Concat(new TraitEffect[]{
        new("Blood Is Fuel",Night:true),new("Mentally unstable",-10),
        new("Clumsy",-10),new("Slacker",-30),new("Musclehead",-50),new("Hooligan",-10),new("Glutton",Hunger:10),new("Bottomless Stomach",Hunger:15),
        new("Unstable",San:10),new("Destructive",San:15),new("DNA Modification",San:-100)}).ToDictionary(x=>Fold(x.Name));
    internal static TraitEffect Sum(IEnumerable<string> traits)=>traits.Aggregate(default(TraitEffect),(x,n)=>x+known.GetValueOrDefault(Fold(n)));
    readonly WorkSettings settings;
    readonly Meal meal;
    readonly Dictionary<(WorkerInput,uint),string[]> best=new();
    readonly Dictionary<string,uint> masks=new();
    readonly Dictionary<(int,bool),List<(TraitEffect Trait,string[] Names,uint Required)>> combinations=new();
    internal WorkEngine(WorkSettings cfg,Meal food){settings=cfg;meal=food;}
    internal Estimate Predict(WorkerInput p,TraitEffect t){
        int tier=Math.Clamp(p.Level+p.Plus+(p.Job==11?t.Ranch:0),0,10);
        double awake=p.Awake||t.Night?1:1-settings.Night/100;
        double rate=settings.DrainMode switch{
            1=>60*settings.PointsMinute,2=>settings.Hunger*p.Appetite,
            _=>60*p.Capacity*settings.PercentMinute/100};
        double demand=Math.Max(0,rate*(1+t.Hunger/100d)*(1-p.Diet/100));
        // Work from a half-full stomach. A long meal cycle has two phases.
        // Resist applies until the timer runs out, then drain resumes at full rate.
        double fill=Math.Max(1,Math.Min(p.Capacity*.5,meal.Food));
        double seconds=demand>0?3600*fill/demand:double.PositiveInfinity;
        double resist=Math.Clamp(meal.Resist/100,0,.9999);
        double duration=Math.Max(0,meal.Duration);
        double interval=!settings.TimedBuffs||seconds<=duration*(1-resist)
            ?seconds/(1-resist):seconds+duration*resist;
        double cover=duration<=0?0:settings.TimedBuffs?Math.Min(1,duration/interval):1;
        double meals=3600/interval;
        double san=p.Job==8&&settings.Facility==9&&!settings.ClinicRest?0:
            settings.San*Math.Max(0,1+t.San/100d)*(1-p.Calm/100)*(1-settings.SanRelief/100)*(1-meal.Calm*cover/100);
        double loss=Math.Max(0,san-meals*meal.San);
        double feed=meals*settings.Seconds,rest=loss/40*settings.Bath;
        double active=awake/(1+(feed+rest)/3600);
        bool additive=settings.AddSkillSpeed&&p.Job is 4 or 7;
        double factor=additive?1:1+p.Boost/100;
        double speed=p.Job==10||settings.Coverage(p.Job)?1:Math.Max(.01,1+(t.Speed+(additive?p.Boost:0))/100d)*(1+meal.Speed*cover/100)*(1+.10*p.Stars)*(1+settings.SoulMax*p.Souls/2000)*(1+p.Trust*settings.TrustPerLevel/100);
        double building=settings.Structures&&p.Job<10&&!settings.Coverage(p.Job)?1.2:1;
        double station=(settings.KitchenRole(p.Job)?6:1)*(1+settings.Station/100)*building;
        double raw=Power(p.Job,tier)*speed*active*factor*station;
        double move=Math.Max(.01,1+t.Move/100d),motion=p.Motion*move;
        double power=raw,trip=0,load=0,delivery=0;
        if(p.Job==10){
            // Movement stats are cm/s. Distances are actual traversed lengths.
            trip=Math.Max(.01,settings.Handling+100*(Math.Max(0,settings.EmptyMeters-p.Reach)/Math.Max(1,p.Empty*move)+Math.Max(0,settings.LoadedMeters-p.Reach)/Math.Max(1,motion)));
            load=Math.Min(Math.Max(1,settings.Stack),Power(10,tier));
            delivery=60*load*active/trip;
            raw=power=settings.HaulUptime?load*active:delivery;
        }else if(settings.Coverage(p.Job)){
            raw=power=tier*active;
        }else if(p.Job is 2 or 5&&raw>0){
            // Hold the other work stages fixed. The chosen growth share is
            // the fraction of a reference cycle spent waiting for crops.
            double reference=Power(p.Job,10)*3.45*1.4*(1+settings.SoulMax/100)*(1+meal.Speed/100)*station;
            double g=Math.Clamp(settings.GrowthShare/100,0,1);
            double cycle=(1-g)*reference/raw+g/(1+p.Growth/100);
            double drops=p.Job==5?(tier+1)/11d:1;
            power=reference*(1+p.Yield/100)*drops/cycle;
        }
        return new(tier,active,meals*active,meals*fill*active,loss*active,motion,power,awake,feed*active,rest*active,speed,cover,double.IsFinite(interval)?interval:0,raw,trip,load,delivery);
    }
    IEnumerable<TraitEffect> Pool(WorkerInput p)=>choices.Where(t=>
        (!p.Awake||!t.Night)&&(p.Job==11||t.Ranch==0)&&(!(p.Job==10||settings.Coverage(p.Job))||t.Speed<=0));
    List<(TraitEffect Trait,string[] Names,uint Required)> Builds(WorkerInput p){
        var k=(p.Job==10||settings.Coverage(p.Job)?1:p.Job==11?2:0,p.Awake);
        if(combinations.TryGetValue(k,out var found))return found;
        var result=combinations[k]=new();
        // Exclude the redundant night effect. A restricted species can lose
        // Legend or Lucky, so even the slower movement choice can matter.
        var v=Pool(p).Where(x=>x.Name!="Vampiric").ToArray();
        uint[] bits=v.Select(x=>1u<<Array.IndexOf(choices,x)).ToArray();
        for(int a=0;a<v.Length-3;a++)for(int b=a+1;b<v.Length-2;b++)for(int c=b+1;c<v.Length-1;c++)for(int d=c+1;d<v.Length;d++)
            result.Add((v[a]+v[b]+v[c]+v[d],[v[a].Name,v[b].Name,v[c].Name,v[d].Name],bits[a]|bits[b]|bits[c]|bits[d]));
        return result;
    }
    uint Allowed(string id){
        if(id==null)return uint.MaxValue;
        if(masks.TryGetValue(id,out uint mask))return mask;
        for(int i=0;i<choices.Length;i++)if(PassiveCatalog.Legal(id,choices[i].Name))mask|=1u<<i;
        return masks[id]=mask;
    }
    internal string[] Best(WorkerInput p,string id=null){
        uint mask=Allowed(id);
        // A bonus added to passive speed can change the best four traits.
        double retained=settings.AddSkillSpeed&&p.Job is 4 or 7?p.Boost:0;
        // Movement now affects route time. The crop transformation is monotone
        // in raw work, so growth and yield do not alter the best speed build.
        var key=p with{Motion=p.Job==10?p.Motion:1,Empty=p.Job==10?p.Empty:0,Stars=0,Souls=0,Trust=0,Boost=retained,Yield=0,Growth=0,
            Job=settings.Coverage(p.Job)||p.Job is 10 or 11?p.Job:retained>0?4:0,Level=p.Job is 10 or 11?p.Level:1,Plus=p.Job is 10 or 11?p.Plus:0};
        if(best.TryGetValue((key,mask),out var v))return v;
        Estimate top=default;string[] pick=[];
        foreach(var b in Builds(key)){
            if((b.Required&mask)!=b.Required)continue;
            var e=Predict(key,b.Trait);
            if(pick.Length==0||Compare(e,top)>0){top=e;pick=b.Names;}
        }
        return best[(key,mask)]=pick;
    }
    static int Compare(Estimate x,Estimate y){
        int b=x.Output.CompareTo(y.Output);if(b!=0)return b;
        return x.Motion.CompareTo(y.Motion);
    }
    internal string[] Alternatives(JobPick row,int slot,HashSet<string> unlocked){
        var stay=Sum(row.Build.Where((_,i)=>i!=slot));
        var exclude=row.Build.Select(Fold).Concat(unlocked).ToHashSet();
        return Pool(row.Input).Where(t=>PassiveCatalog.Legal(row.Card.Id,t.Name)&&!exclude.Contains(Fold(t.Name))&&!(t.Night&&stay.Night))
            .Select(t=>(t.Name,Value:Predict(row.Input,stay+t))).OrderByDescending(x=>x.Value.Output).ThenByDescending(x=>x.Value.Motion).Take(3).Select(x=>x.Name).ToArray();
    }
    // Power already includes the effective level. Applying a level-first sort
    // as well made even a tiny level advantage override any specialty.
    internal static double Utility(JobPick r,bool max,double highest)=>
        r.Eligible?(max?0:r.Natural)+.99*r.E.Output/highest:0;
    static int Space(JobPick row)=>row.Card?.Facts?.GetValueOrDefault("Size") switch{"XS"=>0,"S"=>1,"M"=>2,"L"=>3,"XL"=>4,_=>5};
    internal static List<JobPick> Sort(IEnumerable<JobPick> rows,bool max,bool compact=false)=>rows.OrderByDescending(r=>r.Eligible).ThenByDescending(r=>max?0:r.Natural)
        .ThenByDescending(r=>r.E.Output).ThenBy(r=>compact?Space(r):0).ThenByDescending(r=>r.E.Motion).ThenByDescending(r=>max?r.Natural:0)
        .ThenBy(r=>r.Card.Name,StringComparer.OrdinalIgnoreCase).ThenBy(r=>r.Key,StringComparer.Ordinal).ToList();
}

