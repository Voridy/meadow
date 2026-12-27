using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using static Meadow.UI;

namespace Meadow;

internal partial class Planner {
    // Local documents only. Even a donated pack cannot supply a URL or a
    // command for this viewer. Keep legal terms accessible when offline.
    void ShowCredits(){
        var home=Path.GetFullPath(Path.Combine(AppContext.BaseDirectory,".."));
        var docs=new List<string>{"CREDITS.txt","LICENSE.txt","REFERENCES.txt","Notices/Libraries/INDEX.txt","Notices/Changes-9.6.txt","Notices/Changes-9.5.txt"};
        var notes=Path.Combine(home,"Notices");
        try{
            if(Directory.Exists(notes))docs.AddRange(Directory.EnumerateFiles(notes,"*",SearchOption.AllDirectories)
                .Where(f=>Path.GetExtension(f).ToLowerInvariant() is ".txt" or ".md" or "")
                .Select(f=>Path.GetRelativePath(home,f).Replace('\\','/')).OrderBy(f=>f));
        }catch(IOException){}catch(UnauthorizedAccessException){}
        docs=docs.Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        var win=new Window{Title="Meadow 9.6   /   Credits and licenses",Owner=Window.GetWindow(host),
            WindowStartupLocation=WindowStartupLocation.CenterOwner,Width=Math.Min(860,SystemParameters.WorkArea.Width*.92),
            Height=Math.Min(720,SystemParameters.WorkArea.Height*.88),Background=B(Bg)};
        var panel=new DockPanel{Margin=new Thickness(20)};
        var page=new TextBox{IsReadOnly=true,TextWrapping=TextWrapping.Wrap,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,
            Padding=new Thickness(14),Background=B(Side),Foreground=B(Ink),BorderThickness=new Thickness(0),FontSize=14};
        void Read(int i){
            if(i<0||i>=docs.Count)return;
            try{
                var file=new FileInfo(Path.Combine(home,docs[i]));
                if(file.Length>2000000)throw new IOException();
                page.Text=File.ReadAllText(file.FullName);
            }catch(Exception ex)when(ex is IOException or UnauthorizedAccessException){
                page.Text="Original PalCalc by Tyler Camp and contributors. Palworld belongs to Pocketpair, Inc. Catalog by PalSphere (https://palsphere.app). Extract the full release next to App to view "+docs[i]+".";
            }
            page.ScrollToHome();
        }
        panel.Place(T("Credits and licenses",21,Ink,true).Sp(0,0,0,12),Dock.Top);
        panel.Place(Pick(docs,0,Read).Sp(0,0,0,12),Dock.Top);
        panel.Add(page);Read(0);win.Content=panel;win.ShowDialog();
    }
}
