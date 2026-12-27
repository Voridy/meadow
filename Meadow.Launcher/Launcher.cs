using System;
using System.Diagnostics;
using System.IO;
using System.Windows.Forms;

internal static class Launcher {
    [STAThread]
    static int Main(string[] args) {
        string dir=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"App");
        bool test=Array.IndexOf(args,"--smoke")>=0;
        try {
            var exe=Path.Combine(dir,"Meadow.exe");
            if(!File.Exists(exe)||!File.Exists(Path.Combine(dir,"PalCalc.UI.dll")))
                throw new IOException("Extract the entire ZIP and keep App next to Meadow.exe.");
            using(var child=Process.Start(new ProcessStartInfo(exe,test?"--smoke":""){WorkingDirectory=dir,UseShellExecute=false})){
                if(!test)return 0;
                child.WaitForExit();
                return child.ExitCode;
            }
        } catch(Exception e){
            if(!test)MessageBox.Show(e.Message,"PalCalc Meadow",MessageBoxButtons.OK,MessageBoxIcon.Error);
            return 1;
        }
    }
}
