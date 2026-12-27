using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;
[assembly: DefaultDllImportSearchPaths(DllImportSearchPath.System32)]

namespace PalCalc.Solver.Processing;

internal sealed record DeviceComparison(bool Available,bool Verified,string Device,string Message,double CpuMs=0,double DeviceMs=0)
{
    internal bool Faster=>Verified && DeviceMs<CpuMs*0.95;
    public override string ToString()=>!Verified ? Message :
        $"{Device}  ·  1,048,576 pairs\nCPU  {CpuMs:N2} ms     OpenCL  {DeviceMs:N2} ms\nMasks matched. "+(Faster?"OpenCL won the filter test.":"CPU retained for Auto.");
}

// Only the integer rejection test runs on the device. Trees, probabilities,
// gender resolution, attack inheritance and final ranking stay in PalCalc.
internal sealed unsafe class OpenClScreen : IDisposable
{
    internal const int Side=256, Words=8, Tiles=16;
    internal const int FactsPerTile=Side*2, WordsPerTile=Side*Words;
    private const string Source="""
        typedef struct { int species, steps, wild, cost, gender; } Fact;
        __kernel void filter_pairs(__global const Fact *inputFacts,
            __global const uint *bounds, __global uint *outputMask,
            int width, int steps, int depth, int wild, int cost, int flip)
        {
            int tid=(int)get_global_id(0);
            int row=tid>>3;
            int tile=(row>>8)*512;
            Fact a=inputFacts[tile+(row&255)];
            uint bits=0;
            if(a.species>=0){
                int start=tile+256+(tid&7)*32;
                for(int k=0;k<32;k++){
                    Fact b=inputFacts[start+k];
                    if(b.species<0)break;
                    int left=steps-1-a.steps-b.steps;
                    if(left<0 || a.wild+b.wild>wild || a.cost+b.cost>cost ||
                         (!flip && a.gender!=3 && a.gender==b.gender))continue;
                    uint bound=bounds[a.species*width+b.species];
                    if((bound&65535u)<=(uint)left && (bound>>16)<=(uint)depth)
                        bits |= 1u<<k;
                }
            }
            outputMask[tid]=bits;
        }
        """;

    nint device,context,queue,program,kernel,facts,rules,output;
    uint[] activeRules;
    internal string Name {get;private set;}
    internal bool Software {get;private set;}
    static readonly object benchmarkGate=new();
    static readonly Dictionary<(bool,int),DeviceComparison> measurements=new();
    static readonly Dictionary<(bool,int),bool> trials=new();
    internal static bool UseInAuto(int workers,bool software,DeviceComparison summary)
    {
        lock(benchmarkGate)return summary.Faster && trials.GetValueOrDefault((software,workers),true);
    }
    internal static void ReportTrial(int workers,bool software,bool useDevice)
    {
        lock(benchmarkGate)trials[(software,workers)]=useDevice;
    }

