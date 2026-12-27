using System.IO.Compression;
using System.Security.Cryptography;

namespace PalCalc.Solver;

// Best-effort local cache. Never serialize arbitrary CLR types or game saves.
// The format is length-limited on both sides of decompression, with a checksum
// covering the request digest and the compressed payload.
internal sealed class PersistentRoutes
{
    internal const int MaxImage=16*1024*1024;
    readonly object sync=new();
    string root;
    long limit,used,epoch,hits,misses;
    int count;
    string issue;
    Action<string,byte[]> write;
    internal (int Count,long Bytes,long Hits,long Misses,string Issue) Stats
    {get{lock(sync)return(count,used,hits,misses,issue);}}
    internal long Ticket{get{lock(sync)return limit==0?-1:epoch;}}
    internal void Configure(string folder,int mib,Action<string,byte[]> writer)
    {
        lock(sync)
        {
            var capacity=Math.Clamp(mib,0,2048)*1024L*1024;
            if(root==folder && limit==capacity && writer==write)return;
            root=folder;limit=capacity;write=writer;epoch++;issue=null;
            try {if(limit!=0)Trim(0);}
            catch(Exception ex){issue=ex.Message;}
        }
    }
    internal void Clear()
    {
        lock(sync)
        {
            epoch++;issue=null;hits=misses=0;
            try{Trim(0,true);}
            catch(Exception ex){issue=ex.Message;}
        }
    }
    static long Charge(long bytes)=>Math.Max(4096L,(bytes+4095L)/4096*4096);
    void Trim(long incoming,bool clear=false)
    {
        count=0;used=0;
        if(root==null || !Directory.Exists(root))return;
        var files=new DirectoryInfo(root).EnumerateFiles("*.route")
            .Where(f=>f.Name.Length==70 && f.Name.Take(64).All(Uri.IsHexDigit))
            .OrderBy(f=>f.LastWriteTimeUtc).ToArray();
        count=files.Length;
        used=files.Sum(f=>Charge(f.Length));
        foreach(var f in files)
        {
            if(!clear && used+incoming<=limit && count+(incoming>0?1:0)<=512)break;
            long size=Charge(f.Length);
            f.Delete();used-=size;count--;
        }
    }
    string PathOf(byte[] hash)=>Path.Combine(root,Convert.ToHexString(hash)+".route");
    internal BreedingSolverResult TryGet(long ticket,byte[] hash,BreedingSolverRequest request)
    {
        lock(sync)
        {
            if(ticket!=epoch||limit==0)return null;
            try
            {
                var path=PathOf(hash);
                if(!File.Exists(path)){misses++;return null;}
                using var f=File.OpenRead(path);
                if(f.Length<69||f.Length>MaxImage||Charge(f.Length)>limit)throw new InvalidDataException();
                var data=new byte[(int)f.Length];f.ReadExactly(data);
                if(!data.AsSpan(32,32).SequenceEqual(hash) ||
                    !SHA256.HashData(data.AsSpan(32)).AsSpan().SequenceEqual(data.AsSpan(0,32)))throw new InvalidDataException();
                int size=BitConverter.ToInt32(data,64);
                if(size<8||size>RouteCodec.MaxRaw)throw new InvalidDataException();
                var raw=new byte[size];
                if(!BrotliDecoder.TryDecompress(data.AsSpan(68),raw,out int decoded)||decoded!=size)
                    throw new InvalidDataException();
                var result=RouteCodec.Decode(request,raw);
                hits++;issue=null;
                return result;
            }
            catch(Exception ex){issue="Cache miss. "+ex.Message;misses++;return null;}
        }
    }
    internal void Put(long ticket,byte[] hash,BreedingSolverRequest request,BreedingSolverResult result,CancellationToken token)
    {
        if(result.IsCanceled||token.IsCancellationRequested)return;
        try
        {
            var raw=RouteCodec.Encode(request,result);
            var buffer=new byte[68+Math.Min(MaxImage-68,BrotliEncoder.GetMaxCompressedLength(raw.Length))];
            if(!BrotliEncoder.TryCompress(raw,buffer.AsSpan(68),out int written,quality:2,window:21))return;
            Array.Resize(ref buffer,68+written);
            hash.CopyTo(buffer,32);
            BitConverter.TryWriteBytes(buffer.AsSpan(64,4),raw.Length);
            SHA256.HashData(buffer.AsSpan(32),buffer.AsSpan(0,32));
            lock(sync)
            {
                long bytes=Charge(buffer.Length);
                if(epoch!=ticket || bytes>limit || token.IsCancellationRequested)return;
                var path=PathOf(hash);
                if(File.Exists(path))File.Delete(path);
                Trim(bytes);
                Directory.CreateDirectory(root);
                write(path,buffer);
                count++;used+=bytes;issue=null;
            }
        }
        catch(Exception ex){lock(sync)issue="Skipped disk cache. "+ex.Message;}
    }
}
