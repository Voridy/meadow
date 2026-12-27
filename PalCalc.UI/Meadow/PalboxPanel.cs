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
    sealed record Review(MatchRow Row,string[] Reasons,string[] Valuable,int Copies,int Clones,int Value);
    static string Signature(PalInstance p)=>string.Join("|",Species(p),p.Gender,string.Join("/",Ivs(p)),string.Join(",",Skills(p).Order()));
    List<Review> AnalyzeBox(int minIv=90,int minimumTier=4){
        var bySkill=roster.SelectMany(r=>Skills(r.Pal).Distinct()).GroupBy(x=>x).ToDictionary(g=>g.Key,g=>g.Count());
        var byId=roster.GroupBy(r=>KeyOf(r.Pal)).ToDictionary(g=>g.Key,g=>g.Count());
        var exact=roster.GroupBy(r=>Signature(r.Pal)).ToDictionary(g=>g.Key,g=>g.Count());
        int Worth(MatchRow r)=>Ivs(r.Pal).Sum()+Stars(r.Pal)*80+(r.Pal.SoulRanks?.Sum()??0)*7+
            (r.Pal.WorkBonuses?.Values.Sum()??0)*70+Skills(r.Pal).Sum(n=>Math.Max(0,Traits.GetValueOrDefault(Fold(n))?.Rank??0)*18);
        var results=new List<Review>();
        foreach(var group in roster.GroupBy(r=>(Species(r.Pal),r.Pal.OwnerPlayerId))){
            var rows=group.OrderByDescending(Worth).ThenByDescending(r=>r.Pal.Level).ToList();
            var retained=new HashSet<string>();
            foreach(var row in rows){
                var p=row.Pal;var key=KeyOf(p);var meta=Meta(p);
                var why=new List<string>();
                var skills=Skills(p);
                var valuable=skills.Where(n=>bySkill[n]==1||(Traits.GetValueOrDefault(Fold(n))?.Rank??0)>=minimumTier).ToArray();
                if(desk.Keep.Contains(key))why.Add("pinned");
                if(key==""||byId[key]>1)why.Add("ambiguous record");
                if(meta==null)why.Add("verify favorite status");
                if(meta?.Favorite==true)why.Add("favorite flag");
                if(meta?.Lucky==true)why.Add("Lucky");
                if(p.Location.Type!=LocationType.Palbox||p.IsOnExpedition)why.Add("outside idle Palbox");
                if(p.IsAlpha==true)why.Add("Alpha");
                if(!string.IsNullOrWhiteSpace(p.NickName))why.Add("named");
                if(p.Rank>1||meta?.Progress>0||p.SoulRanks?.Sum()>0||p.WorkBonuses?.Values.Sum()>0||meta?.Points>=6000)why.Add("invested");
                if(p.Level>=40)why.Add("trained");
                if(Ivs(p).Max()>=minIv)why.Add("high IV");
                if(valuable.Length>0)why.Add(valuable.Any(n=>bySkill[n]==1)?"only passive source":"valuable passive");
                if(rows.Count==1)why.Add("only copy");
                if(retained.Add("gender-"+p.Gender)&&rows.Count>1)why.Add("retain breeding stock");
                if(skills.Any(n=>!retained.Contains(n)))why.Add("retain trait coverage");
                foreach(var n in skills)retained.Add(n);
                results.Add(new(row,why.ToArray(),valuable,rows.Count,exact[Signature(p)],Worth(row)));
            }
        }
        return results;
    }
    FrameworkElement BoxPage(){
        var left=TitleBar("Palbox manager","Review the selected roster. Pins are local to this player selection.");
        var right=Col();var scroll=Scroll(right);
        int mode=0,page=0,iv=90,tier=4;
        string q="";var counts=Col();
        string[] modes=["Collection","Repeated species","Matching builds","Valuable traits","Protect","Condensation review","Pinned","Missing species"];
        var input=Field("Species, passive or location",s=>{q=Fold(s);page=0;Draw();},out var border);
        if(warehouseFocus!=""&&atlas.Species.TryGetValue(warehouseFocus,out var key))q=Fold(key.Name);
        var choice=Pick(modes,0,i=>{mode=i;page=0;Draw();});
        left.Add(Form("Review",choice));left.Add(border.Sp(0,0,0,10));
        left.Add(Cells(Form("Protect any IV ≥",Pick(["80","90","95","100"],1,i=>{iv=new[]{80,90,95,100}[i];page=0;Draw();})),
            Form("Passive rank ≥",Pick(["3","4","5"],1,i=>{tier=i+3;page=0;Draw();}))));
        left.Add(counts);
        left.Add(Note("Matching builds compare species, sex, all three potentials and passives. Other details can differ. We keep an example of each trait and sex within a species."));
        left.Add(Note("This list never modifies a save. Inspect unique attacks and favorites before condensing in game.",Gold));
        if(save!=null)left.Add(Small("Refresh flags",()=>_=ScanStock()));
        void Draw(){
            right.Children.Clear();counts.Children.Clear();
            var review=AnalyzeBox(iv,tier);
            var known=review.Select(x=>Species(x.Row.Pal)).ToHashSet(FieldData.CI);
            int have=atlas.Pals.Count(p=>known.Contains(p.Id));
            counts.Add(Heading("Collection progress"));counts.Add(Pair($"{have} of {atlas.Pals.Length} forms",$"{have/(double)atlas.Pals.Length:P0}",Mint));
            counts.Add(Gauge(have/(double)atlas.Pals.Length));
            counts.Add(Pair("Individuals",review.Count.ToString("N0")));counts.Add(Pair("Review candidates",review.Count(x=>x.Reasons.Length==0).ToString("N0"),Gold));
            counts.Add(Pair("Perfect IVs",review.Count(r=>Ivs(r.Row.Pal).Min()==100).ToString("N0"),Blue));
            counts.Add(Pair("Distinct passives",roster.SelectMany(r=>Skills(r.Pal)).Distinct().Count().ToString("N0")));
            if(save==null||roster.Count==0){right.Add(Banner("Open your world","Import a save and select your player to compare individual Pals."));return;}
            var filtered=review.Where(x=>x.Row.Text.Contains(q)||Fold(atlas.Title(Species(x.Row.Pal))).Contains(q)||
                Fold(atlas.Species.GetValueOrDefault(Species(x.Row.Pal))?.Name).Contains(q));
            var data=filtered.Where(x=>mode switch{1=>x.Copies>1,2=>x.Clones>1,3=>x.Valuable.Length>0,4=>x.Reasons.Length>0,5=>x.Reasons.Length==0,6=>desk.Keep.Contains(KeyOf(x.Row.Pal)),_=>true})
                .OrderByDescending(x=>mode is 1 or 5?x.Copies:mode==2?x.Clones:0).ThenBy(x=>x.Row.Pal.Pal.Name).ThenByDescending(x=>mode==5?-x.Value:x.Value).ToArray();
            var absent=atlas.Pals.Where(p=>!known.Contains(p.Id)&&p.Search.Contains(q)).OrderBy(p=>p.Name).ToArray();
            int n=mode==7?absent.Length:data.Length;page=Math.Clamp(page,0,Math.Max(0,(n-1)/16));
            var bar=right.Add(new DockPanel());
            var next=bar.Place(Small("›",()=>{page++;Draw();scroll.ScrollToTop();}),Dock.Right);next.IsEnabled=n>(page+1)*16;
            var prev=bar.Place(Small("‹",()=>{page--;Draw();scroll.ScrollToTop();}),Dock.Right);prev.IsEnabled=page>0;
            bar.Add(T($"{n:N0} results   ·   Page {page+1} / {Math.Max(1,(n+15)/16)}",14,Mint,true));
            if(mode==7){foreach(var c in absent.Skip(page*16).Take(16))right.Add(Block(Col(PalHead(c,c.Name,c.Group),Buttons(Small("View Palpedia",()=>Open(c)),WikiButton(c)))));return;}
            if(storeData==null)right.Add(Note(stockMessage,Gold));
            if(mode==5)right.Add(Note("These are uninvested duplicates for manual review. Double-check the game before using any copy.",Gold));
            if(n==0)right.Add(Note("Nothing matches this filter."));
            if(mode==0&&q==""){
                var top=roster.GroupBy(x=>Species(x.Pal)).OrderByDescending(g=>g.Count()).Take(5);
                right.Add(Block(Col(Heading("Largest groups"),Note(string.Join("    /    ",top.Select(g=>(atlas.Species.GetValueOrDefault(g.Key)?.Name??g.Key)+" × "+g.Count())),Ink))));
            }
            foreach(var x in data.Skip(page*16).Take(16)){
                var row=x.Row;var p=row.Pal;string k=KeyOf(p);var c=atlas.Species.GetValueOrDefault(Species(p));
                string name=string.IsNullOrWhiteSpace(p.NickName)?c?.Name??row.Name:row.Name;
                var body=Col(PalHead(c,name+"   "+Sex(p.Gender),row.Where),Note($"Lv {p.Level}    ·    {Stars(p)} ★    ·    IVs {string.Join(" / ",Ivs(p))}    ·    {x.Copies} copies    ·    {x.Clones} matching",Ink));
                if(row.Skills.Length>0)body.Add(Note(row.Skills,x.Valuable.Length>0?Lilac:Ink));
                if(x.Valuable.Length>0)body.Add(Note("Valuable   "+string.Join("   /   ",x.Valuable),Gold));
                body.Add(Note(x.Reasons.Length>0?"Protect   ·   "+string.Join(", ",x.Reasons):"Review for condensation",x.Reasons.Length>0?Blue:Mint));
                var pin=Small(desk.Keep.Contains(k)?"Unpin":"Pin",()=>{if(!desk.Keep.Remove(k))desk.Keep.Add(k);PersistDesk();Draw();});
                pin.IsEnabled=k!="";
                body.Add(Buttons(pin,Small("Find Pal",()=>FindOwned(p)),Small("Upgrades",()=>GoUpgrade(p)),WikiButton(SpeciesWiki(p.Pal))));
                right.Add(Block(body));
            }
        }
        paint[BoxTab]=Draw;
        if(q.Length>0)input.Text=atlas.Species[warehouseFocus].Name;
        return WorkPanel(left,scroll,291);
    }
}

