[CmdletBinding()]
param(
 [Parameter(Mandatory)][string]$Portable,
 [Parameter(Mandatory)][string]$InputWav,
 [Parameter(Mandatory)][string]$OutputWav,
 [Parameter(Mandatory)][string]$Evidence
)
$ErrorActionPreference='Stop'
$root=(Resolve-Path -LiteralPath "$PSScriptRoot\..").Path
$inputPath=(Resolve-Path -LiteralPath $InputWav).Path
$outputPath=(Resolve-Path -LiteralPath $OutputWav).Path
$source=(Resolve-Path -LiteralPath "$Portable\TimbreFacet.exe").Path
$dir=[IO.Path]::GetFullPath($Evidence)
if(Test-Path -LiteralPath $dir){throw "Expected new evidence directory: $dir"}
if((Get-FileHash -LiteralPath $inputPath).Hash -ne 'FA0BF1DE5F528DA8ABD93EF0559A31DC01573B34B9A06EA473FB1E693E5FA534'){throw 'Unexpected QA speech'}
[IO.Directory]::CreateDirectory($dir)|Out-Null
Push-Location $root
try{
 $defs=@('-DMA_ENABLE_ONLY_SPECIFIC_BACKENDS','-DMA_ENABLE_WASAPI','-DMA_NO_ENGINE','-DMA_NO_RESOURCE_MANAGER','-DMA_NO_NODE_GRAPH','-DMA_NO_ENCODING')
 $module='build\rc2\scope-'+[guid]::NewGuid().ToString('N')+'.dll'
 [IO.Directory]::CreateDirectory("$root\build\rc2")|Out-Null
 & g++ -pipe @defs -std=c++17 -O2 -shared -static -s -Ivendor/vst3 -Isrc tests\scope014_bridge.cpp build\ma.o -o $module -lole32 -luuid -lwinmm -ldxgi -lmfreadwrite -lmfplat -lmfuuid
 if($LASTEXITCODE){throw 'Instrumented scope library build failed'}
 Move-Item -LiteralPath $module -Destination "$dir\TimbreFacetCore.dll"
 Copy-Item -LiteralPath $source -Destination $dir
 $fx="$env:windir\Microsoft.NET\Framework64\v4.0.30319"
 & "$fx\csc.exe" /nologo /utf8output /platform:x64 /codepage:65001 "/lib:$fx\WPF" /r:PresentationFramework.dll,PresentationCore.dll,WindowsBase.dll,System.Xaml.dll "/out:$dir\scope014.exe" tests\scope014_probe.cs
 if($LASTEXITCODE){throw 'Scope probe compilation failed'}
 Get-FileHash -LiteralPath $source,'src\Analysis014.cs','src\visual.hpp','tests\scope014_bridge.cpp',"$dir\TimbreFacetCore.dll",$inputPath,$outputPath |Export-Csv -NoTypeInformation -Encoding UTF8 "$dir\hashes.csv"
 Push-Location $dir
 try{
  & .\scope014.exe $inputPath $outputPath |Tee-Object -FilePath report.log
  if($LASTEXITCODE){throw "Scope validation failed: $dir\report.log"}
 }finally{Pop-Location}
}finally{Pop-Location}
