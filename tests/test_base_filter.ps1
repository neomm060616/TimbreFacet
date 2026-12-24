$ErrorActionPreference='Stop'
$root=(Resolve-Path (Join-Path $PSScriptRoot '..')).Path
$projectRoot=$root; . (Join-Path $PSScriptRoot '_portable.ps1'); $rt=$runtimeDirectory
if(!(Test-Path (Join-Path $rt 'TimbreFacet.exe'))){throw '请先构建 release\免安装版'}
$fx="$env:windir\Microsoft.NET\Framework64\v4.0.30319"
& "$fx\csc.exe" /nologo /platform:x64 /codepage:65001 "/lib:$fx\WPF" /r:PresentationFramework.dll,PresentationCore.dll,WindowsBase.dll,System.Xaml.dll,System.Net.dll "/out:$(Join-Path $rt 'model_filter_probe.exe')" (Join-Path $PSScriptRoot 'model_filter_probe.cs') | Out-Null
if($LASTEXITCODE){throw 'probe compile failed'}
Push-Location $rt
try{ & (Join-Path $rt 'model_filter_probe.exe') 2>&1; $code=$LASTEXITCODE } finally { Pop-Location;Remove-Item -LiteralPath (Join-Path $rt "model_filter_probe.exe") -Force }

if($code -ne 0){throw "base filter probe failed $code"}
$setup=Get-Content (Join-Path $root 'src\Setup.cs') -Raw -Encoding UTF8
if($setup.IndexOf('CHANGELOG-"+BuildInfo.Version+".md',[StringComparison]::Ordinal) -lt 0){throw 'Setup names[] is not dynamic'}
Write-Host 'PASS _base filter and Setup dynamic CHANGELOG name'
exit 0
