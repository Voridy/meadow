using System;
using System.IO;
using System.Diagnostics;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using PalCalc.Solver.Processing;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Threading;
using PalCalc.UI.ViewModel.Solver;
using static Meadow.UI;

namespace Meadow;

#if !MEADOW_PORTABLE
internal sealed class PerformanceOptions
{
    const string FileName="data/meadow-performance.json";
    internal static PerformanceOptions Current {get;}=Load();
    public int DiskMiB {get;set;}=512;
    public SearchStyle Mode {get;set;}=SearchStyle.Full;
    public ComputeMode Compute {get;set;}=ComputeMode.Cpu;
    public int RamMiB {get;set;}=1024;
    public bool LowPriority {get;set;}
    public bool GamingWhenPlaying {get;set;}
    public bool Initialized {get;set;}
    internal static PerformanceOptions Load()
    {
        try{if(File.Exists(FileName))return JsonSerializer.Deserialize<PerformanceOptions>(File.ReadAllText(FileName))??new();}
        catch(Exception ex) when(ex is IOException or UnauthorizedAccessException or JsonException){}
        return new();
    }
    internal void Apply()
    {
        if(!Enum.IsDefined(Mode))Mode=SearchStyle.Full;
        if(!Enum.IsDefined(Compute))Compute=ComputeMode.Cpu;
        SolverJobViewModel.SearchMode=Mode;
        SolverJobViewModel.Compute=Compute;
        DiskMiB=Math.Clamp(DiskMiB,0,2048);
        SolverJobViewModel.Session.Disk.Configure(Path.Combine(AppContext.BaseDirectory,"cache","routes-v6"),DiskMiB,DiskBudget.WriteBytes);
        RamMiB=Math.Clamp(RamMiB,0,32768);
        SolverJobViewModel.Session.LimitMiB=RamMiB;
        SolverJobViewModel.SearchPriority=LowPriority?ThreadPriority.Lowest:ThreadPriority.BelowNormal;
        Initialized=true;
        DiskBudget.TrySave(FileName,JsonSerializer.Serialize(this));
    }
    internal int Workers(int requested)
    {
        if(!GamingWhenPlaying || requested is >0 and <=8)return requested;
        // Inspect local process names only when opted in, once per request.
        try
        {
            foreach(string name in new[]{"Palworld-Win64-Shipping","Palworld-WinGDK-Shipping","Palworld"})
            {
                var found=Process.GetProcessesByName(name);
                foreach(var process in found)process.Dispose();
                if(found.Length>0)return 8;
            }
        }
        catch(Exception e) when(e is System.ComponentModel.Win32Exception or InvalidOperationException or NotSupportedException){}
        return requested;
    }
}

#endif
internal partial class Planner
{
    readonly PerformanceOptions perf=PerformanceOptions.Current;
    readonly DispatcherTimer meterTimer=new(){Interval=TimeSpan.FromMilliseconds(600)};
    readonly TextBlock meter=T("",12,Mint,true);
    TextBlock detailsText,compactStats;
    Button perfButton,compareButton;
    TextBlock compareText;
    bool testingGpu;
    string comparison="Compares filters and complete Wixen Noct searches with 32 sample parents. Allow up to a minute. Your roster stays untouched.";
    string ModeLabel=>perf.Mode switch{SearchStyle.Full=>"Full",SearchStyle.Shortest=>"Shortest",_=>"Classic"};
    string WorkerLabel=>controls.MaxThreads==0?"All CPUs":$"{controls.MaxThreads} workers";

    FrameworkElement PerformanceBar()
    {
        if(!perf.Initialized && controls.MaxThreads==0)controls.MaxThreads=14;
        perf.Apply();
        var strip=new DockPanel();
        perfButton=strip.Place(Btn("",()=>Dropdown("Performance"),Card,Line,11,30).Sp(0,0,11),Dock.Left);
        strip.Add(meter);
        meterTimer.Tick+=(s,e)=>UpdateMeter();
        host.Unloaded+=(s,e)=>{meterTimer.Stop();SolverJobViewModel.Session.Clear();};
        UpdateMeter();meterTimer.Start();
        return strip;
    }

