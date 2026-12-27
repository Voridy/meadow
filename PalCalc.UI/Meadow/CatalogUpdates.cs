using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Globalization;
using System.IO;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Input;
using PalCalc.Model;
using static Meadow.UI;
namespace Meadow;
internal partial class Planner {

    async System.Threading.Tasks.Task<string> SyncCatalog(System.Threading.CancellationToken cancel){
        const string host="https://palsphere.app/data/v1/";
        async System.Threading.Tasks.Task<JsonDocument> Get(string part)=>JsonDocument.Parse(await Download(host+part+".json","Meadow/9.6",12000000,cancel));
        using var index=await Get("manifest");
        var h=index.RootElement;
        string revision=h.GetProperty("extractedAt").GetString();
        if(h.GetProperty("contract").GetString()!="sphere-data/v1"||h.GetProperty("game").GetProperty("version").GetString()!="1.1")
            throw new InvalidDataException("This catalog version requires a new compatibility check.");
        var current=await System.Threading.Tasks.Task.Run(()=>FieldData.Load(FieldData.SmallFile(FieldData.Current)),cancel);
        if(DateTimeOffset.Parse(revision,CultureInfo.InvariantCulture)<=DateTimeOffset.Parse(current.Info.ReferenceDate??"2026-12-15T12:11:55.171Z",CultureInfo.InvariantCulture))
            return "The local PalSphere records are up to date.";
        using var items=await Get("items");
        using var species=await Get("species");
        using var recipes=await Get("recipes");
        return await System.Threading.Tasks.Task.Run(()=>{
            var patch=ReferencePatch(current,revision,items.RootElement,species.RootElement,recipes.RootElement);
            if(current.Info.Release!=FieldData.Load(FieldData.SmallFile(FieldData.Current)).Info.Release)throw new IOException("The active edition changed. Retry.");
            return Install(patch,cancel);
        },cancel);
    }
}
