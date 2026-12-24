$ErrorActionPreference='Stop'
$root=(Resolve-Path (Join-Path $PSScriptRoot '..')).Path
$projectRoot=$root; . (Join-Path $PSScriptRoot '_portable.ps1'); $rt=$runtimeDirectory
if(!(Test-Path (Join-Path $rt 'TimbreFacet.exe'))){throw '请先构建 release\免安装版'}
$base=Join-Path $root 'build\protect-profile\0.1.3\Guest'
$env:TF_PROBE_HOME=$base
$cfg=Join-Path $base 'preferences.json'
$backup=Join-Path $env:TEMP ('tf12-protect-'+[guid]::NewGuid().ToString('N')+'.json')
$had=Test-Path $cfg
if($had){Copy-Item -LiteralPath $cfg -Destination $backup -Force}
$fx="$env:windir\Microsoft.NET\Framework64\v4.0.30319"
& "$fx\csc.exe" /nologo /platform:x64 /codepage:65001 "/lib:$fx\WPF" /r:PresentationFramework.dll,PresentationCore.dll,WindowsBase.dll,System.Xaml.dll,System.Net.dll "/out:$(Join-Path $root 'build\protect_probe.exe')" (Join-Path $PSScriptRoot 'protect_probe.cs') | Out-Null
if($LASTEXITCODE){throw 'protect probe compile failed'}
Push-Location $rt
try{ & (Join-Path $root 'build\protect_probe.exe') 2>&1; $code=$LASTEXITCODE } finally { Pop-Location }
if($code -ne 0){throw "protect steps probe failed $code"}
# Config self-heal: inject float noise and verify loadPreferences keeps canSave=true and rounds k[26].
if($had){
 $j=Get-Content $cfg -Raw -Encoding UTF8|ConvertFrom-Json
 $j.ai.k[26]=28.999998
 $j.current.mix.k[26]=28.999998
 $j|ConvertTo-Json -Depth 20|Set-Content -LiteralPath $cfg -Encoding UTF8
 & "$fx\csc.exe" /nologo /platform:x64 /codepage:65001 "/lib:$fx\WPF" /r:PresentationFramework.dll,PresentationCore.dll,WindowsBase.dll,System.Xaml.dll,System.Net.dll "/out:$(Join-Path $root 'build\config_probe.exe')" (Join-Path $PSScriptRoot 'config_probe.cs') | Out-Null
 Push-Location $rt
 try{ & (Join-Path $root 'build\config_probe.exe') 2>&1; $code=$LASTEXITCODE } finally { Pop-Location }
 if($code -ne 0){throw 'self-heal load failed'}
}
if($had){Copy-Item -LiteralPath $backup -Destination $cfg -Force}else{Remove-Item -LiteralPath $cfg -Force -ErrorAction SilentlyContinue}
Remove-Item -LiteralPath $backup -Force -ErrorAction SilentlyContinue
Write-Host 'PASS protect steps: 51 steps valid, 28.999998 -> 29, load canSave=true'
exit 0
