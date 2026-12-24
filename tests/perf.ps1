# Approximate in-process performance comparison 0.1.3 vs 0.1.4-rc.1.
# Not a full end-to-end cold-disk benchmark: the probe exe is already loaded by
# Windows when the timer starts; startup_ms covers Assembly.LoadFrom -> Main ->
# main window visible (including the 100 ms splash hold forced for both builds).
[CmdletBinding()]
param([int]$Repeats=3)
$ErrorActionPreference='Stop'
$root=(Resolve-Path (Join-Path $PSScriptRoot '..')).Path
$legacySrc='E:\实时变声器\软件\TimbreFacet-0.1.3-dev\源码\release\0.1.3\免安装版'
$newSrc=Join-Path $root 'release\0.1.4\免安装版'
$fx="$env:windir\Microsoft.NET\Framework64\v4.0.30319"
$perfRoot=Join-Path $root 'build\rc1-perf'
New-Item -ItemType Directory -Force -Path $perfRoot,(Join-Path $root 'build\rc1-logs') | Out-Null
$probe=Join-Path $root 'build\perf_probe.exe'
& "$fx\csc.exe" /nologo /utf8output /platform:x64 /codepage:65001 "/lib:$fx\WPF" /r:PresentationFramework.dll,PresentationCore.dll,WindowsBase.dll,System.Xaml.dll,System.Core.dll "/out:$probe" (Join-Path $PSScriptRoot 'perf_probe.cs')
if($LASTEXITCODE){throw 'perf probe compile failed'}
function Prepare-Runtime([string]$src,[string]$name){
 $dst=Join-Path $perfRoot $name
 if(Test-Path -LiteralPath $dst){Remove-Item -LiteralPath $dst -Recurse -Force}
 New-Item -ItemType Directory -Force -Path $dst,(Join-Path $dst 'models\rvc') | Out-Null
 foreach($f in 'TimbreFacet.exe','TimbreFacetCore.dll','onnxruntime.dll','DirectML.dll'){Copy-Item -LiteralPath (Join-Path $src $f) -Destination (Join-Path $dst $f) -Force}
 Copy-Item -LiteralPath $probe -Destination (Join-Path $dst 'perf_probe.exe') -Force
 return $dst
}
$legacy=Prepare-Runtime $legacySrc 'portable013'
$current=Prepare-Runtime $newSrc 'portable014'
# Legacy 0.1.3 data home must be isolated; Layout uses 0.1.3\Guest inside TF_PERF_HOME.
function Run-Perf([string]$label,[string]$dir,[string]$homeDir,[int]$run){
 if($run -eq 1 -and (Test-Path -LiteralPath $homeDir)){Remove-Item -LiteralPath $homeDir -Recurse -Force}
 New-Item -ItemType Directory -Force -Path $homeDir | Out-Null
 $env:TF_PERF_HOME=$homeDir;$env:TF_TEST_STARTUP_HOLD_MS='100'
 Push-Location $dir
 try{ $out=@(& .\perf_probe.exe 2>&1 | ForEach-Object { "$_" }); $code=$LASTEXITCODE } finally { Pop-Location; Remove-Item Env:\TF_PERF_HOME -ErrorAction SilentlyContinue; Remove-Item Env:\TF_TEST_STARTUP_HOLD_MS -ErrorAction SilentlyContinue }
 $log=Join-Path $root ("build\rc1-logs\perf-$label-run$run.log")
 $out | Set-Content -LiteralPath $log -Encoding UTF8
 if($code -ne 0 -or ($out -join "`n") -notmatch 'PERF_END'){ Write-Host ($out -join "`n"); throw "perf run failed $label run $run code=$code" }
 Write-Host "--- $label run $run ---"
 $out | Where-Object { $_ -match '^(startup_ms|page=|ws_after_pages|analysis_frames)' } | ForEach-Object { Write-Host $_ }
}
for($i=1;$i -le $Repeats;$i++){ Run-Perf '013' $legacy (Join-Path $perfRoot 'home013\0.1.3\Guest') $i }
for($i=1;$i -le $Repeats;$i++){ Run-Perf '014' $current (Join-Path $perfRoot 'home014\0.1.4\Guest') $i }
Write-Host 'PASS perf probe finished (approximate in-process measurements; see build\rc1-logs\perf-*.log)'
exit 0
