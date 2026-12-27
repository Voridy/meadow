using System;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.ComponentModel;
using System.Reflection;
using System.Runtime.CompilerServices;
using PalCalc.UI;
using PalCalc.UI.View;
using PalCalc.UI.ViewModel.Mapped;

namespace Meadow;
internal static partial class Entry {
    public static bool testing;
    public static string root = AppContext.BaseDirectory;
    public static void Log(string message) {
        try { DiskBudget.TrySave(Path.Combine(root,"meadow.log"),message[..Math.Min(message.Length,32768)],true); }
        catch (Exception err) when (err is IOException || err is UnauthorizedAccessException) { Console.Error.WriteLine(message); }
    }
    [STAThread]
    internal static int Main(string[] args) {
        try {
            testing = args.Contains("--smoke");
            Directory.SetCurrentDirectory(root);
            using var instance = new FileStream(Path.Combine(root,"meadow.lock"),FileMode.OpenOrCreate,FileAccess.ReadWrite,FileShare.None,1,FileOptions.DeleteOnClose);
            bool notified=false;
            DiskBudget.Notice = msg => {
                if(notified)return;
                notified=true;
                Application.Current?.Dispatcher.BeginInvoke(new Action(()=>MessageBox.Show(msg,"Meadow could not save changes")));
            };
            ProfileGuard.Warn=msg=>{if(testing)Log(msg);else MessageBox.Show(msg,"Meadow · Save protection",MessageBoxButton.OK,MessageBoxImage.Warning);};
            ProfileGuard.Confirm=msg=>!testing&&MessageBox.Show(msg,"Meadow · Recover saved work",MessageBoxButton.YesNo,MessageBoxImage.Warning,MessageBoxResult.No)==MessageBoxResult.Yes;
            return Launch();
        } catch(Exception ex) { Log(ex.ToString()); if(!testing)MessageBox.Show(ex.Message,"PalCalc Meadow"); return 1; }
    }
    [MethodImpl(MethodImplOptions.NoInlining)]
    static int Launch() {
        var app=new App();
        app.DispatcherUnhandledException+=(s,e)=>{Log(e.Exception.ToString()); if(testing){e.Handled=true; Environment.Exit(3);}};
        app.InitializeComponent();
        EventManager.RegisterClassHandler(typeof(Window),FrameworkElement.LoadedEvent,new RoutedEventHandler(WindowReady));
        EventManager.RegisterClassHandler(typeof(UserControl),FrameworkElement.LoadedEvent,new RoutedEventHandler(PageReady));
        if(testing) {
            Log("Engine "+App.Version);
            var timer=new DispatcherTimer { Interval=TimeSpan.FromSeconds(100) };
            timer.Tick+=(s,e)=>{Log("Timed out"); Environment.Exit(2);};timer.Start();
        }
        return app.Run();
    }
    static void WindowReady(object sender,RoutedEventArgs e){
        if(sender is not AppWindow w) return;
        w.Title="PalCalc   /   Meadow   ·   9.6";
        w.MinWidth=925;w.MinHeight=620;
        if(testing){w.WindowState=WindowState.Normal; w.ShowInTaskbar=false;w.Left=-12000;w.Top=-12000; w.Width=1320;w.Height=820;}
    }
    static void PageReady(object sender,RoutedEventArgs e){
        var page=(UserControl)sender;
        if(page.Tag is Screen)return;
        if(page is SaveSelectionPage) page.Tag=new Worlds(page);
        if(page is SolverPage)page.Tag=new Planner(page);
    }
}