    void UpdateMeter()
    {
        var session=SolverJobViewModel.Session;
        var stats=session.Stats;
        var cache=session.Cache;
        var limit=session.LimitMiB;
        var label=ModeLabel+"  ·  "+WorkerLabel+"  ▾";
        if(!Equals(perfButton.Content,label))perfButton.Content=label;
        string ram=limit==0?"RAM cache off":$"RAM cache  ·  {cache.Count} searches  ·  {cache.Bytes/1048576.0:N1} / {limit:N0} MiB estimated";
        string summary=ram;
        string detailed="";
        if(stats!=null)
        {
            double rate=stats.Pairs/Math.Max(0.001,stats.Elapsed.TotalSeconds);
            summary=stats.Hit?$"{stats.Stage}  ·  {stats.Elapsed.TotalMilliseconds:N1} ms  ·  {stats.Routes:N0} routes":
                $"{stats.Stage}  ·  {stats.Elapsed.TotalSeconds:N1}s  ·  {rate/1e6:N2}M pairs/s  ·  {stats.CpuPercent:N0}% CPU  ·  {stats.WorkingSet/1073741824d:N2} GiB";
            detailed=$"{stats.Workers} workers  ·  {stats.Pairs:N0} pairs  ·  {stats.Routes:N0} raw routes\n"+
                $"{stats.Backend}  ·  {stats.Rejected:N0} skipped  ·  {stats.GpuPairs:N0} GPU pairs  ·  step limit {stats.StepBudget}\n"+
                $"Process allocations  {stats.Allocated/1048576d:N1} MiB   ·   GC  {stats.Gen0:N0} young / {stats.Gen2:N0} full\n";
        }
        meter.Text=summary;
        string all=summary+"\n"+detailed+ram+$"\n{cache.Hits:N0} hits   ·   {cache.Misses:N0} misses";
        var disk=session.Disk.Stats;
        all+=perf.DiskMiB==0?"\nDisk cache off":$"\nDisk  ·  {disk.Count} searches  ·  {disk.Bytes/1048576d:N2} / {perf.DiskMiB} MiB  ·  {disk.Hits} hits";
        if(disk.Issue!=null)all+="\n"+disk.Issue;
        meter.ToolTip=all;
        if(detailsText!=null && detailsText.IsLoaded)detailsText.Text=all;
        if(compactStats!=null && compactStats.IsLoaded)compactStats.Text=detailed;
    }

    async Task CompareGpu()
    {
        if(testingGpu)return;
        if(solverInUse){compareText.Text="Wait for the current search to finish before comparing.";return;}
        int n=perf.Workers(controls.MaxThreads);
        n=n<=0?Environment.ProcessorCount:Math.Clamp(n,1,Environment.ProcessorCount);
        testingGpu=true;
        compareButton.IsEnabled=false;
        comparison="Comparing filters and complete searches…";compareText.Text=comparison;
        try
        {
            var result=await Task.Run(()=>MeadowTrial.Compare(n,closing.Token));
            comparison=$"{n} workers  ·  "+result;
        }
        catch(OperationCanceledException){comparison="Trial stopped. CPU filtering is available.";}
        catch(Exception){comparison="Could not verify the GPU. CPU filtering is available.";}
        finally
        {
            testingGpu=false;compareButton.IsEnabled=true;
            compareText.Text=comparison;
        }
    }

