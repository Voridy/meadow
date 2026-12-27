using System;
using System.IO;
using System.Net.Http;
using System.Text.RegularExpressions;
using Microsoft.Win32;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Threading;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using System.Text.Json;
using System.Globalization;
using PalCalc.UI.ViewModel.Mapped;
using static Meadow.UI;
namespace Meadow;
internal partial class Planner {

    sealed class Feed {
        public string Address{get;set;}="";
        public bool Auto{get;set;}
        public DateTime LastCheck{get;set;}
        internal const string FileName="data/updates.json";
        public static Feed Read(){
            try{return JsonSerializer.Deserialize<Feed>(FieldData.SmallFile(FileName,16000))??new();}catch{return new();}
        }
        public void Store()=>DiskBudget.TrySave(FileName,JsonSerializer.Serialize(this));
    }
    readonly Feed updates=Feed.Read();
    static readonly HttpClient network=new(new HttpClientHandler{AllowAutoRedirect=false,UseCookies=false,AutomaticDecompression=System.Net.DecompressionMethods.GZip}){Timeout=TimeSpan.FromSeconds(45)};
    static readonly SemaphoreSlim updateGate=new(1);
    CancellationTokenSource pendingUpdate;
    TextBlock updateNotice,wikiCount;
    void Say(string s){infoMessage=s;if(updateNotice!=null)updateNotice.Text=s;}
    void CheckUpdatesIfDue(){
        if(updates.Auto&&(DateTime.UtcNow-updates.LastCheck).TotalDays>=1)FetchRelease();
    }
    async void ChangeData(Func<CancellationToken,Task<string>> work){
        if(!updateGate.Wait(0)){Say("Another data operation is in progress.");return;}
        using var stop=new CancellationTokenSource();
        pendingUpdate=stop;Say("Checking data…");
        try{Say(await work(stop.Token));}
        catch(OperationCanceledException){Say("Cancelled or timed out. Existing data is available.");}
        catch(Exception e){Say("Update stopped. "+e.Message);}
        finally{pendingUpdate=null;updateGate.Release();}
    }
    static async Task<byte[]> Download(string url,string agent,int max,CancellationToken cancel){
        if(!Uri.TryCreate(url,UriKind.Absolute,out var uri)||uri.Scheme!="https"||uri.UserInfo.Length>0)throw new IOException("Choose a direct HTTPS address.");
        // ResponseHeadersRead ends HttpClient's timer once the headers arrive.
        // Keep the same deadline while streaming the actual data as well.
        using var deadline=CancellationTokenSource.CreateLinkedTokenSource(cancel);
        deadline.CancelAfter(network.Timeout);cancel=deadline.Token;
        using var request=new HttpRequestMessage(HttpMethod.Get,uri);
        request.Headers.UserAgent.ParseAdd(agent);
        using var r=await network.SendAsync(request,HttpCompletionOption.ResponseHeadersRead,cancel).ConfigureAwait(false);
        r.EnsureSuccessStatusCode();
        if(r.Content.Headers.ContentLength>max)throw new IOException("Download exceeds the size limit.");
        await using var s=await r.Content.ReadAsStreamAsync(cancel).ConfigureAwait(false);
        using var buffer=new MemoryStream();
        byte[] piece=new byte[65536];int n;
        while((n=await s.ReadAsync(piece,cancel).ConfigureAwait(false))>0){
            if(buffer.Length+n>max)throw new InvalidDataException("Received too much data.");
            buffer.Write(piece,0,n);
        }
        return buffer.ToArray();
    }
    static string Install(byte[] next,CancellationToken cancel,bool rollback=false){
        var prev=FieldData.SmallFile(rollback?FieldData.BuiltIn:FieldData.Current);
        var merged=FieldData.Merge(prev,next);var data=FieldData.Load(merged);
        if(!rollback&&Version.TryParse(data.Info.Release,out var v)&&Version.TryParse(FieldData.Load(prev).Info.Release,out var current)&&v<=current)
            return "Already up to date. Use Roll back for a previous release.";
        cancel.ThrowIfCancellationRequested();
        if(!rollback)DiskBudget.WriteBytes(FieldData.Rollback,prev);
        DiskBudget.WriteBytes(FieldData.Installed,merged);
        return $"Validated and installed {data.Info.Release}. Restart Meadow to switch the open workspace.";
    }
    void FetchRelease()=>ChangeData(async cancel=>{
        updates.LastCheck=DateTime.UtcNow;updates.Store();
        if(string.IsNullOrWhiteSpace(updates.Address))return await SyncCatalog(cancel);
        var bytes=await Download(updates.Address.Trim(),"Meadow/9.5",FieldData.Max,cancel);
        updates.LastCheck=DateTime.UtcNow;updates.Store();
        return await Task.Run(()=>Install(bytes,cancel));
    });
    const string resumeFile="data/wiki-sync.json";
    sealed class Resume {
        public string Next{get;set;}="";
        public string Cursor{get;set;}="";
        public int Batches{get;set;}
    }
    async Task<string> SyncWiki(string contact,CancellationToken cancel){
        if(!Regex.IsMatch(contact,@"^[a-zA-Z0-9_.-]{1,64}$"))throw new ArgumentException("Enter your wiki.gg username for the API user agent.");
        var last=File.Exists(resumeFile)?JsonSerializer.Deserialize<Resume>(FieldData.SmallFile(resumeFile,1024)):new Resume();
        var progress=new Progress<string>(Say);
        var pages=await Task.Run(async ()=>{
            var all=WikiPages.Load().ToDictionary(c=>c.Id);
            var next=last.Next;
            do{
                cancel.ThrowIfCancellationRequested();
                string url="https://palworld.wiki.gg/api.php?action=query&format=json&formatversion=2&generator=allpages&gapnamespace=0&gapfilterredir=nonredirects&gaplimit=20&prop=revisions&rvprop=ids%7Ccontent&rvslots=main&maxlag=5";
                if(next.Length>0&&last.Cursor.Length>0)url+="&continue="+Uri.EscapeDataString(last.Cursor);
                if(next.Length>0)url+="&gapcontinue="+Uri.EscapeDataString(next);
                var json=await Download(url,"Meadow/9.5 (User:"+contact+")",8000000,cancel);
                using var doc=JsonDocument.Parse(json);
                var r=doc.RootElement;
                if(r.TryGetProperty("error",out var err))throw new IOException(err.GetProperty("info").GetString());
                var batch=r.GetProperty("query").GetProperty("pages").EnumerateArray();
                int parsed=0;
                foreach(var p in batch){
                    if(!p.TryGetProperty("revisions",out var revisions)||revisions.GetArrayLength()==0)continue;
                    var revision=revisions[0];
                    string content=revision.GetProperty("slots").GetProperty("main").GetProperty("content").GetString();parsed++;
                    if(string.IsNullOrWhiteSpace(content)||content.Length>300000)continue;
                    string body=WikiPages.Clean(content);
                    if(body.Length<2)continue;
                    var card=WikiPages.Article(p.GetProperty("title").GetString(),body,revision.GetProperty("revid").ToString());
                    all[card.Id]=card;
                }
                if(parsed==0)throw new IOException("Wiki text extracts are unavailable. Use an XML export.");
                var continuation=r.TryGetProperty("continue",out var ct)&&ct.TryGetProperty("gapcontinue",out var n)?n.GetString():"";
                last.Cursor=ct.ValueKind==JsonValueKind.Object&&ct.TryGetProperty("continue",out var c)?c.GetString()??"":"";
                if(next.Length>0&&next==continuation)throw new IOException("No new page cursor returned.");
                next=continuation;last.Batches++;
                if(next==""||last.Batches%10==0){
                    WriteArticles(all.Values);last.Next=next;
                    DiskBudget.Write(resumeFile,JsonSerializer.Serialize(last));
                }
                ((IProgress<string>)progress).Report($"Offline wiki   ·   {all.Count:N0} articles   ·   checkpoint every ten batches");
                if(next!="")await Task.Delay(2000,cancel);
            }while(next!="");
            return all.Values.ToList();
        },cancel);
        articles=pages;RefreshWiki();
        return $"Local wiki refreshed   ·   {articles.Count:N0} articles";
    }
    static void WriteArticles(IEnumerable<FieldCard> pages){
        var bytes=JsonSerializer.SerializeToUtf8Bytes(pages);
        if(bytes.Length>128000000)throw new IOException("This edition exceeds 128 MB of article text. Import a smaller set.");
        DiskBudget.WriteBytes(WikiPages.FileName,bytes);
    }
    void RefreshWiki(){
        browserRevision++;
        wikiCount.Text=$"{articles.Count:N0} imported articles   •   {atlas.Guides.Length} guides   •   {atlas.HandbookPages.Length} reference pages";
        if(paint.ContainsKey(Wiki))paint[Wiki]();
    }
    FrameworkElement UpdatePage(){
        var left=Col(T("Data Center",22,Ink,true),Note("Local edition   /   "+atlas.Info.Release,Mint),Note("Reference version   ·   Palworld "+atlas.Info.Game+"\nBreeding database   ·   PalCalc v29"));
        foreach(var info in new (string Name,int Count)[]{("Pal profiles",atlas.Pals.Length),("Skills",atlas.Skills.Length),("Item IDs",atlas.Items.Length),("Recipes",atlas.Recipes.Length),("Map points",atlas.Points.Count(x=>x.Kind!="Habitats")),("Habitat zones",atlas.Points.Count(x=>x.Kind=="Habitats"))})
            left.Add(Pair(info.Name,info.Count.ToString("N0"),Mint).Sp(0,7,0,7));
        left.Add(Note($"Catalog source   ·   {atlas.Info.ReferenceDate??"bundled"}\n{Book8.Trades.Length} shop listings   ·   {Book8.Expeditions.Length} expeditions\n{Book8.Progress.Length} progression entries"));
        left.Add(Heading("Storage"));
        var usage=left.Add(Note(""));left.Add(Note("App folder budget   ·   4 GB\nPack limit   ·   64 MB\nOffline wiki text   ·   128 MB"));
        left.Add(Heading("Credits"));
        left.Add(Small("Credits and licenses",ShowCredits));
        left.Add(Note("PalSphere   ·   https://palsphere.app\nPal Atlas   ·   Ryexha and JenAri\nPalCalc   ·   Tyler Camp and contributors\nDrop notes   ·   helios57\nPalworld Wiki contributors\nPalworld   ·   Pocketpair, Inc."));
        left.Add(Note("Community reference for personal, non-commercial use. See Notices for the data terms."));
        var main=new DockPanel();
        var row=main.Place(new DockPanel(),Dock.Top);
        row.Place(Small("Cancel",()=>pendingUpdate?.Cancel()),Dock.Right);
        updateNotice=row.Add(Note(infoMessage==""?"Offline data ready. No connection required.":infoMessage,Mint));
        var right=Col();main.Add(Scroll(right));
        var files=new WrapPanel();
        files.Add(Small("Install .meadow",()=>{
            var f=new OpenFileDialog{Filter="Meadow full or incremental pack|*.meadow"};
            if(f.ShowDialog()==true)ChangeData(ct=>Task.Run(()=>Install(FieldData.SmallFile(f.FileName),ct)));
        },true));
        files.Add(Small("Roll back",()=>ChangeData(ct=>Task.Run(()=>Install(FieldData.SmallFile(FieldData.Rollback),ct,true)))));
        files.Add(Small("Restore bundled",()=>ChangeData(ct=>Task.Run(()=>Install(FieldData.SmallFile(FieldData.BuiltIn),ct,true)))));
        files.Add(Small("Verify",()=>ChangeData(ct=>Task.Run(()=>FieldData.Load(FieldData.SmallFile(FieldData.Current)).Info.Release+" passed validation."))));
        var url=Edit(updates.Address,1000,"Optional HTTPS update URL");
        var modes=new WrapPanel();
        modes.Add(Small("Save address",()=>{updates.Address=url.Text.Trim();updates.Store();Say("Saved locally.");}));
        modes.Add(Small("Check now",()=>{updates.Address=url.Text.Trim();updates.Store();FetchRelease();}));
        var auto=Tick("Check once a day when Meadow opens",updates.Auto,b=>{updates.Auto=b;updates.Address=url.Text.Trim();updates.Store();});
        right.Add(Block(Col(T("Offline database",20,Ink,true),Note("Install a full pack or a patch matching this edition. Meadow checks the schema, checksums and recipe references. Use trusted sources only. Restart after changing editions."),files,
            Form("Optional update address",url),Note("Leave blank to check PalSphere for newer 1.1 item, recipe and Pal data on known IDs. A direct HTTPS .meadow address switches to complete packs including strategy tables. Only public files are requested."),auto,modes)));
        var user=Edit("",64,"Your wiki.gg username");
        wikiCount=Note("",Mint);RefreshWiki();
        var actions=new WrapPanel();
        actions.Add(Small("Import XML / gzip",()=>{
            var f=new OpenFileDialog{Filter="English Palworld Wiki export|*.xml;*.xml.gz"};
            if(f.ShowDialog()==true)ChangeData(async ct=>{
                var pages=await Task.Run(()=>{
                    var result=WikiPages.Load().Concat(WikiPages.Import(f.FileName)).GroupBy(x=>x.Id).Select(x=>x.Last()).ToList();
                    ct.ThrowIfCancellationRequested();WriteArticles(result);return result;
                });
                articles=pages;RefreshWiki();return "Wiki text indexed locally.";
            });
        }));
        actions.Add(Small("Download / resume",()=>ChangeData(ct=>SyncWiki(user.Text.Trim(),ct))));
        actions.Add(Small("Read offline",()=>SelectPage(Wiki)));
        actions.Add(WikiButton(WikiLink.Home,"Wiki home"));
        right.Add(Block(Col(T("English wiki text",20,Ink,true),wikiCount,
            Note("Add a Palworld Wiki Special:Export XML file, or request main-namespace articles from the wiki.gg API. XML templates are simplified. Online access depends on the wiki’s availability. Images and excluded namespaces are skipped."),
            Form("Wiki.gg username for optional online sync",user),Note("Online sync sends this public account name to wiki.gg as the client contact. It is not saved. Cancel and resume from the last checkpoint."),actions,
            Note("Palworld Wiki contributors  •  CC BY-SA 4.0 where applicable. Read the byline on each imported page. https://creativecommons.org/licenses/by-sa/4.0/"))));
        right.Add(Block(Col(T("Coverage",18,Ink,true),Note("A map point identifies a possible location, not current loot. Use map cards to record spawn windows and chest contents. Base level, hunger and movement fields use the embedded PalCalc records where available. The reference pack does not replace the solver’s own breeding tables."))));
        paint[DataTab]=()=>{
            try{
                long bytes=new DirectoryInfo(Entry.root).EnumerateFiles("*",new EnumerationOptions{RecurseSubdirectories=true,AttributesToSkip=FileAttributes.ReparsePoint}).Sum(f=>f.Length);
                usage.Text=$"{bytes/1000000d:N1} MB in App";
            }catch(IOException){usage.Text="Storage estimate unavailable.";}
        };
        return WorkPanel(left,main,315);
    }
}
