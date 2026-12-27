#nullable enable
using System;
using System.IO;
using System.Text;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Collections.Generic;
using System.Text.Json;

namespace Meadow;

internal sealed class ImportOptions
{
    const string Filename="data/meadow-import.json";
    public bool Remember {get;set;}=true;
    public bool Auto {get;set;}
    int seconds=60;
    public int Seconds {get=>seconds;set=>seconds=Math.Clamp(value,5,86400);}
    public string? Folder {get;set;}
    public static ImportOptions Current {get;}=Load();
    static ImportOptions Load()
    {
        try { if(File.Exists(Filename))return JsonSerializer.Deserialize<ImportOptions>(File.ReadAllText(Filename))??new(); }
        catch(Exception ex) when(ex is IOException or UnauthorizedAccessException or JsonException) {}
        return new();
    }
    internal void Store(string? folder)
    {
        Folder=Remember?folder:null;
        DiskBudget.TrySave(Filename,JsonSerializer.Serialize(this));
    }
}

internal static class StableImport
{
    internal static string Fingerprint(IEnumerable<string> level,IEnumerable<string> extra)
    {
        var parts=level.ToArray();
        if(parts.Length==0)throw new FileNotFoundException("Level.sav is missing.");
        var result=new StringBuilder();
        foreach(var path in parts.Concat(extra).OrderBy(x=>x,StringComparer.Ordinal))
        {
            var file=new FileInfo(path);
            if(!file.Exists || file.Length==0)throw new IOException("Waiting for a complete save.");
            result.Append(path).Append('|').Append(file.Length).Append('|').Append(file.LastWriteTimeUtc.Ticks).Append('\n');
        }
        return result.ToString();
    }

    // Both probes and parsing run off the dispatcher. Discard a read that raced a write.
    internal static Task<(T? Data,string Stamp)> Read<T>(Func<string> fingerprint,Func<T> parse,
        string? previous,CancellationToken cancel,int settleMs=500) where T:class =>
        Task.Run(async ()=>{
            var stamp=fingerprint();
            if(previous==stamp) return ((T?)null,stamp);
            await Task.Delay(settleMs,cancel).ConfigureAwait(false);
            if(stamp!=fingerprint())throw new IOException("The save is being updated.");
            cancel.ThrowIfCancellationRequested();
            var data=parse()??throw new InvalidDataException("Incomplete save.");
            cancel.ThrowIfCancellationRequested();
            if(stamp!=fingerprint())throw new IOException("The save changed during import.");
            return (data,stamp);
        },cancel);
}
