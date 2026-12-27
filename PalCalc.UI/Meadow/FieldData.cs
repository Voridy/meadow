using System;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Collections.Generic;
using System.Security.Cryptography;
using System.Xml;
using System.Xml.Linq;

namespace Meadow;

internal sealed class FieldCard {
    public string Id{get;set;}="";
    public string Name{get;set;}="";
    public string Group{get;set;}="";
    public string Partner{get;set;}="";
    public string Number{get;set;}="";
    public string Rarity{get;set;}="";
    public string Note{get;set;}="";
    public string[] Links{get;set;}=[];
    public string[] Moves{get;set;}=[];
    public string[] Drops{get;set;}=[];
    public string[] Traits{get;set;}=[];
    public string[] Variant{get;set;}=[];
    public string[] Chests{get;set;}=[];
    public string[] Aliases{get;set;}=[];
    public Dictionary<string,string> Facts{get;set;}=new();
    public Dictionary<string,int> Jobs{get;set;}=new();
    internal string Section,Search,FoldedName;
    internal void Init(string section){
        Section=section;
        if(string.IsNullOrWhiteSpace(Name)||string.IsNullOrWhiteSpace(Id)||Group==null||Note==null||Jobs==null||Facts==null||
            Partner==null||Links==null||Moves==null||Drops==null||Traits==null||Variant==null||Number==null||Rarity==null)
            throw new InvalidDataException("Incomplete "+section+" card "+Id);
        if(Aliases==null||Chests==null||new[]{Chests,Links,Moves,Drops,Traits,Variant,Aliases}.Any(c=>c.Any(v=>v==null))||Facts.Values.Any(v=>v==null))
            throw new InvalidDataException("Invalid cross-reference in "+Id);
        FoldedName=UI.Fold(Name);
        Search=UI.Fold(string.Join(" ",Name,Number,Group,Partner,Id,string.Join(" ",Jobs.Keys),Note,
            string.Join(" ",Chests.Concat(Traits).Concat(Moves).Concat(Drops).Concat(Aliases)),Rarity));
    }
}
internal sealed class Formula {
    public string Id{get;set;}
    public int Qty{get;set;}
    public Dictionary<string,int> Cost{get;set;}
    public string[] At{get;set;}
    public double Work{get;set;}
}
internal sealed class Spot {
    public string Id{get;set;}="";
    public string Name{get;set;}="";
    public string Kind{get;set;}="";
    public string World{get;set;}="palpagos";
    public string Note{get;set;}="";
    public string Pal{get;set;}="";
    public double X{get;set;}
    public double Y{get;set;}
    public double? Z{get;set;}
    public double Radius{get;set;}
    public int Window{get;set;}
    public string[] Tables{get;set;}=[];
    public int Tokens{get;set;}
    public int Level{get;set;}
    internal double East=>(Y-158000)/459;
    internal double North=>(X+123888)/459;
    internal string Coords=>$"{East:F0}, {North:F0}";
    internal string Detail=>Kind+"   ·   "+Coords+(Z.HasValue?$"   ·   {Z/100:N1} m elevation":"");
    internal string Search,foldedName;
    internal string FoldedName=>foldedName??=UI.Fold(Name);
    // Text folding removes hyphens. Parse a signed pair once, before folding,
    // and compare the same rounded values we show beside each map result.
    internal static (int East,int North)? ParseCoords(string input){
        int comma=input.IndexOf(',');
        if(comma<1)return null;
        const System.Globalization.NumberStyles style=System.Globalization.NumberStyles.Integer;
        var culture=System.Globalization.CultureInfo.InvariantCulture;
        if(int.TryParse(input.AsSpan(0,comma),style,culture,out int e)&&
            int.TryParse(input.AsSpan(comma+1),style,culture,out int n))return (e,n);
        return null;
    }
    internal bool Matches(string term,(int East,int North)? coords)=>coords is {} xy
        ?Math.Round(East)==xy.East&&Math.Round(North)==xy.North
        :(Search??=UI.Fold(Name+" "+Kind+" "+Note+" "+Pal)).Contains(term);
    internal bool Aura=>Note.Contains("WorldTreeAura",StringComparison.OrdinalIgnoreCase);
    internal static string Map(double x,double y)=>x>=347351.5&&y< -476400?"worldtree":"palpagos";
    internal double Distance(Spot b)=>Math.Sqrt((X-b.X)*(X-b.X)+(Y-b.Y)*(Y-b.Y))/100;
}
internal sealed class FieldPack {
    public int Schema{get;set;}
    public string Release{get;set;}
    public string Game{get;set;}
    public string BasedOn{get;set;}
    public string ReferenceDate{get;set;}
    public Dictionary<string,string> Hashes{get;set;}
}
internal sealed class FieldData {
    internal const string BuiltIn="Fieldbook.meadow", Installed="data/fieldbook.meadow", Rollback="data/previous.meadow";
    internal static string Current=>File.Exists(Installed)?Installed:BuiltIn;
    internal FieldPack Info;
    internal StrategyBook Strategy;
    internal FieldCard[] Pals,Items,Skills,Guides,HandbookPages=[];
    internal IEnumerable<FieldCard> Reading=>Guides.Concat(HandbookPages);
    internal Formula[] Recipes;
    internal Spot[] Points;
    internal Dictionary<string,FieldCard> Goods,Species;
    internal Dictionary<string,Formula[]> Methods;
    internal ILookup<string,FieldCard> Drops;
    internal ILookup<string,Spot> Habitat,LootTables;
    internal Spot[] Chests;
    internal static readonly StringComparer CI=StringComparer.OrdinalIgnoreCase;
    internal static readonly Dictionary<string,string> Nodes=new(CI){
        ["CopperOre"]="Ore",["Coal"]="Coal",["CrudeOil"]="Crude Oil",["Pal_crystal_S"]="Paldium",
        ["Quartz"]="Pure Quartz",["Sulfur"]="Sulfur",["SkyIslandOre"]="Soralite",["Berries"]="Red Berries",["Mushroom"]="Mushrooms",
        ["BountyProof_1"]="Bounty Targets",["WorldTreeRelic_05"]="World Tree chests",["DogCoin"]="Mimog"
    };
    internal string Title(string id)=>Goods.GetValueOrDefault(id)?.Name??id;
    internal static readonly string[] Parts={"pals.json","items.json","skills.json","locations.json","recipes.json","guides.json","strategy.json"};
    internal const int Max=64000000;
    static byte[] Read(ZipArchive z,string name,int max){
        var entry=z.GetEntry(name)??throw new InvalidDataException("Missing "+name);
        if(entry.Length>max)throw new InvalidDataException("Pack part too large.");
        using var s=entry.Open();byte[] bytes=new byte[(int)entry.Length];s.ReadExactly(bytes);
        if(s.ReadByte()!=-1)throw new InvalidDataException("Length mismatch.");
        return bytes;
    }
    static FieldPack Header(ZipArchive z){
        var h=JsonSerializer.Deserialize<FieldPack>(Read(z,"manifest.json",8192));
        if(h?.Schema!=1||h.Game!="1.1"||!Version.TryParse(h.Release,out _)||h.Hashes==null||h.Hashes.Count==0||!h.Hashes.Keys.All(Parts.Contains))
            throw new InvalidDataException("Requires Meadow schema 1 and Palworld 1.1.");
        return h;
    }
    static byte[] Part(ZipArchive z,FieldPack h,string name){
        var x=Read(z,name,name=="locations.json"?48000000:12000000);
        if(!CI.Equals(Convert.ToHexString(SHA256.HashData(x)),h.Hashes.GetValueOrDefault(name)))throw new InvalidDataException("Checksum mismatch in "+name);
        return x;
    }
    internal static FieldData Load(byte[] bytes){
        if(bytes.Length>Max)throw new InvalidDataException("Pack size exceeds 64 MB.");
        using var ms=new MemoryStream(bytes,false);
        using var z=new ZipArchive(ms,ZipArchiveMode.Read);
        var h=Header(z);
        if(h.BasedOn!=null||z.Entries.Count!=1+h.Hashes.Count||Parts.Take(6).Any(n=>!h.Hashes.ContainsKey(n)))throw new InvalidDataException("Incomplete pack.");
        T[] ArrayOf<T>(string n) {
            var a=JsonSerializer.Deserialize<T[]>(Part(z,h,n+".json"));
            if(a==null||a.Length==0)throw new InvalidDataException("Empty "+n);
            return a;
        }
        FieldCard[] Cards(string n,string section){
            var a=ArrayOf<FieldCard>(n);
            foreach(var c in a)c.Init(section);
            return a;
        }
        var d=new FieldData{Info=h,Pals=Cards("pals","Pals"),Items=Cards("items","Items"),Skills=Cards("skills","Skills"),
            Guides=Cards("guides","Guide"),Recipes=ArrayOf<Formula>("recipes"),Points=ArrayOf<Spot>("locations")};
        if(h.Hashes.ContainsKey("strategy.json"))d.Strategy=StrategyBook.Checked(Part(z,h,"strategy.json"));
        // Field updates can change descriptions, but new playable IDs need a matching solver.
        var unsupported=d.Pals.FirstOrDefault(c=>!PassiveCatalog.Species.ContainsKey(c.Id));
        if(unsupported!=null)throw new InvalidDataException($"This fieldbook needs a newer Meadow build. Unknown species {unsupported.Id}.");
        if(d.Pals.Length!=PassiveCatalog.Species.Count)throw new InvalidDataException("The fieldbook roster does not match this Meadow build.");
        d.Species=d.Pals.ToDictionary(x=>x.Id,CI);d.Goods=d.Items.ToDictionary(x=>x.Id,CI);
        if(!d.Items.Any(i=>int.TryParse((i.Facts.GetValueOrDefault("Nutrition")??"").Split(' ')[0],out int value)&&value>0))
            throw new InvalidDataException("This fieldbook has no worker meals.");
        d.Methods=d.Recipes.GroupBy(x=>x.Id,CI).ToDictionary(g=>g.Key,g=>g.ToArray(),CI);
        if(!d.Methods.ContainsKey("Cake")||d.Guides.DistinctBy(x=>x.Id,CI).Count()!=d.Guides.Length||d.Skills.DistinctBy(x=>x.Id,CI).Count()!=d.Skills.Length)
            throw new InvalidDataException("Missing default recipe or duplicate catalog key.");
        d.Drops=d.Pals.SelectMany(p=>p.Drops.Select(x=>(x,p))).ToLookup(x=>x.x,x=>x.p,CI);
        d.Habitat=d.Points.Where(p=>!string.IsNullOrEmpty(p.Pal)).ToLookup(p=>p.Pal,CI);
        var seen=new HashSet<string>(CI);
        foreach(var p in d.Points){
            if(!seen.Add(p.Id)||string.IsNullOrWhiteSpace(p.Id)||string.IsNullOrWhiteSpace(p.Name)||p.World is not ("palpagos" or "worldtree")||
                string.IsNullOrEmpty(p.Kind)||p.Note==null||Math.Abs(p.X)>1.5e6||Math.Abs(p.Y)>1.5e6||p.Radius<0||p.Radius>1e6||p.Window is <0 or >3||p.Tables==null||p.Tables.Any(string.IsNullOrWhiteSpace)||p.Tokens is <0 or >1000)
                throw new InvalidDataException("Invalid location "+p.Id);
            p.Search=UI.Fold(p.Name+" "+p.Kind+" "+p.Note+" "+p.Pal);
        }
        foreach(var r in d.Recipes)if(r.Qty<=0||r.Work<0||r.At==null||r.Cost.Count==0||r.Cost.Any(x=>x.Value<=0||!d.Goods.ContainsKey(x.Key))||!d.Goods.ContainsKey(r.Id))
            throw new InvalidDataException("Unresolved recipe "+r.Id);
        // Preserve map order and only link a location once per loot table.
        d.Chests=d.Points.Where(p=>p.Kind=="Chest").ToArray();
        d.LootTables=d.Points.Where(p=>p.Tables.Length>0)
            .SelectMany(p=>p.Tables.Distinct().Select(table=>(table,p))).ToLookup(x=>x.table,x=>x.p);
        d.HandbookPages=Handbook.Build(d);
        return d;
    }
    internal static byte[] Merge(byte[] previous,byte[] incoming){
        if(previous.Length>Max||incoming.Length>Max)throw new InvalidDataException("Oversized update.");
        using var before=new ZipArchive(new MemoryStream(previous));
        using var patch=new ZipArchive(new MemoryStream(incoming));
        var a=Header(before);var b=Header(patch);
        if(b.BasedOn==null)return incoming;
        if(b.BasedOn!=a.Release)throw new InvalidDataException("This update requires "+b.BasedOn);
        using var ms=new MemoryStream();
        using(var z=new ZipArchive(ms,ZipArchiveMode.Create,true)){
            foreach(var n in Parts){
                bool change=b.Hashes.ContainsKey(n);
                if(!change&&n=="strategy.json"&&!a.Hashes.ContainsKey(n))continue;
                var content=Part(change?patch:before,change?b:a,n);
                using var stream=z.CreateEntry(n,CompressionLevel.Fastest).Open();
                stream.Write(content);
                if(!change)b.Hashes[n]=a.Hashes[n];
            }
            b.ReferenceDate??=a.ReferenceDate;b.BasedOn=null;
            using var meta=z.CreateEntry("manifest.json").Open();JsonSerializer.Serialize(meta,b);
        }
        return ms.ToArray();
    }
    internal static byte[] SmallFile(string f,int max=Max){
        using var file=File.OpenRead(f);
        if(file.Length>max)throw new InvalidDataException("File exceeds size limit.");
        var b=new byte[(int)file.Length];file.ReadExactly(b);return b;
    }
}

