using System;
using System.Linq;
using System.IO;
using System.Text;
using System.Text.Json;
using System.Collections.Generic;
using PalCalc.Model;
namespace Meadow;

internal partial class Planner {
    Desk desk;
    string lastDeskPayload,lastDeskPath;
    string deskFile="";
    void PersistDesk(){
        if(desk.Guard.ReadOnly)return;
        var json=JsonSerializer.Serialize(desk);
        if(lastDeskPath==deskFile&&lastDeskPayload==json)return;
        
        if(desk.Guard.Store(deskFile,json,12000000)){lastDeskPath=deskFile;lastDeskPayload=json;}
    }
}
