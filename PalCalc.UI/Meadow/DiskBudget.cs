#nullable enable
using System;
using System.IO;
using System.Linq;
using System.Text;

namespace Meadow;

// Count the app itself and leave room for a second portable copy. Charge temporary
// files before opening them. No pruning of the user's targets or source saves.
internal static class DiskBudget
{
    internal const long Limit = 4_000_000_000L;
    static readonly object gate = new();
    static long upperBound;
    static bool initialized;
    internal static Action<string>? Notice { get; set; }

    internal static bool Fits(long used, long next, long limit = Limit) =>
        used >= 0 && next >= 0 && next <= limit && used <= limit - next;

    static long Scan()
    {
        var files = new DirectoryInfo(AppContext.BaseDirectory).EnumerateFiles("*",
            new EnumerationOptions { RecurseSubdirectories = true, IgnoreInaccessible = false,
                AttributesToSkip = FileAttributes.ReparsePoint });
        return files.Sum(f => Math.Max(4096L, (f.Length+4095L)/4096L*4096L));
    }

    static void Reserve(long bytes)
    {
        long charge = checked((bytes/4096+2)*4096);
        if (!initialized || !Fits(upperBound,charge))
        {
            upperBound = Scan();
            initialized = true;
        }
        if (!Fits(upperBound,charge)) throw new IOException("Meadow reached its 4 GB folder budget. No additional data was saved. Close Meadow and move old cache files out of App before retrying.");
        upperBound += charge;
    }

    internal static void Copy(string source,string target)
    {
        lock(gate)
        {
            Reserve(new FileInfo(source).Length);
            File.Copy(source,target);
        }
    }

    internal static void Write(string path, string text)=>WriteBytes(path,Encoding.UTF8.GetBytes(text));

    internal static void WriteBytes(string path,byte[] data)
    {
        lock(gate)
        {
            Reserve(data.LongLength);
            var dir=Path.GetDirectoryName(path);
            if(!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
            string tmp=path+".tmp-"+Guid.NewGuid().ToString("N");
            try
            {
                using(var stream=new FileStream(tmp, FileMode.CreateNew,FileAccess.Write,FileShare.None))
                {
                    stream.Write(data);
                    stream.Flush(true);
                }
                File.Move(tmp,path,true);
            }
            finally { if(File.Exists(tmp))File.Delete(tmp); }
        }
    }

    internal static bool TrySave(string path, string text, bool quiet=false)
    {
        try { Write(path,text); return true; }
        catch(Exception e) when(e is IOException or UnauthorizedAccessException)
        {
            if(!quiet) Notice?.Invoke(e.Message);
            return false;
        }
    }
}
