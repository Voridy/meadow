param([string]$Destination,[switch]$WindowsChecks)
$ErrorActionPreference='Stop'
$options=@()
if($Destination){$options+=@('--out',[IO.Path]::GetFullPath($Destination))}
if($WindowsChecks){$options+='--windows-checks'}
& python (Join-Path $PSScriptRoot 'package.py') @options
if($LASTEXITCODE -ne 0){throw "Meadow build failed with exit code $LASTEXITCODE"}
