using System;
using System.Diagnostics;
using System.Globalization;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using PalCalc.Model;
using static Meadow.UI;

namespace Meadow;

// Imported cards and save fields can contain arbitrary strings. Build every launch
// from a fixed origin and escaped text, including links to historical revisions.
internal sealed class WikiLink {
    const string Site="https://palworld.wiki.gg/";
    internal readonly string Url,Topic;
    WikiLink(string path,string topic){Url=Site+path;Topic=topic;}
    internal static readonly WikiLink Home=new("","Palworld Wiki");
    internal static WikiLink Search(string text,bool tryArticle=false){
        var query=text?.Trim()??"";
        if(query.Length==0)return Home;
        if(query.Length>512)query=query[..(char.IsHighSurrogate(query[511])?511:512)];
        return new("wiki/Special:Search?search="+Uri.EscapeDataString(query)+(tryArticle?"&go=Go":"&fulltext=1"),query);
    }
    internal static WikiLink Page(string name){
        var title=name?.Trim()??"";
        if(title.Length is 0 or >255 || title is "." or ".." || title.Any(char.IsControl)
            || title.IndexOfAny([':', '/', '\\', '?', '#', '%'])>=0)return Search(title,true);
        return new("wiki/"+Uri.EscapeDataString(title.Replace(' ','_')),title);
    }
    internal static WikiLink Revision(FieldCard article){
        if(article.Section!="Wiki")return null;
        if(article.Name.Length>255)return null;
        string prefix=Site+"wiki/"+Uri.EscapeDataString(article.Name.Replace(' ','_'))+"?oldid=";
        foreach(var source in article.Links){
            if(source.StartsWith(prefix,StringComparison.Ordinal)&&
                long.TryParse(source.AsSpan(prefix.Length),NumberStyles.None,CultureInfo.InvariantCulture,out var id)&&id>0)
                return new("wiki/Special:PermanentLink/"+id.ToString(CultureInfo.InvariantCulture),article.Name+" (revision "+id+")");
        }
        return null;
    }
    internal static WikiLink Species(string id,string name)=>Page(id switch{
        "ChickenPal_Gold"=>"Chikipi","PlantSlime_Flower"=>"Gumoss",_=>name
    });
    internal static WikiLink For(FieldCard c){
        if(c.Section=="Pals")return Species(c.Id,c.Name);
        if(c.Section=="Wiki")return Page(c.Name);
        // Local guide headings describe Meadow workflows. Use the underlying game topic.
        if(c.Section=="Guide")return c.Group switch{
            "Work reference"=>Page("Working"),
            "Chest tables"=>Page("Treasure Chest"),
            "Expedition"=>Page("Pal Expedition Station"),
            "Workshop" when c.Name.EndsWith(" recipes",StringComparison.Ordinal)=>Search(c.Name[..^8],true),
            "Progress reference"=>Search(c.Name.Split("  ",2)[0],true),
            _=>c.Name switch{
                "Golden Eggs and storage"=>Page("Golden Egg"),
                "Base maps and floors"=>Page("Bases"),
                "Crafting a large order" or "Calibrating a production line"=>Page("Working"),
                "Picking a route objective" or "Fast travel and coordinates"=>Page("Fast Travel"),
                "Managing the offline library" or "How to read the field guide"=>Home,
                "Bounty circuits"=>Page("Successful Bounty Token"),
                "Mimog and Dog Coins"=>Page("Mimog"),
                "Treasure chests"=>Page("Treasure Chest"),
                "World Tree relics"=>Page("World Tree"),
                "Flour and the mill"=>Page("Mill"),
                "Breeding supplies" or "Reading a breeding path"=>Page("Breeding"),
                "Medicine and sanitation"=>Page("Clinic"),
                "Night shift and SAN"=>Page("Sanity"),
                "Storage and transport"=>Search("Transporting",true),
                "Passive skills and implants"=>Page("Passive Skills"),
                "Eggs and unusual variants"=>Page("Pal Eggs"),
                "Souls and condensation"=>Page("Pal Soul"),
                _=>Search(c.Name,true)
            }
        };
        // Let MediaWiki try the article first and show results if the name differs.
        return Search(c.Name,true);
    }
    internal ProcessStartInfo Request()=>new(Url){UseShellExecute=true,Verb="open"};
}

internal partial class Planner {
    WikiLink SpeciesWiki(Pal species){
        if(atlas!=null&&atlas.Species.TryGetValue(species.InternalName,out var c))return WikiLink.For(c);
        return WikiLink.Species(species.InternalName,species.Name);
    }
    static WikiLink LocationWiki(FieldData db,Spot spot){
        if(spot.Kind is "My pins" or "Bases" or "Base storage" or "Coordinate")return null;
        if(!string.IsNullOrEmpty(spot.Pal)&&db.Species.TryGetValue(spot.Pal,out var pal))return WikiLink.For(pal);
        return spot.Kind switch{
            "Chest"=>WikiLink.Page("Treasure Chest"),"Egg"=>WikiLink.Page("Pal Eggs"),
            "Bounty Targets"=>WikiLink.Page("Successful Bounty Token"),
            _=>WikiLink.Search(spot.Name,true)
        };
    }
#if MEADOW_QA
    ProcessStartInfo wikiRequest;
#endif
    void VisitWiki(WikiLink link){
        var request=link.Request();
#if MEADOW_QA
        if(Entry.testing){wikiRequest=request;return;}
#endif
        try{Process.Start(request)?.Dispose();}
        catch(Exception ex) when(ex is System.ComponentModel.Win32Exception or InvalidOperationException or NotSupportedException or UnauthorizedAccessException){
            if(MessageBox.Show("Windows couldn't open the default browser. Copy the link instead?\n\n"+link.Url,
                "Palworld Wiki",MessageBoxButton.YesNo,MessageBoxImage.Information)==MessageBoxResult.Yes)CopyWiki(link);
        }
    }
    static void CopyWiki(WikiLink link){
        try{Clipboard.SetText(link.Url);}
        catch(System.Runtime.InteropServices.ExternalException){MessageBox.Show("The clipboard is busy. Please try again.","Palworld Wiki");}
    }
    Button WikiButton(FieldCard c)=>WikiButton(WikiLink.For(c));
    Button WikiButton(WikiLink link,string caption="View on Wiki"){
        var content=Row(T(caption,13.5,Blue,true),I("\uE8A7",12,Blue).Sp(7));
        var b=Btn(content,()=>VisitWiki(link),"#152F43","#2D5271",10,32).Sp(0,0,6,6)
            .Tip(caption+" in your default browser\n"+link.Topic+"\n"+link.Url);
        var menu=new ContextMenu();
        var copy=new MenuItem{Header="Copy wiki link"};
        copy.Click+=(s,e)=>CopyWiki(link);menu.Items.Add(copy);
        if(link!=WikiLink.Home){
            var search=new MenuItem{Header="Search wiki for this topic"};
            search.Click+=(s,e)=>VisitWiki(WikiLink.Search(link.Topic));menu.Items.Add(search);
        }
        b.ContextMenu=menu;
        return b;
    }
}
