param(
 [Parameter(Mandatory=$true)][string]$Dataset,
 [Parameter(Mandatory=$false)][string]$Exp = 'qa_native_train',
 [string]$Mode = 'single',
 [string]$Sr = '40k',
 [string]$Version = 'v2',
 [int]$UseF0 = 1,
 [string]$F0 = 'pm',
 [int]$ExportSpeaker = -1,
 [int]$Resume = 1,
 [ValidateRange(1,20000)][int]$Epochs=1,
 [int]$ExpectExport = 1,
 [int]$ExpectSpeakerId = -1,
 [int]$TimeoutSec = 660
)
$ErrorActionPreference='Stop'
$root=(Resolve-Path (Join-Path $PSScriptRoot '..')).Path
$projectRoot=$root; . (Join-Path $PSScriptRoot '_portable.ps1'); $port=$runtimeDirectory
if(!(Test-Path -LiteralPath (Join-Path $port 'TimbreFacet.exe'))){throw 'build release first'}
if(!(Test-Path -LiteralPath $Dataset)){throw "dataset not found: $Dataset"}
$fx="$env:windir\Microsoft.NET\Framework64\v4.0.30319"
$probe=Join-Path $port '_qa_train_probe.exe'
$out=Join-Path $port '_qa_train_probe.out'
$err=Join-Path $port '_qa_train_probe.err'
& "$fx\csc.exe" /nologo /platform:x64 /codepage:65001 "/lib:$fx\WPF" /r:PresentationFramework.dll,PresentationCore.dll,WindowsBase.dll,System.Xaml.dll,System.Net.dll "/out:$probe" (Join-Path $PSScriptRoot 'train_probe.cs') | Out-Null
if($LASTEXITCODE){throw 'probe compile failed'}
$p=Start-Process -FilePath $probe -WorkingDirectory $port -ArgumentList @("`"$Dataset`"","`"$Exp`"",$Mode,$Sr,$Version,$UseF0,$F0,$ExportSpeaker,$Resume,$Epochs) -PassThru -WindowStyle Hidden -RedirectStandardOutput $out -RedirectStandardError $err
$handle=$p.Handle
if(-not $p.WaitForExit($TimeoutSec*1000)){try{$p.Kill()}catch{};throw 'native training probe timeout'}
$text=@()
if(Test-Path -LiteralPath $out){$text=Get-Content -LiteralPath $out -ErrorAction SilentlyContinue}
$text | ForEach-Object { Write-Host $_ }
$joined=$text -join "`n"
$errText=''
if(Test-Path -LiteralPath $err){$errText=(Get-Content -LiteralPath $err -Raw -ErrorAction SilentlyContinue)}
Remove-Item -LiteralPath $probe,$out,$err -ErrorAction SilentlyContinue
if($null -eq $p.ExitCode -or $p.ExitCode -ne 0){throw "training probe failed $($p.ExitCode): $errText"}
if($joined -match 'render error='){throw 'training page render failed'}
if($joined -notmatch 'stage=训练完成'){throw "training did not complete: $joined $errText"}
if($joined -match ' error=\S'){throw "training reported an error: $joined"}
$modelDir=Join-Path $port ('models\rvc\'+$Exp)
if(!(Test-Path -LiteralPath (Join-Path $port ('models\rvc\'+$Exp+'.pth')))){throw 'missing trained .pth in models/rvc'}
if($ExpectExport -eq 1){
 foreach($f in @('voice.onnx','content.onnx','features.f32','voice.meta.json')){
  if(!(Test-Path -LiteralPath (Join-Path $modelDir $f))){throw "missing exported file: $f"}
 }
 if($ExpectSpeakerId -ge 0){
  $meta=Get-Content -LiteralPath (Join-Path $modelDir 'voice.meta.json') -Raw -Encoding utf8 | ConvertFrom-Json
  if([int]$meta.speakerId -ne $ExpectSpeakerId){throw "speakerId mismatch: $($meta.speakerId) != $ExpectSpeakerId"}
 }
}else{
 if(Test-Path -LiteralPath (Join-Path $modelDir 'voice.onnx')){throw 'unexpected ONNX export for unsupported combination'}
}
if($Mode -eq 'multi'){
 $source=if($env:RVC_TRAIN_SOURCE){$env:RVC_TRAIN_SOURCE}else{Join-Path $port 'webui\rvc_webui'}
 $manifest=Join-Path $source ('logs\'+$Exp+'\multispeaker_manifest.json')
 if(!(Test-Path -LiteralPath $manifest)){throw 'missing multispeaker manifest'}
}
Write-Host "PASS native training: mode=$Mode sr=$Sr version=$Version useF0=$UseF0 export=$ExpectExport exp=$Exp"
exit 0
