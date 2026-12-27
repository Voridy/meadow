#if MEADOW_QA
using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using PalCalc.Model;
using PalCalc.Solver.PalReference;

namespace Meadow;
internal partial class Planner {
    const string SiteRoot="https://palworld.wiki.gg/";
    static IEnumerable<DependencyObject> WikiControls(DependencyObject root){
        yield return root;
        for(int i=0;i<VisualTreeHelper.GetChildrenCount(root);i++)
            foreach(var elem in WikiControls(VisualTreeHelper.GetChild(root,i)))yield return elem;
    }
    Button TapWiki(string name,string expected){
        host.UpdateLayout();
        var b=WikiControls(views[activeTab]).OfType<Button>().FirstOrDefault(x=>
            x.Content is StackPanel sp&&sp.Children[0] is TextBlock t&&t.Text==name)
            ??throw new Exception("Wiki action missing on tab "+activeTab+" for "+name);
        wikiRequest=null;
        b.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        if(!b.IsEnabled||wikiRequest?.FileName!=expected||!wikiRequest.UseShellExecute||wikiRequest.Verb!="open"||
            wikiRequest.Arguments!=""||wikiRequest.ArgumentList.Count!=0)
            throw new Exception("Unexpected browser request for "+name+" on "+activeTab+" "+wikiRequest?.FileName);
        return b;
    }
    void CheckWikiLinks(Action<bool,string> check,FieldCard entry,Action<string> shot){
        bool Safe(WikiLink link)=>Uri.TryCreate(link.Url,UriKind.Absolute,out var u)&&u.Scheme=="https"&&
            u.Host=="palworld.wiki.gg"&&u.IsDefaultPort&&u.UserInfo==""&&u.Fragment=="";
        var targets=atlas.Pals.Concat(atlas.Items).Concat(atlas.Skills).Concat(atlas.Reading).Select(WikiLink.For).ToArray();
        check(targets.All(Safe)&&targets.Length>=3500,"Every catalog and handbook target uses the HTTPS wiki origin");
        check(new[]{"file:///C:/Windows","//other.invalid/","javascript:alert(1)","../","%23","?x&go=1","..","a\\b"}.All(x=>
            Safe(WikiLink.Page(x))&&WikiLink.Page(x).Url.StartsWith(SiteRoot+"wiki/Special:Search?search=")),"Unsafe titles stay inside wiki searches");
        check(WikiLink.Search("A+B #1 & C?").Url==SiteRoot+"wiki/Special:Search?search=A%2BB%20%231%20%26%20C%3F&fulltext=1",
            "Wiki search escapes punctuation as one query");
        check(WikiLink.Revision(WikiPages.Article("Test","Letter","12&url=file:bad"))==null&&
            WikiLink.Revision(new FieldCard{Section="Wiki",Name="Test",Links=["https://other.invalid/wiki/Test?oldid=12"]})==null,
            "Only matching wiki revisions with positive numeric IDs are offered");
        check(new[]{"Bases","My pins","Base storage","Coordinate"}.All(x=>LocationWiki(atlas,new Spot{Kind=x,Name="Private"})==null),
            "Private map labels and coordinates have no external action");
        check(LocationWiki(atlas,atlas.Habitat["MimicDog"].First()).Url==SiteRoot+"wiki/Mimog","Habitat uses species name");
        check(WikiLink.For(atlas.Species["ChickenPal_Gold"]).Url==SiteRoot+"wiki/Chikipi"&&
            WikiLink.For(atlas.Species["PlantSlime_Flower"]).Url==SiteRoot+"wiki/Gumoss","Special variants open parent species");
        Go(Wiki,"");
        TapWiki("Wiki home",SiteRoot);
        Go(Wiki,"no-match #42 +");
        TapWiki("Search wiki",SiteRoot+"wiki/Special:Search?search=no-match%20%2342%20%2B&fulltext=1");
        check(activeTab==Wiki&&searches[Wiki].Text=="no-match #42 +","Wiki remains usable with zero local matches");
        Go(Discover,"Wixen Noct");
        var link=TapWiki("View on Wiki",SiteRoot+"wiki/Wixen_Noct");
        ((MenuItem)link.ContextMenu.Items[1]).RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
        check(wikiRequest.FileName==SiteRoot+"wiki/Special:Search?search=Wixen%20Noct&fulltext=1","Card offers a full-text fallback");
        Open(atlas.Species["FoxMage_Dark"]);
        TapWiki("View on Wiki",SiteRoot+"wiki/Wixen_Noct");
        check(activeTab==Dex&&searches[Dex].Text=="Wixen Noct","Palpedia browser action preserves selection");
        Open(atlas.Goods["DogCoin"]);
        TapWiki("View on Wiki",SiteRoot+"wiki/Special:Search?search=Dog%20Coin&go=Go");
        check(activeTab==Items,"Item lookup uses MediaWiki article matching");
        Open(atlas.Skills.First(s=>s.Name=="Dark Laser"));
        TapWiki("View on Wiki",SiteRoot+"wiki/Special:Search?search=Dark%20Laser&go=Go");
        Open(atlas.Guides.Single(c=>c.Name=="Breeding supplies"));
        TapWiki("View on Wiki",SiteRoot+"wiki/Breeding");
        check(activeTab==Wiki,"Skill and guide buttons resolve to game topics");
        articles.Add(entry);
        try{
            Open(entry);shot("wiki-article");
            TapWiki("View on Wiki",SiteRoot+"wiki/Test_Two");
            TapWiki("View saved revision",SiteRoot+"wiki/Special:PermanentLink/7");
            check(activeTab==Wiki&&searches[Wiki].Text==entry.Name,"Imported article opens latest or exact revision and retains text");
        }finally{articles.Remove(entry);Go(Wiki,"");}
    }
    string TapWikiMenu(ContextMenu menu){
        wikiRequest=null;
        menu.Items.OfType<MenuItem>().Single(i=>i.Header as string=="View on Wiki").RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
        return wikiRequest?.FileName;
    }
    void CheckFinderWiki(Action<bool,string> check,PalInstance pal,ContextMenu menu){
        string url=SpeciesWiki(pal.Pal).Url;
        TapWiki("View on Wiki",url);
        var finderMenu=WikiControls(views[Finder]).OfType<Border>().First(b=>b.ContextMenu!=null).ContextMenu;
        check(TapWikiMenu(finderMenu)==url&&TapWikiMenu(menu)==url&&expanded==pal&&matches.Count==1,
            "Finder detail and both menus keep the individual selected and use only its species");
    }
    void CheckTreeWiki(Action<bool,string> check,IPalReference child){
        var before=activeTab;
        check(TapWikiMenu(TreeActions(child))==SpeciesWiki(child.Pal).Url&&activeTab==before,
            "A planned breeding result has a wiki action without a tab switch");
    }
}
#endif
