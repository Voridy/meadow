using System;
using System.Linq;
using System.Windows;
using System.Windows.Input;
using System.Windows.Controls;
using System.Windows.Media;
using PalCalc.Model;
using PalCalc.Solver.PalReference;
using PalCalc.UI.ViewModel.GraphSharp;
using static Meadow.UI;
namespace Meadow;
internal partial class Planner {
    void FindOwned(PalInstance record){
        UpdateTools();ResetFilters(false);
        // Slot reuse and identical IVs are common. A duplicate ID is ambiguous, even within one player's roster.
        var hits=roster.Where(x=>x.Pal.Equals(record)).Take(2).ToArray();
        if(hits.Length==1)expanded=exactPal=hits[0].Pal;
        else missingExact=true;
        FilterRoster();SelectPage(Finder);
    }
    void FindSpecies(Pal species){
        ResetFilters(false);
        suspendFinder=true;nameFilter.Text=PalCalc.UI.ViewModel.Mapped.PalViewModel.Make(species).Name.Value;suspendFinder=false;
        FilterRoster();SelectPage(Finder);
    }
    ContextMenu TreeActions(IPalReference reference){
        var menu=new ContextMenu();
        while(reference is SurgeryTablePalReference table)reference=table.Input;
        void ActionFor(string text,Action click){
            var item=new MenuItem{Header=text};item.Click+=(s,e)=>click();menu.Items.Add(item);
        }
        if(reference is OwnedPalReference ownedRef){
            ActionFor("Find Pal",()=>FindOwned(ownedRef.UnderlyingInstance));
            ActionFor("Plan upgrades",()=>GoUpgrade(ownedRef.UnderlyingInstance));
        }
        else if(reference is CompositeOwnedPalReference pair){
            ActionFor("Find Pal  ·  Male",()=>FindOwned(pair.Male.UnderlyingInstance));
            ActionFor("Find Pal  ·  Female",()=>FindOwned(pair.Female.UnderlyingInstance));
        }else ActionFor("Find Pal  ·  Search species",()=>FindSpecies(reference.Pal));
        ActionFor("View on Wiki",()=>VisitWiki(SpeciesWiki(reference.Pal)));
        return menu;
    }
    void DetailActions(FrameworkElement tree){
        tree.PreviewMouseRightButtonUp+=(s,e)=>{
            var obj=e.OriginalSource as DependencyObject;
            while(obj!=null&&obj!=tree){
                if(obj is FrameworkElement el && el.DataContext is StandardBreedingTreeNodeViewModel n){
                    var menu=TreeActions(n.Value.PalRef);
                    menu.PlacementTarget=el;menu.IsOpen=true;e.Handled=true;return;
                }
                obj=obj is Visual?VisualTreeHelper.GetParent(obj):LogicalTreeHelper.GetParent(obj);
            }
        };
    }
}
