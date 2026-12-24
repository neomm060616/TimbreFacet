$ErrorActionPreference='Stop'
$root=(Resolve-Path (Join-Path $PSScriptRoot '..')).Path
$projectRoot=$root; . (Join-Path $PSScriptRoot '_portable.ps1'); $rt=$runtimeDirectory
if(!(Test-Path (Join-Path $rt 'TimbreFacet.exe'))){throw '请先构建 release\免安装版'}
$tmp=Join-Path $env:TEMP ('tf11-index-'+[guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory -Force -Path (Join-Path $tmp 'good'),(Join-Path $tmp 'bad') | Out-Null
[IO.File]::WriteAllBytes((Join-Path $tmp 'good\features.f32'),(New-Object byte[] (6144)))
[IO.File]::WriteAllBytes((Join-Path $tmp 'bad\features.f32'),(New-Object byte[] 100))
$fx="$env:windir\Microsoft.NET\Framework64\v4.0.30319"
& "$fx\csc.exe" /nologo /platform:x64 /codepage:65001 "/lib:$fx\WPF" /r:PresentationFramework.dll,PresentationCore.dll,WindowsBase.dll,System.Xaml.dll,System.Net.dll "/out:$(Join-Path $tmp 'probe.exe')" (Join-Path $PSScriptRoot 'index_bind_probe.cs') | Out-Null
if($LASTEXITCODE){throw 'probe compile failed'}
Push-Location $rt
try{ & (Join-Path $tmp 'probe.exe') (Join-Path $tmp 'good') (Join-Path $tmp 'bad') 2>&1; $code=$LASTEXITCODE } finally { Pop-Location }
Remove-Item -LiteralPath $tmp -Recurse -Force -ErrorAction SilentlyContinue
if($code -ne 0){throw "auto index probe failed $code"}
Write-Host 'PASS auto index: valid features.f32 binds; invalid size clears'
exit 0