    FrameworkElement PerformancePanel()
    {
        var pane=Col();
        detailsText=pane.Add(T("",13,Mint,true,true).Sp(0,0,0,9));
        void Options<TValue>(string title,(string Label,TValue Value)[] options,Func<TValue> get,Action<TValue> set)
        {
            pane.Add(T(title,14,Ink,true).Sp(0,7,0,6));
            var box=pane.Add(new WrapPanel());
            void Paint()
            {
                box.Children.Clear();
                foreach(var (label,value) in options)
                {
                    bool chosen=Equals(get(),value);
                    box.Add(Btn(label,()=>{set(value);perf.Apply();Paint();UpdateMeter();},chosen?Mint:Bg,chosen?null:Line,11,32).Sp(0,0,5,5));
                }
            }
            Paint();
        }
        Options("Search mode",new[]{("Full",SearchStyle.Full),("Shortest",SearchStyle.Shortest),("Classic",SearchStyle.Reference)},()=>perf.Mode,m=>perf.Mode=m);
        pane.Add(T("Full checks all permitted lengths using reverse recipe bounds. Shortest stops at the first successful step count. Classic runs the Phase 3 solver.",12,Dim,false,true).Sp(0,0,0,6));
        Options("Pair filtering",new[]{("CPU",ComputeMode.Cpu),("Auto",ComputeMode.Auto),("GPU prototype",ComputeMode.Gpu)},()=>perf.Compute,m=>perf.Compute=m);
        pane.Add(T("Auto requires matching filters and a speedup over 5%. If you run the full comparison, it must also win that test for these workers this session. GPU prototype skips the speed threshold. Classic runs on CPU.",12,Dim,false,true).Sp(0,0,0,7));
        compareButton=pane.Add(Btn("Compare CPU and GPU",()=>_=CompareGpu(),Bg,Line,12,33));
        compareButton.IsEnabled=!testingGpu;
        compareText=pane.Add(T(comparison,12,Mint,false,true).Sp(0,7,0,12));
        var state=pane.Add(T("",13,Ink,true).Sp(0,4,0,7));
        var profiles=pane.Add(new WrapPanel());
        var custom=new TextBox{Width=70,Height=32,Padding=new Thickness(8,0,4,0),VerticalContentAlignment=VerticalAlignment.Center,Foreground=B(Ink),Background=B(Bg),BorderBrush=B(Line)};
        void Select(int workers)
        {
            controls.MaxThreads=workers;
            custom.Text=controls.MaxThreads.ToString();
            state.Text=$"Next search   ·   {WorkerLabel}    /    {Environment.ProcessorCount} logical CPUs";
            UpdateMeter();
        }
        void Choose(string title,int n)=>profiles.Add(Btn(title,()=>Select(n),Bg,Line,10,33).Sp(0,0,5,6));
        Choose("Background · 4",4);Choose("Gaming · 8",8);Choose("Balanced · 14",14);Choose("Performance · 20",20);Choose("All",0);
        void SetCustom(){if(int.TryParse(custom.Text,out int n) && n>=0)Select(n);else custom.Text=controls.MaxThreads.ToString();}
        custom.KeyDown+=(s,e)=>{if(e.Key==Key.Enter){SetCustom();e.Handled=true;}};
        pane.Add(Row(custom,Btn("Set workers",SetCustom,Bg,Line,10,32).Sp(7),T("0 uses all",12,Dim).Sp(9)).Sp(0,1,0,9));
        var lower=pane.Add(new CheckBox{Content=T("Lowest priority for search workers",13),IsChecked=perf.LowPriority,VerticalContentAlignment=VerticalAlignment.Center}.Sp(0,4,0,8));
        lower.Click+=(s,e)=>{perf.LowPriority=lower.IsChecked==true;perf.Apply();};
        var game=pane.Add(new CheckBox{Content=T("Limit to 8 workers when Palworld is open",13),IsChecked=perf.GamingWhenPlaying,VerticalContentAlignment=VerticalAlignment.Center}.Sp(0,4,0,10));
        game.Click+=(s,e)=>{perf.GamingWhenPlaying=game.IsChecked==true;perf.Apply();};
        pane.Add(T("New jobs use these settings. Each worker runs a search thread. CPU and memory figures cover the whole app during the solver run.",12,Dim,false,true).Sp(0,0,0,13));
        pane.Add(T("RAM for completed searches",14,Ink,true).Sp(0,0,0,7));
        var amounts=pane.Add(new WrapPanel());
        foreach(int size in new[]{0,256,1024,4096,8192,16384,32768})
        {
            string text=size switch{0=>"Off",256=>"256 MiB",_=>size/1024+" GiB"};
            amounts.Add(Btn(text,()=>{perf.RamMiB=size;perf.Apply();UpdateMeter();},Bg,Line,10,31).Sp(0,0,5,5));
        }
        pane.Add(Btn("Clear RAM cache",()=>{SolverJobViewModel.Session.Clear();UpdateMeter();},Bg,Line,10,33).Sp(0,3,0,9));
        pane.Add(T("The cache grows on demand. Oldest unused results leave first. The budget estimates stored routes only. Working memory for an active search is separate. Opening a new import clears the RAM cache.",12,Dim,false,true));
        Options("Local disk cache",new[]{("Off",0),("128 MiB",128),("512 MiB",512),("1 GiB",1024),("2 GiB",2048)},()=>perf.DiskMiB,n=>perf.DiskMiB=n);
        pane.Add(T("Reuse completed searches across launches. Place Meadow on an SSD for faster reads. Off stops reads and writes. Clear removes only cached routes.",12,Dim,false,true).Sp(0,2,0,8));
        pane.Add(Btn("Clear disk cache",()=>{SolverJobViewModel.Session.Disk.Clear();UpdateMeter();},Bg,Line,12,33));
        Select(controls.MaxThreads);
        detailsText.Text=meter.ToolTip as string;
        return pane;
    }
}
