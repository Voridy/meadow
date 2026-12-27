// Link the new shell to our existing XAML resources and generated view models.
// No SDK or external downloads are needed when building from the previous release.
using System;
using System.Linq;
using Mono.Cecil;
using Mono.Cecil.Cil;
class LinkDesktop {
 static void Main(string[] argv){
    var ar=new DefaultAssemblyResolver();ar.AddSearchDirectory(System.IO.Path.GetDirectoryName(argv[0]));var m=ModuleDefinition.ReadModule(argv[0],new ReaderParameters{InMemory=true,AssemblyResolver=ar});
    var a=new AssemblyNameReference("Meadow.Desktop",new Version(3,0,0,0));
    m.AssemblyReferences.Add(a);
    var bridge=new TypeReference("Meadow","Boot",m,a);
    var f=new TypeReference("System.Runtime.CompilerServices","InternalsVisibleToAttribute",m,m.TypeSystem.CoreLibrary);
    var ctor=new MethodReference(".ctor",m.TypeSystem.Void,f){HasThis=true};
    ctor.Parameters.Add(new ParameterDefinition(m.TypeSystem.String));
    var attr=new CustomAttribute(ctor);
    attr.ConstructorArguments.Add(new CustomAttributeArgument(m.TypeSystem.String,a.Name));
    m.Assembly.CustomAttributes.Add(attr);
    var entry=m.EntryPoint;
    if(entry.DeclaringType.FullName!="Meadow.Entry")throw new Exception("Expected the Meadow Phase 6 desktop.");
    entry.DeclaringType.Name="Bootstrap";
    var run=new MethodReference("Run",entry.ReturnType,bridge);
    run.Parameters.Add(new ParameterDefinition(entry.Parameters[0].ParameterType));
    entry.Body=new MethodBody(entry);
    var il=entry.Body.GetILProcessor();
    il.Emit(OpCodes.Ldarg_0);il.Emit(OpCodes.Call,run);il.Emit(OpCodes.Ret);
    var src=m.GetType("PalCalc.UI.ViewModel.Solver.PalSourceViewModel");
    var get=src.Methods.Single(x=>x.Name=="get_AvailablePals");
    var save=src.Fields.Single(x=>x.Name=="sourceSave");
    var scope=new MethodReference("Scope",get.ReturnType,bridge);
    scope.Parameters.Add(new ParameterDefinition(src));
    scope.Parameters.Add(new ParameterDefinition(save.FieldType));
    get.CustomAttributes.Clear();
    get.Body=new MethodBody(get);il=get.Body.GetILProcessor();
    il.Emit(OpCodes.Ldarg_0);il.Emit(OpCodes.Ldarg_0);il.Emit(OpCodes.Ldfld,save);
    il.Emit(OpCodes.Call,scope);il.Emit(OpCodes.Ret);
    var version=m.GetType("PalCalc.UI.Model.CachedSaveGame").Methods.SelectMany(x=>x.HasBody?x.Body.Instructions.AsEnumerable():Enumerable.Empty<Instruction>()).Single(i=>(i.Operand as string)=="v47");
    version.Operand="v48";
    // Keep only one copy of the shared configuration and budget types.
    foreach(var t in m.Types.Where(t=>t.Namespace=="Meadow"&&new[]{"UI","Screen","Worlds","Planner","ImportView","RosterDelta"}.Contains(t.Name)))t.Namespace="Meadow.Phase6";
    m.Write(argv[1]);
 }
}
