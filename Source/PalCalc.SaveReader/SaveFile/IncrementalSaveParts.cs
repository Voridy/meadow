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
    public T Read<T>(string kind,IEnumerable<string> paths,Func<T> loader) where T:class
    {
        var signature=new StringBuilder();
        foreach(string path in paths)
        {
            var f=new FileInfo(path);
            if(!f.Exists || f.Length==0)throw new IOException("Waiting for a complete save.");
            signature.Append(f.FullName).Append('|').Append(f.Length).Append('|').Append(f.LastWriteTimeUtc.Ticks).Append('\n');
        }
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
