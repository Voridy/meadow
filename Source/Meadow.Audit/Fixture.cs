using PalCalc.SaveReader.FArchive;
namespace PalCalc.SaveReader;
// Feed the stock scanner known archive events without the Windows save locator.
internal sealed record FixtureFile(Action<IVisitor> Replay){
    internal DateTime LastModified {get;}=new DateTime(2026,12,23);
    internal void ParseGvas(IVisitor visitor)=>Replay(visitor);
}
internal sealed record ISaveGame(FixtureFile Level,List<FixtureFile> Players);
