using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Input;
using System.Windows.Threading;
using System.ComponentModel;
using System.IO;
using PalCalc.Model;
using PalCalc.UI.ViewModel;
using PalCalc.UI.ViewModel.Mapped;
using PalCalc.UI.ViewModel.SaveSelection;
using PalCalc.UI.ViewModel.Solver;
using PalCalc.UI.View.Main;
using PalCalc.UI;
using static Meadow.UI;

namespace Meadow;
internal partial class Planner:Screen {
    readonly Grid layer=new(),main=new(),overlay=new();
    readonly DockPanel rail=new();
    readonly PalTargetListViewModel list;
    readonly SolverControlsViewModel controls;
    readonly SaveGameViewModel save;
    PalSourceViewModel src=>list.SourcePals;
    PalTargetViewModel target=>Get<PalTargetViewModel>(vm,"PalTarget");
    PalSpecifierViewModel spec=>target?.CurrentPalSpecifier;
    PalSpecifierPassiveSkillCollectionViewModel req=>spec.RequiredPassives;
    BreedingResultListViewModel results=>spec?.CurrentResults;
    bool busy=>controls.CurrentJob?.IsActive==true;
    List<PalInstance> owned;
    List<PlayerSourceTreeNodeViewModel> players=>src.PlayerSources.RootNodes.SelectMany(g=>g.Children).OfType<PlayerSourceTreeNodeViewModel>().ToList();
    string mode="Target",drop="",query="";
    int sourceFilter;
    bool byTime,dirty,queued;
    object observedSpec;
    SolverJobViewModel watched;
    Button playersBtn,optionsBtn;
    TextBlock world;
    readonly Dictionary<string,int> counts=new();
    public Planner(UserControl page):base(page){
        list=Get<PalTargetListViewModel>(vm,"PalTargetList");
        controls=Get<SolverControlsViewModel>(vm,"SolverControls");
        save=Get<SaveGameViewModel>(vm,"OpenedSave");
        // The separate installation remembers edits. Only supply our two planner inputs on the first run.
        if(!File.Exists("meadow.defaults")){
            controls.MaxWildPals=0;controls.AllowSpecialCakesForPassives=true;
            Meadow.DiskBudget.TrySave("meadow.defaults","Owned Pals and Special Cake enabled on first use.");
        }
        byTime=File.Exists("meadow.order") && File.ReadAllText("meadow.order")=="time";
        world=T(save.CombinedLabel.Value,14,Ink,true);world.MaxWidth=285;world.Tip(save.Value.BasePath);
        var worldBlock=new DockPanel();
        var back=worldBlock.Place(IconBtn("\uE72B","Change world",null),Dock.Left);
        back.Command=Get<ICommand>(Get<object>(vm,"SaveOperations"),"NavigateSaveSelectionPageCommand");
        // The command owns its enable state and should execute only once.

        worldBlock.Add(world);worldBlock.MinWidth=0;
        playersBtn=Btn("Players  ▾",()=>Dropdown("Players"));optionsBtn=Btn("Settings  ▾",()=>Dropdown("Settings"));
        var controlsRow=Row(playersBtn,optionsBtn.Sp(7),IconBtn("\uE712","More tools",()=>Dropdown("Tools")).Sp(7));
        root.Add(layer);
        RestorePlayers();
        var bar=new DockPanel{Height=52};bar.Place(controlsRow.Sp(8,0,13),Dock.Right);bar.Add(worldBlock.Sp(13));
        world.MaxWidth=165;world.Margin=new Thickness(8,0,2,0);
        Workspace(bar,BuildSaveBar(),PerformanceBar());
        overlay.Background=B("#9906121A"); overlay.Visibility=Visibility.Collapsed;
        overlay.MouseLeftButtonDown+=(s,e)=>{if(e.OriginalSource==overlay)CloseDrop();};
        layer.Add(overlay);
        host.PreviewKeyDown+=(s,e)=>{if(host.Content!=root)return;
            if(e.Key==Key.F5 && drop=="" && live!=null){RequestRead(true);e.Handled=true;}
            if(e.Key==Key.Escape && drop!=""){ CloseDrop();e.Handled=true; }
            if(e.Key==Key.Enter && Keyboard.Modifiers==ModifierKeys.Control && drop=="" && !busy && activeTab==Breeding){Run();e.Handled=true;}
        };
        ((INotifyPropertyChanged)vm).PropertyChanged+=(s,e)=>{if(e.PropertyName=="PalTarget"||e.PropertyName=="ShowNoResultsNotice")QueueUpdate();};
        src.PropertyChanged+=(s,e)=>{if(e.PropertyName=="AvailablePals"){donorIndex=null;owned=null;toolsDirty=true;dirty=results!=null;QueueUpdate();}};
        controls.PropertyChanged+=(s,e)=>{
            if(e.PropertyName is "MaxBreedingSteps" or "UseGenderReversers" or "BannedBredPals" or "BannedSurgeryPassives" or "MaxGoldCost" or "BannedWildPals"){
                donorIndex=null;QueueUpdate();if(activeTab>=BoxTab)Later(Repaint);
            }
            if(e.PropertyName=="CurrentJob"||e.PropertyName=="CanCancelSolver"||e.PropertyName=="AllowSpecialCakesForPassives"||e.PropertyName=="MaxWildPals")QueueUpdate();};
        Refresh();
#if MEADOW_QA
        if(Entry.testing)After(650,RunQA);
#endif
        
    }
    void QueueUpdate(){
        if(queued)return;queued=true;
        Later(()=>{queued=false;if(host.IsLoaded && host.Content==root) Refresh();});
    }
    void Reload(){
        if(busy)return;
        var old=spec;
        Do(save,"ReloadSaveCommand");owned=null;
        Later(()=>{
            if(spec!=old && old?.TargetPal!=null && spec!=null){
                spec.TargetPal=old.TargetPal;req.CopyFrom(old.RequiredPassives);spec.OptionalPassives.CopyFrom(old.OptionalPassives);
                spec.RequiredAttacks.CopyFrom(old.RequiredAttacks);spec.RequiredGender=old.RequiredGender;
                spec.MinIv_HP=old.MinIv_HP;spec.MinIv_Attack=old.MinIv_Attack;spec.MinIv_Defense=old.MinIv_Defense;
            }
            dirty=results!=null;Refresh();
        });
    }
    void Inventory(){
        donorIndex=null;owned=src.AvailablePals.ToList();counts.Clear();
        foreach(var p in owned)foreach(var skill in p.PassiveSkills??new())counts[skill.InternalName]=counts.GetValueOrDefault(skill.InternalName)+1;
    }
    void Switch(string to){mode=to;query="";Refresh();}
    protected override void Refresh(){
        if(spec==null){Later(()=>{if(spec!=null)Refresh();});return;}
        if(owned==null)Inventory();
        UpdateTools();
        if(spec!=observedSpec){
            observedSpec=spec;dirty=false;if(spec.TargetPal==null)completed=false;
            if(results!=null||busy){mode="Route";query="";}else{mode="Target";query="";}
        }
        if(controls.CurrentJob!=watched){
            if(watched!=null)watched.PropertyChanged-=JobChanged;
            watched=controls.CurrentJob;
            if(watched!=null)watched.PropertyChanged+=JobChanged;
        }
        var active=players.Where(x=>x.IsChecked==true).ToList();
        var title=players.Count==0?"Players":active.Count==1?active[0].Label.Value:active.Count+" players";
        var who=T(title+"   ▾",13,Ink,true);who.MaxWidth=132;playersBtn.Content=who;
        playersBtn.IsEnabled=!busy;
        tabs.ToolTip=activeTab!=Breeding&&busy?"Breeding search running in the background":null;
        Sidebar();main.Children.Clear();
        if(busy){if(drop=="Settings"){drop="";overlay.Children.Clear();overlay.Visibility=Visibility.Collapsed;}Progress();return;}
        if(spec.TargetPal!=null && (results!=null || completed))Route();else Empty();
    }
    void JobChanged(object s,PropertyChangedEventArgs e){if(e.PropertyName=="CurrentState"||e.PropertyName=="IsActive")QueueUpdate();}
    bool CanRun=>controls.CanRunSolver&&(owned.Count>0||controls.MaxWildPals>0)&&spec.TargetPal is {} goal&&
        !PassiveCatalog.NoEgg.Contains(goal.ModelObject.InternalName)&&req.AsEnumerable().All(x=>
            Source(goal.ModelObject.InternalName,x.ModelObject.Name).Legal);
    void New(){
        handoff=null;
        if(list.SelectedTarget!=PalSpecifierViewModel.New)list.SelectedTarget=PalSpecifierViewModel.New;
        else if(!busy){spec.TargetPal=null;req.CopyFrom(new());spec.OptionalPassives.CopyFrom(new());spec.RequiredAttacks.CopyFrom(new());spec.RequiredGender=PalGenderViewModel.Wildcard;spec.MinIv_HP=spec.MinIv_Attack=spec.MinIv_Defense=0;}
        completed=false;dirty=false; Switch("Target");
    }
    void Run(){if(!goalSolving&&!WaitingForStock)RunWith(null);}
    void RunWith(PalCalc.Solver.MeadowRunPolicy policy){
        if(!CanRun || busy || spec.TargetPal==null)return;
        mode="Route"; completed=true;dirty=false;query="";
        var context=ActiveHandoff();
        policy??=SurgeryPolicy(StockForBreeding(),1,false);
        void Start()=>Do(controls,"RunSolverCommand");
        if(policy!=null)policy.Capture(Start);else Start();
        RememberHandoff(context);
        QueueUpdate();
    }
    void Toggle(PassiveSkillViewModel passive){
        var selected=req.AsEnumerable().ToList();
        if(!selected.Remove(passive)){if(selected.Count>=4)return; selected.Add(passive);query="";}
        req.CopyFrom(new PalSpecifierPassiveSkillCollectionViewModel(selected.Select(p=>p.ModelObject)));
        dirty=results!=null;completed=false;Refresh();
    }
    void Pick(PalViewModel p){
        handoff=null;completed=false;spec.TargetPal=p;dirty=results!=null;mode="Skills";query=""; Refresh();
    }
    void Progress(){
        var job=controls.CurrentJob;
        var stack=Col(Img(spec.TargetPal.Icon,91).At(HorizontalAlignment.Center),T("Planning for "+spec.TargetPal.Name.Value,22,Ink,true).At(HorizontalAlignment.Center).Sp(0,14,0,22));
        foreach(string k in new[]{"Solver","Step"}){
            stack.Add(T("",13,Dim,false,true).Bind(TextBlock.TextProperty,k+"StatusMessage.Value",job).Sp(0,7,0,7));
            stack.Add(new ProgressBar{Height=6,Minimum=0,Maximum=100,Foreground=B(k=="Step"?Blue:Mint),Background=B(Line)}.Bind(ProgressBar.ValueProperty,k+"Progress",job));
        }
        compactStats=stack.Add(T("",12,Mint,false,true).Sp(0,12));
        stack.MaxWidth=480;stack.VerticalAlignment=VerticalAlignment.Center;
        main.Add(stack);
    }
}

