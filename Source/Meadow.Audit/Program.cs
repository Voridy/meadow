using PalCalc.Model;
using System.Diagnostics;
using System.Text;
using System.Text.Json;
using System.IO.Compression;

namespace Meadow;

// Supply only the shell services that aren't available outside WPF.
// The search, sources, field cards and both scoring engines are linked from the app.
internal static class UI {
    public static string Fold(string s)=>TextKey.Fold(s);
}
internal static class Handbook {internal static FieldCard[] Build(FieldData d)=>[];}
internal sealed class StrategyBook {internal static StrategyBook Checked(byte[] data)=>new();}
internal static class TrainingMath {
    static readonly int[] thresholds=[0,6000,13000,21000,30000,40000,55000,80000,110000,150000,200000];
    internal static int Rank(int points)=>Math.Max(0,Array.FindLastIndex(thresholds,x=>x<=points));
}
internal partial class Planner {
    readonly FieldData atlas=FieldData.Load(File.ReadAllBytes(Path.Combine(AppContext.BaseDirectory,"Fieldbook.meadow")));
    sealed record MatchRow(PalInstance Pal,string Where="sample");
    sealed record PortraitModel(Pal ModelObject);
    readonly Dictionary<string,PortraitModel> portraits=PassiveCatalog.Species.ToDictionary(k=>k.Key,k=>new PortraitModel(k.Value),StringComparer.OrdinalIgnoreCase);
    sealed record Training(int Points);
    readonly List<MatchRow> roster=new();
    DonorRoutes Donors=new([],6,false);
    readonly Dictionary<string,long> stock=new();
    readonly HashSet<string> keys=new();
    long StockCount(string item)=>stock.GetValueOrDefault(item);
    bool ManualKey(PassiveSkill t)=>keys.Contains(t.Name);
    Training Meta(PalInstance p)=>new(200000);
    static string Species(PalInstance p)=>p.Pal.InternalName;
    static int Stars(PalInstance p)=>Math.Clamp((p?.Rank??1)-1,0,4);
    static string KeyOf(PalInstance p)=>p.NickName??"";
    static int[] Ivs(PalInstance p)=>[p.IV_HP,p.IV_Attack,p.IV_Defense];
    static readonly string[] attrs=["Health","Attack","Defense","Work speed"];
    static string[] Skills(PalInstance p)=>(p?.PassiveSkills??[]).Select(x=>x.Name??x.InternalName).ToArray();
    static void Main(string[] args){
        System.Globalization.CultureInfo.CurrentCulture=System.Globalization.CultureInfo.InvariantCulture;
        new Planner().Run(args);
    }
    void Run(string[] args){
        string dir=args.FirstOrDefault()??"Reports";Directory.CreateDirectory(dir);AuditRankings(dir);if(args.Contains("--workers-only"))return;AuditSources(dir);AuditDonors();AuditWork();
        AuditBags();
        if(!args.Contains("--sources-only"))AuditCombat(dir);
    }
}