    static class Cl
    {
        const string Lib="OpenCL";
        [DllImport(Lib)] internal static extern int clGetPlatformIDs(uint n,nint* ids,uint* count);
        [DllImport(Lib)] internal static extern int clGetDeviceIDs(nint platform,ulong type,uint n,nint* ids,uint* count);
        [DllImport(Lib)] internal static extern int clGetDeviceInfo(nint dev,uint param,nuint size,void* buffer,nuint* bytes);
        [DllImport(Lib)] internal static extern nint clCreateContext(nint properties,uint num,nint* devices,nint notify,nint data,int* error);
        [DllImport(Lib)] internal static extern nint clCreateCommandQueue(nint context,nint device,ulong flags,int* error);
        [DllImport(Lib)] internal static extern nint clCreateProgramWithSource(nint context,uint count,byte** source,nuint* lengths,int* error);
        [DllImport(Lib)] internal static extern int clBuildProgram(nint program,uint count,nint* devices,nint options,nint notify,nint data);
        [DllImport(Lib)] internal static extern nint clCreateKernel(nint program,[MarshalAs(UnmanagedType.LPStr)]string name,int* error);
        [DllImport(Lib)] internal static extern nint clCreateBuffer(nint context,ulong flags,nuint size,void* ptr,int* error);
        [DllImport(Lib)] internal static extern int clSetKernelArg(nint kernel,uint index,nuint size,void* arg);
        [DllImport(Lib)] internal static extern int clEnqueueWriteBuffer(nint q,nint target,uint blocking,nuint offset,nuint size,void* ptr,uint n,nint wait,nint events);
        [DllImport(Lib)] internal static extern int clEnqueueNDRangeKernel(nint q,nint kernel,uint dims,nint offset,nuint* global,nuint* local,uint n,nint wait,nint events);
        [DllImport(Lib)] internal static extern int clEnqueueReadBuffer(nint q,nint src,uint blocking,nuint offset,nuint size,void* ptr,uint n,nint wait,nint events);
        [DllImport(Lib)] internal static extern int clReleaseMemObject(nint obj);
        [DllImport(Lib)] internal static extern int clReleaseKernel(nint obj);
        [DllImport(Lib)] internal static extern int clReleaseProgram(nint obj);
        [DllImport(Lib)] internal static extern int clReleaseCommandQueue(nint obj);
        [DllImport(Lib)] internal static extern int clReleaseContext(nint obj);
    }
    static void Check(int error)
    {
        if(error!=0)throw new InvalidOperationException($"OpenCL returned {error}.");
    }
    static nint FindDevice(bool software)
    {
        uint n=0;
        if(Cl.clGetPlatformIDs(0,null,&n)!=0 || n==0 || n>256)return 0;
        nint* platforms=stackalloc nint[(int)n];
        Check(Cl.clGetPlatformIDs(n,platforms,null));
        // A desktop may expose both a processor iGPU and a discrete GPU.
        // Prefer separate device memory, then larger capacity.
        nint choice=0;
        (int dedicated,ulong bytes) best=(-1,0);
        nint* devices=stackalloc nint[64];
        for(int i=0;i<n;i++)
        {
            uint count=0;
            if(Cl.clGetDeviceIDs(platforms[i],software?2UL:4UL,64,devices,&count)!=0)continue;
            for(int j=0;j<Math.Min(count,64u);j++)
            {
                nint d=devices[j];
                if(d==0)continue;
                uint shared=1;ulong bytes=0;
                int dedicated=Cl.clGetDeviceInfo(d,0x1035,4,&shared,null)==0 ? (shared==0?2:0) : 1;
                if(Cl.clGetDeviceInfo(d,0x101F,8,&bytes,null)!=0)bytes=0;
                if((dedicated,bytes).CompareTo(best)>0){choice=d;best=(dedicated,bytes);}
            }
        }
        return choice;
    }
    void Init(bool software)
    {
        Software=software;
        nint d=device=FindDevice(software);
        if(d==0)throw new InvalidOperationException("No suitable OpenCL device found.");
        var name=new byte[1024];
        fixed(byte* p=name)Check(Cl.clGetDeviceInfo(d,0x102B,1024,p,null));
        Name=Encoding.UTF8.GetString(name).TrimEnd('\0');
        int err=0;
        context=Cl.clCreateContext(0,1,&d,0,0,&err);Check(err);
        queue=Cl.clCreateCommandQueue(context,d,0,&err);Check(err);
        byte[] bytes=Encoding.ASCII.GetBytes(Source);
        fixed(byte* str=bytes)
        {
            byte* src=str;
            nuint length=(nuint)bytes.Length;
            program=Cl.clCreateProgramWithSource(context,1,&src,&length,&err);Check(err);
        }
        Check(Cl.clBuildProgram(program,1,&d,0,0,0));
        kernel=Cl.clCreateKernel(program,"filter_pairs",&err);Check(err);
        facts=Cl.clCreateBuffer(context,4,(nuint)(sizeof(ParentFact)*FactsPerTile*Tiles),null,&err);Check(err);
        output=Cl.clCreateBuffer(context,2,4*WordsPerTile*Tiles,null,&err);Check(err);
    }
    internal static OpenClScreen Open(bool software=false)
    {
        var c=new OpenClScreen();
        try{c.Init(software);return c;}
        catch{c.Dispose();throw;}
    }
    void Arg<T>(uint i,T value) where T:unmanaged=>Check(Cl.clSetKernelArg(kernel,i,(nuint)sizeof(T),&value));
    internal uint[] Evaluate(ParentFact[] input,int count,uint[] bounds,PairLimits limit)
    {
        if(count<1 || count>Tiles || input.Length<count*FactsPerTile || bounds.Length!=limit.Width*limit.Width)
            throw new ArgumentOutOfRangeException(nameof(count));
        if(!ReferenceEquals(bounds,activeRules))
        {
            if(rules!=0){Cl.clReleaseMemObject(rules);rules=0;}
            int e=0;
            fixed(uint* p=bounds)rules=Cl.clCreateBuffer(context,4|32,(nuint)(4*bounds.Length),p,&e);
            Check(e); activeRules=bounds;
        }
        fixed(ParentFact* p=input)
            Check(Cl.clEnqueueWriteBuffer(queue,facts,1,0,(nuint)(sizeof(ParentFact)*count*FactsPerTile),p,0,0,0));
        Arg(0,facts);Arg(1,rules);Arg(2,output);Arg(3,limit.Width);Arg(4,limit.Steps);
        Arg(5,limit.Depth);Arg(6,limit.Wild);Arg(7,limit.Cost);Arg(8,limit.ReverseGender?1:0);
        nuint size=(nuint)(WordsPerTile*count);
        Check(Cl.clEnqueueNDRangeKernel(queue,kernel,1,0,&size,null,0,0,0));
        var answer=new uint[(int)size];
        fixed(uint* p=answer)Check(Cl.clEnqueueReadBuffer(queue,output,1,0,4*size,p,0,0,0));
        return answer;
    }
    internal static uint[] CpuMasks(ParentFact[] input,int count,uint[] bounds,PairLimits limit,int workers)
    {
        var masks=new uint[count*WordsPerTile];
        Parallel.For(0,count,new ParallelOptions{MaxDegreeOfParallelism=workers},tile=>{
            int begin=tile*FactsPerTile;
            for(int row=0;row<Side;row++)
            {
                ref readonly var a=ref input[begin+row];
                if(a.Species<0)continue;
                for(int col=0;col<Side;col++)
                {
                    ref readonly var b=ref input[begin+Side+col];
                    if(b.Species<0)break;
                    if(limit.Accept(a,b,bounds))masks[tile*WordsPerTile+row*Words+col/32]|=1u<<(col&31);
                }
            }
        });
        return masks;
    }
    internal static DeviceComparison Compare(int workers,bool software=false,bool force=false)
    {
        workers=Math.Max(1,workers);
        lock(benchmarkGate)
        {
            if(!force && measurements.TryGetValue((software,workers),out var old))return old;
            trials.Remove((software,workers));
            try
            {
                using var cl=Open(software);
                var rng=new Random(72543);
                const int width=320;
                var bounds=Enumerable.Range(0,width*width).Select(_=>rng.Next(20)==0?uint.MaxValue:(uint)(rng.Next(5)+(rng.Next(4)<<16))).ToArray();
                var input=Enumerable.Range(0,FactsPerTile*Tiles).Select(i=>new ParentFact(rng.Next(width),rng.Next(5),rng.Next(2),rng.Next(3),rng.Next(1,5))).ToArray();
                for(int i=241;i<256;i++)input[i]=input[Side+i]=new(-1,0,0,0,0);
                var limit=new PairLimits(width,8,2,1,3,false);
                var cpu=new double[5];var gpu=new double[5];
                for(int i=-2;i<5;i++)
                {
                    var check=limit with{ReverseGender=i==-1,Depth=i==-2?0:2};
                    var timer=Stopwatch.StartNew();
                    var expected=CpuMasks(input,Tiles,bounds,check,workers);
                    if(i>=0)cpu[i]=timer.Elapsed.TotalMilliseconds;
                    timer.Restart();
                    var actual=cl.Evaluate(input,Tiles,bounds,check);
                    if(i>=0)gpu[i]=timer.Elapsed.TotalMilliseconds;
                    if(!expected.AsSpan().SequenceEqual(actual))
                        return measurements[(software,workers)]=new(true,false,cl.Name,"OpenCL mismatch. CPU fallback.");
                }
                return measurements[(software,workers)]=new(true,true,cl.Name,"Verified",cpu.Order().ElementAt(2),gpu.Order().ElementAt(2));
            }
            catch(Exception ex)
            {
                string reason=ex is DllNotFoundException or EntryPointNotFoundException or BadImageFormatException ?
                    "No compatible OpenCL driver." : ex.Message;
                return measurements[(software,workers)]=new(false,false,"",reason+" Using CPU.");
            }
        }
    }
    public void Dispose()
    {
        if(output!=0)Cl.clReleaseMemObject(output);
        if(facts!=0)Cl.clReleaseMemObject(facts);
        if(rules!=0)Cl.clReleaseMemObject(rules);
        if(kernel!=0)Cl.clReleaseKernel(kernel);
        if(program!=0)Cl.clReleaseProgram(program);
        if(queue!=0)Cl.clReleaseCommandQueue(queue);
        if(context!=0)Cl.clReleaseContext(context);
        output=facts=rules=kernel=program=queue=context=0;
    }
}
