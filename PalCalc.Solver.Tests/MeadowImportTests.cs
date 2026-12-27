using Meadow;
namespace PalCalc.Solver.Tests;
[TestClass]
public class MeadowImportTests
{
    [TestMethod] public void DefaultsAndTimerBounds()
    {
        var options=new ImportOptions();
        Assert.IsTrue(options.Remember);
        Assert.IsFalse(options.Auto);
        Assert.AreEqual(60,options.Seconds);
        options.Seconds=-1;Assert.AreEqual(5,options.Seconds);
        options.Seconds=int.MaxValue;Assert.AreEqual(86400,options.Seconds);
    }
    [TestMethod] public void PreferencesRoundTrip()
    {
        var input=new ImportOptions{Auto=true,Seconds=95,Remember=true,Folder=@"D:\My World"};
        var options=System.Text.Json.JsonSerializer.Deserialize<ImportOptions>(System.Text.Json.JsonSerializer.Serialize(input));
        Assert.IsNotNull(options);Assert.IsTrue(options.Auto && options.Remember);
        Assert.AreEqual(95,options.Seconds);Assert.AreEqual(input.Folder,options.Folder);
    }
    [TestMethod] public async Task AutoCheckSkipsButManualReads()
    {
        int calls=0;
        string Read(){calls++;return "new";}
        var same=await StableImport.Read(()=>"v1",Read,"v1",default,1);
        Assert.IsNull(same.Data);Assert.AreEqual(0,calls);
        var manual=await StableImport.Read(()=>"v1",Read,null,default,1);
        Assert.AreEqual("new",manual.Data);Assert.AreEqual(1,calls);
        var updated=await StableImport.Read(()=>"v2",Read,manual.Stamp,default,1);
        Assert.AreEqual("v2",updated.Stamp);Assert.AreEqual(2,calls);
    }
    [TestMethod] public async Task RaceDuringReadNeverCommits()
    {
        var stamp="v1";
        string Parse(){stamp="v2";return "partial";}
        await Assert.ThrowsExceptionAsync<IOException>(()=>StableImport.Read(()=>stamp,Parse,null,default,1));
    }
    [TestMethod] public async Task CancellationAfterParse()
    {
        using var cancel=new CancellationTokenSource();
        try{await StableImport.Read(()=>"v1",()=>{cancel.Cancel();return "x";},null,cancel.Token,1);Assert.Fail();}
        catch(OperationCanceledException){}
    }
    [TestMethod] public async Task GrowingSaveIsRejectedBeforeParse()
    {
        int probes=0;
        await Assert.ThrowsExceptionAsync<IOException>(()=>StableImport.Read(()=>(++probes).ToString(),()=>{Assert.Fail();return "bad";},null,default,1));
    }
    [TestMethod] public void FileSetChangesAndEmptyFiles()
    {
        var path=Path.GetTempFileName();
        try{
            Assert.ThrowsException<IOException>(()=>StableImport.Fingerprint([path],[]));
            File.WriteAllText(path,"A");
            string a=StableImport.Fingerprint([path],[]);
            File.AppendAllText(path,"B");
            Assert.AreNotEqual(a,StableImport.Fingerprint([path],[]));
        }finally{File.Delete(path);}
        Assert.ThrowsException<FileNotFoundException>(()=>StableImport.Fingerprint([],[]));
    }
    [TestMethod] public void StorageLimitWithoutLargeFiles()
    {
        Assert.IsTrue(DiskBudget.Fits(DiskBudget.Limit-32,32));
        Assert.IsFalse(DiskBudget.Fits(DiskBudget.Limit-32,33));
        Assert.IsFalse(DiskBudget.Fits(long.MaxValue,29));
        Assert.IsFalse(DiskBudget.Fits(1,long.MaxValue));
        Assert.IsTrue(DiskBudget.Limit*2<15000000000L);
    }
}
