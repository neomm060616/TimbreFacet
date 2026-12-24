param(
 [Parameter(Mandatory=$false)][string]$InputWav = '',
 [Parameter(Mandatory=$false)][string]$OutputWav = ''
)
$ErrorActionPreference='Stop'
$root=(Resolve-Path (Join-Path $PSScriptRoot '..')).Path
$projectRoot=$root; . (Join-Path $PSScriptRoot '_portable.ps1'); $port=$runtimeDirectory
$exe=Join-Path $port 'TimbreFacet.exe'
if(!(Test-Path -LiteralPath $exe)){throw 'build release first: missing release\免安装版\TimbreFacet.exe'}
if([string]::IsNullOrWhiteSpace($InputWav)){throw 'pass -InputWav <a non-silent wav file>'}
if(!(Test-Path -LiteralPath $InputWav)){throw "input wav not found: $InputWav"}
if([string]::IsNullOrWhiteSpace($OutputWav)){$OutputWav=Join-Path $port '_qa_native_infer.wav'}
if(Test-Path -LiteralPath $OutputWav){Remove-Item -LiteralPath $OutputWav -Force}
$model=Get-ChildItem -LiteralPath (Join-Path $port 'models\rvc') -Directory -ErrorAction SilentlyContinue | Where-Object { $_.Name -notlike '_*' -and (Test-Path -LiteralPath (Join-Path $_.FullName 'voice.onnx')) -and (Test-Path -LiteralPath (Join-Path $_.FullName 'content.onnx')) } | Select-Object -First 1
if($model -eq $null){throw 'no ONNX model in release\免安装版\models\rvc'}
$fx="$env:windir\Microsoft.NET\Framework64\v4.0.30319"
$probe=Join-Path $port '_qa_inference_probe.exe'
$out=Join-Path $port '_qa_inference_probe.out'
$err=Join-Path $port '_qa_inference_probe.err'
& "$fx\csc.exe" /nologo /platform:x64 /codepage:65001 "/lib:$fx\WPF" /r:PresentationFramework.dll,PresentationCore.dll,WindowsBase.dll,System.Xaml.dll,System.Net.dll "/out:$probe" (Join-Path $PSScriptRoot 'inference_probe.cs') | Out-Null
if($LASTEXITCODE){throw 'probe compile failed'}
$p=Start-Process -FilePath $probe -WorkingDirectory $port -ArgumentList @("`"$InputWav`"","`"$OutputWav`"") -PassThru -WindowStyle Hidden -RedirectStandardOutput $out -RedirectStandardError $err
if(-not $p.WaitForExit(180000)){try{$p.Kill()}catch{};throw 'native inference probe timeout'}
$text=@()
if(Test-Path -LiteralPath $out){$text=Get-Content -LiteralPath $out -ErrorAction SilentlyContinue}
$text | ForEach-Object { Write-Host $_ }
$joined=$text -join "`n"
Remove-Item -LiteralPath $probe,$out,$err -ErrorAction SilentlyContinue
if($joined -match 'render error='){throw 'inference page render failed'}
if($joined -notmatch 'outputExists=True size=[1-9]'){throw 'native inference produced no output'}
if($joined -notmatch 'busy=False detail='){throw 'native inference did not complete'}
if(!(Test-Path -LiteralPath $OutputWav) -or (Get-Item -LiteralPath $OutputWav).Length -le 44){throw 'native inference output file invalid'}
Write-Host 'PASS native inference: UI page rendered, C++ ONNX conversion completed, output WAV written'
exit 0