internal static class WikiPages {
    internal const string FileName="data/wiki.json";
    internal static List<FieldCard> Load(){
        if(!File.Exists(FileName))return new();
        var items=JsonSerializer.Deserialize<List<FieldCard>>(FieldData.SmallFile(FileName,128000000));
        foreach(var c in items)c.Init("Wiki");
        return items;
    }
    internal static string Clean(string raw){
        // Preserve link labels and paragraphs. Templates are not executable here.
        string edit(string value,string pattern,string replacement)=>Regex.Replace(value,pattern,replacement,RegexOptions.None,TimeSpan.FromSeconds(1));
        var s=edit(raw,@"(?s)<!--.*?-->|<ref\b[^>]*>.*?</ref>|<[^>]+>"," ");
        s=edit(s,@"\[\[(?:File|Image|Category):[^\]\n]+\]\]","");
        s=edit(s,@"\[\[(?:[^\]\|\n]*\|)?([^\]\n]+)\]\]","$1");
        for(int i=0;i<4&&s.Contains("{{");i++)s=edit(s,@"\{\{[^{}]*\}\}"," ");
                s=edit(s,@"(?m)^\{\|.*$|^\|[-}].*$","");
        s=edit(s,@"(?m)^[!|]\+? *","").Replace("||","  ·  ").Replace("!!","  ·  ");
        s=System.Net.WebUtility.HtmlDecode(s);
        return edit(s.Replace("'''","").Replace("''","").Replace("==","").Replace("\n* ","\n• "),@"\n\s*\n","\n\n").Trim();
    }
    internal static FieldCard Article(string title,string text,string rev){
        var c=new FieldCard{Id="wiki-"+title,Group="Palworld Wiki  ·  CC BY-SA 4.0",Name=title,Note=text,
            Links=["https://palworld.wiki.gg/wiki/"+Uri.EscapeDataString(title.Replace(' ','_'))+(rev.Length>0?"?oldid="+rev:"")]};
        c.Init("Wiki");return c;
    }
    internal static FieldCard[] Import(string path){
        var list=new List<FieldCard>();
        using var rawStream=File.OpenRead(path);
        using Stream input=path.EndsWith(".gz",StringComparison.OrdinalIgnoreCase)?new GZipStream(rawStream,CompressionMode.Decompress):rawStream;
        using var r=XmlReader.Create(input,new XmlReaderSettings{DtdProcessing=DtdProcessing.Prohibit,XmlResolver=null,MaxCharactersInDocument=250000000});
        while(r.ReadToFollowing("page")){
            using var part=r.ReadSubtree();var p=XElement.Load(part);
            XNamespace ns=p.Name.Namespace;
            if((string)p.Element(ns+"ns")!="0"||p.Element(ns+"redirect")!=null)continue;
            var v=p.Elements(ns+"revision").LastOrDefault();
            var raw=(string)v?.Element(ns+"text");
            if(string.IsNullOrWhiteSpace(raw)||raw.Length>300000)continue;
            var body=Clean(raw);if(body.Length<2)continue;
            list.Add(Article((string)p.Element(ns+"title"),body,(string)v.Element(ns+"id")??""));
        }
        if(list.Count==0)throw new InvalidDataException("No readable main-namespace pages in the MediaWiki export.");
        return list.ToArray();
    }
}
