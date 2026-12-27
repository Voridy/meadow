#nullable disable
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;

namespace PalCalc.SaveReader.SaveFile;

// Only the active planner retains this object. Each read stages a fresh set.
// Committing drops removed files and never chains references to past sessions.
public sealed class IncrementalSaveParts
{
    readonly Dictionary<(string,string,Type),object> current=new();
    Dictionary<(string,string,Type),object> previous;
    public int Reused{get;private set;}
    public int Parsed{get;private set;}
    public IncrementalSaveParts(IncrementalSaveParts prior=null)=>previous=prior?.current;
    public void Commit()=>previous=null;
    // Sync utilities can preserve both timestamps and length when replacing files.
    // Stream the bytes so the poll and component cache agree even for those replacements.
    public static void AppendIdentity(StringBuilder signature,string path)
    {
        var f=new FileInfo(path);
        if(!f.Exists || f.Length==0)throw new IOException("Waiting for a complete save.");
        long size=f.Length,ticks=f.LastWriteTimeUtc.Ticks;
        using var file=new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.ReadWrite|FileShare.Delete,65536,FileOptions.SequentialScan);
        byte[] hash=System.Security.Cryptography.SHA256.HashData(file);
        f.Refresh();
        if(!f.Exists||file.Position!=size||f.Length!=size||f.LastWriteTimeUtc.Ticks!=ticks)
            throw new IOException("Save changed during verification.");
        signature.Append(f.FullName).Append('|').Append(size).Append('|').Append(ticks).Append('|').Append(Convert.ToHexString(hash)).Append('\n');
    }
    public T Read<T>(string kind,IEnumerable<string> paths,Func<T> loader) where T:class
    {
        var signature=new StringBuilder();
        foreach(string path in paths)AppendIdentity(signature,path);
        if(signature.Length==0)return loader();
        var key=(kind,signature.ToString(),typeof(T));
        if(previous!=null && previous.TryGetValue(key,out var v))
        {
            current[key]=v;Reused++;return (T)v;
        }
        var result=loader();Parsed++;
        if(result!=null)current[key]=result;
        return result;
    }
}
