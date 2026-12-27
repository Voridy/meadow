param([string]$Base,[string]$Destination,[string]$VS,[switch]$Fast,[switch]$TestBuild,[switch]$AllChecks)
if($AllChecks){$TestBuild=$true}
$ErrorActionPreference='Stop'
$src=Split-Path $PSScriptRoot
$stage=Split-Path $src
if(!$Base){$Base=if(Test-Path "$stage\App\Meadow.Desktop.dll"){$stage}else{Join-Path $stage 'PalCalc-Meadow-Phase6'}}
if(!$Destination){$Destination=Join-Path $stage 'Build'}
if(!$VS){$VS='C:\Program Files\Microsoft Visual Studio\18\Professional'}
$csc=Join-Path $VS 'MSBuild\Current\Bin\Roslyn\csc.exe'
$inDir=Join-Path $Base 'App'
$outDir=Join-Path $Destination 'App'
$obj=Join-Path $Destination 'obj'
if([IO.Path]::GetFullPath($Base) -eq [IO.Path]::GetFullPath($Destination)){throw 'Choose a new destination'}
[void](New-Item -Force -Type Directory -Path $outDir,$obj)
Set-Location -LiteralPath $src
if(!(Test-Path "$outDir\clrjit.dll")){
 Get-ChildItem -LiteralPath $inDir | Where-Object {$_.Name -notin 'cache','data','log','logs','Meadow.Desktop.dll','Meadow.Bench.dll','PalCalc.Solver.Tests.dll' -and $_.Name -notmatch '(^meadow\.(?!exe)|\.log$|\.sav$|\.png$|\.xml$|^regression.txt$)'} | Copy-Item -Destination $outDir -Recurse
 Copy-Item "$Base\Meadow.exe","$Base\Meadow.exe.config","$Base\LICENSE.txt","$Base\REFERENCES.txt" $Destination
 Copy-Item "$Base\Notices" $Destination -Recurse
}
foreach($file in @("CREDITS.txt","REFERENCES.txt","LICENSE.txt")){
 $doc=Join-Path $src $file
 if(Test-Path $doc){Copy-Item -LiteralPath $doc -Destination $Destination -Force}
}
if(Test-Path "$src\Notices"){
 Copy-Item "$src\Notices\*" "$Destination\Notices" -Recurse -Force
}
function Write-UtfFile($p,$s){[io.file]::WriteAllLines($p,[string[]]$s,[Text.UTF8Encoding]::new($true))}
if(!$Fast){
 if(!(Test-Path "$inDir\Meadow.Desktop.dll")){
 Copy-Item -LiteralPath "$VS\Common7\IDE\Extensions\Microsoft\AppCAT\Mono.Cecil.dll" -Destination $obj -Force
 & $csc /nologo /t:exe "/out:$obj\Link.exe" "/r:$obj\Mono.Cecil.dll" "/r:$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319\netstandard.dll" "$PSScriptRoot\Bridge.cs"
 if($LASTEXITCODE){throw 'Link compiler'}
 & "$obj\Link.exe" "$inDir\PalCalc.UI.dll" "$outDir\PalCalc.UI.dll"
 if($LASTEXITCODE){throw 'Linker'}
 $deps=Get-Content -LiteralPath "$inDir\PalCalc.UI.deps.json" -Raw | ConvertFrom-Json -AsHashtable -Depth 64
 $target=$deps.targets[$deps.runtimeTarget.name]
 $target['PalCalc.UI/2.0.6'].dependencies['Meadow.Desktop']='3.0.0'
 $target['Meadow.Desktop/3.0.0']=@{runtime=@{'Meadow.Desktop.dll'=@{assemblyVersion='3.0.0.0';fileVersion='9.5.0.0'}}}
 $deps.libraries['Meadow.Desktop/3.0.0']=@{type='project';serviceable=$false;sha512=''}
 [io.file]::WriteAllText("$outDir\PalCalc.UI.deps.json",($deps|ConvertTo-Json -Depth 64),[Text.UTF8Encoding]::new($false))
 }
 $refs=foreach($file in (Get-ChildItem $inDir -Filter '*.dll' -File)){
   if($file.Name -like "PalCalc.*" -or $file.Name -like 'Meadow.*'){continue}
   try{[void][Reflection.AssemblyName]::GetAssemblyName($file.FullName)}catch{continue}
   '/r:"'+$file.FullName+'"'
 }
 Write-UtfFile "$obj\refs.rsp" $refs
}
function Build-Assembly([string]$name,[string[]]$files,[string[]]$needed,[string[]]$opts=@(),[string[]]$friends=@(),[string]$type='library',[string]$dir=$outDir) {
 $ver='1.0.0.0'
 $global=@()
 if($name -eq 'Meadow.Desktop'){$ver='3.0.0.0';$global+='[assembly:System.Reflection.AssemblyFileVersion("9.5.0.0")]'}else{$global+='global using System; global using System.Collections.Generic; global using System.IO; global using System.Linq; global using System.Net.Http; global using System.Threading; global using System.Threading.Tasks;'}
 $global+='[assembly:System.Reflection.AssemblyVersion("'+$ver+'")]'
 foreach($friend in $friends){$global+='[assembly:System.Runtime.CompilerServices.InternalsVisibleTo("'+$friend+'")]'}
 Write-UtfFile "$obj\$name.g.cs" $global
 $argsList=@('/unsafe+','/deterministic+','/nostdlib','/optimize+','/langversion:preview','/define:TRACE,RELEASE,NET10_0,NET10_0_OR_GREATER,WINDOWS,MEADOW_PORTABLE',"/target:$type",('/out:"'+$dir+'\'+$name+'.dll"'),('"'+$obj+'\'+$name+'.g.cs"'),'/nowarn:1701,1702,8632,1591,0436,0162,0168,0618,0649,1998,SYSLIB0051,CA1416')
 if($TestBuild){$argsList+='/define:MEADOW_QA'}
 $argsList+=$opts
 foreach($lib in $needed){$argsList+='/r:"'+$outDir+'\'+$lib+'.dll"'}
 foreach($file in $files){$argsList+='"'+$file+'"'}
 Write-UtfFile "$obj\$name.rsp" $argsList
 $report=& $csc /nologo /noconfig /utf8output ("@"+$obj+"\refs.rsp") ("@"+$obj+"\"+$name+".rsp") 2>&1
 @($report) | Set-Content "$obj\$name.txt"
 if($LASTEXITCODE){$report|Where-Object {$_ -match 'error'} |Select-Object -First 24; throw "Compiling $name failed"}
 Write-Host "Built $name"
}
function Get-Sources($project){(Get-ChildItem -Path $project -Recurse -File -Filter '*.cs' |Where-Object FullName -NotMatch '\\(obj|bin)\\').FullName}
if(!$Fast){
 Build-Assembly 'PalCalc.Model' (Get-Sources 'PalCalc.Model') @() @('/resource:PalCalc.Model\db.json,PalCalc.Model.db.json','/resource:PalCalc.Model\breeding.json,PalCalc.Model.breeding.json') @('PalCalc.Solver','Meadow.Tests')
 Build-Assembly 'PalCalc.SaveReader' (Get-Sources 'PalCalc.SaveReader') @('PalCalc.Model') @('/resource:PalCalc.SaveReader\costura-win-x64\libooz.dll,PalCalc.SaveReader.costura_win_x64.libooz.dll') @('Meadow.Tests')
 Build-Assembly 'PalCalc.Solver' (Get-Sources 'PalCalc.Solver') @('PalCalc.Model') @() @('PalCalc.Solver.Tests','PalCalc.UI','Meadow.Desktop','Meadow.Bench','Meadow.Tests')
}
$desktop=Get-Sources 'PalCalc.UI\Meadow' |Where-Object {$_ -notmatch '(DiskBudget|RefreshCore)\.cs$'}
if(!$Fast -or !(Test-Path "$outDir\Fieldbook.meadow")){
 & py -3 "$PSScriptRoot\MakeAtlas.py" "$outDir\Fieldbook.meadow"
 if($LASTEXITCODE){throw 'Fieldbook build failed'}
 Copy-Item "$PSScriptRoot\Data\*.jpg" $outDir -Force
 Copy-Item "$PSScriptRoot\Data\*-license.*" "$Destination\Notices" -Force
}
Build-Assembly 'Meadow.Desktop' $desktop @('PalCalc.Model','PalCalc.SaveReader','PalCalc.Solver','PalCalc.UI') @('/resource:Meadow.Portable\Data\Strategy.json,Meadow.Strategy.json') @('Meadow.Tests')
$metadata=Join-Path $outDir 'PalCalc.UI.deps.json'
$manifest=Get-Content -LiteralPath $metadata -Raw | ConvertFrom-Json -AsHashtable -Depth 64
$manifest.targets[$manifest.runtimeTarget.name]['Meadow.Desktop/3.0.0'].runtime['Meadow.Desktop.dll'].fileVersion='9.5.0.0'
Write-UtfFile $metadata @($manifest|ConvertTo-Json -Depth 64)
if($TestBuild){
 if($AllChecks){
   $tests=@((Get-Sources 'PalCalc.Solver.Tests')+(Get-Sources 'PalCalc.Model.Tests') | Where-Object { [IO.Path]::GetFileName($_) -ne 'MSTestSettings.cs' })
 }else{
   $tests=@((Get-ChildItem PalCalc.Solver.Tests\Meadow*Tests.cs).FullName)+@('PalCalc.Solver.Tests\SolverTestScenario.cs')
 }
 $tests+=@('PalCalc.SaveReader\SaveFile\IncrementalSaveParts.cs','Meadow.Portable\Checks.cs')+@('RefreshCore','DiskBudget','RosterDelta','SoulMath','WorkLevels'|ForEach-Object {"PalCalc.UI\Meadow\$_.cs"})
 Build-Assembly 'PalCalc.Solver.Tests' $tests @('PalCalc.Model','PalCalc.Solver') @() @() 'exe' $obj
 if($AllChecks){
   $controls=@(Get-Sources 'PalCalc.UI.Tests' | Where-Object { [IO.Path]::GetFileName($_) -ne 'MSTestSettings.cs' })
   $controls+='Meadow.Portable\Checks.cs'
   Build-Assembly 'PalCalc.UI.Tests' $controls @('PalCalc.Model','PalCalc.Solver','PalCalc.SaveReader','PalCalc.UI','Meadow.Desktop') @('/define:MEADOW_UI_TESTS') @() 'exe' $obj
 }
 Build-Assembly 'Meadow.Bench' (Get-Sources 'Meadow.Bench') @('PalCalc.Model','PalCalc.Solver') @() @() 'exe' $obj
}
