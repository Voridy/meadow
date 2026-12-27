using System;
using System.Linq;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Threading;
using PalCalc.Model;
using PalCalc.SaveReader;
using PalCalc.SaveReader.SaveFile;
using PalCalc.UI.Model;
using PalCalc.UI.ViewModel.Mapped;
using static Meadow.UI;

namespace Meadow;

internal static class ImportView
{
    internal static CheckBox Remember(string path)
    {
        var prefs=ImportOptions.Current;
        var check=new CheckBox{Content=T("Reopen last import on startup",13),IsChecked=prefs.Remember,VerticalContentAlignment=VerticalAlignment.Center,VerticalAlignment=VerticalAlignment.Center};
        check.Click+=(s,e)=>{prefs.Remember=check.IsChecked==true;prefs.Store(path);};
        return check;
    }
}

internal partial class Planner
{
    readonly DispatcherTimer saveTimer=new(){Interval=TimeSpan.FromSeconds(1)};
    readonly CancellationTokenSource closing=new();
    readonly ImportOptions prefs=ImportOptions.Current;
    TextBlock saveStatus;
    Button autoButton,manualButton;
    CachedSaveGame live;
    IncrementalSaveParts parts;
    string readDetails="F5 reads the entire save again.";
    DateTime nextRead;
    string lastStamp,lastMessage="Imported";
    bool reading,waiting,forceRead;
    bool solverInUse=>busy || Get<System.Collections.ICollection>(Get<object>(vm,"SolverQueue"),"QueuedItems").Count!=0;
    string folder=>save.Value.BasePath;
    FrameworkElement BuildSaveBar()
    {
        var bar=new DockPanel();
        if(save.Value is not StandardSaveGame)
        {
            bar.Add(Btn("Reload world",Reload));
            return bar;
        }
        live=save.CachedValue;
        if(live==null)return bar;
        prefs.Store(folder);
        manualButton=bar.Place(Btn("Refresh Level.sav",()=>RequestRead(true),Mint,null,12,33).Tip("F5   ·   Read this import again"),Dock.Left);
        autoButton=bar.Place(Btn("",()=>Dropdown("Save refresh"),Card,Line,10,33).Sp(7,0,10),Dock.Left);
        saveStatus=bar.Add(T("",12,Dim));
        ScheduleRead();
        saveTimer.Tick+=(s,e)=>TickSave();
        host.Unloaded+=(s,e)=>{saveTimer.Stop();closing.Cancel();};
        saveTimer.Start();
        return bar;
    }
    void ScheduleRead()
    {
        nextRead=DateTime.UtcNow.AddSeconds(prefs.Seconds);
        autoButton.Content=prefs.Auto?"Auto · "+prefs.Seconds+"s  ▾":"Auto · Off  ▾";
        ShowRead();
    }
    void ShowRead()
    {
        string message=reading?"Reading save…":waiting?"Refresh queued":lastMessage;
        if(!reading && !waiting && prefs.Auto)message+="  ·  "+Math.Max(0,(int)Math.Ceiling((nextRead-DateTime.UtcNow).TotalSeconds))+"s";
        saveStatus.Text=message;
        saveStatus.ToolTip=message+"\n"+readDetails+"\n"+folder;
        manualButton.IsEnabled=!reading && !waiting;
    }
    void TickSave()
    {
        if(closing.IsCancellationRequested || host.Content!=root)return;
        if(waiting || (prefs.Auto && DateTime.UtcNow>=nextRead))RequestRead(false);
        ShowRead();
    }
    void RequestRead(bool manual)
    {
        if(live==null || reading || closing.IsCancellationRequested)return;
        forceRead|=manual;
        if(solverInUse || drop!=""){waiting=true;ShowRead();return;}
        waiting=false;
        _=ReadSaveAsync(forceRead);
        forceRead=false;
    }
    async Task ReadSaveAsync(bool manual)
    {
        reading=true;ShowRead();
        try
        {
            var game=save.Value;
            if(manual&&game is StandardSaveGame standard)standard.InvalidatePlayerDiscovery();
            var db=PalDB.LoadEmbedded();
            var settings=GameSettingsViewModel.Load(game).ModelObject;
            var loc=save.Parent.SourceLocation;
            string Probe()
            {
                var related=game.LevelMeta.FilePaths.Concat(game.Players.SelectMany(x=>
                    x.FilePaths.Concat(x.DimensionalPalStorageSaveFile?.FilePaths??Array.Empty<string>())));
                if(loc?.GlobalPalStorage?.Exists==true)related=related.Concat(loc.GlobalPalStorage.FilePaths);
                return StableImport.Fingerprint(game.Level.FilePaths,related);
            }
            var pending=new IncrementalSaveParts(manual?null:parts);
            var (data,stamp)=await StableImport.Read(Probe,()=>CachedSaveGame.ReadSnapshot(loc,game,db,settings,pending),manual?null:lastStamp,closing.Token);
            if(closing.IsCancellationRequested)return;
            if(solverInUse || drop!="" || host.Content!=root){waiting=true;forceRead|=manual;return;}
            if(data!=null)
            {
                if(data.OwnedPals==null || data.Bases==null || data.PalContainers==null || data.Guilds==null || data.Players==null ||
                    (live.OwnedPals.Count>0 && data.OwnedPals.Count==0) || (live.Players.Count>0 && data.Players.Count==0))
                    throw new InvalidDataException("The new roster looks incomplete.");
                int reused=manual?0:RosterDelta.Reuse(live.OwnedPals,data.OwnedPals);
                _=data.PlayersById;
                _=data.GuildsByContainerId;
                var apply=src.PrepareRefresh(data);
                int before=live.OwnedPals.Count;
                live.CopyFrom(data);
                if(manual)PalCalc.UI.ViewModel.Solver.SolverJobViewModel.Session.Clear();
                pending.Commit();parts=pending;
                readDetails=$"Last read · {parts.Parsed} save components parsed · {parts.Reused} reused · {reused:N0} unchanged Pals reused";
                apply();
                selectedScope=null;
                toolsDirty=true;
                owned=null;
                dirty=results!=null;
                save.HasChanges=false;
                world.Text=live.WorldName+"  ·  Day "+live.InGameDay;
                lastMessage=$"{DateTime.Now:HH:mm:ss}  ·  {live.OwnedPals.Count:N0} Pals ({live.OwnedPals.Count-before:+#;-#;0})";
                QueueUpdate();
            }
            else lastMessage=$"Unchanged  ·  {DateTime.Now:HH:mm:ss}";
            lastStamp=stamp;
        }
        catch(OperationCanceledException) when(closing.IsCancellationRequested){}
        catch(Exception ex){lastMessage="Refresh failed · "+ex.Message;lastStamp=null;}
        finally
        {
            reading=false;
            if(!closing.IsCancellationRequested)ScheduleRead();
        }
    }
    FrameworkElement RefreshOptions()
    {
        var pane=Col();
        pane.Add(T("Current import",13,Mint,true));
        pane.Add(T(folder,13,Dim,false,true).Sp(0,4,0,15));
        pane.Add(ImportView.Remember(folder).Sp(0,0,0,15));
        var auto=pane.Add(new CheckBox{Content=T("Check for changes automatically",13),IsChecked=prefs.Auto,VerticalContentAlignment=VerticalAlignment.Center});
        auto.Click+=(s,e)=>{prefs.Auto=auto.IsChecked==true;if(!prefs.Auto&&!forceRead)waiting=false;prefs.Store(folder);ScheduleRead();};
        pane.Add(T("Interval in seconds   ·   5 to 86,400",13,Dim).Sp(0,17,0,6));
        var field=new TextBox{Text=prefs.Seconds.ToString(),Width=94,Height=34,VerticalContentAlignment=VerticalAlignment.Center,Padding=new Thickness(9,0,3,0),Background=B(Bg),Foreground=B(Ink),BorderBrush=B(Line)};
        void Apply(){
            if(int.TryParse(field.Text,out int seconds)&&seconds!=prefs.Seconds){prefs.Seconds=seconds;prefs.Store(folder);ScheduleRead();}
            field.Text=prefs.Seconds.ToString();
        }
        field.LostKeyboardFocus+=(s,e)=>Apply();
        field.KeyDown+=(s,e)=>{if(e.Key==Key.Enter){Apply();e.Handled=true;}};
        pane.Add(Row(field,Btn("Apply",Apply,Card,Line,13,34).Sp(7),Btn("1 min",()=>{field.Text="60";Apply();},Card,Line,11,34).Sp(7),Btn("5 min",()=>{field.Text="300";Apply();},Card,Line,11,34).Sp(7)));
        pane.Add(T("F5 rereads all files. After the first read, automatic checks verify file contents and reuse unchanged files and Pal records. Hover over the save status for details. Refresh waits for searches and open menus. Rerun a plan to use its updated roster.",13,Dim,false,true).Sp(0,14));
        return pane;
    }
}
